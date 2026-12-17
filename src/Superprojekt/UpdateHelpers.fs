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

    // Columns of the reference scenario of V10.
    module Reference =
        let mutable private generation = 0

        let isCurrent (g : int) = g = generation

        let cancel () = generation <- generation + 1

        let request (env : Env<Message>) (id : string) (scene : SceneState) =
            generation <- generation + 1
            let g = generation
            Requests.started ()
            async {
                try
                    let! r = Query.columns ApiConfig.apiBase.Value scene None
                    env.Emit [ReferenceArrived(g, id, scene, r)]
                with e ->
                    env.Emit [ReferenceArrived(g, id, scene, Result.Error e.Message)]
            } |> Async.StartImmediate

    // The session log: what happened since the page started. Texts the user
    // typed (scenario and file names) stay out of it.
    module Log =
        type Value =
            | Text of string
            | Number of float

        let private events = ResizeArray<float * string * (string * Value) list>()

        let add (kind : string) (data : (string * Value) list) = events.Add((Derive.nowMs (), kind, data))

        let json () =
            Json.toText (fun w ->
                w.WriteStartArray()
                for (t, kind, data) in events do
                    w.WriteStartObject()
                    w.WriteNumber("t", round t)
                    w.WriteString("type", kind)
                    w.WriteStartObject "data"
                    for (key, value) in data do
                        match value with
                        | Text s -> w.WriteString(key, s)
                        | Number x -> w.WriteNumber(key, x)
                    w.WriteEndObject()
                    w.WriteEndObject()
                w.WriteEndArray())

        let private edit (after : Model) (op : EditOp) =
            let last (ids : string[]) = if ids.Length > 0 then ids.[ids.Length - 1] else ""
            let s = after.Scene
            let kind, id =
                match op with
                | AddLight _ -> "addLight", last (s.Lights |> Array.map (fun l -> l.Id))
                | MoveLight (id, _) -> "moveLight", id
                | DeleteLight id -> "deleteLight", id
                | SetLightType (id, _) -> "lightType", id
                | ToggleYaw id -> "yaw", id
                | ToggleLock id -> "lock", id
                | SetDimming (id, _) -> "dimming", id
                | AllTo100 -> "allTo100", ""
                | SetDimmings _ -> "dimmings", ""
                | Suggested g -> "suggestion", Suggest.kindName g.Kind
                | Restore _ -> "restore", ""
                | AddBox _ -> "addBox", last (s.Boxes |> Array.map (fun b -> b.Id))
                | MoveBox (id, _, _) -> "moveBox", id
                | RotateBox id -> "rotateBox", id
                | DeleteBox id -> "deleteBox", id
                | SetBoxFaceZone (id, _, _) -> "boxFaceZone", id
                | SetReflectance _ -> "reflectance", ""
                | AddZone _ -> "addZone", last (s.Zones |> Array.map (fun z -> z.Id))
                | EditZone (id, _, _) -> "editZone", id
                | DeleteZone id -> "deleteZone", id
                | PaintDisc _ -> "paint", ""
                | FillFace _ -> "fillFace", ""
            add "edit" [ "kind", Text kind; "id", Text id ]

        // The op of the live edit that CommitLive or ToolUp closes.
        let mutable private liveOp : EditOp option = None

        // Called after every message that changed the model.
        let record (before : Model) (after : Model) (msg : Message) =
            if before.Tool <> after.Tool then add "tool" [ "tool", Text (sprintf "%A" after.Tool) ]
            if before.Selection <> after.Selection then
                match after.Selection with
                | LightSel id -> add "select" [ "kind", Text "light"; "id", Text id ]
                | BoxSel id -> add "select" [ "kind", Text "box"; "id", Text id ]
                | NoSelection -> add "select" [ "kind", Text "none" ]
            if before.Scene.View.Mode <> after.Scene.View.Mode then add "mode" [ "mode", Number (float after.Scene.View.Mode) ]
            if before.RightTab <> after.RightTab then add "tab" [ "tab", Text (sprintf "%A" after.RightTab) ]
            let edited = not (obj.ReferenceEquals(before.History, after.History))
            let scenario (action : string) (id : string) = add "scenario" [ "action", Text action; "id", Text id ]
            match msg with
            | Live op -> liveOp <- Some op
            | Commit op when edited -> edit after op
            | (CommitLive | ToolUp) when edited ->
                match liveOp, before.Selection with
                | Some op, _ -> edit after op
                | None, BoxSel id -> edit after (MoveBox (id, 0.0, 0.0))
                | None, _ -> ()
                liveOp <- None
            | OnSelection _ when edited -> add "edit" [ "kind", Text "key"; "id", Text (match before.Selection with LightSel id | BoxSel id -> id | NoSelection -> "") ]
            | SubmitZone _ when edited -> add "edit" [ "kind", Text "zone"; "id", Text "" ]
            | Undo when edited -> add "undo" []
            | Redo when edited -> add "redo" []
            | (Start | LoadPreset _) when edited || before.Scene.Name <> after.Scene.Name -> add "preset" [ "name", Text after.Scene.Name ]
            | SetLegend (mode, _) | ResetLegend mode when not (obj.ReferenceEquals(before.Scene, after.Scene)) -> add "legend" [ "mode", Number (float mode) ]
            | (PreviewWithout _ | PreviewSuggestion _) when after.Preview.IsSome && not (obj.ReferenceEquals(before.Preview, after.Preview)) ->
                add "preview" [ "edit", Text after.Preview.Value.Label ]
            | ApplyPreview when edited -> add "apply" [ "edit", Text (match before.Preview with Some p -> p.Label | None -> "") ]
            | ApplySuggestion _ when edited -> add "apply" [ "edit", Text "suggestion" ]
            | OptimizeArrived (false, _, Result.Ok answer) when edited ->
                let r = answer.Result
                add "optimize" [ "powerBefore", Number r.PowerBefore; "powerAfter", Number r.PowerAfter
                                 "fulfilmentBefore", Number r.FulfilmentBefore; "fulfilmentAfter", Number r.FulfilmentAfter ]
            | Snapshot when after.Scenarios.Length > before.Scenarios.Length -> scenario "snapshot" after.Scenarios.[after.Scenarios.Length - 1].Id
            | RestoreScenario id when edited -> scenario "restore" id
            | SetReference id when before.ReferenceId <> after.ReferenceId -> scenario "reference" (defaultArg id "")
            | DeleteScenario id when after.Scenarios.Length < before.Scenarios.Length -> scenario "delete" id
            | RenameScenario (id, _) when not (obj.ReferenceEquals(before.Scenarios, after.Scenarios)) -> scenario "rename" id
            | Saved (_, Result.Ok ()) -> add "save" [ "scenarios", Number (float after.Scenarios.Length) ]
            | FileLoaded _ when not (obj.ReferenceEquals(before.Scene, after.Scene)) -> add "load" [ "scenarios", Number (float after.Scenarios.Length) ]
            | (ToolUp | SetRegion (Some _)) when (before.RegionDrag || not (obj.ReferenceEquals(before.Region, after.Region))) && after.Region.IsSome ->
                match after.Derived with
                | Some d when d.RegionTexels.Length > 0 ->
                    let rs = Region.stats after.Scene d.Layout d.Fields d.RegionTexels
                    add "region" [ "face", Text (String.concat " " rs.FaceKeys); "x", Number rs.Centroid.X; "y", Number rs.Centroid.Y
                                   "z", Number rs.Centroid.Z; "area", Number rs.Area ]
                | _ -> ()
            | _ -> ()

    // Save, load, self-test and log export; each answer lands as a message.
    module Files =
        let private run (env : Env<Message>) (work : Async<'T>) (answer : Result<'T, string> -> Message) =
            async {
                try
                    let! r = work
                    env.Emit [answer (Result.Ok r)]
                with e ->
                    env.Emit [answer (Result.Error e.Message)]
            } |> Async.StartImmediate

        let list (env : Env<Message>) = run env (Query.listSaves ApiConfig.apiBase.Value) SavesListed
        let save (env : Env<Message>) (name : string) (json : string) =
            run env (Query.putSave ApiConfig.apiBase.Value name json) (fun r -> Saved (name, r))
        let load (env : Env<Message>) (name : string) =
            run env (Query.getSave ApiConfig.apiBase.Value name) (fun r -> FileLoaded (name, r))
        let selfTest (env : Env<Message>) = run env (Query.selfTest ApiConfig.apiBase.Value) SelfTestArrived
        let exportLog (env : Env<Message>) = run env (Query.postLog ApiConfig.apiBase.Value (Log.json ())) LogExported

    // script=<name>: fixed message sequences, dispatched after the first
    // load. A later stage waits until the requests of the one before have
    // landed. The sequences double as demo scripts.
    module Script =

        let private stages (name : string) (s : SceneState) : Message list list =
            match name with
            // A panel at mounting point (ix 10, iy 6).
            | "edit1" -> [ [ SetActiveLightType "PANEL"; Commit (AddLight (6 * s.Mount.Nx + 10)); SetTool SelectTool ] ]
            // A new zone on the far wall in y.
            | "paint1" ->
                [ [ Commit (AddZone ("Test", 300.0))
                    Commit (FillFace (Array.findIndex (fun n -> n = "wall_y1") Layout.roomFaceNames, s.Zones.Length)) ] ]
            | "previewSB1" -> [ [ PreviewWithout "SB1" ] ]
            | "optimize1" -> [ [ RunOptimize false ] ]
            | "applyFirst" -> [ [ ApplySuggestion (1, 0) ] ]
            // Two snapshots around an optimizer run, the first one as the reference of V10.
            | "scen1" -> [ [ Snapshot; RunOptimize false ]; [ Snapshot; SetReference (Some "S1") ]; [ SetMode 10 ] ]
            | _ -> [ [] ]

        // 0 = before the first picture, 1 = waiting for the page to settle,
        // 2 = a stage is dispatched, 3 = reported or no script
        let mutable private state = 0
        let mutable private remaining : Message list list option = None

        // Runs after every message, since an answer need not cause a frame.
        // A stage starts from the settled page (what the URL or the stage
        // before asked for has its answers), and #script-done appears once
        // every request of the last stage has landed.
        let poll (env : Env<Message>) (scene : SceneState) =
            if state = 1 && Columns.idle () && Requests.idle () then
                let rest = remaining |> Option.defaultWith (fun () -> stages (ApiConfig.urlParam "script" |> Option.defaultValue "") scene)
                match rest with
                | stage :: later ->
                    remaining <- Some later
                    state <- 2
                    // Deferred: this may run inside the reducer.
                    task {
                        do! System.Threading.Tasks.Task.Delay 1
                        env.Emit (stage @ [ScriptEnd])
                    } |> ignore
                | [] ->
                    state <- 3
                    mark "script-done"

        // The first colours are on screen.
        let start (env : Env<Message>) (scene : SceneState) =
            if state = 0 then
                state <- (if (ApiConfig.urlParam "script").IsSome then 1 else 3)
                poll env scene

        let processed () = if state = 2 then state <- 1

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
