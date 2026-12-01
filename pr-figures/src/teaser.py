"""Teaser options: one very wide, flat strip that carries every design element (matrix, isolated mesh,
false-colour deviation, pin, histogram) plus the raw data, with as little text as possible."""
import sys, time, numpy as np
from scipy import ndimage as ndi
from matplotlib.patches import Circle, Ellipse, Polygon
import meshio, render as R, style as St, figkit as FK, glyphs as G, ui, pins as PN
from scene import apply, hex2rgb, PAL, GOLD, INK, ACCENT, RES
import fig6
from fig4 import S, ZS, pair_view, REF, MOV, diff_field, frame_overlap
from pinview import PinView

Q = "--quick" in sys.argv
K = 0.5 if Q else 1.0
W0, H0 = 3600, 1060                     # 3.4 : 1 — full text width, under a quarter of the page height
PINS = fig6.PINS
COL4 = [GOLD, PAL[1], PAL[2], PAL[3]]
STATES = {(0, 1): ui.REG, (0, 2): ui.POS, (0, 3): ui.REG, (1, 2): ui.IMP, (1, 3): ui.POS, (2, 3): ui.IMP}
QUAL = {(0, 1): 0.92, (0, 3): 0.55}
RNG = (-0.06, 0.06)


def raw_view(cam, order=(3, 1, 0, 2), tol=0.15, tex_lo=0.36, shadow=True):
    """the plain data: all four scans, photo-textured and lit, nothing drawn on top. returns final-res rgb + mask"""
    ss = cam.ss
    lay = []
    for i in range(S.n):
        L = R.rasterize(cam, apply(S.T[i], S.V[i]) * ZS, S.F[i])
        vn = S.N[i] / ZS
        vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-12)
        g = St.clay(L, St.pix_normals(L, vn), cam, lo=0.0, hi=1.0, ao_m=(0.08, 0.5), ao_k=(0.35, 0.35))
        g = np.clip(g / ((1 - 0.35) * max(0.05, St.cam_light(cam)[2]) + 0.35), 0, 1.25)
        t = meshio.sample_tex(meshio.texture(S.M[i], 8192), L.attr(S.M[i].VT, S.M[i].FT))
        tn = St.tex_norm(t, L.mask, lo=tex_lo, hi=1.02, p=(2, 99.5))
        lay.append((L, np.clip(tn * (0.45 + 0.55 * g), 0, 1)))
    zmin = np.min([L.depth for L, _ in lay], 0)
    out = np.ones(zmin.shape, np.float32)
    done = np.zeros(zmin.shape, bool)
    for i in order:                                        # where scans coincide, one of them wins outright (no z-fighting)
        L, v = lay[i]
        m = L.mask & (L.depth <= zmin + tol) & ~done
        out[m] = v[m]
        done |= m
    page = np.repeat(out[..., None], 3, 2)
    if shadow:
        sh = St.drop_shadow(done, ss, dx=0, dy=10, blur=14, strength=0.28)
        page *= (1 - sh * ~done)[..., None]
    return R.down(page, ss), R.down(done.astype(np.float32), ss) > 0.5


def shadow_rect(f, x, y, w, h, r, z, layer="gfx"):
    for k, a in ((14, 0.05), (9, 0.07), (5, 0.09)):
        f.rect(x - k * K * 0.4, y + k * K * 0.5, w + k * K * 0.8, h + k * K * 0.8, fc="#0f172a", ec="none", lw=0, alpha=a, z=z - 0.3, r=r + k * K * 0.4, layer=layer)


def matrix_card(f, x, y, u, z=20, root=0, sel_heads=False):
    """the pair matrix on a floating white card. returns the selected cell's rect (root, sel_heads: see ui.matrix)"""
    mw, mh = ui.matrix_size(4, u)
    pad = 7 * u
    shadow_rect(f, x, y, mw + 2 * pad, mh + 2 * pad - 6 * u, 5 * u, z)
    f.rect(x, y, mw + 2 * pad, mh + 2 * pad - 6 * u, fc="white", ec="#94a3b8", lw=2 * u, z=z, r=5 * u)
    rects = ui.matrix(f, x + pad, y + pad, u, COL4, STATES, root=root, sel=(0, 3), quality=QUAL, z=z + 1, sel_heads=sel_heads)
    cx, cy, cw, ch = rects[(0, 3)]
    ui.cursor(f, cx + 0.55 * cw, cy + 0.50 * ch, 22 * u, z=z + 5)
    return (cx, cy, cw, ch), (mw + 2 * pad, mh + 2 * pad - 6 * u)


def histogram(f, x, y, w, h, u, brush=(13.0, 40.0), frame=True, z=20, staged=False, brushed=True, **kw):
    data = {p["name"]: fig6.pin_samples(p) for p in PINS}
    series = [(data[n][1] * 1000, data[n][2] * 1000) for n in data]
    if staged:                                             # cropped axis, print scale, amplified deviations: as in the final Figure 6
        series, brush, kw = fig6.series(), fig6.BRUSH_MM if brushed else None, {**fig6.HIST, **kw}
    if frame:
        shadow_rect(f, x, y, w, h, 4 * u, z)
    return fig6.chart(f, x, y, w, h, u, series, brush=brush, title=None, legend=False, xlabel=None, frame=frame, z=z, ticks=(-100, 0, 100), **kw)


