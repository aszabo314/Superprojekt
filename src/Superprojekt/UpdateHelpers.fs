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
            | _ -> []

        // 0 = not started, 1 = dispatched, 2 = processed by the reducer, 3 = reported
        let mutable private state = 0

        let start (env : Env<Message>) (scene : SceneState) =
            if state = 0 then
                match ApiConfig.urlParam "script" with
                | Some name ->
                    state <- 1
                    env.Emit (sequence name scene @ [ScriptEnd])
                | None -> state <- 3

        let processed () = if state = 1 then state <- 2

        // #script-done appears once every request the script caused has landed.
        let frameRendered () =
            if state = 2 && Columns.idle () then
                state <- 3
                mark "script-done"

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
