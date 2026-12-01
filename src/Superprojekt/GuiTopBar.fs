namespace Superprojekt

open Aardvark.Base
open Aardworx.WebAssembly
open FSharp.Data.Adaptive
open Aardvark.Dom

module GuiTopBar =

    open Primitives

    // levelSeat: the screenshot-mode seat for the Pair/Pin level chrome — it
    // is built by GuiRail (compiled after this file), so the view passes it in.
    let topBar (env : Env<Message>) (model : AdaptiveModel) (hoverCoord : aval<V3d option>) (levelSeat : DomNode) =
        div {
            Class "top-bar"
            // Screenshot mode lets the bar wrap; the left column and the
            // placement banner follow its height through --tbh.
            OnBoot [
                "(function(){ var el=__THIS__;"
                "new ResizeObserver(function(){ document.documentElement.style.setProperty('--tbh',el.getBoundingClientRect().height+'px'); }).observe(el);"
                "})();"
            ]
            div {
                Class "tb-cut"
                Attribute("title", "Near cut: slice the scene in place — the plane sits at this fraction of the distance to the orbit centre, a thick line marks the intersection; 0 = off")
                inlineSlider "▤ Near cut" 0.0 1.25 0.01
                    (fun v -> if v <= 0.005 then "off" else sprintf "%.2f" v)
                    model.NearCutFrac (fun v -> env.Emit [SetNearCut v])
            }
            div {
                Class "tb-cut"
                Attribute("title", "Far cut: hide everything beyond the plane at this fraction of the distance to the orbit centre, a thick line marks the intersection; right end = off")
                inlineSlider "▤ Far cut" 0.05 2.5 0.01
                    (fun v -> if v >= 2.495 then "off" else sprintf "%.2f" v)
                    model.FarCutFrac (fun v -> env.Emit [SetFarCut v])
            }

            // Isolate pins: a view/render mode, so it lives with the other
            // render controls, not among the inspection instruments. The flag
            // stays per workflow level (LevelFlags) — the checkbox reads and
            // toggles the CURRENT level's.
            div {
                Class "tb-ct"
                Attribute("title", "Isolate pins: show only the pin patches; off shows the full textured meshes. Remembered per workflow level.")
                compactToggle "◍ Isolate pins"
                    ((model.Focus, model.AnchorGhostMode) ||> AVal.map2 LevelFlags.get)
                    (fun () -> env.Emit [ToggleAnchorGhostMode])
            }

            // Spring-loaded peek buttons: press-and-hold twins of the V/B keys
            // (the reducer re-guards, releases always land). Pointer capture
            // keeps the release landing even when the cursor slides off the
            // button mid-hold. DISABLED when a peek couldn't land — hidden
            // buttons are undiscoverable chrome; the ONE omission is V at
            // Matrix, where a REF/MOV flip has no meaning at all. Mirrors the
            // reducer's guards: V = the pair loaded + a pair-mesh isolate lock
            // (the peek swaps it), B = the pair loaded + registered, or the
            // whole graph at Matrix once an edge exists.
            let pairLoaded =
                AVal.custom (fun t ->
                    (match model.Focus.GetValue t with FocusPair | FocusPin -> true | FocusMatrix -> false) &&
                    (match (model.Sel.GetValue t).Pair with
                     | Some (a, b) ->
                        let loaded = model.MeshesLoaded.Content.GetValue t
                        HashSet.contains a loaded && HashSet.contains b loaded
                     | None -> false))
            let atMatrix = model.Focus |> AVal.map (fun f -> f = FocusMatrix)
            // Mirrors the reducer's guard: ANY effective isolation on a pair
            // mesh arms the flip — the committed lock or a transient (tile /
            // ◎-side hover, armed A/B pick).
            let canVis =
                AVal.custom (fun t ->
                    pairLoaded.GetValue t &&
                    (let eff, _ =
                        MeshVisibility.effectiveNarrowing (model.PinFocusHover.GetValue t)
                            (model.ArmedPick.GetValue t) (model.TileIsolateHover.GetValue t)
                            (model.TileIsolate.GetValue t) ((model.Sel.GetValue t).Point)
                     match eff, (model.Sel.GetValue t).Pair with
                     | Some m, Some (a, b) -> m = a || m = b
                     | _ -> false))
            let canPose =
                AVal.custom (fun t ->
                    let g = model.RegGraph.GetValue t
                    match model.Focus.GetValue t with
                    | FocusMatrix ->
                        let loaded = model.MeshesLoaded.Content.GetValue t
                        RegGraph.hasEdges g &&
                        g.Edges |> Map.forall (fun child e ->
                            HashSet.contains child loaded && HashSet.contains e.Parent loaded)
                    | FocusPair | FocusPin ->
                        pairLoaded.GetValue t &&
                        (match (model.Sel.GetValue t).Pair with
                         | Some (a, b) -> (RegGraph.pairEdge a b g).IsSome
                         | None -> false))
            // data-key: the control window's mirror holds the peek by
            // forwarding this key (a forwarded pointer cannot be captured).
            let peekBtn (label : string) (key : string) (title : string) (offHint : string)
                        (showA : aval<bool>) (canA : aval<bool>) (heldA : aval<bool>) (set : bool -> unit) =
                button {
                    Class "tb-btn-tiny tb-peek"
                    Attribute("data-key", key)
                    Primitives.showWhen showA
                    classWhen "tb-btn-active" heldA
                    canA |> AVal.map (fun ok ->
                        if ok then Some (Attribute("title", title))
                        else Some (Attribute("title", title + offHint)))
                    canA |> AVal.map (fun ok ->
                        if ok then None else Some (Attribute("disabled", "disabled")))
                    Dom.OnPointerDown((fun _ -> set true), pointerCapture = true)
                    Dom.OnPointerUp((fun _ -> set false), pointerCapture = true)
                    label
                }
            div {
                Class "tb-peeks"
                span { Class "lp-sublabel"; "Peek" }
                peekBtn "◌ V" "v" "Hold: flip the isolation to the pair's other mesh — same spot, other epoch (same as holding V)"
                    " — available at the Pair/Pin level while a pair mesh is isolated (lock or hover)"
                    (atMatrix |> AVal.map not) canVis model.PeekVis (fun h -> env.Emit [SetPeekVis h])
                peekBtn "↺ B" "b" "Hold: the registered meshes snap to their as-loaded poses — did registration help? (same as holding B); at Matrix the whole graph blinks at once"
                    " — available once the pair (at Matrix: the graph) is registered"
                    (AVal.constant true) canPose model.PeekPose (fun h -> env.Emit [SetPeekPose h])
            }

            // The selected pair's view switches: which of its two meshes
            // render solid (the tile isolate), the overlap-only gate, and
            // the two workspace verbs the video layout's matrix-only rail
            // no longer shows (place a pin, back to the overview).
            let inPair =
                (model.Focus, model.Sel) ||> AVal.map2 (fun f s -> f <> FocusMatrix && s.Pair.IsSome)
            let placing =
                model.ScanPins.Placement |> AVal.map (function PlacementActive _ -> true | PlacementIdle -> false)
            let isoBtn (pick : (string * string -> string) option) =
                let target () =
                    match pick, (AVal.force model.Sel).Pair with
                    | Some f, Some p -> Some (Some (f p))
                    | None, _ -> Some None
                    | Some _, None -> None
                let active =
                    AVal.custom (fun t ->
                        let iso = model.TileIsolate.GetValue t
                        match pick, (model.Sel.GetValue t).Pair with
                        | Some f, Some p -> iso = Some (f p)
                        | None, _ -> iso.IsNone
                        | Some _, None -> false)
                let label =
                    AVal.custom (fun t ->
                        match pick, (model.Sel.GetValue t).Pair with
                        | Some f, Some p ->
                            let i = HashMap.tryFind (f p) (model.MeshOrder.Content.GetValue t) |> Option.defaultValue 0
                            sprintf "Only %d" (i + 1)
                        | None, _ -> "Both"
                        | Some _, None -> "")
                button {
                    Class "cbb-btn"
                    classWhen "cbb-btn-active" active
                    Attribute("title", "Which of the pair's two meshes render solid — the other drops to its ghost. F2 cycles, F3 flips.")
                    Dom.OnClick(fun _ -> target () |> Option.iter (fun iso -> env.Emit [SetPairIsolate iso]))
                    label
                }
            div {
                Class "tb-pair"
                showWhen inPair
                div {
                    Class "cbb"
                    isoBtn None
                    isoBtn (Some fst)
                    isoBtn (Some snd)
                }
                div {
                    Class "tb-ct"
                    Attribute("title", "Overlap only: the pair renders textured only where both meshes have surface (feathered by the gear menu's Overlap feather); everything else drops to its ghost")
                    compactToggle "◐ Overlap only" model.OverlapOnly (fun () -> env.Emit [ToggleOverlapOnly])
                }
                button {
                    Class "tb-btn"
                    placing |> AVal.map (fun p -> if p then Some (Attribute("disabled", "disabled")) else None)
                    Attribute("title", "Place a pin on this pair: click the centre, then one correspondence point per mesh — each landed click arms the next step. Esc cancels. Key: F4")
                    Dom.OnClick(fun _ ->
                        match (AVal.force model.Sel).Pair with
                        | Some p -> env.Emit [ScanPinMsg (BeginPinTransaction p)]
                        | None -> ())
                    "＋ Pin"
                }
                button {
                    Class "tb-btn"
                    Attribute("title", "Leave the pair: back to the whole dataset (same as Esc)")
                    Dom.OnClick(fun _ -> env.Emit [SetFocus FocusMatrix])
                    "⌂ All"
                }
            }

            // Screenshot mode: the inspection controls leave the panel (which
            // keeps the histogram alone) — its show/hide, the error-map
            // toggle and the brush clear sit here, followed by the level
            // chrome.
            div {
                Class "tb-shot"
                showWhen model.ScreenshotMode
                div {
                    Class "tb-ct"
                    Attribute("title", "Show or hide the histogram panel")
                    compactToggle "Histogram" model.ShotInspectOpen (fun () -> env.Emit [ToggleShotInspect])
                }
                div {
                    Class "tb-ct"
                    Attribute("title", "False-colour error map in 3D on the histogram's scale: the moving mesh against its reference (at Matrix every registered mesh against its parent). Brushing the histogram turns the map off; turning the map on clears the brush.")
                    compactToggle "Error map (3D)" model.CellMapOn (fun () -> env.Emit [ToggleCellMap])
                }
                div {
                    Class "tb-ct"
                    Attribute("title", "Show or hide the 3D coordinate cross at the origin")
                    compactToggle "Origin" model.ShotOriginOn (fun () -> env.Emit [ToggleShotOrigin])
                }
                div {
                    Class "tb-ct"
                    Attribute("title", "Show or hide the reference mesh's 3D bounding box")
                    compactToggle "Bounding box" model.ShotBoxOn (fun () -> env.Emit [ToggleShotBox])
                }
                button {
                    Class "rail-btn cw-clearbrush"
                    model.BrushedSamples |> AVal.map (fun s ->
                        if Set.isEmpty s then Some (Attribute("disabled", "disabled")) else None)
                    Attribute("title", "Clear the histogram brush selection (and its 3D dots)")
                    Dom.OnClick(fun _ -> env.Emit [SetBrushedSamples []])
                    "⊗ Clear brush"
                }
            }
            levelSeat

            div {
                Class "tb-right"
                classWhen "study-on" (model.Study |> AVal.map (fun s -> s <> StudyOff))
                // User-study chrome (the /study URL): the phase banner — warm-up
                // carries the proctor's start button. .study-on faints the debug
                // buttons via CSS; they stay clickable, since a gear-menu dataset
                // switch is the mode's exit path.
                div {
                    Class "tb-study"
                    showWhen (model.Study |> AVal.map (fun s -> s <> StudyOff))
                    span {
                        Class "tb-study-text"
                        model.Study |> AVal.map (function
                            | StudyWarmup -> "Warm-up mode"
                            | StudyLive   -> "Study mode"
                            | StudyOff    -> "")
                    }
                    button {
                        Class "tb-btn tb-study-start"
                        showWhen (model.Study |> AVal.map ((=) StudyWarmup))
                        Attribute("title", "End the warm-up: switch to the study dataset and begin the user study")
                        Dom.OnClick(fun _ ->
                            if AVal.force model.Datasets |> List.contains StudyMode.studyDataset then
                                env.Emit [SetStudyStartPending true]
                            else
                                env.Emit [ShowToast (sprintf "Dataset '%s' not found on the server" StudyMode.studyDataset)])
                        "Start User Study"
                    }
                }
                div {
                    Class "tb-coord"
                    Attribute("title", "Cursor world coordinate (drops to the mean-elevation XY plane when off-mesh)")
                    let fmt (p : V3d) = sprintf "%.1f  %.1f  %.1f" p.X p.Y p.Z
                    span {
                        Class "tb-coord-w"
                        hoverCoord |> AVal.map (function Some p -> "world " + fmt p | None -> "world  –")
                    }
                }
                // The hidden mesh menu: reference-root designation + per-mesh
                // render toggles — out of the workflow rail by design.
                div {
                    Class "tb-gear-wrap"
                    button {
                        Class "tb-btn-tiny"
                        classWhen "tb-btn-active" model.MeshMenuOpen
                        Attribute("title", "Meshes: reference root + per-mesh rendering")
                        Dom.OnClick(fun _ -> env.Emit [ToggleMeshMenu])
                        "▦"
                    }
                    div {
                        Class "tb-gear-popover tb-mesh-popover"
                        showWhen model.MeshMenuOpen
                        div {
                            Class "tb-gear-row"
                            span { Class "lp-sublabel"; "Reference root · rendering" }
                        }
                        model.MeshNames |> AList.map (fun name ->
                            let idxVal = model.MeshOrder |> AMap.tryFind name |> AVal.map (Option.defaultValue 0)
                            let isRoot = model.RegGraph |> AVal.map (fun g -> g.Root = Some name)
                            let hm = model.MeshHeatmap |> AVal.map (fun m -> Map.tryFind name m |> Option.defaultValue HeatOff)
                            let hid = model.HiddenMeshes |> AVal.map (Set.contains name)
                            div {
                                Class "tb-gear-row tb-mesh-setup-row"
                                idxVal |> AVal.map (fun i -> Some (Attribute("title", sprintf "mesh %d" (i + 1))))
                                span { Class "pmx-sw"; (idxVal, isRoot) ||> AVal.map2 (fun i r -> Some (Style [Css.Background (c4bToRgbCss (meshColorRoot r i))])) }
                                span { Class "pmx-num"; idxVal |> AVal.map (fun i -> string (i + 1)) }
                                button {
                                    Class "tb-gear-btn tb-vis-btn"
                                    classWhen "tb-vis-off" hid
                                    Attribute("title", "Show / hide this mesh in the 3D view (camera-path keyframes record the hidden set)")
                                    Dom.OnClick(fun _ -> env.Emit [ToggleMeshHidden name])
                                    hid |> AVal.map (fun h -> if h then "○" else "●")
                                }
                                button {
                                    Class "tb-gear-btn tb-ref-btn"
                                    classWhen "setup-ref-on" isRoot
                                    Attribute("title", "Designate as the reference root. Re-rooting inside the registered tree keeps the registration; a mesh outside it clears the graph.")
                                    Dom.OnClick(fun _ -> env.Emit [SetRegRoot name])
                                    isRoot |> AVal.map (fun r -> if r then "★ Reference" else "☆ Set reference")
                                }
                                div {
                                    Class "rail-mesh-modes"
                                    Attribute("title", "Error visualization for this mesh: Textured · Distance · Shape · Incidence")
                                    compactButtonBar [
                                        "Tex",  (hm |> AVal.map ((=) HeatOff)),       (fun () -> env.Emit [SetMeshHeatmap(name, HeatOff)])
                                        "Dst",  (hm |> AVal.map ((=) HeatRange)),     (fun () -> env.Emit [SetMeshHeatmap(name, HeatRange)])
                                        "Shp",  (hm |> AVal.map ((=) HeatShape)),     (fun () -> env.Emit [SetMeshHeatmap(name, HeatShape)])
                                        "Inc",  (hm |> AVal.map ((=) HeatIncidence)), (fun () -> env.Emit [SetMeshHeatmap(name, HeatIncidence)])
                                    ]
                                }
                            })
                        let markVis (label : string) (title : string) (hid : aval<bool>) (msg : Message) =
                            let text = hid |> AVal.map (fun h -> if h then "○ " + label else "● " + label)
                            button {
                                Class "tb-gear-btn tb-vis-btn"
                                classWhen "tb-vis-off" hid
                                Attribute("title", title)
                                Dom.OnClick(fun _ -> env.Emit [msg])
                                text
                            }
                        div {
                            Class "tb-gear-row"
                            span { Class "lp-sublabel"; "Marks" }
                            markVis "Pins" "Show / hide every pin's area ring, contact rings, flag and label (camera-path keyframes record it)"
                                model.PinsHidden TogglePinsHidden
                            markVis "Points" "Show / hide the correspondence points (crosshairs and their surface reveals; camera-path keyframes record it)"
                                model.PointsHidden TogglePointsHidden
                        }
                        let anyShapeOn =
                            model.MeshHeatmap |> AVal.map (Map.exists (fun _ h -> h = HeatShape))
                        div {
                            Class "tb-gear-row"
                            showWhen anyShapeOn
                            inlineSlider "Shape ≥" 0.0 1.0 0.01 (sprintf "%.2f") model.ShapeThreshold (fun v ->
                                env.Emit [SetShapeThreshold v])
                        }
                    }
                }
                div {
                    Class "tb-gear-wrap"
                    // Data-state checkpoints (browser localStorage): the view
                    // owns the storage IO — the reducer only ever receives the
                    // refreshed name list and a LOADED checkpoint's parsed
                    // data (ApplyCheckpoint; a dataset switch rides in front
                    // when the checkpoint belongs to another dataset).
                    let ckRefresh () =
                        let names =
                            try
                                (JSRuntime.Instance.Invoke<string>("spCkList") : string).Split('\n')
                                |> Array.filter (fun s -> s <> "")
                                |> Array.toList
                            with _ -> []
                        env.Emit [SetCheckpoints names]
                    let ckSave (name : string) =
                        match AVal.force model.ActiveDataset with
                        | None -> env.Emit [ShowToast "No dataset loaded — nothing to save"]
                        | Some ds ->
                            let pins =
                                model.ScanPins.Pins.Content |> AVal.force |> HashMap.toList
                                |> List.map snd
                                |> List.sortBy (fun p -> p.CreatedAt, p.ShortName)
                            let json = CheckpointStore.serialize ds (AVal.force model.RegGraph) pins (AVal.force model.CamPath)
                            let ok = try JSRuntime.Instance.Invoke<bool>("spCkSave", name, json) with _ -> false
                            env.Emit [ShowToast (if ok then sprintf "Checkpoint '%s' saved" name
                                                 else "Checkpoint could not be stored")]
                            ckRefresh ()
                    // Crash protection: the silent ~1-min auto-save into the
                    // reserved "autosave" checkpoint — no toast, no list
                    // refresh (the gear click refreshes anyway).
                    let ckAutoSave () =
                        match AVal.force model.ActiveDataset with
                        | None -> ()
                        | Some ds ->
                            let pins =
                                model.ScanPins.Pins.Content |> AVal.force |> HashMap.toList
                                |> List.map snd
                                |> List.sortBy (fun p -> p.CreatedAt, p.ShortName)
                            let json = CheckpointStore.serialize ds (AVal.force model.RegGraph) pins (AVal.force model.CamPath)
                            try JSRuntime.Instance.Invoke<bool>("spCkSave", "autosave", json) |> ignore with _ -> ()
                    let ckLoad (name : string) =
                        let json = try JSRuntime.Instance.Invoke<string>("spCkLoad", name) with _ -> ""
                        match CheckpointStore.tryDeserialize json with
                        | None -> env.Emit [ShowToast (sprintf "Checkpoint '%s' could not be read" name)]
                        | Some (ds, g, pins, path) ->
                            if AVal.force model.ActiveDataset <> Some ds then
                                env.Emit [SetActiveDataset ds]
                                ServerActions.loadDataset env ds
                            env.Emit [ApplyCheckpoint(name, ds, g, pins, path)]
                    let ckDelete (name : string) =
                        (try JSRuntime.Instance.Invoke<bool>("spCkDel", name) |> ignore with _ -> ())
                        env.Emit [ShowToast (sprintf "Checkpoint '%s' deleted" name)]
                        ckRefresh ()
                    button {
                        Class "tb-btn-tiny"
                        classWhen "tb-btn-active" model.GearPopoverOpen
                        Attribute("title", "Debug & settings")
                        Dom.OnClick(fun _ -> ckRefresh (); env.Emit [ToggleGearPopover])
                        "⚙"
                    }
                    // The auto-save timer: a hidden bridge ticks every minute
                    // (the brush-bridge pattern — DOM interval → input event →
                    // this handler); the checkbox gates the save, not the tick.
                    input {
                        Class "ck-auto-bridge"
                        OnBoot [
                            "(function(){ var el=__THIS__;"
                            "setInterval(function(){ el.dispatchEvent(new Event('input',{bubbles:true})); },60000);"
                            "})();"
                        ]
                        Dom.OnInput(fun _ -> if AVal.force model.AutoCkOn then ckAutoSave ())
                    }
                    let gearSlider label lo hi step fmt v (msg : float -> Message) =
                        div {
                            Class "tb-gear-row"
                            inlineSlider label lo hi step fmt v (fun x -> env.Emit [msg x])
                        }
                    div {
                        Class "tb-gear-popover"
                        showWhen model.GearPopoverOpen
                        div {
                            Class "tb-gear-row"
                            span { Class "lp-sublabel"; "Dataset" }
                            div {
                                Class "tb-gear-btn-row"
                                model.Datasets |> AVal.map IndexList.ofList |> AList.ofAVal |> AList.map (fun dataset ->
                                    let isActive = model.ActiveDataset |> AVal.map (fun a -> a = Some dataset)
                                    button {
                                        Class "tb-gear-btn"
                                        classWhen "active" isActive
                                        Dom.OnClick(fun _ ->
                                            env.Emit [SetActiveDataset dataset]
                                            ServerActions.loadDataset env dataset)
                                        dataset
                                    })
                            }
                        }
                        // ── Checkpoints: the DATA state of one registration
                        // scenario (dataset + graph + pins) in localStorage.
                        div {
                            Class "tb-gear-row"
                            span { Class "lp-sublabel"; "Checkpoints" }
                            input {
                                Class "tb-ck-input"
                                Attribute("placeholder", "checkpoint name")
                                Dom.OnInput(fun e -> env.Emit [SetCheckpointName e.Value])
                            }
                            button {
                                Class "tb-gear-btn"
                                Attribute("title", "Save the current data state (dataset, registration graph, pins) under this name — an existing name is overwritten")
                                Dom.OnClick(fun _ ->
                                    let n = (AVal.force model.CheckpointName).Trim()
                                    if n = "" then env.Emit [ShowToast "Name the checkpoint first"]
                                    else ckSave n)
                                "Save"
                            }
                        }
                        div {
                            Class "tb-gear-row"
                            compactToggle "Auto-save (1 min)" model.AutoCkOn (fun () ->
                                env.Emit [ToggleAutoCk])
                            button {
                                Class "tb-gear-btn"
                                Attribute("title", "Recover the last auto-saved data state (the 'autosave' checkpoint)")
                                Dom.OnClick(fun _ ->
                                    let stored = try JSRuntime.Instance.Invoke<string>("spCkLoad", "autosave") with _ -> ""
                                    if stored = "" then env.Emit [ShowToast "No autosave stored yet"]
                                    else ckLoad "autosave")
                                "Restore last checkpoint"
                            }
                        }
                        div {
                            Class "tb-ck-rows"
                            let ckRows =
                                model.Checkpoints
                                |> AVal.map IndexList.ofList |> AList.ofAVal
                                |> AList.map (fun name ->
                                    div {
                                        Class "tb-gear-row tb-ck-row"
                                        span { Class "tb-ck-name"; Attribute("title", name); name }
                                        button {
                                            Class "tb-gear-btn"
                                            Attribute("title", "Load this checkpoint — replaces the current registration + pins (switches the dataset first when needed)")
                                            Dom.OnClick(fun _ -> ckLoad name)
                                            "Load"
                                        }
                                        button {
                                            Class "tb-gear-btn"
                                            Attribute("title", "Overwrite this checkpoint with the CURRENT data state")
                                            Dom.OnClick(fun _ -> ckSave name)
                                            "⟳"
                                        }
                                        button {
                                            Class "tb-gear-btn"
                                            Attribute("title", "Delete this checkpoint")
                                            Dom.OnClick(fun _ -> ckDelete name)
                                            "✕"
                                        }
                                    })
                            ckRows
                        }
                        div {
                            Class "tb-gear-row"
                            span { Class "lp-sublabel"; "Rendering" }
                            compactButtonBar [
                                "Textured", (model.RenderingMode |> AVal.map (fun m -> m = Textured)), (fun () -> env.Emit [SetRenderingMode Textured])
                                "Shaded",   (model.RenderingMode |> AVal.map (fun m -> m = Shaded)),    (fun () -> env.Emit [SetRenderingMode Shaded])
                                "Slope",    (model.RenderingMode |> AVal.map (fun m -> m = SlopeColor)),(fun () -> env.Emit [SetRenderingMode SlopeColor])
                            ]
                        }
                        gearSlider "Outline edge threshold" 0.0001 0.01 0.0001 (sprintf "%.4f") model.OutlineThreshold SetOutlineThreshold
                        gearSlider "Outline thickness (px)" 1.0 8.0 0.5 (sprintf "%.1f px") model.OutlineWidthPx SetOutlineWidth
                        gearSlider "Isolines over Z range" 4.0 2000.0 1.0 (sprintf "%.0f") model.IsolineBands SetIsolineBands
                        gearSlider "Isoline opacity" 0.0 1.0 0.01 (sprintf "%.2f") model.IsolineOpacity SetIsolineOpacity
                        gearSlider "Camera speed" 0.05 2.0 0.01 (sprintf "%.2f") model.Camera.speed (fun v -> CameraMessage (OrbitMessage.SetSpeed v))
                        div {
                            Class "tb-gear-row"
                            compactToggle "Ghost silhouette" model.GhostSilhouette (fun () ->
                                env.Emit [ToggleGhostSilhouette])
                            inlineSlider "Ghost opacity" 0.0 1.0 0.01 (sprintf "%.2f") model.GhostOpacity (fun v ->
                                env.Emit [SetGhostOpacity v])
                        }
                        gearSlider "Shading strength" 0.0 1.0 0.01 (sprintf "%.2f") model.ShadingStrength SetShadingStrength
                        gearSlider "Slope threshold (°)" 1.0 89.0 1.0 (sprintf "%.0f°") model.SlopeThresholdDeg SetSlopeThresholdDeg
                        div {
                            Class "tb-gear-row"
                            numberInput "Quick-pin radius (m)" 0.01 50.0 0.005 (sprintf "%.3f") model.QuickPinRadius (fun v ->
                                env.Emit [SetQuickPinRadius v])
                        }
                        gearSlider "Overlap feather (m)" 0.0 3.0 0.05 (sprintf "%.2f m") model.FeatherRadius SetFeatherRadius
                        gearSlider "Isolation darkening" 0.0 1.0 0.05 (sprintf "%.2f") model.IsoDimStrength SetIsoDimStrength
                        gearSlider "Pin flag scale" 0.2 5.0 0.1 (sprintf "%.1f×") model.FlagScale SetFlagScale
                        gearSlider "Marker reveal radius (m)" 0.05 2.0 0.05 (sprintf "%.2f m") model.RevealRadius SetRevealRadius
                        gearSlider "Marker line weight" 0.5 3.0 0.1 (sprintf "%.1f×") model.MarkerWeight SetMarkerWeight
                        gearSlider "Pin ring weight" 0.5 5.0 0.1 (sprintf "%.1f×") model.PinLineWeight SetPinLineWeight
                        div {
                            Class "tb-gear-row"
                            span { Class "lp-sublabel"; "Dataset" }
                            span {
                                Class "tb-gear-val"
                                (model.ActiveDataset, model.SceneBounds, model.CommonCentroid)
                                |||> AVal.map3 (fun ds bb cc ->
                                    let name = ds |> Option.defaultValue "(none)"
                                    if bb.IsInvalid then sprintf "%s — (bounds pending)" name
                                    else
                                        sprintf "%s   bounds %.1f–%.1f × %.1f–%.1f × %.1f–%.1f   centroid (%.1f,%.1f,%.1f)"
                                            name bb.Min.X bb.Max.X bb.Min.Y bb.Max.Y bb.Min.Z bb.Max.Z
                                            cc.X cc.Y cc.Z)
                            }
                        }
                        div {
                            Class "tb-gear-mesh-info"
                            model.MeshNames |> AList.map (fun name ->
                                let centroid = model.DatasetCentroids |> AVal.map (fun m -> Map.tryFind name m |> Option.defaultValue V3d.Zero)
                                let numName =
                                    model.MeshOrder |> AMap.tryFind name |> AVal.map (fun o ->
                                        sprintf "%d  %s" ((Option.defaultValue 0 o) + 1) (Primitives.meshFolder name))
                                div {
                                    Class "tb-gear-mesh-row"
                                    span { Class "tb-gear-mesh-name"; numName }
                                    span {
                                        Class "tb-gear-mesh-coord"
                                        centroid |> AVal.map (fun c ->
                                            sprintf "centroid (%.1f, %.1f, %.1f)" c.X c.Y c.Z)
                                    }
                                })
                        }
                        // ── Camera readout (sensor-centre reconstruction):
                        // live eye + orbit centre in absolute world (the
                        // *centroid.txt frame); a REGISTERED mesh adds the eye
                        // un-posed into its own file frame, where the two
                        // differ. Values gate on the popover flag, so a closed
                        // menu costs nothing per camera move.
                        let fmtP (p : V3d) = sprintf "%.4f %.4f %.4f" p.X p.Y p.Z
                        let scaleA = (model.ActiveDataset, model.DatasetScales) ||> AVal.map2 DatasetScale.active
                        let eyeWorldA =
                            (model.Camera.view, model.CommonCentroid, scaleA) |||> AVal.map3 (fun v common scale ->
                                ScanPin.worldCentre common scale v.Location)
                        let centreWorldA =
                            (model.Camera.center, model.CommonCentroid, scaleA) |||> AVal.map3 (fun c common scale ->
                                ScanPin.worldCentre common scale c)
                        let live (a : aval<V3d>) =
                            model.GearPopoverOpen |> AVal.bind (fun o ->
                                if o then a |> AVal.map fmtP else AVal.constant "")
                        let copyBtn (get : unit -> string) =
                            button {
                                Class "tb-gear-btn tb-cam-copy"
                                Attribute("title", "Copy these coordinates")
                                Dom.OnClick(fun _ -> (try JSRuntime.Instance.Invoke<bool>("spCopy", get ()) |> ignore with _ -> ()))
                                "⧉"
                            }
                        div {
                            Class "tb-gear-row"
                            span {
                                Class "lp-sublabel"
                                Attribute("title", "Live camera position in absolute world coordinates — the frame the *centroid.txt values live in. Fully zoomed in, the eye sits ON the orbit centre — park it where the scanner stood and copy.")
                                "Camera readout (world)"
                            }
                        }
                        div {
                            Class "tb-gear-row tb-cam-row"
                            span { Class "tb-cam-lab"; "Eye" }
                            span { Class "tb-gear-val tb-cam-val"; live eyeWorldA }
                            copyBtn (fun () -> fmtP (AVal.force eyeWorldA))
                        }
                        div {
                            Class "tb-gear-row tb-cam-row"
                            span { Class "tb-cam-lab"; "Orbit centre" }
                            span { Class "tb-gear-val tb-cam-val"; live centreWorldA }
                            copyBtn (fun () -> fmtP (AVal.force centreWorldA))
                        }
                        div {
                            model.MeshNames |> AList.map (fun name ->
                                // Stable per-row aval; reading the stable outer
                                // eyeWorldA via GetValue t is the sanctioned form.
                                let inFrameA =
                                    AVal.custom (fun t ->
                                        (MeshView.displayedWorldAt model t name).Backward.TransformPos (eyeWorldA.GetValue t))
                                let registered = model.ComposedPoses |> AVal.map (Map.containsKey name)
                                let lab =
                                    model.MeshOrder |> AMap.tryFind name |> AVal.map (fun o ->
                                        sprintf "Eye in %d %s" ((Option.defaultValue 0 o) + 1) (Primitives.meshFolder name))
                                div {
                                    Class "tb-gear-row tb-cam-row"
                                    showWhen registered
                                    span { Class "tb-cam-lab"; lab }
                                    span { Class "tb-gear-val tb-cam-val"; live inFrameA }
                                    copyBtn (fun () -> fmtP (AVal.force inFrameA))
                                })
                        }
                    }
                }
                // The reaching-behaviour session log — the workshop's primary
                // data, tucked into a top-right button beside the debug menu.
                // The popover shows a tail; export downloads the whole log.
                div {
                    Class "tb-gear-wrap"
                    button {
                        Class "tb-btn-tiny"
                        classWhen "tb-btn-active" model.ReachLogOpen
                        Attribute("title", "Session log — every navigation action with the surface it came from")
                        Dom.OnClick(fun _ -> env.Emit [ToggleReachLog])
                        "≣"
                    }
                    div {
                        Class "tb-gear-popover tb-log-popover"
                        showWhen model.ReachLogOpen
                        div {
                            Class "tb-gear-row log-head"
                            span {
                                Class "lp-sublabel"
                                // Bind-gated: ReachLog is never trimmed, so the
                                // O(length) count must not run while closed.
                                model.ReachLogOpen |> AVal.bind (fun o ->
                                    if o then model.ReachLog |> AVal.map (fun l -> sprintf "Session log (%d)" (List.length l))
                                    else AVal.constant "Session log")
                            }
                            button {
                                Class "tb-gear-btn log-export"
                                Attribute("title", "Download the full session log as JSON")
                                Dom.OnClick(fun _ ->
                                    let esc (s : string) = s.Replace("\\", "\\\\").Replace("\"", "\\\"")
                                    let json =
                                        AVal.force model.ReachLog
                                        |> List.rev
                                        |> List.map (fun ev ->
                                            sprintf "  {\"t\":\"%s\",\"source\":\"%s\",\"action\":\"%s\",\"subject\":\"%s\"}"
                                                (ev.At.ToString("o")) (esc ev.Source) (esc ev.Action) (esc ev.Subject))
                                        |> String.concat ",\n"
                                    try JSRuntime.Instance.Invoke<bool>("spDownloadText", "reach-log.json", "[\n" + json + "\n]") |> ignore
                                    with _ -> ())
                                "⤓ export"
                            }
                        }
                        let rows =
                            // Bind-gated: a CLOSED popover must cost zero per
                            // logged action (showWhen only hides via CSS — the
                            // 40-row rebuild would still run on every append).
                            model.ReachLogOpen
                            |> AVal.bind (fun o -> if o then model.ReachLog else AVal.constant [])
                            |> AVal.map (fun log ->
                                log |> List.truncate 40 |> List.map (fun ev ->
                                    div {
                                        Class "log-row"
                                        span { Class "log-time"; ev.At.ToLocalTime().ToString("HH:mm:ss") }
                                        span { Class "log-src"; ev.Source }
                                        span {
                                            Class "log-act"
                                            Attribute("title", ev.Action + (if ev.Subject = "" then "" else " — " + ev.Subject))
                                            ev.Action + (if ev.Subject = "" then "" else " · " + ev.Subject)
                                        }
                                    })
                                |> IndexList.ofList)
                            |> AList.ofAVal
                        div { Class "log-rows"; rows }
                    }
                }
                // Camera path: keyframes of the main camera + the hidden-mesh
                // set, played back for video capture.
                div {
                    Class "tb-gear-wrap"
                    // Named paths (localStorage) + file export/import: the
                    // view owns the storage IO, like the checkpoints.
                    let pathRefresh () =
                        let names =
                            try
                                (JSRuntime.Instance.Invoke<string>("spPathList") : string).Split('\n')
                                |> Array.filter (fun s -> s <> "")
                                |> Array.toList
                            with _ -> []
                        env.Emit [SetPathSlots names]
                    let pathJson () =
                        match AVal.force model.ActiveDataset with
                        | Some ds -> Some (ds, CheckpointStore.serializePath ds (AVal.force model.CamPath))
                        | None ->
                            env.Emit [ShowToast "No dataset loaded — no path to save"]
                            None
                    let pathSave (name : string) =
                        pathJson () |> Option.iter (fun (_, json) ->
                            let ok = try JSRuntime.Instance.Invoke<bool>("spPathSave", name, json) with _ -> false
                            env.Emit [ShowToast (if ok then sprintf "Path '%s' saved" name else "Path could not be stored")]
                            pathRefresh ())
                    let pathApply (name : string) (json : string) =
                        match CheckpointStore.tryDeserializePath json with
                        | Some (ds, path) -> env.Emit [LoadCamPath(name, ds, path)]
                        | None -> env.Emit [ShowToast (sprintf "Path '%s' could not be read" name)]
                    let pathDelete (name : string) =
                        (try JSRuntime.Instance.Invoke<bool>("spPathDel", name) |> ignore with _ -> ())
                        env.Emit [ShowToast (sprintf "Path '%s' deleted" name)]
                        pathRefresh ()
                    button {
                        Class "tb-btn-tiny"
                        classWhen "tb-btn-active" model.CamPathOpen
                        Attribute("title", "Camera path: keyframes for video recording (F9 = play / stop, F8 = hide the GUI)")
                        Dom.OnClick(fun _ -> pathRefresh (); env.Emit [ToggleCamPathPanel])
                        "▷"
                    }
                    div {
                        Class "tb-gear-popover tb-path-popover"
                        showWhen model.CamPathOpen
                        div {
                            Class "tb-gear-row"
                            span {
                                Class "lp-sublabel"
                                model.CamPath |> AVal.map (fun keys ->
                                    sprintf "Camera path · %.1f s" (CamPath.total keys))
                            }
                            div {
                                Class "tb-gear-btn-row"
                                button {
                                    Class "tb-gear-btn"
                                    Attribute("title", "Append a keyframe: the current camera and what is currently hidden (meshes, pins, points)")
                                    Dom.OnClick(fun _ -> env.Emit [AddCamKey])
                                    "＋ Keyframe"
                                }
                                button {
                                    Class "tb-gear-btn"
                                    classWhen "active" model.CamPlaying
                                    Attribute("title", "Play the path from its first keyframe; again (or Esc) stops. Camera input is ignored while it plays. Key: F9")
                                    Dom.OnClick(fun _ -> env.Emit [ToggleCamPlay])
                                    model.CamPlaying |> AVal.map (fun p -> if p then "■ Stop" else "▶ Play")
                                }
                                button {
                                    Class "tb-gear-btn"
                                    Attribute("title", "Pause at the current position / resume from it. Key: Space while the GUI is hidden or the control window is open")
                                    Dom.OnClick(fun _ -> env.Emit [ToggleCamPause])
                                    "⏯"
                                }
                                button {
                                    Class "tb-gear-btn"
                                    Attribute("title", "Hide every panel and overlay — only the 3D view remains. F8 or Esc brings them back.")
                                    Dom.OnClick(fun _ -> env.Emit [ToggleGuiHidden])
                                    "Hide GUI"
                                }
                            }
                        }
                        let pathRows =
                            model.CamPath
                            |> AVal.map (fun keys ->
                                keys |> List.mapi (fun i (k : CamKey) ->
                                    let turnsLabel = if k.Turns > 0 then "↺ +1" elif k.Turns < 0 then "↻ −1" else "↻ 0"
                                    let hiddenLabel =
                                        [ (if Set.isEmpty k.Hidden then "" else sprintf "%d hidden" (Set.count k.Hidden))
                                          (if k.PinsHidden then "no pins"
                                           elif Set.isEmpty k.HiddenPins then ""
                                           else sprintf "%d pin parts off" (Set.count k.HiddenPins))
                                          (if k.PointsHidden then "no points" else "") ]
                                        |> List.filter (fun s -> s <> "")
                                        |> String.concat " · "
                                    let segment : DomNode =
                                        if i = 0 then span { Class "tb-path-start"; "start" }
                                        else
                                            div {
                                                Class "tb-path-seg"
                                                input {
                                                    Class "tb-path-sec"
                                                    Attribute("type", "number")
                                                    Attribute("min", "0.1")
                                                    Attribute("step", "0.5")
                                                    Attribute("value", sprintf "%.6g" k.Seconds)
                                                    Attribute("title", "Seconds the camera takes to arrive at this keyframe")
                                                    Dom.OnChange(fun e ->
                                                        parseFloat e.Value |> Option.iter (fun s -> env.Emit [SetCamKeySeconds(i, s)]))
                                                }
                                                span { Class "tb-path-unit"; "s" }
                                                input {
                                                    Class "tb-path-sec"
                                                    Attribute("type", "number")
                                                    Attribute("min", "0")
                                                    Attribute("step", "0.5")
                                                    Attribute("value", sprintf "%.6g" k.Fade)
                                                    Attribute("title", "Dissolve: meshes shown or hidden differently at this keyframe blend over these last seconds before arrival (0 = switch on arrival)")
                                                    Dom.OnChange(fun e ->
                                                        parseFloat e.Value |> Option.iter (fun s -> env.Emit [SetCamKeyFade(i, s)]))
                                                }
                                                span { Class "tb-path-unit"; "fade" }
                                                button {
                                                    Class (if k.Turns <> 0 then "tb-gear-btn active" else "tb-gear-btn")
                                                    Attribute("title", "Extra full orbits around the centre on the way here: 0 = shortest way, +1 = one counter-clockwise turn seen from above, −1 = one clockwise")
                                                    Dom.OnClick(fun _ -> env.Emit [CycleCamKeyTurns i])
                                                    turnsLabel
                                                }
                                                button {
                                                    Class (if k.Hold then "tb-gear-btn active" else "tb-gear-btn")
                                                    Attribute("title", "Rest: the camera eases to a stop at this keyframe. Off = it passes through without stopping.")
                                                    Dom.OnClick(fun _ -> env.Emit [ToggleCamKeyHold i])
                                                    "rest"
                                                }
                                            }
                                    div {
                                        Class "tb-gear-row tb-path-row"
                                        span { Class "pmx-num"; string (i + 1) }
                                        button {
                                            Class "tb-gear-btn"
                                            Attribute("title", "Fly the camera to this keyframe and restore what it hides")
                                            Dom.OnClick(fun _ -> env.Emit [GoToCamKey i])
                                            "⌖"
                                        }
                                        segment
                                        span {
                                            Class "tb-path-hidden"
                                            hiddenLabel
                                        }
                                        div {
                                            Class "tb-gear-btn-row"
                                            button {
                                                Class "tb-gear-btn"
                                                Attribute("title", "Overwrite this keyframe with the current camera and what is currently hidden")
                                                Dom.OnClick(fun _ -> env.Emit [RecaptureCamKey i])
                                                "⟲ set"
                                            }
                                            button {
                                                Class "tb-gear-btn"
                                                Attribute("title", "Delete this keyframe")
                                                Dom.OnClick(fun _ -> env.Emit [DeleteCamKey i])
                                                "✕"
                                            }
                                        }
                                    })
                                |> IndexList.ofList)
                            |> AList.ofAVal
                        div { Class "tb-path-rows"; pathRows }
                        div {
                            Class "tb-path-hint"
                            "Navigate, then ＋ Keyframe — it stores the camera and what is hidden below. A single keyframe is a saved shot (⌖ flies to it)."
                        }
                        // What the next ＋ Keyframe / ⟲ set records as hidden.
                        let hideChip (title : string) (label : aval<string>) (hid : aval<bool>) (msg : Message) =
                            let text = (hid, label) ||> AVal.map2 (fun h l -> if h then "○ " + l else "● " + l)
                            button {
                                Class "tb-gear-btn tb-vis-btn"
                                classWhen "tb-vis-off" hid
                                Attribute("title", title)
                                Dom.OnClick(fun _ -> env.Emit [msg])
                                text
                            }
                        let meshChips =
                            model.MeshNames |> AList.map (fun name ->
                                let num =
                                    model.MeshOrder |> AMap.tryFind name |> AVal.map (fun o ->
                                        string ((Option.defaultValue 0 o) + 1))
                                let hid = model.HiddenMeshes |> AVal.map (Set.contains name)
                                let folder = meshFolder name
                                div {
                                    Class "tb-gear-row tb-vis-row"
                                    span { Class "pmx-num"; num }
                                    span { Class "tb-ck-name"; Attribute("title", name); folder }
                                    hideChip "Show / hide this mesh in the 3D view"
                                        (hid |> AVal.map (fun h -> if h then "hidden" else "shown")) hid (ToggleMeshHidden name)
                                })
                        let pinChips =
                            model.ScanPins.Pins
                            |> AMap.map (fun _ p -> p.ShortName, p.CreatedAt, p.Pair)
                            |> AMap.toASet
                            |> ASet.sortBy (fun (_, (sn, at, _)) -> at, sn)
                            |> AList.map (fun (id, (sn, _, (a, b))) ->
                                // A hidden pin takes its points with it.
                                let part (i : int) =
                                    model.HiddenPins |> AVal.map (fun h -> Set.contains (id, 0) h || Set.contains (id, i) h)
                                let pointLabel (mesh : string) =
                                    model.MeshOrder |> AMap.tryFind mesh |> AVal.map (fun o ->
                                        sprintf "pt %d" ((Option.defaultValue 0 o) + 1))
                                div {
                                    Class "tb-gear-row tb-vis-row"
                                    span { Class "tb-ck-name"; sn }
                                    hideChip "Show / hide this pin: its area ring, contact rings, flag, label — and with them both points"
                                        (AVal.constant "pin") (part 0) (TogglePinHidden(id, 0))
                                    hideChip "Show / hide this pin's correspondence point on the first mesh (only while the pin itself is shown)"
                                        (pointLabel a) (part 1) (TogglePinHidden(id, 1))
                                    hideChip "Show / hide this pin's correspondence point on the second mesh (only while the pin itself is shown)"
                                        (pointLabel b) (part 2) (TogglePinHidden(id, 2))
                                })
                        div {
                            Class "tb-group"
                            div { Class "tb-gear-row"; span { Class "lp-sublabel"; "Visible meshes" } }
                            div { Class "tb-vis-rows"; meshChips }
                            div {
                                Class "tb-gear-row"
                                span { Class "lp-sublabel"; "Visible pins" }
                                div {
                                    Class "tb-gear-btn-row"
                                    hideChip "Show / hide every pin's area ring, contact rings, flag and label"
                                        (AVal.constant "All pins") model.PinsHidden TogglePinsHidden
                                    hideChip "Show / hide every correspondence point (crosshairs and their surface reveals)"
                                        (AVal.constant "All points") model.PointsHidden TogglePointsHidden
                                }
                            }
                            div { Class "tb-vis-rows"; pinChips }
                        }
                        div {
                            Class "tb-group tb-gear-row"
                            span { Class "lp-sublabel"; "Load / save keyframes" }
                        }
                        div {
                            Class "tb-gear-row"
                            input {
                                Class "tb-ck-input"
                                Attribute("placeholder", "path name")
                                Dom.OnInput(fun e -> env.Emit [SetPathName e.Value])
                            }
                            button {
                                Class "tb-gear-btn"
                                Attribute("title", "Save the current keyframes under this name in this browser — an existing name is overwritten")
                                Dom.OnClick(fun _ ->
                                    let n = (AVal.force model.PathName).Trim()
                                    if n = "" then env.Emit [ShowToast "Name the path first"]
                                    else pathSave n)
                                "Save"
                            }
                            button {
                                Class "tb-gear-btn"
                                Attribute("title", "Download the current keyframes as a JSON file")
                                Dom.OnClick(fun _ ->
                                    pathJson () |> Option.iter (fun (ds, json) ->
                                        try JSRuntime.Instance.Invoke<bool>("spDownloadText", sprintf "campath-%s.json" ds, json) |> ignore
                                        with _ -> ()))
                                "⤓ File"
                            }
                            // The file dialog must open inside a real click of
                            // its own window: here for a click in this window,
                            // in the control window for a mirrored one (which
                            // hands the text over through __spDeliver).
                            button {
                                Class "tb-gear-btn"
                                Attribute("data-pick", "json")
                                Attribute("title", "Load keyframes from a JSON file (an exported path or a checkpoint) — replaces the current path")
                                OnBoot [
                                    "(function(){ var b=__THIS__;"
                                    "b.__spDeliver=function(text){ var br=b.parentElement.querySelector('.path-import-bridge');"
                                    "  if(br){ br.value=text; br.dispatchEvent(new Event('input',{bubbles:true})); } };"
                                    "b.addEventListener('click',function(e){ if(!e.isTrusted) return;"
                                    "  var i=document.createElement('input'); i.type='file'; i.accept='.json,application/json';"
                                    "  i.onchange=function(){ var f=i.files&&i.files[0]; if(f) f.text().then(b.__spDeliver); };"
                                    "  i.click(); });"
                                    "})();"
                                ]
                                "⤒ File"
                            }
                            input {
                                Class "path-import-bridge"
                                Dom.OnInput(fun e -> pathApply "file" e.Value)
                            }
                        }
                        div {
                            Class "tb-ck-rows"
                            let slotRows =
                                model.PathSlots
                                |> AVal.map IndexList.ofList |> AList.ofAVal
                                |> AList.map (fun name ->
                                    div {
                                        Class "tb-gear-row tb-ck-row"
                                        span { Class "tb-ck-name"; Attribute("title", name); name }
                                        button {
                                            Class "tb-gear-btn"
                                            Attribute("title", "Load this path — replaces the current keyframes")
                                            Dom.OnClick(fun _ ->
                                                pathApply name (try JSRuntime.Instance.Invoke<string>("spPathLoad", name) with _ -> ""))
                                            "Load"
                                        }
                                        button {
                                            Class "tb-gear-btn"
                                            Attribute("title", "Overwrite this saved path with the CURRENT keyframes")
                                            Dom.OnClick(fun _ -> pathSave name)
                                            "⟳"
                                        }
                                        button {
                                            Class "tb-gear-btn"
                                            Attribute("title", "Delete this saved path")
                                            Dom.OnClick(fun _ -> pathDelete name)
                                            "✕"
                                        }
                                    })
                            slotRows
                        }
                        div {
                            Class "tb-path-hint"
                            "Saved in this browser by name, or as a JSON file. The current keyframes are also part of every checkpoint."
                        }
                    }
                }
                button {
                    Class "tb-btn-tiny"
                    classWhen "tb-btn-active" model.ScreenshotMode
                    Attribute("title", "Screenshot mode: a documentation layout — the registration tree and the tile strip hide, the histogram sits beside the rail, the inspection and level controls move into this bar")
                    Dom.OnClick(fun _ -> env.Emit [ToggleScreenshotMode])
                    "▣"
                }
                div {
                    Class "tb-gear-wrap"
                    button {
                        Class "tb-btn-tiny"
                        classWhen "tb-btn-active" model.HelpOpen
                        Attribute("title", "Keys and actions")
                        Dom.OnClick(fun _ -> env.Emit [ToggleHelp])
                        "?"
                    }
                    let helpSection (title : string) (rows : (string * string) list) =
                        let items =
                            rows
                            |> List.map (fun (k, what) ->
                                div {
                                    Class "tb-help-row"
                                    span { Class "tb-help-key"; k }
                                    span { Class "tb-help-what"; what }
                                })
                            |> AList.ofList
                        div {
                            Class "tb-group"
                            div { Class "tb-gear-row"; span { Class "lp-sublabel"; title } }
                            items
                        }
                    div {
                        Class "tb-gear-popover tb-help-popover"
                        showWhen model.HelpOpen
                        helpSection "Keys" [
                            "F2", "Selected pair: both meshes → only the first → only the second"
                            "F3", "Selected pair: flip between only the first and only the second mesh"
                            "F4", "Selected pair: place a pin (click the centre, then one point per mesh)"
                            "F5", "Registration flip: as-loaded poses ⇄ registered poses (press again to return)"
                            "F7", "Video layout: only the pair matrix and the histogram stay in this window"
                            "F8", "Hide / show the whole GUI"
                            "F9", "Camera path: play from the first keyframe / stop"
                            "Space", "With the GUI hidden or the control window open: pause / resume the camera path. Otherwise (held): hide all annotations"
                            "V (hold)", "Selected pair with one mesh isolated: flip to the other mesh"
                            "B (hold)", "Show the as-loaded poses instead of the registered ones while held (F5 = the same as a switch)"
                            "Esc", "Stop playback → show the GUI → cancel a dialog or an armed pick → one level up"
                        ]
                        helpSection "Mouse in the 3D view" [
                            "Left drag", "Orbit (while a pick is armed: click = pick)"
                            "Right drag", "Orbit, always"
                            "Middle drag", "Pan in the view plane"
                            "Shift + drag", "Pan at constant height"
                            "Wheel", "Zoom"
                            "Double-click", "Set the orbit centre / fly to a pin"
                        ]
                        helpSection "Top bar" [
                            "▤ Near / Far cut", "Slice the scene in front of / behind a plane"
                            "◍ Isolate pins", "Show only the surface patches inside pins"
                            "Both / Only …", "Selected pair: which of its two meshes renders solid (F2 cycles, F3 flips)"
                            "◐ Overlap only", "Selected pair: textured only where both meshes overlap, fading out at the border"
                            "＋ Pin", "Selected pair: place a pin (F4)"
                            "⌂ All", "Leave the pair, back to the whole dataset"
                            "▦", "Meshes: reference, show / hide, per-mesh heatmaps, all pins / all points"
                            "⚙", "Dataset, checkpoints, rendering and line-weight settings"
                            "≣", "Session log"
                            "▷", "Camera path: keyframes, play / pause, visible meshes and pins, load / save"
                            "▣", "Screenshot layout"
                            "⧉", "Open this bar in its own control window"
                        ]
                        helpSection "Pair matrix" [
                            "Click a cell", "Select that pair (overlap) and enter it"
                            "Hover a cell", "Preview that pair's overlap in 3D"
                        ]
                    }
                }
                button {
                    Class "tb-btn-tiny"
                    Attribute("title", "Control window: this whole bar in its own window. While it is open the main window keeps only the pair matrix and the histogram (F7 toggles that layout by hand).")
                    // window.open must run inside the native click (popup blockers).
                    OnBoot [
                        "__THIS__.addEventListener('click',function(e){ if(!e.isTrusted) return;"
                        "  window.open(new URL('controls.html',document.baseURI).href,'spControls','width=760,height=860'); });"
                    ]
                    "⧉"
                }
            }
        }
