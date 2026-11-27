"""Figure 7 — the workflow as a flowchart, read left to right: overview -> mesh pair -> pin -> correspondence
(one pick per mesh) -> deviation -> satisfied? -> result. Each stop is a reduced remix of an earlier figure."""
import sys, time, numpy as np
from functools import partial
from matplotlib.patches import Ellipse
from skimage import measure
from scipy import ndimage as ndi
import render as R, style as St, figkit as FK, glyphs as G, ui, pins as PN
from scene import apply, hex2rgb, INK, RES, ACCENT
from views import AZ, EL
import overview as OV
import fig6
from fig4 import S, REF, MOV, diff_field
from fig5 import explode
from pinview import PinView, COL

Q = "--quick" in sys.argv
K = 0.6 if Q else 1.0
W0 = 3600                                # full text width, as the teaser
FRAME, SLATE = "#1e293b", "#94a3b8"
PINS = PN.load(S)
P5 = next(p for p in PINS if p["name"] == "P5")
AZ_PIN, EL_PIN = -78, 42
# the session before anything is registered, and at the end (meshes 2, 3 and 4 each tied to mesh 1)
OPEN = {(0, 1): ui.POS, (0, 2): ui.POS, (0, 3): ui.POS, (1, 2): ui.IMP, (1, 3): ui.POS, (2, 3): ui.IMP}
DONE = {**OPEN, (0, 1): ui.REG, (0, 2): ui.REG, (0, 3): ui.REG}
QUAL = {(0, 1): 0.92, (0, 2): 0.70, (0, 3): 0.55}
_C = {}


def cached(key, fn):
    if key not in _C:
        _C[key] = fn()
    return _C[key]


def mix(c0, c1, t):
    return tuple(np.asarray(c0) * (1 - t) + np.asarray(c1) * t)


# ───────── the stops' pictures: reduced renders of the earlier figures ─────────
def pair_dev(a, b):
    """registered deviation of mesh b against mesh a on the DEM grid (m), small holes closed"""
    def make():
        d = OV.S.dem(b, True) - OV.S.dem(a, True)
        ok = np.isfinite(d)
        s, den = R.nblur(np.where(ok, d, 0), ok, 2.5)
        return np.where(den > 0.05, s, np.nan).astype(np.float32)
    return cached(("dev", a, b), make)


def block_cam(w, h, margin=0.05, ss=3):
    OS = OV.S
    z, m = OS.union()
    xy = OS.px2xy(np.argwhere(m)[::300, ::-1] + 0.5)
    P = np.column_stack([xy, OS.sample(np.where(m, z, 0), xy, cval=0.0)])
    P = np.concatenate([P, P * [1, 1, 0] + [0, 0, float(np.nanmin(z)) - 0.6]]) * OV.ZS
    return R.Camera.fit(w, h, P, AZ, EL, fov=30, margin=margin, ss=ss)


def block(w, h, end=False, disc=1.75):
    """Figure 1's terrain block in the shared view. end: the scans have become one model (no footprints), and around
    every pin the ground carries the measured deviation of the pin's pair (discs far larger than the pins, so they
    read at this size)"""
    OS, cam = OV.S, block_cam(w, h)
    ss = cam.ss

    def extra(img, L, Pw):
        order = np.argsort([-cam.screen(np.array(p["centre"])[None] * OV.ZS)[1][0] for p in PINS])       # far ones first
        for p in (PINS[i] for i in order):
            c = np.array(p["centre"])
            sd = np.where(L.mask, disc - np.hypot(Pw[..., 0] - c[0], Pw[..., 1] - c[1]), -1.0)
            ins = sd > 0
            v = OS.sample(pair_dev(*p["pair"]), Pw[ins][:, :2], cval=np.nan)
            col = St.diff_color(np.nan_to_num(v), fig6.RNG[0] / 1000, fig6.RNG[1] / 1000, **fig6.CK_M)
            img[ins] = col * (0.55 + 0.45 * img[ins].mean(-1, keepdims=True))
            d = sd / OV.px_scale(sd, L.mask)
            R.over(img, (1, 1, 1), 0.9 * OV.aa_band(d, 4.2 * ss) * L.mask)
            R.over(img, hex2rgb(INK), OV.aa_band(d, 2.0 * ss) * L.mask)

    img, L, Pw, full = OV.terrain_block(cam, iso=1.0, iso_alpha=0.20, outline=2.6, meshes=() if end else range(4),
                                        extra=extra if end else None)
    sh = St.drop_shadow(full, ss, dx=0, dy=5, blur=8, strength=0.26)
    page = np.ones_like(img) * (1 - sh)[..., None]
    page[full] = img[full]
    return R.down(page, ss)


