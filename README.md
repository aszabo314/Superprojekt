# Superprojekt

A project scaffold for browser-based 3D inspection of textured mesh datasets (terrain scans, photogrammetry, multi-epoch surveys of one site).

- **Superserver** — ASP.NET Core + Giraffe. Reads mesh datasets from disk, serves them to the client, answers spatial queries on an Embree BVH, and hosts the client.
- **Superprojekt** — Blazor WebAssembly client. Aardvark.Dom Elm-style architecture, WebGL2 rendering. A thin client: heavy compute belongs on the server.

The scaffold contains the rendering pipeline, the client/server plumbing and a small set of UI primitives, wired into a minimal viewer. It ships **no datasets and no application logic** — it is the starting point for an app, not an app.

## What is included

| Area | Contents |
| --- | --- |
| Mesh rendering | One forward mesh shader: textured / shaded / slope-colour base, per-mesh false colour (sensor range, incidence angle, triangle shape quality), solid / ghost / hidden per mesh, isolation darkening, in-view near and far cut planes with an inked intersection line |
| Shader techniques without a data source yet | Signed scalar difference map with value isolines, sphere region mask, sphere∩surface band, clip planes, per-vertex and screen-space solidity gates, dithered dissolve — all compiled in and bound to "off" in one place (see `CLAUDE.md`) |
| Image-space passes | Silhouette outlines and world-Z elevation isolines from an offscreen G-buffer; occlusion-free per-mesh footprint contours from a coverage pass |
| 3D marks | Pixel-constant lines, screen-constant glyphs and discs sized in the vertex shader, duplex (white core + ink outline) drawing helpers |
| Views | Orbit camera main view; a strip of top-down orthographic tiles, one per mesh |
| UI | Top bar (cut sliders, cursor coordinate, mesh menu, settings), toast, scale bar, colour legend, orientation indicator; primitives: toggle, slider, log slider, number input, button bar, attribute-driven JS render bridge |
| Server | Dataset discovery, binary mesh + texture atlas endpoints, ray and closest-point queries |
| Tooling | Adaptify model generation, precompiled shader cache, Docker image, single-file distributable, mesh decimation script |

## Quick start

Prerequisites: the .NET 8 SDK with the WASM workload.

```sh
dotnet workload install wasm-tools   # once per machine
dotnet tool restore                  # paket, adaptify, fshadeaot
dotnet paket restore                 # once per clone
dotnet run --project src/Superserver
```

Open `http://localhost:8002`. The server project references the client, so one build produces both; the first build links the native WASM runtime and takes a few minutes.

With an empty `src/Superserver/data` folder the viewer starts and reports that the server has no datasets.

## Adding a dataset

A dataset is a folder under `src/Superserver/data`; each subfolder is one mesh.

```
src/Superserver/data/
  default.txt                 optional: the name of the dataset to open at start
  <dataset>/
    <mesh>/
      scan.obj                the geometry (required)
      scan_atlas.jpg          texture atlas (optional; scan.jpg also works)
      scan_centroid.txt       world coordinate of the OBJ origin (optional)
      scan_sensor.txt         measured sensor station (optional)
```

- **Geometry**: a Wavefront OBJ. Only triangles are read; `vt` texture coordinates are used when present, OBJ normals are ignored (the server computes area-weighted vertex normals). A mesh folder's first `.obj` in name order is the one displayed.
- **Atlas**: a JPEG named after the OBJ (`<obj>_atlas.jpg` or `<obj>.jpg`). A mesh without one renders with a placeholder texture; switch the rendering mode to Shaded or Slope.
- **Centroid** (`*centroid.txt`): one line `x y z` (lines starting with `#` are skipped), the world coordinate of the OBJ's origin. OBJ coordinates are stored as 32-bit floats, so georeferenced data should keep small local coordinates in the OBJ and put the large offset here. Without the file the origin is `0 0 0`.
- **Sensor** (`*sensor.txt`): same format, the measured position of the scanner. Without it the mesh origin is taken as the sensor position; the range and incidence colourings are measured from there.
- Meshes are listed in folder-name order. The first eight get their own footprint contour.

Dataset folders are discovered per request — add one and reload the page. A mesh that has been loaded once stays cached until the server restarts, so restart after changing a mesh file. `?dataset=<name>` in the URL opens a specific dataset.

