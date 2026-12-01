"""Scouting for the intro: compact features that two unregistered study scans show at different places.

Works on the four scans exactly as loaded. A feature is a local bump (a rock) found independently in the
elevation grid of each scan of a pair; the scans' ICP registration is used only to know which bump in
scan B is the same rock as a bump in scan A. Writes out/intro_scout_work/candidates.json and, with
--review, a quick close-up of the best ones for choosing by eye.

    python intro/scout.py            table of candidates
    python intro/scout.py --review   + review renders of the top 12
"""
import os, sys, json
import numpy as np
from scipy import ndimage as ndi
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import shotkit as K
from shotkit import R

OUT = os.path.join(K.OUT, "intro_scout_work")
RES = 0.02


def scene():
    S = K.Scene("study", registered=True)       # loads the ICP transforms ...
    S.pose(registered=False)                    # ... but every scan stays exactly as loaded
    return S


def sensor(S, it):
    """the scan's sensor station (its OBJ origin) in scene coordinates"""
    return it.M.sensor - S.origin


def highpass(g, it, sig=0.45):
    d = g.dem(it)
    ok = np.isfinite(d)
    b, _ = R.nblur(np.where(ok, d, 0), ok, sig / g.res)
    return np.where(ok, d - b, 0).astype(np.float32)


def face_stats(it):
    """per face: centre xy, longest edge (m), texels per metre"""
    from PIL import Image
    Image.MAX_IMAGE_PIXELS = None
    V, F = it.V0, it.F
    e = V[F]
    ed = np.stack([np.linalg.norm(e[:, 1] - e[:, 0], axis=1), np.linalg.norm(e[:, 2] - e[:, 1], axis=1), np.linalg.norm(e[:, 0] - e[:, 2], axis=1)], 1)
    area = 0.5 * np.linalg.norm(np.cross(e[:, 1] - e[:, 0], e[:, 2] - e[:, 0]), axis=1)
    t = it.M.VT[it.M.FT]
    uva = 0.5 * np.abs((t[:, 1, 0] - t[:, 0, 0]) * (t[:, 2, 1] - t[:, 0, 1]) - (t[:, 1, 1] - t[:, 0, 1]) * (t[:, 2, 0] - t[:, 0, 0]))
    aw, ah = Image.open(it.M.atlas).size
    tpm = np.sqrt(uva * aw * ah / np.maximum(area, 1e-12))
    c = e.mean(1)
    # a streak: a long thin triangle (stretched across a gap the scanner could not see into)
    thin = ed.max(1) / np.maximum(2 * area / ed.max(1), 1e-9)
    return dict(tree=cKDTree(c[:, :2]), longest=ed.max(1), tpm=tpm, thin=thin, area=area)


