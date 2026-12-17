# Light demonstrator

A throwaway lighting-design demonstrator on a synthetic scene of axis-aligned boxes: shadow explanation, cost of upkeep, edit prediction and scenarios. It is built on the Superprojekt scaffold.

- **Lightsim** (`src/Lightsim`) — plain F# library: scene model, simulation, analysis, state functions, JSON, presets, self-test.
- **Superserver** (`src/Superserver`) — ASP.NET Core + Giraffe. Runs the heavy Lightsim functions behind HTTP endpoints, hosts the client, stores save files and logs, runs the self-test.
- **Superprojekt** (`src/Superprojekt`) — Blazor WebAssembly client. Aardvark.Dom Elm-style architecture, WebGL2 rendering.

The design is in `docs/SPEC.md`, its binding to this code base in `docs/BINDINGS.md`. `WORKLOG.md` records the state of the build, deviations and open problems. `CLAUDE.md` holds the rules and pitfalls of the code base.

## Prerequisites

The .NET 8 SDK with the WASM workload; Node.js for the smoke test.

```sh
dotnet workload install wasm-tools   # once per machine
dotnet tool restore                  # paket, adaptify, fshadeaot
dotnet paket restore                 # once per clone
```

## Run the application

```sh
dotnet run --project src/Superserver
```

Open `http://localhost:8002`. The server project references the client, so one build produces both; the first build links the native WASM runtime and takes a few minutes.

Save files are written to `src/Superserver/data/saves`, exported session logs to `src/Superserver/data/logs`.

## The screen

| Area | Content |
| --- | --- |
| Top bar | Preset menu (Office, Hall), the five tools, Undo, Redo, the display mode menu (V0 to V10), the unit switch (W, kWh/a, EUR/a), the toggles Zones and Mounting points, Save, Load, Help. |
| Left panel | Light types, box kinds, the zone list (add, edit, delete, active zone), brush radius, probe radius, room reflectance, exposure of the shaded view. |
| Viewport | The 3D view with the legend (a click opens the legend editor), the hover readout, the scale bar and the orientation indicator. |
| Right panel | The tabs Properties, Explain, Cost, Suggestions, Scenarios. A running preview shows its block above the tabs. |
| Status bar | Power, fulfilment, number of lights, investment, time of the last recompute, scene name. |

## Camera

| Input | Action |
| --- | --- |
| Right drag | Orbit |
| Left drag | Orbit, with the select tool on a room face or the background |
| Middle drag | Pan in the view plane |
| Shift + drag | Pan in the floor plane |
| Wheel | Zoom |
| Double-click | Move the orbit centre to the surface under the pointer |
| F | Centre on the selection |
| T | Top view |
| Home | Default view |

## Tools

The left mouse button belongs to the active tool.

| Tool | Key | Left button |
| --- | --- | --- |
| Select | V | A click selects a light or a box; a click on a room face deselects. A drag moves a light (to mounting points) or a movable box (on the floor grid). |
| Light | L | Installs a light of the active type at the nearest free mounting point. |
| Box | B | Places a box of the active kind on the floor where it does not overlap. |
| Paint | P | A drag on a room face assigns the active zone within the brush radius; a click on a box face assigns its whole face; Shift + click fills a room face; Alt erases. |
| Probe | R | A click or drag sets the region the Explain and Suggestions tabs describe; Shift + click takes the whole zone; Escape clears it. |

## Keys

| Key | Action |
| --- | --- |
| V, L, B, P, R | Tools |
| Delete, Backspace | Delete the selected light or movable box |
| Y | Rotate the selected box by 90°; toggle the yaw of the selected light |
| K | Lock or unlock the selected light |
| \[ and \] | Dimming of the selected light −5 % and +5 % |
| 0 to 9 | Display modes V0 to V9 (V10 in the Display menu) |
| Ctrl+Z, Ctrl+Y | Undo, redo |
| Escape | Close a dialog, cancel a preview, clear the region, leave a tool |
| H | Help overlay with these tables, the self-test and the log export |

## Tabs

