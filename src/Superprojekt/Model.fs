namespace Superprojekt

open FSharp.Data.Adaptive
open Aardvark.Base
open FSharp.Data.Adaptive // re-open after Aardvark.Base so HashSet resolves to the adaptive one
open Adaptify
open Aardvark.Dom
open Lightsim

// Adaptify keeps a record-typed field in a cval, and a cval compares old and
// new value structurally on every model update. Payload records are therefore
// reference types by equality as well: one pointer comparison instead of a walk
// over every array.

// One quad per face (Layout.faceQuads). Count = number of indices to draw.
[<ReferenceEquality>]
type SurfaceGeo = { Positions : float32[]; Coords : float32[]; Grids : float32[]; Indices : int[]; Count : int }

// Colors: one packed float per vertex, r + 256 g + 65536 b in bytes.
[<ReferenceEquality>]
type MarkerGeo = { Positions : float32[]; Colors : float32[]; Indices : int[]; Count : int }

type HoverTarget =
    | NoHover
    | TexelHover of int
    | LightHover of string

type Tool =
    | SelectTool
    | LightTool
    | BoxTool
    | PaintTool
    | ProbeTool

type Selection =
    | NoSelection
    | LightSel of string
    | BoxSel of string

// Pending placement (light tool, box tool), the candidate of a box drag, or
// the brush / probe circle on a face (index into the layout faces).
type Ghost =
    | NoGhost
    | LightGhost of mount : int
    | BoxGhost of x0 : float * y0 : float * size : V3 * valid : bool
    | RingGhost of face : int * centre : V3 * radius : float
    // A light as a suggestion would place it, or the light a suggestion names.
    | LightOutline of Light

// The inline form of the zone list.
type ZoneForm =
    | NoZoneForm
    | NewZoneForm
    | EditZoneForm of id : string

type RightTab =
    | PropertiesTab
    | ExplainTab
    | CostTab
    | SuggestionsTab
    | ScenariosTab

// The dialog of the top bar buttons Save and Load.
type FileDialog =
    | NoFileDialog
    | SaveDialog of name : string
    // None while the list of stored files is on its way.
    | LoadDialog of files : string[] option

type PropsVM =
    | NoProps
    | LightProps of LightPropsVM
    | BoxProps of BoxPropsVM

// What the reducer keeps between messages to recompute only what changed.
[<ReferenceEquality>]
type Derived =
    { Cols : Columns[]            // aligned with Lights
      Lights : Light[]
      Stats : ColStats
      Fields : Fields
      FieldScene : SceneState     // scene of the last fields computation
      ColorScene : SceneState     // scene of the last colour computation
      ColorLight : string option  // light whose contribution the colours show (V7)
      ColorTints : (int * float)[]
      ColorJoint : float32[]      // joint map in the colours (V8), empty = none
      Layout : Layout             // layout of SurfaceGeo and EdgeLines
      RegionTexels : int[] }      // texels of the probe region as the colours highlight them, empty without one

// A temporary scene with one edit applied, shown instead of the scene once
// its columns have arrived.
[<ReferenceEquality>]
type Preview =
    { Label : string
      // The edit as Apply commits it; an edit that Edit.fs refuses can be looked at only.
      Apply : SceneState -> Result<SceneState, string>
      // Box the temporary scene lacks: its texels have no counterpart in the
      // gain comparison, and its sole value is the prediction once known.
      RemovedBox : string option
      PredictedLabel : string
      Scene : SceneState
      Sim : ClientSim option
      // What was derived from the scene itself, from the first picture of the
      // preview on; its region texels follow the region.
      Base : Derived option
      // Gain of E on the region in lx: the prediction, and the difference of
      // the two simulations.
      Predicted : float option
      Simulated : float option }

type PreviewVM =
    { Label : string; PredictedLabel : string; Predicted : string; Simulated : string; CanApply : bool; Ready : bool }

