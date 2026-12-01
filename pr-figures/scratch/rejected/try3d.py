"""scratch: candidate framings of the six-mesh 3D views with the selected overlap marked"""
import sys
sys.path.insert(0, sys.argv[1])
sys.argv = ["x", "--quick"]
import rejected as RJ
RJ.use("six")
A = RJ.overlaps()
print({(i + 1, j + 1): round(a) for (i, j), a in A.items()})
import numpy as np
cov = sum(np.isfinite(z).astype(int) for z in RJ.ensemble())
print("area by depth m2:", {k: round(float((cov >= k).sum()) * RJ.RES ** 2) for k in range(1, 7)})
for tag, kw in [("z10", dict(zoom=1.0)), ("z12c2", dict(zoom=1.2, crowd=2)), ("z145c3", dict(zoom=1.45, crowd=3)), ("z17c4", dict(zoom=1.7, crowd=4))]:
    RJ.view3d(f"_draft/try6_c_{tag}", "transparency", framed=True, step=2, sel=RJ.PICK, **kw)
RJ.view3d("_draft/try6_d_z145c3", "depth", framed=True, step=2, sel=RJ.PICK, zoom=1.45, crowd=3)
