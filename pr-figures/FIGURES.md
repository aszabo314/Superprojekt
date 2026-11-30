# The final figures

The figures in use, as of 2026-11-30. The images themselves are not in the repository (`out/` is ignored); this page says what each one shows, what in it is real, and how to make it again. [README.md](README.md) has the full account of what is staged and of the earlier variants, [TECHNIQUES.md](TECHNIQUES.md) how the pictures are made.

Every figure with lettering comes as `name.png`, `name_notext.png` and `name_textonly.png` / `.pdf`, which overlay exactly. Sizes are in pixels. Several main images carry a shorter name in `out/final`, given by hand; those names are listed next to the name the script writes. `make_all.sh` writes the script's names only.

All data is the `study` dataset: four rover scans, called mesh 1 to 4 (gold, green, vermilion, pink). The pair that every close-up uses is mesh 1 and mesh 4. "Registered" is a trimmed ICP onto mesh 1, standing in for the app's landmark solve. The error is the vertical distance of mesh 4 from mesh 1.

| figure | file in `out/final` | script's name | size | made by |
| --- | --- | --- | --- | --- |
| Teaser | `teaser_D_pin_first.png` | same | 3600 × 1060 | `teaser.py f` |
| Mesh ensemble | `mesh_ensemble.png` | `fig1_mesh_ensemble` | 2300 × 1600 | `fig1.py f` |
| Registration matrix | `registration_matrix.png` | `fig3_registration_matrix` | 2420 × 1350 | `fig3.py f` |
| Overlap, textured | `focus_textured.png` | same | 1720 × 1200 | `fig4.py p` |
| Overlap, error overlay | `focus_overlay.png`, `focus_overlay_no_pins.png` | same | 1870 × 1200 | `fig4.py p` |
| Pin, illustration | `pin.png` | `fig5_pin` | 2200 × 2320 | `fig5.py f` |
| Error histogram, full spectrum | `histogram_full_spectrum.png` | `fig6_a_full_spectrum` | 2650 × 1180 | `fig6.py f1` |
| Error histogram, brushed | `histogram_brushed.png` | `fig6_b_brushed` | 2650 × 1180 | `fig6.py f1` |
| Workflow | `workflow_overlap_stop.png` | `fig7_workflow_overlap_stop` | 3600 × 670 | `fig7.py f` |
| Pin on both meshes | `out/pin_figure/layout/pin_figure_vertical.png`, `…_no_mark.png` | same | 2400 × 2553 | `pinfig.py build vertical` |
| Rejected designs (five) | `rejected/*.png` | see below | 1800 × 1350 each | `rejected.py --final` |

## Teaser

One strip, read left to right, on the pair's overlap seen from above with both meshes as pale ghosts around it.

- **Registration matrix** in a floating card: four meshes, the cell of meshes 1 and 4 selected under the cursor, its row head and column head in the selection blue.
- **The pin** in a round window: the two meshes' slabs under one pin at their true positions, mesh 1 on top, with the crosshair of its picked point and the pin's flag.
- **The overlap**, cut in two by a white line: left half in mesh 4's photo texture, right half as the error map. Four of the pair's five pins stand on it as flags; the fifth is left out because a card or the pin's window would cover it.
- **Error histogram** in a second card: registered values as grey bars, the state before registration as a dashed outline, the colour scale as the strip under the axis.

Staged: mesh 1's scan gap is closed, so the overlap is one area, and the error inside the gap is invented. The error map and the histogram show the registered values 1.8 times larger than measured, on a scale that is neutral within ±10 mm and full at ±60 mm.

## Mesh ensemble

The four scans as coloured footprints draped on one terrain block, each with a name chip. The terrain is a smoothed blend of the registered scans, not any single scan. The view is the one that Registration matrix and the overlap figures share: from the south-south-east, 65° above the horizon.

## Registration matrix

The matrix panel, large, in front of the mesh overview. Two pairs are registered (1 and 2, 1 and 4; dark cells in one shade), two can be registered (white), two do not overlap (pale). The cell of meshes 1 and 4 is selected: blue frame, blue row and column heads, the cursor on it, and a blue line from it to that pair's overlap on the terrain, which is tinted blue with a blue outline.

- No pins are drawn, although two pairs are registered.
- Mesh 2 is brown here, in its swatch and its footprint, because its green ran beside the selection blue. It is green in every other figure.
- The panel covers the west end of the terrain: most of mesh 3 and the end of mesh 1.
- The overlap is drawn with mesh 1's gap closed.

## Overlap, textured and with the error overlay

The same view twice, cut from one two-part figure (`fig4_wide_texture_deviation`), so the two images register with each other.

- `focus_textured`: the overlap of meshes 1 and 4 solid, in mesh 4's photo texture; both meshes continue outside it as ghosts (tint, elevation lines, footprint border). No pins.
- `focus_overlay`: the same area carrying the error map, with a colour bar "error (mm)" from −60 to +60 and the pair's five pins as named flags (P1 to P5). `focus_overlay_no_pins` is the same without the flags.

