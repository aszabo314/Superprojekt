# BINDINGS: the design spec on the Superprojekt scaffold

## 1. Purpose and precedence

This file binds `docs/SPEC.md` to the Superprojekt scaffold. It resolves SPEC section 13.1 and amends the SPEC where the scaffold requires it.

- Process (order of work, autonomy, stopping, logging): `docs/META-PROMPT.md`.
- Behaviour of the application: this file first, then `docs/SPEC.md`.
- Code conventions and framework pitfalls: `CLAUDE.md`.
- Where this file contradicts `CLAUDE.md`, this file wins. P0 updates `CLAUDE.md` accordingly.
- A conflict that no document resolves: choose the option that keeps the build green and the self-test meaningful. Record the choice in `WORKLOG.md`. Continue.

## 2. Working rules for every prompt

The process is defined in `docs/META-PROMPT.md`: order of work, autonomy, the only interrupt condition, the worklog. The rules below add what is specific to this project.

1. **Start of a prompt.** Read the prompt and the SPEC and BINDINGS sections it names. Check its preconditions.
2. **Autonomy.** Do not ask questions. On missing or contradictory information choose the best assumption, record it in `WORKLOG.md`, continue. Details in META-PROMPT section 3.
3. **Code style.** Throwaway code as in SPEC section 2.1. The conventions of `CLAUDE.md` still hold: state rules, comment discipline, adaptive performance rules, framework gotchas.
4. **Scope.** Implement only what the prompt lists. Do not start work of a later prompt. Do not refactor earlier work unless a test requires it.
5. **Names.** Use the module, endpoint, message and element id names of this file exactly. Later prompts refer to them.
6. **Honesty.** Never change a threshold, tolerance or expected value of a test to make it pass. Never stub or skip a test silently. A test that cannot run is reported as NOT RUN with the reason. Never state that something was verified in a browser unless the smoke script ran for it.
7. **No regression.** At the end of every prompt, the self-test passes all tests implemented so far. A test that cannot be brought to PASS is handled by rule 9: it stays FAIL and is listed under "Open problems". No later prompt may add a new failure.
8. **Progress.** After each task of a prompt, tick it under "Status" in `WORKLOG.md` and update the State block. A new session continues with the first task that is not ticked.
9. **Stuck rule.** If the same build or test failure survives three different fix attempts: reduce the failing item to the smallest version that keeps everything else working, or use the alternative that this file names. Record symptom, attempts, suspected cause and the reduction under "Open problems". Continue with the next task. Stop only for a catastrophic error as defined in META-PROMPT section 4.
10. **Commit.** At the end of a prompt, commit all work on the current branch with the message `P<n>: <title>`. Do not push. These commits are the recovery points of the run.
11. **Prompt report.** At the end of a prompt, append a report to `WORKLOG.md`: tasks done, tests with id and PASS, FAIL or NOT RUN, smoke result, assumptions, deviations, open problems. The prompt gets the status `DONE` or `DONE WITH OPEN PROBLEMS`. Then start the next prompt without waiting.

Commands:

| Purpose | Command |
| --- | --- |
| Build shared library and server | `dotnet build src/Superserver` |
| Type check of the client, about 30 s | `dotnet build src/Superprojekt/Superprojekt.fsproj -p:WasmBuildNative=false` |
| Regenerate adaptive model code after editing a model file | `./adaptify.sh` or `adaptify.cmd` |
| Self-test | `dotnet run --project src/Superserver -- --selftest` |
| Run the application | `dotnet run --project src/Superserver`, then `http://localhost:8002` |
| Browser smoke test, server running | `node tools/smoke.js` |

The structure of `WORKLOG.md` is defined in META-PROMPT section 5.

## 3. Architecture

The numeric code lives in one shared library. The server runs its heavy parts. The client runs its light parts and owns the state.

### 3.1 Code locations

