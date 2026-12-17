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

    let view (env : Env<Message>) (model : AdaptiveModel) =

        let viewportSize = cval (V2i(1, 1))
        // Browsers fire no dblclick for the right button, hence the manual
        // two-click detector.
        let mutable lastRightDown : (float * V2d) option = None
        let mutable started = false

        let legendJson = model.Legend |> AVal.map GuiOverlays.legendJson

        body {
            OnBoot [
                "const l = document.getElementById('loader');"
                "if(l) l.remove();"
                "document.body.classList.add('loaded');"
                // Keys typed into a text field must not reach the key handler below.
                "window.addEventListener('keydown', function(e){"
                "  var t = e.target; if(!t || !t.tagName || e.key === 'Escape') return;"
                "  var ty = (t.type || '').toLowerCase();"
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
                let pickAt (p : V2i) : PickResult =
                    match model.Sim with
                    | None -> Pick.none
                    | Some sim ->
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
                        Pick.pick (AVal.force model.Scene) sim.Layout false None (Pick.ray c fovYDeg aspect ndcX ndcY)

                let setHover (target : HoverTarget) =
                    if model.HoverTarget <> target then env.Emit [SetHover target]

                OrbitController.getAttributes (Env.map CameraMessage env)

                Dom.OnPointerDown((fun e ->
                    if e.PointerType = PointerType.Mouse then
                        setHover NoHover
                        // Select tool: a left drag orbits when it starts on a room face or on the background.
                        if e.Button = Button.Left then
                            match (pickAt e.OffsetPosition).Kind with
                            | PickRoomFace | PickNone ->
                                env.Emit [CameraMessage (OrbitMessage.PointerDown(e.PointerId, Button.Left, false, e.OffsetPosition))]
                            | _ -> ()
                ), pointerCapture = true)

                Dom.OnPointerMove(fun e ->
                    if e.PointerType = PointerType.Mouse && e.Buttons = Buttons.None then
                        let p = pickAt e.OffsetPosition
                        setHover (
                            match p.Kind with
                            | PickLight -> LightHover p.ObjId
                            | PickBoxFace | PickRoomFace -> TexelHover p.Texel
                            | _ -> NoHover)
                )

                Dom.OnMouseLeave(fun _ -> setHover NoHover)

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
                )

                let view = model.Camera.view |> AVal.map CameraView.viewTrafo
                let proj = size |> AVal.map projTrafo

                let recentreOn (frontmost : V3d option) =
                    match frontmost with
                    | Some p -> env.Emit [CameraMessage (OrbitMessage.SetTargetCenter(AnimationKind.Tanh, p))]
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

                SceneGraph.build env info view proj model
            }

            // The one key handler. Escape closes the innermost open overlay.
            Dom.OnKeyDown(fun e ->
                if not (e.Ctrl || e.Meta || e.Alt) then
                    match e.Key with
                    | "Escape" ->
                        if AVal.force model.LegendEditorOpen then env.Emit [SetLegendEditor false]
                    | "Home" -> env.Emit [CameraHome]
                    | "t" | "T" -> env.Emit [CameraTop]
                    | "f" | "F" -> env.Emit [CameraFocus]
                    | k when k.Length = 1 && k.[0] >= '0' && k.[0] <= '9' ->
                        env.Emit [SetMode (int k.[0] - int '0')]
                    | _ -> ()
            )

            GuiTopBar.topBar env model
            GuiOverlays.toast model
            GuiOverlays.colorLegend (model.SurfaceGeo |> AVal.map (fun g -> g.Count > 0)) legendJson (fun () ->
                if (AVal.force model.Legend).Editable then
                    env.Emit [SetLegendEditor (not (AVal.force model.LegendEditorOpen))])
            GuiOverlays.legendEditor env model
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