def pin_lens(f, cx, cy, D, z=24, textured=True, pin_name="P5"):
    """a magnifier on one pin: the cutaway view (both slabs in place, both picks visible) inside a ring"""
    pin = next(p for p in PINS if p["name"] == pin_name)
    A, B = np.array(pin["pointA"]), np.array(pin["pointB"])
    d = int(D)
    cam = R.Camera.orbit(d, d, pin["centre"], 60, -78, 30, ortho_h=1)
    n = -cam.R[2][:2] / np.linalg.norm(cam.R[2][:2])
    pv = PinView(S, pin, d, d, az=-78, el=30, half_w=0.80, cut=((A[:2] + B[:2]) / 2, n), centre_shift=(0.0, 0.10))
    off = np.array([cx - d / 2, cy - d / 2])
    for k, a in ((16, 0.05), (10, 0.07), (5, 0.10)):
        f.circle((cx, cy + k * K * 0.6), D / 2 + k * K * 0.4, fc="#0f172a", ec="none", lw=0, alpha=a, z=z - 0.3)
    f.circle((cx, cy), D / 2, fc="white", ec="none", lw=0, z=z - 0.1)
    im = f.image(pv.render("full", textured, vignette=0, ghost_fade=1.2), off[0], off[1], z=z)
    im.set_clip_path(Circle((cx, cy), D / 2 - 1, transform=f.ax.transData))
    s = D / (1400 * K)                                     # glyph scale relative to the Figure 5 canvas
    ink = np.array([41, 37, 36]) / 255
    for i, pt in ((MOV, B), (REF, A)):
        segs, fade = pv.reveal(i, pt, 0.42)
        s2, ok = pv.visible(segs, eps=0.02)
        f.lines(s2 + off, color="white", lw=7 * s * K, z=z + 0.2, alpha=0.5)
        f.lines(s2 + off, colors=[tuple(np.array([0.62] * 3) * (1 - t) + ink * t) for t in fade[ok]], lw=3.6 * s * K, z=z + 0.3)
        s2, ok = pv.visible(pv.rim(i), eps=0.035)
        f.lines(s2 + off, color=INK, lw=4.6 * s * K, z=z + 0.4)
    sA, sB = pv.depth_at(A)[0][0] + off, pv.depth_at(B)[0][0] + off
    f.line([sA, sB], color=INK, lw=4 * s * K, z=z + 0.5, dashes=(2.2, 1.8), cap="butt", halo=(2.5 * s * K, "white", 0.85))
    G.crosshair(f, sB, 44 * s * K, PAL[3], wt=2.4 * s * K, z=z + 0.6)
    G.crosshair(f, sA, 44 * s * K, GOLD, wt=2.4 * s * K, z=z + 0.7)
    onmov = pv.side(pv.c[:2]) >= 0
    b3 = pv.on_surface(pv.c[:2], MOV if onmov else REF)
    G.flag(f, pv.scr(b3)[0] + off, pv.scr(b3 + [0, 0, 0.60])[0] + off, name=None, s=1.8 * s * K, z=z + 0.8)
    f.circle((cx, cy), D / 2, fc="none", ec=INK, lw=7 * K, z=z + 2)
    return pv


def flags(f, cam, keep=lambda xy: True, s=1.5, z=12):
    out = {}
    for p in PINS:
        c = np.array(p["centre"])
        base = cam.screen(c[None] * ZS)[0][0]
        top = cam.screen((c + [0, 0, 1.15])[None] * ZS)[0][0]
        if keep(base) and top[1] > 12 * K:
            G.flag(f, base, top, name=None, s=s * K, z=z)
            out[p["name"]] = (base, top)
    return out


def view_for(az, el, frame_m, centre_frac, W, H):
    """pair_view arguments that put the middle of the pair's overlap at a given fraction of the strip's width"""
    cam = R.Camera.orbit(W, H, [0, 0, 0], 100, az, el)
    r = cam.R[0][:2] / np.linalg.norm(cam.R[0][:2])
    c = np.array([5.0, 0.6]) + (0.5 - centre_frac) * 2 * frame_m * (W / H) * r
    return dict(az=az, el=el, frame_m=frame_m, target=tuple(c), vignette=0)


# ───────── T1: one terrain, sliced into the stages of the design ─────────
def t1(name, az=-62, el=30, frame_m=4.4, lean=0.30):
    W, H = int(W0 * K), int(H0 * K)
    view = view_for(az, el, frame_m, 0.44, W, H)
    iso, cam, _ = pair_view(W, H, mode="texture", tex_lo=0.42, **view)
    dev, _, _ = pair_view(W, H, mode="diff", rng=RNG, **view)
    raw, _ = raw_view(cam)
    yy, xx = np.mgrid[0:H, 0:W]
    xs = xx - (yy - H / 2) * lean                          # slanted band coordinate
    b1, b2, b3, gap = 0.215 * W, 0.435 * W, 0.665 * W, 8 * K
    img = np.ones((H, W, 3), np.float32)
    for m, src in ((xs < b1 - gap, raw), ((xs > b1 + gap) & (xs < b2 - gap), iso), ((xs > b2 + gap) & (xs < b3), dev)):
        img[m] = src[m]
    f = FK.Fig(W, H)
    f.image(img)
    band = lambda p: p[0] - (p[1] - H / 2) * lean
    flags(f, cam, keep=lambda p: b1 + 30 * K < band(p) < b3 - 170 * K, s=1.7)
    u = 3.5 * K
    matrix_card(f, 0.020 * W, H - 0.055 * H - (ui.matrix_size(4, u)[1] + 8 * u), u)
    pin_lens(f, 0.722 * W, 0.50 * H, 0.72 * H)
    histogram(f, 0.826 * W, 0.08 * H, 0.165 * W, 0.84 * H, 4.3 * K, frame=False)
    f.save(name)


