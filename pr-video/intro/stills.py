"""Stills for the intro scouting: per candidate one fixed perspective camera at a scan's sensor station
(both scans, each scan alone) and a wide still with the feature at the picture centre.
Everything as loaded, atlas colours as they are, no marks. establish.py renders the establishing move.

    python intro/stills.py 0 1 4          candidates by their index in out/intro_scout_work/candidates.json, in ranking order
"""
import os, sys, json
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import shotkit as K
import scout

OUT = os.path.join(K.OUT, "intro_scout")
Q = K.Q(1920, 1080, ss=2, K=1.0)


def save(img, name):
    f = os.path.join(OUT, name + ".png")
    Image.fromarray(K.to_u8(img)).save(f)
    print("saved", f, flush=True)


def real(S, pose, items, tex=8192):
    f = K.Frame(S, pose, Q)
    for it in items:
        f.surface(it, **{**scout.REAL, "tex_size": tex})
    return f.finish(shadow=0, edge=0)


def candidate(S, c, tag):
    by_i = {it.i: it for it in S.items}
    a, b = by_i[c["pair"][0]], by_i[c["pair"][1]]
    first = a if c["range_a"] <= c["range_b"] else b            # the camera stands at the nearer scan's sensor
    pose = scout.closeup_pose(S, c, first.i, width_m=max(1.6, 5 * c["lateral"]))
    save(real(S, pose, [a, b], 16384), f"{tag}_both_mesh{a.i + 1}_mesh{b.i + 1}")
    save(real(S, pose, [a], 16384), f"{tag}_mesh{a.i + 1}_only")
    save(real(S, pose, [b], 16384), f"{tag}_mesh{b.i + 1}_only")
    mid = (np.array(c["pa"]) + np.array(c["pb"])) / 2
    wide = K.Pose(mid, pose.az, 38.0, dist=52.0, fov=30.0)      # same side as the close-up, raised; feature at the centre
    save(real(S, wide, S.items, 4096), f"{tag}_wide_all_four")
    return dict(tag=tag, pair=[a.i + 1, b.i + 1], camera_at_sensor_of=first.i + 1, closeup=repr(pose), wide=repr(wide),
                eye_local=[round(float(x), 3) for x in scout.sensor(S, first)], eye_world=[round(float(x), 3) for x in first.M.sensor],
                feature_world=[round(float(x), 3) for x in S.world((np.array(c["pa"]) + np.array(c["pb"])) / 2)],
                feature_in_first=[round(float(x), 3) for x in (c["pa"] if first is a else c["pb"])],
                feature_in_second=[round(float(x), 3) for x in (c["pb"] if first is a else c["pa"])],
                offset_lateral_m=round(c["lateral"], 3), offset_vertical_m=round(c["dz"], 3), distance_m=round(min(c["range_a"], c["range_b"]), 2),
                height_m=[round(c["ha"], 3), round(c["hb"], 3)], width_m=round(c["dia"], 2), ground_roughness_m=round(c["rough"], 3),
                coverage=round(c["cover"], 2), to_border_m=round(c["border"], 2),
                texels_per_m=[round(c["loc_a"]["tpm"]), round(c["loc_b"]["tpm"])], edge_m=[round(c["loc_a"]["edge"], 3), round(c["loc_b"]["edge"], 3)],
                streak_share=[round(c["loc_a"]["streak"], 2), round(c["loc_b"]["streak"], 2)])


def establishing(S, mesh=0, toward=None, seconds=14.0):
    """a slow rise from the scan's sensor station to an oblique view of the whole scan"""
    it = {i.i: i for i in S.items}[mesh]
    eye = scout.sensor(S, it)
    g = S.grid(scout.RES)
    lo, hi = S.bounds([it])
    centre = (lo + hi) / 2
    toward = np.asarray(toward if toward is not None else centre[:2], float)
    d = (toward - eye[:2]) / np.linalg.norm(toward - eye[:2])
    look_xy = eye[:2] + 9.0 * d                                  # the ground 9 m ahead: past the blind spot at the scanner's feet
    start = K.look(eye, g.on(it, look_xy), fov=30.0)
    end = S.frame(az=start.az + 28.0, el=40.0, items=[it], fov=30.0, margin=0.05)
    path = K.Path(start).to(end, seconds)
    for name, t in (("1_start", 0.0), ("2_middle", seconds / 2), ("3_end", seconds)):
        save(real(S, path.at(t), [it], 8192), f"establishing_mesh{mesh + 1}_{name}")
    return dict(mesh=mesh + 1, seconds=seconds, start=repr(start), middle=repr(path.at(seconds / 2)), end=repr(end))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    S = scout.scene()
    cands = json.load(open(os.path.join(scout.OUT, "candidates.json")))
    picks = [int(a) for a in sys.argv[1:] if a.lstrip("-").isdigit()]
    f = os.path.join(scout.OUT, "stills.json")
    info = json.load(open(f)) if os.path.exists(f) else {}
    info["candidates"] = [candidate(S, cands[k], f"c{n + 1}") for n, k in enumerate(picks)]
    json.dump(info, open(f, "w"), indent=1)
