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
    | SetDimmings of Map<string, float>
    | Suggested of Suggestion
    // The state of a scenario; the view settings stay.
    | Restore of SceneState
    | AddBox of x0 : float * y0 : float
    | MoveBox of id : string * x0 : float * y0 : float
    | RotateBox of id : string
    | DeleteBox of id : string
    | SetBoxFaceZone of id : string * slot : int * zone : int
    | SetReflectance of Reflectance
    | AddZone of name : string * target : float
    | EditZone of id : string * name : string * target : float
    | DeleteZone of id : string
    // Room face slot, hit point, zone index (-1 erases); the radius is the brush radius of the view settings.
    | PaintDisc of slot : int * hit : V3 * zone : int
    | FillFace of slot : int * zone : int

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
    | SetBrushRadius of float
    | SetProbeRadius of float
    | SetReferenceLevel of float
    | SetHover of HoverTarget

    | SetTool of Tool
    | SetActiveLightType of string
    | SetActiveBoxKind of string
    | SetActiveZone of string option
    | SetZoneForm of ZoneForm
    // Name and target of the open zone form.
    | SubmitZone of name : string * target : float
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

    | SetRegion of Region option
    // A step of a probe drag; ToolUp ends it.
    | DragRegion of Region
    | SetLinkHover of string option
    | ExplainArrived of generation : int * Result<OccluderShare[] * Suggestion[] option, string>
    | JointMapArrived of generation : int * boxId : string * Result<float32[], string>
    | PreviewWithout of boxId : string
    // Rows of the Suggestions tab: list 1 or 2, row index.
    | HoverSuggestion of (int * int) option
    | PreviewSuggestion of list : int * row : int
    // Commits the edit of the row; a row without an edit selects its light.
    | ApplySuggestion of list : int * row : int
    | PreviewColumnsArrived of generation : int * Result<int * (string * Columns)[], string>
    | ApplyPreview
    | CancelPreview

    | SetUnit of PowerUnit
    | RunOptimize of zoneCosts : bool
    | OptimizeArrived of zoneCosts : bool * scene : SceneState * Result<OptAnswer, string>

    | Snapshot
    | RenameScenario of id : string * name : string
    | RestoreScenario of id : string
    | SetReference of id : string option
    | ReferenceArrived of generation : int * id : string * scene : SceneState * Result<int * (string * Columns)[], string>
    | DeleteScenario of id : string
    | HighlightScenario of id : string option

    | OpenSaveDialog
    | OpenLoadDialog
    | CloseFileDialog
    | SetSaveName of string
    | SavesListed of Result<string[], string>
    // Under the name of the open save dialog.
    | SaveFile
    | Saved of name : string * Result<unit, string>
    | LoadFile of name : string
    | FileLoaded of name : string * Result<string, string>

    | SetHelp of bool
    | RunSelfTest
    | SelfTestArrived of Result<string, string>
    | ExportLog
    | LogExported of Result<string, string>

    | BenchStep of int
