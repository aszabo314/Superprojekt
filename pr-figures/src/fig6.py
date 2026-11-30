"""Figure 6 — the deviation histogram (before outline / after fill) with an active brush, next to the
pin whose brushed samples light up on the whitened terrain."""
import sys, time, numpy as np
import render as R, style as St, figkit as FK, glyphs as G, pins as PN
from scene import apply, INK, GOLD, PAL
import fig4
from fig4 import S, diff_field
from pinview import PinView, REF, MOV, COL

Q = "--quick" in sys.argv
K = 0.6 if Q else 1.0
PINS = [p for p in PN.load(S) if tuple(p["pair"]) == (0, 3)]
BRUSH = "#0891b2"


def pin_samples(pin, step=0.025, seed=1):
    """sample points on the moving mesh inside the pin + their signed deviation before/after (m)"""
    c, r = np.array(pin["centre"]), pin["radius"]
    rng = np.random.default_rng(seed + int(pin["name"][1:]))
    g = np.arange(-r, r + 1e-9, step)
    xx, yy = np.meshgrid(g, g)
    xy = np.column_stack([xx.ravel(), yy.ravel()]) + rng.uniform(-0.4, 0.4, (xx.size, 2)) * step
    xy = xy[np.hypot(xy[:, 0], xy[:, 1]) < r * 0.97] + c[:2]
    after = S.sample(diff_field(True), xy, cval=np.nan)
    before = S.sample(diff_field(False), xy, cval=np.nan)
    z = S.height(MOV, xy, True)
    ok = np.isfinite(after) & np.isfinite(before) & np.isfinite(z) & (np.abs(after) < 0.09) & (before > -0.26) & (before < 0.06)
    return np.column_stack([xy, z])[ok], after[ok], before[ok]


