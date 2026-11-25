"""Auto-placed example pins: rock features inside pair overlaps, with a correspondence point per mesh.
Pin geometry mirrors the app's ScanPin: centre + radius + PointA (ref mesh) + PointB (moving mesh, own frame)."""
import os, json, numpy as np
from scipy import ndimage as ndi
import meshio, render as R
from scene import Scene, apply, RES

RADIUS = 0.6


def highpass(d, sig=0.45):
    ok = np.isfinite(d)
    b, _ = R.nblur(np.where(ok, d, 0), ok, sig / RES)
    return np.where(ok, d - b, 0)


def find_pins(S, a, b, n, radius=RADIUS, min_sep=3.0, seed=0, thr=0.05):
    da, db = S.dem(a, True), S.dem(b, True)
    both = np.isfinite(da) & np.isfinite(db)
    inner = ndi.binary_erosion(both, iterations=int(radius * 1.15 / RES))
    ha, hb = R.gblur(highpass(da), 2), R.gblur(highpass(db), 2)
    feat = np.minimum(ha, hb)                         # a rock both scans agree on
    feat = np.where(inner, feat, 0)
    mx = ndi.maximum_filter(feat, size=int(0.6 / RES))
    ys, xs = np.where((feat == mx) & (feat > thr))
    cand = np.stack([xs, ys], 1)
    strength = feat[ys, xs]
    xy = S.px2xy(cand + 0.5)
    chosen = [int(np.argmax(strength))]
    while len(chosen) < n and len(chosen) < len(cand):
        dmin = np.min(np.linalg.norm(xy[:, None] - xy[chosen][None], axis=2), 1)
        score = np.minimum(dmin, 9.0) * (0.3 + strength / strength.max())
        score[dmin < min_sep] = -1
        k = int(np.argmax(score))
        if score[k] < 0:
            break
        chosen.append(k)
    pins = []
    Tinv = np.linalg.inv(S.T[b])
    hb_raw = R.gblur(highpass(S.dem(b, False)), 2)
    for k in chosen:
        top = xy[k]
        za = float(S.height(a, top[None], True)[0])
        pa = np.array([top[0], top[1], za])                         # point A on mesh a
        # point B: the same rock in the moving mesh's OWN as-loaded frame
        guess = apply(Tinv, pa[None])[0]
        gp = np.round(S.xy2px(guess[None, :2])[0]).astype(int)
        w = int(0.14 / RES)
        win = hb_raw[gp[1] - w:gp[1] + w + 1, gp[0] - w:gp[0] + w + 1]
        iy, ix = np.unravel_index(np.argmax(win), win.shape)
        bxy = S.px2xy(np.array([[gp[0] - w + ix + 0.5, gp[1] - w + iy + 0.5]]))[0]
        pb = np.array([bxy[0], bxy[1], float(S.height(b, bxy[None], False)[0])])
        # centre: a little off the rock so the flag does not sit on the correspondence marks
        cxy = top + 0.40 * radius * np.array([0.94, -0.34])
        c = np.array([cxy[0], cxy[1], float(S.height(a, cxy[None], True)[0])])
        pins.append(dict(pair=[a, b], centre=c.tolist(), radius=radius, pointA=pa.tolist(), pointB=pb.tolist(),
                         strength=float(strength[k])))
    return pins


def load(S):
    f = os.path.join(meshio.CACHE, "study_pins.json")
    if os.path.exists(f):
        return json.load(open(f))
    pins = find_pins(S, 0, 3, 5) + find_pins(S, 0, 1, 3, min_sep=2.0, thr=0.015) + find_pins(S, 0, 2, 4, min_sep=4.0)
    for i, p in enumerate(pins):
        p["name"] = f"P{i + 1}"
    json.dump(pins, open(f, "w"), indent=1)
    return pins


if __name__ == "__main__":
    from PIL import Image, ImageDraw
    S = Scene()
    f = os.path.join(meshio.CACHE, "study_pins.json")
    if os.path.exists(f):
        os.remove(f)
    pins = load(S)
    z, m = S.union()
    gy, gx = np.gradient(np.where(m, z, 0), RES)
    n = np.stack([-gx, gy, np.ones_like(gx)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True)
    hs = np.where(m, np.clip(0.2 + 0.8 * (n @ R.norm([-0.5, 0.5, 0.7])) / 0.82, 0, 1), 1)
    im = Image.fromarray(R.to_u8(np.repeat(hs[..., None], 3, 2)))
    dr = ImageDraw.Draw(im)
    for p in pins:
        c = S.xy2px(np.array(p["centre"][:2])[None])[0]; r = p["radius"] / RES
        col = [(230, 159, 0), (0, 158, 115), (213, 94, 0), (204, 121, 167)][p["pair"][1]]
        dr.ellipse([c[0] - r, c[1] - r, c[0] + r, c[1] + r], outline=col, width=5)
        a = S.xy2px(np.array(p["pointA"][:2])[None])[0]
        dr.line([a[0] - 12, a[1], a[0] + 12, a[1]], fill=(0, 0, 0), width=3); dr.line([a[0], a[1] - 12, a[0], a[1] + 12], fill=(0, 0, 0), width=3)
        dr.text((c[0] + r, c[1] - r), p["name"], fill=(0, 0, 0))
        tb = apply(S.T[p["pair"][1]], np.array(p["pointB"])[None])[0]
        print(p["name"], "pair", [q + 1 for q in p["pair"]], "centre", np.round(p["centre"], 2), "strength %.2f" % p["strength"],
              "A-B as loaded %.0f mm, after reg %.0f mm" % (np.linalg.norm(np.array(p["pointA"]) - p["pointB"]) * 1000, np.linalg.norm(np.array(p["pointA"]) - tb) * 1000))
    im.resize((1200, 1200), Image.LANCZOS).save(f"{meshio.OUT}/_draft/pins_map.png")
