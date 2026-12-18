# Light demonstrator — assistant notes

A throwaway lighting-design demonstrator (shadow explanation, cost of upkeep, edit prediction, scenarios) on a synthetic scene of axis-aligned boxes, built on the Superprojekt scaffold.

- **Lightsim** — plain F# library, `net8.0`, no packages. All numeric logic, state functions, JSON, presets, self-test.
- **Superserver** — ASP.NET Core + Giraffe. Runs the heavy Lightsim functions behind HTTP endpoints, hosts the WASM client, runs the self-test from the command line, stores save files and logs. Dev: `http://localhost:8002`.
- **Superprojekt** — Blazor WASM client. Aardvark.Dom Elm-style architecture, WebGL2 rendering. Owns the scene state; computes only what is a linear combination of the stored columns.

## Prototype

- `docs/META-PROMPT.md` — the process of the autonomous build: order of work, autonomy, stopping, logging.
- `docs/SPEC.md` — what to build: behaviour, formulas, data, preset scenes, tests.
- `docs/BINDINGS.md` — how the SPEC maps onto this scaffold: architecture, names, endpoints, amendments.
- `WORKLOG.md` — progress, assumptions, deviations, open problems, the last test outputs.
- **Client code calls only the Lightsim modules marked "yes" in BINDINGS section 3.3** (`Types`, `Catalog`, `Emission`, `Layout`, `Fields`, `Region`, `Display`, `Edit`, `Pick`, `Json`, `Presets`, `Panels`; of `Sim` only `Columns` and the wire codec; of `Suggest` only list 2 and apply). `Rays`, `Bounce`, `Attribution`, `Optimizer`, `SelfTest` are server-only.
- **BINDINGS overrides the colour family rule below**: data colours come from the SPEC (colour maps, cause classes, target status, zone colours, light type colours), and the 35 % zone blend on texels is allowed.

| Purpose | Command |
| --- | --- |
| Build shared library and server | `dotnet build src/Superserver` |
| Type check of the client, about 30 s | `dotnet build src/Superprojekt/Superprojekt.fsproj -p:WasmBuildNative=false` |
| Regenerate adaptive model code after editing a model file | `./adaptify.sh` or `adaptify.cmd` |
| Self-test | `dotnet run --project src/Superserver -- --selftest` |
| Run the application | `dotnet run --project src/Superserver`, then `http://localhost:8002` |
| Browser smoke test, server running | `node tools/smoke.js` (once: `npm install` in `tools/`; on macOS the browser runs with `--use-angle=gl`, `SMOKE_ANGLE` overrides) |
| Browser smoke test, starts and stops the built server itself | `sh tools/smoke-run.sh [case ...]` |
| Run a message script after load (`UpdateHelpers.Script`: `edit1`, `paint1`, `previewSB1`, `optimize1`, `applyFirst`, `scen1`), marker `#script-done` | `http://localhost:8002/?preset=office&script=edit1` |
| Scene JSON of a preset | `dotnet run --project src/Superserver -- --dump-preset office` |
| Occluder shares of the server against the library, server running | `dotnet run --no-build --project src/Superserver -- --check-explain [url]` |

## Style

- Light theme, high contrast, print-appropriate. GUI readable to a non-expert at first glance.
- Concise code, no unnecessary abstractions, no premature helpers.
- **3D marks are duplex**: white core + near-black ink outline (`LineGlyphs.duplex`, ink = `LineGlyphs.ink`), readable on light and dark surfaces alike. Single-stroke white is the convention for an uncommitted preview.

## Comment discipline

