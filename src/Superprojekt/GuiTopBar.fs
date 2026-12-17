namespace Superprojekt

open FSharp.Data.Adaptive
open Aardvark.Dom
open Lightsim

module GuiTopBar =

    let private modeLabel (m : int) = sprintf "V%d  %s" m Display.modeNames.[m]

    let topBar (env : Env<Message>) (model : AdaptiveModel) =
        let mode = model.ViewSettings |> AVal.map (fun v -> v.Mode)
        let showZones = model.ViewSettings |> AVal.map (fun v -> v.ShowZones)
        let showMounts = model.ViewSettings |> AVal.map (fun v -> v.ShowMounts)
        let presets =
            [ "preset-office", "Office", AVal.constant false, (fun () -> env.Emit [LoadPreset "office"])
              "preset-hall",   "Hall",   AVal.constant false, (fun () -> env.Emit [LoadPreset "hall"]) ]
        let modes =
            [ for m in 0 .. 10 ->
                sprintf "mode-V%d" m, modeLabel m, (mode |> AVal.map (fun x -> x = m)), (fun () -> env.Emit [SetMode m]) ]
        let toolButton (id : string) (text : string) (hint : string) (tool : Tool) =
            button {
                Attribute("id", id)
                Attribute("title", hint)
                Class "tb-btn"
                Primitives.classWhen "tb-btn-active" (model.Tool |> AVal.map (fun t -> t = tool))
                Dom.OnClick(fun _ -> env.Emit [SetTool tool])
                text
            }
        let historyButton (id : string) (text : string) (hint : string) (enabled : aval<bool>) (msg : Message) =
            button {
                Attribute("id", id)
                Attribute("title", hint)
                Class "tb-btn"
                enabled |> AVal.map (fun on -> if on then None else Some (Attribute("disabled", "disabled")))
                Dom.OnClick(fun _ -> env.Emit [msg])
                text
            }
        let unit = model.ViewSettings |> AVal.map (fun v -> v.Unit)
        let unitButton (id : string) (u : PowerUnit) (hint : string) =
            button {
                Attribute("id", id)
                Attribute("title", hint)
                Class "cbb-btn"
                Primitives.classWhen "cbb-btn-active" (unit |> AVal.map (fun x -> x = u))
                Dom.OnClick(fun _ -> env.Emit [SetUnit u])
                Emission.unitLabel u
            }
        div {
            Class "top-bar"
            span { Class "tb-title"; "Light demonstrator" }
            Primitives.menu (AVal.constant "Preset") presets
            span { Class "tb-sep" }
            toolButton "tool-select" "Select" "Select and move (V)" SelectTool
            toolButton "tool-light" "Light" "Place a light (L)" LightTool
            toolButton "tool-box" "Box" "Place a box (B)" BoxTool
            toolButton "tool-paint" "Paint" "Paint a zone: drag on room faces, click a box face; Alt erases, Shift+click fills (P)" PaintTool
            toolButton "tool-probe" "Probe" "Probe a region: click or drag on a face, Shift+click takes the whole zone, Esc clears (R)" ProbeTool
            span { Class "tb-sep" }
            historyButton "btn-undo" "Undo" "Undo (Ctrl+Z)" model.CanUndo Undo
            historyButton "btn-redo" "Redo" "Redo (Ctrl+Y)" model.CanRedo Redo
            span { Class "tb-sep" }
            span { Class "tb-label"; "Display" }
            Primitives.menu (mode |> AVal.map modeLabel) modes
            span { Class "tb-label"; "Unit" }
            div {
                Class "cbb"
                unitButton "unit-W" Watt "Power in watts"
                unitButton "unit-kWh" KwhYear "Energy per year"
                unitButton "unit-EUR" EurYear "Energy cost per year"
            }
            Primitives.compactToggle "Zones" showZones (fun () ->
                env.Emit [SetShowZones (not (AVal.force model.ViewSettings).ShowZones)])
            Primitives.compactToggle "Mounting points" showMounts (fun () ->
                env.Emit [SetShowMounts (not (AVal.force model.ViewSettings).ShowMounts)])
            span { Class "tb-sep" }
            historyButton "btn-save" "Save" "Store the scene and the scenarios on the server" (AVal.constant true) OpenSaveDialog
            historyButton "btn-load" "Load" "Load a stored file" (AVal.constant true) OpenLoadDialog
            historyButton "btn-help" "Help" "Controls, keys, self-test, log (H)" (AVal.constant true) (SetHelp true)
        }
