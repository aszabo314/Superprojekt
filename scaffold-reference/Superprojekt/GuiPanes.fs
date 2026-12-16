namespace Superprojekt

open Aardvark.Base
open Aardvark.Rendering
open Aardworx.WebAssembly
open FSharp.Data.Adaptive
open Aardvark.Dom

// The secondary 2D views: ONE right-edge tile strip — a top-down ORTHOGRAPHIC
// thumbnail per mesh, each its own render control with a pan/zoom camera.
// Tiles do visibility: click = isolate/de-isolate that mesh in the main view,
// hover = preview. Sg pointer events do not fire reliably in secondary render
// controls — tiles use Dom pointer handlers only.
module GuiPanes =

    open Primitives

    // The stored pan/zoom, else the default framing: the whole scene's bounds,
    // so unpanned tiles all show the same area (comparable small multiples).
    let private tileCamOf (model : AdaptiveModel) (name : string) : aval<TileCam> =
        AVal.custom (fun t ->
            match Map.tryFind name (model.TileCams.GetValue t) with
            | Some c -> c
            | None ->
                let b = model.SceneBounds.GetValue t
                if b.IsInvalid then { Centre = V3d.Zero; Radius = 5.0 }
                else
                    let cc = model.CommonCentroid.GetValue t
                    let scale = DatasetScale.forMesh (model.DatasetScales.GetValue t) name
                    { Centre = RenderSpace.ofWorld cc scale b.Center
                      Radius = max 1.0 (b.Size.Length * scale * 0.55) })

    // The view is ORTHOGRAPHIC top-down: Radius drives the ortho half-width
    // (tan 30° = the framing of a 60°-fov perspective at that eye height), and
    // the eye rides high enough above the centre plane that no terrain
    // near-clips at any zoom.
    let private halfWidthOf (cam : TileCam) =
        cam.Radius * tan (30.0 * System.Math.PI / 180.0)

    // The shared tile orientation: the world-XY directions that read as
    // screen-right / screen-up at rotation r (CCW from north-up; 0 = +Y up).
    // Every screen↔world conversion in the strip goes through this basis.
    let private tileBasis (r : float) =
        V3d(cos r, sin r, 0.0), V3d(-sin r, cos r, 0.0)

    // Render units per CSS pixel at the centre plane.
    let private unitsPerPx (cam : TileCam) (w : int) =
        2.0 * halfWidthOf cam / float (max 1 w)

    // Scene Z extent in render units — the eye-height margin that keeps the
    // whole terrain inside the ortho volume.
    let private zExtent (model : AdaptiveModel) (t : AdaptiveToken) =
        let b = model.SceneBounds.GetValue t
        let s = DatasetScale.active (model.ActiveDataset.GetValue t) (model.DatasetScales.GetValue t)
        if b.IsInvalid then 100.0 else max 10.0 (b.Size.Z * s)

    let private cam2dView (model : AdaptiveModel) (camA : aval<TileCam>) =
        AVal.custom (fun t ->
            let c = camA.GetValue t
            let d = c.Radius + zExtent model t
            let _, up = tileBasis (model.TileRotation.GetValue t)
            CameraView.lookAt (c.Centre + V3d.OOI * d) c.Centre up |> CameraView.viewTrafo)

    let private cam2dProj (model : AdaptiveModel) (camA : aval<TileCam>) (size : aval<V2i>) =
        AVal.custom (fun t ->
            let c = camA.GetValue t
            let s = size.GetValue t
            let aspect = float s.X / float (max 1 s.Y)
            let halfW = halfWidthOf c
            let halfH = halfW / aspect
            let zext = zExtent model t
            let fr : Frustum =
                { left = -halfW; right = halfW; bottom = -halfH; top = halfH
                  near = 0.1; far = c.Radius + 2.0 * zext + 10.0; isOrtho = true }
            Frustum.projTrafo fr)

    // The controller attributes: drag pans in the (rotated) view plane
    // (anchored at the drag start — no incremental drift), wheel zooms TO the
    // cursor (the point under it stays put: its offset from the centre scales
    // with the radius). Screen deltas convert through the shared tile basis,
    // so pan/zoom stay under the cursor at any orientation. A drag-free
    // pointer-up (≤ 4 px) is a click → `onPick`; a drag-free move → `onHover
    // true`, leave → `onHover false`.
    let private cam2dAtts (env : Env<Message>) (model : AdaptiveModel) (name : string)
                          (camA : aval<TileCam>) (clientSize : aval<V2i>)
                          (onPick : unit -> unit) (onHover : bool -> unit) =
        let mutable drag : (V2d * TileCam * bool) option = None
        att {
            Dom.OnPointerDown((fun e ->
                drag <- Some (V2d(float e.OffsetPosition.X, float e.OffsetPosition.Y), AVal.force camA, false)),
                pointerCapture = true)
            Dom.OnPointerUp((fun e ->
                (match drag with
                 | Some (p0, _, moved) ->
                    let p = V2d(float e.OffsetPosition.X, float e.OffsetPosition.Y)
                    if not moved && Vec.distance p0 p < 4.0 then onPick ()
                 | None -> ())
                drag <- None),
                pointerCapture = true)
            Dom.OnPointerMove(fun e ->
                match drag with
                | Some (p0, cam0, moved) ->
                    let p = V2d(float e.OffsetPosition.X, float e.OffsetPosition.Y)
                    let d = p - p0
                    // Jitter under the click threshold stays a click.
                    if moved || d.Length >= 4.0 then
                        drag <- Some (p0, cam0, true)
                        let u = unitsPerPx cam0 (AVal.force clientSize).X
                        let right, up = tileBasis (AVal.force model.TileRotation)
                        env.Emit [SetTileCam(name, { cam0 with Centre = cam0.Centre - right * (d.X * u) + up * (d.Y * u) })]
                | None -> onHover true)
            Dom.OnMouseLeave(fun _ -> onHover false)
            Dom.OnMouseWheel(fun e ->
                let cam = AVal.force camA
                let s = AVal.force clientSize
                let u = unitsPerPx cam s.X
                let k = 1.1 ** (e.DeltaY / 120.0)
                let right, up = tileBasis (AVal.force model.TileRotation)
                let off =
                    right * ((float e.OffsetPosition.X - float s.X * 0.5) * u)
                    + up * (-(float e.OffsetPosition.Y - float s.Y * 0.5) * u)
                env.Emit [SetTileCam(name, { Centre = cam.Centre + off - off * k; Radius = cam.Radius * k })])
        }

    let private meshTile (env : Env<Message>) (model : AdaptiveModel) (name : string) =
        let idxVal = model.MeshOrder |> AMap.tryFind name |> AVal.map (Option.defaultValue 0)
        let isolated = model.TileIsolate |> AVal.map ((=) (Some name))
        div {
            Class "mesh-tile"
            classWhen "tile-iso" isolated
            // Wheel over a tile ZOOMS — the strip's overflow scroll must not
            // also fire; framework wheel listeners are passive, so the
            // default needs its own non-passive preventDefault.
            OnBoot ["__THIS__.addEventListener('wheel',function(e){e.preventDefault();},{passive:false});"]
            div {
                Class "pane-chip"
                span { Class "mesh-sw"; idxVal |> AVal.map (fun i -> Some (Style [Css.Background (c4bToRgbCss (meshColor i))])) }
                span { Class "mesh-num"; idxVal |> AVal.map (fun i -> string (i + 1)) }
                span { Class "mesh-name"; Primitives.meshFolder name }
            }
            renderControl {
                RenderControl.Samples 1
                Class "tile-rc"

                let! size = RenderControl.ViewportSize
                let! client = RenderControl.ClientSize
                // CSS-pixel size for cursor math (ViewportSize is framebuffer
                // px; ClientSize is V2i.II until the first DOM event).
                let clientSize =
                    (client, size) ||> AVal.map2 (fun c v ->
                        if c.X > 1 && c.Y > 1 then c else v)

                let camA = tileCamOf model name

                cam2dAtts env model name camA clientSize
                    (fun () -> env.Emit [ToggleTileIsolate name])
                    (fun over -> env.Emit [SetTileIsolateHover (if over then Some name else None)])

                Sg.View (cam2dView model camA)
                Sg.Proj (cam2dProj model camA size)
                Sg.Pass RenderPass.passZero

                MeshView.buildPaneScene model name (AVal.constant true) size
            }
        }

    // The strip's left-edge width-resize handle — pure DOM (layout chrome,
    // not model state): it writes --tilesw on <html>, which the stylesheet
    // reads; the render controls track their client size, so the tiles reflow
    // for free.
    let private stripResizeHandle (title : string) =
        div {
            Class "tiles-handle"
            Attribute("title", title)
            OnBoot [
                "(function(){"
                "var h=__THIS__;"
                "h.addEventListener('pointerdown',function(e){"
                "  e.preventDefault(); h.setPointerCapture(e.pointerId);"
                "  function mv(ev){ var w=Math.max(160,Math.min(window.innerWidth-500,window.innerWidth-ev.clientX));"
                "    document.documentElement.style.setProperty('--tilesw',w+'px'); }"
                "  function up(){ h.removeEventListener('pointermove',mv); h.removeEventListener('pointerup',up); }"
                "  h.addEventListener('pointermove',mv); h.addEventListener('pointerup',up); });"
                "})();"
            ]
        }

    // One top-down tile per mesh down the right edge, mounted once per dataset.
    let tileStrip (env : Env<Message>) (model : AdaptiveModel) =
        div {
            Class "mesh-tiles"
            showWhen (model.MeshNames |> AList.count |> AVal.map (fun n -> n > 0))
            stripResizeHandle "Drag to resize the tile strip"
            // Align the tiles' vertical with the main camera's heading — its
            // ground-projected view direction, or its up direction, whichever
            // projection is longer (parallel for the roll-free orbit camera;
            // the length pick only dodges the degenerate ends: top-down kills
            // forward, horizontal kills up).
            div {
                Class "tiles-head"
                button {
                    Class "tb-btn"
                    Attribute("title", "Rotate the tiles so their up direction matches the main camera's heading")
                    Dom.OnClick(fun _ ->
                        let cv = (AVal.force model.Camera.view : CameraView)
                        let f = V2d(cv.Forward.X, cv.Forward.Y)
                        let u = V2d(cv.Up.X, cv.Up.Y)
                        let d = if f.Length >= u.Length then f else u
                        if d.Length > 1e-6 then
                            let dn = d.Normalized
                            env.Emit [SetTileRotation (atan2 (-dn.X) dn.Y)])
                    "⇱ Align to view"
                }
                button {
                    Class "tb-btn"
                    classWhen "tb-btn-active" (model.TileRotation |> AVal.map (fun r -> abs r < 1e-9))
                    Attribute("title", "Reset the tile orientation to north-up")
                    Dom.OnClick(fun _ -> env.Emit [SetTileRotation 0.0])
                    "N ↑"
                }
            }
            model.MeshNames |> AList.map (meshTile env model)
        }
