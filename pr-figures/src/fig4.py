"""Figure 4 — pair workspace: the overlap rendered solid ("isolated"), everything else as ghost
(identity tint, elevation isolines, silhouette contours, footprint border). Variants paint the
signed deviation of the moving mesh on the overlap."""
import sys, time, numpy as np
from scipy import ndimage as ndi
import meshio, render as R, style as St, figkit as FK, glyphs as G, pins as PN, fill as FILL
from scene import Scene, apply, hex2rgb, PAL, GOLD, GOLD_DARK, RES, INK
from views import AZ, EL

Q = "--quick" in sys.argv
K = 0.6 if Q else 1.0
S = Scene()
PINS = [p for p in PN.load(S) if tuple(p["pair"]) == (0, 3)]
REF, MOV = 0, 3
COL = {REF: GOLD, MOV: PAL[3]}
DARK = {REF: "#8a5a00", MOV: "#8f3d68"}
ZEX = 1.3
ZS = np.array([1, 1, ZEX])


def band(sd, mask, w):
    gy, gx = np.gradient(sd)
    g = np.where(mask, np.sqrt(gx * gx + gy * gy), 0) + 1e-9
    return np.clip(w * 0.5 + 0.5 - np.abs(sd / g), 0, 1) * mask


def diff_field(registered=True, smooth=2.5, fill=False):
    """signed vertical deviation MOV - REF on the DEM grid (m); NaN where either is missing.
    fill: mesh 1's gap carries a stand-in deviation (see fill.py)"""
    d = S.dem(MOV, registered) - S.dem(REF, True)
    ok = np.isfinite(d)
    b, _ = R.nblur(np.where(ok, d, 0), ok, smooth)
    d = np.where(ok, b, np.nan).astype(np.float32)
    return FILL.diff(S, d, registered) if fill else d


def ref_sdf(fill=False):
    return FILL.sdf(S, REF) if fill else S.sdf(REF)


def diff_range(d, q=95):
    v = d[np.isfinite(d)]
    lo = -np.percentile(-v[v < 0], q) if (v < 0).any() else -0.001
    hi = np.percentile(v[v > 0], q) if (v > 0).any() else 0.001
    return float(lo), float(hi)


def pair_cam(W, H, az=-62, el=38, ss=2, frame_m=10.5, target=None, up=None, fill=False):
    sdf = {REF: ref_sdf(fill), MOV: S.sdf(MOV)}
    ys, xs = np.where((sdf[REF] > 0) & (sdf[MOV] > 0))
    c = S.px2xy(np.array([[xs.mean(), ys.mean()]]))[0] if target is None else np.asarray(target, float)
    zc = float(np.nanmedian(S.dem(REF, True)[ys[::50], xs[::50]]))
    return R.Camera.orbit(W, H, np.array([c[0], c[1], zc]) * ZS, frame_m / np.tan(np.radians(14)) , az, el, fov=28, ss=ss, up=up)


def frame_overlap(W, H, fx=0.5, fy=0.5, fill=True, **view):
    """view arguments whose target puts the middle of the solid overlap's screen box at (fx, fy) of the canvas"""
    m = (ref_sdf(fill) > 0.04) & (S.sdf(MOV) > 0.10)
    ys, xs = np.where(m)
    xy = S.px2xy(np.stack([xs[::97], ys[::97]], 1) + 0.5)
    P = np.column_stack([xy, np.nan_to_num(S.height(MOV, xy, True))]) * ZS
    tgt = np.array(view.get("target", (5.0, 0.6)), float)
    for _ in range(5):
        cam = pair_cam(W, H, fill=fill, **{**view, "target": tuple(tgt)})
        sc = cam.screen(P)[0]
        c = (sc.min(0) + sc.max(0)) / 2
        ppm = float(np.median(cam.px_per_m(P[::20])))
        r, u = cam.R[0][:2], cam.R[1][:2]
        tgt = tgt + (c[0] - fx * W) / ppm * r - (c[1] - fy * H) / ppm * u / (u @ u)
    return {**view, "target": tuple(tgt)}, (sc.min(0), sc.max(0))


