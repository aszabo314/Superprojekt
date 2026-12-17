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

    let private loadPreset (env : Env<Message>) (name : string) (mode : int option) (model : Model) =
        match Presets.byName name with
        | None -> showToast env (sprintf "Unknown preset \"%s\"." name) model
        | Some s ->
            let s =
                match mode with
                | Some m -> { s with View = { s.View with Mode = m } }
                | None -> s
            requestColumns env s
            { model with
                Scene = s
                Busy = true
                LegendEditorOpen = false
                HoverTarget = NoHover
                Camera = restPose s model.Camera }

    let private edit (env : Env<Message>) (f : SceneState -> Result<SceneState, string>) (model : Model) =
        match f model.Scene with
        | Result.Ok s -> { model with Scene = s }
        | Result.Error e -> showToast env e model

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
            let size = model.Scene.Room.Size
            camera env (OrbitMessage.SetTargetCenter(AnimationKind.Tanh, V3d(size.X * 0.5, size.Y * 0.5, 1.0))) model
        | ShowToast s ->
            showToast env s model
        | ClearToast ->
            if model.Toast.IsNone then model else { model with Toast = None }

        | Start ->
            let preset = ApiConfig.urlParam "preset" |> Option.defaultValue "office"
            loadPreset env preset (ApiConfig.urlParam "mode" |> Option.bind Json.parseMode) model
        | LoadPreset name ->
            loadPreset env name None model
        | ColumnsArrived (generation, _, result) ->
            if not (isCurrentColumns generation) then model
            else
                match result with
                | Result.Error e ->
                    showToast env ("The simulation request failed: " + e) { model with Busy = false }
                | Result.Ok (n, cols) ->
                    let layout = Layout.build model.Scene
                    if layout.N <> n then
                        showToast env "The simulation result does not match the scene and was dropped." { model with Busy = false }
                    else
                        { model with
                            Sim = Some { Layout = layout; Cols = Map.ofArray cols }
                            SimGeoKey = Sim.geometryKey model.Scene
                            Busy = false
                            SurfaceGeo = Derive.surface layout
                            EdgeLines = Derive.edges layout }

        | SetMode mode -> edit env (Edit.setMode mode) model
        | SetExposure e -> edit env (Edit.setExposure e) model
        | SetShowZones on -> edit env (Edit.setShowZones on) model
        | SetLegend (mode, legend) ->
            match Display.withLegend mode legend model.Scene with
            | Result.Ok s -> { model with Scene = s }
            | Result.Error _ -> { model with LegendRev = model.LegendRev + 1 }
        | ResetLegend mode -> edit env (Edit.setLegend mode None) model
        | RejectLegendInput -> { model with LegendRev = model.LegendRev + 1 }
        | SetLegendEditor on ->
            if model.LegendEditorOpen = on then model else { model with LegendEditorOpen = on }

        | SetHover target ->
            if model.HoverTarget = target then model else { model with HoverTarget = target }

        | BenchStep k ->
            match Array.tryHead model.Scene.Lights with
            | None -> model
            | Some light ->
                Bench.stepApplied k
                if k < Bench.steps then edit env (Edit.setDimming light.Id (Bench.level k light.D)) model
                else { model with Bench = Some (Bench.result ()) }

    let update (env : Env<Message>) (model : Model) (msg : Message) =
        let m = step env model msg
        if obj.ReferenceEquals(m, model) then model
        else
            let m = Derive.refresh model m
            let m =
                match msg with
                // A full recompute counts from its request.
                | ColumnsArrived (_, startMs, _) when not (obj.ReferenceEquals(m.Sim, model.Sim)) ->
                    { m with RecomputeMs = Derive.nowMs () - startMs }
                | _ -> m
            if obj.ReferenceEquals(m.Scene.View, m.ViewSettings) then m
            else
                let legend = Display.legendInfo m.Scene
                { m with ViewSettings = m.Scene.View; Legend = (if legend = m.Legend then m.Legend else legend) }