# ───────── T3: the raw data everywhere, the design as a lens on it ─────────
def t3(name, az=-62, el=32, frame_m=4.6):
    W, H = int(W0 * K), int(H0 * K)
    view = view_for(az, el, frame_m, 0.50, W, H)
    iso, cam, _ = pair_view(W, H, mode="texture", tex_lo=0.42, **view)
    dev, _, _ = pair_view(W, H, mode="diff", rng=RNG, **view)
    raw, rmask = raw_view(cam)
    yy, xx = np.mgrid[0:H, 0:W]
    cx0, cy0, a, b = 0.50 * W, 0.50 * H, 0.235 * W, 0.455 * H
    inside = ((xx - cx0) / a) ** 2 + ((yy - cy0) / b) ** 2 < 1
    left = (xx - cx0) - (yy - cy0) * 0.30 < -0.012 * W
    img = raw * 0.80 + 0.20                                 # the raw surround steps back a little
    img[~rmask] = raw[~rmask]
    img[inside & left] = iso[inside & left]
    img[inside & ~left] = dev[inside & ~left]
    sep = inside & (np.abs((xx - cx0) - (yy - cy0) * 0.30 + 0.012 * W) < 5 * K)
    img[sep] = 1.0
    f = FK.Fig(W, H)
    f.image(img)
    for k, al in ((18, 0.06), (11, 0.08), (5, 0.10)):
        f.patch(Ellipse((cx0, cy0 + k * K * 0.7), 2 * a + k * K, 2 * b + k * K, fc="none", ec="#0f172a", lw=FK.pt(10 * K), alpha=al, zorder=5))
    f.patch(Ellipse((cx0, cy0), 2 * a, 2 * b, fc="none", ec="white", lw=FK.pt(15 * K), zorder=6))
    f.patch(Ellipse((cx0, cy0), 2 * a, 2 * b, fc="none", ec=INK, lw=FK.pt(6 * K), zorder=7))
    flags(f, cam, keep=lambda p: ((p[0] - cx0) / (a * 0.93)) ** 2 + ((p[1] - cy0) / (b * 0.80)) ** 2 < 1)
    u = 3.5 * K
    mh = ui.matrix_size(4, u)[1] + 8 * u
    matrix_card(f, 0.022 * W, (H - mh) / 2, u)
    pin_lens(f, 0.765 * W, 0.50 * H, 0.64 * H)
    histogram(f, 0.845 * W, 0.10 * H, 0.142 * W, 0.80 * H, 4.0 * K, frame=True)
    f.save(name)


# ───────── T4: the rover's-eye panorama, dissolving from the raw data into the analysis ─────────
def t4(name, az=-62, el=19, frame_m=2.35):
    W, H = int(W0 * K), int(H0 * K)
    view = view_for(az, el, frame_m, 0.50, W, H)
    z, m = S.union()                                       # the site slopes: roll the camera so its horizon sits level
    ys, xs = np.where(m)
    xy = S.px2xy(np.stack([xs[::997], ys[::997]], 1) + 0.5)
    a, b, _ = np.linalg.lstsq(np.c_[xy, np.ones(len(xy))], z[ys[::997], xs[::997]], rcond=None)[0]
    view["up"] = tuple(R.norm([-a * ZS[2], -b * ZS[2], 1.0]))
    # here the whole of mesh 4 is isolated (not only the overlap), so the foreground stays real terrain
    iso, cam, _ = pair_view(W, H, mode="texture", tex_lo=0.42, feather=99.0, **view)
    dev, _, Ls = pair_view(W, H, mode="diff", rng=RNG, **view)
    over = Ls[MOV]["L"].mask & (Ls[MOV]["oth"] > 0.04) & (Ls[MOV]["own"] > 0.10)
    over = R.down(over.astype(np.float32), cam.ss)[..., None]
    dev = iso * (1 - over) + dev * over
    raw, _ = raw_view(cam, order=(0, 3, 1, 2), shadow=False)
    xx = np.arange(W)[None, :, None] / W
    sm = lambda a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((xx - a) / (b - a), 0, 1))
    w_iso, w_dev = sm(0.19, 0.31), sm(0.43, 0.52)
    img = raw * (1 - w_iso) + (iso * (1 - w_dev) + dev * w_dev) * w_iso
    f = FK.Fig(W, H)
    f.image(img)
    flags(f, cam, keep=lambda p: 0.25 * W < p[0] < 0.70 * W and p[1] > 0.14 * H, s=1.9)
    u = 3.5 * K
    mh = ui.matrix_size(4, u)[1] + 8 * u
    matrix_card(f, 0.020 * W, H - 0.055 * H - mh, u)
    pin_lens(f, 0.765 * W, 0.50 * H, 0.70 * H)
    histogram(f, 0.853 * W, 0.09 * H, 0.135 * W, 0.82 * H, 4.0 * K, frame=True)
    f.save(name)


# ───────── T2: the matrix made of the real overlaps, opening into pair, pin and histogram ─────────
_TOP = {}


