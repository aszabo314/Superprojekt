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

    let private sameIds (a : Light[]) (b : Light[]) =
        same a b || (a.Length = b.Length && Array.forall2 (fun (x : Light) (y : Light) -> x.Id = y.Id) a b)

    let private sameGeometry (a : SceneState) (b : SceneState) =
        same a.Boxes b.Boxes && same a.Room b.Room && same a.Texel b.Texel && same a.Mount b.Mount

    let private sameFieldInputs (a : SceneState) (b : SceneState) =
        same a.Lights b.Lights && same a.Zones b.Zones && same a.RoomPaint b.RoomPaint && same a.Boxes b.Boxes

    // The same lights apart from dimming level and lock; zones, paint and boxes untouched.
    let private onlyDimming (a : SceneState) (b : SceneState) =
        same a.Zones b.Zones && same a.RoomPaint b.RoomPaint && same a.Boxes b.Boxes
        && a.Lights.Length = b.Lights.Length
        && Array.forall2 (fun (x : Light) (y : Light) -> x.Id = y.Id && x.Type = y.Type && x.Mount = y.Mount && x.Yaw = y.Yaw)
                         a.Lights b.Lights

    let private sameColorView (a : ViewSettings) (b : ViewSettings) =
        same a b || (a.Mode = b.Mode && a.Exposure = b.Exposure && a.ShowZones = b.ShowZones && same a.Legends b.Legends)

    let private hover (m : Model) (l : Layout) (f : Fields) : HoverVM option =
        match m.HoverTarget with
        | TexelHover i when i >= 0 && i < l.N -> Some (Panels.hoverTexel m.Scene l f i)
        | LightHover id -> Panels.hoverLight m.Scene id
        | _ -> None

    // `old` is the model before the message, `m` the model after its own changes.
    let refresh (old : Model) (m : Model) : Model =
        if same old.Scene m.Scene && same old.Sim m.Sim && old.HoverTarget = m.HoverTarget then m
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
                    | Some d when same d.Cols cols && onlyDimming d.FieldScene s ->
                        Fields.redim d.FieldScene d.Fields s l cols stats, true
                    | _ -> Fields.compute s l cols stats, true
                let colorsNew =
                    fieldsNew
                    || (match prev with
                        | Some d -> not (sameColorView d.ColorScene.View s.View)
                        | None -> true)
                let markersNew =
                    match prev with
                    | Some d -> not (same d.Lights s.Lights)
                    | None -> true
                let d =
                    { Cols = cols; Lights = s.Lights; Stats = stats; Fields = fields
                      FieldScene = (match prev with Some d when not fieldsNew -> d.FieldScene | _ -> s)
                      ColorScene = (match prev with Some d when not colorsNew -> d.ColorScene | _ -> s) }
                let m = { m with GeoKey = geoKey; Derived = Some d }
                let m =
                    if fieldsNew || old.Scene.View.Unit <> s.View.Unit || old.Scene.Name <> s.Name then
                        let vm = Panels.status s fields
                        if vm = m.StatusVM then m else { m with StatusVM = vm }
                    else m
                let m =
                    if colorsNew then
                        let packed =
                            Display.packed
                                { Scene = s; Layout = l; Fields = fields
                                  Light = None; JointMap = None; Reference = None; Region = [||]; Tints = [||] }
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