| Location | Role | Rules |
| --- | --- | --- |
| `src/Lightsim` | New F# library, `net8.0`. All numeric logic, state functions, JSON, presets, self-test. | No package dependency. No Aardvark types. No reflection-based serialization. Plain records and flat arrays. |
| `src/Superserver` | Runs the heavy functions behind HTTP endpoints. Hosts the client. Runs the self-test from the command line. Stores save files and logs. | Stateless per request, with a bounded cache (section 4.3). Every handler inside `QueryHandlers.tryQuery`. |
| `src/Superprojekt` | View and interaction. Owns the scene state. Computes every quantity that is a linear combination of the stored columns. | Never calls a server-only module. Elm-style rules of `CLAUDE.md`. |

### 3.2 Who runs what

| Task | SPEC | Runs on |
| --- | --- | --- |
| Layout: faces, texels, validity, areas, quad geometry | 3 | Client and server, same code |
| Ray records, Adir, Blk | 5.1, 5.2 | Server |
| Patches, transfer F, bounce, Aind | 5.3 | Server |
| E, gains, cause classes, cost allocation, zone and light statistics, target status | 5.4, 6.2, 6.4, 6.5, 6.6 | Client |
| Display values, legends, colors | 7.3, 7.4 | Client |
| Occluder attribution. Joint map of a selected box for V8. | 6.3, 7.3 | Server |
| Optimizer, zone costs | 6.6 | Server |
| Suggestions list 1 | 9.3 | Server |
| Suggestions list 2 | 9.3 | Client |
| Picking, state edit functions, undo | 7.2, 8 | Client |
| Self-test | 12.2 | Server process, command line |

### 3.3 Modules of Lightsim

Files in compile order. “Client” states whether client code may call the module.

| File | Content | SPEC | Client |
| --- | --- | --- | --- |
| `Types.fs` | Constants including UNREACHABLE\_KEEP. Records of the scene state. | 2.3, 10.1 | yes |
| `Catalog.fs` | Box kinds, light types, emission tables, power tables, color maps. | 3.2, 4, 7.4 | yes |
| `Emission.fs` | Intensity normalization and lookup, power interpolation. | 4.2, 4.3 | yes |
| `Layout.fs` | Faces, texels, validity, patches, texel quad geometry. | 3 | yes |
| `Rays.fs` | Slab test, ray records, Adir, Blk. | 5.1, 5.2 | no |
| `Bounce.fs` | D, F, G, upsampling. | 5.3 | no |
| `Sim.fs` | `GeoData`, `LightData`, `Columns`. Full build and per-light build. Wire codec (section 4.2). | 5 | `Columns` and codec only |
| `Fields.fs` | E, gains, cause classes, cost allocation, statistics, target status. | 5.4, 6.2, 6.4, 6.5 | yes |
| `Region.fs` | Region descriptors and their resolution to texel indices. | 8.5, 9.1 | yes |
| `Attribution.fs` | shap, sole, joint. Joint map. | 6.3 | no |
| `Optimizer.fs` | Dimming optimizer, zone costs. | 6.6 | no |
| `Suggest.fs` | Suggestion lists 1 and 2. | 9.3 | list 2 and apply only |
| `Display.fs` | Value per texel for each display mode, legend mapping, vertex colors. | 7.3, 7.4 | yes |
| `Edit.fs` | State functions and undo history. | 8.2 to 8.8 | yes |
| `Pick.fs` | Camera ray, picking. | 7.2 | yes |
| `Json.fs` | State, scenario file, request and response bodies. Written with `Utf8JsonWriter`, read with `JsonDocument`. | 10.1, 10.3 | yes |
| `Presets.fs` | Office, hall, unit scene U. | 11, 12.2 | yes |
| `Panels.fs` | View models of the Explain, Cost, Suggestions and Scenarios tabs: all numbers and sentences, no UI types. | 9, 10.2 | yes |
| `SelfTest.fs` | T1 to T20. | 12.2 | no |

