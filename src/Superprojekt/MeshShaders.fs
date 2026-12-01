namespace Superprojekt

open Aardvark.Base
open Aardvark.Rendering
open FShade

module RenderPass =
    let passMinusOne = RenderPass.main
    let passZero = RenderPass.after "zero" RenderPassOrder.Arbitrary passMinusOne
    let passOne = RenderPass.after "one" RenderPassOrder.Arbitrary passZero
    // Deterministic on-top-of-passOne layer: the white text core over its
    // passOne dark outline copies (ordering within one pass is arbitrary).
    let passTwo = RenderPass.after "two" RenderPassOrder.Arbitrary passOne

// Per-fragment ghosting rules are documented in CLAUDE.md ("Render pipeline").
[<ReflectedDefinition>]
module MeshShader =

    [<Literal>]
    let MaxBlobs = 32

    [<Literal>]
    let opaqueThreshold = 0.99f

    type UniformScope with
        member x.MeshActive      : bool    = x?MeshActive
        member x.GhostOpacity    : float32 = x?GhostOpacity
        // 0 = Textured, 1 = Shaded (palette colour), 2 = SlopeColor.
        member x.RenderingMode   : int     = x?RenderingMode
        member x.MeshColor       : V4f     = x?MeshColor
        member x.ShadingStrength : float32 = x?ShadingStrength
        // sin(threshold angle) for SlopeColor.
        member x.SlopeThreshold  : float32 = x?SlopeThreshold
        // Blobs = (cx,cy,cz,innerR) in render space. AnchorGhost = 0 disables the
        // blob alpha filter but the array stays uploaded.
        member x.BlobCount       : int     = x?BlobCount
        member x.Blobs           : Arr<N<32>, V4f> = x?Blobs
        member x.AnchorGhost     : int     = x?AnchorGhost
        // Render-space plane equations V4f(nx,ny,nz,-dot(n,renderOrigin));
        // dot(n,wp)+w > 0 is the removed (camera-side) half.
        member x.ClipPlaneCount : int = x?ClipPlaneCount
        member x.ClipPlane0     : V4f = x?ClipPlane0
        member x.ClipPlane1     : V4f = x?ClipPlane1
        // In-view near-plane cut: fragments nearer the camera than CutDist
        // (render units along CutFwd from CameraLocation) discard, and the
        // CutBand-wide sliver just behind the plane paints as the flat data-ink
        // intersection line. CutDist 0 = off.
        member x.CutFwd  : V3f     = x?CutFwd
        member x.CutDist : float32 = x?CutDist
        member x.CutBand : float32 = x?CutBand
        // The far twin: fragments FARTHER along CutFwd than FarCutDist discard,
        // the band-wide sliver just before it paints the intersection line.
        // FarCutDist 0 = off.
        member x.FarCutDist : float32 = x?FarCutDist
        member x.FarCutBand : float32 = x?FarCutBand
        // Per-vertex SurfaceDist painter (above-ghost only): 0 = none;
        // 1 = signed difference, diverging blue↔grey↔red (moving meshes, Inspect).
        // DistScale saturates the positive end, DistLoNeg the |negative| end —
        // both come from the ONE pin-derived Inspect range (ScanPin.inspectRange),
        // so every map shares a scale. SurfaceDist = 1e30 → keep base colour.
        member x.DistanceEncoding : int     = x?DistanceEncoding
        member x.DistScale        : float32 = x?DistScale
        member x.DistLoNeg        : float32 = x?DistLoNeg
        // Value step (m) of the difference isolines (enc 1 only); 0 disables.
        member x.DiffIsoStep      : float32 = x?DiffIsoStep
        // 0 = off, 1 = incidence, 2 = range, 3 = shape.
        member x.HeatmapMode      : int     = x?HeatmapMode
        member x.SensorOrigin     : V3f     = x?SensorOrigin
        member x.RangeMax         : float32 = x?RangeMax
        // Shp cutoff: fragments below this quality are discarded (transparent).
        member x.ShapeThreshold   : float32 = x?ShapeThreshold
        // Render-space Z step between global-Z-locked elevation isolines; 0 disables.
        // Read by the outline G-buffer pass (band parity → edge-detect), not by the
        // forward mesh shader itself.
        member x.ContourSpacing   : float32 = x?ContourSpacing
        // Outline G-buffer pass only: the mesh's identity ((index+1)/255 — 8-bit
        // exact in the Rgba8 target) written to target0.y, so the edge composite
        // can gate lines per mesh; 0 = background.
        member x.MeshId           : float32 = x?MeshId
        // Outline G-buffer pass only: small window-depth push applied to
        // silhouette-only context meshes, so co-located inspected surfaces win the
        // depth contest deterministically (no per-pixel ID/colour alternation
        // where epochs differ by only noise).
        // Inspect de-clutter: 1 → the base surface is a plain near-white
        // (no photo texture / palette / slope), so the false-colour painters above
        // it are the only filled signal. Shading still applies.
        member x.InspectPlain     : float32 = x?InspectPlain
        // Brush colour-isolation: 1 → NOTHING on this mesh carries colour (the
        // ghost silhouette whitens with the surface, the intrinsic heatmaps are
        // suppressed), so the brushed dots are the only coloured signal left.
        member x.ColorIsolate     : float32 = x?ColorIsolate
        // Matrix-hover overlap preview — the IN-FLIGHT FALLBACK while the
        // hovered pair's proximity buffers load (PlacementGate overrides it
        // on landing): 1 → a fragment is solid only where the footprint
        // coverage MRT covers its pixel in BOTH hovered-pair channels
        // (screen-space test along the camera ray); everything else drops to
        // the ghost floor. The Sel vectors dot-select each pair mesh's channel
        // out of the two coverage targets.
        member x.OverlapPreview   : int = x?OverlapPreview
        // The feathered overlap gate — ONE demand rule for every scope
        // (placement/edit interactions in the workspace, the hovered pair at
        // Matrix): a fragment is solid only where the OTHER pair mesh has
        // surface within FeatherRadius (the PairProx vertex attribute,
        // metric m) — the world-space feathered generalization of the strict
        // footprint overlap; solidity fades out across the feather zone
        // (fading fragments are non-solid: far depth, picks fall through).
        // 0 until the proximity buffers have landed.
        member x.PlacementGate    : int = x?PlacementGate
        member x.FeatherRadius    : float32 = x?FeatherRadius
        // Tile-isolation scrim strength: > 0 while an explicit isolation
        // (lock or preview) is in effect — ghost-level fragments darken
        // toward the armed-veil ink and keep a visible floor, so the
        // isolated mesh pops. 0 = the plain ghost look.
        member x.IsoDim           : float32 = x?IsoDim
        // Explicit-hide dissolve, 1 = fully present. A dithered DISCARD, not
        // alpha: survivors stay opaque, so the α-gated depth contract holds
        // and the blend is draw-order independent.
        member x.MeshFade         : float32 = x?MeshFade
        // Armed-centre aim: (cx,cy,cz,r) of the commit sphere in render space,
        // W <= 0 = off. The fragment stage paints the sphere∩surface
        // intersection as a white band — the live preview of the contact rings
        // a landing would trace, with no geometry and no server round-trip.
        member x.ArmSphere        : V4f = x?ArmSphere
        member x.OverlapSelA0     : V4f = x?OverlapSelA0
        member x.OverlapSelA1     : V4f = x?OverlapSelA1
        member x.OverlapSelB0     : V4f = x?OverlapSelB0
        member x.OverlapSelB1     : V4f = x?OverlapSelB1

    // The footprint coverage MRT (rendered by the offscreen coverage pass with
    // this same camera and viewport, so gl_FragCoord/ViewportSize addresses it).
    let private cov0Tex =
        sampler2d {
            texture uniform?Coverage0
            filter Filter.MinMagPoint
            addressU WrapMode.Clamp
            addressV WrapMode.Clamp
        }
    let private cov1Tex =
        sampler2d {
            texture uniform?Coverage1
            filter Filter.MinMagPoint
            addressU WrapMode.Clamp
            addressV WrapMode.Clamp
        }

    type FragIn = {
        [<Color>]                              c  : V4f
        [<Semantic("Normals")>]                n  : V3f
        [<Semantic("WorldPosition")>]          wp : V4f
        [<Semantic("SurfaceDist")>]            sd : float32
        [<Semantic("ShapeQ")>]                 shq : float32
        [<Semantic("PairProx")>]               px : float32
        [<FragCoord>]                          fc : V4f
    }

    type FragOut = {
        [<Color>] color : V4f
        [<Depth>] depth : float32
    }

    let shade (v : FragIn) =
        fragment {
            if uniform.MeshFade < 0.999f then
                // Interleaved gradient noise over the pixel grid.
                let a = 0.06711056f * v.fc.X + 0.00583715f * v.fc.Y
                let b = 52.9829189f * (a - floor a)
                if b - floor b >= uniform.MeshFade then discard()
            let wp = v.wp.XYZ
            let cpc = uniform.ClipPlaneCount
            if cpc >= 1 then
                let p = uniform.ClipPlane0
                let sd = p.X * wp.X + p.Y * wp.Y + p.Z * wp.Z + p.W
                if sd > 0.0f then discard()
            if cpc >= 2 then
                let p = uniform.ClipPlane1
                let sd = p.X * wp.X + p.Y * wp.Y + p.Z * wp.Z + p.W
                if sd > 0.0f then discard()
            // Near-plane cut: everything between the camera and the cut plane
            // discards (picks fall through); the thin band just behind the plane
            // is flagged and painted as the intersection line below, AFTER the
            // false-colour painters so the line always wins.
            let mutable cutLine = false
            if uniform.CutDist > 0.0f then
                let dAlong = Vec.dot (wp - uniform.CameraLocation) uniform.CutFwd
                if dAlong < uniform.CutDist then discard()
                elif dAlong < uniform.CutDist + uniform.CutBand then cutLine <- true
            if uniform.FarCutDist > 0.0f then
                let dAlong = Vec.dot (wp - uniform.CameraLocation) uniform.CutFwd
                if dAlong > uniform.FarCutDist then discard()
                elif dAlong > uniform.FarCutDist - uniform.FarCutBand then cutLine <- true
            let mutable inAnyBlob = false
            let bc = uniform.BlobCount
            let blobsActive = bc > 0 && uniform.AnchorGhost <> 0
            // The distance loop only matters while pin isolation consumes it —
            // skip it entirely in the (common) non-Register modes.
            if blobsActive then
                for i in 0 .. MaxBlobs - 1 do
                    if i < bc then
                        let b      = uniform.Blobs.[i]
                        let inner  = b.W
                        let dx = wp.X - b.X
                        let dy = wp.Y - b.Y
                        let dz = wp.Z - b.Z
                        let d  = sqrt (dx*dx + dy*dy + dz*dz)
                        if d <= inner then inAnyBlob <- true
            let blobComponent =
                if blobsActive then
                    if inAnyBlob then 1.0f else 0.0f
                else 1.0f
            // The feathered overlap gate: the fragment's own surface point
            // must have the OTHER pair mesh within the feather radius
            // (world-space, per vertex) — the feathered generalization of
            // "both meshes present here"; it wins over the preview below, so
            // the settled area is the same everywhere. Matrix-hover overlap
            // preview (the in-flight fallback): both hovered-pair coverage
            // channels must cover this pixel (0.12 = the coverage composites'
            // threshold — one additive 0.25 layer clears it).
            let mutable overlapFull = true
            // 1 = solid; the gate's feather zone runs it out to 0 (the ghost
            // floor) at FeatherRadius — cubic, so most of the drop happens
            // right at the overlap border and the rest is a faint tail.
            let mutable overlapW = 1.0f
            if uniform.PlacementGate <> 0 then
                let f = uniform.FeatherRadius
                if f > 1e-6f then
                    let x = 1.0f - clamp 0.0f 1.0f ((v.px - 0.1f * f) / (0.9f * f))
                    overlapW <- x * x * x
                elif v.px > 0.0f then
                    overlapW <- 0.0f
                overlapFull <- overlapW >= 0.999f
            elif uniform.OverlapPreview <> 0 then
                let vs = uniform.ViewportSize
                let uv = V2f(v.fc.X / float32 vs.X, v.fc.Y / float32 vs.Y)
                let ca = cov0Tex.Sample(uv)
                let cb = cov1Tex.Sample(uv)
                let covA = Vec.dot ca uniform.OverlapSelA0 + Vec.dot cb uniform.OverlapSelA1
                let covB = Vec.dot ca uniform.OverlapSelB0 + Vec.dot cb uniform.OverlapSelB1
                overlapFull <- covA > 0.12f && covB > 0.12f
                overlapW <- if overlapFull then 1.0f else 0.0f
            let overlapComponent = overlapW
            let maskFactor = blobComponent * overlapComponent
            let ghost = uniform.GhostOpacity
            let mutable alpha = 0.0f
            if uniform.MeshActive then
                alpha <- ghost + (1.0f - ghost) * maskFactor
            else
                alpha <- ghost
            // The isolation scrim keeps a visible dark floor on non-isolated
            // meshes even where the ghost floor is off — the veil IS the
            // signal (still non-solid: depth stays far, picks fall through).
            let mutable isoVeil = false
            if uniform.IsoDim > 0.0f && not uniform.MeshActive then
                isoVeil <- true
                alpha <- max alpha (uniform.IsoDim * 0.5f)
            if alpha < 1e-4f then discard()
            // α-gated depth: clamp ghost/outside fragments below opaqueThreshold
            // so only fully-solid surface writes natural depth (below).
            let blobFull  = (not blobsActive) || inAnyBlob
            let fullySolid = blobFull && overlapFull
            if uniform.MeshActive && not fullySolid then
                alpha <- min alpha (opaqueThreshold - 0.01f)
            let n = v.n |> Vec.normalize
            let toCam = (uniform.CameraLocation - v.wp.XYZ) |> Vec.normalize
            let ndl = max 0.15f (abs (Vec.dot n toCam))
            let s = clamp 0.0f 1.0f uniform.ShadingStrength
            let shade = 1.0f + (ndl - 1.0f) * s
            let nz = abs n.Z
            let whiteCol = V3f(1.0f, 1.0f, 1.0f)
            let blueCol  = V3f(0.22f, 0.45f, 0.95f)
            let hotCol   = V3f(1.0f, 0.85f, 0.55f)
            let tT = clamp 0.01f 0.99f uniform.SlopeThreshold
            let slopeCol =
                if nz > tT then
                    let fadeW = max 0.05f ((1.0f - tT) * 0.5f)
                    let t = clamp 0.0f 1.0f ((nz - tT) / fadeW)
                    let s = t * t * (3.0f - 2.0f * t)
                    blueCol * (1.0f - s) + whiteCol * s
                else
                    let t = clamp 0.0f 1.0f ((tT - nz) / tT)
                    let s = t * t * (3.0f - 2.0f * t)
                    blueCol * (1.0f - s) + hotCol * s
            // Ghost-level fragments always use the solid mesh colour so the
            // silhouette reads uniformly regardless of mode. The isolation
            // veil raised alpha above the floor without making the fragment
            // solid — exclude it, or the painters would treat it as surface.
            let aboveGhost = not isoVeil && alpha > ghost + 1e-4f
            let mutable baseRgb =
                if not aboveGhost then
                    // Colour isolation reaches the ghost too: a ghosted mesh
                    // stays ghosted, it just stops carrying identity colour.
                    if uniform.ColorIsolate > 0.5f then V3f(0.957f, 0.969f, 0.980f)
                    else uniform.MeshColor.XYZ
                elif uniform.InspectPlain > 0.5f then V3f(0.957f, 0.969f, 0.980f)
                elif uniform.RenderingMode = 1 then uniform.MeshColor.XYZ
                elif uniform.RenderingMode = 2 then slopeCol
                else v.c.XYZ
            // Difference map (soloed moving mesh, Inspect): signed distance on the
            // Coolwarm diverging map (CET-D01) — zero = near-white centre
            // (welded to 0), + through salmon to red, − through lavender to blue,
            // each sign normalized by its own end, near-zero t^0.6 boost. Mirrors
            // Primitives.Diff. On top: constant-value
            // isolines every DiffIsoStep metres (derivative-antialiased darkening),
            // suppressed beyond the range where the colour clamps.
            if uniform.DistanceEncoding = 1 && aboveGhost then
                let d = v.sd
                // Two sentinels: 1e30 (server no-Z-overlap) = pale grey — the
                // no-data colour, near-white stays "difference ≈ 0"; 3e30
                // (out of the pin-local map's ROI) keeps the base colour.
                // In the gate's feather zone the no-data surface shows its own
                // texture instead: the fade must read as terrain running out,
                // which pale grey at fading alpha cannot.
                if d < 2.0e30f && abs d >= 1e20f then
                    baseRgb <- if overlapW < 0.999f then v.c.XYZ else V3f(0.816f, 0.839f, 0.859f)
                if abs d < 1e20f then
                    let hiP = max 1e-6f uniform.DistScale
                    let hiN = max 1e-6f uniform.DistLoNeg
                    let t = if d >= 0.0f then d / hiP else -d / hiN
                    let m = pow (min 1.0f t) 0.6f
                    let zeroC = V3f(0.930f, 0.907f, 0.917f)
                    let midC = if d >= 0.0f then V3f(0.906f, 0.549f, 0.464f) else V3f(0.627f, 0.612f, 0.908f)
                    let endC = if d >= 0.0f then V3f(0.752f, 0.008f, 0.022f) else V3f(0.128f, 0.316f, 0.858f)
                    baseRgb <-
                        if m < 0.5f then zeroC + (midC - zeroC) * (m * 2.0f)
                        else midC + (endC - midC) * ((m - 0.5f) * 2.0f)
                    let step = uniform.DiffIsoStep
                    if step > 1e-9f && t < 1.0f then
                        let x = d / step
                        let g = abs (x - floor (x + 0.5f))
                        let aa = max (abs (ddx x) + abs (ddy x)) 1e-6f
                        // Fade lines out where contours pack denser than ~2 px apart
                        // (steep/grazing fragments) — else they smear into a dark blotch.
                        let fade = clamp 0.0f 1.0f ((0.5f - aa) * 4.0f)
                        let line = 0.45f + 0.55f * min 1.0f (g / (aa * 1.3f))
                        baseRgb <- baseRgb * (1.0f - fade * (1.0f - line))
            // Incidence heatmap: incidence angle to the scan sensor (the mesh
            // origin, fed via SensorOrigin), grazing = red, head-on = green.
            // Uses the GEOMETRIC (per-triangle, from screen-space derivatives) normal,
            // sign-oriented by the stored vertex normal — smoothed vertex normals let
            // grazing sliver/bridging triangles read head-on. No abs: a surface facing
            // AWAY from the sensor cannot have been scanned, so it reads worst, not best.
            if uniform.HeatmapMode = 1 && aboveGhost && uniform.ColorIsolate < 0.5f then
                let toSensor = (uniform.SensorOrigin - wp) |> Vec.normalize
                let gx = V3f(ddx wp.X, ddx wp.Y, ddx wp.Z)
                let gy = V3f(ddy wp.X, ddy wp.Y, ddy wp.Z)
                let g0 = Vec.cross gx gy
                let nG = if g0.Length > 1e-12f then g0 |> Vec.normalize else n
                let nGo = if Vec.dot nG n < 0.0f then -nG else nG
                let incid = max 0.0f (Vec.dot nGo toSensor)
                let lo  = V3f(0.84f, 0.19f, 0.15f)
                let mid = V3f(0.99f, 0.85f, 0.30f)
                let hi  = V3f(0.18f, 0.55f, 0.34f)
                baseRgb <-
                    if incid < 0.5f then lo + (mid - lo) * (incid * 2.0f)
                    else mid + (hi - mid) * ((incid - 0.5f) * 2.0f)
            // Range heatmap: distance from the scan sensor (SensorOrigin = the
            // mesh origin) over its max range, near = blue → far = red.
            if uniform.HeatmapMode = 2 && aboveGhost && uniform.ColorIsolate < 0.5f then
                let rng = (wp - uniform.SensorOrigin).Length
                let tr  = clamp 0.0f 1.0f (rng / max 1e-6f uniform.RangeMax)
                let nearC = V3f(0.13f, 0.40f, 0.85f)
                let farC  = V3f(0.86f, 0.20f, 0.15f)
                baseRgb <- nearC * (1.0f - tr) + farC * tr
            // Shape heatmap: per-vertex triangle quality (4√3·A/Σl², 1 =
            // equilateral, →0 = thin/degenerate). Red = poor, green = good.
            // Below the cutoff the fragment is discarded (transparent filter).
            if uniform.HeatmapMode = 3 && aboveGhost then
                if v.shq < uniform.ShapeThreshold then discard()
                // Quality ≥ 0.75 reads fully green, so a larger share of a
                // well-formed mesh shows as good. Colour isolation suppresses the
                // COLOUR only — the cutoff stays a filter.
                if uniform.ColorIsolate < 0.5f then
                    let ts = clamp 0.0f 1.0f (v.shq / 0.75f)
                    let loC = V3f(0.86f, 0.20f, 0.15f)
                    let hiC = V3f(0.18f, 0.55f, 0.34f)
                    baseRgb <- loC * (1.0f - ts) + hiC * ts
            // THE INTERSECTION LINE: the at-cut band renders as flat, fully
            // opaque data ink over every painter (opaque ⇒ natural depth below,
            // so the line is pickable surface like any solid fragment).
            let mutable outRgb = baseRgb * shade
            // Feather zone: the surface colour runs into the ghost's identity
            // colour as its alpha runs to the ghost floor — no colour step
            // where the fade meets the ghost.
            if aboveGhost && overlapW < 0.999f && uniform.ColorIsolate < 0.5f && uniform.DistanceEncoding = 0 then
                outRgb <- uniform.MeshColor.XYZ * (1.0f - overlapW) + outRgb * overlapW
            // The isolation scrim: darken the ghost colour toward the armed
            // veil's ink (the same darkening vocabulary as the GUI scrim).
            if isoVeil then
                outRgb <- outRgb * (1.0f - uniform.IsoDim) + V3f(0.059f, 0.090f, 0.165f) * uniform.IsoDim
            // Armed-centre sphere∩surface band: derivative-antialiased (~2 px
            // screen-constant), white per the uncommitted convention, solid
            // fragments only — so it never paints on ghosts and vanishes with
            // the surface outside the overlap gate.
            let hs = uniform.ArmSphere
            if hs.W > 0.0f && aboveGhost then
                let dx = wp.X - hs.X
                let dy = wp.Y - hs.Y
                let dz = wp.Z - hs.Z
                let d = sqrt (dx*dx + dy*dy + dz*dz) - hs.W
                let aa = max (abs (ddx d) + abs (ddy d)) 1e-6f
                let tb = abs d / (aa * 1.8f)
                if tb < 1.0f then
                    outRgb <- outRgb + (V3f(1.0f, 1.0f, 1.0f) - outRgb) * (0.95f * (1.0f - tb))
            if cutLine then
                outRgb <- V3f(0.06f, 0.07f, 0.08f)
                alpha <- 1.0f
            let depth =
                if alpha >= opaqueThreshold then v.fc.Z
                else 1.0f
            return {
                color = V4f(outRgb, alpha)
                depth = depth
            }
        }

