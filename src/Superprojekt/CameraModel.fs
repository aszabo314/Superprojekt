namespace Superprojekt

open Aardvark.Base
open Adaptify
open Aardvark.Rendering
open Aardvark.Dom

type Animation = { startTime : MicroTime; stopTime : MicroTime; startValue : V3d; stopValue : V3d }

module Animation =

    let interpolate (now : MicroTime) (x : Animation) : V3d =
        let t = (now - x.startTime) / (x.stopTime - x.startTime)
        if t < 0.0 then x.startValue
        elif t > 1.0 then x.stopValue
        else x.startValue + (x.stopValue - x.startValue) * (tanh (t * 7.0 - 3.5) * 0.5 + 0.5)

[<ModelType>]
type OrbitState =
    {
        center  : V3d
        phi     : float
        theta   : float
        radius  : float

        centerAnimation   : Option<Animation>
        locationAnimation : Option<Animation>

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
    }
