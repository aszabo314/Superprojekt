namespace Superprojekt

open FSharp.Data.Adaptive
open Aardvark.Dom
open Lightsim

module GuiTopBar =

    let private modeLabel (m : int) = sprintf "V%d  %s" m Display.modeNames.[m]

    let topBar (env : Env<Message>) (model : AdaptiveModel) =
        let mode = model.ViewSettings |> AVal.map (fun v -> v.Mode)
        let showZones = model.ViewSettings |> AVal.map (fun v -> v.ShowZones)
        let exposure = model.ViewSettings |> AVal.map (fun v -> v.Exposure)
        let presets =
            [ "preset-office", "Office", AVal.constant false, (fun () -> env.Emit [LoadPreset "office"])
              "preset-hall",   "Hall",   AVal.constant false, (fun () -> env.Emit [LoadPreset "hall"]) ]
        let modes =
            [ for m in 0 .. 10 ->
                sprintf "mode-V%d" m, modeLabel m, (mode |> AVal.map (fun x -> x = m)), (fun () -> env.Emit [SetMode m]) ]
        div {
            Class "top-bar"
            span { Class "tb-title"; "Light demonstrator" }
            Primitives.menu (AVal.constant "Preset") presets
            span { Class "tb-sep" }
            span { Class "tb-label"; "Display" }
            Primitives.menu (mode |> AVal.map modeLabel) modes
            Primitives.compactToggle "Zones" showZones (fun () ->
                env.Emit [SetShowZones (not (AVal.force model.ViewSettings).ShowZones)])
            div {
                Class "tb-slider"
                Primitives.inlineSlider "Exposure" -3.0 3.0 0.1 (sprintf "%.1f") exposure (fun e -> env.Emit [SetExposure e])
            }
        }