A comment must say something the reader cannot get from the code under it; otherwise it is forbidden. Never write restatements (fix the name instead), references to specs/phases/tickets (they are dead on arrival), or absence notes (code never documents what it doesn't contain).

A comment exists only because the code is genuinely **non-obvious** (a trick, invariant, unit, coordinate frame), is shaped by an **external library constraint** (name it, so nobody "simplifies" it back), or is **performance-shaped** (say what the shape buys). Keep it as short as possible: the constraint or invariant, nothing else.

## State rules (Elm-style)

- One `[<ModelType>]` `Model` (Model.fs); Adaptify generates the `.g.fs` files. **Never edit `.g.fs` by hand** — run `./adaptify.sh` / `adaptify.cmd` after editing a model file.
- One `Message` union (Messages.fs), one reducer (`Update.update`), one view function (`View.view`). The view never mutates state except through `env.Emit`.
- Debounce and generation state (counters, timers) lives at module level in `UpdateHelpers`, never in the model. `showToast` is the template for a delay, `Latest` for a request of which only the last answer counts (`jointMap`, `previewColumns`, `reference`).
- Server traffic starts from `UpdateHelpers` or from a view-side event handler, and lands as a message.
- Purely presentational, non-persistent layout state stays in the DOM, not in the model.
- **Derived data has one place**: `Derive.refresh old new` runs after every message that changed the model and recomputes only the stages whose inputs changed (reference comparisons). Refresh order: `simStage` (columns alignment → fields → status → colours → markers → hover → region → Explain) → `previewStage` → `costStage` → `suggestStage` → `scenarioStage` → `overlayStage` → `propsStage`. Its cache is the non-adaptive `Model.Derived`. A new derived value gets a stage there, not an `aval` in the view.
- `Scene` is the source of truth and may be ahead of `Sim` (columns request in flight); nothing derived is recomputed until `SimGeoKey` matches the scene again.
- GUI code reads the small mirrored fields (`ViewSettings`, `Legend`, `StatusVM`, `Hover`), never the whole `Scene`.
- **Every scene change is an `EditOp` applied through `Edit.fs`**: `Commit op` is one undo step; `Live op` changes the scene without one and `CommitLive` / `ToolUp` close the step (`Model.Pending` holds the scene before the drag). View settings go through `viewEdit` and never enter the history.
- **Nobody requests columns by hand.** `UpdateHelpers.Columns.sync` runs in `Update.update` after every message that changed lights, boxes or the room and after every response; it compares the scene with `Model.ColLights` (the light each held column set was computed for) and asks for all columns or for single lights. Only preset load, undo and redo call `Columns.requestAll` themselves. Geometry is compared by `Sim.geometryKey`, so a new box record with the same footprint (a zone on a face) stays local.
- **Occluder shares, list 1 and joint maps are requested in `Update.update`, never from a handler**: `Explain.request` while a tab reads the answer (Explain; Suggestions with a region) and lights, boxes, room, zones, paint or the region changed (at most one request per 80 ms, the last region wins); `requestJointMap` when V8 shows a selected box. An answer of other inputs is dropped at once, so a panel shows "computing" instead of numbers of another region. `Requests` counts what is in flight for `#script-done`.
- **List 1 is asked for only for a region at rest in a committed scene** (`suggestions: true`): not during a probe drag (`DragRegion`, `Model.RegionDrag`) and not during a live edit (`Model.Pending`); when either ends, the request goes out once more with the list and the shares on screen stay.
- **Rows of the Suggestions tab are addressed by (list, index)**: the reducer looks the suggestion up in `SuggestList1` (server answer) or `SuggestList2` (local, `Derive.suggestStage`) and applies it as `Commit (Suggested g)` — one undo step, and `Columns.sync` picks the request for that kind of edit.
- **A region is `Model.Region`; `None` means the deficit region.** A region that resolves to no texel after a recompute (its box moved or is gone, another preset) is dropped in `Update.update`.
- **A preview is a second scene with its own columns** (`Model.Preview`), never a scene change: `Derive.shown` picks what the viewport shows, the Explain and Suggestions panels keep the numbers of the scene (`Preview.Base`, read through `Derive.sceneData`), and every message that would change the scene is refused while it is set. `Preview.Apply` is the previewed edit through `Edit.fs`; `ApplyPreview` commits it as one undo step and adopts the preview's columns. The preview block sits above the tabs, so a preview can be ended from any tab.
- **One optimizer request at a time** (`UpdateHelpers.requestOptimize`; `Model.Optimizing` disables the buttons that start one). The answer is compared with the scene it was asked for and dropped if that changed; the levels are applied as one `Commit (SetDimmings …)`, which needs no columns. Zone costs and the result line describe one scene: `Update.update` drops them when the scene content changes.
- **`Script.poll` runs after every message, not per frame**: an answer that changes only the DOM causes no frame. A script is a list of stages; a stage is dispatched once columns and requests are idle, and `#script-done` appears when they are idle after the last one.
- **A scenario is a stored `SceneState` with its summary** (`Model.Scenarios`, ids `S` + `ScenarioCounter`). `Snapshot` and Save first copy the camera of the viewport into the view settings of the scene. `RestoreScenario` is `Commit (Restore state)`: one undo step, the view settings and the camera stay, all columns are requested.
- **The reference of V10 is simulated once, when it is marked** (`UpdateHelpers.requestReference`, counted in `Requests`). `Model.ReferenceE` holds E per face key with its grid size; `Derive.simStage` maps it onto the shown layout only in mode 10, and a changed `ReferenceE` recolours.
- **Save, load, self-test and log export go through `UpdateHelpers.Files`** and land as messages. A loaded file replaces the scene and the scenario list, clears the history, applies the stored camera and asks for the reference again. The server refuses a save name outside `[A-Za-z0-9_-]{1,64}`; its text is shown as the toast.
- **The session log is written in one place**: `Log.record before after msg` runs in `Update.update` after every message that changed the model and derives the events from the difference. Texts the user typed (scenario and file names) never enter it.
- **The left mouse button belongs to the active tool.** `OrbitController.getAttributes` does not emit left-button downs; the pointer handler in `View.fs` emits the camera `PointerDown` when a left drag is to orbit.
- **Camera rule**: no GUI interaction moves the main 3D camera without an explicit user prompt (double-click fly-to, the camera keys, preset load, file load).

## Model fields (`Model.fs`)

| Fields | Purpose |
| --- | --- |
| `Scene`, `History`, `Pending`, `CanUndo`, `CanRedo` | The scene state (source of truth), its undo history, the scene before a live edit. |
| `Sim`, `ColLights`, `GeoKey`, `SimGeoKey`, `Busy`, `Derived`, `RecomputeMs` | Columns held, the lights they were computed for, geometry keys of scene and columns, the busy flag, the cache of `Derive.refresh`. |
| `ViewSettings`, `Legend`, `Reflectance`, `Zones`, `StatusVM`, `Hover`, `Props` | Small mirrors of the scene for the GUI. |
| `SurfaceGeo`, `SurfaceTexels`, `SurfaceFaces`, `SurfaceStyle`, `MarkerGeo`, `EdgeLines`, `MarkerLines`, `MountLines`, `OverlayLines`, `OverlayCores` | What the scene graph draws. |
| `Camera`, `Tool`, `ActiveLightType`, `ActiveBoxKind`, `ActiveZone`, `ZoneForm`, `ZoneFormRev`, `Selection`, `Ghost`, `HoverTarget`, `LinkHover` | Camera, tools, palettes, selection, ghosts and hover. |
| `RightTab`, `Region`, `RegionDrag`, `ExplainVM`, `ExplainOcc`, `JointMap` | The open tab, the probe region and the Explain tab. |
| `Preview`, `PreviewVM` | The preview scene with its columns and its block. |
| `CostVM`, `CostZoneRows`, `CostLightRows`, `ZoneCosts`, `OptResult`, `OptLine`, `Optimizing` | Cost tab and optimizer. |
| `SuggestList1`, `SuggestList2`, `SuggestVM`, `SuggestRows1`, `SuggestRows2` | Suggestions tab. |
| `Scenarios`, `ScenarioCounter`, `ReferenceId`, `ReferenceE`, `ScenarioVM`, `ScenarioRows`, `ScenarioHighlight` | Scenario list, the reference of V10, Scenarios tab. |
| `FileDialog`, `HelpOpen`, `SelfTestText`, `LogFile`, `Toast`, `LegendEditorOpen`, `LegendRev`, `Bench` | Dialogs, help overlay, toast, legend editor, the counter that makes text inputs re-read the model, bench result. |

## Render pipeline

One forward pass into the main framebuffer. `passZero`: surfaces. `passOne`: coordinate cross, axis labels, the orbit-centre cue, overlay lines (`DepthTest.None`). `passTwo` is the deterministic layer above `passOne` (within one pass the order is arbitrary) — use it for a core that must sit over its own outline copies. The main frustum is vertical fov 45°, near 0.1 m, far 500 m, set in View.fs; anything that projects into the main view from the DOM side must use the same frustum.

The room is drawn single-sided so that the near walls and the ceiling vanish. **The winding is mirrored in the main framebuffer of this backend**: with counter-clockwise quads and `Sg.FrontFace CounterClockwise`, the faces seen from behind are removed by `Sg.CullMode CullMode.Front`.

**Surfaces are coloured per pixel, not per texel.** The mesh is one quad per face (`Layout.faceQuads`); `Display.texels` gives 4 floats per texel (shading factor, legend coordinate, class colour, flags), uploaded as one RGBA32F data texture (`SceneGraph.texelTexture`, texel i at (i mod 1024, i / 1024)) and read with integer fetches only, so faces need no gutter and no filtering extension. The `Texels` fragment shader interpolates values between the four nearest texel centres and sums memberships (zone or class, shown, region) over 3 × 3 texels with quadratic B-spline weights, then applies the legend (`Display.style` → uniforms) per pixel; 4 samples per pixel only where the four texels differ. A recolour replaces the data texture; positions and indices change only with the geometry; a tint replaces the small per-face colour buffer (`Display.faceColors`).

- A new display quantity is a case in `Display.texels` (and in `Display.style` if it is not a legend); the shader stays as it is.
- Keep the data texture free of filtering (`Filter.MinMagPoint`): a float texture with a linear filter is incomplete without an extension and reads as black.
- A boundary must be decided from memberships, never by interpolating colours: a blend of two legend or class colours is a colour of no value.

### `Sg.DepthMask` is forbidden

Buggy in this Aardvark/Aardworx WebGL build — it silently breaks the depth pipeline. Steer ordering with `Sg.DepthTest` + `Sg.Pass` alone; lines and text therefore all write depth. Leave the in-code reminders in `LineShader.fs` / `SceneGraph.fs`.

### 3D marks (`LineShader.fs`)

- `Lines.render` — alpha-blended, pixel-constant-width segments in render space: `Segment[]`, a `Segment` (Model.fs) being `(p0, p1, colour, widthPx)`.
- `LineGlyphs` — CPU builders into a segment list: `duplex`, ring, box outline.

## Picking

- `Sg.OnTap` / `OnDoubleTap` / `OnPointerMove` **fire on background misses too** — every handler that builds state from the hit must gate: `if e.Location.Depth < 0.9999 then Some e.WorldPosition else None`.
- **Every node without `Sg.NoEvents` writes the GPU pick buffer.** Overlay/composite geometry — especially fullscreen quads — must set `Sg.NoEvents` or it hijacks every pick.
- **Sg pointer events do NOT fire reliably in secondary render controls** — use Dom pointer handlers there.
- **Hover and tool picking run on the CPU** (`Pick.pick` with the orbit state converted to a `Lightsim.Camera`, CSS px → NDC), from Dom pointer handlers. The GPU pick buffer is used only for the double-click fly-to.

## Adaptive performance (critical)

**A model field must be cheap to compare.** Adaptify keeps a record-typed field in a `cval`, and a `cval` compares old and new value *structurally* on every model update — megabytes of arrays inside a field cost hundreds of milliseconds per message, hover included. Large payloads are either `[<NonAdaptive>]` (`Sim`) or records marked `[<ReferenceEquality>]` (`SurfaceGeo`, `MarkerGeo`); array-typed fields are compared by reference already.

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
- **No in-place-updating lists via `AVal.map (… IndexList.ofList) |> AList.ofAVal`** — fresh `Index` keys every recompute diff as remove-all + add-all. Use `AMap.map (project to the row's inputs) |> AMap.toASet |> ASet.sortBy key |> AList.map row`. Small, rarely-changing lists (at most TOP_N + 1 table rows) may use the simple form.
- **Never create a transient `aval` inside another aval's compute and read it** (`AVal.custom (fun t -> … (makeSomeAval args).GetValue t …)`, or `AVal.force` of a fresh aval): the dependency edge can drop and the outer aval silently freezes after one evaluation. Inline the inner computation or bind the inner aval once outside. Reading a *stable* aval via `.GetValue t` is fine.
- **Screen-constant marks size in the vertex shader** (the pixel-constant width of `Lines`) — a camera move costs uniforms, never a re-tessellation. Extend that rather than adding a CPU per-frame rebuild.

Patterns to maintain:

- **A table whose texts change often keeps its rows**: `GuiPanels.rowsByIndex` builds one row per position from a mirrored count field (`CostZoneRows`, `CostLightRows`, `SuggestRows1`, `SuggestRows2`, `ScenarioRows`, a `cval<int>` that fires only when the number changes); every cell maps the view model by index, so a recompute replaces texts, not elements.
- **Reducer guards before allocation.** The reducer runs on EVERY message, including per-frame `Rendered` and per-mousemove pointer messages: cheap guards first, list building only after. Never let a per-message path scale with session content before its guard. Return the same model instance when nothing changed.
- **Presence is `Sg.Active`, a fade would be a uniform, never vertex data.** A hover transient must not re-upload buffers.
- **`AVal.bind`-gate hidden UI.** `showWhen` only toggles CSS — the subtree stays live. Payload-heavy content behind a closed state gates its data avals on the open flag (the legend, inactive tabs).
- **JS bridges re-parse only changed attributes** (`Primitives.observedRender`); large payloads carry no derivable redundancy.
- **`JsonDocument` is pooled — always dispose** (`Query.post`'s parser callback or a local `use doc`); parsers fully materialise.
- Debounces use a tokenless `Task.Delay` + a generation counter compared afterwards — cancellation exceptions are expensive on Mono WASM.
- **Event handlers force only stable avals** (cmap/clist via `.Content`). Never build a transient adaptive object inside an event callback.

## Server

- The server is stateless per request apart from bounded caches (`SimCache`: geometry by `Sim.geometryKey` (room, texel sizes, mounting grid, boxes with their ids; no reflectance), columns per light by `Sim.lightKey`, least recently used first; a value is computed once, outside the lock).
- A malformed or incomplete scene must surface as `FormatException`, `JsonException` or `InvalidOperationException` so that `tryQuery` answers 400: `QueryHandlers.readScene` converts what the reader trips over, and `Json.readState` validates sizes, texel count (`MAX_TEXELS`), mounting points, light types, reflectances and unique ids. A `KeyNotFoundException` outside the reader is a missing item (404).
- `QueryHandlers.tryQuery` is the one error shell: malformed body → 400, missing item → 404, anything else → 500. Wrap every new query handler in it.
- For queries that scale with scene size: batch instead of issuing per-item requests, parallelise the inner loop on the server (`Parallel.For`, every iteration writes only its own slots), and debounce user-driven triggers with a generation counter — at most one fetch in flight per invalidation.
- Endpoints without consumers get deleted; don't add one without a consumer.
- Save files live in `data/saves`, exported logs in `data/logs`, both under the content root (`src/Superserver` under `dotnet run`) and both git-ignored.

| Endpoint | Body → answer | Consumer |
| --- | --- | --- |
| `POST /api/sim/columns` | scene, light ids or null for all → binary `LSIM` (texel count, columns per light) | `Columns`, `requestPreview`, `requestReference` |
| `POST /api/sim/explain` | scene, region, `suggestions` flag → occluder shares, list 1 or null | `Explain` |
| `POST /api/sim/jointmap` | scene, box id → binary `LMAP` | `requestJointMap` |
| `POST /api/sim/optimize` | scene, `zoneCosts` flag → levels, power and fulfilment before and after, zone costs or null | `requestOptimize` |
| `GET /api/saves` | → array of stored file names | `Files.list` |
| `GET /api/saves/{name}` | → the stored scenario file | `Files.load` |
| `PUT /api/saves/{name}` | scenario file (validated, stored as received) → 204 | `Files.save` |
| `POST /api/logs` | array of log events → `{ "file": name }` | `Files.exportLog` |
| `GET /api/selftest` | → the text of the self-test | `Files.selfTest` |

## Lightsim compile order (`Lightsim.fsproj`)

```
Types.fs             constants, V3, records of the scene state
Catalog.fs           box kinds, light types, emission and power tables, colours, colour maps
Emission.fs          intensity normalization and lookup, power interpolation, unit conversion; Fmt
Layout.fs            faces, texels, validity, patches, mounting points, face quads
Rays.fs              slab test, ray records, Adir, Blk, direct light of a virtual light   (server only)
Bounce.fs            D, F, G, upsampling                                                  (server only)
Sim.fs               GeoData, LightData, Columns, builds, cache keys, wire codec
Fields.fs            E, gains, cause, status, cost allocation, zone and light statistics
Region.fs            region descriptors → texels, region statistics, named regions
Attribution.fs       shap, sole, joint, joint map                                         (server only)
Optimizer.fs         dimming optimizer, zone costs                                        (server only)
Edit.fs              state functions (Result<SceneState, string>) and History
Suggest.fs           list 1 and preview (server only); list 2 and apply
Display.fs           legends, texel payload and style for the surface shader, face colours
Pick.fs              camera ray, pick, plane hits, snapping
Json.fs              state and scenario file; region, occluder shares, suggestions and optimizer answer on the wire (Utf8JsonWriter / JsonDocument)
Presets.fs           office, hall, unit scene U
Panels.fs            view models: status, hover, Explain, Cost, Suggestions, Scenarios
SelfTest.fs          T1 to T20                                                            (server only)
```

A change that leaves the columns of every light valid (dimming, lock, zones, paint, zone targets) goes through `Fields.redim` (O(texels) per changed light, equal to `Fields.compute` up to rounding); `Derive.refresh` picks it when the lights differ at most in `D`/`Locked`.

Zones are referenced by index in memory (`Fields.Zone`, `Box.FaceZones`, `RoomPaint`) and by id in JSON. "Target met" is `Fields.met` everywhere (relative tolerance `MET_TOL`).

## Client compile order (`Superprojekt.fsproj`)

```
Api.fs                 ApiConfig (API base, URL parameters), shared Http.client
Query.fs               server query wrappers (Async)
CameraModel.fs / .g.fs OrbitState [<ModelType>]
OrbitController.fs     orbit camera + messages (project file, NOT the Aardvark library one)
Model.fs / .g.fs       Model
LineShader.fs          RenderPass, flat colour, Marker (packed vertex colours), Texels (surfaces: per-pixel legend from the texel data texture), pixel-constant 3D lines, LineGlyphs
Primitives.fs          widgets: tbButton, labelRow, sliders, textInput, dropdown, menu; showWhen, observedRender
Derive.fs              shown scene + columns → geometry, colours, markers, status, hover, region, Explain, preview gains, Cost, Suggestions, Scenarios, overlays, properties (called by the reducer)
Messages.fs            Message DU
UpdateHelpers.fs       module-level debounce state, toast, marker elements, Columns (request rules), Requests, Explain, Latest (joint map, preview columns, reference), optimizer request, Log, Files, Script, Bench
Update.fs              the reducer
SceneGraph.fs          scene composition: surfaces with their data texture, light markers, edge lines, coordinate cross + labels + orbit cue
GuiTopBar.fs           top bar: preset menu, tool buttons, undo/redo, display mode menu, unit switch, zones and mounting point toggles, save, load, help
GuiPanels.fs           left panel (palettes, zone list, brush, probe radius, reflectance, exposure), right panel (tabs, preview block, Properties, Explain, Cost, Suggestions, Scenarios)
GuiOverlays.fs         toast, scale bar, legend + legend editor, hover readout, preview banner, file dialog, help overlay, status bar, bench, orientation indicator
View.fs                view function, frustum, keys + App module
ShaderCache.fs / Program.fs
```

## Server compile order (`Superserver.fsproj`)

```
SimCache.fs          bounded caches for geometry data and per-light columns
QueryHandlers.fs     the error shell, scene parsing, POST /api/sim/columns, /api/sim/explain, /api/sim/jointmap, /api/sim/optimize; /api/saves, /api/logs, /api/selftest
Handlers.fs          routing
Program.fs           ASP.NET startup; switches --selftest, --dump-preset, --check-explain
```

## Build notes

- Client: `Microsoft.NET.Sdk.BlazorWebAssembly`, `net8.0`, `WasmBuildNative=true`, `LocalAdaptify=true`; a PostBuild target runs `fshadeaot` (the path is quoted — the repo may live in a folder with spaces). Quick type-check: build with `-p:WasmBuildNative=false` (~30 s).
- Server: `Microsoft.NET.Sdk.Web`, `net8.0`; references the client project for static hosting, so building or publishing the server builds the client. Dev port 8002 (launchSettings).
- Packages come through Paket; a fresh clone needs `dotnet tool restore` and `dotnet paket restore` before the first build.
- `precompileShaders.cmd`/`.sh` regenerate `ShaderCache.fs` (puppeteer drives a server on :5432; `src/Superserver/precompile.js` waits for `#loading-done`). `Program.fs` seeds the browser's localStorage from it once per assembly version; `?nocache=true` clears it.
- `Dockerfile` and `docker-compose.yml` are left over from the scaffold and have not been run against this application.
- **Headless Chrome on a Mac whose display sleeps**: with the Metal backend of ANGLE the page presents one frame and then gets no animation frame any more, so it never reaches `#loading-done`. `tools/smoke.js` therefore starts the browser with `--use-angle=gl` on macOS. Any other puppeteer script on such a machine needs the same flag.

## F# pitfalls

- **Deleting a DU case turns its remaining patterns into catch-alls.** `function DeletedCase -> true | _ -> false` still compiles — the name becomes a *variable pattern* matching everything (only warning FS0049 betrays it). After removing a case, grep for its name and check the build for FS0049/FS0025/FS0026.
- **`Trafo3d` is a struct** — `obj.ReferenceEquals` on boxed values is always false. Use value equality for memoization/identity tests.
- **Aardvark `a * b` applies a first** — the opposite of textbook matrix notation. Sanity-check any new composition with a translation-only case.
- `Error`/`Ok` are shadowed by Aardvark.Base — qualify `Result.Ok`/`Result.Error` in client code.
- `HashSet` resolves to the adaptive one only when `FSharp.Data.Adaptive` is opened *after* `Aardvark.Base` (see the top of Model.fs).

## Aardvark.Dom gotchas

- `Attribute("for", "...")` on `<label>` is silently dropped — nest `<input>` inside `<label>`.
- `Attribute("checked", "")` is dropped — use `Attribute("checked", "checked")`.
- **Attributes are applied in no fixed order.** A range input sanitises its value against min/max/step when assigned, so a value landing before its step sticks at a wrong thumb position — the sliders and text inputs of `Primitives` route the value through `data-v` and re-apply it after every attribute change (`syncJs`). After a `change` they re-apply it once more, so an edit the reducer refused falls back to the model value.
- CSS `~` sibling combinator breaks (Aardvark inserts wrapper nodes) — use `:has()` on a known ancestor.
- `RenderControlInfo` and `TraversalState` both have `.Runtime` — annotate `(info : Aardvark.Dom.RenderControlInfo)` when ambiguous.
- **One `OnBoot` per element** — a second one replaces the first. Put everything the element needs at boot into one script.
- **There is no `stopPropagation`.** A button inside a clickable element fires both handlers. Make the clickable part a sibling of the button (`.ex-cells` with `display: contents` keeps the grid).
- `yield!` is not supported in the CE builders — use OnBoot JS with MutationObserver for dynamic SVG/canvas (`observedRender`). CE ambiguity errors (FS0792) around `AList`/`aval` expressions in `div { }` are fixed by binding the expression to a `let` first.
- **OnBoot may run before a later-sibling node is mounted.** Look siblings up lazily inside the handler; boot-time capture is only safe for ancestors (`closest(...)`).
- **A render control must never be `display: none`** — a collapsed control loses its viewport. Hide one with `visibility: hidden` and gate its scene with `Sg.Active`.
- `AVal.map4` does not exist — combine `AVal.map2`/`AVal.map3`.
- `Dom.Style` for renderControl, `Style` for HTML elements. `Css.Custom` does not exist — use CSS classes.
- **`RenderControl.ViewportSize` is framebuffer pixels; `ClientSize` is CSS pixels.** Anything mixing with DOM coordinates (overlay placement, cursor → NDC) must use CSS px or it breaks on hi-dpi. ClientSize is `V2i.II` until the first DOM event; fall back to ViewportSize until then.
- `Sg.OnPointerDown(bool, handler)` — the bool is capture-vs-bubble **phase**, not pointer capture. For drags call `e.Context.SetPointerCapture(e.Target, e.PointerId)` in down and release in up.
- `Dom.OnPointerDown((...), pointerCapture = true)` — browser-level pointer capture; use it on canvas drags.
- Framework wheel listeners are passive — a wheel handler that must suppress scrolling needs its own non-passive `preventDefault` listener.
- **FShade shaders must be float32-only.** `float`, `Constant.Pi`, `V3d`/`V2d` and `member _ : float` uniforms emit GLSL `double`, which WebGL2 rejects at runtime. Use `3.1415927f`, `V3f`/`V2f`, `: float32` uniforms, bind `1.0f` not `1.0`.
- **FShade shader bodies must be lambda-free** — a local `let f x = …` inside a `fragment`/`vertex` body reads as an unsupported lambda; inline it.
- **`dotnet build` and `fshadeaot` catch neither shader pitfall** — only the in-browser compile does, so always verify shader changes in a browser.

## CSS

- `'Inter'`/`'Segoe UI'`, accent `#1a56db`, body bg `#f4f6f8`, panel bg `#ffffff`, text `#0f172a`; the top-bar popovers are the one dark surface (`#0f172a`).
- All styles in `wwwroot/style.css`; no inline styles except model-dependent ones (positions, data-driven colours, widths of bars, cursor).
- Conditional visibility uses `Primitives.showWhen` → `.hidden` (`display: none !important`), not inline display styles.
- Toggle-active states: `.tb-btn-active` (top bar and panel buttons), `.cbb-btn-active` (button bars).
- Dialogs (`.dlg`: save, load, help) are fixed-position overlays hidden with `showWhen`; each joins the one `Esc` handler, which closes one thing per press: help → dialog → legend editor → zone form → preview → region → tool. An open top-bar menu takes the key first (capture phase in `Primitives.menu`). An open dialog or help swallows the other keys.

## Extending

- **New state + interaction**: field in `Model.fs` (+ `Model.initial`) → run adaptify → case in `Messages.fs` → case in `Update.update` → read the adaptive field in the view / scene graph.
- **New server query**: handler under `tryQuery` in `QueryHandlers.fs` → route in `Handlers.fs` → wrapper in `Query.fs` → land the result as a message, guarded by a generation counter if the trigger can repeat.
- **New 3D mark**: build segments in render space (`LineGlyphs`), render through `Lines`, set `Sg.Pass` + `Sg.DepthTest` explicitly, and add the node to `SceneGraph.build`.
- **New overlay widget**: a function in `GuiOverlays.fs` mounted in `View.view`, styles in `style.css`; anything cancellable joins the one `Esc` handler in `View.view` instead of adding its own key.
