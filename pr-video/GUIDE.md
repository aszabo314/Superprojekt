# Rendering shots of the meshes

How to turn a shot description ("orbit the four scans, then push in on the overlap and fade to the error map") into stills and video. Written 2026-12-01 for whoever renders the next shot, Claude included.

- `shotkit.py` is the library, `shoot.py` runs a shot, `catalog.py` draws every look on a dataset, `shots/` holds worked examples.
- `intro/` holds the scouting for the ScanPin video intro (features that two unregistered scans show twice); its stills and report are in `out/intro_scout/`.
- It renders with the software renderer of [`../pr-figures`](../pr-figures/TECHNIQUES.md) (no GPU, no app). The app's own video tooling is a second, separate route, described at the end.

## Rules that apply to every picture

1. **No reference mesh.** No mesh is singled out, anywhere: no gold frame or gold border, no gold footprint, no "reference" label, and the matrix marks no mesh. Identity colours only tell meshes apart. `shotkit.PALETTE` is the app's palette without the reference gold (`#E69F00`), and `shotkit.matrix()` cannot draw the gold box.
2. **Lines must survive a small view.** Nothing thinner than `LINE_MIN` = 3 px of a 1080p frame (one full pixel when the video is shown 640 px wide). Every width in `shotkit` is given in 1080p pixels and scaled to the real size, and the drawing calls clamp to that floor. Labels: 28 px or larger.
3. **Check the small view.** `shoot.py --still` writes a 480 px copy next to every still (`*_small.png`), and every video gets a contact sheet of 480 px tiles. Look at those, not only at the full frame.
4. Light background, the app's colour families: the diverging blue-white-red ramp is only for signed differences, selection blue `#1a56db` only for a selection, ink `#292524` for marks.

## Setup on this machine

```
cd C:\repo\Superprojekt\pr-figures
uv venv --python 3.14 .venv
uv pip install --python .venv\Scripts\python.exe -r requirements.txt
C:\Strawberry\c\bin\gcc -O3 -shared -static-libgcc -o src\raster.dylib src\raster.c
.venv\Scripts\python.exe src\prep.py
```

- `pr-figures` was written on macOS: `render.py` calls `cc` and loads `raster.dylib`, `make_all.sh` calls `.venv/bin/python`. Building the library by hand under that name (the third line) is all Windows needs; nothing in `pr-figures` was changed.
- Rebuild `raster.dylib` if `raster.c` changes, or `render.py` will try to run `cc` and fail.
- `ffmpeg` is on the PATH (`C:\Windows\ffmpeg`).
- Run everything here with `..\pr-figures\.venv\Scripts\python.exe`.

## Datasets

All in `src/Superserver/data/<dataset>/<mesh>/`: one OBJ, one texture atlas, a `*centroid.txt` with the world offset of the OBJ origin. Mesh order is the sorted folder order; "Mesh 1" is index 0.

| dataset | meshes | size of one mesh | relief | detail (median edge) | texture | notes |
| --- | --- | --- | --- | --- | --- | --- |
| `study` | 4 rover scans of one Mars site (`Job_0789`, `0791`, `0792`, `0805`) | 12 to 31 m across | 1 to 4.5 m | 3 to 12 cm | 16384² colour, 280 to 420 texels/m | The set of the paper figures and the app's default. Has a registration (below). Mesh 1 has a 62 m² hole around its scanner. Pairs 1-2, 1-3, 1-4, 2-4 overlap; 2-3 and 3-4 do not. |
| `ScanPin - UserStory` | `PartA`, `PartB` | 18 to 31 m | 12 to 15 m | 19 to 25 cm | 2048² colour | Small and fast: 7 000 and 40 000 vertices. |
| `VictoriaCrater` | `HiRISE` (orbiter), `HiRISE_SuperRes`, `MER-B_CapeDesire_wbs` (rover) | 3.0 × 4.9 km, 1.0 × 1.0 km, 29 × 34 m | 83 m, 84 m, 19 m | 10 m, 1.4 m, 13 cm | 8192² grey, 4096² grey, 2048² colour | Three nested scales of one place: the set for a zoom from orbit to the ground. |
| `Hessigheim` | 3 epochs: `Hess-201803`, `-201811`, `-201903` | 53 to 67 m × 105 to 130 m | 11 to 46 m | 18 to 25 cm | 4096² colour, only 16 to 24 texels/m | Real-world coordinates (UTM). A quarter of the surface is steep (walls, vegetation). Textures go soft in close-ups. |
| `SETSM_glacier` | 9 satellite elevation strips, 2020-06 to 2024-10 | 6 to 15 km × 4 to 25 km; all together 33 × 25 km | 320 to 670 m | 20 m | up to 7135 × 12319 colour, 0.5 texel/m | A time series. Folder names start with the date, so `S["20200628"]` picks one. Use `zex=2` or more: the relief is 3 % of the width. |

