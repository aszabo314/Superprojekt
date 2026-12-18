namespace Superprojekt

open Aardvark.Base
open Aardvark.Rendering

module RenderPass =
    let passZero = RenderPass.after "zero" RenderPassOrder.Arbitrary RenderPass.main
    let passOne = RenderPass.after "one" RenderPassOrder.Arbitrary passZero
    // Above passOne for certain (the order within one pass is arbitrary).
    let passTwo = RenderPass.after "two" RenderPassOrder.Arbitrary passOne

module Shader =
    open FShade

    type UniformScope with
        member x.FlatColor : V4f = x?FlatColor

    let flatColor (_v : Effects.Vertex) =
        fragment { return uniform.FlatColor }

// Light markers: a position and one packed colour per vertex (r + 256 g + 65536 b in bytes).
module Marker =
    open FShade

    type Vertex = {
        [<Position>]                pos    : V4f
        [<Semantic("PackedColor")>] packed : float32
        [<Color>]                   col    : V4f
    }

    let vertex (v : Vertex) =
        vertex {
            let b = floor (v.packed / 65536.0f)
            let g = floor ((v.packed - b * 65536.0f) / 256.0f)
            let r = v.packed - b * 65536.0f - g * 256.0f
            return
                { v with
                    pos = uniform.ModelViewProjTrafo * V4f(v.pos.XYZ, 1.0f)
                    col = V4f(r / 255.0f, g / 255.0f, b / 255.0f, 1.0f) }
        }

    let fragment (v : Vertex) =
        fragment { return v.col }

