namespace Superprojekt

open Superprojekt
open Lightsim

type Message =
    | CameraMessage of OrbitMessage
    | CameraHome
    | CameraTop
    | CameraFocus
    | ShowToast of string
    | ClearToast

    | Start
    | LoadPreset of string
    | ColumnsArrived of generation : int * startMs : float * Result<int * (string * Columns)[], string>

    | SetMode of int
    | SetExposure of float
    | SetShowZones of bool
    | SetLegend of mode : int * Legend
    | ResetLegend of mode : int
    | RejectLegendInput
    | SetLegendEditor of bool

    | SetHover of HoverTarget

    | BenchStep of int
