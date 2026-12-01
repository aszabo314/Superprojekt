import sys
sys.path.insert(0, "src")
from fig3 import fig3 as F, COL, AZ, EL
warm = [COL[0], "#8f5f2a", COL[2], COL[3]]
base = dict(title="Registration matrix", final=True, az=AZ, el=EL, oh=1150, pin_s=2.5, pole=3.4, legend=False, root=None, sel_heads=True,
            pins=False, qual={}, colors=warm, heads=warm, canvas=(2420, 1350))
F("_draft/y3_1_big_over", mu=7.9, **base)
F("_draft/y3_2_big_meshes_smaller", mu=7.9, ov=0.86, **base)
F("_draft/y3_3_mid", mu=7.0, **base)
