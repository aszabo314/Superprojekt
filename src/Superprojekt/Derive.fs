namespace Superprojekt

open Aardvark.Base
open Lightsim

// Render payloads and view models from scene and columns. Every step runs
// only if its inputs changed, and a payload keeps its instance otherwise.
module Derive =

    let private clock = System.Diagnostics.Stopwatch.StartNew()
    let nowMs () = clock.Elapsed.TotalMilliseconds

    let private same (a : obj) (b : obj) = obj.ReferenceEquals(a, b)

    let v3d (v : V3) = V3d(v.X, v.Y, v.Z)

    // The packing of Display.packed.
    let private packRgb (r : int) (g : int) (b : int) = float32 (r + (g <<< 8) + (b <<< 16))

    let surface (l : Layout) : SurfaceGeo =
        let positions, _, indices = Layout.quads l
        { Positions = positions; Indices = indices; Count = indices.Length }

    // Outward by 2 mm so that the lines win the depth test against their own box.
    let private edgeOffset = 0.002

    let edges (l : Layout) : (V3d * V3d * V4d * float)[] =
        let out = ResizeArray<V3d * V3d * V4d * float>()
        let col = V4d(Primitives.markInkV3d, 0.4)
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

    let markers (s : SceneState) : MarkerGeo * (V3d * V3d * V4d * float)[] =
        let n = s.Lights.Length
        let pos = Array.zeroCreate<float32> (12 * max 1 n)
        let col = Array.zeroCreate<float32> (4 * max 1 n)
        let idx = Array.zeroCreate<int> (6 * max 1 n)
        let lines = ResizeArray<V3d * V3d * V4d * float>()
        let ink = V4d(Primitives.markInkV3d, 1.0)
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

    // Selection (duplex) and ghost (single stroke): under-strokes, then the
    // strokes drawn above them.
    let overlays (m : Model) : (V3d * V3d * V4d * float)[] * (V3d * V3d * V4d * float)[] =
        let s = m.Scene
        let under = ResizeArray<V3d * V3d * V4d * float>()
        let cores = ResizeArray<V3d * V3d * V4d * float>()
        // LineGlyphs.duplex draws the ink stroke first.
        let layer (col : V4d) = if col.X < 0.5 then under else cores
        match m.Selection with
        | LightSel id ->
            match Edit.tryLight s id with
            | Some x ->
                let p = Layout.lightPos s x
                let struct (hx, hy) = Layout.markerHalf x
                let c = V3d(p.X, p.Y, p.Z - markerDrop)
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
            let x = { Id = ""; Type = m.ActiveLightType; Mount = mount; Yaw = 0; D = 1.0; Locked = false }
            let p = Layout.lightPos s x
            let struct (hx, hy) = Layout.markerHalf x
            rect cores (V3d(p.X, p.Y, p.Z - markerDrop)) hx hy white 1.6
        | BoxGhost (x0, y0, size, valid) ->
            let h = V3d(size.X, size.Y, size.Z) * 0.5
            LineGlyphs.addBoxOutline cores (V3d(x0, y0, 0.0) + h) h.X h.Y h.Z (if valid then white else invalidRed) 1.6
        | BrushGhost (slot, centre) ->
            let f = Layout.roomFace s slot
            LineGlyphs.addRing cores (v3d (centre + f.N * 0.01)) (v3d f.U) (v3d f.V) s.View.BrushRadius white 1.6 40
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

    let private hover (m : Model) (l : Layout) (f : Fields) : HoverVM option =
        match m.HoverTarget with
        | TexelHover i when i >= 0 && i < l.N -> Some (Panels.hoverTexel m.Scene l f i)
        | LightHover id -> Panels.hoverLight m.Scene id
        | _ -> None

    // The light whose contribution V7 shows.
    let private contributionLight (m : Model) =
        match m.Selection with
        | LightSel id when m.Scene.View.Mode = 7 -> Some id
        | _ -> None

    // Fields, colours, markers, status and hover from scene and columns.
    let private simStage (old : Model) (m : Model) : Model =
        if same old.Scene m.Scene && same old.Sim m.Sim && old.HoverTarget = m.HoverTarget
           && contributionLight old = contributionLight m then m
        else
            let s = m.Scene
            let geoKey = if sameGeometry old.Scene s && m.GeoKey <> "" then m.GeoKey else Sim.geometryKey s
            match m.Sim with
            | Some sim when m.SimGeoKey = geoKey ->
                let t0 = nowMs ()
                let l = sim.Layout
                let prev = if same old.Sim m.Sim then m.Derived else None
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
                let shownLight = contributionLight m
                let colorsNew =
                    fieldsNew
                    || (match prev with
                        | Some d -> not (sameColorView d.ColorScene.View s.View) || d.ColorLight <> shownLight
                        | None -> true)
                let markersNew =
                    match prev with
                    | Some d -> not (same d.Lights s.Lights)
                    | None -> true
                let d =
                    { Cols = cols; Lights = s.Lights; Stats = stats; Fields = fields
                      FieldScene = (match prev with Some d when not fieldsNew -> d.FieldScene | _ -> s)
                      ColorScene = (match prev with Some d when not colorsNew -> d.ColorScene | _ -> s)
                      ColorLight = shownLight }
                let m = { m with GeoKey = geoKey; Derived = Some d }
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
                        let packed =
                            Display.packed
                                { Scene = s; Layout = l; Fields = fields
                                  Light = light; JointMap = None; Reference = None; Region = [||]; Tints = [||] }
                        { m with SurfaceColors = packed }
                    else m
                let m =
                    if markersNew then
                        let geo, lines = markers s
                        { m with MarkerGeo = geo; MarkerLines = (if lines = m.MarkerLines then m.MarkerLines else lines) }
                    else m
                let m =
                    if fieldsNew || old.HoverTarget <> m.HoverTarget then
                        let h = hover m l fields
                        if h = m.Hover then m else { m with Hover = h }
                    else m
                if fieldsNew || colorsNew then { m with RecomputeMs = nowMs () - t0 } else m
            | _ ->
                // The geometry is ahead of the columns: the view keeps the previous result.
                let m = if geoKey = m.GeoKey then m else { m with GeoKey = geoKey }
                if m.Hover.IsSome then { m with Hover = None } else m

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
               && old.Scene.View.BrushRadius = s.View.BrushRadius then m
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
        m |> simStage old |> overlayStage old |> propsStage old
