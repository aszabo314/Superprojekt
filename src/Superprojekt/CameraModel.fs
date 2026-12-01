namespace Superprojekt

open Aardvark.Base
open Adaptify
open Aardvark.Rendering
open Aardvark.Dom

[<RequireQualifiedAccess>]
type AnimationKind =
    | Exp
    | Tanh

type Animation<'a> =
    {
        kind        : AnimationKind
        startTime   : MicroTime
        stopTime    : MicroTime
        startValue  : 'a
        stopValue   : 'a
    }

module Animation =

    let getParameter (k : AnimationKind) (t : float) =
        match k with
        | AnimationKind.Exp  -> 1.0 - exp(-8.0 * t)
        | AnimationKind.Tanh -> tanh(t * 7.0 - 3.5) * 0.5 + 0.5

    let interpolate (now : MicroTime) (x : Animation<V3d>) : V3d =
        let t = (now - x.startTime) / (x.stopTime - x.startTime)
        if t < 0.0 then x.startValue
        elif t > 1.0 then x.stopValue
        else x.startValue + (x.stopValue - x.startValue) * getParameter x.kind t

// One camera-path keyframe: an orbit pose (render space) plus what is hidden
// from this key on (the mesh set, the pin marks, the correspondence points).
// Seconds/Turns/Hold/Fade describe the segment ARRIVING here: its duration,
// extra full orbits around the centre (signed), whether the camera comes to
// rest at this key, and the seconds before arrival over which meshes
// changing visibility dissolve.
type CamKey =
    {
        Center  : V3d
        Phi     : float
        Theta   : float
        Radius  : float
        Hidden  : Set<string>
        PinsHidden   : bool
        PointsHidden : bool
        // Individually hidden pin parts: (ScanPinId guid — the type lives
        // later in compile order — , part), part 0 = the pin's own marks,
        // 1 / 2 = its correspondence point A / B.
        HiddenPins   : Set<System.Guid * int>
        Seconds : float
        Turns   : int
        Hold    : bool
        Fade    : float
    }

module CamPath =

    let private segSeconds (k : CamKey) = max 0.05 k.Seconds

    let total (keys : CamKey list) =
        match keys with
        | [] -> 0.0
        | _ :: rest -> rest |> List.sumBy segSeconds

    // The pose at path time t (seconds). Cubic Hermite per channel over
    // (centre, UNWRAPPED phi, theta, log radius): tangents are zero at Hold
    // keys and both path ends, else the non-uniform Catmull-Rom difference —
    // so a non-hold key is passed through without stopping. Meshes whose
    // visibility differs between the segment's two keys dissolve over the
    // arriving key's last Fade seconds: the second result is their opacity,
    // and the returned Hidden excludes them while they blend. The pin / point
    // flags have no opacity — they switch at the dissolve's midpoint.
    let eval (keys : CamKey list) (t : float) : (CamKey * Map<string, float>) option =
        match keys with
        | [] -> None
        | [k] -> Some (k, Map.empty)
        | _ ->
            let ks = List.toArray keys
            let n = ks.Length
            let times : float[] = Array.zeroCreate n
            let phis : float[] = Array.zeroCreate n
            phis.[0] <- ks.[0].Phi
            for i in 1 .. n - 1 do
                times.[i] <- times.[i - 1] + segSeconds ks.[i]
                let d = (ks.[i].Phi - ks.[i - 1].Phi) % Constant.PiTimesTwo
                let d =
                    if d > Constant.Pi then d - Constant.PiTimesTwo
                    elif d < -Constant.Pi then d + Constant.PiTimesTwo
                    else d
                phis.[i] <- phis.[i - 1] + d + Constant.PiTimesTwo * float ks.[i].Turns
            if t >= times.[n - 1] then Some (ks.[n - 1], Map.empty)
            else
                let t = max 0.0 t
                let mutable i = 0
                while i < n - 2 && times.[i + 1] <= t do i <- i + 1
                let i = i
                let d = times.[i + 1] - times.[i]
                let s = (t - times.[i]) / d
                let s2 = s * s
                let s3 = s2 * s
                let tangent (f : int -> float) (j : int) =
                    if j = 0 || j = n - 1 || ks.[j].Hold then 0.0
                    else (f (j + 1) - f (j - 1)) / (times.[j + 1] - times.[j - 1])
                let herm (f : int -> float) =
                    (2.0 * s3 - 3.0 * s2 + 1.0) * f i
                    + (s3 - 2.0 * s2 + s) * d * tangent f i
                    + (3.0 * s2 - 2.0 * s3) * f (i + 1)
                    + (s3 - s2) * d * tangent f (i + 1)
                let cur = ks.[i]
                let next = ks.[i + 1]
                let fade = min d (max 0.0 next.Fade)
                let u =
                    if fade <= 1e-6 then 0.0
                    else
                        let x = min 1.0 (max 0.0 ((t - (times.[i + 1] - fade)) / fade))
                        x * x * (3.0 - 2.0 * x)
                let fadingIn = Set.difference cur.Hidden next.Hidden
                let fadingOut = Set.difference next.Hidden cur.Hidden
                let opacities =
                    if u <= 0.0 then Map.empty
                    else
                        Seq.append (fadingIn |> Seq.map (fun m -> m, u)) (fadingOut |> Seq.map (fun m -> m, 1.0 - u))
                        |> Map.ofSeq
                let pose =
                    { cur with
                        Center = V3d(herm (fun j -> ks.[j].Center.X), herm (fun j -> ks.[j].Center.Y), herm (fun j -> ks.[j].Center.Z))
                        Phi    = herm (fun j -> phis.[j])
                        Theta  = herm (fun j -> ks.[j].Theta)
                        Radius = exp (herm (fun j -> log ks.[j].Radius))
                        Hidden = (if u <= 0.0 then cur.Hidden else Set.difference cur.Hidden fadingIn)
                        PinsHidden   = (if u >= 0.5 then next.PinsHidden else cur.PinsHidden)
                        PointsHidden = (if u >= 0.5 then next.PointsHidden else cur.PointsHidden)
                        HiddenPins   = (if u >= 0.5 then next.HiddenPins else cur.HiddenPins) }
                Some (pose, opacities)

[<ModelType>]
type OrbitState =
    {
        sky     : V3d
        center  : V3d
        phi     : float
        theta   : float
        radius  : float

        centerAnimation   : Option<Animation<V3d>>
        locationAnimation : Option<Animation<V3d>>

        targetPhi    : float
        targetTheta  : float
        targetRadius : float

        [<NonAdaptive>]
        rotateButton : Button
        [<NonAdaptive>]
        panButton : Button

        dragStarts : MapExt<int, V2i * Button>

        [<NonAdaptive>]
        lastRender : Option<MicroTime>

        view : CameraView

        radiusRange : V2d
        thetaRange  : V2d
        speed       : float
    }