// Outline G-buffer pass: world-Z band parity + mesh id + window depth → target0,
// per-mesh palette colour + coverage mask → target1 (MRT).
[<ReflectedDefinition>]
module OutlineGBuffer =
    open MeshShader

    type FragIn = {
        [<Semantic("WorldPosition")>] wp : V4f
        [<FragCoord>]                 fc : V4f
    }
    type FragOut = {
        [<Color>]                 g0 : V4f
        [<Semantic("Outline1")>]  g1 : V4f
        [<Depth>]                 depth : float32
    }
    let shade (v : FragIn) =
        fragment {
            // Both cuts discard here too, so silhouettes/isolines of cut-away
            // geometry vanish with them (and the cut boundaries silhouette for
            // free via the resulting depth break).
            if uniform.CutDist > 0.0f then
                let dAlong = Vec.dot (v.wp.XYZ - uniform.CameraLocation) uniform.CutFwd
                if dAlong < uniform.CutDist then discard()
            if uniform.FarCutDist > 0.0f then
                let dAlong = Vec.dot (v.wp.XYZ - uniform.CameraLocation) uniform.CutFwd
                if dAlong > uniform.FarCutDist then discard()
            let col = uniform.MeshColor
            // target0.x = world-Z band parity (0/1) → edge-detected into crisp 1px
            // isolines, world-locked since the band index is a pure function of world Z.
            // target0.y = mesh id ((index+1)/255; 0 = background) → per-mesh line gating.
            // target0.w/.z = window depth packed hi/lo (16-bit fixed point in an
            // Rgba8 target): the edge detect reads the HI byte alone (8-bit
            // staircase — the OutlineThreshold calibration).
            let parity =
                if uniform.ContourSpacing > 1e-12f then
                    let band = floor (v.wp.Z / uniform.ContourSpacing)
                    band - 2.0f * floor (band * 0.5f)
                else 0.0f
            let s255 = clamp 0.0f 1.0f v.fc.Z * 255.0f
            let dHi = floor s255
            let dLo = s255 - dHi
            return {
                g0 = V4f(parity, uniform.MeshId, dLo, dHi / 255.0f)
                g1 = V4f(col.X, col.Y, col.Z, 1.0f)
                depth = v.fc.Z
            }
        }