// Room and box faces, one quad per face, coloured per pixel from the payload of
// Display.texels. Values are interpolated between the four nearest texel centres.
// Memberships (zone or class, shown, region) are summed over 3 x 3 texels with
// quadratic B-spline weights: the smoothest kernel whose centre weight stays above
// one half, so every texel centre still shows what its own texel holds.
module Texels =
    open FShade

    // Texel i sits at (i mod DataWidth, i / DataWidth) of the data texture.
    [<Literal>]
    let DataWidth = 1024

    [<Literal>]
    let MaxStops = 8

    type UniformScope with
        member x.SurfaceKind : int            = x?SurfaceKind
        member x.LegendBands : int            = x?LegendBands
        member x.LegendCount : int            = x?LegendCount
        member x.LegendStops : Arr<N<8>, V4f> = x?LegendStops

    // Integer fetches only: no filtering, so faces need no gutter in the texture
    // and the float texture needs no linear-filter extension.
    let private texelData =
        sampler2d {
            texture uniform?TexelData
            filter Filter.MinMagPoint
            addressU WrapMode.Clamp
            addressV WrapMode.Clamp
        }

    type Vertex = {
        [<Position>]               pos  : V4f
        [<Semantic("TexelCoord")>] tc   : V2f
        [<Semantic("FaceGrid")>]   grid : V3f
        [<Semantic("FaceColor")>]  face : V4f
    }

    // Texel (x, y) of the face with grid (offset, nu, nv), clamped to the face.
    [<ReflectedDefinition>]
    let fetch (grid : V3f) (x : int) (y : int) =
        let nu = int (grid.Y + 0.5f)
        let i = int (grid.X + 0.5f) + clamp 0 (int (grid.Z + 0.5f) - 1) y * nu + clamp 0 (nu - 1) x
        texelData.Read(V2i(i % DataWidth, i / DataWidth), 0)

    // (valid, shown, in the region) as 0 or 1 from the flags 1 + 2 + 4.
    [<ReflectedDefinition>]
    let flags (w : float32) =
        let region = if w > 3.5f then 1.0f else 0.0f
        V3f((if w > 0.5f then 1.0f else 0.0f), (if w - 4.0f * region > 2.5f then 1.0f else 0.0f), region)

    [<ReflectedDefinition>]
    let same (a : float32) (b : float32) = if abs (a - b) < 0.5f then 1.0f else 0.0f

    [<ReflectedDefinition>]
    let band (u : float32) (bands : float32) = clamp 0.0f (max 0.0f (bands - 1.0f)) (floor (u * bands))

    // Quadratic B-spline weight of the texel j - 1, j or j + 1 at offset e from texel j.
    [<ReflectedDefinition>]
    let spline (j : int) (e : float32) =
        if j < 0 then 0.5f * (0.5f - e) * (0.5f - e)
        elif j > 0 then 0.5f * (0.5f + e) * (0.5f + e)
        else 0.75f - e * e

    let vertex (v : Vertex) =
        vertex { return { v with pos = uniform.ModelViewProjTrafo * V4f(v.pos.XYZ, 1.0f) } }

    let fragment (v : Vertex) =
        fragment {
            let kind = uniform.SurfaceKind
            let bands = float32 uniform.LegendBands
            let dx = V2f(ddx v.tc.X, ddx v.tc.Y)
            let dy = V2f(ddy v.tc.X, ddy v.tc.Y)
            let mutable acc = V3f.Zero
            let mutable samples = 0.0f
            let mutable fine = false
            // Sample 0 is the pixel centre. A border can cross the pixel only where its
            // four texels differ in class, flags or legend band; there the centre is
            // dropped for 4 samples on a rotated grid.
            for s in 0 .. 4 do
                if s = 0 || fine then
                    let o =
                        if s = 1 then V2f(-0.375f, -0.125f) elif s = 2 then V2f(0.125f, -0.375f)
                        elif s = 3 then V2f(0.375f, 0.125f) elif s = 4 then V2f(-0.125f, 0.375f)
                        else V2f.Zero
                    let p = v.tc + dx * o.X + dy * o.Y - V2f(0.5f, 0.5f)
                    let x0 = int (floor p.X)
                    let y0 = int (floor p.Y)
                    let fx = p.X - floor p.X
                    let fy = p.Y - floor p.Y
                    let t00 = fetch v.grid x0 y0
                    let t10 = fetch v.grid (x0 + 1) y0
                    let t01 = fetch v.grid x0 (y0 + 1)
                    let t11 = fetch v.grid (x0 + 1) (y0 + 1)
                    let agree =
                        abs (t10.W - t00.W) + abs (t01.W - t00.W) + abs (t11.W - t00.W)
                        + abs (t10.Z - t00.Z) + abs (t01.Z - t00.Z) + abs (t11.Z - t00.Z) < 0.5f
                    let b00 = band t00.Y bands
                    let oneBand = abs (band t10.Y bands - b00) + abs (band t01.Y bands - b00) + abs (band t11.Y bands - b00) < 0.5f
                    if s = 0 && not (agree && oneBand) then
                        fine <- true
                    else
                        let f00 = flags t00.W
                        let f10 = flags t10.W
                        let f01 = flags t01.W
                        let f11 = flags t11.W
                        let classes = V4f(t00.Z, t10.Z, t01.Z, t11.Z)
                        let shown4 = V4f(f00.Y, f10.Y, f01.Y, f11.Y)
                        // An invalid texel has weight 0, so its neighbours fill it.
                        let w = V4f((1.0f - fx) * (1.0f - fy), fx * (1.0f - fy), (1.0f - fx) * fy, fx * fy) * V4f(f00.X, f10.X, f01.X, f11.X)
                        let wsum = w.X + w.Y + w.Z + w.W
                        let mutable col = V3f(0.784f, 0.784f, 0.784f)
                        if wsum > 1e-6f then
                            let shade = v.face.XYZ * (Vec.dot w (V4f(t00.X, t10.X, t01.X, t11.X)) / wsum)
                            // Weight of valid, shown and region texels, and the winning class.
                            let mutable m = V3f(1.0f, f00.Y, f00.Z)
                            let mutable cls = t00.Z
                            if not agree then
                                let cx = floor (p.X + 0.5f)
                                let cy = floor (p.Y + 0.5f)
                                // Votes for the classes of the four nearest texels: the 3 x 3 centre
                                // is one of them and outweighs the five texels on the far side.
                                let mutable votes = V4f.Zero
                                m <- V3f.Zero
                                for j in 0 .. 8 do
                                    let jx = j % 3 - 1
                                    let jy = j / 3 - 1
                                    let q = fetch v.grid (int cx + jx) (int cy + jy)
                                    let qf = flags q.W
                                    let qw = qf.X * spline jx (p.X - cx) * spline jy (p.Y - cy)
                                    m <- m + V3f(1.0f, qf.Y, qf.Z) * qw
                                    votes <- votes + V4f(same q.Z t00.Z, same q.Z t10.Z, same q.Z t01.Z, same q.Z t11.Z) * (if kind = 0 then qw else qw * qf.Y)
                                // A texel stands for its class only if it votes: valid (zones) or shown (classes).
                                votes <- votes * (if kind = 0 then V4f(f00.X, f10.X, f01.X, f11.X) else shown4)
                                let mutable best = 0.0f
                                cls <- -1.0f
                                if votes.X > best then
                                    best <- votes.X
                                    cls <- classes.X
                                if votes.Y > best then
                                    best <- votes.Y
                                    cls <- classes.Y
                                if votes.Z > best then
                                    best <- votes.Z
                                    cls <- classes.Z
                                if votes.W > best then
                                    best <- votes.W
                                    cls <- classes.W
                            let cb = floor (cls / 65536.0f)
                            let cg = floor ((cls - cb * 65536.0f) / 256.0f)
                            let classColor = V3f(cls - cb * 65536.0f - cg * 256.0f, cg, cb) / 255.0f
                            let hsum = Vec.dot w shown4

                            if kind = 0 then
                                col <- if cls >= 0.0f then shade * 0.65f + classColor * 0.35f else shade
                            elif m.Y * 2.0f < m.X || hsum < 1e-6f || (kind = 2 && cls < 0.0f) then
                                let grey = 0.299f * shade.X + 0.587f * shade.Y + 0.114f * shade.Z
                                col <- V3f(grey, grey, grey)
                            elif kind = 2 then
                                col <- classColor
                            else
                                let u = Vec.dot (w * shown4) (V4f(t00.Y, t10.Y, t01.Y, t11.Y)) / hsum
                                let t = if bands > 0.5f then (band u bands + 0.5f) / bands else clamp 0.0f 1.0f u
                                let x = t * float32 (uniform.LegendCount - 1)
                                let i = clamp 0 (uniform.LegendCount - 2) (int x)
                                let a = uniform.LegendStops.[i]
                                let b = uniform.LegendStops.[i + 1]
                                col <- a.XYZ + (b.XYZ - a.XYZ) * (x - float32 i)

                            if m.Z * 2.0f > m.X then col <- col * 0.7f + V3f(0.3f, 0.3f, 0.3f)
                            col <- col * (1.0f - v.face.W) + V3f(0.906f, 0.298f, 0.235f) * v.face.W
                        acc <- acc + col
                        samples <- samples + 1.0f
            return V4f(acc / samples, 1.0f)
        }