[<ModelType>]
type Model =
    {
        Camera : OrbitState
        Toast  : string option

        Scene : SceneState
        // Mirrors of Scene.View, so that the GUI does not depend on the whole scene.
        ViewSettings : ViewSettings
        Legend : LegendInfo

        Reflectance : Reflectance
        Zones : Zone[]

        // Megabytes of columns: non-adaptive, so that no cval ever compares it.
        [<NonAdaptive>]
        Sim  : ClientSim option
        // Per light id: the light (type, mounting point, yaw) its columns in Sim were computed for.
        [<NonAdaptive>]
        ColLights : Map<string, Light>
        Busy : bool
        Hover : HoverVM option

        [<NonAdaptive>]
        History : History
        CanUndo : bool
        CanRedo : bool
        // Scene before the first step of an uncommitted live edit (light drag, slider drag).
        [<NonAdaptive>]
        Pending : SceneState option

        Tool : Tool
        ActiveLightType : string
        ActiveBoxKind   : string
        // Zone id.
        ActiveZone : string option
        ZoneForm : ZoneForm
        // Bumped whenever the form opens, so that its inputs take their start values again.
        ZoneFormRev : int
        Selection : Selection
        [<NonAdaptive>]
        Ghost : Ghost
        RightTab : RightTab
        Props : PropsVM

        // Region of the probe tool; None = the Explain tab looks at all texels with a deficit.
        [<NonAdaptive>]
        Region : Region option
        // Between the press and the release of the probe tool.
        [<NonAdaptive>]
        RegionDrag : bool
        // None while the Explain tab is closed.
        ExplainVM : ExplainVM option
        // Occluder shares of the server for the current scene and region; None = not yet answered.
        [<NonAdaptive>]
        ExplainOcc : OccluderShare[] option
        // Light whose row of the Explain tab is under the pointer.
        [<NonAdaptive>]
        LinkHover : string option
        // Joint map of a box (V8) for the current scene.
        [<NonAdaptive>]
        JointMap : (string * float32[]) option
        [<NonAdaptive>]
        Preview : Preview option
        PreviewVM : PreviewVM option

        // Edits that fix the deficit of the region, from the server, for the
        // current scene and region; None = not asked for or not yet answered.
        [<NonAdaptive>]
        SuggestList1 : Suggestion[] option
        // List 2 as the Suggestions tab shows it: its row buttons refer to it by index.
        [<NonAdaptive>]
        SuggestList2 : Suggestion[]
        // None while the Suggestions tab is closed.
        SuggestVM : SuggestVM option

        [<NonAdaptive>]
        Scenarios : Scenario[]
        // Number of the next snapshot.
        [<NonAdaptive>]
        ScenarioCounter : int
        [<NonAdaptive>]
        ReferenceId : string option
        // E of the reference scenario per face key with its grid size;
        // None = no reference, or its simulation has not arrived yet.
        [<NonAdaptive>]
        ReferenceE : ReferenceE option
        // None while the Scenarios tab is closed.
        ScenarioVM : ScenarioVM option
        ScenarioRows : int
        // Scenario whose dot was clicked.
        ScenarioHighlight : string option
        FileDialog : FileDialog
        HelpOpen : bool
        SelfTestText : string
        // File name the server gave the exported session log.
        LogFile : string

        // None while the Cost tab is closed.
        CostVM : CostVM option
        // Row counts of the Cost and Suggestions tables: their rows are built
        // once per count and only their texts follow the view model.
        CostZoneRows : int
        CostLightRows : int
        SuggestRows1 : int
        SuggestRows2 : int
        // Counterfactual cost in W by zone id, for the current scene; None = not computed.
        [<NonAdaptive>]
        ZoneCosts : Map<string, float> option
        // The last optimizer run, as long as the scene is the one it produced.
        [<NonAdaptive>]
        OptResult : OptResult option
        OptLine : string
        Optimizing : bool

        SurfaceGeo    : SurfaceGeo
        SurfaceTexels : float32[]
        SurfaceFaces  : float32[]
        SurfaceStyle  : SurfaceStyle
        MarkerGeo     : MarkerGeo
        EdgeLines     : (V3d * V3d * V4d * float)[]
        MarkerLines   : (V3d * V3d * V4d * float)[]
        MountLines    : (V3d * V3d * V4d * float)[]
        // Ink under-strokes (drawn first) and cores (drawn above them) of selection and ghosts.
        OverlayLines  : (V3d * V3d * V4d * float)[]
        OverlayCores  : (V3d * V3d * V4d * float)[]

        StatusVM    : StatusVM
        RecomputeMs : float

        LegendEditorOpen : bool
        // Bumped when text inputs must take their model values again: a
        // rejected input, a dialog that opens.
        LegendRev : int

        // bench=1 result in ms: median to the frame, median of the recompute alone.
        Bench : (string * string) option

        [<NonAdaptive>]
        GeoKey : string
        [<NonAdaptive>]
        SimGeoKey : string
        [<NonAdaptive>]
        Derived : Derived option
        [<NonAdaptive>]
        HoverTarget : HoverTarget
    }