def topdown():
    """per-mesh top-down photo maps on the common grid (grey + mask), cached"""
    if not _TOP:
        cam = S.topcam(ss=1)
        for i in range(S.n):
            L = R.rasterize(cam, apply(S.T[i], S.V[i]), S.F[i])
            t = meshio.sample_tex(meshio.texture(S.M[i], 4096), L.attr(S.M[i].VT, S.M[i].FT))
            _TOP[i] = (St.tex_norm(t, L.mask, lo=0.30, hi=1.0, p=(2, 99.5)), L.mask)
    return _TOP


def real_matrix(f, x, y, s, gap, sel=(0, 3), z=10):
    """every cell is the site map: headers show one scan's raw data, cells show where two scans overlap —
    false-coloured once registered, plain photo while still open, empty when they never meet"""
    from PIL import Image
    top = topdown()
    n = S.n
    lo, hi = 190, S.npx - 190                                # crop the common grid to the data
    def thumb(rgb):
        im = Image.fromarray(R.to_u8(rgb[lo:hi, lo:hi])).resize((int(s), int(s)), Image.LANCZOS)
        return np.asarray(im, np.float32) / 255
    def cell(i, j):
        return x + (j + 1) * (s + gap), y + (i + 1) * (s + gap)
    foot = lambda m: R.gblur(m.astype(np.float32), 4) > 0.5
    for i in range(n):
        g, m = top[i]
        rgb = np.ones(m.shape + (3,), np.float32)
        rgb[m] = g[m][:, None]
        for cx, cy in ((x + (i + 1) * (s + gap), y), (x, y + (i + 1) * (s + gap))):
            f.image(thumb(rgb), cx, cy, z=z)
            f.rect(cx, cy, s, s, fc="none", ec=COL4[i], lw=5 * K, z=z + 1, r=6 * K)
    for i in range(n):
        for j in range(n):
            cx, cy = cell(i, j)
            if j < i:
                continue
            if j == i:
                f.rect(cx, cy, s, s, fc="#f4f6f8", ec="#cbd5e1", lw=2 * K, z=z, r=6 * K, ls=(0, (3, 2.5)))
                f.line([(cx + 0.2 * s, cy + 0.8 * s), (cx + 0.8 * s, cy + 0.2 * s)], color="#cbd5e1", lw=4 * K, z=z + 0.1, cap="butt")
                continue
            st = STATES[(i, j)]
            (gi, mi), (gj, mj) = top[i], top[j]
            both = mi & mj
            rgb = np.ones(mi.shape + (3,), np.float32) if st != ui.IMP else np.full(mi.shape + (3,), 0.945, np.float32)
            rgb[foot(mi) | foot(mj)] = 0.80 if st != ui.IMP else 0.86
            if st == ui.REG:
                d = S.dem(j, True) - S.dem(i, True)
                ok = both & np.isfinite(d)
                sm, _ = R.nblur(np.where(ok, d, 0), ok, 3)
                rgb[ok] = St.diff_color(sm[ok], *RNG)
            elif st == ui.POS:
                rgb[both] = gj[both][:, None]
            f.image(thumb(rgb), cx, cy, z=z)
            f.rect(cx, cy, s, s, fc="none", ec="#0f172a" if st == ui.REG else "#94a3b8" if st == ui.POS else "#e2e8f0",
                   lw=(3 if st != ui.IMP else 2) * K, z=z + 1, r=6 * K)
            if sel == (i, j):
                f.rect(cx - 5 * K, cy - 5 * K, s + 10 * K, s + 10 * K, fc="none", ec=ACCENT, lw=14 * K, z=z + 1.4, r=9 * K, alpha=0.35)
                f.rect(cx, cy, s, s, fc="none", ec=ACCENT, lw=7 * K, z=z + 1.5, r=6 * K)
    return cell(*sel)


def t2(name, az=-62, el=34, frame_m=7.6, lean=0.30):
    W, H = int(W0 * K), int(H0 * K)
    s, gap = 0.177 * H, 0.012 * H
    x0, y0 = 0.012 * W, (H - 5 * s - 4 * gap) / 2
    sx, sy = real_matrix(f := FK.Fig(W, H), x0, y0, s, gap)
    mat_r = x0 + 5 * s + 4 * gap
    # the selected pair, isolated then false-coloured, as one sliced terrain
    px0 = mat_r + 0.012 * W
    pw = int(0.675 * W - px0)
    view = view_for(az, el, frame_m, 0.50, pw, H)
    iso, cam, _ = pair_view(pw, H, mode="texture", tex_lo=0.42, **view)
    dev, _, _ = pair_view(pw, H, mode="diff", rng=RNG, **view)
    yy, xx = np.mgrid[0:H, 0:pw]
    xs = xx - (yy - H / 2) * lean
    img = np.ones((H, pw, 3), np.float32)
    for m, src in ((xs < 0.47 * pw - 8 * K, iso), (xs > 0.47 * pw + 8 * K, dev)):
        img[m] = src[m]
    edge = np.clip(np.minimum(xx, pw - 1 - xx) / (0.06 * pw), 0, 1)[..., None] ** 1.5       # dissolve at both ends
    f.image(1 - (1 - img) * edge, px0, 0, z=1)
    for p in PINS:
        c = np.array(p["centre"])
        b, t = cam.screen(c[None] * ZS)[0][0] + [px0, 0], cam.screen((c + [0, 0, 1.15])[None] * ZS)[0][0] + [px0, 0]
        if 0.06 * pw < b[0] - px0 < 0.90 * pw:
            G.flag(f, b, t, name=None, s=1.7 * K, z=12)
    # the clicked cell opens into the pair
    f.poly([(sx + s, sy), (px0 + 0.10 * pw, 0.10 * H), (px0 + 0.07 * pw, 0.92 * H), (sx + s, sy + s)], fc=ACCENT, ec="none", alpha=0.07, z=0.5)
    ui.cursor(f, sx + 0.58 * s, sy + 0.55 * s, 0.62 * s, z=30)
    pin_lens(f, 0.735 * W, 0.50 * H, 0.72 * H)
    histogram(f, 0.832 * W, 0.08 * H, 0.160 * W, 0.84 * H, 4.3 * K, frame=False)
    f.save(name)