def stop_overview(f, x, y, w, h, bg, end=False, z=4):
    f.image(cached(("block", w, h, end), lambda: block(w, h, end)), x, y, z=z).set_clip_path(bg)


def stop_matrix(f, x, y, w, h, bg, states=OPEN, sel=(0, 3), quality=None, cursor=True, z=4, root=0, sel_heads=False):
    u = min(w * 0.84 / 136, h * 0.84 / 122)          # the matrix itself is 136 x 122 CSS px
    mx, my = x + (w - 136 * u) / 2, y + (h - 122 * u) / 2
    rects = ui.matrix(f, mx, my, u, OV.COL, states, root=root, sel=sel, quality=quality, z=z, sel_heads=sel_heads)
    if cursor and sel is not None:
        cx, cy, cw, ch = rects[sel]
        ui.cursor(f, cx + 0.55 * cw, cy + 0.50 * ch, 24 * u, z=z + 5)


def _rims(f, pv, off, g, which, z, **vis):
    for i in which:
        s2, _ = pv.visible(pv.rim(i), maxlen=0.012, **{"eps": 0.035, **vis})
        f.lines(s2 + off, color=INK, lw=4.8 * g, z=z + 0.4)


def _flag(f, pv, off, g, i, z, pole=0.50, cursor=False):
    b3 = pv.on_surface(pv.c[:2], i)
    base, top = pv.scr(b3)[0] + off, pv.scr(b3 + [0, 0, pole])[0] + off
    G.flag(f, base, top, name=None, s=2.1 * g, z=z + 0.8)
    f.circle(base, 9 * g, fc=INK, ec="white", lw=2.5 * g, z=z + 0.9)
    if cursor:
        ui.cursor(f, base[0] + 3 * g, base[1] + 3 * g, 105 * g, z=z + 2)


def stop_pin(f, x, y, w, h, bg, pin=P5, bold=2.0, z=4, cursor=True):
    """the pin just placed: both slabs where they lie as loaded (the stacked view of Figure 5), flag only"""
    def make():
        pv = PinView(S, pin, w, h, az=AZ_PIN, el=EL_PIN, half_w=0.80, centre_shift=(0.0, 0.10), ss=3)
        return pv, pv.render("full", True, vignette=0, ghost_fade=0.02)
    pv, img = cached(("pin", pin["name"], w, h), make)
    f.image(img, x, y, z=z).set_clip_path(bg)
    off, g = np.array([x, y], float), pv.ppm / 875 * bold
    _rims(f, pv, off, g, (MOV, REF), z)
    _flag(f, pv, off, g, REF, z, cursor=cursor)


def stop_picks(f, x, y, w, h, bg, pin=P5, bold=2.0, z=4, net=False, link=True, tags=("A", "B")):
    """split box: the same pin, each mesh's slab alone in its own half with its correspondence pick"""
    hw = 1.2 / 0.90                                   # metres per half box: a slab fills 90 % of its half
    def make():
        X = explode(pin, AZ_PIN, EL_PIN, 0.0, hw, 0.0, 0.0)
        pv = PinView(S, pin, w, h, az=AZ_PIN, el=EL_PIN, half_w=hw, wall=(0.045, 0.045), registered=True, mov_X=X,
                     centre_shift=(hw / 2, -0.02), ss=3)
        return pv, pv.render("full", True, vignette=0, ghost_fade=0.02, contact=(0.17, 1.0, 0.0))
    pv, img = cached(("picks", pin["name"], w, h), make)
    f.image(img, x, y, z=z).set_clip_path(bg)
    off, g = np.array([x, y], float), pv.ppm / 875 * bold
    A, B = np.array(pin["pointA"]), apply(S.T[MOV], np.array(pin["pointB"])[None])[0]
    ink = np.array([41, 37, 36]) / 255
    for i, pt in ((REF, A), (MOV, B)):
        if net:
            segs, fade = pv.reveal(i, pt, 0.42)
            s2, ok = pv.visible(segs, eps=0.02, maxlen=0.012)
            f.lines(s2 + off, color="white", lw=8 * g, z=z + 0.2, alpha=0.5)
            f.lines(s2 + off, colors=[mix((0.62, 0.62, 0.62), ink, t) for t in fade[ok]], lw=4 * g, z=z + 0.3)
    _rims(f, pv, off, g, (MOV, REF), z)
    sA, sB = pv.scr(A)[0] + off, pv.scr(pv.disp(B, MOV))[0] + off
    f.line([(x + w / 2, y), (x + w / 2, y + h)], color=FRAME, lw=3 * K, z=z + 0.45, cap="butt")
    if link:
        f.line([sA, sB], color=INK, lw=5 * g, z=z + 0.5, dashes=(2.2, 1.8), cap="butt", halo=(3 * g, "white", 0.85))
    G.crosshair(f, sB, 112 * g, COL[MOV], wt=5.0 * g, z=z + 0.6)
    G.crosshair(f, sA, 112 * g, COL[REF], wt=5.0 * g, z=z + 0.7)
    if tags:
        for k, (lab, i) in enumerate(zip(tags, (REF, MOV))):
            FK.chip(f, x + k * w / 2 + 16 * K, y + 46 * K, lab, COL[i], size=34 * K, z=z + 3)


