"""One-off: top-down DEMs of the four study scans on a common 2 cm grid (the cache every figure builds on)."""
import numpy as np
import meshio, render as R

names = meshio.meshes("study")
Ms = [meshio.load("study", n) for n in names]
lo = np.min([M.W.min(0) for M in Ms], 0)
hi = np.max([M.W.max(0) for M in Ms], 0)
origin = np.array([(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]])
res = 0.02
half = max(hi[0] - lo[0], hi[1] - lo[1]) / 2 * 1.03
n = int(2 * half / res)
cam = R.Camera(n, n, eye=[0, 0, 100], target=[0, 0, 0], up=(0, 1, 0), ortho_h=half, ss=1)
dems = []
for M in Ms:
    L = R.rasterize(cam, M.W - origin, M.F)
    dems.append(np.where(L.mask, 100 - L.depth, np.nan).astype(np.float32))
np.savez_compressed(f"{meshio.CACHE}/study_dems_raw.npz", dems=np.stack(dems), origin=origin, half=half, res=res)
print("wrote study_dems_raw.npz", np.stack(dems).shape)
