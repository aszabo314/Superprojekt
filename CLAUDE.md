# Superprojekt — assistant notes

A project scaffold for browser-based 3D inspection of textured mesh datasets. It holds the rendering pipeline, the client/server plumbing and the UI primitives of a minimal viewer; there is no application logic and no dataset.

- **Superserver** — ASP.NET Core + Giraffe. Serves mesh data, runs the spatial queries (Embree BVH), hosts the WASM client. Dev: `http://localhost:8002`.
- **Superprojekt** — Blazor WASM client. Aardvark.Dom Elm-style architecture, WebGL2 rendering. Thin client; heavy compute goes to the server.

`README.md` says what the scaffold contains, how to run it and how a dataset is laid out. This file holds the **rules and pitfalls**; behaviour is documented by the code.

## Style

- Light theme, high contrast, print-appropriate. GUI readable to a non-expert at first glance.
- Concise code, no unnecessary abstractions, no premature helpers.
- **Colour families are disjoint.** Scalar gradients fill areas: red/blue is the diverging difference ramp, red→yellow→green the quality ramps (incidence, shape), blue→red the range ramp; pale grey = no data. Mesh identity = distinct vivid hues (`Primitives.meshPalette`, chosen clear of the diverging ramp's ends and near-white centre), carried on thin marks only — swatches, outlines, footprint contours. Never give new UI a colour from another family.
- **3D marks are duplex**: white core + near-black ink outline (`LineGlyphs.duplex`, ink = `Primitives.markInk`), readable on light and dark texture alike. Single-stroke white is the convention for an uncommitted preview.

## Comment discipline

A comment must say something the reader cannot get from the code under it; otherwise it is forbidden. Never write restatements (fix the name instead), references to specs/phases/tickets (they are dead on arrival), or absence notes (code never documents what it doesn't contain).

A comment exists only because the code is genuinely **non-obvious** (a trick, invariant, unit, coordinate frame), is shaped by an **external library constraint** (name it, so nobody "simplifies" it back), or is **performance-shaped** (say what the shape buys). Keep it as short as possible: the constraint or invariant, nothing else.

## State rules (Elm-style)

- One `[<ModelType>]` `Model` (Model.fs); Adaptify generates the `.g.fs` files. **Never edit `.g.fs` by hand** — run `./adaptify.sh` / `adaptify.cmd` after editing a model file.
- One `Message` union (Messages.fs), one reducer (`Update.update`), one view function (`View.view`). The view never mutates state except through `env.Emit`.
- Debounce and generation state (cancellation sources, counters, timers) lives at module level in `UpdateHelpers`, never in the model. `showToast` is the template.
- Server traffic starts from `ServerActions` (UpdateHelpers.fs) or from a view-side event handler, and lands as a message.
- Purely presentational, non-persistent layout state stays in the DOM (the tile strip's width is a CSS variable written by its drag handle), not in the model.

### What the scaffold's state does

- **Dataset load** (`ServerActions.init` → `loadDataset`): the dataset list → `DatasetsLoaded`; then `SetActiveDataset` followed by three fetches in this order — centroids (`CentroidsLoaded` sets `MeshNames`/`MeshOrder`/`CommonCentroid` and resets the per-dataset state), sensors, bboxes (`SceneBoundsLoaded`, the last step, rests the camera on the first mesh's sensor). Mesh geometry is fetched by the scene graph itself (`MeshView.loadMeshAsync`), which reports each completion as `LoadFinished`; when every mesh is in, the reducer appends the hidden `#loading-done` element that the shader precompile script waits for.
- Meshes are keyed `"<dataset>/<mesh>"` everywhere on the client; `Primitives.meshFolder` strips the dataset for display. Mesh names are never shortened.
- **`MeshVisibility.shown` (Model.fs) is the single shown/clickable rule**: not hidden (`HiddenMeshes`) and matching the effective isolation. `MeshVisibility.effectiveIsolate`: the tile hover preview **replaces** the clicked lock (`TileIsolateHover` over `TileIsolate`) — intersecting the two would show nothing. Every consumer (the render's `MeshActive`, the raycast candidate set) goes through it; don't special-case visibility anywhere else.
- Hidden ≠ isolated-away: a hidden mesh is gone from the main view (surface, outline G-buffer and coverage pass are `Sg.Active`-gated, so it neither ghosts nor occludes lines); a mesh outside the isolation stays as a ghost, darkened by `IsoDim`. The tiles ignore both.
- **`Model.MeshPoses`** is the per-mesh rigid pose slot (render space, absent = as loaded), written by `SetMeshPose`. Nothing in the scaffold sets it; everything already honours it (rendering, tiles, outline passes, the raycast un-posing, the sensor origin of the heatmaps).
- **Camera rule**: no GUI interaction moves the main 3D camera without an explicit user prompt (double-click fly-to). The one automatic move is the rest pose on dataset load.

## Render pipeline

One forward pass into the main framebuffer. `passZero`: meshes (custom α + α-gated depth). `passOne`: coordinate cross, axis labels, the orbit-centre cue, overlay lines (`DepthTest.None`). `passTwo` is the deterministic layer above `passOne` (within one pass the order is arbitrary) — use it for a core that must sit over its own outline copies. The main frustum is near 1 cm / far 1000 m METRIC (× `DatasetScale`), fov 90°, set in View.fs; anything that projects into the main view from the DOM side must use the same frustum. Offscreen: the image-space outline G-buffer and the footprint coverage MRT. The tiles are their own render controls.

### `MeshShader.shade`

The contracts:

- **α-gated depth**: fragments with α ≥ 0.99 write their natural window depth; ghost fragments write 1.0 (far), so ghosts never occlude and pixel picks fall through them.
- **Solid / ghost / invisible** is decided per fragment from `MeshActive` × the ghost floor (`GhostOpacity`; floor 0 ⇒ ghost fragments are *discarded*) × the region mask × the solidity gates. The false-colour painters only touch **above-ghost** fragments; `IsoDim` veil fragments are excluded from `aboveGhost`.
- **Ghost colour is uniform**: the solid per-mesh palette colour regardless of rendering mode — except under `ColorIsolate`, which whitens the ghost too.
- **Two gates share the solidity slot; `VertexGate` wins over `OverlapGate`.**
- **Near/far cuts** discard beyond a camera-forward plane and paint a flat-ink intersection band; the outline G-buffer applies the same cuts.
- **Every user of `MeshShader.shade` must bind every uniform and vertex attribute it reads.** `MeshView.shadeScope` is the one place that binds everything not per-mesh or per-view; the main view (`buildScene`) and the tiles (`buildPaneScene`) both go through it.

What is live in the scaffold, and what is compiled in but bound to its off value in `shadeScope` / `meshSurface`:

| Technique | Inputs | State in the scaffold |
| --- | --- | --- |
| Base look | `RenderingMode` 0 textured / 1 palette-shaded / 2 slope colour, `ShadingStrength`, `SlopeThreshold` (sin of the angle) | live (⚙ settings) |
| Ghost floor | `GhostOpacity` (0 = discard inactive meshes) | live |
| Isolation scrim | `IsoDim` | live (tile isolation) |
| Near / far cut | `CutFwd`, `CutDist`, `CutBand`, `FarCutDist`, `FarCutBand` (`MeshView.nearCutUniforms` / `farCutUniforms`) | live (top bar) |
| Intrinsic heatmaps | `HeatmapMode` 1 incidence / 2 range / 3 shape, `SensorOrigin`, `RangeMax`, `ShapeThreshold`, attribute `ShapeQ` | live (▦ mesh menu) |
| Signed scalar map | attribute `SurfaceDist` (per vertex, served vertex order), `DistanceEncoding` = 1, `DistScale` (positive end), `DistLoNeg` (\|negative end\|), `DiffIsoStep` | off — attribute bound to a zero buffer |
| Plain base | `PlainBase` = 1: near-white base under a painter | off |
| Colour isolation | `ColorIsolate` = 1: nothing on the mesh carries colour | off |
| Region mask | `Regions` (cx,cy,cz,r in render space, cap 32), `RegionCount`, `RegionMask` ≠ 0: solid only inside a sphere | off |
| Sphere band | `SphereBand` (cx,cy,cz,r), W ≤ 0 = off: white sphere∩surface line, no geometry | off |
| Clip planes | `ClipPlaneCount`, `ClipPlane0/1` (render-space plane equations) | off |
| Per-vertex gate | attribute `GateDist`, `VertexGate` = 1, `GateRadius`: solid where `GateDist ≤ GateRadius` | off — zero buffer |
| Screen-space overlap gate | `OverlapGate` = 1, `OverlapSelA0/A1/B0/B1` channel selectors, `Coverage0/1` samplers: solid where two meshes' footprints overlap on screen | off (the main view binds the coverage textures; the tiles bind a dummy) |
| Dissolve | `MeshFade` < 1: dithered discard, never alpha — survivors stay opaque | off (1) |

To drive one: replace its constant in `shadeScope` with an aval (or override the uniform on an inner node — inner scopes win), and for a per-vertex technique bind a real buffer in `meshSurface` in the mesh's served vertex order. Scalar-map sentinels: 1e30 paints pale grey (no data), 3e30 keeps the base colour.

### Colour ramps

- The diverging map is asymmetric piecewise Coolwarm (Colorcet CET-D01): zero = near-white #EDE7EA (grey is reserved for no-data, never 0), each sign normalized by its own end with a t^0.6 near-zero boost. `Primitives.Diff.colorSignedV3` (CPU: legends, charts) is mirrored in `MeshShader.shade` — **keep the two in sync**.
- The scalar map carries value isolines every `DiffIsoStep` (`Primitives.Diff.isoStep` picks a nice 1/2/5 step ≈ span/8, so 0 is always a contour), suppressed where the colour clamps. `ddx`/`ddy` exist in FShade, `fwidth` does NOT.
- Intrinsic heatmaps: **Range** normalizes by the one all-mesh end `MeshView.rangeMaxWorld`, so colours compare across meshes; **Incidence** uses the screen-derivative normal sign-oriented by the vertex normal, clamped at 0 — never `abs` (away-facing = never scanned = worst); **Shape** discards below `ShapeThreshold`.
- The legend (`GuiOverlays.colorLegend`) shows while any mesh paints the Range heatmap; its JS renderer takes any ramp (title, range, colour stops, ticks).

### `Sg.DepthMask` is forbidden

Buggy in this Aardvark/Aardworx WebGL build — it silently breaks the depth pipeline. Steer ordering with `Sg.DepthTest` + `Sg.Pass` alone; lines and text therefore all write depth. Leave the in-code reminders in `LineShader.fs` / `SceneGraph.fs`.

### Image-space outline pass (`OutlineView.fs`)

MRT G-buffer (world-Z band parity + mesh id + window depth → target0, palette colour + coverage → target1) → fullscreen edge detect painting silhouettes + elevation isolines. Keep these choices:

- The depth edge is the **second difference** `|l + r − 2c|`: window depth is linear in screen space across a planar primitive, so it is ~0 on any smooth slope and spikes only at a real break. A first difference lights up every grazing surface.
- `OutlineWidthPx` samples the depth break at ±width texels while the parity edge stays ±1 — silhouettes thicken, isolines don't.
- target0 is `Rgba8`; depth is packed hi (.w) / lo (.z) as 16-bit fixed point and the edge detect reads the HI byte alone, so an `OutlineThreshold` below that quantization floor (1 LSB ≈ 0.004) produces false bands.
- The isoline signal is band **parity** (`floor(wp.Z / ContourSpacing) mod 2`), a pure function of world Z — contours stay welded to world-Z planes and don't crawl with the camera. `ContourSpacing` is camera-adaptive (~24 contours across the view) but SNAPPED to a 1/2/5 metre step; `IsolineBands` sets the densest allowed spacing.
- Per-mesh **footprint contours** need the second, occlusion-free pass: an additive coverage MRT (one channel per mesh, 2×Rgba8, no depth — cap 8 meshes) + the `OutlineCoverageEdge` composite. The depth-tested G-buffer can only outline the visible union — never remove the coverage pass in favour of it. The MRT renders once per frame (`OutlineView.coverageOffscreen`) and is shared with the mesh pass's `Coverage0/1` samplers.
- The G-buffer writes a mesh id (`MeshId` = (index+1)/255) and the composites gate lines through slot arrays indexed by display index: `OutlineMask` (`.X` = 1 silhouette + isolines, 0.5 silhouette only, 0 none — the scaffold passes `MeshView.lineMaskAll`) and `CoverageColors`.

### 3D marks (`LineShader.fs`)

- `Lines.render` — alpha-blended, pixel-constant-width segments `(p0, p1, colour, widthPx)[]` in render space. `Lines.renderWith dim` adds the `MarkDim` uniform fade.
- `GlyphLines.renderWorld` / `renderCam` — segment glyphs around a centre, sized in the vertex shader (`h = clamp(GlyphMinR, GlyphMaxR, GlyphFrac·eyeDist) × GlyphScale`), in world axes or in the camera plane.
- `Discs.render` — flat camera-facing dots, screen-constant with a metric clamp, per-slot alpha array.
- `LineGlyphs` — CPU builders into a segment list: `duplex`, rings, dashed rings, wire sphere, cross, box outline.

`GlyphLines` and `Discs` have no consumer in the scaffold; their shaders compile on first use.

## Picking

- `Sg.OnTap` / `OnDoubleTap` / `OnPointerMove` **fire on background misses too** — every handler that builds state from the hit must gate: `if e.Location.Depth < 0.9999 then Some e.WorldPosition else None`.
- Ghost fragments leave depth at 1.0, so the GPU pick cannot land on them. Anything needing a point on a possibly-ghosted surface keeps the GPU pick as the fast path and falls back to a server raycast (`View.resolvePick` → `raycastNearestNamed`) — un-apply the mesh's pose before the query, re-apply it to the hit. Hover-driven raycasts must be throttled (~60–80 ms) and generation-guarded.
- **Every node without `Sg.NoEvents` writes the GPU pick buffer.** Overlay/composite geometry — especially fullscreen quads — must set `Sg.NoEvents` or it hijacks every pick.
- **Sg pointer events do NOT fire reliably in secondary render controls** (the tiles) — use Dom pointer handlers (`GuiPanes.cam2dAtts`) + a server raycast.

## Coordinate systems

Three spaces, two transforms. Every boundary crossing goes through a named helper, never bare `* scale` / `± centroid` arithmetic.

- **Mesh / server frame**: stored OBJ coordinates `+ meshCentroid`. **Every `/api/query/*` coordinate, in and out, is in this frame**; the server subtracts the centroid itself.
- **Metric world**: the app's canonical world (metres) — the cursor readout, sensor positions, bounds. Equal to a mesh's server frame exactly at the as-loaded pose.
- **Render space**: centroid-recentred, dataset-scaled, then posed — what the GPU and cameras use.

1. **Dataset transform** — a similarity (uniform scale + translation, no rotation), fixed per dataset; the only place `DatasetScale` and `CommonCentroid` enter. Cross it with `RenderSpace.ofWorld` / `toWorld` (points) and `RenderSpace.length` (lengths).
2. **Pose transform** — a rigid per-mesh pose (`Model.MeshPoses`, render space). Render form: `ModelTransforms.poseRender` / `MeshView.meshPose` (the memoized aval); metric-world form: `ModelTransforms.poseWorld` / `MeshView.poseWorld`. `RigidTransform.worldToRender` / `renderToWorld` conjugate between the two. **`poseWorld.Backward` maps metric world → the mesh's server frame; `.Forward` maps back.**

Rules: server queries convert in with `poseWorld.Backward` and out with `.Forward`. Scene-graph geometry is render space — convert at the boundary. Directions need only the rotation (`TransformDir`). `MeshView.meshTrafo` is the one place a mesh's full render trafo is composed.

**`DatasetScales`** (`Model.initial`, keyed by dataset name, default 1) shrinks a dataset in render space; one spanning more than the 1000 m far plane, or kilometres of float32 range, needs an entry.

**Sensors**: each mesh's OBJ origin is taken as its scan-sensor station and `*centroid.txt` records that origin's world coordinate. A re-centred export loses this, so an optional `*sensor.txt` records the measured station (`/api/datasets/{dataset}/sensors` → `Model.DatasetSensors`; absence is meaningful). `ModelTransforms.sensorWorld` / `sensorRender` = the measured station else the centroid; the dataset-load camera rests there. The shader's heatmap origin (`SensorOrigin`) and the coordinate cross use the mesh origin directly.

## Adaptive performance (critical)

In the scene graph, **never depend on an entire record when you only need some fields**. The model replaces whole records on every update, so an `AVal.map` over a full record fires on *any* field change. Project individual fields into separate `aval`s early and build the dependency graph from those:

```fsharp
// BAD — rebuilds on ANY change of the record
let geo = itemVal |> AVal.map (fun i -> ... i.Outline ... i.Radius ...)
// GOOD — only when the outline or radius actually change
let outlineVal = itemVal |> AVal.map (fun i -> i.Outline)
let radiusVal  = itemVal |> AVal.map (fun i -> i.Radius)
let geo = (outlineVal, radiusVal) ||> AVal.map2 (fun o r -> ...)
```

Rebuilding an `AList` of sg nodes destroys and recreates GPU resources, therefore:

- **Split structure from placement.** Static sg node lists from slowly-changing data; adaptive `Sg.Trafo` for fast-changing placement.
- **Push adaptivity down.** A parent `AList.ofAVal` rebuilding all children is expensive; an `AVal`-driven `Sg.Trafo` per stable child is cheap.
- **No in-place-updating lists via `AVal.map (… IndexList.ofList) |> AList.ofAVal`** — fresh `Index` keys every recompute diff as remove-all + add-all. Use `AMap.map (project to the row's inputs) |> AMap.toASet |> ASet.sortBy key |> AList.map row`. Small, rarely-changing lists (the dataset buttons) may use the simple form.
- **Never create a transient `aval` inside another aval's compute and read it** (`AVal.custom (fun t -> … (makeSomeAval args).GetValue t …)`, or `AVal.force` of a fresh aval): the dependency edge can drop and the outer aval silently freezes after one evaluation. Inline the inner computation or bind the inner aval once outside. Reading a *stable* aval via `.GetValue t` is fine.
- **Screen-constant marks size in the vertex shader** (`GlyphLines`, `Discs`) — a camera move costs uniforms, never a re-tessellation. Extend those rather than adding a CPU per-frame rebuild.

Patterns to maintain:

- **Reducer guards before allocation.** The reducer runs on EVERY message, including per-frame `Rendered` and per-mousemove pointer messages: cheap guards first, list building only after. Never let a per-message path scale with session content before its guard. Return the same model instance when nothing changed (`SetTileIsolateHover`).
- **Fades are uniforms, never vertex data**: dims ride the `MarkDim` uniform, presence is `Sg.Active`, many-marks nodes carry a slot attribute + a slot array (`DiscAlpha`). A hover transient must not re-upload buffers.
- **`AVal.bind`-gate hidden UI.** `showWhen` only toggles CSS — the subtree stays live. Payload-heavy content behind a closed state gates its data avals on the open flag (the legend, the camera readout).
- **JS bridges re-parse only changed attributes** (`Primitives.observedRender`); large payloads carry no derivable redundancy.
- **`JsonDocument` is pooled — always dispose** (`Query.post`'s parser callback or a local `use doc`); parsers fully materialise.
- **Module caches have owners**: `MeshView.meshes` and the pose-aval cache are dataset-scoped (evicted in `loadMeshAsync`). Debounces use a tokenless `Task.Delay` + an `IsCancellationRequested` check — cancellation exceptions are expensive on Mono WASM.
- **Event handlers force only stable avals** (`MeshView.meshPose` is memoized per mesh for this; cmap/clist via `.Content`). Never build a transient adaptive object inside an event callback.

## Server

- The server is stateless per request; `MeshCache` holds each loaded mesh (parsed arrays + Embree scene + triangle BbTree) lazily and permanently — a changed mesh file needs a restart. `bboxesHandler` warms the cache for a whole dataset in parallel at dataset load.
- All query coordinates are absolute world space (`localPos = worldPos − meshCentroid`). A query involving a posed mesh carries the pose explicitly or the client un-poses first — the server knows nothing about client-side poses.
- `QueryHandlers.tryQuery` is the one error shell: malformed body → 400, missing dataset/mesh → 404, anything else → 500. Wrap every new query handler in it.
- For queries that scale with mesh size × sample density: batch instead of issuing per-item requests, fan independent fetches out with `Async.Parallel` on the client, parallelise the inner loop on the server (`Parallel.For`; Embree `Scene.Intersect` is thread-safe), cap density rather than grow linearly, and debounce user-driven triggers with a generation counter — at most one fetch in flight per invalidation.
- Endpoints without consumers get deleted; don't add one without a consumer.

## Client compile order (`Superprojekt.fsproj`)

```
MeshData.fs            mesh fetch/parse, ApiConfig, shared Http.client
Query.fs               server query wrappers (Async)
CameraModel.fs / .g.fs OrbitState [<ModelType>]
OrbitController.fs     orbit camera + messages (project file, NOT the Aardvark library one)
Model.fs / .g.fs       Model, RenderSpace, RigidTransform, MeshVisibility, ModelTransforms
LineShader.fs          flat colour + pixel-constant 3D lines, Discs, GlyphLines, LineGlyphs
Primitives.fs          widgets, showWhen, observedRender, palettes, Diff colormap, meshFolder
Messages.fs            Message DU
UpdateHelpers.fs       ServerActions + module-level debounce state
Update.fs              the reducer
MeshShaders.fs         RenderPass + MeshShader + outline/coverage shaders
MeshView.fs            LoadedMesh, mesh loading, pose helpers, buildScene / buildPaneScene, offscreen nodes
OutlineView.fs         offscreen image-space outline/coverage passes
SceneGraph.fs          scene composition + coordinate cross + labels + orbit cue
GuiPanes.fs            tile strip (top-down tiles, isolation)
GuiTopBar.fs           top bar (cut sliders, cursor readout, mesh menu, settings)
GuiOverlays.fs         toast, empty-state hint, scale bar, legend, orientation indicator
View.fs                view function, pick routing, keys + App module
ShaderCache.fs / Program.fs
```

## Server compile order (`Superserver.fsproj`)

```
MeshLoader.fs        dataset discovery, OBJ parse, centroid/sensor files, atlas paths
MeshCache.fs         Embree scene + BbTree cache (lazy, permanent)
QueryHandlers.fs     query DTOs, the error shell, ray + closest handlers
Handlers.fs          dataset/mesh handlers, routing
Program.fs           ASP.NET startup
```

## API endpoints

```
GET  /api/datasets                              → string[]
GET  /api/datasets/default                      → string (data/default.txt, fallback = first, "" when empty)
GET  /api/datasets/{dataset}/centroids          → { meshName: [x,y,z] }
GET  /api/datasets/{dataset}/sensors            → { meshName: [x,y,z] }   measured stations only
GET  /api/datasets/{dataset}/bboxes             → { meshName: { min, max } }   warms the mesh cache
GET  /api/datasets/{dataset}/mesh/{name}/{i}    → binary mesh
GET  /api/datasets/{dataset}/mesh/{name}/{i}/atlas → JPEG (404 = no atlas; the client keeps its placeholder)
POST /api/query/ray                             → { hit, t, point, triangleId }   name = "dataset/mesh"
POST /api/query/closest                         → { found, point, distanceSquared, triangleId }
```

The binary mesh: `"MESH"`, vertex count, index count (int32), centroid (3 × float64), then positions (V3f), uvs (V2f), normals (V3f), indices (int32) — `Handlers.meshHandler` ⇄ `MeshData.decode`, keep the two in sync.

## Build notes

- Client: `Microsoft.NET.Sdk.BlazorWebAssembly`, `net8.0`, `WasmBuildNative=true`, `LocalAdaptify=true`; a PostBuild target runs `fshadeaot` (the path is quoted — the repo may live in a folder with spaces). Quick type-check: build with `-p:WasmBuildNative=false` (~30 s).
- Server: `Microsoft.NET.Sdk.Web`, `net8.0`; references the client project for static hosting, so building or publishing the server builds the client. Dev port 8002 (launchSettings).
- Packages come through Paket; a fresh clone needs `dotnet tool restore` and `dotnet paket restore` before the first build.
- `precompileShaders.cmd`/`.sh` regenerate `ShaderCache.fs` (puppeteer drives a server on :5432; `src/Superserver/precompile.js` waits for `#loading-done`, so the data folder must hold a dataset). `Program.fs` seeds the browser's localStorage from it once per assembly version; `?nocache=true` clears it.
- Docker: one image, the server hosts the client on port 8080.
- **Distributable** (`tools/publish-bundle.sh` → `-p:Bundle=true`, defines `BUNDLE`): a single-file self-extracting exe with every dataset under `data/`. The `BundleStaticWebAssets` target grafts the client's static web assets into the bundle — the SDK computes them only after the bundle is sealed, so don't remove it. Under `BUNDLE`, Program.fs sets the content root to `AppContext.BaseDirectory` (the extraction dir; a double-click cwd is arbitrary) and binds fixed port 5055 — localStorage is origin-scoped, so a stable port keeps the shader cache across relaunches.

## F# pitfalls

- **Deleting a DU case turns its remaining patterns into catch-alls.** `function DeletedCase -> true | _ -> false` still compiles — the name becomes a *variable pattern* matching everything (only warning FS0049 betrays it). After removing a case, grep for its name and check the build for FS0049/FS0025/FS0026.
- **`Trafo3d` is a struct** — `obj.ReferenceEquals` on boxed values is always false. Use value equality for memoization/identity tests.
- **Aardvark `a * b` applies a first** — the opposite of textbook matrix notation. Sanity-check any new composition with a translation-only case.
- `Error`/`Ok` are shadowed by Aardvark.Base — qualify `Result.Ok`/`Result.Error` in client code.
- `HashSet` resolves to the adaptive one only when `FSharp.Data.Adaptive` is opened *after* `Aardvark.Base` (see the top of Model.fs).

## Aardvark.Dom gotchas

- `Attribute("for", "...")` on `<label>` is silently dropped — nest `<input>` inside `<label>`.
- `Attribute("checked", "")` is dropped — use `Attribute("checked", "checked")`.
- **Attributes are applied in no fixed order.** A range input sanitises its value against min/max/step when assigned, so a value landing before its step sticks at a wrong thumb position — `Primitives.inlineSlider` routes the value through `data-v` and re-applies it after every attribute change.
- CSS `~` sibling combinator breaks (Aardvark inserts wrapper nodes) — use `:has()` on a known ancestor.
- `RenderControlInfo` and `TraversalState` both have `.Runtime` — annotate `(info : Aardvark.Dom.RenderControlInfo)` when ambiguous.
- `yield!` is not supported in the CE builders — use OnBoot JS with MutationObserver for dynamic SVG/canvas (`observedRender`). CE ambiguity errors (FS0792) around `AList`/`aval` expressions in `div { }` are fixed by binding the expression to a `let` first.
- **OnBoot may run before a later-sibling node is mounted.** Look siblings up lazily inside the handler; boot-time capture is only safe for ancestors (`closest(...)`).
- **A render control must never be `display: none`** — a collapsed control loses its viewport. Hide one with `visibility: hidden` and gate its scene with `Sg.Active`. (The tile strip may use `.hidden` only because it is hidden exactly while it has no tiles.)
- `AVal.map4` does not exist — combine `AVal.map2`/`AVal.map3`.
- `Dom.Style` for renderControl, `Style` for HTML elements. `Css.Custom` does not exist — use CSS classes.
- **`RenderControl.ViewportSize` is framebuffer pixels; `ClientSize` is CSS pixels.** Anything mixing with DOM coordinates (overlay placement, cursor → NDC) must use CSS px or it breaks on hi-dpi. ClientSize is `V2i.II` until the first DOM event; fall back to ViewportSize until then.
- `Sg.OnPointerDown(bool, handler)` — the bool is capture-vs-bubble **phase**, not pointer capture. For drags call `e.Context.SetPointerCapture(e.Target, e.PointerId)` in down and release in up.
- `Dom.OnPointerDown((...), pointerCapture = true)` — browser-level pointer capture; use it on canvas drags.
- Framework wheel listeners are passive — a wheel handler that must suppress scrolling needs its own non-passive `preventDefault` listener (see `GuiPanes.meshTile`).
- **FShade shaders must be float32-only.** `float`, `Constant.Pi`, `V3d`/`V2d` and `member _ : float` uniforms emit GLSL `double`, which WebGL2 rejects at runtime. Use `3.1415927f`, `V3f`/`V2f`, `: float32` uniforms, bind `1.0f` not `1.0`.
- **FShade shader bodies must be lambda-free** — a local `let f x = …` inside a `fragment`/`vertex` body reads as an unsupported lambda; inline it.
- **`dotnet build` and `fshadeaot` catch neither shader pitfall** — only the in-browser compile does, so always verify shader changes in a browser.

## CSS

- `'Inter'`/`'Segoe UI'`, accent `#1a56db`, body bg `#f4f6f8`, panel bg `#ffffff`, text `#0f172a`; the top-bar popovers are the one dark surface (`#0f172a`).
- All styles in `wwwroot/style.css`; no inline styles except model-dependent ones (positions, data-driven colours, cursor).
- Conditional visibility uses `Primitives.showWhen` → `.hidden` (`display: none !important`), not inline display styles.
- Toggle-active states: `.tb-btn-active` (top bar), `.cbb-btn-active` (button bars), `.active` on `.tb-gear-btn`.
- Mesh identity in HTML is always swatch · number · folder name: `.mesh-sw`, `.mesh-num`, `.mesh-name`.
- Layout variables: `--tilesw` (the tile strip's width, written on `<html>` by its resize handle).

## Extending the scaffold

- **New state + interaction**: field in `Model.fs` (+ `Model.initial`) → run adaptify → case in `Messages.fs` → case in `Update.update` → read the adaptive field in the view / scene graph. Reset per-dataset state in `SetActiveDataset` / `CentroidsLoaded`.
- **New server query**: DTO + handler under `tryQuery` in `QueryHandlers.fs` → route in `Handlers.fs` → wrapper in `Query.fs` (through `post`) → convert coordinates with `poseWorld.Backward` / `.Forward` at the call site → land the result as a message, guarded by a generation counter if the trigger can repeat.
- **New per-vertex field on the meshes**: fetch it per mesh in served vertex order, keep the buffer in the model (reference-stable between fetches), bind it in `meshSurface` in place of the zero buffer and switch the technique's uniforms on in `shadeScope`.
- **New 3D mark**: build segments or glyphs in render space, render through `Lines` / `GlyphLines` / `Discs`, set `Sg.Pass` + `Sg.DepthTest` explicitly, and add the node to `SceneGraph.build`.
- **New overlay widget**: a function in `GuiOverlays.fs` mounted in `View.view`, styles in `style.css`; anything cancellable joins the one `Esc` handler in `View.view` instead of adding its own key.
