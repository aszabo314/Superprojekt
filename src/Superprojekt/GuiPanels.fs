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

    // A text input of the zone form: follows `value` again whenever `rev` changes.
    let private formField (cls : string) (hint : string) (value : aval<string>) (rev : aval<int>) (onInput : string -> unit) =
        input {
            Class cls
            Attribute("type", "text")
            Attribute("placeholder", hint)
            value |> AVal.map (fun v -> Some (Attribute("data-v", v)))
            rev |> AVal.map (fun r -> Some (Attribute("data-rev", string r)))
            OnBoot [
                "(function(){ var el=__THIS__;"
                "function sync(){ var v=el.getAttribute('data-v'); if(v!==null && el.value!==v) el.value=v; }"
                "new MutationObserver(sync).observe(el,{attributes:true}); sync();"
                "})();"
            ]
            Dom.OnInput(fun e -> onInput e.Value)
        }

    let private zoneList (env : Env<Message>) (model : AdaptiveModel) =
        // What the form holds; the inputs live in the DOM until OK.
        let mutable draftName = ""
        let mutable draftTarget = ""
        let editing = model.ZoneForm |> AVal.map (fun f -> f <> NoZoneForm)
        let hasActive = model.ActiveZone |> AVal.map Option.isSome
        let activeZone () =
            AVal.force model.ActiveZone
            |> Option.bind (fun id -> AVal.force model.Zones |> Array.tryFind (fun z -> z.Id = id))
        let open' (form : ZoneForm) (name : string) (target : string) =
            draftName <- name
            draftTarget <- target
            env.Emit [SetZoneForm form]
        // Start values of the form, taken when it opens.
        let start =
            (model.ZoneForm, model.Zones) ||> AVal.map2 (fun form zones ->
                match form with
                | EditZoneForm id ->
                    match zones |> Array.tryFind (fun z -> z.Id = id) with
                    | Some z -> z.Name, sprintf "%g" z.Target
                    | None -> "", ""
                | _ -> "", "300")
        let rows =
            model.Zones
            |> AVal.map IndexList.ofArray
            |> AList.ofAVal
            |> AList.map (fun z ->
                button {
                    Class "pn-item zn-row"
                    Primitives.classWhen "pn-item-active" (model.ActiveZone |> AVal.map (fun a -> a = Some z.Id))
                    Dom.OnClick(fun _ -> env.Emit [SetActiveZone (Some z.Id)])
                    span { Class "pn-swatch"; Style [Background z.Color] }
                    span { Class "pn-name"; z.Name }
                    span { Class "pn-detail"; sprintf "%g lx" z.Target }
                })
        let zoneButton (id : string) (text : string) (enabled : aval<bool>) (onClick : unit -> unit) =
            button {
                Attribute("id", id)
                Class "tb-btn"
                enabled |> AVal.map (fun on -> if on then None else Some (Attribute("disabled", "disabled")))
                Dom.OnClick(fun _ -> onClick ())
                text
            }
        div {
            Class "zn"
            div { Class "pn-list zn-list"; rows }
            div {
                Class "rp-hint zn-empty"
                Primitives.showWhen (model.Zones |> AVal.map (fun z -> z.Length = 0))
                "No zones yet."
            }
            div {
                Class "rp-buttons"
                zoneButton "zone-add" "Add" (AVal.constant true) (fun () -> open' NewZoneForm "" "300")
                zoneButton "zone-edit" "Edit" hasActive (fun () ->
                    match activeZone () with
                    | Some z -> open' (EditZoneForm z.Id) z.Name (sprintf "%g" z.Target)
                    | None -> ())
                zoneButton "zone-delete" "Delete" hasActive (fun () ->
                    match activeZone () with
                    | Some z -> env.Emit [Commit (DeleteZone z.Id)]
                    | None -> ())
            }
            div {
                Class "zn-form"
                Primitives.showWhen editing
                div {
                    Class "is"
                    span { Class "is-label"; "Name" }
                    formField "is-value is-text zn-name" "Name" (start |> AVal.map fst) model.ZoneFormRev (fun v -> draftName <- v)
                }
                div {
                    Class "is"
                    span { Class "is-label"; "Target [lx]" }
                    formField "is-value zn-target" "lx" (start |> AVal.map snd) model.ZoneFormRev (fun v -> draftTarget <- v)
                }
                div {
                    Class "rp-buttons"
                    zoneButton "zone-ok" "OK" (AVal.constant true) (fun () ->
                        match Primitives.parseFloat draftTarget with
                        | Some target -> env.Emit [SubmitZone (draftName, target)]
                        | None -> env.Emit [ShowToast "The target must be a number in lx."])
                    zoneButton "zone-cancel" "Cancel" (AVal.constant true) (fun () -> env.Emit [SetZoneForm NoZoneForm])
                }
            }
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
        let brush = model.ViewSettings |> AVal.map (fun v -> v.BrushRadius)
        div {
            Class "left-panel"
            section "Light types"
            div { Class "pn-list"; AList.ofList lights }
            section "Box kinds"
            div { Class "pn-list"; AList.ofList boxes }
            section "Zones"
            zoneList env model
            Primitives.inlineSlider "Brush [m]" 0.1 2.0 0.1 (sprintf "%.1f") brush (fun r -> env.Emit [SetBrushRadius r])
            section "Probe"
            Primitives.inlineSlider "Radius [m]" 0.25 3.0 0.05 (sprintf "%.2f")
                (model.ViewSettings |> AVal.map (fun v -> v.ProbeRadius)) (fun r -> env.Emit [SetProbeRadius r])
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
                    | true, zone -> onBox (fun id -> Commit (SetBoxFaceZone (id, 0, zone)))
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

    let private pct (part : float) (whole : float) = sprintf "%.2f%%" (if whole > 0.0 then 100.0 * max 0.0 part / whole else 0.0)

    let private lx (x : float) = sprintf "%.0f" x

    // The smoke test compares these codes.
    let private causeCode (cause : int) =
        match cause with
        | 1 -> "DIM"
        | 2 -> "OCC"
        | 3 -> "DIM_OCC"
        | 4 -> "COVERAGE"
        | _ -> "MET"

    let private causeText (cause : int) =
        match cause with
        | 1 -> "Dimming"
        | 2 -> "Occlusion"
        | 3 -> "Dimming and occlusion"
        | 4 -> "Coverage"
        | _ -> "Target met"

    let private explain (env : Env<Message>) (model : AdaptiveModel) =
        let vm = model.ExplainVM
        let get (f : ExplainVM -> 'T) (empty : 'T) = vm |> AVal.map (function Some v -> f v | None -> empty)
        let rows (f : ExplainVM -> 'T[]) = vm |> AVal.map (function Some v -> IndexList.ofArray (f v) | None -> IndexList.empty) |> AList.ofAVal
        let seg (cls : string) (width : aval<string>) =
            div { Class cls; width |> AVal.map (fun w -> Some (Style [Width w])) }

        // One bar, scaled to whichever is larger, the target or the four parts together.
        let scale = get (fun v -> max v.Tgt (v.Direct + v.Indirect + v.Headroom + v.Blocked)) 1.0
        let part (f : ExplainVM -> float) = (get f 0.0, scale) ||> AVal.map2 pct
        let key (cls : string) (name : string) (f : ExplainVM -> float) =
            span {
                Class "ex-key"
                span { Class ("ex-swatch " + cls) }
                get (fun v -> sprintf "%s %s lx" name (lx (f v))) ""
            }

        let targetLabel = get (fun v -> sprintf "target %s lx" (lx v.Tgt)) ""
        let labelLeft = (get (fun v -> v.Tgt) 0.0, scale) ||> AVal.map2 (fun t s -> t > 0.5 * s)

        let headerRows =
            rows (fun v -> v.Header) |> AList.map (fun (k, value) ->
                div {
                    Class "ex-kv"
                    span { Class "ex-k"; k }
                    span { Class "ex-v"; value }
                })

        let lightBarMax = get (fun v -> v.LightBarMax) 1.0
        let lightRows =
            rows (fun v -> v.Lights) |> AList.map (fun r ->
                let w (x : float) = lightBarMax |> AVal.map (pct x)
                div {
                    Class (if r.LightId = "" then "ex-row ex-light-row ex-other" else "ex-row ex-light-row ex-click")
                    if r.LightId <> "" then
                        Dom.OnClick(fun _ -> env.Emit [Select (LightSel r.LightId)])
                        Dom.OnMouseEnter(fun _ -> env.Emit [SetLinkHover (Some r.LightId)])
                        Dom.OnMouseLeave(fun _ -> env.Emit [SetLinkHover None])
                    span { Class "ex-id"; r.Label }
                    span { Class "ex-type"; r.TypeKey }
                    span { Class "ex-num"; r.Dim }
                    span { Class "ex-num"; lx r.Direct }
                    span { Class "ex-num"; lx r.Indirect }
                    span { Class "ex-num"; lx r.Blocked }
                    span { Class "ex-num"; lx r.Headroom }
                    span { Class "ex-num"; r.Distance }
                    div {
                        Class "ex-mini"
                        seg "ex-direct" (w r.Direct)
                        seg "ex-indirect" (w r.Indirect)
                        seg "ex-headroom" (w r.Headroom)
                        seg "ex-blocked" (w r.Blocked)
                    }
                })

        let occMax = get (fun v -> v.OccluderBarMax) 1.0
        let occRows =
            rows (fun v -> v.Occluders |> Option.defaultValue [||]) |> AList.map (fun r ->
                let w (x : float) = occMax |> AVal.map (pct x)
                let kind = if r.BoxId = "" || r.Movable then r.Kind else r.Kind + " (fixed)"
                div {
                    Class (if r.BoxId = "" then "ex-row ex-occ-row ex-other" else "ex-row ex-occ-row ex-pick")
                    // Aardvark.Dom has no stopPropagation: the button stays outside the
                    // clickable cells, or its click would select the box as well.
                    div {
                        Class "ex-cells"
                        if r.BoxId <> "" then Dom.OnClick(fun _ -> env.Emit [Select (BoxSel r.BoxId)])
                        span { Class "ex-id"; r.Label }
                        span { Class "ex-type"; kind }
                        span { Class "ex-num"; lx r.Shap }
                        span { Class "ex-num"; lx r.Sole }
                        span { Class "ex-num"; lx r.Joint }
                    }
                    if r.BoxId <> "" then
                        button {
                            Class "tb-btn ex-preview-btn"
                            Attribute("title", "Simulate the scene without this box")
                            Dom.OnClick(fun _ -> env.Emit [PreviewWithout r.BoxId])
                            "Preview without"
                        }
                    else span { Class "ex-none" }
                    // From "alone" to "with others", a tick at the share.
                    div {
                        Class "ex-range"
                        Attribute("title", "Bar from \"alone\" to \"with others\", tick at the share")
                        seg "ex-range-gap" (w r.Sole)
                        seg "ex-range-bar" (w (r.Shap - r.Sole))
                        div { Class "ex-range-tick" }
                        seg "ex-range-bar" (w (r.Joint - r.Shap))
                    }
                })
        let computing = get (fun v -> v.HasRegion && v.Occluders.IsNone) false
        let noOccluders = get (fun v -> match v.Occluders with Some o -> o.Length = 0 | None -> false) false

        div {
            Class "rp-content ex"
            Primitives.showWhen (model.RightTab |> AVal.map (fun t -> t = ExplainTab))

            div {
                Class "ex-head"
                span {
                    Attribute("id", "explain-cause")
                    Class "ex-cause"
                    get (fun v -> Some (Style [Background v.CauseColor])) None
                    get (fun v -> causeCode v.Cause) ""
                }
                span { Class "ex-cause-name"; get (fun v -> causeText v.Cause) "" }
                span { Class "ex-scope"; get (fun v -> if v.FromProbe then "probe region" else "all texels with a deficit") "" }
            }
            div { Class "ex-sentence"; get (fun v -> v.Sentence) "" }
            div { Class "ex-header"; headerRows }
            Primitives.textField "Reference level [lx]"
                (model.ViewSettings |> AVal.map (fun v -> sprintf "%g" v.ReferenceLevel)) model.LegendRev (fun text ->
                    match Primitives.parseFloat text with
                    | Some x when x > 0.0 -> env.Emit [SetReferenceLevel x]
                    | _ -> env.Emit [RejectLegendInput])

            div {
                Class "ex-block"
                Primitives.showWhen (get (fun v -> v.HasRegion) false)
                div { Class "pn-title"; "Balance [lx]" }
                div {
                    Class "ex-balance"
                    seg "ex-direct" (part (fun v -> v.Direct))
                    seg "ex-indirect" (part (fun v -> v.Indirect))
                    seg "ex-headroom" (part (fun v -> v.Headroom))
                    seg "ex-blocked" (part (fun v -> v.Blocked))
                }
                // The label sits on the side of the marker that has room.
                div {
                    Class "ex-target-row"
                    div {
                        Class "ex-target-gap"
                        part (fun v -> v.Tgt) |> AVal.map (fun w -> Some (Style [Width w]))
                        span { Class "ex-target-label"; Primitives.showWhen labelLeft; targetLabel }
                    }
                    div { Class "ex-target-mark" }
                    span { Class "ex-target-label"; Primitives.showWhen (labelLeft |> AVal.map not); targetLabel }
                }
                div {
                    Class "ex-keys"
                    key "ex-direct" "Direct" (fun v -> v.Direct)
                    key "ex-indirect" "Indirect" (fun v -> v.Indirect)
                    key "ex-headroom" "Dimming headroom" (fun v -> v.Headroom)
                    key "ex-blocked" "Blocked" (fun v -> v.Blocked)
                }

                div { Class "pn-title"; "Lights [lx]" }
                div {
                    Class "ex-row ex-light-row ex-th"
                    span { "Light" }; span { "Type" }; span { Class "ex-num"; "Dim" }
                    span { Class "ex-num"; "Direct" }; span { Class "ex-num"; "Indirect" }; span { Class "ex-num"; "Blocked" }
                    span { Class "ex-num"; "Headroom" }; span { Class "ex-num"; "Distance" }
                }
                div { Class "ex-table"; lightRows }

                div { Class "pn-title"; "Occluders [lx]" }
                div {
                    Class "ex-row ex-occ-row ex-th"
                    span { "Box" }; span { "Kind" }; span { Class "ex-num"; "Share" }
                    span { Class "ex-num"; "Alone" }; span { Class "ex-num"; "With others" }; span { Class "ex-none" }
                }
                div { Class "ex-table"; occRows }
                div { Class "rp-hint ex-computing"; Primitives.showWhen computing; "computing" }
                div { Class "rp-hint"; Primitives.showWhen noOccluders; "No box blocks light on this region." }
            }
        }

    // Rows by position: the nodes stay and only their texts follow the view
    // model, so a recompute replaces no element. `count` must change only
    // with the number of rows.
    let private rowsByIndex (count : aval<int>) (row : int -> DomNode) =
        count |> AVal.map (fun n -> IndexList.ofList [ 0 .. n - 1 ]) |> AList.ofAVal |> AList.map row

    let private cost (env : Env<Message>) (model : AdaptiveModel) =
        let vm = model.CostVM
        let get (f : CostVM -> 'T) (empty : 'T) = vm |> AVal.map (function Some v -> f v | None -> empty)
        let width (share : aval<float>) = share |> AVal.map (fun x -> Some (Style [Width (pct x 1.0)]))
        let busy = model.Optimizing
        let disabledWhile (flag : aval<bool>) = flag |> AVal.map (fun on -> if on then Some (Attribute("disabled", "disabled")) else None)

        let splitPart (k : int) (f : CostVM -> SplitPart[]) = get (fun v -> let a = f v in if k < a.Length then Some a.[k] else None) None
        let splitSeg (cls : string) (k : int) =
            div { Class cls; width (splitPart k (fun v -> v.Split) |> AVal.map (function Some p -> p.Share | None -> 0.0)) }
        let splitKey (cls : string) (k : int) =
            span {
                Class "ex-key"
                span { Class ("ex-swatch " + cls) }
                splitPart k (fun v -> v.Split) |> AVal.map (function Some p -> p.Name + " " + p.Text | None -> "")
            }
        let surfaceRow (k : int) =
            let part = splitPart k (fun v -> v.Surfaces)
            div {
                Class "ex-row co-surface-row"
                span { Class "ex-id"; part |> AVal.map (function Some p -> p.Name | None -> "") }
                span { Class "ex-num"; part |> AVal.map (function Some p -> p.Text | None -> "") }
                div { Class "ex-mini"; div { Class "co-total"; width (part |> AVal.map (function Some p -> p.Share | None -> 0.0)) } }
            }

        let zoneRow (i : int) =
            let row = get (fun v -> if i < v.Zones.Length then Some v.Zones.[i] else None) None
            let cell (f : ZoneRow -> string) = row |> AVal.map (function Some r -> f r | None -> "")
            let pair (label : string) (cls : string) (f : ZoneRow -> string) =
                span { Class "co-pair"; span { Class "ex-k"; label }; span { Class cls; cell f } }
            div {
                Class "ex-row co-zone-row"
                span {
                    Class "co-zone-name"
                    span { Class "pn-swatch"; row |> AVal.map (function Some r -> Some (Style [Background r.Color]) | None -> None) }
                    span { Class "ex-id"; cell (fun r -> r.Name) }
                }
                span { Class "ex-num"; cell (fun r -> r.Area) }
                span { Class "ex-num"; cell (fun r -> r.Target) }
                span { Class "ex-num"; cell (fun r -> r.Mean) }
                span { Class "ex-num"; cell (fun r -> r.Min) }
                span { Class "ex-num"; cell (fun r -> r.Uniformity) }
                span { Class "ex-num"; cell (fun r -> r.Fulfilled) }
                div {
                    Class "co-line"
                    pair "Power" "ex-v" (fun r -> r.Power)
                    pair "Overshoot" "ex-v" (fun r -> r.Overshoot)
                    pair "Counterfactual cost" "ex-v co-counterfactual" (fun r -> r.Counterfactual)
                }
            }

        let lightRow (i : int) =
            let row = get (fun v -> if i < v.Lights.Length then Some v.Lights.[i] else None) None
            let cell (f : CostLightRow -> string) = row |> AVal.map (function Some r -> f r | None -> "")
            let seg (cls : string) (f : CostLightRow -> float) =
                div { Class cls; width (row |> AVal.map (function Some r -> f r | None -> 0.0)) }
            div {
                Class "ex-row co-light-row ex-click"
                Dom.OnClick(fun _ ->
                    match AVal.force vm with
                    | Some v when i < v.Lights.Length -> env.Emit [Select (LightSel v.Lights.[i].LightId)]
                    | _ -> ())
                span { Class "ex-id"; cell (fun r -> r.LightId) }
                span { Class "ex-type"; cell (fun r -> r.TypeKey) }
                span { Class "ex-num"; cell (fun r -> r.Dim) }
                span { Class "ex-num"; cell (fun r -> r.Power) }
                span { Class "ex-num co-util"; cell (fun r -> r.Util) }
                span { Class "ex-num"; cell (fun r -> r.Removal) }
                div {
                    Class "co-line"
                    div { Class "ex-mini co-parts"; seg "co-need" (fun r -> r.NeedShare); seg "co-over" (fun r -> r.OverShare); seg "co-off" (fun r -> r.OffShare) }
                    span { Class "co-parts-text"; cell (fun r -> sprintf "need %s · over %s · off %s" r.Need r.Over r.Off) }
                }
            }

        let region = get (fun v -> v.Region) None
        let regionText (f : RegionCost -> string) = region |> AVal.map (function Some r -> f r | None -> "")
        let regionLights =
            region
            |> AVal.map (function Some r -> IndexList.ofArray r.Lights | None -> IndexList.empty)
            |> AList.ofAVal
            |> AList.map (fun (id, power, share) ->
                div {
                    Class "ex-row co-surface-row ex-click"
                    Dom.OnClick(fun _ -> env.Emit [Select (LightSel id)])
                    span { Class "ex-id"; id }
                    span { Class "ex-num"; sprintf "%s (%s)" power (pct share 1.0 |> fun t -> t.Replace(".00%", " %")) }
                    div { Class "ex-mini"; div { Class "co-total"; Style [Width (pct share 1.0)] } }
                })

        div {
            Class "rp-content ex co"
            Primitives.showWhen (model.RightTab |> AVal.map (fun t -> t = CostTab))

            div { Class "ex-kv co-total-line"; span { Class "ex-k"; "Total power" }; span { Class "ex-v"; Attribute("id", "cost-total"); get (fun v -> v.Total) "" } }
            div { Class "ex-balance"; splitSeg "co-need" 0; splitSeg "co-over" 1; splitSeg "co-off" 2 }
            div { Class "ex-keys"; splitKey "co-need" 0; splitKey "co-over" 1; splitKey "co-off" 2 }

            div {
                Class "rp-buttons"
                button {
                    Attribute("id", "btn-optimize")
                    Class "tb-btn"
                    Attribute("title", "Find dimming levels with low power that meet every reachable target")
                    disabledWhile busy
                    Dom.OnClick(fun _ -> env.Emit [RunOptimize false])
                    "Optimize dimming"
                }
                actionButton "All lights to 100 %" (fun () -> env.Emit [Commit AllTo100])
                span { Class "rp-hint co-busy"; Primitives.showWhen busy; "computing" }
            }
            div { Attribute("id", "optimize-result"); Class "co-result"; Primitives.showWhen (model.OptLine |> AVal.map (fun t -> t <> "")); model.OptLine }

            div { Class "pn-title"; "By receiving surface" }
            div { Class "ex-table"; surfaceRow 0; surfaceRow 1; surfaceRow 2; surfaceRow 3; surfaceRow 4 }

            div { Class "pn-title"; "Zones" }
            div {
                Class "ex-row co-zone-row ex-th"
                span { "Zone" }; span { Class "ex-num"; "Area" }; span { Class "ex-num"; "Target" }; span { Class "ex-num"; "Mean" }
                span { Class "ex-num"; "Min" }; span { Class "ex-num"; "Uniform." }; span { Class "ex-num"; "Fulfilled" }
            }
            div { Attribute("id", "cost-zones"); Class "ex-table"; rowsByIndex model.CostZoneRows zoneRow }
            div {
                Class "rp-buttons"
                button {
                    Attribute("id", "btn-zone-costs")
                    Class "tb-btn"
                    Attribute("title", "Power saved by the optimizer if a zone had no target")
                    disabledWhile busy
                    Dom.OnClick(fun _ -> env.Emit [RunOptimize true])
                    "Compute zone costs"
                }
            }

            div {
                Class "ex-block"
                Primitives.showWhen (region |> AVal.map Option.isSome)
                div { Class "pn-title"; "Probe region" }
                div { Class "ex-kv"; span { Class "ex-k"; "Allocated power" }; span { Class "ex-v"; Attribute("id", "cost-region"); regionText (fun r -> r.Cost) } }
                div { Class "ex-kv"; span { Class "ex-k"; "Share of total" }; span { Class "ex-v"; regionText (fun r -> r.Share) } }
                div { Class "ex-kv"; span { Class "ex-k"; "Mean cost density" }; span { Class "ex-v"; regionText (fun r -> r.Density) } }
                div { Class "ex-table"; regionLights }
            }

            div { Class "pn-title"; "Lights, least useful first" }
            div {
                Class "ex-row co-light-row ex-th"
                span { "Light" }; span { "Type" }; span { Class "ex-num"; "Dim" }; span { Class "ex-num"; "Power" }
                span { Class "ex-num"; "Utilisation" }; span { Class "ex-num"; "Removal" }
            }
            div { Attribute("id", "cost-lights"); Class "ex-table"; rowsByIndex model.CostLightRows lightRow }
        }

    let private suggestions (env : Env<Message>) (model : AdaptiveModel) =
        let vm = model.SuggestVM
        let get (f : SuggestVM -> 'T) (empty : 'T) = vm |> AVal.map (function Some v -> f v | None -> empty)
        let busy = model.Optimizing |> AVal.map (fun on -> if on then Some (Attribute("disabled", "disabled")) else None)

        let row (list : int) (i : int) =
            let r = get (fun v -> let rows = (if list = 1 then v.List1 else v.List2) in if i < rows.Length then Some rows.[i] else None) None
            let cell (f : SuggestRow -> string) = r |> AVal.map (function Some x -> f x | None -> "")
            let kindIs (kinds : string list) = r |> AVal.map (function Some x -> List.contains x.Kind kinds | None -> false)
            let pair (label : string) (f : SuggestRow -> string) =
                span {
                    Class "co-pair"
                    Primitives.showWhen (cell f |> AVal.map (fun t -> t <> ""))
                    span { Class "ex-k"; label }
                    span { Class "ex-v"; cell f }
                }
            let action (text : string) (title : string) (kinds : string list) (msg : Message) =
                button {
                    Class "tb-btn"
                    Attribute("title", title)
                    Primitives.showWhen (kindIs kinds)
                    Dom.OnClick(fun _ -> env.Emit [msg])
                    text
                }
            let edits = [ "RAISE"; "ADD"; "MOVE"; "REMOVE_BOX"; "REMOVE_LIGHT" ]
            let numbers =
                div {
                    Class "sg-numbers"
                    pair "Gain" (fun x -> x.Gain)
                    pair "Coverage" (fun x -> x.Coverage)
                    pair "Added power" (fun x -> x.AddedPower)
                    pair "Gain per added watt" (fun x -> x.PerWatt)
                }
            let side =
                div {
                    Class "sg-side"
                    Primitives.showWhen (cell (fun x -> x.SideEffect) |> AVal.map (fun t -> t <> ""))
                    cell (fun x -> "Side effect: " + x.SideEffect)
                }
            div {
                Class "sg-row"
                Dom.OnMouseEnter(fun _ -> env.Emit [HoverSuggestion (Some (list, i))])
                Dom.OnMouseLeave(fun _ -> env.Emit [HoverSuggestion None])
                div {
                    Class "sg-head"
                    span { Attribute("id", sprintf "%s-%d-kind" (if list = 1 then "sugg" else "sugg2") i); Class "sg-kind"; cell (fun x -> x.Kind) }
                    span { Class "sg-text"; cell (fun x -> x.Text) }
                }
                if list = 1 then numbers
                if list = 1 then side
                div {
                    Class "rp-buttons"
                    action "Preview" "Simulate the scene with this edit" edits (PreviewSuggestion (list, i))
                    action "Apply" "Commit this edit as one undo step" edits (ApplySuggestion (list, i))
                    button {
                        Class "tb-btn"
                        Attribute("title", "Find dimming levels with low power that meet every reachable target")
                        Primitives.showWhen (kindIs [ "OPTIMIZE" ])
                        busy
                        Dom.OnClick(fun _ -> env.Emit [RunOptimize false])
                        "Run"
                    }
                    action "Select" "Select this light" [ "LOW_UTIL" ] (ApplySuggestion (list, i))
                }
            }

        div {
            Class "rp-content ex sg"
            Primitives.showWhen (model.RightTab |> AVal.map (fun t -> t = SuggestionsTab))

            div { Class "pn-title"; "Fix region deficit" }
            div {
                Attribute("id", "sugg-note")
                Class "rp-hint"
                Primitives.showWhen (get (fun v -> v.Note <> "") false)
                get (fun v -> v.Note) ""
            }
            div { Attribute("id", "sugg-list1"); Class "ex-table"; rowsByIndex model.SuggestRows1 (row 1) }

            div { Class "pn-title"; "Reduce cost" }
            div { Attribute("id", "sugg-list2"); Class "ex-table"; rowsByIndex model.SuggestRows2 (row 2) }
        }

    let private scenarios (env : Env<Message>) (model : AdaptiveModel) =
        let vm = model.ScenarioVM
        let get (f : ScenarioVM -> 'T) (empty : 'T) = vm |> AVal.map (function Some v -> f v | None -> empty)

        let row (i : int) =
            let r = get (fun v -> if i < v.Rows.Length then Some v.Rows.[i] else None) None
            let cell (f : ScenarioRow -> string) = r |> AVal.map (function Some x -> f x | None -> "")
            let act (f : ScenarioRow -> Message) =
                match AVal.force vm with
                | Some v when i < v.Rows.Length -> env.Emit [f v.Rows.[i]]
                | _ -> ()
            let pair (label : string) (f : ScenarioRow -> string) =
                span { Class "co-pair"; span { Class "ex-k"; label }; span { Class "ex-v"; cell f } }
            let isReference = r |> AVal.map (function Some x -> x.IsReference | None -> false)
            let highlighted =
                (r, model.ScenarioHighlight) ||> AVal.map2 (fun x h ->
                    match x with
                    | Some x -> h = Some x.ScenarioId
                    | None -> false)
            div {
                Attribute("id", sprintf "scen-row-%d" i)
                Class "sc-row"
                Primitives.classWhen "sc-hi" highlighted
                div {
                    Class "sc-head"
                    Primitives.textField "" (cell (fun x -> x.Name)) model.LegendRev (fun text -> act (fun x -> RenameScenario (x.ScenarioId, text)))
                    div {
                        Class "rp-buttons"
                        button {
                            Class "tb-btn"
                            Attribute("title", "Replace the scene by this scenario (one undo step)")
                            Dom.OnClick(fun _ -> act (fun x -> RestoreScenario x.ScenarioId))
                            "Restore"
                        }
                        button {
                            Class "tb-btn"
                            Attribute("title", "Compare against this scenario in display mode V10")
                            Primitives.classWhen "tb-btn-active" isReference
                            Dom.OnClick(fun _ -> act (fun x -> SetReference (if x.IsReference then None else Some x.ScenarioId)))
                            "Reference"
                        }
                        button {
                            Class "tb-btn"
                            Dom.OnClick(fun _ -> act (fun x -> DeleteScenario x.ScenarioId))
                            "Delete"
                        }
                    }
                }
                div {
                    Class "sg-numbers"
                    pair "Power" (fun x -> x.Power)
                    pair "Fulfilment" (fun x -> x.Fulfilment)
                    pair "Worst zone" (fun x -> x.WorstZone)
                    pair "Lights" (fun x -> x.Lights)
                    pair "Investment" (fun x -> x.Investment)
                    pair "Unneeded" (fun x -> x.Unneeded)
                }
            }

        let dot (i : int) =
            let d = get (fun v -> if i < v.Dots.Length then Some v.Dots.[i] else None) None
            div {
                Class "sc-dot"
                Primitives.classWhen "sc-hollow" (d |> AVal.map (function Some x -> x.Hollow | None -> false))
                Primitives.showWhen (d |> AVal.map Option.isSome)
                d |> AVal.map (function
                    | Some x -> Some (Style [Left (pct x.X 1.0); Bottom (pct x.Y 1.0)])
                    | None -> None)
                Dom.OnClick(fun _ ->
                    match AVal.force vm with
                    | Some v when i < v.Dots.Length && not v.Dots.[i].Hollow -> env.Emit [HighlightScenario (Some v.Dots.[i].DotId)]
                    | _ -> ())
                span { Class "sc-dot-label"; d |> AVal.map (function Some x -> x.Label | None -> "") }
            }

        div {
            Class "rp-content ex sc"
            Primitives.showWhen (model.RightTab |> AVal.map (fun t -> t = ScenariosTab))

            div {
                Class "rp-buttons"
                button {
                    Attribute("id", "btn-snapshot")
                    Class "tb-btn"
                    Attribute("title", "Store the current scene as a scenario")
                    Dom.OnClick(fun _ -> env.Emit [Snapshot])
                    "Snapshot"
                }
            }
            div { Class "rp-hint"; Primitives.showWhen (model.ScenarioRows |> AVal.map (fun n -> n = 0)); "No scenarios yet." }
            div { Attribute("id", "scen-table"); Class "ex-table"; rowsByIndex model.ScenarioRows row }

            div { Class "pn-title"; "Power against fulfilment" }
            div {
                Class "sc-plot-frame"
                span { Class "sc-axis sc-axis-y1"; "100 %" }
                span { Class "sc-axis sc-axis-y0"; "0 %" }
                div {
                    Attribute("id", "scen-plot")
                    Class "sc-plot"
                    // One dot per scenario and one for the current state.
                    rowsByIndex (model.ScenarioRows |> AVal.map (fun n -> n + 1)) dot
                }
                span { Class "sc-axis sc-axis-x0"; "0" }
                span { Class "sc-axis sc-axis-x1"; get (fun v -> v.XMax) "" }
                span { Class "sc-axis sc-axis-xl"; get (fun v -> v.XLabel) "" }
            }
            div { Class "rp-hint"; "Fulfilment upward. The hollow dot is the current state; a click on a dot marks its row." }
        }

    // Shown above every tab: a preview is ended here, whatever tab is open.
    let private previewBlock (env : Env<Message>) (model : AdaptiveModel) =
        let preview = model.PreviewVM
        let text (f : PreviewVM -> string) = preview |> AVal.map (function Some p -> f p | None -> "")
        div {
            Class "ex-preview"
            Primitives.showWhen (preview |> AVal.map Option.isSome)
            div { Class "rp-head"; text (fun p -> "Preview: " + p.Label) }
            div { Class "ex-kv"; span { Class "ex-k"; text (fun p -> p.PredictedLabel) }; span { Class "ex-v"; Attribute("id", "preview-predicted"); text (fun p -> p.Predicted) } }
            div { Class "ex-kv"; span { Class "ex-k"; "Simulated gain (with bounce)" }; span { Class "ex-v"; Attribute("id", "preview-simulated"); text (fun p -> p.Simulated) } }
            div {
                Class "rp-buttons"
                button {
                    Attribute("id", "btn-preview-apply")
                    Class "tb-btn"
                    Attribute("title", "Commit the previewed edit as one undo step")
                    preview |> AVal.map (function
                        | Some p when p.CanApply && p.Ready -> None
                        | _ -> Some (Attribute("disabled", "disabled")))
                    Dom.OnClick(fun _ -> env.Emit [ApplyPreview])
                    "Apply"
                }
                button {
                    Attribute("id", "btn-preview-cancel")
                    Class "tb-btn"
                    Dom.OnClick(fun _ -> env.Emit [CancelPreview])
                    "Cancel"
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
            previewBlock env model
            properties env model
            explain env model
            cost env model
            suggestions env model
            scenarios env model
        }
