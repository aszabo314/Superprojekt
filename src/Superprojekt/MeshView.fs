namespace Superprojekt

open Aardvark.Base
open Aardworx.WebAssembly
open Aardvark.Rendering
open FSharp.Data.Adaptive
open Aardvark.Dom

type LoadedMesh =
    {
        centroid : aval<V3d>
        pos  : aval<IBuffer>
        tc   : aval<IBuffer>
        nrm  : aval<IBuffer>
        idx  : aval<IBuffer>
        tex  : aval<ITexture>
        fvc  : aval<int>
        // Max |local vertex| (metric) = the farthest point from the mesh origin
        // (= sensor): the Range heatmap's fallback scale while bounds load.
        localMaxR : aval<float>
        mesh : MeshData option ref
    }

module MeshView =

    let apiBase = ApiConfig.apiBase

    let private meshes = System.Collections.Generic.Dictionary<string, LoadedMesh>()
    // Completion callbacks accumulate per name: several scene builders (tiles,
    // offscreen passes) request a mesh before the main pass does, but only the
    // FIRST call starts the fetch — dropping a later caller's callback loses
    // the main pass's MeshesLoaded report.
    let private pendingFinished = System.Collections.Generic.Dictionary<string, ResizeArray<unit -> unit>>()
    // Memoized pose avals (meshPose), same lifecycle as the mesh cache.
    let private poseCache = System.Collections.Generic.Dictionary<string, aval<Trafo3d>>()
    // The active dataset's prefix: switching evicts the previous dataset's
    // entries — the full vertex arrays, cvals and textures would otherwise
    // accumulate for every dataset ever visited, and the WASM linear heap
    // never shrinks (GC pauses ratchet with the high-water mark). Switching
    // back re-fetches: memory-bounded beats cached-forever.
    let mutable private cachedDataset : string option = None
    let private evictOtherDatasets (ds : string) =
        if cachedDataset <> Some ds then
            let prefix = ds + "/"
            let stale =
                meshes.Keys |> Seq.filter (fun k -> not (k.StartsWith prefix)) |> Seq.toArray
            for k in stale do
                meshes.Remove k |> ignore
                pendingFinished.Remove k |> ignore
                poseCache.Remove k |> ignore
            cachedDataset <- Some ds

    let loadMeshAsync (finished : unit -> unit) (name : string) : LoadedMesh =
        let slash = name.IndexOf '/'
        if slash > 0 then evictOtherDatasets (name.[.. slash - 1])
        match meshes.TryGetValue(name) with
        | true, m ->
            // Cache hit: the callback must still fire — Model.MeshesLoaded
            // resets per dataset. Loaded ⇒ now; still in flight ⇒ queue on the
            // load's pending list.
            if (m.mesh : MeshData option ref).Value.IsSome then finished ()
            else pendingFinished.[name].Add finished
            m
        | _ ->
            let ccc = cval V3d.Zero
            let m =
                {
                    centroid = ccc
                    pos  = cval (ArrayBuffer [| V3f.Zero; V3f.Zero; V3f.Zero |] :> IBuffer)
                    tc   = cval (ArrayBuffer [| V2f.Zero; V2f.Zero; V2f.Zero |] :> IBuffer)
                    nrm  = cval (ArrayBuffer [| V3f.OOI; V3f.OOI; V3f.OOI |] :> IBuffer)
                    idx  = cval (ArrayBuffer [| 0; 1; 2 |] :> IBuffer)
                    tex  = cval<ITexture> (AVal.force DefaultTextures.checkerboard)
                    fvc  = cval 3
                    localMaxR = cval 1.0
                    mesh = ref None
                }
            meshes.[name] <- m
            let pending = ResizeArray [ finished ]
            pendingFinished.[name] <- pending
            task {
                try
                    let! mesh = MeshData.fetch apiBase.Value name 0
                    m.mesh.Value <- Some mesh
                    transact (fun () ->
                        ccc.Value <- mesh.centroid
                        (m.pos :?> cval<IBuffer>).Value <- ArrayBuffer mesh.positions
                        (m.tc  :?> cval<IBuffer>).Value <- ArrayBuffer mesh.uvs
                        (m.nrm :?> cval<IBuffer>).Value <- ArrayBuffer mesh.normals
                        (m.idx :?> cval<IBuffer>).Value <- ArrayBuffer mesh.indices
                        (m.fvc :?> cval<int>).Value     <- mesh.indices.Length
                        let maxR = mesh.positions |> Array.fold (fun mx (p : V3f) -> max mx (float p.Length)) 0.0
                        (m.localMaxR :?> cval<float>).Value <- max 1e-6 maxR
                    )
                    // The atlas is optional: without one the checkerboard
                    // placeholder stays bound.
                    try
                        let! img = JSImage.load mesh.atlasUrl
                        transact (fun () -> (m.tex :?> cval<ITexture>).Value <- JSTexture(img, true))
                    with _ -> ()

                    for f in pending do f ()
                    pending.Clear()
                with e ->
                    Log.error "failed to load mesh %s: %A" name e
                    // Drop the placeholder so the next scene rebuild RETRIES the
                    // fetch — a permanent None entry would queue a dead callback
                    // per later request forever.
                    pending.Clear()
                    meshes.Remove name |> ignore
                    pendingFinished.Remove name |> ignore
            } |> ignore
            m

    // Public: every render trafo is built through this, so the
    // composition-order pitfall below has exactly one home.
    let meshTrafo
        (commonCentroid : aval<V3d>) (loaded : LoadedMesh)
        (meshScale : aval<float>) (meshTransform : aval<Trafo3d>) =
        let base_ =
            (commonCentroid, loaded.centroid, meshScale) |||> AVal.map3 (fun common mesh scale ->
                Trafo3d.Translation(mesh - common) * Trafo3d.Scale(scale))
        // Postfix composition (a * b applies a first): base maps mesh-local →
        // render space, THEN the pose (a render-space map). Don't flip to
        // `t * b` — it applies the render-space map to mesh-local coords, wrong
        // for scaled datasets / large rotations and inconsistent with the
        // renderToWorld query paths.
        (base_, meshTransform) ||> AVal.map2 (fun b t -> b * t)

    let private scaleFor (model : AdaptiveModel) (name : string) =
        model.DatasetScales |> AVal.map (fun m -> DatasetScale.forMesh m name)

    // The mesh's rigid pose in render space. Memoized per mesh name (ONE
    // AdaptiveModel exists per app): event handlers force this per pick/hover,
    // and a fresh aval per call would register transient weak edges each time.
    let meshPose (model : AdaptiveModel) (name : string) =
        match poseCache.TryGetValue name with
        | true, a -> a
        | _ ->
            let a = model.MeshPoses |> AVal.map (fun m -> Map.tryFind name m |> Option.defaultValue Trafo3d.Identity)
            poseCache.[name] <- a
            a

    // The pose in metric world: .Backward maps metric world → the mesh's server
    // frame, .Forward maps back. Forces only stable avals (event-handler safe).
    let poseWorld (model : AdaptiveModel) (name : string) =
        RigidTransform.renderToWorld
            (DatasetScale.forMesh (AVal.force model.DatasetScales) name)
            (AVal.force model.CommonCentroid) (AVal.force (meshPose model name))

    // Per-vertex triangle shape quality (incident-face mean of 4√3·A/Σl², clamped
    // 0..1; 1 = equilateral, →0 = thin/degenerate).
    let shapeQuality (pos : V3f[]) (idx : int[]) : float32[] =
        let q   = Array.zeroCreate<float32> pos.Length
        let cnt = Array.zeroCreate<int> pos.Length
        let mutable f = 0
        while f + 2 < idx.Length do
            let a, b, c = idx.[f], idx.[f+1], idx.[f+2]
            let pa, pb, pc = pos.[a], pos.[b], pos.[c]
            let denom = (pb - pa).LengthSquared + (pc - pb).LengthSquared + (pa - pc).LengthSquared
            let area  = 0.5f * (Vec.cross (pb - pa) (pc - pa)).Length
            let ql    = if denom > 1e-12f then clamp 0.0f 1.0f (4.0f * 1.7320508f * area / denom) else 0.0f
            q.[a] <- q.[a] + ql; cnt.[a] <- cnt.[a] + 1
            q.[b] <- q.[b] + ql; cnt.[b] <- cnt.[b] + 1
            q.[c] <- q.[c] + ql; cnt.[c] <- cnt.[c] + 1
            f <- f + 3
        for i in 0 .. pos.Length - 1 do
            if cnt.[i] > 0 then q.[i] <- q.[i] / float32 cnt.[i]
        q

    let private shapeBufOf (loaded : LoadedMesh) =
        loaded.pos |> AVal.map (fun _ ->
            match loaded.mesh.Value with
            | Some md -> ArrayBuffer (shapeQuality md.positions md.indices) :> IBuffer
            | None -> ArrayBuffer [| 0.0f; 0.0f; 0.0f |] :> IBuffer)

    // Shared saturation end (world metres) of the Range heatmap: the farthest
    // own-bbox corner from each mesh's own sensor, maxed over ALL meshes — ONE
    // scale so range colours are comparable across meshes (the RangeMax uniform
    // and the legend). 0 until bounds load (consumers fall back per mesh).
    let rangeMaxWorld (model : AdaptiveModel) : aval<float> =
        AVal.custom (fun t ->
            let bounds = model.MeshBounds.GetValue t
            let cents = model.DatasetCentroids.GetValue t
            let names = model.MeshNames.Content.GetValue t |> IndexList.toList
            let mutable mx = 0.0
            for name in names do
                match Map.tryFind name bounds with
                | Some (b : Box3d) when not b.IsInvalid ->
                    let sensor = Map.tryFind name cents |> Option.defaultValue b.Center
                    let dx = max (abs (b.Min.X - sensor.X)) (abs (b.Max.X - sensor.X))
                    let dy = max (abs (b.Min.Y - sensor.Y)) (abs (b.Max.Y - sensor.Y))
                    let dz = max (abs (b.Min.Z - sensor.Z)) (abs (b.Max.Z - sensor.Z))
                    let r = sqrt (dx * dx + dy * dy + dz * dz)
                    if r > mx then mx <- r
                | _ -> ()
            mx)

    // In-view near-plane cut: (forward, distance, band) render-space
    // uniforms from the model fraction × the orbit radius; band ≈ screen-
    // constant (a fixed fraction of the cut distance). Dist 0 = off.
    let nearCutUniforms (model : AdaptiveModel) =
        let cutFwd = model.Camera.view |> AVal.map (fun cv -> V3f cv.Forward)
        let cutDist =
            (model.NearCutFrac, model.Camera.radius) ||> AVal.map2 (fun f r ->
                if f <= 1e-3 then 0.0f else float32 (f * r))
        let cutBand = cutDist |> AVal.map (fun d -> d * 0.008f)
        cutFwd, cutDist, cutBand

    // The far twin (shares CutFwd): the slider's right end (≥ 2.495) is off.
    let farCutUniforms (model : AdaptiveModel) =
        let dist =
            (model.FarCutFrac, model.Camera.radius) ||> AVal.map2 (fun f r ->
                if f >= 2.495 then 0.0f else float32 (f * r))
        let band = dist |> AVal.map (fun d -> d * 0.008f)
        dist, band

    // name → display index, shared by the main pass and the offscreen outline passes.
    let private meshIndicesA (model : AdaptiveModel) =
        model.MeshNames |> AList.toAVal |> AVal.map (fun names ->
            names |> Seq.mapi (fun i n -> n, i) |> Map.ofSeq)

    let private meshColorA (meshIndices : aval<Map<string, int>>) (name : string) =
        let palette = Primitives.meshPaletteV4d
        meshIndices |> AVal.map (fun m ->
            V4f palette.[(Map.tryFind name m |> Option.defaultValue 0) % palette.Length])

    let private meshPresentA (model : AdaptiveModel) (name : string) =
        model.HiddenMeshes |> AVal.map (fun h -> not (Set.contains name h))

    let effectiveIsolateA (model : AdaptiveModel) =
        (model.TileIsolateHover, model.TileIsolate) ||> AVal.map2 MeshVisibility.effectiveIsolate

    // Per-mesh preamble of the offscreen outline passes (positions-only consumers).
    let private offscreenMesh (model : AdaptiveModel) (name : string) =
        let loaded = loadMeshAsync (fun () -> ()) name
        loaded, meshTrafo model.CommonCentroid loaded (scaleFor model name) (meshPose model name)

    // Everything MeshShader.shade reads that is NOT per mesh or per view. The
    // data-driven techniques sit at their OFF values here — swap a constant for
    // an aval (or override it on an inner node) to drive one; CLAUDE.md
    // ("Render pipeline") lists each contract.
    let private shadeScope (model : AdaptiveModel) (nodes : aset<ISceneNode>) : ISceneNode =
        sg {
            // The ghost FLOOR: on → inactive meshes stay as faint context,
            // off → they are discarded.
            Sg.Uniform("GhostOpacity",
                (model.GhostSilhouette, model.GhostOpacity) ||> AVal.map2 (fun on o ->
                    if on then float32 o else 0.0f))
            Sg.Uniform("RenderingMode",
                model.RenderingMode |> AVal.map (function
                    | Textured -> 0 | Shaded -> 1 | SlopeColor -> 2))
            Sg.Uniform("ShadingStrength", model.ShadingStrength |> AVal.map float32)
            Sg.Uniform("SlopeThreshold",
                model.SlopeThresholdDeg |> AVal.map (fun d ->
                    sin (d * System.Math.PI / 180.0) |> float32))
            Sg.Uniform("ShapeThreshold",   model.ShapeThreshold |> AVal.map float32)

            Sg.Uniform("MeshFade",         AVal.constant 1.0f)
            Sg.Uniform("RegionCount",      AVal.constant 0)
            Sg.Uniform("Regions",          AVal.constant (Array.zeroCreate<V4f> MeshShader.MaxRegions))
            Sg.Uniform("RegionMask",       AVal.constant 0)
            Sg.Uniform("SphereBand",       AVal.constant V4f.Zero)
            Sg.Uniform("ClipPlaneCount",   AVal.constant 0)
            Sg.Uniform("ClipPlane0",       AVal.constant V4f.Zero)
            Sg.Uniform("ClipPlane1",       AVal.constant V4f.Zero)
            Sg.Uniform("DistanceEncoding", AVal.constant 0)
            Sg.Uniform("DistScale",        AVal.constant 1.0f)
            Sg.Uniform("DistLoNeg",        AVal.constant 1.0f)
            Sg.Uniform("DiffIsoStep",      AVal.constant 0.0f)
            Sg.Uniform("PlainBase",        AVal.constant 0.0f)
            Sg.Uniform("ColorIsolate",     AVal.constant 0.0f)
            Sg.Uniform("VertexGate",       AVal.constant 0)
            Sg.Uniform("GateRadius",       AVal.constant 0.0f)
            Sg.Uniform("OverlapGate",      AVal.constant 0)
            Sg.Uniform("OverlapSelA0",     AVal.constant V4f.Zero)
            Sg.Uniform("OverlapSelA1",     AVal.constant V4f.Zero)
            Sg.Uniform("OverlapSelB0",     AVal.constant V4f.Zero)
            Sg.Uniform("OverlapSelB1",     AVal.constant V4f.Zero)
            nodes
        }

    // One mesh under MeshShader.shade: `enabled` gates the node, `meshActive`
    // is solid vs ghost.
    let private meshSurface (model : AdaptiveModel) (meshIndices : aval<Map<string, int>>)
                            (rangeWorldA : aval<float>) (name : string) (loaded : LoadedMesh)
                            (enabled : aval<bool>) (meshActive : aval<bool>) : ISceneNode =
        let scale = scaleFor model name
        let fullTrafo = meshTrafo model.CommonCentroid loaded scale (meshPose model name)
        // The mesh origin is its sensor station; riding the pose keeps the
        // incidence + range heatmaps on the real sensor, not the camera.
        let sensorOrigin =
            fullTrafo |> AVal.map (fun t -> V3f (t.Forward.TransformPos V3d.Zero))
        let rangeMax =
            (rangeWorldA, scale, loaded.localMaxR) |||> AVal.map3 (fun g s lr ->
                float32 (max 1e-6 ((if g > 0.0 then g else lr) * s)))
        // ONE zero buffer per mesh load backs the per-vertex attributes of the
        // techniques that are off; a driven attribute binds its own buffer in
        // served vertex order.
        let zeroBuf =
            loaded.pos |> AVal.map (fun _ ->
                match loaded.mesh.Value with
                | Some md -> ArrayBuffer (Array.zeroCreate<float32> md.positions.Length) :> IBuffer
                | None -> ArrayBuffer [| 0.0f; 0.0f; 0.0f |] :> IBuffer)
        sg {
            Sg.Active enabled
            Sg.Trafo fullTrafo
            Sg.Shader {
                DefaultSurfaces.trafo
                DefaultSurfaces.diffuseTexture
                MeshShader.shade
            }
            Sg.Uniform("DiffuseColorTexture", loaded.tex)
            Sg.Uniform("MeshActive",   meshActive)
            Sg.Uniform("MeshColor",    meshColorA meshIndices name)
            Sg.Uniform("HeatmapMode",
                model.MeshHeatmap |> AVal.map (fun mh ->
                    match Map.tryFind name mh |> Option.defaultValue HeatOff with
                    | HeatOff -> 0 | HeatIncidence -> 1 | HeatRange -> 2 | HeatShape -> 3))
            Sg.Uniform("SensorOrigin", sensorOrigin)
            Sg.Uniform("RangeMax",     rangeMax)
            Sg.VertexAttributes(
                HashMap.ofList [
                    string DefaultSemantic.Positions,               BufferView(loaded.pos, typeof<V3f>)
                    string DefaultSemantic.DiffuseColorCoordinates, BufferView(loaded.tc,  typeof<V2f>)
                    string DefaultSemantic.Normals,                 BufferView(loaded.nrm, typeof<V3f>)
                    "SurfaceDist",                                  BufferView(zeroBuf, typeof<float32>)
                    "ShapeQ",                                       BufferView(shapeBufOf loaded, typeof<float32>)
                    "GateDist",                                     BufferView(zeroBuf, typeof<float32>)
                ]
            )
            Sg.Index(BufferView(loaded.idx, typeof<int>))
            Sg.Render loaded.fvc
        }

    // The main view's mesh pass. The caller's scope supplies View/Proj,
    // ViewportSize and the Coverage0/1 samplers.
    let buildScene (loadFinished : string -> unit) (model : AdaptiveModel) : ISceneNode =
        let meshIndices = meshIndicesA model
        let rangeWorldA = rangeMaxWorld model
        let isoA = effectiveIsolateA model
        let cutFwdU, cutDistU, cutBandU = nearCutUniforms model
        let farCutDistU, farCutBandU = farCutUniforms model
        let nodes =
            model.MeshNames |> AList.map (fun name ->
                let loaded = loadMeshAsync (fun () -> loadFinished name) name
                // Inactive meshes still render (as ghost); only the load state
                // and the explicit hide gate the node.
                let enabled =
                    (loaded.fvc, meshPresentA model name) ||> AVal.map2 (fun n p -> n > 3 && p)
                let meshActive =
                    (model.HiddenMeshes, isoA) ||> AVal.map2 (fun hidden iso ->
                        MeshVisibility.shown hidden iso name)
                meshSurface model meshIndices rangeWorldA name loaded enabled meshActive
            ) |> AList.toASet
        sg {
            Sg.Uniform("IsoDim",
                (isoA, model.IsoDimStrength) ||> AVal.map2 (fun iso s ->
                    if iso.IsSome then float32 s else 0.0f))
            Sg.Uniform("CutFwd",     cutFwdU)
            Sg.Uniform("CutDist",    cutDistU)
            Sg.Uniform("CutBand",    cutBandU)
            Sg.Uniform("FarCutDist", farCutDistU)
            Sg.Uniform("FarCutBand", farCutBandU)
            shadeScope model nodes
        }

    // Per-mesh slot gate of the outline composites, indexed like MeshId
    // ((index+1)/255) and — same numbering — like the coverage channels:
    // .X = 1 → silhouette + isolines, 0.5 → silhouette only, 0 → no lines.
    let lineMaskAll : V4f[] = Array.create 32 (V4f(1.0f, 0.0f, 0.0f, 0.0f))

    // Outline G-buffer: every mesh rendered solid with OutlineGBuffer.shade,
    // consumed by OutlineView's offscreen pass.
    let buildOutlineNode (model : AdaptiveModel) (view : aval<Trafo3d>) (proj : aval<Trafo3d>) : ISceneNode =
        let meshIndices = meshIndicesA model
        // World-Z isoline spacing (render-space Z step), shared across meshes so
        // the band parity lines up. Camera-adaptive: the spacing follows the
        // orbit distance (~24 contours across the view) SNAPPED to a nice 1/2/5
        // world-metre step — zooming out thins the lines in discrete ticks, orbiting
        // (constant radius) never changes them. The gear's IsolineBands sets the
        // densest allowed spacing (reached when zoomed close); the far end is capped
        // at ≥4 contours over the scene's Z range. The G-buffer encodes band parity
        // from this; the edge pass draws the lines.
        let contourSpacing =
            let datasetScaleA =
                (model.ActiveDataset, model.DatasetScales) ||> AVal.map2 DatasetScale.active
            AVal.custom (fun t ->
                let b = model.SceneBounds.GetValue t
                let s = datasetScaleA.GetValue t
                let bands = model.IsolineBands.GetValue t
                let zext = if b.IsInvalid then 0.0 else b.Size.Z
                let minSpacing = max 1e-6 (zext / max 1.0 bands)
                let rWorld = model.Camera.radius.GetValue t / max 1e-9 s
                let raw = max minSpacing (rWorld / 24.0)
                let nice =
                    let mag = 10.0 ** floor (log10 raw)
                    let n = raw / mag
                    (if n < 1.5 then 1.0 elif n < 3.5 then 2.0 elif n < 7.5 then 5.0 else 10.0) * mag
                let spacing =
                    if zext <= 0.0 then raw
                    else clamp minSpacing (max minSpacing (zext / 4.0)) nice
                float32 (spacing * s))
        let nodes =
            model.MeshNames |> AList.map (fun name ->
                let loaded, trafo = offscreenMesh model name
                // Every loaded mesh renders into the G-buffer (isolation gates
                // the main pass only); an explicitly hidden mesh must not
                // occlude the others' lines.
                let active =
                    (loaded.fvc, meshPresentA model name) ||> AVal.map2 (fun n p -> n > 3 && p)
                let meshId =
                    meshIndices |> AVal.map (fun m ->
                        float32 ((Map.tryFind name m |> Option.defaultValue 0) + 1) / 255.0f)
                sg {
                    Sg.Active active
                    Sg.Trafo trafo
                    Sg.Shader {
                        DefaultSurfaces.trafo
                        OutlineGBuffer.shade
                    }
                    Sg.Uniform("MeshColor", meshColorA meshIndices name)
                    Sg.Uniform("MeshId", meshId)
                    Sg.Uniform("ContourSpacing", contourSpacing)
                    Sg.VertexAttributes(
                        HashMap.ofList [
                            string DefaultSemantic.Positions, BufferView(loaded.pos, typeof<V3f>)
                        ])
                    Sg.Index(BufferView(loaded.idx, typeof<int>))
                    Sg.Render loaded.fvc
                }
            ) |> AList.toASet
        let cutFwdU, cutDistU, cutBandU = nearCutUniforms model
        let farCutDistU, _ = farCutUniforms model
        sg {
            Sg.View view
            Sg.Proj proj
            // The G-buffer follows both cuts so lines of cut-away geometry
            // vanish with them.
            Sg.Uniform("CutFwd",  cutFwdU)
            Sg.Uniform("CutDist", cutDistU)
            Sg.Uniform("CutBand", cutBandU)
            Sg.Uniform("FarCutDist", farCutDistU)
            Sg.DepthTest (AVal.constant DepthTest.LessOrEqual)
            nodes
        }

    // Per-mesh screen-space coverage for the footprint-contour pass: every mesh
    // accumulates additively into its own channel at its pose — no depth
    // buffer, no occlusion — so the coverage composite can outline each mesh
    // separately even where meshes overlap. Channels cap at 8 (2×Rgba8 MRT);
    // meshes beyond keep only the combined union outline.
    let buildCoverageNode (model : AdaptiveModel) (view : aval<Trafo3d>) (proj : aval<Trafo3d>) : ISceneNode =
        let meshIndices = meshIndicesA model
        let nodes =
            model.MeshNames |> AList.map (fun name ->
                let loaded, trafo = offscreenMesh model name
                let channel = meshIndices |> AVal.map (fun m -> Map.tryFind name m |> Option.defaultValue 0)
                let active =
                    (loaded.fvc, channel, meshPresentA model name) |||> AVal.map3 (fun n c p -> n > 3 && c < 8 && p)
                sg {
                    Sg.Active active
                    Sg.Trafo trafo
                    Sg.Shader {
                        DefaultSurfaces.trafo
                        OutlineCoverage.shade
                    }
                    Sg.Uniform("CoverageChannel", channel)
                    Sg.VertexAttributes(
                        HashMap.ofList [
                            string DefaultSemantic.Positions, BufferView(loaded.pos, typeof<V3f>)
                        ])
                    Sg.Index(BufferView(loaded.idx, typeof<int>))
                    Sg.Render loaded.fvc
                }) |> AList.toASet
        sg {
            Sg.View view
            Sg.Proj proj
            Sg.DepthTest (AVal.constant DepthTest.None)
            Sg.BlendMode (AVal.constant BlendMode.Add)
            nodes
        }

    // Palette colours for the footprint composite, indexed like the coverage channels.
    let coverageColors : V4f[] =
        Array.init 8 (fun i -> V4f Primitives.meshPaletteV4d.[i % Primitives.meshPaletteV4d.Length])

    // One strip tile's mesh pass: the mesh `name` alone, always solid, cuts and
    // isolation scrim off, heatmaps live. The caller's scope supplies View/Proj.
    let buildPaneScene (model : AdaptiveModel) (name : string)
                       (paneActive : aval<bool>) (viewportSize : aval<V2i>) : ISceneNode =
        let loaded = loadMeshAsync (fun () -> ()) name
        let enabled = (paneActive, loaded.fvc) ||> AVal.map2 (fun a fvc -> a && fvc > 3)
        let surface =
            meshSurface model (meshIndicesA model) (rangeMaxWorld model) name loaded enabled (AVal.constant true)
        sg {
            Sg.Uniform("ViewportSize", viewportSize)
            // OverlapGate has no coverage MRT to read in a tile, but the
            // samplers need a binding.
            Sg.Uniform("Coverage0", DefaultTextures.checkerboard)
            Sg.Uniform("Coverage1", DefaultTextures.checkerboard)
            Sg.Uniform("IsoDim",     AVal.constant 0.0f)
            Sg.Uniform("CutFwd",     AVal.constant V3f.OOI)
            Sg.Uniform("CutDist",    AVal.constant 0.0f)
            Sg.Uniform("CutBand",    AVal.constant 0.0f)
            Sg.Uniform("FarCutDist", AVal.constant 0.0f)
            Sg.Uniform("FarCutBand", AVal.constant 0.0f)
            shadeScope model (ASet.single surface)
        }