def mini_hist(f, x, y, w, h, u, z=5, series=None, **kw):
    """Figure 6's histogram without any lettering: the plot and its colour strip fill (x, y, w, h)"""
    fig6.chart(f, x - 14 * u, y - 20 * u, w + 22 * u, h + 55.3 * u, u, series or fig6.series(), title=None, legend=False,
               xlabel=None, frame=False, ticks=(), z=z, **{**fig6.HIST, **kw})


def run_series(registered):
    """the example run's histograms, measured values: as loaded (no outline) | registered over the as-loaded outline"""
    d = fig6.samples()
    return [((d[n][1] if registered else d[n][2]) * 1000, d[n][2][:0 if not registered else None] * 1000) for n in d]


def dev_field(state):
    """deviation on the DEM grid, registered frame. 'loaded': the as-loaded values, carried to where mesh 4's surface
    lies once registered, so every state is drawn on the same slab"""
    if state != "loaded":
        return diff_field(True) * (fig6.GAIN if state == "staged" else 1.0)
    def make():
        zr = S.dem(MOV, True)
        ys, xs = np.where(np.isfinite(zr))
        P = np.column_stack([S.px2xy(np.stack([xs, ys], 1) + 0.5), zr[ys, xs]])
        out = np.full(zr.shape, np.nan, np.float32)
        out[ys, xs] = S.sample(diff_field(False), apply(np.linalg.inv(S.T[MOV]), P)[:, :2], cval=np.nan)
        return out
    return cached("dev_loaded", make)


def stop_deviation(f, x, y, w, h, bg, pin=P5, state="staged", bold=2.0, z=4, split=0.60):
    """the pin carrying the deviation map (Figure 6, first state) above the histogram.
    state 'staged': registered, amplified as in Figure 6. 'loaded' / 'registered': the measured values of that state"""
    ph = int(h * split)
    reg = state != "loaded"
    def make():
        pv = PinView(S, pin, w, ph, az=AZ_PIN, el=EL_PIN, half_w=0.88, wall=(0.075, 0.035), registered=True, centre_shift=(0.0, 0.03), ss=3)
        return pv, pv.render("map", vignette=0, ghost_fade=0.02, field=(dev_field(state), fig6.RNG[0] / 1000, fig6.RNG[1] / 1000, fig6.CK_M))
    pv, img = cached(("dev_pin", pin["name"], state, w, ph), make)
    f.image(img, x, y, z=z).set_clip_path(bg)
    off, g = np.array([x, y], float), pv.ppm / 875 * bold
    _rims(f, pv, off, g, (MOV,), z, eps=0.05, zref=pv.L[MOV].depth)
    _flag(f, pv, off, g, MOV, z, pole=0.30)
    mini_hist(f, x + 0.07 * w, y + ph - 0.01 * h, 0.86 * w, h - ph - 0.065 * h, w / 190, z=z + 1,
              series=None if state == "staged" else run_series(reg))


# ───────── the same stops as flat pictograms ─────────
def outline_poly(sdf, level, cam, n=260):
    """the longest contour of a DEM-grid field, draped on the terrain and projected (canvas px relative to the camera's image)"""
    soft = R.gblur((sdf > level).astype(np.float32), 0.60 / RES)            # a pictogram's outline: narrow bays and edge jitter closed
    c = ndi.gaussian_filter1d(max(measure.find_contours(soft, 0.5), key=len), 0.45 / RES, axis=0, mode="wrap")
    xy = OV.S.px2xy(c[np.linspace(0, len(c) - 1, n).astype(int)][:, ::-1] + 0.5)
    return OV.to_screen(cam, np.column_stack([xy, OV.surface_z(xy)]))


