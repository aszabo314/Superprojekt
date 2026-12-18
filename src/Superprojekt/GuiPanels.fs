namespace Superprojekt

open FSharp.Data.Adaptive
open Aardvark.Dom
open Lightsim

module GuiPanels =

    let private section (text : string) = div { Class "pn-title"; text }

    let private paletteItem (cls : string) (color : string) (name : string) (detail : string) (active : aval<bool>) (onClick : unit -> unit) =
        button {
            Class cls
            Primitives.classWhen "pn-item-active" active
            Dom.OnClick(fun _ -> onClick ())
            span { Class "pn-swatch"; Style [Background color] }
            span { Class "pn-name"; name }
            span { Class "pn-detail"; detail }
        }

    // A field of an optional view model, `empty` while there is none.
    let private field (vm : aval<'V option>) (f : 'V -> 'T) (empty : 'T) = vm |> AVal.map (function Some v -> f v | None -> empty)

    let private rowAt (vm : aval<'V option>) (rows : 'V -> 'R[]) (i : int) = vm |> AVal.map (Option.bind (rows >> Array.tryItem i))

    // The message for what `row` holds at the time of the event.
    let private emitFor (env : Env<Message>) (row : aval<'R option>) (f : 'R -> Message) =
        AVal.force row |> Option.iter (fun r -> env.Emit [f r])

    let private cell (cls : string) (row : aval<'R option>) (f : 'R -> string) = span { Class cls; field row f "" }

    let private num (text : string) = span { Class "ex-num"; text }

    let private pair (label : string) (cls : string) (value : aval<string>) =
        span { Class "co-pair"; span { Class "ex-k"; label }; span { Class cls; value } }

    let private kv (id : string) (key : string) (value : aval<string>) =
        div {
            Class "ex-kv"
            span { Class "ex-k"; key }
            span {
                Class "ex-v"
                if id <> "" then Attribute("id", id)
                value
            }
        }

    let private pct (part : float) (whole : float) = sprintf "%.2f%%" (if whole > 0.0 then 100.0 * max 0.0 part / whole else 0.0)

    let private lx (x : float) = sprintf "%.0f" x

    let private bar (cls : string) (width : aval<string>) = div { Class cls; width |> AVal.map (fun w -> Some (Style [Width w])) }

    let private swatchKey (cls : string) (text : aval<string>) = span { Class "ex-key"; span { Class ("ex-swatch " + cls) }; text }

    let private actionButton (text : string) (onClick : unit -> unit) = Primitives.tbButton "" "" Primitives.always text onClick

    let private onTab (model : AdaptiveModel) (tab : RightTab) = Primitives.showWhen (model.RightTab |> AVal.map ((=) tab))

    let private optimizeHint = "Find dimming levels with low power that meet every reachable target"

    let private zoneList (env : Env<Message>) (model : AdaptiveModel) =
        // What the form holds; the inputs live in the DOM until OK.
        let mutable draftName = ""
        let mutable draftTarget = ""
        let hasActive = model.ActiveZone |> AVal.map Option.isSome
        let withActive (f : Zone -> unit) =
            AVal.force model.ActiveZone
            |> Option.bind (fun id -> AVal.force model.Zones |> Array.tryFind (fun z -> z.Id = id))
            |> Option.iter f
        // The form that is open already keeps its inputs, and so its drafts.
        let open' (form : ZoneForm) (name : string) (target : string) =
            if AVal.force model.ZoneForm <> form then
                draftName <- name
                draftTarget <- target
                env.Emit [SetZoneForm form]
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
                paletteItem "pn-item zn-row" z.Color z.Name (sprintf "%g lx" z.Target) (model.ActiveZone |> AVal.map (fun a -> a = Some z.Id))
                    (fun () -> env.Emit [SetActiveZone (Some z.Id)]))
        let zoneButton (id : string) (text : string) (enabled : aval<bool>) (onClick : unit -> unit) =
            Primitives.tbButton id "" enabled text onClick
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
                zoneButton "zone-add" "Add" Primitives.always (fun () -> open' NewZoneForm "" "300")
                zoneButton "zone-edit" "Edit" hasActive (fun () -> withActive (fun z -> open' (EditZoneForm z.Id) z.Name (sprintf "%g" z.Target)))
                zoneButton "zone-delete" "Delete" hasActive (fun () -> withActive (fun z -> env.Emit [Commit (DeleteZone z.Id)]))
            }
            div {
                Class "zn-form"
                Primitives.showWhen (model.ZoneForm |> AVal.map (fun f -> f <> NoZoneForm))
                Primitives.labelRow "Name"
                    (Primitives.textInput "is-value is-text zn-name" "Name" (start |> AVal.map fst) model.ZoneFormRev true (fun v -> draftName <- v))
                Primitives.labelRow "Target [lx]"
                    (Primitives.textInput "is-value zn-target" "lx" (start |> AVal.map snd) model.ZoneFormRev true (fun v -> draftTarget <- v))
                div {
                    Class "rp-buttons"
                    zoneButton "zone-ok" "OK" Primitives.always (fun () ->
                        match Primitives.parseFloat draftTarget with
                        | Some target -> env.Emit [SubmitZone (draftName, target)]
                        | None -> env.Emit [ShowToast "The target must be a number in lx."])
                    zoneButton "zone-cancel" "Cancel" Primitives.always (fun () -> env.Emit [SetZoneForm NoZoneForm])
                }
            }
        }

    let leftPanel (env : Env<Message>) (model : AdaptiveModel) =
        let lights =
            Catalog.lightTypes |> Array.toList |> List.map (fun t ->
                let active = (model.Tool, model.ActiveLightType) ||> AVal.map2 (fun tool key -> tool = LightTool && key = t.Key)
                paletteItem "pn-item" t.Color t.Name (sprintf "%.0f lm" t.Flux) active (fun () -> env.Emit [SetActiveLightType t.Key]))
        let boxes =
            Catalog.boxKinds |> Array.filter (fun k -> k.Movable) |> Array.toList |> List.map (fun k ->
                let active = (model.Tool, model.ActiveBoxKind) ||> AVal.map2 (fun tool key -> tool = BoxTool && key = k.Key)
                let name = k.Key.Substring(0, 1).ToUpperInvariant() + k.Key.Substring 1
                paletteItem "pn-item" k.Color name (sprintf "%.1f × %.1f × %.1f" k.Size.X k.Size.Y k.Size.Z) active (fun () ->
                    env.Emit [SetActiveBoxKind k.Key]))
        let reflectance (label : string) (get : Reflectance -> float) (set : Reflectance -> float -> Reflectance) =
            Primitives.releaseSlider label 0.05 0.90 0.05 2 (model.Reflectance |> AVal.map get) (fun v ->
                env.Emit [Commit (SetReflectance (set (AVal.force model.Reflectance) v))])
        let setting (label : string) (lo : float) (hi : float) (step : float) (format : float -> string) (get : ViewSettings -> float) (msg : float -> Message) =
            Primitives.inlineSlider label lo hi step format (model.ViewSettings |> AVal.map get) (fun x -> env.Emit [msg x])
        div {
            Class "left-panel"
            section "Light types"
            div { Class "pn-list"; AList.ofList lights }
            section "Box kinds"
            div { Class "pn-list"; AList.ofList boxes }
            section "Zones"
            zoneList env model
            setting "Brush [m]" 0.1 2.0 0.1 (sprintf "%.1f") (fun v -> v.BrushRadius) SetBrushRadius
            section "Probe"
            setting "Radius [m]" 0.25 3.0 0.05 (sprintf "%.2f") (fun v -> v.ProbeRadius) SetProbeRadius
            section "Room reflectance"
            reflectance "Ceiling" (fun r -> r.Ceiling) (fun r v -> { r with Ceiling = v })
            reflectance "Walls" (fun r -> r.Walls) (fun r v -> { r with Walls = v })
            reflectance "Floor" (fun r -> r.Floor) (fun r v -> { r with Floor = v })
            section "Shaded view"
            setting "Exposure" -3.0 3.0 0.1 (sprintf "%.1f") (fun v -> v.Exposure) SetExposure
        }

    let private properties (env : Env<Message>) (model : AdaptiveModel) =
        let props = model.Props
        let light = props |> AVal.map (function LightProps p -> Some p | _ -> None)
        let box = props |> AVal.map (function BoxProps p -> Some p | _ -> None)
        let lightText (f : LightPropsVM -> string) = field light f ""
        let boxText (f : BoxPropsVM -> string) = field box f ""
        let onLight (f : string -> Message) = emitFor env light (fun p -> f p.Id)
        let onBox (f : string -> Message) = emitFor env box (fun p -> f p.Id)
        let typeOptions = Catalog.lightTypes |> Array.map (fun t -> t.Key, t.Name)
        let zoneOptions =
            model.Zones |> AVal.map (fun zones ->
                Array.append [| "-1", "none" |] (zones |> Array.mapi (fun i z -> string i, z.Name)))
        div {
            Class "rp-content"
            onTab model PropertiesTab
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
                    (field light (fun p -> p.D * 100.0) 0.0)
                    (fun v -> onLight (fun id -> Live (SetDimming (id, v / 100.0))))
                    (fun () -> env.Emit [CommitLive])
                div {
                    Class "rp-toggles"
                    Primitives.compactToggle "Rotated by 90°" (field light (fun p -> p.Yaw <> 0) false) (fun () ->
                        onLight (fun id -> Commit (ToggleYaw id)))
                    Primitives.compactToggle "Locked" (field light (fun p -> p.Locked) false) (fun () ->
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
                Primitives.dropdown "Zone of the top" zoneOptions (field box (fun p -> string p.TopZone) "-1") (fun v ->
                    match System.Int32.TryParse v with
                    | true, zone -> onBox (fun id -> Commit (SetBoxFaceZone (id, 0, zone)))
                    | _ -> ())
                div {
                    Class "rp-buttons"
                    div {
                        Class "rp-buttons"
                        Primitives.showWhen (field box (fun p -> p.Movable) false)
                        actionButton "Rotate" (fun () -> onBox (fun id -> Commit (RotateBox id)))
                        actionButton "Delete" (fun () -> onBox (fun id -> Commit (DeleteBox id)))
                    }
                    actionButton "Show blocked light" (fun () -> env.Emit [SetMode 8])
                }
            }
        }

    let private explain (env : Env<Message>) (model : AdaptiveModel) =
        let vm = model.ExplainVM
        let get (f : ExplainVM -> 'T) (empty : 'T) = field vm f empty
        let rows (f : ExplainVM -> 'T[]) = vm |> AVal.map (function Some v -> IndexList.ofArray (f v) | None -> IndexList.empty) |> AList.ofAVal

        // One bar, scaled to whichever is larger, the target or the four parts together.
        let scale = get (fun v -> max v.Tgt (v.Direct + v.Indirect + v.Headroom + v.Blocked)) 1.0
        let part (f : ExplainVM -> float) = (get f 0.0, scale) ||> AVal.map2 pct
        let key (cls : string) (name : string) (f : ExplainVM -> float) =
            swatchKey cls (get (fun v -> sprintf "%s %s lx" name (lx (f v))) "")
        let targetLabel = get (fun v -> sprintf "target %s lx" (lx v.Tgt)) ""
        let labelLeft = (get (fun v -> v.Tgt) 0.0, scale) ||> AVal.map2 (fun t s -> t > 0.5 * s)

        let headerRows =
            rows (fun v -> v.Header) |> AList.map (fun (k, value) ->
                div { Class "ex-kv"; span { Class "ex-k"; k }; span { Class "ex-v"; value } })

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
                    num r.Dim; num (lx r.Direct); num (lx r.Indirect); num (lx r.Blocked); num (lx r.Headroom); num r.Distance
                    div { Class "ex-mini"; bar "ex-direct" (w r.Direct); bar "ex-indirect" (w r.Indirect); bar "ex-headroom" (w r.Headroom); bar "ex-blocked" (w r.Blocked) }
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
                        num (lx r.Shap); num (lx r.Sole); num (lx r.Joint)
                    }
                    if r.BoxId <> "" then
                        button {
                            Class "tb-btn ex-preview-btn"
                            Attribute("title", "Simulate the scene without this box")
                            Dom.OnClick(fun _ -> env.Emit [PreviewWithout r.BoxId])
                            "Preview without"
                        }
                    else span { Class "ex-none" }
                    div {
                        Class "ex-range"
                        Attribute("title", "Bar from \"alone\" to \"with others\", tick at the share")
                        bar "ex-range-gap" (w r.Sole)
                        bar "ex-range-bar" (w (r.Shap - r.Sole))
                        div { Class "ex-range-tick" }
                        bar "ex-range-bar" (w (r.Joint - r.Shap))
                    }
                })

        div {
            Class "rp-content ex"
            onTab model ExplainTab

            div {
                Class "ex-head"
                span {
                    Attribute("id", "explain-cause")
                    Class "ex-cause"
                    get (fun v -> Some (Style [Background v.CauseColor])) None
                    get (fun v -> v.CauseCode) ""
                }
                span { Class "ex-cause-name"; get (fun v -> v.CauseText) "" }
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
                section "Balance [lx]"
                div {
                    Class "ex-balance"
                    bar "ex-direct" (part (fun v -> v.Direct))
                    bar "ex-indirect" (part (fun v -> v.Indirect))
                    bar "ex-headroom" (part (fun v -> v.Headroom))
                    bar "ex-blocked" (part (fun v -> v.Blocked))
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

                section "Lights [lx]"
                div {
                    Class "ex-row ex-light-row ex-th"
                    span { "Light" }; span { "Type" }; num "Dim"; num "Direct"; num "Indirect"; num "Blocked"; num "Headroom"; num "Distance"
                }
                div { Class "ex-table"; lightRows }

                section "Occluders [lx]"
                div {
                    Class "ex-row ex-occ-row ex-th"
                    span { "Box" }; span { "Kind" }; num "Share"; num "Alone"; num "With others"; span { Class "ex-none" }
                }
                div { Class "ex-table"; occRows }
                div { Class "rp-hint ex-computing"; Primitives.showWhen (get (fun v -> v.HasRegion && v.Occluders.IsNone) false); "computing" }
                div {
                    Class "rp-hint"
                    Primitives.showWhen (get (fun v -> match v.Occluders with Some o -> o.Length = 0 | None -> false) false)
                    "No box blocks light on this region."
                }
            }
        }

    // The row nodes stay and only their texts follow the view model, so a recompute
    // replaces no element. `count` must change only with the number of rows.
    let private rowsByIndex (count : aval<int>) (row : int -> DomNode) =
        count |> AVal.map (fun n -> IndexList.ofList [ 0 .. n - 1 ]) |> AList.ofAVal |> AList.map row

    let private cost (env : Env<Message>) (model : AdaptiveModel) =
        let vm = model.CostVM
        let widthOf (x : aval<float>) = x |> AVal.map (fun x -> pct x 1.0)
        let busy = model.Optimizing
        let idle = busy |> AVal.map not

        let split (k : int) = rowAt vm (fun v -> v.Split) k
        let splitSeg (cls : string) (k : int) = bar cls (widthOf (field (split k) (fun p -> p.Share) 0.0))
        let splitKey (cls : string) (k : int) = swatchKey cls (field (split k) (fun p -> p.Name + " " + p.Text) "")
        let surfaceRow (k : int) =
            let part = rowAt vm (fun v -> v.Surfaces) k
            div {
                Class "ex-row co-surface-row"
                cell "ex-id" part (fun p -> p.Name)
                cell "ex-num" part (fun p -> p.Text)
                div { Class "ex-mini"; bar "co-total" (widthOf (field part (fun p -> p.Share) 0.0)) }
            }

        let zoneRow (i : int) =
            let row = rowAt vm (fun v -> v.Zones) i
            let n (f : ZoneRow -> string) = cell "ex-num" row f
            let value (label : string) (cls : string) (f : ZoneRow -> string) = pair label cls (field row f "")
            div {
                Class "ex-row co-zone-row"
                span {
                    Class "co-zone-name"
                    span { Class "pn-swatch"; row |> AVal.map (Option.map (fun r -> Style [Background r.Color])) }
                    cell "ex-id" row (fun r -> r.Name)
                }
                n (fun r -> r.Area); n (fun r -> r.Target); n (fun r -> r.Mean); n (fun r -> r.Min); n (fun r -> r.Uniformity); n (fun r -> r.Fulfilled)
                div {
                    Class "co-line"
                    value "Power" "ex-v" (fun r -> r.Power)
                    value "Overshoot" "ex-v" (fun r -> r.Overshoot)
                    value "Counterfactual cost" "ex-v co-counterfactual" (fun r -> r.Counterfactual)
                }
            }

        let lightRow (i : int) =
            let row = rowAt vm (fun v -> v.Lights) i
            let n (f : CostLightRow -> string) = cell "ex-num" row f
            let seg (cls : string) (f : CostLightRow -> float) = bar cls (widthOf (field row f 0.0))
            div {
                Class "ex-row co-light-row ex-click"
                Dom.OnClick(fun _ -> emitFor env row (fun r -> Select (LightSel r.LightId)))
                cell "ex-id" row (fun r -> r.LightId)
                cell "ex-type" row (fun r -> r.TypeKey)
                n (fun r -> r.Dim); n (fun r -> r.Power)
                cell "ex-num co-util" row (fun r -> r.Util)
                n (fun r -> r.Removal)
                div {
                    Class "co-line"
                    div { Class "ex-mini co-parts"; seg "co-need" (fun r -> r.NeedShare); seg "co-over" (fun r -> r.OverShare); seg "co-off" (fun r -> r.OffShare) }
                    cell "co-parts-text" row (fun r -> sprintf "need %s · over %s · off %s" r.Need r.Over r.Off)
                }
            }

        let region = field vm (fun v -> v.Region) None
        let regionText (f : RegionCost -> string) = field region f ""
        let regionLights =
            region
            |> AVal.map (function Some r -> IndexList.ofArray r.Lights | None -> IndexList.empty)
            |> AList.ofAVal
            |> AList.map (fun (id, power, share) ->
                div {
                    Class "ex-row co-surface-row ex-click"
                    Dom.OnClick(fun _ -> env.Emit [Select (LightSel id)])
                    span { Class "ex-id"; id }
                    num (sprintf "%s (%s)" power (Fmt.pct share))
                    div { Class "ex-mini"; div { Class "co-total"; Style [Width (pct share 1.0)] } }
                })

        div {
            Class "rp-content ex co"
            onTab model CostTab

            div { Class "ex-kv co-total-line"; span { Class "ex-k"; "Total power" }; span { Class "ex-v"; Attribute("id", "cost-total"); field vm (fun v -> v.Total) "" } }
            div { Class "ex-balance"; splitSeg "co-need" 0; splitSeg "co-over" 1; splitSeg "co-off" 2 }
            div { Class "ex-keys"; splitKey "co-need" 0; splitKey "co-over" 1; splitKey "co-off" 2 }

            div {
                Class "rp-buttons"
                Primitives.tbButton "btn-optimize" optimizeHint idle "Optimize dimming" (fun () -> env.Emit [RunOptimize false])
                actionButton "All lights to 100 %" (fun () -> env.Emit [Commit AllTo100])
                span { Class "rp-hint co-busy"; Primitives.showWhen busy; "computing" }
            }
            div { Attribute("id", "optimize-result"); Class "co-result"; Primitives.showWhen (model.OptLine |> AVal.map (fun t -> t <> "")); model.OptLine }

            section "By receiving surface"
            div { Class "ex-table"; surfaceRow 0; surfaceRow 1; surfaceRow 2; surfaceRow 3; surfaceRow 4 }

            section "Zones"
            div {
                Class "ex-row co-zone-row ex-th"
                span { "Zone" }; num "Area"; num "Target"; num "Mean"; num "Min"; num "Uniform."; num "Fulfilled"
            }
            div { Attribute("id", "cost-zones"); Class "ex-table"; rowsByIndex model.CostZoneRows zoneRow }
            div {
                Class "rp-buttons"
                Primitives.tbButton "btn-zone-costs" "Power saved by the optimizer if a zone had no target" idle "Compute zone costs" (fun () ->
                    env.Emit [RunOptimize true])
            }

            div {
                Class "ex-block"
                Primitives.showWhen (region |> AVal.map Option.isSome)
                section "Probe region"
                kv "cost-region" "Allocated power" (regionText (fun r -> r.Cost))
                kv "" "Share of total" (regionText (fun r -> r.Share))
                kv "" "Mean cost density" (regionText (fun r -> r.Density))
                div { Class "ex-table"; regionLights }
            }

            section "Lights, least useful first"
            div {
                Class "ex-row co-light-row ex-th"
                span { "Light" }; span { "Type" }; num "Dim"; num "Power"; num "Utilisation"; num "Removal"
            }
            div { Attribute("id", "cost-lights"); Class "ex-table"; rowsByIndex model.CostLightRows lightRow }
        }

    let private suggestions (env : Env<Message>) (model : AdaptiveModel) =
        let vm = model.SuggestVM
        let idle = model.Optimizing |> AVal.map not

        let row (list : int) (i : int) =
            let r = rowAt vm (fun v -> if list = 1 then v.List1 else v.List2) i
            let text (f : SuggestRow -> string) = field r f ""
            let filled (f : SuggestRow -> string) = Primitives.showWhen (field r (fun x -> f x <> "") false)
            let value (label : string) (f : SuggestRow -> string) =
                span { Class "co-pair"; filled f; span { Class "ex-k"; label }; span { Class "ex-v"; text f } }
            let action (label : string) (title : string) (kinds : string list) (enabled : aval<bool>) (msg : Message) =
                button {
                    Class "tb-btn"
                    Attribute("title", title)
                    Primitives.showWhen (field r (fun x -> List.contains x.Kind kinds) false)
                    enabled |> AVal.map (fun on -> if on then None else Some (Attribute("disabled", "disabled")))
                    Dom.OnClick(fun _ -> env.Emit [msg])
                    label
                }
            let edits = [ "RAISE"; "ADD"; "MOVE"; "REMOVE_BOX"; "REMOVE_LIGHT" ]
            div {
                Class "sg-row"
                Dom.OnMouseEnter(fun _ -> env.Emit [HoverSuggestion (Some (list, i))])
                Dom.OnMouseLeave(fun _ -> env.Emit [HoverSuggestion None])
                div {
                    Class "sg-head"
                    span { Attribute("id", sprintf "%s-%d-kind" (if list = 1 then "sugg" else "sugg2") i); Class "sg-kind"; text (fun x -> x.Kind) }
                    span { Class "sg-text"; text (fun x -> x.Text) }
                }
                if list = 1 then
                    div {
                        Class "sg-numbers"
                        value "Gain" (fun x -> x.Gain)
                        value "Coverage" (fun x -> x.Coverage)
                        value "Added power" (fun x -> x.AddedPower)
                        value "Gain per added watt" (fun x -> x.PerWatt)
                    }
                    div { Class "sg-side"; filled (fun x -> x.SideEffect); text (fun x -> "Side effect: " + x.SideEffect) }
                div {
                    Class "rp-buttons"
                    action "Preview" "Simulate the scene with this edit" edits Primitives.always (PreviewSuggestion (list, i))
                    action "Apply" "Commit this edit as one undo step" edits Primitives.always (ApplySuggestion (list, i))
                    action "Run" optimizeHint [ "OPTIMIZE" ] idle (RunOptimize false)
                    action "Select" "Select this light" [ "LOW_UTIL" ] Primitives.always (ApplySuggestion (list, i))
                }
            }

        div {
            Class "rp-content ex sg"
            onTab model SuggestionsTab

            section "Fix region deficit"
            div {
                Attribute("id", "sugg-note")
                Class "rp-hint"
                Primitives.showWhen (field vm (fun v -> v.Note <> "") false)
                field vm (fun v -> v.Note) ""
            }
            div { Attribute("id", "sugg-list1"); Class "ex-table"; rowsByIndex model.SuggestRows1 (row 1) }

            section "Reduce cost"
            div { Attribute("id", "sugg-list2"); Class "ex-table"; rowsByIndex model.SuggestRows2 (row 2) }
        }

    let private scenarios (env : Env<Message>) (model : AdaptiveModel) =
        let vm = model.ScenarioVM

        let row (i : int) =
            let r = rowAt vm (fun v -> v.Rows) i
            let act (f : ScenarioRow -> Message) = emitFor env r f
            let value (label : string) (f : ScenarioRow -> string) = pair label "ex-v" (field r f "")
            let highlighted = (r, model.ScenarioHighlight) ||> AVal.map2 (fun x h -> x |> Option.exists (fun x -> h = Some x.ScenarioId))
            div {
                Attribute("id", sprintf "scen-row-%d" i)
                Class "sc-row"
                Primitives.classWhen "sc-hi" highlighted
                div {
                    Class "sc-head"
                    Primitives.textField "" (field r (fun x -> x.Name) "") model.LegendRev (fun text -> act (fun x -> RenameScenario (x.ScenarioId, text)))
                    div {
                        Class "rp-buttons"
                        Primitives.tbButton "" "Replace the scene by this scenario (one undo step)" Primitives.always "Restore" (fun () ->
                            act (fun x -> RestoreScenario x.ScenarioId))
                        button {
                            Class "tb-btn"
                            Attribute("title", "Compare against this scenario in display mode V10")
                            Primitives.classWhen "tb-btn-active" (field r (fun x -> x.IsReference) false)
                            Dom.OnClick(fun _ -> act (fun x -> SetReference (if x.IsReference then None else Some x.ScenarioId)))
                            "Reference"
                        }
                        actionButton "Delete" (fun () -> act (fun x -> DeleteScenario x.ScenarioId))
                    }
                }
                div {
                    Class "sg-numbers"
                    value "Power" (fun x -> x.Power)
                    value "Fulfilment" (fun x -> x.Fulfilment)
                    value "Worst zone" (fun x -> x.WorstZone)
                    value "Lights" (fun x -> x.Lights)
                    value "Investment" (fun x -> x.Investment)
                    value "Unneeded" (fun x -> x.Unneeded)
                }
            }

        let dot (i : int) =
            let d = rowAt vm (fun v -> v.Dots) i
            div {
                Class "sc-dot"
                Primitives.classWhen "sc-hollow" (field d (fun x -> x.Hollow) false)
                Primitives.showWhen (d |> AVal.map Option.isSome)
                d |> AVal.map (Option.map (fun x -> Style [Left (pct x.X 1.0); Bottom (pct x.Y 1.0)]))
                Dom.OnClick(fun _ ->
                    match AVal.force d with
                    | Some x when not x.Hollow -> env.Emit [HighlightScenario (Some x.DotId)]
                    | _ -> ())
                cell "sc-dot-label" d (fun x -> x.Label)
            }

        div {
            Class "rp-content ex sc"
            onTab model ScenariosTab

            div {
                Class "rp-buttons"
                Primitives.tbButton "btn-snapshot" "Store the current scene as a scenario" Primitives.always "Snapshot" (fun () -> env.Emit [Snapshot])
            }
            div { Class "rp-hint"; Primitives.showWhen (model.ScenarioRows |> AVal.map (fun n -> n = 0)); "No scenarios yet." }
            div { Attribute("id", "scen-table"); Class "ex-table"; rowsByIndex model.ScenarioRows row }

            section "Power against fulfilment"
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
                span { Class "sc-axis sc-axis-x1"; field vm (fun v -> v.XMax) "" }
                span { Class "sc-axis sc-axis-xl"; field vm (fun v -> v.XLabel) "" }
            }
            div { Class "rp-hint"; "Fulfilment upward. The hollow dot is the current state; a click on a dot marks its row." }
        }

    let private previewBlock (env : Env<Message>) (model : AdaptiveModel) =
        let preview = model.PreviewVM
        let text (f : PreviewVM -> string) = field preview f ""
        div {
            Class "ex-preview"
            Primitives.showWhen (preview |> AVal.map Option.isSome)
            div { Class "rp-head"; text (fun p -> "Preview: " + p.Label) }
            div { Class "ex-kv"; span { Class "ex-k"; text (fun p -> p.PredictedLabel) }; span { Class "ex-v"; Attribute("id", "preview-predicted"); text (fun p -> p.Predicted) } }
            kv "preview-simulated" "Simulated gain (with bounce)" (text (fun p -> p.Simulated))
            div {
                Class "rp-buttons"
                Primitives.tbButton "btn-preview-apply" "Commit the previewed edit as one undo step"
                    (field preview (fun p -> p.CanApply && p.Ready) false) "Apply" (fun () -> env.Emit [ApplyPreview])
                Primitives.tbButton "btn-preview-cancel" "" Primitives.always "Cancel" (fun () -> env.Emit [CancelPreview])
            }
        }

    let rightPanel (env : Env<Message>) (model : AdaptiveModel) =
        let header (id : string) (text : string) (t : RightTab) =
            button {
                Attribute("id", id)
                Class "rp-tab"
                Primitives.classWhen "rp-tab-active" (model.RightTab |> AVal.map ((=) t))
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
