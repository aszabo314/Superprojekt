import sys
sys.path.insert(0, "src")
import numpy as np
import fig6, figkit as FK
from fig6 import pin_in_place, BRUSH_MM, K
names = sys.argv[1].split(",")
pw, ph = int(1180 * K), int(1060 * K)
f = FK.Fig(pw * len(names), ph * 2)
for k, n in enumerate(names):
    pin_in_place(f, k * pw, 0, pw, ph, None, pin_name=n)
    fig6._PV.clear()
    pin_in_place(f, k * pw, ph, pw, ph, BRUSH_MM, pin_name=n, filtered=True)
    fig6._PV.clear()
f.save("_draft/z6_candidates", variants=False)