def ground_z(i, xy, fill=False):
    z = S.height(i, xy, True)
    if fill:                                           # inside the closed gap the patch surface stands in
        zu, um = S.union()
        z = np.where(np.isfinite(z), z, S.sample(np.where(um, zu, 0), xy, cval=0.0))
    return np.nan_to_num(z)


def pair_view(W, H, az=-62, el=38, ss=2, mode="texture", registered=True, rng=None, frame_m=10.5, target=None,
              feather=0.25, ghost_a=(0.15, 0.20), iso=0.10, ghost=True, vignette=0.07, tex_lo=0.60, up=None,
              fill=False, diff_feather=-0.04, ckw=None, gain=1.0):
    """returns final-res rgb, camera, layers. fill: mesh 1's gap is closed (patch surface + stand-in deviation)"""
    sdf = {REF: ref_sdf(fill), MOV: S.sdf(MOV)}
    cam = pair_cam(W, H, az, el, ss, frame_m, target, up, fill)
    Hs, Ws = H * ss, W * ss
    page = np.ones((Hs, Ws, 3), np.float32)
    Ls = {}
    for i in (REF, MOV):
        V, F = (apply(S.T[i], S.V[i]) if (registered or i == REF) else S.V[i]), S.F[i]
        if fill and i == REF:
            V, F = FILL.mesh(S, REF)
        L = R.rasterize(cam, V * ZS, F)
        P = L.attr(V)
        own = np.where(L.mask, S.sample(sdf[i], P[..., :2], cval=-9.0), -9.0)
        oth = np.where(L.mask, S.sample(sdf[MOV if i == REF else REF], P[..., :2], cval=-9.0), -9.0)
        Ls[i] = dict(L=L, P=P, own=own, oth=oth, V=V)
    # ── ghosts: flat identity tint, never occluding ──
    if mode == "diff":
        feather = diff_feather
    solid = Ls[MOV]["L"].mask & (Ls[MOV]["oth"] > -feather) & (Ls[MOV]["own"] > 0.10)
    if ghost:
        for k, i in enumerate((REF, MOV)):
            L, P = Ls[i]["L"], Ls[i]["P"]
            gm = L.mask & (Ls[i]["own"] > 0.10) & ~((Ls[i]["oth"] > -feather) & (i == MOV))
            R.over(page, hex2rgb(COL[i]), ghost_a[k] * gm)
        for k, i in enumerate((REF, MOV)):
            L, P = Ls[i]["L"], Ls[i]["P"]
            gm = L.mask & (Ls[i]["own"] > 0.10) & ~((Ls[i]["oth"] > -feather) & (i == MOV))
            zs, _ = R.nblur(P[..., 2], L.mask, 2.0 * ss)
            ln = R.edge_lines(zs / iso, L.mask, width=1.0 * ss) * gm
            R.over(page, hex2rgb(DARK[i]), 0.50 * ln)
            sil = St.silhouette(L, rel=0.0045, width_px=1.0) * gm
            R.over(page, hex2rgb(DARK[i]), 0.85 * np.clip(sil, 0, 1))
        for i in (REF, MOV):                          # footprint borders
            L = Ls[i]["L"]
            sd = Ls[i]["own"] - 0.10
            R.over(page, (1, 1, 1), 0.8 * band(sd, L.mask, 7.5 * ss))
            R.over(page, hex2rgb(COL[i]), band(sd, L.mask, 4.2 * ss))
    # ── the solid overlap (moving mesh) ──
    L, P, V = Ls[MOV]["L"], Ls[MOV]["P"], Ls[MOV]["V"]
    vn = S.N[MOV] / ZS
    vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-12)
    N = St.pix_normals(L, vn)
    g = St.clay(L, N, cam, lo=0.0, hi=1.0, ao_m=(0.08, 0.5), ao_k=(0.35, 0.35))
    l = St.cam_light(cam)
    g = np.clip(g / ((1 - 0.35) * max(0.05, l[2]) + 0.35), 0, 1.25)
    if mode == "texture":
        t = meshio.sample_tex(meshio.texture(S.M[MOV], 8192), L.attr(S.M[MOV].VT, S.M[MOV].FT))
        tn = St.tex_norm(t, solid, lo=tex_lo, hi=1.04, p=(2, 99))
        rgb = np.repeat(np.clip(tn * (0.50 + 0.50 * g), 0, 1)[..., None], 3, 2)
    elif mode == "clay":
        rgb = np.repeat(np.clip(0.50 + 0.48 * g, 0, 1)[..., None], 3, 2)
    else:                                             # deviation map on the app's diverging ramp
        d = S.sample(diff_field(registered, fill=fill), P[..., :2], cval=np.nan) * gain
        lo, hi = rng
        col = St.diff_color(np.nan_to_num(d), lo, hi, **(ckw or {}))
        col[~np.isfinite(d)] = (0.80, 0.81, 0.83)
        rgb = col * (0.62 + 0.38 * np.clip(g, 0, 1.15))[..., None]
        step = St.nice_step((hi - lo) / 8)
        dl = R.edge_lines(np.nan_to_num(d) / step, solid & np.isfinite(d), width=0.9 * ss)
        dl *= (np.nan_to_num(d) > lo * 0.98) & (np.nan_to_num(d) < hi * 0.98)
        rgb *= (1 - 0.30 * dl)[..., None]
    sil = St.silhouette(L, rel=0.0045, width_px=1.0) * solid
    rgb *= (1 - 0.55 * np.clip(sil, 0, 1))[..., None]
    sh = St.drop_shadow(solid, ss, dx=0, dy=7, blur=10, strength=0.22)
    page *= (1 - sh * ~solid)[..., None]
    page[solid] = rgb[solid]
    edge = St.boundary(solid, 1.8, ss)
    page *= (1 - 0.85 * edge)[..., None]
    if vignette:                                      # ghosts fade out toward the frame instead of a hard crop
        yy, xx = np.mgrid[0:Hs, 0:Ws]
        d = np.minimum(np.minimum(xx, Ws - 1 - xx) / (vignette * Ws), np.minimum(yy, Hs - 1 - yy) / (vignette * Hs))
        a = np.clip(d, 0, 1) ** 1.5
        page = 1 - (1 - page) * np.where(solid, 1, a)[..., None]
    return R.down(page, ss), cam, Ls


