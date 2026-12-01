"""Figure 1 — mesh ensemble example: several scans covering one terrain."""
import sys, time, numpy as np
from scipy import ndimage as ndi
import meshio, render as R, style as St, figkit as FK
from scene import apply, hex2rgb, RES
from views import AZ, EL
from overview import S, COL, ZEX, ZS, terrain_block, to_screen, outline_point, outline_ring, fit_ortho, footprint_sdf, aa_band, px_scale

Q = "--quick" in sys.argv
K = 0.6 if Q else 1.0           # resolution factor for drafts


def page_with_shadow(img, full, ss, dy=16, blur=22, strength=0.30):
    sh = St.drop_shadow(full, ss, dx=0, dy=dy, blur=blur, strength=strength)
    page = np.ones_like(img) * (1 - sh)[..., None]
    page[full] = img[full]
    return page


_RINGS = {}


def ring(i):
    if i not in _RINGS:
        _RINGS[i] = outline_ring(i, 360)
    return _RINGS[i]


def place_chip(f, cam, i, sdir, off, text=None, lift=0.0, size=46):
    """identity chip for mesh i, attached to the outline point that is most extreme along screen direction sdir"""
    s2 = cam.screen(ring(i) * ZS + [0, 0, lift * ZEX])[0]
    tgt = s2[np.argmax(s2 @ np.asarray(sdir, float))]
    x, y = tgt[0] + off[0] * f.W, tgt[1] + off[1] * f.H
    ha = "left" if off[0] > 0.01 else "right" if off[0] < -0.01 else "center"
    lab, sz = text or f"Mesh {i + 1}", size * K
    w, hh = FK.chip_size(f, lab, sz)
    xl = x if ha == "left" else x - w if ha == "right" else x - w / 2
    m = 0.012 * f.W
    xl = float(np.clip(xl, m, f.W - w - m))
    y = float(np.clip(y, m + hh / 2, f.H - m - hh / 2))
    x0, y0, w, h = FK.chip(f, xl, y, lab, COL[i], size=sz, ha="left")
    edge = (x0 + w if tgt[0] > x0 + w else x0 if tgt[0] < x0 else x0 + w / 2, y0 + h if tgt[1] > y0 + h else y0 if tgt[1] < y0 else y0 + h / 2)
    f.leader(edge, tgt, color=COL[i], lw=4 * K, dot=9 * K)


# ───────── 1a: all scans in place on the terrain block ─────────
def fig1a(name, az, el, labels, W=2400, H=1500, ss=2, margin=0.115):
    W, H = int(W * K), int(H * K)
    z, m = S.union()
    pts = np.argwhere(m)[::300, ::-1] + 0.5
    xy = S.px2xy(pts)
    P = np.column_stack([xy, S.sample(np.where(m, z, 0), xy, cval=0.0)])
    P = np.concatenate([P, P * [1, 1, 0] + [0, 0, float(np.nanmin(z)) - 0.6]]) * ZS
    cam = R.Camera.fit(W, H, P, az, el, fov=30, margin=margin, ss=ss)
    img, L, Pp, full = terrain_block(cam)
    f = FK.Fig(W, H)
    f.image(R.down(page_with_shadow(img, full, ss), ss))
    for i, (sdir, off) in labels.items():
        place_chip(f, cam, i, sdir, off)
    f.save(name)


# ───────── 1b: exploded stack — the real scans lifted off the terrain they cover ─────────
def draw_dashed(img, a, b, color, ss, width=2.6, dash=(16, 12)):
    """rasterize a dashed straight line into an ss-res image (so later layers can occlude it)"""
    a, b = np.asarray(a, float) * ss, np.asarray(b, float) * ss
    n = int(np.linalg.norm(b - a))
    t = np.arange(n)
    on = (t % ((dash[0] + dash[1]) * ss)) < dash[0] * ss
    pts = a[None] + (b - a)[None] * (t / max(1, n))[:, None]
    w = int(np.ceil(width * ss / 2))
    for dx in range(-w, w + 1):
        x = np.clip((pts[on, 0] + dx).astype(int), 0, img.shape[1] - 1)
        y = np.clip(pts[on, 1].astype(int), 0, img.shape[0] - 1)
        img[y, x] = color