**Large extents**: the main view's far plane sits at 1000 m. A dataset spanning more than that needs a render scale below 1 — add an entry to `DatasetScales` in `Model.initial` (`src/Superprojekt/Model.fs`), e.g. `Map.ofList ["my-glacier", 0.01]`.

`tools/decimate.py` writes a reduced-triangle copy of a dataset (needs Python with `pymeshlab`).

## Using the viewer

| Input | Action |
| --- | --- |
| Left or right drag | Orbit |
| Middle drag | Pan in the view plane |
| Shift + drag | Pan in the world XY plane at constant height |
| Wheel | Zoom |
| Double-click (left), or right double-click | Fly the orbit centre to the surface point under the cursor |
| Esc | Close the open menu |

- **Top bar**: near and far cut sliders, the cursor's world coordinate, the **▦ mesh menu** (show/hide a mesh, per-mesh false colour: texture / range / shape / incidence) and the **⚙ settings** (dataset switcher, rendering mode, outline and isoline tuning, ghost and shading parameters, dataset and camera readouts).
- **Tile strip** (right edge): one top-down view per mesh. Drag pans, wheel zooms, hovering a tile previews that mesh alone in the main view, a click locks or releases the isolation. "Align to view" rotates the tiles to the main camera's heading, "N ↑" resets them; the strip's left edge resizes it.

## Development

```
src/Superprojekt/        the WASM client
  Model.fs               application state — one [<ModelType>] record
  Messages.fs            the Message union
  Update.fs              the reducer
  View.fs                the view function and the App definition
  MeshShaders.fs         all mesh / outline / coverage shaders
  MeshView.fs            mesh loading and the mesh scene builders
  ...                    the full compile order is in CLAUDE.md
  wwwroot/               index.html, style.css
src/Superserver/         the server
  data/                  datasets (empty in the scaffold)
tools/                   decimate.py, publish-bundle.sh
```

The working loop:

- **Model changes**: edit `Model.fs` (or `CameraModel.fs`), then run `./adaptify.sh` / `adaptify.cmd` to regenerate the `.g.fs` files. Never edit those by hand.
- **Type check**: `dotnet build src/Superprojekt/Superprojekt.fsproj -p:WasmBuildNative=false` skips the native link (~30 s).
- **Shader changes**: neither the F# build nor the shader AOT step can prove a shader compiles to WebGL2 — load the page in a browser and check the console.
- **Shader cache**: `precompileShaders.cmd` / `.sh` regenerates `src/Superprojekt/ShaderCache.fs`, which seeds the browser's shader cache on first visit. It needs Node.js and at least one dataset in the data folder (it waits for a full load). A stale cache is not an error — a missing shader just compiles at runtime.

`CLAUDE.md` holds the rules and pitfalls of the code base: state conventions, the render pipeline's contracts, coordinate spaces, adaptive-performance rules and framework gotchas.

## Deployment

- **Docker**: `docker compose up --build` builds both projects and serves the app on port 8080. The datasets in `src/Superserver/data` at build time are copied into the image.
- **Single-file distributable**: `tools/publish-bundle.sh [rid ...]` produces one self-extracting executable per platform under `publish/` (default: `win-x64`, `osx-arm64`, `linux-x64`), bundling the server, the client and every dataset in the data folder. It serves on `http://127.0.0.1:5055` and opens the browser.

## Server API

```
GET  /api/datasets                                  → string[]
GET  /api/datasets/default                          → string        default.txt, else the first dataset, else ""
GET  /api/datasets/{dataset}/centroids              → { mesh: [x,y,z] }
GET  /api/datasets/{dataset}/sensors                → { mesh: [x,y,z] }   only meshes with a sensor file
GET  /api/datasets/{dataset}/bboxes                 → { mesh: { min, max } }   world space; loads every mesh
GET  /api/datasets/{dataset}/mesh/{mesh}/{i}        → binary mesh (positions, uvs, normals, indices, centroid)
GET  /api/datasets/{dataset}/mesh/{mesh}/{i}/atlas  → JPEG
POST /api/query/ray        { name, index, origin, direction }  → { hit, t, point, triangleId }
POST /api/query/closest    { name, index, point }              → { found, point, distanceSquared, triangleId }
```

Query `name` is `"<dataset>/<mesh>"`; all query coordinates are world space (OBJ coordinates + the mesh's centroid).
