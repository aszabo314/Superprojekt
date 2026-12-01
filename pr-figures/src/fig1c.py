"""Figure 1c — Victoria Crater: one site, three scans at three scales (orbiter -> super-resolution -> rover)."""
import sys, time, numpy as np
from scipy import ndimage as ndi
import meshio, render as R, style as St, figkit as FK
from scene import hex2rgb, PAL, GOLD

Q = "--quick" in sys.argv
K = 0.6 if Q else 1.0
DS = "VictoriaCrater"
NAMES = ["HiRISE", "HiRISE_SuperRes", "MER-B_CapeDesire_wbs"]
COL = [GOLD, PAL[1], PAL[2]]
LABEL = ["Orbiter DEM", "Super-resolution DEM", "Rover scan"]
ZEX = 2.0
ZS = np.array([1, 1, ZEX])
Ms = [meshio.load(DS, n) for n in NAMES]
ORIGIN = Ms[1].W.mean(0)
ORIGIN[2] = Ms[1].W[:, 2].max()
Vs = [m.W - ORIGIN for m in Ms]



def square_orbiter():
    """faces of the orbiter mesh without its narrow southern arm, so the slab reads as one roughly square tile"""
    V, F = Vs[0], Ms[0].F
    edges = np.linspace(V[:, 1].min(), V[:, 1].max(), 80)
    xmin = np.array([V[(V[:, 1] >= a) & (V[:, 1] < b), 0].min() for a, b in zip(edges[:-1], edges[1:])])
    wide = xmin < V[:, 0].min() + 0.25 * np.ptp(V[:, 0])              # rows that span the full width
    ycut = edges[:-1][wide].min()
    return (V[F][:, :, 1] >= ycut).all(1)


class TopGrid:
    """top-down raster grid for footprint fields"""

    def __init__(self, c, half, n):
        self.c, self.half, self.n = np.asarray(c, float), half, n
        self.cam = R.Camera(n, n, eye=[c[0], c[1], 5000], target=[c[0], c[1], 0], up=(0, 1, 0), ortho_h=half, ss=1)

    def mask(self, V, F):
        return R.rasterize(self.cam, V, F).mask

    def sample(self, field, xy, cval=-1e9):
        k = self.n / (2 * self.half)
        c = np.stack([self.n / 2 - (xy[..., 1] - self.c[1]) * k - 0.5, self.n / 2 + (xy[..., 0] - self.c[0]) * k - 0.5])
        return ndi.map_coordinates(field, c, order=1, mode="constant", cval=cval)

    def sdf(self, V, F, smooth_px=3):
        m = ndi.binary_fill_holes(R.gblur(self.mask(V, F).astype(np.float32), smooth_px) > 0.5)
        return ((ndi.distance_transform_edt(m) - ndi.distance_transform_edt(~m)) * (2 * self.half / self.n)).astype(np.float32)


def main_component(F, nv, min_faces=None):
    """faces of the largest connected piece(s) (drops the scattered islands of a rover scan)"""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]]])
    g = coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), shape=(nv, nv))
    _, lab = connected_components(g, directed=False)
    fl = lab[F[:, 0]]
    cnt = np.bincount(fl)
    return (fl == cnt.argmax()) if min_faces is None else (cnt[fl] >= min_faces)


def smooth_z(V, F, iters=3):
    """Laplacian smoothing of heights only (tames boulder spikes in the super-resolution DEM)"""
    from scipy.sparse import coo_matrix
    e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    A = coo_matrix((np.ones(len(e) * 2), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), shape=(len(V), len(V))).tocsr()
    deg = np.maximum(np.asarray(A.sum(1)).ravel(), 1)
    z = V[:, 2].copy()
    for _ in range(iters):
        z = 0.5 * z + 0.5 * (A @ z) / deg
    return np.column_stack([V[:, :2], z])


def equalize(t, mask, strength=0.8):
    """rank-based tone mapping (blend of histogram equalisation and the raw value)"""
    v = np.sort(t[mask][::7])
    eq = np.interp(t, v, np.linspace(0, 1, len(v)))
    lin = np.clip((t - v[int(0.01 * len(v))]) / max(1e-6, v[int(0.99 * len(v))] - v[int(0.01 * len(v))]), 0, 1)
    return strength * eq + (1 - strength) * lin


def drop_specks(line, ss, min_px=70):
    lab, n = ndi.label(line > 0.25)
    if n == 0:
        return line
    area = ndi.sum(np.ones_like(line), lab, range(1, n + 1))
    small = np.concatenate([[False], area < min_px * ss * ss])
    return np.where(small[lab], 0, line)


