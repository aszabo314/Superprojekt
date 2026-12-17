namespace Superprojekt

open Aardworx.WebAssembly
open Aardvark.Dom
open Superprojekt
open Lightsim

// Debounce/generation state lives at module level, never in the model.
module UpdateHelpers =

    let mutable toastCts : System.Threading.CancellationTokenSource =
        new System.Threading.CancellationTokenSource()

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

    let private marked = System.Collections.Generic.HashSet<string>()

    // A hidden marker element that scripts outside the page wait for.
    let private mark (id : string) =
        if marked.Add id then
            let d = Window.Document.CreateElement("div")
            d.Id <- id
            d.Style.Visibility <- "hidden"
            d.Style.Position <- "fixed"
            d.Style.PointerEvents <- "none"
            Window.Document.Body.AppendChild(d) |> ignore

    // The smoke and shader-precompile scripts wait for this one.
    let markLoadingDone () = mark "loading-done"

    // Column requests. All columns: a newer request outdates the response of
    // an older one. One light: at most one request in flight per light; when
    // its response lands, `sync` asks again if the light has moved on.
    module Columns =

        let private same (a : obj) (b : obj) = obj.ReferenceEquals(a, b)

        let mutable private generation = 0
        // Scene of the latest request for all columns, and whether it is still
        // in flight / has landed with a result.
        let mutable private fullScene : SceneState option = None
        let mutable private fullPending = false
        let mutable private fullOk = false
        let private inFlight = System.Collections.Generic.HashSet<string>()
        // Light configurations whose request failed: not asked for again.
        let private failed = System.Collections.Generic.HashSet<string>()

        let private configKey (l : Light) = sprintf "%s/%s/%d/%d" l.Id l.Type l.Mount l.Yaw

        let isCurrent (g : int) = g = generation

        let idle () = not fullPending && inFlight.Count = 0

        let requestAll (env : Env<Message>) (scene : SceneState) =
            generation <- generation + 1
            fullScene <- Some scene
            fullPending <- true
            fullOk <- false
            failed.Clear()
            let g = generation
            let t0 = Derive.nowMs ()
            async {
                try
                    let! r = Query.columns ApiConfig.apiBase.Value scene None
                    env.Emit [ColumnsArrived(g, t0, scene, r)]
                with e ->
                    env.Emit [ColumnsArrived(g, t0, scene, Result.Error e.Message)]
            } |> Async.StartImmediate

        let allLanded (ok : bool) =
            fullPending <- false
            fullOk <- ok

        // The client already holds all columns of `scene` (an applied preview):
        // nothing to ask for, and whatever is in flight is outdated.
        let adopt (scene : SceneState) =
            generation <- generation + 1
            fullScene <- Some scene
            fullPending <- false
            fullOk <- true
            failed.Clear()

        let lightLanded (light : Light) (ok : bool) =
            inFlight.Remove light.Id |> ignore
            if not ok then failed.Add (configKey light) |> ignore

        let private requestLight (env : Env<Message>) (scene : SceneState) (light : Light) =
            if not (failed.Contains (configKey light)) && inFlight.Add light.Id then
                let g = generation
                async {
                    try
                        let! r = Query.columns ApiConfig.apiBase.Value scene (Some [| light.Id |])
                        env.Emit [LightColumnsArrived(g, light, r)]
                    with e ->
                        env.Emit [LightColumnsArrived(g, light, Result.Error e.Message)]
                } |> Async.StartImmediate

        // Requests what `scene` needs beyond the columns the client holds;
        // `colLights` says which light each held column set belongs to.
        // Returns whether a request for all columns is in flight.
        let sync (env : Env<Message>) (scene : SceneState) (colLights : Map<string, Light>) : bool =
            let geometryRequested =
                match fullScene with
                | Some f when same f.Room scene.Room && same f.Texel scene.Texel && same f.Mount scene.Mount ->
                    same f.Boxes scene.Boxes
                    // Other box records, same boxes for the simulation (a zone on a face).
                    || (Sim.geometryKey f = Sim.geometryKey scene && (fullScene <- Some scene; true))
                | _ -> false
            if not geometryRequested then
                requestAll env scene
                true
            elif fullPending then true
            else
                if fullOk then
                    for l in scene.Lights do
                        match Map.tryFind l.Id colLights with
                        | Some c when c.Type = l.Type && c.Mount = l.Mount && c.Yaw = l.Yaw -> ()
                        | _ -> requestLight env scene l
                false

    // Requests beside the columns of the scene (explain, joint map, preview)
    // that have not landed in the reducer yet.
    module Requests =
        let mutable private count = 0
        let started () = count <- count + 1
        let landed () = count <- max 0 (count - 1)
        let idle () = count = 0

    // Occluder shares and suggestions of a region: at most one request per
    // 80 ms, the latest inputs win, an older answer is dropped by its generation.
    module Explain =
        let private minGapMs = 80.0
        let mutable private generation = 0
        let mutable private lastSent = -1e9
        let mutable private waiting = false
        let mutable private latest : (SceneState * Region * bool) option = None

        let isCurrent (g : int) = g = generation

        let private send (env : Env<Message>) =
            match latest with
            | None -> Requests.landed ()
            | Some (scene, region, suggestions) ->
                latest <- None
                lastSent <- Derive.nowMs ()
                let g = generation
                async {
                    try
                        let! r = Query.explain ApiConfig.apiBase.Value scene region suggestions
                        env.Emit [ExplainArrived(g, r)]
                    with e ->
                        env.Emit [ExplainArrived(g, Result.Error e.Message)]
                } |> Async.StartImmediate

        let request (env : Env<Message>) (scene : SceneState) (region : Region) (suggestions : bool) =
            generation <- generation + 1
            let queued = latest.IsSome
            latest <- Some (scene, region, suggestions)
            // One open request per send: a queued one is replaced, not added.
            if not queued then Requests.started ()
            let wait = minGapMs - (Derive.nowMs () - lastSent)
            if wait <= 0.0 && not waiting then send env
            elif not waiting then
                waiting <- true
                task {
                    do! System.Threading.Tasks.Task.Delay(int (ceil (max 1.0 wait)))
                    waiting <- false
                    send env
                } |> ignore

    module JointMap =
        let mutable private generation = 0

        let isCurrent (g : int) = g = generation

        let request (env : Env<Message>) (scene : SceneState) (boxId : string) =
            generation <- generation + 1
            let g = generation
            Requests.started ()
            async {
                try
                    let! r = Query.jointmap ApiConfig.apiBase.Value scene boxId
                    env.Emit [JointMapArrived(g, boxId, r)]
                with e ->
                    env.Emit [JointMapArrived(g, boxId, Result.Error e.Message)]
            } |> Async.StartImmediate

    // One optimizer request at a time; its answer is judged against the scene it was asked for.
    module Optimize =
        let mutable private running = false

        let landed () = running <- false

        let request (env : Env<Message>) (scene : SceneState) (zoneCosts : bool) =
            if not running then
                running <- true
                Requests.started ()
                async {
                    try
                        let! r = Query.optimize ApiConfig.apiBase.Value scene zoneCosts
                        env.Emit [OptimizeArrived(zoneCosts, scene, Result.Ok r)]
                    with e ->
                        env.Emit [OptimizeArrived(zoneCosts, scene, Result.Error e.Message)]
                } |> Async.StartImmediate

    module PreviewColumns =
        let mutable private generation = 0

        let isCurrent (g : int) = g = generation

        let cancel () = generation <- generation + 1

        let request (env : Env<Message>) (scene : SceneState) =
            generation <- generation + 1
            let g = generation
            Requests.started ()
            async {
                try
                    let! r = Query.columns ApiConfig.apiBase.Value scene None
                    env.Emit [PreviewColumnsArrived(g, r)]
                with e ->
                    env.Emit [PreviewColumnsArrived(g, Result.Error e.Message)]
            } |> Async.StartImmediate

    // script=<name>: a fixed message sequence, dispatched once after the first
    // load. The sequences double as demo scripts.
    module Script =

        let private sequence (name : string) (s : SceneState) : Message list =
            match name with
            // A panel at mounting point (ix 10, iy 6).
            | "edit1" -> [ SetActiveLightType "PANEL"; Commit (AddLight (6 * s.Mount.Nx + 10)); SetTool SelectTool ]
            // A new zone on the far wall in y.
            | "paint1" ->
                [ Commit (AddZone ("Test", 300.0))
                  Commit (FillFace (Array.findIndex (fun n -> n = "wall_y1") Layout.roomFaceNames, s.Zones.Length)) ]
            | "previewSB1" -> [ PreviewWithout "SB1" ]
            | "optimize1" -> [ RunOptimize false ]
            | "applyFirst" -> [ ApplySuggestion (1, 0) ]
            | _ -> []

        // 0 = before the first picture, 1 = waiting for the page to settle,
        // 2 = dispatched, 3 = processed by the reducer, 4 = reported or no script
        let mutable private state = 0

        // Runs after every message, since an answer need not cause a frame.
        // The script starts from the settled page (what the URL asked for has
        // its answers, list 1 among them), and #script-done appears once
        // every request the script caused has landed.
        let poll (env : Env<Message>) (scene : SceneState) =
            if (state = 1 || state = 3) && Columns.idle () && Requests.idle () then
                if state = 1 then
                    state <- 2
                    let messages = sequence (ApiConfig.urlParam "script" |> Option.defaultValue "") scene @ [ScriptEnd]
                    // Deferred: this may run inside the reducer.
                    task {
                        do! System.Threading.Tasks.Task.Delay 1
                        env.Emit messages
                    } |> ignore
                else
                    state <- 4
                    mark "script-done"

        // The first colours are on screen.
        let start (env : Env<Message>) (scene : SceneState) =
            if state = 0 then
                state <- (if (ApiConfig.urlParam "script").IsSome then 1 else 4)
                poll env scene

        let processed () = if state = 2 then state <- 3

    // bench=1: ten dimming changes, each timed from its message to the frame
    // that shows the new colours.
    module Bench =
        let steps = 10

        let mutable private started = false
        let mutable private step = 0
        let mutable private startMs = 0.0
        let mutable private awaitingFrame = false
        let mutable private frameMs : float list = []
        let mutable private computeMs : float list = []

        let private emitStep (env : Env<Message>) (k : int) =
            task {
                do! System.Threading.Tasks.Task.Delay 100
                startMs <- Derive.nowMs ()
                env.Emit [BenchStep k]
            } |> ignore

        let start (env : Env<Message>) =
            if not started && ApiConfig.urlParam "bench" = Some "1" then
                started <- true
                emitStep env 0

        let mutable private original = 0.0

        // Level of step k: away from the level at the start on even steps, back on odd ones.
        let level (k : int) (current : float) =
            if k = 0 then original <- current
            if k % 2 = 1 then original
            elif original >= 0.5 then original - 0.1
            else original + 0.1

        let stepApplied (k : int) =
            step <- k
            awaitingFrame <- k < steps

        let frameRendered (env : Env<Message>) (recomputeMs : float) =
            if awaitingFrame then
                awaitingFrame <- false
                frameMs <- (Derive.nowMs () - startMs) :: frameMs
                computeMs <- recomputeMs :: computeMs
                emitStep env (step + 1)

        let private median (xs : float list) =
            match List.sort xs with
            | [] -> 0.0
            | sorted ->
                let n = sorted.Length
                if n % 2 = 1 then sorted.[n / 2] else 0.5 * (sorted.[n / 2 - 1] + sorted.[n / 2])

        // "<median ms to the frame>" for #bench, and the median of the recompute alone.
        let result () = sprintf "%.1f" (median frameMs), sprintf "%.1f" (median computeMs)
