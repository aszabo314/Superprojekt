# Demonstrator prototype: design spec

Version 2026-12-16.

This spec defines a throwaway demonstrator that tests shadow explanation (Q1), cost of upkeep (Q2), edit prediction and scenarios on a synthetic scene of axis-aligned boxes. All eight requested points are in scope, including one diffuse bounce and area lights. The spec is stack-neutral. Section 13 lists what must be bound to the technical scaffold.

## 1. Decisions

All eight requested points are feasible and kept. The enabling decision is that the whole scene consists of axis-aligned boxes and all light is stored per light on surface texels. This keeps every analysis a linear lookup.

| # | Point | Decision | Reason |
| --- | --- | --- | --- |
| 1 | One diffuse bounce | Keep. One bounce at patch level (1 m patches), bilinear upsampling to texels. | Direct light only leaves the ceiling black and all shadows hard black. One bounce fixes both. The bounce is linear per light, so the analysis stays real time (section 5.6). |
| 2 | Orbit camera, hidden backfaces | Keep. Orbit around a focus point or the selected object. Room faces are drawn single-sided from the inside. | Walls and ceiling between camera and interior disappear without extra logic. |
| 3 | Point light types | Keep. Five synthetic types with tabulated emission and tabulated power curves. | Tables mimic photometric data files and are trivial to interpolate. |
| 4 | Area light | Keep. An area light is a fixed set of point samples. A point light is the case of one sample. | No extra code path. Several samples per light also exercise the occluder attribution with partial blocking. |
| 5 | Material properties | Keep. One diffuse reflectance and one display color per object kind. Room reflectances 0.7 / 0.5 / 0.2 (ceiling, walls, floor), editable by three sliders. | Common default assumption in lighting calculations. |
| 6 | False color renderings | Keep. Eleven display modes (section 7.3). | Each analysis quantity needs a map. |
| 7 | Editing tools, painting, editable legends | Keep. Lights snap to ceiling mounting points. Furniture slides on the floor with a 0.25 m snap. Targets are painted per texel on room faces and assigned per face on furniture. Legends are editable per mode. | Per-face targets on furniture avoid remapping when furniture moves. |
| 8 | Q1, Q2, further ideas, save and load | Keep. Q1 explanation, Q2 cost maps, dimming optimizer, edit suggestions with prediction and preview, scenarios with JSON save and load. | See sections 9 and 10. |

Additions that were not requested:

| Addition | Purpose |
| --- | --- |
| Preset scenes with planted problems (section 11) | The expert session starts from known cases. The self-test asserts that the explanation finds each planted cause. |
| Self-test suite with numeric assertions (section 12) | Lets the coding agent finish without manual checking. |
| Undo and redo | Needed in any live session with experts. |
| Prediction versus simulation readout | Every predicted edit can be previewed by a full re-simulation. Shows the expert how far predictions can be trusted. |
| Lock flag per light | Restricts optimizer and suggestions. LightGuider participants asked for this kind of control. |
| Unit switch W, kWh per year, EUR per year | Tests which cost notion the experts use. |
| Session log | Records which tools the expert used. Evidence for a later paper. |
| Help overlay | Onboarding for mouse and keys. |

Deviations from the write-up:

- The marginal cost map (definition b, dual variables) is replaced by a binding map after optimization. A dual-capable LP solver is not assumed.
- The indirect light is attributed per light but not per occluder. Occluder attribution covers direct light only. The preview by re-simulation gives the exact effect including the bounce.

Omitted on purpose: daylight, glare (UGR), maintenance factor, color temperature and spectrum, luminaire tilt, virtual work planes above the floor, specular materials, more than one room, collision physics, multi-user use.

## 2. Scope, rules, conventions

The demonstrator is a single-user desktop application with one 3D viewport and side panels. It exists to be shown to lighting designers in one or two sessions and is discarded afterwards.

### 2.1 Rules for throwaway code

- No abstraction layers, plugin systems, configuration systems or generic frameworks. Plain data and plain functions.
- No tests other than the self-test suite of section 12.
- No internationalization. All text is English.
- No accessibility work, no mobile layout, no touch input. Mouse with three buttons and keyboard. Window at least 1600 × 900 px.
- No persistence other than JSON files (section 10).
- No randomness. The same state always produces the same numbers.
- Errors in user input are prevented by the tools (snap, clamp, reject). No error dialogs.
- All tunable numbers live in one constants block (section 2.3).
- Derived data is never saved. It is recomputed from the state.

### 2.2 Conventions

- Units: meter, lux (lx), lumen (lm), candela (cd), watt (W). Angles in degrees in data, radians in code.
- Coordinates: right-handed, Z up. The room occupies \[0, sx\] × \[0, sy\] × \[0, sz\]. Convert to the convention of the scaffold only at the render boundary.
- Indices: i = texel, j = light, s = sample of a light, k = occluder, p and q = patches, z = zone.
- All sums over texels use valid texels only (section 3.4).
- Area-weighted mean of a quantity X over a texel set R: sum of a\_i · X\_i divided by sum of a\_i.

### 2.3 Constants

| Name | Value | Meaning |
| --- | --- | --- |
| TEXEL\_ROOM | 0.25 m | Texel edge on room faces. Preset may override. |
| TEXEL\_FURN | 0.125 m | Texel edge on box faces. Preset may override. |
| PATCH | 1.0 m | Maximum patch edge for the bounce. |
| EPS | 0.0001 m | Offset of sample positions along the face normal. |
| R2\_MIN | 0.01 m² | Lower clamp of squared distance in the direct light formula. |
| BOUNCES | 1 | Number of diffuse bounces. Allowed 0 to 3. |
| MAX\_OCCLUDERS | 64 | Maximum number of boxes. Occluder sets are 64-bit sets. |
| SNAP\_FURN | 0.25 m | Snap grid for furniture positions. |
| LIGHT\_SNAP\_RADIUS | 1.0 m | Maximum distance between pointer hit on the ceiling plane and a mounting point. |
| HOURS\_PER\_YEAR | 2750 h | For the unit switch. Synthetic. |
| PRICE\_PER\_KWH | 0.25 EUR | For the unit switch. Synthetic. |
| BINDING\_TOL | 0.02 | Relative slack below which a target counts as binding. |
| TOP\_N | 8 | Rows shown in ranked lists before the remainder row. |
| UNDO\_DEPTH | 50 | Number of undo steps. |
| FOV | 45° | Vertical field of view of the camera. |

### 2.4 Terms

| Term | Definition |
| --- | --- |
| Room | The enclosing box. Its six faces are seen from inside. Fixed. |
| Box | An axis-aligned cuboid standing on the floor: furniture or column. Every box is an occluder. |
| Face | A rectangle of the room (6) or of a box (5, no bottom). |
| Texel | A cell of the regular grid on a face. Carries all per-surface quantities. |
| Patch | A coarse cell of a face, used only for the bounce. |
| Mounting point | A fixed position on the ceiling where one light can be installed. |
| Light | An installed luminaire: type, mounting point, yaw, dimming level d, lock flag. |
| Sample | One emitting point of a light. Point lights have one, area lights several. |
| Dimming level d | Relative luminous flux of a light, 0 to 1. |
| Zone | A named target: illuminance in lx plus a color. Texels and box faces are assigned to zones. |
| Region | The current texel selection of the probe tool. Input of the Q1 and Q2 panels. |
| State | Everything that is saved: room, boxes, lights, zones, zone assignment, view settings. |
| Scenario | A named snapshot of a state. |
| Derived data | Everything computed from the state: texels, light matrices, maps, statistics. |

## 3. Scene model

The scene is one room box plus up to 64 axis-aligned boxes on the floor. Nothing else has geometry. Lights and mounting points are markers without geometry in the simulation.

### 3.1 Room faces

Room size (sx, sy, sz). Object id `room`. Six faces, each defined by origin o, in-plane unit axes u and v, extents (wu, wv) and normal n pointing into the room.

| Face name | o | u | v | wu, wv | n |
| --- | --- | --- | --- | --- | --- |
| floor | (0, 0, 0) | +x | +y | sx, sy | +z |
| ceiling | (0, 0, sz) | +x | +y | sx, sy | −z |
| wall\_x0 | (0, 0, 0) | +y | +z | sy, sz | +x |
| wall\_x1 | (sx, 0, 0) | +y | +z | sy, sz | −x |
| wall\_y0 | (0, 0, 0) | +x | +z | sx, sz | +y |
| wall\_y1 | (0, sy, 0) | +x | +z | sx, sz | −y |

### 3.2 Boxes

A box has: `id` (string), `kind` (catalog key), `pos` = (x0, y0) of the minimum corner, `size` = (bx, by, bz), `movable` (bool). It occupies \[x0, x0+bx\] × \[y0, y0+by\] × \[0, bz\]. With x1 = x0+bx and y1 = y0+by, its five faces are:

