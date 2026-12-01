"""scratch: the top-down photo maps around mesh 1's scan gap"""
import sys
sys.path.insert(0, sys.argv[1])
import numpy as np
from PIL import Image
import rejected as RJ
from overview import S, footprint_sdf
RJ.use("six")
RJ.photos()
own, u = RJ._PH["own"], RJ._PH["union"]
zu, mu = S.union()
gap = (footprint_sdf(0) > 0) & mu & ~np.isfinite(S.dem(0, False))
ys, xs = np.where(gap)
y0, y1, x0, x1 = ys.min() - 60, ys.max() + 60, xs.min() - 60, xs.max() + 60
print("gap box px", y0, y1, x0, x1, "area m2", gap.sum() * 0.0004, "no photo in gap m2", (gap & np.isnan(u)).sum() * 0.0004)
for i in range(4):
    print(i, "covers gap m2:", (gap & np.isfinite(own[i])).sum() * 0.0004 if i == 0 else (gap & np.isfinite(RJ._PH["reg"][i])).sum() * 0.0004 if "reg" in RJ._PH else "-")
tiles = []
for name, m in [("own0", own[0]), ("own1", own[1]), ("own2", own[2]), ("own3", own[3]), ("union", u)]:
    c = np.nan_to_num(m[y0:y1, x0:x1], nan=1.0)
    c = np.where(np.isnan(m[y0:y1, x0:x1]), 0.2 + 0.0 * c, c)        # no photo = dark flat grey... marked below
    rgb = np.repeat(c[..., None], 3, 2)
    rgb[np.isnan(m[y0:y1, x0:x1])] = (1.0, 0.85, 0.85)
    tiles.append(rgb)
img = np.concatenate(tiles, 1)
Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(sys.argv[2])
print(img.shape)