def colorbar(f, x, y, w, h, lo, hi, K, title="deviation of mesh 4 vs. mesh 1 (mm)", ticks=None, ckw=None):
    """horizontal legend on the app's ramp: zero stays welded to the near-white centre"""
    n = 512
    v = np.linspace(lo, hi, n)
    f.image(np.repeat(St.diff_color(v, lo, hi, **(ckw or {}))[None], 8, 0), x, y, w, h, z=6, interp="bilinear")
    f.rect(x, y, w, h, fc="none", ec="#475569", lw=2 * K, z=6.1)
    step = St.nice_step((hi - lo) / 4)
    ticks = ticks or [t for t in np.arange(np.ceil(lo / step) * step, hi + 1e-9, step)]
    for t in ticks:
        tx = x + (t - lo) / (hi - lo) * w
        f.line([(tx, y + h), (tx, y + h + 12 * K)], color="#475569", lw=2.5 * K, z=6.2, cap="butt", layer="text")
        f.text(tx, y + h + 44 * K, f"{t * 1000:+.0f}" if abs(t) > 1e-9 else "0", size=38 * K, ha="center", weight="semibold", halo=0)
    f.text(x + w / 2, y - 36 * K, title, size=38 * K, ha="center", weight="semibold", halo=5 * K)


def add_pins(f, cam, K, names=True, s=1.5, off=(0, 0), hero=None, pole=1.25):
    for p in PINS:
        c = np.array(p["centre"])
        base = cam.screen(c[None] * ZS)[0][0] + off
        top = cam.screen((c + [0, 0, pole])[None] * ZS)[0][0] + off
        G.flag(f, base, top, name=p["name"] if names else None, s=s * K, size=36 * K)