def icon_overview(f, x, y, w, h, bg, end=False, z=4):
    cam, off = block_cam(w, h, margin=0.07), np.array([x, y], float)
    if not end:
        polys = [outline_poly(OV.footprint_sdf(i), 0.16, cam) + off for i in range(4)]
        for i, p in enumerate(polys):
            f.poly(p, fc=OV.COL[i], ec="none", lw=0, alpha=0.13, z=z)
        for i, p in enumerate(polys):
            f.poly(p, fc="none", ec=OV.COL[i], lw=5.5 * K, z=z + 0.2)
        return
    whole = np.maximum.reduce([OV.footprint_sdf(i) for i in range(4)])        # the four footprints of the START picture, merged
    f.poly(outline_poly(whole, 0.16, cam) + off, fc="#eceef2", ec=FRAME, lw=5 * K, z=z)
    for p in PINS:                                    # one dot per pin, coloured by the median deviation around it
        c = np.array(p["centre"])
        yy, xx = np.mgrid[-60:61, -60:61]
        q = OV.S.xy2px(c[None, :2])[0].astype(int)
        v = np.nanmedian(pair_dev(*p["pair"])[q[1] - 60:q[1] + 61, q[0] - 60:q[0] + 61][np.hypot(xx, yy) < 60])
        c[2] = float(OV.surface_z(c[None, :2])[0])
        f.circle(OV.to_screen(cam, c)[0] + off, 0.034 * w, fc=tuple(St.diff_color(v, fig6.RNG[0] / 1000, fig6.RNG[1] / 1000, **fig6.CK_M)),
                 ec=INK, lw=3.4 * K, z=z + 1)


def coin(f, cx, cy, a, edge, t=None, top="#e9ebef", z=5, lw=4.5):
    """a pin slab as a pictogram: an ellipse seen at the pin views' elevation, with a coloured edge. returns the top face"""
    b, t = a * np.sin(np.radians(EL_PIN)), 0.11 * a if t is None else t
    th = np.linspace(0, np.pi, 48)
    arc = np.column_stack([cx + a * np.cos(th), cy + b * np.sin(th)])
    f.poly(np.vstack([arc, arc[::-1] + [0, t]]), fc=edge, ec=INK, lw=lw * 0.75 * K, z=z, join="round")
    return f.patch(Ellipse((cx, cy), 2 * a, 2 * b, fc=top, ec=INK, lw=FK.pt(lw * K), zorder=z + 0.1))


def icon_pin(f, x, y, w, h, bg, pin=P5, z=4, cursor=True):
    cx, cy, a = x + w / 2, y + 0.60 * h, 0.37 * w
    coin(f, cx, cy + 0.17 * a, a, COL[MOV], z=z)
    coin(f, cx, cy, a, COL[REF], z=z + 1)
    s = a / 150
    G.flag(f, (cx, cy), (cx, cy - 1.05 * a), name=None, s=1.9 * s, z=z + 2)
    f.circle((cx, cy), 9 * s, fc=INK, ec="white", lw=2.5 * s, z=z + 2.1)
    if cursor:
        ui.cursor(f, cx + 4 * s, cy + 4 * s, 88 * s, z=z + 4)


def icon_picks(f, x, y, w, h, bg, pin=P5, z=4, tags=("A", "B"), at=((-0.30, -0.10), (-0.30, -0.10))):
    """at: where each pick sits on its coin, in coin radii from the centre (right, down)"""
    a, cy = 0.205 * w, y + 0.56 * h
    pts = []
    for k, i in enumerate((REF, MOV)):
        cx = x + (0.25 + 0.5 * k) * w
        coin(f, cx, cy, a, COL[i], z=z)
        pts.append((cx + at[k][0] * a, cy + at[k][1] * a))
    f.line([(x + w / 2, y), (x + w / 2, y + h)], color=FRAME, lw=3 * K, z=z + 0.45, cap="butt")
    s = a / 150
    f.line(pts, color=INK, lw=5.5 * s, z=z + 0.5, dashes=(2.2, 1.8), cap="butt", halo=(3 * s, "white", 0.85))
    G.crosshair(f, pts[1], 96 * s, COL[MOV], wt=4.6 * s, z=z + 0.6)
    G.crosshair(f, pts[0], 96 * s, COL[REF], wt=4.6 * s, z=z + 0.7)
    for k, (lab, i) in enumerate(zip(tags, (REF, MOV))):
        FK.chip(f, x + k * w / 2 + 16 * K, y + 46 * K, lab, COL[i], size=34 * K, z=z + 3)


