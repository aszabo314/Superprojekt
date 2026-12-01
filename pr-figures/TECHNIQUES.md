# How the figures are made

A short tour of the code in `src/` (about 3 600 lines of Python plus 90 lines of C). `README.md` covers what is in `out/`, how to regenerate it, and which parts of each figure are staged; this file covers the techniques.

## The pipeline in one picture

```
OBJ meshes + atlases ──► meshio.py ──► scene.py ──────────► figN.py / teaser.py ──► figkit.py ──► PNG / PDF
  (Superserver/data)     parse, cache   registration,        one script per figure   canvas with    name.png
                                        DEMs, footprints      │                       two layers     name_notext.png
                                                              ▼                                      name_textonly.png/.pdf
                                        render.py + raster.c: mesh ─► G-buffer ─► shading in numpy
```

Everything is a still image built in two stages: a **raster stage** (meshes, shading, anything draped on terrain) that produces a numpy image, and a **vector stage** (labels, flags, crosshairs, UI widgets, leader lines) drawn on top with matplotlib. Nothing uses a GPU or the app's own renderer.

## Raster stage

### Deferred software renderer (`raster.c`, `render.py`)

- `raster.c` is a minimal z-buffer rasterizer. It does not shade; per pixel it stores the **triangle id, two barycentric weights and depth**. It is compiled on first use and called through `ctypes`.
- `render.rasterize(camera, V, F)` returns a `Layer`. `Layer.attr(per_vertex_array)` interpolates any per-vertex quantity to pixels (world position, normals, texture coordinates), so each look is ordinary numpy on full-frame arrays.
- Each mesh gets its **own layer**. Compositing several meshes is a per-pixel depth comparison between layers, which is what lets a mesh be solid in one region and a ghost in another.
- Everything is rendered at 2× resolution (`ss=2`) and box-filtered down at the end (`render.down`), so image-space line work comes out anti-aliased.
- `Camera` is a look-at camera, perspective or orthographic. `Camera.orbit` places it by azimuth / elevation; `Camera.fit` frames a point cloud. Overviews use perspective; pin close-ups use orthographic.

### Shading and line work (`style.py`, `render.py`)

| Look | How |
| --- | --- |
| Clay shading | A key light fixed relative to the camera plus a hemispheric fill, then ambient occlusion from a depth unsharp mask at two radii given in metres (`style.clay`). |
| Photo texture | The mesh atlas is sampled at interpolated UVs and normalised by percentiles to a print-friendly range (`meshio.texture`, `style.tex_norm`), then multiplied with the clay term. |
| Elevation isolines | Level sets of the per-pixel world Z, with width held constant on screen by dividing by the screen-space gradient (`render.edge_lines`). |
| Silhouettes | Second difference of depth (near zero on any smooth slope, large at a real break) plus the mesh boundary (`style.silhouette`). |
| Drop and contact shadows | A shifted, blurred copy of a mask multiplied into what lies beneath. |

### Scene data on a common grid (`prep.py`, `scene.py`)

- `prep.py` renders each scan top-down into a **2 cm elevation grid** (DEM) shared by all four scans. Most 2D reasoning happens on this grid.
- **Registration**: a trimmed point-to-plane ICP of each scan onto mesh 1 stands in for the app's landmark solve (`scene.icp`). Both states are kept: as loaded and registered.
- **Footprints** are signed distance fields (SDFs) of each scan's coverage on the grid (`Scene.sdf`). Overlaps, borders and "inside by at least x metres" tests are arithmetic on these fields.
- `Scene.sample(field, xy)` reads any grid field at arbitrary world positions.

### Draped marks

Outlines, overlap tints and identity glows are never drawn as 3D geometry. Each rendered pixel knows its world XY, so a grid field (usually an SDF) is sampled there and turned into colour. A line of constant screen width is `|sdf| / |∇sdf| < w/2`, with the gradient taken in screen space (`overview.aa_band`, `px_scale`). The marks follow the relief exactly and cost one array lookup.

### Recurring constructions

