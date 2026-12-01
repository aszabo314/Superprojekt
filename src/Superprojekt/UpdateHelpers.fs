namespace Superprojekt

open Aardvark.Base
open Aardworx.WebAssembly
open Microsoft.JSInterop
open FSharp.Data.Adaptive
open Aardvark.Dom
open Superprojekt

module ServerActions =

    let loadDataset (env : Env<Message>) (dataset : string) =
        task {
            try
                let! cs = MeshData.fetchCentroids ApiConfig.apiBase.Value dataset
                env.Emit [CentroidsLoaded cs]
            with _ -> ()
            try
                // After CentroidsLoaded — its reset must not wipe these.
                let! ss = MeshData.fetchSensors ApiConfig.apiBase.Value dataset
                if ss.Length > 0 then env.Emit [SensorsLoaded ss]
            with _ -> ()
            try
                let! bboxes = MeshData.fetchBboxes ApiConfig.apiBase.Value dataset
                env.Emit [SceneBoundsLoaded bboxes]
            with _ -> ()
        } |> ignore

    let init (env : Env<Message>) =
        task {
            try
                // Before the fetches, so the study chrome never flashes debug-strength.
                if ApiConfig.studyUrl.Value then env.Emit [SetStudyPhase StudyWarmup]
                let! datasets = MeshData.fetchDatasets ApiConfig.apiBase.Value
                env.Emit [DatasetsLoaded datasets]
                let! autoLoad =
                    match ApiConfig.urlDataset.Value |> Option.filter (fun d -> datasets |> Array.contains d) with
                    | Some d -> async { return d }
                    | None ->
                        if ApiConfig.studyUrl.Value && datasets |> Array.contains StudyMode.warmupDataset then
                            async { return StudyMode.warmupDataset }
                        else MeshData.fetchDefaultDataset ApiConfig.apiBase.Value
                if not (System.String.IsNullOrEmpty autoLoad) && datasets |> Array.contains autoLoad then
                    env.Emit [SetActiveDataset autoLoad]
                    loadDataset env autoLoad
            with _ -> ()
        } |> ignore

module UpdateHelpers =

    let mutable toastCts : System.Threading.CancellationTokenSource =
        new System.Threading.CancellationTokenSource()

    // Inspection guards: ONE generation shared by every scope's error / map /
    // readout fetch (cell AND graph) — any invalidation bumps it so stale
    // results land dead; the req markers give each fetch single-flight
    // semantics.
    let mutable cellErrorGen = 0
    let mutable cellErrorReqGen = -1
    let mutable cellDistReqGen = -1
    let mutable graphErrorReqGen = -1
    let mutable graphDistReqGen = -1
    let bumpCellError () = cellErrorGen <- cellErrorGen + 1

    // The feathered overlap gate's proximity pipeline: the subject pair
    // currently wanted (selected pair in the workspace, hovered cell at
    // Matrix) with its poses; ONE busy pipeline at a time (its start delay
    // debounces matrix-hover sweeps); the last failed key so a dead server
    // isn't hammered per frame; and a small pose-keyed FIFO memo so a
    // revisited pair re-lands without a server round-trip.
    let mutable proxWant : (string * string * M44d * M44d) option = None
    let mutable proxBusy = false
    let mutable proxFail : (string * string * M44d * M44d) option = None
    let proxCache =
        System.Collections.Generic.Dictionary<string * string * M44d * M44d, (string * float32[]) list>()
    let private proxCacheOrder = System.Collections.Generic.Queue<string * string * M44d * M44d>()
    let proxCacheAdd key buffers =
        if not (proxCache.ContainsKey key) then
            proxCache.[key] <- buffers
            proxCacheOrder.Enqueue key
            while proxCache.Count > 12 do
                proxCache.Remove(proxCacheOrder.Dequeue()) |> ignore
    let resetProxState () =
        proxWant <- None
        proxFail <- None
        proxCache.Clear()
        proxCacheOrder.Clear()

    // Pair-solve landing guard: PairSolved carries the generation it was
    // issued under; edits/aborts bump it so a stale solve can never land.
    let mutable pairSolveGen = 0
    let bumpPairSolve () = pairSolveGen <- pairSolveGen + 1

    // Pairwise-overlap sweep guard: one flight per generation; a dataset switch
    // bumps the generation so stale sweeps land dead.
    let mutable pairOverlapGen = 0
    let mutable pairOverlapReqGen = -1
    let bumpPairOverlap () = pairOverlapGen <- pairOverlapGen + 1

    // Camera-path playback is driven by a timer, not by Rendered: a resting
    // pose changes nothing adaptive, so no frame (and no tick) would follow
    // it. The pose itself is read off the wall clock, so tick jitter never
    // shows as speed jitter.
    let mutable camPlayGen = 0
    let mutable camPlayStart = 0.0
    // Path time a pause stopped at; the next resume continues from there.
    let mutable camPausedAt : float option = None
    let stopCamTicker () =
        camPlayGen <- camPlayGen + 1
        camPausedAt <- None
    let startCamTicker (env : Env<Message>) (from : float) =
        camPlayGen <- camPlayGen + 1
        camPausedAt <- None
        let gen = camPlayGen
        camPlayStart <- OrbitController.time().TotalSeconds - from
        task {
            while gen = camPlayGen do
                do! System.Threading.Tasks.Task.Delay 10
                if gen = camPlayGen then env.Emit [CamPathTick]
        } |> ignore

    // Rings depend on pin geometry + transforms, NOT visibility (which gates
    // rendering only).
    let invalidateRings (model : Model) =
        { model with ScanPins = ScanPinModel.invalidateRings model.ScanPins }

    // Drop every inspection cache at BOTH scopes (error distributions, the map
    // buffers, brush/hover readouts) — on nav, pin and pose changes alike. The
    // graph caches ride the same generation: they outlive nothing a pair cache
    // outlives.
    let invalidateCellError (model : Model) =
        bumpCellError ()
        proxFail <- None
        { model with
            CellError = None; CellErrorBefore = None; CellDist = None; CellDistBefore = None
            PairProx = Map.empty
            GraphError = None; GraphErrorBefore = None
            GraphDist = Map.empty; GraphDistBefore = Map.empty
            BrushedSamples = Set.empty; HoverSample = None; HoverReadout = None }

    // Arming a placement/edit pick needs the terrain texture bare: the error
    // map goes off and the brush drops, and neither auto-restores (predictable
    // — the user re-enables).
    let clearInspectForPick (model : Model) =
        { model with
            CellMapOn = false
            BrushedSamples = Set.empty; HoverSample = None; HoverReadout = None }

    let logReach (source : string) (action : string) (subject : string) (model : Model) =
        { model with
            ReachLog =
                { At = System.DateTime.UtcNow; Source = source; Action = action; Subject = subject }
                :: model.ReachLog }

    let showToast (env : Env<Message>) (text : string) (model : Model) =
        toastCts.Cancel()
        toastCts.Dispose()
        toastCts <- new System.Threading.CancellationTokenSource()
        let token = toastCts.Token
        task {
            try
                do! System.Threading.Tasks.Task.Delay(3000, token)
                if not token.IsCancellationRequested then env.Emit [ClearToast]
            with _ -> ()
        } |> ignore
        { model with Toast = Some text }
