"""Rejected designs for the overview of the mesh ensemble, as symbolic screenshots: the pair list, the node-link
diagram, transparency, the depth-complexity overlay. All of them show one staged ensemble: the four study scans plus
four fabricated ones, so that the pair count is large enough to matter and some places are covered five times."""
import sys, time, itertools
import numpy as np
from scipy import ndimage as ndi
import meshio, render as R, style as St, figkit as FK, ui
from scene import apply, hex2rgb, RES, TEXT, ACCENT
from views import AZ, EL
from overview import S, COL, ZEX, ZS, footprint_sdf, aa_band, px_scale

Q = "--quick" in sys.argv
K = 0.6 if Q else 1.0
W0, H0 = 1800, 1350
COL8 = COL + ["#0072B2", "#56B4E9", "#7E57C2", "#8B5E3C"]
# fabricated scans: (footprint copied from mesh, turn deg, scale, mirrored, centre xy, slope (dz/dx, dz/dy), lift m)
FAKE8 = [(3, -75, 1.0, False, (2.0, -3.0), (0.030, -0.018), 0.08),
         (1, 140, 1.5, False, (6.0, 2.5), (-0.022, 0.026), -0.06),
         (2, 20, 0.8, True, (9.0, -1.0), (0.015, 0.034), 0.12),
         (3, 160, 0.9, False, (-5.0, -9.0), (-0.028, -0.012), -0.10)]
# four meshes as in the real data, but 2-4 enlarged and pushed together until all four meet in the middle
FAKE4 = [(1, 0, 1.7, False, (4.5, 3.5), (0.030, -0.018), 0.08),
         (2, 0, 1.0, False, (-0.5, 0.5), (-0.022, 0.026), -0.06),
         (3, 0, 1.15, False, (3.5, 2.0), (0.015, 0.034), 0.12)]
# ensemble: (study scans kept as they are, fabricated scans added). --set=NAME picks one
SETS = {"eight": (4, FAKE8), "six": (4, FAKE8[:2]), "five": (4, FAKE8[:1]), "four_real": (4, []), "four_staged": (1, FAKE4)}
SET = next((a[6:] for a in sys.argv if a.startswith("--set=")), "eight")
GO = "--numbers" not in sys.argv                    # lists end in a go-to button; --numbers: in the overlap area, as they first did
REAL, FAKE = SETS[SET]
N = REAL + len(FAKE)
# the overlap shown as selected in the collected set (--select=A-B, mesh numbers): meshes 2 and 4, a pair the study data has too
PICK = next((tuple(sorted(int(v) - 1 for v in a[9:].split("-"))) for a in sys.argv if a.startswith("--select=")), (1, 3))
MIN_OVERLAP = 3.0          # m2 two scans must share to count as overlapping
MUTE, LINE, SLATE = "#b3bdca", "#e2e7ee", "#475569"
_E, _PH = {}, {}


def use(name):
    """switch to another ensemble"""
    global SET, REAL, FAKE, N
    SET = name
    REAL, FAKE = SETS[name]
    N = REAL + len(FAKE)
    _E.clear()


