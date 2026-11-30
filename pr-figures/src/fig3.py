"""Figure 3 — the pair matrix next to an overview of the meshes and their pins."""
import sys, time, numpy as np
from scipy import ndimage as ndi
import render as R, style as St, figkit as FK, ui, glyphs as G, pins as PN, fill as FILL
from scene import hex2rgb, ACCENT, INK
from views import AZ, EL
from overview import S, COL, ZEX, ZS, terrain_block, to_screen, footprint_sdf, aa_band, px_scale, surface_z

Q = "--quick" in sys.argv
K = 0.6 if Q else 1.0
PINS = PN.load(S)

# the example session: meshes 2 and 4 are registered to mesh 1, the other overlapping pairs are still open
STATES = {(0, 1): ui.REG, (0, 2): ui.POS, (0, 3): ui.REG, (1, 2): ui.IMP, (1, 3): ui.POS, (2, 3): ui.IMP}
QUAL = {(0, 1): 0.92, (0, 3): 0.55}
SEL = (0, 3)


def overlap_sdf(sel, fill=False):
    """sdf of the pair's overlap on the DEM grid; fill: mesh 1's gap counts as covered (as in the final Figure 4)"""
    return np.minimum(FILL.sdf(S, sel[0]) if (fill and sel[0] == 0) else S.sdf(sel[0]), S.sdf(sel[1]))


def overview(W, H, az=-62, el=36, ss=2, sel=SEL, pins=True, registered=((0, 1), (0, 3)), rings=True, strong=False, fill=False,
             pole=1.9, margin=0.07, colors=None):
    z, m = S.union()
    xy = S.px2xy(np.argwhere(m)[::300, ::-1] + 0.5)
    Pf = np.column_stack([xy, S.sample(np.where(m, z, 0), xy, cval=0.0)])
    Pf = np.concatenate([Pf + [0, 0, 1.2], Pf * [1, 1, 0] + [0, 0, float(np.nanmin(z)) - 0.6]]) * ZS
    cam = R.Camera.fit(W, H, Pf, az, el, fov=30, margin=margin, ss=ss)
    show = [p for p in PINS if tuple(p["pair"]) in registered] if pins else []

    def extra(img, L, P):
        if sel is not None:                       # the selected pair's overlap, in the UI's selection blue
            sa = np.where(L.mask, S.sample(FILL.sdf(S, sel[0]) if (fill and sel[0] == 0) else S.sdf(sel[0]), P[..., :2], cval=-9.0), -9.0)
            sb = np.where(L.mask, S.sample(S.sdf(sel[1]), P[..., :2], cval=-9.0), -9.0)
            ov = np.minimum(sa, sb) - 0.05            # true overlap: holes count (unless the gap is closed, as in the final Figure 4)
            R.over(img, hex2rgb(ACCENT), (0.34 if strong else 0.13) * (ov > 0))
            if strong:                            # a line just inside the area, clear of the footprint outlines it follows
                d = (ov - 0.34) / px_scale(ov, L.mask)
                R.over(img, (1, 1, 1), 0.85 * aa_band(d, 8.5 * ss) * L.mask)
                R.over(img, hex2rgb(ACCENT), aa_band(d, 4.6 * ss) * L.mask)
        for p in show if rings else ():           # pin areas draped on the terrain (duplex: white under ink)
            c = np.array(p["centre"])
            sd = p["radius"] * 1.5 - np.hypot(P[..., 0] - c[0], P[..., 1] - c[1])
            d = sd / px_scale(sd, L.mask)
            R.over(img, (1, 1, 1), 0.55 * (sd > 0) * L.mask)
            R.over(img, (1, 1, 1), 0.9 * aa_band(d, 6.5 * ss) * L.mask)
            R.over(img, hex2rgb(INK), aa_band(d, 3.0 * ss) * L.mask)

    img, L, P, full = terrain_block(cam, extra=extra, colors=colors)
    sh = St.drop_shadow(full, ss, dx=0, dy=16, blur=22, strength=0.30)
    page = np.ones_like(img) * (1 - sh)[..., None]
    page[full] = img[full]
    marks = []
    for p in show:
        c = np.array(p["centre"])
        c[2] = float(surface_z(c[None, :2])[0])
        marks.append((to_screen(cam, c)[0], to_screen(cam, c + [0, 0, pole])[0], p))
    return R.down(page, ss), cam, marks