### 3.4 Data shapes

| Name | Content | Lives on |
| --- | --- | --- |
| `SceneState` | SPEC section 10.1. | Client, in every request |
| `Layout` | Faces (key, object id, origin, axes, extents, normal, n\_u, n\_v, texel offset). Texel arrays (sample position, face index, area, valid). Patch arrays. | Both |
| `Columns` | Per light id: `Adir`, `Aind`, `Blk`, each `float32[N]`. | Both |
| `LightData` | `Columns` of one light plus ray records `W : float32[N · n_s]`, `O : uint64[N · n_s]` and patch direct `D`. | Server |
| `GeoData` | Layout, patches, F. | Server |
| `ClientSim` | Layout plus `Columns` of all lights. | Client |

- Occluder set = `uint64`. Bit k = box with index k.
- `Rays.fs` and `Bounce.fs` use `Parallel.For` over the outer index. Every iteration writes only its own slots, so the result does not depend on thread order.
- The client runs single-threaded in WebAssembly. Keep client-side loops at O(texels × lights) or below.

## 4. Server API

The server exposes the heavy functions of Lightsim and a file store. Handlers go into `QueryHandlers.fs` inside `tryQuery`, routes into `Handlers.fs`, client wrappers into `Query.fs`. An endpoint is added in the prompt that adds its consumer, not earlier.

### 4.1 Endpoints

| Endpoint | Request body | Response | Prompt |
| --- | --- | --- | --- |
| `POST /api/sim/columns` | `{ "scene": state, "lights": [ids] or null }` | Binary, section 4.2. Columns of the listed lights. `null` means all lights. | P3 |
| `POST /api/sim/explain` | `{ "scene": state, "region": region, "suggestions": bool }` | `{ "occluders": [{ "id", "shap", "sole", "joint" }], "suggestions": [suggestion] or null }` | P6, suggestions in P8 |
| `POST /api/sim/jointmap` | `{ "scene": state, "box": id }` | Binary: `"LMAP"`, int32 N, N × float32 | P6 |
| `POST /api/sim/optimize` | `{ "scene": state, "zoneCosts": bool }` | `{ "d": { lightId: value }, "powerBefore", "powerAfter", "fulfilmentBefore", "fulfilmentAfter", "unreachable", "zoneCosts": { zoneId: watt } or null }` | P7 |
| `GET /api/saves` | – | Array of file names | P9 |
| `GET /api/saves/{name}` | – | The stored scenario file | P9 |
| `PUT /api/saves/{name}` | Scenario file, SPEC section 10.3 | 204 | P9 |
| `POST /api/logs` | Session log, SPEC section 10.4 | `{ "file": name }` | P9 |
| `GET /api/selftest` | – | Text output of the self-test | P9 |

- `state` is the complete object of SPEC section 10.1, including zones, paint and view.
- `region` is one of: `{ "kind": "disc", "face": key, "center": [x, y, z], "radius": r }`, `{ "kind": "zone", "zone": id }`, `{ "kind": "deficit" }`. `Region.fs` resolves it to texel indices on both sides.
- `suggestion` is `{ "kind", "light", "type", "mount", "box", "gain", "gainMax", "coverage", "addedPower", "sideEffect", "text" }`. Fields that do not apply are `null`. `gainMax` is the joint value of a REMOVE\_BOX suggestion.
- Save names match `[A-Za-z0-9_-]{1,64}` plus `.json`. Other names return 400.
- Folders: `data/saves` and `data/logs` under the content root of the server, created on demand.

### 4.2 Wire format of columns

Little endian. Encoder and decoder both live in `Sim.fs`.

```
"LSIM"            4 bytes ASCII
version           int32, = 1
N                 int32, number of texels
L                 int32, number of lights in this response
L times:
  idLength        int32, bytes
  id              UTF-8
  Adir            N x float32
  Aind            N x float32
  Blk             N x float32
```

