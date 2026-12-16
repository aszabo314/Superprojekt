namespace Superprojekt

open FSharp.Data.Adaptive
open Aardvark.Base
open FSharp.Data.Adaptive // re-open after Aardvark.Base so HashSet resolves to the adaptive one
open Adaptify
open Aardvark.Dom

type RenderingMode =
    | Textured
    | Shaded
    | SlopeColor

// The intrinsic per-fragment false-colour channels of the mesh shader.
type HeatmapMode =
    | HeatOff
    // Incidence angle of the sensor ray (grazing = worst).
    | HeatIncidence
    // Range from the mesh's sensor station.
    | HeatRange
    // Triangle shape quality (thin/degenerate = low).
    | HeatShape

module DatasetScale =
    let forMesh (scales : Map<string, float>) (meshName : string) =
        let i = meshName.IndexOf '/'
        let ds = if i >= 0 then meshName.[.. i - 1] else meshName
        Map.tryFind ds scales |> Option.defaultValue 1.0

    let active (activeDataset : string option) (scales : Map<string, float>) =
        activeDataset |> Option.bind (fun d -> Map.tryFind d scales) |> Option.defaultValue 1.0

// The dataset transform: metric world ⇄ render space (centroid-recentred, then
// dataset-scaled). A similarity without rotation, fixed per dataset.
module RenderSpace =
    let ofWorld (commonCentroid : V3d) (datasetScale : float) (world : V3d) =
        (world - commonCentroid) * datasetScale

    let toWorld (commonCentroid : V3d) (datasetScale : float) (render : V3d) =
        render / datasetScale + commonCentroid

    let length (datasetScale : float) (metricLength : float) = metricLength * datasetScale

// Conjugates a rigid transform between metric world and render space.
module RigidTransform =
    let worldToRender (scale : float) (cc : V3d) (worldT : Trafo3d) =
        Trafo3d.Scale(1.0 / scale)
        * Trafo3d.Translation(cc)
        * worldT
        * Trafo3d.Translation(-cc)
        * Trafo3d.Scale(scale)

    let renderToWorld (scale : float) (cc : V3d) (renderT : Trafo3d) =
        Trafo3d.Translation(-cc)
        * Trafo3d.Scale(scale)
        * renderT
        * Trafo3d.Scale(1.0 / scale)
        * Trafo3d.Translation(cc)

// A tile's top-down camera: Centre = the look-at point (render space), Radius =
// the eye height above it. Absent from the map = the default bounds framing.
type TileCam = { Centre : V3d; Radius : float }

// The ONE shown/clickable rule: every consumer (the render's MeshActive, the
// raycast candidate sets, the outline masks) goes through it.
module MeshVisibility =
    // A hover preview REPLACES the lock: intersecting the two would show nothing.
    let effectiveIsolate (hover : string option) (lock : string option) =
        match hover with
        | Some _ -> hover
        | None -> lock

    let shown (hidden : Set<string>) (isolate : string option) (name : string) =
        (match isolate with Some m -> name = m | None -> true)
        && not (Set.contains name hidden)