// Additive per-mesh coverage pass: each mesh accumulates a constant into ITS OWN
// channel (index 0-3 → target0.rgba, 4-7 → target1.rgba) with NO depth — pure
// screen-space footprints, occlusion-free. The coverage-edge composite turns each
// channel's covered↔uncovered transition into that mesh's own closed contour, so
// overlapping/co-located meshes get separate outlines (the depth-tested combined
// G-buffer can only ever outline the visible union — no depth break where one
// mesh ends over another).
[<ReflectedDefinition>]
module OutlineCoverage =
    type UniformScope with
        member x.CoverageChannel : int = x?CoverageChannel
    type Vtx = { [<Position>] pos : V4f }
    type FragOut = {
        [<Color>]                 c0 : V4f
        [<Semantic("Coverage1")>] c1 : V4f
    }
    let shade (v : Vtx) =
        fragment {
            let k = uniform.CoverageChannel
            let mutable a = V4f(0.0f, 0.0f, 0.0f, 0.0f)
            let mutable b = V4f(0.0f, 0.0f, 0.0f, 0.0f)
            if k = 0 then a <- V4f(0.25f, 0.0f, 0.0f, 0.0f)
            elif k = 1 then a <- V4f(0.0f, 0.25f, 0.0f, 0.0f)
            elif k = 2 then a <- V4f(0.0f, 0.0f, 0.25f, 0.0f)
            elif k = 3 then a <- V4f(0.0f, 0.0f, 0.0f, 0.25f)
            elif k = 4 then b <- V4f(0.25f, 0.0f, 0.0f, 0.0f)
            elif k = 5 then b <- V4f(0.0f, 0.25f, 0.0f, 0.0f)
            elif k = 6 then b <- V4f(0.0f, 0.0f, 0.25f, 0.0f)
            else b <- V4f(0.0f, 0.0f, 0.0f, 0.25f)
            return { c0 = a; c1 = b }
        }

