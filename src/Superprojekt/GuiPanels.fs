namespace Superprojekt

open FSharp.Data.Adaptive
open Aardvark.Dom
open Lightsim

// Left panel (palettes, room, view) and right panel (tabs).
module GuiPanels =

    let private section (text : string) = div { Class "pn-title"; text }

    let private paletteItem (color : string) (name : string) (detail : string) (active : aval<bool>) (onClick : unit -> unit) =
        button {
            Class "pn-item"
            Primitives.classWhen "pn-item-active" active
            Dom.OnClick(fun _ -> onClick ())
            span { Class "pn-swatch"; Style [Background color] }
            span { Class "pn-name"; name }
            span { Class "pn-detail"; detail }
        }

    let leftPanel (env : Env<Message>) (model : AdaptiveModel) =
        let lights =
            Catalog.lightTypes |> Array.toList |> List.map (fun t ->
                let active = (model.Tool, model.ActiveLightType) ||> AVal.map2 (fun tool key -> tool = LightTool && key = t.Key)
                paletteItem t.Color t.Name (sprintf "%.0f lm" t.Flux) active (fun () -> env.Emit [SetActiveLightType t.Key]))
        let boxes =
            Catalog.boxKinds |> Array.filter (fun k -> k.Movable) |> Array.toList |> List.map (fun k ->
                let active = (model.Tool, model.ActiveBoxKind) ||> AVal.map2 (fun tool key -> tool = BoxTool && key = k.Key)
                let name = k.Key.Substring(0, 1).ToUpperInvariant() + k.Key.Substring 1
                paletteItem k.Color name (sprintf "%.1f × %.1f × %.1f" k.Size.X k.Size.Y k.Size.Z) active (fun () ->
                    env.Emit [SetActiveBoxKind k.Key]))
        let reflectance (label : string) (get : Reflectance -> float) (set : Reflectance -> float -> Reflectance) =
            Primitives.releaseSlider label 0.05 0.90 0.05 2 (model.Reflectance |> AVal.map get) (fun v ->
                env.Emit [Commit (SetReflectance (set (AVal.force model.Reflectance) v))])
        let exposure = model.ViewSettings |> AVal.map (fun v -> v.Exposure)
        div {
            Class "left-panel"
            section "Light types"
            div { Class "pn-list"; AList.ofList lights }
            section "Box kinds"
            div { Class "pn-list"; AList.ofList boxes }
            section "Room reflectance"
            reflectance "Ceiling" (fun r -> r.Ceiling) (fun r v -> { r with Ceiling = v })
            reflectance "Walls" (fun r -> r.Walls) (fun r v -> { r with Walls = v })
            reflectance "Floor" (fun r -> r.Floor) (fun r v -> { r with Floor = v })
            section "Shaded view"
            Primitives.inlineSlider "Exposure" -3.0 3.0 0.1 (sprintf "%.1f") exposure (fun e -> env.Emit [SetExposure e])
        }

    let private actionButton (text : string) (onClick : unit -> unit) =
        button { Class "tb-btn"; Dom.OnClick(fun _ -> onClick ()); text }

    let private properties (env : Env<Message>) (model : AdaptiveModel) =
        let props = model.Props
        let light = props |> AVal.map (function LightProps p -> Some p | _ -> None)
        let box = props |> AVal.map (function BoxProps p -> Some p | _ -> None)
        let lightText (f : LightPropsVM -> string) = light |> AVal.map (function Some p -> f p | None -> "")
        let boxText (f : BoxPropsVM -> string) = box |> AVal.map (function Some p -> f p | None -> "")
        let onLight (f : string -> Message) =
            match AVal.force props with
            | LightProps p -> env.Emit [f p.Id]
            | _ -> ()
        let onBox (f : string -> Message) =
            match AVal.force props with
            | BoxProps p -> env.Emit [f p.Id]
            | _ -> ()
        let typeOptions = Catalog.lightTypes |> Array.map (fun t -> t.Key, t.Name)
        let zoneOptions =
            model.Zones |> AVal.map (fun zones ->
                Array.append [| "-1", "none" |] (zones |> Array.mapi (fun i z -> string i, z.Name)))
        let movable = box |> AVal.map (function Some p -> p.Movable | None -> false)
        div {
            Class "rp-content"
            Primitives.showWhen (model.RightTab |> AVal.map (fun t -> t = PropertiesTab))
            div {
                Class "rp-group"
                Primitives.showWhen (props |> AVal.map (fun p -> p = NoProps))
                div { Class "rp-hint"; "Nothing selected. Click a light or a box in the view." }
                div { Class "rp-buttons"; actionButton "All lights to 100 %" (fun () -> env.Emit [Commit AllTo100]) }
            }
            div {
                Class "rp-group"
                Primitives.showWhen (light |> AVal.map Option.isSome)
                div { Class "rp-head"; lightText (fun p -> "Light " + p.Id) }
                Primitives.dropdown "Type" (AVal.constant typeOptions) (lightText (fun p -> p.Type)) (fun key ->
                    onLight (fun id -> Commit (SetLightType (id, key))))
                Primitives.labelled "Mounting point" (lightText (fun p -> p.Mount))
                Primitives.dragSlider "Dimming [%]" 0.0 100.0 1.0 (sprintf "%.0f")
                    (light |> AVal.map (function Some p -> p.D * 100.0 | None -> 0.0))
                    (fun v -> onLight (fun id -> Live (SetDimming (id, v / 100.0))))
                    (fun () -> env.Emit [CommitLive])
                div {
                    Class "rp-toggles"
                    Primitives.compactToggle "Rotated by 90°" (light |> AVal.map (function Some p -> p.Yaw <> 0 | None -> false)) (fun () ->
                        onLight (fun id -> Commit (ToggleYaw id)))
                    Primitives.compactToggle "Locked" (light |> AVal.map (function Some p -> p.Locked | None -> false)) (fun () ->
                        onLight (fun id -> Commit (ToggleLock id)))
                }
                Primitives.labelled "Power" (lightText (fun p -> p.Power))
                Primitives.labelled "Utilisation" (lightText (fun p -> p.Utilisation))
                Primitives.labelled "Removal check" (lightText (fun p -> p.Removal))
                div {
                    Class "rp-buttons"
                    actionButton "Delete" (fun () -> onLight (fun id -> Commit (DeleteLight id)))
                    actionButton "Show contribution" (fun () -> env.Emit [SetMode 7])
                }
            }
            div {
                Class "rp-group"
                Primitives.showWhen (box |> AVal.map Option.isSome)
                div { Class "rp-head"; boxText (fun p -> "Box " + p.Id) }
                Primitives.labelled "Kind" (boxText (fun p -> if p.Movable then p.Kind else p.Kind + " (fixed)"))
                Primitives.labelled "Position [m]" (boxText (fun p -> p.Position))
                Primitives.labelled "Size" (boxText (fun p -> p.Size))
                Primitives.dropdown "Zone of the top" zoneOptions (box |> AVal.map (function Some p -> string p.TopZone | None -> "-1")) (fun v ->
                    match System.Int32.TryParse v with
                    | true, zone -> onBox (fun id -> Commit (SetBoxTopZone (id, zone)))
                    | _ -> ())
                div {
                    Class "rp-buttons"
                    div {
                        Class "rp-buttons"
                        Primitives.showWhen movable
                        actionButton "Rotate" (fun () -> onBox (fun id -> Commit (RotateBox id)))
                        actionButton "Delete" (fun () -> onBox (fun id -> Commit (DeleteBox id)))
                    }
                    actionButton "Show blocked light" (fun () -> env.Emit [SetMode 8])
                }
            }
        }

    let rightPanel (env : Env<Message>) (model : AdaptiveModel) =
        let tab = model.RightTab
        let header (id : string) (text : string) (t : RightTab) =
            button {
                Attribute("id", id)
                Class "rp-tab"
                Primitives.classWhen "rp-tab-active" (tab |> AVal.map (fun x -> x = t))
                Dom.OnClick(fun _ -> env.Emit [SetRightTab t])
                text
            }
        let placeholder (text : string) (t : RightTab) =
            div {
                Class "rp-content rp-hint"
                Primitives.showWhen (tab |> AVal.map (fun x -> x = t))
                text
            }
        div {
            Class "right-panel"
            div {
                Class "rp-tabs"
                header "tab-properties" "Properties" PropertiesTab
                header "tab-explain" "Explain" ExplainTab
                header "tab-cost" "Cost" CostTab
                header "tab-suggestions" "Suggestions" SuggestionsTab
                header "tab-scenarios" "Scenarios" ScenariosTab
            }
            properties env model
            placeholder "Explain" ExplainTab
            placeholder "Cost" CostTab
            placeholder "Suggestions" SuggestionsTab
            placeholder "Scenarios" ScenariosTab
        }