def icon_deviation(f, x, y, w, h, bg, pin=P5, state="staged", z=4, split=0.60):
    ph = int(h * split)
    cx, cy, a = x + w / 2, y + 0.56 * ph, 0.33 * w
    b = a * np.sin(np.radians(EL_PIN))
    reg = state != "loaded"
    # the pin's real deviation, laid on the ellipse as the pin views would show it
    cam = R.Camera.orbit(100, 100, pin["centre"], 60, AZ_PIN, EL_PIN, ortho_h=1)
    r, bk = cam.R[0][:2] / np.linalg.norm(cam.R[0][:2]), cam.R[2][:2] / np.linalg.norm(cam.R[2][:2])
    n = int(2 * a)
    vv, uu = np.mgrid[-1:1:1j * int(n * b / a), -1:1:1j * n]
    xy = np.array(pin["centre"][:2]) + (uu * pin["radius"])[..., None] * r - (vv * pin["radius"])[..., None] * bk
    d = S.sample(dev_field(state), xy, cval=np.nan)
    ok = np.isfinite(d)
    sm, den = R.nblur(np.where(ok, d, 0), ok, 3.0)
    img = St.diff_color(np.where(den > 0.05, sm, 0), fig6.RNG[0] / 1000, fig6.RNG[1] / 1000, **fig6.CK_M)
    top = coin(f, cx, cy, a, "#c9ccd2", z=z, top="white")
    f.image(img, cx - a, cy - b, 2 * a, 2 * b, z=z + 0.15).set_clip_path(top)
    f.patch(Ellipse((cx, cy), 2 * a, 2 * b, fc="none", ec=INK, lw=FK.pt(4.5 * K), zorder=z + 0.3))
    s = a / 150
    G.flag(f, (cx, cy), (cx, cy - 0.50 * a), name=None, s=1.9 * s, z=z + 2)
    f.circle((cx, cy), 9 * s, fc=INK, ec="white", lw=2.5 * s, z=z + 2.1)
    mini_hist(f, x + 0.07 * w, y + ph - 0.01 * h, 0.86 * w, h - ph - 0.065 * h, w / 190, z=z + 1,
              series=None if state == "staged" else run_series(reg))


def pair_shapes(f, cam, off, sel=(0, 3), z=4, lw=5.5, inset=0.45):
    """the selected pair's footprints with their overlap in the selection blue (Figure 3's highlight), the other
    scans stepping back. returns a point well inside the overlap (canvas px)"""
    for i in sorted(set(range(4)) - set(sel)):
        f.poly(outline_poly(OV.footprint_sdf(i), 0.16, cam) + off, fc="none", ec="#cbd5e1", lw=0.65 * lw * K, z=z)
    polys = {i: outline_poly(OV.footprint_sdf(i), 0.16, cam) + off for i in sel}
    for i, q in polys.items():
        f.poly(q, fc=OV.COL[i], ec="none", lw=0, alpha=0.13, z=z + 0.1)
    for i, q in polys.items():
        f.poly(q, fc="none", ec=OV.COL[i], lw=lw * K, z=z + 0.2)
    both = np.minimum(OV.footprint_sdf(sel[0]), OV.footprint_sdf(sel[1]))
    ov = outline_poly(both, 0.16 + inset, cam) + off             # a little inside, clear of the outlines it follows
    f.poly(ov, fc=ACCENT, ec="none", lw=0, alpha=0.34, z=z + 0.3)
    f.poly(ov, fc="none", ec=ACCENT, lw=lw * K, z=z + 0.4)
    iy, ix = np.unravel_index(np.argmax(both), both.shape)
    c = OV.S.px2xy(np.array([[ix + 0.5, iy + 0.5]]))[0]
    return OV.to_screen(cam, np.array([c[0], c[1], float(OV.surface_z(c[None])[0])]))[0] + off


def icon_overlap(f, x, y, w, h, bg, sel=(0, 3), z=4):
    """the pair's overlap, in the place and shape it has in the START picture"""
    pair_shapes(f, block_cam(w, h, margin=0.07), np.array([x, y], float), sel, z)


def icon_pair(f, x, y, w, h, bg, sel=(0, 3), z=4, split=0.46):
    """Figure 3 in one box: the clicked matrix cell and, linked to it, the overlap it stands for"""
    mw = split * w
    u = min(mw * 0.92 / 136, h * 0.84 / 122)
    rects = ui.matrix(f, x + 0.035 * w, y + (h - 122 * u) / 2, u, OV.COL, OPEN, root=0, sel=sel, z=z)
    cx, cy, cw, ch = rects[sel]
    ui.cursor(f, cx + 0.55 * cw, cy + 0.50 * ch, 24 * u, z=z + 5)
    sw = int(w - mw - 0.02 * w)
    tgt = pair_shapes(f, block_cam(sw, int(h), margin=0.05), np.array([x + mw, y], float), sel, z)
    a = np.array([cx + cw + 5 * u, cy + 0.30 * ch])
    t = np.linspace(0, 1, 60)[:, None]
    c1, c2 = a + [0.30 * (tgt[0] - a[0]), -0.20 * h], np.array([tgt[0] - 0.18 * (tgt[0] - a[0]), tgt[1] - 0.34 * h])
    curve = (1 - t) ** 3 * a + 3 * t * (1 - t) ** 2 * c1 + 3 * t ** 2 * (1 - t) * c2 + t ** 3 * tgt
    f.line(curve, color=ACCENT, lw=4.6 * K, z=z + 2, halo=(3 * K, "white"), cap="butt")
    f.circle(tgt, 13 * K, fc=ACCENT, ec="white", lw=3.5 * K, z=z + 2.1)


