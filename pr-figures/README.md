# ScanPin PR figures

Throwaway figure pipeline: a small software renderer plus per-figure scripts. Nothing here touches the app. The figures in use are described one by one in [FIGURES.md](FIGURES.md); how they are made is described in [TECHNIQUES.md](TECHNIQUES.md).

```
out/index.html        gallery of everything below (open in a browser)
out/final             the chosen variants after the latest adjustments (use these)
out/final/rejected    the chosen rejected-design images, one overlap shown as selected
out/fig1 … fig6       all earlier variants, unchanged
out/fig7              the flowchart variants that were not chosen
out/rejected          symbolic screenshots of rejected designs for the ensemble overview (eight staged meshes;
                      six, five: graph, list and matrix only; four_real, four_staged: the same with four meshes;
                      round1: the first, smaller-lettered versions; lists_with_numbers: the lists before the go-to button)
out/teaser            the first teaser options, unchanged
out/teaser_round8     the teaser redone from option 1 (suggestions: where the pin's window goes; D was chosen)
out/pin_figure        the Pin figure: source images from straight above, pin_meta.json, previews/ of the candidate
                      pins, layout/ with the assembled figure
out/_replaced_…       copies of final files as they were before a requested change replaced them
src/                  the scripts that made them
cache/                parsed meshes, DEMs, registration, pins (safe to delete; rebuilt on demand)
```

Every figure comes as three files that overlay exactly:

| file | content |
| --- | --- |
| `name.png` | complete figure |
| `name_notext.png` | illustration only: no labels, leaders, chips, tick values or flag names |
| `name_textonly.png` / `.pdf` | the labels alone on a transparent background (PDF = vector text, Inter) |

`notext` + `textonly` stacked reproduce `name.png`, so labels can be re-set in a layout tool.

## What is real and what is staged

- **Meshes**: the four rover scans of the `study` dataset (and the three `VictoriaCrater` meshes in fig1c), unmodified.
- **Registration**: a trimmed point-to-plane ICP of each scan onto mesh 1 stands in for the app's landmark solve. As loaded, mesh 4 sits about 107 mm below mesh 1 with a lateral shift; registered, the median is about 0 with roughly 10 mm spread. Those are the before/after states in fig4c and fig6.
- **Pins**: placed automatically on rocks that both scans of a pair resolve; each correspondence point is the rock top found independently in each mesh, so they are "approximately correct picks".
- **Pin views in `out/fig5` and all of fig6 are not exploded**: both meshes sit at their true positions. `out/fig5` shows the as-loaded state, where mesh 4 lies about 10 cm below mesh 1, so the two slabs and the two picks separate naturally; fig6 shows the registered state, where they coincide within centimetres. The final Figure 5 is the exception (see below).
- **Simplified on purpose**: the overview terrain (fig1a/b base, fig3) is a smoothed union of the registered scans drawn as a block; the pin slabs are cut with a vertical cylinder rather than the app's sphere and given a 4 cm coloured edge so the two meshes can be told apart; deviations are vertical DEM differences rather than the app's M3C2-style measure; the two faint background pins in fig5 are placed for composition; the dot colour scale in fig6 clamps at ±60 mm; the orbiter mesh in fig1c is cropped to a square.
- **UI pieces** (pair matrix, histogram) are redrawn as vectors from `style.css` / `GuiRail.fs`, enlarged for print.

### Staged only in `out/final`