def region_point(kind, near=None):
    """a world point well inside one of the three regions: 'solid' (overlap), 'mov' / 'ref' (ghost-only)"""
    a, b = S.sdf(REF), S.sdf(MOV)
    m = {"solid": (a > 0.8) & (b > 0.8), "mov": (b > 0.7) & (a < -0.7), "ref": (a > 1.5) & (b < -1.5)}[kind]
    d = ndi.distance_transform_edt(m)
    if near is not None:                               # prefer deep-inside points close to a wanted spot
        yy, xx = np.mgrid[0:S.npx, 0:S.npx]
        q = S.xy2px(np.array([near]))[0]
        d = d - 0.35 * np.hypot(xx - q[0], yy - q[1])
        d[~m] = -1e9
    iy, ix = np.unravel_index(np.argmax(d), d.shape)
    xy = S.px2xy(np.array([[ix + 0.5, iy + 0.5]]))[0]
    i = MOV if kind != "ref" else REF
    return np.array([xy[0], xy[1], float(np.nan_to_num(S.height(i, xy[None], True)[0]))])


def scr(cam, P, off=(0, 0)):
    return cam.screen(np.atleast_2d(P) * ZS)[0][0] + off


def chip_to(f, cam, K, i, target, lx, ly, off=(0, 0), text=None):
    tgt = scr(cam, target, off)
    lab = text or ("Mesh 1" if i == REF else "Mesh 4")
    x0, y0, w, h = FK.chip(f, lx * f.W, ly * f.H, lab, COL[i], size=42 * K)
    edge = (x0 + w if tgt[0] > x0 + w else x0 if tgt[0] < x0 else x0 + w / 2, y0 + h if tgt[1] > y0 + h else y0 if tgt[1] < y0 else y0 + h / 2)
    f.leader(edge, tgt, color=COL[i], lw=4 * K, dot=9 * K)


VIEW = dict(az=-62, el=38, frame_m=9.6, target=(5.0, 0.6))
LABELS1 = dict(solid=(0.56, 0.93), ghost=(0.04, 0.09), ref=(0.74, 0.86), mov=(0.74, 0.07))
LABELS2 = dict(solid=(0.56, 0.95), ghost=(0.03, 0.95), ref=(0.74, 0.60), mov=(0.03, 0.08))


def near_screen(cam, kind, fx, fy, W, H, min_d=None, fill=False):
    """a point well inside a region ('solid' overlap, 'mov'/'ref' ghost-only) whose projection is closest to
    the screen position (fx, fy) — keeps label leaders short in any view"""
    a, b = ref_sdf(fill), S.sdf(MOV)
    m = {"solid": (a > 0) & (b > 0), "mov": (b > 0) & (a < 0), "ref": (a > 0) & (b < 0)}[kind]
    d = ndi.distance_transform_edt(m) * RES
    min_d = min_d or {"solid": 0.7, "mov": 0.5, "ref": 1.1}[kind]
    ys, xs = np.where(d > min_d)
    ys, xs = ys[::23], xs[::23]
    xy = S.px2xy(np.stack([xs, ys], 1) + 0.5)
    i = REF if kind == "ref" else MOV
    P = np.column_stack([xy, ground_z(i, xy, fill)])
    sc = cam.screen(P * ZS)[0]
    ok = (sc[:, 0] > 0.06 * W) & (sc[:, 0] < 0.94 * W) & (sc[:, 1] > 0.06 * H) & (sc[:, 1] < 0.94 * H)
    k = np.argmin(np.where(ok, np.hypot(sc[:, 0] - fx * W, sc[:, 1] - fy * H), 1e9))
    return P[k]