def ensemble():
    """DEMs (m, nan outside the scan) of the ensemble's scans on the common grid. Kept scans: the study scans as loaded.
    Fabricated: the blended terrain cut to a moved copy of a real footprint and set slightly askew, as one more unregistered scan would lie"""
    if "z" not in _E:
        zu, mu = S.union()
        n = S.npx
        jj, ii = np.meshgrid(np.arange(n), np.arange(n))
        XY = S.px2xy(np.stack([jj.ravel() + 0.5, ii.ravel() + 0.5], 1)).reshape(n, n, 2)
        rng = np.random.default_rng(7)
        Z = []
        for i in range(REAL):
            d = S.dem(i, False)
            m = np.isfinite(d)
            if i == 0:                                        # mesh 1's scan gap closed with the blended terrain, as in the final Figure 4
                gap = (footprint_sdf(0) > 0) & mu & ~m
                d, m = np.where(gap, zu, d), m | gap
            Z.append(np.where(m, R.nblur(d, m, 0.05 / RES)[0], np.nan).astype(np.float32))
        for src, rot, sc, mir, c, slope, lift in FAKE:
            sd = footprint_sdf(src)
            ys, xs = np.where(sd > 0)
            c0 = S.px2xy(np.array([[xs.mean(), ys.mean()]]))[0]
            a, d = np.radians(rot), XY - c
            q = np.stack([np.cos(a) * d[..., 0] + np.sin(a) * d[..., 1], np.cos(a) * d[..., 1] - np.sin(a) * d[..., 0]], -1) / sc
            if mir:
                q[..., 0] *= -1
            m = (S.sample(sd, q + c0, cval=-9.0) > 0) & mu
            warp = R.gblur(rng.standard_normal((n, n)).astype(np.float32), 2.5 / RES)
            Z.append(np.where(m, zu + d @ np.asarray(slope) + lift + warp * (0.05 / warp.std()), np.nan).astype(np.float32))
        _E["z"] = Z
    return _E["z"]


def overlaps():
    """area (m2) every pair of scans shares"""
    if "A" not in _E:
        M = [np.isfinite(z) for z in ensemble()]
        _E["A"] = {(i, j): float((M[i] & M[j]).sum()) * RES * RES for i, j in itertools.combinations(range(N), 2)}
    return _E["A"]


def photos():
    """every scan's photo as a top-down map on the common grid: the scan in its natural colour. Kept scans carry their own
    texture where they lie as loaded; mesh 1's closed gap and the fabricated scans carry what the study scans photographed
    at that place. Filled outward, so that a sheet's rim samples cleanly"""
    if not _PH:
        cam, own, reg = S.topcam(), [], []
        for i in range(S.n):
            tex = meshio.texture(S.M[i], 8192)
            for V, maps in ((S.V[i], own), (apply(S.T[i], S.V[i]), reg)):
                L = R.rasterize(cam, V, S.F[i])
                t = meshio.sample_tex(tex, L.attr(S.M[i].VT, S.M[i].FT))
                maps.append(np.where(L.mask, St.tex_norm(t, L.mask, lo=0.36, hi=1.02, p=(2, 99.5)), np.nan).astype(np.float32))
        u = np.full_like(own[0], np.nan)
        for i in (0, 3, 1, 2):                                # the blended terrain's own priority
            u = np.where(np.isnan(u), reg[i], u)
        _PH["own"], _PH["union"] = own, u
    if "p" not in _E:
        out = []
        for k in range(N):
            p = np.where(np.isnan(_PH["own"][k]), _PH["union"], _PH["own"][k]) if k < REAL else _PH["union"]
            ok = np.isfinite(p)
            for sig in (0.25, 1.0, 4.0):                          # ground no scan photographed: a smooth continuation, not a smear
                b, w = R.nblur(np.where(ok, p, 0), ok, sig / RES)
                new = ~ok & (w > 0.02)
                p, ok = np.where(new, b, p), ok | new
            idx = ndi.distance_transform_edt(np.isnan(p), return_distances=False, return_indices=True)
            out.append(p[idx[0], idx[1]])
        _E["p"] = out
    return _E["p"]


# ───────── 3D: every scan as its own sheet, combined per pixel ─────────
def camera(W, H, ss=2, margin=0.05, zoom=1.0, crowd=4):
    """the shared view on the whole ensemble; zoom > 1 moves in on the place where at least `crowd` scans pile up"""
    zu, mu = S.union()
    xy = S.px2xy(np.argwhere(mu)[::300, ::-1] + 0.5)
    P = np.column_stack([xy, S.sample(np.where(mu, zu, 0), xy, cval=0.0)]) * ZS
    cam = R.Camera.fit(W, H, P, AZ, EL, fov=30, margin=margin, ss=ss)
    if zoom == 1.0:
        return cam
    c = S.px2xy(np.argwhere(sum(np.isfinite(z).astype(int) for z in ensemble()) >= crowd)[:, ::-1] + 0.5).mean(0)
    tgt = [c[0], c[1], float(S.sample(np.where(mu, zu, 0), c[None], cval=0.0)[0]) * ZEX]
    return R.Camera.orbit(W, H, tgt, np.linalg.norm(cam.eye - cam.target) / zoom, AZ, EL, fov=30, ss=ss)


