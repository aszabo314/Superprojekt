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

    let private step (env : Env<Message>) (model : Model) (msg : Message) : Model =
        match msg with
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
            loadPreset env preset (ApiConfig.urlParam "mode" |> Option.bind Json.parseMode) { model with RightTab = tab }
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
                            ColLights = scene.Lights |> Array.map (fun l -> l.Id, l) |> Map.ofArray
                            SurfaceGeo = Derive.surface layout
                            EdgeLines = Derive.edges layout }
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

        | BenchStep k ->
            match Array.tryHead model.Scene.Lights with
            | None -> model
            | Some light ->
                Bench.stepApplied k
                if k < Bench.steps then viewEdit env (Edit.setDimming light.Id (Bench.level k light.D)) model
                else { model with Bench = Some (Bench.result ()) }

    let update (env : Env<Message>) (model : Model) (msg : Message) =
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
                    match m.ZoneForm with EditZoneForm id when gone id -> { m with ZoneForm = NoZoneForm } | _ -> m
            let m =
                if arrival || objectsChanged || not (same s.Room model.Scene.Room) then
                    let busy = Columns.sync env s m.ColLights
                    if busy = m.Busy then m else { m with Busy = busy }
                else m
            if same m model then model
            else
                let m = Derive.refresh model m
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