module Lines =
    open Aardvark.Dom
    open FSharp.Data.Adaptive
    open FShade

    type Vertex = {
        [<Semantic("P0")>]        p0    : V3f
        [<Semantic("P1")>]        p1    : V3f
        [<Semantic("LineColor")>] color : V4f
        [<Semantic("LineWidth")>] width : float32
        [<Position>]              pos   : V4f
        [<Color>]                 col   : V4f
        [<VertexId>]              id    : int
    }

    let line (v : Vertex) =
        vertex {
            let m = uniform.ModelViewProjTrafo
            let o = v.p0
            let d = v.p1 - v.p0
            let mutable tLo = 0.0f
            let mutable tHi = 1.0f

            // Clipped against the 6 frustum half-spaces: t = -(p·o + p.w) / (p·d).
            for k in 0 .. 5 do
                let row = if k / 2 = 0 then m.R0 elif k / 2 = 1 then m.R1 else m.R2
                let pl = if k % 2 = 0 then -m.R3 - row else -m.R3 + row
                let dir = Vec.dot pl.XYZ d
                let tp = (pl.W + Vec.dot pl.XYZ o) / -dir
                if dir > 1e-9f then
                    if tp < tHi then tHi <- tp
                elif dir < -1e-9f then
                    if tp > tLo then tLo <- tp

            if tHi > tLo then
                let vs = uniform.ViewportSize
                let c0 = m * V4f(o + tLo * d, 1.0f)
                let c1 = m * V4f(o + tHi * d, 1.0f)
                let n0 = c0.XYZ / c0.W
                let n1 = c1.XYZ / c1.W
                // Bit 0 of the corner is the side of the line, bit 1 the end of the segment.
                let side = if v.id &&& 1 <> 0 then 1.0f else -1.0f
                let last = v.id &&& 2 <> 0
                let px = V2f((n1.X - n0.X) * float32 vs.X * 0.5f, (n1.Y - n0.Y) * float32 vs.Y * 0.5f)
                let len = Vec.length px
                let perp = if len > 1e-10f then V2f(-px.Y, px.X) / len else V2f(0.0f, 1.0f)
                let dir = if len > 1e-10f then px / len else V2f(0.0f, 1.0f)
                let toNdc = V2f(2.0f / float32 vs.X, 2.0f / float32 vs.Y)
                let half = v.width * 0.5f
                let n = if last then n1 else n0
                let xy = n.XY + perp * (side * half) * toNdc + dir * ((if last then half else -half)) * toNdc
                return { v with pos = V4f(xy.X, xy.Y, n.Z, 1.0f); col = v.color }
            else
                return { v with pos = V4f(2.0f, 2.0f, 2.0f, 1.0f); col = V4f.Zero }
        }

    let fragment (v : Vertex) =
        fragment { return v.col }

    // Alpha-blended; callers steer ordering via Sg.DepthTest and Sg.Pass. Sg.DepthMask is
    // never used (buggy in this build), so line fragments write depth as well.
    let render (segments : aval<Segment[]>) =
        let quad = [| 0; 1; 2; 1; 3; 2 |]
        // 4 vertices per segment, each with both end points.
        let buffers =
            segments |> AVal.map (fun segs ->
                let n = segs.Length
                let len = max 1 (4 * n)
                let p0 = Array.zeroCreate<V3f> len
                let p1 = Array.zeroCreate<V3f> len
                let color = Array.zeroCreate<V4f> len
                let width = Array.zeroCreate<float32> len
                let indices = Array.zeroCreate<int> (max 1 (6 * n))
                for i in 0 .. n - 1 do
                    let (a, b, c, w) = segs.[i]
                    for k in 4 * i .. 4 * i + 3 do
                        p0.[k] <- V3f a
                        p1.[k] <- V3f b
                        color.[k] <- V4f c
                        width.[k] <- float32 w
                    for k in 0 .. 5 do indices.[6 * i + k] <- 4 * i + quad.[k]
                [| ArrayBuffer p0 :> IBuffer; ArrayBuffer p1; ArrayBuffer color; ArrayBuffer width; ArrayBuffer indices |], 6 * n)
        let view (k : int) (t : System.Type) = BufferView(buffers |> AVal.map (fun (b, _) -> b.[k]), t)
        sg {
            Sg.Shader { line; fragment }
            Sg.NoEvents
            Sg.VertexAttributes(
                HashMap.ofList [ "P0", view 0 typeof<V3f>; "P1", view 1 typeof<V3f>; "LineColor", view 2 typeof<V4f>; "LineWidth", view 3 typeof<float32> ])
            Sg.Index(view 4 typeof<int>)
            Sg.Render (buffers |> AVal.map snd)
        }