def chart(f, x, y, w, h, u, series, brush=None, title="Deviation histogram", ramp=True, lod=5.0, legend=True, z=3, crange=(-60.0, 60.0),
          xlabel="signed error (mm)", frame=True, ticks=None, focus=False, yaxis=True, xlim=None, ckw=None, legend_x=None):
    """GuiRail.chartJs redrawn: grey pin-stacked fill = now, dashed step outline = before registration.
    series = [(after_mm, before_mm)] per pin; brush = (lo_mm, hi_mm). returns x-mapper + range"""
    allv = np.concatenate([np.concatenate(s) for s in series])
    lo0, hi0 = min(0.0, allv.min()), max(0.0, allv.max())
    pad = max(1.0, hi0 - lo0) * 0.08
    lo, hi = lo0 - pad, hi0 + pad
    if xlim is not None:                                  # cropped axis (zero nearer the middle): what lies outside is cut off
        lo, hi = lo0, hi0 = xlim
    B, padL, padR, padT, padB = 48, 14 * u, 8 * u, 20 * u, (44 if ramp else 32) * u
    X = lambda v: x + padL + (np.asarray(v, float) - lo) / (hi - lo) * (w - padL - padR)
    axY, axT = y + h - padB, y + padT
    if frame:
        f.rect(x, y, w, h, fc="white", ec="#94a3b8", lw=2 * u, z=z, r=4 * u)
    if title:
        f.text(x + 6 * u, y + 11.5 * u, title, size=11.5 * u, weight="bold", halo=0, z=z + 3)
    bw = (hi - lo) / B
    inside = (lambda v: v[(v >= lo) & (v < hi)]) if xlim is not None else (lambda v: v)
    hist = lambda v: np.bincount(np.clip(((inside(np.asarray(v)) - lo) / bw).astype(int), 0, B - 1), minlength=B)
    H_after = [hist(a) for a, b in series]
    tot_after, tot_before = np.sum(H_after, 0), np.sum([hist(b) for a, b in series], 0)
    k = (axY - axT - 4 * u) / max(tot_after.max(), tot_before.max())
    step = St.nice_step((hi - lo) / 5)
    ticks = np.arange(np.ceil(lo / step) * step, hi + 1e-9, step) if ticks is None else np.asarray(ticks, float)
    for t in ticks:
        f.line([(X(t), axT), (X(t), axY)], color="#eef2f6", lw=1 * u, z=z + 0.1, cap="butt")
    f.rect(X(-lod), axT, X(lod) - X(-lod), axY - axT, fc="#94a3b8", ec="none", lw=0, alpha=0.18, z=z + 0.2)       # level of detection
    f.line([(X(0), axT), (X(0), axY)], color="#cbd5e1", lw=1.2 * u, z=z + 0.3, cap="butt")
    prev = np.zeros(B)
    for hgt in H_after:                                   # pin-stacked, uniform grey (#787878 @ .85)
        for b in np.where(hgt > 0)[0]:
            x0, x1 = X(lo + b * bw), X(lo + (b + 1) * bw)
            f.rect(x0, axY - (prev[b] + hgt[b]) * k, x1 - x0, hgt[b] * k, fc="#8c8c8c", ec="none", lw=0, z=z + 0.5)
        prev += hgt
    pts = [(X(lo), axY)] if xlim is None else []          # a cropped outline enters at its height, it does not start there
    for b in range(B):
        pts += [(X(lo + b * bw), axY - tot_before[b] * k), (X(lo + (b + 1) * bw), axY - tot_before[b] * k)]
    pts.append((X(hi), axY))
    f.line(pts, color="#0f172a", lw=1.25 * u, z=z + 1, dashes=(4, 3), cap="butt", join="miter", alpha=0.9)
    f.line([(x + padL, axY), (x + w - padR, axY)], color="#94a3b8", lw=1 * u, z=z + 1.1, cap="butt")
    if yaxis:
        f.line([(x + padL, axT), (x + padL, axY)], color="#94a3b8", lw=1 * u, z=z + 1.1, cap="butt")
    yt = axY
    if ramp:                                              # the colour scale IS the axis: ramp strip under it
        n = 400
        v = np.linspace(lo0, hi0, n)
        f.image(np.repeat(St.diff_color(v, crange[0], crange[1], **(ckw or {}))[None], 6, 0), X(lo0), axY + 2.2 * u, X(hi0) - X(lo0), 6.5 * u, z=z + 0.6, interp="bilinear")
        f.rect(X(lo0), axY + 2.2 * u, X(hi0) - X(lo0), 6.5 * u, fc="none", ec="#64748b", lw=0.8 * u, z=z + 0.7)
        yt = axY + 8.7 * u
    for t in ticks:
        f.line([(X(t), yt), (X(t), yt + 4 * u)], color="#94a3b8", lw=1 * u, z=z + 1.1, cap="butt")
        f.text(X(t), yt + 10.5 * u, f"{t:.0f}", size=9.5 * u, color="#475569", weight="medium", ha="center", halo=0, z=z + 3)
    if xlabel:
        f.text(x + w / 2 + padL / 2 - padR / 2, y + h - 7 * u, xlabel, size=9.5 * u, color="#475569", weight="medium", ha="center", halo=0, z=z + 3)
    if legend:
        lx, ly = (x + padL + 6 * u) if legend_x is None else X(legend_x), axT + 9 * u
        f.rect(lx, ly - 4 * u, 12 * u, 8 * u, fc="#8c8c8c", ec="none", lw=0, z=z + 3, layer="text")
        f.text(lx + 17 * u, ly, "registered", size=9.5 * u, color="#475569", weight="medium", halo=0, z=z + 3)
        f.line([(lx, ly + 14 * u), (lx + 12 * u, ly + 14 * u)], color="#0f172a", lw=1.25 * u, dashes=(4, 3), cap="butt", z=z + 3, layer="text")
        f.text(lx + 17 * u, ly + 14 * u, "before", size=9.5 * u, color="#475569", weight="medium", halo=0, z=z + 3)
    if brush:
        b0, b1 = [lo + round((v - lo) / bw) * bw for v in brush]            # the app's brush snaps to bins
        f.rect(X(b0), axT, X(b1) - X(b0), axY - axT, fc=BRUSH, ec="none", lw=0, alpha=0.13, z=z + 1.5)
        for bx in (b0, b1):
            f.line([(X(bx), axT), (X(bx), (axY + 8.7 * u) if (focus and ramp) else axY)], color=BRUSH, lw=1.6 * u, z=z + 1.6, cap="butt")
        if focus and ramp:                                # the brush keeps one slice of the spectrum: the rest of the scale steps back
            for xa, xb in ((X(lo0), X(b0)), (X(b1), X(hi0))):
                f.rect(xa, axY + 1.6 * u, xb - xa, 7.7 * u, fc="white", ec="none", lw=0, alpha=0.70, z=z + 0.8)
        brush = (b0, b1)
    return X, crange, brush, (axT, axY)