def sheets(cam, step=2, photo=False):
    """every scan rasterized on its own: (view depth, grey shading) at ss resolution. photo: the grey is the scan's photo, shaded"""
    out = []
    P = photos() if photo else None
    for k, z in enumerate(ensemble()):
        m = np.isfinite(z)
        idx = ndi.distance_transform_edt(~m, return_distances=False, return_indices=True)
        zf = z[idx[0], idx[1]]                                # nearest-valid fill: rim normals come from the surface, not from the cut
        V, F, _ = S.grid_mesh(zf, m, step)
        gy, gx = np.gradient(zf[::step, ::step], RES * step)
        vn = np.stack([-gx * ZEX, gy * ZEX, np.ones_like(gx)], -1).reshape(-1, 3)
        vn /= np.linalg.norm(vn, axis=1, keepdims=True)
        L = R.rasterize(cam, V * ZS, F)
        g = St.clay(L, St.pix_normals(L, vn), cam, lo=0.55, hi=1.0, ao_m=(0.25, 1.0), ao_k=(0.30, 0.35))
        if photo:
            g = np.where(L.mask, S.sample(P[k], L.attr(V)[..., :2], cval=1.0), 1.0) * (0.30 + 0.70 * g)
        out.append((L.depth, g))
    return out


def mark(img, cam, sel, tint=0.2, line=8, back=15):
    """the selected pair's overlap in the UI's selection blue, as in Figure 3: a tint and a white-backed line around the area.
    Staged: it lies on the first mesh's sheet and is drawn over everything, whatever covers the place"""
    Z = ensemble()
    m = R.gblur((np.isfinite(Z[sel[0]]) & np.isfinite(Z[sel[1]])).astype(np.float32), 0.18 / RES) > 0.5
    sd = ((ndi.distance_transform_edt(m) - ndi.distance_transform_edt(~m)) * RES).astype(np.float32)
    idx = ndi.distance_transform_edt(~np.isfinite(Z[sel[0]]), return_distances=False, return_indices=True)
    V, F, _ = S.grid_mesh(Z[sel[0]][idx[0], idx[1]], sd > -1.0, 2)
    L = R.rasterize(cam, V * ZS, F)
    ov = np.where(L.mask, S.sample(sd, L.attr(V)[..., :2], cval=-9.0), -9.0)
    d = ov / px_scale(ov, L.mask)
    on = L.mask & (ov > -0.5)                                 # clear of the carrier's own rim
    R.over(img, hex2rgb(ACCENT), tint * np.clip(d + 0.5, 0, 1) * on)
    R.over(img, (1, 1, 1), 0.9 * aa_band(d, back * K * cam.ss) * on)
    R.over(img, hex2rgb(ACCENT), aa_band(d, line * K * cam.ss) * on)