def shade(cam, i, lo=0.60, hi=1.0, relief=0.5, faces=None, iso=None, tex_size=4096):
    M, V = Ms[i], Vs[i] * ZS
    F = M.F if faces is None else M.F[faces]
    FT = M.FT if faces is None else M.FT[faces]
    L = R.rasterize(cam, V, F)
    vn = M.vnormals() / ZS
    vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-12)
    if np.nanmean(vn[:, 2]) < 0:                                     # clockwise-wound terrain: face it up
        vn = -vn
    N = St.pix_normals(L, vn)
    ext = float(np.ptp(Vs[i][:, 0]))
    g = St.clay(L, N, cam, lo=0.0, hi=1.0, ao_m=(ext * 0.004, ext * 0.03), ao_k=(0.3, 0.35))
    l = St.cam_light(cam)
    g_up = (1 - 0.35) * max(0.05, l[2]) + 0.35                       # the shade of a flat, unoccluded patch
    t = equalize(meshio.sample_tex(meshio.texture(M, tex_size), L.attr(M.VT, FT)), L.mask)
    v = (lo + (hi - lo) * t) * (1 - relief + relief * np.clip(g / g_up, 0, 1.2))
    img = np.repeat(np.clip(v, 0, 1)[..., None], 3, 2)
    P = L.attr(Vs[i])
    if iso:
        zs, _ = R.nblur(P[..., 2], L.mask, 4.0 * cam.ss)
        ln = drop_specks(R.edge_lines(zs / iso, L.mask, width=1.1 * cam.ss), cam.ss)
        img *= (1 - 0.45 * ln)[..., None]
    img[~L.mask] = 1
    return img, L, P


def close_cracks(img, mask, ss):
    """the orbiter mesh is tiled with hairline gaps: fill them from the nearest surface pixel"""
    m2 = ndi.binary_closing(mask, iterations=2 * ss)
    hole = m2 & ~mask
    if hole.any():
        idx = ndi.distance_transform_edt(~mask, return_distances=False, return_indices=True)
        img[hole] = img[idx[0][hole], idx[1][hole]]
    return m2


def band(sd, mask, w, ss):
    gy, gx = np.gradient(sd)
    g = np.where(mask, np.sqrt(gx * gx + gy * gy), 0) + 1e-9
    return np.clip(w * ss * 0.5 + 0.5 - np.abs(sd / g), 0, 1)


