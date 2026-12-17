namespace Superprojekt

open Superprojekt
open Lightsim

type EditOp =
    | AddLight of mount : int
    | MoveLight of id : string * mount : int
    | DeleteLight of id : string
    | SetLightType of id : string * typeKey : string
    | ToggleYaw of id : string
    | ToggleLock of id : string
    | SetDimming of id : string * d : float
    | AllTo100
    | AddBox of x0 : float * y0 : float
    | MoveBox of id : string * x0 : float * y0 : float
    | RotateBox of id : string
    | DeleteBox of id : string
    | SetBoxTopZone of id : string * zone : int
    | SetReflectance of Reflectance

// Keys that act on the selection.
type SelectionAction =
    | DeleteSelected
    | RotateSelected
    | LockSelected
    | DimSelected of delta : float

type Message =
    | CameraMessage of OrbitMessage
    | CameraHome
    | CameraTop
    | CameraFocus
    | ShowToast of string
    | ClearToast

    | Start
    | LoadPreset of string
    | ColumnsArrived of generation : int * startMs : float * scene : SceneState * Result<int * (string * Columns)[], string>
    | LightColumnsArrived of generation : int * light : Light * Result<int * (string * Columns)[], string>

    | SetMode of int
    | SetExposure of float
    | SetShowZones of bool
    | SetLegend of mode : int * Legend
    | ResetLegend of mode : int
    | RejectLegendInput
    | SetLegendEditor of bool

    | SetShowMounts of bool
    | SetHover of HoverTarget

    | SetTool of Tool
    | SetActiveLightType of string
    | SetActiveBoxKind of string
    | SetRightTab of RightTab
    | Select of Selection
    | SetGhost of Ghost
    // One undo step.
    | Commit of EditOp
    // A step of an uncommitted edit (drag, slider); CommitLive closes it as one undo step.
    | Live of EditOp
    | CommitLive
    // Left button released after a tool drag.
    | ToolUp
    | OnSelection of SelectionAction
    | Undo
    | Redo
    | ScriptEnd

    | BenchStep of int