def fig6(name, pin_name="P5", az=-78, el=30, side=(-40.0, -8.0), title="Deviation histogram"):
    u = 4.5 * K
    cw, ch = 300 * u, 190 * u
    pw, ph = int(1180 * K), int(1060 * K)
    left, top = int(60 * K), int(160 * K)
    W, H = int(left + cw + 40 * K + pw + 20 * K), int(1180 * K)
    f = FK.Fig(W, H)
    data = {p["name"]: pin_samples(p) for p in PINS}
    series = [(data[n][1] * 1000, data[n][2] * 1000) for n in data]
    after_all = np.concatenate([s[0] for s in series])
    band = side
    X, rng, band, (axT, axY) = chart(f, left, top, cw, ch, u, series, brush=band, title=title)
    # the pin at its true (registered) position, in the app's colour isolation: mesh 4 drained to white with the
    # brushed samples as value-coloured dots; mesh 1 lies within centimetres of it and keeps only its gold rim
    pin = next(p for p in PINS if p["name"] == pin_name)
    px, py = int(left + cw + 40 * K), int(60 * K)
    pv = PinView(S, pin, pw, ph, az=az, el=el, half_w=0.98, wall=(0.075, 0.035), registered=True, centre_shift=(0.0, 0.06))
    f.image(pv.render("brushed", ghost_fade=1.3, white=0.70), px, py, z=1)
    off = np.array([px, py])
    pos, after, before = data[pin_name]
    sel = (after * 1000 >= band[0]) & (after * 1000 <= band[1])
    P3 = pos[sel] + [0, 0, 0.004]
    s2, zv, _ = pv.depth_at(P3)
    pix = np.clip((s2 * pv.ss).astype(int), 0, [pw * pv.ss - 1, ph * pv.ss - 1])
    vis = zv <= pv.L[MOV].depth[pix[:, 1], pix[:, 0]] + 0.03          # only mesh 4 occludes: mesh 1 is drained to a contour
    cols = St.diff_color(after[sel][vis] * 1000, rng[0], rng[1])
    order = np.argsort(-zv[vis])
    for (x, y), c in zip((s2[vis] + off)[order], cols[order]):
        f.circle((x, y), 11 * K, fc=tuple(c), ec=INK, lw=1.9 * K, z=9)
    r2, ok = pv.visible(pv.rim(MOV), eps=0.05, zref=pv.L[MOV].depth)
    f.lines(r2 + off, color=INK, lw=3.6 * K, z=8.5)
    c = pv.c
    base3 = pv.on_surface(c[:2], MOV)
    base, top = pv.scr(base3)[0] + off, pv.scr(base3 + [0, 0, 0.62])[0] + off
    G.flag(f, base, top, name=pin_name, s=1.7 * K, size=52 * K, z=11)
    f.circle(base, 8 * K, fc=INK, ec="white", lw=2.2 * K, z=11.5)
    # link: brush band -> the pin's dots
    a = np.array([float(X((band[0] + band[1]) / 2)), axT - 4 * u])
    tgt = (s2[vis] + off).mean(0) if vis.any() else pv.scr(pv.c)[0] + off
    top_i = np.argmin((s2[vis] + off)[:, 1]) if vis.any() else 0
    tgt = ((s2[vis] + off)[top_i] if vis.any() else tgt) + [-40 * K, -70 * K]
    tt = np.linspace(0, 1, 60)[:, None]
    c1, c2 = a + [0, -170 * K], np.array([tgt[0] - 330 * K, tgt[1] - 210 * K])
    bez = (1 - tt) ** 3 * a + 3 * tt * (1 - tt) ** 2 * c1 + 3 * tt ** 2 * (1 - tt) * c2 + tt ** 3 * tgt
    f.line(bez, color=BRUSH, lw=3.4 * K, z=12, halo=(2.5 * K, "white"), cap="butt")
    dv = bez[-1] - bez[-4]
    dv /= np.linalg.norm(dv)
    n = np.array([-dv[1], dv[0]])
    f.poly([tgt + dv * 8 * K, tgt - dv * 50 * K + n * 26 * K, tgt - dv * 50 * K - n * 26 * K], fc=BRUSH, ec="white", lw=2.5 * K, z=12.1)
    f.text(float(X((band[0] + band[1]) / 2)), axT - 9 * u, "brush", size=10.5 * u, color=BRUSH, weight="bold", ha="right", halo=4 * K, z=13)
    # chips
    for i, lx, ly, lab, tg3 in ((MOV, 0.66, 0.16, "Mesh 4", pv.on_surface(pv.view_xy(0.62 * pv.r, 0.35 * pv.r), MOV)),
                                (REF, 0.60, 0.90, "Mesh 1", pv.on_surface(pv.view_xy(0.30 * pv.r, -0.99 * pv.r), MOV) + [0, 0, -0.055])):
        tg = pv.scr(tg3)[0] + off
        x0, y0, w, h = FK.chip(f, px + lx * pw, py + ly * ph, lab, COL[i], size=42 * K)
        f.leader((x0 + w * 0.3, y0 + h if i == MOV else y0), tg, color=COL[i], lw=3.5 * K, dot=8 * K)
    f.save(name)
    print(f"  band {band[0]:.1f}..{band[1]:.1f} mm, {int(vis.sum())} dots on {pin_name}; x-range {rng[0]:.0f}..{rng[1]:.0f} mm; n={len(after_all)}")


