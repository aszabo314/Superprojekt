namespace Superprojekt

open System
open Aardvark.Base
open FSharp.Data.Adaptive
open Aardvark.Rendering
open Aardvark.Application
open Superprojekt
open Aardvark.Dom

type OrbitMessage =
    // Button.None is a touch.
    | PointerDown of id : int * button : Button * pos : V2i
    | PointerUp   of id : int
    | PointerMove of id : int * pos : V2i
    | Wheel       of delta : V2d
    | Rendered
    | SetTargetCenter of V3d
    | SetTarget       of center : V3d * radius : float * phi : float * theta : float

[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module OrbitState =
    let clamp (min : float) (max : float) (value : float) =
        if value > max then max
        elif value < min then min
        else value

    let withView (s : OrbitState) =
        let ct  = cos s.theta
        let dir = V3d(cos s.phi * ct, sin s.phi * ct, sin s.theta)
        let r  = Vec.cross V3d.OOI dir |> Vec.normalize
        let up = Vec.cross dir r       |> Vec.normalize
        { s with view = CameraView(V3d.OOI, dir * s.radius + s.center, -dir, up, r) }

    let create (center : V3d) (phi : float) (theta : float) (r : float) (rotateButton : Button) (panButton : Button) =
        let thetaRange  = V2d(-Constant.PiHalf + 0.0001, Constant.PiHalf - 0.0001)
        let radiusRange = V2d(0.1, 40000000.0)
        let r     = clamp radiusRange.X radiusRange.Y r
        let theta = clamp thetaRange.X thetaRange.Y theta
        let phi   = phi % Constant.PiTimesTwo
        withView {
            center = center
            phi    = phi
            theta  = theta
            radius = r

            locationAnimation = None
            centerAnimation   = None
            targetPhi    = phi
            targetTheta  = theta
            targetRadius = r

            dragStarts   = MapExt.empty
            rotateButton = rotateButton
            panButton    = panButton

            lastRender = None
            view       = Unchecked.defaultof<_>

            radiusRange = radiusRange
            thetaRange  = thetaRange
        }

    // Without animation; the ranges are the limits of the scene.
    let pose (center : V3d) (phi : float) (theta : float) (radius : float)
             (radiusRange : V2d) (thetaRange : V2d) (s : OrbitState) =
        let r = clamp radiusRange.X radiusRange.Y radius
        let theta = clamp thetaRange.X thetaRange.Y theta
        withView {
            s with
                center = center
                phi = phi; targetPhi = phi
                theta = theta; targetTheta = theta
                radius = r; targetRadius = r
                radiusRange = radiusRange
                thetaRange = thetaRange
                centerAnimation = None
                locationAnimation = None
                dragStarts = MapExt.empty
                lastRender = None
        }

module OrbitController =
    let private sw = System.Diagnostics.Stopwatch.StartNew()
    let time() = sw.MicroTime

    let private animate (now : MicroTime) (from : V3d) (target : V3d) : Animation =
        { startValue = from; stopValue = target; startTime = now; stopTime = now + MicroTime.FromMilliseconds 350.0 }

    // `Rendered` eases towards the targets, and a frame comes only when
    // something adaptive changed: a refreshed view instance is that change.
    let private wake (s : OrbitState) = OrbitState.withView s

    let update (_env : Env<OrbitMessage>) (model : OrbitState) (msg : OrbitMessage) =
        match msg with

        | SetTarget(center, r, phi, theta) ->
            let phi = phi % Constant.PiTimesTwo
            let now = time()
            let ct = cos theta
            let location = V3d(cos phi * ct, sin phi * ct, sin theta) * r + center
            wake
                { model with
                    centerAnimation   = Some (animate now model.center center)
                    locationAnimation = Some (animate now model.view.Location location)
                    lastRender        = None }

        | SetTargetCenter tc ->
            wake { model with centerAnimation = Some (animate (time()) model.center tc); lastRender = None }

        | PointerDown(id, button, p) ->
            { model with dragStarts = MapExt.add id (p, button) model.dragStarts; lastRender = None }

        | PointerUp id ->
            match MapExt.tryRemove id model.dragStarts with
            | Some (_, s) -> { model with dragStarts = s; lastRender = None }
            | None -> model

        | Wheel delta ->
            wake
                { model with
                    targetRadius = OrbitState.clamp model.radiusRange.X model.radiusRange.Y (model.targetRadius * 1.1 ** delta.Y) }

        | PointerMove(id, p) ->
            match model.dragStarts.Count, MapExt.tryFind id model.dragStarts with
            | 1, Some (start, button) ->
                let delta = p - start
                // Left and right orbit. Shift + drag arrives as the pan button
                // (pan in the world XY plane), the bare middle button as
                // Button4 (pan in the view plane); see getAttributes.
                if button = Button.None || button = model.rotateButton || button = Button.Right then
                    let dphi   = float delta.X * -0.005
                    let dtheta = float delta.Y *  0.005
                    if Fun.IsTiny dphi && Fun.IsTiny dtheta then model
                    else
                        wake
                            { model with
                                dragStarts  = MapExt.add id (p, button) model.dragStarts
                                targetPhi   = (model.targetPhi + dphi) % Constant.PiTimesTwo
                                targetTheta = OrbitState.clamp model.thetaRange.X model.thetaRange.Y (model.targetTheta + dtheta) }
                elif button = Button.Button4 || button = model.panButton then
                    let up =
                        if button = Button.Button4 then model.view.Up
                        else
                            // view.Right lies in XY already; view.Up is flattened and
                            // renormalised, so that center.Z stays. At a near-horizontal
                            // view its XY part vanishes: ground-forward takes over.
                            let flatXY (v : V3d) =
                                let f = V3d(v.X, v.Y, 0.0)
                                if f.Length > 1e-6 then Some f.Normalized else None
                            flatXY model.view.Up |> Option.orElse (flatXY model.view.Forward) |> Option.defaultValue V3d.Zero
                    let r = max model.radius 0.3
                    OrbitState.withView
                        { model with
                            dragStarts      = MapExt.add id (p, button) model.dragStarts
                            centerAnimation = None
                            center          = model.center + model.view.Right * (float delta.X * -0.001 * r) + up * (float delta.Y * 0.001 * r) }
                else model
            | 2, Some (op, button) ->
                let _, (otherPos, _) = model.dragStarts |> MapExt.toSeq |> Seq.find (fun (k, _) -> k <> id)
                // Two touches on the same pixel would divide by zero → NaN radius
                // that clamp passes through, wedging zoom until the next fly-to.
                let denom = Vec.length (V2d (op - otherPos))
                let scale = if denom > 1e-6 then Vec.length (V2d (p - otherPos)) / denom else 1.0
                let delta = 0.5 * V2d(p - op)
                wake
                    { model with
                        dragStarts   = MapExt.add id (p, button) model.dragStarts
                        targetPhi    = (model.targetPhi + delta.X * -0.005) % Constant.PiTimesTwo
                        targetTheta  = OrbitState.clamp model.thetaRange.X model.thetaRange.Y (model.targetTheta + delta.Y * 0.005)
                        targetRadius = OrbitState.clamp model.radiusRange.X model.radiusRange.Y (model.targetRadius / scale) }
            | _ -> model

        | Rendered ->
            let dphi =
                let a = (model.targetPhi - model.phi) % Constant.PiTimesTwo
                if a < -Constant.Pi then Constant.PiTimesTwo + a
                elif a > Constant.Pi then a - Constant.PiTimesTwo
                else a
            let dtheta  = model.targetTheta  - model.theta
            let dradius = model.targetRadius - model.radius
            let now = time()
            let dt =
                match model.lastRender with
                | Some last -> (now - last).TotalSeconds
                | None      -> 0.0
            let part = if dt > 0.0 then OrbitState.clamp 0.0 1.0 (18.0 * dt) else 0.0
            let model = { model with lastRender = Some now }

            // At rest the view keeps its instance, so that no further frame follows.
            let model =
                if dphi = 0.0 && dtheta = 0.0 && dradius = 0.0 then model
                else
                    let ease (d : float) (target : float) (current : float) = if Fun.IsTiny(d, 1E-4) then target else current + part * d
                    OrbitState.withView
                        { model with
                            phi    = (if Fun.IsTiny(dphi, 1E-4) then model.targetPhi else (model.phi + part * dphi) % Constant.PiTimesTwo)
                            theta  = ease dtheta model.targetTheta model.theta
                            radius = ease dradius model.targetRadius model.radius }

            match model.centerAnimation, model.locationAnimation with
            | Some anim, Some locAnim ->
                let location, center, model =
                    if now < anim.stopTime then Animation.interpolate now locAnim, Animation.interpolate now anim, model
                    else locAnim.stopValue, anim.stopValue, { model with centerAnimation = None; locationAnimation = None }
                let diff  = location - center
                let r     = Vec.Length diff
                let phi   = atan2 diff.Y diff.X
                let theta = asin (diff.Z / r)
                OrbitState.withView { model with center = center; radius = r; targetRadius = r; phi = phi; targetPhi = phi; theta = theta; targetTheta = theta }
            | Some anim, None ->
                if Vec.length (anim.stopValue - model.center) > 0.0 then OrbitState.withView { model with center = Animation.interpolate now anim }
                else { model with centerAnimation = None }
            | None, _ -> model

    let getAttributes (env : Env<OrbitMessage>) =
        att {
            Dom.OnPointerDown((fun e ->
                // The left button belongs to the active tool: the view emits
                // its PointerDown when a left drag is to orbit.
                if e.PointerType = PointerType.Mouse && e.Button <> Button.Left then
                    // Shift, not Ctrl: Ctrl+click is the secondary click on macOS.
                    let btn =
                        if e.Shift then Button.Middle
                        elif e.Button = Button.Middle then Button.Button4
                        else e.Button
                    env.Emit [PointerDown(e.PointerId, btn, e.OffsetPosition)]
            ), pointerCapture = true)
            Dom.OnPointerUp((fun e ->
                if e.PointerType = PointerType.Mouse then env.Emit [PointerUp e.PointerId]
            ), pointerCapture = true)
            Dom.OnPointerMove(fun e ->
                if e.PointerType = PointerType.Mouse then
                    // No button down: a release the control never saw (capture lost) ends the drag here.
                    env.Emit [ (if e.Buttons = Buttons.None then PointerUp e.PointerId else PointerMove(e.PointerId, e.OffsetPosition)) ]
            )
            Dom.OnContextMenu(ignore, preventDefault = true)

            Dom.OnTouchStart((fun e ->
                e.ChangedTouches |> HashMap.toList |> List.map (fun (id, t) ->
                    PointerDown(id, Button.None, t.OffsetPosition)
                ) |> env.Emit
            ), preventDefault = true)
            Dom.OnTouchMove((fun e ->
                e.ChangedTouches |> HashMap.toList |> List.map (fun (id, t) ->
                    PointerMove(id, t.OffsetPosition)
                ) |> env.Emit
            ), preventDefault = true)
            Dom.OnTouchCancel((fun e ->
                e.ChangedTouches |> HashMap.toList |> List.map (fun (id, t) ->
                    PointerUp id
                ) |> env.Emit
            ), preventDefault = true)
            Dom.OnTouchEnd((fun e ->
                e.ChangedTouches |> HashMap.toList |> List.map (fun (id, t) ->
                    PointerUp id
                ) |> env.Emit
            ), preventDefault = true)
        }