# ───────── round 5: option 1 (the sliced terrain) made consistent in shape and direction — three ways ─────────
SLATE, FRAME = "#94a3b8", "#1e293b"


def terrain(W, H, fx, fy=0.80, az=-62, el=60, frame_m=2.8, staged=True):
    """one camera view in three states: the raw scans | the isolated overlap among ghosts | the deviation.
    close and steep, and placed on the far part of the overlap, so that scanned ground runs off the top and the
    bottom of the strip everywhere; mesh 1's gap is closed as in Figure 4"""
    v, box = frame_overlap(W, H, fx, fy, az=az, el=el, frame_m=frame_m)
    iso, cam, _ = pair_view(W, H, mode="texture", tex_lo=0.42, fill=True, feather=-0.04, vignette=0, **v)
    # staged: the same print scale and gain as the histogram next to it (see fig6.py), so the strip under the
    # histogram is this band's legend
    st = dict(rng=(fig6.RNG[0] / 1000, fig6.RNG[1] / 1000), ckw=fig6.CK_M, gain=fig6.GAIN) if staged else dict(rng=RNG)
    dev, _, _ = pair_view(W, H, mode="diff", fill=True, vignette=0, **st, **v)
    raw, _ = raw_view(cam, shadow=False)
    print(f"  solid overlap spans x {box[0][0] / W:.3f}..{box[1][0] / W:.3f} of the strip")
    return raw, iso, dev, cam


def more_flags(f, cam, keep, n=1, min_sep=2.2, s=1.9, z=12):
    """teaser only: at this zoom a single session pin is in view, so further flags are set by the same rule as the
    session's pins (a rock both scans resolve, pin centre a little off it) inside the area `keep` admits"""
    da, db = S.dem(REF, True), S.dem(MOV, True)
    both = np.isfinite(da) & np.isfinite(db)
    feat = np.where(ndi.binary_erosion(both, iterations=int(0.7 / RES)),
                    np.minimum(R.gblur(PN.highpass(da), 2), R.gblur(PN.highpass(db), 2)), 0)
    ys, xs = np.where((feat == ndi.maximum_filter(feat, size=int(0.6 / RES))) & (feat > 0.02))
    xy = S.px2xy(np.stack([xs, ys], 1) + 0.5) + 0.40 * PN.RADIUS * np.array([0.94, -0.34])
    c = np.column_stack([xy, np.nan_to_num(S.height(REF, xy, True))])
    base, top = cam.screen(c * ZS)[0], cam.screen((c + [0, 0, 1.15]) * ZS)[0]
    taken = [np.array(p["centre"])[:2] for p in PINS]
    for k in np.argsort(-feat[ys, xs]):
        if n <= 0:
            break
        if keep(base[k]) and top[k][1] > 34 * K and all(np.linalg.norm(xy[k] - t) > min_sep for t in taken):
            G.flag(f, base[k], top[k], name=None, s=s * K, z=z)
            taken.append(xy[k])
            n -= 1


def pin_box(f, x, y, w, h, clip=None, half_w=0.66, el=34, pole=0.50, shift=0.06, z=24, xs=2.0, bold=1.0, pin_name="P5", fade=5.0, cutaway=False):
    """the pin close-up in a w x h window: both slabs in place, one lying on the other as in the stacked Figure 5
    (cutaway=True removes the front of the upper slab so both picks show).
    clip: a patch already on the canvas, or polygon points, to cut the window to (default: the window itself)"""
    pin = next(p for p in PINS if p["name"] == pin_name)
    A, B = np.array(pin["pointA"]), np.array(pin["pointB"])
    w, h = int(w), int(h)
    cam = R.Camera.orbit(w, h, pin["centre"], 60, -78, el, ortho_h=1)
    n = -cam.R[2][:2] / np.linalg.norm(cam.R[2][:2])
    pv = PinView(S, pin, w, h, az=-78, el=el, half_w=half_w, cut=((A[:2] + B[:2]) / 2, n) if cutaway else None, centre_shift=(0.0, shift))
    off = np.array([x, y], float)
    sB0, zB, zbB = pv.depth_at(B)
    showB = not (zB[0] > zbB[0] + 0.03)                    # a pick buried under the other slab is left out entirely
    if clip is None:
        clip = [(x, y), (x + w, y), (x + w, y + h), (x, y + h)]
    if not hasattr(clip, "get_path"):
        clip = f.poly(np.asarray(clip, float), fc="white", ec="none", lw=0, z=z - 0.1)
    im = f.image(pv.render("full", True, vignette=0, ghost_fade=fade), x, y, z=z)
    im.set_clip_path(clip)
    g = pv.ppm / 875 * bold                                # mark weight relative to the pin's size on the page
    ink = np.array([41, 37, 36]) / 255
    for i, pt in ((MOV, B), (REF, A)):
        if i == REF or showB:
            segs, fade_w = pv.reveal(i, pt, 0.42)
            s2, ok = pv.visible(segs, eps=0.02)
            f.lines(s2 + off, color="white", lw=7 * g, z=z + 0.2, alpha=0.5)
            f.lines(s2 + off, colors=[tuple(np.array([0.62] * 3) * (1 - t) + ink * t) for t in fade_w[ok]], lw=3.6 * g, z=z + 0.3)
        s2, ok = pv.visible(pv.rim(i), eps=0.035)
        f.lines(s2 + off, color=INK, lw=4.8 * g, z=z + 0.4)
    sA, sB = pv.depth_at(A)[0][0] + off, sB0[0] + off
    if showB:
        f.line([sA, sB], color=INK, lw=4 * g, z=z + 0.5, dashes=(2.2, 1.8), cap="butt", halo=(2.5 * g, "white", 0.85))
        G.crosshair(f, sB, 44 * g * xs, PAL[3], wt=2.4 * g * xs ** 0.75, z=z + 0.6)
    G.crosshair(f, sA, 44 * g * xs, GOLD, wt=2.4 * g * xs ** 0.75, z=z + 0.7)
    onmov = pv.cut is not None and pv.side(pv.c[:2]) >= 0
    b3 = pv.on_surface(pv.c[:2], MOV if onmov else REF)
    G.flag(f, pv.scr(b3)[0] + off, pv.scr(b3 + [0, 0, pole])[0] + off, name=None, s=2.1 * g, z=z + 0.8)
    f.circle(pv.scr(b3)[0] + off, 9 * g, fc=INK, ec="white", lw=2.5 * g, z=z + 0.9)
    return pv


