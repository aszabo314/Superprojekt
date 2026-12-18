namespace Lightsim

type LegendInfo =
    { Title : string
      Unit : string
      Editable : bool
      Stops : (float * string)[]       // offset 0..1, colour
      Ticks : (float * string)[]       // position 0..1, label
      Classes : (string * string)[] }  // categorical: label, colour

// E of a reference scenario per face key, with the grid size of the face.
type ReferenceE = Map<string, int * int * float[]>

type DisplayInput =
    { Scene : SceneState
      Layout : Layout
      Fields : Fields
      Light : (Columns * float) option    // V7: columns and d of the selected light
      JointMap : float32[] option         // V8: joint map of the selected box
      Reference : float[] option          // V10: reference E per texel, NaN without a matching face
      Region : int[] }                    // texels of the highlighted region

// How the surface shader turns the payload of Display.texels into a colour.
type SurfaceStyle =
    { Kind : int                                  // 0 shaded, 1 legend, 2 classes
      Bands : int                                 // bands of a banded legend, else 0
      Stops : struct (float * float * float)[] }  // colour map of the legend

module Display =

    let modeNames =
        [| "Shaded"; "Illuminance"; "Fulfilment"; "Deficit"; "Cost density"; "Unneeded cost"
           "Cause"; "Light contribution"; "Blocked light"; "Target status"; "Difference to reference" |]

    let private modeUnits = [| ""; "lx"; "%"; "lx"; ""; ""; ""; "lx"; "lx"; ""; "lx" |]

    let private continuous mn mx cmap : Legend =
        { Kind = Continuous; Min = mn; Max = mx; Log = false; Breakpoints = [||]; Colormap = cmap }

    let defaultLegend (mode : int) : Legend option =
        match mode with
        | 1 ->
            Some { Kind = Banded; Min = 0.0; Max = 1500.0; Log = false
                   Breakpoints = [| 0.0; 50.0; 100.0; 200.0; 300.0; 500.0; 750.0; 1000.0; 1500.0 |]
                   Colormap = "LIGHTING" }
        | 2 -> Some (continuous 50.0 150.0 "DIVERGING")
        | 3 | 7 | 8 -> Some (continuous 0.0 300.0 "SEQ")
        | 4 | 5 -> Some (continuous 0.0 10.0 "SEQ")
        | 10 -> Some (continuous -200.0 200.0 "DIVERGING")
        | _ -> None

    let legendOfView (v : ViewSettings) (mode : int) : Legend option =
        match Map.tryFind mode v.Legends with
        | Some l -> Some l
        | None -> defaultLegend mode

    let legendOf (s : SceneState) (mode : int) : Legend option = legendOfView s.View mode

    // Continuous legends carry no breakpoints; a legend that turns banded gets 8 even bands over its range.
    let withKind (kind : LegendKind) (lg : Legend) : Legend =
        match kind with
        | Continuous when lg.Kind = Banded && lg.Breakpoints.Length >= 2 ->
            { lg with Kind = Continuous; Min = lg.Breakpoints.[0]; Max = Array.last lg.Breakpoints; Breakpoints = [||] }
        | Banded when lg.Kind = Continuous ->
            { lg with Kind = Banded; Log = false
                      Breakpoints = Array.init 9 (fun k -> lg.Min + (lg.Max - lg.Min) * float k / 8.0) }
        | _ -> lg

    let validLegend (lg : Legend) =
        Array.exists (fun (n, _) -> n = lg.Colormap) Catalog.colormaps
        && (match lg.Kind with
            | Continuous ->
                System.Double.IsFinite lg.Min && System.Double.IsFinite lg.Max
                && lg.Max > lg.Min && (not lg.Log || lg.Max > max 1.0 lg.Min)
            | Banded ->
                lg.Breakpoints.Length >= 2 && Array.forall System.Double.IsFinite lg.Breakpoints
                && lg.Breakpoints |> Array.pairwise |> Array.forall (fun (a, b) -> b > a))

    // Stores the legend of a mode; a legend equal to the default is not stored.
    let withLegend (mode : int) (lg : Legend) (s : SceneState) : Result<SceneState, string> =
        if (defaultLegend mode).IsNone then Error "This mode has no editable legend."
        elif not (validLegend lg) then Error "Invalid legend."
        else Edit.setLegend mode (if Some lg = defaultLegend mode then None else Some lg) s

    // Legend coordinate of a value: 0 .. 1 over a continuous legend, band m of n over
    // [m / n, (m + 1) / n). Linear beyond both ends (cut at -1 and 2), so that the
    // interpolation between two texels crosses a boundary of the legend where the value does.
    let legendU (lg : Legend) (x : float) : float =
        let u =
            match lg.Kind with
            | Continuous ->
                if lg.Log then
                    let mn = max 1.0 lg.Min
                    if lg.Max <= mn then 0.0 else log (max 1.0 x / mn) / log (lg.Max / mn)
                elif lg.Max <= lg.Min then 0.0
                else (x - lg.Min) / (lg.Max - lg.Min)
            | Banded ->
                let b = lg.Breakpoints
                let n = b.Length - 1
                if n < 1 then 0.5
                else
                    let mutable m = 0
                    while m < n - 1 && x >= b.[m + 1] do m <- m + 1
                    (float m + (x - b.[m]) / (b.[m + 1] - b.[m])) / float n
        if System.Double.IsNaN u then 0.0 elif u < -1.0 then -1.0 elif u > 2.0 then 2.0 else u

    let private stopsOf (name : string) = Catalog.colormapStops name |> Array.map Catalog.hexRgb

    let private mapAt (stops : struct (float * float * float)[]) (t : float) : struct (float * float * float) =
        let x = t * float (stops.Length - 1)
        let i = min (stops.Length - 2) (max 0 (int x))
        let f = x - float i
        let struct (r0, g0, b0) = stops.[i]
        let struct (r1, g1, b1) = stops.[i + 1]
        struct (r0 + (r1 - r0) * f, g0 + (g1 - g0) * f, b0 + (b1 - b0) * f)

    let private hex (struct (r : float, g : float, b : float)) =
        let c (v : float) = int (System.Math.Round(255.0 * (if v < 0.0 then 0.0 elif v > 1.0 then 1.0 else v)))
        sprintf "#%02x%02x%02x" (c r) (c g) (c b)

    let private unitPerArea (u : PowerUnit) = Emission.unitLabel u + "/m²"

    // The legends of the cost modes are stored in W/m² and shown in the unit of the view.
    let legendFactor (v : ViewSettings) = if v.Mode = 4 || v.Mode = 5 then Emission.convert v.Unit 1.0 else 1.0

    let legendInfo (s : SceneState) : LegendInfo =
        let mode = s.View.Mode
        let title = modeNames.[mode]
        let none = { Title = title; Unit = ""; Editable = false; Stops = [||]; Ticks = [||]; Classes = [||] }
        match mode with
        | 6 ->
            { none with
                Classes =
                    Array.append
                        [| "No deficit", Catalog.causeNoDeficitColor |]
                        (Array.zip Catalog.causeLabels Catalog.causeColors) }
        | 9 -> { none with Classes = Array.zip [| "Unmet"; "Binding"; "Slack" |] Catalog.statusColors }
        | _ ->
            match legendOf s mode with
            | None -> none
            | Some lg ->
                let perArea = mode = 4 || mode = 5
                let factor = legendFactor s.View
                let label (x : float) =
                    let v = x * factor
                    if abs v >= 100.0 || v = System.Math.Round v then sprintf "%.0f" v
                    elif abs v >= 10.0 then sprintf "%.1f" v
                    else sprintf "%.2f" v
                let cmap = Catalog.colormapStops lg.Colormap
                let stops, ticks =
                    match lg.Kind with
                    | Continuous ->
                        let value (t : float) =
                            if lg.Log then
                                let mn = max 1.0 lg.Min
                                mn * (lg.Max / mn) ** t
                            else lg.Min + t * (lg.Max - lg.Min)
                        cmap |> Array.mapi (fun i c -> float i / float (cmap.Length - 1), c),
                        [| for k in 0 .. 4 -> let t = float k / 4.0 in t, label (value t) |]
                    | Banded ->
                        let n = lg.Breakpoints.Length - 1
                        let rgb = stopsOf lg.Colormap
                        [| for m in 0 .. n - 1 do
                            let c = hex (mapAt rgb ((float m + 0.5) / float n))
                            yield float m / float n, c
                            yield float (m + 1) / float n, c |],
                        lg.Breakpoints |> Array.mapi (fun m b -> float m / float n, label b)
                { Title = title
                  Unit = (if perArea then unitPerArea s.View.Unit else modeUnits.[mode])
                  Editable = true; Stops = stops; Ticks = ticks; Classes = [||] }

    let referenceData (l : Layout) (e : float[]) : ReferenceE =
        l.Faces |> Array.map (fun f -> f.Key, (f.Nu, f.Nv, Array.sub e f.Offset (f.Nu * f.Nv))) |> Map.ofArray

    let referenceOnLayout (l : Layout) (reference : ReferenceE) : float[] =
        let e = Array.create l.N nan
        for f in l.Faces do
            match Map.tryFind f.Key reference with
            | Some (nu, nv, values) when nu = f.Nu && nv = f.Nv -> Array.blit values 0 e f.Offset values.Length
            | _ -> ()
        e

    let style (s : SceneState) : SurfaceStyle =
        match s.View.Mode with
        | 0 -> { Kind = 0; Bands = 0; Stops = [||] }
        | 6 | 9 -> { Kind = 2; Bands = 0; Stops = [||] }
        | mode ->
            match legendOf s mode with
            | Some lg ->
                { Kind = 1
                  Bands = (if lg.Kind = Banded then max 1 (lg.Breakpoints.Length - 1) else 0)
                  Stops = stopsOf lg.Colormap }
            | None -> { Kind = 1; Bands = 0; Stops = [||] }

    // r + 256 g + 65536 b in bytes, exact in a float32.
    let private packHex (hex : string) : float32 =
        let struct (r, g, b) = Catalog.hexRgb hex
        let byteOf (v : float) = int (v * 255.0 + 0.5)
        float32 (byteOf r + (byteOf g <<< 8) + (byteOf b <<< 16))

    // 4 values per texel, read by the surface shader: shading factor, legend
    // coordinate, class colour (packHex, -1 = none) and flags (1 valid, + 2 shows
    // the quantity of the mode, + 4 in the region). The shader interpolates these
    // between texel centres and applies legend and classes per pixel, so a boundary
    // is a curve between the centres and not the outline of the texels.
    let texels (inp : DisplayInput) : float32[] =
        let s = inp.Scene
        let l = inp.Layout
        let f = inp.Fields
        let n = l.N
        let mode = s.View.Mode
        let out = Array.zeroCreate<float32> (4 * n)
        let eref = 400.0 * 2.0 ** (-s.View.Exposure)
        let legend = legendOf s mode
        let causeCol = Array.append [| packHex Catalog.causeNoDeficitColor |] (Array.map packHex Catalog.causeColors)
        let statusCol = Array.map packHex Catalog.statusColors
        let zoneCol = s.Zones |> Array.map (fun z -> packHex z.Color)
        let blendZones = mode = 0 && s.View.ShowZones
        for i in 0 .. n - 1 do
            if l.Valid.[i] then
                let target = f.Zone.[i] >= 0
                let mutable shown = true
                let mutable x = 0.0
                let mutable cls = -1.0f
                match mode with
                | 0 ->
                    shown <- false
                    if blendZones && target then cls <- zoneCol.[f.Zone.[i]]
                | 1 -> x <- f.E.[i]
                | 2 -> (if target then x <- 100.0 * f.E.[i] / f.Tgt.[i] else shown <- false)
                | 3 -> (if target then x <- max 0.0 (f.Tgt.[i] - f.E.[i]) else shown <- false)
                | 4 -> x <- f.C.[i]
                | 5 -> x <- if target then f.Over.[i] else f.Off.[i]
                | 6 -> (if target then cls <- causeCol.[f.Cause.[i]] else shown <- false)
                | 7 ->
                    match inp.Light with
                    | Some (col, d) -> x <- d * (float col.Adir.[i] + float col.Aind.[i])
                    | None -> shown <- false
                | 8 ->
                    match inp.JointMap with
                    | Some m when m.Length = n -> x <- float m.[i]
                    | _ -> x <- f.Gocc.[i]
                | 9 -> (if target then cls <- statusCol.[f.Status.[i]] else shown <- false)
                | _ ->
                    match inp.Reference with
                    | Some e when e.Length = n && not (System.Double.IsNaN e.[i]) -> x <- f.E.[i] - e.[i]
                    | _ -> shown <- false
                out.[4 * i] <- float32 (0.08 + 0.92 * (1.0 - exp (-f.E.[i] / eref)))
                match legend with
                | Some lg when shown -> out.[4 * i + 1] <- float32 (legendU lg x)
                | _ -> ()
                out.[4 * i + 2] <- cls
                out.[4 * i + 3] <- if shown then 3.0f else 1.0f
        for i in inp.Region do
            if l.Valid.[i] && out.[4 * i + 3] < 4.0f then out.[4 * i + 3] <- out.[4 * i + 3] + 4.0f
        out

    // 4 values per vertex of Layout.faceQuads: the base colour of the face and the
    // opacity of the occluder tint of its box (tints: box index, opacity).
    let faceColors (s : SceneState) (l : Layout) (tints : (int * float)[]) : float32[] =
        let out = Array.zeroCreate<float32> (16 * l.Faces.Length)
        for fi in 0 .. l.Faces.Length - 1 do
            let face = l.Faces.[fi]
            let struct (r, g, b) = Catalog.hexRgb (Layout.faceColor s face)
            let tint =
                match tints |> Array.tryFindBack (fun (k, _) -> k = face.Box) with
                | Some (_, opacity) -> opacity
                | None -> 0.0
            for c in 0 .. 3 do
                let o = 16 * fi + 4 * c
                out.[o] <- float32 r; out.[o + 1] <- float32 g; out.[o + 2] <- float32 b; out.[o + 3] <- float32 tint
        out