| Face name | o | u | v | wu, wv | n |
| --- | --- | --- | --- | --- | --- |
| top | (x0, y0, bz) | +x | +y | bx, by | +z |
| side\_x0 | (x0, y0, 0) | +y | +z | by, bz | −x |
| side\_x1 | (x1, y0, 0) | +y | +z | by, bz | +x |
| side\_y0 | (x0, y0, 0) | +x | +z | bx, bz | −y |
| side\_y1 | (x0, y1, 0) | +x | +z | bx, bz | +y |

- Face key = object id + `:` + face name, for example `room:floor` or `D-K1-00:top`.
- Constraints, enforced by the tools: box inside the room, no overlap with another box (touching is allowed), at most MAX\_OCCLUDERS boxes, no stacking.
- Rotation by 90° swaps bx and by around the box center, then snaps the minimum corner to SNAP\_FURN.
- The occluder index k of a box is its position in the box array. Any change of the box array rebuilds all derived data.

Box catalog (size in m, reflectance, display color):

| Kind | Size bx × by × bz | Reflectance | Color | Movable |
| --- | --- | --- | --- | --- |
| desk | 1.6 × 0.8 × 0.75 | 0.50 | #c8ad7f | yes |
| table | 2.4 × 1.2 × 0.75 | 0.50 | #b99a6b | yes |
| cabinet | 0.8 × 0.45 × 1.2 | 0.40 | #9aa0a6 | yes |
| shelf | 1.2 × 0.4 × 2.2 | 0.40 | #8a8f98 | yes |
| partition | 1.6 × 0.1 × 1.6 | 0.50 | #9fb3c8 | yes |
| workbench | 3.0 × 1.0 × 0.9 | 0.40 | #7d8a70 | yes |
| machine | 2.0 × 2.0 × 3.0 | 0.30 | #5f6b73 | yes |
| rack | 1.2 × 10.0 × 4.5 | 0.30 | #4f6d8a | yes |
| column | 0.5 × 0.5 × sz | 0.50 | #d9d5cc | no |

### 3.3 Room materials

| Surface | Reflectance (default) | Color |
| --- | --- | --- |
| ceiling | 0.70 | #f2f2f2 |
| walls | 0.50 | #e6e2d8 |
| floor | 0.20 | #8c8c86 |

The three room reflectances are part of the state and editable by sliders (0.05 to 0.90). Box reflectances are fixed by kind. Reflectance is used only by the bounce. Color is used only by the shaded display mode.

### 3.4 Texels

Each face gets a regular grid. Edge length s = TEXEL\_ROOM for room faces and TEXEL\_FURN for box faces.

```latex
n_u = \max(1, \mathrm{round}(w_u / s)), \quad n_v = \max(1, \mathrm{round}(w_v / s)), \quad
\Delta_u = w_u / n_u, \quad \Delta_v = w_v / n_v
```

```latex
c_{i} = o + (i_u + 0.5)\,\Delta_u\, u + (i_v + 0.5)\,\Delta_v\, v, \qquad
p_i = c_i + \mathrm{EPS}\cdot n, \qquad a_i = \Delta_u \Delta_v
```

