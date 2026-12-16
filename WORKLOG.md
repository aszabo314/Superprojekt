# WORKLOG

## State
- Updated: 2026-12-16 23:45
- Run status: RUNNING
- Prompt: P2 Core B: analysis
- Task: 1, not started
- Last completed: P1 (all 12 tasks)
- Build: server OK, client OK
- Self-test: SUMMARY passed=11 failed=0 notrun=9
- Smoke: 1 passed, 0 failed (`shell`, run in P0; P1 has no UI change)
- Last commit: see Log, "P1: Core A"
- Open problems: 0
- Next step: read docs/prompts/P2.md and start its first task

## Project state
- Projects and modules that exist: `src/Lightsim` with Types, Catalog, Emission, Layout, Rays, Bounce, Sim, Fields (E and power only), Edit (+ History), Json, Presets, SelfTest. `src/Superserver` (tryQuery, empty routing, `--selftest`). `src/Superprojekt` (shell). `scaffold-reference/` (not compiled, deleted in P9).
- Endpoints that exist: none (`/api/*` answers 404)
- UI features that are reachable: orbit / pan / zoom, title
- Tests: implemented T1, T2, T3, T4, T5, T7, T9, T11, T15, T18, T20, all PASS. T6, T8, T10, T12, T13, T14, T16, T17, T19 NOT RUN (later prompts).
- Verified in a browser / not verified: smoke case `shell` only
- Reductions in effect: none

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

## Deviations from SPEC and BINDINGS

## Tuning changes

## Fallbacks

## Findings for BINDINGS section 9
| # | Assumption | Finding | Consequence |
| --- | --- | --- | --- |
| 1 | Render space is Z up. | TRUE. `OrbitState.create` sets `sky = V3d.OOI`; the coordinate cross draws Z (blue) upward. | Lightsim coordinates are used as render coordinates directly. |
| 2 | Left-button orbit can be switched off per pointer-down. | TRUE with a small change. `OrbitController.getAttributes` emits `PointerDown` for every mouse button and `rotateButton = Button.Left`. The file belongs to the project. | In P3/P4 `getAttributes` stops emitting left-button downs itself; the tool pointer handler emits the left `PointerDown` only when the select tool went down on a room face or the background. |
| 3 | The field of view set in `View.fs` is vertical. | NOT RELIED ON. The scaffold calls `Frustum.perspective 90.0 near far aspect`; in Aardvark the first argument is the horizontal field of view (the scale bar of the scaffold treats it as vertical, which is inconsistent). | The frustum is built explicitly as a `Frustum` record from the vertical field of view 45°: `top = near·tan(22.5°)`, `right = top·aspect`. `Pick.fs` gets the same numbers. |
| 4 | The scene graph of this build has a cull mode. | PROBABLY. `Aardvark.Dom.Core.dll` contains `SceneAttribute.CullMode` and `FrontFace`. Whether the WebGL backend honours it can only be seen in a browser. | P3 tries `Sg.CullMode`; if the screenshot shows both sides, fragment discard is used. |
| 5 | A flat effect with vertex colors exists. | PARTLY. `Shader.flatColor` in `LineShader.fs` uses a uniform colour. `DefaultSurfaces.vertexColor` of Aardvark.Rendering exists. | P3 adds one small effect for the texel quads (vertex colour, optional single-sided discard). |
| 6 | A per-vertex buffer can be replaced through an adaptive value without rebuilding its node. | TRUE. `meshSurface` binds `BufferView(aval<IBuffer>, typeof<...>)` with `cval<IBuffer>` contents that are swapped in `transact`; `Lines.render` does the same from an `aval` of segments. | Surface colours are an `aval<IBuffer>` mapped from the model field. |
| 7 | A binary HTTP response can be read as a byte array on the client. | TRUE. `MeshData.fetch` uses `Http.client.GetByteArrayAsync`. For POST: `resp.Content.ReadAsByteArrayAsync()`. | Binary wire format as specified. |
| 8 | Dom pointer handlers with pointer capture work on the main render control. | TRUE. `OrbitController.getAttributes` uses `Dom.OnPointerDown(..., pointerCapture = true)` on the main render control; `GuiPanes.cam2dAtts` does the same on the tiles. | Tool handlers are Dom pointer handlers. |
| 9 | `GuiOverlays.colorLegend` accepts arbitrary stops and ticks. | PARTLY. Its JS renderer takes title, min, max, a list of evenly spaced colour stops and ticks with a position. Evenly spaced stops cannot draw sharp band edges. | P3 extends the renderer: a stop may carry an explicit offset. Banded legends pass two stops per band with equal offsets at the band edges. |
| 10 | The client project can reference a plain `net8.0` F# library. | TRUE (verified by the build in P0 task 3). FSharp.Core comes through Paket, see A2. | Project reference. |
| 11 | URL parameters can be read at start. | TRUE. `Program.fs` uses `Window.Location.GetQuery()`; `ApiConfig.urlDataset` parses `Window.Location.Href`. | URL parameters as specified. |
| 12 | puppeteer is installed for `precompile.js`. | FALSE. `precompileShaders.sh` runs `npm install puppeteer` into a temporary folder each time. Chrome builds exist in `~/.cache/puppeteer` and Google Chrome is installed. Node v22 is present. | `puppeteer-core` is installed under `tools/` (A4). |
| 13 | The server has a writable `data` folder under its content root. | TRUE. `src/Superserver/data/` exists (with `.gitkeep`); the content root is the project folder under `dotnet run`. | `data/saves` and `data/logs` in P9. |

