namespace Superprojekt

open Aardvark.Base
open Lightsim

// Render payloads and view models from scene and columns. Every step runs
// only if its inputs changed, and a payload keeps its instance otherwise.
module Derive =

    let private clock = System.Diagnostics.Stopwatch.StartNew()
    let nowMs () = clock.Elapsed.TotalMilliseconds

    let same (a : obj) (b : obj) = obj.ReferenceEquals(a, b)

    let v3d (v : V3) = V3d(v.X, v.Y, v.Z)

    let private packRgb (r : int) (g : int) (b : int) = float32 (r + (g <<< 8) + (b <<< 16))

    let surface (l : Layout) : SurfaceGeo =
        let positions, coords, grids, indices = Layout.faceQuads l
        { Positions = positions; Coords = coords; Grids = grids; Indices = indices; Count = indices.Length }

    // Outward by 2 mm so that the lines win the depth test against their own box.
    let private edgeOffset = 0.002

    let edges (l : Layout) : (V3d * V3d * V4d * float)[] =
        let out = ResizeArray<V3d * V3d * V4d * float>()
        let col = V4d(LineGlyphs.ink, 0.4)
        for k in 0 .. l.BoxMin.Length / 3 - 1 do
            let mn = V3d(l.BoxMin.[3 * k], l.BoxMin.[3 * k + 1], l.BoxMin.[3 * k + 2])
            let mx = V3d(l.BoxMax.[3 * k], l.BoxMax.[3 * k + 1], l.BoxMax.[3 * k + 2])
            // The bottom edges stay above the floor plane.
            let c = (mn + mx) * 0.5 + V3d(0.0, 0.0, edgeOffset)
            let h = (mx - mn) * 0.5
            LineGlyphs.addBoxOutline out c (h.X + edgeOffset) (h.Y + edgeOffset) h.Z col 1.0
        out.ToArray()

    // Below the light position, clear of the ceiling texels.
    let private markerDrop = 0.02

    // Centre and half extents of the marker of a light.
    let private markerRect (s : SceneState) (x : Light) : V3d * float * float =
        let p = Layout.lightPos s x
        let struct (hx, hy) = Layout.markerHalf x
        V3d(p.X, p.Y, p.Z - markerDrop), hx, hy

    let markers (s : SceneState) : MarkerGeo * (V3d * V3d * V4d * float)[] =
        let n = s.Lights.Length
        let pos = Array.zeroCreate<float32> (12 * max 1 n)
        let col = Array.zeroCreate<float32> (4 * max 1 n)
        let idx = Array.zeroCreate<int> (6 * max 1 n)
        let lines = ResizeArray<V3d * V3d * V4d * float>()
        let ink = V4d(LineGlyphs.ink, 1.0)
        for j in 0 .. n - 1 do
            let x = s.Lights.[j]
            let p = Layout.lightPos s x
            let struct (hx, hy) = Layout.markerHalf x
            let z = p.Z - markerDrop
            let corner (c : int) =
                V3d((if c = 1 || c = 2 then p.X + hx else p.X - hx), (if c >= 2 then p.Y + hy else p.Y - hy), z)
            let struct (r, g, b) = Catalog.hexRgb (Catalog.lightType x.Type).Color
            let k = 255.0 * (0.35 + 0.65 * x.D)
            let packed = packRgb (int (r * k + 0.5)) (int (g * k + 0.5)) (int (b * k + 0.5))
            for c in 0 .. 3 do
                let q = corner c
                let o = 12 * j + 3 * c
                pos.[o] <- float32 q.X; pos.[o + 1] <- float32 q.Y; pos.[o + 2] <- float32 q.Z
                col.[4 * j + c] <- packed
            let v = 4 * j
            let o = 6 * j
            idx.[o] <- v; idx.[o + 1] <- v + 1; idx.[o + 2] <- v + 2
            idx.[o + 3] <- v; idx.[o + 4] <- v + 2; idx.[o + 5] <- v + 3
            if x.Type = "PENDANT" then lines.Add(V3d(p.X, p.Y, p.Z), V3d(p.X, p.Y, s.Room.Size.Z), ink, 1.5)
            if x.Locked then
                for c in 0 .. 3 do lines.Add(corner c, corner ((c + 1) % 4), ink, 2.0)
        { Positions = pos; Colors = col; Indices = idx; Count = 6 * n }, lines.ToArray()

    let private rect (out : ResizeArray<V3d * V3d * V4d * float>) (c : V3d) (hx : float) (hy : float) (col : V4d) (w : float) =
        let p (sx : float) (sy : float) = V3d(c.X + sx * hx, c.Y + sy * hy, c.Z)
        out.Add(p -1.0 -1.0, p 1.0 -1.0, col, w)
        out.Add(p 1.0 -1.0, p 1.0 1.0, col, w)
        out.Add(p 1.0 1.0, p -1.0 1.0, col, w)
        out.Add(p -1.0 1.0, p -1.0 -1.0, col, w)

    let private white = V4d(1.0, 1.0, 1.0, 1.0)
    let private invalidRed = let struct (r, g, b) = Catalog.hexRgb "#e74c3c" in V4d(r, g, b, 1.0)

    // Selection (duplex), links of the Explain tab (status colour over ink)
    // and ghost (single stroke): under-strokes, then the strokes drawn above them.
    let overlays (m : Model) : (V3d * V3d * V4d * float)[] * (V3d * V3d * V4d * float)[] =
        let s = m.Scene
        let under = ResizeArray<V3d * V3d * V4d * float>()
        let cores = ResizeArray<V3d * V3d * V4d * float>()
        match m.ExplainVM with
        | Some vm ->
            let ink = LineGlyphs.ink
            for link in vm.Links do
                let struct (r, g, b) = Catalog.hexRgb link.Color
                // The link of the row under the pointer stands out, the others step back.
                let alpha, extra =
                    match m.LinkHover with
                    | Some id when id = link.LightId -> 1.0, 2.0
                    | Some _ -> 0.25, 0.0
                    | None -> 0.9, 0.0
                let from = v3d link.From
                for target in link.To do
                    under.Add(from, v3d target, V4d(ink, alpha), link.Width + extra + 2.4)
                    cores.Add(from, v3d target, V4d(r, g, b, alpha), link.Width + extra)
        | None -> ()
        // LineGlyphs.duplex draws the ink stroke first.
        let layer (col : V4d) = if col.X < 0.5 then under else cores
        match m.Selection with
        | LightSel id ->
            match Edit.tryLight s id with
            | Some x ->
                let c, hx, hy = markerRect s x
                LineGlyphs.duplex (fun col w -> rect (layer col) c (hx + 0.06) (hy + 0.06) col w) 1.0 2.0
            | None -> ()
        | BoxSel id ->
            match Edit.tryBox s id with
            | Some b ->
                let h = V3d(b.Size.X, b.Size.Y, b.Size.Z) * 0.5
                let c = V3d(b.X0, b.Y0, 0.0) + h
                LineGlyphs.duplex (fun col w -> LineGlyphs.addBoxOutline (layer col) c h.X h.Y h.Z col w) 1.0 1.8
            | None -> ()
        | NoSelection -> ()
        match m.Ghost with
        | LightGhost mount ->
            let c, hx, hy = markerRect s { Id = ""; Type = m.ActiveLightType; Mount = mount; Yaw = 0; D = 1.0; Locked = false }
            rect cores c hx hy white 1.6
        | BoxGhost (x0, y0, size, valid) ->
            let h = V3d(size.X, size.Y, size.Z) * 0.5
            LineGlyphs.addBoxOutline cores (V3d(x0, y0, 0.0) + h) h.X h.Y h.Z (if valid then white else invalidRed) 1.6
        | RingGhost (face, centre, radius) ->
            match m.Sim with
            | Some sim when face >= 0 && face < sim.Layout.Faces.Length ->
                let f = sim.Layout.Faces.[face]
                LineGlyphs.addRing cores (v3d (centre + f.N * 0.01)) (v3d f.U) (v3d f.V) radius white 1.6 40
            | _ -> ()
        | LightOutline x ->
            let c, hx, hy = markerRect s x
            rect cores c (hx + 0.06) (hy + 0.06) white 1.6
        | NoGhost -> ()
        under.ToArray(), cores.ToArray()

    // Crosses of 0.15 m at the free side of the ceiling; blocked points are left out.
    let mounts (s : SceneState) : (V3d * V3d * V4d * float)[] =
        let out = ResizeArray<V3d * V3d * V4d * float>()
        let col = V4d(0.467, 0.467, 0.467, 1.0)
        let z = s.Room.Size.Z - 0.01
        for k in 0 .. Layout.mountCount s.Mount - 1 do
            if not (Layout.mountBlocked s k) then
                let struct (x, y) = Layout.mountPos s.Mount k
                out.Add(V3d(x - 0.075, y, z), V3d(x + 0.075, y, z), col, 1.0)
                out.Add(V3d(x, y - 0.075, z), V3d(x, y + 0.075, z), col, 1.0)
        out.ToArray()

    let private sameIds (a : Light[]) (b : Light[]) =
        same a b || (a.Length = b.Length && Array.forall2 (fun (x : Light) (y : Light) -> x.Id = y.Id) a b)

    let private sameGeometry (a : SceneState) (b : SceneState) =
        same a.Boxes b.Boxes && same a.Room b.Room && same a.Texel b.Texel && same a.Mount b.Mount

    let private sameFieldInputs (a : SceneState) (b : SceneState) =
        same a.Lights b.Lights && same a.Zones b.Zones && same a.RoomPaint b.RoomPaint && same a.Boxes b.Boxes

    // The same lights apart from dimming level and lock. Then E differs only
    // by the dimming deltas, whatever happened to zones and paint.
    let private sameLightColumns (a : SceneState) (b : SceneState) =
        same a.Lights b.Lights
        || (a.Lights.Length = b.Lights.Length
            && Array.forall2 (fun (x : Light) (y : Light) -> x.Id = y.Id && x.Type = y.Type && x.Mount = y.Mount && x.Yaw = y.Yaw)
                             a.Lights b.Lights)

    let private sameColorView (a : ViewSettings) (b : ViewSettings) =
        same a b || (a.Mode = b.Mode && a.Exposure = b.Exposure && a.ShowZones = b.ShowZones && same a.Legends b.Legends)

    let private hover (m : Model) (s : SceneState) (l : Layout) (f : Fields) : HoverVM option =
        match m.HoverTarget with
        | TexelHover i when i >= 0 && i < l.N -> Some (Panels.hoverTexel s l f i)
        | LightHover id -> Panels.hoverLight s id
        | _ -> None

    let private contributionLight (m : Model) =
        match m.Selection with
        | LightSel id when m.Scene.View.Mode = 7 -> Some id
        | _ -> None

    let jointBox (m : Model) =
        match m.Selection with
        | BoxSel id when m.Scene.View.Mode = 8 -> Some id
        | _ -> None

    // The preview scene once its columns are there, otherwise the scene.
    let private shown (m : Model) : SceneState * ClientSim option * bool =
        match m.Preview with
        | Some p when p.Sim.IsSome -> p.Scene, p.Sim, true
        | _ -> m.Scene, m.Sim, false

    // What was derived from the scene itself; None while its columns are behind it.
    let sceneData (m : Model) : Derived option =
        match m.Preview with
        | Some { Sim = Some _; Base = kept } -> kept
        | _ ->
            match m.Derived with
            | Some d when m.SimGeoKey = m.GeoKey && same d.Lights m.Scene.Lights -> m.Derived
            | _ -> None

    let private noTexels : int[] = [||]
    let private noTints : (int * float)[] = [||]
    let private noJoint : float32[] = [||]

    let private simStage (old : Model) (m : Model) : Model =
        let s0, sim0, _ = shown old
        let s, simOpt, inPreview = shown m
        if same s0 s && same sim0 simOpt && old.HoverTarget = m.HoverTarget && same old.ReferenceE m.ReferenceE
           && contributionLight old = contributionLight m && jointBox old = jointBox m
           && same old.Region m.Region && same old.ExplainOcc m.ExplainOcc && same old.JointMap m.JointMap
           && (old.RightTab = ExplainTab) = (m.RightTab = ExplainTab) then m
        else
            let geoKey =
                if inPreview then m.GeoKey
                elif sameGeometry old.Scene s && m.GeoKey <> "" then m.GeoKey
                else Sim.geometryKey s
            match simOpt with
            | Some sim when inPreview || m.SimGeoKey = geoKey ->
                let t0 = nowMs ()
                let l = sim.Layout
                let prev = if same sim0 simOpt then m.Derived else None
                let cols, stats =
                    match prev with
                    | Some d when sameIds d.Lights s.Lights -> d.Cols, d.Stats
                    | _ ->
                        let c = Sim.aligned sim s.Lights
                        c, Fields.colStats l c
                let fields, fieldsNew =
                    match prev with
                    | Some d when same d.Cols cols && sameFieldInputs d.FieldScene s -> d.Fields, false
                    | Some d when same d.Cols cols && sameLightColumns d.FieldScene s ->
                        Fields.redim d.FieldScene d.Fields s l cols stats, true
                    | _ -> Fields.compute s l cols stats, true

                // The first picture of a preview: its gain on the region, measured
                // against the fields of the scene, which are still the cached ones.
                let m =
                    match m.Preview, m.Derived, m.Sim with
                    | Some p, Some d, Some main when inPreview && p.Simulated.IsNone ->
                        let region =
                            match m.Region with
                            | Some _ -> d.RegionTexels
                            | None -> Region.resolve m.Scene main.Layout d.Fields Deficit
                        // Texels on a removed box have no counterpart: both means leave them out.
                        let before =
                            match p.RemovedBox with
                            | Some id ->
                                let own = id + ":"
                                region |> Array.filter (fun i -> not (main.Layout.Faces.[main.Layout.FaceOf.[i]].Key.StartsWith own))
                            | None -> region
                        let after = Region.remap main.Layout before l
                        let gain = Region.meanOf l after fields.E - Region.meanOf main.Layout before d.Fields.E
                        { m with Preview = Some { p with Simulated = Some gain; Base = Some d } }
                    | Some ({ Base = Some b } as p), _, _ when inPreview && not (same old.Region m.Region) ->
                        let texels = match m.Region with Some r -> Region.resolve m.Scene b.Layout b.Fields r | None -> noTexels
                        { m with Preview = Some { p with Base = Some { b with RegionTexels = texels } } }
                    | _ -> m

                let regionTexels =
                    match m.Region, prev with
                    | None, _ -> noTexels
                    | Some _, Some d when not fieldsNew && same old.Region m.Region -> d.RegionTexels
                    | Some r, _ -> Region.resolve s l fields r
                // The panel keeps the numbers of the scene while a preview is shown.
                let kept = match m.Preview with Some { Base = b } when inPreview -> b | _ -> None
                let vm =
                    if m.RightTab <> ExplainTab then None
                    elif (fieldsNew && kept.IsNone) || m.ExplainVM.IsNone || old.RightTab <> ExplainTab
                         || not (same old.Region m.Region) || not (same old.ExplainOcc m.ExplainOcc)
                         || old.Scene.View.ReferenceLevel <> s.View.ReferenceLevel then
                        let es, el, ecols, ef, region =
                            match kept with
                            | Some b -> m.Scene, b.Layout, b.Cols, b.Fields, b.RegionTexels
                            | None -> s, l, cols, fields, regionTexels
                        let texels = if m.Region.IsSome then region else Region.resolve es el ef Deficit
                        let vm = Panels.explain es el ecols (Region.stats es el ef texels) m.Region.IsSome m.ExplainOcc
                        match m.ExplainVM with
                        | Some current when current = vm -> m.ExplainVM
                        | _ -> Some vm
                    else m.ExplainVM
                let m = if same vm m.ExplainVM then m else { m with ExplainVM = vm }

                let tints =
                    match vm with
                    | Some v when v.FromProbe && not inPreview && v.Tints.Length > 0 -> v.Tints
                    | _ -> noTints
                let joint =
                    match m.JointMap, jointBox m with
                    | Some (id, map), Some sel when id = sel && map.Length = l.N && not inPreview -> map
                    | _ -> noJoint
                let shownLight = contributionLight m
                let colorsNew =
                    fieldsNew || not (same old.ReferenceE m.ReferenceE)
                    || (match prev with
                        | Some d ->
                            not (sameColorView d.ColorScene.View s.View) || d.ColorLight <> shownLight
                            || not (same d.RegionTexels regionTexels) || not (same d.ColorJoint joint)
                            || not (same d.ColorTints tints || d.ColorTints = tints)
                        | None -> true)
                let markersNew =
                    match prev with
                    | Some d -> not (same d.Lights s.Lights)
                    | None -> true
                let geometryNew =
                    match m.Derived with
                    | Some d -> not (same d.Layout l)
                    | None -> true
                let d =
                    { Cols = cols; Lights = s.Lights; Stats = stats; Fields = fields
                      FieldScene = (match prev with Some d when not fieldsNew -> d.FieldScene | _ -> s)
                      ColorScene = (match prev with Some d when not colorsNew -> d.ColorScene | _ -> s)
                      ColorLight = shownLight
                      ColorTints = tints; ColorJoint = joint
                      Layout = l
                      RegionTexels = regionTexels }
                let m = { m with GeoKey = geoKey; Derived = Some d }
                let m = if geometryNew then { m with SurfaceGeo = surface l; EdgeLines = edges l } else m
                let m =
                    if fieldsNew || old.Scene.View.Unit <> s.View.Unit || old.Scene.Name <> s.Name then
                        let vm = Panels.status s fields
                        if vm = m.StatusVM then m else { m with StatusVM = vm }
                    else m
                let m =
                    if colorsNew then
                        let light =
                            shownLight
                            |> Option.bind (fun id -> s.Lights |> Array.tryFindIndex (fun x -> x.Id = id))
                            |> Option.map (fun j -> cols.[j], s.Lights.[j].D)
                        let texels =
                            Display.texels
                                { Scene = s; Layout = l; Fields = fields
                                  Light = light
                                  JointMap = (if joint.Length > 0 then Some joint else None)
                                  Reference = (if s.View.Mode = 10 then m.ReferenceE |> Option.map (Display.referenceOnLayout l) else None)
                                  Region = regionTexels }
                        { m with SurfaceTexels = texels; SurfaceFaces = Display.faceColors s l tints; SurfaceStyle = Display.style s }
                    else m
                let m =
                    if markersNew then
                        let geo, lines = markers s
                        { m with MarkerGeo = geo; MarkerLines = (if lines = m.MarkerLines then m.MarkerLines else lines) }
                    else m
                let m =
                    if fieldsNew || old.HoverTarget <> m.HoverTarget then
                        let h = hover m s l fields
                        if h = m.Hover then m else { m with Hover = h }
                    else m
                if fieldsNew || colorsNew then { m with RecomputeMs = nowMs () - t0 } else m
            | _ ->
                // The geometry is ahead of the columns: the view keeps the previous result.
                let m = if geoKey = m.GeoKey then m else { m with GeoKey = geoKey }
                if m.Hover.IsSome then { m with Hover = None } else m

    let private previewStage (old : Model) (m : Model) : Model =
        if same old.Preview m.Preview then m
        else
            let vm =
                m.Preview |> Option.map (fun p ->
                    // No "-0 lx" for a loss below half a lux.
                    let gain (x : float option) =
                        match x with
                        | Some v -> sprintf "%+.0f lx" (if abs v < 0.5 then 0.0 else v)
                        | None -> "computing"
                    { Label = p.Label
                      PredictedLabel = p.PredictedLabel
                      Predicted = gain p.Predicted
                      Simulated = gain p.Simulated
                      CanApply = (match p.Apply m.Scene with Result.Ok _ -> true | Result.Error _ -> false)
                      Ready = p.Sim.IsSome })
            if vm = m.PreviewVM then m else { m with PreviewVM = vm }

    // The Cost tab describes what the viewport shows (under a preview the
    // preview scene, like the status bar); nothing is computed while the tab
    // is closed or while the columns are behind the scene.
    let private costStage (old : Model) (m : Model) : Model =
        let unit = m.Scene.View.Unit
        let m =
            if same old.OptResult m.OptResult && old.Scene.View.Unit = unit then m
            else
                let line = match m.OptResult with Some r -> Panels.optimizeLine unit r | None -> ""
                if line = m.OptLine then m else { m with OptLine = line }
        if m.RightTab <> CostTab then
            if m.CostVM.IsNone then m else { m with CostVM = None; CostZoneRows = 0; CostLightRows = 0 }
        else
            let s, _, inPreview = shown m
            match m.Derived with
            | Some d when same d.Lights s.Lights && (inPreview || m.SimGeoKey = m.GeoKey) ->
                let unchanged =
                    m.CostVM.IsSome && old.RightTab = CostTab && old.Scene.View.Unit = unit
                    && same old.ZoneCosts m.ZoneCosts && same old.Region m.Region
                    && (match old.Derived with
                        | Some o -> same o.Fields d.Fields && same o.RegionTexels d.RegionTexels
                        | None -> false)
                if unchanged then m
                else
                    let region = if m.Region.IsSome then d.RegionTexels else noTexels
                    // The zone costs belong to the scene, not to a preview of it.
                    let zoneCosts = if inPreview then None else m.ZoneCosts
                    let vm = Panels.cost s d.Layout d.Cols d.Stats d.Fields region zoneCosts
                    match m.CostVM with
                    | Some current when current = vm -> m
                    | _ -> { m with CostVM = Some vm; CostZoneRows = vm.Zones.Length; CostLightRows = vm.Lights.Length }
            | _ -> m

    // List 2 and the view model of the Suggestions tab. Under a preview the
    // tab keeps the lists of the scene, whose rows the buttons refer to.
    let private suggestStage (old : Model) (m : Model) : Model =
        if m.RightTab <> SuggestionsTab then
            if m.SuggestVM.IsNone then m
            else { m with SuggestVM = None; SuggestList2 = [||]; SuggestRows1 = 0; SuggestRows2 = 0 }
        else
            match sceneData m with
            | Some d ->
                let s = m.Scene
                let was = sceneData old
                let fieldsSame =
                    m.SuggestVM.IsSome && old.RightTab = SuggestionsTab && old.Scene.View.Unit = s.View.Unit
                    && (match was with Some o -> same o.Fields d.Fields | None -> false)
                let regionSame =
                    same old.Region m.Region
                    && (match was with Some o -> same o.RegionTexels d.RegionTexels | None -> false)
                if fieldsSame && regionSame && same old.SuggestList1 m.SuggestList1 then m
                else
                    let list2 = if fieldsSame then m.SuggestList2 else Suggest.list2 s d.Fields
                    let stats = if m.Region.IsSome then Some (Region.stats s d.Layout d.Fields d.RegionTexels) else None
                    let vm = Panels.suggestions s stats m.SuggestList1 list2
                    let m = if same list2 m.SuggestList2 then m else { m with SuggestList2 = list2 }
                    match m.SuggestVM with
                    | Some current when current = vm -> m
                    | _ -> { m with SuggestVM = Some vm; SuggestRows1 = vm.List1.Length; SuggestRows2 = vm.List2.Length }
            | None -> m

    // The Scenarios tab: the stored summaries and, as the hollow dot, the
    // summary of what the viewport shows.
    let private scenarioStage (old : Model) (m : Model) : Model =
        if m.RightTab <> ScenariosTab then
            if m.ScenarioVM.IsNone then m else { m with ScenarioVM = None; ScenarioRows = 0 }
        else
            let s, _, _ = shown m
            match m.Derived with
            | Some d when same d.Lights s.Lights ->
                let unit = s.View.Unit
                let unchanged =
                    m.ScenarioVM.IsSome && old.RightTab = ScenariosTab && old.Scene.View.Unit = unit
                    && same old.Scenarios m.Scenarios && old.ReferenceId = m.ReferenceId
                    && (match old.Derived with Some o -> same o.Fields d.Fields | None -> false)
                if unchanged then m
                else
                    let vm = Panels.scenarios unit m.Scenarios m.ReferenceId (Panels.summary s d.Fields)
                    match m.ScenarioVM with
                    | Some current when current = vm -> m
                    | _ -> { m with ScenarioVM = Some vm; ScenarioRows = vm.Rows.Length }
            | _ -> m

    let private mountsShown (m : Model) =
        m.Scene.View.ShowMounts || m.Tool = LightTool || (match m.Selection with LightSel _ -> true | _ -> false)

    // An empty array is not replaced by another empty one: no buffer upload for nothing.
    let private keepEmpty (current : 'T[]) (next : 'T[]) = if current.Length = 0 && next.Length = 0 then current else next

    // Selection outline, ghost and mounting point crosses; they follow the
    // scene even while its columns are still on their way.
    let private overlayStage (old : Model) (m : Model) : Model =
        let s = m.Scene
        let m =
            if old.Selection = m.Selection && old.Ghost = m.Ghost && old.ActiveLightType = m.ActiveLightType
               && same old.Scene.Lights s.Lights && same old.Scene.Boxes s.Boxes
               && same old.ExplainVM m.ExplainVM && old.LinkHover = m.LinkHover then m
            else
                let under, cores = overlays m
                { m with OverlayLines = keepEmpty m.OverlayLines under; OverlayCores = keepEmpty m.OverlayCores cores }
        let shown = mountsShown m
        if shown = mountsShown old
           && (not shown || (same old.Scene.Boxes s.Boxes && same old.Scene.Mount s.Mount && same old.Scene.Room s.Room)) then m
        else { m with MountLines = keepEmpty m.MountLines (if shown then mounts s else [||]) }

    let private propsStage (old : Model) (m : Model) : Model =
        if m.RightTab <> PropertiesTab then m
        elif old.RightTab = m.RightTab && old.Selection = m.Selection && same old.Scene m.Scene && same old.Derived m.Derived then m
        else
            let s = m.Scene
            let vm =
                match m.Selection with
                | LightSel id ->
                    let f = match m.Derived with Some d when same d.Lights s.Lights -> Some d.Fields | _ -> None
                    match Panels.lightProps s f id with Some p -> LightProps p | None -> NoProps
                | BoxSel id -> (match Panels.boxProps s id with Some p -> BoxProps p | None -> NoProps)
                | NoSelection -> NoProps
            if vm = m.Props then m else { m with Props = vm }

    // `old` is the model before the message, `m` the model after its own changes.
    let refresh (old : Model) (m : Model) : Model =
        m |> simStage old |> previewStage old |> costStage old |> suggestStage old |> scenarioStage old
          |> overlayStage old |> propsStage old