def fig4a(name, mode="texture", labels=LABELS1, **view):
    v = {**VIEW, **view}
    W, H = int(2400 * K), int(1500 * K)
    img, cam, Ls = pair_view(W, H, mode=mode, **v)
    f = FK.Fig(W, H)
    f.image(img)
    add_pins(f, cam, K)
    if labels:
        for key, text in (("solid", "overlap: solid"), ("ghost", "ghost: tint · isolines · contours · border")):
            fx, fy = labels[key]
            tgt = scr(cam, near_screen(cam, "solid" if key == "solid" else "ref", fx + 0.08, fy + (0.14 if fy < 0.5 else -0.14), W, H))
            f.label((fx * W, fy * H), tgt, text, size=46 * K, weight="bold")
        chip_to(f, cam, K, REF, near_screen(cam, "ref", *labels["ref"], W, H), *labels["ref"])
        chip_to(f, cam, K, MOV, near_screen(cam, "mov", *labels["mov"], W, H), *labels["mov"])
    f.save(name)


def fig4b(name, registered=True, fill=False, labels=LABELS1, centre=None, pole=1.25, bar=(0.05, 0.12, 0.36), bar_ticks=None,
          bar_title="deviation of mesh 4 vs. mesh 1 (mm)", **view):
    """labels=None: no mesh-name chips. centre=(fx, fy): frame the view on the overlap instead of a fixed target"""
    v = {**VIEW, **view}
    W, H = int(2400 * K), int(1500 * K)
    if centre is not None:
        v, _ = frame_overlap(W, H, *centre, fill=fill, **v)
    rng = (-0.06, 0.06) if registered else diff_range(diff_field(False))
    img, cam, Ls = pair_view(W, H, mode="diff", registered=registered, rng=rng, fill=fill, **v)
    f = FK.Fig(W, H)
    f.image(img)
    add_pins(f, cam, K, pole=pole)
    colorbar(f, bar[0] * W, bar[1] * H, bar[2] * W, 46 * K, rng[0], rng[1], K, ticks=bar_ticks, title=bar_title)
    if labels:
        chip_to(f, cam, K, REF, near_screen(cam, "ref", *labels["ref"], W, H, fill=fill), *labels["ref"])
        chip_to(f, cam, K, MOV, near_screen(cam, "mov", *labels["mov"], W, H, fill=fill), *labels["mov"])
    f.save(name)


def fig4_wide(name, w=1790, h=1060, frame_m=7.1, fx=0.555, fy=0.565, chips=True, pole=1.25, bar=(0.045, 0.125, 0.36), bar_ticks=None,
              bar_title="deviation of mesh 4 vs. mesh 1 (mm)", pins=True, window=None, **view):
    """full-width two-part figure, one view twice: the isolated overlap in the mesh's own colours | the signed
    deviation painted on it. Both panels show the same solid region.
    window=(a, b), in this figure's pixels: only that slice, on a canvas of its own (one part alone, cut where wanted).
    pins=False leaves the flags out"""
    w, h = int(w * K), int(h * K)
    gap = int(20 * K)
    W, H = 2 * w + gap, h
    a, b = (0, W) if window is None else (int(window[0] * K), int(window[1] * K))
    rng = (-0.06, 0.06)
    v, _ = frame_overlap(w, h, fx, fy, **{**VIEW, "frame_m": frame_m, **view})
    f = FK.Fig(b - a, H)
    for k, mode in enumerate(("texture", "diff")):
        x = k * (w + gap) - a
        if x >= b - a or x + w <= 0:                  # this part lies outside the slice
            continue
        img, cam, Ls = pair_view(w, h, mode=mode, rng=rng, fill=True, feather=-0.04, vignette=0.09, **v)
        f.image(img, x, 0, z=1)
        if pins and 0 <= x + w / 2 < b - a:
            add_pins(f, cam, K, off=(x, 0), pole=pole)
        if k == 0 and chips:
            for i, key, lab in ((REF, "ref", (0.045, 0.90)), (MOV, "mov", (0.30, 0.075))):
                aim = (0.56, 0.16) if key == "mov" else (lab[0] + 0.075, lab[1] - 0.13)         # clear of the chip and of P2's flag
                tgt = scr(cam, near_screen(cam, key, *aim, w, h, fill=True, min_d=0.12 if key == "mov" else None), (x, 0))
                x0, y0, cw, ch = FK.chip(f, x + lab[0] * w, lab[1] * h, "Mesh 1" if i == REF else "Mesh 4", COL[i], size=42 * K)
                edge = (x0 + cw if tgt[0] > x0 + cw else x0 if tgt[0] < x0 else x0 + cw / 2, y0 + ch if tgt[1] > y0 + ch else y0 if tgt[1] < y0 else y0 + ch / 2)
                f.leader(edge, tgt, color=COL[i], lw=4 * K, dot=9 * K)
    bx = w + gap + bar[0] * w - a
    if 0 <= bx < b - a:
        colorbar(f, bx, bar[1] * h, bar[2] * w, 46 * K, rng[0], rng[1], K, ticks=bar_ticks, title=bar_title)
    f.save(name)