The error values are as measured, on the app's own colour ramp. Mesh 1's gap is closed; about 30 % of the coloured area lies in that gap and is invented.

## Pin, illustration

One pin (P5) with the slab it cuts from each mesh: mesh 1's above, mesh 4's below, the pin's pole through both, a crosshair on each mesh's picked point and a dashed line between the two.

This is an illustration, not the data's layout: the lower slab is shown 46 cm below the upper one and turned 190° about the pin, so the two picks sit visibly apart. In the data the meshes lie about 10 cm apart as loaded, without that turn. Both slabs are the true cut-outs.

## Error histogram, two states

Each image is the histogram beside pin P5 in its registered position. Same view, same scale; only the brush differs.

- **Full spectrum**: the pin carries the whole error map, with blue, neutral and red areas.
- **Brushed**: a brush on the histogram selects +22 to +58 mm. The pin carries the same map only where its value lies in that range, each kept area with an outline; everywhere else it is white. An arrow leads from the brush to the nearest kept area, and the colour strip under the axis is faded outside the brush.

Staged, and to be said in the text if it matters:

- The app does not draw a brush this way. It whitens the mesh and shows the brushed samples as dots.
- Registered values are shown 1.8 times larger than measured, in the histogram and on the pin.
- The axis is cropped to −150…+135 mm; the state before registration really reaches −260 mm.
- The colour scale is neutral within ±5 mm and full at ±45 mm, tighter than in the teaser and in the overlap figure.

`fig6_stacked` and `fig6_side_by_side` in `out/final` arrange the two states in one image. They still show the earlier version, with dots and the ±60 mm scale.

## Workflow

A flowchart in pictograms: Mesh overview, Select mesh pair, View overlap, Place pin, Pick correspondence (one pick on each mesh), Inspect accuracy, the question "Satisfied?", and the result, Registration + accuracy. "No" leads back to the mesh overview, the pair selection, the pin or the correspondence.

Everything is drawn, not rendered, and sizes are symbolic. The outlines are the real footprints in the shared view. The matrix stop shows the session before anything is registered, with the cell of meshes 1 and 4 selected.

## Pin on both meshes

`out/pin_figure/layout/pin_figure_vertical.png`: one pin (P3), shown large on mesh 1 and on mesh 4 side by side, under a smaller overview of the overlap. Zoom lines lead from the pin's circle in the overview to both views. Each view carries a blue ring on that mesh's picked point: the same rock corner, found in both. `…_no_mark.png` is the same without the rings.

- Nothing is staged in the two views. The camera looks straight down, there is no height exaggeration, and mesh 4 is as loaded, so the rock lies about 5 cm off between the two views.
- Mesh 1 is sharp there and mesh 4 coarse: the difference in the two views is in the data.
- The overview shows three of the pair's five pins (P4, P1, P3), with mesh 1's gap closed, as heavy black rings.
- Scale bars: 2 m for the overview, 20 cm for the views.

The parts are in `out/pin_figure`: the two views as `pin_b_mesh1_circle.png` and `pin_b_mesh4_circle.png`, the overview as `pin_a_overview_zoom_base.png`, and `pin_meta.json` with every position and scale the layout uses.

## Rejected designs

Five images of one staged ensemble of six meshes, all with the overlap of meshes 2 and 4 shown as selected. They illustrate alternatives to the matrix; none of them is a screenshot of the app.

| file | shows |
| --- | --- |
| `rejected_a_pair_list` | every pair as a row with an overlap bar and a go-to button; pairs without overlap are pale |
| `rejected_b_node_link_circle` | the meshes as nodes on a circle, an edge per overlapping pair, its width the overlap area |
| `same_ensemble_matrix` (also `rejected_ensemble_matrix.png`) | the accepted matrix on the same six meshes, for comparison |
| `rejected_c_transparency` | all six scans half transparent in their own photo texture |
| `rejected_d_depth_complexity` | the front scan grey, every scan behind it adding its colour |

Meshes 1 to 4 are the study scans; meshes 5 and 6 are fabricated from the blended terrain so that enough pairs overlap. The blue mark on the two 3D views is drawn on afterwards; those designs have no selection of their own.

## Where the figures disagree with each other

| | where | elsewhere |
| --- | --- | --- |
| Registered error shown 1.8× larger | teaser, error histogram, the accuracy stop of the workflow | as measured in the overlap overlay |
| Colour scale | ±45 mm (neutral ±5) in the error histogram | ±60 mm in the teaser (neutral ±10) and the overlap overlay (app's ramp) |
| Colour of mesh 2 | brown in Registration matrix | green in every other figure |
| Shade of registered cells | one shade in Registration matrix | two shades in the teaser's matrix |
| Example pin | P3 in Pin on both meshes | P5 in the pin illustration and the error histogram |
| A brush | filters the map in the error histogram | the app, and `fig6_stacked` / `fig6_side_by_side`, show dots |
| Pins | none in Registration matrix | flags in the teaser and the overlap overlay |
