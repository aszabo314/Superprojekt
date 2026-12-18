namespace Superprojekt

open Aardvark.Base
open Aardvark.Rendering
open Aardworx.WebAssembly
open FSharp.Data.Adaptive
open Aardvark.Dom
open FShade

module SceneGraph =

    let private buffers (geo : aval<'G>) (f : 'G -> 'T[]) = geo |> AVal.map (fun g -> ArrayBuffer (f g) :> IBuffer)

    let private lines (pass : RenderPass) (depthTest : DepthTest) (segments : aval<Segment[]>) =
        sg {
            Sg.Pass pass
            Sg.DepthTest (AVal.constant depthTest)
            Sg.BlendMode (AVal.constant BlendMode.Blend)
            Lines.render segments
        }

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
            Sg.VertexAttributes(HashMap.ofList [ string DefaultSemantic.Positions, BufferView(AVal.constant (ArrayBuffer boxPos :> IBuffer), typeof<V3f>) ])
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
            :: lines RenderPass.passOne DepthTest.None (AVal.constant segments)
            :: labels)

    // The backend uploads an image bottom row first, so the rows go in in reverse and
    // texel i ends up at (i mod width, i / width).
    let private texelTexture (data : float32[]) : ITexture =
        let w = Texels.DataWidth
        let n = data.Length / 4
        let h = max 1 ((n + w - 1) / w)
        let img = PixImage<float32>(Col.Format.RGBA, V2i(w, h))
        let dst = img.Volume.Data
        for row in 0 .. h - 1 do
            System.Array.Copy(data, 4 * row * w, dst, 4 * (h - 1 - row) * w, 4 * min w (n - row * w))
        PixTexture2d(PixImageMipMap [| img :> PixImage |], false) :> ITexture

    // Buffers and the data texture are replaced, the node never is. The only node
    // that writes the pick buffer.
    let private surface (model : AdaptiveModel) =
        let geo = model.SurfaceGeo
        let stops =
            model.SurfaceStyle |> AVal.map (fun s ->
                Array.init Texels.MaxStops (fun i ->
                    if i < s.Stops.Length then
                        let struct (r, g, b) = s.Stops.[i]
                        V4f(float32 r, float32 g, float32 b, 1.0f)
                    else V4f.Zero))
        sg {
            Sg.Active (geo |> AVal.map (fun g -> g.Count > 0))
            Sg.Pass RenderPass.passZero
            Sg.Shader { Texels.vertex; Texels.fragment }
            // Single-sided. Layout.faceQuads winds counter-clockwise seen from the normal
            // side, and this WebGL backend renders the main framebuffer with mirrored
            // winding: culling "Front" removes the faces seen from behind.
            Sg.CullMode CullMode.Front
            Sg.FrontFace WindingOrder.CounterClockwise
            Sg.Uniform("TexelData", model.SurfaceTexels |> AVal.map texelTexture)
            Sg.Uniform("SurfaceKind", model.SurfaceStyle |> AVal.map (fun s -> s.Kind))
            Sg.Uniform("LegendBands", model.SurfaceStyle |> AVal.map (fun s -> s.Bands))
            Sg.Uniform("LegendCount", model.SurfaceStyle |> AVal.map (fun s -> max 2 (min Texels.MaxStops s.Stops.Length)))
            Sg.Uniform("LegendStops", stops)
            Sg.VertexAttributes(
                HashMap.ofList [
                    string DefaultSemantic.Positions, BufferView(buffers geo (fun g -> g.Positions), typeof<V3f>)
                    "TexelCoord",                     BufferView(buffers geo (fun g -> g.Coords), typeof<V2f>)
                    "FaceGrid",                       BufferView(buffers geo (fun g -> g.Grids), typeof<V3f>)
                    "FaceColor",                      BufferView(buffers model.SurfaceFaces id, typeof<V4f>)
                ])
            Sg.Index(BufferView(buffers geo (fun g -> g.Indices), typeof<int>))
            Sg.Render (geo |> AVal.map (fun g -> g.Count))
        }

    let private lightMarkers (model : AdaptiveModel) =
        let geo = model.MarkerGeo
        sg {
            Sg.Active (geo |> AVal.map (fun g -> g.Count > 0))
            Sg.NoEvents
            Sg.Pass RenderPass.passZero
            Sg.Shader { Marker.vertex; Marker.fragment }
            Sg.CullMode CullMode.None
            Sg.VertexAttributes(
                HashMap.ofList [
                    string DefaultSemantic.Positions, BufferView(buffers geo (fun g -> g.Positions), typeof<V3f>)
                    "PackedColor",                    BufferView(buffers geo (fun g -> g.Colors), typeof<float32>)
                ])
            Sg.Index(BufferView(buffers geo (fun g -> g.Indices), typeof<int>))
            Sg.Render (geo |> AVal.map (fun g -> g.Count))
        }

    let build (info : Aardvark.Dom.RenderControlInfo) (view : aval<Trafo3d>) (proj : aval<Trafo3d>) (model : AdaptiveModel) =

        // Sg.DepthMask is never set: it is buggy in this Aardvark/WebGL build and silently
        // breaks the depth pipeline. Every node writes depth; ordering is steered by
        // Sg.DepthTest + Sg.Pass alone.

        // Ring and cross at the rotation centre while the camera moves. The eye distance
        // is the orbit radius, so a size proportional to it is constant on screen.
        let orbitCue =
            let cam = model.Camera
            let active =
                AVal.custom (fun t ->
                    let differs (a : aval<float>) (b : aval<float>) (eps : float) = abs (a.GetValue t - b.GetValue t) > eps
                    let buttons = cam.dragStarts.GetValue t |> MapExt.toSeq |> Seq.map (fun (_, (_, b)) -> b) |> Seq.toList
                    let pans (b : Button) = b = cam.panButton || b = Button.Button4
                    let rotating =
                        List.exists (pans >> not) buttons && (differs cam.targetPhi cam.phi 1e-4 || differs cam.targetTheta cam.theta 1e-4)
                    let zooming = differs cam.targetRadius cam.radius (1e-3 * max 1e-6 (cam.radius.GetValue t))
                    let flying = (cam.centerAnimation.GetValue t).IsSome || (cam.locationAnimation.GetValue t).IsSome
                    rotating || List.exists pans buttons || zooming || flying)
            let segs =
                (cam.center, cam.radius) ||> AVal.map2 (fun c radius ->
                    let s = radius * 0.02
                    let out = ResizeArray<Segment>()
                    LineGlyphs.duplex (fun col w ->
                        LineGlyphs.addRing out c V3d.IOO V3d.OIO s col w 32
                        for axis in [ V3d.IOO; V3d.OIO; V3d.OOI ] do
                            out.Add(c - axis * (s * 1.5), c + axis * (s * 1.5), col, w)) 0.9 1.6
                    out.ToArray())
            sg {
                Sg.Active active
                lines RenderPass.passOne DepthTest.None segs
            }

        ASet.single (
            sg {
                Sg.View view
                Sg.Proj proj
                Sg.DepthTest (AVal.constant DepthTest.LessOrEqual)
                Sg.BlendMode (AVal.constant BlendMode.Blend)
                Sg.Uniform("ViewportSize", info.ViewportSize)
                surface model
                lightMarkers model
                // passOne: the blended lines are drawn over surfaces that are in the framebuffer already.
                lines RenderPass.passOne DepthTest.LessOrEqual model.EdgeLines
                lines RenderPass.passOne DepthTest.LessOrEqual model.MarkerLines
                lines RenderPass.passOne DepthTest.LessOrEqual model.MountLines
                lines RenderPass.passOne DepthTest.None model.OverlayLines
                lines RenderPass.passTwo DepthTest.None model.OverlayCores
                originCross ()
                orbitCue
            })