def fig4c(name, **view):
    """before | after on ONE shared scale — the deviation collapses toward the neutral centre"""
    w, h = int(1500 * K), int(900 * K)
    rng = (-0.16, 0.06)
    gap = int(30 * K)
    W, H = 2 * w + gap, h + int(300 * K)
    f = FK.Fig(W, H)
    for k, reg in enumerate((False, True)):
        img, cam, Ls = pair_view(w, h, mode="diff", registered=reg, rng=rng, **{**VIEW, "frame_m": 8.6, "target": (5.0, 1.9), **view})
        x = k * (w + gap)
        f.image(img, x, int(70 * K), z=1)
        f.text(x + 0.05 * w, 110 * K, "as loaded" if k == 0 else "registered", size=54 * K, weight="bold")
    colorbar(f, W / 2 - 0.2 * W, H - 125 * K, 0.4 * W, 46 * K, rng[0], rng[1], K, ticks=[-0.15, -0.10, -0.05, 0, 0.05])
    f.save(name)


WIDE = dict(h=1200, frame_m=11.1, fx=0.57, fy=0.56, chips=False, pole=2.3, bar=(0.035, 0.115, 0.32), bar_ticks=[-0.06, -0.03, 0, 0.03, 0.06],
            bar_title="error (mm)", az=AZ, el=EL)
TEXTURED, OVERLAY = (0, 1720), (1730, 3600)          # the slices of the wide figure that carry its left and its right part


if __name__ == "__main__":
    out = "_draft" if Q else "fig4"
    which = [a for a in sys.argv[1:] if not a.startswith("--")] or ["a", "b", "c", "f", "p"]
    fin = "_draft" if Q else "final"
    t = time.time()
    if "a" in which:
        fig4a(f"{out}/fig4a_isolation_ghost_textured")
        fig4a(f"{out}/fig4a_isolation_ghost_clay", mode="clay")
        fig4a(f"{out}/fig4a_isolation_ghost_view2", labels=LABELS2, az=-128, el=40, target=(5.0, 1.2), frame_m=10.0)
    if "b" in which:
        fig4b(f"{out}/fig4b_deviation_registered")
    if "c" in which:
        fig4c(f"{out}/fig4c_deviation_before_after")
    if "f" in which:                                   # gap closed (round 5); shared top-down view, no mesh-name chips (round 6)
        t5 = [-0.06, -0.03, 0, 0.03, 0.06]
        fig4b(f"{fin}/fig4_deviation", fill=True, labels=None, centre=(0.57, 0.56), pole=2.3, bar=(0.04, 0.115, 0.30), bar_ticks=t5,
              bar_title="error (mm)", az=AZ, el=EL, frame_m=11.0)
        fig4_wide(f"{fin}/fig4_wide_texture_deviation", **WIDE)
    if "p" in which:                                   # the wide figure's two parts on their own, cut as they are used in the paper
        fig4_wide(f"{fin}/focus_textured", window=TEXTURED, pins=False, **WIDE)
        fig4_wide(f"{fin}/focus_overlay", window=OVERLAY, **WIDE)
        fig4_wide(f"{fin}/focus_overlay_no_pins", window=OVERLAY, pins=False, **WIDE)
    print(f"{time.time() - t:.1f}s")
