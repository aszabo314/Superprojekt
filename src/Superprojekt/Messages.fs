namespace Superprojekt

open Superprojekt

type Message =
    | CameraMessage of OrbitMessage
    | ShowToast of string
    | ClearToast