def stack(W, H, mode, alpha=0.5, gel=0.5, body=0.15, zoom=1.0, step=2, crowd=4, sel=None, natural=False, **look):
    """'transparency': all sheets alpha-blended in depth order, each in its identity colour (natural: in its own photo, no tint).
    'depth': the front sheet in grey; every sheet hidden behind it lays its colour over it like a gel ('mix': as one averaged tint).
    sel: the pair whose overlap is marked as selected (look: tint, line, back of `mark`)"""
    cam = camera(W, H, zoom=zoom, crowd=crowd)
    sh = sheets(cam, step, natural)
    tint = np.stack([hex2rgb(c) for c in COL8])
    img = np.ones(sh[0][0].shape + (3,), np.float32)
    for y in range(0, img.shape[0], 256):                     # in strips: the per-pixel sort needs N index images
        D = np.stack([d[y:y + 256] for d, _ in sh])
        order = np.argsort(-D, axis=0)                        # far to near, empty (inf) first
        there = np.isfinite(np.take_along_axis(D, order, 0))
        G = np.take_along_axis(np.stack([g[y:y + 256] for _, g in sh]), order, 0)
        out = img[y:y + 256]
        if mode == "transparency":
            for r in range(N):
                a = (alpha * there[r])[..., None]
                out[:] = out * (1 - a) + G[r][..., None] * (1.0 if natural else body + (1 - body) * tint[order[r]]) * a
            continue
        c = np.repeat(G[-1][..., None], 3, 2)
        if mode == "depth":
            for r in range(N - 1):
                c *= np.where(there[r][..., None], 1 - gel * (1 - tint[order[r]]), 1.0)
        else:
            k = there[:-1].sum(0)[..., None]
            mean = sum(there[r][..., None] * tint[order[r]] for r in range(N - 1)) / np.maximum(k, 1)
            a = np.where(k > 0, 1 - (1 - gel) ** k, 0)
            c = c * (1 - a) + c * mean * a
        out[there[-1]] = c[there[-1]]
    if sel is not None:
        mark(img, cam, sel, **look)
    return R.down(img, cam.ss)


def frame(f, m=40):
    x, y, w, h = m * K, m * K, f.W - 2 * m * K, f.H - 2 * m * K
    f.rect(x, y, w, h, fc="white", ec=ui.SLATE, lw=5 * K, z=1, r=14 * K)
    return x, y, w, h


def view3d(name, mode, framed=False, **kw):
    """framed: the view fills the same panel frame as the list and the graph, so a zoomed view has a clear edge"""
    f = FK.Fig(int(W0 * K), int(H0 * K))
    if framed:
        x, y, w, h = frame(f)
        f.image(stack(int(w), int(h), mode, **kw), x, y, z=2).set_clip_path(f.rect(x, y, w, h, fc="none", ec=ui.SLATE, lw=5 * K, z=3, r=14 * K))
    else:
        f.image(stack(f.W, f.H, mode, **kw))
    f.save(name)


# ───────── the pair list / tree ─────────
def pale(c, k=0.68):
    return tuple(1 - (1 - hex2rgb(c)) * (1 - k))


def mesh_name(f, x, y, i, size, on=True, weight="semibold"):
    s = size * FK.TEXT_SCALE
    sq = 0.74 * s
    f.rect(x, y - sq / 2, sq, sq, fc=COL8[i] if on else pale(COL8[i]), ec="none", lw=0, r=0.2 * sq, z=4)
    f.text(x + sq + 0.34 * s, y + 0.04 * s, f"Mesh {i + 1}", size=size, weight=weight, color=TEXT if on else MUTE, halo=0)


def bar(f, x, y, w, h, share, value, size, xr, go=False, sel=False):
    """overlap as a bar plus its number; no overlap = the empty track and a dash.
    go: the row ends in a go-to button in the app's blue (.cw-goto) instead of the number; pale and inert without overlap.
    sel: the row is the selected one, so track and button turn white against its blue ground"""
    f.rect(x, y - h / 2, w, h, fc="white" if sel else "#edf0f4", ec="none", lw=0, z=4, r=h / 2)
    if share > 0:
        f.rect(x, y - h / 2, max(h, w * share), h, fc=SLATE, ec="none", lw=0, z=4.1, r=h / 2)
    if not go:
        f.text(xr, y + 0.04 * size, value, size=size, weight="medium", color="#334155" if share > 0 else MUTE, ha="right", halo=0)
        return
    bh = 1.12 * size * FK.TEXT_SCALE
    bw, a, ink = 1.7 * bh, 0.19 * bh, ACCENT if share > 0 else "#c3ccd8"
    f.rect(xr - bw, y - bh / 2, bw, bh, fc="white" if sel else "#e8effc" if share > 0 else "#f6f8fa", ec=ACCENT if share > 0 else "#d5dbe4", lw=0.055 * bh, z=4, r=0.2 * bh)
    tip = xr - bw / 2 + 0.25 * bw
    f.line([(tip - 0.5 * bw, y), (tip, y)], color=ink, lw=0.1 * bh, z=4.2)
    f.line([(tip - a, y - a), (tip, y), (tip - a, y + a)], color=ink, lw=0.1 * bh, z=4.2)


