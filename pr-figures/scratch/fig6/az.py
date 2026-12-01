import sys
sys.path.insert(0, "src")
import fig6, figkit as FK
from fig6 import pin_in_place, K
azs = [60, 130, 160, 230]
pw, ph = int(1180 * K), int(1060 * K)
f = FK.Fig(pw * len(azs), ph * 2)
for k, az in enumerate(azs):
    pin_in_place(f, k * pw, 0, pw, ph, None, pin_name="P5", az=az, filtered=True, rng=(-45.0, 45.0), dead=5.0)
    pin_in_place(f, k * pw, ph, pw, ph, (22.0, 58.0), pin_name="P5", az=az, filtered=True, rng=(-45.0, 45.0), dead=5.0)
    fig6._PV.clear()
f.save("_draft/w6_az", variants=False)
