namespace Superprojekt

open FSharp.Data.Adaptive
open Aardvark.Dom
open Lightsim

module GuiTopBar =

    let private modeLabel (m : int) = sprintf "V%d  %s" m Display.modeNames.[m]

    let topBar (env : Env<Message>) (model : AdaptiveModel) =
        let setting (f : ViewSettings -> 'T) = model.ViewSettings |> AVal.map f
        let mode = setting (fun v -> v.Mode)
        let unit = setting (fun v -> v.Unit)
        let presets =
            [ "preset-office", "Office", AVal.constant false, (fun () -> env.Emit [LoadPreset "office"])
              "preset-hall",   "Hall",   AVal.constant false, (fun () -> env.Emit [LoadPreset "hall"]) ]
        let modes =
            [ for m in 0 .. 10 ->
                sprintf "mode-V%d" m, modeLabel m, (mode |> AVal.map ((=) m)), (fun () -> env.Emit [SetMode m]) ]
        let choice (cls : string) (id : string) (text : string) (hint : string) (active : aval<bool>) (msg : Message) =
            button {
                Attribute("id", id)
                Attribute("title", hint)
                Class cls
                Primitives.classWhen (cls + "-active") active
                Dom.OnClick(fun _ -> env.Emit [msg])
                text
            }
        let toolButton (id : string) (text : string) (hint : string) (tool : Tool) =
            choice "tb-btn" id text hint (model.Tool |> AVal.map ((=) tool)) (SetTool tool)
        let unitButton (id : string) (u : PowerUnit) (hint : string) =
            choice "cbb-btn" id (Emission.unitLabel u) hint (unit |> AVal.map ((=) u)) (SetUnit u)
        let barButton (id : string) (text : string) (hint : string) (enabled : aval<bool>) (msg : Message) =
            Primitives.tbButton id hint enabled text (fun () -> env.Emit [msg])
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
            barButton "btn-undo" "Undo" "Undo (Ctrl+Z)" model.CanUndo Undo
            barButton "btn-redo" "Redo" "Redo (Ctrl+Y)" model.CanRedo Redo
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
            Primitives.compactToggle "Zones" (setting (fun v -> v.ShowZones)) (fun () ->
                env.Emit [SetShowZones (not (AVal.force model.ViewSettings).ShowZones)])
            Primitives.compactToggle "Mounting points" (setting (fun v -> v.ShowMounts)) (fun () ->
                env.Emit [SetShowMounts (not (AVal.force model.ViewSettings).ShowMounts)])
            span { Class "tb-sep" }
            barButton "btn-save" "Save" "Store the scene and the scenarios on the server" Primitives.always OpenSaveDialog
            barButton "btn-load" "Load" "Load a stored file" Primitives.always OpenLoadDialog
            barButton "btn-help" "Help" "Controls, keys, self-test, log (H)" Primitives.always (SetHelp true)
        }
