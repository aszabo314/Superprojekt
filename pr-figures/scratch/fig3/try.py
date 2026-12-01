import sys
sys.path.insert(0, "src")
import fig3
from fig3 import fig3 as F, COL, AZ, EL
base = dict(title="Registration matrix", final=True, az=AZ, el=EL, oh=1150, pin_s=2.5, pole=3.4, legend=False, root=None, sel_heads=True,
            pins=False, qual={})
GREY, BROWN = "#737373", "#8f5f2a"
c = lambda i, v: [v if k in i else COL[k] for k in range(4)]
F("_draft/x3_A_mesh2_grey_outline", colors=c((1,), GREY), **base)
F("_draft/x3_B_unselected_grey", colors=c((1, 2), GREY), **base)
F("_draft/x3_C_mesh2_brown", colors=c((1,), BROWN), heads=c((1,), BROWN), **base)
F("_draft/x3_D_mesh2_grey_both", colors=c((1,), GREY), heads=c((1,), GREY), **base)