def card(f, x, y, w, h, r, z, lw):
    shadow_rect(f, x, y, w, h, r, z)
    return f.rect(x, y, w, h, fc="white", ec="none", lw=0, z=z, r=r), (lambda: f.rect(x, y, w, h, fc="none", ec=SLATE, lw=lw, z=z + 3, r=r))


def frame(f, W, H, lw=6):
    """the strip's own box: every border, the top included, is one drawn line"""
    w = lw * K
    f.rect(w / 2, w / 2, W - w, H - w, fc="none", ec=FRAME, lw=w, z=60)


def tA(name, fx=0.572):
    """straightened: the chosen composition with upright cuts, rectangular cards and a frame. the terrain is
    full-bleed (cropped by the frame on every side) and runs on behind the cards"""
    W, H = int(W0 * K), int(H0 * K)
    raw, iso, dev, cam = terrain(W, H, fx)
    b1, b2, gap = int(0.196 * W), int(0.388 * W), int(7 * K)
    img = dev.copy()
    img[:, :b2] = iso[:, :b2]
    img[:, :b1] = raw[:, :b1]
    for b in (b1, b2):
        img[:, b - gap:b + gap] = 1.0
    f = FK.Fig(W, H)
    f.image(img)
    u = 4.0 * K
    matrix_card(f, 0.013 * W, H - 0.046 * H - (ui.matrix_size(4, u)[1] + 8 * u), u)
    px, pw, ph = 0.562 * W, 0.208 * W, 0.84 * H
    py = (H - ph) / 2
    bg, border = card(f, px, py, pw, ph, 5 * u, 22, 2 * u)
    pin_box(f, px, py, pw, ph, clip=bg, half_w=0.66, el=34, shift=0.07, fade=1.5, xs=2.4)
    border()
    hx = px + pw + 0.009 * W
    histogram(f, hx, py, W - hx - 0.013 * W, ph, 5.1 * K, frame=True, staged=True)
    flags(f, cam, keep=lambda p: b1 + 40 * K < p[0] < px - 50 * K, s=1.9)
    more_flags(f, cam, keep=lambda p: b2 + 70 * K < p[0] < px - 70 * K and 0.25 * H < p[1] < 0.93 * H, n=2)
    frame(f, W, H)
    f.save(name)


def tC(name, fx=0.590):
    """tiles: five boxes of one height in a row, nothing overlapping but the matrix; the three terrain tiles are
    windows onto one continuous view"""
    W, H = int(W0 * K), int(H0 * K)
    raw, iso, dev, cam = terrain(W, H, fx)
    g, lw = 18 * K, 5 * K
    ws = np.array([760, 610, 610, 700, 848]) * K
    x0 = np.concatenate([[0], np.cumsum(ws + g)[:-1]])
    img = np.ones((H, W, 3), np.float32)
    for k, src in enumerate((raw, iso, dev)):
        a, b = int(round(x0[k])), int(round(x0[k] + ws[k]))
        img[:, a:b] = src[:, a:b]
    f = FK.Fig(W, H)
    f.image(img)
    u = 4.0 * K
    matrix_card(f, x0[0] + 0.011 * W, H - 0.046 * H - (ui.matrix_size(4, u)[1] + 8 * u), u)
    flags(f, cam, keep=lambda p: (x0[1] + 40 * K < p[0] < x0[1] + ws[1] - 30 * K) or (x0[2] + 40 * K < p[0] < x0[2] + ws[2] - 30 * K), s=1.9)
    more_flags(f, cam, keep=lambda p: x0[2] + 70 * K < p[0] < x0[2] + ws[2] - 70 * K and 0.25 * H < p[1] < 0.93 * H, n=2)
    pin_box(f, x0[3], 0, ws[3], H, half_w=0.63, el=36, shift=0.07, z=10, xs=2.4)
    histogram(f, x0[4] + 12 * K, 22 * K, ws[4] - 30 * K, H - 44 * K, 5.3 * K, frame=False, z=10, staged=True)
    for k in range(5):                                   # every tile carries the same drawn border
        f.rect(x0[k] + lw / 2, lw / 2, ws[k] - lw, H - lw, fc="none", ec=FRAME, lw=lw, z=60)
    f.save(name)