def head(f, x, y, w, hh, cols, size, s=1.0):
    f.rect(x + 3 * K, y + 3 * K, w - 6 * K, hh, fc="#f8fafc", ec="none", lw=0, z=1.5)
    f.line([(x + 3 * K, y + hh + 3 * K), (x + w - 3 * K, y + hh + 3 * K)], color="#cbd5e1", lw=2.5 * K, z=2, cap="butt")
    for cx, lab, ha in cols:
        f.text(cx, y + hh / 2 + 4 * s * K, lab, size=size, color="#64748b", weight="medium", ha=ha, halo=0)


def cut(f, n0, t0, x, y, w, h):
    """clip everything drawn since (n0, t0) to a box: the rows run out under the panel's lower edge"""
    box = FK.Rectangle((x, y), w, h, transform=f.ax.transData)
    for a in f.gfx_artists[n0:] + f.text_artists[t0:]:
        a.set_clip_path(box)


def scrollbar(f, x, y, h, share, wd):
    f.rect(x, y, wd, h, fc="#edf0f4", ec="none", lw=0, z=4, r=wd / 2)
    f.rect(x, y, wd, h * share, fc="#94a3b8", ec="none", lw=0, z=4.1, r=wd / 2)


def pair_list(name, show=None, s=1.0, head_h=66, cols=(44, 380, 740, 250, 44), sb=(44, 16), go=False, sel=None):
    """one row per pair: a mesh's partners are spread over the whole list.
    show: rows in view (None = all 28, no scrollbar); s: glyph scale; cols: name, name, bar start from the left, bar end, number from the right;
    sel: the pair whose row is the selected one, in the app's selection blue (.lm-row-sel)"""
    f = FK.Fig(int(W0 * K), int(H0 * K))
    x, y, w, h = frame(f)
    A = overlaps()
    top = max(A.values())
    hh, size = head_h * K, 24 * s * K
    xa, xb, x0, x1, xr = x + cols[0] * K, x + cols[1] * K, x + cols[2] * K, x + w - cols[3] * K, x + w - cols[4] * K
    head(f, x, y, w, hh, [(xa, "MESH", "left"), (xb, "MESH", "left"), (x0, "OVERLAP", "left"), (xr, "m²", "right")][:3 if go else 4], 23 * s * K, s)
    p = (h - hh - 10 * K) / (show or len(A))
    n0, t0 = len(f.gfx_artists), len(f.text_artists)
    for k, (i, j) in enumerate(sorted(A)[:int(np.ceil(show or len(A)))]):
        cy = y + hh + 5 * K + (k + 0.5) * p
        on = A[(i, j)] > MIN_OVERLAP
        if k:
            f.line([(x + 24 * K, cy - p / 2), (x + w - (24 if show is None else sb[0] + 30) * K, cy - p / 2)], color=LINE, lw=1.5 * s * K, z=2, cap="butt")
        if (i, j) == sel:
            rx, ry, rw, rh = x + 18 * K, cy - p / 2 + 2 * s * K, w - 36 * K, p - 4 * s * K
            f.rect(rx - 2 * s * K, ry - 2 * s * K, rw + 4 * s * K, rh + 4 * s * K, fc="none", ec=ACCENT, lw=7 * s * K, z=2.4, r=7 * s * K, alpha=0.35)
            f.rect(rx, ry, rw, rh, fc="#e8effc", ec=ACCENT, lw=3 * s * K, z=2.5, r=5 * s * K)
        mesh_name(f, xa, cy, i, size, on)
        mesh_name(f, xb, cy, j, size, on)
        bar(f, x0, cy, x1 - x0, 15 * s * K, A[(i, j)] / top if on else 0, f"{A[(i, j)]:.0f}" if on else "–", size, xr, go, (i, j) == sel)
    if show is not None:
        cut(f, n0, t0, x, y + hh, w, h - hh - 3 * K)
        scrollbar(f, x + w - sb[0] * K, y + hh + 16 * K, h - hh - 32 * K, show / len(A), sb[1] * K)
    f.save(name)