The client builds its own `Layout` from the scene and compares N. On a mismatch it shows a toast and drops the response.

### 4.3 Cache

- New file `SimCache.fs` in the server project, before `QueryHandlers.fs`.
- Geometry key: hash over room size, texel sizes, mounting grid and, for every box in array order, position, size and kind. Value: `GeoData`.
- Light key: geometry key, light type, mounting point index, yaw. Value: `LightData` without Aind. It does not depend on light id, dimming level or reflectance.
- Aind is computed per request from `D`, F and the reflectances in the request.
- Bounds: at most 4 `GeoData` entries and at most 256 MB of `LightData`. Least recently used entries are evicted first.
- Thread-safe. Concurrent requests for the same missing key compute it once.
- A cache miss is never an error. It means compute.

### 4.4 Request rules of the client

| Event | Request |
| --- | --- |
| Preset load, undo, redo, scenario restore, file load | `columns`, all lights. Busy indicator on. |
| Box added, moved, rotated or deleted (on commit) | `columns`, all lights. Busy indicator on. |
| Light added or moved, type or yaw changed | `columns` for this light. During a drag at most one request is in flight and the latest position wins. |
| Light deleted, dimming, lock, zones, paint, legend, display mode, unit | None. Local. |
| Reflectance slider | `columns`, all lights, on release |
| Region changes during a probe drag | `explain` with `suggestions: false`, at most one per 80 ms |
| Probe released | `explain` with `suggestions: true` (from P8) |
| A box is selected while V8 is active | `jointmap` |
| Preview of an edit | `columns` for the temporary scene |
| A scenario is marked as reference | `columns` for the scene of that scenario |

- Generation counters and throttle timers live at module level in `UpdateHelpers`.
- Every response lands as a message. A response with an outdated generation is dropped.
- Until a response arrives, the view keeps the previous result.

## 5. Client state

The client keeps the scene state and everything derived from it in the one `Model`. Render payloads are computed in the reducer, never in the view.

| Model field | Content |
| --- | --- |
| `Scene` | `SceneState`. Source of truth. |
| `History` | Undo and redo lists of `SceneState` (`Edit.fs`). |
| `Sim` | `ClientSim option`. May lag behind `Scene` while `Busy`. |
| `Busy` | A request for all columns is in flight. |
| `Preview` | Optional temporary scene with its `ClientSim`, a label, predicted and simulated gain. Shown instead of `Scene` while present. |
| `Tool`, `ActiveLightType`, `ActiveBoxKind`, `ActiveZone` | Tool and palette state. |
| `Selection` | None, light id or box id. |
| `Region` | Optional region descriptor. |
| `Hover`, `Ghost` | Hover readout record. Ghost of a pending placement or move. |
| `RightTab` | Properties, Explain, Cost, Suggestions, Scenarios. |
| `SurfaceGeo`, `SurfaceColors` | Vertex positions and normals of all texel quads. Vertex colors. |
| `MarkerGeo`, `EdgeLines`, `OverlayLines` | Light marker mesh. Segment arrays for box edges and overlays. |
| `StatusVM`, `ExplainVM`, `CostVM`, `SuggestVM`, `ScenarioVM` | View models from `Panels.fs`. |
| `Scenarios`, `ReferenceId`, `ReferenceE` | Scenario list and reference data for V10. |
| `LegendEditorOpen`, `HelpOpen`, `SelfTestText` | Overlay state. |

- A payload field keeps its previous instance when its content did not change. `SurfaceGeo` changes only when the layout changes.
- View settings (display mode, unit, exposure, legends, toggles, radii, reference level) live in `Scene.view`. Undo and redo keep the current `view`.
- The camera lives in the orbit state of the scaffold. It is copied into `Scene.view.camera` on save and on snapshot. It is applied only on preset load and file load.
- The session log is a module-level list in `UpdateHelpers`.
- Refresh order in the reducer after a change: layout (if geometry changed) → fields (if columns, dimming or zones changed) → view model of the active tab → colors. Each step runs only if its inputs changed.
- Pointer-move messages return the same model instance when nothing changed.
- Pointer handlers run the pick on the view side and put the pick result into the message.

