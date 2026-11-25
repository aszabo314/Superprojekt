# ScanPin PR figures

Throwaway figure pipeline: a small software renderer plus per-figure scripts. Nothing here touches the app. How the figures are made is described in [TECHNIQUES.md](TECHNIQUES.md).

```
out/index.html        gallery of everything below (open in a browser)
out/final             the chosen variants after the latest adjustments (use these)
out/fig1 … fig6       all earlier variants, unchanged
out/teaser            the first teaser options, unchanged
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
- **Mesh 1's scan gap is closed** (`fill.py`). Mesh 1 has one large hole, the blind spot around and behind its own scanner: about 62 m², 50 m² of it under mesh 4, which splits the pair's overlap in two. In the final Figure 3, Figure 4 and the teasers the overlap is drawn as one piece: mesh 1's ghost continues across the hole on a patch taken from the other scans, and the deviation inside the hole is **fabricated** (a smooth continuation of the measured values plus grain with the measured field's own amplitude and streak direction). That is 50 m² of invented deviation next to 117 m² of measured deviation, so about 30 % of the coloured area in Figure 4. The mesh-4 photo texture there is real. Everything in `out/fig4` still shows the true gap.
- **Figure 5 is an illustration, not the data's true layout.** The two slabs are the true cut-outs of mesh 1 and mesh 4 under the pin, and each pick sits on the same rock in its own mesh. But mesh 4's slab is *displayed* 46 cm straight below mesh 1's and turned 190° about the pin's axis, so that the pin visibly runs through both and the dashed correspondence between the two picks runs off at an angle. In the data the two meshes lie about 10 cm apart as loaded, with no such rotation. `out/fig5` keeps the true-position views, and (as `fig5x_*`) the earlier illustrative versions in which the slab was also moved aside.
- **Figure 6 is staged for print** (constants at the top of the round-6 block in `fig6.py`):
  - the axis is cropped to −150…+135 mm (the "before" distribution really reaches −260 mm), so zero sits near the middle;
  - the colour scale keeps a neutral zone of ±10 mm and ramps linearly to ±60 mm; the app's ramp leaves white within a millimetre or two of zero;
  - the registered deviations are shown **1.8× larger** than measured (histogram, pin map and brushed samples alike), because under that calmer scale the true values, mostly within ±15 mm, would leave the pin nearly white;
  - the brush sits at +26…+56 mm of those amplified values, and the scale strip fades outside it; the app does not fade the scale.
- **Teasers**: the histogram and the false-colour band use the same staging as Figure 6 (cropped axis, print scale, 1.8× deviations), so the strip under the histogram is the band's legend. Figure 4 keeps the measured values on the app's ramp. The view is close and steep so that scanned ground runs off the top and bottom of the strip. At that zoom only one of the session's five pins is in view, so one more flag is set on the false-colour band by the same rule as the others (a rock both scans resolve); it does not exist in the other figures. The pin close-up is the stacked true-position view (`out/fig5/fig5e_pin_stacked_closeup`), not the far-apart illustration of Figure 5.

Colours follow the app: gold = mesh 1, Okabe-Ito identity hues on thin marks, the coolwarm ramp only for deviation, selection blue and brush cyan as in the UI. All label sizes go through `TEXT_SCALE` in `figkit.py`.

## Regenerating

```bash
cd pr-figures
python3 -m venv .venv && .venv/bin/pip install numpy scipy pillow matplotlib scikit-image shapely
./make_all.sh            # full resolution, ~15 min
./make_all.sh --quick    # 60 % size drafts into out/_draft
```

Each script takes variant letters, e.g. `.venv/bin/python src/fig5.py b --quick`. Views, pins and label positions are plain arguments at the bottom of each `figN.py`.

The letter `f` (teaser: `A`, `B`, `C`) renders the `out/final` variants only, e.g. `.venv/bin/python src/fig6.py f`.

| script | earlier variants | `out/final` |
| --- | --- | --- |
| `fig1.py` | 1a terrain block with the four footprints (two views), 1b exploded stack (textured / clay) | `fig1_mesh_ensemble`: shared top-down view, terrain filling the frame |
| `fig1c.py` | 1c Victoria Crater: orbiter → super-resolution → rover scan | |
| `fig3.py` | pair matrix + overview with pins (two views) | `fig3_registration_matrix`: renamed header, overlap highlighted, shared top-down view, pins without ground circles |
| `fig4.py` | 4a overlap solid / rest ghost (textured, clay, second view), 4b deviation map, 4c before/after | `fig4_deviation` (gap closed, shared top-down view, no mesh chips), `fig4_wide_texture_deviation` (two-part, full width) |
| `fig5.py` | pin in place: cutaway (textured, clay), plain stack, see-through, stacked close-up (`e`), earlier illustrative versions (`x`) | `fig5_pin`: vertical exploded view, the pin through both slabs, lower slab turned about the pin (illustration) |
| `fig6.py` | histogram with brush + brushed pin (negative / positive band) | `fig6_a_full_spectrum`, `fig6_b_brushed` (the two states), `fig6_stacked`, `fig6_side_by_side` (arrangements) |
| `teaser.py` | 1 sliced terrain, 2 matrix of real overlaps, 3 lens on the raw data, 4 rover's-eye panorama | option 1 made consistent: `teaser_A_straightened`, `teaser_B_slanted`, `teaser_C_tiles` |

Shared modules: `raster.c` + `render.py` (z-buffer to G-buffer, cameras), `style.py` (clay shading, isolines, ramp), `scene.py` (study set, ICP, DEMs), `overview.py` (terrain block), `pinview.py` (pin slabs, depth-composited), `fill.py` (the stand-in for mesh 1's gap), `views.py` (the shared viewing angle), `ui.py` (matrix), `glyphs.py` (flag, crosshair), `figkit.py` (canvas and the three-way export).