def pair_tree(name, show=28, s=1.0, head_h=66, cols=(44, 84, 170, 620, 300, 94), sb=(44, 16), go=False):
    """one branch per mesh with all its partners: every pair appears twice and the list no longer fits the panel"""
    f = FK.Fig(int(W0 * K), int(H0 * K))
    x, y, w, h = frame(f)
    A = overlaps()
    top = max(A.values())
    area = lambda i, j: A[(min(i, j), max(i, j))]
    hh, size, t = head_h * K, 24 * s * K, 9 * s * K
    xc, xa, xb, x0, x1, xr = x + cols[0] * K, x + cols[1] * K, x + cols[2] * K, x + cols[3] * K, x + w - cols[4] * K, x + w - cols[5] * K
    head(f, x, y, w, hh, [(xc, "MESH", "left"), (x0, "OVERLAP", "left"), (xr, "m²", "right")][:2 if go else 3], 23 * s * K, s)
    rows = [(i, j) for i in range(N) for j in [None] + [j for j in range(N) if j != i]]
    p = (h - hh - 10 * K) / show
    n0, t0 = len(f.gfx_artists), len(f.text_artists)
    for k, (i, j) in enumerate(rows[:int(np.ceil(show))]):
        cy = y + hh + 5 * K + (k + 0.5) * p
        if k:
            f.line([(x + 24 * K, cy - p / 2), (x + w - (sb[0] + 30) * K, cy - p / 2)], color=LINE, lw=1.5 * s * K, z=2, cap="butt")
        if j is None:
            f.poly([(xc, cy - 0.6 * t), (xc + 2 * t, cy - 0.6 * t), (xc + t, cy + 0.9 * t)], fc="#64748b", ec="none", lw=0, z=4)
            mesh_name(f, xa, cy, i, size, weight="bold")
            continue
        on = area(i, j) > MIN_OVERLAP
        f.line([(xc + t, cy - p / 2), (xc + t, cy), (xb - 16 * s * K, cy)], color="#cbd5e1", lw=2.5 * s * K, z=3, cap="butt", join="miter")
        mesh_name(f, xb, cy, j, size, on)
        bar(f, x0, cy, x1 - x0, 15 * s * K, area(i, j) / top if on else 0, f"{area(i, j):.0f}" if on else "–", size, xr, go)
    if show % 1:
        cut(f, n0, t0, x, y + hh, w, h - hh - 3 * K)
    scrollbar(f, x + w - sb[0] * K, y + hh + 16 * K, h - hh - 32 * K, show / len(rows), sb[1] * K)
    f.save(name)


# ───────── the node-link diagram ─────────
def spring(A, box, iters=600, seed=5):
    """Fruchterman-Reingold on the overlap edges, stretched to the box (x0, y0, x1, y1)"""
    P = np.random.default_rng(seed).standard_normal((N, 2))
    E = np.zeros((N, N))
    for (i, j), a in A.items():
        E[i, j] = E[j, i] = a > MIN_OVERLAP
    for t in range(iters):
        d = P[:, None] - P[None]
        r = np.linalg.norm(d, axis=-1) + 1e-9
        F = (d / r[..., None] ** 2 * (1 - np.eye(N))[..., None]).sum(1) - (d * (E * r)[..., None]).sum(1)
        P += F / np.maximum(np.linalg.norm(F, axis=1, keepdims=True), 1e-9) * 0.1 * (1 - t / iters)
    lo, hi = P.min(0), P.max(0)
    return np.array(box[:2]) + (P - lo) / (hi - lo) * (np.array(box[2:]) - box[:2])