## 6. Rendering

The scene graph has a fixed set of nodes. Changes replace buffer contents and never rebuild node lists.

- **Surface node.** All texels of all faces as quads, 4 vertices per texel, attributes position, normal and color. Pass `passZero`.
- **Single-sided.** A fragment is visible only if its face normal points toward the camera. Use the cull mode of the scene graph if this build has one. Otherwise discard in the fragment shader by the sign of dot(normal, camera position − fragment position).
- **Shader.** Transform and vertex color. No lighting. Reuse the flat colour effect of `LineShader.fs` if it accepts vertex colors, otherwise add one effect. FShade rules of `CLAUDE.md` apply: float32 only, no lambdas, verification only in a browser.
- **Smooth and flat.** This replaces texture filtering. Flat: the 4 vertices of a texel carry the texel color. Smooth: every vertex carries the mean color of the valid texels of the same face that touch this corner. Use smooth where SPEC section 7.1 says bilinear and flat where it says nearest.
- **Invalid texels.** Mean color of the valid 4-neighbors, otherwise #c8c8c8.
- **Tints.** Region highlight (30 % white) and occluder tint of the Explain tab (red, SPEC section 9.1) are blended into the color buffer. No extra geometry.
- **Box edges.** `Lines.render`, 1 px, ink at 40 % opacity, depth-tested, endpoints moved 2 mm outward.
- **Light markers.** A second small mesh with vertex colors, double-sided, rebuilt when lights change. Pendant lines and mounting point crosses through `Lines`.
- **Overlays.** Selection outline, links and ghosts through `Lines` with `DepthTest.None` in `passOne` and `passTwo`. Selection is duplex. A ghost is single-stroke white, or single-stroke #e74c3c when invalid. A link has its status color as core over an ink outline.
- **Pick buffer.** The surface node writes it, so the fly-to of the scaffold keeps working. Every other node sets `Sg.NoEvents`.
- **Frustum.** Perspective, vertical field of view 45°, near 0.1 m, far 500 m. Defined once in `View.fs`. `Pick.fs` receives the same numbers.
- **Kept from the scaffold.** Background color, coordinate cross, axis labels, orbit-centre cue, scale bar, orientation indicator.
- **Never** use `Sg.DepthMask`.
- **`#loading-done`.** Append the hidden element when the colors of the first preset are in the model.

## 7. Input, camera, picking

- The camera is `OrbitController.fs` of the scaffold. Kept: right drag orbits, middle drag pans in the view plane, Shift + drag pans in the world XY plane, wheel zooms, double-click flies the orbit centre to the surface point under the pointer.
- Changed: the left button belongs to the active tool. A left drag orbits only with the select tool and only if the pointer went down on a room face or on the background.
- Added keys: F, Home, T as in SPEC section 7.2. Key presses, preset load and file load count as explicit user prompts for the camera rule of `CLAUDE.md`.
- Rest pose after preset load: the default of SPEC section 7.2, mapped to the orbit state.
- Tool pointer events: Dom pointer handlers on the main render control with pointer capture. Position in CSS pixels → normalized device coordinates using `ClientSize` → `Pick.ray` with the current camera → `Pick.pick`.
- `Pick.pick` tests in this order: light markers, mounting points (only if the tool asks for them), then box faces and room faces by nearest hit. A room face is ignored when the ray hits it from outside. Result: kind, object id, face key, texel index, world point.
- Plane hits for dragging: ray with z = sz for lights, ray with z = 0 for boxes. Both in `Pick.fs`.
- Keys go through the key handler in `View.fs`. Escape actions join the one Esc handler. Keys are ignored while a text input has the focus.

