namespace Superprojekt

open Aardvark.Base
open Aardvark.Dom.Utilities.OrbitController
open Aardvark.Rendering
open FSharp.Data.Adaptive
open Aardvark.Dom
open Adaptify
open Superprojekt

module View =

    let private rayBoxT (ray : Ray3d) (box : Box3d) : float option =
        let inv = V3d(1.0 / ray.Direction.X, 1.0 / ray.Direction.Y, 1.0 / ray.Direction.Z)
        let tx1 = (box.Min.X - ray.Origin.X) * inv.X
        let tx2 = (box.Max.X - ray.Origin.X) * inv.X
        let ty1 = (box.Min.Y - ray.Origin.Y) * inv.Y
        let ty2 = (box.Max.Y - ray.Origin.Y) * inv.Y
        let tz1 = (box.Min.Z - ray.Origin.Z) * inv.Z
        let tz2 = (box.Max.Z - ray.Origin.Z) * inv.Z
        let tmin = max (max (min tx1 tx2) (min ty1 ty2)) (min tz1 tz2)
        let tmax = min (min (max tx1 tx2) (max ty1 ty2)) (max tz1 tz2)
        if tmax < 0.0 || tmin > tmax then None
        else Some (max tmin 0.0)

    let private pickRay (cursorPx : V2d) (vpSize : V2i) (viewTrafo : Trafo3d) (projTrafo : Trafo3d) =
        let ndc = V2d(2.0 * cursorPx.X / float vpSize.X - 1.0,
                      1.0 - 2.0 * cursorPx.Y / float vpSize.Y)
        let vp = viewTrafo * projTrafo
        let p0 = vp.Backward.TransformPosProj(V3d(ndc, -1.0))
        let p1 = vp.Backward.TransformPosProj(V3d(ndc, 1.0))
        Ray3d(p0, (p1 - p0) |> Vec.normalize)

    let private nowMs () = float System.DateTime.UtcNow.Ticks / 10000.0

    // Cursor ray ∩ the render-space Z=0 plane. Render Z=0 ⟺ world Z = CommonCentroid.Z,
    // so this is a horizontal plane at the dataset's mean elevation — the readout
    // fallback when the ray misses every mesh.
    let private rayPlaneZ0 (ray : Ray3d) : V3d option =
        if abs ray.Direction.Z < 1e-6 then None
        else
            let t = -ray.Origin.Z / ray.Direction.Z
            if t > 0.0 then Some (ray.Origin + t * ray.Direction) else None

    let private worldFromRender (model : AdaptiveModel) (renderPos : V3d) =
        let scale = DatasetScale.active (AVal.force model.ActiveDataset) (AVal.force model.DatasetScales)
        RenderSpace.toWorld (AVal.force model.CommonCentroid) scale renderPos

    let private renderBox (worldBox : Box3d) (cc : V3d) (scale : float) =
        let lo = RenderSpace.ofWorld cc scale worldBox.Min
        let hi = RenderSpace.ofWorld cc scale worldBox.Max
        Box3d(V3d(min lo.X hi.X, min lo.Y hi.Y, min lo.Z hi.Z),
              V3d(max lo.X hi.X, max lo.Y hi.Y, max lo.Z hi.Z))

    let view (env : Env<Message>) (model : AdaptiveModel) =

        ServerActions.init env

        let hoverCoord      = cval<V3d option> None
        let viewportSize    = cval (V2i(1, 1))
        let cursorScreen    = cval<V2d option> None
        // Browsers fire no dblclick for the right button, hence the manual
        // two-click detector.
        let mutable lastRightDown : (float * V2d) option = None

        // Shown = clickable: the raycast candidate set mirrors what renders
        // solid, evaluated at event time.
        let shownNow () =
            let iso = MeshVisibility.effectiveIsolate (AVal.force model.TileIsolateHover) (AVal.force model.TileIsolate)
            MeshVisibility.shown (AVal.force model.HiddenMeshes) iso

        body {
            OnBoot [
                "const l = document.getElementById('loader');"
                "if(l) l.remove();"
                "document.body.classList.add('loaded');"
                // Returns a value so JSRuntime.Invoke<bool> has something to unmarshal.
                "window.spCopy = function(t){ try{ navigator.clipboard.writeText(t); }catch(e){} return true; };"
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

                OrbitController.getAttributes (Env.map CameraMessage env)

                RenderControl.OnRendered(fun _ ->
                    let s = AVal.force overlaySize
                    if viewportSize.Value <> s then
                        transact (fun () -> viewportSize.Value <- s)
                    env.Emit [CameraMessage OrbitMessage.Rendered]
                )

                let view = model.Camera.view |> AVal.map CameraView.viewTrafo
                // Near 1 cm / far 1000 m METRIC (× DatasetScale into render
                // units) — close-up inspection must not near-clip.
                let projScale =
                    (model.ActiveDataset, model.DatasetScales) ||> AVal.map2 DatasetScale.active
                let proj =
                    (size, projScale) ||> AVal.map2 (fun s sc ->
                        Frustum.perspective 90.0 (0.01 * sc) (1000.0 * sc) (float s.X / float s.Y) |> Frustum.projTrafo)

                // Cursor → nearest mesh surface via server raycast, which
                // ignores the GPU ghost state: bbox-culls the shown meshes,
                // raycasts the survivors in parallel, returns the mesh name +
                // the render-space hit nearest the camera + the hit triangle.
                let raycastNearestNamed () : Async<(string * V3d * int) option> =
                    match cursorScreen.Value with
                    | None -> async.Return None
                    | Some cursorPx ->
                        let cc = AVal.force model.CommonCentroid
                        let scales = AVal.force model.DatasetScales
                        let shown = shownNow ()
                        let bounds = AVal.force model.MeshBounds
                        let ray = pickRay cursorPx (AVal.force overlaySize) (AVal.force view) (AVal.force proj)
                        let candidates =
                            bounds |> Map.toSeq
                            |> Seq.choose (fun (name, world) ->
                                if shown name then
                                    let scale = DatasetScale.forMesh scales name
                                    if (rayBoxT ray (renderBox world cc scale)).IsSome
                                    then Some (name, scale) else None
                                else None)
                            |> Array.ofSeq
                        if candidates.Length = 0 then async.Return None
                        else
                            async {
                                let! hits =
                                    candidates
                                    |> Array.map (fun (name, scale) ->
                                        async {
                                            let pose = MeshView.poseWorld model name
                                            let serverOrigin = pose.Backward.TransformPos (RenderSpace.toWorld cc scale ray.Origin)
                                            let serverDir = (pose.Backward.TransformDir ray.Direction).Normalized
                                            let! hit = Query.rayHit ApiConfig.apiBase.Value name 0 serverOrigin serverDir
                                            return hit |> Option.map (fun h ->
                                                let rp = RenderSpace.ofWorld cc scale (pose.Forward.TransformPos h.point)
                                                Vec.dot (rp - ray.Origin) ray.Direction, name, rp, h.triangleId)
                                        })
                                    |> Async.Parallel
                                return
                                    hits |> Array.choose id |> Array.sortBy (fun (d, _, _, _) -> d)
                                    |> Array.tryHead |> Option.map (fun (_, n, rp, tri) -> n, rp, tri)
                            }

                // The solid GPU pixel pick first, then fall through a ghost to
                // the nearest raycast surface.
                let resolvePick (frontmost : V3d option) : Async<V3d option> =
                    match frontmost with
                    | Some _ -> async.Return frontmost
                    | None ->
                        async {
                            let! hit = raycastNearestNamed ()
                            return hit |> Option.map (fun (_, rp, _) -> rp)
                        }

                let recentreOn (frontmost : V3d option) =
                    async {
                        let! resolved = resolvePick frontmost
                        match resolved with
                        | Some renderPos ->
                            env.Emit [CameraMessage (OrbitMessage.SetTargetCenter(AnimationKind.Tanh, renderPos))]
                        | None -> ()
                    } |> Async.Start

                Sg.View view
                Sg.Proj proj

                Sg.Pass RenderPass.passZero

                Dom.OnPointerMove(fun e ->
                    let cursorPx = V2d(float e.OffsetPosition.X, float e.OffsetPosition.Y)
                    if cursorScreen.Value <> Some cursorPx then
                        transact (fun () -> cursorScreen.Value <- Some cursorPx)
                )

                Dom.OnMouseLeave(fun _ ->
                    if hoverCoord.Value.IsSome then
                        transact (fun () -> hoverCoord.Value <- None)
                )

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

                Sg.OnPointerMove(fun e ->
                    let pick =
                        if e.Location.Depth < 0.9999 then Some e.WorldPosition else None
                    let nextHover =
                        match pick with
                        | Some renderPos -> Some (worldFromRender model renderPos)
                        | None ->
                            match cursorScreen.Value with
                            | Some cursorPx ->
                                pickRay cursorPx (AVal.force overlaySize) (AVal.force view) (AVal.force proj)
                                |> rayPlaneZ0
                                |> Option.map (worldFromRender model)
                            | None -> None
                    if hoverCoord.Value <> nextHover then
                        transact (fun () -> hoverCoord.Value <- nextHover)
                    true
                )

                SceneGraph.build env info view proj model
            }

            GuiPanes.tileStrip env model

            Dom.OnKeyDown(fun e ->
                match e.Key with
                | "Escape" ->
                    if AVal.force model.MeshMenuOpen then env.Emit [ToggleMeshMenu]
                    elif AVal.force model.GearPopoverOpen then env.Emit [ToggleGearPopover]
                | _ -> ()
            )

            GuiTopBar.topBar env model (hoverCoord :> aval<V3d option>)
            GuiOverlays.toast model
            GuiOverlays.emptyHint model
            GuiOverlays.scaleBar model (viewportSize :> aval<V2i>)
            GuiOverlays.colorLegend model
            GuiOverlays.orientationIndicator model
        }

module App =
    let app =
        {
            initial   = Model.initial
            update    = Update.update
            view      = View.view
            unpersist = Unpersist.instance
        }