def node_link(name, layout="circle", r=66, lw=(3.5, 9, 4), ring=(0.40, 0.405), inset=(2.4, 2.2), a0=90, centre=(0.5, 0.5), sel=None):
    """meshes as nodes, overlap as an edge, no overlap as a muted edge.
    r: node radius; lw: thinnest edge, extra for the largest overlap, muted edge; ring / inset: where the circle / the spring layout sits;
    sel: the pair whose edge is the selected one: selection blue with the glow of the matrix's selected cell, above the other edges"""
    f = FK.Fig(int(W0 * K), int(H0 * K))
    x, y, w, h = frame(f)
    A = overlaps()
    top = max(A.values())
    g, r = r / 66 * K, r * K
    if layout == "circle":
        a = np.radians(a0 - 360 / N * np.arange(N))
        P = np.array([x + w * centre[0], y + h * centre[1]]) + np.stack([np.cos(a) * ring[0] * w, -np.sin(a) * ring[1] * h], 1)
    else:
        P = spring(A, (x + inset[0] * r, y + inset[1] * r, x + w - inset[0] * r, y + h - inset[1] * r))
    for (i, j), a in A.items():
        if (i, j) == sel:
            e = (lw[0] + lw[1] * a / top) * K
            f.line([P[i], P[j]], color="white", lw=e + 30 * g, z=5, cap="butt")
            f.line([P[i], P[j]], color=ACCENT, lw=e + 20 * g, z=5.1, cap="butt", alpha=0.35)
            f.line([P[i], P[j]], color=ACCENT, lw=e, z=5.2, cap="butt")
        elif a > MIN_OVERLAP:
            f.line([P[i], P[j]], color="#334155", lw=(lw[0] + lw[1] * a / top) * K, z=4, cap="butt")
        else:
            f.line([P[i], P[j]], color="#c3ccd8", lw=lw[2] * K, z=3, cap="butt", dashes=(2.4, 2.0))
    for i in range(N):
        f.circle(P[i], r, fc="white", ec="white", lw=10 * g, z=6)
        f.circle(P[i], r - 9 * g, fc="white", ec=COL8[i], lw=18 * g, z=6.1)
        f.text(P[i][0], P[i][1] + 3 * g, str(i + 1), size=58 * g, weight="bold", ha="center", halo=0, z=7)
    f.save(name)


def matrix(name, u=4.9, sel=None, root=0, sel_heads=False):
    """the accepted design on the same ensemble, for comparison; sel: the selected cell (root, sel_heads: see ui.matrix)"""
    f = FK.Fig(int(W0 * K), int(H0 * K))
    x, y, w, h = frame(f)
    u *= K
    mw, mh = ui.matrix_size(N, u)
    states = {p: ui.POS if a > MIN_OVERLAP else ui.IMP for p, a in overlaps().items()}
    ui.matrix(f, x + (w - mw) / 2, y + (h - mh) / 2 + 4 * u, u, COL8[:N], states, root=root, sel=sel, sel_heads=sel_heads)
    f.save(name)


def four(out, which):
    """the four-mesh ensembles: so few things that every glyph can be drawn large and nothing needs cutting off"""
    if "a" in which:
        pair_list(f"{out}/rejected_a_pair_list", s=3.0, head_h=130, cols=(60, 540, 1020, 320, 60), go=GO)
    if "b" in which:
        node_link(f"{out}/rejected_b_node_link", r=130, lw=(7, 16, 8), ring=(0.44, 0.46), a0=135)
    view = dict(framed=True, step=1, zoom=1.45, crowd=3) if FAKE else dict(framed=True, step=1, zoom=1.2, crowd=2)
    if "c" in which:
        view3d(f"{out}/rejected_c_transparency", "transparency", **view)
    if "d" in which:
        view3d(f"{out}/rejected_d_depth_complexity", "depth", **view)
    if "m" in which:
        matrix(f"{out}/same_ensemble_matrix", u=8.4)


