namespace Superprojekt

open Aardvark.Base
open Superprojekt

type Message =
    | CameraMessage      of OrbitMessage
    | SetTileCam         of mesh : string * TileCam
    | SetTileRotation    of float

    | DatasetsLoaded     of string[]
    | SetActiveDataset   of string
    | CentroidsLoaded    of (string * V3d)[]
    | SensorsLoaded      of (string * V3d)[]
    | SceneBoundsLoaded  of (string * Box3d)[]
    | LoadFinished       of string
    | SetMeshPose        of mesh : string * render : Trafo3d

    | SetRenderingMode of RenderingMode
    | ToggleGhostSilhouette
    | SetGhostOpacity of float
    | SetShadingStrength of float
    | SetSlopeThresholdDeg of float
    | SetOutlineThreshold of float
    | SetOutlineWidth of float
    | SetIsolineBands of float
    | SetIsolineOpacity of float
    | SetIsoDimStrength of float
    | SetNearCut of float
    | SetFarCut of float

    | SetMeshHeatmap of mesh : string * HeatmapMode
    | SetShapeThreshold of float
    | ToggleMeshHidden of string
    | SetTileIsolateHover of string option
    | ToggleTileIsolate of string

    | ToggleGearPopover
    | ToggleMeshMenu
    | ShowToast of string
    | ClearToast