- Exact numbers per mesh: run `catalog.py <dataset>`; it prints names and the framing pose and draws every look.
- `HiRISE*` and `SETSM` faces are wound downward. `shotkit` lights two-sided, so this needs no care.
- Only `study` has a registration: a trimmed ICP of every scan onto scan 1, computed by `pr-figures` and cached. It stands in for the app's landmark solve. `Scene("study", registered=True)` uses it. As loaded, scan 4 lies about 11 cm below scan 1.
- Any other pair: `S.icp(moving, onto)` runs the same ICP, or pass `transforms={mesh name: 4x4 world matrix}`.

## The model: a shot is two functions

```python
import shotkit as K
NAME, SIZE, FPS, SECONDS = "my_shot", (1920, 1080), 30, 8.0

def setup(q):                      # once per worker process: load, build paths
    S = K.Scene("study", registered=True)
    return dict(S=S, path=K.Path(S.frame(-62, 38)).to(S.frame(-20, 58, items=[S[3]]), 6).wait(2))

def frame(c, t, q):                # one frame at time t (seconds) -> float rgb (q.H, q.W, 3)
    f = K.Frame(c["S"], c["path"].at(t), q)
    for k, it in enumerate(c["S"].items):
        f.surface(it, "texture", priority=0.03 * (4 - k))
    return f.finish()
```

`frame` must be a pure function of `t`: frames are rendered out of order on many processes. `shots/study_orbit.py` is this shot with labels and a scale bar.

## Rendering it out

```
python shoot.py shots/my_shot.py --still 0 3 8     # single frames, full quality, plus *_small.png
python shoot.py shots/my_shot.py --draft           # half size, no supersampling: check the motion
python shoot.py shots/my_shot.py                   # final frames + out/my_shot/my_shot.mp4
python shoot.py shots/my_shot.py --prores          # also a ProRes 422 HQ .mov for an editor
```

- Work in that order. A still costs seconds; a draft of a 9 s shot took 46 s; decide framing and timing there.
- Output: `out/<name>/frames/f00000.png …` (the lossless master), `<name>.mp4` (H.264, yuv420p, bt709, plays everywhere), `<name>_sheet.png`.
- Frames already on disk are kept, so an interrupted render resumes. Editing the shot file invalidates them. `--force` re-renders.
- Other switches: `--size W H`, `--ss N`, `--fps F`, `--frames A B`, `--workers N`.
- Measured here (16 cores): the four textured study scans cost 2.2 s per frame as a draft and about 13 s at 1080p with 2× supersampling, per process; 12 processes run at once. Each process holds 2 to 3 GB at 1080p; `shoot.py` picks the process count from free memory. For 4K give `--workers 4`.

## Rendering meshes: looks

`Frame(scene, pose, q, bg=(1,1,1))` builds one frame. Draw calls, in this order:

| call | what it draws |
| --- | --- |
| `f.ghost(item)` | The figures' ghost: pale tint of the identity colour, elevation lines, outlines, a coloured border. Drawn at once, under everything, never hides anything. Use it for context around a subject. |
| `f.surface(item, look, ...)` | A solid surface, queued. `finish()` composites all of them per pixel by depth. |
| `f.ring(xy, r)`, `f.outline(field)` | Marks draped on the visible surface: a circle of r metres, or the outline (and tint) of any ground region. |
| `img = f.finish(shadow, edge, vignette)` | Composites, adds the drop shadow and the dark rim around the solids, returns the image. |

Looks of `surface` (all on `out/catalog/<dataset>.png`):