- **One viewing angle** (`views.py`) for Figures 1, 3 and 4: from the south-south-east, 65° above the horizon.
- **The matrix singles out no mesh** in the chosen teaser, Figure 3, Figure 7 and `out/final/rejected/same_ensemble_matrix`. The app draws a gold box around the heads of one mesh; the paper has no such concept, so the box is gone. Instead the row head and the column head of the selected cell carry the selection blue (pale fill, blue frame), which the app does not do. Mesh 1 keeps gold as its identity colour, like every other mesh keeps its own. Figure 3 has no cell legend. Everything outside `out/final` (and the superseded teasers A to C) still shows the gold box; the files this change replaced are in `out/_replaced_2026-11-27`.
- **Figure 3 shows mesh 2 in brown and no pins.** Mesh 2's identity green ran right beside the selection blue of the highlighted overlap; in this figure its swatch and its footprint are a brown (`#8f5f2a`) instead, so mesh 2 has another colour here than in Figure 1 and in the other matrices. The overview carries no pins although two pairs are registered, and the two registered cells share one shade (the app shades a cell by the quality of its registration). The matrix is the subject, so its panel is large and covers the west end of the terrain: most of mesh 3 and the end of mesh 1 lie behind it.
- **Mesh 1's scan gap is closed** (`fill.py`). Mesh 1 has one large hole, the blind spot around and behind its own scanner: about 62 m², 50 m² of it under mesh 4, which splits the pair's overlap in two. In the final Figure 3, Figure 4 and the teasers the overlap is drawn as one piece: mesh 1's ghost continues across the hole on a patch taken from the other scans, and the deviation inside the hole is **fabricated** (a smooth continuation of the measured values plus grain with the measured field's own amplitude and streak direction). That is 50 m² of invented deviation next to 117 m² of measured deviation, so about 30 % of the coloured area in Figure 4. The mesh-4 photo texture there is real. Everything in `out/fig4` still shows the true gap.
- **Figure 5 is an illustration, not the data's true layout.** The two slabs are the true cut-outs of mesh 1 and mesh 4 under the pin, and each pick sits on the same rock in its own mesh. But mesh 4's slab is *displayed* 46 cm straight below mesh 1's and turned 190° about the pin's axis, so that the pin visibly runs through both and the dashed correspondence between the two picks runs off at an angle. In the data the two meshes lie about 10 cm apart as loaded, with no such rotation. `out/fig5` keeps the true-position views, and (as `fig5x_*`) the earlier illustrative versions in which the slab was also moved aside.
- **Figure 6 is staged for print** (constants at the top of the round-6 block in `fig6.py`):
  - the axis is cropped to −150…+135 mm (the "before" distribution really reaches −260 mm), so zero sits near the middle;
  - the colour scale keeps a neutral zone of ±10 mm and ramps linearly to ±60 mm; the app's ramp leaves white within a millimetre or two of zero;
  - the registered deviations are shown **1.8× larger** than measured (histogram, pin map and brushed samples alike), because under that calmer scale the true values, mostly within ±15 mm, would leave the pin nearly white;
  - the brush sits at +26…+56 mm of those amplified values, and the scale strip fades outside it; the app does not fade the scale.
- **The two single states of Figure 6 show the brush as a filter of the map** (`fig6_a_full_spectrum`, `fig6_b_brushed`; `FILTERED`, `FILTER_BRUSH` in `fig6.py`). **The app does not draw this**: it whitens the mesh and shows the brushed samples as dots, which is what the earlier versions show (`out/fig6/fig6c_*_dots`, `fig6.py d`). In the brushed state the pin now carries the same map as in the unbrushed state, only where its value lies in the band, each kept area with an outline, on the whitened surface. Three things were changed so that the unfiltered map has blue, neutral and red to lose or keep:
  - the colour scale is tighter than in the rest of Figure 6 and in Figure 4: neutral within ±5 mm, full colour at ±45 mm (values still 1.8× larger than measured); the histogram itself is unchanged;
  - the pin is seen from the south-west instead of the south, which brings the blue area in front of the rock instead of behind it;
  - the brush is +22…+58 mm, which takes every strong red on this pin, so no kept area has a hole.

  `fig6_stacked` and `fig6_side_by_side` still show the dot version on the ±60 mm scale.
- **Teasers**: the histogram and the false-colour band use the same staging as Figure 6 (cropped axis, print scale, 1.8× deviations), so the strip under the histogram is the band's legend. Figure 4 keeps the measured values on the app's ramp. The view is close and steep so that scanned ground runs off the top and bottom of the strip. At that zoom only one of the session's five pins is in view, so one more flag is set on the false-colour band by the same rule as the others (a rock both scans resolve); it does not exist in the other figures. The pin close-up is the stacked true-position view (`out/fig5/fig5e_pin_stacked_closeup`), not the far-apart illustration of Figure 5.
- **Teaser round 8** (`out/teaser_round8`): the same staging of the histogram and the error map, mesh 1's gap closed, the same stacked pin view. The histogram has no brush. The view is wider than in A to C, so the overlap shows as a shape among its ghosts and the session's real pins are in view; no flag is added. A flag is left out where a card or the pin's window would cover part of it. The cut between the two halves is moved 79 px to the left in E so that no flag stands on it. D, D2 and E show nearly the whole overlap (about 88 px per metre); F is closer (160 px per metre), and there the overlap runs well off the top and bottom.