[<ModelType>]
type Model =
    {
        Camera         : OrbitState
        TileCams       : Map<string, TileCam>
        // The world direction that reads as screen-up in every tile, as a CCW
        // angle from north-up (+Y).
        TileRotation   : float
        MeshOrder      : HashMap<string,int>
        MeshNames      : IndexList<string>
        MeshesLoaded   : HashSet<string>
        CommonCentroid : V3d

        Datasets         : string list
        // False until the server's dataset list has landed — tells an empty
        // server from a pending fetch.
        DatasetsFetched  : bool
        ActiveDataset    : string option
        // Render-space scale per dataset name (absent = 1): a dataset spanning
        // kilometres needs < 1 to stay inside float32 and the fixed frustum.
        DatasetScales    : Map<string, float>
        DatasetCentroids : Map<string, V3d>
        // Measured sensor stations (*sensor.txt, metric world) — only meshes
        // that have one.
        DatasetSensors   : Map<string, V3d>

        GhostSilhouette      : bool
        GhostOpacity         : float
        ShadingStrength      : float
        SlopeThresholdDeg    : float
        // How strongly the non-isolated meshes darken while a tile isolation
        // (lock or hover preview) is in effect.
        IsoDimStrength       : float

        SceneBounds    : Box3d
        MeshBounds     : Map<string, Box3d>

        // Rigid per-mesh pose in render space; absent = identity (as loaded).
        MeshPoses      : Map<string, Trafo3d>

        Toast          : string option

        MeshHeatmap    : Map<string, HeatmapMode>
        // Tile-strip isolation: the clicked lock + the transient hover preview.
        TileIsolate      : string option
        TileIsolateHover : string option
        // Fragments below this shape quality are discarded in the Shape heatmap.
        ShapeThreshold : float
        HiddenMeshes   : Set<string>

        RenderingMode   : RenderingMode
        GearPopoverOpen : bool
        MeshMenuOpen    : bool

        OutlineThreshold : float
        OutlineWidthPx   : float
        IsolineBands     : float
        IsolineOpacity   : float

        // The cut plane sits at this fraction of the eye→orbit-centre distance,
        // ⊥ the view direction; 0 = off.
        NearCutFrac      : float
        // Off sits at the slider's RIGHT end (≥ 2.495): a small fraction cuts
        // almost everything, so "off" cannot be the 0 end like the near cut.
        FarCutFrac       : float
    }

// A mesh's pose in both spaces. Server queries convert in with
// poseWorld.Backward (metric world → the mesh's server frame) and out with
// .Forward.
module ModelTransforms =
    let poseRender (model : Model) (mesh : string) =
        Map.tryFind mesh model.MeshPoses |> Option.defaultValue Trafo3d.Identity

    let poseWorld (model : Model) (mesh : string) =
        RigidTransform.renderToWorld
            (DatasetScale.forMesh model.DatasetScales mesh) model.CommonCentroid (poseRender model mesh)

    // The measured station when the dataset provides one, else the mesh origin
    // (whose world coordinate is the *centroid.txt value).
    let sensorWorld (model : Model) (mesh : string) =
        match Map.tryFind mesh model.DatasetSensors with
        | Some s -> s
        | None -> Map.tryFind mesh model.DatasetCentroids |> Option.defaultValue model.CommonCentroid

    let sensorRender (model : Model) (mesh : string) =
        RenderSpace.ofWorld model.CommonCentroid (DatasetScale.forMesh model.DatasetScales mesh)
            (sensorWorld model mesh)

    // The coordinate cross's anchor and the camera's resting target.
    let firstSensorRender (model : Model) =
        match model.MeshNames |> IndexList.toList with
        | first :: _ -> sensorRender model first
        | [] -> V3d.Zero

module Model =
    let initial =
        {
            Camera         = OrbitState.create V3d.Zero 1.0 0.3 3.0 Button.Left Button.Middle
            TileCams       = Map.empty
            TileRotation   = 0.0
            MeshOrder      = HashMap.empty
            MeshNames      = IndexList.empty
            MeshesLoaded   = HashSet.empty
            CommonCentroid = V3d.Zero
            Datasets         = []
            DatasetsFetched  = false
            ActiveDataset    = None
            DatasetScales    = Map.empty
            DatasetCentroids = Map.empty
            DatasetSensors   = Map.empty
            GhostSilhouette     = true
            GhostOpacity        = 0.12
            ShadingStrength     = 0.15
            SlopeThresholdDeg   = 15.0
            IsoDimStrength      = 0.65
            SceneBounds    = Box3d.Invalid
            MeshBounds     = Map.empty
            MeshPoses      = Map.empty
            Toast          = None
            MeshHeatmap    = Map.empty
            TileIsolate      = None
            TileIsolateHover = None
            ShapeThreshold = 0.0
            HiddenMeshes   = Set.empty
            RenderingMode   = Textured
            GearPopoverOpen = false
            MeshMenuOpen    = false
            OutlineThreshold = 0.004
            OutlineWidthPx   = 3.0
            IsolineBands     = 700.0
            IsolineOpacity   = 0.45
            NearCutFrac      = 0.0
            FarCutFrac       = 2.5
        }