| look | result | main arguments |
| --- | --- | --- |
| `"texture"` | photo atlas × plaster shading | `gray=True` for the figures' grey; `tex_range=(0.60, 1.04)` is the pale figure look, `(0, 1)` natural contrast; `tex_size` 4096, or 8192 for close-ups |
| `"clay"` | plain plaster | `tint=0.45` mixes in the identity colour; `iso="auto"` adds elevation lines |
| `"flat"` | identity colour, shaded | `color=` |
| `"white"` | near-white surface, for marks to sit on | |
| `"scalar"` | values through a colour ramp, with value contours | `values=` per-vertex array or `f.field(...)`; `rng=(lo, hi)`; `cmap=None` is the app's diverging ramp (range must span 0), or a matplotlib name such as `"viridis"` |

Real colour, as a photo would show it: `f.surface(item, "texture", levels=(0, 255), tex_range=(0, 1), shading=0, sil=0)` and `f.finish(shadow=0, edge=0)`. That is the atlas untouched, with no line work at all.

Arguments every look takes:

- `opacity` 0..1: dissolve a mesh in or out. `where`: a per-pixel mask, solid only there.
- `T`, `offset`: draw the mesh moved (an exploded stack; `K.blend_T(item.T, u)` animates a registration snapping in on a scene loaded with `registered=False`).
- `priority`: metres by which this surface wins a depth tie. **Registered scans coincide and flicker without it**; give every overlapping surface a different value.
- `sil`: outlines at depth breaks. `rim`: a line along the mesh's own boundary (default 0, so scans join without seams). `iso`: elevation lines.

Ground regions come from `g = scene.grid()`, top-down rasters of every mesh on one grid:

- `g.sdf(item)` footprint (metres inside), `g.diff(a, b)` height difference, `g.dem(item)` heights, `g.on(item, xy)` a point lifted onto a mesh.
- "Solid only where mesh A also has surface": `f.surface(b, "texture", where=f.field(b, g.sdf(a), cval=-9.0) > 0)`.
- Error overlay: `f.surface(b, "scalar", values=f.field(b, g.diff(b, a)), rng=(-0.06, 0.06))`. This is the vertical difference of the two surfaces, as in the figures; the app measures along the surface normal instead.
- Overlap outline: `f.outline(np.minimum(g.sdf(a), g.sdf(b)), color=K.ACCENT, fill=(K.ACCENT, 0.16))`.

2D overlay, drawn after `finish()`: `o = K.Overlay(q)`, then `o.chip_to`, `o.label`, `o.flag`, `o.crosshair`, `o.scalebar`, `o.colorbar`, `o.caption`, `o.text`, `o.image(K.matrix(q, n=4, sel=(0, 3)), xy)`, and `img = o.over(img)`. World points go through `f.screen(P)` so labels follow the camera. Every call takes `alpha` for fading.

Timing helpers: `K.ramp(t, t0, t1)` (0 to 1, eased), `K.Track((t, v), ...)`, `K.mix(img_a, img_b, u)` cross-fades two finished frames.

## Moving the camera

A `Pose` is the app's orbit camera:

- `target`: the point looked at, in the scene's local metres (x east, y north, z up, origin at the middle of the scene's bounding box, on its lowest point).
- `az`: where the camera stands, degrees counter-clockwise from east. `-90` = camera south of the target looking north; `-62` is the figures' south-south-east.
- `el`: degrees above the horizon; `90` looks straight down with north up. The figures use 65 for "from above", 38 for oblique.
- `dist` metres, `fov` vertical degrees (30). `ortho=half height in metres` makes it orthographic.

Getting poses:

- A scan's sensor station is its OBJ origin: `item.M.sensor - scene.origin` in scene coordinates. `K.look(eye, target, fov)` puts a camera there. Mesh 3 of `study` is a telephoto scan from 177 m away.

- `scene.frame(az, el, items=None, margin=0.06, ortho=False)` fits the whole scene, some items, or `pts=` into the picture. Start every shot from this and print the pose.
- `pose.but(az=..., dist=...)` varies one; `K.look(eye, target)` builds one from a camera position.
- `scene.world(P)` / `scene.local(Pw)` convert to the coordinates the app's cursor readout shows.

