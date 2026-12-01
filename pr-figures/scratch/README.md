# One-off scripts

Scripts written while choosing between candidates and checking outputs. No figure in use is made by them; `src/` and `make_all.sh` are the whole pipeline. They are kept as a record of how choices were made and are not maintained: each was written against the modules as they were at the time, and none has been rerun from this folder (every module name they use still exists).

Run from `pr-figures`, e.g. `.venv/bin/python scratch/fig6/cand.py P3,P5`. Scripts that read `sys.argv[1]` as a module path take `src` there. Images go to `out/_draft` unless a script takes an output folder.

| script | arguments | what it was for |
| --- | --- | --- |
| `fig3/try.py` | | Registration matrix: colours for mesh 2 next to the selection blue |
| `fig3/try2.py` | | Registration matrix: panel sizes on the fixed canvas |
| `fig6/cand.py` | pin names, comma-separated | Error histogram: the pin in place for several pins, full map and brushed |
| `fig6/cand2.py` | | Error histogram: for P3 and P5, the share of samples beyond several thresholds, and four combinations of colour scale and brush |
| `fig6/az.py` | | Error histogram: the chosen pin from four directions |
| `fig6/try3.py` | | Error histogram: pins P3 and P5 on the tighter colour scale |
| `fig6/try4.py` | | Error histogram: three directions close to the chosen one |
| `pinfig/explore1.py` | output folder | Pin figure: every pin of the pair on both meshes from above, with the offset between its picks, the error before and after, texel density and distance to the mesh border |
| `pinfig/verify.py` | output folder | Pin figure: checks of the source images against `pin_meta.json` (masks, ring positions, error field) |
| `rejected/try3d.py` | `src` | Rejected designs: framings of the two 3D views with the selected overlap marked |
| `teaser/explore.py` | `src` | Teaser: how the pair view frames in the strip at several zooms and elevations |
| `teaser/explore2.py` | `src` | Teaser: other viewing directions, so the overlap lies along the strip |
| `teaser/diag_photos.py` | `src`, output file | Teaser: the top-down photo maps around mesh 1's scan gap |
| `teaser/chk_focus.py` | `src` | Overlap figure: the textured part with pins, to compare its cut with the wide figure |
| `teaser/chk_wide.py` | `src` | Overlap figure: the wide figure again, as the reference for that comparison |
