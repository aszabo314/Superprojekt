"""Mesh 1 has one large occlusion gap (about 62 m2, most of it under mesh 4) that splits the pair's overlap in two.
Figures that need one contiguous overlap close it with a stand-in: a patch surface that carries mesh 1's ghost
across the gap, and a fabricated deviation inside it (a smooth continuation of the measured field plus detail
with the measured field's own statistics). Nothing outside the gap changes."""
import numpy as np
from scipy import ndimage as ndi
import render as R
from scene import RES, apply

REF, MOV = 0, 3


def gap(S, i=REF, min_m2=0.1):
    """the interior holes of mesh i's footprint worth closing (DEM grid, bool)"""
    key = ("gap", i)
    if key not in S._dem:
        m = S.sdf(i) > 0
        c = ndi.binary_fill_holes(ndi.binary_closing(m, iterations=int(0.3 / RES))) & ~m
        lab, n = ndi.label(c)
        area = ndi.sum(c, lab, range(1, n + 1)) * RES * RES
        big = np.isin(lab, 1 + np.where(area > min_m2)[0])
        S._dem[key] = big & ndi.binary_fill_holes(m)        # interior only: bays the closing added at the rim do not count
    return S._dem[key]


def sdf(S, i=REF):
    """mesh i's footprint sdf with the gap closed (m, + inside)"""
    key = ("fillsdf", i)
    if key not in S._dem:
        m = (S.sdf(i) > 0) | gap(S, i)
        S._dem[key] = ((ndi.distance_transform_edt(m) - ndi.distance_transform_edt(~m)) * RES).astype(np.float32)
    return S._dem[key]


def patch(S, i=REF):
    """a surface over the gap, taken from the union terrain (so it is the real ground, seen by the other scans)"""
    key = ("patch", i)
    if key not in S._dem:
        z, um = S.union()
        g = ndi.binary_dilation(gap(S, i), iterations=4) & um
        V, F, _ = S.grid_mesh(z, g, step=2)
        used = np.unique(F)
        ren = np.full(len(V), -1)
        ren[used] = np.arange(len(used))
        S._dem[key] = (V[used], ren[F])
    return S._dem[key]


def mesh(S, i=REF):
    """mesh i (registered frame) with the patch appended: (V, F)"""
    V = apply(S.T[i], S.V[i])
    Vp, Fp = patch(S, i)
    return np.concatenate([V, Vp]), np.concatenate([S.F[i], Fp + len(V)])


