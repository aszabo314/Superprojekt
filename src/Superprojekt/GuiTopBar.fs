namespace Superprojekt

open Aardvark.Base
open Aardworx.WebAssembly
open FSharp.Data.Adaptive
open Aardvark.Dom

module GuiTopBar =

    open Primitives

    let topBar (env : Env<Message>) (model : AdaptiveModel) (hoverCoord : aval<V3d option>) =
        div {
            Class "top-bar"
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

            div {
                Class "tb-right"
                div {
                    Class "tb-coord"
                    Attribute("title", "Cursor world coordinate (drops to the mean-elevation XY plane when off-mesh)")
                    let fmt (p : V3d) = sprintf "%.1f  %.1f  %.1f" p.X p.Y p.Z
                    span {
                        Class "tb-coord-w"
                        hoverCoord |> AVal.map (function Some p -> "world " + fmt p | None -> "world  –")
                    }
                }
                div {
                    Class "tb-gear-wrap"
                    button {
                        Class "tb-btn-tiny"
                        classWhen "tb-btn-active" model.MeshMenuOpen
                        Attribute("title", "Meshes: visibility + per-mesh false colour")
                        Dom.OnClick(fun _ -> env.Emit [ToggleMeshMenu])
                        "▦"
                    }
                    div {
                        Class "tb-gear-popover tb-mesh-popover"
                        showWhen model.MeshMenuOpen
                        div {
                            Class "tb-gear-row"
                            span { Class "tb-sublabel"; "Meshes" }
                        }
                        model.MeshNames |> AList.map (fun name ->
                            let idxVal = model.MeshOrder |> AMap.tryFind name |> AVal.map (Option.defaultValue 0)
                            let hm = model.MeshHeatmap |> AVal.map (fun m -> Map.tryFind name m |> Option.defaultValue HeatOff)
                            let hid = model.HiddenMeshes |> AVal.map (Set.contains name)
                            div {
                                Class "tb-gear-row"
                                span { Class "mesh-sw"; idxVal |> AVal.map (fun i -> Some (Style [Css.Background (c4bToRgbCss (meshColor i))])) }
                                span { Class "mesh-num"; idxVal |> AVal.map (fun i -> string (i + 1)) }
                                span { Class "mesh-name"; Primitives.meshFolder name }
                                button {
                                    Class "tb-gear-btn tb-vis-btn"
                                    classWhen "tb-vis-off" hid
                                    Attribute("title", "Show / hide this mesh in the 3D view")
                                    Dom.OnClick(fun _ -> env.Emit [ToggleMeshHidden name])
                                    hid |> AVal.map (fun h -> if h then "○" else "●")
                                }
                                div {
                                    Class "tb-mesh-modes"
                                    Attribute("title", "False colour for this mesh: Textured · Range from the sensor · Triangle shape quality · Incidence angle")
                                    compactButtonBar [
                                        "Tex",  (hm |> AVal.map ((=) HeatOff)),       (fun () -> env.Emit [SetMeshHeatmap(name, HeatOff)])
                                        "Rng",  (hm |> AVal.map ((=) HeatRange)),     (fun () -> env.Emit [SetMeshHeatmap(name, HeatRange)])
                                        "Shp",  (hm |> AVal.map ((=) HeatShape)),     (fun () -> env.Emit [SetMeshHeatmap(name, HeatShape)])
                                        "Inc",  (hm |> AVal.map ((=) HeatIncidence)), (fun () -> env.Emit [SetMeshHeatmap(name, HeatIncidence)])
                                    ]
                                }
                            })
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
                    button {
                        Class "tb-btn-tiny"
                        classWhen "tb-btn-active" model.GearPopoverOpen
                        Attribute("title", "Settings")
                        Dom.OnClick(fun _ -> env.Emit [ToggleGearPopover])
                        "⚙"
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
                            span { Class "tb-sublabel"; "Dataset" }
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
                        div {
                            Class "tb-gear-row"
                            span { Class "tb-sublabel"; "Rendering" }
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
                        gearSlider "Isolation darkening" 0.0 1.0 0.05 (sprintf "%.2f") model.IsoDimStrength SetIsoDimStrength
                        div {
                            Class "tb-gear-row"
                            span { Class "tb-sublabel"; "Dataset" }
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
                        // Live camera readout in metric world. The values gate
                        // on the popover flag (showWhen only hides via CSS), so
                        // a closed menu costs nothing per camera move.
                        let fmtP (p : V3d) = sprintf "%.4f %.4f %.4f" p.X p.Y p.Z
                        let scaleA = (model.ActiveDataset, model.DatasetScales) ||> AVal.map2 DatasetScale.active
                        let eyeWorldA =
                            (model.Camera.view, model.CommonCentroid, scaleA) |||> AVal.map3 (fun v common scale ->
                                RenderSpace.toWorld common scale v.Location)
                        let centreWorldA =
                            (model.Camera.center, model.CommonCentroid, scaleA) |||> AVal.map3 (fun c common scale ->
                                RenderSpace.toWorld common scale c)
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
                            span { Class "tb-sublabel"; "Camera (world)" }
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
                    }
                }
            }
        }