### Figure 7

A flowchart of the workflow, read left to right: mesh overview, mesh pair, overlap, pin, correspondence (a split box, one pick per mesh), accuracy, the decision, the result. The chosen version is `out/final/fig7_workflow_overlap_stop`: flat pictograms, the overlap as its own stop.

- **Drawn, not rendered.** The slabs are ellipses, the report is a drawn sheet, and all sizes are symbolic (crosshairs and flags several times larger relative to the pin than in Figures 5 and 6).
- **Real shapes underneath.** The outlines are the four footprints, smoothed, in the shared viewing angle. The overlap is the true overlap of meshes 1 and 4 with mesh 1's gap closed (as in Figure 3), its blue line drawn 45 cm inside the footprints so the colours stay apart. The combined shape in the result is the union of the four footprints.
- **The two picks sit at different places on their coins on purpose**, so they do not read as one point drawn twice. In the data both picks are on the same rock.
- **The matrix** shows the session before anything is registered; Figure 3 shows it with two pairs done.
- **"Inspect accuracy" stop**: the map on the coin is the real deviation around P5 and the histogram is Figure 6's, both with Figure 6's staging (cropped axis, print scale, deviations 1.8× larger).
- **The sheet in the result** stands for the accuracy statement. Its small histogram is the measured registered deviation at the pair's pins (not amplified), in 13 bins over ±60 mm; the lines of writing are placeholders.

`out/fig7` keeps the variants that were not chosen. `fig7_workflow_overlap_merged` is the same chart with the overlap inside the pair-selection box, linked to the clicked cell as in Figure 3. The first three are A with rendered thumbnails, B the first pictogram version, C an example run unrolled into two rows; they have no overlap stop, and their result picture marks every pin with a coloured disc or dot (measured deviation, 1.75 m discs around 0.6 m pins in A and C). C is a staged sequence, **not a recorded study session**: first round pin P5 with the pair's deviation as loaded, second round pin P3 with the registered deviation, and "one more pin" stands in for the three pins the app needs before it can solve.

### Rejected designs (`out/rejected`)

Four alternatives to the registration matrix and the ensemble overview, drawn so that their weakness shows: a list of pairs, a node-link diagram, transparent meshes, and a depth-complexity overlay. They are illustrations of ideas, **not screenshots of anything the app ever did**.

- **The ensemble is staged.** With the four study scans there are six pairs and at most three scans over any spot, which every one of these designs handles well. So four scans are fabricated (meshes 5 to 8): each is the blended terrain cut to a turned, moved copy of a real footprint, tilted by about 2 degrees, shifted by up to 12 cm and gently warped, as one more unregistered scan would lie. That gives 28 pairs, 20 of them overlapping, and places covered five times. Meshes 1 to 4 are the real scans as loaded; mesh 1's gap is closed as in Figure 4.
- **Overlap bars** in the list show the shared footprint areas of that staged ensemble, relative to the largest; a pair counts as overlapping above 3 m².
- **Every list row ends in a go-to button**: the app's blue open button (`.cw-goto`), drawn with an arrow, pale where the pair has no overlap. It stands for jumping to that pair. The lists first ended in the overlap area in m²; those versions are in `out/rejected/lists_with_numbers/<ensemble>` (`rejected.py --numbers [--set=…]`).
- **Transparency**: every scan is drawn half transparent in its identity colour, blended per pixel in depth order.
- **Depth complexity**: the front scan is grey; every scan hidden behind it lays its identity colour over it, and the colours multiply (`_mixed`: one averaged tint instead).
- `same_ensemble_matrix` is the accepted design on the same eight meshes, for comparison.
- **Sized for print.** The list and the tree show their first 11½ rows at about twice the first glyph size, the rest lies behind the scrollbar (28 rows in the list, 64 in the tree). The graph has larger nodes and heavier edges. The two 3D views are moved in 1.7× onto the place where most scans pile up and fill the same panel frame as the other images. `out/rejected/round1` keeps the first versions with everything in view (`rejected.py o`).