- **Terrain block** (`overview.py`): the four registered DEMs are blended by priority, hole-filled and smoothed into one surface, meshed as a grid and given side walls (`Scene.union`, `grid_mesh`, `skirt`). This avoids z-fighting between overlapping scans in overviews. Vertical exaggeration is 1.6.
- **Solid overlap among ghosts** (`fig4.pair_view`): the moving mesh is fully shaded where the other mesh's SDF is positive; everywhere else both meshes are ghosts (flat identity tint, isolines, silhouettes, footprint border) that never occlude.
- **Raw view** (`teaser.raw_view`): all four scans photo-textured, with one scan winning outright where several coincide.
- **Closing mesh 1's gap** (`fill.py`): a patch surface from the blended terrain carries the ghost across the hole, and the deviation inside it is synthesised from a smooth continuation of the measured values plus oriented grain matched to the measured field.

## Deviation and its colours

- The deviation is the vertical difference of the two DEMs, lightly smoothed (`fig4.diff_field`). The app uses an M3C2-style measure instead.
- `style.diff_color` reproduces the app's diverging ramp (Colorcet CET-D01, near-white at zero, each sign scaled by its own end, a `t^0.6` boost near zero).
- The **print variant** (`dead`, `gamma` arguments) keeps a neutral zone around zero and ramps linearly after it. Figure 6 and the teasers use it; Figure 4 uses the app's ramp.

## Pins

- **Placement** (`pins.py`): candidate rocks are local maxima of a high-passed DEM that both scans of a pair agree on, chosen greedily for strength and spread. Each correspondence point is the rock top found independently in each mesh.
- **Pin slabs** (`pinview.py`): a vertical cylinder cuts a disk out of each mesh.
  - Thickness is faked in image space: the disk mask is swept down the screen while carrying depth, and walls hang only from true cut edges.
  - The two slabs are then depth-composited per pixel, so they interpenetrate correctly even when centimetres apart.
  - Surface modes: shaded and textured (`full`), drained to white with a gold rim for the other mesh (`brushed`), or painted with the deviation (`map`).
- **Pin figures as 3D polylines**: cut lines and the relief net around a pick (three sphere rings and two vertical plane cuts) come from **marching triangles** on a per-vertex scalar (`level_segments`). `PinView.visible` projects the segments and keeps those passing a depth test against the composited z-buffer; long segments are cut up first so a partly hidden one is not decided by its midpoint.
- **Display transform** (`mov_X`): the moving mesh can be *shown* somewhere else (Figure 5) while everything is still cut and measured where it really lies.

## Vector stage

- `figkit.Fig` is a matplotlib canvas in pixel coordinates (y down, 100 dpi) with **two layers**. Every artist is registered as graphics or text, and `save()` toggles them to write the full figure, the no-text version and the text-only version (PNG and vector PDF).
- Glyphs (`glyphs.py`): the pin flag, the open-centre triplex crosshair (white rim, ink, identity colour) and the overview pin. `figkit.chip` and `Fig.label` place identity chips and labels with leader lines.
- UI pieces are **redrawn as vectors, not captured**: the registration matrix from `style.css` (`ui.py`) and the histogram from `GuiRail.chartJs` (`fig6.chart`: 48 bins, pin-stacked fill, dashed "before" outline, colour ramp as the axis, brush snapped to bins).
- Print sizing is global: `TEXT_SCALE` (all text) and `TIP_SCALE` (leader end dots) in `figkit.py`.

## Which script builds what

