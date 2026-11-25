"""Deferred software renderer: C z-buffer -> per-mesh G-buffer layers -> numpy shading/compositing.

Everything is computed at ss x the final resolution and box-filtered down at the end,
so image-space line work (isolines, silhouettes) comes out anti-aliased.
"""
import ctypes, os, subprocess
import numpy as np
from scipy import ndimage as ndi

HERE = os.path.dirname(os.path.abspath(__file__))
_lib = None


def _load():
    global _lib
    if _lib is None:
        so, src = os.path.join(HERE, "raster.dylib"), os.path.join(HERE, "raster.c")
        if not os.path.exists(so) or os.path.getmtime(so) < os.path.getmtime(src):
            subprocess.check_call(["cc", "-O3", "-shared", "-fPIC", "-o", so, src])
        _lib = ctypes.CDLL(so)
        fp = np.ctypeslib.ndpointer(np.float32, flags="C")
        ip = np.ctypeslib.ndpointer(np.int32, flags="C")
        _lib.raster.argtypes = [fp, ip, ctypes.c_int, ctypes.c_int, ctypes.c_int, fp, ip, fp, fp]
        _lib.raster_peel.argtypes = [fp, ip, ctypes.c_int, ctypes.c_int, ctypes.c_int, fp, fp, ip, fp, fp]
    return _lib


def norm(v):
    v = np.asarray(v, np.float64)
    return v / np.linalg.norm(v)


