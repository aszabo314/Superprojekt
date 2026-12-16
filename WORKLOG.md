# WORKLOG

## State
- Updated: 2026-12-17 00:12
- Run status: RUNNING
- Prompt: P3 Server API and viewer
- Task: 1, not started
- Last completed: P2 (all 11 tasks; DONE WITH OPEN PROBLEMS)
- Build: server OK, client OK
- Self-test: SUMMARY passed=19 failed=1 notrun=0 (T13 FAIL, row P4 only, open problem O1)
- Smoke: 1 passed, 0 failed (`shell`, run in P0; P1 and P2 have no UI change)
- Last commit: see Log, "P2: Core B"
- Open problems: 1
- Next step: read docs/prompts/P3.md and start its first task

## Project state
- Projects and modules that exist: `src/Lightsim` complete: Types, Catalog, Emission (+ Fmt), Layout, Rays, Bounce, Sim, Fields, Region, Attribution, Optimizer, Edit (+ History), Suggest, Display, Pick, Json, Presets, Panels, SelfTest. `src/Superserver` (tryQuery, empty routing, `--selftest`). `src/Superprojekt` (shell). `scaffold-reference/` (not compiled, deleted in P9).
- Endpoints that exist: none (`/api/*` answers 404)
- UI features that are reachable: orbit / pan / zoom, title
- Tests: T1 to T20 implemented. 19 PASS, T13 FAIL (row P4, see O1).
- Verified in a browser / not verified: smoke case `shell` only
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

## Deviations from SPEC and BINDINGS
| # | Where | SPEC / BINDINGS says | What the code does | Why |
| --- | --- | --- | --- | --- |
| D1 | P2.5 | BINDINGS 3.3 lists `Edit.fs` after `Suggest.fs` and `Display.fs` in the compile order. | `Edit.fs` is compiled before `Suggest.fs`. Order: Types, Catalog, Emission, Layout, Rays, Bounce, Sim, Fields, Region, Attribution, Optimizer, Edit, Suggest, Display, Pick, Json, Presets, Panels, SelfTest. | P2 task 5 requires `Suggest.apply` to go through `Edit.fs`, and the candidate search needs `Edit.mountFree`. F# compiles in file order. |
| D2 | P2.1 | SPEC 6.2, 6.4, 6.5, 6.6: a target is met if E >= Tgt. | "Met" is E >= Tgt · (1 − 1e−6) (`MET_TOL` in `Types.fs`, `Fields.met`). Used for fulfilled share, cause class, target status, removal check and the side effect of MOVE. | The repair step of the optimizer (SPEC 6.6 step 4) guarantees only E >= T' · (1 − 1e−6). With the strict comparison every binding texel of an optimized state would count as UNMET and the fulfilment would drop after "Optimize dimming". No test threshold is affected. |

