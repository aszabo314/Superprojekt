# Intro scouting: doubled features before registration

Stills only, no video. Data: the four `study` scans exactly as loaded (unregistered). Geometry is unmodified: no vertical exaggeration, no gap filling, no depth bias.

**Recommendation: c1.** It is the only candidate that is one compact feature on plain ground with both copies clearly visible. c2 and c3 show a larger offset but fail the other criteria.

## Ranking

| | pair | feature | offset between the two copies | camera | verdict |
| --- | --- | --- | --- | --- | --- |
| **c1** | mesh 1 + mesh 4 | one pale rock, about 30 cm wide and 10 cm high, on rippled sand | 17 cm sideways, mesh 4's copy 5 cm lower | at mesh 4's sensor, 4.4 m from the rock | Best. Reads as one rock drawn twice. |
| **c2** | mesh 1 + mesh 3 | dark rocks in a rock field, about 50 cm wide | 55 cm sideways, same height | at mesh 1's sensor, 18.6 m away | Larger offset, but a cluttered scene and mesh 1 is soft. |
| **c3** | mesh 1 + mesh 3 | flat slab and a layered boulder | 72 cm sideways, same height | at mesh 1's sensor, 15.4 m away | Largest offset, but next to a hole and a border, with scanner hardware in the foreground. |

### c1: pale rock on sand (meshes 1 and 4)

- **Plain ground**: yes. Rippled sand all round, with the other rocks well clear of it.
- **Doubled**: yes. In `c1_both` the rock shows as two lobes side by side. The copies overlap: the offset is about 0.6 rock widths, so they touch instead of standing apart.
- **Sharp**: partly. No hole, 1.4 m from the nearest border. Both meshes are coarse here (triangles about 19 cm), so the rock is faceted. Mesh 4's copy has a short smear on its left side (`c1_mesh4_only`). Mesh 1 is 10.7 m from its own sensor at this spot and softer than mesh 4.
- **From the sensor**: yes. The camera stands at mesh 4's sensor station.
- Feature at world (8.73, −0.84, 3393767.01).

### c2: rock field (meshes 1 and 3)

- **Plain ground**: no. Several rocks and ledges; the eye has to find the pairs.
- **Doubled**: yes, several rocks appear twice (clearest: the two dark rocks left of centre, one above the other).
- **Sharp**: mesh 3 yes, mesh 1 no. Mesh 1 is 18 m from its sensor here: triangles about 37 cm, and a zig-zag streak band on the right of `c2_mesh1_only`. No hole, 3 m from the border.
- **From the sensor**: weak. Mesh 3 is shifted mostly along mesh 1's line of sight, so from mesh 1's sensor the copies sit one behind the other.
- Feature at world (3.97, −16.00, 3393766.84).

### c3: slab and boulder (meshes 1 and 3)

- **Plain ground**: no.
- **Doubled**: yes, on the flat slab in the middle (its front edge appears twice). The layered boulder shows only once: mesh 3's copy hides mesh 1's.
- **Sharp**: mesh 3 yes, mesh 1 moderately (triangles 14 cm). It fails "no holes, not at a border": mesh 3 ends 0.5 m away and covers only 81 % of the surroundings.
- **From the sensor**: the bluish patch at the lower left of the frame is part of mesh 1 at the edge of its blind spot. A tighter framing would cut it off.
- Feature at world (4.55, −10.64, 3393766.75).

## What limits the choice

- **Pair 1 + 4** (the pair of the paper figures): the offset is small, typically 8 cm sideways, and mesh 4 lies about 10 cm below mesh 1. Over most of the overlap mesh 1 simply hides mesh 4, so nothing looks doubled. c1 sits where the vertical gap is smallest (5 cm) and the rock is taller than the gap.
- **Pair 1 + 3**: the offset is large, typically 54 cm at equal height, so doubling is everywhere. But the overlap lies 15 to 22 m from mesh 1's sensor, where mesh 1 is coarse and streaked. Mesh 3 is a telephoto scan whose sensor stands 177 m away, so the camera cannot sensibly stand there.
- **Pair 1 + 2**: typically 4 cm apart. No visible doubling.
- **Pair 2 + 4**: about 18 cm apart, but mesh 4 is heavily streaked in that overlap. I rendered one candidate there and dropped it.
- Of 137 features that two scans both resolve, 4 pass the hard checks (no hole, away from the border, both copies visible). The three above are the best of those and of the near misses.

## Stills

Each candidate has one fixed perspective camera, standing exactly at a scan's sensor station (the OBJ origin).

| file | content |
| --- | --- |
| `cN_both_meshA_meshB.png` | both meshes, textured |
| `cN_meshA_only.png`, `cN_meshB_only.png` | the same camera, one mesh each |
| `cN_wide_all_four.png` | all four meshes from the same side, raised to 38°; the feature is at the exact picture centre (no marker) |

- 1920 × 1080. Colour is the texture atlas as it is: no lighting, no contrast change, no outlines, white background.
- No labels, markers, UI or cursor in any still.
- I was not given the locked styles, so "atlas as it is" is my reading of "real color". Tell me if the locked look differs.

Cameras (scene coordinates; x east, y north, z up; `az` = where the camera stands, counter-clockwise from east):

| | camera position (world) | pose |
| --- | --- | --- |
| c1 | mesh 4 sensor (12.18, −3.51, 3393767.79) | az −37.6°, el 10.1°, 4.4 m, fov 11.6° |
| c2 | mesh 1 sensor (18.56, −4.65, 3393768.66) | az 37.9°, el 5.6°, 18.6 m, fov 4.7° |
| c3 | mesh 1 sensor (18.56, −4.65, 3393768.66) | az 23.2°, el 7.2°, 15.4 m, fov 7.6° |

## Establishing move (proposal)

Over mesh 1 alone, 14 s, one continuous eased move:

1. **Start** (`establishing_mesh1_1_start.png`): at mesh 1's sensor station, looking south-west at the ground 9 m ahead. This is the direction in which the scan has ground closest to the sensor (from 1.4 m).
2. **Middle** (`…_2_middle.png`): risen to 25° and pulled back to 19 m, swinging 14° round.
3. **End** (`…_3_end.png`): the whole of mesh 1 from 40° above, 41 m away.

Things to know before choosing it:

- Mesh 1's blind spot (a 62 m² hole around its scanner) is in all three frames, and the start frame shows rover hardware at the lower left. Both are in the data.
- The move does not end on the c1 rock. If the intro should run from the establishing shot into the close-up, the move could end looking toward it instead, or run over mesh 4.

## How to reproduce

```
cd pr-video
..\pr-figures\.venv\Scripts\python.exe intro\scout.py --review    # search + review close-ups (out/intro_scout_work)
..\pr-figures\.venv\Scripts\python.exe intro\stills.py 0 1 4      # the candidate stills
..\pr-figures\.venv\Scripts\python.exe intro\establish.py 0       # the establishing stills
```