A `Path` strings poses together: `K.Path(a).wait(1).to(b, 5).to(c, 4, hold=False).to(d, 3, turns=1)`.

- It is the app's camera-path curve (`CamPath.eval`): the camera eases out of and into every key; `hold=False` passes through a key without stopping; `turns=±1` adds a full orbit on the way.
- Azimuth takes the short way round. Distance interpolates in log space, so a long zoom feels even.
- Speeds that read well: a full orbit in 12 s or more, a push-in over 4 to 6 s, 1 to 2 s of rest at both ends.

## What a moving camera changes (and the stills get away with)

- **Light**: the figures fix the key light to the camera, so shading would swim during a move. `shotkit` fixes it in the world (`LIGHT`, from the north-west).
- **Texture contrast**: the figures normalise by per-image percentiles, which pumps. `shotkit` takes fixed levels from the atlas.
- **Contour lines**: `render.edge_lines` drops lines abruptly where they crowd. `Frame.levels` fades them, and `iso="auto"` is a spacing fixed per scene, not per view.
- **Outlines**: `style.silhouette` thresholds by camera distance. `Frame.silhouette` thresholds by metres on screen.
- **Calling a figure function per frame** works (`fig4.pair_view`, `overview.terrain_block`, `pinview.PinView` all take a view direction), but inherits all four problems and the figures' hairlines. Use it for a still inserted into a video, not for a move.
- The rasterizer has no near clipping: a triangle with a corner behind the camera is dropped. Keep the camera above the surface.

## Techniques in pr-figures worth knowing

`pr-figures/TECHNIQUES.md` is the full account. In short: a C z-buffer writes triangle id and barycentrics per pixel; all shading is numpy on those buffers; labels are matplotlib on top. Its figure-only constructions, usable for stills and inserts on the `study` set:

| construction | where | what it shows |
| --- | --- | --- |
| terrain block with draped footprints | `overview.terrain_block` | all scans as one smoothed block, each footprint outlined |
| solid overlap among ghosts, error map | `fig4.pair_view` | a pair's overlap in texture or as deviation |
| pin slabs | `pinview.PinView` | the disk a pin cuts from each mesh, with relief nets and crosshairs |
| closed scan gap | `fill.py` | mesh 1's hole patched; the deviation inside is invented |
| pair matrix, histogram | `ui.matrix`, `fig6.chart` | the app's widgets redrawn as vectors |
| rejected designs | `rejected.py` | list, node-link, transparency, depth complexity on a staged ensemble |

What still shows a reference highlight there, and must not be reused as is:

- `ui.matrix(root=0)`, the default, draws a gold box around mesh 1's heads. The final figures pass `root=None`; the earlier variants in `out/fig3`, `out/fig7`, `out/teaser`, `out/rejected` (not `final`) still have the box.
- Mesh 1 is gold in every `pr-figures` picture (`COL = [GOLD, …]`), including its footprint border and the gold rim of the pin slab in Figure 6.

## The app's own video tooling (second route)

Superprojekt can replay a keyframed camera path in the browser: see "Recording a video" in the top-level `README.md`. Use it when the footage must be the app itself.

- A path is keys of (orbit pose, hidden meshes, seconds, turns, hold, dissolve seconds); F9 plays, F8 hides the GUI, Space pauses while the GUI is hidden.
- It is a live player for a screen recorder: playback follows the wall clock and there is no frame export. Resolution is the browser window.
- Scripted control exists: the hidden `.cp-bridge` input takes `add`, `play`, `pause`, `gui`, `go|i`, `sec|i|v`, `fade|i|v`, `mesh|<name>`, and `.cp-remote[data-state]` reports the state. Headless Chrome on this machine's GPU ran it at 60 fps.
- `Path.app_keys()` writes a `shotkit` path in the app's checkpoint format (`"path"` in `localStorage["spCk:<name>"]`), so one path can drive both renderers. **Not tested yet**: loading such a checkpoint, and recording the playback to a file.
- For the rules above: capture in screenshot mode with "Origin" and "Bounding box" off, or with the GUI hidden. Outside screenshot mode the matrix frames the root mesh in gold, the tiles outline its footprint in gold, and the root mesh itself is drawn gold.