# five / six meshes: everything in view, glyphs as large as the row and node count allows
MID = {5: dict(rows=dict(s=2.56, head_h=120, cols=(55, 460, 870, 290, 55)), u=7.2,
               node=dict(r=118, lw=(6.5, 15, 7.5), ring=(0.38, 0.40), centre=(0.5, 0.535), inset=(1.5, 1.45))),
       6: dict(rows=dict(s=1.85, head_h=100, cols=(55, 390, 740, 250, 55)), u=6.3,
               node=dict(r=110, lw=(6, 14.5, 7), ring=(0.385, 0.44), a0=120, inset=(1.5, 1.45)))}


def mid(out, which):
    """the in-between ensembles: the graph, its list and its matrix (no 3D views)"""
    k = MID[N]
    if "a" in which:
        pair_list(f"{out}/rejected_a_pair_list", go=GO, **k["rows"])
    if "b" in which:
        node_link(f"{out}/rejected_b_node_link_circle", **k["node"])
        node_link(f"{out}/rejected_b_node_link_spring", layout="spring", **k["node"])
    if "m" in which:
        matrix(f"{out}/same_ensemble_matrix", u=k["u"])


def final(out):
    """the chosen images in one folder, all on six meshes and all with the overlap PICK selected:
    list, graph on a circle, matrix, and the two 3D views"""
    use("six")
    k = MID[6]
    pair_list(f"{out}/rejected_a_pair_list", go=True, sel=PICK, **k["rows"])
    node_link(f"{out}/rejected_b_node_link_circle", sel=PICK, **k["node"])
    matrix(f"{out}/same_ensemble_matrix", u=k["u"], sel=PICK, root=None, sel_heads=True)
    view = dict(framed=True, step=1, zoom=1.2, crowd=2, sel=PICK)       # wide enough for the whole selected overlap
    view3d(f"{out}/rejected_c_transparency", "transparency", natural=True, **view)
    view3d(f"{out}/rejected_d_depth_complexity", "depth", **view)


if __name__ == "__main__":
    which = [a for a in sys.argv[1:] if not a.startswith("--")]
    first = "o" in which                               # the first round: everything in view, small glyphs
    which = [a for a in which if a != "o"] or ["a", "b", "c", "d", "m"]
    t = time.time()
    home = f"rejected/{SET}" if N < 8 else "rejected/round1" if first else "rejected"
    if not GO:                                         # only the superseded lists, kept apart
        which, home = ["a"], f"rejected/lists_with_numbers/{SET}"
    out = "_draft" if Q else home
    if "--final" in sys.argv:                          # another pair than the chosen one goes to its own folder
        final("_draft" if Q else "final/rejected" if PICK == (1, 3) else f"rejected/selected/{PICK[0] + 1}-{PICK[1] + 1}")
        which = []
    elif N < 8:
        (four if N == 4 else mid)(out, which)
        which = []
    big = lambda **kw: {} if first else kw             # print versions: fewer things in view, larger glyphs
    if "a" in which:
        pair_list(f"{out}/rejected_a_pair_list", **big(show=11.5, s=2.15, head_h=112, cols=(50, 400, 770, 262, 98), sb=(58, 24), go=GO))
        pair_tree(f"{out}/rejected_a_pair_tree", **big(show=11.5, s=2.15, head_h=112, cols=(50, 112, 232, 610, 262, 98), sb=(58, 24), go=GO))
    if "b" in which:
        node = big(r=98, lw=(5.5, 14, 6.5), ring=(0.385, 0.385), inset=(1.55, 1.5))
        node_link(f"{out}/rejected_b_node_link_circle", **node)
        node_link(f"{out}/rejected_b_node_link_spring", layout="spring", **node)
    view = big(framed=True, zoom=1.7, step=1)
    if "c" in which:
        view3d(f"{out}/rejected_c_transparency", "transparency", **view)
    if "d" in which:
        view3d(f"{out}/rejected_d_depth_complexity", "depth", **view)
        view3d(f"{out}/rejected_d_depth_complexity_mixed", "mix", **view)
    if "m" in which:
        matrix(f"{out}/same_ensemble_matrix", **big(u=5.2))
    print(f"{time.time() - t:.1f}s")
