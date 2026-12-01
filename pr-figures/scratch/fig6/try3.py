import sys
sys.path.insert(0, "src")
import fig6
from fig6 import fig6_single
for tag, st, band in (("P3", dict(pin="P3", rng=(-45.0, 45.0), dead=5.0), (22.0, 58.0)),
                      ("P5", dict(pin="P5", rng=(-45.0, 45.0), dead=5.0), (22.0, 58.0))):
    fig6_single(f"_draft/w6_{tag}_full", None, st)
    fig6_single(f"_draft/w6_{tag}_brushed", band, st)
    fig6._PV.clear()