# ───────── round 5: two states of one view — full spectrum (no brush) and brushed — and ways to arrange them ─────────
# round 6, print legibility — an illustrative, deliberately staged example:
#  - the axis is cropped on the left, so zero sits near the middle and the scale is not mostly blue
#  - the scale keeps a neutral zone of +-10 mm and ramps evenly to +-60 mm (the app's ramp leaves white within a
#    millimetre or two of zero, which vanishes in print)
#  - with that calmer scale the true registered deviations (mostly within +-15 mm) would leave the pin almost white,
#    so they are shown GAIN times larger, in the histogram, on the pin and in the brushed samples alike
RNG = (-60.0, 60.0)
XLIM, TICKS = (-150.0, 135.0), (-100, -50, 0, 50, 100)
CK_MM, CK_M = dict(dead=10.0, gamma=1.0), dict(dead=0.010, gamma=1.0)
HIST = dict(xlim=XLIM, ckw=CK_MM, crange=RNG)
LEGEND_X = 63.0                      # the legend moves to the empty right end; the cropped "before" peak owns the left
GAIN = 1.8
BRUSH_MM = (26.0, 56.0)
_PV, _DATA = {}, {}


def samples():
    if not _DATA:
        _DATA.update({p["name"]: pin_samples(p) for p in PINS})
    return _DATA


def series():
    d = samples()
    return [(d[n][1] * 1000 * GAIN, d[n][2] * 1000) for n in d]


