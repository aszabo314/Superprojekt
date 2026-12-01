import sys
sys.path.insert(0, "src")
import fig6
from fig6 import fig6_single
for az in (205, 218, 230):
    st = dict(pin="P5", rng=(-45.0, 45.0), dead=5.0, az=az)
    fig6_single(f"_draft/v6_az{az}_full", None, st)
    fig6_single(f"_draft/v6_az{az}_brushed", (22.0, 58.0), st)
    fig6._PV.clear()