## 8. UI

- HTML through the Aardvark.Dom builders and the widgets of `Primitives.fs`. Look up an existing widget before writing a new one.
- CSS only in `wwwroot/style.css`, with the colors and fonts listed under “CSS” in `CLAUDE.md`. Visibility through `Primitives.showWhen`.
- Layout: the top bar of the scaffold with new content. A new left panel. A new status bar. The right panel takes the place of the tile strip.
- Tabs: the content and the view model of an inactive tab are not computed. Gate with `AVal.bind` on the active tab.
- Tables: rows from the view model lists. They hold at most TOP\_N + 1 rows, so the simple list form is allowed.
- Bars (balance bar, mini bars, range bar, split bar): nested `div` elements with model-dependent inline widths. Scatter plot: positioned `div` dots in a fixed box.
- Legend widget: `GuiOverlays.colorLegend` and its JS renderer. A banded legend passes two equal stops per band. The legend editor is a popover.
- Hover readout: an absolutely positioned element near the pointer.
- Messages to the user: `showToast`.
- Data colors come from the SPEC: color maps, cause classes, target status, zone colors, light type colors. The 35 % zone blend on texels is allowed. This overrides the colour family rule of `CLAUDE.md`.

Element ids, fixed for the smoke test:

| Id | Element |
| --- | --- |
| `#preset-office`, `#preset-hall` | Preset menu entries |
| `#mode-V0` to `#mode-V10` | Display mode entries |
| `#tool-select`, `#tool-light`, `#tool-box`, `#tool-paint`, `#tool-probe` | Tool buttons |
| `#tab-properties`, `#tab-explain`, `#tab-cost`, `#tab-suggestions`, `#tab-scenarios` | Tab headers |
| `#btn-optimize`, `#btn-snapshot`, `#btn-undo`, `#btn-redo` | Buttons |
| `#status-power`, `#status-fulfilment`, `#status-busy` | Status bar values |
| `#bench`, `#loading-done` | Hidden elements for the smoke test |

URL parameters, read once at start, for the smoke test:

| Parameter | Effect |
| --- | --- |
| `preset=office` or `hall` | Preset to load. Default office. |
| `mode=V0` to `V10` | Display mode |
| `tab=properties`, `explain`, `cost`, `suggestions`, `scenarios` | Open tab |
| `probe=P1`, `P2`, `P3`, `P4`, `P5`, `H1` | Sets the region of that planted case |
| `bench=1` | After load: change one dimming level 10 times, measure the time from message to new colors, write the median in ms into `#bench`. |

One more parameter drives interactions without pointer input: `script=<name>`. After the load has finished, the client dispatches the fixed message sequence with that name. Each UI prompt defines its sequences. The sequences stay in the code as demo scripts.

## 9. Verify in the code

This file was written from `CLAUDE.md` and `README.md` without access to the source code. Before relying on an assumption below, check the code. Record the finding in `WORKLOG.md`. If the assumption is wrong, use the alternative.

