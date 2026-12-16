namespace Superprojekt

open Aardvark.Base
open Aardworx.WebAssembly
open FSharp.Data.Adaptive
open Aardvark.Dom
open Superprojekt
open UpdateHelpers

module Update =

    let update (env : Env<Message>) (model : Model) (msg : Message) =
        match msg with
        | CameraMessage msg ->
            { model with Camera = OrbitController.update (Env.map CameraMessage env) model.Camera msg }
        | SetTileCam(mesh, cam) ->
            let cam = { cam with Radius = clamp 0.05 100000.0 cam.Radius }
            { model with TileCams = Map.add mesh cam model.TileCams }
        | SetTileRotation r ->
            let r = atan2 (sin r) (cos r)
            if model.TileRotation = r then model else { model with TileRotation = r }

        | DatasetsLoaded datasets ->
            { model with Datasets = datasets |> Array.toList; DatasetsFetched = true }
        | SetActiveDataset dataset ->
            if model.ActiveDataset = Some dataset then model
            else
                { model with
                    ActiveDataset = Some dataset
                    HiddenMeshes = Set.empty
                    MeshBounds = Map.empty
                    MeshPoses = Map.empty
                    MeshHeatmap = Map.empty
                    TileIsolate = None
                    TileIsolateHover = None
                    TileCams = Map.empty
                    TileRotation = 0.0
                    Toast = None }
        | CentroidsLoaded centroids ->
            let common  = if centroids.Length > 0 then centroids |> Array.averageBy snd else V3d.Zero
            let names   = centroids |> Array.map fst |> IndexList.ofArray
            let indices = centroids |> Array.mapi (fun i (n,_) -> n,i) |> HashMap.ofArray
            { model with
                MeshNames        = names
                CommonCentroid   = common
                MeshOrder        = indices
                MeshesLoaded     = HashSet.empty
                SceneBounds      = Box3d.Invalid
                MeshPoses        = Map.empty
                DatasetCentroids = Map.ofArray centroids
                DatasetSensors   = Map.empty }
        | SensorsLoaded sensors ->
            { model with DatasetSensors = Map.ofArray sensors }
        | SceneBoundsLoaded bboxes ->
            if bboxes.Length = 0 then model
            else
                let union =
                    bboxes |> Array.fold (fun (acc : Box3d) (_, b) -> acc.ExtendedBy b) Box3d.Invalid
                let padded = Box3d(union.Min - V3d.III, union.Max + V3d.III)
                let perMesh = bboxes |> Array.fold (fun m (n, b) -> Map.add n b m) Map.empty
                let m = { model with SceneBounds = padded; MeshBounds = perMesh }
                // The last load step (the centroids are in): rest the camera on
                // the first mesh's sensor, framed to that mesh's own bounds.
                let center, radius =
                    match m.MeshNames |> IndexList.tryFirst |> Option.bind (fun r -> Map.tryFind r perMesh |> Option.map (fun b -> r, b)) with
                    | Some (r, b) ->
                        let scale = DatasetScale.forMesh m.DatasetScales r
                        ModelTransforms.sensorRender m r, max 1.0 (b.Size.Length * scale * 0.6)
                    | None ->
                        ModelTransforms.firstSensorRender m, max 1.0 (padded.Size.Length * 0.6)
                env.Emit [CameraMessage (OrbitMessage.SetTargetCenter(AnimationKind.Tanh, center))
                          CameraMessage (OrbitMessage.SetTargetRadius(radius))]
                m
        | LoadFinished name ->
            // Cached-mesh revisits re-emit completions — only a FIRST landing
            // may append the marker (precompile.js waits for it).
            let wasNew = not (HashSet.contains name model.MeshesLoaded)
            let model = { model with MeshesLoaded = HashSet.add name model.MeshesLoaded }
            let missing = HashSet.difference (HashSet.ofSeq model.MeshNames) model.MeshesLoaded
            if wasNew && missing.Count = 0 then
                let d = Window.Document.CreateElement("div")
                d.Id <- "loading-done"
                d.Style.Visibility <- "hidden"
                d.Style.Position <- "fixed"
                d.Style.PointerEvents <- "none"
                Window.Document.Body.AppendChild(d) |> ignore
            model
        | SetMeshPose(mesh, t) ->
            { model with MeshPoses = Map.add mesh t model.MeshPoses }

        | SetRenderingMode m ->
            { model with RenderingMode = m }
        | ToggleGhostSilhouette ->
            { model with GhostSilhouette = not model.GhostSilhouette }
        | SetGhostOpacity v ->
            { model with GhostOpacity = clamp 0.0 1.0 v }
        | SetShadingStrength v ->
            { model with ShadingStrength = clamp 0.0 1.0 v }
        | SetSlopeThresholdDeg v ->
            { model with SlopeThresholdDeg = clamp 1.0 89.0 v }
        | SetOutlineThreshold v ->
            // Floor = the Rgba8 G-buffer quantization step (~0.004); below it the
            // staircase risers of a smooth slope read as false outline bands.
            { model with OutlineThreshold = clamp 0.0001 0.01 v }
        | SetOutlineWidth v ->
            { model with OutlineWidthPx = clamp 1.0 8.0 v }
        | SetIsolineBands v ->
            { model with IsolineBands = max 1.0 v }
        | SetIsolineOpacity v ->
            { model with IsolineOpacity = clamp 0.0 1.0 v }
        | SetIsoDimStrength v ->
            { model with IsoDimStrength = clamp 0.0 1.0 v }
        | SetNearCut v ->
            { model with NearCutFrac = clamp 0.0 1.25 v }
        | SetFarCut v ->
            // 0 would cut everything — the off position is the RIGHT end.
            { model with FarCutFrac = clamp 0.05 2.5 v }

        | SetMeshHeatmap(mesh, m) ->
            // HeatOff is stored as removal so the map stays sparse.
            let mh = if m = HeatOff then Map.remove mesh model.MeshHeatmap else Map.add mesh m model.MeshHeatmap
            { model with MeshHeatmap = mh }
        | SetShapeThreshold v ->
            { model with ShapeThreshold = clamp 0.0 1.0 v }
        | ToggleMeshHidden name ->
            { model with
                HiddenMeshes =
                    if Set.contains name model.HiddenMeshes then Set.remove name model.HiddenMeshes
                    else Set.add name model.HiddenMeshes }
        | SetTileIsolateHover h ->
            if model.TileIsolateHover = h then model else { model with TileIsolateHover = h }
        | ToggleTileIsolate mesh ->
            { model with TileIsolate = (if model.TileIsolate = Some mesh then None else Some mesh) }

        | ToggleGearPopover ->
            { model with GearPopoverOpen = not model.GearPopoverOpen; MeshMenuOpen = false }
        | ToggleMeshMenu ->
            { model with MeshMenuOpen = not model.MeshMenuOpen; GearPopoverOpen = false }
        | ShowToast s ->
            showToast env s model
        | ClearToast ->
            if model.Toast.IsNone then model else { model with Toast = None }