- p\_i is the sample position of texel i. a\_i is its area.
- A texel is **valid** if p\_i lies inside the room and not inside any box. Inside means strictly inside in all three coordinates.
- This one rule removes floor texels under boxes, wall texels behind boxes that touch a wall, faces between touching boxes and the top faces of columns.
- Invalid texels are excluded from every sum, statistic, zone and selection. They are drawn dark grey (#303030).
- All texels of all faces are concatenated into one global index range. Each face stores its offset, n\_u and n\_v.

### 3.5 Patches

Each face is also divided into patches for the bounce.

```latex
P_u = \max(1, \lceil w_u / \mathrm{PATCH} \rceil), \qquad P_v = \max(1, \lceil w_v / \mathrm{PATCH} \rceil)
```

- Texel (i\_u, i\_v) belongs to patch (floor(i\_u · P\_u / n\_u), floor(i\_v · P\_v / n\_v)).
- Patch area A\_p = sum of a\_i over its valid texels. Patch position x\_p = area-weighted mean of p\_i over its valid texels. Patch normal = face normal. Patch reflectance = reflectance of the face.
- A patch with A\_p = 0 is inactive. It neither sends nor receives.

### 3.6 Mounting points

- The state holds a grid: (mx0, my0, mdx, mdy, mnx, mny). Point (ix, iy) is at x = mx0 + ix · mdx, y = my0 + iy · mdy. Index m = iy · mnx + ix.
- At most one light per mounting point.
- Mounting points are fixed per preset. There is no tool to edit them.

## 4. Light types

A light type is a fixed record: rated flux, a rotationally symmetric emission table, a list of sample offsets and a power table. Five types exist. All values are synthetic.

### 4.1 Catalog

| Key | Display name | Class | Flux (lm) | Drop (m) | Samples: local offsets (x, y) in m | Emission table | Price (EUR) | Marker color |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| PANEL | Panel 60×60 | area | 6500 | 0.05 | 4: (−0.15, −0.15), (0.15, −0.15), (−0.15, 0.15), (0.15, 0.15) | LAMBERT | 120 | #ffd24a |
| LINEAR | Linear batwing 1.5 m | area | 6000 | 0.05 | 5: (−0.6, 0), (−0.3, 0), (0, 0), (0.3, 0), (0.6, 0) | BATWING | 150 | #ff9f43 |
| SPOT | Downlight narrow | point | 2000 | 0.05 | 1: (0, 0) | NARROW | 60 | #ff6b6b |
| PENDANT | Pendant direct/indirect | point | 9000 | 0.60 | 1: (0, 0) | UPDOWN | 220 | #54a0ff |
| HIGHBAY | High-bay | point | 14000 | 0.30 | 1: (0, 0) | MEDIUM | 260 | #1dd1a1 |

- A light instance has: `id`, `type`, `mount` (mounting point index), `yaw` (0 or 90), `d` (0 to 1), `locked` (bool).
- Sample position: q = (mx + ox’, my + oy’, sz − drop). For yaw 0: (ox’, oy’) = (ox, oy). For yaw 90: (ox’, oy’) = (−oy, ox).
- Every light points straight down. There is no tilt.
- A mounting point is blocked if it lies inside the footprint of a box with movable = false. Blocked mounting points accept no light.
- If a sample position lies inside a box, its rays are blocked by that box like any other ray. No special case.

### 4.2 Emission tables

Relative intensity f at polar angle gamma = 0°, 10°, …, 180° (19 values). gamma = 0° is straight down, 180° is straight up. Values between entries are linearly interpolated.

| Table | f at 0° to 90° | f at 100° to 180° |
| --- | --- | --- |
| LAMBERT | 1.000, 0.985, 0.940, 0.866, 0.766, 0.643, 0.500, 0.342, 0.174, 0 | all 0 |
| NARROW | 1.000, 0.885, 0.608, 0.316, 0.119, 0.029, 0.004, 0, 0, 0 | all 0 |
| BATWING | 0.55, 0.62, 0.78, 0.95, 1.00, 0.85, 0.50, 0.18, 0.04, 0 | all 0 |
| MEDIUM | 1.000, 0.955, 0.830, 0.650, 0.450, 0.266, 0.125, 0.040, 0.005, 0 | all 0 |
| UPDOWN | 0.600, 0.591, 0.564, 0.520, 0.460, 0.386, 0.300, 0.205, 0.104, 0 | 0.069, 0.137, 0.200, 0.257, 0.306, 0.346, 0.376, 0.394, 0.400 |

Intensity in candela of a type t with n\_s samples, per sample:

```latex
N_t = 2\pi \int_0^{\pi} f_t(\gamma)\,\sin\gamma\; d\gamma, \qquad
I_t(\gamma) = \frac{\Phi_t\, f_t(\gamma)}{N_t\, n_s}
```

N\_t is computed once per type by the midpoint rule with 1800 steps.

### 4.3 Power tables

Electrical power in W as a function of the dimming level d. Linear interpolation between entries.

| Type | (d, W) entries |
| --- | --- |
| PANEL | (0, 0.5), (0.1, 7.5), (0.25, 15.5), (0.5, 28), (0.75, 40), (1, 52) |
| LINEAR | (0, 0.5), (0.1, 7), (0.5, 24.5), (1, 45) |
| SPOT | (0, 0.3), (0.1, 3.2), (0.5, 9.8), (1, 18) |
| PENDANT | (0, 0.5), (0.2, 18), (0.5, 39), (1, 72) |
| HIGHBAY | (0, 1), (0.1, 14), (0.5, 53), (1, 100) |

- P\_j = power table of the type evaluated at d\_j. An installed light with d = 0 draws the standby value at d = 0. A removed light draws nothing.
- Total power P = sum of P\_j.
- Unit switch (global, affects all displayed power values): W as is. kWh per year = W · HOURS\_PER\_YEAR / 1000. EUR per year = kWh per year · PRICE\_PER\_KWH.
- Investment of a state = sum of the type prices of its lights.

## 5. Simulation

The simulation stores, for every texel and every light at full output, the direct illuminance, the blocked direct illuminance with its occluder sets, and the one-bounce indirect illuminance. Every displayed quantity is a linear combination of these arrays with the dimming levels.

### 5.1 Ray records

One ray record exists per valid texel i, light j and sample s. q is the sample position, p\_i and n\_i the texel sample position and normal.

```latex
v = q - p_i, \quad r = \lVert v \rVert, \quad
\cos\theta = \max\!\left(0, \tfrac{n_i \cdot v}{r}\right), \quad
\gamma = \arccos\!\left(\tfrac{v_z}{r}\right), \quad
w = \frac{I_t(\gamma)\,\cos\theta}{\max(r^2,\ \mathrm{R2\_MIN})}
```

- w is the unoccluded direct illuminance in lx that this sample delivers to the texel at d = 1.
- If w = 0, the record is (w = 0, O = empty) and no intersection test runs.
- Otherwise O = the set of all occluder indices k whose box intersects the segment from p\_i to q. Use the slab test on the segment parameter t in \[0, 1\]. A box counts if the overlap interval is longer than 1e−9. All boxes are tested. There is no early exit at the first hit.
- Store w as a 32-bit float and O as a 64-bit set, in dense arrays per light of length (number of texels × number of samples).
- The room faces never occlude.

### 5.2 Direct light per texel and light

```latex
A^{dir}_{ij} = \sum_s w_{ijs}\,[O_{ijs} = \emptyset], \qquad
Blk_{ij} = \sum_s w_{ijs}\,[O_{ijs} \neq \emptyset]
```

Adir is the received direct illuminance at d = 1. Blk is the blocked direct illuminance at d = 1.

### 5.3 One diffuse bounce

Patch direct illuminance per light:

```latex
D_{pj} = \frac{1}{A_p} \sum_{i \in p} a_i\, A^{dir}_{ij}
```

Transfer from sending patch p to receiving patch q, for active patches with q ≠ p:

```latex
v = x_p - x_q, \quad r = \lVert v \rVert, \quad
F_{qp} = \frac{\max(0,\ n_q \cdot v / r)\;\max(0,\ -n_p \cdot v / r)\; A_p}{\pi r^2 + A_p}\; V_{qp}
```

- V = 1 if no box intersects the segment from x\_q to x\_p (same slab test), else 0. F\_pp = 0.
- Normalize every column p so that the bounce conserves flux. With S\_p = sum over q of F\_qp · A\_q: if S\_p > 0, multiply the column by A\_p / S\_p.
- Patch indirect illuminance per light, with rho the patch reflectance:

```latex
G^{(1)}_{qj} = \sum_p F_{qp}\,\rho_p\, D_{pj}, \qquad
G^{(b)}_{qj} = \sum_p F_{qp}\,\rho_p\, G^{(b-1)}_{pj}, \qquad
G_{qj} = \sum_{b=1}^{\mathrm{BOUNCES}} G^{(b)}_{qj}
```

- Upsampling to texels: Aind\_ij = bilinear interpolation of G over the patch grid of the texel’s face. Patch-grid coordinates of texel (i\_u, i\_v): g\_u = (i\_u + 0.5) · P\_u / n\_u − 0.5, same for v, clamped to \[0, P\_u − 1\] and \[0, P\_v − 1\]. Inactive patches get weight 0 and the remaining weights are renormalized. If all four are inactive the result is 0.
- Total contribution matrix: A\_ij = Adir\_ij + Aind\_ij.

### 5.4 Quantities at the current dimming levels

```latex
E^{dir}_i = \sum_j d_j A^{dir}_{ij}, \quad
E^{ind}_i = \sum_j d_j A^{ind}_{ij}, \quad
E_i = E^{dir}_i + E^{ind}_i, \quad
P = \sum_j P_j(d_j)
```

### 5.5 What to recompute after a change

| Change | Recompute |
| --- | --- |
| Dimming level of one or more lights | Section 5.4, then all maps and statistics. |
| Light added, moved, type or yaw changed | Ray records, Adir, Blk, D, G and Aind for this light only. Then as above. |
| Light removed | Drop its arrays. Then as above. |
| Room reflectance changed | G and Aind for all lights. F is unchanged. Then as above. |
| Box added, moved, rotated or removed | Faces, texels, validity, patches, zone assignment (section 6.1), all ray records, F, everything else. |
| Zone assignment or zone target changed | Zone-dependent maps and statistics only. |
| Region changed | Panel contents only. |

### 5.6 Time budgets

Reference: office preset (section 11.1) on a current laptop, single thread.

| Operation | Budget |
| --- | --- |
| Dimming change until maps are updated | 50 ms |
| One light changed | 150 ms |
| Box changed (full recompute) | 3 s |
| Region changed until panels are updated | 50 ms |
| Dimming optimizer | 2 s |

- Dimming changes and light moves update live while the pointer is down.
- Box changes recompute on commit (pointer release). The viewport keeps the previous result and shows a busy indicator until the new result is ready.
- If the full recompute exceeds 6 s on the office preset, set TEXEL\_FURN to 0.25 m and record this in the notes file (section 12.4).

### 5.7 Implementation notes

- Use flat numeric arrays. Loop over all boxes for every segment. No acceleration structure.
- Expected size of the office preset: about 22,000 texels, 25 lights, 88 samples in total, 33 boxes, 1,000 patches. This gives about 6 × 10⁷ slab tests for the ray records and about 3.5 × 10⁷ for F.
- Memory per ray record is 12 bytes. The office preset needs about 23 MB for ray records.

## 6. Targets and derived quantities

Targets are zones assigned to texels. All analysis quantities of Q1 and Q2 are defined here as formulas on the arrays of section 5.

### 6.1 Zones and assignment

- A zone has: `id`, `name`, `target` (lx, greater than 0), `color`.
- Room faces: one zone index per texel, −1 for none. The array covers all texels of the face, valid or not.
- Box faces: one zone index per face, −1 for none. All valid texels of the face inherit it.
- Tgt\_i = target of the zone of texel i. The **target texels** are the valid texels that have a zone.
- After a box change, room-face arrays keep their values. Box-face assignments move with the box.
- Deleting a zone clears its assignments.

### 6.2 Fulfilment, deficit, cause

For every target texel:

```latex
\varphi_i = E_i / Tgt_i, \qquad \Delta_i = \max(0,\ Tgt_i - E_i)
```

```latex
g^{dim}_i = \sum_j (1 - d_j)\,A_{ij}, \qquad
g^{occ}_i = \sum_j d_j\, Blk_{ij}, \qquad
g^{both}_i = \sum_j (A_{ij} + Blk_{ij}) - E_i
```

- g\_dim: gain if all installed lights run at d = 1.
- g\_occ: gain in direct light if all occluders are removed at the current dimming levels.
- g\_both: gain if both happen.

Cause class of a texel with deficit greater than 0, first match wins:

| Class | Condition | Meaning | Color |
| --- | --- | --- | --- |
| DIM | g\_dim ≥ deficit | Raising installed lights is sufficient. | #f1c40f |
| OCC | g\_occ ≥ deficit | Removing occluders is sufficient. | #e74c3c |
| DIM\_OCC | g\_both ≥ deficit | Both together are sufficient. | #e67e22 |
| COVERAGE | otherwise | No installed light can deliver the target. A light is missing or misplaced. | #8e44ad |

The same rule applies to a region, using area-weighted means of E, Tgt and the three gains. Lock flags do not affect cause classes.

### 6.3 Occluder attribution

Computed on demand from the ray records for a texel set R. a\_R = sum of a\_i over R.

```latex
shap_k = \frac{1}{a_R}\sum_{i \in R} a_i \sum_j d_j \sum_s \frac{w_{ijs}\,[k \in O_{ijs}]}{|O_{ijs}|}
```

```latex
sole_k = \frac{1}{a_R}\sum_{i \in R} a_i \sum_j d_j \sum_s w_{ijs}\,[O_{ijs} = \{k\}], \qquad
joint_k = \frac{1}{a_R}\sum_{i \in R} a_i \sum_j d_j \sum_s w_{ijs}\,[k \in O_{ijs}]
```

- shap\_k: share of the blocked direct light assigned to occluder k. Each blocked ray is split equally among its occluders.
- sole\_k: gain in direct light if only occluder k is removed.
- joint\_k: gain if k and all its co-occluders are removed.
- Invariants: sole\_k ≤ shap\_k ≤ joint\_k. The sum of shap\_k over k equals the area-weighted mean of g\_occ over R.
- The same three values per light j are obtained by omitting the sum over j.

### 6.4 Cost allocation

The power of each light is distributed over all valid texels in proportion to its unblocked direct flux.

```latex
S_j = \sum_i a_i A^{dir}_{ij}, \qquad
share_{ij} = \frac{a_i A^{dir}_{ij}}{S_j}, \qquad
c_i = \frac{1}{a_i} \sum_j P_j\, share_{ij}
```

- c\_i is the cost density in W/m². Invariant: the sum of a\_i · c\_i over all valid texels equals P.
- Split per texel. Target texel: need\_i = c\_i · min(1, Tgt\_i / E\_i), over\_i = c\_i − need\_i. Other texel: off\_i = c\_i. If E\_i = 0 then need\_i = 0.
- Global split: P\_need, P\_over, P\_off = sums of a\_i times the respective density. They add up to P.
- Split by receiving surface: floor, walls, ceiling, box tops, box sides.
- Per light: need\_j = P\_j · sum over target texels of share\_ij · min(1, Tgt\_i / E\_i). Utilisation u\_j = need\_j / P\_j.
- Removal check per light: n\_j = number of target texels with E\_i ≥ Tgt\_i and E\_i − d\_j · A\_ij < Tgt\_i. Removal is “safe” if n\_j = 0.
- Region cost: C\_R = sum over R of a\_i · c\_i. Per light: P\_j · sum over R of share\_ij.

### 6.5 Zone statistics

Per zone: valid area, target, area-weighted mean of E, minimum of E, uniformity = minimum / mean, fulfilled share = area with E ≥ Tgt divided by area, allocated power = sum of a\_i · c\_i, overshoot power = sum of a\_i · over\_i, counterfactual cost (section 6.6).

Global: **fulfilment** = fulfilled share over all target texels. Worst zone = zone with the lowest fulfilled share.

### 6.6 Dimming optimizer

Purpose: find dimming levels with low power that satisfy all reachable targets. The result is approximate. Variables are the d\_j of unlocked lights. Locked lights keep their d.

1. **Reachability.** Emax\_i = E\_i with all unlocked lights at d = 1. If Emax\_i ≥ Tgt\_i then T’\_i = Tgt\_i. Otherwise the texel is unreachable and T’\_i = UNREACHABLE\_KEEP · Emax\_i, with the constant UNREACHABLE\_KEEP = 0.9. Unreachable texels are counted.
2. **Linear cost.** cost\_j = P\_j(1) − P\_j(0). C = sum of cost\_j over unlocked lights. S = sum of a\_i over target texels.
3. **Penalty descent.** Minimize the function below by projected gradient descent with momentum. Start at d = 1. For mu in (10, 100, 1000, 10000) run 300 iterations each, warm-started. Step size 1 / L\_mu.

```latex
f_\mu(d) = \frac{1}{C}\sum_j cost_j\, d_j + \frac{\mu}{S}\sum_i a_i \left(\frac{\max(0,\ T'_i - E_i(d))}{T'_i}\right)^{2}
```

```latex
y = d^{(n)} + \tfrac{n-1}{n+2}\,(d^{(n)} - d^{(n-1)}), \qquad
d^{(n+1)} = \mathrm{clamp}\!\left(y - \tfrac{1}{L_\mu}\nabla f_\mu(y),\ 0,\ 1\right), \qquad
L_\mu = \tfrac{2\mu}{S}\,\lambda_{max}\!\left(M^{\top}\mathrm{diag}(a)\,M\right),\ M_{ij} = A_{ij}/T'_i
```

lambda\_max is estimated once by 30 power iterations from the all-ones vector.

4. **Repair.** Set d\_j = max(d\_j, 0.001). Find by bisection (40 steps, s in \[1, 1000\]) the smallest s for which d’ = min(1, s · d) gives E\_i ≥ T’\_i · (1 − 1e−6) for all target texels. Use d’.
5. **Polish.** Three sweeps over the unlocked lights in descending order of cost\_j. For each light: lb = maximum over target texels with A\_ij > 1e−9 of (T’\_i − (E\_i − d\_j · A\_ij)) / A\_ij. Set d\_j = clamp(lb, 0, d\_j). Update E.
6. Set d\_j below 0.005 to 0.

- Output: new dimming levels, power before and after (from the power tables), fulfilment before and after, number of unreachable texels.
- The result is applied as one undoable edit.
- **Target status** of a target texel, defined for any state: UNMET if E\_i < Tgt\_i, BINDING if Tgt\_i ≤ E\_i ≤ Tgt\_i · (1 + BINDING\_TOL), SLACK otherwise. After optimization the BINDING texels are the ones that determine the power.
- **Counterfactual cost of zone z**: run the optimizer on a copy with all targets (power Pall) and on a copy without the texels of z (power Pz). Cost = max(0, Pall − Pz). Computed for all zones on request. The current state is not changed.

## 7. Rendering, camera, display modes, legends

The renderer draws textured quads and markers. It computes no lighting. All light comes from the texel values of section 5, mapped to colors per display mode.

### 7.1 Geometry

- **Room faces**: one quad per face, single-sided, visible only from inside the room. A camera outside the room sees through the near walls and the ceiling.
- **Box faces**: one quad per face, single-sided, visible from outside the box.
- **Texture**: each face shows its texel grid, one color per texel. Bilinear filtering in shaded mode and with continuous legends. Nearest filtering with banded and categorical legends.
- **Invalid texels**: before upload, an invalid texel takes the mean color of its valid 4-neighbors. Without a valid neighbor it is #303030.
- **Box edges**: the 12 edges of every box as lines, black at 40 % opacity, in all modes.
- **Light markers**: flat, double-sided, unlit shapes at the light position. PANEL: square 0.6 m. LINEAR: bar 1.5 × 0.1 m, rotated by yaw. SPOT: square 0.2 m. PENDANT: square 0.3 m plus a line up to the ceiling. HIGHBAY: square 0.4 m. Color = marker color of the type × (0.35 + 0.65 · d). Locked lights have a black outline.
- **Mounting points**: crosses of 0.15 m at ceiling height, double-sided, #777777. Blocked points are hidden. Shown while the light tool is active, while a light is selected, or when the toggle “Mounting points” is on.
- **Background**: #1e1f22. Depth test on. No renderer shadows.

### 7.2 Camera

- Perspective, vertical field of view FOV, near 0.1 m, far 500 m, up = +z.
- Orbit parameters: focus f, azimuth az, elevation el in \[5°, 89°\], distance dist in \[1 m, 3 × room diagonal\].
- Position = f + dist · (cos el · cos az, cos el · sin az, sin el).
- Default: f = (sx/2, sy/2, 1.0), az = −60°, el = 40°, dist = 1.1 × sqrt(sx² + sy²).

| Input | Action |
| --- | --- |
| Right button drag | Orbit. 0.3° per pixel. |
| Left button drag starting on a room face, select tool only | Orbit. |
| Middle button drag, or Shift + right button drag | Pan. Moves f in the horizontal plane. Speed = dist × 0.0015 per pixel. f is clamped to the room. |
| Wheel | Zoom. dist × 0.9 or × 1.1 per notch. |
| Double-click on a surface | f = hit point. |
| Key F | f = center of the selected box or position of the selected light. Without selection: room center at z = 1. |
| Key Home | Default view. |
| Key T | Top view: el = 89°, az = −90°. |

### 7.3 Display modes

Eleven modes. A mode shows its quantity on the listed texels. All other valid texels show the shaded color converted to grey.

| Id | Name | Quantity | Unit | Shown on | Default legend |
| --- | --- | --- | --- | --- | --- |
| V0 | Shaded | Base color × (0.08 + 0.92 · (1 − exp(−E / Eref))), Eref = 400 lx · 2^(−exposure) | – | all | none. Exposure slider −3 to +3, default 0. |
| V1 | Illuminance | E | lx | all | banded, breakpoints 0, 50, 100, 200, 300, 500, 750, 1000, 1500, LIGHTING |
| V2 | Fulfilment | 100 · E / Tgt | % | target texels | continuous 50 to 150, DIVERGING |
| V3 | Deficit | max(0, Tgt − E) | lx | target texels | continuous 0 to 300, SEQ |
| V4 | Cost density | c | W/m² | all | continuous 0 to 10, SEQ |
| V5 | Unneeded cost | over on target texels, off on other texels | W/m² | all | continuous 0 to 10, SEQ |
| V6 | Cause | Cause class (section 6.2) | – | target texels | categorical. Texels without deficit: #2ecc71. |
| V7 | Light contribution | d\_j · A\_ij of the selected light | lx | all, if a light is selected | continuous 0 to 300, SEQ |
| V8 | Blocked light | g\_occ. If a box k is selected: its joint value per texel. | lx | all | continuous 0 to 300, SEQ |
| V9 | Target status | UNMET, BINDING, SLACK (section 6.6) | – | target texels | categorical: #e74c3c, #f39c12, #3498db |
| V10 | Difference to reference | E − E of the reference scenario | lx | faces that exist with equal grid in the reference | continuous −200 to 200, DIVERGING |

- Toggle “Zones” (default on in V0): blends the zone color at 35 % onto target texels in V0.
- The unit switch of section 4.3 rescales V4 and V5 and their legends.

### 7.4 Legends

Legend settings exist per mode and are part of the state: `kind` (continuous or banded), `min`, `max`, `log` (continuous only), `breakpoints` (banded only), `colormap`.

- Continuous: t = (x − min) / (max − min), clamped to \[0, 1\]. With log: t = ln(x / min) / ln(max / min), with x and min clamped to at least 1.
- Banded with breakpoints b\_0 < … < b\_n: n bands. Band m covers \[b\_m, b\_m+1). Values below b\_0 use band 0. Values at or above b\_n use band n − 1. t = (m + 0.5) / n.
- Color = colormap at t, linear interpolation between stops in RGB.

| Colormap | Stops from t = 0 to t = 1 |
| --- | --- |
| SEQ | #440154, #3b528b, #21918c, #5ec962, #fde725 |
| LIGHTING | #1a1a6e, #1f6fd6, #19b8c4, #3fbf4a, #f4e11c, #f08a1c, #d7191c |
| DIVERGING | #b2182b, #ef8a62, #f7f7f7, #67a9cf, #2166ac |

- **Legend widget**: bottom left of the viewport. Shows mode name, unit, color bar and tick labels. Continuous: 5 ticks. Banded: the breakpoints.
- **Legend editor**: opens on click on the widget. Fields: kind, min, max, log, breakpoints (comma-separated ascending numbers), colormap, button “Reset”. Changes apply immediately. Invalid input is ignored and the field reverts.
- Categorical legends list their classes and are not editable.

### 7.5 Overlays

- **Hover readout**, in all tools: for a texel: object id, kind, face name, E, direct and indirect part, zone and target, fulfilment, cost density, cause class. For a light: id, type, d, power.
- **Selection**: selected box with white edges, selected light with white outline.
- **Region**: region texels blended with 30 % white.
- **Explanation links**: section 9.1.
- **Status bar**: total power in the current unit, fulfilment, number of lights, investment, duration of the last recompute, scenario name, busy indicator.

## 8. Tools and editing

Five exclusive tools use the left mouse button. The camera uses the right and middle buttons in every tool (section 7.2). There is no free 3D editing: lights live on mounting points, boxes live on the floor.

### 8.1 Screen layout

| Area | Content |
| --- | --- |
| Top bar | Preset menu (Office, Hall). Tool buttons. Undo, Redo. Display mode selector (V0 to V10). Unit switch. Toggles “Zones” and “Mounting points”. Save, Load. Help. |
| Left panel | Light type palette. Box kind palette. Zone list with add, edit, delete and active zone. Brush radius. Probe radius. Room reflectance sliders. Exposure slider. |
| Viewport | 3D view, legend widget, hover readout. |
| Right panel | Tabs: Properties, Explain, Cost, Suggestions, Scenarios. |
| Status bar | See section 7.5. |

### 8.2 Tools

| Tool | Key | Left button |
| --- | --- | --- |
| Select | V | Click selects a light or a box. Click on a room face deselects. Drag on a light or a movable box moves it. Drag on a room face orbits. |
| Place light | L | Installs a light of the active type at the snapped mounting point, with d = 1 and yaw 0. The tool stays active. |
| Place box | B | Places a box of the active kind at the snapped floor position if valid. The tool stays active. |
| Paint | P | Assigns the active zone. Details in section 8.4. |
| Probe | R | Sets the region. Details in section 8.5. |

### 8.3 Snapping and moving

**Lights**

- Intersect the pointer ray with the ceiling plane z = sz. Candidate = nearest mounting point within LIGHT\_SNAP\_RADIUS of the hit that is free and not blocked. The point currently used by the moved light counts as free.
- Place light tool: a ghost marker shows the candidate. Without candidate no ghost is shown and a click does nothing.
- Moving: the light jumps to the candidate while the button is down and the simulation updates live. Without candidate it stays at its last position. Release commits one undo step.

**Boxes**

- Intersect the pointer ray with the floor plane z = 0. On press, store offset = hit − minimum corner of the box.
- Candidate minimum corner = (hit − offset), each coordinate rounded to a multiple of SNAP\_FURN, then clamped so that the box is inside the room.
- While dragging, the box stays in place and a ghost outline shows the candidate: green if valid, red if it overlaps another box.
- Release on a valid candidate commits the move and triggers the full recompute. Release on an invalid candidate does nothing.
- Place box tool: same ghost, offset = half the footprint. Placing is refused when MAX\_OCCLUDERS boxes exist. The status bar shows the reason.
- Fixed boxes (movable = false) can be selected but not moved, rotated or deleted.

**New ids**: lights `L` + counter, boxes kind + `-` + counter. Counters are part of the state and never reused.

### 8.4 Paint tool

- The zone list holds the active zone. “Add zone” asks for name and target and assigns the next color from: #2980b9, #27ae60, #d35400, #8e44ad, #16a085, #c0392b.
- Drag on a room face: every texel of that face whose center lies within the brush radius of the hit point gets the active zone. The stroke does not cross to other faces.
- Click on a box face: the whole face gets the active zone.
- Alt + left button: same, but sets −1 (erase).
- Shift + click on a room face: fills the whole face.
- Brush radius: 0.1 to 2.0 m, default 0.5 m.
- One pointer stroke is one undo step. Maps and zone statistics update live during the stroke.

### 8.5 Probe tool

- Click or drag on any face: region = valid texels of the hit face with center within the probe radius of the hit point. Panels update live during the drag.
- Shift + click on a target texel: region = all texels of its zone on all faces.
- Escape clears the region.
- Probe radius: 0.25 to 3.0 m, default 0.75 m.
- The region is not part of the state and is not saved.
- With an empty region, the Explain tab uses all target texels that have a deficit.

### 8.6 Properties tab

| Selection | Fields and actions |
| --- | --- |
| Light | Id. Type (dropdown, changes the type). Mounting point index and coordinates. Yaw toggle. Dimming slider 0 to 100 %, live. Lock checkbox. Power at d. Utilisation u\_j. Removal check n\_j. Buttons: Delete, “Show contribution” (switches to V7). |
| Box | Id. Kind. Position. Size. Zone of the top face (dropdown). Buttons: Rotate, Delete, “Show blocked light” (switches to V8). |
| Nothing | Buttons: “All lights to 100 %” (unlocked lights only). |

### 8.7 Keys

| Key | Action |
| --- | --- |
| V, L, B, P, R | Tools |
| Delete, Backspace | Delete the selected light or movable box |
| Y | Rotate the selected box by 90° if the result is valid. Toggle yaw of the selected light. |
| K | Toggle lock of the selected light |
| \[ and \] | Dimming of the selected light −5 % and +5 % |
| 0 to 9 | Display modes V0 to V9 |
| Ctrl+Z, Ctrl+Y | Undo, redo |
| F, T, Home | Camera (section 7.2) |
| Escape | Clear the region, leave a place tool for the select tool |
| H | Help overlay with the tables of sections 7.2 and 8.7 |

### 8.8 Undo and redo

- Every committed edit pushes the previous state (JSON, no derived data) onto the undo stack. Depth UNDO\_DEPTH. A new edit clears the redo stack.
- Committed edits: light add, move, delete, type, yaw, lock, dimming (one step per slider drag or key press). Box add, move, rotate, delete. Zone add, edit, delete. Paint stroke. Reflectance slider drag. Optimizer result. Applied suggestion. Preset load. Scenario restore.
- Not undo steps: camera, display mode, legends, unit switch, region, exposure.

## 9. Analysis panels

Three tabs present the analysis: Explain answers Q1, Cost answers Q2, Suggestions lists predicted edits. All values come from the formulas of section 6. X\_R denotes the area-weighted mean of X over the region R.

### 9.1 Explain tab (Q1)

Input: the region R. With an empty region, R = all target texels with a deficit.

Target of a region texel: Tgt\_i if the texel has a zone, otherwise the value of the field “Reference level” (default 500 lx). The header states how many texels use the reference level.

**Block A, header.** Faces, area, texel count, Tgt\_R, E\_R, deficit = max(0, Tgt\_R − E\_R), fulfilment, cause class of the region and one sentence:

| Case | Sentence |
| --- | --- |
| No deficit | Target met. Margin {E\_R − Tgt\_R} lx. |
| DIM | Installed lights at 100 % would add {g\_dim} lx. The deficit is {deficit} lx. |
| OCC | Occluders block {g\_occ} lx of direct light. The deficit is {deficit} lx. |
| DIM\_OCC | Dimming ({g\_dim} lx) and occlusion ({g\_occ} lx) together cover the deficit of {deficit} lx. |
| COVERAGE | Installed lights cannot deliver the target. {deficit − g\_both} lx are missing even with all lights at 100 % and all occluders removed. |

**Block B, balance bar.** One horizontal stacked bar in lx. Segments in this order: direct received, indirect received, dimming headroom (g\_dim, outlined), blocked direct (g\_occ, hatched). A vertical marker at Tgt\_R. Each segment is labelled with its value.

**Block C, lights table.** Lights sorted by potential = A\_Rj + Blk\_Rj, descending. TOP\_N rows plus one row “other (n)” with sums.

| Column | Value |
| --- | --- |
| Id, type, d | – |
| Direct | d\_j · Adir\_Rj |
| Indirect | d\_j · Aind\_Rj |
| Blocked | d\_j · Blk\_Rj |
| Headroom | (1 − d\_j) · A\_Rj |
| Distance | Horizontal distance between light and region centroid |
| Bar | Stacked mini bar of the four values |

Click on a row selects the light. Hover highlights its link in the viewport.

**Block D, occluder table.** Boxes with joint\_k > 0, sorted by shap\_k descending. TOP\_N rows plus “other (n)”.

| Column | Value |
| --- | --- |
| Id, kind, movable | – |
| Share | shap\_k in lx |
| Alone | sole\_k in lx |
| With others | joint\_k in lx |
| Range bar | Bar from sole\_k to joint\_k with a tick at shap\_k |
| Action | Button “Preview without” |

Click on a row selects the box.

**Preview without.** Builds a temporary state without the box, runs the full simulation and shows it in the viewport with a banner “Preview: without {id}”. The panel shows predicted gain (sole\_k, direct only) next to simulated gain of E\_R (with bounce). Buttons: Apply (deletes the box as one undo step, disabled for fixed boxes) and Cancel.

**Block E, links in the viewport.** Shown while the Explain tab is open and R was set by the probe tool.

- One line from the region centroid to each sample of the TOP\_N lights.
- Line color by blocked fraction b = Blk\_Rj / (Adir\_Rj + Blk\_Rj): b < 0.05 green #2ecc71, b > 0.95 red #e74c3c, otherwise orange #f39c12.
- Line width 1 to 4 px, proportional to the potential of the light.
- Boxes with shap\_k > 0 get a red tint with opacity 0.2 + 0.6 · shap\_k / max shap.

### 9.2 Cost tab (Q2)

**Block A, totals.** Total power. Split bar P\_need, P\_over, P\_off with values and percent. Table by receiving surface (floor, walls, ceiling, box tops, box sides) with power and percent.

**Block B, zone table.** One row per zone with the statistics of section 6.5. The column “Counterfactual cost” is empty until the button “Compute zone costs” is pressed. Any state change empties it again.

**Block C, light table.** All lights sorted by utilisation, ascending. Columns: id, type, d, power, need, over, off, utilisation, removal check (n\_j, or “safe”). Click selects the light.

**Block D, region.** If the region is not empty: C\_R, share of total power, mean cost density, contributions of the TOP\_N lights.

**Block E, actions.** “Optimize dimming” runs section 6.6 and applies the result. A result line shows power before and after, fulfilment before and after, unreachable texels. “All lights to 100 %” resets unlocked lights.

### 9.3 Suggestions tab

A suggestion is a candidate edit with a predicted effect. Predictions are computed without a full simulation. Every suggestion can be previewed by a real simulation.

**List 1, fix the region deficit.** Requires a region with deficit > 0. Recomputed on pointer release, not during a probe drag. Search radius rad = 2 × sz around the region centroid, horizontal distance.

| Kind | Candidates | Predicted gain on E\_R | Added power | Exactness |
| --- | --- | --- | --- | --- |
| RAISE | Unlocked lights with d < 1 and A\_Rj > 0 | (1 − d\_j) · A\_Rj | P\_j(1) − P\_j(d\_j) | exact |
| ADD | Every free, unblocked mounting point within rad × every light type | Direct light of a virtual light at d = 1, with occlusion | P\_t(1) | direct only, lower bound |
| MOVE | The 6 unlocked lights nearest to the centroid × every free, unblocked mounting point within rad | Direct light of the virtual light at d\_j minus d\_j · A\_Rj | 0 | direct only for the new position |
| REMOVE\_BOX | Movable boxes with joint\_k > 0 | Range sole\_k to joint\_k. Ranking uses sole\_k. | 0 | direct only |

- Discard candidates with gain < 5 % of the deficit.
- Coverage = min(gain, deficit) / deficit.
- Sort by coverage descending, then added power ascending, then kind in the order RAISE, MOVE, ADD, REMOVE\_BOX, then gain descending, then id ascending.
- Keep at most 3 per kind, then the first TOP\_N.
- Side effect for the kept MOVE candidates: number of target texels outside R that are fulfilled now and would fall below target. Computed with the direct light of the virtual light on all target texels.

Row content: description, predicted gain, coverage, added power in the current unit, gain per added watt, side effect, buttons Preview and Apply.

| Kind | Description template |
| --- | --- |
| RAISE | Raise {id} ({type}) from {d} % to 100 %. |
| ADD | Add {type} at mounting point {m} ({x}, {y}). |
| MOVE | Move {id} ({type}) to mounting point {m} ({x}, {y}). |
| REMOVE\_BOX | Remove or relocate {id} ({kind}). |

- Hover on a row shows a ghost of the edit in the viewport.
- Preview applies the edit to a temporary state, simulates, shows the result with a banner and reports predicted and simulated gain. Buttons Apply and Cancel.
- Apply commits the edit as one undo step.

**List 2, reduce cost.** Independent of the region. At most TOP\_N rows.

| Kind | Candidates | Row content |
| --- | --- | --- |
| OPTIMIZE | Always one row | “Optimize dimming.” Button Run, same as in the Cost tab. |
| REMOVE\_LIGHT | Unlocked lights with removal check n\_j = 0, sorted by power descending | “Remove {id} ({type}). No target falls below its level. Saves {P\_j}.” Buttons Preview and Apply. |
| LOW\_UTIL | Other lights with utilisation below 25 %, ascending | “{id} delivers {u\_j} % of its power to target need.” Button Select. |

## 10. State, scenarios, files, session log

The state is one JSON object. Scenarios are named copies of it. One file holds the current state and all scenarios.

### 10.1 State schema

```json
{
  "version": 1,
  "name": "Office",
  "room": { "size": [18, 12, 3.2],
            "reflectance": { "ceiling": 0.7, "walls": 0.5, "floor": 0.2 } },
  "texel": { "room": 0.25, "furniture": 0.125 },
  "mount": { "x0": 1.5, "y0": 1.5, "dx": 1.5, "dy": 1.5, "nx": 11, "ny": 7 },
  "lights": [
    { "id": "L1", "type": "PANEL", "mount": 0, "yaw": 0, "d": 1.0, "locked": false }
  ],
  "boxes": [
    { "id": "D-K1-00", "kind": "desk", "pos": [1.4, 1.7], "size": [1.6, 0.8, 0.75],
      "movable": true, "faceZones": { "top": "Z1" } }
  ],
  "zones": [
    { "id": "Z1", "name": "Desks", "target": 500, "color": "#2980b9" }
  ],
  "roomPaint": {
    "floor": { "nu": 72, "nv": 48, "runs": [[null, 1080], ["Z3", 1080], [null, 1296]] }
  },
  "counters": { "light": 26, "box": 1, "zone": 4 },
  "view": {
    "mode": "V0", "unit": "W", "exposure": 0, "referenceLevel": 500,
    "showZones": true, "showMounts": false,
    "brushRadius": 0.5, "probeRadius": 0.75,
    "legends": { "V1": { "kind": "banded", "breakpoints": [0, 50, 100, 200, 300, 500, 750, 1000, 1500],
                          "colormap": "LIGHTING" } },
    "camera": { "f": [9, 6, 1], "az": -60, "el": 40, "dist": 23.8 }
  }
}
```

- `roomPaint`: per room face a run-length list in row-major order (i\_v outer, i\_u inner). Each run is \[zone id or null, count\]. Faces without assignment are omitted.
- On load, a `roomPaint` entry whose `nu` or `nv` differs from the computed grid is dropped.
- `faceZones` lists only assigned box faces.
- `size` of a box is stored explicitly because rotation swaps it.
- Light type and box kind catalogs are code constants and are not saved.
- `legends` holds only modes that differ from their defaults.

### 10.2 Scenarios tab

- Button “Snapshot”: stores a copy of the current state as scenario `S` + counter, together with a summary computed from the current derived data. The name is editable.
- Summary: total power, fulfilment, fulfilled share of the worst zone, number of lights, investment, unneeded share = (P\_over + P\_off) / P.
- One table row per scenario with name and summary. Row buttons: Restore (replaces the current state, undoable), Reference (marks the reference for V10, one at a time), Delete.
- Scatter plot: x = total power in the current unit, y = fulfilment in percent. One labelled dot per scenario. A hollow dot for the current state. Click on a dot highlights its row.
- Reference data: when a scenario is marked as reference, it is simulated once. E is stored per face key with its grid size. V10 uses faces whose key and grid size match the current state.

### 10.3 Files

- Save writes one JSON file: `{ "version": 1, "current": state, "scenarios": [{ "id", "name", "state", "summary" }], "reference": id or null }`. Default name `lightdemo-YYYYMMDD-HHMM.json`.
- Load reads such a file, replaces the current state and the scenario list and clears the undo stack. A file with another version is rejected with a status bar message.
- Loading a preset replaces the current state (undoable) and leaves the scenario list unchanged.

### 10.4 Session log

- An in-memory list of events `{ "t": milliseconds since start, "type", "data" }`.
- Event types: tool, select, edit (kind and ids), region (on pointer release: face, centroid, area), mode, legend, tab, preview, apply, optimize (power and fulfilment before and after), scenario, preset, save, load, undo, redo.
- Button “Export log” in the help overlay writes the list as a JSON file.
- The log contains no personal data.

## 11. Preset scenes

Two presets are built by code: an office with five planted cases and a hall with one. Each planted case has a known cause. The self-test checks that the analysis reports this cause (section 12.2, T13 and T14).

### 11.1 Office

| Item | Value |
| --- | --- |
| Room size | 18 × 12 × 3.2 m |
| Texel size | room 0.25 m, boxes 0.125 m |
| Mounting grid | x0 = 1.5, y0 = 1.5, dx = dy = 1.5, nx = 11, ny = 7. Points at x = 1.5 … 16.5 and y = 1.5 … 10.5. |
| Room reflectance | defaults of section 3.3 |

Boxes (33):

| Id | Kind | pos (x0, y0) | Note |
| --- | --- | --- | --- |
| C1, C2 | column | (5.75, 5.75), (11.75, 5.75) | Fixed. Block the mounting points (ix 3, iy 3) and (ix 7, iy 3). |
| D-Kn-ab | desk | (Kx + 1.6 · a, Ky + 0.8 · b), a and b in {0, 1} | 6 clusters of 4 desks. Cluster origins (Kx, Ky): K1 (1.4, 1.7), K2 (7.4, 1.7), K3 (13.4, 1.7), K4 (1.4, 8.7), K5 (7.4, 8.7), K6 (13.4, 8.7). |
| M1 | table | (7.8, 5.2) | – |
| SA1, SA2, SA3 | shelf | (7.4, 7.8), (8.6, 7.8), (9.8, 7.8) | Row A |
| SB1, SB2, SB3 | shelf | (7.4, 8.2), (8.6, 8.2), (9.8, 8.2) | Row B, back to back with row A |

Lights (25). Id `L-ix-iy`. Base layout: PANEL with d = 1 at every ix in {0, 2, 4, 6, 8, 10} and iy in {0, 2, 4, 6}. Changes to the base layout:

| Change | Mounting points | Planted case |
| --- | --- | --- |
| No light | (ix 10, iy 6) | P2 |
| d = 0.4 | ix in {0, 2}, iy in {0, 2} | P3 |
| Two extra PANEL, d = 1 | (ix 5, iy 0) and (ix 5, iy 1) | P4 |
| Type PENDANT, d = 1 | ix in {0, 2}, iy in {4, 6} | P5 |

Zones:

| Id | Name | Target (lx) | Color | Assignment |
| --- | --- | --- | --- | --- |
| Z1 | Desks | 500 | #2980b9 | Top faces of all 24 desks |
| Z2 | Meeting | 300 | #27ae60 | Top face of M1 |
| Z3 | Circulation | 100 | #d35400 | Floor texels with center y from 3.8 to 7.6 |

Planted cases:

| Case | Probe region | Planted cause | Expected analysis result |
| --- | --- | --- | --- |
| Baseline | Top faces of the K3 desks | None | At least 95 % of the texels have E ≥ 500 lx. |
| P1 | Top face of D-K5-00 | The double shelf row blocks the lights south of cluster K5. | Deficit > 0. Cause class OCC. The two occluders with the largest share are shelves. At least one shelf has joint > 1.5 × sole. |
| P2 | Top face of D-K6-11 | The light at (ix 10, iy 6) is missing. | Deficit > 0. Cause class COVERAGE. The first suggestion of list 1 is of kind ADD or MOVE with a target mounting point within 2.5 m of the region centroid. |
| P3 | Top face of D-K1-00 | The four lights around K1 run at 40 %. | Deficit > 0. Cause class DIM. List 1 contains a RAISE suggestion. |
| P4 | Top face of D-K2-10 | Two extra panels above K2. | Fulfilment ≥ 140 %. Overshoot power of the region > 0. After “Optimize dimming”: the sum of d over the 6 lights nearest to the centroid drops by at least 25 %, total power drops, fulfilment does not drop. |
| P5 | Top faces of the K4 desks | Pendants with 40 % up-light. | The indirect share E\_ind / E is higher than on the K3 desks. For each pendant, at least 30 % of its allocated power lands on the ceiling. |

### 11.2 Hall

| Item | Value |
| --- | --- |
| Room size | 24 × 16 × 6 m |
| Texel size | room 0.25 m, boxes 0.25 m |
| Mounting grid | x0 = 1, y0 = 2, dx = dy = 2, nx = 12, ny = 7. Points at x = 1 … 23 and y = 2 … 14. |
| Room reflectance | defaults of section 3.3 |

Boxes (6):

| Id | Kind | pos (x0, y0) |
| --- | --- | --- |
| R1, R2, R3, R4 | rack | (4.4, 3), (8.4, 3), (12.4, 3), (16.4, 3) |
| W1 | workbench | (19.6, 1.0) |
| M1 | machine | (19.6, 2.6) |

Lights (24): HIGHBAY with d = 1 at every ix in {0, 2, 4, 6, 8, 10} and iy in {0, 2, 4, 6}. These are x = 1, 5, 9, 13, 17, 21 and y = 2, 6, 10, 14. The columns x = 5, 9, 13, 17 lie above the racks. This is the planted error.

Zones:

| Id | Name | Target (lx) | Color | Assignment |
| --- | --- | --- | --- | --- |
| Z1 | Aisles | 150 | #2980b9 | Floor texels with center y from 3 to 13 and center x in \[5.6, 8.4\], \[9.6, 12.4\] or \[13.6, 16.4\] |
| Z2 | Rack front | 75 | #27ae60 | Face side\_x0 of R2 |
| Z3 | Workbench | 300 | #d35400 | Top face of W1 |

Planted case:

| Case | Probe region | Planted cause | Expected analysis result |
| --- | --- | --- | --- |
| H1 | Floor, center (7.0, 8.0), radius 1.0 m | Lights hang above the racks instead of above the aisles. | Deficit > 0. Cause class OCC. The two occluders with the largest share are R1 and R2. The light at (ix 4, iy 2) has at least 40 % of its allocated power on faces of R2. The first suggestion of list 1 is of kind MOVE to a mounting point with x = 7. |

### 11.3 Tuning rule for planted cases

If an expected result of a planted case fails:

1. Do not change thresholds, formulas or algorithms.
2. Confirm that the unit tests T1 to T12 pass. They have analytic answers and locate implementation errors.
3. If they pass, tune the preset with these knobs only, one at a time, in this order: PANEL flux in steps of 500 lm (range 5500 to 8000), shelf height in steps of 0.1 m (range 2.0 to 2.6), planted dimming level in steps of 0.05 (range 0.3 to 0.5), HIGHBAY flux in steps of 1000 lm (range 10000 to 18000).
4. Record every change in the notes file (section 12.4).

## 12. Self-test, milestones, definition of done

The self-test replaces manual checking. It runs without the renderer and prints one line per test with id, PASS or FAIL and the measured values.

### 12.1 Requirements on the code

- Every state change is a function that takes a state and returns a state. It does not depend on UI events. UI handlers and tests call the same functions.
- Simulation and analysis are callable without a viewport.
- One entry point runs all tests and reports a summary. The same run is available from a button “Run self-test” in the help overlay.

### 12.2 Tests

**Unit scene U**: room 6 × 6 × 3 m, no boxes, texel 0.25 m, mounting grid x0 = y0 = 1, dx = dy = 1, nx = ny = 5. Test light type TESTLAMB: 1000 lm, table LAMBERT, one sample, drop 0.05 m, power table (0, 0), (1, 10). Unless stated otherwise, one TESTLAMB light at (ix 2, iy 2), d = 1, all reflectances default.

| Id | Scene | Assertion |
| --- | --- | --- |
| T1 | – | For every light type: 2π · integral of n\_s · I\_t(gamma) · sin(gamma), numerically with 3600 steps, is within 0.5 % of the rated flux. |
| T2 | U | For every floor texel with horizontal distance l ≤ h from the light, h = 2.95 − EPS: Adir is within 1.5 % of (1000 / π) · h² / (h² + l²)². |
| T3 | U, and both preset rooms without boxes | U: the sum of a\_i · Adir over all texels is within 3 % of 1000 lm. Preset rooms: each catalog type alone at the mounting point nearest to the room center is within 10 % of its rated flux. |
| T4 | U plus one box, pos (2.5, 2.5), size (1, 1, 1) | Every non-empty occluder set equals {0}. At least 12 floor texels have Blk > 0. For every floor texel valid with and without the box: Adir + Blk with the box equals Adir without the box, relative 1e−5. |
| T5 | U, light at (ix 0, iy 2). Boxes B1 pos (2.0, 2.0) and B2 pos (2.4, 2.0), both size (0.4, 2.0, 2.5). Region = the floor texel with center (4.625, 3.125). | Occluder set = {B1, B2}. shap of both = w / 2. sole of both = 0. joint of both = w. Without B1: Adir of the texel is still 0. Without both: Adir = w, relative 1e−5. |
| T6 | Office, R = all target texels | Sum of shap\_k equals the area-weighted mean of g\_occ, relative 1e−5. For every k: sole ≤ shap ≤ joint, tolerance 1e−6. |
| T7 | Office, d\_j = ((7 · j) mod 11) / 10 for light index j | E from the stored matrices equals E after a full rebuild of all derived data, relative 1e−5 on texels with E > 1 lx. |
| T8 | Office | Sum of a\_i · c\_i equals P. P\_need + P\_over + P\_off equals P. The sum over receiving surfaces equals P. All relative 1e−6. |
| T9 | Office | Per light: sum of A\_q · G\_qj equals sum of A\_p · rho\_p · D\_pj, relative 1e−5, sender patches with S\_p = 0 excluded. Fewer than 1 % of the active patches have S\_p = 0. Sum of a\_i · Aind\_ij is within 15 % of the same value. With all reflectances 0: Aind = 0. |
| T10 | U with three lights at (ix 1, iy 2), (ix 2, iy 2), (ix 3, iy 2). Zone of 60 lx on floor texels within 1.0 m of (3, 3). | Brute force over d in {0, 0.02, …, 1}³ gives the minimal linear cost among feasible points. The optimizer result is feasible and its linear cost is at most 1.05 × the brute force minimum. |
| T11 | Office | State to JSON to state: E is identical (difference ≤ 1e−9) and zone assignment is identical. Same for a file with two scenarios. |
| T12 | Office and hall | (a) Region P3, first RAISE suggestion: simulated gain equals predicted gain, relative 1e−4. (b) Region P2, first ADD suggestion: simulated gain is between 1.0 × and 1.6 × the predicted gain. (c) Region P1, box SB1: simulated gain after removal ≥ 0.9 × sole − 1 lx. (d) Region H1, first MOVE suggestion: simulated gain ≥ 0.9 × predicted gain. |
| T13 | Office | All rows of the planted case table in section 11.1. |
| T14 | Hall | The row of the planted case table in section 11.2. |
| T15 | Office | Apply five edits: move a light, change a dimming level, move a box, one paint stroke, delete a box. Five undo steps restore a state equal to the initial state. Five redo steps restore the edited state. |
| T16 | Office | Default camera: the pick ray through the viewport center hits `room:floor` or a box top face. Top view: it hits a face with normal +z. |
| T17 | Office | Measure the five operations of section 5.6. Print the times. FAIL if one exceeds twice its budget. |
| T18 | Both presets | No NaN or negative value in any derived array. At least one valid texel on every room face. |
| T19 | Both presets | Smoke sequence through the state functions, no exception: load Office, set V1, move a light, change a dimming level, move a box, paint a stroke, probe region P1, preview without SB1, cancel, optimize, snapshot, load Hall, probe region H1, apply the first suggestion, snapshot, save to a string, load from that string. At the end two scenarios exist. |

### 12.3 Milestones

Build in this order. After each milestone the application runs and the listed tests pass. Later milestones must not break earlier tests.

| Milestone | Content | Sections | Tests |
| --- | --- | --- | --- |
| M1 | Scene model, light types, simulation core, test runner. No UI. | 3, 4, 5, 12.1 | T1 to T5, T7, T9, T18 |
| M2 | Viewport, camera, picking, V0 and V1, legend widget and editor, hover readout, office preset. | 7, 11.1 | T16 |
| M3 | Tools select, place light, place box. Moving, deleting, properties tab, undo and redo, recompute rules. | 8 | T15, T17 |
| M4 | Zones, paint tool, V2, V3, zone statistics. | 6.1, 6.2, 6.5, 8.4 | – |
| M5 | Probe tool, cause classes, occluder attribution, Explain tab, links, V6, V8, preview without. | 6.2, 6.3, 8.5, 9.1 | T6, T12 (c), cause parts of T13 |
| M6 | Cost allocation, optimizer, Cost tab, V4, V5, V7, V9, unit switch. | 6.4, 6.6, 9.2 | T8, T10, P4 and P5 of T13 |
| M7 | Suggestions tab with preview and apply. | 9.3 | T12 (a), (b), suggestion parts of T13 |
| M8 | Scenarios tab, files, V10, session log, help overlay, hall preset. | 10, 11.2 | T11, T12 (d), T14, T19 |

### 12.4 Notes file

A plain text file `WORKLOG.md` in the project root. It records: deviations from this spec with reason, tuning changes (section 11.3), activated fallbacks (section 5.6), open problems, and the output of the last self-test run.

### 12.5 Definition of done

- T1 to T19 pass.
- Every tool, tab, display mode and button of sections 7 to 10 is reachable in the UI.
- Both presets load from the preset menu.
- `WORKLOG.md` exists and is current.

## 13. Stack-dependent bindings and assumptions

Sections 1 to 12 do not depend on a language or a library. The items below are open until the technical scaffold is known.

### 13.1 Bindings

| Topic | To decide |
| --- | --- |
| Language and runtime | Numeric array type for the flat arrays. Type of the 64-bit occluder set: native 64-bit integer or two 32-bit integers. |
| Rendering | How a face quad receives its texel colors: one texture per face or one atlas. How filtering switches between nearest and bilinear. Single-sided drawing. Lines for edges, links and ghosts with a width in pixels. Double-sided markers. |
| Coordinates | Mapping from Z-up meters to the convention of the scaffold. |
| Compute placement | Main thread, worker or GPU for the full recompute. Requirement: the UI stays responsive and shows the busy indicator. |
| Picking | Ray from the pointer position. Ray tests against boxes, room faces, light markers and mounting points. |
| Input | Three mouse buttons, wheel, modifier keys, suppression of the context menu. |
| UI toolkit | Panels, tabs, tables, sliders, dropdowns, popover. 2D drawing for the bars, the range bar and the scatter plot. |
| Files | Mechanism for saving and loading JSON and for exporting the log. |
| Self-test entry | Command or start flag. Exit code or visible summary. |
| Timing | Clock for the budgets of section 5.6. |
| Project layout | Location of constants, catalogs, presets, simulation, analysis, UI, tests and WORKLOG.md. |

### 13.2 Assumptions to confirm

1. UI text is English.
2. Targets lie on physical surfaces. There is no floating work plane at desk height.
3. Targets on boxes are assigned per face, not painted per texel.
4. Lights are individually dimmable, point straight down and exist only on ceiling mounting points.
5. The optimizer is approximate. No dual values are shown.
6. Flux, power curves, prices, operating hours and energy price are synthetic.
7. Two presets exist. The hall preset is built last and can be dropped without effect on the rest.
8. A session log is wanted.

### 13.3 Known weak points

- Texels of 0.25 m make shadow edges blocky. Bilinear filtering hides this in V0 only.
- The bounce uses 1 m patches. Indirect light does not resolve small objects.
- Area lights are sample sets. Close to an area light the individual samples become visible.
- Occluder attribution ignores the bounce. The preview by re-simulation shows the difference.
- Cost allocation follows the direct flux. The power of up-light is assigned to the ceiling although the ceiling passes the light on. This is a discussion point for the expert session, not a defect to fix.
- The optimizer result is not guaranteed to be optimal.
- Suggestions are single edits. Combinations of edits are not searched.