| Tab | Content |
| --- | --- |
| Properties | The selected light (type, mounting point, yaw, dimming, lock, power, utilisation, removal check; Delete, Show contribution) or box (kind, position, size, zone of the top face; Rotate, Delete, Show blocked light). Without a selection: All lights to 100 %. |
| Explain | Why the region is as bright as it is: balance of target, illuminance and deficit, the cause, the lights that contribute, the boxes that block light, and "Preview without" a box. |
| Cost | Total power split into need, overshoot and off-target, per zone and per light; "Optimize dimming" and "Compute zone costs". |
| Suggestions | List 1: edits that raise the region (add, move, raise a light, remove a box), each with predicted gain, Preview and Apply. List 2: savings (optimizer, removable lights, lights with low utilisation). |
| Scenarios | Snapshot stores the current state. Per scenario: Restore (one undo step), Reference (the comparison of display mode V10), Delete. The plot shows power against fulfilment. |

Save stores the scene and the scenarios on the server under a name; Load lists the stored files. Loading a file clears the undo history.

## URL parameters

| Parameter | Meaning |
| --- | --- |
| `preset=office` or `hall` | Preset scene |
| `mode=V0` to `V10` | Display mode |
| `tab=properties`, `explain`, `cost`, `suggestions`, `scenarios` | Open tab |
| `probe=P1` to `P5`, `H1`, `BASE` | Region of a planted case (P1 to P5 and BASE in the office, H1 in the hall) |
| `script=<name>` | Demo script, run once after the load; the element `#script-done` appears when its requests have landed |
| `bench=1` | Timing run; the result appears in `#bench` |
| `nocache=true` | Clears the shader cache of the browser |

Demo scripts:

| Script | Does |
| --- | --- |
| `edit1` | Installs a panel at a mounting point. |
| `paint1` | Adds a zone and fills the far wall with it. |
| `previewSB1` | Previews the office without the shelf SB1. |
| `optimize1` | Runs the dimming optimizer. |
| `applyFirst` | Applies the first suggestion of list 1 (use with `probe=` and `tab=suggestions`). |
| `scen1` | Snapshot, optimizer, snapshot, first scenario as reference, display mode V10 (use with `tab=scenarios`). |

Example: `http://localhost:8002/?preset=hall&probe=H1&tab=suggestions&script=applyFirst`.

## Run the self-test

```sh
dotnet run --project src/Superserver -- --selftest
```

Prints one line per test and a `SUMMARY` line; the exit code is 0 when no test failed. The web host does not start. The same text is behind "Run self-test" in the help overlay (`GET /api/selftest`).

## Run the smoke test

```sh
cd tools && npm install && cd ..     # once: puppeteer-core
dotnet run --project src/Superserver # in another terminal
node tools/smoke.js                  # optional arguments: base URL, case names
```

Or in one step, with the server built: `sh tools/smoke-run.sh [case ...]` starts the server on port 8002, runs the cases and stops it.

The script opens each case in headless Chrome, fails on console errors, page errors and failed requests, and writes `out/smoke-<name>.png`. It uses the Chrome at `PUPPETEER_EXECUTABLE_PATH`, else the newest Chrome in `~/.cache/puppeteer`, else the installed Google Chrome. On macOS it runs the browser with the OpenGL backend (`--use-angle=gl`): with the Metal backend a headless page stops getting frames while the display of the machine sleeps. `SMOKE_ANGLE=<backend>` overrides the choice.

## Development

- **Model changes**: edit `Model.fs` (or `CameraModel.fs`), then run `./adaptify.sh` / `adaptify.cmd` to regenerate the `.g.fs` files. Never edit those by hand.
- **Type check**: `dotnet build src/Superprojekt/Superprojekt.fsproj -p:WasmBuildNative=false` skips the native link (~30 s).
- **Shader changes**: neither the F# build nor the shader AOT step can prove a shader compiles to WebGL2 — load the page in a browser and check the console (the smoke test does this).
- **Shader cache**: `precompileShaders.cmd` / `.sh` regenerates `src/Superprojekt/ShaderCache.fs`, which seeds the browser's shader cache on first visit. A stale cache is not an error — a missing shader just compiles at runtime.
