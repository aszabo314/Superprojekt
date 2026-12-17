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

    let mutable private loadingDone = false

    // The hidden marker the smoke and shader-precompile scripts wait for.
    let markLoadingDone () =
        if not loadingDone then
            loadingDone <- true
            let d = Window.Document.CreateElement("div")
            d.Id <- "loading-done"
            d.Style.Visibility <- "hidden"
            d.Style.Position <- "fixed"
            d.Style.PointerEvents <- "none"
            Window.Document.Body.AppendChild(d) |> ignore

    let mutable private columnsGeneration = 0

    let isCurrentColumns (generation : int) = generation = columnsGeneration

    // All columns of a scene. A newer request outdates the response of an older one.
    let requestColumns (env : Env<Message>) (scene : SceneState) =
        columnsGeneration <- columnsGeneration + 1
        let generation = columnsGeneration
        let t0 = Derive.nowMs ()
        async {
            try
                let! r = Query.columns ApiConfig.apiBase.Value scene None
                env.Emit [ColumnsArrived(generation, t0, r)]
            with e ->
                env.Emit [ColumnsArrived(generation, t0, Result.Error e.Message)]
        } |> Async.StartImmediate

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