def document(f, x, y, w, h, z=6):
    """the accuracy statement, literally: a sheet with a few lines of writing and the registered deviation's histogram
    (measured values, coarse bins) over the colour scale"""
    c, lw = 0.24 * w, 4.5 * K
    f.poly([(x + 0.05 * w, y + 0.05 * w), (x + 1.05 * w, y + 0.05 * w + c), (x + 1.05 * w, y + h + 0.05 * w), (x + 0.05 * w, y + h + 0.05 * w)],
           fc="#0f172a", ec="none", lw=0, alpha=0.13, z=z - 0.1)
    f.poly([(x, y), (x + w - c, y), (x + w, y + c), (x + w, y + h), (x, y + h)], fc="white", ec=FRAME, lw=lw, z=z, join="round")
    f.poly([(x + w - c, y), (x + w - c, y + c), (x + w, y + c)], fc="#e2e8f0", ec=FRAME, lw=lw, z=z + 0.1, join="round")
    m, bar = 0.13 * w, 0.050 * w
    rule = lambda yy, frac, col: f.line([(x + m, yy), (x + m + frac * (w - 2 * m), yy)], color=col, lw=bar, z=z + 0.2, cap="butt")
    rule(y + 0.150 * h, 0.52, FRAME)
    rule(y + 0.265 * h, 1.00, SLATE)
    rule(y + 0.350 * h, 0.80, SLATE)
    v = np.concatenate([a for a, _ in run_series(True)])
    lo, hi = fig6.RNG
    n = np.histogram(v, bins=13, range=(lo, hi))[0].astype(float)
    x0, x1, yb, top = x + m, x + w - m, y + 0.775 * h, 0.30 * h
    bw = (x1 - x0) / len(n)
    for i, c_ in enumerate(n / n.max()):
        f.rect(x0 + i * bw, yb - c_ * top, bw, c_ * top, fc="#8c8c8c", ec="none", lw=0, z=z + 0.2)
    ramp = St.diff_color(np.linspace(lo, hi, 200), lo, hi, **fig6.CK_MM)
    f.image(np.repeat(ramp[None], 4, 0), x0, yb + 0.012 * h, x1 - x0, 0.050 * h, z=z + 0.2, interp="bilinear")
    f.rect(x0, yb + 0.012 * h, x1 - x0, 0.050 * h, fc="none", ec="#64748b", lw=1.5 * K, z=z + 0.3)
    rule(y + 0.910 * h, 0.66, SLATE)


def icon_result(f, x, y, w, h, bg, end=True, z=4):
    """the result: the four scans as one registered model, and the statement about its accuracy"""
    sw, sh = int(0.76 * w), int(0.72 * h)
    whole = np.maximum.reduce([OV.footprint_sdf(i) for i in range(4)])
    f.poly(outline_poly(whole, 0.16, block_cam(sw, sh, margin=0.04)) + [x + 0.015 * w, y + 0.16 * h], fc="#eceef2", ec=FRAME, lw=5 * K, z=z)
    document(f, x + 0.595 * w, y + 0.315 * h, 0.345 * w, 0.605 * h, z=z + 2)


RENDER = dict(overview=stop_overview, matrix=stop_matrix, pin=stop_pin, picks=stop_picks, deviation=stop_deviation)
ICONS = dict(overview=icon_overview, matrix=stop_matrix, pin=icon_pin, picks=icon_picks, deviation=icon_deviation,
             overlap=icon_overlap, pair=icon_pair, result=icon_result,
             # the two picks at visibly different places on their coins, so they do not read as one point drawn twice
             picks_apart=partial(icon_picks, at=((-0.30, -0.10), (0.27, 0.07))),
             matrix_sel=partial(stop_matrix, root=None, sel_heads=True))


# ───────── flowchart furniture ─────────
def box(f, x, y, w, h, lw=4.5, r=18, z=2):
    bg = f.rect(x, y, w, h, fc="white", ec="none", lw=0, z=z, r=r * K)
    return bg, (lambda: f.rect(x, y, w, h, fc="none", ec=FRAME, lw=lw * K, z=z + 12, r=r * K))