module Model =
    let initial =
        let scene = Presets.office ()
        {
            Camera = OrbitState.create V3d.Zero 1.0 0.3 3.0 Button.Left Button.Middle
            Toast  = None

            Scene = scene
            ViewSettings = scene.View
            Legend = Display.legendInfo scene

            Reflectance = scene.Room.Reflectance
            Zones = scene.Zones

            Sim  = None
            ColLights = Map.empty
            Busy = false
            Hover = None

            History = History.empty
            CanUndo = false
            CanRedo = false
            Pending = None

            Tool = SelectTool
            ActiveLightType = "PANEL"
            ActiveBoxKind   = "desk"
            ActiveZone = None
            ZoneForm = NoZoneForm
            ZoneFormRev = 0
            Selection = NoSelection
            Ghost = NoGhost
            RightTab = PropertiesTab
            Props = NoProps

            Region = None
            RegionDrag = false
            ExplainVM = None
            ExplainOcc = None
            LinkHover = None
            JointMap = None
            Preview = None
            PreviewVM = None

            SuggestList1 = None
            SuggestList2 = [||]
            SuggestVM = None

            Scenarios = [||]
            ScenarioCounter = 1
            ReferenceId = None
            ReferenceE = None
            ScenarioVM = None
            ScenarioRows = 0
            ScenarioHighlight = None
            FileDialog = NoFileDialog
            HelpOpen = false
            SelfTestText = ""
            LogFile = ""

            CostVM = None
            CostZoneRows = 0
            CostLightRows = 0
            SuggestRows1 = 0
            SuggestRows2 = 0
            ZoneCosts = None
            OptResult = None
            OptLine = ""
            Optimizing = false

            // Never zero-length: the backend rejects empty buffers.
            SurfaceGeo    = { Positions = Array.zeroCreate 3; Coords = Array.zeroCreate 2; Grids = Array.zeroCreate 3; Indices = [| 0 |]; Count = 0 }
            SurfaceTexels = Array.zeroCreate 4
            SurfaceFaces  = Array.zeroCreate 4
            SurfaceStyle  = { Kind = 0; Bands = 0; Stops = [||] }
            MarkerGeo     = { Positions = Array.zeroCreate 3; Colors = [| 0.0f |]; Indices = [| 0 |]; Count = 0 }
            EdgeLines     = [||]
            MarkerLines   = [||]
            MountLines    = [||]
            OverlayLines  = [||]
            OverlayCores  = [||]

            StatusVM    = { Power = ""; Fulfilment = ""; Lights = ""; Investment = ""; Scenario = "" }
            RecomputeMs = 0.0

            LegendEditorOpen = false
            LegendRev = 0

            Bench = None

            GeoKey = ""
            SimGeoKey = ""
            Derived = None
            HoverTarget = NoHover
        }