def pin_in_place(f, px, py, pw, ph, band=None, pin_name="P5", half_w=0.72, az=-78, el=30, shift=0.05, chips=None, s=1.0,
                 ref_at=(0.30, -0.99), filtered=False, rng=None, dead=None):
    """the pin at its registered position, same view for both states.
    band=None: the deviation map on mesh 4 — every colour of the scale. band=(lo, hi) in mm: colour isolation,
    only the samples inside the brush keep their colour. returns the view and the dots' canvas positions.
    filtered: the brush keeps part of the MAP instead of dots: the same map, shown only where its value lies in the band,
    on the whitened surface; the positions returned are then points of the kept areas.
    rng, dead (mm): another colour range and neutral zone than RNG / CK_MM"""
    rng = RNG if rng is None else rng
    ck = CK_M if dead is None else dict(dead=dead / 1000, gamma=1.0)
    pin = next(p for p in PINS if p["name"] == pin_name)
    key = (pin_name, pw, ph, half_w, az, el, shift)
    if key not in _PV:
        _PV[key] = PinView(S, pin, pw, ph, az=az, el=el, half_w=half_w, wall=(0.075, 0.035), registered=True, centre_shift=(0.0, shift))
    pv = _PV[key]
    off = np.array([px, py])
    if band is None or filtered:
        img = pv.render("map", ghost_fade=1.3, field=(diff_field(True) * GAIN, rng[0] / 1000, rng[1] / 1000, ck),
                        band=None if band is None else (band[0] / 1000, band[1] / 1000))
    else:
        img = pv.render("brushed", ghost_fade=1.3, white=0.70)
    f.image(img, px, py, z=1)
    dots = np.zeros((0, 2))
    if band is not None and filtered:                     # the kept area nearest the histogram: the link points at that one
        from scipy import ndimage as ndi
        lab, n = ndi.label(pv.band_mask > 0.5)
        size = ndi.sum(np.ones_like(lab), lab, range(1, n + 1))
        big = [k + 1 for k in range(n) if size[k] > 0.25 * size.max()]
        k = min(big, key=lambda k: ndi.center_of_mass(lab == k)[1])
        ys, xs = np.nonzero(lab == k)
        dots = np.stack([xs, ys], 1) + off
    elif band is not None:
        pos, after, before = samples()[pin_name]
        after = after * GAIN
        sel = (after * 1000 >= band[0]) & (after * 1000 <= band[1])
        s2, zv, _ = pv.depth_at(pos[sel] + [0, 0, 0.004])
        pix = np.clip((s2 * pv.ss).astype(int), 0, [pw * pv.ss - 1, ph * pv.ss - 1])
        vis = zv <= pv.L[MOV].depth[pix[:, 1], pix[:, 0]] + 0.03          # only mesh 4 occludes: mesh 1 is drained to a contour
        cols = St.diff_color(after[sel][vis] * 1000, *RNG, **CK_MM)
        dots = s2[vis] + off
        for k in np.argsort(-zv[vis]):
            f.circle(dots[k], 12.5 * s * K, fc=tuple(cols[k]), ec=INK, lw=2.0 * s * K, z=9)
    r2, ok = pv.visible(pv.rim(MOV), eps=0.05, zref=pv.L[MOV].depth)
    f.lines(r2 + off, color=INK, lw=4.0 * s * K, z=8.5)
    base3 = pv.on_surface(pv.c[:2], MOV)
    base, top = pv.scr(base3)[0] + off, pv.scr(base3 + [0, 0, 0.56])[0] + off
    G.flag(f, base, top, name=pin_name, s=1.8 * s * K, size=54 * s * K, z=11)
    f.circle(base, 8.5 * s * K, fc=INK, ec="white", lw=2.2 * K, z=11.5)
    if chips:
        for i, (lx, ly), lab, tg3 in ((MOV, chips[0], "Mesh 4", pv.on_surface(pv.view_xy(0.66 * pv.r, 0.30 * pv.r), MOV)),
                                      (REF, chips[1], "Mesh 1", pv.on_surface(pv.view_xy(ref_at[0] * pv.r, ref_at[1] * pv.r), MOV) + [0, 0, -0.055])):
            tg = pv.scr(tg3)[0] + off
            x0, y0, w, h = FK.chip(f, px + lx * pw, py + ly * ph, lab, COL[i], size=42 * s * K, ha="center")
            f.leader((x0 + w * 0.3, y0 + h if i == MOV else y0), tg, color=COL[i], lw=3.5 * K, dot=8 * K)
    return pv, dots


