namespace Superprojekt

open Aardvark.Base
open Aardvark.Dom
open Superprojekt
open UpdateHelpers
open Lightsim

module Update =

    let private rad (deg : float) = deg * Constant.RadiansPerDegree

    // Elevation 5° to 89°, distance 1 m to 3 room diagonals.
    let private restPose (s : SceneState) (cam : OrbitState) =
        let c = s.View.Camera
        OrbitState.pose (Derive.v3d c.F) (rad c.Az) (rad c.El) c.Dist
            (V2d(1.0, 3.0 * V3.length s.Room.Size)) (V2d(rad 5.0, rad 89.0)) cam

    let private camera (env : Env<Message>) (msg : OrbitMessage) (model : Model) =
        let cam = OrbitController.update (Env.map CameraMessage env) model.Camera msg
        if obj.ReferenceEquals(cam, model.Camera) then model else { model with Camera = cam }

    let private same (a : obj) (b : obj) = obj.ReferenceEquals(a, b)

    let private loadPreset (env : Env<Message>) (name : string) (mode : int option) (model : Model) =
        match Presets.byName name with
        | None -> showToast env (sprintf "Unknown preset \"%s\"." name) model
        | Some s ->
            let s =
                match mode |> Option.map (fun m -> Edit.setMode m s) with
                | Some (Result.Ok withMode) -> withMode
                | _ -> s
            Columns.requestAll env s
            { model with
                Scene = s
                // The first load replaces a placeholder scene: no undo step for that one.
                History = (if model.Sim.IsSome then History.push model.Scene model.History else model.History)
                Pending = None
                Selection = NoSelection
                Ghost = NoGhost
                LegendEditorOpen = false
                HoverTarget = NoHover
                Camera = restPose s model.Camera }

    // View settings: not an undo step.
    let private viewEdit (env : Env<Message>) (f : SceneState -> Result<SceneState, string>) (model : Model) =
        match f model.Scene with
        | Result.Ok s -> if same s model.Scene then model else { model with Scene = s }
        | Result.Error e -> showToast env e model

    let private apply (model : Model) (op : EditOp) : SceneState -> Result<SceneState, string> =
        match op with
        | AddLight mount -> Edit.addLight model.ActiveLightType mount
        | MoveLight (id, mount) -> Edit.moveLight id mount
        | DeleteLight id -> Edit.deleteLight id
        | SetLightType (id, key) -> Edit.setLightType id key
        | ToggleYaw id -> Edit.toggleYaw id
        | ToggleLock id -> Edit.toggleLock id
        | SetDimming (id, d) -> Edit.setDimming id d
        | AllTo100 -> Edit.allTo100
        | SetDimmings levels -> Edit.setDimmings levels
        | Suggested g -> Suggest.apply g
        | Restore state -> fun s -> Result.Ok { state with View = s.View }
        | AddBox (x0, y0) -> Edit.addBox model.ActiveBoxKind x0 y0
        | MoveBox (id, x0, y0) -> Edit.moveBox id x0 y0
        | RotateBox id -> Edit.rotateBox id
        | DeleteBox id -> Edit.deleteBox id
        | SetBoxFaceZone (id, slot, zone) -> Edit.setBoxFaceZone id slot zone
        | SetReflectance r -> Edit.setReflectance r
        | AddZone (name, target) -> Edit.addZone name target
        | EditZone (id, name, target) -> Edit.editZone id name target
        | DeleteZone id -> Edit.deleteZone id
        | PaintDisc (slot, hit, zone) -> fun s -> Edit.paintDisc slot hit s.View.BrushRadius zone s
        | FillFace (slot, zone) -> Edit.fillFace slot zone

    // Closes an uncommitted live edit as one undo step.
    let private commitPending (model : Model) =
        match model.Pending with
        | None -> model
        | Some before ->
            let s = model.Scene
            if before.Lights = s.Lights && same before.Boxes s.Boxes && before.Room = s.Room
               && same before.RoomPaint s.RoomPaint && same before.Zones s.Zones then { model with Pending = None }
            else { model with Pending = None; History = History.push before model.History }

    // One undo step. A placed object becomes the selection.
    let private commit (env : Env<Message>) (op : EditOp) (model : Model) =
        let model = commitPending model
        match apply model op model.Scene with
        | Result.Ok s when same s model.Scene -> model
        | Result.Ok s ->
            let model = { model with Scene = s; History = History.push model.Scene model.History }
            match op with
            | AddLight _ -> { model with Selection = LightSel s.Lights.[s.Lights.Length - 1].Id }
            | AddBox _ -> { model with Selection = BoxSel s.Boxes.[s.Boxes.Length - 1].Id }
            | AddZone _ -> { model with ActiveZone = Some s.Zones.[s.Zones.Length - 1].Id }
            | _ -> model
        | Result.Error e -> showToast env e model

    let private live (env : Env<Message>) (op : EditOp) (model : Model) =
        match apply model op model.Scene with
        | Result.Ok s when same s model.Scene -> model
        | Result.Ok s -> { model with Scene = s; Pending = (if model.Pending.IsNone then Some model.Scene else model.Pending) }
        | Result.Error e -> showToast env e model

    let private restore (env : Env<Message>) (model : Model) (step : (SceneState * History) option) =
        match step with
        | Some (s, h) ->
            Columns.requestAll env s
            { model with Scene = s; History = h; Ghost = NoGhost }
        | None -> model

    // The parts of a scene that edits change; its view settings are not among them.
    let private sameContent (a : SceneState) (b : SceneState) =
        same a.Lights b.Lights && same a.Boxes b.Boxes && same a.Room b.Room
        && same a.Zones b.Zones && same a.RoomPaint b.RoomPaint

    let private dropPreview (model : Model) =
        if model.Preview.IsNone then model
        else
            PreviewColumns.cancel ()
            { model with Preview = None }

    let private directOnly = "Predicted gain (direct light only)"

    let private startPreview (env : Env<Message>) (label : string) (removedBox : string option) (predictedLabel : string)
                             (predicted : float option) (edit : SceneState -> Result<SceneState, string>)
                             (temporary : Result<SceneState, string>) (model : Model) =
        let model = dropPreview model
        if model.Optimizing then showToast env "The optimizer is still running. Try again in a moment." model
        elif model.Busy || model.Sim.IsNone || model.SimGeoKey <> model.GeoKey then
            showToast env "The simulation is still running. Try again in a moment." model
        else
            match temporary with
            | Result.Error e -> showToast env e model
            | Result.Ok scene ->
                PreviewColumns.request env scene
                { commitPending model with
                    Preview =
                        Some { Label = label; Apply = edit; RemovedBox = removedBox; PredictedLabel = predictedLabel
                               Scene = scene; Sim = None; Predicted = predicted; Simulated = None }
                    Ghost = NoGhost
                    HoverTarget = NoHover }

    let private suggestionAt (model : Model) (list : int) (row : int) : Suggestion option =
        let rows = if list = 1 then defaultArg model.SuggestList1 [||] else model.SuggestList2
        if row >= 0 && row < rows.Length then Some rows.[row] else None

    let private suggestionGhost (s : SceneState) (g : Suggestion) : Ghost =
        match g.Kind, g.Light |> Option.bind (Edit.tryLight s), g.Mount, g.Box |> Option.bind (Edit.tryBox s) with
        | Add, _, Some mount, _ ->
            match g.Type |> Option.bind Catalog.tryLightType with
            | Some t -> LightOutline { Id = ""; Type = t.Key; Mount = mount; Yaw = 0; D = 1.0; Locked = false }
            | None -> NoGhost
        | Move, Some light, Some mount, _ -> LightOutline { light with Mount = mount }
        | (Raise | RemoveLight | LowUtil), Some light, _, _ -> LightOutline light
        | RemoveBox, _, _, Some b -> BoxGhost (b.X0, b.Y0, b.Size, true)
        | _ -> NoGhost

    // Change of E on the region when a light goes: minus its contribution,
    // which the columns give without a simulation.
    let private removalGain (model : Model) (lightId : string) : float option =
        match model.Derived with
        | Some d when same d.Lights model.Scene.Lights ->
            d.Lights |> Array.tryFindIndex (fun x -> x.Id = lightId) |> Option.map (fun j ->
                let texels = if model.Region.IsSome then d.RegionTexels else Region.resolve model.Scene d.Layout d.Fields Deficit
                let adir, aind, _ = Region.lightMeans d.Layout [| d.Cols.[j] |] texels
                -(d.Lights.[j].D * (adir.[0] + aind.[0])))
        | _ -> None

    // A preview is looked at, then applied or cancelled; the scene under it does not change.
    let private changesScene (msg : Message) =
        match msg with
        | Commit _ | Live _ | OnSelection _ | Undo | Redo | LoadPreset _ | SubmitZone _ | RunOptimize _
        | Snapshot | RestoreScenario _ | LoadFile _ -> true
        | _ -> false

    let private cameraOf (cam : OrbitState) : Camera =
        { F = V3.mk cam.center.X cam.center.Y cam.center.Z
          Az = cam.phi * Constant.DegreesPerRadian
          El = cam.theta * Constant.DegreesPerRadian
          Dist = cam.radius }

    // The scene with the camera of the viewport in its view settings, as a
    // snapshot or a file stores it.
    let private withCamera (model : Model) : SceneState =
        match Edit.setCamera (cameraOf model.Camera) model.Scene with
        | Result.Ok s -> s
        | Result.Error _ -> model.Scene

    let private nextCounter (scenarios : Scenario[]) =
        let number (sc : Scenario) =
            match System.Int32.TryParse (sc.Id.TrimStart 'S') with
            | true, n -> n
            | _ -> 0
        1 + (scenarios |> Array.fold (fun m sc -> max m (number sc)) 0)

    let private step (env : Env<Message>) (model : Model) (msg : Message) : Model =
        match msg with
        | _ when model.Preview.IsSome && changesScene msg ->
            showToast env "Apply or cancel the preview first." model
        | CameraMessage msg ->
            if msg = OrbitMessage.Rendered then Bench.frameRendered env model.RecomputeMs
            camera env msg model
        | CameraHome ->
            let c = Layout.defaultCamera model.Scene.Room.Size
            camera env (OrbitMessage.SetTarget(Derive.v3d c.F, c.Dist, rad c.Az, rad c.El)) model
        | CameraTop ->
            camera env (OrbitMessage.SetTarget(model.Camera.center, model.Camera.radius, rad -90.0, rad 89.0)) model
        | CameraFocus ->
            let s = model.Scene
            let target =
                match model.Selection with
                | LightSel id -> Edit.tryLight s id |> Option.map (fun l -> Derive.v3d (Layout.lightPos s l))
                | BoxSel id ->
                    Edit.tryBox s id |> Option.map (fun b ->
                        V3d(b.X0 + b.Size.X * 0.5, b.Y0 + b.Size.Y * 0.5, b.Size.Z * 0.5))
                | NoSelection -> None
            let target = target |> Option.defaultValue (V3d(s.Room.Size.X * 0.5, s.Room.Size.Y * 0.5, 1.0))
            camera env (OrbitMessage.SetTargetCenter(AnimationKind.Tanh, target)) model
        | ShowToast s ->
            showToast env s model
        | ClearToast ->
            if model.Toast.IsNone then model else { model with Toast = None }

        | Start ->
            let preset = ApiConfig.urlParam "preset" |> Option.defaultValue "office"
            let tab =
                match ApiConfig.urlParam "tab" with
                | Some "explain" -> ExplainTab
                | Some "cost" -> CostTab
                | Some "suggestions" -> SuggestionsTab
                | Some "scenarios" -> ScenariosTab
                | _ -> PropertiesTab
            let region = ApiConfig.urlParam "probe" |> Option.bind Region.named
            loadPreset env preset (ApiConfig.urlParam "mode" |> Option.bind Json.parseMode) { model with RightTab = tab; Region = region }
        | LoadPreset name ->
            loadPreset env name None (commitPending model)
        | ColumnsArrived (generation, _, scene, result) ->
            if not (Columns.isCurrent generation) then model
            else
                match result with
                | Result.Error e ->
                    Columns.allLanded false
                    showToast env ("The simulation request failed: " + e) model
                | Result.Ok (n, cols) ->
                    let layout = Layout.build scene
                    if layout.N <> n then
                        Columns.allLanded false
                        showToast env "The simulation result does not match the scene and was dropped." model
                    else
                        Columns.allLanded true
                        { model with
                            Sim = Some { Layout = layout; Cols = Map.ofArray cols }
                            SimGeoKey = Sim.geometryKey scene
                            ColLights = scene.Lights |> Array.map (fun l -> l.Id, l) |> Map.ofArray }
        | LightColumnsArrived (generation, light, result) ->
            match result with
            | Result.Error e ->
                Columns.lightLanded light false
                if Columns.isCurrent generation then showToast env ("The simulation request failed: " + e) model else model
            | Result.Ok (n, cols) ->
                Columns.lightLanded light true
                match model.Sim, Edit.tryLight model.Scene light.Id with
                // Still the configuration the scene has; otherwise the light moved on and is asked for again.
                | Some sim, Some current
                    when Columns.isCurrent generation && n = sim.Layout.N && cols.Length = 1
                         && current.Type = light.Type && current.Mount = light.Mount && current.Yaw = light.Yaw ->
                    { model with
                        Sim = Some { sim with Cols = Map.add light.Id (snd cols.[0]) sim.Cols }
                        ColLights = Map.add light.Id light model.ColLights }
                | _ -> model

        | SetMode mode -> viewEdit env (Edit.setMode mode) model
        | SetExposure e -> viewEdit env (Edit.setExposure e) model
        | SetShowZones on -> viewEdit env (Edit.setShowZones on) model
        | SetShowMounts on -> viewEdit env (Edit.setShowMounts on) model
        | SetBrushRadius r -> viewEdit env (Edit.setBrushRadius r) model
        | SetProbeRadius r -> viewEdit env (Edit.setProbeRadius r) model
        | SetReferenceLevel lx -> viewEdit env (Edit.setReferenceLevel lx) model
        | SetLegend (mode, legend) ->
            match Display.withLegend mode legend model.Scene with
            | Result.Ok s -> { model with Scene = s }
            | Result.Error _ -> { model with LegendRev = model.LegendRev + 1 }
        | ResetLegend mode -> viewEdit env (Edit.setLegend mode None) model
        | RejectLegendInput -> { model with LegendRev = model.LegendRev + 1 }
        | SetLegendEditor on ->
            if model.LegendEditorOpen = on then model else { model with LegendEditorOpen = on }

        | SetHover target ->
            if model.HoverTarget = target then model else { model with HoverTarget = target }

        | SetTool tool ->
            if model.Tool = tool then model else { commitPending model with Tool = tool; Ghost = NoGhost }
        | SetActiveLightType key ->
            if model.Tool = LightTool && model.ActiveLightType = key then model
            else { commitPending model with ActiveLightType = key; Tool = LightTool; Ghost = NoGhost }
        | SetActiveBoxKind key ->
            if model.Tool = BoxTool && model.ActiveBoxKind = key then model
            else { commitPending model with ActiveBoxKind = key; Tool = BoxTool; Ghost = NoGhost }
        | SetActiveZone zone ->
            if model.ActiveZone = zone then model else { model with ActiveZone = zone }
        | SetZoneForm form ->
            if model.ZoneForm = form then model
            else { model with ZoneForm = form; ZoneFormRev = model.ZoneFormRev + 1 }
        | SubmitZone (name, target) ->
            let op =
                match model.ZoneForm with
                | NewZoneForm -> Some (AddZone (name, target))
                | EditZoneForm id -> Some (EditZone (id, name, target))
                | NoZoneForm -> None
            match op with
            | None -> model
            | Some op ->
                // A refused input (toast) keeps the form open.
                match apply model op model.Scene with
                | Result.Ok _ -> { commit env op model with ZoneForm = NoZoneForm }
                | Result.Error e -> showToast env e model
        | SetRightTab tab ->
            if model.RightTab = tab then model else { model with RightTab = tab }
        | Select selection ->
            if model.Selection = selection then model else { model with Selection = selection }
        | SetGhost ghost ->
            if model.Ghost = ghost then model else { model with Ghost = ghost }

        | Commit op -> commit env op model
        | Live op -> live env op model
        | CommitLive -> commitPending model
        | ToolUp ->
            let model = if model.RegionDrag then { model with RegionDrag = false } else model
            match model.Tool, model.Ghost, model.Selection with
            | SelectTool, BoxGhost (x0, y0, _, valid), BoxSel id ->
                let model = { model with Ghost = NoGhost }
                if valid then commit env (MoveBox (id, x0, y0)) model else model
            | _ -> commitPending model
        | OnSelection action ->
            match action, model.Selection with
            | DeleteSelected, LightSel id -> commit env (DeleteLight id) model
            | DeleteSelected, BoxSel id -> commit env (DeleteBox id) model
            | RotateSelected, LightSel id -> commit env (ToggleYaw id) model
            | RotateSelected, BoxSel id -> commit env (RotateBox id) model
            | LockSelected, LightSel id -> commit env (ToggleLock id) model
            | DimSelected delta, LightSel id ->
                match Edit.tryLight model.Scene id with
                | Some l -> commit env (SetDimming (id, round ((l.D + delta) * 100.0) / 100.0)) model
                | None -> model
            | _ -> model
        | Undo ->
            let model = commitPending model
            restore env model (History.undo model.Scene model.History)
        | Redo ->
            let model = commitPending model
            restore env model (History.redo model.Scene model.History)
        | ScriptEnd ->
            Script.processed ()
            model

        | SetRegion region ->
            if model.Region = region && not model.RegionDrag then model else { model with Region = region; RegionDrag = false }
        | DragRegion region ->
            if model.RegionDrag && model.Region = Some region then model
            else { model with Region = Some region; RegionDrag = true }
        | SetLinkHover light ->
            if model.LinkHover = light then model else { model with LinkHover = light }
        | ExplainArrived (generation, result) ->
            Requests.landed ()
            if not (Explain.isCurrent generation) then model
            else
                match result with
                | Result.Ok (shares, list) ->
                    let model = { model with ExplainOcc = Some shares; SuggestList1 = list }
                    // A preview that started before the answer gets its prediction now.
                    match model.Preview with
                    | Some p when p.Predicted.IsNone ->
                        let sole =
                            shares |> Array.tryFind (fun o -> Some o.Id = p.RemovedBox)
                            |> Option.map (fun o -> o.Sole) |> Option.defaultValue 0.0
                        { model with Preview = Some { p with Predicted = Some sole } }
                    | _ -> model
                | Result.Error e ->
                    showToast env ("The explain request failed: " + e) { model with ExplainOcc = Some [||]; SuggestList1 = Some [||] }
        | JointMapArrived (generation, boxId, result) ->
            Requests.landed ()
            if not (JointMap.isCurrent generation) then model
            else
                match result with
                | Result.Ok map -> { model with JointMap = Some (boxId, map) }
                | Result.Error e -> showToast env ("The blocked light of the box could not be computed: " + e) model

        | PreviewWithout boxId ->
            let s = model.Scene
            // A temporary scene, also for a fixed box: Edit.deleteBox refuses those.
            let without =
                if (Edit.tryBox s boxId).IsNone then Result.Error "No such box."
                else Result.Ok { s with Boxes = s.Boxes |> Array.filter (fun b -> b.Id <> boxId) }
            let sole =
                model.ExplainOcc |> Option.map (fun shares ->
                    shares |> Array.tryFind (fun o -> o.Id = boxId) |> Option.map (fun o -> o.Sole) |> Option.defaultValue 0.0)
            startPreview env ("without " + boxId) (Some boxId) directOnly sole (Edit.deleteBox boxId) without model
        | HoverSuggestion target ->
            let ghost =
                match target with
                | Some (list, row) when model.Preview.IsNone ->
                    (match suggestionAt model list row with Some g -> suggestionGhost model.Scene g | None -> NoGhost)
                | _ -> NoGhost
            if model.Ghost = ghost then model else { model with Ghost = ghost }
        | PreviewSuggestion (list, row) ->
            match suggestionAt model list row with
            | None -> model
            | Some g ->
                let predicted, label =
                    match g.Kind, g.Light with
                    | RemoveLight, Some id -> removalGain model id, "Predicted gain"
                    | (Add | Move | RemoveBox), _ -> Some g.Gain, directOnly
                    | _ -> Some g.Gain, "Predicted gain"
                let removed = if g.Kind = RemoveBox then g.Box else None
                startPreview env g.Text removed label predicted (Suggest.apply g) (Suggest.apply g model.Scene) model
        | ApplySuggestion (list, row) ->
            match suggestionAt model list row with
            | None -> model
            | Some { Kind = LowUtil; Light = Some id } ->
                if model.Selection = LightSel id then model else { model with Selection = LightSel id }
            | Some _ when model.Preview.IsSome -> showToast env "Apply or cancel the preview first." model
            | Some g -> { commit env (Suggested g) model with Ghost = NoGhost }
        | PreviewColumnsArrived (generation, result) ->
            Requests.landed ()
            match model.Preview, result with
            | Some p, _ when not (PreviewColumns.isCurrent generation) || p.Sim.IsSome -> model
            | Some p, Result.Ok (n, cols) ->
                let layout = Layout.build p.Scene
                if layout.N <> n then showToast env "The preview result does not match its scene and was dropped." (dropPreview model)
                else { model with Preview = Some { p with Sim = Some { Layout = layout; Cols = Map.ofArray cols } } }
            | Some _, Result.Error e -> showToast env ("The preview request failed: " + e) (dropPreview model)
            | None, _ -> model
        | CancelPreview -> dropPreview model

        | SetUnit u -> viewEdit env (Edit.setUnit u) model
        | RunOptimize zoneCosts ->
            if model.Optimizing then model
            else
                let model = commitPending model
                Optimize.request env model.Scene zoneCosts
                { model with Optimizing = true }
        | OptimizeArrived (zoneCosts, scene, result) ->
            Requests.landed ()
            Optimize.landed ()
            let model = { model with Optimizing = false }
            match result with
            | Result.Error e -> showToast env ("The optimizer request failed: " + e) model
            | Result.Ok _ when not (sameContent scene model.Scene) || model.Preview.IsSome ->
                showToast env "The scene changed while the optimizer ran. Its result was dropped." model
            | Result.Ok answer when zoneCosts -> { model with ZoneCosts = answer.ZoneCosts }
            | Result.Ok answer ->
                let model = commit env (SetDimmings answer.Levels) model
                { model with OptResult = Some answer.Result }
        | ApplyPreview ->
            match model.Preview with
            | Some ({ Sim = Some sim } as p) ->
                match p.Apply model.Scene with
                | Result.Ok s ->
                    // The columns of the preview are the columns of the new scene.
                    Columns.adopt s
                    { model with
                        Preview = None
                        Scene = s
                        History = History.push model.Scene model.History
                        Sim = Some sim
                        SimGeoKey = Sim.geometryKey s
                        ColLights = s.Lights |> Array.map (fun l -> l.Id, l) |> Map.ofArray }
                | Result.Error e -> showToast env e model
            | _ -> model

        | Snapshot ->
            match model.Derived with
            | Some d when model.SimGeoKey = model.GeoKey && same d.Lights model.Scene.Lights ->
                let state = withCamera (commitPending model)
                let id = sprintf "S%d" model.ScenarioCounter
                let sc = { Id = id; Name = id; State = state; Summary = Panels.summary state d.Fields }
                { commitPending model with
                    Scene = state
                    Scenarios = Array.append model.Scenarios [| sc |]
                    ScenarioCounter = model.ScenarioCounter + 1 }
            | _ -> showToast env "The simulation is still running. Try again in a moment." model
        | RenameScenario (id, name) ->
            let name = name.Trim()
            if name = "" then { model with LegendRev = model.LegendRev + 1 }
            else { model with Scenarios = model.Scenarios |> Array.map (fun sc -> if sc.Id = id then { sc with Name = name } else sc) }
        | RestoreScenario id ->
            match model.Scenarios |> Array.tryFind (fun sc -> sc.Id = id) with
            | Some sc ->
                let restored = commit env (Restore sc.State) model
                if same restored.Scene model.Scene then restored
                else
                    Columns.requestAll env restored.Scene
                    { restored with Ghost = NoGhost }
            | None -> model
        | SetReference None ->
            if model.ReferenceId.IsNone then model
            else
                Reference.cancel ()
                { model with ReferenceId = None; ReferenceE = None }
        | SetReference (Some id) ->
            match model.Scenarios |> Array.tryFind (fun sc -> sc.Id = id) with
            | Some sc when model.ReferenceId <> Some id ->
                Reference.request env id sc.State
                { model with ReferenceId = Some id; ReferenceE = None }
            | _ -> model
        | ReferenceArrived (generation, id, scene, result) ->
            Requests.landed ()
            if not (Reference.isCurrent generation) || model.ReferenceId <> Some id then model
            else
                match result with
                | Result.Ok (n, cols) ->
                    let layout = Layout.build scene
                    if layout.N <> n then showToast env "The reference result does not match its scenario and was dropped." { model with ReferenceId = None }
                    else
                        let aligned = Sim.aligned { Layout = layout; Cols = Map.ofArray cols } scene.Lights
                        let fields = Fields.compute scene layout aligned (Fields.colStats layout aligned)
                        { model with ReferenceE = Some (Display.referenceData layout fields.E) }
                | Result.Error e -> showToast env ("The reference could not be simulated: " + e) { model with ReferenceId = None }
        | DeleteScenario id ->
            let rest = model.Scenarios |> Array.filter (fun sc -> sc.Id <> id)
            if rest.Length = model.Scenarios.Length then model
            else
                let model = { model with Scenarios = rest; ScenarioHighlight = (if model.ScenarioHighlight = Some id then None else model.ScenarioHighlight) }
                if model.ReferenceId <> Some id then model
                else
                    Reference.cancel ()
                    { model with ReferenceId = None; ReferenceE = None }
        | HighlightScenario id ->
            if model.ScenarioHighlight = id then model else { model with ScenarioHighlight = id }

        | OpenSaveDialog ->
            let name = "lightdemo-" + System.DateTime.Now.ToString "yyyyMMdd-HHmm"
            { model with FileDialog = SaveDialog name; LegendRev = model.LegendRev + 1 }
        | OpenLoadDialog ->
            Files.list env
            { model with FileDialog = LoadDialog None }
        | CloseFileDialog ->
            if model.FileDialog = NoFileDialog then model else { model with FileDialog = NoFileDialog }
        | SetSaveName name ->
            match model.FileDialog with
            | SaveDialog _ -> { model with FileDialog = SaveDialog (name.Trim()) }
            | _ -> model
        | SavesListed result ->
            match model.FileDialog, result with
            | LoadDialog _, Result.Ok files -> { model with FileDialog = LoadDialog (Some files) }
            | LoadDialog _, Result.Error e -> showToast env ("The stored files could not be listed: " + e) { model with FileDialog = NoFileDialog }
            | _ -> model
        | SaveFile ->
            match model.FileDialog with
            | SaveDialog name ->
                let state = withCamera (commitPending model)
                Files.save env name (Json.fileToJson { Current = state; Scenarios = model.Scenarios; Reference = model.ReferenceId })
                { commitPending model with Scene = state }
            | _ -> model
        | Saved (name, result) ->
            match result with
            | Result.Ok () -> showToast env (sprintf "Saved as %s.json." name) { model with FileDialog = NoFileDialog }
            | Result.Error e -> showToast env ("Saving failed: " + e) model
        | LoadFile name ->
            Files.load env name
            { model with FileDialog = NoFileDialog }
        | FileLoaded (name, result) ->
            match result |> Result.bind Json.fileOfJson with
            | Result.Error e -> showToast env (sprintf "%s could not be loaded: %s" name e) model
            | Result.Ok file ->
                let s = file.Current
                let model = dropPreview model
                Columns.requestAll env s
                let reference = file.Reference |> Option.bind (fun id -> file.Scenarios |> Array.tryFind (fun sc -> sc.Id = id))
                match reference with
                | Some sc -> Reference.request env sc.Id sc.State
                | None -> Reference.cancel ()
                { model with
                    Scene = s
                    History = History.empty
                    Pending = None
                    Selection = NoSelection
                    Ghost = NoGhost
                    Region = None
                    RegionDrag = false
                    HoverTarget = NoHover
                    LegendEditorOpen = false
                    Scenarios = file.Scenarios
                    ScenarioCounter = nextCounter file.Scenarios
                    ScenarioHighlight = None
                    ReferenceId = reference |> Option.map (fun sc -> sc.Id)
                    ReferenceE = None
                    Camera = restPose s model.Camera }

        | SetHelp on ->
            if model.HelpOpen = on then model else { model with HelpOpen = on }
        | RunSelfTest ->
            Files.selfTest env
            { model with SelfTestText = "running" }
        | SelfTestArrived result ->
            { model with SelfTestText = (match result with Result.Ok text -> text.TrimEnd() | Result.Error e -> "The self-test could not be run: " + e) }
        | ExportLog ->
            Files.exportLog env
            model
        | LogExported result ->
            match result with
            | Result.Ok file -> { model with LogFile = file }
            | Result.Error e -> showToast env ("The log could not be exported: " + e) model

        | BenchStep k ->
            match Array.tryHead model.Scene.Lights with
            | None -> model
            | Some light ->
                Bench.stepApplied k
                if k < Bench.steps then viewEdit env (Edit.setDimming light.Id (Bench.level k light.D)) model
                else { model with Bench = Some (Bench.result ()) }

    let private explainInputsSame (a : Model) (b : Model) =
        same a.Scene.Lights b.Scene.Lights && same a.Scene.Boxes b.Scene.Boxes && same a.Scene.Room b.Scene.Room
        && same a.Scene.Zones b.Scene.Zones && same a.Scene.RoomPaint b.Scene.RoomPaint && same a.Region b.Region

    // The Explain tab reads the occluder shares of any region, the Suggestions
    // tab list 1, which exists for a probe region only.
    let private asksExplain (m : Model) = m.RightTab = ExplainTab || (m.RightTab = SuggestionsTab && m.Region.IsSome)

    // List 1 belongs to a region at rest in a committed scene.
    let private wantsList (m : Model) = m.Region.IsSome && not m.RegionDrag && m.Pending.IsNone

    let private reduce (env : Env<Message>) (model : Model) (msg : Message) =
        let m = step env model msg
        let arrival =
            match msg with
            | ColumnsArrived _ | LightColumnsArrived _ -> true
            | _ -> false
        if same m model && not arrival then model
        else
            let s = m.Scene
            let objectsChanged = not (same s.Lights model.Scene.Lights && same s.Boxes model.Scene.Boxes)
            let m =
                if not objectsChanged then m
                else
                    match m.Selection with
                    | LightSel id when (Edit.tryLight s id).IsNone -> { m with Selection = NoSelection }
                    | BoxSel id when (Edit.tryBox s id).IsNone -> { m with Selection = NoSelection }
                    | _ -> m
            let m =
                if same s.Zones model.Scene.Zones then m
                else
                    let gone (id : string) = Edit.zoneIndex s id < 0
                    let m = match m.ActiveZone with Some id when gone id -> { m with ActiveZone = None } | _ -> m
                    let m = match m.ZoneForm with EditZoneForm id when gone id -> { m with ZoneForm = NoZoneForm } | _ -> m
                    match m.Region with
                    | Some (ZoneRegion id) when gone id -> { m with Region = None }
                    | _ -> m
            let m =
                if arrival || objectsChanged || not (same s.Room model.Scene.Room) then
                    let busy = Columns.sync env s m.ColLights
                    if busy = m.Busy then m else { m with Busy = busy }
                else m
            // Occluder shares and list 1: asked for again whenever what they depend
            // on changed while a tab reads them, and once more with the list
            // when a drag or a live edit has ended.
            let m =
                let inputsChanged = not (explainInputsSame model m)
                if asksExplain m && (inputsChanged || not (asksExplain model) || (wantsList m && not (wantsList model))) then
                    Explain.request env s (m.Region |> Option.defaultValue Deficit) (wantsList m)
                    // Shares of the same inputs stay on screen while only the list is added.
                    let keepShares = not inputsChanged && asksExplain model && m.ExplainOcc.IsSome
                    if keepShares && m.SuggestList1.IsNone then m
                    else { m with ExplainOcc = (if keepShares then m.ExplainOcc else None); SuggestList1 = None }
                elif inputsChanged && (m.ExplainOcc.IsSome || m.SuggestList1.IsSome) then
                    { m with ExplainOcc = None; SuggestList1 = None }
                else m
            let m =
                match Derive.jointBox m with
                | Some id when Derive.jointBox model <> Some id || objectsChanged ->
                    JointMap.request env s id
                    if m.JointMap.IsNone then m else { m with JointMap = None }
                | _ -> m
            // Zone costs and the result line describe one scene.
            let m =
                if sameContent s model.Scene then m
                else
                    let keepLine = match msg with OptimizeArrived _ -> true | _ -> false
                    if m.ZoneCosts.IsNone && (keepLine || m.OptResult.IsNone) then m
                    else { m with ZoneCosts = None; OptResult = (if keepLine then m.OptResult else None) }
            // View settings changed under a preview: its scene follows.
            let m =
                match m.Preview with
                | Some p when not (same p.Scene.View s.View) -> { m with Preview = Some { p with Scene = { p.Scene with View = s.View } } }
                | _ -> m
            if same m model then model
            else
                let m = Derive.refresh model m
                // A region that lost all its texels (its box moved or is gone) is dropped:
                // the tab then explains the deficit region instead of an empty one.
                let m =
                    match m.Region, m.Derived with
                    | Some _, Some d when d.RegionTexels.Length = 0 && m.Preview.IsNone && m.SimGeoKey = m.GeoKey ->
                        if m.RightTab = ExplainTab then Explain.request env s Deficit false
                        Derive.refresh m { m with Region = None; RegionDrag = false; ExplainOcc = None; SuggestList1 = None }
                    | _ -> m
                let m =
                    match msg with
                    // A full recompute counts from its request.
                    | ColumnsArrived (_, startMs, _, _) when not (same m.Sim model.Sim) ->
                        { m with RecomputeMs = Derive.nowMs () - startMs }
                    | _ -> m
                let m =
                    if same m.History model.History then m
                    else { m with CanUndo = not m.History.Undo.IsEmpty; CanRedo = not m.History.Redo.IsEmpty }
                let m = if same s.Room.Reflectance m.Reflectance then m else { m with Reflectance = s.Room.Reflectance }
                let m = if same s.Zones m.Zones then m else { m with Zones = s.Zones }
                if same s.View m.ViewSettings then m
                else
                    let legend = Display.legendInfo s
                    { m with ViewSettings = s.View; Legend = (if legend = m.Legend then m.Legend else legend) }

    let update (env : Env<Message>) (model : Model) (msg : Message) =
        let m = reduce env model msg
        if not (same m model) then Log.record model m msg
        Script.poll env m.Scene
        m
