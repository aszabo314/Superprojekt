# WORKLOG

## State
- Updated: 2026-12-18 (user changes F1 and F2 after the run, see the section "User changes after the build" at the end of this file; before that the audit of 2026-12-17, section "Audit")
- User changes beyond the original spec: F1 (surfaces are coloured per pixel), F2 (code compaction, no change of behaviour)
- Run status: FINISHED
- Prompt: P9
- Task: none; all prompts P0 to P9 are done
- Last completed: P9 (all 11 tasks; DONE WITH OPEN PROBLEMS, O1)
- Build: server OK, client OK (no FS0049, FS0025, FS0026)
- Self-test: SUMMARY passed=19 failed=1 notrun=0 (T13 FAIL, row P4 only, open problem O1; unchanged since P2)
- Check-explain: PASS. Save endpoint check (P9 verification 3): PASS
- Smoke: 28 passed, 1 failed (`office-optimize`: 1359 W is not lower than 1264 W, O1); bench 67.5 ms, limit 100 ms
- Last commit: 69e1513 "P9: Scenarios and finish" (the final summary follows in a commit of its own)
- Open problems: 3
- Next step: none. A human reads the final summary at the end of this file

## Project state
- Projects and modules that exist: `src/Lightsim` complete (19 files, see CLAUDE.md). `src/Superserver`: SimCache, QueryHandlers (tryQuery, columns, explain with suggestions, jointmap, optimize, saves, logs, selftest), Handlers, Program (`--selftest`, `--dump-preset`, `--check-explain`). `src/Superprojekt`: Api, Query, CameraModel, OrbitController, Model, LineShader, Primitives, Derive, Messages, UpdateHelpers (Columns, Requests, Explain, JointMap, Optimize, PreviewColumns, Reference, Log, Files, Script, Bench), Update, SceneGraph, GuiTopBar, GuiPanels, GuiOverlays, View, ShaderCache (regenerated in P9). `scaffold-reference/` is deleted.
- Endpoints that exist: `POST /api/sim/columns`, `POST /api/sim/explain`, `POST /api/sim/jointmap`, `POST /api/sim/optimize`, `GET /api/saves`, `GET /api/saves/{name}`, `PUT /api/saves/{name}`, `POST /api/logs`, `GET /api/selftest` (table in CLAUDE.md, section Server).
- UI features that are reachable: everything of SPEC sections 7 to 10; the list with the place of each item is in the prompt report of P9.
- Tests: T1 to T20 implemented. 19 PASS, T13 FAIL (row P4, see O1). `--check-explain` PASS. Smoke: 29 cases, 28 PASS, `office-optimize` FAIL (O1).
- Verified in a browser / not verified: see the prompt reports P3 to P9 and the final summary. All browser checks ran in headless Chrome; from 03:17 on 2026-12-17 with its OpenGL backend (Finding 16). Not verified: V3 and V9 pictures (selectable, not looked at), a preview in the hall from the Explain tab, the unit switch in the scenario plot, many scenarios, touch input, hi-dpi, a browser with a window.
- Reductions in effect: none
- Tuning in effect: shelf height 2.1 m instead of 2.2 m

## Status
### P0 Shell and plumbing: DONE
- [x] 1 Baseline
- [x] 2 Verify list
- [x] 3 Shared library
- [x] 4 Self-test switch
- [x] 5 Remove the mesh pipeline from the client
- [x] 6 Remove the mesh pipeline from the server
- [x] 7 Shell behaviour
- [x] 8 Frustum
- [x] 9 Smoke script
- [x] 10 Documentation

### P1 Core A: DONE
- [x] 1 Types.fs
- [x] 2 Catalog.fs
- [x] 3 Emission.fs
- [x] 4 Layout.fs
- [x] 5 Rays.fs
- [x] 6 Bounce.fs
- [x] 7 Sim.fs
- [x] 8 Fields.fs, first part
- [x] 9 Edit.fs
- [x] 10 Json.fs
- [x] 11 Presets.fs
- [x] 12 SelfTest.fs

### P2 Core B: DONE WITH OPEN PROBLEMS
- [x] 1 Fields.fs, complete
- [x] 2 Region.fs
- [x] 3 Attribution.fs
- [x] 4 Optimizer.fs
- [x] 5 Suggest.fs
- [x] 6 Display.fs
- [x] 7 Pick.fs
- [x] 8 Panels.fs
- [x] 9 Preview helpers (`Suggest.preview`, `Region.remap`)
- [x] 10 SelfTest.fs
- [x] 11 Tuning (one change; T13 row P4 cannot be tuned, O1)

### P3 Server API and viewer: DONE WITH OPEN PROBLEMS
- [x] 1 Server: SimCache.fs, POST /api/sim/columns, --dump-preset
- [x] 2 Client query wrapper
- [x] 3 Model fields, adaptify
- [x] 4 Start: URL parameters, preset, columns, #loading-done
- [x] 5 Scene graph: surface node, box edges, light markers
- [x] 6 Display modes, exposure, zones toggle
- [x] 7 Legend widget and legend editor
- [x] 8 Camera: left-button rule, keys Home and T, rest pose
- [x] 9 Picking and hover readout
- [x] 10 Preset menu
- [x] 11 Status bar
- [x] 12 Bench
- [x] 13 Smoke cases

### P4 Editing tools: DONE
- [x] 1 Model and messages, adaptify
- [x] 2 Layout: tool buttons, undo/redo, mounting points toggle, left panel, right panel with tabs
- [x] 3 Every edit through Edit.fs, History
- [x] 4 Select tool, selection outline
- [x] 5 Move a light
- [x] 6 Move a box
- [x] 7 Place tools
- [x] 8 Properties tab
- [x] 9 Keys
- [x] 10 Undo and redo
- [x] 11 Reflectance sliders
- [x] 12 V7
- [x] 13 Script `edit1`, smoke case `office-edit`

### P5 Zones and paint: DONE
- [x] 1 Model: ActiveZone, adaptify
- [x] 2 Zone list in the left panel (add, edit, delete)
- [x] 3 Brush radius slider
- [x] 4 Paint tool (`#tool-paint`, key P)
- [x] 5 Live update during a stroke, one undo step per stroke
- [x] 6 Modes V0, V2, V3, V6, V9 react to zone and target changes
- [x] 7 Script `paint1`, smoke case `office-paint`

### P6 Probe and Explain (Q1): DONE WITH OPEN PROBLEMS
- [x] 1 Server (`explain`, `jointmap`)
- [x] 2 Client queries, throttle and generation guard
- [x] 3 Model (`Region`, `Preview`, `ExplainVM`), adaptify
- [x] 4 Probe tool, key R, probe radius slider, region highlight
- [x] 5 URL parameters `probe` and `tab`
- [x] 6 Explain tab (blocks A to D)
- [x] 7 Links and tint
- [x] 8 Preview without
- [x] 9 V8 joint map
- [x] 10 Script `previewSB1` and smoke cases

### P7 Cost and optimizer (Q2): DONE WITH OPEN PROBLEMS
- [x] 1 Server (`optimize`)
- [x] 2 Client query, one request in flight
- [x] 3 Model (`CostVM`), adaptify
- [x] 4 Cost tab (blocks A to E)
- [x] 5 Apply as one undo step
- [x] 6 Unit switch
- [x] 7 Modes V4, V5, V9 against the Cost tab
- [x] 8 Script `optimize1` and smoke cases

### P8 Suggestions: DONE
- [x] 1 Server (list 1 in `explain`)
- [x] 2 Client requests with `suggestions: true`
- [x] 3 Model (`SuggestVM`), adaptify
- [x] 4 Suggestions tab (list 1, list 2)
- [x] 5 Ghost on row hover
- [x] 6 Preview of a suggestion
- [x] 7 Apply
- [x] 8 Script `applyFirst` and smoke cases

### P9 Scenarios, files, log, help, finish: DONE WITH OPEN PROBLEMS
- [x] 1 Server (saves, logs, selftest)
- [x] 2 Model, adaptify
- [x] 3 Scenarios tab
- [x] 4 V10 reference
- [x] 5 Save and load
- [x] 6 Session log
- [x] 7 Help overlay
- [x] 8 Script `scen1` and smoke case
- [x] 9 Cleanup
- [x] 10 Documentation
- [x] 11 Definition of done