| # | Assumption | Where to look | Alternative |
| --- | --- | --- | --- |
| 1 | Render space is Z up. | `OrbitController.fs`, coordinate cross in `SceneGraph.fs` | Lightsim stays Z up. One client function maps Lightsim coordinates to render coordinates and one maps back. No other place converts. |
| 2 | Left-button orbit can be switched off per pointer-down. | `OrbitController.fs` and its messages in `Update.fs` | Drop left-button orbit messages in the reducer while a tool owns the pointer. |
| 3 | The field of view set in `View.fs` is vertical. | `View.fs` | Convert so that the vertical field of view is 45°. |
| 4 | The scene graph of this build has a cull mode. | Aardvark.Dom API, `scaffold-reference/` | Fragment discard, section 6. |
| 5 | A flat effect with vertex colors exists. | `LineShader.fs` | One new effect. |
| 6 | A per-vertex buffer can be replaced through an adaptive value without rebuilding its node. | `meshSurface` in `scaffold-reference/MeshView.fs`, attributes `SurfaceDist` and `ShapeQ` | Rebuild the surface node on recolor. Measure the time with the bench and record it. |
| 7 | A binary HTTP response can be read as a byte array on the client. | Mesh fetch in `MeshData.fs` | Base64 inside JSON. |
| 8 | Dom pointer handlers with pointer capture work on the main render control. | `GuiPanes.cam2dAtts` in `scaffold-reference/`, gotchas in `CLAUDE.md` | `Sg` pointer events with the depth gate of `CLAUDE.md`. |
| 9 | `GuiOverlays.colorLegend` accepts arbitrary stops and ticks. | `GuiOverlays.fs` and its JS | A legend built from `div` elements. |
| 10 | The client project can reference a plain `net8.0` F# library. | `Superprojekt.fsproj` | Include the Lightsim source files in both projects as linked compile items. |
| 11 | URL parameters can be read at start. | Handling of `?dataset=` and `?nocache=` | The smoke script clicks the element ids instead. |
| 12 | puppeteer is installed for `precompile.js`. | `src/Superserver/precompile.js`, package files | Install it under `tools/`. Without network: smoke test NOT RUN. |
| 13 | The server has a writable `data` folder under its content root. | `Program.fs` | A folder next to the executable. |

## 10. Self-test and smoke test

### 10.1 Self-test

- `SelfTest.run : unit -> int` in Lightsim runs all implemented tests in id order.
- Output: one line per test, `T07 PASS <measured values>`, `T07 FAIL <measured values>` or `T07 NOT RUN <reason>`. Last line: `SUMMARY passed=<n> failed=<n> notrun=<n>`. Return value: number of failed tests.
- `Program.fs` of the server: if the arguments contain `--selftest`, run it and exit with code 0 or 1. The web host does not start.
- The tests are those of SPEC section 12.2 with these changes:

| Test | Change |
| --- | --- |
| T16 | Uses `Pick.fs` with the default camera of SPEC section 7.2 and aspect ratio 16:9. |
| T17 | Measured in the server process on the office preset. Budgets: all columns 3 s, one light 150 ms, attribution of region P1 50 ms, optimizer 2 s, fields plus colors after one dimming change 50 ms. FAIL above twice the budget. |
| T19 | Runs through the Lightsim functions directly. No HTTP. |
| T20 (new) | Wire codec: decoding the encoded columns of the office preset returns the input bit for bit. |

### 10.2 Smoke test

- `tools/smoke.js`, puppeteer, modelled on `src/Superserver/precompile.js`. Argument: base URL, default `http://localhost:8002`.
- The script holds a list of cases. A case is a name plus URL parameters (section 8).
- Per case: open the page, wait for `#loading-done` (timeout 180 s) and for an empty `#status-busy`, fail on any console error, page error or failed request, save `out/smoke-<name>.png`.
- With `bench=1`: read `#bench`. FAIL if the value exceeds 100 ms.
- Output: one line per case, a summary line, exit code 0 or 1.
- Every UI prompt adds its cases and a visual checklist. After the run, open each screenshot and check it against the checklist. Report what is visible.
- If the bench fails: switch all modes to flat colors, measure again, record the result under “Fallbacks”.

## 11. Amendments to the SPEC

SPEC sections 3, 4 and 6 apply unchanged. The other sections apply with these changes.