class Camera:
    """Look-at camera. ortho_h = None -> perspective with vertical fov (deg); else orthographic
    with that world-space half-height. (W, H) = final pixels, ss = supersampling factor."""

    def __init__(self, W, H, eye, target, up=(0, 0, 1), fov=30.0, ortho_h=None, ss=2):
        self.W, self.H, self.ss = W, H, ss
        self.eye, self.target = np.asarray(eye, float), np.asarray(target, float)
        f = norm(self.target - self.eye)
        r = norm(np.cross(f, up))
        u = np.cross(r, f)
        self.R = np.stack([r, u, f])           # world -> view rows
        self.fov, self.ortho_h = fov, ortho_h
        self.fl = 1.0 / np.tan(np.radians(fov) / 2)  # focal length in half-heights

    @staticmethod
    def orbit(W, H, target, dist, az, el, **kw):
        """az: degrees CCW from +X of the direction the camera sits in; el: elevation above horizon."""
        a, e = np.radians(az), np.radians(el)
        eye = np.asarray(target, float) + dist * np.array([np.cos(e) * np.cos(a), np.cos(e) * np.sin(a), np.sin(e)])
        up = kw.pop("up", None)
        if up is None:
            up = (0, 0, 1) if el < 89.9 else (-np.cos(a), -np.sin(a), 0)
        return Camera(W, H, eye, target, up=up, **kw)

    @staticmethod
    def fit(W, H, pts, az, el, fov=28.0, margin=0.05, ss=2, iters=4):
        """perspective orbit camera framed so the projected points fill the image"""
        pts = np.asarray(pts, float)
        tgt = (pts.min(0) + pts.max(0)) / 2
        dist = 2.0 * np.linalg.norm(np.ptp(pts, 0))
        for _ in range(iters):
            cam = Camera.orbit(W, H, tgt, dist, az, el, fov=fov, ss=ss)
            s, z = cam.screen(pts)
            lo, hi = s.min(0), s.max(0)
            c = (lo + hi) / 2
            ppm = float(np.median(cam.px_per_m(pts[:: max(1, len(pts) // 500)])))
            tgt = tgt + ((c[0] - W / 2) * cam.R[0] - (c[1] - H / 2) * cam.R[1]) / ppm
            k = max((hi[0] - lo[0]) / (W * (1 - 2 * margin)), (hi[1] - lo[1]) / (H * (1 - 2 * margin)))
            dist *= k
        return Camera.orbit(W, H, tgt, dist, az, el, fov=fov, ss=ss)

    def view(self, P):
        return (np.asarray(P, float) - self.eye) @ self.R.T

    def _proj(self, P, scale):
        v = self.view(P)
        h = 0.5 * self.H * scale
        if self.ortho_h is None:
            w = v[:, 2]
            iw = np.where(w > 1e-6, 1.0 / np.maximum(w, 1e-6), -1.0)
            sx = 0.5 * self.W * scale + v[:, 0] * self.fl * iw * h
            sy = h - v[:, 1] * self.fl * iw * h
            return sx, sy, v[:, 2], iw
        k = h / self.ortho_h
        return 0.5 * self.W * scale + v[:, 0] * k, h - v[:, 1] * k, v[:, 2], np.ones(len(v))

    def screen(self, P):
        """world points -> final-resolution pixel coords (x, y) + view depth"""
        P = np.atleast_2d(np.asarray(P, float))
        sx, sy, z, _ = self._proj(P, 1.0)
        return np.stack([sx, sy], 1), z

    def px_per_m(self, P):
        """final pixels per world metre at point P (for sizing screen-space marks)"""
        z = self.view(np.atleast_2d(P))[:, 2]
        if self.ortho_h is None:
            return 0.5 * self.H * self.fl / z
        return np.full(len(z), 0.5 * self.H / self.ortho_h)

    def view_dir(self):
        return self.R[2]


class Layer:
    """One rasterized mesh: per-pixel triangle id + barycentrics + view depth (inf = empty)."""

    def __init__(self, cam, V, F, tid, b1, b2, depth):
        self.cam, self.V, self.F = cam, V, F
        self.tid, self.b1, self.b2, self.depth = tid, b1, b2, depth
        self.mask = tid >= 0

    def attr(self, A, F=None):
        """interpolate a per-vertex attribute (N,k) or (N,) to pixels; empty pixels = 0"""
        F = self.F if F is None else F
        A = np.asarray(A)
        flat = A.ndim == 1
        if flat:
            A = A[:, None]
        m = self.mask
        f = F[self.tid[m]]
        b1, b2 = self.b1[m][:, None], self.b2[m][:, None]
        val = A[f[:, 0]] * (1 - b1 - b2) + A[f[:, 1]] * b1 + A[f[:, 2]] * b2
        out = np.zeros(m.shape + (A.shape[1],), np.float32)
        out[m] = val
        return out[..., 0] if flat else out

    def face_attr(self, A):
        A = np.asarray(A)
        out = np.zeros(self.mask.shape + A.shape[1:], A.dtype)
        out[self.mask] = A[self.tid[self.mask]]
        return out


def rasterize(cam, V, F, peel_below=None):
    """V: world verts (N,3) float64, F: (M,3) int. peel_below: optional depth floor image (ss res)."""
    lib = _load()
    ss = cam.ss
    W, H = cam.W * ss, cam.H * ss
    sx, sy, z, iw = cam._proj(V, ss)
    persp = cam.ortho_h is None
    q = -iw if persp else z
    P = np.ascontiguousarray(np.stack([sx, sy, q, iw], 1), np.float32)
    Fi = np.ascontiguousarray(F, np.int32)
    qbuf = np.full((H, W), 3e38, np.float32)
    tid = np.full((H, W), -1, np.int32)
    b1 = np.zeros((H, W), np.float32)
    b2 = np.zeros((H, W), np.float32)
    if peel_below is None:
        lib.raster(P, Fi, len(Fi), W, H, qbuf, tid, b1, b2)
    else:
        with np.errstate(divide="ignore"):
            qmin = (-1.0 / peel_below if persp else peel_below).astype(np.float32)
        qmin = np.ascontiguousarray(np.where(np.isfinite(peel_below), qmin, -3e38), np.float32)
        lib.raster_peel(P, Fi, len(Fi), W, H, qmin, qbuf, tid, b1, b2)
    with np.errstate(divide="ignore", invalid="ignore"):
        depth = np.where(tid >= 0, (-1.0 / qbuf) if persp else qbuf, np.inf).astype(np.float32)
    return Layer(cam, V, F, tid, b1, b2, depth)


# ───────────────────────── image-space helpers (all at ss resolution) ─────────────────────────

def down(img, ss):
    """box-filter downsample by integer factor"""
    if ss == 1:
        return img
    H, W = img.shape[:2]
    H2, W2 = H // ss, W // ss
    img = img[: H2 * ss, : W2 * ss]
    if img.ndim == 2:
        return img.reshape(H2, ss, W2, ss).mean((1, 3))
    return img.reshape(H2, ss, W2, ss, -1).mean((1, 3))


def gblur(a, sigma):
    """gaussian blur; large sigmas run on a block-averaged copy (fast, visually identical)"""
    k = int(sigma // 5)
    if k < 2:
        return ndi.gaussian_filter(a, sigma)
    H, W = a.shape
    Hp, Wp = -(-H // k) * k, -(-W // k) * k
    ap = np.pad(a, ((0, Hp - H), (0, Wp - W)), mode="edge")
    small = ap.reshape(Hp // k, k, Wp // k, k).mean((1, 3))
    small = ndi.gaussian_filter(small, sigma / k)
    big = ndi.zoom(small, k, order=1, mode="nearest", grid_mode=True)
    return big[:H, :W]


def nblur(a, mask, sigma):
    """normalized (mask-aware) gaussian blur"""
    num = gblur(np.where(mask, a, 0).astype(np.float32), sigma)
    den = gblur(mask.astype(np.float32), sigma)
    return num / np.maximum(den, 1e-6), den


def lambert(N, light, ambient=0.0, wrap=0.0):
    l = norm(light).astype(np.float32)
    d = (N @ l + wrap) / (1 + wrap)
    return ambient + (1 - ambient) * np.clip(d, 0, 1)


def depth_ao(depth, mask, sigmas=(6, 24), strength=(0.6, 0.6), scale=None):
    """Depth unsharp-mask darkening (Luft et al.): pixels farther than their surroundings darken.
    Returns a multiplier in (0,1]. `scale` normalizes depth differences (default: 1% of depth range)."""
    d = np.where(mask, depth, 0).astype(np.float32)
    if scale is None:
        v = depth[mask]
        scale = 0.01 * (np.percentile(v, 99) - np.percentile(v, 1) + 1e-6)
    ao = np.ones_like(d)
    for s, k in zip(sigmas, strength):
        b, _ = nblur(d, mask, s)
        diff = (d - b) / scale            # >0 : farther than neighbourhood -> occluded
        ao *= 1.0 - k * np.clip(diff, 0, 1) * 0.5
        ao *= 1.0 + 0.25 * k * np.clip(-diff, 0, 1) * 0.5
    return np.clip(ao, 0, 1.15)


def edge_lines(value, mask, width=1.0):
    """anti-aliased level-set line where `value` crosses integers (value already divided by spacing).
    Screen-constant width via the screen-space gradient, masked across discontinuities."""
    gy, gx = np.gradient(value)
    g = np.sqrt(gx * gx + gy * gy) + 1e-9
    f = value - np.floor(value + 0.5)
    dist = np.abs(f) / g                      # distance to nearest level in pixels
    line = np.clip(width * 0.5 + 0.5 - dist, 0, 1)
    ok = mask & ndi.binary_erosion(mask, iterations=1) & (g < 0.5)   # g>=0.5: > 1 level every 2 px -> moire, drop
    return np.where(ok, line, 0).astype(np.float32)


def silhouette(depth, mask, thresh, width=1):
    """depth second-difference edges + mask boundary (the app's outline pass, simplified)"""
    d = np.where(mask, depth, 0)
    e = np.zeros(d.shape, np.float32)
    for ax in (0, 1):
        l, r = np.roll(d, width, ax), np.roll(d, -width, ax)
        ml, mr = np.roll(mask, width, ax), np.roll(mask, -width, ax)
        sec = np.abs(l + r - 2 * d)
        e = np.maximum(e, np.where(mask & ml & mr, sec, 0))
    edge = (e > thresh).astype(np.float32)
    return edge


def mask_outline(mask, width):
    """inner boundary band of a mask, `width` px thick"""
    er = ndi.binary_erosion(mask, iterations=max(1, int(round(width))))
    return mask & ~er


def over(dst, src_rgb, alpha):
    """in-place alpha composite of a constant or per-pixel colour onto dst (H,W,3)"""
    a = alpha[..., None] if np.ndim(alpha) == 2 else alpha
    dst *= (1 - a)
    dst += np.asarray(src_rgb, np.float32) * a
    return dst


def to_u8(img):
    return (np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8)
