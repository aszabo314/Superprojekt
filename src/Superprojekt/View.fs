namespace Superprojekt

open Aardvark.Base
open Aardvark.Rendering
open FSharp.Data.Adaptive
open Aardvark.Dom
open Adaptify
open Superprojekt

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

        body {
            OnBoot [
                "const l = document.getElementById('loader');"
                "if(l) l.remove();"
                "document.body.classList.add('loaded');"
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

            GuiTopBar.topBar env model
            GuiOverlays.toast model
            GuiOverlays.scaleBar model (viewportSize :> aval<V2i>) fovYDeg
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