def fig1b(name, az=-58, el=24, W=2000, H=2500, ss=2, lifts=(8.0, 16.5, 16.5, 25.0), textured=True, labels=None):
    W, H = int(W * K), int(H * K)
    z, m = S.union()
    pts = [np.column_stack([S.px2xy(np.argwhere(m)[::400, ::-1] + 0.5), np.zeros(len(np.argwhere(m)[::400]))]) + [0, 0, -3]]
    for i in range(S.n):
        pts.append(apply(S.T[i], S.V[i][::50]) * ZS + [0, 0, lifts[i] * ZEX])
    cam = fit_ortho(W, H, az, el, np.concatenate(pts), margin=0.10, ss=ss)
    img, L0, P0, full = terrain_block(cam, glow=0.22, outline=3.2)
    page = page_with_shadow(img, full, ss, dy=14, blur=20, strength=0.26)
    rings = {i: ring(i) for i in range(S.n)}
    ends = []
    for i in range(S.n):                                   # connectors at the screen-space extremes of each sheet
        top = cam.screen(rings[i] * ZS + [0, 0, lifts[i] * ZEX])[0]
        bot = to_screen(cam, rings[i])
        for k in (np.argmin(top[:, 0]), np.argmax(top[:, 0])):
            draw_dashed(page, bot[k], top[k], hex2rgb(COL[i]), ss)
            ends.append((i, bot[k]))
    for i in np.argsort(lifts):
        V = apply(S.T[i], S.V[i]) * ZS + [0, 0, lifts[i] * ZEX]
        L = R.rasterize(cam, V, S.F[i])
        vn = S.N[i] / ZS
        vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-12)
        Np = St.pix_normals(L, vn)
        g = St.clay(L, Np, cam, lo=0.62, hi=1.0, ao_m=(0.2, 0.9), ao_k=(0.28, 0.28))
        if textured:
            t = meshio.sample_tex(meshio.texture(S.M[i], 4096), L.attr(S.M[i].VT, S.M[i].FT))
            g = np.clip(g * St.tex_norm(t, L.mask, lo=0.70, hi=1.08), 0, 1)
        sh = St.drop_shadow(L.mask, ss, dx=0, dy=24, blur=18, strength=0.15)
        page *= (1 - sh)[..., None]
        Pw = L.attr(V / ZS - [0, 0, lifts[i]])
        sd = np.where(L.mask, S.sample(footprint_sdf(i), Pw[..., :2], cval=-9.0), -9.0) - 0.16
        ins = L.mask & (sd > -0.16)
        rgb = np.repeat(g[..., None], 3, 2)
        sil = St.silhouette(L, rel=0.004, width_px=1.0)
        rgb *= (1 - 0.3 * np.clip(sil, 0, 1))[..., None]
        R.over(rgb, hex2rgb(COL[i]), 0.26 * np.exp(-np.clip(sd, 0, None) / 0.55) * (sd > 0))
        d = sd / px_scale(sd, L.mask)
        R.over(rgb, (1, 1, 1), 0.85 * aa_band(d, 6.5 * ss))
        R.over(rgb, hex2rgb(COL[i]), aa_band(d, 3.6 * ss))
        page[ins] = rgb[ins]
    f = FK.Fig(W, H)
    f.image(R.down(page, ss))
    for i, b in ends:
        f.circle(b, 11 * K, fc=COL[i], ec="white", lw=2.5 * K, z=4)
    if labels:
        for i, (sdir, off) in labels["chips"].items():
            place_chip(f, cam, i, sdir, off, lift=lifts[i])
        if "terrain" in labels:
            ang, dx, dy = labels["terrain"]
            tgt = to_screen(cam, outline_point(0, ang, inset=2.5))[0]
            f.label((tgt[0] + dx * W, tgt[1] + dy * H), tgt, "terrain", size=46 * K, ha="left", color="#475569", weight="semibold")
    f.save(name)


if __name__ == "__main__":
    which = [a for a in sys.argv[1:] if not a.startswith("--")] or ["a", "b", "f"]
    out = "_draft" if Q else "fig1"
    t = time.time()
    if "a" in which:
        fig1a(f"{out}/fig1a_study_block_v1", -62, 36,
              {0: ((0.75, 0.65), (0.06, 0.07)), 1: ((0.6, -0.8), (0.05, -0.08)), 2: ((-0.85, -0.5), (-0.03, -0.10)), 3: ((-0.15, -1), (-0.05, -0.11))})
        fig1a(f"{out}/fig1a_study_block_v2", -128, 34,
              {0: ((0.85, 0.5), (0.05, 0.08)), 1: ((-0.2, -1), (-0.07, -0.09)), 2: ((-0.9, 0.3), (-0.02, 0.12)), 3: ((0.5, -0.85), (0.06, -0.08))})
    if "f" in which:                                   # round 5: the chosen view, terrain filling the frame
        fig1a(f"{'_draft' if Q else 'final'}/fig1_mesh_ensemble", AZ, EL,
              {0: ((0.75, 0.65), (0.05, 0.08)), 1: ((0.8, -0.6), (0.04, -0.09)), 2: ((-0.85, -0.5), (-0.03, -0.10)), 3: ((-1, -0.75), (-0.03, -0.155))},
              W=2300, H=1600, margin=0.07)
    if "b" in which:
        fig1b(f"{out}/fig1b_study_exploded_textured", labels=dict(
            chips={0: ((-0.9, 0.35), (-0.01, 0.07)), 1: ((0.2, 1), (0.0, 0.055)), 2: ((-0.9, -0.3), (-0.02, -0.07)), 3: ((0.9, 0.4), (0.03, 0.06))},
            terrain=(-70, 0.10, 0.07)))
        fig1b(f"{out}/fig1b_study_exploded_clay", textured=False, labels=dict(
            chips={0: ((-0.9, 0.35), (-0.01, 0.07)), 1: ((0.2, 1), (0.0, 0.055)), 2: ((-0.9, -0.3), (-0.02, -0.07)), 3: ((0.9, 0.4), (0.03, 0.06))},
            terrain=(-70, 0.10, 0.07)))
    print(f"{time.time() - t:.1f}s")