**The chosen set** (`out/final/rejected`, `rejected.py --final`) is five images under their usual names, all on the six-mesh ensemble and all with **one overlap shown as selected, the same in every image**: meshes 2 and 4, a pair that also overlaps in the study data. In the transparency view every scan is drawn in its own photo texture, half transparent, with no identity colour (`natural=True`); the two fabricated scans and mesh 1's closed gap show what the study scans photographed at that place, and the 11 m² of the gap that no scan photographed are a smooth grey continuation. The other ensembles' transparency views keep the identity colours.

- `rejected_a_pair_list`, `rejected_b_node_link_circle` and `same_ensemble_matrix`. The look is the app's selection blue: the matrix cell as in Figure 3 (`.pmx-sel`, ring plus glow), the list row on a pale blue ground with a blue outline (`.lm-row-sel`; its bar track and button turn white), the graph edge in blue with the same glow, drawn above the other edges with a white gap where it crosses them. Its width still stands for the overlap area.
- `rejected_c_transparency` and `rejected_d_depth_complexity`: the six scans, framed like the four-scan views (1.2×, wide enough for the whole selected overlap). The overlap carries a light blue tint and a white-backed blue line around it, as in Figure 3. **The mark is staged**: it is the footprint overlap of the two scans laid on mesh 2's sheet and drawn over the finished image, whatever lies above it there; these two designs have no selection of their own. The four-scan views this set first held are still `out/rejected/four_real`.

`--final --select=A-B` (mesh numbers) selects another pair and writes to `out/rejected/selected/A-B`, so the chosen set stays as it is. The images in `out/rejected` have no selection.

**With five and six meshes** (`rejected.py --set=five`, `--set=six`): the node-link diagram in both layouts, the list and the matrix, without 3D views. Meshes 1 to 4 are the study scans with their real overlaps; mesh 5 and mesh 6 are the first two fabricated scans of the eight-mesh ensemble, so each size is the next one with meshes removed. Five meshes give 10 pairs (7 overlapping), six give 15 (11 overlapping). Both lists show every row.

**With four meshes** (`rejected.py --set=four_real`, `--set=four_staged`), as in the real data. With so few items nothing is cut off and the lettering is larger still.

