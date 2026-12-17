namespace Superprojekt

open Aardvark.Base
open Aardvark.Rendering
open FSharp.Data.Adaptive
open Aardvark.Dom
open Adaptify
open Superprojekt
open Lightsim

module View =

    // The one main-view frustum (metres). Pick.fs receives the same numbers.
    let fovYDeg = Lightsim.Constants.FOV
    let nearPlane = 0.1
    let farPlane = 500.0

    let private projTrafo (size : V2i) =
        let aspect = float size.X / float (max 1 size.Y)
        let top = nearPlane * tan (fovYDeg * 0.5 * Constant.RadiansPerDegree)
        let right = top * aspect
        let fr : Frustum =
            { left = -right; right = right; bottom = -top; top = top
              near = nearPlane; far = farPlane; isOrtho = false }
        Frustum.projTrafo fr

    let private nowMs () = float System.DateTime.UtcNow.Ticks / 10000.0

    // What the left button is doing between its down and its up.
    type private LeftDrag =
        | Idle
        | Orbit of start : V2i
        | DragLight of id : string
        | DragBox of id : string * size : V3 * offX : float * offY : float * start : V2i
        | PaintStroke of slot : int * zone : int
        | ProbeDrag

    let view (env : Env<Message>) (model : AdaptiveModel) =

        let viewportSize = cval (V2i(1, 1))
        // Browsers fire no dblclick for the right button, hence the manual
        // two-click detector.
        let mutable lastRightDown : (float * V2d) option = None
        let mutable started = false
        let mutable leftDrag = Idle

        let legendJson = model.Legend |> AVal.map GuiOverlays.legendJson

        body {
            OnBoot [
                "const l = document.getElementById('loader');"
                "if(l) l.remove();"
                "document.body.classList.add('loaded');"
                // Keys typed into a text field must not reach the key handler below,
                // and Home is the camera key, not the minimum of a focused slider.
                "window.addEventListener('keydown', function(e){"
                "  var t = e.target; if(!t || !t.tagName || e.key === 'Escape') return;"
                "  var ty = (t.type || '').toLowerCase();"
                "  if(t.tagName === 'INPUT' && ty === 'range' && e.key === 'Home') e.preventDefault();"
                "  if(t.tagName === 'TEXTAREA' || t.tagName === 'SELECT' || (t.tagName === 'INPUT' && ty !== 'range' && ty !== 'checkbox'))"
                "    e.stopPropagation();"
                "}, true);"
            ]

            renderControl {
                RenderControl.Samples 1
                Class "render-control"

                let! info = RenderControl.Info
                let! size = RenderControl.ViewportSize
                let! client = RenderControl.ClientSize

                // ViewportSize is framebuffer px (CSS × devicePixelRatio);
                // anything mixing with DOM coordinates needs CSS px. ClientSize
                // is V2i.II until the first DOM event, hence the fallback.
                let overlaySize =
                    (client, size) ||> AVal.map2 (fun c v ->
                        if c.X > 1 && c.Y > 1 then c else v)

                // p in CSS px relative to the control.
                let rayAt (p : V2i) : Ray =
                    let size = AVal.force overlaySize
                    let cam = model.Camera
                    let center = AVal.force cam.center
                    let c : Lightsim.Camera =
                        { F = V3.mk center.X center.Y center.Z
                          Az = AVal.force cam.phi * Constant.DegreesPerRadian
                          El = AVal.force cam.theta * Constant.DegreesPerRadian
                          Dist = AVal.force cam.radius }
                    let ndcX = 2.0 * (float p.X + 0.5) / float (max 1 size.X) - 1.0
                    let ndcY = 1.0 - 2.0 * (float p.Y + 0.5) / float (max 1 size.Y)
                    let aspect = float size.X / float (max 1 size.Y)
                    Pick.ray c fovYDeg aspect ndcX ndcY

                let pickAt (scene : SceneState) (ray : Ray) : PickResult =
                    match model.Sim with
                    | Some sim -> Pick.pick scene sim.Layout ray
                    | None -> Pick.none

                let setHover (target : HoverTarget) =
                    if model.HoverTarget <> target then env.Emit [SetHover target]

                let setGhost (ghost : Ghost) =
                    if model.Ghost <> ghost then env.Emit [SetGhost ghost]

                // Candidate of the box tool: the pointer holds the footprint at its centre.
                let placeGhost (scene : SceneState) (ray : Ray) : Ghost =
                    let size = Catalog.kindSize scene.Room.Size.Z (Catalog.boxKind (AVal.force model.ActiveBoxKind))
                    match Pick.boxCandidate scene size (size.X * 0.5) (size.Y * 0.5) ray with
                    | Some (struct (x0, y0)) ->
                        BoxGhost (x0, y0, size, scene.Boxes.Length < MAX_OCCLUDERS && Edit.boxFits scene None x0 y0 size)
                    | None -> NoGhost

                // The room face under the pointer: its slot and the hit point.
                let roomFaceAt (hit : PickResult) : (int * V3) option =
                    match model.Sim with
                    | Some sim when hit.Kind = PickRoomFace -> Some (sim.Layout.Faces.[hit.Face].Slot, hit.Point)
                    | _ -> None

                // Zone index the paint tool writes: -1 erases, None = no active zone.
                let paintZone (scene : SceneState) (erase : bool) : int option =
                    if erase then Some -1
                    else
                        AVal.force model.ActiveZone
                        |> Option.map (Edit.zoneIndex scene)
                        |> Option.filter (fun i -> i >= 0)

                // `click` is where a release still counts as a click.
                let orbit (pointerId : int) (p : V2i) (click : V2i) =
                    leftDrag <- Orbit click
                    env.Emit [CameraMessage (OrbitMessage.PointerDown(pointerId, Button.Left, p))]

                let endLeftDrag (p : V2i) =
                    match leftDrag with
                    | Orbit start ->
                        // A click, not a drag, on a room face or the background deselects.
                        let d = p - start
                        if abs d.X <= 3 && abs d.Y <= 3 && AVal.force model.Selection <> NoSelection then env.Emit [Select NoSelection]
                    | DragLight _ | DragBox _ | PaintStroke _ | ProbeDrag -> env.Emit [ToolUp]
                    | Idle -> ()
                    leftDrag <- Idle

                OrbitController.getAttributes (Env.map CameraMessage env)

                Dom.OnPointerDown((fun e ->
                    if e.PointerType = PointerType.Mouse then
                        setHover NoHover
                        if e.Button = Button.Left && model.Preview.IsSome then
                            // The picture is the preview, not the scene the tools work on: orbit only.
                            orbit e.PointerId e.OffsetPosition (V2i(-100, -100))
                        elif e.Button = Button.Left then
                            let scene = AVal.force model.Scene
                            let ray = rayAt e.OffsetPosition
                            match AVal.force model.Tool with
                            | ProbeTool ->
                                let hit = pickAt scene ray
                                match hit.Kind with
                                | PickRoomFace | PickBoxFace when e.Shift ->
                                    // The zone of the texel, on all faces.
                                    let zone =
                                        match model.Derived with
                                        | Some d when hit.Texel >= 0 && hit.Texel < d.Fields.Zone.Length -> d.Fields.Zone.[hit.Texel]
                                        | _ -> -1
                                    if zone >= 0 && zone < scene.Zones.Length then env.Emit [SetRegion (Some (ZoneRegion scene.Zones.[zone].Id))]
                                    else env.Emit [ShowToast "This spot has no zone."]
                                | PickRoomFace | PickBoxFace ->
                                    leftDrag <- ProbeDrag
                                    setGhost NoGhost
                                    env.Emit [DragRegion (Disc (hit.FaceKey, hit.Point, scene.View.ProbeRadius))]
                                | PickNone -> orbit e.PointerId e.OffsetPosition e.OffsetPosition
                                | _ -> ()
                            | SelectTool ->
                                let hit = pickAt scene ray
                                match hit.Kind with
                                | PickLight ->
                                    leftDrag <- DragLight hit.ObjId
                                    env.Emit [Select (LightSel hit.ObjId)]
                                | PickBoxFace ->
                                    leftDrag <-
                                        match Edit.tryBox scene hit.ObjId, Pick.planeZ ray 0.0 with
                                        | Some b, Some floor when b.Movable ->
                                            DragBox (b.Id, b.Size, floor.X - b.X0, floor.Y - b.Y0, e.OffsetPosition)
                                        | _ -> Idle
                                    env.Emit [Select (BoxSel hit.ObjId)]
                                // A left drag from a room face or the background orbits.
                                | _ -> orbit e.PointerId e.OffsetPosition e.OffsetPosition
                            | LightTool ->
                                match Pick.snapMount scene None ray with
                                | Some mount -> env.Emit [Commit (AddLight mount)]
                                | None -> ()
                            | BoxTool ->
                                match placeGhost scene ray with
                                | BoxGhost (x0, y0, _, _) -> env.Emit [Commit (AddBox (x0, y0))]
                                | _ -> ()
                            | PaintTool ->
                                let hit = pickAt scene ray
                                match hit.Kind, model.Sim with
                                | (PickRoomFace | PickBoxFace), Some sim ->
                                    match paintZone scene e.Alt with
                                    | None -> env.Emit [ShowToast "Choose a zone in the zone list first."]
                                    | Some zone ->
                                        let slot = sim.Layout.Faces.[hit.Face].Slot
                                        if hit.Kind = PickBoxFace then env.Emit [Commit (SetBoxFaceZone (hit.ObjId, slot, zone))]
                                        elif e.Shift then env.Emit [Commit (FillFace (slot, zone))]
                                        else
                                            leftDrag <- PaintStroke (slot, zone)
                                            // No brush ring during a stroke: a move that paints nothing must not touch the model.
                                            setGhost NoGhost
                                            env.Emit [Live (PaintDisc (slot, hit.Point, zone))]
                                | PickNone, _ -> orbit e.PointerId e.OffsetPosition e.OffsetPosition
                                | _ -> ()
                ), pointerCapture = true)

                Dom.OnPointerMove(fun e ->
                    if e.PointerType = PointerType.Mouse then
                        // A release the control never saw (capture lost) ends the drag here.
                        if leftDrag <> Idle && e.Buttons = Buttons.None then endLeftDrag e.OffsetPosition
                        match leftDrag with
                        | DragLight id ->
                            let scene = AVal.force model.Scene
                            match Pick.snapMount scene (Some id) (rayAt e.OffsetPosition), Edit.tryLight scene id with
                            | Some mount, Some light when light.Mount <> mount -> env.Emit [Live (MoveLight (id, mount))]
                            | _ -> ()
                        | DragBox (id, size, offX, offY, start) ->
                            let d = e.OffsetPosition - start
                            // A click with a trembling hand is not a move.
                            if model.Ghost <> NoGhost || abs d.X > 3 || abs d.Y > 3 then
                                let scene = AVal.force model.Scene
                                match Pick.boxCandidate scene size offX offY (rayAt e.OffsetPosition) with
                                | Some (struct (x0, y0)) -> setGhost (BoxGhost (x0, y0, size, Edit.boxFits scene (Some id) x0 y0 size))
                                | None -> ()
                        | PaintStroke (slot, zone) ->
                            // The stroke stays on the face it started on.
                            let scene = AVal.force model.Scene
                            match roomFaceAt (pickAt scene (rayAt e.OffsetPosition)) with
                            | Some (s, point) when s = slot -> env.Emit [Live (PaintDisc (slot, point, zone))]
                            | _ -> ()
                        | ProbeDrag ->
                            let scene = AVal.force model.Scene
                            let hit = pickAt scene (rayAt e.OffsetPosition)
                            match hit.Kind with
                            | PickRoomFace | PickBoxFace -> env.Emit [DragRegion (Disc (hit.FaceKey, hit.Point, scene.View.ProbeRadius))]
                            | _ -> ()
                        | Orbit _ -> ()
                        | Idle ->
                            if e.Buttons = Buttons.None && model.Preview.IsNone then
                                let scene = AVal.force model.Scene
                                let ray = rayAt e.OffsetPosition
                                let hit = pickAt scene ray
                                setHover (
                                    match hit.Kind with
                                    | PickLight -> LightHover hit.ObjId
                                    | PickBoxFace | PickRoomFace -> TexelHover hit.Texel
                                    | _ -> NoHover)
                                match AVal.force model.Tool with
                                | LightTool ->
                                    setGhost (match Pick.snapMount scene None ray with Some mount -> LightGhost mount | None -> NoGhost)
                                | BoxTool -> setGhost (placeGhost scene ray)
                                | PaintTool ->
                                    setGhost (
                                        match roomFaceAt hit with
                                        | Some (_, point) -> RingGhost (hit.Face, point, scene.View.BrushRadius)
                                        | None -> NoGhost)
                                | ProbeTool ->
                                    setGhost (
                                        match hit.Kind with
                                        | PickRoomFace | PickBoxFace -> RingGhost (hit.Face, hit.Point, scene.View.ProbeRadius)
                                        | _ -> NoGhost)
                                | SelectTool -> ()
                )

                Dom.OnPointerUp((fun e ->
                    if e.PointerType = PointerType.Mouse && e.Button = Button.Left then endLeftDrag e.OffsetPosition
                ), pointerCapture = true)

                Dom.OnMouseLeave(fun _ ->
                    setHover NoHover
                    if leftDrag = Idle then setGhost NoGhost)

                RenderControl.OnRendered(fun _ ->
                    let s = AVal.force overlaySize
                    if viewportSize.Value <> s then
                        transact (fun () -> viewportSize.Value <- s)
                    if not started then
                        started <- true
                        env.Emit [Start]
                    env.Emit [CameraMessage OrbitMessage.Rendered]
                    // This frame shows the colours of the first preset.
                    if (AVal.force model.SurfaceGeo).Count > 0 then
                        UpdateHelpers.markLoadingDone ()
                        UpdateHelpers.Bench.start env
                        UpdateHelpers.Script.start env (AVal.force model.Scene)
                )

                let view = model.Camera.view |> AVal.map CameraView.viewTrafo
                let proj = size |> AVal.map projTrafo

                let recentreOn (frontmost : V3d option) =
                    match frontmost with
                    | Some p -> env.Emit [CameraMessage (OrbitMessage.SetTargetCenter p)]
                    | None -> ()

                Sg.View view
                Sg.Proj proj

                Sg.Pass RenderPass.passZero

                Dom.OnMouseWheel(fun e ->
                    let delta = V2d(e.DeltaX, e.DeltaY) / 120.0
                    env.Emit [CameraMessage (OrbitMessage.Wheel delta)]
                )

                // Sg tap/pointer events fire on background misses too — the
                // depth gate tells a surface hit from the far plane.
                Sg.OnDoubleTap(fun e ->
                    recentreOn (if e.Location.Depth < 0.9999 then Some e.WorldPosition else None)
                    false
                )

                Sg.OnPointerDown(fun e ->
                    if e.Original.Button = Button.Right then
                        let now = nowMs ()
                        let pos = V2d(e.Original.OffsetX, e.Original.OffsetY)
                        let isDouble =
                            match lastRightDown with
                            | Some (t0, p0) -> now - t0 < 400.0 && Vec.length (pos - p0) < 8.0
                            | None -> false
                        lastRightDown <- if isDouble then None else Some (now, pos)
                        if isDouble then
                            recentreOn (if e.Location.Depth < 0.9999 then Some e.WorldPosition else None)
                )

                SceneGraph.build info view proj model
            }

            // The one key handler. Escape closes the innermost open overlay,
            // then leaves a place tool. A dialog takes every other key, the help
            // all but its own, and a tool drag is not interrupted by a key.
            Dom.OnKeyDown(fun e ->
                let help = AVal.force model.HelpOpen
                let dialog = AVal.force model.FileDialog <> NoFileDialog
                match e.Key with
                | _ when (match leftDrag with Idle | Orbit _ -> false | _ -> true) -> ()
                | "Escape" ->
                    if help then env.Emit [SetHelp false]
                    elif dialog then env.Emit [CloseFileDialog]
                    elif AVal.force model.LegendEditorOpen && (AVal.force model.Legend).Editable then env.Emit [SetLegendEditor false]
                    elif AVal.force model.ZoneForm <> NoZoneForm then env.Emit [SetZoneForm NoZoneForm]
                    elif model.Preview.IsSome then env.Emit [CancelPreview]
                    elif model.Region.IsSome then env.Emit [SetRegion None]
                    elif AVal.force model.Tool <> SelectTool then env.Emit [SetTool SelectTool]
                | key when dialog || (help && key <> "h" && key <> "H") -> ()
                // AltGr characters on some layouts: accepted with any modifier.
                | "[" -> env.Emit [OnSelection (DimSelected -0.05)]
                | "]" -> env.Emit [OnSelection (DimSelected 0.05)]
                | key when e.Ctrl || e.Meta ->
                    match key with
                    | "z" | "Z" -> env.Emit [ (if e.Shift then Redo else Undo) ]
                    | "y" | "Y" -> env.Emit [Redo]
                    | _ -> ()
                | _ when e.Alt -> ()
                | "Home" -> env.Emit [CameraHome]
                | "t" | "T" -> env.Emit [CameraTop]
                | "f" | "F" -> env.Emit [CameraFocus]
                | "v" | "V" -> env.Emit [SetTool SelectTool]
                | "l" | "L" -> env.Emit [SetTool LightTool]
                | "b" | "B" -> env.Emit [SetTool BoxTool]
                | "p" | "P" -> env.Emit [SetTool PaintTool]
                | "r" | "R" -> env.Emit [SetTool ProbeTool]
                | "h" | "H" -> env.Emit [SetHelp (not help)]
                | "Delete" | "Backspace" -> env.Emit [OnSelection DeleteSelected]
                | "y" | "Y" -> env.Emit [OnSelection RotateSelected]
                | "k" | "K" -> env.Emit [OnSelection LockSelected]
                | key when key.Length = 1 && key.[0] >= '0' && key.[0] <= '9' ->
                    env.Emit [SetMode (int key.[0] - int '0')]
                | _ -> ()
            )

            GuiTopBar.topBar env model
            GuiPanels.leftPanel env model
            GuiPanels.rightPanel env model
            GuiOverlays.previewBanner model
            GuiOverlays.toast model
            GuiOverlays.colorLegend (model.SurfaceGeo |> AVal.map (fun g -> g.Count > 0)) legendJson (fun () ->
                if (AVal.force model.Legend).Editable then
                    env.Emit [SetLegendEditor (not (AVal.force model.LegendEditorOpen))])
            GuiOverlays.legendEditor env model
            GuiOverlays.fileDialog env model
            GuiOverlays.help env model
            GuiOverlays.hoverReadout model
            GuiOverlays.scaleBar model (viewportSize :> aval<V2i>) fovYDeg
            GuiOverlays.orientationIndicator model
            GuiOverlays.statusBar model
            GuiOverlays.bench model
        }

module App =
    let app =
        {
            initial   = Model.initial
            update    = Update.update
            view      = View.view
            unpersist = Unpersist.instance
        }