| Figure | Script | Main ingredients |
| --- | --- | --- |
| 1 Mesh ensemble | `fig1.py` | terrain block, draped footprints, chips |
| 3 Registration matrix | `fig3.py` | vector matrix, terrain block, draped overlap highlight (pins in the earlier variants) |
| 4 Deviation | `fig4.py` | `pair_view` (solid overlap among ghosts), gap fill, colour bar |
| 5 Pin | `fig5.py` | `PinView` with a display transform, nets, crosshairs, flag through both slabs |
| 6 Histogram | `fig6.py` | vector chart, `PinView` in `map` / `brushed` mode, sample dots |
| 7 Workflow | `fig7.py` | one function per stop that draws into a box (`stop_*` renders, `icon_*` pictograms), boxes / arrows / decision as plain vectors; `flow` (loop) and `example` (unrolled run) lay them out |
| Rejected designs | `rejected.py` | a staged eight-scan ensemble (`ensemble`); every scan rasterized as its own sheet and combined by a per-pixel depth sort (`stack`: alpha blending, or tints from the hidden sheets); list, tree and graph as plain vectors |
| Teaser | `teaser.py` | one camera in three states (raw, isolated, deviation) cut into bands by masks; pin window, matrix, histogram. Round 8 (`t8`): the pair view full-bleed in two states joined along one cut (`half_and_half`), the matrix and the histogram in the same card, the pin in a round window (`lens`) |

Figures 1, 3 and 4 share one viewing angle (`views.py`). Final variants are rendered with the letter `f` (teaser: `f` for the chosen strip, `A`, `B`, `C` for the superseded ones), for example `.venv/bin/python src/fig5.py f`.

## Where to change things

| To change | Look at |
| --- | --- |
| Shared top-down view | `views.py` |
| Figure 4's two parts as separate figures: where they are cut, pins on or off | `TEXTURED`, `OVERLAY` and the `p` calls at the bottom of `fig4.py` (`window`, `pins` of `fig4_wide`) |
| Matrix: which heads are marked | `root` (gold box around one mesh's heads; `None` in the finals) and `sel_heads` (blue heads for the selected cell) in `ui.matrix`, set in the `f` calls of `fig3.py` and `teaser.py`, `matrix_sel` in `fig7.py`, `final(...)` in `rejected.py` |
| Figure 3: pins, footprint and swatch colours, cell shades | `pins`, `colors`, `heads`, `qual` of `fig3()`; `PLAIN`, `BROWN`, `GREY` above the `f` call in `fig3.py` |
| Figure 3: size of the matrix against the meshes | `LARGE` in `fig3.py`: `mu` (matrix scale), `canvas` (fixed figure size), and `ov` (overview scale) of `fig3()` |
| Label and tip sizes everywhere | `TEXT_SCALE`, `TIP_SCALE` in `figkit.py` |
| Figure 5 gap and turn | `down`, `rot` in the `fig5x(...)` call at the bottom of `fig5.py` |
| Figure 6 axis crop, colour scale, amplification, brush | `XLIM`, `RNG`, `CK_MM`, `GAIN`, `BRUSH_MM` in `fig6.py` |
| Figure 6, the two single states: pin, view, colour scale, brush of the filtered map; the outline of the kept areas | `FILTERED`, `FILTER_BRUSH` in `fig6.py`; `band`, `band_edge` of `PinView.render` |
| Teaser framing and band positions | `terrain()` defaults and the `tA` / `tB` / `tC` functions in `teaser.py` |
| Teaser round 8: order of the elements, zoom, cut (slant, sideways shift), window size | the `t8(...)` calls at the bottom of `teaser.py` (`order`, `frame_m`, `lean`, `cut`, `D`) |
| Figure 7 stops, box widths, captions, return arrows | the `flow(...)` calls under `f` at the bottom of `fig7.py` (`order`, `ws`, `caps`, `back`) |
| Rejected designs: the fabricated scans, opacity, tint strength, rows in view, glyph size, zoom | `FAKE8` / `FAKE4` and `SETS`, the `stack(...)` arguments, and the `big(...)` calls, `MID` and `four(...)` at the bottom of `rejected.py`; the selected overlap of the chosen set: `PICK`, drawn by the `sel` arguments (`final(...)`; in the 3D views by `mark(...)`: tint, line and backing width); the transparency view in the scans' own photos instead of identity colours: `natural=True` in `final(...)` (`photos()` builds the maps) |
| Which pins exist | delete `cache/study_pins.json`; `pins.load` rebuilds it |

Caches in `cache/` (parsed meshes, DEMs, registration, pins, textures) are rebuilt on demand and safe to delete. Append `--quick` to any script for a reduced-size draft in `out/_draft`.