def link(f, a, tgt, c1, c2, head=1.0):
    """the brush reaches into the scene: a curve from the band to the samples it keeps"""
    tt = np.linspace(0, 1, 60)[:, None]
    a, tgt, c1, c2 = (np.asarray(v, float) for v in (a, tgt, c1, c2))
    bez = (1 - tt) ** 3 * a + 3 * tt * (1 - tt) ** 2 * c1 + 3 * tt ** 2 * (1 - tt) * c2 + tt ** 3 * tgt
    f.line(bez, color=BRUSH, lw=3.6 * K, z=12, halo=(2.5 * K, "white"), cap="butt")
    dv = bez[-1] - bez[-4]
    dv /= np.linalg.norm(dv)
    n = np.array([-dv[1], dv[0]])
    f.poly([tgt + dv * 8 * K, tgt - dv * 52 * head * K + n * 27 * head * K, tgt - dv * 52 * head * K - n * 27 * head * K], fc=BRUSH, ec="white", lw=2.5 * K, z=12.1)


def row(f, x0, y0, band=None, title="Error histogram", st=None):
    """one state as a row: histogram | pin. size 2650 x 1180 (K = 1).
    st: the staging of the filtered-map version (FILTERED): its pin, colour range and neutral zone; the brush then keeps
    part of the map instead of dots"""
    u = 4.5 * K
    cw, ch = 300 * u, 190 * u
    pw, ph = int(1180 * K), int(1060 * K)
    cx, cy = x0 + int(60 * K), y0 + int(160 * K)
    hist = HIST if st is None else dict(xlim=XLIM, crange=st["rng"], ckw=dict(dead=st["dead"], gamma=1.0))
    X, _, band, (axT, axY) = chart(f, cx, cy, cw, ch, u, series(), brush=band, title=title, focus=True, ticks=TICKS, legend_x=LEGEND_X, **hist)
    px, py = int(cx + cw + 40 * K), int(y0 + 60 * K)
    if st is None:
        pv, dots = pin_in_place(f, px, py, pw, ph, band)
    else:
        pv, dots = pin_in_place(f, px, py, pw, ph, band, pin_name=st["pin"], az=st.get("az", -78), filtered=True, rng=st["rng"], dead=st["dead"])
    if band is not None:
        a = np.array([float(X((band[0] + band[1]) / 2)), axT - 4 * u])
        if st is None:
            tgt = dots[np.argmin(dots[:, 1])] + [-44 * K, -74 * K]
            link(f, a, tgt, a + [0, -170 * K], [tgt[0] - 330 * K, tgt[1] - 210 * K])
        else:                                             # over the legend, then straight down onto the middle of the kept area's upper edge
            col = dots[np.abs(dots[:, 0] - dots[:, 0].mean()) < 1.5]
            tgt = col[np.argmin(col[:, 1])] + [0, -16 * K]
            link(f, a, tgt, a + [0, -190 * K], tgt + [-40 * K, -520 * K])
        f.text(a[0], axT - 9 * u, "brush", size=10.5 * u, color=BRUSH, weight="bold", ha="right", halo=4 * K, z=13)
    return band


ROW = (2650, 1180)
# The brush as a filter of the map: the brushed state shows the same map, only where its value lies in the band, on the
# whitened surface (no dots). So that the unfiltered map has all three of blue, neutral and red to lose or keep:
#  - the scale is tighter than in the dot version: neutral within 5 mm, full colour at 45 mm (values still 1.8 x)
#  - the pin is seen from the south-west, where the blue lies in front instead of behind the rock
#  - the band takes every strong red of this pin (nothing on it exceeds 58 mm), so the kept areas have no holes
FILTERED = dict(pin="P5", az=218, rng=(-45.0, 45.0), dead=5.0)
FILTER_BRUSH = (22.0, 58.0)


