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
      Region : int[]                      // texels of the highlighted region
      Tints : (int * float)[] }           // box index, opacity of the occluder tint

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
            | Continuous -> lg.Max > lg.Min && (not lg.Log || lg.Max > max 1.0 lg.Min)
            | Banded -> lg.Breakpoints.Length >= 2 && lg.Breakpoints |> Array.pairwise |> Array.forall (fun (a, b) -> b > a))

    // Stores the legend of a mode; a legend equal to the default is not stored.
    let withLegend (mode : int) (lg : Legend) (s : SceneState) : Result<SceneState, string> =
        if (defaultLegend mode).IsNone then Error "This mode has no editable legend."
        elif not (validLegend lg) then Error "Invalid legend."
        else Edit.setLegend mode (if Some lg = defaultLegend mode then None else Some lg) s

    let smooth (s : SceneState) =
        match s.View.Mode with
        | 0 -> true
        | m ->
            match legendOf s m with
            | Some lg -> lg.Kind = Continuous
            | None -> false

    let legendT (lg : Legend) (x : float) : float =
        let clamp01 (t : float) = if t < 0.0 then 0.0 elif t > 1.0 then 1.0 else t
        match lg.Kind with
        | Continuous ->
            if lg.Log then
                let mn = max 1.0 lg.Min
                if lg.Max <= mn then 0.0 else clamp01 (log (max 1.0 x / mn) / log (lg.Max / mn))
            elif lg.Max <= lg.Min then 0.0
            else clamp01 ((x - lg.Min) / (lg.Max - lg.Min))
        | Banded ->
            let b = lg.Breakpoints
            let n = b.Length - 1
            if n < 1 then 0.5
            else
                let mutable m = 0
                while m < n - 1 && x >= b.[m + 1] do m <- m + 1
                (float m + 0.5) / float n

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

    let colorAt (lg : Legend) (x : float) : string = hex (mapAt (stopsOf lg.Colormap) (legendT lg x))

    let private unitPerArea (u : PowerUnit) = Emission.unitLabel u + "/m²"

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
                        (Array.zip [| "Dimming"; "Occlusion"; "Dimming + occlusion"; "Coverage" |] Catalog.causeColors) }
        | 9 -> { none with Classes = Array.zip [| "Unmet"; "Binding"; "Slack" |] Catalog.statusColors }
        | _ ->
            match legendOf s mode with
            | None -> none
            | Some lg ->
                let perArea = mode = 4 || mode = 5
                let factor = if perArea then Emission.convert s.View.Unit 1.0 else 1.0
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

    let private invalidFill = Catalog.hexRgb "#c8c8c8"
    let private tintRed = Catalog.hexRgb "#e74c3c"

    let private byteOf (v : float32) = if v <= 0.0f then 0 elif v >= 1.0f then 255 else int (v * 255.0f + 0.5f)

    // r + 256 g + 65536 b, exact in a float32.
    let private pack (r : float32) (g : float32) (b : float32) : float32 =
        float32 (byteOf r + (byteOf g <<< 8) + (byteOf b <<< 16))

    // One packed colour per vertex, 4 vertices per texel in the corner order of
    // Layout.quads: a quarter of the bytes of a float colour attribute, and no
    // dependence on how a backend lays out byte colours.
    let packed (inp : DisplayInput) : float32[] =
        let s = inp.Scene
        let l = inp.Layout
        let f = inp.Fields
        let n = l.N
        let mode = s.View.Mode
        let rgb = Array.zeroCreate<float32> (3 * n)
        let eref = 400.0 * 2.0 ** (-s.View.Exposure)
        let legend = legendOf s mode
        // 256 colours along t; a banded legend only ever hits its band centres
        let lut =
            match legend with
            | Some lg ->
                let stops = stopsOf lg.Colormap
                Array.init 256 (fun k -> mapAt stops (float k / 255.0))
            | None -> [||]
        let causeRgb = Array.append [| Catalog.hexRgb Catalog.causeNoDeficitColor |] (Array.map Catalog.hexRgb Catalog.causeColors)
        let statusRgb = Array.map Catalog.hexRgb Catalog.statusColors
        let zoneRgb = s.Zones |> Array.map (fun z -> Catalog.hexRgb z.Color)
        let blendZones = mode = 0 && s.View.ShowZones
        for face in l.Faces do
            let struct (br, bg, bb) = Catalog.hexRgb (Layout.faceColor s face)
            for i in face.Offset .. face.Offset + face.Nu * face.Nv - 1 do
                if l.Valid.[i] then
                    let k = 0.08 + 0.92 * (1.0 - exp (-f.E.[i] / eref))
                    let mutable r = br * k
                    let mutable g = bg * k
                    let mutable b = bb * k
                    let target = f.Zone.[i] >= 0
                    if mode = 0 then
                        if blendZones && target then
                            let struct (zr, zg, zb) = zoneRgb.[f.Zone.[i]]
                            r <- 0.65 * r + 0.35 * zr
                            g <- 0.65 * g + 0.35 * zg
                            b <- 0.65 * b + 0.35 * zb
                    else
                        let mutable shown = true
                        let mutable x = 0.0
                        let mutable direct = struct (0.0, 0.0, 0.0)
                        let mutable categorical = false
                        match mode with
                        | 1 -> x <- f.E.[i]
                        | 2 -> (if target then x <- 100.0 * f.E.[i] / f.Tgt.[i] else shown <- false)
                        | 3 -> (if target then x <- max 0.0 (f.Tgt.[i] - f.E.[i]) else shown <- false)
                        | 4 -> x <- f.C.[i]
                        | 5 -> x <- if target then f.Over.[i] else f.Off.[i]
                        | 6 ->
                            if target then
                                categorical <- true
                                direct <- causeRgb.[f.Cause.[i]]
                            else shown <- false
                        | 7 ->
                            match inp.Light with
                            | Some (col, d) -> x <- d * (float col.Adir.[i] + float col.Aind.[i])
                            | None -> shown <- false
                        | 8 ->
                            match inp.JointMap with
                            | Some m when m.Length = n -> x <- float m.[i]
                            | _ -> x <- f.Gocc.[i]
                        | 9 ->
                            if target then
                                categorical <- true
                                direct <- statusRgb.[f.Status.[i]]
                            else shown <- false
                        | _ ->
                            match inp.Reference with
                            | Some e when e.Length = n && not (System.Double.IsNaN e.[i]) -> x <- f.E.[i] - e.[i]
                            | _ -> shown <- false
                        if not shown then
                            let grey = 0.299 * r + 0.587 * g + 0.114 * b
                            r <- grey; g <- grey; b <- grey
                        elif categorical then
                            let struct (cr, cg, cb) = direct
                            r <- cr; g <- cg; b <- cb
                        else
                            let struct (cr, cg, cb) = lut.[int (legendT legend.Value x * 255.0 + 0.5)]
                            r <- cr; g <- cg; b <- cb
                    rgb.[3 * i] <- float32 r
                    rgb.[3 * i + 1] <- float32 g
                    rgb.[3 * i + 2] <- float32 b
        for i in inp.Region do
            if l.Valid.[i] then
                for c in 0 .. 2 do rgb.[3 * i + c] <- 0.7f * rgb.[3 * i + c] + 0.3f
        for (k, opacity) in inp.Tints do
            let struct (tr, tg, tb) = tintRed
            let o = float32 opacity
            for face in l.Faces do
                if face.Box = k then
                    for i in face.Offset .. face.Offset + face.Nu * face.Nv - 1 do
                        if l.Valid.[i] then
                            rgb.[3 * i] <- (1.0f - o) * rgb.[3 * i] + o * float32 tr
                            rgb.[3 * i + 1] <- (1.0f - o) * rgb.[3 * i + 1] + o * float32 tg
                            rgb.[3 * i + 2] <- (1.0f - o) * rgb.[3 * i + 2] + o * float32 tb
        let out = Array.zeroCreate<float32> (4 * n)
        let smoothMode = smooth s
        let struct (fr, fg, fb) = invalidFill
        for face in l.Faces do
            let nu, nv = face.Nu, face.Nv
            // An invalid texel takes the mean colour of its valid 4-neighbours.
            for iv in 0 .. nv - 1 do
                for iu in 0 .. nu - 1 do
                    let i = face.Offset + iv * nu + iu
                    if not l.Valid.[i] then
                        let mutable cnt = 0
                        let mutable r = 0.0f
                        let mutable g = 0.0f
                        let mutable b = 0.0f
                        let inline take (ju : int) (jv : int) =
                            if ju >= 0 && ju < nu && jv >= 0 && jv < nv then
                                let j = face.Offset + jv * nu + ju
                                if l.Valid.[j] then
                                    cnt <- cnt + 1
                                    r <- r + rgb.[3 * j]; g <- g + rgb.[3 * j + 1]; b <- b + rgb.[3 * j + 2]
                        take (iu - 1) iv; take (iu + 1) iv; take iu (iv - 1); take iu (iv + 1)
                        if cnt > 0 then
                            rgb.[3 * i] <- r / float32 cnt; rgb.[3 * i + 1] <- g / float32 cnt; rgb.[3 * i + 2] <- b / float32 cnt
                        else
                            rgb.[3 * i] <- float32 fr; rgb.[3 * i + 1] <- float32 fg; rgb.[3 * i + 2] <- float32 fb
            if smoothMode then
                // Corner colour = mean of the valid texels of this face that touch it,
                // packed once per corner and not once per texel that shares it.
                let cw = nu + 1
                let sum = Array.zeroCreate<float32> (3 * cw * (nv + 1))
                let cnt = Array.zeroCreate<int> (cw * (nv + 1))
                for iv in 0 .. nv - 1 do
                    for iu in 0 .. nu - 1 do
                        let i = face.Offset + iv * nu + iu
                        if l.Valid.[i] then
                            let r = rgb.[3 * i]
                            let g = rgb.[3 * i + 1]
                            let b = rgb.[3 * i + 2]
                            for c in 0 .. 3 do
                                let k = (iv + (c >>> 1)) * cw + iu + (c &&& 1)
                                cnt.[k] <- cnt.[k] + 1
                                sum.[3 * k] <- sum.[3 * k] + r
                                sum.[3 * k + 1] <- sum.[3 * k + 1] + g
                                sum.[3 * k + 2] <- sum.[3 * k + 2] + b
                // -1 marks a corner without a valid texel: its vertices keep the colour of their own texel.
                let corner = Array.zeroCreate<float32> cnt.Length
                for k in 0 .. cnt.Length - 1 do
                    if cnt.[k] > 0 then
                        let inv = 1.0f / float32 cnt.[k]
                        corner.[k] <- pack (sum.[3 * k] * inv) (sum.[3 * k + 1] * inv) (sum.[3 * k + 2] * inv)
                    else corner.[k] <- -1.0f
                for iv in 0 .. nv - 1 do
                    for iu in 0 .. nu - 1 do
                        let i = face.Offset + iv * nu + iu
                        let k = iv * cw + iu
                        let c0 = corner.[k]
                        let c1 = corner.[k + 1]
                        let c2 = corner.[k + cw + 1]
                        let c3 = corner.[k + cw]
                        if c0 >= 0.0f && c1 >= 0.0f && c2 >= 0.0f && c3 >= 0.0f then
                            out.[4 * i] <- c0; out.[4 * i + 1] <- c1; out.[4 * i + 2] <- c2; out.[4 * i + 3] <- c3
                        else
                            let own = pack rgb.[3 * i] rgb.[3 * i + 1] rgb.[3 * i + 2]
                            out.[4 * i] <- (if c0 >= 0.0f then c0 else own)
                            out.[4 * i + 1] <- (if c1 >= 0.0f then c1 else own)
                            out.[4 * i + 2] <- (if c2 >= 0.0f then c2 else own)
                            out.[4 * i + 3] <- (if c3 >= 0.0f then c3 else own)
            else
                for i in face.Offset .. face.Offset + nu * nv - 1 do
                    let own = pack rgb.[3 * i] rgb.[3 * i + 1] rgb.[3 * i + 2]
                    out.[4 * i] <- own; out.[4 * i + 1] <- own; out.[4 * i + 2] <- own; out.[4 * i + 3] <- own
        out

    // RGBA bytes per vertex, 4 vertices per texel.
    let colors (inp : DisplayInput) : byte[] =
        let p = packed inp
        let out = Array.zeroCreate<byte> (4 * p.Length)
        for v in 0 .. p.Length - 1 do
            let x = int p.[v]
            out.[4 * v] <- byte (x &&& 255)
            out.[4 * v + 1] <- byte ((x >>> 8) &&& 255)
            out.[4 * v + 2] <- byte ((x >>> 16) &&& 255)
            out.[4 * v + 3] <- 255uy
        out