## Assumptions and decisions
| # | Where | Question | Assumption taken | Alternatives | How to revert |
| --- | --- | --- | --- | --- | --- |
| A1 | P0 | The user's instruction for this run says old project code may be discarded and anything may be rebuilt. BINDINGS section 12 says removed files move to `scaffold-reference/` until P9. | Follow BINDINGS: move to `scaffold-reference/` in P0, delete in P9. | Delete at once. | `git mv` back. |
| A2 | P0.3 | Lightsim must have "no package dependency", but the client pins FSharp.Core through Paket with `DisableImplicitFSharpCoreReference`. | Lightsim gets a `paket.references` holding only `FSharp.Core`, so all three projects resolve the same FSharp.Core. No other package. Paket dependency and lock files are not edited. | Implicit FSharp.Core of the SDK (risk: version conflict NU1605 in the client). | Remove `paket.references` and the Paket import from `Lightsim.fsproj`. |
| A3 | P0.3 | Debug builds of numeric F# code are slow and T17 measures budgets in the server process started by `dotnet run`. | `Lightsim.fsproj` sets `Optimize=true` in every configuration. | Run the self-test with `-c Release`. | Remove the property. |
| A4 | P0.9 | puppeteer is not installed anywhere in the repository; a full `puppeteer` install downloads a browser into `~/.cache`, outside the repository. | `tools/package.json` depends on `puppeteer-core` (no browser download). `tools/smoke.js` uses the browser at `PUPPETEER_EXECUTABLE_PATH`, else the newest Chrome in `~/.cache/puppeteer`, else the system Chrome. | Full `puppeteer`. | Change the dependency in `tools/package.json`. |
| A5 | P0.5 | P0 task 5 asks for a type check after each removed file. | All files of the table in BINDINGS section 12 were rewritten in one pass and checked with one client type check at the end (0 errors, no FS0049/FS0025/FS0026). The removed union cases have no remaining mention (grep). | One build per file. | – |
| A6 | P0.5 | `MeshData.fs` keeps only `Http.client` and `ApiConfig`. | Renamed to `Api.fs`; `ApiConfig.urlParam name` reads any URL parameter. | Keep the old file name. | `git mv` back. |
| A7 | P0.6 | The server no longer uses Embree or any Aardvark type. | `Aardvark.Init()` removed from the server `Program.fs` (package references stay). | Keep the call. | Re-add the line. |
| A8 | P0.9 | `dotnet run` with the launch profile opens a browser window. | `tools/smoke-run.sh` starts the built server without the launch profile on :8002 (Development environment, needed for the static web assets of the client), runs `tools/smoke.js`, stops the server. | Start the server by hand. | Delete the script. |
| A9 | P1.1 | Representation of zone assignments and view settings in memory. | Zones are referenced by index into the zone array everywhere in memory (room paint: one `int[]` per room face; boxes: `FaceZones : int[5]` in the face order top, side_x0, side_x1, side_y0, side_y1). JSON uses zone ids and face names as in SPEC 10.1. `View.Mode` is an int 0..10, `View.Unit` a union; `View.Legends` holds only the modes that differ from their default, as in the JSON. | Zone ids in memory. | Change `Types.fs` and `Json.fs`. |
| A10 | P1.2 | Unknown box kinds and the kind of the test boxes of T4/T5. | The test boxes use kind `cabinet` with explicit sizes. `Catalog.boxKind` falls back to the desk material for an unknown key. | A dedicated test kind. | `Presets.fs`. |
| A11 | P1.4 | Is a mounting point on the edge of a fixed box footprint blocked? | Yes, the footprint test is inclusive. | Strict. | `Layout.mountBlocked`. |
| A12 | P1.8 | "Store per-texel results as float32" versus the 1e-9 tolerance of T11. | The stored matrices (Adir, Aind, Blk, W, F) are float32. Derived per-texel fields (E and later gains, cost) are computed and kept as 64-bit arrays; they are never stored or sent. | float32 fields. | `Fields.fs`. |
| A13 | P1.9 | Adding a box of a fixed kind (column) under an installed light. | Refused with "A light is mounted above this position." (blocked mounting points accept no light). | Allow it and let the box block the light. | `Edit.addBox`. |
| A14 | P1.9 | Rotating a box whose rotated footprint leaves the room. | Refused (no clamp), as SPEC 8.7 says "if the result is valid". | Clamp into the room. | `Edit.rotateBox`. |
| A15 | P1.9 | Colour of a new zone. | `zoneColors[(zone counter - 1) mod 6]`; the presets use the first three colours for Z1 to Z3, so the next zone gets the fourth. | Count existing zones. | `Edit.addZone`. |
| A16 | P1.12 | T5 needs shap/sole/joint, but Attribution.fs belongs to P2. | In P1 the test computes the three values for its single texel directly from the ray record. P2 switches it to `Attribution`. | – | – |
| A17 | P1.12 | T11 "same for a file with two scenarios". | File: current = office with three edits, scenarios = office and hall, reference set. The test compares E (after a full simulation of both versions) and the zone assignment for all three states, plus ids, names, summary and reference. | – | – |
| A18 | P1.7 | Form of the cache keys. | `Sim.geometryKey` = SHA-256 (hex) over the listed values in round-trip number format; `Sim.lightKey` = geometry key + type + mounting point + yaw. | Plain string key. | `Sim.fs`. |
| A19 | P2.2 | BINDINGS 4.1 names three region descriptors (disc, zone, deficit). The planted cases P5 and Baseline are "top faces of the K4 / K3 desks", four faces, which none of the three can express. | A fourth descriptor `Faces of string[]` (JSON kind `faces`, list of face keys). All named regions except H1 use it. The probe tool only produces disc and zone. | A disc per desk (cannot be one region). | `Region.fs`. |
| A20 | P2.5 | List 1: "Discard candidates with gain < 5 % of the deficit" and "REMOVE_BOX: range sole to joint, ranking uses sole". Boxes that block only together have sole = 0 and would never be listed (double shelf row of P1). | A REMOVE_BOX candidate is discarded when its joint value (upper end of the range) is below 5 % of the deficit. Coverage and ranking use sole, as written. | Discard by sole. | `reach` in `Suggest.list1`. |
| A21 | P2.5 | Details that SPEC 9.3 leaves open. | ADD uses yaw 0; MOVE keeps type and yaw of the light and never proposes its own mounting point; "nearest" is the horizontal distance of the mounting point to the region centroid, ties by light index; the final sort key "id" is the light id (RAISE, MOVE), type key (ADD) or box id, then the mounting point index. Target of a region texel without a zone is the reference level (SPEC 9.1) also for the suggestions. | – | `Suggest.fs`. |
| A22 | P2.4 | Details of the optimizer that SPEC 6.6 leaves open. | The momentum index n restarts at 1 for every mu. Target texels with T' = 0 (no unlocked light reaches them) impose no constraint. Without any constraining texel all unlocked lights go to 0. Polish order: descending cost, ties by light index. Zone costs run the optimizer once per zone in parallel. | – | `Optimizer.fs`. |
| A23 | P2.7 | Picking of light markers. | A marker is hit inside its rectangle, at least 0.15 m half size (a 0.2 m spot marker is otherwise hard to hit). Markers come first in the pick order even when a box is in front, as BINDINGS section 7 orders it. | Exact marker size; occlusion test. | `Pick.fs`. |
| A24 | P2.6 | Unit switch in V4 and V5. | Colours are mapped in W/m², so the picture does not change with the unit. The legend labels and the unit text are converted. | Convert values and legend range. | `Display.legendInfo`. |
| A25 | P2.6 | Smooth colours at the border between texels a mode shows and grey texels. | The corner colour is the mean of all valid texels of the face that touch the corner, grey ones included (same as bilinear filtering of a texture). | Average only shown texels. | `Display.colors`. |
| A26 | P2.10 | T10 "feasible". | Brute force and optimizer result use the feasibility of the repair step, E >= T' · (1 − 1e−6). | Strict E >= Tgt for the brute force. | `SelfTest.t10`. |
| A27 | P2.10 | T13 wording. | "Within 2.5 m of the region centroid" and "the 6 lights nearest to the centroid" use the horizontal distance of the mounting point. "Fulfilment does not drop" is the global fulfilment. "Overshoot power of the region" is the sum of a_i · over_i over the region. | – | `SelfTest.t13`. |
| A28 | P2.10 | T17 measuring method. | Each operation runs once as warm-up, then three times; the median is reported. "Attribution of region P1" covers region resolution, region statistics, attribution and the Explain view model. "Fields plus colours" is `Fields.compute` plus `Display.colors` in V2 after one dimming change. | Single cold run. | `SelfTest.t17`. |
| A29 | P2.9 | Where the preview helper lives and how the region is found in the simulated copy. | `Suggest.preview` (server side, uses `Sim.buildAll`). The region texels are mapped to the new layout by face key and grid size (`Region.remap`); texels of faces that no longer exist are dropped. | – | `Suggest.fs`, `Region.fs`. |
| A30 | P2.8 | Shape of the view models. | `Panels.fs` returns records with formatted strings for text and plain numbers for bar geometry. Rows "other (n)" carry an empty id. The Explain view model also carries the links and occluder tints of block E. The busy indicator and the duration of the last recompute are client state and not part of `StatusVM`. | – | `Panels.fs`. |
| A31 | P3.3 | How the client holds megabytes of columns in an Elm model whose fields Adaptify wraps in `cval`s. | `Model.Sim` is `[<NonAdaptive>]`; the payload records `SurfaceGeo`, `MarkerGeo`, `Derived` are `[<ReferenceEquality>]`. A `cval` compares old and new value structurally on every model update; with the columns in an adaptive field every message (hover, key) cost about 400 ms. The view reads what it needs from small mirrored fields (`ViewSettings`, `Legend`, `StatusVM`, `SurfaceGeo.Count`). | Wrapper classes around the payload. | `Model.fs`, then `./adaptify.sh`. |
| A32 | P3.3 | Where the derived data (fields, colours, markers, status, hover) is computed. | `Derive.refresh old new`, called by the reducer after every message that changed the model; it recomputes only the stages whose inputs changed (reference comparisons) and keeps a non-adaptive cache `Model.Derived`. While the columns do not belong to the current geometry (request in flight) the previous picture stays and the hover readout is cleared. | Adaptive values in the view. | `Derive.fs`. |
| A33 | P3.5 | Format of the vertex colours. | One float32 per vertex, r + 256 g + 65536 b, unpacked in the vertex shader (`Surface`, attribute `TexelColor`). `Display.packed` produces it directly; `Display.colors` (RGBA bytes, the name of BINDINGS) is derived from it. Checked: the byte output of `Display.colors` is identical to the P2 implementation for both presets, V0 to V10, zones on and off (44 buffers, SHA-256). | RGBA byte attribute. | `Display.fs`, `LineShader.fs`. |
| A34 | P3.5 | Look of box edges and light markers. | Box edges: ink at 40 %, 1 px, depth tested. Light marker: rectangle of the light type colour, brightness 35 % + 65 % · d, 2 cm under the emitting point; PENDANT gets a line to the ceiling; a locked light gets an ink outline. | – | `Derive.markers`, `Derive.edges`. |
| A35 | P3.6 | Place of the exposure slider (P3 has no left panel yet). | Top bar, next to the Zones toggle. Moves to the tool options when the panels exist. | – | `GuiTopBar.fs`. |
| A36 | P2.6 / P3.6 | "Blends the zone color at 35 % onto target texels in V0": before or after shading? | After shading: 65 % shaded colour + 35 % plain zone colour, so a zone stays visible where it is dark. Side effect: dark target areas look lighter than without zones (hall aisles: mean luma 79 with zones, 61 without). | Tint the base colour before shading. | `Display.packed`. |
| A37 | P3.8 | Camera details. | Limits through the range fields of the scaffold controller (elevation 5° to 89°, distance 1 m to 3 room diagonals), set at every preset load together with the default pose (`OrbitState.pose`, no animation). Home and T animate. T keeps focus and distance. F moves the focus to the room centre at z = 1 m (nothing is selectable yet). The orbit speed of the scaffold (0.005 rad per pixel = 0.29°) is kept for "0.3° per pixel". | – | `Update.fs`, `OrbitController.fs`. |
| A38 | P3.9 | Hover readout. | Computed on the CPU with `Pick.pick` from the Dom pointer position (no GPU pick), only while no button is down. Title of a room face is "room · floor" (object id and kind are the same word). The readout follows the pointer. | GPU pick buffer. | `View.fs`, `Panels.hoverTexel`. |
| A39 | P3.12 | What the bench measures and how a dimming change is recomputed. | `#bench` = median over 10 steps of the time from the dimming message to the end of the next rendered frame; `data-compute` = median of the recompute alone. A change of dimming levels only goes through `Fields.redim` (new in `Fields.fs`): it updates the four sums for the changed lights and reuses the rest of `Fields.compute`. Checked against `Fields.compute`: after 2000 random dimming steps on the office the largest difference of E is 4e-12 lx and cause, status and removal counts are identical. | Full `Fields.compute` per step (measured: 137 ms per step in the browser, over the limit). | `Derive.refresh` (drop the `onlyDimming` case). |
| A40 | P3.13 | Smoke cases beyond the table of P3. | `shell` is kept. Added `office-V6-top` and `hall-V1-top`: same URL as the base case, then key T (see O2 and the P3 report). The cases of the table are unchanged. | – | `tools/smoke.js`. |
| A41 | P3.1 | Size of the server cache and the error codes. | Geometry: 4 entries. Columns per light: 256 MB, least recently used first. A body that is not a complete scene answers 400 (`Json.readState` raises `FormatException`; `tryQuery` also maps `InvalidOperationException`). More than MAX_OCCLUDERS boxes answers 400. | – | `SimCache.fs`, `QueryHandlers.fs`. |
| A42 | P4.5 | How the client knows which columns it has to ask for. | `UpdateHelpers.Columns.sync scene colLights`, called by the reducer after every message that changed lights, boxes or the room and after every response. The model keeps `ColLights`: for every held column set the light (type, mounting point, yaw) it was computed for. Geometry (boxes, room, texel size, mount grid, by reference) other than that of the latest request for all columns → all columns, Busy. Otherwise one request per light whose columns are missing or belong to another configuration, at most one in flight per light; when it lands and the light has moved on, the next one goes out ("latest position wins"). A failed configuration is not asked for again. Until a response arrives the picture keeps the old columns of that light. | Explicit request per edit kind in the reducer. | `UpdateHelpers.fs`, `Update.update`. |
| A43 | P4.10 | Undo, redo and preset load. | Undo and redo ask for all columns (BINDINGS 4.4), also when only a light changed. A preset load is an undo step (the first load at start is not). Undo and redo keep the current view settings and the selection if its object still exists. | Per-light requests after undo. | `Update.restore`, `Update.loadPreset`. |
| A44 | P4.5 / P4.8 | One undo step per drag. | Messages `Live op` (applied, not in the history), `CommitLive` / `ToolUp` (close the step). The scene before the first live change is kept in `Model.Pending`; a drag that ends where it started leaves no step. Used by the light drag and the dimming slider. Every other edit is `Commit op`. | – | `Update.fs`. |
| A45 | P4.6 / P4.7 | Ghost colours and what an invalid candidate does. | White single stroke when valid, #e74c3c when invalid (BINDINGS and the mark convention of CLAUDE.md; SPEC 8.3 says green and red). Moving: releasing over an invalid place leaves the box where it was, without a message. Placing: a click on an invalid place adds nothing and shows the reason of `Edit.addBox` as a toast (SPEC 8.3 says "the status bar shows the reason"; the prompt says Error → `showToast`). A box drag starts after 3 px of movement. | Green ghost. | `Derive.overlays`, `View.fs`. |
| A46 | P4.7 | Details of the place tools. | A click on a palette entry selects the type or kind and activates its place tool. The tool stays active after a placement; the placed object becomes the selection. Escape returns to the select tool (after closing the legend editor, if open). The hover readout stays on in all tools. | – | `Update.fs`, `View.fs`. |
| A47 | P4.4 | Deselecting. | A left click (movement of at most 3 px) on a room face or the background with the select tool clears the selection; a drag from there orbits and keeps it. A fixed box (column) can be selected; it has no Rotate and Delete. | – | `View.fs`. |
| A48 | P4.5 | Mounting point crosses. | 0.15 m, #777777, 1 px, 1 cm under the ceiling, depth tested; blocked points are not drawn. Shown while the light tool is active, a light is selected or the "Mounting points" toggle is on. | – | `Derive.mounts`, `Derive.overlayStage`. |
| A49 | P4.8 | Properties tab. | View models `Panels.lightProps` and `Panels.boxProps` (new in `Panels.fs`). Light: dimming in percent, step 1; removal check "safe" or "n target texels fall below their level"; utilisation and power from the fields of the current picture. Box: zone of the top face as a dropdown of the zone names and "none". "Show contribution" sets V7, "Show blocked light" sets V8 (its picture needs the joint map of P6). The tab content is computed only while the tab is open. | – | `Panels.fs`, `GuiPanels.fs`, `Derive.propsStage`. |
| A50 | P4.9 | Keys. | `[` and `]`: ±5 % of the selected light, one undo step per key press, accepted with any modifier (AltGr layouts). Ctrl or Cmd + Z undo; Ctrl + Y or Ctrl/Cmd + Shift + Z redo. Y: rotate the selected box or toggle the yaw of the selected light. K: lock. Delete and Backspace: delete the selection. F: focus on the selected light (its emitting point) or box (its centre), otherwise the room centre at z = 1 m. Keys typed into a text field or a dropdown do not reach the handler. | – | `View.fs`. |
| A51 | P4.11 | Reflectance sliders. | 0.05 to 0.90, step 0.05 (the clamp of `Edit.setReflectance`). While dragging only the number beside the thumb changes (DOM); the release is one `Commit (SetReflectance …)` and asks for all columns. | – | `Primitives.releaseSlider`, `GuiPanels.fs`. |
| A52 | P4.13 | Script runner and the smoke case. | `script=edit1` dispatches, after the first picture: active light type PANEL, add a light at mounting point 6 · Nx + 10 (= 76 at (16.5, 10.5) in the office), select tool. A hidden `#script-done` appears when the script was processed and no request is in flight; the smoke script waits for it. `office-edit` compares `#status-power` with the value of `office-V0` read in the same run (it runs that case itself if it was not asked for). | Fixed expected value 1316 W. | `UpdateHelpers.Script`, `tools/smoke.js`. |
| A53 | P4.2 | Layout. | Left panel 216 px, right panel 324 px, both between top bar and status bar; the render control is `position: fixed` between them (never hidden, never resized by content). Legend, legend editor, scale bar and orientation indicator moved inside the viewport; the hover readout flips at the viewport edge. The exposure slider moved from the top bar to the left panel ("Shaded view"). | – | `style.css`, `GuiPanels.fs`. |
| A54 | P5.1 / P5.2 | Active zone and zone form. | `ActiveZone` holds the zone id (indices shift when a zone is deleted or an undo brings one back); it is cleared when its zone disappears. A new zone becomes the active one. The form is inline in the left panel (name, target; OK, Cancel); its open state is `Model.ZoneForm`, the typed text stays in the DOM until OK. A refused input (empty name, target not above 0, not a number) shows a toast and keeps the form open. Edit and Delete act on the active zone. Add, edit and delete are one undo step each. | A browser prompt. | `GuiPanels.zoneList`, `Update.fs`. |
| A55 | P5.4 | Paint tool details. | The stroke paints where the pointer is over the face it started on (pick through the scene: nothing is painted through a box or on another face). Alt erases (zone −1), also for a click on a box face and for Shift + click (clears the face). Without an active zone every press on a face shows the toast "Choose a zone in the zone list first." and does nothing, also with Alt held, as the prompt says. A press on the background orbits; a press on a light does nothing. | Erasing without an active zone. | `View.fs`. |
| A56 | P5.4 | Brush ring. | A white single-stroke ring of the brush radius follows the pointer over room faces while the paint tool is idle. It is hidden during a stroke, so that a pointer move that paints nothing sends only the paint message, which returns the same model instance. Not asked for by the prompt; added so that the radius is visible. | – | `Derive.overlays`, `View.fs`. |
| A57 | P5.5 | Cost of a paint step. | Zone, paint and target changes leave E untouched, so they go through `Fields.redim` like a dimming change (copy of the sums, then the zone-dependent part) instead of `Fields.compute`. Measured in the browser: 43 ms per paint step on the office ("last recompute"). | Full recompute. | `Derive.sameLightColumns`. |
| A58 | P5.4 | A zone on a box face must not ask the server. | P4 compared the box array by reference to decide on a request for all columns; a zone on a box face replaces the box record. `Columns.sync` now compares `Sim.geometryKey` when the references differ (the key has positions, sizes and kinds only). Found in P5; the P4 dropdown "Zone of the top" had sent an unnecessary request. | – | `UpdateHelpers.Columns.sync`. |
| A59 | P5.7 | Script and smoke case. | `paint1`: add zone "Test" (300 lx), fill room face `wall_y1` with it. The wall is visible from the default camera, so script and checklist are unchanged. `office-paint` additionally checks in the page that the zone list has four rows and the last one is "Test". | – | `UpdateHelpers.Script`, `tools/smoke.js`. |
| A60 | P6.1 | Wire format of a region and of the two answers. BINDINGS 4.1 names the region kinds disc, zone and deficit; the named regions P1 to P5 and BASE of `Region.fs` are lists of whole faces. | Region: `{"kind":"disc","face":key,"center":[x,y,z],"radius":r}`, `{"kind":"zone","zone":id}`, `{"kind":"deficit"}` and, as an extension, `{"kind":"faces","faces":[keys]}`. `explain` answers `{"occluders":[{"id","shap","sole","joint"}],"suggestions":null}` (the `suggestions` flag of the request is read and ignored). `jointmap` answers binary: "LMAP", int32 N, N × float32 (lx). Unknown box: 404. Malformed region: 400. | Send texel indices instead of the extension. | `Json.writeRegion/readRegion`, `Sim.encodeMap/decodeMap`, `QueryHandlers`. |
| A61 | P6.2 | BINDINGS 4.4 limits `explain` to one request per 80 ms "during a probe drag". | The limit applies to every trigger (drag, key repeat on a dimming level, edits): a request inside the window is queued and replaces the queued one, the latest inputs are sent when the window ends, an answer of an older generation is dropped. Measured in the browser: 25 requests for 30 pointer moves in 6.7 s; 6 requests for 6 dimming key presses 150 ms apart. | Throttle only the drag. | `UpdateHelpers.Explain`. |
| A62 | P6.6 | When is the occluder part asked for. | Only while the Explain tab is open: when it opens, and when lights, boxes, room, zones, paint or the region changed. The previous answer is cleared at once, so the table shows "computing" and never the shares of another region. Nothing is requested while the tab is closed. | Keep the old rows until the answer. | `Update.update`. |
| A63 | P6.6 | Text of `#explain-cause` and the words beside it. | The element holds the code (DIM, OCC, DIM_OCC, COVERAGE, MET) on the colour of the cause class; next to it the readable name (Dimming, Occlusion, Dimming and occlusion, Coverage, Target met), as in the V6 legend. | Code only. | `GuiPanels.causeCode/causeText`. |
| A64 | P6.6 | "With an empty region the tab uses the deficit region." | Applied to both cases: no region set, and a region that resolves to no texel after a recompute (its box was moved or deleted, another preset was loaded). The second kind is dropped (`Region = None`) and the occluders are asked for again. Without this the tab said "No target texel has a deficit" under the label "probe region". | Keep the region and show an "empty region" state. | `Update.update`. |
| A65 | P6.4 | Probe tool details. | Press on a room or box face: disc on that face, centre = hit point, radius = probe radius at that moment; the disc follows the pointer during the drag, also onto other faces. Shift + click: zone of the texel under the pointer (no zone: toast "This spot has no zone."). Press on the background orbits. A white single-stroke ring shows the radius while the tool is idle. The radius slider changes the next region, not the current one. Escape order: legend editor, preview, region, tool. | Radius change resizes the current disc. | `View.fs`. |
| A66 | P6.7 | Links and tint. | One line from the region centroid to every sample position of the TOP_N lights of the table; colour by the blocked fraction as SPEC 9.1 says; width 1 to 4 px by potential; core over an ink outline, no depth test. Hovering a light row shows its links at full strength and the others at 25 % (not asked for; makes a row findable in the viewport). Tints go into the colour buffer. Both only while the tab is open and a probe region is set; no tints during a preview. | – | `Panels.explain`, `Derive.overlays`. |
| A67 | P6.8 | Preview design. | `Model.Preview` holds the temporary scene (scene without the box) and, once the answer is there, its own layout and columns; scene, columns and history are untouched. Predicted gain = the "alone" value (sole) of the box from the occluder answer (direct light only); simulated gain = mean E over the region in the preview minus in the scene, texels matched by face key. While a preview is set: every message that changes the scene (edits, undo, redo, preset load) is refused with the toast "Apply or cancel the preview first.", a left drag only orbits, hover and ghosts are off, the Explain tab keeps the numbers of the scene. Apply = `Edit.deleteBox` as one undo step and adopts the columns of the preview (no second request). A fixed box can be previewed; Apply is disabled for it. A second "Preview without" replaces the first. | Apply sends a normal delete and waits for the columns again. | `Update.fs`, `Derive.shown`. |
| A68 | P6.8 | Region texels on the previewed box itself. | They have no counterpart in the preview scene; both means leave them out. Probed with SB1:top painted into the Desks zone: predicted +6 lx / simulated +6 lx with and without the paint (display resolution 1 lx; the code before this change was not run on this case). | Compare the two regions as they are. | `Derive.simStage`. |
| A69 | P6.9 | V8 with a selected box. | The joint map is asked for when V8 is active and a box is selected, and again when lights or boxes change. Until the answer arrives the view keeps g_occ. Legend and unit are those of V8. | – | `Update.update`, `Derive.jointBox`. |
| A70 | P6.6 | Width of the right panel. | 420 px instead of 324 px, so that the lights table (light, type, dim, direct, indirect, blocked, headroom, distance) fits without clipping; the bar of each table row runs under its numbers. The viewport is 96 px narrower; scale bar, orientation indicator and banner follow. | Horizontal scrolling in the table. | `style.css`. |
| A71 | P6.10 | Smoke cases beyond the prompt. | `office-P1-top` and `hall-H1-top` (key T) in addition to the five cases of the prompt: from the default camera the shelves hide the P1 desk top and rack R2 hides the H1 disc (same nature as O2). The five prompt cases are as specified. For `tab=explain` the script waits until `#explain-cause` has text and "computing" is hidden; `office-preview` also checks that a simulated gain in lx is shown. | – | `tools/smoke.js`. |
| A72 | P6 verification 3 | Form of `--check-explain`. | `--check-explain [url]` posts the office preset with the zone region Z1 to a running server (default `http://localhost:8002`) and compares Σ shap with the area-weighted mean of g_occ over Z1 from `Sim.buildAll` + `Fields.computeFull` in the same process (the path of T6). Exit code 0 PASS, 1 FAIL, 2 NOT RUN (server not reachable). | Start the server inside the switch. | `Program.fs` of the server. |
| A73 | P6 | Requests in flight and the script marker. | `UpdateHelpers.Requests` counts explain, jointmap and preview requests that have not landed in the reducer; `#script-done` waits for it and for the columns. `#status-busy` still shows only the columns of the scene; a running preview shows "(computing)" in its banner. | Show Busy for all requests. | `UpdateHelpers`. |
| A74 | P7.1 | Details of the `optimize` wire format. | `d` holds a level for every unlocked light (locked lights keep theirs and are left out). `zoneCosts` must be present and a boolean; a missing or other value answers 400. With `true` the levels are returned as well, the client ignores them. | Default `false` when the flag is missing. | `Json.writeOptimize/readOptimize`, `QueryHandlers.optimize`. |
| A75 | P7.2 | One request in flight, and an answer for a scene that has changed meanwhile. | One request at a time for both buttons ("Optimize dimming", "Compute zone costs"); both are disabled while it runs and show "computing". The answer is compared with the scene content it was asked for (lights, boxes, room, zones, paint by reference); if that changed, or a preview is shown, the result is dropped with a toast. The optimizer is refused under a preview, and a preview is refused while the optimizer runs. | Apply the levels by light id anyway. | `UpdateHelpers.Optimize`, `Update.fs`. |
| A76 | P7.4 | Order and form of the blocks in a 420 px panel. | Order on screen: total and split bar (A), actions and result line (E), surface table (A), zone table with its button (B), region cost (D), light table (C). The actions sit above the tables so that they and the result line need no scrolling past up to 64 light rows. Zone and light rows have two lines: the numbers, then power / overshoot / counterfactual cost for a zone, and a need / over / off bar with its three values for a light; nine or ten columns do not fit once the unit is kWh/a or EUR/a. | One wide table with horizontal scrolling. | `GuiPanels.cost`, `style.css`. |
| A77 | P7.4 | Colours of the split (not in the SPEC). | Needed #2ecc71, overshoot #f39c12, off target #94a3b8, in the split bar and in the bars of the light rows. | – | `style.css` (`.co-need`, `.co-over`, `.co-off`). |
| A78 | P7.4 | "Any state change empties that column." | State = scene content (lights, boxes, room, zones, paint). View settings (unit, mode, legend), selection and region leave the zone costs alone; the unit switch converts them. The result line of the optimizer follows the same rule, so undo removes it. | Empty the column on every message. | `Update.update`. |
| A79 | P7.4 | Cost tab while a preview is shown. | It describes the preview scene, like the status bar and the viewport; the counterfactual column is empty there. (First version: the tab stayed empty when opened under a preview; found by a probe and changed.) | Keep the numbers of the scene, like the Explain tab. | `Derive.costStage`. |
| A80 | P7.4 | Block D "if the region is not empty". | Shown for a probe region only (disc, zone, named), not for the implicit deficit region of the Explain tab. | – | `Derive.costStage`. |
| A81 | P7.6 | Form of the unit switch. | Three buttons in the top bar, `#unit-W`, `#unit-kWh`, `#unit-EUR`, labelled W, kWh/a, EUR/a. A view setting: no undo step, no request. | A menu. | `GuiTopBar.fs`. |
| A82 | P7.7 | How "check V4, V5 and V9 against the Cost tab" was done. | With the library, outside the browser (script in the scratch folder, not in the repository): for both presets the area-weighted sums of the texel values that `Display` reads for V4 (c), V5 (over on target texels, off elsewhere) and V9 (status BINDING or SLACK) against the numbers `Panels.cost` shows (surface table, total, overshoot + off target, power and fulfilled share per zone, fulfilment). 28 comparisons, worst relative difference 2.25e-14. In the browser: the cost of the zone region Desks (block D) equals the power of the zone table (129 W). | Add a self-test (T8 already covers total, split and surfaces). | – |
| A83 | P7.8 | Smoke cases. | `office-cost`: exactly three `.co-zone-row` in `#cost-zones`. `office-optimize`: `#status-power` lower than and `#status-fulfilment` not lower than the values of `office-cost` (run first if not selected), as the prompt says. The power part FAILS (O1) and is left as it is. | – | `tools/smoke.js`. |
| A84 | P7.4 | Rebuilding table rows. | The zone and light tables keep their row elements: one row per position from a mirrored count (`CostZoneRows`, `CostLightRows`), cells read the view model by index. A recompute (paint stroke, dimming key) replaces texts and bar widths only. | Rebuild the rows from the view model each time (25 rows × 12 nodes per step). | `GuiPanels.rowsByIndex`. |
| A85 | P8.1 | The `suggestions` flag of `explain`. | Must be present and a boolean; a missing or other value answers 400 (in P6 the handler did not read it). The client and `--check-explain` always send it. | Default `false`. | `QueryHandlers.explain`. |
| A86 | P8.2 | When the client asks. | Only while a tab reads the answer: the Explain tab (any region), the Suggestions tab (with a region). Opening such a tab asks. The prompt names the events "probe released, Shift + click, `probe` parameter, committed edit"; with both tabs closed these ask nothing, the request goes out when a tab opens. With `suggestions: true` only for a region at rest in a committed scene: `false` during a probe drag and during a live edit (slider or light drag, paint stroke), and one more request with `true` when the drag or the live edit ends. Occluder shares on screen stay while only the list is added. | Ask on every event regardless of the tabs. | `Update.update` (`asksExplain`, `wantsList`). |
| A87 | P8.2 | Answers of other inputs. | Occluder shares and list 1 are dropped as soon as scene content or region change, also while no tab reads them (before: at the next opening of the Explain tab). | – | `Update.update`. |
| A88 | P8.2 | How the reducer knows a probe drag. | New message `DragRegion` for the press and the moves of the probe tool, `Model.RegionDrag`, ended by `ToolUp` (or `SetRegion`). `SetRegion` remains the message for a region that is set in one step. | A flag on `SetRegion`. | `Messages.fs`, `View.fs`. |
| A89 | P8.4 | Ids and form of the tab. | List 1 rows `#sugg-<i>-kind` as specified; list 2 rows `#sugg2-<i>-kind`; `#sugg-note`, `#sugg-list1`, `#sugg-list2`. A row: kind badge and description, then gain, coverage, added power, gain per added watt (hidden when no power is added), side effect (MOVE only), buttons at the lower right. A REMOVE_BOX gain is the range "+378 to +392 lx", one value when both ends round to the same number. "Computing suggestions…" is also shown during a probe drag. | – | `GuiPanels.suggestions`, `Panels.suggestRow`. |
| A90 | P8.5 | Ghosts. | New ghost `LightOutline of Light`: ADD = a light of that type at the mounting point, MOVE = the light at its target, RAISE and REMOVE_LIGHT = the light itself, REMOVE_BOX = the box outline (`BoxGhost`). LOW_UTIL rows show the outline of their light too (not asked for). No ghost while a preview is shown; Preview and Apply clear it. | – | `Update.suggestionGhost`, `Derive.overlays`. |
| A91 | P8.6 | One preview flow for "Preview without" and suggestions. | `Preview` holds a label, the edit as Apply commits it (`Apply`, through `Edit.fs`) and the removed box if any. The preview block moved from the Explain tab to the top of the right panel, so it is visible in every tab (ids unchanged; button text "Apply"). The predicted gain is labelled "direct light only" for ADD, MOVE, REMOVE_BOX and plain for RAISE and REMOVE_LIGHT. | A second block in the Suggestions tab (duplicate ids). | `Model.fs`, `Update.startPreview`, `GuiPanels.previewBlock`. |
| A92 | P8.6 | Predicted gain of a REMOVE_LIGHT preview (list 2 carries no gain). | Minus the contribution of the light to E on the region (probe region, otherwise all texels with a deficit), from its columns on the client. Exact in the linear model, so it equals the simulated gain. | Show no prediction. | `Update.removalGain`. |
| A93 | P8.7 | Apply. | From a row: `Commit (Suggested g)` with `Suggest.apply`; `Columns.sync` then sends what BINDINGS 4.4 prescribes (ADD, MOVE: that light; REMOVE_BOX: all; RAISE, REMOVE_LIGHT: none). From the preview block: the edit is committed and the columns of the preview are adopted, no request. A row Apply is refused while a preview is shown. The "Select" of a LOW_UTIL row and the "Run" of the OPTIMIZE row are `ApplySuggestion` (selects the light) and `RunOptimize false`. | – | `Update.fs`. |
| A94 | P8.8 | "Wait for list 1" in a fixed message sequence. | The script runner changed: a script starts once no column request and no other request is in flight (so list 1 of the URL's region has arrived), and it is polled after every message instead of per frame, because an answer that changes only the panel causes no frame. `applyFirst` is `[ApplySuggestion (1, 0)]`. The smoke script waits for `#script-done` and then for an empty `#status-busy`. All earlier script cases were run again. | A message that waits inside the reducer. | `UpdateHelpers.Script`, `tools/smoke.js`. |
| A95 | P8.8 | Screenshot row "the floor under it brighter than in `hall-V0`". | A rack hides that aisle floor from the default camera. Two more cases show the pair from above: `hall-V0-top`, `hall-H1-apply-top`. | – | `tools/smoke.js`. |
| A96 | P9.1 | Save names and stored bytes. | A name is `[A-Za-z0-9_-]{1,64}`, with or without `.json` in the URL; anything else is 400. The body must parse as a scenario file of version 1 (`Json.fileOfJson`), then it is stored byte for byte; an existing file of that name is overwritten without a question. The list returns file names with `.json`. | Store unchecked bodies; ask before overwriting. | `QueryHandlers.savePath`, `putSave`. |
| A97 | P9.1 | Verification 3 "a put with the name `../x` returns 400". | Checked with the name URL-encoded (`..%2Fx`): 400. The literal path `/api/saves/../x` never reaches the handler: client and server normalise it to `/api/x`, which is 404. | – | – |
| A98 | P9.1 | Log export. | The body must be a JSON array; the server names the file by its own clock (`log-YYYYMMDD-HHMMSS.json`) and answers `{"file": name}`, which the help overlay shows. | – | `QueryHandlers.postLog`. |
| A99 | P9.3 | Scenario ids and counter. | `S` + counter, the counter lives in the model (`ScenarioCounter`; `Types.Counters` has none and the file format has no field for it). After a load it continues behind the highest `S` number of the file. | Add a counter to the state schema. | `Update.nextCounter`. |
| A100 | P9.3 | What Snapshot stores and what Restore replaces. | Snapshot first copies the camera of the viewport into the view settings of the scene (`Edit.setCamera`, no undo step), then stores that state and `Panels.summary`; refused with a toast while columns are in flight. Restore replaces lights, boxes, room, zones and paint as one undo step and keeps the current view settings (mode, legends, unit) and the camera (camera rule of CLAUDE.md). Snapshot, Restore and Load are refused while a preview is shown. | Restore also the display mode and the camera of the scenario. | EditOp `Restore`: `{ state with View = s.View }`. |
| A101 | P9.4 | Reference data. | Marking a scenario sends one columns request for its state; E per face key and grid size is kept in `ReferenceE`. While the answer is on its way, and without a reference, V10 shows the grey fallback with its legend. Marking the marked row again clears the reference; deleting the reference scenario clears it; a loaded file asks for its reference again. Faces whose key or grid size do not match the current state stay grey. | – | `UpdateHelpers.Reference`, `Display.referenceOnLayout`. |
| A102 | P9.5 | Load. | Replaces scene and scenario list, clears history, selection, region and a running preview, applies the camera stored in the file (BINDINGS 7: a file load is an explicit prompt for the camera) and requests all columns. A file of another version or a broken file leaves everything as it is and shows a toast with the reason (BINDINGS 8: messages to the user are toasts; SPEC 10.3 says status bar message). | – | `Update.FileLoaded`. |
| A103 | P9.5 | Save dialog. | A small dialog with a name field, default `lightdemo-YYYYMMDD-HHMM` from the clock of the browser. A name the server refuses keeps the dialog open and shows the rule of the server as toast. Escape closes. | – | `GuiOverlays.fileDialog`. |
| A104 | P9.6 | Content of the session log. | `t` = milliseconds since the client started. `edit` carries a kind and the id of the object; a drag is one event at its end. `region` is written on pointer release and for a region set by Shift + click or by the URL: face keys, centroid, area. `apply` is written for a preview that is applied and for a suggestion applied from its row. `optimize` carries power and fulfilment before and after. "No personal data": texts typed by the user (scenario names, file names, zone names) are never written; rename, save and load carry an id or a count. | Log the names. | `UpdateHelpers.Log.record`. |
| A105 | P9.7 | Help tables. | Camera table from BINDINGS 7 (it replaces SPEC 7.2), key table from SPEC 8.7 with the Escape row extended by "close a dialog, cancel a preview". The self-test text appears in the overlay; "running" until the answer is there. | – | `GuiOverlays.help`. |
| A106 | P9.8 | "and wait" in the sequence `scen1`. | A script is a list of stages; a stage is dispatched when no columns request and no other request is in flight. `scen1`: [Snapshot, RunOptimize], [Snapshot, SetReference S1], [SetMode 10]. | – | `UpdateHelpers.Script.stages`. |
| A107 | P9.3 | Hollow dot of the current state. | Drawn as a ring larger than the scenario dots, so that a scenario equal to the current state stays visible inside it. It does not react to clicks. | Same size, drawn on top. | `.sc-hollow` in `style.css`. |
| A108 | P9.9 | Browser backend of the smoke test. | On macOS `tools/smoke.js` starts the browser with `--use-angle=gl` (OpenGL) instead of the default (Metal), because of Finding 16. Assertions and cases are unchanged. `SMOKE_ANGLE` overrides. P0 to P8 were verified with the Metal backend while the display was awake, P9 with the OpenGL backend. | Keep `default` and accept stalled runs. | One line in `tools/smoke.js`. |
| A109 | P9.9 | "Run precompileShaders if its tooling works here." | The script as written installs puppeteer and downloads a browser into a temporary folder; that was not run. Its `precompile.js` was run from the scratchpad with the installed `puppeteer-core`, the installed browser and a longer time limit. The result replaced `ShaderCache.fs` (5 entries: text, Surface, Surface pick variant, Lines, flat colour). | Keep the stale cache of the old project. | `git checkout 0b882d8 -- src/Superprojekt/ShaderCache.fs`. |
| A110 | P9.9 | Scope of "code without a consumer". | Removed: unused shader modules and helpers of the scaffold, unused CSS rules, unused library functions (list in the log). Kept: Docker, bundle and decimation tooling (BINDINGS 12 says untouched), `precompileShaders.*` and `precompile.js`, `Lines.renderWith` (used by `Lines.render`). | – | – |

## Deviations from SPEC and BINDINGS
| # | Where | SPEC / BINDINGS says | What the code does | Why |
| --- | --- | --- | --- | --- |
| D1 | P2.5 | BINDINGS 3.3 lists `Edit.fs` after `Suggest.fs` and `Display.fs` in the compile order. | `Edit.fs` is compiled before `Suggest.fs`. Order: Types, Catalog, Emission, Layout, Rays, Bounce, Sim, Fields, Region, Attribution, Optimizer, Edit, Suggest, Display, Pick, Json, Presets, Panels, SelfTest. | P2 task 5 requires `Suggest.apply` to go through `Edit.fs`, and the candidate search needs `Edit.mountFree`. F# compiles in file order. |
| D2 | P2.1 | SPEC 6.2, 6.4, 6.5, 6.6: a target is met if E >= Tgt. | "Met" is E >= Tgt · (1 − 1e−6) (`MET_TOL` in `Types.fs`, `Fields.met`). Used for fulfilled share, cause class, target status, removal check and the side effect of MOVE. | The repair step of the optimizer (SPEC 6.6 step 4) guarantees only E >= T' · (1 − 1e−6). With the strict comparison every binding texel of an optimized state would count as UNMET and the fulfilment would drop after "Optimize dimming". No test threshold is affected. |
| D3 | Audit | BINDINGS 4.3 lists the fields of the geometry key: room size, texel sizes, mounting grid, boxes (position, size, kind). | `Sim.geometryKey` also holds the box ids. | A layout names its faces by box id. With the key as specified, a box that was deleted and added again at the same place got the cached layout of the old id and no occluder shares. |

## Tuning changes
| # | Where | Knob (SPEC 11.3) | From | To | Reason | Result |
| --- | --- | --- | --- | --- | --- | --- |
| U1 | P2.11 | 2, shelf height | 2.2 m | 2.1 m | T12 (c) failed at 2.2 m: sole(SB1) = 42.25 lx, simulated gain 36.59 lx, limit 37.02 lx. Cause is the scene, not the code: the direct gain equals sole exactly (+42.24 lx), but the north face of SB1 reflects 14.8 lx onto the desk and the face of SA1 behind it only 6.5 lx, so the indirect part drops by 5.7 lx when SB1 goes. Knob 1 (PANEL flux 5500 to 8000) was scanned first: T12 (c) fails at every value, and 5500 breaks the Baseline and P3. | T12 PASS (sole 73.28, simulated 67.73, limit 64.95). All other rows of T13 unchanged (P1 still OCC with shelves on top). `Catalog.boxKinds`, kind `shelf`. |

## Fallbacks
None. The bench fallback of P3 (flat colours in all modes) was not needed: 60.7 ms with smooth colours. Final state after P9: no fallback and no reduction is in effect. Deviations D1 to D3 and tuning change U1 above are the complete lists of the autonomous run and its audit; what the user asked for afterwards is in the section "User changes after the build".

## Findings for BINDINGS section 9
| # | Assumption | Finding | Consequence |
| --- | --- | --- | --- |
| 1 | Render space is Z up. | TRUE. `OrbitState.create` sets `sky = V3d.OOI`; the coordinate cross draws Z (blue) upward. | Lightsim coordinates are used as render coordinates directly. |
| 2 | Left-button orbit can be switched off per pointer-down. | TRUE with a small change. `OrbitController.getAttributes` emits `PointerDown` for every mouse button and `rotateButton = Button.Left`. The file belongs to the project. | In P3/P4 `getAttributes` stops emitting left-button downs itself; the tool pointer handler emits the left `PointerDown` only when the select tool went down on a room face or the background. P3: done so; verified in the browser (left drag orbits from the floor and from the background, not from a box). |
| 3 | The field of view set in `View.fs` is vertical. | NOT RELIED ON. The scaffold calls `Frustum.perspective 90.0 near far aspect`; in Aardvark the first argument is the horizontal field of view (the scale bar of the scaffold treats it as vertical, which is inconsistent). | The frustum is built explicitly as a `Frustum` record from the vertical field of view 45°: `top = near·tan(22.5°)`, `right = top·aspect`. `Pick.fs` gets the same numbers. |
| 4 | The scene graph of this build has a cull mode. | PROBABLY. `Aardvark.Dom.Core.dll` contains `SceneAttribute.CullMode` and `FrontFace`. Whether the WebGL backend honours it can only be seen in a browser. | P3 tries `Sg.CullMode`; if the screenshot shows both sides, fragment discard is used. P3: TRUE, with a surprise: `Sg.CullMode` works, but the winding is mirrored in the main framebuffer of this backend. With `FrontFace CounterClockwise` and quads that wind counter-clockwise seen from the normal side, `CullMode.Back` showed the outside of the room; `CullMode.Front` is correct. No fragment discard needed. |
| 5 | A flat effect with vertex colors exists. | PARTLY. `Shader.flatColor` in `LineShader.fs` uses a uniform colour. `DefaultSurfaces.vertexColor` of Aardvark.Rendering exists. | P3 adds one small effect for the texel quads (vertex colour, optional single-sided discard). P3: effect `Surface` in `LineShader.fs` (packed colour attribute, see A33). |
| 6 | A per-vertex buffer can be replaced through an adaptive value without rebuilding its node. | TRUE. `meshSurface` binds `BufferView(aval<IBuffer>, typeof<...>)` with `cval<IBuffer>` contents that are swapped in `transact`; `Lines.render` does the same from an `aval` of segments. | Surface colours are an `aval<IBuffer>` mapped from the model field. P3: verified, a dimming step re-uploads only the colour buffer. |
| 7 | A binary HTTP response can be read as a byte array on the client. | TRUE. `MeshData.fetch` uses `Http.client.GetByteArrayAsync`. For POST: `resp.Content.ReadAsByteArrayAsync()`. | Binary wire format as specified. P3: verified with the 6.5 MB response of the office. |
| 8 | Dom pointer handlers with pointer capture work on the main render control. | TRUE. `OrbitController.getAttributes` uses `Dom.OnPointerDown(..., pointerCapture = true)` on the main render control; `GuiPanes.cam2dAtts` does the same on the tiles. | Tool handlers are Dom pointer handlers. P3: verified. Two Dom handlers of the same event on one element both fire. |
| 9 | `GuiOverlays.colorLegend` accepts arbitrary stops and ticks. | PARTLY. Its JS renderer takes title, min, max, a list of evenly spaced colour stops and ticks with a position. Evenly spaced stops cannot draw sharp band edges. | P3 extends the renderer: a stop may carry an explicit offset. Banded legends pass two stops per band with equal offsets at the band edges. P3: the renderer was rewritten (title with unit, class list, stops with explicit offsets, ticks). |
| 10 | The client project can reference a plain `net8.0` F# library. | TRUE (verified by the build in P0 task 3). FSharp.Core comes through Paket, see A2. | Project reference. |
| 11 | URL parameters can be read at start. | TRUE. `Program.fs` uses `Window.Location.GetQuery()`; `ApiConfig.urlDataset` parses `Window.Location.Href`. | URL parameters as specified. |
| 12 | puppeteer is installed for `precompile.js`. | FALSE. `precompileShaders.sh` runs `npm install puppeteer` into a temporary folder each time. Chrome builds exist in `~/.cache/puppeteer` and Google Chrome is installed. Node v22 is present. | `puppeteer-core` is installed under `tools/` (A4). |
| 13 | The server has a writable `data` folder under its content root. | TRUE. `src/Superserver/data/` exists (with `.gitkeep`); the content root is the project folder under `dotnet run`. | `data/saves` and `data/logs` in P9. |
| 14 | (found in P6) A click handler of a child can keep the event from its parent. | FALSE. `Dom.OnClick(callback, ?useCapture, ?preventDefault)` has no stopPropagation; a button inside a clickable row fires both handlers. | The clickable part of a row is a sibling of its button (`.ex-cells`, `display: contents`). |
| 15 | (found in P8) SPEC 9.3 sorts list 1 by coverage first. | For a region whose deficit is caused by dimmed lights (office P3, cause DIM) the list starts with three MOVE and three ADD rows (coverage 100 %); the two RAISE rows (71 %, 27 %; no hardware change) come last. Raising both lights together would close the deficit, but suggestions are single edits. | Implemented as specified. For review. |
| 16 | (found in P9) A headless browser renders independently of the display of the machine. | FALSE on this Mac. After the display went to sleep (03:17), a page in headless Chrome with the Metal backend of ANGLE often presented one frame and then received no animation frame any more: 14 of 23 fresh loads never reached `#loading-done`; OpenGL backend 0 of 18. The page itself stays responsive (timers, requests, DOM). | `tools/smoke.js` uses `--use-angle=gl` on macOS (A108). Whether a browser with a window is affected while the display sleeps or the screen is locked is NOT VERIFIED; nobody looks at it then. |

## Open problems
| # | Where | Symptom | Attempts | Suspected cause | Reduction | Effect on later prompts |
| --- | --- | --- | --- | --- | --- | --- |
| O1 | P2.10, T13 row P4 | After "Optimize dimming" on the office preset the power rises (1264 W → 1359 W) and the six lights nearest to P4 drop only from 6.00 to 5.56 (expected: at most 4.50, power lower). Fulfilment rises 0.875 → 0.927. The first two conditions of row P4 hold (fulfilment 217 %, overshoot > 0). All other rows of T13 pass. | The three knobs of SPEC 11.3 that touch the office, one at a time: (1) PANEL flux 5500, 6000, 7000, 7500, 8000: P4 fails at every value (sum of d 5.6 to 6.0, power 1360 to 1380 W). (2) Shelf height 2.0 to 2.6: fails at every value. (3) Planted dimming level 0.30 to 0.50: fails at every value, the result of the optimizer does not change. Knob 4 (HIGHBAY) does not touch the office. | The algorithm of SPEC 6.6, implemented as written, cannot lower the power in this scene. Step 1 gives a texel with Emax just above its target the full target, and one with Emax just below it 0.9 · Emax. The desks next to the planted cases P1 and P2 (D-K5-01, D-K5-11, D-K6-00, D-K6-01) have Emax from about 370 to above 500 lx, so some of their texels are reachable with a margin of a fraction of a lux. Every light contributes a few lux to these texels (direct or by the bounce), so the repair step scales all lights back to about 100 % and the polish step has no slack. After the run only two texels are binding, one on D-K5-01 and one on D-K6-00. Check: with these four desk tops taken out of the zone, the same code gives 1264 W → 1079 W and 6.00 → 2.91. T10 (brute force comparison) passes, so the optimizer itself is correct. | None. The optimizer stays exactly as specified. Not changed: thresholds, formulas, algorithm (SPEC 11.3 rule 1). A possible fix for a human to decide: make step 1 continuous, T' = min(Tgt, UNREACHABLE_KEEP · Emax). | P7 (Cost tab, `#btn-optimize`, smoke case `office-optimize`): the button works, but on the untouched office preset the result line shows a higher power. After fixing the planted errors (for example adding the missing light of P2) the optimizer saves power. T13 stays FAIL in every later self-test run. **P7 (2026-12-17), as predicted:** `POST /api/sim/optimize` on the office preset returns 1264.00 W → 1358.82 W (fulfilment 0.8746 → 0.9273, 432 unreachable texels), so the item "`powerAfter` below `powerBefore`" of P7 verification 3 FAILS; the smoke case `office-optimize` FAILS on its power assertion (1359 W is not lower than 1264 W; the fulfilment part holds, 93 % ≥ 87 %); in its screenshot the result line shows a higher power and no light marker is visibly darker. Measured in the browser besides: from "All lights to 100 %" the optimizer lowers the office from 1380 W to 1359 W; the hall goes from 2400 W to 2101 W at an unchanged fulfilment of 77 %. P9: verification 2 ("the self-test passes T1 to T20") and 4 ("smoke passes every case") fail on this one problem only. |
| O2 | P3 verification 5, screenshot `office-V6` | "Desk tops of cluster K5 red" is not visible in `out/smoke-office-V6.png`. K1 yellow, east desks of K6 purple and the other desk tops green are visible. | (1) Checked the data: D-K5-00 and D-K5-10 are OCC on all 78 texels of their tops, D-K5-01 and D-K5-11 on 26 of 78, so the colours are right. (2) Checked the camera against SPEC 7.2: position = f + dist · (cos el · cos az, cos el · sin az, sin el) with az = −60°, el = 40° is what the client uses (T16 passes with the same numbers). (3) Checked the tuning knob that touches the shelves: at shelf height 2.0 m the red rows are still hidden. | The default camera of SPEC 7.2 looks from the south-east at 40° elevation; the double shelf row (y 7.8 to 8.6, 2.1 m high) stands directly south of K5 (y 8.7 to 10.3) and hides the desk tops up to about y = 10.0. Only a green strip at the north-east corner of K5 is visible. The checklist and the scene contradict each other; no code error. | Added smoke case `office-V6-top` (key T after load): the top view shows the K5 tops red next to the shelves and green further north. Default camera and preset are unchanged. | None. A human may want another default azimuth (for example +120°, from the north-west) so that the planted case P1 is visible at start. |
| O3 | P6 verification 5, screenshot `hall-H1` | "Red links" are not visible: all eight links of `out/smoke-hall-H1.png` are orange. The other items of the row hold (R2 and R1 at the top of the occluder table with 385 and 378 lx, both racks tinted red, cause OCC; the disc itself is visible in `hall-H1-top`). | (1) Numbers from the library for region H1: the four nearest lights L-2-2, L-2-4, L-4-2, L-4-4 have Adir_R = 8.00 lx and Blk_R = 130.98 lx, b = Blk / (Adir + Blk) = 0.9424; the next four of the table (L-2-0, L-2-6, L-4-0, L-4-6) show 2 lx direct against 24 lx blocked, about 0.92. (2) Rule of SPEC 9.1 block E: red only for b > 0.95, orange from 0.05 to 0.95; `Panels.explain` implements exactly that. (3) Preset against SPEC 11.2 (room 24 × 16 × 6, racks at x0 = 4.4 / 8.4 / 12.4 / 16.4, mounting grid, 24 HIGHBAY): identical; T14 passes. The only tuning knob of SPEC 11.3 for the hall is the HIGHBAY flux, and b is a ratio of two sums that both scale with the flux, so no allowed knob changes it. | The lights above R1 and R2 still reach the edges of the 1 m disc past the rack edges (8 of 139 lx), so the blocked fraction stays just below the threshold. The checklist of the prompt expects more than the formula of the SPEC gives for this geometry. | None. Threshold, formula and preset are unchanged; the links stay orange. | None for later prompts. For a human: accept orange for H1, or lower the red threshold of SPEC 9.1 (b > 0.9 would turn the four nearest lights red). |

## Test outputs
### Last self-test
`dotnet run --no-build --project src/Superserver -- --selftest`, 2026-12-17 04:50 (P9 final verification), exit code 1:

```
T01 PASS types=6 maxErr=0.0002% (SPOT) limit=0.5%
T02 PASS texels=440 maxErr=0.263% limit=1.5%
T03 PASS U flux=1000.8 lm err=0.08% limit=3%; presets maxErr=0.03% (Office/PENDANT) limit=10%
T04 PASS setsAre{0}=true blockedFloorTexels=20 (min 12) maxRel=0.00e+000 limit=1e-5
T05 PASS set=3 w=5.8062 shap=(2.9031, 2.9031) sole=(0.0, 0.0) joint=(5.8062, 5.8062) withoutB1=0.0000 withoutBoth=5.8062
T06 PASS targetTexels=3084 sumShap=46.726692 meanGocc=46.726692 rel=7.19e-010 limit=1e-5; maxOrderViolation=0.00e+000 limit=1e-6
T07 PASS texels=16823 maxRel=0.00e+000 limit=1e-5
T08 PASS P=1264.0000 W sum(a·c)=1264.0000 need+over+off=1264.0000 (147.76 + 234.90 + 881.35) surfaces=1264.0000 maxRel=7.20e-015 limit=1e-6
T09 PASS patchFluxMaxRel=1.89e-009 limit=1e-5; patches=888 zeroS=1 (0.11%, limit 1%); texelFluxMaxErr=0.62% limit=15%; rho0→Aind=0: true
T10 PASS zoneTexels=52 bruteForce cost=20.8000 d=(0.58, 0.96, 0.54); optimizer cost=20.6337 d=(0.5317, 1.0000, 0.5317) feasible=true ratio=0.9920 limit=1.05 unreachable=0
T11 PASS maxDiffE=0.00e+000 limit=1e-9 zonesIdentical=true fileScenarios=2 fileMeta=true statesEqual=true
T12 PASS (a) P3 RAISE L-0-0 predicted=165.0260 simulated=165.0260 rel=8.61e-016 limit=1e-4; (b) P2 ADD SPOT@76 predicted=219.71 simulated=220.71 ratio=1.005 range=[1.0, 1.6]; (c) P1 without SB1 sole=73.28 simulated=67.73 limit>=64.95; (d) H1 MOVE L-2-0→39 predicted=253.98 simulated=275.21 limit>=228.58
T13 FAIL Baseline ok [texels>=500lx: 100.0% (min 95%), E_R=593]; P1 ok [deficit=146.3 cause=OCC E=354 gdim=2.2 gocc=284.8 top=SB1(shap 134.2 sole 73.3 joint 204.1),SB2(shap 56.3 sole 27.2 joint 97.0),SA1(shap 55.5 sole 0.0 joint 115.0) jointOver1.5sole=true]; P2 ok [deficit=208.6 cause=COVERAGE E=291 gboth=6.7 first=Move L-6-4 (PANEL) to mounting point 76 (16.5, 10.5). gain=249.5 coverage=1.00 +0.0 W dist=0.92 m (max 2.5)]; P3 ok [deficit=231.1 cause=DIM E=269 gdim=307.0 raise=true]; P4 FAILED [fulfilment=217% (min 140) overshoot=5.77 W; optimize: sumD6 6.00→5.56 (max 4.50) P 1264.0→1358.8 W fulfilment 0.8746→0.9273 unreachable=432]; P5 ok [indirectShare K4=0.271 K3=0.055; pendant ceiling shares=0.384,0.394,0.374,0.384 (min 0.30)]
T14 PASS H1 deficit=81.1 cause=OCC E=69 gdim=0.0 gocc=770.0 top=R2(shap 384.5),R1(shap 377.7),R3(shap 6.9) L-4-2 on R2=0.606 (min 0.40) first=Move L-2-0 (HIGHBAY) to mounting point 39 (7.0, 8.0). gain=254.0 coverage=1.00 +0.0 W
T15 PASS editsApplied=5 undoRestoresInitial=true redoRestoresEdited=true
T16 PASS default camera → M1:top at (8.85, 6.26, 0.75); top view → M1:top at (9.00, 6.00, 0.75)
T17 PASS all columns=55.8 ms (budget 3000); one light=2.0 ms (budget 150); attribution P1=0.2 ms (budget 50); optimizer=98.4 ms (budget 2000); fields+colors after dimming=2.6 ms (budget 50); median of 3 after one warm-up run
T18 PASS office texels=21610 patches=1034 lights=25; hall texels=27872 patches=1847 lights=24; problems=none
T19 PASS scenarios=2; office: P1 cause=OCC previewWithoutSB1 simulated=67.6 lx, optimize P 1240→1367 W, cost rows=25; hall: applied "Move L-2-0 (HIGHBAY) to mounting point 39 (7.0, 8.0).", suggestion rows=8+8, colours=445952 bytes, file=17275 chars, scatter dots=3
T20 PASS bytes=6483244 N=21610 lights=25 bitIdentical=true
TIMING Sim.buildAll office=73 ms hall=38 ms
SUMMARY passed=19 failed=1 notrun=0
```

### Last check-explain
2026-12-17 04:50 (P9 final verification):

```
CHECK-EXPLAIN PASS zone=Z1 texels=1872 occluders=8 sumShap=38.648215 meanGocc=38.648215 rel=1.02e-009 limit=1e-4 top=SB1 10.25, SB3 8.47, SB2 6.99 suggestions=Null
```

### Last save endpoint check (P9 verification 3)

Server started with its content root in the scratchpad, so the files of the check are not in the repository. 2026-12-17 04:50:

```
content root: /private/tmp/claude-501/s/348472419333/scratchpad/content-044328
PUT /api/saves/check -> 204
GET /api/saves/check -> 200
bytes equal: PASS (6997 bytes)
GET /api/saves -> ["check.json"]
list holds check.json: PASS
PUT name ../x -> 400: PASS
PUT name 'a b' -> 400
GET missing file -> 404
POST /api/logs -> {"file":"log-20261217-044329.json"}
POST /api/logs, not an array -> 400
GET /api/selftest last line: SUMMARY passed=19 failed=1 notrun=0
selftest returns the summary line: PASS
files under the content root: /private/tmp/claude-501/s/348472419333/scratchpad/content-044328/data/logs: log-20261217-044329.json  /private/tmp/claude-501/s/348472419333/scratchpad/content-044328/data/saves: check.json 
```

### Last suggestion endpoint check (P8 verification 3)
Hall and office presets posted to `/api/sim/explain` (script outside the repository), 2026-12-17 03:08
```
hall H1 suggestions=true: 200 in 300 ms, 4 occluders, 8 suggestions
  0 MOVE       gain 254.0 cov 1.00 added 0.0 W side 20 mount (7.0, 8.0) | Move L-2-0 (HIGHBAY) to mounting point 39 (7.0, 8.0).
  1 MOVE       gain 254.0 cov 1.00 added 0.0 W side 22 mount (7.0, 8.0) | Move L-4-0 (HIGHBAY) to mounting point 39 (7.0, 8.0).
  2 MOVE       gain 244.6 cov 1.00 added 0.0 W side 7 mount (7.0, 8.0) | Move L-2-4 (HIGHBAY) to mounting point 39 (7.0, 8.0).
  3 REMOVE_BOX gain 377.7 cov 1.00 added 0.0 W side None | Remove or relocate R1 (rack).
  4 REMOVE_BOX gain 377.7 cov 1.00 added 0.0 W side None | Remove or relocate R2 (rack).
  5 ADD        gain 257.8 cov 1.00 added 100.0 W side None mount (7.0, 8.0) | Add HIGHBAY at mounting point 39 (7.0, 8.0).
  6 ADD        gain 186.5 cov 1.00 added 100.0 W side None mount (7.0, 6.0) | Add HIGHBAY at mounting point 27 (7.0, 6.0).
  7 ADD        gain 186.5 cov 1.00 added 100.0 W side None mount (7.0, 10.0) | Add HIGHBAY at mounting point 51 (7.0, 10.0).
SUGGEST-CHECK first suggestion is MOVE: PASS (MOVE)
SUGGEST-CHECK its mounting point has x = 7: PASS (x = 7)
hall H1 suggestions=false: 200 in 108 ms, suggestions=None, occluders equal: True
office P2: 200 in 87 ms
  0 MOVE       gain 249.5 cov 1.00 added 0.0 W side 30 | Move L-6-4 (PANEL) to mounting point 76 (16.5, 10.5).
  1 MOVE       gain 247.4 cov 1.00 added 0.0 W side 151 | Move L-10-2 (PANEL) to mounting point 76 (16.5, 10.5).
  2 MOVE       gain 246.2 cov 1.00 added 0.0 W side 88 | Move L-6-6 (PANEL) to mounting point 76 (16.5, 10.5).
  3 ADD        gain 219.7 cov 1.00 added 18.0 W side None | Add SPOT at mounting point 76 (16.5, 10.5).
  4 ADD        gain 258.2 cov 1.00 added 52.0 W side None | Add PANEL at mounting point 76 (16.5, 10.5).
  5 ADD        gain 248.9 cov 1.00 added 52.0 W side None | Add PANEL at mounting point 75 (15.0, 10.5).
office region without deficit candidate (D-K1-00:top): 200, 8 suggestions
missing flag: 400
flag not a boolean: 400
```
### Last optimize endpoint check (P7 verification 3)
Office preset posted to `/api/sim/optimize` with `"zoneCosts": true` (script outside the repository), 2026-12-17 02:42; not run again in P8
```
OPTIMIZE-CHECK levels for every unlocked light: PASS (25 of 25)
OPTIMIZE-CHECK powerAfter below powerBefore: FAIL (1264.00 W -> 1358.82 W)
OPTIMIZE-CHECK one cost per zone, none negative: PASS (Z1 1056.30 W, Z2 3.08 W, Z3 45.58 W)
OPTIMIZE-CHECK fulfilment 0.8746 -> 0.9273, unreachable 432
```
### Last smoke test
`sh tools/smoke-run.sh`, 2026-12-17 04:50 (P9 final verification, headless Chrome with `--use-angle=gl`), exit code 1:

```
shell PASS 
office-V0 PASS #status-power="1264 W" #status-fulfilment="87 %"
office-V1 PASS #status-power="1264 W" #status-fulfilment="87 %"
office-V2 PASS #status-power="1264 W" #status-fulfilment="87 %"
office-V6 PASS #status-power="1264 W" #status-fulfilment="87 %"
office-V6-top PASS #status-power="1264 W" #status-fulfilment="87 %"
hall-V0 PASS #status-power="2400 W" #status-fulfilment="77 %"
hall-V1 PASS #status-power="2400 W" #status-fulfilment="77 %"
hall-V1-top PASS #status-power="2400 W" #status-fulfilment="77 %"
office-bench PASS bench=67.5ms (recompute alone 52.8ms) #status-power="1264 W" #status-fulfilment="87 %"
office-edit PASS #status-power="1316 W" #status-fulfilment="91 %" expected 1316 W (office-V0 + 52)
office-paint PASS #status-power="1264 W" #status-fulfilment="74 %"
office-P1 PASS #explain-cause="OCC" #status-power="1264 W" #status-fulfilment="87 %"
office-P2 PASS #explain-cause="COVERAGE" #status-power="1264 W" #status-fulfilment="87 %"
office-P3 PASS #explain-cause="DIM" #status-power="1264 W" #status-fulfilment="87 %"
hall-H1 PASS #explain-cause="OCC" #status-power="2400 W" #status-fulfilment="77 %"
office-P1-top PASS #explain-cause="OCC" #status-power="1264 W" #status-fulfilment="87 %"
hall-H1-top PASS #explain-cause="OCC" #status-power="2400 W" #status-fulfilment="77 %"
office-preview PASS #status-power="1264 W" #status-fulfilment="88 %"
office-cost PASS #status-power="1264 W" #status-fulfilment="87 %"
office-V4 PASS #status-power="1264 W" #status-fulfilment="87 %"
office-V5 PASS #status-power="1264 W" #status-fulfilment="87 %"
office-optimize FAIL #status-power="1359 W" #status-fulfilment="93 %" (office-cost: 1264 W, 87 %) | power 1359 W is not lower than 1264 W of office-cost
office-P2-sugg PASS #sugg-0-kind="MOVE" #status-power="1264 W" #status-fulfilment="87 %"
hall-H1-sugg PASS #sugg-0-kind="MOVE" #status-power="2400 W" #status-fulfilment="77 %"
hall-H1-apply PASS #status-power="2400 W" #status-fulfilment="85 %" (hall-V0: 77 %)
hall-V0-top PASS #status-power="2400 W" #status-fulfilment="77 %"
hall-H1-apply-top PASS #status-power="2400 W" #status-fulfilment="85 %" (hall-V0: 77 %)
office-scenarios PASS #status-power="1359 W" #status-fulfilment="93 %"
SUMMARY passed=28 failed=1
```

## Prompt reports
### P0 Shell and plumbing: DONE
- Tasks done: 1 to 10.
- Verification: (1) client type check and server build: 0 errors, no FS0049/FS0025/FS0026. (2) `--selftest` prints `SUMMARY passed=0 failed=0 notrun=0`, exit code 0. (3) smoke `shell` PASS. (4) `out/smoke-shell.png`: top bar with the title "Light demonstrator", 3D view with the coordinate cross and axis labels, scale bar, orientation indicator, no tile strip, no error text. (5) grep for `datasets`, `MeshView`, `MeshShader`, `OutlineView`, `GuiPanes` in the compiled client sources: no hit.
- Tests: none implemented yet.
- Assumptions: A1 to A8.
- Deviations: none.
- Open problems: none.

### P1 Core A: DONE
- Tasks done: 1 to 12.
- Tests: T1 PASS, T2 PASS, T3 PASS, T4 PASS, T5 PASS, T7 PASS, T9 PASS, T11 PASS, T15 PASS, T18 PASS, T20 PASS. T6, T8, T10, T12, T13, T14, T16, T17, T19 NOT RUN (not part of P1).
- Verification: (1) server build and client type check green with the Lightsim reference. (2) self-test exit code 0. (3) `Sim.buildAll` office 65 ms, hall 38 ms (budget 3 s); no fallback needed.
- Smoke: not rerun (no UI or endpoint change).
- Sizes: office 21,766 texels, 1,034 patches (888 active), 25 lights; hall 27,872 texels, 1,847 patches, 24 lights.
- Assumptions: A9 to A18.
- Deviations: none.
- Open problems: none.

### P2 Core B: DONE WITH OPEN PROBLEMS
- Tasks done: 1 to 11.
- Tests: T1 PASS, T2 PASS, T3 PASS, T4 PASS, T5 PASS, T6 PASS, T7 PASS, T8 PASS, T9 PASS, T10 PASS, T11 PASS, T12 PASS, T13 FAIL (row P4; Baseline, P1, P2, P3, P5 ok), T14 PASS, T15 PASS, T16 PASS, T17 PASS, T18 PASS, T19 PASS, T20 PASS.
- Verification: (1) server build and client type check green. (2) NOT MET: the self-test exits with code 1 because of T13. (3) T17 prints five times: all columns 55.5 ms, one light 1.5 ms, attribution P1 0.1 ms, optimizer 99.7 ms, fields + colours 3.2 ms. (4) Thresholds, tolerances and expected values compared once more with SPEC 12.2, 11.1, 11.2 and BINDINGS 10.1: no difference.
- Smoke: not rerun (no UI or endpoint change).
- Assumptions: A19 to A30. Deviations: D1 (compile order), D2 (tolerance of "met").
- Tuning: U1 (shelf height 2.1 m).
- Open problems: O1 (T13 row P4, optimizer result on the office preset).

### P3 Server API and viewer: DONE WITH OPEN PROBLEMS
- Tasks done: 1 to 13.
- Verification: (1) server build and client type check: 0 errors, no FS0049/FS0025/FS0026. (2) self-test: 19 PASS, T13 FAIL (O1, unchanged), no new failure. (3) `POST /api/sim/columns` with the office scene: HTTP 200, `LSIM`, version 1, N = 21610, L = 25, 6,483,244 bytes = expected length; first request 0.349 s, second 0.068 s, both byte-identical; `{}` and an incomplete scene answer 400. (4) smoke: 10 of 10 PASS; bench 60.7 ms (recompute alone 51.5 ms), limit 100 ms, no fallback. (5), (6) screenshots, see below.
- Screenshots (all opened):
  - `office-V0`: room seen from outside, near walls and ceiling not drawn; floor, 24 desks in 6 clusters (K5 mostly hidden behind the shelves), meeting table, double shelf row, two columns; corridor zone orange, desk tops blue-grey, table top green (zone blend); 21 panel markers (yellow, the dimmed ones darker), 4 blue pendant markers with lines to the ceiling; box edges; top bar, status bar (1264 W, 87 %, 25 lights, 3400 EUR), scale bar, orientation indicator. OK.
  - `office-V1`: banded colours on all surfaces, legend "Illuminance [lx]" bottom left with the breakpoints 0, 50, 100, 200, 300, 500, 750, 1000, 1500. OK.
  - `office-V2`: diverging map on the target texels (corridor and most desk tops blue, K1 red, K6 east red to white), everything else grey; legend "Fulfilment [%]" 50 to 150. OK.
  - `office-V6`: K1 yellow, east desks of K6 purple, the other visible desk tops, the table and the corridor green; legend with the five classes. NOT VISIBLE: K5 red, hidden behind the shelf rows (O2).
  - `office-V6-top` (added): K5 red next to the shelves, K1 yellow, K6 east purple, the rest green. OK.
  - `hall-V0`: four racks, workbench (orange top), machine; green high-bay markers. Aisle floors against rack tops: darker on average (mean luma 79 against 84; 61 against 84 with zones off), but only slightly, because the zone blend lifts the aisle floors (A36); the rack tops under the lights are clearly brighter, the rack tops between the lights are darker than the aisle floors. Counted as visible, marginal.
  - `hall-V1`: most of the aisle floors is hidden by the racks; the visible parts are in the bands 100 to 300 lx and, in the aisle between R3 and R4, 0 to 100 lx; the open floor is 300 to 750 lx. Aisle floor texels: 20 % in 0 to 50 lx, 4 % in 50 to 100, 8 % in 100 to 200, 50 % in 200 to 300, 18 % in 300 to 500. Counted as visible.
  - `hall-V1-top` (added): the middle of each of the three aisles is in the lowest band (0 to 50 lx), the aisle ends 200 to 500 lx.
  - `office-bench`: as `office-V0`, the first light dimmed.
- Verified by hand in the browser (puppeteer probes, not part of the smoke test): hover readout on table top, column top (covered), shelf side, floor, light marker, background; mode menu and keys 0, 1, 2, 6; left drag orbits from floor and background and not from a box; right drag orbits; wheel zooms; double-click fly-to; Home, T, F; legend editor (kind, max, invalid input reverts, min above max reverts, colour map, Reset, Escape; categorical legend not editable); Zones toggle; exposure slider; preset menu to Hall. Event to visible change: 8 to 120 ms.
- NOT VERIFIED: the pictures of V3, V4, V5, V8, V9; the grey rule of V7 and V10; touch input; hi-dpi.
- Assumptions: A31 to A41. Deviations: none. Fallbacks: none.
- Findings: rows 2, 4, 5, 6, 7, 8, 9 of "Findings for BINDINGS section 9" updated (cull mode: winding mirrored, `CullMode.Front`).
- Open problems: O1 (unchanged), O2 (K5 hidden in the `office-V6` screenshot).

### P4 Editing tools: DONE
- Tasks done: 1 to 13.
- Verification: (1) server build and client type check: 0 errors, no FS0049/FS0025/FS0026. (2) self-test: 19 PASS, T13 FAIL (O1, unchanged), no new failure. (3) smoke: 11 of 11 PASS; `office-edit` 1316 W against 1264 W of `office-V0` (+52 W, tolerance 1 W); bench 60.8 ms. (4) screenshot `office-edit` opened: the new panel marker in the north-east corner at mounting point 76 (16.5, 10.5), selected (duplex outline), mounting point crosses on the ceiling; left panel with the light type palette (5) and the box kind palette (8); right panel with the five tab headers and the properties of L26; Select, Light, Box, Undo, Redo in the top bar. `office-V1` opened after the layout change: legend inside the viewport. (5) code check: every scene change in the client comes from `Edit.*`, `History.undo/redo`, `Presets.byName` or `Display.withLegend` (which ends in `Edit.setLegend`); the URL mode goes through `Edit.setMode` now. Pointer-move messages (`SetHover`, `SetGhost`, camera) compare first and return the same model instance; `update` returns before any derived work when the instance is the same; the view emits a hover, ghost or live move only when its value changed.
- Verified by hand in the browser (three puppeteer probe runs, not part of the smoke test), all OK in the last state of the code:
  - select a light, a desk, a column (fixed: no Rotate and Delete); click on the floor deselects;
  - drag a light to another mounting point: follows during the drag, per-light columns arrive (status "last recompute" 135 ms), one undo step; Ctrl+Z, Ctrl+Y;
  - dimming slider: live, one undo step for the whole drag; keys `[`, `]`, K, Y on a light; type dropdown (PANEL → SPOT, 16.4 W at 90 %); "Show contribution" → V7 shows the spot of that light alone, everything else at 0 lx; Delete and undo;
  - drag a desk over free floor: white ghost, the box stays until release, then all columns (Busy) and the new position; red ghost over another desk, release leaves the box; rotate by key Y and by the button (1.60 × 0.80 → 0.80 × 1.60 around the centre; "The rotated box does not fit here." inside a desk cluster); zone of the top set to none; "Show blocked light" → V8; Backspace deletes;
  - light tool by key L and by the palette: ghost marker at the snapped mounting point, click places (26 lights), the tool stays active; box tool by key B and by the palette: ghost, click places `desk-1`, a click on an occupied place shows "The box overlaps another box."; Escape and `#tool-select` return to the select tool;
  - undo down to the start restores 1264 W and disables `#btn-undo`; `#btn-redo`, `#btn-undo`;
  - reflectance: thumbs at 0.70 / 0.50 / 0.20; while dragging only the number changes; release → undo step and all columns (walls 0.85: fulfilment 87 → 88 %); undo restores value and thumb;
  - "All lights to 100 %" (1264 → 1380 W); Mounting points toggle; F focuses the selected light; hover readout flips at the right viewport edge; preset Hall is an undo step, undo returns to the office; the five tab headers switch the content.
- Found and fixed during the probes: the reflectance thumbs did not sit at their values (two `OnBoot` on one element, the second replaced the first; merged into one); the hover readout ran under the right panel; the tab headers were cramped at 300 px.
- NOT VERIFIED: touch input; hi-dpi; a light drag on a slow connection (the "latest position wins" path was exercised only with fast local responses); the pictures of V3, V4, V5, V8, V9; V10.
- Assumptions: A42 to A53. Deviations: none. Fallbacks: none.
- Open problems: O1, O2 (both unchanged).

### P5 Zones and paint: DONE
- Preconditions: P4 DONE. "The self-test passes T1 to T20" does not hold since P2 (T13 FAIL, O1); continued under the rule for open problems.
- Tasks done: 1 to 7.
- Verification: (1) server build and client type check: 0 errors, no FS0049/FS0025/FS0026. (2) self-test: 19 PASS, T13 FAIL (O1, unchanged), no new failure. (3) smoke: 12 of 12 PASS, `office-paint` included (zone list check in the page: 4 zones, last "Test"). (4) screenshot `office-paint` opened: the far wall in y is coloured by the diverging map (blue band under the lights, red towards floor and ceiling) instead of grey; the zone list shows Desks, Meeting, Circulation, Test, with Test active; fulfilment 74 %. `wall_y1` is visible from the default camera; script and checklist unchanged. (5) code check: a paint step is `Live (PaintDisc …)` → `Edit.paintDisc`; `Columns.sync` runs only when the light array, the box array or the room record changed, and a zone on a box face leaves `Sim.geometryKey` unchanged, so no request (measured: 0 requests to `/api/` during strokes, fills and box face clicks). `Edit.paintDisc` returns the same state when no texel changes, `Update.live` then returns the same model instance and `update` returns before any derived work; during a stroke the view emits nothing else.
- Verified by hand in the browser (puppeteer probes, not part of the smoke test), all OK in the last state of the code unless noted:
  - `#tool-paint` and key P; without an active zone: toast, nothing painted, no undo step;
  - a stroke on the floor paints the active zone; status follows during the stroke (fulfilment 87 → 86 %, recompute 43 ms); no request; the undo step appears on release; one undo removes the whole stroke, redo paints it again; moves inside the painted area change nothing;
  - Alt erases; a stroke from the floor up onto the wall leaves the wall alone; Shift + click fills the whole wall (three points checked); Alt + Shift + click clears it; a click on a shelf side assigns the whole face, Alt + click on a desk top clears it; no request, Busy stays off;
  - Add (Lobby, 200 lx) creates and activates the zone; Edit starts with the values of the zone and changes name and target (Hall, 900 lx); a target of −5 is refused with a toast and the form stays open; Delete removes the zone and its paint; undo brings both back;
  - modes: after the target change 200 → 900 lx the pictures of V2, V3, V6 and V9 differ and V0 is identical (the zone blend does not depend on the target); after deleting the zone V0, V2, V3, V6 and V9 all differ (viewport screenshots compared byte by byte). V6 with 900 lx opened: the wall is "Coverage" (purple).
  - brush radius 1.5 m: larger ring, a click paints a disc; Escape leaves the tool.
  - Before the last change (ring hidden during a stroke) the full probe ran; after it a stroke, the request count and the undo step were probed again.
- Probe mistakes, not code errors: two checks of the first run sampled a point beside the wall (readout hidden); repeated with points on the wall.
- NOT VERIFIED: touch input; hi-dpi; painting on the ceiling (not visible from outside) and on the near walls (not drawn); the hall preset with the paint tool.
- Assumptions: A54 to A59. Deviations: none. Fallbacks: none.
- Open problems: O1, O2 (both unchanged).

### P6 Probe and Explain (Q1): DONE WITH OPEN PROBLEMS
- Preconditions: P5 DONE. "The self-test passes T1 to T20" does not hold since P2 (T13 FAIL, O1); continued under the rule for open problems.
- Tasks done: 1 to 10.
- Verification: (1) server build and client type check: 0 errors, no FS0049/FS0025/FS0026. (2) self-test: 19 PASS, T13 FAIL (O1, unchanged), no new failure. (3) `--check-explain` with the server running: PASS, 8 occluders, Σ shap = 38.648215 = mean g_occ over Z1, relative 1.02e-9 (limit 1e-4). (4) smoke: 19 of 19 PASS; `office-P1` OCC, `office-P2` COVERAGE, `office-P3` DIM, `hall-H1` OCC, `office-preview` banner present. (5) screenshots opened:
  - `office-P1`: Explain tab with cause, header, balance bar, lights table and occluder table; the table lists the shelves first (SB1, SB2, SA1, SA2, SB3, SA3, then the columns); links from the desk to eight lights, four of them red (L-4-4, L-6-4, L-4-2, L-6-2); shelves tinted red. The highlighted desk top is hidden behind the shelves from the default camera; `office-P1-top` shows it.
  - `office-P2`: links start at the east desk of K6; occluder table near zero (C2 5 lx, the rest 0 to 1 lx); seven links green, one red.
  - `hall-H1`: R2 and R1 at the top of the occluder table, both racks tinted red. The disc is hidden behind R2 from the default camera; `hall-H1-top` shows the lighter disc in the aisle between R1 and R2. **"Red links" is NOT MET: the links are orange (O3).**
  - `office-preview`: banner "Preview: without SB1", predicted +73 lx, simulated +68 lx (T19 computes 67.6 lx through the state functions), viewport without SB1.
- Verified by hand in the browser (puppeteer probes, not part of the smoke test), all OK in the last state of the code unless noted:
  - Explain tab without a region shows the deficit region ("all texels with a deficit"), no links, no tints (screenshot opened);
  - key R and `#tool-probe`; a click sets a disc region and sends one explain request; a drag moves the region live and the requests are throttled; Shift + click takes the whole zone (1872 texels for Desks); the radius slider changes the next region; Escape clears the region, a second Escape leaves the tool;
  - a region without a zone uses the reference level; the field "Reference level" changes its target (500 → 200 lx);
  - a click on a light row selects the light; hovering a row changes its links; a click on the cells of an occluder row selects the box;
  - leaving the tab removes links and tints, coming back restores the same picture (screenshots compared byte by byte);
  - a dimming change updates the header at once (269 → 351 lx) and asks for the occluders again, never for columns;
  - preview: one columns request, banner with "(computing)" first, predicted = "alone" value of the table, the viewport changes, the tab keeps its numbers, no undo step, undo refused with a toast, a left drag orbits, Escape and Cancel restore the exact picture, Apply disabled for the fixed column C2, Apply deletes without a new columns request and the region gains what the preview said (354 → 421 lx for +68 lx, both rounded), one undo step, undo restores box and picture;
  - V8: selecting a box sends one jointmap request and the picture changes; deselecting returns to g_occ. Screenshot opened: with the default legend (0 to 300 lx) the joint map of SB1 is a faint halo around the shelf;
  - a region of the old scene is dropped after loading the other preset; deleting the desk under a region drops it; no page errors.
- Defects found by the probes and fixed in this prompt: (1) "Preview without" also selected the box, because the button sat in the clickable row (my first explanation, a toast in the screenshot, was wrong and a second probe showed it); (2) a region that had lost all its texels claimed "No target texel has a deficit" (A64); (3) the simulated gain compared two different texel sets when the region reached onto the previewed box (A68).
- NOT VERIFIED: a preview in the hall in the browser (a probe for it could not find the rack front, which the default camera does not show; T19 runs H1 through the state functions only); the link colours of other regions than P1, P2, H1; a probe drag over box side faces; behaviour on a slow connection (all requests ran against a local server); touch input; hi-dpi.
- Assumptions: A60 to A73. Deviations: none. Fallbacks: none. Finding 14 (no stopPropagation).
- Open problems: O1, O2 (unchanged), O3 (new: hall links orange instead of red).

### P7 Cost and optimizer (Q2): DONE WITH OPEN PROBLEMS
- Preconditions: P6 DONE WITH OPEN PROBLEMS. "The self-test passes T1 to T20" does not hold since P2 (T13 FAIL, O1); continued under the rule for open problems. O1 is the optimizer on the office preset, which this prompt puts on a button.
- Tasks done: 1 to 8.
- Verification: (1) server build and client type check: 0 errors, no FS0049/FS0025/FS0026. (2) self-test: 19 PASS, T13 FAIL (O1, unchanged), no new failure in the self-test. (3) optimize endpoint with the office preset and `"zoneCosts": true`: a level for each of the 25 unlocked lights PASS; one cost per zone, none negative PASS (Z1 1056.30 W, Z2 3.08 W, Z3 45.58 W); **`powerAfter` below `powerBefore` FAIL (1264.00 W → 1358.82 W, O1)**. (4) smoke: 22 of 23 PASS; **`office-optimize` FAIL** (power 1359 W is not lower than 1264 W; fulfilment 93 % is not lower than 87 %). All 19 cases of the earlier prompts still pass. (5) screenshots opened:
  - `office-cost`: split bar with three segments (needed 148 W, overshoot 235 W, off target 881 W); surface table with five rows; zone table with Desks, Meeting, Circulation; light table with utilisation values (7 % upward).
  - `office-V4`: cost density highest under the lights, on the desk tops below the panels and on the tops of the shelves.
  - `office-V5`: the corridor floor is a lighter band; the desk tops under the two extra panels are clearly lighter than the other desk clusters, which are dark; the shelf tops are the brightest spots.
  - `office-optimize`: **NOT MET.** The result line reads "Power 1264 W → 1359 W. Fulfilment 87 % → 93 %. Unreachable texels: 432." – a higher power, not a lower one; no marker is visibly darker, the four dimmed panels are brighter (O1).
- Verified by hand in the browser (puppeteer probes, not part of the smoke test), all OK in the last state of the code unless noted:
  - total of the tab = status bar; zone table and light table (25 rows, utilisation ascending); a click on a light row selects the light;
  - unit switch: kWh/a and EUR/a change status bar, Cost tab and the V4 legend ("Cost density [kWh/a/m²]"); no undo step; layout opened in kWh/a, nothing clipped;
  - region cost of the zone region Desks = power of the zone table (129 W);
  - "Compute zone costs": both buttons disabled while it runs, a second click sends nothing, the column fills (1056 W, 3.08 W, 45.6 W), power and undo state unchanged; a dimming step empties the column;
  - "Optimize dimming": one optimize request and no columns request; the result is applied and the result line names the same two power values; one undo step; undo restores 1264 W and removes the line;
  - from "All lights to 100 %" the optimizer lowers the power (1380 W → 1359 W);
  - hall: zone table Aisles, Rack front, Workbench, 24 light rows, optimizer 2400 W → 2101 W at 77 %; loading the office afterwards shows the office tables and no result line;
  - under a preview the optimizer is refused with a toast and sends nothing; the Cost tab opened under a preview shows the preview scene and returns to the scene after the cancel.
- Defect found by a probe and fixed: the Cost tab stayed empty when it was opened while a preview was shown (A79).
- Mode check (task 7): done with the library, not in the browser (A82): 28 sums over texels against the numbers of the tab, worst relative difference 2.25e-14.
- NOT VERIFIED: the pictures of V9 and V3; the light table with more than 25 lights; the optimizer with locked lights in the browser (T10 covers the algorithm); behaviour on a slow connection; touch input; hi-dpi.
- Assumptions: A74 to A84. Deviations: none. Fallbacks: none.
- Open problems: O1 (now also visible as one failing smoke case, one failing item of verification 3 and one screenshot row), O2, O3 (unchanged).

### P8 Suggestions: DONE
- Preconditions: P7 DONE WITH OPEN PROBLEMS. "The self-test passes T1 to T20" does not hold since P2 (T13 FAIL, O1); continued under the rule for open problems.
- Tasks done: 1 to 8.
- Verification: (1) server build and client type check: 0 errors, no FS0049/FS0025/FS0026. (2) self-test: 19 PASS, T13 FAIL (O1, unchanged); no new failure. (3) hall preset with the region of H1 and `"suggestions": true`: first suggestion MOVE (L-2-0 to mounting point 39), mounting point x = 7: PASS. (4) smoke: 27 of 28 PASS; the three cases of this prompt pass (`office-P2-sugg` MOVE, `hall-H1-sugg` MOVE, `hall-H1-apply` 85 % against 77 %); `office-optimize` FAIL as in P7 (O1). So "passes all cases" is not met, by the inherited failure only. (5) screenshots opened:
  - `office-P2-sugg`: list 1 with six rows (three MOVE, three ADD) and their numbers; list 2 with the optimizer row first.
  - `hall-H1-sugg`: first row "Move L-2-0 (HIGHBAY) to mounting point 39 (7.0, 8.0)", a point in the aisle between R1 and R2.
  - `hall-H1-apply`: one light marker above the aisle between R1 and R2; the marker of the near row is gone. The aisle floor is hidden by a rack from this camera, so the second half of the row was checked on the pair `hall-V0-top` / `hall-H1-apply-top`: the marker sits in that aisle and the floor around it is lighter than before. Inside the probe disc the 30 % region highlight adds to the brightness; outside the disc the dark patch of `hall-V0-top` is gone as well.
- Verified by hand in the browser (puppeteer probes, not part of the smoke test), in the last state of the code unless noted:
  - hall H1: lists, kinds, note line; hover ghost of a MOVE row (outline at the target), of a REMOVE_BOX row (box outline) and of an ADD row in the office (screenshots viewed);
  - preview of a MOVE row: banner "Preview: Move …", predicted +254 lx, simulated +275 lx, one columns request, rows unchanged; a row Apply under the preview is refused; Cancel restores the status; Apply from the preview sends no columns request, keeps the previewed result (85 %), is one undo step; undo restores 77 % and the first list;
  - direct Apply of MOVE: one columns request, same result as the preview; of ADD: one columns request, same fulfilment as via the preview; of RAISE and REMOVE_LIGHT: no columns request;
  - previews of ADD (+220 / +221 lx), RAISE (+165 / +165 lx), REMOVE_BOX (+378 / +386 lx, Apply enabled), REMOVE_LIGHT (equal, power 100 W lower; applied: 23 lights, fulfilment unchanged);
  - list 2: Select selects the light, Run sends one optimize request; unit switch changes added power and savings to kWh/a;
  - request rule: seven `explain` requests without the list during a probe drag, one with the list on release; Shift + click on a zone, a committed dimming step and opening the tab from the Cost tab each send one request with the list; switching between Explain and Suggestions sends nothing; without a region list 1 shows "Probe a region to get suggestions for it." and nothing is sent; after an applied fix "The region meets its target.";
  - no page errors in any probe.
- Probe checks that failed, and why: (a) "Shift + click sends a request" failed once because the clicked spot had no zone (toast "This spot has no zone."); repeated on a spot with a zone: ok. (b) "a RAISE row leads the list of the dimmed region P3" failed: my expectation was wrong, the list is sorted as SPEC 9.3 says (coverage first), and the two RAISE rows (coverage 71 % and 27 %) follow the MOVE and ADD rows with 100 %. Nothing changed; noted for review as Finding 15.
- Changes of earlier work that this prompt needed: the preview block moved above the tabs (A91); the script runner no longer depends on frames (A94); `ExplainArrived` carries the list; probe moves emit `DragRegion` (A88).
- NOT VERIFIED: a suggestion for a zone region with a deficit; the ghost of a batwing light with yaw; list 1 with locked lights; behaviour on a slow connection (a list that arrives after the region changed is dropped by its generation, not observed); touch input; hi-dpi.
- Assumptions: A85 to A95. Deviations: none. Fallbacks: none.
- Open problems: none new. O1, O2, O3 unchanged.

### P9 Scenarios, files, log, help, finish: DONE WITH OPEN PROBLEMS
- Preconditions: P8 DONE. "The self-test passes T1 to T20" does not hold since P2 (T13 FAIL, O1); continued under the rule for open problems.
- Tasks done: 1 to 11.
- Verification: (1) server build and client type check: 0 errors, no FS0049/FS0025/FS0026: PASS. (2) self-test: 19 PASS, **T13 FAIL** (O1, unchanged since P2; no new failure): NOT MET. (3) with the server running: put under the name `check` 204, get back 200, bytes equal (6997), `GET /api/saves` lists `check.json`, put with the name `../x` (URL-encoded) 400, `GET /api/selftest` ends with `SUMMARY passed=19 failed=1 notrun=0`: PASS. (4) smoke: 28 of 29 PASS; the case of this prompt passes (`office-scenarios`: `#scen-row-0` and `#scen-row-1` exist); **`office-optimize` FAIL** (O1): NOT MET. (5) screenshot `out/smoke-office-scenarios.png`, looked at: two rows with different power (S1 1264 W, S2 1359 W); plot with the dots S1 and S2 and the ring of the current state (around S2, which equals it); the viewport in the diverging map of V10, blue around the lights the optimizer raised (west half) and light red around the lights it dimmed (east half): PASS. (6) the list of task 11 is below: PASS.
- Verified by hand in the browser (puppeteer probes, not part of the smoke test), in the last state of the code unless noted:
  - Scenarios tab: Snapshot gives S1 with the values of the status bar; a second snapshot after an edit gives S2 with another power; the plot shows one dot per scenario and one hollow dot; rename changes row and dot label, an empty name is refused and the field shows the old name again; a click on a dot marks its row;
  - Restore: power of the scenario, one columns request, one undo step (undo brings the edited state back); orientation indicator and scale bar unchanged (camera at rest before and after); Snapshot and Reference leave the camera where it is as well;
  - V10: grey without a reference; marking a row sends one columns request and the map appears; removing the reference scenario sends nothing and V10 is grey again (screenshots looked at);
  - Save: dialog with the default name `lightdemo-YYYYMMDD-HHMM`; a name with a blank is refused by the server, the toast shows its rule, the dialog stays open; a valid name stores the file (PUT seen), toast "Saved as …", dialog closes. Load: the dialog lists the stored file; loading restores the scene of the save, both scenarios and the marked reference (two columns requests: scene and reference), clears the undo history; the next snapshot is S3. A preset switch before the load left the scenario list unchanged. A file of version 2: toast "… could not be loaded: Unsupported file version 2.", scene unchanged;
  - Help: key H opens and closes, the Help button opens, Close and Escape close; "Run self-test" shows the 22 lines with the summary line; "Export log" shows the file name the server returned; Escape closes the save and the load dialog;
  - Session log (the exported array read by the probe): the sixteen event types of SPEC 10.4 all occur (tool, select, edit, region, mode, legend, tab, preview, apply, optimize, scenario, preset, save, load, undo, redo); every event has `t`, `type`, `data`; `t` does not decrease; a scenario name and a file name typed by the probe are not in it;
  - no page errors in any probe.
- Probe checks that failed, and why (all four were mistakes of the probe, the product was not changed for them): (a) three checks on the dialogs and the help used `offsetParent` as visibility test, which is null for `position: fixed`; repeated with a bounding-box test: ok. (b) "restore leaves the camera where it is" compared the view 400 ms after an orbit drag, while the camera was still easing; repeated at rest: ok. (c) "every event type occurs" missed `legend` because the probe clicked "Banded" where banded was active; a colour map change and Reset give two `legend` events: ok.
- Found on the way: from 03:17 on, page loads in the headless browser stalled often (no `#loading-done`). It first looked like a defect of the regenerated shader cache and cost a detour (cache restored, 10 of 10 loads fine, then stalls again with the old cache). Cause: the display of the machine had gone to sleep; headless Chrome with its Metal backend then presents one frame and gets no further animation frame (Finding 16, measurements in the log). The application is not involved. `tools/smoke.js` uses the OpenGL backend on macOS (A108), the regenerated cache is in place (A109).
- Cleanup: `scaffold-reference/` deleted; unused shader modules, helpers, CSS rules and library functions removed (list in the log, A110). Shader cache regenerated with an equivalent of `precompileShaders` (A109); the script as written was NOT RUN.
- One shell command of mine that would have removed `src/Superserver/data/saves` and `data/logs` after a probe was refused by the harness and not repeated; later probes wrote nothing there. Both folders are absent now (`src/Superserver/data` holds only `.gitkeep`).
- Definition of done (SPEC 12.5 with the amendment of BINDINGS 11):

  | Item | State |
  | --- | --- |
  | T1 to T19 pass (BINDINGS: T20 added) | **NOT MET**: T13 FAIL (row P4, O1). T1 to T12 and T14 to T20 PASS. |
  | Every tool, tab, display mode and button of sections 7 to 10 is reachable in the UI | MET, table below. |
  | Both presets load from the preset menu | MET (`#preset-office`, `#preset-hall`; smoke cases `office-*`, `hall-*` load through the URL, the menu entries were used in the probes of P3, P7 and P9). |
  | `WORKLOG.md` exists and is current | MET. |
  | The smoke test passes, or NOT RUN with the reason | **NOT MET**: it ran, 28 of 29 cases pass, `office-optimize` FAIL (O1). |

  | SPEC | Item | Where in the UI | Looked at in a browser |
  | --- | --- | --- | --- |
  | 7.2 | Camera: orbit, pan, zoom, fly-to, F, T, Home | Viewport: right drag, middle drag, Shift + drag, wheel, double-click; keys F, T, Home | P3 (keys T and Home in smoke cases `*-top`; drags and double-click by probe) |
  | 7.3 | Display modes V0 to V10 | Top bar, menu "Display" (`#mode-V0` … `#mode-V10`); keys 0 to 9 for V0 to V9; URL `mode=` | V0, V1, V2, V6 P3; V7, V8 P6; V4, V5 P7; V10 P9. V3 and V9: selectable, pictures not looked at |
  | 7.4 | Legend widget | Bottom left of the viewport | P3 |
  | 7.4 | Legend editor: kind, min, max, log, breakpoints, colour map, Reset | Click on the legend widget | P3; P9 (colour map and Reset through the log probe) |
  | 7.5 | Hover readout (texel, light) | Near the pointer in the viewport, in every tool | P3 |
  | 7.5 | Selection marks, region highlight, explanation links | Viewport | P4, P6 |
  | 7.5 | Status bar: power, fulfilment, lights, investment, last recompute, scene, busy | Bottom (`#status-power`, `#status-fulfilment`, `#status-lights`, `#status-busy`, …) | every smoke case |
  | 8.1 | Preset menu (Office, Hall) | Top bar, "Preset" (`#preset-office`, `#preset-hall`) | P3, P7, P9 |
  | 8.1 | Unit switch W, kWh/a, EUR/a | Top bar (`#unit-W`, `#unit-kWh`, `#unit-EUR`) | P7, P8 |
  | 8.1 | Toggles "Zones", "Mounting points" | Top bar | P3, P5 |
  | 8.1 | Undo, Redo | Top bar (`#btn-undo`, `#btn-redo`); Ctrl+Z, Ctrl+Y | P4 |
  | 8.1 | Save, Load, Help | Top bar (`#btn-save`, `#btn-load`, `#btn-help`) | P9 |
  | 8.1 | Light type palette, box kind palette | Left panel, "Light types", "Box kinds" | P4 |
  | 8.1, 8.4 | Zone list: add, edit, delete, active zone | Left panel, "Zones" (Add, Edit, Delete; a click on a row makes it active) | P5 |
  | 8.1 | Brush radius, probe radius | Left panel sliders "Brush [m]", "Radius [m]" | P5, P6 |
  | 8.1 | Room reflectance sliders, exposure slider | Left panel, "Room reflectance", "Shaded view" | P4 (reflectance), P3 (exposure) |
  | 8.2 | Tool Select | Top bar `#tool-select`, key V | P4 |
  | 8.2 | Tool Place light | Top bar `#tool-light`, key L | P4 |
  | 8.2 | Tool Place box | Top bar `#tool-box`, key B | P4 |
  | 8.2, 8.4 | Tool Paint (drag, box face click, Alt erase, Shift fill) | Top bar `#tool-paint`, key P | P5 |
  | 8.2, 8.5 | Tool Probe (click, drag, Shift + click on a zone, Escape) | Top bar `#tool-probe`, key R | P6, P8 |
  | 8.6 | Properties of a light: type, mounting point, yaw, dimming, lock, power, utilisation, removal check; Delete, "Show contribution" | Right panel, tab Properties (`#tab-properties`) with a light selected | P4, P6 |
  | 8.6 | Properties of a box: kind, position, size, zone of the top face; Rotate, Delete, "Show blocked light" | Tab Properties with a box selected | P4, P5, P6 |
  | 8.6 | "All lights to 100 %" | Tab Properties without a selection; also tab Cost | P7, P9 |
  | 8.7 | Keys Delete / Backspace, Y, K, [ and ] | Keyboard, with a selection | P4 ([ again in P9) |
  | 8.7 | Key H | Keyboard | P9 |
  | 9.1 | Explain tab: balance, cause, light table (click selects, hover highlights the link), occluder table (click selects), "Preview without" | Right panel, tab Explain (`#tab-explain`, `#explain-cause`) | P6 |
  | 9.1, 9.3 | Preview block: banner, predicted and simulated gain, Apply, Cancel | Above the tabs (`#preview-banner`, `#preview-predicted`, `#preview-simulated`, `#btn-preview-apply`, `#btn-preview-cancel`) | P6, P8 |
  | 9.2 | Cost tab: totals with split bar and surface table, zone table, light table (click selects), region block | Right panel, tab Cost (`#tab-cost`, `#cost-total`, `#cost-zones`, `#cost-lights`, `#cost-region`) | P7 |
  | 9.2 | "Optimize dimming", result line, "Compute zone costs" | Tab Cost (`#btn-optimize`, `#optimize-result`, `#btn-zone-costs`) | P7 |
  | 9.3 | Suggestions list 1: rows with Preview and Apply, hover ghost | Right panel, tab Suggestions (`#tab-suggestions`, `#sugg-list1`, `#sugg-<i>-kind`) | P8 |
  | 9.3 | Suggestions list 2: Run, Preview and Apply, Select | Tab Suggestions (`#sugg-list2`, `#sugg2-<i>-kind`) | P8 |
  | 10.2 | Snapshot, editable name, Restore, Reference, Delete | Right panel, tab Scenarios (`#tab-scenarios`, `#btn-snapshot`, rows `#scen-row-<i>`) | P9 |
  | 10.2 | Scatter plot with the hollow dot, click on a dot | Tab Scenarios (`#scen-plot`) | P9 |
  | 10.3 | Save with a name, Load from the list of stored files | Top bar Save and Load, dialog `#file-dialog` | P9 |
  | 10.4 | "Export log" | Help overlay (`#btn-export-log`, `#log-file`) | P9 |
  | 12.1 | "Run self-test" | Help overlay (`#btn-selftest`, `#selftest-text`) | P9 |

  Missing: nothing.
- NOT VERIFIED: the pictures of V3 and V9; a preview in the hall from the Explain tab; the unit switch inside the scenario plot (the view model takes the unit, not looked at); a long list of scenarios; saving over an existing name (the server overwrites, A96); a file whose reference id does not exist (the code drops the reference); touch input; hi-dpi; any browser with a window, and the Metal backend after the display went to sleep.
- Assumptions: A96 to A110. Deviations: none new (D1, D2). Tuning: none new (U1). Fallbacks: none.
- Open problems: none new. O1 (T13 row P4 and `office-optimize`), O2 (`office-V6` default camera), O3 (`hall-H1` link colour) unchanged.

## Log
- 2026-12-16 23:24 P0.1 START baseline: `dotnet tool restore`, `dotnet paket restore`
- 2026-12-16 23:26 P0.1 DONE restore OK; client type check OK (0 errors, 25 s); server build OK (0 errors, 33 s). .NET SDK 8.0.413, workload wasm-tools present, Node v22.15.0.
- 2026-12-16 23:27 P0.2 START verify list of BINDINGS section 9
- 2026-12-16 23:30 P0.2 DONE 13 items checked, see "Findings for BINDINGS section 9". Item 3 not relied on (explicit frustum), item 12 false (puppeteer-core under tools/), item 9 partly (legend renderer gets stop offsets in P3).
- 2026-12-16 23:30 P0.2 ASSUME A1 to A5 recorded
- 2026-12-16 23:30 P0.3 START shared library src/Lightsim
- 2026-12-16 23:31 P0.3 DONE src/Lightsim builds (Types.fs, SelfTest.fs), added to the solution, referenced by server and client
- 2026-12-16 23:31 P0.4 DONE `--selftest` switch in the server Program.fs
- 2026-12-16 23:31 P0.5 DONE client: MeshShaders/MeshView/OutlineView/GuiPanes moved to scaffold-reference/, RenderPass moved to LineShader.fs, Model/Messages/Update/UpdateHelpers/SceneGraph/GuiTopBar/GuiOverlays/View/Primitives/Query reduced, MeshData.fs renamed to Api.fs, adaptify run; type check 0 errors
- 2026-12-16 23:31 P0.6 DONE server: MeshLoader/MeshCache moved to scaffold-reference/, handlers and routes removed, tryQuery kept; build 0 errors
- 2026-12-16 23:32 P0.7 DONE shell behaviour; #loading-done appended on the first Rendered message
- 2026-12-16 23:32 P0.8 DONE frustum: vertical fov 45 deg, near 0.1, far 500, explicit Frustum record in View.fs
- 2026-12-16 23:32 P0.9 DONE tools/smoke.js, tools/package.json (puppeteer-core), tools/smoke-run.sh; out/ and node_modules/ ignored
- 2026-12-16 23:32 TEST self-test: SUMMARY passed=0 failed=0 notrun=0, exit code 0
- 2026-12-16 23:32 SMOKE shell PASS; screenshot checked: title, coordinate cross, no tile strip, no error text
- 2026-12-16 23:33 P0.10 DONE CLAUDE.md and README.md rewritten for the prototype
- 2026-12-16 23:33 P0 COMMIT bc71158 "P0: Shell and plumbing"
- 2026-12-16 23:34 P1 START preconditions met (P0 DONE, builds green, self-test runs)
- 2026-12-16 23:34 P1.1 START Types.fs
- 2026-12-16 23:36 P1.1 DONE Types.fs; P1.2 DONE Catalog.fs; P1.3 DONE Emission.fs (build OK)
- 2026-12-16 23:38 P1.4 DONE Layout.fs; P1.5 DONE Rays.fs; P1.6 DONE Bounce.fs; P1.7 DONE Sim.fs; P1.8 DONE Fields.fs first part (build OK)
- 2026-12-16 23:41 P1.9 DONE Edit.fs; P1.10 DONE Json.fs; P1.11 DONE Presets.fs (build OK)
- 2026-12-16 23:43 P1.12 DONE SelfTest.fs
- 2026-12-16 23:44 TEST self-test: SUMMARY passed=11 failed=0 notrun=9; buildAll office 65 ms, hall 38 ms
- 2026-12-16 23:44 P1 ASSUME A9 to A18 recorded
- 2026-12-16 23:45 P1 COMMIT 2ac03b0 "P1: Core A"
- 2026-12-16 23:46 P2 START preconditions met (P1 DONE, 11 tests pass)
- 2026-12-16 23:46 P2.1 START Fields.fs complete
- 2026-12-16 23:50 P2.1 DONE Fields.fs complete (build OK)
- 2026-12-16 23:55 P2.2 DONE Region.fs; P2.3 DONE Attribution.fs; P2.4 DONE Optimizer.fs (build OK)
- 2026-12-16 23:58 P2.5 DONE Suggest.fs, with `Rays.directOn` and `Fmt`; Edit.fs moved before Suggest.fs (D1)
- 2026-12-17 00:00 P2.6 DONE Display.fs; P2.7 DONE Pick.fs; P2.8 DONE Panels.fs; P2.9 DONE preview helpers (build OK)
- 2026-12-17 00:02 P2.10 DONE SelfTest.fs T6, T8, T10, T12, T13, T14, T16, T17, T19; T5 now uses Attribution
- 2026-12-17 00:02 TEST self-test: SUMMARY passed=18 failed=2 notrun=0 (T12 (c) by 0.43 lx, T13 row P4)
- 2026-12-17 00:03 P2.11 START tuning. Diagnosis of the optimizer result: all lights near 100 %, 2 binding texels on D-K5-01 and D-K6-00 (barely reachable texels)
- 2026-12-17 00:04 P2.11 ATTEMPT 1 knob PANEL flux 5500..8000: T12 (c) and T13 P4 fail at every value
- 2026-12-17 00:05 P2.11 Diagnosis of T12 (c): direct gain = sole, indirect part drops by 5.7 lx (reflection from the shelf face). No code error
- 2026-12-17 00:06 P2.11 ATTEMPT 2 knob shelf height 2.0..2.6: 2.0 and 2.1 fix T12 (c); T13 P4 fails at every value
- 2026-12-17 00:06 P2.11 ATTEMPT 3 knob planted dimming 0.30..0.50: T13 P4 fails at every value. Check without the four straddling desks: optimizer saves 185 W, so the cause is step 1 of SPEC 6.6
- 2026-12-17 00:07 P2.11 TUNING U1 shelf height 2.2 → 2.1 m
- 2026-12-17 00:07 TEST self-test: SUMMARY passed=19 failed=1 notrun=0 (T13 FAIL)
- 2026-12-17 00:09 TEST client type check: 0 errors
- 2026-12-17 00:10 P2 PROBLEM O1 recorded: T13 row P4 stays FAIL, optimizer unchanged
- 2026-12-17 00:12 P2 DONE WITH OPEN PROBLEMS
- 2026-12-17 00:13 P2 COMMIT 0bbc338 "P2: Core B"
- 2026-12-17 00:13 P3 START preconditions: P2 is DONE WITH OPEN PROBLEMS, self-test 19 PASS / T13 FAIL (O1)
- 2026-12-17 00:20 P3.1 START server: cache, columns endpoint, --dump-preset
- 2026-12-17 00:34 P3.1 DONE server build 0 errors. Checked with curl against the built server: `--dump-preset office` (25 lights, 33 boxes) wrapped as `{scene, lights:null}` -> HTTP 200, starts with `LSIM`, version 1, N=21610, L=25, length 6483244 = expected 16 + sum(4 + idLength + 12 N); first request 0.349 s, second identical request 0.068 s, responses byte-identical; body `{}` and an incomplete scene -> HTTP 400.
- 2026-12-17 00:34 P3.1 NOTE `Json.readState` now raises FormatException for a wrong version / missing view (was a generic failure -> would have been HTTP 500); `tryQuery` maps InvalidOperationException (wrong JSON value kind) to 400 as well.
- 2026-12-17 00:34 P3.2 START client query wrapper
- 2026-12-17 00:36 P3.2 DONE `Query.columns`; P3.3 DONE model fields, adaptify OK; P3.4 DONE start sequence (client type check 0 errors)
- 2026-12-17 00:40 P3.5 DONE surface node, box edges, light markers; P3.6 to P3.13 coded (full build 0 errors)
- 2026-12-17 00:41 SMOKE office-V0 PASS
- 2026-12-17 00:42 P3.5 ATTEMPT 1 screenshot shows the room from outside with all walls drawn (`CullMode.Back`). ATTEMPT 2 `CullMode.Front`: correct. Winding is mirrored in this backend (finding 4)
- 2026-12-17 00:44 P3 PROBLEM every message takes about 400 ms from the event to the DOM change with a scene loaded (26 to 66 ms without). Reducer itself 0 to 3 ms; two blocks of about 185 ms around it
- 2026-12-17 00:46 P3 CAUSE structural equality of the `cval`s that hold `Sim` and the payload records. FIX `Sim` non-adaptive, payload records `[<ReferenceEquality>]`, camera update returns the same model when nothing changed. Measured after the fix: hover 15 to 88 ms, key 8 to 120 ms (A31)
- 2026-12-17 00:47 SMOKE 7 of 8 PASS; office-bench FAIL 137.2 ms (recompute alone 127.5 ms)
- 2026-12-17 00:48 P3.12 profile in the browser: `Fields.compute` 76 ms, `Display.colors` 45 ms, packing 7 ms per step
- 2026-12-17 00:49 P3.12 ATTEMPT 1 `Fields.redim` (incremental update for dimming changes): 23 ms. Checked against `Fields.compute` (max difference 4e-12 lx after 2000 steps). Bench 87.4 ms
- 2026-12-17 00:51 P3.12 ATTEMPT 2 `Display.packed` writes packed colours directly and packs a corner once: 27 ms (was 45 + 7). `Display.colors` byte-identical to before (44 buffers). Bench 62.2 ms office V0, 54.7 ms office V1, 70.0 ms hall V0
- 2026-12-17 00:52 P3 interaction probes in the browser: all listed interactions OK (see prompt report). Light marker line now only for PENDANT (panels showed a 5 cm tick)
- 2026-12-17 00:52 TEST server build and client type check 0 errors; self-test SUMMARY passed=19 failed=1 notrun=0 (T13 FAIL, O1)
- 2026-12-17 00:56 SMOKE 8 of 8 PASS, bench 61.4 ms
- 2026-12-17 00:58 P3 PROBLEM O2: `office-V6` screenshot cannot show the K5 desk tops (hidden by the shelf rows from the default camera). Data and camera checked, no code error. Added case `office-V6-top`
- 2026-12-17 01:00 P3 hall screenshots measured: aisle floors against rack tops in V0, band histogram in V1. Added case `hall-V1-top`
- 2026-12-17 01:02 SMOKE 10 of 10 PASS, bench 60.7 ms
- 2026-12-17 01:06 P3 ASSUME A31 to A41 recorded; P3 DONE WITH OPEN PROBLEMS
- 2026-12-17 01:08 P3 COMMIT 2ba8e4c "P3: Server API and viewer"
- 2026-12-17 01:09 P4 START preconditions: P3 is DONE WITH OPEN PROBLEMS, self-test 19 PASS / T13 FAIL (O1), smoke 10 of 10 PASS
- 2026-12-17 01:34 P4 NOTE the entries from here to "P4 DONE" were written together at 01:34; the order is the order of the work
- 2026-12-17 01:34 P4.1 DONE model (Tool, Selection, Ghost, RightTab, PropsVM, History, Pending, ColLights, overlay line fields), messages (EditOp, Commit, Live, CommitLive, ToolUp, OnSelection, Undo, Redo, …), adaptify; `Panels.lightProps`, `Panels.boxProps`
- 2026-12-17 01:34 P4.3 P4.5 P4.10 DONE reducer rewritten: commit / live / commitPending, History, `Columns.sync` (A42), LightColumnsArrived, Undo, Redo; client type check 0 errors
- 2026-12-17 01:34 P4.2 P4.8 P4.11 DONE top bar (tools, undo, redo, Mounting points), `GuiPanels.fs` (left panel, right panel, Properties), `Primitives.dragSlider` / `releaseSlider` / `dropdown` / `labelled`, CSS; type check 0 errors
- 2026-12-17 01:34 P4.4 P4.6 P4.7 P4.9 P4.12 DONE pointer handling per tool, keys, overlays (selection, ghosts, mounting point crosses) in `Derive` and `SceneGraph`, V7 with the selected light; one type error (`model.Selection` is adaptive in the view) fixed
- 2026-12-17 01:34 P4.13 DONE `UpdateHelpers.Script`, smoke case `office-edit`; SMOKE office-V0 and office-edit PASS (1264 W, 1316 W)
- 2026-12-17 01:34 P4 PROBE 1 (browser): 30 checks, 28 ok; the two failures were wrong expectations of the probe (`]` at 100 % is a no-op, so `] [ [` ends at 90 %; a desk at the wall cannot rotate, the toast says so)
- 2026-12-17 01:34 P4 PROBE 2: found the reflectance thumbs off their values (two OnBoot on one input), the hover readout under the right panel, cramped tab headers; all three fixed
- 2026-12-17 01:34 P4 PROBE 3: 16 checks ok (rotate on free floor, box move, reflectance while dragging and after release, readout edge, preset undo)
- 2026-12-17 01:34 TEST server build 0 errors; self-test SUMMARY passed=19 failed=1 notrun=0 (T13 FAIL, O1)
- 2026-12-17 01:34 SMOKE 11 of 11 PASS, bench 60.8 ms, office-edit 1316 W
- 2026-12-17 01:34 P4 ASSUME A42 to A53 recorded; P4 DONE
- 2026-12-17 01:37 P4 COMMIT 47c4025 "P4: Editing tools"
- 2026-12-17 01:37 P5 START preconditions: P4 is DONE, self-test 19 PASS / T13 FAIL (O1), smoke 11 of 11 PASS
- 2026-12-17 01:44 P5 NOTE the entries from here to "P5 DONE" were written together at 01:44; the order is the order of the work
- 2026-12-17 01:44 P5.1 DONE model (ActiveZone, ZoneForm, ZoneFormRev, PaintTool, BrushGhost), messages (AddZone, EditZone, DeleteZone, PaintDisc, FillFace, SetBoxFaceZone, SetBrushRadius, SetActiveZone, SetZoneForm, SubmitZone), adaptify
- 2026-12-17 01:44 P5.5 DONE zone and paint changes go through `Fields.redim` (A57); found and fixed: a zone on a box face asked for all columns (A58)
- 2026-12-17 01:44 P5.2 P5.3 P5.4 DONE zone list and form, brush slider, paint tool in `View.fs`, brush ring; client type check 0 errors
- 2026-12-17 01:44 P5.7 DONE script `paint1`, smoke case `office-paint`; SMOKE office-V2 and office-paint PASS
- 2026-12-17 01:44 P5 PROBE 1 (browser): 27 checks, 25 ok; the two failures sampled a point beside the wall; PROBE 2 repeated them on the wall: 3 of 3 ok
- 2026-12-17 01:44 P5.6 DONE modes react (screenshot comparison in probe 1)
- 2026-12-17 01:44 P5 the brush ring is hidden during a stroke (verification 5, A56); PROBE 3 after the change: stroke, 0 requests, one undo step
- 2026-12-17 01:44 TEST server build 0 errors; self-test SUMMARY passed=19 failed=1 notrun=0 (T13 FAIL, O1)
- 2026-12-17 01:44 SMOKE 12 of 12 PASS, bench 62.2 ms
- 2026-12-17 01:44 P5 ASSUME A54 to A59 recorded; P5 DONE
- 2026-12-17 01:46 P5 COMMIT 06237f2 "P5: Zones and paint"
- 2026-12-17 01:46 P6 START preconditions: P5 is DONE, self-test 19 PASS / T13 FAIL (O1), smoke 12 of 12 PASS
- 2026-12-17 02:04 P6.1 DONE `POST /api/sim/explain` (JSON, occluders, `"suggestions": null`) and `POST /api/sim/jointmap` (binary "LMAP"), both through `SimCache`; codecs `Sim.encodeMap/decodeMap`, `Json.writeRegion/readRegion/writeOccluders/readOccluders`; switch `--check-explain`
- 2026-12-17 02:04 TEST `--check-explain` against the running server: CHECK-EXPLAIN PASS zone=Z1 texels=1872 occluders=8 sumShap=38.648215 meanGocc=38.648215 rel=1.02e-009 limit=1e-4; bad region kind, missing region, missing scene: 400; jointmap of an unknown box: 404
- 2026-12-17 02:04 P6.2 P6.3 DONE `Query.explain`, `Query.jointmap`; `UpdateHelpers.Requests`, `Explain` (80 ms throttle, generation), `JointMap`, `PreviewColumns`; model fields `Region`, `Preview`, `ExplainVM`, `ExplainOcc`, `JointMap`, `LinkHover`, `PreviewVM`; adaptify without errors
- 2026-12-17 02:04 P6.4 to P6.9 DONE reducer cases, request triggers in `Update.update`, `Derive` (shown scene, links, tints, joint map, preview gain), probe tool in `View.fs`, `#tool-probe`, Explain tab in `GuiPanels.fs`, banner `#preview-banner`, right panel 420 px; client type check 0 errors
- 2026-12-17 02:04 P6.10 DONE script `previewSB1`; smoke cases office-P1, office-P2, office-P3, hall-H1, office-preview, and office-P1-top, hall-H1-top (the default camera hides the P1 desk behind the shelves and the H1 disc behind a rack); first run of the five prompt cases: 5 of 5 PASS
- 2026-12-17 02:04 P6 PROBE 1 (browser, probe tool and Explain tab): 18 checks, 18 ok (deficit region without a probe, key R, click = disc region, one explain request per click, drag follows live with throttled requests (25 requests for 30 moves in 6.7 s), Shift + click = zone region of 1872 texels, radius slider, light row click selects, link hover changes the viewport, Escape clears the region then leaves the tool, reference level field changes the target of a region without a zone)
- 2026-12-17 02:04 P6 PROBE 2 (browser, preview and V8): 1 of 23 checks FAILED: after Escape the viewport did not equal the picture before the preview. First guess (the refusal toast still on screen) was WRONG: PROBE 3 showed the difference without any toast. Cause found with PROBE 4: the button "Preview without" sits in the clickable row and Aardvark.Dom has no stopPropagation, so the click also selected the box and its outline stayed. Fix: the row click moved onto the text cells (`.ex-cells`, `display: contents`), the button is their sibling
- 2026-12-17 02:04 P6 PROBE 5 (browser, after the fix, whole preview and V8 sequence again): 19 checks, 19 ok (one columns request per preview, banner, predicted = "alone" value of the table (+73 lx), simulated +68 lx, picture after Escape and after Cancel equals the start, the button does not select the box, a click on the cells does, refused undo under a preview, Apply disabled for the fixed column C2, Apply deletes without a new columns request, region 354 lx -> 421 lx for a simulated gain of +68 lx (both sides rounded to 1 lx), one undo step, undo restores box and picture, V8: one jointmap request on selecting a box, picture changes, deselect returns to g_occ)
- 2026-12-17 02:26 P6 found: a probe region that lost all its texels showed "No target texel has a deficit" as "probe region"; it is dropped now (A64). PROBE 6: 8 checks, 8 ok (no region: no links; tab closed: no links, reopened: same picture; dimming updates the header, explain requested, no columns; region dropped after a preset load and after deleting its desk; no page errors)
- 2026-12-17 02:26 P6 found: the simulated gain compared different texel sets when the region reaches onto the previewed box; both means leave those texels out now (A68). PROBE 7 for a hall preview FAILED TO RUN (rack front not visible from the default camera, probe error); PROBE 8 (office, SB1:top painted into Desks): 2 checks, 2 ok
- 2026-12-17 02:26 TEST final state: client type check 0 errors, server build 0 errors; self-test SUMMARY passed=19 failed=1 notrun=0 (T13 FAIL, O1); `--check-explain` PASS rel=1.02e-009
- 2026-12-17 02:26 SMOKE 19 of 19 PASS (bench 62 ms); screenshots office-P1, office-P1-top, office-P2, hall-H1, hall-H1-top, office-preview opened
- 2026-12-17 02:26 P6 PROBLEM O3: `hall-H1` links are orange, the checklist expects red; b = 0.9424 for the four nearest lights, red needs b > 0.95; no threshold, formula or preset changed
- 2026-12-17 02:26 P6 comment review: four comments that restated the code or named a spec block removed; builds 0 errors
- 2026-12-17 02:26 P6 ASSUME A60 to A73, finding 14, CLAUDE.md updated (endpoints, request rules, region, preview, no stopPropagation); P6 DONE WITH OPEN PROBLEMS
- 2026-12-17 02:27 P6 COMMIT d0b723e "P6: Probe and Explain"
- 2026-12-17 02:27 P7 START preconditions: P6 is DONE WITH OPEN PROBLEMS, self-test 19 PASS / T13 FAIL (O1), smoke 19 of 19 PASS
- 2026-12-17 02:29 P7 note before the first task: O1 (the optimizer raises the power of the untouched office, 1264 W → 1359 W) meets two assertions of this prompt: verification 3 (`powerAfter` below `powerBefore`) and the smoke case `office-optimize` (`#status-power` lower). Both are implemented as written and are expected to FAIL; nothing in thresholds, formulas or the preset is changed
- 2026-12-17 02:29 P7.1 START server handler and route for `POST /api/sim/optimize`
- 2026-12-17 02:46 P7.1 DONE `POST /api/sim/optimize`; TEST with the office preset: 200 in 567 ms with zone costs, 153 ms without; levels for 25 of 25 unlocked lights; zone costs Z1 1056.30 W, Z2 3.08 W, Z3 45.58 W; powerBefore 1264.00 W, powerAfter 1358.82 W (not below: FAIL, O1); missing flag, flag not a boolean, missing scene: 400
- 2026-12-17 02:46 P7.2 P7.3 P7.5 DONE `Query.optimize`, `UpdateHelpers.Optimize` (one request at a time), model fields `CostVM`, `CostZoneRows`, `CostLightRows`, `ZoneCosts`, `OptResult`, `OptLine`, `Optimizing`, messages `SetUnit`, `RunOptimize`, `OptimizeArrived`, edit `SetDimmings`; adaptify without errors
- 2026-12-17 02:46 P7.4 P7.6 DONE Cost tab in `GuiPanels.fs`, `Derive.costStage`, unit switch in the top bar; client type check 0 errors
- 2026-12-17 02:46 P7.8 DONE script `optimize1`, smoke cases office-cost, office-V4, office-V5, office-optimize; first run: 3 PASS, office-optimize FAIL (1359 W is not lower than 1264 W, O1; assertion left as specified)
- 2026-12-17 02:46 P7.7 DONE mode check with the library (both presets, 28 sums, worst rel 2.25e-14)
- 2026-12-17 02:46 P7 PROBE 1 (browser, Cost tab, units, zone costs, optimizer): 20 checks, 19 ok, 1 FAIL = "the optimizer lowers the power of the untouched office" (O1, 1264 W → 1359 W)
- 2026-12-17 02:46 P7 PROBE 2 (hall, preset switch, preview): 6 checks, 5 ok, 1 FAIL: the Cost tab opened under a preview was empty. Fixed (the tab describes the shown scene, A79); PROBE 3: 4 checks, 4 ok
- 2026-12-17 02:46 TEST final state: client type check 0 errors, server build 0 errors; self-test SUMMARY passed=19 failed=1 notrun=0 (T13 FAIL, O1); `--check-explain` PASS; optimize endpoint check 2 of 3 PASS (power FAIL, O1)
- 2026-12-17 02:46 SMOKE 22 of 23 PASS, office-optimize FAIL (O1); screenshots office-cost, office-V4, office-V5, office-optimize opened
- 2026-12-17 02:46 P7 ASSUME A74 to A84; O1 extended with the P7 evidence; CLAUDE.md updated; P7 DONE WITH OPEN PROBLEMS
- 2026-12-17 02:46 P7 COMMIT 4157796 "P7: Cost and optimizer"
- 2026-12-17 02:46 P8 START preconditions: P7 is DONE WITH OPEN PROBLEMS, self-test 19 PASS / T13 FAIL (O1), smoke 22 of 23 PASS (office-optimize FAIL, O1)
- 2026-12-17 02:48 P8.1 START list 1 in the answer of `POST /api/sim/explain`
- 2026-12-17 03:14 P8.1 DONE list 1 in the answer of `explain` (`Json.writeSuggestions/readSuggestions`, `QueryHandlers.explained`); TEST hall H1: 200 in 317 ms with the list (109 ms without), 8 suggestions, first MOVE L-2-0 to mounting point 39 (7.0, 8.0); office P2: first MOVE L-6-4 to mounting point 76; missing flag or non-boolean flag: 400
- 2026-12-17 03:14 P8.2 P8.3 DONE request rule (`asksExplain`, `wantsList`, `DragRegion`, `RegionDrag`), model fields `SuggestList1`, `SuggestList2`, `SuggestVM`, `SuggestRows1`, `SuggestRows2`; adaptify without errors
- 2026-12-17 03:14 P8.4 P8.5 P8.6 P8.7 DONE Suggestions tab, `Derive.suggestStage`, ghost `LightOutline`, preview generalised (`Preview.Apply`, preview block above the tabs), `Commit (Suggested g)`; client type check 0 errors
- 2026-12-17 03:14 P8 PROBE 1 (hall H1: lists, hover, preview, cancel, apply, undo, direct apply): 15 checks, 15 ok
- 2026-12-17 03:14 P8 PROBE 2 (list 2, unit switch, box preview, no region): 14 checks, 14 ok; layout of the rows made more compact after viewing the screenshots; "-0 lx" replaced by "+0 lx"
- 2026-12-17 03:14 P8 PROBE 3 (office P2: ADD ghost, preview, apply; probe drag request rule; tab switches): 11 checks, 10 ok, 1 FAIL = Shift + click on a spot without a zone (mistake of the probe)
- 2026-12-17 03:14 P8 PROBE 4 (office P3: RAISE; Shift + click on a zone): 6 checks, 5 ok, 1 FAIL = "RAISE leads the list" (expectation of the probe wrong, SPEC sort order; Finding 15)
- 2026-12-17 03:14 P8.8 DONE script `applyFirst`, script runner polled after every message, smoke cases office-P2-sugg, hall-H1-sugg, hall-H1-apply, hall-V0-top, hall-H1-apply-top
- 2026-12-17 03:14 TEST final state: client type check 0 errors, server build 0 errors; self-test SUMMARY passed=19 failed=1 notrun=0 (T13 FAIL, O1); `--check-explain` PASS; suggestion endpoint check PASS
- 2026-12-17 03:14 SMOKE 27 of 28 PASS, office-optimize FAIL (O1); screenshots office-P2-sugg, hall-H1-sugg, hall-H1-apply, hall-V0-top, hall-H1-apply-top opened
- 2026-12-17 03:14 P8 ASSUME A85 to A95; Finding 15; CLAUDE.md updated; P8 DONE
- 2026-12-17 03:14 P8 COMMIT 0b882d8 "P8: Suggestions"
- 2026-12-17 03:14 P9 START preconditions: P8 is DONE, self-test 19 PASS / T13 FAIL (O1), smoke 27 of 28 PASS (office-optimize FAIL, O1)
- 2026-12-17 03:16 P9.1 START server endpoints saves, logs, selftest
- 2026-12-17 03:22 P9.1 DONE handlers and routes for `/api/saves`, `/api/saves/{name}`, `/api/logs`, `/api/selftest`; TEST (curl, server running): put `check` 204, get back 200 with equal bytes (6997), list holds `check.json`, put `..%2Fx` 400 (the literal path `/api/saves/../x` is resolved by the server to `/api/x` before routing: 404), names with a blank or 65 characters 400, missing file 404, body with version 2 or not JSON 400, log post returns the file name, selftest returns the text with the summary line in 3 s; test files deleted again; `.gitignore` covers `src/Superserver/data/saves/` and `logs/`
- 2026-12-17 03:22 P9.2 DONE model fields `Scenarios`, `ScenarioCounter`, `ReferenceId`, `ReferenceE`, `ScenarioVM`, `ScenarioRows`, `ScenarioHighlight`, `FileDialog`, `HelpOpen`, `SelfTestText`, `LogFile`; adaptify without errors; reducer cases, `Derive.scenarioStage`, V10 reference, `UpdateHelpers.Reference` / `Log` / `Files`, staged scripts: client type check 0 errors
- 2026-12-17 04:39 P9.3 to P9.8 DONE (written in one pass, built after each file group; client type check 0 errors, server build 0 errors). Scenarios tab (`GuiPanels.scenarios`: `#btn-snapshot`, rows `#scen-row-<i>` through `rowsByIndex`, name field, Restore / Reference / Delete, scatter plot `#scen-plot` with a ring for the current state); reducer cases `Snapshot`, `RenameScenario`, `RestoreScenario` (EditOp `Restore`, one undo step, view settings and camera stay, all columns requested), `SetReference`, `ReferenceArrived`, `DeleteScenario`, `HighlightScenario`; `UpdateHelpers.Reference` (one columns request per marking, generation counter); `Derive.scenarioStage`; V10 passes `Display.referenceOnLayout` to `Display.packed`; save and load (`OpenSaveDialog`, `SaveFile`, `Saved`, `OpenLoadDialog`, `SavesListed`, `LoadFile`, `FileLoaded`; `GuiOverlays.fileDialog`, top bar `#btn-save`, `#btn-load`); session log (`UpdateHelpers.Log.record` after every message that changed the model); help overlay (`GuiOverlays.help`, key H, `#btn-help`, `#btn-selftest`, `#btn-export-log`); staged scripts (`Script.stages`, a stage starts when columns and requests are idle) with `scen1`; smoke case `office-scenarios`
- 2026-12-17 04:39 TEST smoke `office-scenarios hall-H1-apply office-optimize` (03:24): office-scenarios PASS (1359 W, 93 %), hall-H1-apply PASS (85 % against 77 %), office-optimize FAIL (O1, unchanged). Screenshot `out/smoke-office-scenarios.png` looked at: rows S1 1264 W / 87 % and S2 1359 W / 93 %, two dots and the ring of the current state, V10 with blue (brighter) west half and light red (darker) east half
- 2026-12-17 04:39 PROBE 1 (office, Scenarios tab; 22 checks): 19 ok; 3 FAIL were mistakes of the probe (its visibility test used `offsetParent`, which is null for a `position: fixed` dialog). Ok: S1 with the status values, S2 after "All lights to 100 %" with 1380 W, three dots (one hollow), rename, empty name refused, dot click marks the row, reference = one columns request, restore = scenario power + one columns request + undo possible, undo brings 1380 W back, save toast + PUT, preset switch keeps the scenario list, load dialog lists the file, load restores state, both scenarios and the reference and clears the history, counter continues with S3, self-test text with the summary line, export log shows the file name, Escape closes help and dialogs. PROBE 2 (dialogs and help with a correct visibility test): 10 of 10 ok (save dialog with default name `lightdemo-YYYYMMDD-HHMM`, refused name keeps the dialog open with the server's rule as toast, Escape closes, load dialog, key H toggles, Help button). No page errors. Screenshots looked at: help overlay with self-test text, save dialog, V10 with reference
- 2026-12-17 04:39 PROBE 3 (V10, restore, reference removal, file of another version; saves answered by the probe, nothing on disk): first run 3 of 4 ok, FAIL "restore leaves the camera where it is" was a mistake of the probe (the camera was still easing 400 ms after the drag). Repeated with the camera at rest: 5 of 5 ok (snapshot, edit, restore and reference marking leave orientation indicator and scale bar unchanged). A file with version 2: toast "probe-v2.json could not be loaded: Unsupported file version 2.", scene unchanged. Removing the reference scenario: no request, V10 falls back to grey. Screenshots looked at: V10 without reference (grey), V10 with differing reference (blue where the current state is brighter)
- 2026-12-17 04:39 PROBE 4 (session log; saves and the log answered by the probe): 8 of 9 ok; all event types except `legend` occurred (tool, select, edit, region, mode, tab, preview, apply, optimize, scenario, preset, save, load, undo, redo), every event has `t`, `type`, `data`, `t` does not decrease, the scenario name and the file name typed by the probe are not in the log. The missing `legend` was a mistake of the probe (it clicked "Banded" where banded was active). PROBE 5: a colour map change and Reset give two `legend` events: 1 of 1 ok
- 2026-12-17 04:39 P9.9 cleanup: `scaffold-reference/` deleted (`git rm`). Removed without consumer: `LineShader.Discs`, `LineShader.GlyphLines`, `LineGlyphs.basisFromNormal / addDashedRing / addWireSphere / addCross`; `Primitives.c4bToRgbCss / c4bToHex / classWhenNot / numberInput / inlineLogSlider`; CSS rules `.tb-btn-tiny`, `.tb-right`, `.tb-gear-*`, `.tb-sublabel`; `Region.namedRegions`, `Display.colorAt`, `Catalog.statusNames`, `Fields.totalPower`; the placeholder of the Scenarios tab. A scan found no message case, model field, Query wrapper or endpoint without consumer. Docker, bundle and decimation tooling stay (BINDINGS 12). Build 0 errors
- 2026-12-17 04:39 P9.9 precompileShaders: the script as written (`npm install puppeteer` into a temporary folder, download of a browser) was NOT RUN. Its `precompile.js` was run from the scratchpad with the installed `puppeteer-core` and the installed browser against a server on port 5432 (first attempt: its 30 s limit ran out; second attempt with a longer limit: loaded after 16 s). Result: `ShaderCache.fs` with 5 entries (text, Surface, Surface pick variant, Lines, flat colour) instead of 8 entries of the old project, 20 kB instead of 60 kB
- 2026-12-17 04:39 FAIL page load stalls: after the new cache was in place, the probe driver and then 6 of 8 fresh-profile loads never showed `#loading-done` (screenshot timed out, `requestAnimationFrame` did not fire, WebGL context not lost). First read as a defect of the new cache: old `ShaderCache.fs` restored. With the old cache 10 of 10 loads were fine (5 first visits, 5 second visits in a new browser process with the same profile), then 6 of 12 and 7 of 10 stalled as well. Not the cache, not the build
- 2026-12-17 04:39 CAUSE of the stalls: the display of this machine went to sleep at 03:17 (`pmset -g log`: "Display is turned off", `system_profiler`: "Display Asleep: Yes"). A recorder of the WebGL calls showed: a stalled page renders its first frame completely (1587 GL calls, ends with the blit to the canvas), asks for the next animation frame and never gets one (1 frame callback in 20 s; the main thread stays responsive; mouse move, DOM change, bringToFront and a viewport resize give no frame; opening and closing a second tab gives exactly one). Rates with the display asleep, fresh profiles: `--use-angle=default` (Metal) 14 of 23 stalled, `--use-angle=metal` 3 of 6, `--disable-gpu-vsync` 4 of 10, `--disable-features=CVDisplayLinkBeginFrameSource` 5 of 12, `--use-angle=swiftshader` 1 of 6, `--use-angle=gl` 0 of 18. An effect of the headless browser on a Mac with a sleeping display, not of the application. Waking the display would be an action outside the repository and was not done
- 2026-12-17 04:39 FIX in the test tool: `tools/smoke.js` starts the browser with `--use-angle=gl` on macOS (`SMOKE_ANGLE` overrides; other platforms keep `default`). The regenerated `ShaderCache.fs` is back in place: 10 of 10 fresh loads fine with the OpenGL backend, load 5.5 s instead of 7.2 s (the Surface shader is no longer compiled in the browser on a first visit)
- 2026-12-17 04:39 NOTE a shell command that would have removed `src/Superserver/data/saves` and `data/logs` after a probe was refused by the harness (it could not parse the compound command). It was not repeated. Later probes answer `/api/saves` and `/api/logs` inside the probe, so nothing is written there. The two folders are git-ignored; at this point they hold nothing from the probes (checked with `ls` below)
- 2026-12-17 04:50 P9.10 DONE documentation: `README.md` (run, screen, camera, tools, keys, tabs, URL parameters, demo scripts, self-test, smoke test), `CLAUDE.md` (refresh order with all stages, rules for scenarios, reference, files and session log, model field table, endpoint table, compile order lines, 3D marks without the removed modules, note on headless Chrome and a sleeping display), `WORKLOG.md` (final lists). `Region.presetOf` removed (no consumer)
- 2026-12-17 04:50 TEST final verification: client type check 0 errors, server build 0 errors, no FS0049 / FS0025 / FS0026. Self-test `SUMMARY passed=19 failed=1 notrun=0` (T13 FAIL, O1). Check-explain PASS (rel 1.02e-9). Save endpoint check PASS (bytes equal 6997, list holds `check.json`, `../x` 400, self-test summary line; server content root in the scratchpad). Smoke 28 of 29 PASS, `office-optimize` FAIL (O1), bench 67.5 ms. Screenshot `out/smoke-office-scenarios.png` looked at: rows S1 1264 W and S2 1359 W, dots S1 and S2 with the ring of the current state around S2, V10 diverging map blue in the west half and light red in the east half
- 2026-12-17 04:50 P9.11 DONE definition of done checked; list in the prompt report. Nothing of SPEC sections 7 to 10 is missing in the UI
- 2026-12-17 04:50 P9 REPORT written; status DONE WITH OPEN PROBLEMS (O1)
- 2026-12-17 04:52 P9 COMMIT 69e1513 "P9: Scenarios and finish"
- 2026-12-17 04:52 TEST after the commit build (one unused library function removed after the full run): self-test 19 PASS / T13 FAIL (O1); smoke `shell office-V0 office-scenarios` 3 of 3 PASS
- 2026-12-17 04:52 RUN FINISHED; final summary appended

## Audit (2026-12-17, after the final summary)

Asked for after the build was finished: reduce redundancy and file size, remove what is not needed, find and fix bugs. Five commits on top of `e45269e`: scaffold leftovers, library and server, client state and reducer, client view, shader cache. The tables above this section describe the build as it was; where the audit changed a rule, `CLAUDE.md` holds the current one.

### Size

| Part | Lines before | Lines after |
| --- | --- | --- |
| `src/Lightsim` | 4346 | 4234 |
| `src/Superserver` | 439 | 346 |
| `src/Superprojekt` without `.g.fs` | 5371 | 4997 |
| `wwwroot/style.css` | 576 | 565 |
| `tools/smoke.js` | 240 | 246 |

`git diff --shortstat e45269e`: 50 files, 1141 insertions, 2122 deletions (documentation and the lock file included).

### Removed

- Packages nothing references (Embree, Wavefront and five that only they needed); every other version in `paket.lock` is unchanged.
- The single-file bundle target with `tools/publish-bundle.sh` and the `#if BUNDLE` code of the server, `tools/decimate.py`, the `aardpack` tool entry, the https launch profile, the launch profile of the client, the copy of `META-PROMPT.md` in the repository root.
- The open cross-origin policy of the server (the client is served from the same origin).
- Library: `Fields.illuminance`, `Sim.indirect`, `Display.colors`, `Layout.Room`, the mount branch of `Pick.pick`, `PreviewResult`, per-texel attribution arrays nobody read, unused fields of view models.
- Client: the `MarkDim` uniform and `Lines.renderWith` (no mark is ever dimmed), `addRingXY`, the animation kinds, sky vector and speed of the orbit state, the messages `SetSpeed` and `SetTargetRadius`, `Derived.ColorRegion`, the per-request modules `JointMap`, `PreviewColumns`, `Reference`, `Optimize` (now one class `Latest` and four functions), three dead style rules.

### Bugs fixed

Library and server:

1. A box deleted and added again at the same place got no occluder shares (D3).
2. Rotating a box left its side zones on the old sides.
3. NaN and infinity passed the clamps of the edit functions, the zone target check and the legend check.
4. `setDimmings` without a change made an empty undo step.
5. A scene that parses but cannot be simulated (empty mounting grid, texel size 0, light without mounting point or with an unknown type, reflectance outside 0..1, duplicate ids, more than `MAX_TEXELS` = 500 000 texels) was accepted and failed later or gave numbers of another scene; `Json.readState` now refuses it, the server answers 400.
6. The server answered 400 for defects of its own code (any `KeyNotFoundException`); now 400 only for reader errors, 404 for a missing item, 500 for the rest.
7. The save name pattern accepted a trailing line break.

Client state:

8. An Explain answer that arrived after the region was cleared filled the Suggestions tab with rows that could be applied.
9. A failed request for all columns blocked every later request.
10. Under a preview, a tab opened later (or a moved region) showed numbers of the preview scene as numbers of the scene; the predicted gain of a second preview came from the first.
11. Snapshot and preview could start while columns were on their way.
12. An unknown preset in the URL left an empty application; it loads the office and says so.
13. A columns error left the status bar on "busy".
14. Restoring the scenario that is the scene made an empty undo step; an open zone edit form survived the deletion of its zone; list 1 was not asked for again after a change of the reference level.
15. The session log missed edits made by keys, zone edits and the edit a drag made.

Client view:

16. The number box of a slider stopped following the slider once a value had been typed into it.
17. An edit the reducer refused (for example under a preview) left the slider or text field at the refused value.
18. A drop-down kept the keyboard focus, so the next shortcut key changed its selection.
19. `Esc` with an open top-bar menu also left the tool; shortcut keys worked under the help and the file dialogs and during a tool drag; `Home` on a focused slider moved the slider and the camera.
20. A mouse button released outside the window left the orbit or the tool drag stuck until the next click.
21. The orbit-centre cue was missing when orbiting with the right button.
22. "Add" on an already open zone form kept the typed text on screen but created the zone from the old values.
23. The legend editor showed and stored W while the legend of V4 and V5 showed kWh/a or EUR/a.
24. `tools/smoke.js` with a misspelt case name ran nothing and exited 0; it now prints `SMOKE NOT RUN` and exits 2.

### Changed without a change of behaviour

One slab test instead of three copies; one per-light accumulation for `Fields.compute` and `Fields.redim`; one runner for all server requests of the client; the query wrappers share body and POST; one function opens a scene from outside (preset, file); the layout is kept when columns arrive for the same geometry (no surface upload after a reflectance change, an undo or a light preview); one button helper (`Primitives.tbButton`) and one value-sync script for sliders and text inputs; the coordinate cross is built from one table; the self-tests share their set-up (checks, thresholds and output lines unchanged).

### Assumptions and deviations added

- D3 (table above). `docs/BINDINGS.md` was not edited: its section 4.3 (geometry key) and the lines that say the package references and the bundle and decimation tooling are untouched no longer describe the repository.
- A111 — `MAX_TEXELS` = 500 000: the largest texel count a scene file may ask for (the hall has 27 872). The SPEC names no limit; without one a file with a texel size of 1 mm takes the server down.
- A112 — a scene file must hold `camera` and `counters`, and a light type of the catalogue. An unknown box kind still falls back to the desk material.

### Looked at and left

- O1 is unchanged: the optimizer as specified raises the power of the office. A fix changes the specified algorithm or the expectation of the planted case and is a decision for a human.
- A light with S_j = 0 is not counted as off target; `occluders` and `anyOccluder` stay two functions; defensive length checks stay.
- Undo, redo, scenario restore and file load still request all columns (BINDINGS 4.4), although `Columns.sync` could find the difference.
- The Explain tables and the hover readout rebuild their few rows (allowed by `CLAUDE.md` for small lists).
- Two log exports in the same second overwrite each other.
- Line widths and labels on a display with a device pixel ratio of 2 were not looked at.

### Checks of the audit (final state)

- `dotnet build src/Superserver`: 0 errors; no FS0049, FS0025, FS0026.
- Self-test: `SUMMARY passed=19 failed=1 notrun=0` (T13, O1). Every T line is equal to the run before the audit except the timings of T17: `all columns=80.6 ms (budget 3000); one light=1.6 ms (budget 150); attribution P1=0.1 ms (budget 50); optimizer=99.5 ms (budget 2000); fields+colors after dimming=3.1 ms (budget 50)`.
- Smoke, all 29 cases, on the build with the regenerated shader cache: `SUMMARY passed=28 failed=1`; `office-optimize` FAIL (1359 W is not lower than 1264 W, O1); `office-bench` 67.2 ms (recompute alone 52.2 ms), before the audit 67.5 ms. After the last edit of `tools/smoke.js` (two unused case options removed) nine cases that cover each of its branches ran again: 8 PASS, `office-optimize` FAIL.
- Shader cache: the line shader lost its dim uniform, so `ShaderCache.fs` was regenerated as in A109 (`precompile.js` from the scratch folder with the installed `puppeteer-core` and browser; `precompileShaders.sh` as written was NOT RUN). 5 entries, 4 unchanged, the one of the line shader new. After a normal page load the browser holds exactly these 5 entries: nothing is compiled at run time.
- `--check-explain`: PASS (`rel=1.02e-009`, limit 1e-4).
- Save, log and self-test endpoints with the content root in a scratch folder: store and read back byte-equal, list, names `../x` and `a b` refused with 400, missing file 404, log stored, a log that is no array 400.
- 24 request bodies against each of the four simulation endpoints (96 requests; broken JSON, missing fields, wrong types, the scenes of fix 5, unknown region kind, unknown box): 73 answers 200, 21 answers 400, 2 answers 404, none 500.
- Browser probe 1 (headless Chrome, office, 29 checks, all ok, no page error): wheel zoom, right-drag orbit with its cue, keys `t` and `Home`, fixes 16 to 19 and 22 to 23, `Esc` on menu, help, load dialog, zone form and legend editor, a new zone under its typed name.
- Browser probe 2 (office, P1, preview without SB1, 11 checks, all ok, no page error): fixes 8, 10 and 17, a second preview with its own prediction, the Explain numbers equal before, under and after the previews.
- The viewport of `office-V1` after the changes to the line shader and the coordinate cross is byte-equal to the screenshot from before them.
- Not verified in a browser: touch and pinch input of the orbit controller, fix 20 (a release outside the window cannot be produced by the probe), fix 2 and fix 21 beyond one screenshot of the cue.

## Final summary

Run status: FINISHED. All ten prompts are done and committed on the branch `clean-scaffold` (nothing was pushed). One defect of the specified optimizer keeps one self-test and one smoke case red (O1); everything else passes.

### Status of every prompt

| Prompt | Status | Commit |
| --- | --- | --- |
| P0 Shell and plumbing | DONE | bc71158 |
| P1 Core A | DONE | 2ac03b0 |
| P2 Core B | DONE WITH OPEN PROBLEMS (O1) | 0bbc338 |
| P3 Server API and viewer | DONE WITH OPEN PROBLEMS (O2) | 2ba8e4c |
| P4 Editing tools | DONE | 47c4025 |
| P5 Zones and paint | DONE | 06237f2 |
| P6 Probe and Explain | DONE WITH OPEN PROBLEMS (O3) | d0b723e |
| P7 Cost and optimizer | DONE WITH OPEN PROBLEMS (O1) | 4157796 |
| P8 Suggestions | DONE | 0b882d8 |
| P9 Scenarios, files, log, help, finish | DONE WITH OPEN PROBLEMS (O1) | 69e1513 |

### Self-test (`--selftest`, last run on the final build): 19 PASS, 1 FAIL, 0 not run

| Test | Result | Test | Result |
| --- | --- | --- | --- |
| T1 flux of every light type | PASS | T11 JSON round trip, file with scenarios | PASS |
| T2 direct light against the formula | PASS | T12 predicted against simulated gain | PASS |
| T3 flux balance | PASS | **T13 planted cases of the office** | **FAIL** (row P4 only, O1) |
| T4 occluder sets | PASS | T14 planted case of the hall | PASS |
| T5 shap, sole, joint on the unit scene | PASS | T15 edits, undo, redo | PASS |
| T6 shares sum to the blocked light | PASS | T16 camera and pick | PASS |
| T7 stored matrices against a full rebuild | PASS | T17 time budgets | PASS |
| T8 cost allocation sums to the power | PASS | T18 preset integrity | PASS |
| T9 bounce flux balance | PASS | T19 end-to-end sequence | PASS |
| T10 optimizer against brute force | PASS | T20 wire codec | PASS |

### Smoke test (`sh tools/smoke-run.sh`, last full run on the final build): 28 PASS, 1 FAIL

PASS: `shell`, `office-V0`, `office-V1`, `office-V2`, `office-V6`, `office-V6-top`, `hall-V0`, `hall-V1`, `hall-V1-top`, `office-bench` (67.5 ms, limit 100 ms), `office-edit`, `office-paint`, `office-P1`, `office-P2`, `office-P3`, `hall-H1`, `office-P1-top`, `hall-H1-top`, `office-preview`, `office-cost`, `office-V4`, `office-V5`, `office-P2-sugg`, `hall-H1-sugg`, `hall-H1-apply`, `hall-V0-top`, `hall-H1-apply-top`, `office-scenarios`.

FAIL: `office-optimize` — the power after "Optimize dimming" is 1359 W, not lower than the 1264 W before (O1). Its other condition holds (fulfilment 93 % against 87 %).

### What was verified in a browser, and what was not

Every browser check of this run was made in headless Chrome driven by puppeteer: the smoke script, and probe scripts that click, drag and read the page. No person looked at the application and no browser with a window was used. Screenshots were looked at where a prompt asked for a picture.

- Verified that way: page load of both presets; display modes V0, V1, V2, V4, V5, V6, V7, V8, V10; legend and legend editor; hover readout; camera drags and keys; the five tools with their ghosts and undo steps; zone list and painting; probe regions and the Explain tab with links, tints and "Preview without"; Cost tab, unit switch, optimizer and zone costs; both suggestion lists with ghost, preview and apply; Scenarios tab, restore, reference and V10; save and load dialogs with a round trip and a refused name; help overlay, self-test text and log export; content of the session log. Details and the numbers seen are in the prompt reports P3 to P9.
- Not verified: the pictures of V3 and V9 (selectable, never looked at); a preview in the hall started from the Explain tab; a suggestion for a zone region with a deficit; the ghost of a batwing light with yaw; list 1 with locked lights; the unit switch inside the scenario plot; a long scenario list; saving over an existing name; behaviour on a slow connection; touch input; hi-dpi screens; any browser other than headless Chrome.
- From 03:17 on 2026-12-17 the checks ran on the OpenGL backend of the browser, before that on Metal. Reason: the display of the machine went to sleep, and headless Chrome on Metal then stops presenting frames in about half of the page loads (measured, Finding 16). The application is not the cause; `tools/smoke.js` now picks OpenGL on macOS.

### Assumptions and decisions a human should review, the most consequential first

1. **D2** — "target met" means E ≥ Tgt · (1 − 1e−6) everywhere (`MET_TOL`), not E ≥ Tgt. Needed because the repair step of the specified optimizer guarantees only that.
2. **U1** — the shelves of the office preset are 2.1 m high instead of 2.2 m. The only tuning change; without it T12 (c) fails because of light reflected by the shelf.
3. **A22, O1** — details the SPEC leaves open in the optimizer; the specified algorithm raises the power of the office (see open problems).
4. **A20, A21** — rules of suggestion list 1 where the SPEC is silent (discard threshold for box removal, yaw and type of ADD and MOVE).
5. **A19** — a fourth region kind `faces` (list of face keys) next to disc, zone and deficit; the planted cases use it.
6. **A12** — stored matrices are float32, derived fields float64.
7. **A100** — Restore replaces lights, boxes, room, zones and paint and keeps the current display mode, legends, unit and camera.
8. **A102, A96** — a rejected file shows a toast, not a status bar message; saving under an existing name overwrites without asking.
9. **A104** — the session log never contains text typed by the user (names of scenarios, files, zones).
10. **A61, A62, A86, A87** — when the client asks the server for occluder shares and list 1, and when an answer is dropped.
11. **A78, A79** — zone costs and the optimizer result line are emptied by any change of scene content; under a preview the Cost tab describes the preview.
12. **A36** — the 35 % zone blend of V0 is applied after shading.
13. **A70, A53, A76** — panel widths (216 px left, 420 px right) and the order of the blocks in the Cost tab.
14. **A99** — scenario ids `S` + a counter that is not part of the saved state; after a load it continues behind the highest number.
15. **A108, A109, A110** — smoke test on the OpenGL backend on macOS; shader cache regenerated with an equivalent of `precompileShaders` (the script as written was not run); scope of the cleanup. Docker, bundle and decimation tooling of the scaffold are untouched and unmaintained.
16. **A3, A41** — Lightsim is compiled optimised in every configuration; server caches hold 4 geometries and 256 MB of columns.

All 110 assumptions, both deviations (D1 compile order of `Edit.fs`, D2 above) and the 16 findings on the scaffold are in the tables of this file.

### Open problems

| # | Problem | Effect |
| --- | --- | --- |
| O1 | "Optimize dimming" as specified in SPEC 6.6 raises the power of the office preset (1264 W → 1359 W) while lifting fulfilment (87 % → 93 %): targets that cannot be reached are kept at their unreachable level and pull lights up. | T13 row P4 fails, smoke case `office-optimize` fails, and a user who presses the button in the office sees the cost go up. In the hall it lowers the power (2400 W → 2101 W). Not fixable within the rule that thresholds, formulas and algorithms stay as specified. Proposal for a human: cap the kept target at T' = min(Tgt, UNREACHABLE_KEEP · Emax). |
| O2 | In the default camera of `office-V6` the red (occluded) desk tops of cluster K5 are hidden behind the shelves. | Only the screenshot; the data is right and `office-V6-top` shows them. |
| O3 | The links of `hall-H1` are orange, not red: the blocked share is 0.9424, just under the 0.95 limit for red. | Only the colour of the links; table, tint and cause are as expected. |

### How to run

- Once per clone: `dotnet tool restore`, `dotnet paket restore`; once per machine: `dotnet workload install wasm-tools`.
- Application: `dotnet run --project src/Superserver`, then `http://localhost:8002`. The first build takes a few minutes.
- Self-test: `dotnet run --project src/Superserver -- --selftest` (also behind Help → "Run self-test").
- Smoke test: once `npm install` in `tools/`; then `sh tools/smoke-run.sh` (starts and stops the built server), or `node tools/smoke.js` against a running server. Screenshots go to `out/`.
- Demo URLs: `/?preset=office&probe=P1&tab=explain`, `/?preset=hall&probe=H1&tab=suggestions&script=applyFirst`, `/?preset=office&tab=scenarios&script=scen1`. Controls, tabs and all URL parameters are in `README.md`.

### Left behind

- `lightdemo-agent-docs.zip` in the repository root was not touched and is not committed.
- Temporary files of the run (probe scripts, browser profiles, a content root with one test save and one test log) are in the session scratch folder outside the repository. One cleanup command for `src/Superserver/data/saves` and `data/logs` was refused by the harness and not repeated; those folders are empty of probe files (they do not exist at the moment).

## User changes after the build (requested by the user, beyond the original spec)

Everything in this section was asked for by the user after the autonomous run and its audit. These are the user's fixes and fine tuning; they are not part of SPEC, BINDINGS or META-PROMPT, and where they contradict those documents this section says so. Numbering: F1, F2, ...

### F1 Surfaces are coloured per pixel (2026-12-18)

**Request.** "The texture we use for the light map and painting interaction is too low resolution and we see very large pixelation artifacts." Asked for: the options (larger texture, tiled atlas with overlap, vector based), and the standout solution implemented directly.

**What was wrong.** There was no texture. Every simulation texel (25 cm on the room, 12.5 cm on boxes) was drawn as its own quad with vertex colours (BINDINGS section 6). With a banded or categorical legend the quads were flat, so every band, class and zone border was a staircase of texel edges; in the smooth modes the colours were averaged at the corners, which blurred zone borders over two texels.

**Options that were weighed.**

| Option | Verdict |
| --- | --- |
| Finer simulation grid | Not the fix. Each halving of the texel edge costs 4 times the data and still leaves squares. Measured on the office preset, `POST /api/sim/columns`, all lights, first request: 25 / 12.5 cm 0.39 s and 6.5 MB; 12.5 / 6.25 cm 0.66 s and 26 MB; 6.25 / 3.1 cm 1.25 s and 104 MB. The client holds these columns and recomputes over them after every edit. The limit is the simulation data, not WebGL: a 4096 × 4096 texture holds 16.7 million texels, `MAX_TEXELS` is 500 000. |
| Texture atlas with bilinear filtering | Not the fix. Filtering colours across a band or class border gives colours that stand for no value, and nearest filtering gives the same squares. Seams need gutters. Equal to what the smooth modes already did. |
| Vector geometry on the CPU (contour polygons, paint strokes as shapes) | Resolution independent, but the geometry would be rebuilt on every dimming step, and paint stored as shapes would differ from the per-texel targets the analysis uses. |
| Data texture, legend evaluated per pixel in the fragment shader | Chosen. The same contours a vector plot would give, at the cost of a texture of 4 floats per texel. No change to the simulation or to any number. |

**What changed.**
- `Layout.faceQuads` replaces `Layout.quads`: one quad per face with texel coordinates and the grid of the face (office: 171 quads instead of 21 610).
- `Display.texels` replaces `Display.packed`: 4 floats per texel (shading factor, legend coordinate `Display.legendU`, class colour, flags valid / shown / region). `Display.faceColors` (base colour and occluder tint per face) and `Display.style` (kind, bands, colour map) are new. `Display.smooth` and `Display.legendT` are gone.
- `SceneGraph.texelTexture` uploads the payload as one RGBA32F texture, 1024 texels per row, read with integer fetches only (no filtering, so no gutters and no seams between faces).
- Shader `Texels` in `LineShader.fs`: values are interpolated between the four nearest texel centres; memberships (zone or class, shown, region) are summed over 3 × 3 texels with quadratic B-spline weights and decided at one half; the legend is applied per pixel; 4 samples per pixel where the four nearest texels differ, 1 elsewhere. The marker effect is now `Marker` (attribute `PackedColor`).
- Model: `SurfaceColors` is replaced by `SurfaceTexels`, `SurfaceFaces`, `SurfaceStyle`; `SurfaceGeo` holds `Coords` and `Grids`.
- `ShaderCache.fs` regenerated (5 entries; the surface and the marker entry are new).
- `SelfTest.fs`: the two calls of `Display.packed` (T17, T19) now call `Display.texels`, and the field `Tints` is no longer part of the input (tints are per face now, so T19 no longer passes the tint list through the colour code). No threshold, tolerance or expected value was changed.

**Where this contradicts the documents.**
- SPEC 7.1 "Nearest filtering with banded and categorical legends": a band or class border is now a curve between the texel centres in every mode. At a texel centre the picture still shows the band or class of that texel.
- SPEC 7.1 "an invalid texel takes the mean color of its valid 4-neighbors": an invalid texel has weight 0 in the interpolation, so the valid texels around a pixel fill it; a pixel without any valid texel among its four nearest shows #c8c8c8 as before.
- BINDINGS section 6 ("No textures. Texel quads with vertex colors", "Smooth and flat") and the row for 7.1 in its amendment table no longer describe the code. `docs/BINDINGS.md` was not edited.

**Decisions inside F1 that a human may want to review.**
- The legend coordinate is interpolated, not the value. For a banded legend with uneven breakpoints the border between two texels therefore lies where the band coordinate crosses, not where the linearly interpolated lux value would cross. Both agree at the texel centres.
- The quadratic B-spline was taken for memberships because it is the smoothest kernel whose centre weight (0.5625) stays above one half: every texel centre shows its own zone, class and region. By the kernel a single isolated texel comes out as a dot of about 0.6 texel in diameter (computed, not looked at).
- Between two different zones or classes the largest summed weight wins; the candidates are the classes of the four nearest texels.

**Unchanged.** The simulation grid, all columns, fields, statistics and panels; the hover readout (per texel); paint, which still assigns whole texels; the scene and file format; picking.

**Checks (2026-12-18, final state of F1).**
- `dotnet build src/Superserver`: 0 errors, no FS warning outside `.g.fs`.
- Self-test: `SUMMARY passed=19 failed=1 notrun=0` (T13, O1). Every T line is identical to the run of the audit except the timings of T17 (`fields+colors after dimming=2.3 ms`, budget 50); T19 still reports `colours=445952 bytes`.
- Smoke, all 29 cases: 28 PASS, `office-optimize` FAIL (1359 W is not lower than 1264 W, O1). No console error, no page error.
- Headless probes (Chrome, OpenGL backend), looked at as screenshots: office V1 (default camera and close-up from above), office V0, office V6 from above, office with probe P1 (region and occluder tints), office `paint1` in V0 and V2, hall V1, and a close-up of a stroke painted with the mouse (S-shaped stroke and one dab with the Meeting zone, brush 0.5 m). Bands, zones, classes, region and tints sit where they did before; no texel staircase is left. The first probe ran with `?nocache=true`, so the shader was compiled in the browser.
- Shader cache after a normal load: 5 shipped, 5 in the browser, compiled at run time 0, unused 0.

**Not verified.** V3, V5, V7, V8, V9 and V10 pictures with the new shader (they use the same three code paths as V1, V2 and V6, which were looked at); a continuous legend with a logarithmic scale; frame time on a weak or integrated GPU; a device pixel ratio above 1; browsers other than headless Chrome; a scene near `MAX_TEXELS`.

**Left open for the user.** A painted zone is still a set of 25 cm texels. Its outline is now a smooth curve, but it follows that grid, so it can differ from the brush ring by up to half a texel and a stroke edge wobbles at that scale. Two ways to go further, neither done:
1. A finer grid as a setting of the scene (the scene file already carries `texel.room` and `texel.furniture`; there is no control for them). Clean, because light and paint get finer together; the cost is the table above, about 4 times the data per step, and the paint of the scene has to be resampled when the setting changes.
2. A paint mask finer than the simulation grid, sampled at the texel centres for the analysis. Cheap in data, but the picture would then show painted area that no target texel stands for.


### F2 Code compaction (2026-12-18)

Requested: eliminate redundancy, raise abstraction, shorten code, minimise comments. No change of behaviour intended.

- F# sources without generated files: 9719 → 8917 lines. Library and server 4496 → 4200, client 5223 → 4717.
- Main merges: JSON writers and readers on shared helpers; `Fields.compute` and `Fields.redim` on one step; one update helper for lights, boxes and zones in `Edit.fs`; shared row helpers in `GuiPanels.fs`, `Primitives.labelRow`; the surface shader on helper functions, the frustum clip of `Lines` as a loop; `Segment` as the type of a 3D line; arrival messages, undo/redo and delays in the reducer and its helpers.
- Removed, used nowhere else: `Sim.zeroColumns`, `Edit.rotatedBox`, `QueryHandlers.explained`. `OrbitController.update` lost its unused `env` parameter. Shader cache regenerated (two shaders changed).
- Checks on the final tree: build 0 errors, no FS warning; self-test `passed=19 failed=1` (T13, O1), every T line equal to the run of F1 except the timings of T17; preset dumps byte-identical; endpoint checks and `--check-explain` pass; smoke 28 of 29 (`office-optimize`, O1) with the result texts of the F1 run; shader cache 5 shipped, 0 compiled at run time.
- Screenshots of the 29 smoke cases against those of F1, above the status bar: 13 identical; the others differ in 1 to 75 pixels by one level of 255, and in three by the origin cube of the coordinate cross lying above or below the axis lines. Two runs of the same build differ in the same way (the order within one pass is arbitrary), so this is noise of the renderer; a few single pixels differ by one level in every run, from reordered shader arithmetic.
- Not verified: touch input of the camera, and everything listed as not verified under F1.
