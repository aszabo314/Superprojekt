namespace Superprojekt

open Aardvark.Base
open Aardvark.Rendering
open Aardworx.WebAssembly
open FSharp.Data.Adaptive
open Aardvark.Dom
open FShade

module SceneGraph =

    let private boxPos =
        [|  V3f(-0.5f, -0.5f, -0.5f); V3f( 0.5f, -0.5f, -0.5f); V3f( 0.5f,  0.5f, -0.5f); V3f(-0.5f,  0.5f, -0.5f)
            V3f(-0.5f, -0.5f,  0.5f); V3f( 0.5f, -0.5f,  0.5f); V3f( 0.5f,  0.5f,  0.5f); V3f(-0.5f,  0.5f,  0.5f) |]
    let private boxIdx =
        [| 0;1;2; 0;2;3;  5;4;7; 5;7;6;  4;0;3; 4;3;7;  1;5;6; 1;6;2;  0;4;5; 0;5;1;  3;2;6; 3;6;7 |]

    let private axisBox (color : V4d) (trafo : Trafo3d) =
        sg {
            Sg.Pass RenderPass.passOne
            Sg.Trafo (AVal.constant trafo)
            Sg.Shader { DefaultSurfaces.trafo; Shader.flatColor }
            Sg.Uniform("FlatColor", AVal.constant (V4f color))
            Sg.DepthTest (AVal.constant DepthTest.None)
            Sg.BlendMode (AVal.constant BlendMode.Blend)
            Sg.NoEvents
            Sg.VertexAttributes(
                HashMap.ofList [ string DefaultSemantic.Positions, BufferView(AVal.constant (ArrayBuffer boxPos :> IBuffer), typeof<V3f>) ]
            )
            Sg.Index(BufferView(AVal.constant (ArrayBuffer boxIdx :> IBuffer), typeof<int>))
            Sg.Render (AVal.constant boxIdx.Length)
        }

    let private axisLength = 3.0
    let private tickSpacing = 0.25
    let private tickLen = 0.12
    let private labelSize = 0.15
    // Axis colour, direction, direction of the ticks, rotation of the labels.
    let private axes =
        let upright = Trafo3d.RotationX(Constant.PiHalf)
        [ "X", V4d(0.82, 0.15, 0.10, 1.0), V3d.IOO, V3d.OOI, upright
          "Y", V4d(0.10, 0.72, 0.10, 1.0), V3d.OIO, V3d.IOO, upright * Trafo3d.RotationZ(Constant.PiHalf)
          "Z", V4d(0.15, 0.35, 0.90, 1.0), V3d.OOI, V3d.IOO, upright ]

    let private axisLabel (text : string) (color : V4d) (trafo : Trafo3d) =
        sg {
            Sg.NoEvents
            Sg.Pass RenderPass.passOne
            Sg.DepthTest (AVal.constant DepthTest.None)
            Sg.Trafo (AVal.constant trafo)
            Sg.Text(text, color = AVal.constant (C4b(byte (color.X * 140.25), byte (color.Y * 140.25), byte (color.Z * 140.25))), align = TextAlignment.Center)
        }

    // The coordinate cross at the world origin: axes of 3 m, a tick every
    // 0.25 m, a number every metre.
    let private originCross () =
        let ticks = int (axisLength / tickSpacing)
        let segments =
            [| for (_, color, dir, perp, _) in axes do
                yield V3d.Zero, dir * axisLength, color, 2.0
                for i in 1 .. ticks do
                    let c = dir * (float i * tickSpacing)
                    yield c - perp * (tickLen * 0.5), c + perp * (tickLen * 0.5), color, 1.5 |]
        let labels =
            [ for (name, color, dir, perp, rot) in axes do
                yield axisLabel name color (Trafo3d.Scale(labelSize * 1.5) * rot * Trafo3d.Translation(dir * (axisLength + labelSize * 1.5)))
                for i in 4 .. 4 .. ticks do
                    let dist = float i * tickSpacing
                    let pos = dir * dist + perp * (tickLen * 0.5 + labelSize * 1.2)
                    yield axisLabel (sprintf "%.0f" dist) color (Trafo3d.Scale(labelSize) * rot * Trafo3d.Translation(pos)) ]
        ASet.ofList (
            axisBox (V4d(0.88, 0.88, 0.88, 1.0)) (Trafo3d.Scale 0.08)
            :: sg { Sg.Pass RenderPass.passOne
                    Sg.DepthTest (AVal.constant DepthTest.None)
                    Sg.BlendMode (AVal.constant BlendMode.Blend)
                    Lines.render (AVal.constant segments) }
            :: labels)

    // The payload of Display.texels as a float texture, Texels.DataWidth texels per row.
    // The backend uploads an image bottom row first, so the rows go in in reverse and
    // texel i ends up at (i mod width, i / width) for the integer fetches of the shader.
    let private texelTexture (data : float32[]) : ITexture =
        let w = Texels.DataWidth
        let n = data.Length / 4
        let h = max 1 ((n + w - 1) / w)
        let img = PixImage<float32>(Col.Format.RGBA, V2i(w, h))
        let dst = img.Volume.Data
        for row in 0 .. h - 1 do
            let count = 4 * min w (n - row * w)
            System.Array.Copy(data, 4 * row * w, dst, 4 * (h - 1 - row) * w, count)
        PixTexture2d(PixImageMipMap [| img :> PixImage |], false) :> ITexture

    // One quad per face in one node; buffers and the data texture are replaced,
    // the node never is. The only node that writes the pick buffer.
    let private surface (model : AdaptiveModel) =
        let buffer (a : float32[]) = ArrayBuffer a :> IBuffer
        let positions = model.SurfaceGeo |> AVal.map (fun g -> buffer g.Positions)
        let coords    = model.SurfaceGeo |> AVal.map (fun g -> buffer g.Coords)
        let grids     = model.SurfaceGeo |> AVal.map (fun g -> buffer g.Grids)
        let indices   = model.SurfaceGeo |> AVal.map (fun g -> ArrayBuffer g.Indices :> IBuffer)
        let count     = model.SurfaceGeo |> AVal.map (fun g -> g.Count)
        let faces     = model.SurfaceFaces |> AVal.map buffer
        let stops =
            model.SurfaceStyle |> AVal.map (fun s ->
                Array.init Texels.MaxStops (fun i ->
                    if i < s.Stops.Length then
                        let struct (r, g, b) = s.Stops.[i]
                        V4f(float32 r, float32 g, float32 b, 1.0f)
                    else V4f.Zero))
        sg {
            Sg.Active (count |> AVal.map (fun n -> n > 0))
            Sg.Pass RenderPass.passZero
            Sg.Shader { Texels.vertex; Texels.fragment }
            // Single-sided. Layout.faceQuads winds counter-clockwise seen from the
            // normal side, and this WebGL backend renders the main framebuffer
            // with mirrored winding: culling "Front" is what removes the faces
            // seen from behind.
            Sg.CullMode CullMode.Front
            Sg.FrontFace WindingOrder.CounterClockwise
            Sg.Uniform("TexelData", model.SurfaceTexels |> AVal.map texelTexture)
            Sg.Uniform("SurfaceKind", model.SurfaceStyle |> AVal.map (fun s -> s.Kind))
            Sg.Uniform("LegendBands", model.SurfaceStyle |> AVal.map (fun s -> s.Bands))
            Sg.Uniform("LegendCount", model.SurfaceStyle |> AVal.map (fun s -> max 2 (min Texels.MaxStops s.Stops.Length)))
            Sg.Uniform("LegendStops", stops)
            Sg.VertexAttributes(
                HashMap.ofList [
                    string DefaultSemantic.Positions, BufferView(positions, typeof<V3f>)
                    "TexelCoord",                     BufferView(coords, typeof<V2f>)
                    "FaceGrid",                       BufferView(grids, typeof<V3f>)
                    "FaceColor",                      BufferView(faces, typeof<V4f>)
                ])
            Sg.Index(BufferView(indices, typeof<int>))
            Sg.Render count
        }

    let private lightMarkers (model : AdaptiveModel) =
        let positions = model.MarkerGeo |> AVal.map (fun g -> ArrayBuffer g.Positions :> IBuffer)
        let colors    = model.MarkerGeo |> AVal.map (fun g -> ArrayBuffer g.Colors :> IBuffer)
        let indices   = model.MarkerGeo |> AVal.map (fun g -> ArrayBuffer g.Indices :> IBuffer)
        let count     = model.MarkerGeo |> AVal.map (fun g -> g.Count)
        sg {
            Sg.Active (count |> AVal.map (fun n -> n > 0))
            Sg.NoEvents
            Sg.Pass RenderPass.passZero
            Sg.Shader { Marker.vertex; Marker.fragment }
            Sg.CullMode CullMode.None
            Sg.VertexAttributes(
                HashMap.ofList [
                    string DefaultSemantic.Positions, BufferView(positions, typeof<V3f>)
                    "PackedColor",                    BufferView(colors, typeof<float32>)
                ])
            Sg.Index(BufferView(indices, typeof<int>))
            Sg.Render count
        }

    // Box edges, pendant lines, lock outlines, mounting point crosses.
    // passOne, so that the blended lines are drawn over surfaces that already
    // exist in the framebuffer.
    let private depthTestedLines (model : AdaptiveModel) =
        sg {
            Sg.Pass RenderPass.passOne
            Sg.DepthTest (AVal.constant DepthTest.LessOrEqual)
            Sg.BlendMode (AVal.constant BlendMode.Blend)
            Lines.render model.EdgeLines
            Lines.render model.MarkerLines
            Lines.render model.MountLines
        }

    // Selection and ghosts, never hidden by the scene.
    let private overlayLines (pass : RenderPass) (segments : aval<(V3d * V3d * V4d * float)[]>) =
        sg {
            Sg.Pass pass
            Sg.DepthTest (AVal.constant DepthTest.None)
            Sg.BlendMode (AVal.constant BlendMode.Blend)
            Lines.render segments
        }

    let build
        (info : Aardvark.Dom.RenderControlInfo)
        (view : aval<Trafo3d>)
        (proj : aval<Trafo3d>)
        (model : AdaptiveModel) =

        // Sg.DepthMask is intentionally NEVER set: it is buggy in this
        // Aardvark/WebGL build and silently breaks the depth pipeline. Every node
        // writes depth from its shader; ordering is steered via Sg.DepthTest +
        // Sg.Pass alone. The coordinate cross runs in passOne (DepthTest.None) on top.

        // Orbit-centre cue: a small ring+cross at the rotation centre, shown
        // only while the camera is MOVING (orbit drag, pan, zoom easing, fly-to).
        // Screen-constant: eye distance = the orbit radius, so size ∝ radius.
        let orbitCue =
            let active =
                AVal.custom (fun t ->
                    let cam = model.Camera
                    let buttons = cam.dragStarts.GetValue t |> MapExt.toSeq |> Seq.map (fun (_, (_, b)) -> b) |> Seq.toList
                    let pans (b : Button) = b = cam.panButton || b = Button.Button4
                    let rotating =
                        List.exists (pans >> not) buttons
                        && (abs (cam.targetPhi.GetValue t - cam.phi.GetValue t) > 1e-4
                            || abs (cam.targetTheta.GetValue t - cam.theta.GetValue t) > 1e-4)
                    let panning = List.exists pans buttons
                    let zooming =
                        let r = cam.radius.GetValue t
                        abs (cam.targetRadius.GetValue t - r) > 1e-3 * max 1e-6 r
                    let flying =
                        (cam.centerAnimation.GetValue t).IsSome
                        || (cam.locationAnimation.GetValue t).IsSome
                    rotating || panning || zooming || flying)
            let segs =
                AVal.custom (fun t ->
                    let c = model.Camera.center.GetValue t
                    let s = model.Camera.radius.GetValue t * 0.02
                    let out = ResizeArray<V3d * V3d * V4d * float>()
                    LineGlyphs.duplex (fun col w ->
                        LineGlyphs.addRing out c V3d.IOO V3d.OIO s col w 32
                        out.Add(c - V3d.IOO * (s * 1.5), c + V3d.IOO * (s * 1.5), col, w)
                        out.Add(c - V3d.OIO * (s * 1.5), c + V3d.OIO * (s * 1.5), col, w)
                        out.Add(c - V3d.OOI * (s * 1.5), c + V3d.OOI * (s * 1.5), col, w)) 0.9 1.6
                    out.ToArray())
            sg {
                Sg.Active active
                Sg.Pass RenderPass.passOne
                Sg.DepthTest (AVal.constant DepthTest.None)
                Sg.BlendMode (AVal.constant BlendMode.Blend)
                Sg.NoEvents
                Lines.render segs
            }

        let viewportUni =
            sg {
                Sg.View view
                Sg.Proj proj
                Sg.DepthTest (AVal.constant DepthTest.LessOrEqual)
                Sg.BlendMode (AVal.constant BlendMode.Blend)
                Sg.Uniform("ViewportSize", info.ViewportSize)
                surface model
                lightMarkers model
                depthTestedLines model
                overlayLines RenderPass.passOne model.OverlayLines
                overlayLines RenderPass.passTwo model.OverlayCores
                originCross ()
                orbitCue
            }

        ASet.single viewportUni