| SPEC | Amendment |
| --- | --- |
| 2.1 | The JSON files are stored by the server (section 4.1). |
| 2.2 | Lightsim uses the SPEC coordinates. They equal the render space of the scaffold with scale 1 and no centroid (verify item 1). The dataset transform and the pose helpers of the scaffold are not used. |
| 5.5 | The recompute table maps to the request rules of section 4.4. |
| 5.6 | Budgets are checked as stated in section 10. A box change is one request with the busy indicator on. |
| 7.1 | No textures. Texel quads with vertex colors (section 6). Background and mark style from the scaffold. Fallback color of invalid texels #c8c8c8. |
| 7.2 | Camera controls as in section 7. Elevation and distance limits of the scaffold controller apply. |
| 7.4 | The legend widget is `GuiOverlays.colorLegend`. |
| 7.5, 9.1 | Selection, links and ghosts follow the mark conventions of the scaffold (section 6). Tints go into the color buffer. |
| 8.1 | Layout as in section 8. |
| 9.3 | List 1 is computed by the server on probe release. The hover ghost of a suggestion uses `Model.Ghost`. |
| 10.3 | Save and load use `/api/saves`. Save asks for a name, default `lightdemo-YYYYMMDD-HHMM`. Load shows the list of stored files. |
| 10.4 | “Export log” posts to `/api/logs`. The server writes `data/logs/log-YYYYMMDD-HHMMSS.json`. |
| 11 | Both presets and the unit scene are built in P1 as pure data. |
| 12.1 | Entry points as in section 10.1. The button “Run self-test” calls `GET /api/selftest`. |
| 12.2 | T16, T17 and T19 changed, T20 added (section 10.1). |
| 12.3 | Replaced by the prompts P0 to P9. |
| 12.4 | The notes file is `WORKLOG.md`, with the structure of `docs/META-PROMPT.md` section 5. |
| 12.5 | Added: the smoke test passes, or it is reported NOT RUN with the reason. |
| 13.1 | Resolved by this file. |

## 12. Scaffold parts

P0 removes the dataset and mesh pipeline from the build. Files that leave the build move to `scaffold-reference/`, which is not compiled and is deleted in P9.

| Part | Files | Action in P0 |
| --- | --- | --- |
| Dataset loading, mesh state, poses, visibility, isolation | `Model.fs`, `Messages.fs`, `Update.fs`, `UpdateHelpers.fs` | Remove the fields, cases and helpers. |
| `RenderSpace`, `RigidTransform`, `ModelTransforms`, `MeshVisibility` | `Model.fs` | Remove. |
| Mesh rendering, outline and coverage passes | `MeshShaders.fs`, `MeshView.fs`, `OutlineView.fs` | Move `RenderPass` to a kept file first. Then move the files to `scaffold-reference/`. |
| Tile strip | `GuiPanes.fs` | Move to `scaffold-reference/`. |
| Top bar content: cut sliders, cursor readout, mesh menu, dataset switcher, mesh settings | `GuiTopBar.fs` | Remove the content. Keep the bar and the popover structure. |
| Empty-state hint, consumer of the heatmap legend | `GuiOverlays.fs` | Remove. Keep toast, scale bar, `colorLegend`, orientation indicator. |
| Mesh decoding | `MeshData.fs` | Remove. Keep `ApiConfig` and the shared HTTP client. |
| Ray and closest-point wrappers | `Query.fs` | Remove. Keep `post`. |
| Mesh composition | `SceneGraph.fs` | Remove. Keep coordinate cross, labels, orbit cue. |
| Server: dataset discovery, mesh cache, dataset, mesh and query endpoints | `MeshLoader.fs`, `MeshCache.fs`, `QueryHandlers.fs`, `Handlers.fs` | Move the first two to `scaffold-reference/`. Remove the handlers and routes. Keep `tryQuery`. |

- Not part of the removal: `CameraModel.fs`, `OrbitController.fs`, `LineShader.fs`, `Primitives.fs`, `ShaderCache.fs`, both `Program.fs`, the project and Paket files. Later prompts change some of them: the server \`Program.fs\` gains the command line switches, \`OrbitController.fs\` gains the left-button rule.
- Package references stay, including Embree. Do not edit Paket files.
- Docker, bundle and decimation tooling are left untouched and are not maintained.