def tB(name, fx=0.672, lean=0.20):
    """slanted throughout: every cut in the strip leans the same way (forward, like italics). the matrix and the
    histogram sit in the two end caps, whose shapes they happen to fit; the pin gets a slanted window, not a circle"""
    W, H = int(W0 * K), int(H0 * K)
    raw, iso, dev, cam = terrain(W, H, fx)
    e = np.array([0, 640, 1150, 1660, 2170, 2880, 3600]) * K            # cut positions at mid-height
    gap, d = 16 * K, H / 2 * lean
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    sx = xx + (yy - H / 2) * lean                                         # slanted coordinate: constant along a cut
    img = np.ones((H, W, 3), np.float32)
    for k, src in ((1, raw), (2, iso), (3, dev)):
        al = (np.clip(sx - (e[k] + gap / 2) + 0.5, 0, 1) * np.clip((e[k + 1] - gap / 2) - sx + 0.5, 0, 1))[..., None]
        img = img * (1 - al) + src * al
    f = FK.Fig(W, H)
    f.image(img)
    slanted = lambda p: p[0] + (p[1] - H / 2) * lean
    flags(f, cam, keep=lambda p: (e[2] + 40 * K < slanted(p) < e[3] - 40 * K) or (e[3] + 40 * K < slanted(p) < e[4] - 40 * K), s=1.9)
    more_flags(f, cam, keep=lambda p: e[3] + 80 * K < slanted(p) < e[4] - 80 * K and 0.25 * H < p[1] < 0.93 * H, n=2)
    # the pin's window: the same parallelogram as the terrain bands
    a, b = e[4] + gap / 2, e[5] - gap / 2
    poly = [(a + d, 0), (b + d, 0), (b - d, H), (a - d, H)]
    pin_box(f, a - d, 0, (b - a) + 2 * d, H, clip=poly, half_w=0.825, el=36, shift=0.05, z=10, xs=2.4)
    f.line([(b + gap / 2 + d, 0), (b + gap / 2 - d, H)], color=FRAME, lw=3 * K, z=12, cap="butt")
    # left cap: the matrix, upper triangle toward the cut
    u = 3.9 * K
    mw, mh = ui.matrix_size(4, u)
    my = (H - mh) / 2 - 10 * K
    rects = ui.matrix(f, 0.008 * W, my, u, COL4, STATES, root=0, sel=(0, 3), quality=QUAL, z=20)
    cx, cy, cw, ch = rects[(0, 3)]
    ui.cursor(f, cx + 0.55 * cw, cy + 0.50 * ch, 22 * u, z=26)
    f.line([(e[1] - gap / 2 + d, 0), (e[1] - gap / 2 - d, H)], color=FRAME, lw=3 * K, z=12, cap="butt")
    # right cap: the histogram, its empty upper-left corner toward the cut
    hx = e[5] - d + 36 * K
    histogram(f, hx, 26 * K, W - hx - 22 * K, H - 52 * K, 5.2 * K, frame=False, z=10, yaxis=False, staged=True)
    frame(f, W, H)
    f.save(name)


# ───────── round 8: option 1 again, straightened — the 3D view behind two cards and a round pin window ─────────
def pair_states(W, H, fx, fy=0.5, az=-62, el=60, frame_m=6.0):
    """the pair view in its two states (the mesh's own colours, the error map on the histogram's print scale),
    the solid overlap's coverage, the camera and the overlap's screen box"""
    v, box = frame_overlap(W, H, fx, fy, az=az, el=el, frame_m=frame_m)
    iso, cam, Ls = pair_view(W, H, mode="texture", tex_lo=0.42, fill=True, feather=-0.04, vignette=0, **v)
    dev, _, _ = pair_view(W, H, mode="diff", fill=True, vignette=0, rng=(fig6.RNG[0] / 1000, fig6.RNG[1] / 1000), ckw=fig6.CK_M, gain=fig6.GAIN, **v)
    m = Ls[MOV]
    solid = R.down((m["L"].mask & (m["oth"] > 0.04) & (m["own"] > 0.10)).astype(np.float32), cam.ss)
    print(f"  solid overlap spans x {box[0][0] / W:.3f}..{box[1][0] / W:.3f}, y {box[0][1] / H:.2f}..{box[1][1] / H:.2f}")
    return iso, dev, solid, cam, box


def half_and_half(iso, dev, solid, x0, lean=0.0, gap=14):
    """one view, two renderings: the mesh's own colours left of the cut, the error map right of it. The ghost is the
    same on both sides, so the cut shows as a white line on the overlap alone. lean tilts it (negative: as in option 1)"""
    H, W = solid.shape
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d = (xx + (yy - H / 2) * lean - x0) / np.hypot(1, lean)
    a = np.clip(d + 0.5, 0, 1)[..., None]
    w = (np.clip(gap * K / 2 + 0.5 - np.abs(d), 0, 1) * solid)[..., None]
    return (iso * (1 - a) + dev * a) * (1 - w) + w


