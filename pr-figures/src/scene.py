"""The example session on the `study` dataset: meshes in a local frame, registration (ICP stand-in for
the app's landmark solve), DEMs, footprints. Everything is cached under cache/."""
import os, json, itertools
import numpy as np
from scipy.spatial import cKDTree
from scipy import ndimage as ndi
import meshio, render as R

DS = "study"
RES = 0.02          # DEM cell (m)

# Okabe-Ito identity palette of the app (Primitives.meshPalette) + the reference gold
PAL = ["#0072B2", "#009E73", "#D55E00", "#CC79A7", "#56B4E9", "#F0E442"]
GOLD, GOLD_DARK, GOLD_PALE = "#E69F00", "#A16207", "#F9E4BB"
INK = "#292524"     # pinInk
TEXT = "#0f172a"
ACCENT = "#1a56db"


def hex2rgb(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255.0


def apply(T, P):
    return P @ T[:3, :3].T + T[:3, 3]


def rodrigues(w):
    th = np.linalg.norm(w)
    if th < 1e-12:
        return np.eye(3)
    k = w / th
    K = np.array([[0, -k[2], k[1]], [k[2], 0, -k[0]], [-k[1], k[0], 0]])
    return np.eye(3) + np.sin(th) * K + (1 - np.cos(th)) * K @ K


def icp(src, dst, dst_n, iters=60, trim=0.85, d0=0.6, d1=0.12, seed=0):
    """point-to-plane ICP, trimmed; returns 4x4 mapping src -> dst frame"""
    rng = np.random.default_rng(seed)
    if len(src) > 40000:
        src = src[rng.choice(len(src), 40000, replace=False)]
    tree = cKDTree(dst)
    c = src.mean(0)
    T = np.eye(4)
    for it in range(iters):
        md = d0 + (d1 - d0) * min(1.0, it / (iters * 0.6))
        p = apply(T, src)
        d, idx = tree.query(p, distance_upper_bound=md)
        ok = np.isfinite(d)
        p, q, n = p[ok], dst[idx[ok]], dst_n[idx[ok]]
        r = ((p - q) * n).sum(1)
        keep = np.abs(r) <= np.quantile(np.abs(r), trim)
        p, n, r = p[keep] - c, n[keep], r[keep]
        A = np.hstack([np.cross(p, n), n])
        x = np.linalg.lstsq(A, -r, rcond=None)[0]
        dT = np.eye(4)
        dT[:3, :3] = rodrigues(x[:3])
        dT[:3, 3] = x[3:] + c - dT[:3, :3] @ c
        T = dT @ T
    return T


def umeyama(A, B):
    """rigid (no scale) least-squares transform mapping points A -> B (the app's landmark solve)"""
    ca, cb = A.mean(0), B.mean(0)
    H = (A - ca).T @ (B - cb)
    U, S, Vt = np.linalg.svd(H)
    D = np.diag([1, 1, np.sign(np.linalg.det(Vt.T @ U.T))])
    Rm = Vt.T @ D @ U.T
    T = np.eye(4)
    T[:3, :3] = Rm
    T[:3, 3] = cb - Rm @ ca
    return T


class Scene:
    def __init__(self):
        self.names = meshio.meshes(DS)
        self.M = [meshio.load(DS, n) for n in self.names]
        z = np.load(os.path.join(meshio.CACHE, "study_dems_raw.npz"))
        self.origin, self.half = z["origin"], float(z["half"])
        self.V = [m.W - self.origin for m in self.M]
        self.F = [m.F for m in self.M]
        self.N = [m.vnormals() for m in self.M]
        self.sensor = [m.centroid - self.origin for m in self.M]
        self.n = len(self.M)
        self.root = 0
        self.npx = int(2 * self.half / RES)
        self._dem = {}
        self.T = self._register()

    # ── DEMs (top-down, common grid; image row 0 = +Y) ──
    def topcam(self, ss=1):
        return R.Camera(self.npx, self.npx, eye=[0, 0, 100], target=[0, 0, 0], up=(0, 1, 0), ortho_h=self.half, ss=ss)

    def dem(self, i, registered=False):
        key = (i, registered)
        if key not in self._dem:
            f = os.path.join(meshio.CACHE, f"dem_{i}_{int(registered)}.npy")
            if os.path.exists(f):
                self._dem[key] = np.load(f)
            else:
                V = apply(self.T[i], self.V[i]) if registered else self.V[i]
                L = R.rasterize(self.topcam(), V, self.F[i])
                d = np.where(L.mask, 100 - L.depth, np.nan).astype(np.float32)
                np.save(f, d)
                self._dem[key] = d
        return self._dem[key]

    def xy2px(self, xy):
        xy = np.atleast_2d(xy)
        k = self.npx / (2 * self.half)
        return np.stack([self.npx / 2 + xy[:, 0] * k, self.npx / 2 - xy[:, 1] * k], 1)

    def px2xy(self, px):
        px = np.atleast_2d(px)
        k = (2 * self.half) / self.npx
        return np.stack([(px[:, 0] - self.npx / 2) * k, (self.npx / 2 - px[:, 1]) * k], 1)

    def height(self, i, xy, registered=False):
        p = np.round(self.xy2px(xy)).astype(int)
        d = self.dem(i, registered)
        ok = (p[:, 0] >= 0) & (p[:, 0] < self.npx) & (p[:, 1] >= 0) & (p[:, 1] < self.npx)
        out = np.full(len(p), np.nan, np.float32)
        out[ok] = d[p[ok, 1], p[ok, 0]]
        return out

    def sample(self, field, xy, order=1, cval=np.nan):
        """sample a DEM-space field at world XY of any shape (...,2)"""
        k = self.npx / (2 * self.half)
        c = np.stack([self.npx / 2 - xy[..., 1] * k - 0.5, self.npx / 2 + xy[..., 0] * k - 0.5])
        return ndi.map_coordinates(field, c, order=order, mode="constant", cval=cval)

    # ── simplified terrain: priority-blended, hole-filled, smoothed union of the registered DEMs ──
    def union(self, sigma_m=0.08, order=(0, 3, 1, 2)):
        f = os.path.join(meshio.CACHE, f"union_{sigma_m}.npz")
        if os.path.exists(f):
            z = np.load(f)
            return z["z"], z["mask"]
        acc = np.full((self.npx, self.npx), np.nan, np.float32)
        for i in order:
            d = self.dem(i, True)
            acc = np.where(np.isnan(acc), d, acc)
        raw = np.isfinite(acc)
        mask = ndi.binary_fill_holes(R.gblur(raw.astype(np.float32), 0.12 / RES) > 0.5)
        lab, nlab = ndi.label(mask)
        if nlab > 1:                                                   # keep the main island only
            mask = lab == (1 + np.argmax(ndi.sum(mask, lab, range(1, nlab + 1))))
        idx = ndi.distance_transform_edt(~raw, return_distances=False, return_indices=True)
        z0 = acc[idx[0], idx[1]]                                       # nearest-valid fill
        hole = mask & ~raw
        zf = R.gblur(z0, 0.4 / RES)                                    # soften the filled areas only
        z0 = np.where(hole, zf, z0)
        zs = R.gblur(z0, sigma_m / RES)
        zs = np.where(mask, zs, np.nan).astype(np.float32)
        np.savez_compressed(f, z=zs, mask=mask)
        return zs, mask

    def grid_mesh(self, z, mask, step=3):
        """regular-grid triangle mesh from a DEM (cells with all 4 corners valid)"""
        zz, mm = z[::step, ::step], mask[::step, ::step]
        h, w = zz.shape
        jj, ii = np.meshgrid(np.arange(w), np.arange(h))
        xy = self.px2xy(np.stack([jj.ravel() * step + 0.5, ii.ravel() * step + 0.5], 1))
        V = np.column_stack([xy, np.where(mm, zz, 0).ravel()])
        idx = np.arange(h * w).reshape(h, w)
        ok = mm[:-1, :-1] & mm[1:, :-1] & mm[:-1, 1:] & mm[1:, 1:]
        a, b, c, d = idx[:-1, :-1][ok], idx[1:, :-1][ok], idx[:-1, 1:][ok], idx[1:, 1:][ok]
        F = np.concatenate([np.stack([a, b, c], 1), np.stack([c, b, d], 1)])
        gy, gx = np.gradient(np.where(mm, zz, 0), RES * step)
        N = np.stack([-gx, gy, np.ones_like(gx)], -1).reshape(-1, 3)
        N /= np.linalg.norm(N, axis=1, keepdims=True)
        return V, F, N

    def skirt(self, V, F, zbase):
        """vertical side walls from the open boundary of a grid mesh down to zbase (block-diagram look)"""
        e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
        key = np.sort(e, 1)
        _, inv, cnt = np.unique(key, axis=0, return_inverse=True, return_counts=True)
        b = e[cnt[inv.ravel()] == 1]
        n0 = len(V)
        used, ren = np.unique(b, return_inverse=True)
        ren = ren.reshape(b.shape)
        top, bot = V[used], V[used] * [1, 1, 0] + [0, 0, zbase]
        Vw = np.concatenate([top, bot])
        k = len(used)
        a, c = ren[:, 0], ren[:, 1]
        Fw = np.concatenate([np.stack([a, c, c + k], 1), np.stack([a, c + k, a + k], 1)])
        return Vw, Fw

    def union_sdf(self):
        if "usdf" not in self._dem:
            _, m = self.union()
            self._dem["usdf"] = ((ndi.distance_transform_edt(m) - ndi.distance_transform_edt(~m)) * RES).astype(np.float32)
        return self._dem["usdf"]

    def sdf(self, i, registered=True, smooth_m=0.15):
        """signed distance (m, + inside) to mesh i's smoothed footprint boundary, DEM grid"""
        key = ("sdf", i, registered, smooth_m)
        if key not in self._dem:
            m = R.gblur(np.isfinite(self.dem(i, registered)).astype(np.float32), smooth_m / RES) > 0.5
            self._dem[key] = ((ndi.distance_transform_edt(m) - ndi.distance_transform_edt(~m)) * RES).astype(np.float32)
        return self._dem[key]

    # ── registration: every mesh onto the root via trimmed ICP (cached) ──
    def _register(self):
        f = os.path.join(meshio.CACHE, "study_reg.json")
        if os.path.exists(f):
            return [np.array(t) for t in json.load(open(f))]
        T = [np.eye(4) for _ in range(self.n)]
        ref = self.root
        tree2 = cKDTree(self.V[ref][:, :2])
        for i in range(self.n):
            if i == ref:
                continue
            d, _ = tree2.query(self.V[i][:, :2], distance_upper_bound=0.3)
            src = self.V[i][np.isfinite(d)]
            T[i] = icp(src, self.V[ref], self.N[ref])
            ang = np.degrees(np.arccos(np.clip((np.trace(T[i][:3, :3]) - 1) / 2, -1, 1)))
            print(f"ICP mesh {i + 1} -> {ref + 1}: |t| at overlap centre = "
                  f"{np.linalg.norm(apply(T[i], src.mean(0)[None]) - src.mean(0)) * 1000:.0f} mm, rot {ang:.2f} deg")
        json.dump([t.tolist() for t in T], open(f, "w"))
        return T


if __name__ == "__main__":
    S = Scene()
    for i, j in itertools.combinations(range(S.n), 2):
        for reg in (False, True):
            a, b = S.dem(i, reg), S.dem(j, reg)
            both = np.isfinite(a) & np.isfinite(b)
            if both.sum() * RES * RES < 0.5:
                continue
            d = (b - a)[both]
            print(f"pair {i + 1},{j + 1} {'after ' if reg else 'before'}: n={both.sum() * RES * RES:6.1f} m2  median {np.median(d) * 1000:+5.0f} mm  "
                  f"MAD {np.median(np.abs(d - np.median(d))) * 1000:4.0f} mm  p5/p95 {np.percentile(d, 5) * 1000:+5.0f}/{np.percentile(d, 95) * 1000:+5.0f}")
