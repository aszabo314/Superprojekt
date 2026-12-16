namespace Superprojekt

open FSharp.Data.Adaptive
open Aardvark.Base
open FSharp.Data.Adaptive // re-open after Aardvark.Base so HashSet resolves to the adaptive one
open Adaptify
open Aardvark.Dom

[<ModelType>]
type Model =
    {
        Camera : OrbitState
        Toast  : string option
    }

module Model =
    let initial =
        {
            Camera = OrbitState.create V3d.Zero 1.0 0.3 3.0 Button.Left Button.Middle
            Toast  = None
        }