// Edge-detect fullscreen pass: sample the g-buffer at centre ±1 texel and paint the
// per-pixel palette colour where an edge is found (transparent else). An edge = a
// window-depth BREAK (silhouette/cliff — a SECOND difference of depth so smooth slopes
// don't register; see below) OR a world-Z band-parity flip (world-locked isolines),
// both gated to covered pixels. The depth break alone traces the silhouette in this
// data — no normal-angle or coverage-mask term is needed.
[<ReflectedDefinition>]
module OutlineEdge =

    type UniformScope with
        member x.OutlineTexel : V2f = x?OutlineTexel
        member x.OutlineThreshold : float32 = x?OutlineThreshold
        // Silhouette line thickness (px): the depth-break samples sit at ±this
        // many texels, dilating the line without extra taps. The Laplacian's
        // smooth-slope immunity survives any spacing (window depth is linear
        // across planar primitives); isolines keep their crisp ±1 texel samples.
        member x.OutlineWidthPx : float32 = x?OutlineWidthPx
        // Alpha of the grey elevation isolines (gear slider; silhouettes stay opaque).
        member x.IsolineOpacity : float32 = x?IsolineOpacity
        // Per-mesh line gate, indexed by the G-buffer mesh id (target0.y):
        // .X = 1 → silhouette + isolines, 0.5 → silhouette only (Inspect pair
        // view context), 0 → no lines (the mesh still occludes in the G-buffer).
        member x.OutlineMask : Arr<N<32>, V4f> = x?OutlineMask
        // 1 → silhouettes drop their palette colour to luminance grey (the
        // error-map isolation: the map owns every colour on screen).
        member x.OutlineGrey : float32 = x?OutlineGrey

    let private gNormal =
        sampler2d {
            texture uniform?GNormal
            filter Filter.MinMagPoint
            addressU WrapMode.Clamp
            addressV WrapMode.Clamp
        }
    let private gColor =
        sampler2d {
            texture uniform?GColor
            filter Filter.MinMagPoint
            addressU WrapMode.Clamp
            addressV WrapMode.Clamp
        }

    type Vtx = {
        [<Position>]            pos : V4f
        [<Semantic("OTc")>]     tc  : V2f
    }

    let vertex (v : Vtx) =
        vertex {
            return { v with tc = V2f(v.pos.X * 0.5f + 0.5f, v.pos.Y * 0.5f + 0.5f) }
        }

    let fragment (v : Vtx) =
        fragment {
            let ts = uniform.OutlineTexel
            let c  = gNormal.Sample(v.tc)
            let l  = gNormal.Sample(v.tc + V2f(-ts.X, 0.0f))
            let r  = gNormal.Sample(v.tc + V2f( ts.X, 0.0f))
            let u  = gNormal.Sample(v.tc + V2f(0.0f,  ts.Y))
            let d  = gNormal.Sample(v.tc + V2f(0.0f, -ts.Y))
            // Depth-break samples at ±OutlineWidthPx texels: every pixel within
            // that window of a genuine break lights up, so the silhouette line is
            // ~OutlineWidthPx wide (the background half is gated off by m0).
            let wpx = max 1.0f uniform.OutlineWidthPx
            let lw = gNormal.Sample(v.tc + V2f(-ts.X * wpx, 0.0f))
            let rw = gNormal.Sample(v.tc + V2f( ts.X * wpx, 0.0f))
            let uw = gNormal.Sample(v.tc + V2f(0.0f,  ts.Y * wpx))
            let dw = gNormal.Sample(v.tc + V2f(0.0f, -ts.Y * wpx))
            // Ink under-stroke: the same break test ~1.5 texels wider paints a
            // dark rim around the colour core (the duplex rule for image-space
            // lines) — pale palette slots stay legible on light terrain.
            let wpx2 = wpx + 1.5f
            let lw2 = gNormal.Sample(v.tc + V2f(-ts.X * wpx2, 0.0f))
            let rw2 = gNormal.Sample(v.tc + V2f( ts.X * wpx2, 0.0f))
            let uw2 = gNormal.Sample(v.tc + V2f(0.0f,  ts.Y * wpx2))
            let dw2 = gNormal.Sample(v.tc + V2f(0.0f, -ts.Y * wpx2))
            let m0 = gColor.Sample(v.tc).W
            let dc = c.W
            let dl = lw.W
            let dr = rw.W
            let du = uw.W
            let dd = dw.W
            // target0: .w = window depth → silhouette/cliff outline; .x = world-Z
            // band parity → world-locked isolines.
            //   dEdge is the SECOND difference (depth Laplacian) of window depth, not
            //   the first difference: window-space gl_FragCoord.z is linear in screen
            //   space across any planar primitive, so |l + r - 2c| is ~0 on a smooth
            //   slope at any view angle/distance and spikes only at a genuine break
            //   (silhouette/cliff/occlusion) — at a clean step it equals the full
            //   jump. The old first difference only measured screen-space depth slope,
            //   so it lit up every grazing/near surface as false banded lines.
            //   iEdge stays a first difference — parity is a step function, so any
            //   flip is already a real band boundary.
            let dEdge =
                max (abs (dl + dr - 2.0f * dc))
                    (abs (du + dd - 2.0f * dc))
            let dEdge2 =
                max (abs (lw2.W + rw2.W - 2.0f * dc))
                    (abs (uw2.W + dw2.W - 2.0f * dc))
            let iEdge =
                max (max (abs (c.X - l.X)) (abs (c.X - r.X)))
                    (max (abs (c.X - u.X)) (abs (c.X - d.X)))
            let depthEdge = dEdge > uniform.OutlineThreshold
            let depthHalo = dEdge2 > uniform.OutlineThreshold
            let isoEdge   = iEdge > 0.5f
            if (depthEdge || depthHalo || isoEdge) && m0 > 0.5f then
                // Per-mesh gate: the centre pixel's mesh id selects its mask slot.
                let slot = min 31 (max 0 (int (c.Y * 255.0f + 0.5f) - 1))
                let flag = uniform.OutlineMask.[slot].X
                // Silhouette / cliff (a window-depth break) keeps the crisp per-mesh
                // palette colour. A pure world-Z band-parity flip (an isoline) renders
                // in a faint neutral grey at reduced intensity, so elevation
                // contours read as subtle background reference, not bold palette lines.
                // (No local helper — FShade bodies must stay lambda-free.)
                if depthEdge && flag > 0.25f then
                    let colP = gColor.Sample(v.tc)
                    if uniform.OutlineGrey > 0.5f then
                        let grey = 0.299f * colP.X + 0.587f * colP.Y + 0.114f * colP.Z
                        return V4f(grey, grey, grey, 1.0f)
                    else
                        return V4f(colP.X, colP.Y, colP.Z, 1.0f)
                elif depthHalo && flag > 0.25f then
                    // The pinInk rim of the duplex under-stroke.
                    return V4f(0.161f, 0.145f, 0.141f, 1.0f)
                elif isoEdge && flag > 0.75f then
                    return V4f(0.55f, 0.57f, 0.60f, uniform.IsolineOpacity)
                else
                    return V4f(0.0f, 0.0f, 0.0f, 0.0f)
            else
                return V4f(0.0f, 0.0f, 0.0f, 0.0f)
        }