def fig3(name, sel=SEL, states=STATES, qual=QUAL, legend=True, registered=((0, 1), (0, 3)), az=-62, el=36,
         title="Pair matrix", final=False, oh=1050, pin_s=1.7, pole=2.5, root=0, sel_heads=False, pins=True, colors=None, heads=None,
         mu=5.2, canvas=None, ov=1.0):
    """pins=False: the overview carries no pins. colors: footprint colours in the overview, heads: swatch colours in the
    matrix (each a list per mesh; default = the identity colours).
    mu: size of the matrix (figure px per CSS px). canvas=(W, H): the figure keeps that size whatever the matrix needs;
    the panel is centred in the height and floats over the overview, which stays at the right edge, ov times its size"""
    u = mu * K
    mw, mh = ui.matrix_size(4, u)
    pw, ph = mw + 12 * u, mh + 30 * u
    left = int(60 * K)
    ow, oh = int(1640 * ov * K), int(oh * ov * K)
    xo = left + pw - int(30 * K)
    W, H = int(xo + ow - 40 * K), int(1350 * K)
    if canvas is not None:
        W, H = int(canvas[0] * K), int(canvas[1] * K)
        xo = int(W - ow + 40 * ov * K)
    f = FK.Fig(W, H)
    ov_kw = dict(rings=False, strong=True, fill=True, pole=pole, margin=0.05) if final else {}
    img, cam, marks = overview(ow, oh, sel=sel, registered=registered, az=az, el=el, pins=pins, colors=colors, **ov_kw)
    oy = int(120 * K) if canvas is None else int((H - oh) / 2 + 20 * K)
    f.image(img, xo, oy, z=1)
    for base, top, p in marks:
        G.mini_pin(f, base + [xo, oy], top + [xo, oy], s=pin_s * K)
    py = int(150 * K) if canvas is None else int((H - ph) / 2)
    if canvas is not None:                            # the panel lies over the overview: a soft shadow lifts it off
        for k in range(6):
            f.rect(left - k * 2 * K, py - k * 2 * K + 8 * K, pw + k * 4 * K, ph + k * 4 * K, fc="#0f172a", ec="none", lw=0, alpha=0.035, z=1.5, r=(4 + k) * u)
    bx, by = ui.panel(f, left, py, pw, ph, title, u, size=9.5 if final else 10)
    rects = ui.matrix(f, bx, by, u, heads or COL, states, root=root, sel=sel, quality=qual, sel_heads=sel_heads)
    if sel is not None:
        cx, cy, cw, ch = rects[sel]
        ui.cursor(f, cx + 0.56 * cw, cy + 0.52 * ch, 112 * K * mu / 5.2)
        # link: the clicked cell <-> the pair's overlap in the overview
        d = ndi.distance_transform_edt(overlap_sdf(sel, final) > 0.3)
        iy, ix = np.unravel_index(np.argmax(d), d.shape)
        c = S.px2xy(np.array([[ix + 0.5, iy + 0.5]]))[0]
        tgt = to_screen(cam, np.array([c[0], c[1], float(surface_z(c[None])[0])]))[0] + [xo, oy]
        a = np.array([cx + cw + 5 * u, cy + ch * 0.3])
        t = np.linspace(0, 1, 80)[:, None]
        c1 = a + [0.35 * (tgt[0] - a[0]), -260 * K]
        c2 = np.array([tgt[0] - 160 * K, tgt[1] - 330 * K])
        curve = (1 - t) ** 3 * a + 3 * t * (1 - t) ** 2 * c1 + 3 * t ** 2 * (1 - t) * c2 + t ** 3 * tgt
        f.line(curve, color=ACCENT, lw=3.6 * K, z=9, halo=(2.5 * K, "white"), cap="butt")
        f.circle(tgt, 19 * K, fc=ACCENT, ec="white", lw=3.5 * K, z=9.5)
    if legend:
        ly = py + ph + 72 * K
        cs = 13 * u
        for k, (st, lab) in enumerate([(ui.REG, "registered"), (ui.POS, "can be registered"), (ui.IMP, "no overlap")]):
            yy = ly + k * 98 * K
            fc, ec, lw = {ui.REG: ("#4a5262", "#0f172a", 1), ui.POS: ("white", ui.SLATE, 1.5), ui.IMP: ("#e3e8ee", "none", 0)}[st]
            f.rect(left, yy - cs / 2, cs, cs, fc=fc, ec=ec, lw=lw * u, r=2 * u, layer="text", z=5)
            f.text(left + cs + 16 * K, yy + 2 * K, lab, size=38 * K, weight="medium", color="#334155", halo=0)
    f.save(name)


if __name__ == "__main__":
    out = "_draft" if Q else "fig3"
    which = [a for a in sys.argv[1:] if not a.startswith("--")] or ["a", "b", "f", "v", "p"]
    t = time.time()
    if "a" in which:
        fig3(f"{out}/fig3a_matrix_overview")
    if "b" in which:
        fig3(f"{out}/fig3b_matrix_overview_view2", az=-128, el=34)
    # renamed header, overlap highlighted, steeper view; no mesh is singled out, the selected pair's two heads are blue, no cell legend
    FINAL = dict(title="Registration matrix", final=True, az=AZ, el=EL, oh=1150, pin_s=2.5, pole=3.4, legend=False, root=None, sel_heads=True)
    # no pins, and every registered cell in one shade. Mesh 2's green runs right beside the selection blue of the overlap,
    # so in this figure it is a brown (swatch and footprint alike): warm like the other three, nothing left that reads as blue's neighbour
    PLAIN = dict(pins=False, qual={}, **FINAL)
    BROWN, GREY = "#8f5f2a", "#737373"
    warm = [COL[0], BROWN, COL[2], COL[3]]
    # the matrix is the subject: about one and a half times its first size on the same canvas, lying over the overview's left end
    LARGE = dict(mu=7.6, canvas=(2420, 1350))
    if "f" in which:
        fig3(f"{'_draft' if Q else 'final'}/fig3_registration_matrix", colors=warm, heads=warm, **LARGE, **PLAIN)
    if "v" in which:                                   # other answers to the green: mesh 2 grey; colour only for the selected pair
        grey = [COL[0], GREY, COL[2], COL[3]]
        fig3(f"{out}/fig3d_mesh2_grey", colors=grey, heads=grey, **PLAIN)
        fig3(f"{out}/fig3d_selected_pair_in_colour", colors=[COL[0], GREY, GREY, COL[3]], **PLAIN)
        # other sizes: the matrix at its first size; the large matrix with the overview reduced so that less of it is covered
        fig3(f"{out}/fig3e_small_matrix", colors=warm, heads=warm, **PLAIN)
        fig3(f"{out}/fig3e_large_matrix_meshes_smaller", colors=warm, heads=warm, ov=0.86, **LARGE, **PLAIN)
    if "p" in which:                                   # with pins, two cell shades and the green footprint
        fig3(f"{out}/fig3c_registration_matrix_with_pins", **FINAL)
    print(f"{time.time() - t:.1f}s")