def find(S, verbose=True):
    g = S.grid(RES)
    its = S.items
    fs = {it.i: face_stats(it) for it in its}
    HP = {sig: {it.i: highpass(g, it, sig) for it in its} for sig in (0.25, 0.45)}
    HS = {sig: {i: R.gblur(h, 1.5 if sig < 0.3 else 2) for i, h in HP[sig].items()} for sig in HP}
    sdf = {it.i: g.sdf(it, smooth_m=0.08) for it in its}
    cands = []
    yy, xx = np.mgrid[0:g.n, 0:g.n]
    for sig, ia, ib in [(sg, i, j) for sg in HP for i in range(len(its)) for j in range(i + 1, len(its))]:
        hp, hs = HP[sig], HS[sig]
        if True:
            a, b = its[ia], its[ib]
            both = np.isfinite(g.dem(a)) & np.isfinite(g.dem(b))
            if both.sum() * RES * RES < 3.0:
                continue
            A2B = np.linalg.inv(b.T) @ a.T                         # a rock at p in scan A lies at A2B p in scan B
            h = np.where(both, hs[a.i], 0)
            mx = ndi.maximum_filter(h, size=int(1.1 * sig / RES))
            ys, xs = np.where((h == mx) & (h > 0.035))
            for y, x in zip(ys, xs):
                xy_a = g.px2xy(np.array([[x + 0.5, y + 0.5]]))[0]
                za = float(g.dem(a)[y, x])
                pa = np.array([xy_a[0], xy_a[1], za])
                pred = K.apply(A2B, pa[None])[0]
                q = np.round(g.xy2px(pred[None, :2])[0] - 0.5).astype(int)
                w = int(0.14 / RES)
                if not (w <= q[0] < g.n - w and w <= q[1] < g.n - w):
                    continue
                win = hs[b.i][q[1] - w:q[1] + w + 1, q[0] - w:q[0] + w + 1]
                iy, ix = np.unravel_index(np.argmax(win), win.shape)
                by, bx = q[1] - w + iy, q[0] - w + ix
                if not np.isfinite(g.dem(b)[by, bx]) or win.max() < 0.03:
                    continue
                xy_b = g.px2xy(np.array([[bx + 0.5, by + 0.5]]))[0]
                pb = np.array([xy_b[0], xy_b[1], float(g.dem(b)[by, bx])])
                d = pb - pa
                # the bump's own footprint in A
                r = int(0.7 / RES)
                sl = (slice(max(0, y - r), y + r + 1), slice(max(0, x - r), x + r + 1))
                lab, _ = ndi.label(hs[a.i][sl] > 0.4 * h[y, x])
                me = lab == lab[min(r, y), min(r, x)]
                dia = 2 * np.sqrt(me.sum() * RES * RES / np.pi)

                def around(i, p, r0, r1):
                    c = g.xy2px(p[None, :2])[0]
                    rr = np.hypot(xx - c[0], yy - c[1]) * RES
                    return (rr >= r0) & (rr < r1)

                ring_a, ring_b = around(a.i, pa, 0.45, 1.3), around(b.i, pb, 0.45, 1.3)
                disk_a, disk_b = around(a.i, pa, 0, 1.3), around(b.i, pb, 0, 1.3)
                rough = max(float(np.std(hp[a.i][ring_a])), float(np.std(hp[b.i][ring_b])))
                cover = min(float(np.isfinite(g.dem(a)[disk_a]).mean()), float(np.isfinite(g.dem(b)[disk_b]).mean()))
                # is each scan's copy of the rock on top of the other scan there, or buried under it?
                top_a = za - float(g.dem(b)[y, x]) if np.isfinite(g.dem(b)[y, x]) else np.nan
                top_b = pb[2] - float(g.dem(a)[by, bx]) if np.isfinite(g.dem(a)[by, bx]) else np.nan
                loc = {}
                for i, p in ((a.i, pa), (b.i, pb)):
                    idx = fs[i]["tree"].query_ball_point(p[:2], 0.6)
                    w8 = fs[i]["area"][idx]
                    loc[i] = dict(edge=float(np.median(fs[i]["longest"][idx])), edge95=float(np.percentile(fs[i]["longest"][idx], 95)),
                                  tpm=float(np.median(fs[i]["tpm"][idx])),
                                  streak=float(w8[fs[i]["thin"][idx] > 12].sum() / max(1e-9, w8.sum())), faces=len(idx))
                sa, sb = sensor(S, a), sensor(S, b)
                cands.append(dict(
                    sig=sig, pair=[a.i, b.i], pa=pa.tolist(), pb=pb.tolist(), lateral=float(np.hypot(d[0], d[1])), dz=float(d[2]),
                    ha=float(h[y, x]), hb=float(win.max()), dia=float(dia), rough=rough, cover=cover,
                    border=float(min(sdf[a.i][y, x], sdf[b.i][by, bx])), top_a=float(top_a), top_b=float(top_b),
                    range_a=float(np.linalg.norm(pa - sa)), range_b=float(np.linalg.norm(pb - sb)),
                    loc_a=loc[a.i], loc_b=loc[b.i]))
    for c in cands:
        la, lb = c["loc_a"], c["loc_b"]
        tops = min(c["top_a"], c["top_b"]) if np.isfinite(c["top_a"] + c["top_b"]) else -1.0
        seen = float(np.clip(tops / 0.04, 0, 1))                                 # both copies stand above the other scan
        sep = c["lateral"] / max(0.08, c["dia"])                                 # how many feature widths apart
        plain = 1 / (1 + c["rough"] / 0.02)
        clean = 1 / (1 + 5 * max(la["streak"], lb["streak"]))
        near = 1 / (1 + min(c["range_a"], c["range_b"]) / 8)
        c["sep"], c["seen"] = float(sep), seen
        c["ok"] = bool(c["cover"] > 0.97 and c["border"] > 0.6 and seen > 0.3 and c["lateral"] > 0.08 and min(c["ha"], c["hb"]) > 0.04)
        c["score"] = float(min(sep, 2.0) * seen * plain * clean * near * min(1.0, min(c["ha"], c["hb"]) / 0.08))
    cands.sort(key=lambda c: -c["score"])
    kept = []
    for c in cands:                                                              # one entry per feature and pair
        if not any(k["pair"] == c["pair"] and np.hypot(k["pa"][0] - c["pa"][0], k["pa"][1] - c["pa"][1]) < 0.25 for k in kept):
            kept.append(c)
    cands = kept
    cands.sort(key=lambda c: (-c["ok"], -c["score"]))
    if verbose:
        print("sensors:", {it.i + 1: np.round(sensor(S, it), 2).tolist() for it in its})
        print(" #  pair  ok score   sep  lateral   dz    ha    hb   dia  rough cover border top_a top_b  rngA rngB  edgeA edgeB strkA strkB tpmA tpmB   pa")
        for k, c in enumerate(cands[:40]):
            la, lb = c["loc_a"], c["loc_b"]
            print(f"{k:2d}  {c['pair'][0] + 1}-{c['pair'][1] + 1}  {int(c['ok'])}  {c['score']:.2f}  {c['sep']:.2f}  {c['lateral']:6.2f} {c['dz']:+5.2f}  {c['ha']:.2f}  {c['hb']:.2f}  "
                  f"{c['dia']:.2f}  {c['rough']:.3f} {c['cover']:.2f}  {c['border']:5.1f}  {c['top_a']:+.2f} {c['top_b']:+.2f}  {c['range_a']:4.1f} {c['range_b']:4.1f}  "
                  f"{la['edge']:.3f} {lb['edge']:.3f} {la['streak']:.2f}  {lb['streak']:.2f}  {la['tpm']:4.0f} {lb['tpm']:4.0f}   "
                  f"({c['pa'][0]:.2f}, {c['pa'][1]:.2f}, {c['pa'][2]:.2f})")
        print(len(cands), "matched bumps;", sum(c["ok"] for c in cands), "pass the hard criteria")
    return cands