def fig6_single(name, band=None, st=None):
    f = FK.Fig(int(ROW[0] * K), int(ROW[1] * K))
    row(f, 0, 0, band, st=st)
    f.save(name)


def fig6_stacked(name, band=BRUSH_MM):
    """above / below: the two histograms share one axis position, so the brush lines up with the scale above it"""
    W, H = int(ROW[0] * K), int((2 * ROW[1] - 110) * K)
    f = FK.Fig(W, H)
    row(f, 0, 0, None)
    row(f, 0, int((ROW[1] - 110) * K), band)
    f.save(name)


def column(f, x0, y0, band=None, title="Error histogram"):
    """one state as a column: pin above its histogram. size 1470 x 1900 (K = 1)"""
    u = 4.5 * K
    cw, ch = 300 * u, 190 * u
    pw, ph = int(1350 * K), int(990 * K)
    px, py = int(x0 + 60 * K), int(y0 + 10 * K)
    cx, cy = x0 + int(60 * K), y0 + int(1005 * K)
    X, _, band, (axT, axY) = chart(f, cx, cy, cw, ch, u, series(), brush=band, title=title, focus=True, ticks=TICKS, legend_x=LEGEND_X, **HIST)
    pv, dots = pin_in_place(f, px, py, pw, ph, band, half_w=0.80, shift=0.04)
    if band is not None:
        a = np.array([float(X((band[0] + band[1]) / 2)), axT - 4 * u])
        k = np.argmax(dots[:, 1] - 0.6 * np.abs(dots[:, 0] - a[0]))                 # the cluster nearest the band
        tgt = dots[k] + [18 * K, 34 * K]
        link(f, a, tgt, a + [0, -150 * K], tgt + [70 * K, 200 * K])
        f.text(a[0] - 4 * u, axT - 9 * u, "brush", size=10.5 * u, color=BRUSH, weight="bold", ha="right", halo=4 * K, z=13)
    return band


COL_SIZE = (1470, 1900)


def fig6_side(name, band=BRUSH_MM):
    """next to each other: two columns, each a pin above its histogram, so the type stays as large as in a single row"""
    gap = int(40 * K)
    W, H = int(2 * COL_SIZE[0] * K) + gap, int(COL_SIZE[1] * K)
    f = FK.Fig(W, H)
    column(f, 0, 0, None)
    column(f, int(COL_SIZE[0] * K) + gap, 0, band)
    f.line([(W / 2, 0.04 * H), (W / 2, 0.96 * H)], color="#cbd5e1", lw=2.5 * K, z=2, cap="butt")
    f.save(name)


if __name__ == "__main__":
    out = "_draft" if Q else "fig6"
    which = [a for a in sys.argv[1:] if not a.startswith("--")] or ["a", "b", "f", "d"]
    t = time.time()
    if "a" in which:
        fig6(f"{out}/fig6a_histogram_brush_negative")
    if "b" in which:
        fig6(f"{out}/fig6b_histogram_brush_positive", side=(13.0, 40.0))
    fin = "_draft" if Q else "final"
    part = [a for a in which if a in ("f", "f1", "f2", "f3")]
    if "f" in part or "f1" in part:
        fig6_single(f"{fin}/fig6_a_full_spectrum", None, FILTERED)
        fig6_single(f"{fin}/fig6_b_brushed", FILTER_BRUSH, FILTERED)
    if "d" in which:                                   # the two states as they were: the brush keeps dots, scale to 60 mm
        fig6_single(f"{out}/fig6c_full_spectrum_dots", None)
        fig6_single(f"{out}/fig6c_brushed_dots", BRUSH_MM)
    if "f" in part or "f2" in part:
        fig6_stacked(f"{fin}/fig6_stacked")
    if "f" in part or "f3" in part:
        fig6_side(f"{fin}/fig6_side_by_side")
    print(f"{time.time() - t:.1f}s")
