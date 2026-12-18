namespace Superprojekt

open Aardvark.Base
open Aardvark.Rendering

module RenderPass =
    let passZero = RenderPass.after "zero" RenderPassOrder.Arbitrary RenderPass.main
    let passOne = RenderPass.after "one" RenderPassOrder.Arbitrary passZero
    // Deterministic layer above passOne (ordering within one pass is arbitrary):
    // a core that must sit over its own passOne outline copies.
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

// Room and box faces, one quad per face. The fragment shader reads the payload of
// Display.texels from a data texture and evaluates legend, classes and region per
// pixel: a band or zone border is a curve at screen resolution, whatever the size
// of a texel. Values are interpolated between the four nearest texel centres;
// memberships (zone or class, shown, region) are summed over 3 x 3 texels with
// quadratic B-spline weights, the smoothest kernel whose centre weight stays above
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

    // Fetched by integer coordinate only: no filtering, so faces need no gutter
    // in the texture, and a float texture needs no linear-filter extension.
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

    let vertex (v : Vertex) =
        vertex { return { v with pos = uniform.ModelViewProjTrafo * V4f(v.pos.XYZ, 1.0f) } }

    let fragment (v : Vertex) =
        fragment {
            let off = int (v.grid.X + 0.5f)
            let nu = int (v.grid.Y + 0.5f)
            let nv = int (v.grid.Z + 0.5f)
            let kind = uniform.SurfaceKind
            let bands = float32 uniform.LegendBands
            let stops = uniform.LegendCount
            let dx = V2f(ddx v.tc.X, ddx v.tc.Y)
            let dy = V2f(ddy v.tc.X, ddy v.tc.Y)
            let mutable acc = V3f.Zero
            let mutable samples = 0.0f
            let mutable fine = false
            // Sample 0 is the pixel centre. Only where its four texels differ in class,
            // flags or legend band can a border cross the pixel; there the centre is
            // dropped for 4 samples on a rotated grid.
            for s in 0 .. 4 do
                if s = 0 || fine then
                    let ox = if s = 1 then -0.375f elif s = 2 then 0.125f elif s = 3 then 0.375f elif s = 4 then -0.125f else 0.0f
                    let oy = if s = 1 then -0.125f elif s = 2 then -0.375f elif s = 3 then 0.125f elif s = 4 then 0.375f else 0.0f
                    let p = v.tc + dx * ox + dy * oy - V2f(0.5f, 0.5f)
                    let bx = floor p.X
                    let by = floor p.Y
                    let fx = p.X - bx
                    let fy = p.Y - by
                    let x0 = clamp 0 (nu - 1) (int bx)
                    let x1 = clamp 0 (nu - 1) (int bx + 1)
                    let y0 = clamp 0 (nv - 1) (int by)
                    let y1 = clamp 0 (nv - 1) (int by + 1)
                    let i00 = off + y0 * nu + x0
                    let i10 = off + y0 * nu + x1
                    let i01 = off + y1 * nu + x0
                    let i11 = off + y1 * nu + x1
                    let t00 = texelData.Read(V2i(i00 % DataWidth, i00 / DataWidth), 0)
                    let t10 = texelData.Read(V2i(i10 % DataWidth, i10 / DataWidth), 0)
                    let t01 = texelData.Read(V2i(i01 % DataWidth, i01 / DataWidth), 0)
                    let t11 = texelData.Read(V2i(i11 % DataWidth, i11 / DataWidth), 0)
                    // Flags: 1 valid, + 2 shows the quantity of the mode, + 4 in the region.
                    let r00 = if t00.W > 3.5f then 1.0f else 0.0f
                    let r10 = if t10.W > 3.5f then 1.0f else 0.0f
                    let r01 = if t01.W > 3.5f then 1.0f else 0.0f
                    let r11 = if t11.W > 3.5f then 1.0f else 0.0f
                    let h00 = if t00.W - 4.0f * r00 > 2.5f then 1.0f else 0.0f
                    let h10 = if t10.W - 4.0f * r10 > 2.5f then 1.0f else 0.0f
                    let h01 = if t01.W - 4.0f * r01 > 2.5f then 1.0f else 0.0f
                    let h11 = if t11.W - 4.0f * r11 > 2.5f then 1.0f else 0.0f
                    let agree =
                        abs (t10.W - t00.W) < 0.5f && abs (t01.W - t00.W) < 0.5f && abs (t11.W - t00.W) < 0.5f
                        && abs (t10.Z - t00.Z) < 0.5f && abs (t01.Z - t00.Z) < 0.5f && abs (t11.Z - t00.Z) < 0.5f
                    let top = max 0.0f (bands - 1.0f)
                    let b00 = clamp 0.0f top (floor (t00.Y * bands))
                    let oneBand =
                        kind <> 1
                        || (clamp 0.0f top (floor (t10.Y * bands)) = b00
                            && clamp 0.0f top (floor (t01.Y * bands)) = b00
                            && clamp 0.0f top (floor (t11.Y * bands)) = b00)
                    if s = 0 && not (agree && oneBand) then
                        fine <- true
                    else
                        // An invalid texel has weight 0, so its neighbours fill it.
                        let w00 = if t00.W > 0.5f then (1.0f - fx) * (1.0f - fy) else 0.0f
                        let w10 = if t10.W > 0.5f then fx * (1.0f - fy) else 0.0f
                        let w01 = if t01.W > 0.5f then (1.0f - fx) * fy else 0.0f
                        let w11 = if t11.W > 0.5f then fx * fy else 0.0f
                        let wsum = w00 + w10 + w01 + w11
                        let mutable col = V3f(0.784f, 0.784f, 0.784f)
                        if wsum > 1e-6f then
                            let shade = v.face.XYZ * ((w00 * t00.X + w10 * t10.X + w01 * t01.X + w11 * t11.X) / wsum)
                            let grey = 0.299f * shade.X + 0.587f * shade.Y + 0.114f * shade.Z
                            let mutable cls = t00.Z
                            let mutable shown = h00 > 0.5f
                            let mutable region = r00 > 0.5f
                            if not agree then
                                let cx = floor (p.X + 0.5f)
                                let cy = floor (p.Y + 0.5f)
                                let ex = p.X - cx
                                let ey = p.Y - cy
                                let mutable w9 = 0.0f
                                let mutable s9 = 0.0f
                                let mutable r9 = 0.0f
                                // Weight per class of the four nearest texels: the 3 x 3 centre is
                                // one of them and outweighs the five texels on the far side.
                                let mutable n00 = 0.0f
                                let mutable n10 = 0.0f
                                let mutable n01 = 0.0f
                                let mutable n11 = 0.0f
                                for j in 0 .. 8 do
                                    let jx = j % 3 - 1
                                    let jy = j / 3 - 1
                                    let wx =
                                        if jx < 0 then 0.5f * (0.5f - ex) * (0.5f - ex)
                                        elif jx > 0 then 0.5f * (0.5f + ex) * (0.5f + ex)
                                        else 0.75f - ex * ex
                                    let wy =
                                        if jy < 0 then 0.5f * (0.5f - ey) * (0.5f - ey)
                                        elif jy > 0 then 0.5f * (0.5f + ey) * (0.5f + ey)
                                        else 0.75f - ey * ey
                                    let qx = clamp 0 (nu - 1) (int cx + jx)
                                    let qy = clamp 0 (nv - 1) (int cy + jy)
                                    let qi = off + qy * nu + qx
                                    let q = texelData.Read(V2i(qi % DataWidth, qi / DataWidth), 0)
                                    let qr = if q.W > 3.5f then 1.0f else 0.0f
                                    let qh = if q.W - 4.0f * qr > 2.5f then 1.0f else 0.0f
                                    let w = if q.W > 0.5f then wx * wy else 0.0f
                                    let vote = if kind = 0 then w else w * qh
                                    w9 <- w9 + w
                                    s9 <- s9 + w * qh
                                    r9 <- r9 + w * qr
                                    if abs (q.Z - t00.Z) < 0.5f then n00 <- n00 + vote
                                    if abs (q.Z - t10.Z) < 0.5f then n10 <- n10 + vote
                                    if abs (q.Z - t01.Z) < 0.5f then n01 <- n01 + vote
                                    if abs (q.Z - t11.Z) < 0.5f then n11 <- n11 + vote
                                shown <- s9 * 2.0f >= w9
                                region <- r9 * 2.0f > w9
                                // A texel stands for its class only if it votes: valid (zones) or shown (classes).
                                let mutable best = 0.0f
                                cls <- -1.0f
                                if (if kind = 0 then t00.W > 0.5f else h00 > 0.5f) && n00 > best then
                                    best <- n00
                                    cls <- t00.Z
                                if (if kind = 0 then t10.W > 0.5f else h10 > 0.5f) && n10 > best then
                                    best <- n10
                                    cls <- t10.Z
                                if (if kind = 0 then t01.W > 0.5f else h01 > 0.5f) && n01 > best then
                                    best <- n01
                                    cls <- t01.Z
                                if (if kind = 0 then t11.W > 0.5f else h11 > 0.5f) && n11 > best then
                                    best <- n11
                                    cls <- t11.Z
                            let cb = floor (cls / 65536.0f)
                            let cg = floor ((cls - cb * 65536.0f) / 256.0f)
                            let cr = cls - cb * 65536.0f - cg * 256.0f
                            let classColor = V3f(cr, cg, cb) / 255.0f
                            let hsum = w00 * h00 + w10 * h10 + w01 * h01 + w11 * h11

                            if kind = 0 then
                                col <- if cls >= 0.0f then shade * 0.65f + classColor * 0.35f else shade
                            elif not shown || hsum < 1e-6f || (kind = 2 && cls < 0.0f) then
                                col <- V3f(grey, grey, grey)
                            elif kind = 2 then
                                col <- classColor
                            else
                                let u = (w00 * h00 * t00.Y + w10 * h10 * t10.Y + w01 * h01 * t01.Y + w11 * h11 * t11.Y) / hsum
                                let t =
                                    if bands > 0.5f then (clamp 0.0f top (floor (u * bands)) + 0.5f) / bands
                                    else clamp 0.0f 1.0f u
                                let x = t * float32 (stops - 1)
                                let i = clamp 0 (stops - 2) (int x)
                                let a = uniform.LegendStops.[i]
                                let b = uniform.LegendStops.[i + 1]
                                col <- a.XYZ + (b.XYZ - a.XYZ) * (x - float32 i)

                            if region then col <- col * 0.7f + V3f(0.3f, 0.3f, 0.3f)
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

            // Clip against the 6 frustum half-spaces: t = -(p·o + p.w)/(p·d);
            // dir > 0 → entering → tighten tHi; dir < 0 → exiting → tighten tLo.
            let pl0  = -m.R3 - m.R0
            let dir0 = Vec.dot pl0.XYZ d
            let tp0  = (pl0.W + Vec.dot pl0.XYZ o) / -dir0
            if dir0 > 1e-9f then
                if tp0 < tHi then tHi <- tp0
            elif dir0 < -1e-9f then
                if tp0 > tLo then tLo <- tp0

            let pl1  = -m.R3 + m.R0
            let dir1 = Vec.dot pl1.XYZ d
            let tp1  = (pl1.W + Vec.dot pl1.XYZ o) / -dir1
            if dir1 > 1e-9f then
                if tp1 < tHi then tHi <- tp1
            elif dir1 < -1e-9f then
                if tp1 > tLo then tLo <- tp1

            let pl2  = -m.R3 - m.R1
            let dir2 = Vec.dot pl2.XYZ d
            let tp2  = (pl2.W + Vec.dot pl2.XYZ o) / -dir2
            if dir2 > 1e-9f then
                if tp2 < tHi then tHi <- tp2
            elif dir2 < -1e-9f then
                if tp2 > tLo then tLo <- tp2

            let pl3  = -m.R3 + m.R1
            let dir3 = Vec.dot pl3.XYZ d
            let tp3  = (pl3.W + Vec.dot pl3.XYZ o) / -dir3
            if dir3 > 1e-9f then
                if tp3 < tHi then tHi <- tp3
            elif dir3 < -1e-9f then
                if tp3 > tLo then tLo <- tp3

            let pl4  = -m.R3 - m.R2
            let dir4 = Vec.dot pl4.XYZ d
            let tp4  = (pl4.W + Vec.dot pl4.XYZ o) / -dir4
            if dir4 > 1e-9f then
                if tp4 < tHi then tHi <- tp4
            elif dir4 < -1e-9f then
                if tp4 > tLo then tLo <- tp4

            let pl5  = -m.R3 + m.R2
            let dir5 = Vec.dot pl5.XYZ d
            let tp5  = (pl5.W + Vec.dot pl5.XYZ o) / -dir5
            if dir5 > 1e-9f then
                if tp5 < tHi then tHi <- tp5
            elif dir5 < -1e-9f then
                if tp5 > tLo then tLo <- tp5

            if tHi > tLo then
                let p0w = o + tLo * d
                let p1w = o + tHi * d

                let corner = v.id % 4
                let mpX = if corner &&& 1 <> 0 then 1.0f else 0.0f
                let mpY = if corner &&& 2 <> 0 then 1.0f else 0.0f

                let vs   = uniform.ViewportSize
                let p0c  = m * V4f(p0w, 1.0f)
                let p1c  = m * V4f(p1w, 1.0f)
                let p0n  = p0c.XYZ / p0c.W
                let p1n  = p1c.XYZ / p1c.W

                let pixelToNdc  = V2f(2.0f / float32 vs.X, 2.0f / float32 vs.Y)
                let halfWidthPx = v.width * 0.5f

                let diff     = p1n - p0n
                let pixelDir = V2f(diff.X * float32 vs.X * 0.5f, diff.Y * float32 vs.Y * 0.5f)
                let pixelLen = Vec.length pixelDir

                let perpDir =
                    if pixelLen > 1e-10f then V2f(-pixelDir.Y, pixelDir.X) / pixelLen
                    else V2f(0.0f, 1.0f)
                let lineDir =
                    if pixelLen > 1e-10f then pixelDir / pixelLen
                    else V2f(0.0f, 1.0f)

                let perpSign = if mpX > 0.5f then 1.0f else -1.0f
                let lineSign = if mpY > 0.5f then 1.0f else -1.0f
                let perpOffset = perpDir * (perpSign * halfWidthPx) * pixelToNdc
                let lineOffset = lineDir * (lineSign * halfWidthPx) * pixelToNdc

                let basePos = if mpY > 0.5f then p1n.XY else p0n.XY
                let xy      = basePos + perpOffset + lineOffset

                let zT = if mpY > 0.5f then 1.0f else 0.0f
                let z  = p0n.Z * (1.0f - zT) + p1n.Z * zT

                return { v with pos = V4f(xy.X, xy.Y, z, 1.0f); col = v.color }
            else
                return { v with pos = V4f(2.0f, 2.0f, 2.0f, 1.0f); col = V4f.Zero }
        }

    let fragment (v : Vertex) =
        fragment { return v.col }

    let private buildBuffers (segments : aval<(V3d * V3d * V4d * float)[]>) =
        let buffers =
            segments |> AVal.map (fun segs ->
                let n = segs.Length
                let len = max 1 (4 * n)
                let p0Buf    = Array.zeroCreate<V3f>     len
                let p1Buf    = Array.zeroCreate<V3f>     len
                let colBuf   = Array.zeroCreate<V4f>     len
                let widthBuf = Array.zeroCreate<float32> len
                let indices  = Array.zeroCreate<int>     (max 1 (6 * n))
                for i in 0 .. n - 1 do
                    let (p0, p1, c, w) = segs.[i]
                    let p0f = V3f p0
                    let p1f = V3f p1
                    let cf  = V4f(float32 c.X, float32 c.Y, float32 c.Z, float32 c.W)
                    let wf  = float32 w
                    let b   = i * 4
                    for k in 0 .. 3 do
                        p0Buf.[b + k]    <- p0f
                        p1Buf.[b + k]    <- p1f
                        colBuf.[b + k]   <- cf
                        widthBuf.[b + k] <- wf
                    let ib = i * 6
                    indices.[ib + 0] <- b
                    indices.[ib + 1] <- b + 1
                    indices.[ib + 2] <- b + 2
                    indices.[ib + 3] <- b + 1
                    indices.[ib + 4] <- b + 3
                    indices.[ib + 5] <- b + 2
                p0Buf, p1Buf, colBuf, widthBuf, indices, n)
        let p0Arr    = buffers |> AVal.map (fun (a,_,_,_,_,_) -> ArrayBuffer a :> IBuffer)
        let p1Arr    = buffers |> AVal.map (fun (_,a,_,_,_,_) -> ArrayBuffer a :> IBuffer)
        let colArr   = buffers |> AVal.map (fun (_,_,a,_,_,_) -> ArrayBuffer a :> IBuffer)
        let widthArr = buffers |> AVal.map (fun (_,_,_,a,_,_) -> ArrayBuffer a :> IBuffer)
        let idxArr   = buffers |> AVal.map (fun (_,_,_,_,a,_) -> ArrayBuffer a :> IBuffer)
        let count    = buffers |> AVal.map (fun (_,_,_,_,_,n) -> if n = 0 then 0 else 6 * n)
        p0Arr, p1Arr, colArr, widthArr, idxArr, count

    // Alpha-blended lines; callers steer ordering via Sg.DepthTest/Sg.Pass.
    // Sg.DepthMask is never used (buggy here), so line fragments also write
    // depth — see SceneGraph.build.
    let render (segments : aval<(V3d * V3d * V4d * float)[]>) =
        let p0Arr, p1Arr, colArr, widthArr, idxArr, count = buildBuffers segments
        sg {
            Sg.Shader { line; fragment }
            Sg.NoEvents
            Sg.VertexAttributes(
                HashMap.ofList [
                    "P0",        BufferView(p0Arr,    typeof<V3f>)
                    "P1",        BufferView(p1Arr,    typeof<V3f>)
                    "LineColor", BufferView(colArr,   typeof<V4f>)
                    "LineWidth", BufferView(widthArr, typeof<float32>)
                ])
            Sg.Index(BufferView(idxArr, typeof<int>))
            Sg.Render count
        }