## Tuning changes
| # | Where | Knob (SPEC 11.3) | From | To | Reason | Result |
| --- | --- | --- | --- | --- | --- | --- |
| U1 | P2.11 | 2, shelf height | 2.2 m | 2.1 m | T12 (c) failed at 2.2 m: sole(SB1) = 42.25 lx, simulated gain 36.59 lx, limit 37.02 lx. Cause is the scene, not the code: the direct gain equals sole exactly (+42.24 lx), but the north face of SB1 reflects 14.8 lx onto the desk and the face of SA1 behind it only 6.5 lx, so the indirect part drops by 5.7 lx when SB1 goes. Knob 1 (PANEL flux 5500 to 8000) was scanned first: T12 (c) fails at every value, and 5500 breaks the Baseline and P3. | T12 PASS (sole 73.28, simulated 67.73, limit 64.95). All other rows of T13 unchanged (P1 still OCC with shelves on top). `Catalog.boxKinds`, kind `shelf`. |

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
| O1 | P2.10, T13 row P4 | After "Optimize dimming" on the office preset the power rises (1264 W → 1359 W) and the six lights nearest to P4 drop only from 6.00 to 5.56 (expected: at most 4.50, power lower). Fulfilment rises 0.875 → 0.927. The first two conditions of row P4 hold (fulfilment 217 %, overshoot > 0). All other rows of T13 pass. | The three knobs of SPEC 11.3 that touch the office, one at a time: (1) PANEL flux 5500, 6000, 7000, 7500, 8000: P4 fails at every value (sum of d 5.6 to 6.0, power 1360 to 1380 W). (2) Shelf height 2.0 to 2.6: fails at every value. (3) Planted dimming level 0.30 to 0.50: fails at every value, the result of the optimizer does not change. Knob 4 (HIGHBAY) does not touch the office. | The algorithm of SPEC 6.6, implemented as written, cannot lower the power in this scene. Step 1 gives a texel with Emax just above its target the full target, and one with Emax just below it 0.9 · Emax. The desks next to the planted cases P1 and P2 (D-K5-01, D-K5-11, D-K6-00, D-K6-01) have Emax from about 370 to above 500 lx, so some of their texels are reachable with a margin of a fraction of a lux. Every light contributes a few lux to these texels (direct or by the bounce), so the repair step scales all lights back to about 100 % and the polish step has no slack. After the run only two texels are binding, one on D-K5-01 and one on D-K6-00. Check: with these four desk tops taken out of the zone, the same code gives 1264 W → 1079 W and 6.00 → 2.91. T10 (brute force comparison) passes, so the optimizer itself is correct. | None. The optimizer stays exactly as specified. Not changed: thresholds, formulas, algorithm (SPEC 11.3 rule 1). A possible fix for a human to decide: make step 1 continuous, T' = min(Tgt, UNREACHABLE_KEEP · Emax). | P7 (Cost tab, `#btn-optimize`, smoke case `office-optimize`): the button works, but on the untouched office preset the result line shows a higher power. After fixing the planted errors (for example adding the missing light of P2) the optimizer saves power. T13 stays FAIL in every later self-test run. |

## Test outputs
### Last self-test
`dotnet run --project src/Superserver -- --selftest`, 2026-12-17 00:07, exit code 1 (T13 FAIL)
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
T17 PASS all columns=55.5 ms (budget 3000); one light=1.5 ms (budget 150); attribution P1=0.1 ms (budget 50); optimizer=99.7 ms (budget 2000); fields+colors after dimming=3.2 ms (budget 50); median of 3 after one warm-up run
T18 PASS office texels=21610 patches=1034 lights=25; hall texels=27872 patches=1847 lights=24; problems=none
T19 PASS scenarios=2; office: P1 cause=OCC previewWithoutSB1 simulated=67.6 lx, optimize P 1240→1367 W, cost rows=25; hall: applied "Move L-2-0 (HIGHBAY) to mounting point 39 (7.0, 8.0).", suggestion rows=8+8, colours=445952 bytes, file=17275 chars, scatter dots=3
T20 PASS bytes=6483244 N=21610 lights=25 bitIdentical=true
TIMING Sim.buildAll office=55 ms hall=37 ms
SUMMARY passed=19 failed=1 notrun=0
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

### P2 Core B: DONE WITH OPEN PROBLEMS
- Tasks done: 1 to 11.
- Tests: T1 PASS, T2 PASS, T3 PASS, T4 PASS, T5 PASS, T6 PASS, T7 PASS, T8 PASS, T9 PASS, T10 PASS, T11 PASS, T12 PASS, T13 FAIL (row P4; Baseline, P1, P2, P3, P5 ok), T14 PASS, T15 PASS, T16 PASS, T17 PASS, T18 PASS, T19 PASS, T20 PASS.
- Verification: (1) server build and client type check green. (2) NOT MET: the self-test exits with code 1 because of T13. (3) T17 prints five times: all columns 55.5 ms, one light 1.5 ms, attribution P1 0.1 ms, optimizer 99.7 ms, fields + colours 3.2 ms. (4) Thresholds, tolerances and expected values compared once more with SPEC 12.2, 11.1, 11.2 and BINDINGS 10.1: no difference.
- Smoke: not rerun (no UI or endpoint change).
- Assumptions: A19 to A30. Deviations: D1 (compile order), D2 (tolerance of "met").
- Tuning: U1 (shelf height 2.1 m).
- Open problems: O1 (T13 row P4, optimizer result on the office preset).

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