module LineGlyphs =

    // #292524: not pure black, and warmer than the slate UI text.
    let ink = V3d(41.0, 37.0, 36.0) / 255.0

    // White core over an ink under-stroke. `draw` renders one stroke as (colour, width);
    // the dark one must be complete before the white one, or segment joints stamp over
    // the core (same depth, LessOrEqual: the later primitive wins).
    let duplex (draw : V4d -> float -> unit) (alpha : float) (coreWidth : float) =
        draw (V4d(ink, alpha)) (coreWidth + 2.4)
        draw (V4d(1.0, 1.0, 1.0, alpha)) coreWidth

    let addRing (out : ResizeArray<Segment>)
                (c : V3d) (u : V3d) (v : V3d) (r : float) (col : V4d) (width : float) (segs : int) =
        for i in 0 .. segs - 1 do
            let a0 = float i / float segs * Constant.PiTimesTwo
            let a1 = float (i + 1) / float segs * Constant.PiTimesTwo
            out.Add(c + (u * cos a0 + v * sin a0) * r, c + (u * cos a1 + v * sin a1) * r, col, width)

    let addBoxOutline (out : ResizeArray<Segment>)
                      (c : V3d) (hx : float) (hy : float) (hz : float) (col : V4d) (width : float) =
        let v = [|
            V3d(-hx, -hy, -hz); V3d( hx, -hy, -hz); V3d( hx, hy, -hz); V3d(-hx, hy, -hz)
            V3d(-hx, -hy,  hz); V3d( hx, -hy,  hz); V3d( hx, hy,  hz); V3d(-hx, hy,  hz) |]
        let e = [| 0,1; 1,2; 2,3; 3,0; 4,5; 5,6; 6,7; 7,4; 0,4; 1,5; 2,6; 3,7 |]
        for (a, b) in e do out.Add(c + v.[a], c + v.[b], col, width)