def diff(S, d, registered=True, seed=11):
    """d = measured deviation MOV - REF (NaN where either is missing). returns it with the gap filled in"""
    key = ("filldiff", registered)
    if key in S._dem:
        return S._dem[key]
    ok = np.isfinite(d)
    zm = S.dem(MOV, registered)
    need = gap(S) & np.isfinite(zm) & ~ok
    # smooth continuation: pull-push from measured values that are not right at the gap's ragged rim
    src = ok & ~ndi.binary_dilation(~ok, iterations=int(0.20 / RES))
    lo, hi = np.percentile(d[src], (8, 92))
    out, w = np.where(src, np.clip(d, lo, hi), 0).astype(np.float32), src.copy()
    for s in (8, 16, 32, 64, 128):
        b, den = R.nblur(out, w, s)
        new = ~w & (den > 0.04)
        out[new] = b[new]
        w |= new
    low, _ = R.nblur(out, w, 12)
    # detail with the measured field's own character: part of it follows the relief (a residual shift of a few
    # centimetres shows up as deviation on every slope), the rest is a random field of matching grain
    zs = R.gblur(np.nan_to_num(zm), 2.0)
    gy, gx = np.gradient(zs, RES)
    base, _ = R.nblur(np.where(ok, d, 0), ok, 0.5 / RES)
    det = np.where(ok, d - base, 0)
    inner = ok & ndi.binary_erosion(ok, iterations=8)
    A = np.column_stack([gx[inner], gy[inner]])[::7]
    coef = np.linalg.lstsq(A, det[inner][::7], rcond=None)[0]
    slope = coef[0] * gx + coef[1] * gy
    sl_b, _ = R.nblur(np.where(np.isfinite(zm), slope, 0), np.isfinite(zm), 0.5 / RES)
    slope = np.clip(slope - sl_b, -0.05, 0.05)
    rng = np.random.default_rng(seed)
    unit = lambda a: (a - a.mean()) / a.std()
    # the measured field is dashed along rays from mesh 1's sensor (the gap is that scanner's own blind spot):
    # grain of constant size, long along the local ray and short across it — one white-noise field filtered at
    # eight orientations and blended by the ray direction at each cell
    sx, sy = S.xy2px(S.sensor[REF][None, :2])[0]
    Hh, Ww = d.shape
    yy, xx = np.mgrid[0:Hh, 0:Ww]
    ang = np.arctan2(yy - sy, xx - sx)
    fy, fx = np.fft.fftfreq(Hh)[:, None], np.fft.rfftfreq(Ww)[None, :]
    white = np.fft.rfft2(rng.standard_normal((Hh, Ww)))
    acc, wsum = np.zeros((Hh, Ww)), np.zeros((Hh, Ww))
    for k in range(8):
        a = k * np.pi / 8
        u, v = fx * np.cos(a) + fy * np.sin(a), -fx * np.sin(a) + fy * np.cos(a)
        nk = unit(np.fft.irfft2(white * np.exp(-2 * np.pi ** 2 * ((u * 13.0) ** 2 + (v * 3.6) ** 2)), s=(Hh, Ww)))
        wk = np.cos(ang - a) ** 6
        acc += wk * nk
        wsum += wk ** 2
    streak = unit(acc / np.sqrt(wsum))
    blobs = unit(R.gblur(rng.standard_normal(d.shape).astype(np.float32), 13.0))
    fine = unit(R.gblur(rng.standard_normal(d.shape).astype(np.float32), 5.0))
    noise = unit(0.8 * streak + 0.55 * blobs + 0.25 * fine)
    noise = unit(noise * (0.55 + 0.45 * noise ** 2))        # mostly calm with a few strong spots, like the measured field
    sd_real = float(np.std(det[inner]))
    sd_slope = float(np.std(slope[inner]))
    resid = 0.8 * np.sqrt(max(1e-10, sd_real ** 2 - sd_slope ** 2))
    synth = low + slope + resid * noise
    # weld to the measured rim: at the seam the nearest measured value, fading into the stand-in over 30 cm
    dist, idx = ndi.distance_transform_edt(~ok, return_indices=True)
    rim = d[idx[0], idx[1]]
    t = np.clip(dist * RES / 0.30, 0, 1)
    t = t * t * (3 - 2 * t)
    f = np.where(need, rim * (1 - t) + synth * t, d).astype(np.float32)
    sm, _ = R.nblur(np.nan_to_num(f), np.isfinite(f), 1.5)
    f = np.where(need, sm, f)
    # pinholes in mesh 1 inside the overlap (too small to count as the gap): take the surrounding values
    tiny = ~np.isfinite(f) & np.isfinite(zm) & (sdf(S) > 0)
    for sg in (2.0, 5.0, 12.0):
        b, den = R.nblur(np.nan_to_num(f), np.isfinite(f), sg)
        new = tiny & ~np.isfinite(f) & (den > 0.05)
        f[new] = b[new]
    print(f"  gap fill: {need.sum() * RES * RES:.1f} m2 fabricated next to {ok.sum() * RES * RES:.1f} m2 measured; "
          f"detail sd {sd_real * 1000:.1f} mm (relief-bound {sd_slope * 1000:.1f}, shift {np.hypot(*coef) * 1000:.0f} mm)")
    S._dem[key] = f
    return f