def lens(f, cx, cy, D, z=24, **kw):
    """the pin close-up in a round window that floats like the cards: both slabs in place, nothing cut away"""
    for k, a in ((14, 0.05), (9, 0.07), (5, 0.09)):
        f.circle((cx, cy + k * K * 0.5), D / 2 + k * K * 0.4, fc="#0f172a", ec="none", lw=0, alpha=a, z=z - 0.3)
    disc = f.circle((cx, cy), D / 2, fc="white", ec="none", lw=0, z=z - 0.1)
    pv = pin_box(f, cx - D / 2, cy - D / 2, D, D, clip=disc, z=z, **kw)
    f.circle((cx, cy), D / 2, fc="none", ec=FRAME, lw=7 * K, z=z + 2)
    return pv


def clear_flags(f, cam, blocked, s=1.9, pole=1.15, z=12):
    """the session's pins, each drawn only where its whole flag stays clear of the floating elements"""
    for p in PINS:
        c = np.array(p["centre"])
        base, top = cam.screen(c[None] * ZS)[0][0], cam.screen((c + [0, 0, pole])[None] * ZS)[0][0]
        if top[1] > 30 * K and base[1] < f.H - 14 * K and not any(blocked(q) for q in (base, top, (base + top) / 2)):
            G.flag(f, base, top, name=None, s=s * K, z=z)


def t8(name, order="first", lean=0.0, cut=0.0, frame_m=6.0, el=60, D=0.78, half_w=0.74, shift=0.07, heads=False):
    """the matrix and the histogram in the same card, the pin in a round window, the pair view behind all three.
    order: where the pin's window goes, so that the error map and the histogram stay neighbours —
      'first'   matrix | pin | own colours | error map | histogram
      'last'    matrix | own colours | error map | histogram | pin
      'middle'  matrix | own colours | pin | error map | histogram   (the window sits on the cut)
    lean tilts the cut; cut moves it sideways (in strip widths) off a flag that would otherwise stand on it.
    heads: no mesh is singled out in the matrix; the selected pair's row and column heads are blue"""
    W, H = int(W0 * K), int(H0 * K)
    m, g, u = 0.013 * W, 0.010 * W, 4.0 * K
    mw, mh = ui.matrix_size(4, u)
    cw, ch = mw + 14 * u, mh + 8 * u                       # matrix_card's box
    hw, hh, D = 0.208 * W, 0.78 * H, D * H
    if order == "last":
        lx = W - m - D / 2
        hx = lx - D / 2 - g - hw
    else:
        hx = W - m - hw
        lx = m + cw + g + D / 2 if order == "first" else (m + cw + hx) / 2
    a, b = (lx + D / 2 if order == "first" else m + cw), hx          # the stretch of 3D view left free
    mid = (a + b) / 2
    iso, dev, solid, cam, _ = pair_states(W, H, mid / W, el=el, frame_m=frame_m)
    f = FK.Fig(W, H)
    f.image(half_and_half(iso, dev, solid, mid + cut * W, lean))
    my, hy, pad = (H - ch) / 2, (H - hh) / 2, 26 * K
    boxes = [(m, my, cw, ch), (hx, hy, hw, hh)]
    clear_flags(f, cam, lambda q: np.hypot(q[0] - lx, q[1] - H / 2) < D / 2 + pad
                or any(x - pad < q[0] < x + w + pad and y - pad < q[1] < y + h + pad for x, y, w, h in boxes))
    matrix_card(f, m, my, u, **(dict(root=None, sel_heads=True) if heads else {}))
    lens(f, lx, H / 2, D, half_w=half_w, el=34, shift=shift, fade=1.3, xs=2.4)
    _, border = card(f, hx, hy, hw, hh, 5 * u, 20, 2 * u)
    histogram(f, hx, hy, hw, hh, 5.1 * K, frame=False, staged=True, brushed=False)
    border()
    frame(f, W, H)
    f.save(name)


if __name__ == "__main__":
    out = "_draft" if Q else "teaser"
    which = [a for a in sys.argv[1:] if not a.startswith("--")] or ["1", "2", "3", "4", "A", "B", "C", "D", "D2", "E", "F", "f"]
    fin = "_draft" if Q else "final"
    t = time.time()
    if "1" in which:
        t1(f"{out}/teaser1_slices")
    if "2" in which:
        t2(f"{out}/teaser2_real_matrix")
    if "3" in which:
        t3(f"{out}/teaser3_lens")
    if "4" in which:
        t4(f"{out}/teaser4_rover_view")
    if "A" in which:
        tA(f"{fin}/teaser_A_straightened")
    if "B" in which:
        tB(f"{fin}/teaser_B_slanted")
    if "C" in which:
        tC(f"{fin}/teaser_C_tiles")
    if "f" in which:                                   # the chosen teaser: D, with the matrix as in the final Figure 3
        t8(f"{fin}/teaser_D_pin_first", "first", heads=True)
    new = "_draft" if Q else "teaser_round8"
    if "D" in which:
        t8(f"{new}/teaser_D_pin_first", "first")
    if "D2" in which:
        t8(f"{new}/teaser_D2_pin_first_slanted_cut", "first", lean=-0.25)
    if "E" in which:
        t8(f"{new}/teaser_E_pin_last", "last", cut=-0.022)
    if "F" in which:
        t8(f"{new}/teaser_F_pin_on_the_cut", "middle", frame_m=3.3, D=0.74)
    print(f"{time.time() - t:.1f}s")