def closeup_pose(S, c, first, width_m=None, fov_cap=38.0):
    """ONE fixed perspective camera for a candidate: at the sensor station of scan `first`, looking at the
    middle between the feature's two positions, framed about `width_m` metres wide"""
    it = S[S.items.index(next(i for i in S.items if i.i == first))]
    eye = sensor(S, it)
    tgt = (np.array(c["pa"]) + np.array(c["pb"])) / 2
    dist = float(np.linalg.norm(eye - tgt))
    width_m = width_m or max(2.2, 4.5 * c["lateral"])
    fov = min(fov_cap, 2 * np.degrees(np.arctan(width_m / (16 / 9) / 2 / dist)))
    return K.look(eye, tgt, fov=fov)


REAL = dict(look="texture", levels=(0, 255), tex_range=(0.0, 1.0), shading=0.0, sil=0.0, tex_size=8192)   # the atlas as it is


def still(S, pose, q, items):
    f = K.Frame(S, pose, q)
    for it in items:
        f.surface(it, **REAL)
    return f.finish(shadow=0, edge=0)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    S = scene()
    cands = find(S)
    json.dump(cands, open(os.path.join(OUT, "candidates.json"), "w"), indent=1)
    if "--review" in sys.argv:
        from PIL import Image
        q = K.Q(960, 540, ss=2, K=0.5)
        for f in __import__("glob").glob(os.path.join(OUT, "review_*.png")):
            os.remove(f)
        for k, c in enumerate(cands[:14]):
            a, b = c["pair"]
            first = a if c["range_a"] <= c["range_b"] else b
            pose = closeup_pose(S, c, first, width_m=max(1.6, 5 * c["lateral"]))
            ia, ib = next(i for i in S.items if i.i == a), next(i for i in S.items if i.i == b)
            tiles = [still(S, pose, q, [ia, ib]), still(S, pose, q, [ia]), still(S, pose, q, [ib])]
            row = np.concatenate(tiles, 1)
            Image.fromarray(K.to_u8(row)).save(os.path.join(OUT, f"review_{k:02d}_pair{a + 1}{b + 1}_from{first + 1}.png"))
            print("review", k, pose, flush=True)
