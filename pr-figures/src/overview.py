"""The simplified terrain block of the study set with draped identity footprints (shared by Fig 1 and 3)."""
import numpy as np
from scipy import ndimage as ndi
import render as R, style as St
from scene import Scene, apply, hex2rgb, PAL, GOLD, RES

S = Scene()
COL = [GOLD, PAL[1], PAL[2], PAL[3]]          # mesh 1 keeps the app's gold
ZEX = 1.6
ZS = np.array([1, 1, ZEX])


def aa_band(d_px, width):
    return np.clip(width * 0.5 + 0.5 - np.abs(d_px), 0, 1)


def px_scale(field, mask):
    gy, gx = np.gradient(field)
    return np.where(mask, np.sqrt(gx * gx + gy * gy), 0) + 1e-9


def footprint_sdf(i, fill=True):
    """smoothed footprint sdf of mesh i (holes filled: the overview only needs the outer boundary)"""
    key = ("fsdf", i, fill)
    if key not in S._dem:
        m = R.gblur(np.isfinite(S.dem(i, True)).astype(np.float32), 0.18 / RES) > 0.5
        if fill:
            m = ndi.binary_fill_holes(ndi.binary_closing(m, iterations=int(0.5 / RES)))
        lab, n = ndi.label(m)
        if n > 1:
            m = lab == (1 + np.argmax(ndi.sum(m, lab, range(1, n + 1))))
        S._dem[key] = ((ndi.distance_transform_edt(m) - ndi.distance_transform_edt(~m)) * RES).astype(np.float32)
    return S._dem[key]


def terrain_block(cam, iso=0.25, lo=0.66, glow=0.30, outline=3.6, block=0.6, inset=0.16, meshes=range(4),
                  wall=(0.80, 0.12), extra=None, iso_alpha=0.34, colors=None):
    """clay union terrain as a block + draped footprints. extra(img, L, P) may paint more draped marks.
    colors: one footprint colour per mesh in place of the identity colours.
    returns ss-res rgb, top layer, per-pixel world pos, full mask"""
    ss = cam.ss
    col = COL if colors is None else colors
    z, m = S.union()
    V, F, N = S.grid_mesh(z, m, step=3)
    L = R.rasterize(cam, V * ZS, F)
    vn = N / ZS
    vn /= np.linalg.norm(vn, axis=1, keepdims=True)
    Np = St.pix_normals(L, vn)
    g = St.clay(L, Np, cam, lo=lo, hi=1.0, ao_m=(0.25, 1.0), ao_k=(0.30, 0.35))
    img = np.repeat(g[..., None], 3, 2)
    P = L.attr(V)
    zsm, _ = R.nblur(P[..., 2], L.mask, 1.5 * ss)
    ln = R.edge_lines(zsm / iso, L.mask, width=1.0 * ss)
    img *= (1 - iso_alpha * ln)[..., None]
    sil = St.silhouette(L, rel=0.004, width_px=1.0)
    img *= (1 - 0.5 * np.clip(sil, 0, 1))[..., None]
    sd = {i: np.where(L.mask, S.sample(footprint_sdf(i), P[..., :2], cval=-9.0), -9.0) - inset for i in meshes}
    for i in meshes:
        R.over(img, hex2rgb(col[i]), glow * np.exp(-np.clip(sd[i], 0, None) / 0.55) * (sd[i] > 0))
    if extra is not None:
        extra(img, L, P)
    for i in meshes:
        d = sd[i] / px_scale(sd[i], L.mask)
        R.over(img, (1, 1, 1), 0.85 * aa_band(d, (outline + 3.0) * ss))
    for i in meshes:
        d = sd[i] / px_scale(sd[i], L.mask)
        R.over(img, hex2rgb(col[i]), aa_band(d, outline * ss))
    full = L.mask.copy()
    if block:
        zb = float(np.nanmin(z)) - block
        Vw, Fw = S.skirt(V, F, zb)
        Lw = R.rasterize(cam, Vw * ZS, Fw)
        Pw = Lw.attr(Vw)
        us = R.gblur(S.union_sdf(), 0.6 / RES)
        gy, gx = np.gradient(us, RES)
        nx, ny = -S.sample(gx, Pw[..., :2], cval=0), S.sample(gy, Pw[..., :2], cval=0)
        nn = np.stack([nx, ny, np.zeros_like(nx)], -1)
        nn /= np.maximum(np.linalg.norm(nn, axis=-1, keepdims=True), 1e-6)
        lam = np.clip(nn @ St.cam_light(cam).astype(np.float32), -1, 1)
        depthk = np.clip((Pw[..., 2] - zb) / (float(np.nanmax(z)) - zb), 0, 1)
        gw = wall[0] + wall[1] * lam + 0.07 * depthk
        wmask = Lw.mask & (Lw.depth < np.where(L.mask, L.depth, np.inf))
        img[wmask] = gw[wmask][:, None]
        full |= wmask
        img *= (1 - 0.8 * St.boundary(full, 1.5, ss))[..., None]
        rim = wmask & ndi.binary_dilation(L.mask, iterations=ss)
        img[rim] *= 0.6
    img[~full] = 1.0
    return img, L, P, full


def surface_z(xy):
    z, m = S.union()
    return S.sample(np.where(m, z, 0), np.asarray(xy, float), cval=0.0)


def to_screen(cam, P):
    """world (unexaggerated) points -> final px"""
    return cam.screen(np.atleast_2d(P) * ZS)[0]


def outline_point(i, ang_deg, inset=0.16):
    """world xyz of mesh i's footprint outline in direction ang (deg, from its centroid)"""
    sdf = footprint_sdf(i)
    ys, xs = np.where(sdf > 0)
    c = S.px2xy(np.array([[xs.mean(), ys.mean()]]))[0]
    d = np.array([np.cos(np.radians(ang_deg)), np.sin(np.radians(ang_deg))])
    t = np.arange(0, 45, 0.02)
    pts = c[None] + t[:, None] * d[None]
    v = S.sample(sdf, pts, cval=-9.0) - inset
    k = np.argmax(v < 0) if (v < 0).any() else len(t) - 1
    # the first crossing after having been inside
    inside = np.where(v > 0)[0]
    if len(inside):
        after = np.where((v < 0) & (np.arange(len(t)) > inside[0]))[0]
        k = after[0] if len(after) else len(t) - 1
    p = pts[k]
    return np.array([p[0], p[1], float(surface_z(p[None])[0])])


def fit_ortho(W, H, az, el, pts, margin=0.06, ss=2):
    """orthographic camera framed on a point cloud (already exaggerated/lifted)"""
    cam = R.Camera.orbit(W, H, [0, 0, 0], 500, az, el, ortho_h=10, ss=ss)
    v = cam.view(pts)
    lo, hi = v.min(0), v.max(0)
    c = (lo + hi) / 2
    tgt = cam.eye + c[0] * cam.R[0] + c[1] * cam.R[1] + c[2] * cam.R[2]
    hh = max((hi[1] - lo[1]) / 2, (hi[0] - lo[0]) / 2 * H / W) * (1 + margin)
    return R.Camera.orbit(W, H, tgt, 500, az, el, ortho_h=hh, ss=ss)


def outline_ring(i, n=720, inset=0.16):
    """world xyz samples along mesh i's (inset) footprint outline"""
    return np.array([outline_point(i, a, inset) for a in np.linspace(0, 360, n, endpoint=False)])