def arrow(f, pts, lw=7, head=34, z=3, color=FRAME):
    """polyline with a filled head at its last point (canvas px)"""
    pts = np.asarray(pts, float)
    d = pts[-1] - pts[-2]
    d /= np.linalg.norm(d)
    n, base = np.array([-d[1], d[0]]), pts[-1] - d * head * K
    f.line(np.vstack([pts[:-1], base + d * 2 * K]), color=color, lw=lw * K, z=z, cap="butt", join="miter")
    f.poly([pts[-1], base + n * head * 0.52 * K, base - n * head * 0.52 * K], fc=color, ec="none", lw=0, z=z)


def pill(f, x, y, s, size=32, z=20):
    """START / END tag, in the look of the pins' name banners"""
    w, h = FK._text_w(f, s, size * K, "bold") + size * K * FK.TEXT_SCALE * 0.9, size * K * FK.TEXT_SCALE * 1.5
    f.rect(x, y, w, h, fc=INK, ec="white", lw=3 * K, z=z, r=h * 0.28, layer="text")
    f.text(x + w / 2, y + h / 2 + size * K * 0.04, s, size=size * K, color="white", weight="bold", ha="center", halo=0, z=z + 0.1)
    return w, h


def diamond(f, cx, cy, a, lw=4.5, z=4):
    f.poly([(cx - a, cy), (cx, cy - a), (cx + a, cy), (cx, cy + a)], fc="white", ec=FRAME, lw=lw * K, z=z, join="miter")
    f.text(cx, cy + 4 * K, "?", size=96 * K, weight="bold", ha="center", halo=0, z=z + 1)


# ───────── the flowchart: one row of boxed stops, one return rail ─────────
CAPS = ("Mesh overview", "Select mesh pair", "Place pin", "Pick correspondence", "Inspect deviation", "Satisfied?", "Registration + accuracy")
WS, DIA, WE, GAP, GAP_YES, BH = (430, 370, 410, 600, 450), 240, 500, 72, 118, 430
ORDER = ("overview", "matrix", "pin", "picks", "deviation")
k = lambda v: int(round(v * K))


def columns(ws=WS, dia=DIA, we=WE, gap=GAP, gap_yes=GAP_YES):
    """x of the stops, of the decision and of the result (design px)"""
    x = (W0 - (sum(ws) + dia + we + gap * len(ws) + gap_yes)) / 2
    xs = []
    for w in ws:
        xs.append(x)
        x += w + gap
    return xs, x, x + dia + gap_yes


def stop(f, draw, x, y, w, cap=None, y_cap=None, size=38, **kw):
    X, Y, Wd, Hd = k(x), k(y), k(w), k(BH)
    bg, border = box(f, X, Y, Wd, Hd)
    draw(f, X, Y, Wd, Hd, bg, **kw)
    border()
    if cap:
        caption(f, X + Wd / 2, k(y_cap), cap, size)
    return X, Y, Wd, Hd


def caption(f, x, y, s, size=38):
    f.text(x, y, s, size=size * K, ha="center", weight="semibold", halo=0)


def word(f, x, y, s, ha="center"):
    f.text(x, y, s, size=34 * K, ha=ha, weight="semibold", halo=0, color="#334155")


def flow(name, kit=RENDER, caps=CAPS, order=ORDER, ws=WS, back=(0, 1, 2, 3), result="overview", cap_size=38, **geo):
    """the generic journey: every stop once, and from the decision one rail back into each stop that can be redone.
    caps = one per stop, then the decision's and the result's. back = the stops the rail leads into.
    geo: dia / we / gap / gap_yes, the widths of the decision, the result and the spaces (design px)"""
    g = {**dict(dia=DIA, we=WE, gap=GAP, gap_yes=GAP_YES), **geo}
    xs, xd, xe = columns(ws, **g)
    n = len(order)
    y_cap, y_box = 58, 108
    y_rail = y_box + BH + 86
    f = FK.Fig(int(W0 * K), k(y_rail + 46))
    cy, a, dcx = k(y_box + BH / 2), k(g["dia"] / 2), k(xd + g["dia"] / 2)
    mids = []
    for i, key in enumerate(order):
        X, Y, Wd, Hd = stop(f, kit[key], xs[i], y_box, ws[i], caps[i], y_cap, size=cap_size)
        mids.append(X + Wd / 2)
        arrow(f, [(X + Wd, cy), (k(xs[i + 1]) if i < n - 1 else k(xd), cy)])
    diamond(f, dcx, cy, a)
    caption(f, dcx, k(y_cap), caps[n], cap_size)
    arrow(f, [(dcx + a, cy), (k(xe), cy)])
    word(f, (dcx + a + k(xe)) / 2 - 8 * K, cy - 34 * K, "yes")
    X, Y, Wd, Hd = stop(f, kit[result], xe, y_box, g["we"], caps[n + 1], y_cap, size=cap_size, end=True)
    pill(f, k(xs[0]) + 14 * K, Y + 14 * K, "START")
    pill(f, X + 14 * K, Y + 14 * K, "END")
    yr, yb, first = k(y_rail), Y + Hd, mids[min(back)]
    f.line([(dcx, cy + a), (dcx, yr), (first, yr)], color=FRAME, lw=7 * K, z=3, cap="butt", join="miter")
    for mx in (mids[i] for i in back):
        arrow(f, [(mx, yr + (3.5 * K if mx == first else 0)), (mx, yb)])
    word(f, dcx + 22 * K, (cy + a + yr) / 2 + 6 * K, "no", ha="left")
    f.save(name)


