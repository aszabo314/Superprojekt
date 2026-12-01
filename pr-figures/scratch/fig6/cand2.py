import sys
sys.path.insert(0, "src")
import numpy as np
import fig6, figkit as FK
from fig6 import pin_in_place, K, pin_samples, PINS, GAIN
for p in PINS:
    if p["name"] in ("P5", "P3"):
        a = pin_samples(p)[1] * 1000 * GAIN
        print(p["name"], " ".join(f"<{t}: {100 * (a < t).mean():.0f}%" for t in (-3, -5, -8, -10, -20)), "|", " ".join(f">{t}: {100 * (a > t).mean():.0f}%" for t in (5, 10, 20, 30, 45)))
combos = [("P5", 60, 10, (26, 56)), ("P5", 45, 5, (20, 45)), ("P5", 36, 4, (16, 36)), ("P3", 45, 5, (20, 45))]
pw, ph = int(1180 * K), int(1060 * K)
f = FK.Fig(pw * len(combos), ph * 2)
for k, (n, r, dead, band) in enumerate(combos):
    fig6.RNG = (-float(r), float(r)); fig6.CK_M = dict(dead=dead / 1000, gamma=1.0)
    pin_in_place(f, k * pw, 0, pw, ph, None, pin_name=n); fig6._PV.clear()
    pin_in_place(f, k * pw, ph, pw, ph, band, pin_name=n, filtered=True); fig6._PV.clear()
f.save("_draft/z6_legend", variants=False)
