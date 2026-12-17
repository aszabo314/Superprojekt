# Light demonstrator

A throwaway lighting-design demonstrator on a synthetic scene of axis-aligned boxes: shadow explanation, cost of upkeep, edit prediction and scenarios. It is built on the Superprojekt scaffold.

- **Lightsim** (`src/Lightsim`) — plain F# library: scene model, simulation, analysis, state functions, JSON, presets, self-test.
- **Superserver** (`src/Superserver`) — ASP.NET Core + Giraffe. Runs the heavy Lightsim functions behind HTTP endpoints, hosts the client, runs the self-test from the command line.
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

## Run the self-test

```sh
dotnet run --project src/Superserver -- --selftest
```

Prints one line per test and a `SUMMARY` line; the exit code is 0 when no test failed. The web host does not start.

## Run the smoke test

```sh
cd tools && npm install && cd ..     # once: puppeteer-core
dotnet run --project src/Superserver # in another terminal
node tools/smoke.js                  # optional arguments: base URL, case names
```

Or in one step, with the server built: `sh tools/smoke-run.sh [case ...]` starts the server on port 8002, runs the cases and stops it.

The script opens each case in headless Chrome, fails on console errors, page errors and failed requests, and writes `out/smoke-<name>.png`. It uses the Chrome at `PUPPETEER_EXECUTABLE_PATH`, else the newest Chrome in `~/.cache/puppeteer`, else the installed Google Chrome.

## Development

- **Model changes**: edit `Model.fs` (or `CameraModel.fs`), then run `./adaptify.sh` / `adaptify.cmd` to regenerate the `.g.fs` files. Never edit those by hand.
- **Type check**: `dotnet build src/Superprojekt/Superprojekt.fsproj -p:WasmBuildNative=false` skips the native link (~30 s).
- **Shader changes**: neither the F# build nor the shader AOT step can prove a shader compiles to WebGL2 — load the page in a browser and check the console (the smoke test does this).
- **Shader cache**: `precompileShaders.cmd` / `.sh` regenerates `src/Superprojekt/ShaderCache.fs`, which seeds the browser's shader cache on first visit. A stale cache is not an error — a missing shader just compiles at runtime.