- `out/rejected/four_real`: the four study scans exactly as they are (as loaded, mesh 1's gap closed). Six pairs, two without overlap (2 and 3, 3 and 4); at most three scans over one spot, on about 46 m². Nothing is fabricated, and the 3D views are correspondingly mild.
- `out/rejected/four_staged`: four meshes in the real colours and names, but only mesh 1 is real. Meshes 2 to 4 are fabricated from the footprints of the real meshes 2 to 4, enlarged (mesh 2 by 1.7, mesh 4 by 1.15) and moved towards the middle, so that all four cover about 91 m² together. Every pair then overlaps, so the list and the graph have no muted entries, and the picture no longer matches Figures 1 and 3.

**Wording.** The app and this README say "deviation" for the signed difference between two registered meshes; the paper does not use that word. The lettering in `out/final` follows the paper: the histogram and the false-colour overlay are the "error histogram" and the "error overlay" ("Error histogram" in Figure 6, "error (mm)" on Figure 4's colour bar), and Figure 7 speaks of accuracy ("Inspect accuracy", "Registration + accuracy"). File names (`fig4_deviation`, …), the earlier variants and the code keep "deviation".

### Pin figure (`out/pin_figure`)

Source images for a figure that is assembled from parts: (a) the overlap of meshes 1 and 4 with the outline of every pin, (b) one pin on each of the two meshes, (c) the error inside that pin before and after registration. `pinfig.py preview build layout vertical` writes all of it; `--pin=P5` builds another pin, `--parts=` picks what is rendered (`a` overview, `z` closer overview, `bc` the pin's images, `r` only the pin outlines again on the saved overviews).

**The figure in use is `layout/pin_figure_vertical`** (`pinfig.py vertical`): the pin on mesh 1 and on mesh 4 side by side, large, under a smaller closer overview, with zoom lines from the pin's circle to both. The two views are the largest part of the picture (together about 1.7 times the overview, `wov`). It has no error images. Each view carries a plain ring on the pin's picked point of that mesh: the same rock corner, found in both meshes. The ring is the selection blue between white between ink, heavy enough to hold on sand and on bright rock, and the figure's only colour besides the mesh chips. `pin_figure_vertical_no_mark` is the same without the ring. `pin_figure_vertical_dot` and `pin_figure_vertical_blue_pins` are from the round before (overview at full width, thin ring; a dot instead; colours swapped) and are not rendered any more; `layout_vertical(mark="dot")` and `scheme="blue"` still make them. The first arrangements with the error images (`pinfig.py layout`: columns, strip, columns with surface lines) are still there.

- **Nothing is staged in the pin's images.** The camera is orthographic and looks straight down, with the shared view's heading up (28° west of north), so the overlap has the shape it has in Figures 1, 3 and 4. No height exaggeration, no displaced slab, and the error is shown as measured: **not** 1.8× larger as in Figure 6 and the teaser, on one fixed range of ±100 mm for both states (neutral within 10 mm, isolines every 20 mm). It is the same field as `fig4.diff_field`, evaluated at the image's resolution.
- **The closer overview** (`pin_a_overview_zoom_*`) is the same rendering framed on pins P4, P1 and P3 with 0.9 m around them (`ZOOM`), 4000 px wide, so a pin's circle is about a ninth of the width. Its ghosts run to the frame instead of fading. In both overviews the pin outlines are heavy ink rings with a white casing (`RING`).
- **The overview** follows Figure 4: mesh 4's surface is solid where mesh 1's footprint covers it, with mesh 1's gap closed (`fill.py`), so the overlap is one area as in the teaser. Holes under 0.1 m² are not outlined; where mesh 1 has one, mesh 4's surface is shown all the same. Both meshes are as loaded.
- **The pin is P3**, picked from P3, P5 and P1 (`previews/`): several separate stones that both scans resolve, sharp in mesh 1 (about 990 texels per metre) and coarse in mesh 4 (about 370), no hole, short smears only. P5, the pin of Figures 5 and 6, has the larger offset between its two picks but a long smear across both scans.
- **`_circle`** files are the same pixels with everything outside the pin circle transparent. **`_lines`** adds the pin's surface lines in Figure 5's line style: the pin sphere's cut with the mesh and the picked point's relief net. From straight above the net's two vertical cuts are straight lines.
- **`pin_meta.json`** holds what a layout needs: metres per pixel, every pin's pixel position and radius in the overview, the two picks' pixel positions in the crops, the colour range. `layout()` reads only the saved images and that file.
- Atlases are sampled at their own 16384 px here (8192 elsewhere); at 0.66 mm per pixel the crops are still finer than either texture (about 1.5× for mesh 1, 4× for mesh 4), so they look soft at full size.

Colours follow the app: gold = mesh 1, Okabe-Ito identity hues on thin marks, the coolwarm ramp only for deviation, selection blue and brush cyan as in the UI. All label sizes go through `TEXT_SCALE` in `figkit.py`.

## Regenerating

```bash
cd pr-figures
python3 -m venv .venv && .venv/bin/pip install -r requirements.txt
./make_all.sh            # full resolution, ~15 min
./make_all.sh --quick    # 60 % size drafts into out/_draft
```

`requirements.txt` pins the package versions the figures in use were rendered with (Python 3.14). The first run compiles `src/raster.c` with `cc` and fills `cache/` from the `study` dataset in `src/Superserver/data`.

Each script takes variant letters, e.g. `.venv/bin/python src/fig5.py b --quick`. Views, pins and label positions are plain arguments at the bottom of each `figN.py`.

The letter `f` renders the `out/final` variants only, e.g. `.venv/bin/python src/fig6.py f`. For the teaser, `f` is the chosen strip (`teaser_D_pin_first`), `A`, `B`, `C` are the superseded straightened variants (also in `out/final`), and `D`, `D2`, `E`, `F` render round 8 into `out/teaser_round8`.

| script | earlier variants | `out/final` |
| --- | --- | --- |
| `fig1.py` | 1a terrain block with the four footprints (two views), 1b exploded stack (textured / clay) | `fig1_mesh_ensemble`: shared top-down view, terrain filling the frame |
| `fig1c.py` | 1c Victoria Crater: orbiter → super-resolution → rover scan | |
| `fig3.py` | pair matrix + overview with pins (two views); `p`: the final as it was with pins, two cell shades and the green footprint (`fig3c_registration_matrix_with_pins`); `v`: two other answers to the green (`fig3d_mesh2_grey`, `fig3d_selected_pair_in_colour`) and two other sizes (`fig3e_small_matrix`, `fig3e_large_matrix_meshes_smaller`) | `fig3_registration_matrix`: renamed header, overlap highlighted, shared top-down view, no pins, no cell legend, no mesh singled out (the selected pair's heads are blue), registered cells in one shade, mesh 2 in brown, the matrix about 1.5× its first size and lying over the overview's left end |
| `fig4.py` | 4a overlap solid / rest ghost (textured, clay, second view), 4b deviation map, 4c before/after | `fig4_deviation` (gap closed, shared top-down view, no mesh chips), `fig4_wide_texture_deviation` (two-part, full width). Letter `p`: that figure's two parts on their own, cut at the same pixels as in the wide figure: `focus_textured` (left part, no pins), `focus_overlay` and `focus_overlay_no_pins` (right part with its scale, with and without pins) |
| `fig5.py` | pin in place: cutaway (textured, clay), plain stack, see-through, stacked close-up (`e`), earlier illustrative versions (`x`) | `fig5_pin`: vertical exploded view, the pin through both slabs, lower slab turned about the pin (illustration) |
| `fig6.py` | histogram with brush + brushed pin (negative / positive band); `d`: the two states with the brush as dots (`fig6c_full_spectrum_dots`, `fig6c_brushed_dots`) | `fig6_a_full_spectrum`, `fig6_b_brushed` (the two states, the brush as a filter of the map), `fig6_stacked`, `fig6_side_by_side` (arrangements, the brush as dots) |
| `fig7.py` | A flowchart with rendered thumbnails, B the same with flat pictograms, C one example run unrolled into two rows, D pictograms with the overlap merged into the pair box | `fig7_workflow_overlap_stop`: pictograms, the overlap as its own stop, result = one model + accuracy sheet |
| `rejected.py` | a pair list / tree, b node-link (circle, force-directed), c transparency, d depth complexity (two colour rules), m the matrix on the same staged ensemble; all in `out/rejected`, sized for print (`o`: the first, smaller-lettered versions in `out/rejected/round1`; `--set=six` / `--set=five`: graph, list and matrix for six and five meshes; `--set=four_real` / `--set=four_staged`: the four-mesh variants) | `--final`: list, circle graph, matrix and the two 3D views on six meshes with one overlap selected, in `out/final/rejected` |
| `pinfig.py` | `preview`: candidate sheets; `build`: the source images and `pin_meta.json`; `vertical`: the assembled figure in use (overview above the pin on each mesh; with and without the mark on the picked point); `layout`: the first arrangements with the error images (columns, strip, columns with surface lines), all in `out/pin_figure` | |
| `teaser.py` | 1 sliced terrain, 2 matrix of real overlaps, 3 lens on the raw data, 4 rover's-eye panorama | **`teaser_D_pin_first`** (chosen; letter `f`). Superseded: `teaser_A_straightened`, `teaser_B_slanted`, `teaser_C_tiles`. Round 8 suggestions in `out/teaser_round8`: `teaser_D_pin_first`, `teaser_D2_pin_first_slanted_cut`, `teaser_E_pin_last`, `teaser_F_pin_on_the_cut` |

Shared modules: `raster.c` + `render.py` (z-buffer to G-buffer, cameras), `style.py` (clay shading, isolines, ramp), `scene.py` (study set, ICP, DEMs), `overview.py` (terrain block), `pinview.py` (pin slabs, depth-composited), `fill.py` (the stand-in for mesh 1's gap), `views.py` (the shared viewing angle), `ui.py` (matrix), `glyphs.py` (flag, crosshair), `figkit.py` (canvas and the three-way export).

[scratch/](scratch/README.md) holds the one-off scripts written to compare candidates and to check outputs. No figure is made by them.