def example(name, kit=RENDER, caps=CAPS, second="P3"):
    """one run, unrolled instead of looped: the first round ends unsatisfied (the pair as loaded), the second round
    re-enters at the pin, under the same columns, and ends satisfied (registered). Measured values in both"""
    xs, xd, xe = columns()
    pin2 = next(p for p in PINS if p["name"] == second)
    y_cap, y1 = 58, 108
    y_g = y1 + BH + 64
    y2 = y_g + 66
    f = FK.Fig(int(W0 * K), k(y2 + BH + 40))
    a, dcx = k(DIA / 2), k(xd + DIA / 2)
    rows = ((y1, dict(pin=P5, state="loaded"), 0), (y2, dict(pin=pin2, state="registered"), 2))
    for y, kw, first in rows:
        cy = k(y + BH / 2)
        for i in range(first, 5):
            key = ORDER[i]
            args = {} if key in ("overview", "matrix") else {"pin": kw["pin"], **({"state": kw["state"]} if key == "deviation" else {})}
            X, Y, Wd, Hd = stop(f, kit[key], xs[i], y, WS[i], caps[i] if y == y1 else None, y_cap, **args)
            arrow(f, [(X + Wd, cy), (k(xs[i + 1]) if i < 4 else k(xd), cy)])
        diamond(f, dcx, cy, a)
    caption(f, dcx, k(y_cap), caps[5])
    cy1, cy2 = k(y1 + BH / 2), k(y2 + BH / 2)
    # not satisfied: down and back to the pin, which here is the second row
    mx = k(xs[2] + WS[2] / 2)
    arrow(f, [(dcx, cy1 + a), (dcx, k(y_g)), (mx, k(y_g)), (mx, k(y2))])
    word(f, dcx + 22 * K, (cy1 + a + k(y_g)) / 2 + 2 * K, "no", ha="left")
    arrow(f, [(dcx + a, cy2), (k(xe), cy2)])
    word(f, (dcx + a + k(xe)) / 2 - 8 * K, cy2 - 34 * K, "yes")
    X, Y, Wd, Hd = stop(f, kit["overview"], xe, y2, WE, caps[6], y2 - 50, end=True)
    pill(f, k(xs[0]) + 14 * K, k(y1) + 14 * K, "START")
    pill(f, X + 14 * K, Y + 14 * K, "END")
    f.save(name)


if __name__ == "__main__":
    out = "_draft" if Q else "fig7"
    which = [a for a in sys.argv[1:] if not a.startswith("--")] or ["a", "b", "c", "d", "f"]
    t = time.time()
    if "a" in which:
        flow(f"{out}/fig7_a_flow_thumbnails")
    if "b" in which:
        flow(f"{out}/fig7_b_flow_pictograms", kit=ICONS)
    if "c" in which:
        example(f"{out}/fig7_c_example_run")
    if "d" in which:                                   # the overlap merged into the pair-selection box (not chosen; kept for reference)
        flow(f"{out}/fig7_workflow_overlap_merged", kit=ICONS, result="result",
             order=("overview", "pair", "pin", "picks", "deviation"), ws=(390, 660, 370, 540, 420),
             caps=("Mesh overview", "Select pair, view overlap", "Place pin", "Pick correspondence", "Inspect deviation", "Satisfied?", "Registration + accuracy"),
             dia=220, we=500, gap=66, gap_yes=106)
    if "f" in which:                                   # the chosen chart: pictograms, the overlap as its own stop, result = one model + its accuracy statement
        flow(f"{'_draft' if Q else 'final'}/fig7_workflow_overlap_stop", kit=ICONS, result="result", cap_size=36,
             order=("overview", "matrix_sel", "overlap", "pin", "picks_apart", "deviation"), ws=(380, 330, 380, 350, 540, 400), back=(0, 1, 3, 4),
             caps=("Mesh overview", "Select mesh pair", "View overlap", "Place pin", "Pick correspondence", "Inspect accuracy", "Satisfied?", "Registration + accuracy"),
             dia=210, we=480, gap=60, gap_yes=104)
    print(f"{time.time() - t:.1f}s")