// Segments (a, b, colour, width) for Lines.render.
module LineGlyphs =

    // The near-black warm grey of every 3D mark's dark outline (#292524) —
    // deliberately not pure #000 and warmer than the slate UI text.
    let ink = V3d(41.0, 37.0, 36.0) / 255.0

    // High-contrast mark convention: a WHITE core over a dark ink under-stroke,
    // readable on light and dark texture alike. `draw` renders one
    // stroke as (colour, width); the dark pass must complete before the white
    // one so segment joints never stamp over the core (same-depth LessOrEqual —
    // the later primitive wins). A preview mark stays single-stroke
    // pure white (thinner, no under-stroke) so committed vs preview remain
    // separable.
    let duplex (draw : V4d -> float -> unit) (alpha : float) (coreWidth : float) =
        draw (V4d(ink, alpha)) (coreWidth + 2.4)
        draw (V4d(1.0, 1.0, 1.0, alpha)) coreWidth

    let addRing (out : ResizeArray<V3d * V3d * V4d * float>)
                (c : V3d) (u : V3d) (v : V3d) (r : float) (col : V4d) (width : float) (segs : int) =
        for i in 0 .. segs - 1 do
            let a0 = float i / float segs * Constant.PiTimesTwo
            let a1 = float (i + 1) / float segs * Constant.PiTimesTwo
            out.Add(c + (u * cos a0 + v * sin a0) * r, c + (u * cos a1 + v * sin a1) * r, col, width)

    let addBoxOutline (out : ResizeArray<V3d * V3d * V4d * float>)
                      (c : V3d) (hx : float) (hy : float) (hz : float) (col : V4d) (width : float) =
        let v = [|
            V3d(-hx, -hy, -hz); V3d( hx, -hy, -hz); V3d( hx, hy, -hz); V3d(-hx, hy, -hz)
            V3d(-hx, -hy,  hz); V3d( hx, -hy,  hz); V3d( hx, hy,  hz); V3d(-hx, hy,  hz) |]
        let e = [| 0,1; 1,2; 2,3; 3,0; 4,5; 5,6; 6,7; 7,4; 0,4; 1,5; 2,6; 3,7 |]
        for (a, b) in e do out.Add(c + v.[a], c + v.[b], col, width)
