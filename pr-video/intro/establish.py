"""Establishing move over one scan: pick the direction in which the scan has the most ground in front of
its sensor (away from the blind spot), render start / middle / end, and record the poses.

    python intro/establish.py [mesh index, default 0]
"""
import os, sys, json
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import scout, stills

if __name__ == "__main__":
    mesh = int(sys.argv[1]) if len(sys.argv) > 1 else 0
    S = scout.scene()
    it = {i.i: i for i in S.items}[mesh]
    g = S.grid(scout.RES)
    eye = scout.sensor(S, it)
    ok = np.isfinite(g.dem(it))
    best = None
    print("direction (deg from east): first ground at (m), share of 2-14 m covered")
    for ang in range(0, 360, 15):
        d = np.array([np.cos(np.radians(ang)), np.sin(np.radians(ang))])
        r = np.arange(0.5, 14.01, 0.1)
        px = np.round(g.xy2px(eye[None, :2] + r[:, None] * d[None]) - 0.5).astype(int)
        inside = (px[:, 0] >= 0) & (px[:, 0] < g.n) & (px[:, 1] >= 0) & (px[:, 1] < g.n)
        v = np.zeros(len(r), bool)
        v[inside] = ok[px[inside, 1], px[inside, 0]]
        first = float(r[np.argmax(v)]) if v.any() else 99.0
        share = float(v[r >= 2].mean())
        print(f"  {ang:4d}: {first:5.1f}  {share:.2f}")
        score = share - 0.05 * first
        if best is None or score > best[0]:
            best = (score, ang, first, share)
    _, ang, first, share = best
    d = np.array([np.cos(np.radians(ang)), np.sin(np.radians(ang))])
    info = stills.establishing(S, mesh=mesh, toward=eye[:2] + 20 * d)
    info.update(direction_deg=ang, first_ground_m=first, covered_share=share)
    f = os.path.join(scout.OUT, "stills.json")
    all_ = json.load(open(f)) if os.path.exists(f) else {}
    all_["establishing"] = info
    json.dump(all_, open(f, "w"), indent=1)
    print(info)