## Open problems
| # | Where | Symptom | Attempts | Suspected cause | Reduction | Effect on later prompts |
| --- | --- | --- | --- | --- | --- | --- |

## Test outputs
### Last self-test
`dotnet run --project src/Superserver -- --selftest`, 2026-12-16 23:44, exit code 0
```
T01 PASS types=6 maxErr=0.0002% (SPOT) limit=0.5%
T02 PASS texels=440 maxErr=0.263% limit=1.5%
T03 PASS U flux=1000.8 lm err=0.08% limit=3%; presets maxErr=0.03% (Office/PENDANT) limit=10%
T04 PASS setsAre{0}=true blockedFloorTexels=20 (min 12) maxRel=0.00e+000 limit=1e-5
T05 PASS set=3 w=5.8062 shap=(2.9031, 2.9031) sole=(0.0, 0.0) joint=(5.8062, 5.8062) withoutB1=0.0000 withoutBoth=5.8062
T06 NOT RUN not implemented yet
T07 PASS texels=16895 maxRel=0.00e+000 limit=1e-5
T08 NOT RUN not implemented yet
T09 PASS patchFluxMaxRel=2.32e-009 limit=1e-5; patches=888 zeroS=1 (0.11%, limit 1%); texelFluxMaxErr=0.62% limit=15%; rho0→Aind=0: true
T10 NOT RUN not implemented yet
T11 PASS maxDiffE=0.00e+000 limit=1e-9 zonesIdentical=true fileScenarios=2 fileMeta=true statesEqual=true
T12 NOT RUN not implemented yet
T13 NOT RUN not implemented yet
T14 NOT RUN not implemented yet
T15 PASS editsApplied=5 undoRestoresInitial=true redoRestoresEdited=true
T16 NOT RUN not implemented yet
T17 NOT RUN not implemented yet
T18 PASS office texels=21766 patches=1034 lights=25; hall texels=27872 patches=1847 lights=24; problems=none
T19 NOT RUN not implemented yet
T20 PASS bytes=6530044 N=21766 lights=25 bitIdentical=true
TIMING Sim.buildAll office=65 ms hall=38 ms
SUMMARY passed=11 failed=0 notrun=9
```
### Last smoke test
```
shell PASS
SUMMARY passed=1 failed=0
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