// Footprint-contour composite over the coverage MRT: a channel's covered pixel
// with an uncovered 4-neighbour is that mesh's OWN boundary (1px inside, closed,
// independent of what covers it) — gated by the same per-mesh OutlineMask
// (> 0.25 like the silhouettes) and painted in the mesh's palette colour.
// Coincident boundaries: the highest mesh index wins the pixel.
[<ReflectedDefinition>]
module OutlineCoverageEdge =

    type UniformScope with
        member x.OutlineTexel : V2f = x?OutlineTexel
        member x.OutlineWidthPx : float32 = x?OutlineWidthPx
        member x.OutlineMask : Arr<N<32>, V4f> = x?OutlineMask
        member x.CoverageColors : Arr<N<8>, V4f> = x?CoverageColors

    let private cov0 =
        sampler2d {
            texture uniform?Coverage0
            filter Filter.MinMagPoint
            addressU WrapMode.Clamp
            addressV WrapMode.Clamp
        }
    let private cov1 =
        sampler2d {
            texture uniform?Coverage1
            filter Filter.MinMagPoint
            addressU WrapMode.Clamp
            addressV WrapMode.Clamp
        }

    let fragment (v : OutlineEdge.Vtx) =
        fragment {
            // Same px dilation as the silhouettes: the covered↔uncovered test at
            // ±width texels makes the footprint contour OutlineWidthPx wide.
            let ts = uniform.OutlineTexel * max 1.0f uniform.OutlineWidthPx
            // Ink under-stroke ring ~1.5 texels beyond the colour core (the
            // duplex rule for image-space lines — pale slots stay legible).
            let t2 = uniform.OutlineTexel * (max 1.0f uniform.OutlineWidthPx + 1.5f)
            let th = 0.12f
            let cA = cov0.Sample(v.tc)
            let lA = cov0.Sample(v.tc + V2f(-ts.X, 0.0f))
            let rA = cov0.Sample(v.tc + V2f( ts.X, 0.0f))
            let uA = cov0.Sample(v.tc + V2f(0.0f,  ts.Y))
            let dA = cov0.Sample(v.tc + V2f(0.0f, -ts.Y))
            let cB = cov1.Sample(v.tc)
            let lB = cov1.Sample(v.tc + V2f(-ts.X, 0.0f))
            let rB = cov1.Sample(v.tc + V2f( ts.X, 0.0f))
            let uB = cov1.Sample(v.tc + V2f(0.0f,  ts.Y))
            let dB = cov1.Sample(v.tc + V2f(0.0f, -ts.Y))
            let l2A = cov0.Sample(v.tc + V2f(-t2.X, 0.0f))
            let r2A = cov0.Sample(v.tc + V2f( t2.X, 0.0f))
            let u2A = cov0.Sample(v.tc + V2f(0.0f,  t2.Y))
            let d2A = cov0.Sample(v.tc + V2f(0.0f, -t2.Y))
            let l2B = cov1.Sample(v.tc + V2f(-t2.X, 0.0f))
            let r2B = cov1.Sample(v.tc + V2f( t2.X, 0.0f))
            let u2B = cov1.Sample(v.tc + V2f(0.0f,  t2.Y))
            let d2B = cov1.Sample(v.tc + V2f(0.0f, -t2.Y))
            let mutable col = V4f(0.0f, 0.0f, 0.0f, 0.0f)
            let mutable halo = false
            if cA.X > th && (l2A.X < th || r2A.X < th || u2A.X < th || d2A.X < th) && uniform.OutlineMask.[0].X > 0.25f then halo <- true
            if cA.Y > th && (l2A.Y < th || r2A.Y < th || u2A.Y < th || d2A.Y < th) && uniform.OutlineMask.[1].X > 0.25f then halo <- true
            if cA.Z > th && (l2A.Z < th || r2A.Z < th || u2A.Z < th || d2A.Z < th) && uniform.OutlineMask.[2].X > 0.25f then halo <- true
            if cA.W > th && (l2A.W < th || r2A.W < th || u2A.W < th || d2A.W < th) && uniform.OutlineMask.[3].X > 0.25f then halo <- true
            if cB.X > th && (l2B.X < th || r2B.X < th || u2B.X < th || d2B.X < th) && uniform.OutlineMask.[4].X > 0.25f then halo <- true
            if cB.Y > th && (l2B.Y < th || r2B.Y < th || u2B.Y < th || d2B.Y < th) && uniform.OutlineMask.[5].X > 0.25f then halo <- true
            if cB.Z > th && (l2B.Z < th || r2B.Z < th || u2B.Z < th || d2B.Z < th) && uniform.OutlineMask.[6].X > 0.25f then halo <- true
            if cB.W > th && (l2B.W < th || r2B.W < th || u2B.W < th || d2B.W < th) && uniform.OutlineMask.[7].X > 0.25f then halo <- true
            if cA.X > th && (lA.X < th || rA.X < th || uA.X < th || dA.X < th) && uniform.OutlineMask.[0].X > 0.25f then col <- uniform.CoverageColors.[0]
            if cA.Y > th && (lA.Y < th || rA.Y < th || uA.Y < th || dA.Y < th) && uniform.OutlineMask.[1].X > 0.25f then col <- uniform.CoverageColors.[1]
            if cA.Z > th && (lA.Z < th || rA.Z < th || uA.Z < th || dA.Z < th) && uniform.OutlineMask.[2].X > 0.25f then col <- uniform.CoverageColors.[2]
            if cA.W > th && (lA.W < th || rA.W < th || uA.W < th || dA.W < th) && uniform.OutlineMask.[3].X > 0.25f then col <- uniform.CoverageColors.[3]
            if cB.X > th && (lB.X < th || rB.X < th || uB.X < th || dB.X < th) && uniform.OutlineMask.[4].X > 0.25f then col <- uniform.CoverageColors.[4]
            if cB.Y > th && (lB.Y < th || rB.Y < th || uB.Y < th || dB.Y < th) && uniform.OutlineMask.[5].X > 0.25f then col <- uniform.CoverageColors.[5]
            if cB.Z > th && (lB.Z < th || rB.Z < th || uB.Z < th || dB.Z < th) && uniform.OutlineMask.[6].X > 0.25f then col <- uniform.CoverageColors.[6]
            if cB.W > th && (lB.W < th || rB.W < th || uB.W < th || dB.W < th) && uniform.OutlineMask.[7].X > 0.25f then col <- uniform.CoverageColors.[7]
            if col.W < 0.5f && halo then col <- V4f(0.161f, 0.145f, 0.141f, 1.0f)
            return col
        }
