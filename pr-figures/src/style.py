"""Shared look: clay shading, AO, isolines, ghost compositing, the app's diverging ramp."""
import numpy as np
from scipy import ndimage as ndi
import render as R


def pix_normals(L, VN):
    N = L.attr(VN)
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    return N


def cam_light(cam, right=-0.55, up=0.75, toward=0.45):
    """key light fixed relative to the camera (upper-left, slightly from the viewer)"""
    r, u, f = cam.R
    return R.norm(right * r + up * u - toward * f)


def clay(L, N, cam, lo=0.55, hi=1.0, ao_m=(0.15, 0.8), ao_k=(0.55, 0.5), light=None, fill=0.35, gamma=1.0):
    """soft plaster shading in [lo, hi]; AO radii in metres"""
    l = cam_light(cam) if light is None else R.norm(light)
    d = np.clip(N @ l.astype(np.float32), -1, 1)
    key = np.clip(d, 0, 1)
    sky = 0.5 + 0.5 * N[..., 2]                           # hemispheric fill from above
    s = (1 - fill) * key + fill * sky
    ppm = float(np.median(cam.px_per_m(L.V[:: max(1, len(L.V) // 2000)]))) * cam.ss
    ao = np.ones_like(s)
    dm = L.depth
    for rad, k in zip(ao_m, ao_k):
        sg = max(1.0, rad * ppm)
        b, _ = R.nblur(np.where(L.mask, dm, 0), L.mask, sg)
        diff = (np.where(L.mask, dm, 0) - b) / (0.35 * rad)
        ao *= 1.0 - k * np.clip(diff, 0, 1)
    s = np.clip(s * ao, 0, 1) ** gamma
    return np.where(L.mask, lo + (hi - lo) * s, 1.0).astype(np.float32)


def isolines(L, zpix, spacing, width_px=1.2, cam=None):
    ss = L.cam.ss
    return R.edge_lines(zpix / spacing, L.mask, width=width_px * ss)


def silhouette(L, rel=0.012, width_px=1.0):
    """depth-break silhouettes + mesh boundary, as coverage in [0,1]"""
    ss = L.cam.ss
    w = max(1, int(round(width_px * ss)))
    med = float(np.median(L.depth[L.mask])) if L.mask.any() else 1.0
    e = R.silhouette(L.depth, L.mask, thresh=rel * med, width=w)
    b = R.mask_outline(L.mask, w).astype(np.float32)
    out = np.maximum(e, b)
    return ndi.gaussian_filter(out, 0.5 * ss) if ss > 1 else out


def boundary(mask, width_px, ss, close=0):
    """smooth outline band of a mask (final px width), for coloured footprint borders"""
    m = mask
    if close:
        m = ndi.binary_closing(m, iterations=close * ss, border_value=0)
        m = ndi.binary_fill_holes(m) if close > 2 else m
    w = max(1, int(round(width_px * ss)))
    band = (m & ~ndi.binary_erosion(m, iterations=w)).astype(np.float32)
    return ndi.gaussian_filter(band, 0.45 * ss)


def drop_shadow(mask, ss, dx=10, dy=18, blur=16, strength=0.22):
    m = ndi.shift(mask.astype(np.float32), (dy * ss, dx * ss), order=0)
    return strength * ndi.gaussian_filter(m, blur * ss)


# ── the app's diverging difference ramp (Primitives.Diff, CET-D01 coolwarm) ──
_ZERO = np.array([0.930, 0.907, 0.917])
_POSM, _POSE = np.array([0.906, 0.549, 0.464]), np.array([0.752, 0.008, 0.022])
_NEGM, _NEGE = np.array([0.627, 0.612, 0.908]), np.array([0.128, 0.316, 0.858])
NODATA = np.array([0.62, 0.63, 0.66])


def diff_color(v, lo, hi, dead=0.0, gamma=0.6):
    """v signed (any shape), asymmetric range lo<=0<=hi -> rgb. dead / gamma: the print variant keeps |v| < dead at the
    neutral centre and ramps linearly after it, so the white zone stays wide enough to survive printing"""
    v = np.asarray(v, np.float64)
    if dead:
        end = np.where(v >= 0, max(1e-9, hi), max(1e-9, -lo))
        t = np.clip((np.abs(v) - dead) / np.maximum(end - dead, 1e-9), 0, 1) ** gamma
    else:
        t = np.where(v >= 0, np.clip(v / max(1e-9, hi), 0, 1), np.clip(v / min(-1e-9, lo), 0, 1)) ** gamma
    pos = v >= 0
    mid = np.where(pos[..., None], _POSM, _NEGM)
    end = np.where(pos[..., None], _POSE, _NEGE)
    a = _ZERO + (mid - _ZERO) * (t[..., None] * 2)
    b = mid + (end - mid) * ((t[..., None] - 0.5) * 2)
    return np.where((t < 0.5)[..., None], a, b).astype(np.float32)


def nice_step(raw):
    mag = 10.0 ** np.floor(np.log10(raw))
    n = raw / mag
    return (1 if n < 1.5 else 2 if n < 3.5 else 5 if n < 7.5 else 10) * mag


def tex_norm(tex_lum, mask, lo=0.52, hi=1.04, p=(3, 97)):
    """normalize sampled texture luminance to a print-friendly multiplier range"""
    v = tex_lum[mask]
    a, b = np.percentile(v, p) if v.size else (0, 1)
    t = np.clip((tex_lum - a) / max(1e-6, b - a), 0, 1)
    return lo + (hi - lo) * t