def panel(i, W, H, az, el, ss=2, fov=24, dist_k=1.0, mark=None, faces=None, iso=None, target=None, relief=0.35, lo=0.34, gamma=0.85):
    """render mesh i as a floating slab; mark = (sdf TopGrid, sdf field, colour) drapes the next scan's footprint"""
    V = Vs[i] if faces is None else Vs[i][np.unique(Ms[i].F[faces])]
    cam = R.Camera.fit(W, H, V[:: max(1, len(V) // 20000)] * ZS, az, el, fov=fov, margin=0.07 + 0.5 * (1 - dist_k), ss=ss)
    img, L, P = shade(cam, i, faces=faces, iso=iso, relief=relief, lo=lo)
    mask = close_cracks(img, L.mask, ss) if i == 0 else L.mask
    if mark is not None:
        grid, field, col, w = mark
        sd = np.clip(np.where(L.mask, grid.sample(field, P[..., :2], cval=-60.0), -60.0), -60, 60)
        R.over(img, (1, 1, 1), 0.9 * band(sd, L.mask, w + 3.5, ss))
        R.over(img, hex2rgb(col), band(sd, L.mask, w, ss))
    sil = St.boundary(mask, 1.4, ss)
    img *= (1 - 0.8 * sil)[..., None]
    sh = St.drop_shadow(mask, ss, dx=0, dy=14, blur=18, strength=0.30)
    page = np.ones_like(img) * (1 - sh)[..., None]
    page[mask] = img[mask]
    return R.down(page, ss), cam, R.down(mask.astype(np.float32), ss) > 0.5


def bbox(mask):
    ys, xs = np.where(mask)
    return xs.min(), ys.min(), xs.max(), ys.max()


def fig1c(name, az=(-70, -70, 70), el=(42, 40, 30)):
    W, H = int(3000 * K), int(1300 * K)
    w1, w2, w3 = int(1240 * K), int(1000 * K), int(700 * K)
    hp = int(1000 * K)
    # footprints of the next-smaller scan, draped onto each panel
    g1 = TopGrid(Vs[1][:, :2].mean(0), 800, 800)
    sdf1 = g1.sdf(Vs[1], Ms[1].F)
    cdes = Vs[2][:, :2].mean(0)
    g2 = TopGrid(cdes, 120, 480)
    yy, xx = np.mgrid[0:480, 0:480]
    sdf2 = (34.0 - np.hypot((xx - 240) * 0.5, (yy - 240) * 0.5)).astype(np.float32)       # ring marker r = 34 m
    p1, cam1, m1 = panel(0, w1, hp, az[0], el[0], mark=(g1, sdf1, COL[1], 4.5), dist_k=1.0, lo=0.66, relief=0.5, faces=square_orbiter())
    p2, cam2, m2 = panel(1, w2, hp, az[1], el[1], mark=(g2, sdf2, COL[2], 4.5), dist_k=1.0, iso=10.0, lo=0.62, relief=0.6)
    d = Vs[2][:, :2].mean(0) - (Ms[2].centroid - ORIGIN)[:2]            # scan lies in direction d from its station
    az3 = np.degrees(np.arctan2(-d[1], -d[0])) + (az[2] or 0)
    keep = main_component(Ms[2].F, len(Ms[2].V), min_faces=1500)
    p3, cam3, m3 = panel(2, w3, hp, az3, el[2], dist_k=1.0, iso=2.0, relief=0.7, lo=0.60, faces=keep)
    f = FK.Fig(W, H)
    x1, x2, x3 = int(10 * K), int(1255 * K), int(2265 * K)
    y0 = int(150 * K)
    f.image(p1, x1, y0, z=1)
    f.image(p2, x2, y0, z=1)
    f.image(p3, x3, y0, z=1)
    # zoom wedges: footprint on the coarser scan -> the finer scan's panel
    def wedge(camA, xa, ptsA, maskB, xb, col):
        s = camA.screen(ptsA * ZS)[0] + [xa, y0]
        top, bot = s[np.argmin(s[:, 1])], s[np.argmax(s[:, 1])]
        bx0, by0, bx1, by1 = bbox(maskB)
        tl, bl = (xb + bx0 + 0.02 * (bx1 - bx0), y0 + by0 + 0.30 * (by1 - by0)), (xb + bx0 + 0.02 * (bx1 - bx0), y0 + by1 - 0.22 * (by1 - by0))
        f.poly([top, tl, bl, bot], fc=col, ec="none", alpha=0.07, z=0.5)
        for a, b in ((top, tl), (bot, bl)):
            f.line([a, b], color=col, lw=3 * K, z=2, alpha=0.9)
    ring1 = Vs[1][np.random.default_rng(0).choice(len(Vs[1]), 4000)]
    wedge(cam1, x1, ring1, m2, x2, COL[1])
    th = np.linspace(0, 2 * np.pi, 90)
    zc = float(np.median(Vs[2][:, 2]))
    ring2 = np.column_stack([cdes[0] + 34 * np.cos(th), cdes[1] + 34 * np.sin(th), np.full(90, zc)])
    wedge(cam2, x2, ring2, m3, x3, COL[2])
    # labels: identity chip + extent
    for xb, wb, mk, i, ext in ((x1, w1, m1, 0, "3 km"), (x2, w2, m2, 1, "1 km"), (x3, w3, m3, 2, "30 m")):
        bx0, by0, bx1, by1 = bbox(mk)
        cx = xb + (bx0 + bx1) / 2
        FK.chip(f, cx, int(80 * K), LABEL[i], COL[i], size=46 * K, ha="center")
        yb = y0 + by1 + int(70 * K)
        f.line([(xb + bx0 + 0.1 * (bx1 - bx0), yb), (xb + bx1 - 0.1 * (bx1 - bx0), yb)], color=FK.TEXT, lw=3 * K, layer="text", cap="butt")
        for xe in (xb + bx0 + 0.1 * (bx1 - bx0), xb + bx1 - 0.1 * (bx1 - bx0)):
            f.line([(xe, yb - 12 * K), (xe, yb + 12 * K)], color=FK.TEXT, lw=3 * K, layer="text", cap="butt")
        f.text(cx, yb + 44 * K, "≈ " + ext, size=44 * K, ha="center", weight="semibold")
    f.save(name)


if __name__ == "__main__":
    t = time.time()
    fig1c(("_draft" if Q else "fig1") + "/fig1c_victoria_cascade_v1")
    print(f"{time.time() - t:.1f}s")
