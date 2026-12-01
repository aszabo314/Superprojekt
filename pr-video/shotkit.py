"""shotkit: scripted stills, frame sequences and videos of the dataset meshes.

Built on the pr-figures software renderer (pr-figures/src: raster.c, render.py, style.py), with what a
moving camera needs on top: a world-fixed light, fixed texture normalisation, keyframed camera paths,
per-pixel depth compositing with opacity, a parallel frame loop and the ffmpeg hand-off.
GUIDE.md is the manual; shots/ holds worked examples. Run a shot with shoot.py.
"""
import os, sys, re, glob, json, math, time, subprocess, importlib.util
import numpy as np
from scipy import ndimage as ndi

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, ".."))
FIG = os.path.join(REPO, "pr-figures")
sys.path.insert(0, os.path.join(FIG, "src"))
import meshio, render as R, style as St          # noqa: E402  (pr-figures modules)

DATA = meshio.DATA
CACHE = os.path.join(HERE, "cache")
OUT = os.path.join(HERE, "out")
FONTS = os.path.join(FIG, "fonts")

# Identity colours, one per mesh in folder order: the app's Primitives.meshPalette, slot for slot. They only
# tell meshes apart. There is no "reference" mesh: the app's reference gold (#E69F00) is not in this list and
# must not be used for a mesh, a border or a matrix head, and nothing may single one mesh out.
PALETTE = ["#0072B2", "#009E73", "#D55E00", "#CC79A7", "#56B4E9", "#F0E442", "#9333EA", "#92400E", "#4D7C0F"]
LINE_MIN = 3.0        # thinnest line allowed, in pixels of a 1080p frame: still a full pixel in a 360p view
INK, TEXT, ACCENT = "#292524", "#0f172a", "#1a56db"
APP_BG = ((0.918, 0.945, 0.973), (0.816, 0.863, 0.910))      # the app's canvas gradient, top / bottom
LIGHT = (-0.50, 0.45, 0.74)                                  # world-fixed key light: from the north-west, 48 deg up


def rgb(c):
    """'#rrggbb' or an (r, g, b) triple in 0..1 -> float32 triple"""
    if isinstance(c, str):
        h = {"white": "ffffff", "black": "000000", "ink": INK[1:], "accent": ACCENT[1:]}.get(c, c).lstrip("#")
        return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255.0
    return np.asarray(c, np.float32)


def darker(c, k=0.58):
    return rgb(c) * k


def smooth(u):
    u = np.clip(u, 0.0, 1.0)
    return u * u * (3 - 2 * u)


def ramp(t, t0, t1):
    """0 before t0, 1 after t1, smoothstep between: the timing function for look changes"""
    return float(smooth((t - t0) / max(1e-9, t1 - t0)))


def fill_specks(mask, area):
    """a mask with its holes smaller than `area` pixels closed. Scans have pin-holes; outlining each one
    peppers the picture with dots."""
    lab, n = ndi.label(~mask)
    if n == 0:
        return mask
    small = np.bincount(lab.ravel()) < area
    small[0] = False
    return mask | small[lab]


def apply(T, P):
    return P @ T[:3, :3].T + T[:3, 3]


def blend_T(T, u):
    """rigid transform a fraction u of the way from identity to T (rotation about the axis of T)"""
    if u <= 0:
        return np.eye(4)
    if u >= 1:
        return np.asarray(T, float)
    A = np.asarray(T, float)[:3, :3]
    ang = math.acos(max(-1.0, min(1.0, (np.trace(A) - 1) / 2)))
    out = np.eye(4)
    if ang > 1e-9:
        w = np.array([A[2, 1] - A[1, 2], A[0, 2] - A[2, 0], A[1, 0] - A[0, 1]]) / (2 * math.sin(ang))
        a = ang * u
        K = np.array([[0, -w[2], w[1]], [w[2], 0, -w[0]], [-w[1], w[0], 0]])
        out[:3, :3] = np.eye(3) + math.sin(a) * K + (1 - math.cos(a)) * K @ K
    out[:3, 3] = np.asarray(T, float)[:3, 3] * u
    return out


# ───────────────────────────────────────── data ─────────────────────────────────────────

def datasets():
    return sorted(d for d in os.listdir(DATA) if os.path.isdir(os.path.join(DATA, d)))


def mesh_names(dataset):
    return meshio.meshes(dataset)


def _floats(path):
    """numbers of a centroid / sensor file; '#' comment lines are skipped, as the server does"""
    vals = []
    for line in open(path, "r", errors="ignore"):
        line = line.strip()
        if line and not line.startswith("#"):
            vals += [float(x) for x in line.replace(",", " ").split()]
    return vals


def load_mesh(dataset, mesh):
    """meshio.load with the server's centroid parsing (SETSM centroid files carry a comment line).
    Shares pr-figures' parse cache."""
    key = os.path.join(meshio.CACHE, f"{dataset}__{mesh}.npz".replace(" ", "_"))
    folder = os.path.join(DATA, dataset, mesh)
    objs = sorted(glob.glob(os.path.join(folder, "*.obj")))
    cfile = glob.glob(os.path.join(folder, "*centroid.txt"))
    centroid = np.array(_floats(cfile[0])[:3]) if cfile else np.zeros(3)
    base = os.path.splitext(objs[0])[0]
    atlas = next((p for p in (base + "_atlas.jpg", base + ".jpg") if os.path.exists(p)), None)
    if os.path.exists(key):
        z = np.load(key)
        V, VT, F, FT = z["V"], z["VT"], z["F"], z["FT"]
    else:
        V, VT, F, FT = meshio._parse_obj(objs[0])
        ok = ~np.isnan(V[F]).any(axis=(1, 2))
        F, FT = F[ok], FT[ok]
        np.savez(key, V=V, VT=VT, F=F, FT=FT)
    M = meshio.Mesh(mesh, V, F, VT, FT, centroid, atlas)
    sfile = glob.glob(os.path.join(folder, "*sensor.txt"))
    M.sensor = np.array(_floats(sfile[0])[:3]) if sfile else centroid.copy()
    return M


_TEX = {}


def texture(M, size=4096, gray=False):
    """the mesh atlas as uint8, (size, size) or (size, size, 3), longest side scaled to `size` (never enlarged).
    Cached on disk and memory-mapped, so parallel workers share one copy."""
    from PIL import Image
    Image.MAX_IMAGE_PIXELS = None
    key = (M.atlas, size, gray)
    if key in _TEX:
        return _TEX[key]
    os.makedirs(CACHE, exist_ok=True)
    tag = re.sub(r"[^A-Za-z0-9]+", "_", os.path.relpath(M.atlas, DATA))
    f = os.path.join(CACHE, f"tex_{tag}_{size}_{'l' if gray else 'rgb'}.npy")
    if not os.path.exists(f):
        im = Image.open(M.atlas)
        k = min(1.0, size / max(im.size))
        wh = (max(1, round(im.size[0] * k)), max(1, round(im.size[1] * k)))
        im.draft("L" if gray else "RGB", wh)
        im = im.convert("L" if gray else "RGB").resize(wh, Image.LANCZOS)
        tmp = f + f".{os.getpid()}.tmp.npy"
        np.save(tmp, np.asarray(im, np.uint8))
        os.replace(tmp, f)
    _TEX[key] = np.load(f, mmap_mode="r")
    return _TEX[key]


def tex_levels(tex, p=(2, 99)):
    """fixed black / white points of an atlas (percentiles of its used, non-black texels).
    Per-frame percentiles, as the stills use, would make a video pump."""
    key = ("lv", id(tex), p)
    if key not in _TEX:
        t = np.asarray(tex[::7, ::7])
        lum = t if t.ndim == 2 else t.mean(2)
        v = lum[lum > 4]
        _TEX[key] = tuple(float(x) for x in np.percentile(v, p)) if v.size else (0.0, 255.0)
    return _TEX[key]


def sample_tex(tex, uv):
    """bilinear atlas lookup at uv (n, 2), v up; returns (n,) or (n, 3) float32 in 0..1"""
    h, w = tex.shape[:2]
    x = np.clip(uv[:, 0] % 1.0 * w - 0.5, 0, w - 1.001)
    y = np.clip((1 - uv[:, 1] % 1.0) * h - 0.5, 0, h - 1.001)
    x0, y0 = x.astype(np.int32), y.astype(np.int32)
    fx, fy = (x - x0).astype(np.float32), (y - y0).astype(np.float32)
    if tex.ndim == 3:
        fx, fy = fx[:, None], fy[:, None]
    a = tex[y0, x0] * (1 - fx) + tex[y0, x0 + 1] * fx
    b = tex[y0 + 1, x0] * (1 - fx) + tex[y0 + 1, x0 + 1] * fx
    return ((a * (1 - fy) + b * fy) / 255.0).astype(np.float32)


class Item:
    """one mesh of a scene: V = vertices in the scene's local frame at the displayed pose"""

    def __init__(self, i, M, V, color):
        self.i, self.M, self.name, self.V, self.F, self.color = i, M, M.name, V, M.F, color
        self.V0 = V                      # as loaded
        self.T = np.eye(4)               # as loaded -> registered (local frame), identity when unknown
        self._N = None
        self.label = f"Mesh {i + 1}"

    @property
    def N(self):
        if self._N is None:
            F, V = self.F, self.V0
            n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
            acc = np.zeros_like(V)
            for k in range(3):
                for c in range(3):
                    acc[:, c] += np.bincount(F[:, k], weights=n[:, c], minlength=len(V))
            self._N = acc / np.maximum(np.linalg.norm(acc, axis=1, keepdims=True), 1e-20)
        return self._N

    @property
    def has_uv(self):
        return self.M.atlas is not None and len(self.M.VT) > 0


class Scene:
    """Meshes of one dataset in a common local frame (metres; x east, y north, z up; origin at the middle of
    the selection's bounding box, on its lowest point).

    meshes: None = all, or a list of indices into the sorted folder names and / or name fragments.
    zex: vertical exaggeration applied when drawing (coordinates you pass in and get back stay true).
    registered: 'study' only: the trimmed ICP of pr-figures (every scan onto scan 1); False = as loaded.
    transforms: {mesh name: 4x4 in WORLD coordinates} for any other registration."""

    def __init__(self, dataset, meshes=None, zex=1.0, registered=False, transforms=None):
        self.dataset = dataset
        self.all_names = mesh_names(dataset)
        sel = range(len(self.all_names)) if meshes is None else [self._index(m) for m in meshes]
        Ms = [(i, load_mesh(dataset, self.all_names[i])) for i in sel]
        lo = np.min([M.V.min(0) + M.centroid for _, M in Ms], 0)
        hi = np.max([M.V.max(0) + M.centroid for _, M in Ms], 0)
        self.origin = np.array([(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]])
        self.zex, self.zs = float(zex), np.array([1.0, 1.0, float(zex)])
        self.items = [Item(i, M, M.V + (M.centroid - self.origin), PALETTE[i % len(PALETTE)]) for i, M in Ms]
        Tw = dict(transforms or {})
        if registered:
            Tw.update(study_registration())
        for it in self.items:
            if it.name in Tw:
                it.T = _shift(np.asarray(Tw[it.name], float), self.origin)
        self.pose(registered=bool(Tw))
        self._grid = {}

    def _index(self, m):
        if isinstance(m, (int, np.integer)):
            return int(m)
        hit = [i for i, n in enumerate(self.all_names) if n == m] or [i for i, n in enumerate(self.all_names) if m in n]
        if len(hit) != 1:
            raise ValueError(f"mesh '{m}' matches {len(hit)} of {self.all_names}")
        return hit[0]

    def __getitem__(self, m):
        """item by position in this scene (int) or by name fragment"""
        if isinstance(m, (int, np.integer)):
            return self.items[m]
        hit = [it for it in self.items if it.name == m] or [it for it in self.items if m in it.name]
        if len(hit) != 1:
            raise ValueError(f"mesh '{m}' matches {len(hit)} items")
        return hit[0]

    def pose(self, registered=True):
        """switch every item between its as-loaded and its registered pose (drops cached grids)"""
        for it in self.items:
            it.V = apply(it.T, it.V0) if registered else it.V0
        self.registered = registered
        self._grid = {}

    # ── extent, framing ──
    def points(self, items=None, n=4000):
        its = self.items if items is None else items
        return np.concatenate([it.V[:: max(1, len(it.V) // n)] for it in its])

    def bounds(self, items=None):
        P = self.points(items, 200000)
        return P.min(0), P.max(0)

    def world(self, P):
        """local -> world coordinates (what the app's cursor readout and the server use)"""
        return np.asarray(P, float) + self.origin

    def local(self, Pw):
        return np.asarray(Pw, float) - self.origin

    def frame(self, az, el, items=None, fov=30.0, margin=0.06, aspect=16 / 9, ortho=False, pts=None):
        """the pose from direction (az, el) that fits the items (or the given local points) into the picture"""
        P = (self.points(items) if pts is None else np.asarray(pts, float)) * self.zs
        W, H = int(round(900 * aspect)), 900
        if ortho:
            cam = R.Camera.orbit(W, H, [0, 0, 0], 500, az, el, ortho_h=10, ss=1)
            v = cam.view(P)
            lo, hi = v.min(0), v.max(0)
            c = (lo + hi) / 2
            tgt = cam.eye + c[0] * cam.R[0] + c[1] * cam.R[1] + c[2] * cam.R[2]
            hh = max((hi[1] - lo[1]) / 2, (hi[0] - lo[0]) / 2 * H / W) * (1 + 2 * margin)
            return Pose(tgt / self.zs, az, el, dist=4 * float(np.linalg.norm(hi - lo)) + 10, ortho=hh)
        cam = R.Camera.fit(W, H, P, az, el, fov=fov, margin=margin, ss=1)
        return Pose(cam.target / self.zs, az, el, dist=float(np.linalg.norm(cam.eye - cam.target)), fov=fov)

    def camera(self, pose, q):
        return R.Camera.orbit(q.W, q.H, np.asarray(pose.target, float) * self.zs, pose.dist, pose.az, pose.el,
                              fov=pose.fov, ortho_h=pose.ortho, ss=q.ss)

    def grid(self, res=None):
        """the top-down 2.5D view of the scene (heights, footprints, differences); see Grid"""
        key = res
        if key not in self._grid:
            self._grid[key] = Grid(self, res)
        return self._grid[key]

    def icp(self, moving, onto, radius=None, **kw):
        """trimmed point-to-plane ICP of one item onto another (pr-figures scene.icp); sets and returns item.T.
        radius: only vertices of `moving` within this many metres (in plan) of `onto` take part."""
        from scipy.spatial import cKDTree
        from scene import icp as _icp
        a, b = self[moving] if not isinstance(moving, Item) else moving, self[onto] if not isinstance(onto, Item) else onto
        lo, hi = self.bounds([a, b])
        radius = radius or 0.01 * float(np.linalg.norm(hi - lo))
        d, _ = cKDTree(b.V0[:, :2]).query(a.V0[:, :2], distance_upper_bound=radius)
        src = a.V0[np.isfinite(d)]
        a.T = _icp(src, b.V0, b.N, **kw)
        return a.T


def _shift(Tw, origin):
    """a rigid transform given in world coordinates, expressed in the frame `world - origin`"""
    T = np.array(Tw, float)
    T[:3, 3] = Tw[:3, 3] + Tw[:3, :3] @ origin - origin
    return T


def study_registration():
    """{mesh name: world 4x4} of the study scans onto scan 1, from the pr-figures cache (built on demand)"""
    reg, raw = os.path.join(meshio.CACHE, "study_reg.json"), os.path.join(meshio.CACHE, "study_dems_raw.npz")
    if not os.path.exists(raw):
        subprocess.check_call([sys.executable, os.path.join(FIG, "src", "prep.py")])
    if not os.path.exists(reg):
        import scene as figscene
        figscene.Scene()
    o = np.load(raw)["origin"]
    out = {}
    for name, T in zip(mesh_names("study"), json.load(open(reg))):
        T = np.array(T, float)
        Tw = T.copy()
        Tw[:3, 3] = T[:3, 3] - T[:3, :3] @ o + o
        out[name] = Tw
    return out


class Grid:
    """Top-down elevation grids of the scene's items at their current pose, on one common raster
    (row 0 = north). Everything 2.5D is arithmetic here: footprints, overlaps, height differences.
    Sample any grid field at world XY with sample(); that is how marks are draped on a rendered surface."""

    def __init__(self, scene, res=None, n_max=2400):
        self.S = scene
        lo, hi = scene.bounds()
        self.c = (lo[:2] + hi[:2]) / 2
        self.half = float(max(hi[0] - lo[0], hi[1] - lo[1]) / 2 * 1.03)
        self.res = float(res or max(0.02, 2 * self.half / n_max))
        self.n = int(2 * self.half / self.res)
        self.ztop = float(hi[2]) + 10.0
        self._f = {}

    def _cam(self):
        return R.Camera(self.n, self.n, eye=[self.c[0], self.c[1], self.ztop], target=[self.c[0], self.c[1], self.ztop - 1],
                        up=(0, 1, 0), ortho_h=self.half, ss=1)

    def dem(self, it):
        """height of the item's top surface per cell (NaN where it has none)"""
        key = ("dem", id(it))
        if key not in self._f:
            L = R.rasterize(self._cam(), it.V, it.F)
            self._f[key] = np.where(L.mask, self.ztop - L.depth, np.nan).astype(np.float32)
        return self._f[key]

    def cover(self, it, smooth_m=None):
        """the item's footprint as a smoothed boolean mask"""
        s = (4 * self.res if smooth_m is None else smooth_m) / self.res
        return R.gblur(np.isfinite(self.dem(it)).astype(np.float32), s) > 0.5

    def sdf(self, it, smooth_m=None, fill_holes=False):
        """signed distance in metres to the item's footprint boundary, positive inside"""
        key = ("sdf", id(it), smooth_m, fill_holes)
        if key not in self._f:
            m = self.cover(it, smooth_m)
            if fill_holes:
                m = ndi.binary_fill_holes(m)
            self._f[key] = ((ndi.distance_transform_edt(m) - ndi.distance_transform_edt(~m)) * self.res).astype(np.float32)
        return self._f[key]

    def diff(self, a, b, smooth_px=2.5):
        """signed height difference a - b in metres (NaN where either is missing), lightly smoothed"""
        d = self.dem(a) - self.dem(b)
        ok = np.isfinite(d)
        s, _ = R.nblur(np.where(ok, d, 0), ok, smooth_px)
        return np.where(ok, s, np.nan).astype(np.float32)

    def xy2px(self, xy):
        xy = np.atleast_2d(np.asarray(xy, float))
        k = self.n / (2 * self.half)
        return np.stack([self.n / 2 + (xy[:, 0] - self.c[0]) * k, self.n / 2 - (xy[:, 1] - self.c[1]) * k], 1)

    def px2xy(self, px):
        px = np.atleast_2d(np.asarray(px, float))
        k = (2 * self.half) / self.n
        return np.stack([self.c[0] + (px[:, 0] - self.n / 2) * k, self.c[1] + (self.n / 2 - px[:, 1]) * k], 1)

    def sample(self, field, xy, order=1, cval=np.nan):
        """field at local XY of any shape (..., 2)"""
        k = self.n / (2 * self.half)
        c = np.stack([self.n / 2 - (xy[..., 1] - self.c[1]) * k - 0.5, self.n / 2 + (xy[..., 0] - self.c[0]) * k - 0.5])
        return ndi.map_coordinates(field, c, order=order, mode="constant", cval=cval)

    def height(self, it, xy):
        """item height at local XY points (n, 2); NaN off the mesh"""
        return self.sample(self.dem(it), np.atleast_2d(np.asarray(xy, float)), order=0)

    def on(self, it, xy):
        """a local XY point lifted onto the item's surface -> (x, y, z)"""
        xy = np.asarray(xy, float)
        return np.array([xy[0], xy[1], float(np.nan_to_num(self.height(it, xy[None])[0]))])


# ───────────────────────────────────────── camera ─────────────────────────────────────────

class Pose:
    """An orbit pose, the app's own parameterisation: the camera looks at `target` (local, true metres) from
    azimuth az (degrees counter-clockwise from east, 0 = camera east of the target, -90 = south of it) and
    elevation el (degrees above the horizon, 90 = straight down, north up), `dist` metres away.
    fov = vertical field of view; ortho = half the picture height in metres (orthographic, dist only orders depth)."""

    def __init__(self, target, az, el, dist=50.0, fov=30.0, ortho=None):
        self.target = np.asarray(target, float)
        self.az, self.el, self.dist, self.fov, self.ortho = float(az), float(el), float(dist), float(fov), ortho

    def but(self, **kw):
        d = dict(target=self.target, az=self.az, el=self.el, dist=self.dist, fov=self.fov, ortho=self.ortho)
        d.update(kw)
        return Pose(**d)

    def height_m(self):
        """metres the picture spans top to bottom at the target"""
        return 2 * self.ortho if self.ortho else 2 * self.dist * math.tan(math.radians(self.fov) / 2)

    def __repr__(self):
        t = self.target
        v = f"ortho={self.ortho:.3f}" if self.ortho else f"dist={self.dist:.3f}, fov={self.fov:g}"
        return f"Pose(({t[0]:.3f}, {t[1]:.3f}, {t[2]:.3f}), az={self.az:.2f}, el={self.el:.2f}, {v})"


def look(eye, target, fov=30.0):
    """the pose of a camera standing at `eye` looking at `target`"""
    d = np.asarray(eye, float) - np.asarray(target, float)
    r = float(np.linalg.norm(d))
    return Pose(target, math.degrees(math.atan2(d[1], d[0])), math.degrees(math.asin(d[2] / r)), r, fov)


class Path:
    """Keyframed camera path, the same curve as the app's CamPath.eval: cubic Hermite per channel over
    target, unwrapped azimuth, elevation and log distance. At a `hold` key (and at both ends) the camera
    comes to rest, so every move eases in and out; a key with hold=False is passed through without stopping.

        path = Path(pose_a).to(pose_b, 4).wait(1).to(pose_c, 6, turns=1)
        pose = path.at(t)
    """

    def __init__(self, pose):
        self.keys = [dict(pose=pose, sec=0.0, hold=True, turns=0)]

    def to(self, pose, seconds, hold=True, turns=0):
        """turns: extra full orbits around the target on the way (signed; + = counter-clockwise from above)"""
        self.keys.append(dict(pose=pose, sec=max(0.05, float(seconds)), hold=hold, turns=turns))
        return self

    def wait(self, seconds):
        return self.to(self.keys[-1]["pose"], seconds)

    @property
    def total(self):
        return sum(k["sec"] for k in self.keys[1:])

    def times(self):
        return list(np.cumsum([k["sec"] for k in self.keys]))

    def at(self, t):
        ks, n = self.keys, len(self.keys)
        if n == 1:
            return ks[0]["pose"]
        times = np.cumsum([k["sec"] for k in ks])
        az = [ks[0]["pose"].az]
        for i in range(1, n):
            d = (ks[i]["pose"].az - ks[i - 1]["pose"].az + 180.0) % 360.0 - 180.0
            az.append(az[-1] + d + 360.0 * ks[i]["turns"])
        if t >= times[-1]:
            return ks[-1]["pose"].but(az=az[-1])
        t = max(0.0, t)
        i = min(n - 2, int(np.searchsorted(times, t, side="right")) - 1)
        d = times[i + 1] - times[i]
        s = (t - times[i]) / d
        s2, s3 = s * s, s * s * s

        def herm(f):
            def tan(j):
                if j == 0 or j == n - 1 or ks[j]["hold"]:
                    return 0.0
                return (f(j + 1) - f(j - 1)) / (times[j + 1] - times[j - 1])
            return ((2 * s3 - 3 * s2 + 1) * f(i) + (s3 - 2 * s2 + s) * d * tan(i)
                    + (3 * s2 - 2 * s3) * f(i + 1) + (s3 - s2) * d * tan(i + 1))

        P = [k["pose"] for k in ks]
        tgt = np.array([herm(lambda j, c=c: P[j].target[c]) for c in range(3)])
        both_ortho = P[i].ortho and P[i + 1].ortho
        return Pose(tgt, herm(lambda j: az[j]), herm(lambda j: P[j].el),
                    math.exp(herm(lambda j: math.log(P[j].dist))), herm(lambda j: P[j].fov),
                    math.exp(herm(lambda j: math.log(P[j].ortho or P[i].ortho))) if both_ortho else P[i].ortho)

    def app_keys(self, scene, common_centroid, scale=1.0, hidden=None):
        """the path as the app's checkpoint 'path' array (render space), to replay it in Superprojekt.
        common_centroid: the app's CommonCentroid in WORLD coordinates; hidden: per key, mesh names to hide."""
        out = []
        for j, k in enumerate(self.keys):
            p = k["pose"]
            c = (scene.world(p.target) - np.asarray(common_centroid, float)) * scale
            out.append(dict(c=[float(x) for x in c], phi=math.radians(p.az), theta=math.radians(p.el), r=p.dist * scale,
                            s=k["sec"] if j else 4.0, turns=int(k["turns"]), hold=bool(k["hold"]), fade=1.0,
                            hidden=list((hidden or {}).get(j, []))))
        return out


class Track:
    """a scalar (or vector) over time: Track((0, 0.0), (2, 1.0), (5, 1.0)).at(t), smoothstep between knots"""

    def __init__(self, *knots):
        self.t = [k[0] for k in knots]
        self.v = [np.asarray(k[1], float) for k in knots]

    def at(self, t):
        if t <= self.t[0]:
            return self.v[0]
        for i in range(1, len(self.t)):
            if t <= self.t[i]:
                u = smooth((t - self.t[i - 1]) / max(1e-9, self.t[i] - self.t[i - 1]))
                return self.v[i - 1] * (1 - u) + self.v[i] * u
        return self.v[-1]


# ───────────────────────────────────────── one frame ─────────────────────────────────────────

class Q:
    """frame geometry: final size, supersampling, and K = picture height / 1080. Every line width and font
    size in this module is given in pixels of a 1080p frame and multiplied by K, so a draft, a 1080p and a
    4K render look alike; multiply any pixel measure you invent by K too."""

    def __init__(self, W, H, ss=2, K=1.0, draft=False):
        self.W, self.H, self.ss, self.K, self.draft = int(W), int(H), int(ss), float(K), draft


def colormap(name):
    """a matplotlib colormap as a function values in 0..1 -> rgb"""
    import matplotlib
    lut = (matplotlib.colormaps[name](np.linspace(0, 1, 512))[:, :3]).astype(np.float32)
    return lambda v: lut[np.clip((np.nan_to_num(v) * 511).astype(np.int32), 0, 511)]


class Frame:
    """One frame, built at ss x the final size.

        f = Frame(scene, pose, q)
        f.ghost(item)                       # drawn at once, under everything, never occluding
        f.surface(item, "texture")          # queued; all surfaces are depth-composited by finish()
        f.ring(xy, radius)                  # draped marks, applied on the composited surface
        img = f.finish()                    # float rgb at the final size

    Draw calls take pixel sizes at the nominal resolution; K and ss are applied here."""

    def __init__(self, scene, pose, q, bg=(1, 1, 1), light=LIGHT):
        self.S, self.q, self.pose = scene, q, pose
        self.cam = scene.camera(pose, q)
        self.ss, self.Hs, self.Ws = q.ss, q.H * q.ss, q.W * q.ss
        self.px = q.K * q.ss                                   # 1080p pixel -> buffer pixels
        self.light = R.norm(light)
        self.ppm = self.Hs / max(1e-9, pose.height_m())        # buffer pixels per metre at the target
        self.page = self._background(bg)
        self.bg = self.page.copy()
        self._L, self._solids, self._marks = {}, [], []
        self.vis_mask = np.zeros((self.Hs, self.Ws), bool)

    def _background(self, bg):
        if isinstance(bg, str) and bg == "app":
            bg = APP_BG
        if np.ndim(bg) == 2:                                   # (top, bottom) vertical gradient
            a = np.linspace(0, 1, self.Hs, dtype=np.float32)[:, None, None]
            return np.broadcast_to(rgb(bg[0]) * (1 - a) + rgb(bg[1]) * a, (self.Hs, self.Ws, 3)).copy()
        return np.broadcast_to(rgb(bg), (self.Hs, self.Ws, 3)).copy()

    # ── geometry ──
    def screen(self, P):
        """local point(s) (true metres) -> final pixel coordinates (n, 2)"""
        return self.cam.screen(np.atleast_2d(np.asarray(P, float)) * self.S.zs)[0]

    def in_front(self, P):
        return self.cam.screen(np.atleast_2d(np.asarray(P, float)) * self.S.zs)[1] > 0

    def raster(self, it, T=None, offset=None):
        """(Layer, per-pixel local position, displayed vertices) of an item, cached for this frame.
        T: extra 4x4 applied to the item's displayed vertices; offset: extra translation (an exploded view)."""
        key = (id(it), None if T is None else np.asarray(T).tobytes(), None if offset is None else tuple(offset))
        if key not in self._L:
            V = it.V
            if T is not None:
                V = apply(np.asarray(T, float), V)
            if offset is not None:
                V = V + np.asarray(offset, float)
            L = R.rasterize(self.cam, V * self.S.zs, it.F)
            self._L[key] = (L, L.attr(V), V)
        return self._L[key]

    def _normals(self, it, L, T):
        vn = it.N if self.S.registered is False else it.N @ it.T[:3, :3].T
        if T is not None:
            vn = vn @ np.asarray(T, float)[:3, :3].T
        vn = vn / self.S.zs
        vn = vn / np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-12)
        N = St.pix_normals(L, vn)
        if self.cam.ortho_h is None:                           # two-sided: turn normals toward the camera
            m = L.mask
            P = L.attr(L.V)
            back = ((P - self.cam.eye.astype(np.float32)) * N).sum(2) > 0
        else:
            back = (N @ self.cam.R[2].astype(np.float32)) > 0
        N[back & L.mask] *= -1
        return N

    def shade(self, it, L, T=None, ao=(0.012, 0.06), ao_k=(0.35, 0.35), fill=0.35):
        """soft plaster shading, about 1 on flat ground. ao: occlusion radii as fractions of the picture height"""
        N = self._normals(it, L, T)
        hm = self.pose.height_m()
        g = St.clay(L, N, self.cam, lo=0.0, hi=1.0, ao_m=(ao[0] * hm, ao[1] * hm), ao_k=ao_k, light=self.light, fill=fill)
        return np.clip(g / ((1 - fill) * max(0.05, float(self.light[2])) + fill), 0, 1.25)

    def silhouette(self, L, width=1.5, k=12.0, boundary=True):
        """depth-break outlines (+ the mesh's own boundary), coverage 0..1. A break is marked on both sides,
        so the line is about 2 x width. k: how sharp a break must be (depth jump per metre of picture
        plane); independent of camera distance, unlike style.silhouette"""
        w = max(1, int(round(width * self.px)))
        e = R.silhouette(L.depth, L.mask, thresh=k * w / self.ppm, width=w)
        if boundary:
            e = np.maximum(e, R.mask_outline(self.whole(L.mask), max(1, int(round(LINE_MIN * self.px)))).astype(np.float32))
        return ndi.gaussian_filter(e, 0.5 * self.ss) if self.ss > 1 else e

    def whole(self, mask):
        """the mask without its pin-holes (holes under about 12 x 12 pixels of a 1080p frame)"""
        return fill_specks(mask, (12 * self.px) ** 2)

    def levels(self, value, mask, width=LINE_MIN):
        """lines where `value` crosses integers, `width` pixels wide on screen. Where the lines would run
        closer than 3 widths they fade out (to nothing at 1.5), so steep ground thins instead of filling in,
        and nothing pops as the camera moves (render.edge_lines cuts off hard)."""
        w = max(LINE_MIN, width) * self.px
        gy, gx = np.gradient(value)
        g = np.sqrt(gx * gx + gy * gy) + 1e-9
        f = value - np.floor(value + 0.5)
        line = np.clip(w * 0.5 + 0.5 - np.abs(f) / g, 0, 1)
        fade = np.clip((1.0 / (g * w) - 1.5) / 1.5, 0, 1)
        ok = mask & ndi.binary_erosion(mask, iterations=1)
        return np.where(ok, line * fade, 0).astype(np.float32)

    def isolines(self, L, P, spacing, width=LINE_MIN):
        """elevation contour coverage 0..1 at a spacing in metres. 'auto' = a twelfth of the scene's relief,
        rounded: a property of the scene, so the lines do not jump when the camera zooms"""
        if spacing == "auto":
            lo, hi = self.S.bounds()
            spacing = St.nice_step(max(1e-6, float(hi[2] - lo[2])) / 12)
        zs, _ = R.nblur(P[..., 2], L.mask, 2.0 * self.ss)
        return self.levels(zs / spacing, L.mask, width)

    def field(self, it, grid_field, grid=None, T=None, offset=None, cval=np.nan):
        """a Grid field sampled under every pixel of the item (for where= masks and scalar looks)"""
        L, P, _ = self.raster(it, T, offset)
        g = grid or self.S.grid()
        return np.where(L.mask, g.sample(grid_field, P[..., :2], cval=cval), cval)

    # ── looks ──
    def ghost(self, it, color=None, alpha=0.16, iso="auto", iso_alpha=0.5, sil=0.85, border=6.0, where=None,
              opacity=1.0, T=None, offset=None):
        """the figures' ghost: a flat tint of the identity colour, elevation lines, outlines, a coloured border
        (the same for every mesh). Drawn immediately on the page, so it lies under every surface and never hides one."""
        if opacity <= 0:
            return None
        L, P, _ = self.raster(it, T, offset)
        col = rgb(it.color if color is None else color)
        gm = L.mask.astype(np.float32) * opacity
        if where is not None:
            gm = gm * where
        R.over(self.page, col, alpha * gm)
        if iso:
            R.over(self.page, darker(col), iso_alpha * self.isolines(L, P, iso) * gm)
        if sil:
            R.over(self.page, darker(col), sil * np.clip(self.silhouette(L), 0, 1) * gm)
        if border:
            b = St.boundary(self.whole(L.mask if where is None else (gm > 0.5 * opacity)), border, self.px)
            R.over(self.page, (1, 1, 1), 0.8 * np.clip(ndi.gaussian_filter(b, 1.5 * self.px) * 1.6, 0, 1) * opacity)
            R.over(self.page, col, np.clip(b, 0, 1) * opacity)
        return L.mask

    def surface(self, it, look="texture", opacity=1.0, where=None, T=None, offset=None, color=None, tint=0.0,
                gray=False, tex_size=4096, tex_range=(0.60, 1.04), levels="auto", shading=0.5, iso=None, iso_alpha=0.45, sil=0.55,
                rim=0.0, values=None, rng=None, cmap=None, ramp_kw=None, value_iso=True, nodata=(0.80, 0.81, 0.83),
                priority=0.0, ao=(0.012, 0.06)):
        """queue an opaque (or fading) surface. look:
          'texture'  the photo atlas times the plaster shading (gray=True: the figures' greyscale look).
                     levels=(0, 255), tex_range=(0, 1), shading=0 is the atlas exactly as it is: real colour
          'clay'     plain plaster; tint > 0 mixes in the identity colour (or `color`)
          'flat'     the identity colour, shaded
          'white'    the near-white surface of the app's colour isolation
          'scalar'   values = per-vertex array, or a per-pixel array from field(); rng = (lo, hi);
                     cmap = None for the app's diverging ramp (rng spans 0), or a matplotlib colormap name
        where: per-pixel 0..1 mask (buffer size) limiting where the surface is solid. opacity: 0..1 dissolve.
        sil: strength of the outlines at depth breaks; rim: strength of a line along the mesh's own boundary
        (0 = scans join without a seam line).
        priority: metres by which this surface wins a depth tie (coincident scans flicker without it)."""
        if opacity <= 0:
            return None
        L, P, _ = self.raster(it, T, offset)
        g = self.shade(it, L, T, ao=ao)
        col = rgb(it.color if color is None else color)
        if look == "texture" and not it.has_uv:
            look = "clay"
        if look == "texture":
            tex = texture(it.M, tex_size, gray or Image_mode(it.M) == "L")
            a, b = tex_levels(tex) if levels == "auto" else levels
            m = L.mask
            uv = L.attr(it.M.VT, it.M.FT)[m]
            t = np.clip((sample_tex(tex, uv) * 255.0 - a) / max(1e-6, b - a), 0, 1)
            t = tex_range[0] + (tex_range[1] - tex_range[0]) * t
            out = np.ones((self.Hs, self.Ws, 3), np.float32)
            sh = (1 - shading) + shading * g[m]
            if len(sh):                                        # a mesh may lie entirely outside the picture
                out[m] = np.clip(t * sh if t.ndim == 1 else t * sh[:, None], 0, 1).reshape(len(sh), -1)
        elif look == "clay":
            base = np.clip(0.50 + 0.48 * g, 0, 1)[..., None]
            out = base * (1 - tint) + col * tint * np.clip(0.55 + 0.45 * g, 0, 1.1)[..., None]
        elif look == "flat":
            out = col * np.clip(0.45 + 0.55 * g, 0, 1.15)[..., None]
        elif look == "white":
            v = 0.70 + 0.30 * np.clip(g, 0, 1) ** 1.6
            out = np.repeat(v[..., None], 3, 2)
        elif look == "scalar":
            d = L.attr(np.asarray(values, np.float32)) if np.ndim(values) == 1 else np.asarray(values, np.float32)
            lo, hi = rng
            ok = np.isfinite(d)
            if cmap is None:
                out = St.diff_color(np.nan_to_num(d), lo, hi, **(ramp_kw or {}))
            else:
                out = colormap(cmap)((np.nan_to_num(d) - lo) / max(1e-12, hi - lo))
            out = np.array(out, np.float32)
            out[~ok] = nodata
            out *= (0.62 + 0.38 * np.clip(g, 0, 1.15))[..., None]
            if value_iso:
                step = St.nice_step((hi - lo) / 8)
                dl = self.levels(np.nan_to_num(d) / step, L.mask & ok)
                dl *= (np.nan_to_num(d) > lo + 0.02 * (hi - lo)) & (np.nan_to_num(d) < hi - 0.02 * (hi - lo))
                out *= (1 - 0.30 * dl)[..., None]
        else:
            raise ValueError(look)
        if iso:
            out = out * (1 - iso_alpha * self.isolines(L, P, iso))[..., None]
        if sil:
            out = out * (1 - sil * np.clip(self.silhouette(L, boundary=False), 0, 1))[..., None]
        if rim:
            out = out * (1 - rim * St.boundary(self.whole(L.mask), LINE_MIN, self.px))[..., None]
        a = L.mask.astype(np.float32)
        if where is not None:
            a = a * np.clip(where, 0, 1)
        self._solids.append(dict(rgb=out.astype(np.float32), a=a * float(opacity), depth=L.depth - priority, P=P))
        return a > 0.5

    # ── draped marks (applied by finish() on the composited surfaces) ──
    def ring(self, xy, radius, color=INK, width=6.0, casing=(1, 1, 1), fill=None, alpha=1.0):
        """a circle of `radius` metres around local xy, lying on whatever surface is visible there"""
        xy = np.asarray(xy, float)

        def mark(page, P, vis):
            d = np.hypot(P[..., 0] - xy[0], P[..., 1] - xy[1]) - radius
            self._band(page, d, vis, color, width, casing, fill, alpha)
        self._marks.append(mark)

    def outline(self, grid_field, color=INK, width=6.0, casing=(1, 1, 1), fill=None, alpha=1.0, level=0.0, grid=None):
        """the level set of a Grid field (usually an sdf) as a line of constant screen width, with an optional
        tint inside (field > level)"""
        g = grid or self.S.grid()

        def mark(page, P, vis):
            d = np.where(vis, g.sample(grid_field, P[..., :2], cval=-9.0), -9.0) - level
            self._band(page, -d, vis, color, width, casing, fill, alpha)
        self._marks.append(mark)

    def _band(self, page, d, vis, color, width, casing, fill, alpha):
        width = max(LINE_MIN, width)
        gy, gx = np.gradient(d)
        gr = np.where(vis, np.sqrt(gx * gx + gy * gy), 0) + 1e-9
        dp = np.abs(d) / gr
        if fill is not None:
            R.over(page, rgb(fill[0]), fill[1] * alpha * ((d < 0) & vis))
        if casing is not None:
            R.over(page, rgb(casing), 0.85 * alpha * np.clip((width + 5.0) * self.px * 0.5 + 0.5 - dp, 0, 1) * vis)
        R.over(page, rgb(color), alpha * np.clip(width * self.px * 0.5 + 0.5 - dp, 0, 1) * vis)

    # ── compositing ──
    def finish(self, shadow=0.22, edge=0.85, vignette=0.0, down=True):
        """depth-composite the queued surfaces over the page, apply draped marks, return the final image.
        shadow: strength of the soft drop shadow under the solids; edge: strength of the dark rim where the
        solids end against the page; vignette: everything but the solids fades toward the frame."""
        Hs, Ws, S = self.Hs, self.Ws, self._solids
        vis = np.zeros((Hs, Ws), bool)
        P = np.zeros((Hs, Ws, 3), np.float32)
        if S:
            D = np.stack([np.where(s["a"] > 0, s["depth"], np.inf) for s in S])
            near = np.argmin(D, 0)
            vis = np.isfinite(np.min(D, 0))
            cover = np.zeros((Hs, Ws), np.float32)
            for s in S:
                cover = np.maximum(cover, s["a"])
            if shadow:
                sh = St.drop_shadow(cover > 0.5, self.ss, dx=0, dy=7 * self.q.K, blur=10 * self.q.K, strength=shadow)
                self.page *= (1 - sh * (1 - cover))[..., None]
            if all(float(s["a"].max()) in (0.0, 1.0) and ((s["a"] == 0) | (s["a"] == 1)).all() for s in S):
                for k, s in enumerate(S):
                    m = vis & (near == k)
                    self.page[m] = s["rgb"][m]
                    P[m] = s["P"][m]
            else:                                              # fading surfaces: back to front per pixel
                order = np.argsort(-D, 0, kind="stable")
                A = np.stack([s["a"] for s in S])
                for r in range(len(S)):
                    sel = order[r][None]
                    a = np.take_along_axis(A, sel, 0)[0] * np.isfinite(np.take_along_axis(D, sel, 0)[0])
                    c = np.zeros((Hs, Ws, 3), np.float32)
                    for k, s in enumerate(S):
                        m = order[r] == k
                        c[m] = s["rgb"][m]
                    self.page = self.page * (1 - a[..., None]) + c * a[..., None]
                for k, s in enumerate(S):
                    m = vis & (near == k)
                    P[m] = s["P"][m]
            if edge:
                self.page *= (1 - edge * St.boundary(self.whole(cover > 0.5), 1.5 * LINE_MIN, self.px) * cover)[..., None]
        self.vis_mask, self.vis_P = vis, P
        for mark in self._marks:
            mark(self.page, P, vis)
        if vignette:
            yy, xx = np.mgrid[0:Hs, 0:Ws]
            d = np.minimum(np.minimum(xx, Ws - 1 - xx) / (vignette * Ws), np.minimum(yy, Hs - 1 - yy) / (vignette * Hs))
            a = np.where(vis, 1, np.clip(d, 0, 1) ** 1.5)[..., None]
            self.page = self.bg + (self.page - self.bg) * a
        return R.down(self.page, self.ss) if down else self.page


def Image_mode(M):
    from PIL import Image
    Image.MAX_IMAGE_PIXELS = None
    key = ("mode", M.atlas)
    if key not in _TEX:
        _TEX[key] = Image.open(M.atlas).mode
    return _TEX[key]


_MAT = {}


def matrix(q, n=None, colors=None, states=None, sel=None, hover=None, quality=None, u=3.2, card=True, title=None):
    """the app's pair matrix as an RGBA image for Overlay.image (pr-figures ui.matrix, redrawn as vectors).
    states: {(i, j): 'reg' | 'pos' | 'imp'} for i < j (registered, can be registered, no overlap); default all 'pos'.
    sel: the selected cell (i, j): blue frame, and its row and column heads in the selection blue.
    No mesh is ever singled out: the gold box of ui.matrix (root=) is not available here.
    u: 1080p pixels per CSS pixel; the thinnest matrix lines are 1 u, so keep u >= 3."""
    import figkit as FK, ui
    import matplotlib.pyplot as plt
    n = n or len(colors)
    colors = list(colors or PALETTE[:n])
    states = states or {(i, j): ui.POS for i in range(n) for j in range(i + 1, n)}
    key = (q.K, n, tuple(colors), tuple(sorted(states.items())), sel, hover, tuple(sorted((quality or {}).items())), u, card, title)
    if key not in _MAT:
        uu = max(3.0, u) * q.K
        mw, mh = ui.matrix_size(n, uu)
        pad, head = 10 * uu, (22 * uu if title else 0)
        W, H = int(mw + 2 * pad), int(mh + 2 * pad + head)
        f = FK.Fig(W, H)
        f.fig.patch.set_alpha(0.0)
        if card:
            f.rect(1.5 * uu, 1.5 * uu, W - 3 * uu, H - 3 * uu, fc="white", ec="#64748b", lw=1.2 * uu, z=1, r=5 * uu)
        if title:
            f.text(pad, pad + 0.4 * head, title, size=11 * uu / FK.TEXT_SCALE, color="#334155", weight="semibold", halo=0)
        ui.matrix(f, pad, pad + head, uu, colors, states, root=None, sel=sel, hover=hover, quality=quality, sel_heads=True)
        f.fig.canvas.draw()
        _MAT[key] = np.asarray(f.fig.canvas.buffer_rgba(), np.float32).copy() / 255.0
        plt.close(f.fig)
    return _MAT[key]


def mix(a, b, u):
    """cross-fade two finished images"""
    u = float(np.clip(u, 0, 1))
    return a if u <= 0 else b if u >= 1 else a * (1 - u) + b * u


# ───────────────────────────────────────── 2D overlay ─────────────────────────────────────────

class Overlay:
    """Labels and marks in picture space, drawn with PIL at 2x and filtered down.
    Positions are final pixels (use Frame.screen for world points); sizes are nominal pixels (K applied here).
    alpha fades the whole call, for captions that come and go."""

    def __init__(self, q):
        from PIL import Image, ImageDraw
        self.q, self.k = q, 2
        self.s = q.K * self.k
        self.im = Image.new("RGBA", (q.W * self.k, q.H * self.k), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)
        self._fonts = {}

    def _font(self, size, weight):
        from PIL import ImageFont
        name = {"regular": "Inter-Regular", "medium": "Inter-Medium", "semibold": "Inter-SemiBold", "bold": "Inter-Bold",
                "italic": "Inter-Italic"}[weight]
        key = (name, int(round(size * self.s)))
        if key not in self._fonts:
            self._fonts[key] = ImageFont.truetype(os.path.join(FONTS, name + ".ttf"), key[1])
        return self._fonts[key]

    @staticmethod
    def _c(c, alpha=1.0):
        r = rgb(c)
        return (int(r[0] * 255 + 0.5), int(r[1] * 255 + 0.5), int(r[2] * 255 + 0.5), int(255 * alpha + 0.5))

    def _layer(self, alpha):
        from PIL import Image, ImageDraw
        if alpha >= 1:
            return self.im, self.d, None
        im = Image.new("RGBA", self.im.size, (0, 0, 0, 0))
        return im, ImageDraw.Draw(im), alpha

    def _commit(self, im, alpha):
        from PIL import Image
        if alpha is not None:
            a = im.getchannel("A").point(lambda v: int(v * alpha))
            im.putalpha(a)
            self.im = Image.alpha_composite(self.im, im)
            from PIL import ImageDraw
            self.d = ImageDraw.Draw(self.im)

    def text(self, xy, s, size=40, color=TEXT, weight="semibold", anchor="lm", halo=5, halo_color="white", alpha=1.0):
        """anchor: PIL's two letters, horizontal l/m/r then vertical t/m/b/s (e.g. 'mm' centred, 'ls' left baseline)"""
        if alpha <= 0:
            return
        im, d, a = self._layer(alpha)
        d.text((xy[0] * self.k, xy[1] * self.k), s, font=self._font(size, weight), fill=self._c(color), anchor=anchor,
               stroke_width=int(round(halo * self.s)) if halo else 0, stroke_fill=self._c(halo_color))
        self._commit(im, a)

    def text_size(self, s, size=40, weight="semibold"):
        b = self._font(size, weight).getbbox(s)
        return (b[2] - b[0]) / self.k, (b[3] - b[1]) / self.k

    def line(self, pts, color=INK, width=5, casing=None, alpha=1.0):
        if alpha <= 0:
            return
        width = max(LINE_MIN, width)
        im, d, a = self._layer(alpha)
        p = [(x * self.k, y * self.k) for x, y in pts]
        if casing:
            d.line(p, fill=self._c(casing[1]), width=int(round((width + 2 * casing[0]) * self.s)), joint="curve")
        d.line(p, fill=self._c(color), width=max(1, int(round(width * self.s))), joint="curve")
        self._commit(im, a)

    def dot(self, xy, r, fill=INK, outline="white", width=3, alpha=1.0):
        if alpha <= 0:
            return
        im, d, a = self._layer(alpha)
        x, y, rr = xy[0] * self.k, xy[1] * self.k, r * self.s
        d.ellipse([x - rr, y - rr, x + rr, y + rr], fill=None if fill is None else self._c(fill),
                  outline=None if outline is None else self._c(outline), width=max(1, int(round(width * self.s))))
        self._commit(im, a)

    def box(self, x, y, w, h, fill="white", outline="#64748b", width=3, radius=0, alpha=1.0):
        if alpha <= 0:
            return
        im, d, a = self._layer(alpha)
        d.rounded_rectangle([x * self.k, y * self.k, (x + w) * self.k, (y + h) * self.k], radius=radius * self.k,
                            fill=None if fill is None else self._c(fill), outline=None if outline is None else self._c(outline),
                            width=max(1, int(round(width * self.s))))
        self._commit(im, a)

    def chip(self, xy, label, color, size=40, anchor="l", alpha=1.0):
        """the app's identity chip: white rounded box, colour swatch, name. xy = left-centre ('l'), centre ('m')
        or right-centre ('r'). returns (x0, y0, w, h) in final pixels"""
        K = self.q.K
        s = size * K
        tw, _ = self.text_size(label, size, "bold")
        pad, sq = 0.32 * s, 0.62 * s
        w, h = pad + sq + 0.7 * pad + tw + pad, 1.5 * s
        x0 = xy[0] if anchor == "l" else xy[0] - w if anchor == "r" else xy[0] - w / 2
        y0 = xy[1] - h / 2
        self.box(x0, y0, w, h, radius=0.22 * h, alpha=alpha)
        self.box(x0 + pad, xy[1] - sq / 2, sq, sq, fill=color, outline=None, radius=0.18 * sq, alpha=alpha)
        self.text((x0 + pad + sq + 0.7 * pad, xy[1]), label, size=size, weight="bold", halo=0, alpha=alpha)
        return x0, y0, w, h

    def label(self, xy, target, s, size=40, color=TEXT, weight="semibold", anchor="lm", dot=10, alpha=1.0):
        """text at xy with a leader line to a target point"""
        self.line([xy, target], color=color, width=5, casing=(3, "white"), alpha=alpha)
        self.dot(target, dot, fill=color, outline="white", alpha=alpha)
        self.text(xy, s, size=size, color=color, weight=weight, anchor=anchor, alpha=alpha)

    def chip_to(self, xy, target, label, color, size=40, anchor="l", alpha=1.0):
        """identity chip with a leader in the identity colour to a target point (the figures' mesh labels)"""
        self.line([xy, target], color=color, width=6, casing=(3, "white"), alpha=alpha)
        self.dot(target, 11, fill=color, outline="white", alpha=alpha)
        return self.chip(xy, label, color, size, anchor, alpha)

    def flag(self, base, top, name=None, size=34, color=INK, alpha=1.0):
        """the pin flag: pole from base to top, ring on top, name banner"""
        self.line([base, top], color=color, width=6, casing=(3, "white"), alpha=alpha)
        self.dot(top, 13, fill="white", outline=color, width=6, alpha=alpha)
        if name:
            K = self.q.K
            tw, _ = self.text_size(name, size, "bold")
            w, h = tw + 0.7 * size * K, 1.42 * size * K
            x0, y0 = top[0] + 4 * K, top[1] + 17 * K
            self.box(x0, y0, w, h, fill=color, outline="white", width=2.5, radius=0.16 * h, alpha=alpha)
            self.text((x0 + w / 2, y0 + h / 2), name, size=size, color="white", weight="bold", anchor="mm", halo=0, alpha=alpha)

    def crosshair(self, xy, r, color, alpha=1.0):
        """the app's open-centre triplex locator: white rim, ink, identity core"""
        for w, col in ((13.0, "white"), (8.0, INK), (4.0, color)):
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                self.line([(xy[0] + dx * 0.32 * r * self.q.K, xy[1] + dy * 0.32 * r * self.q.K),
                           (xy[0] + dx * r * self.q.K, xy[1] + dy * r * self.q.K)], color=col, width=w, alpha=alpha)

    def scalebar(self, frame, xy, target_px=260, size=30, alpha=1.0):
        """a scale bar of a round length, valid at the camera target (exact everywhere only in orthographic views)"""
        ppm = frame.ppm / frame.ss
        m = St.nice_step(target_px * self.q.K / ppm)
        w = m * ppm
        x, y = xy
        self.line([(x, y), (x + w, y)], color=INK, width=6, casing=(3, "white"), alpha=alpha)
        for xx in (x, x + w):
            self.line([(xx, y - 11 * self.q.K), (xx, y + 11 * self.q.K)], color=INK, width=6, casing=(3, "white"), alpha=alpha)
        lab = f"{m:g} m" if m >= 1 else f"{m * 100:g} cm" if m >= 0.01 else f"{m * 1000:g} mm"
        if m >= 1000:
            lab = f"{m / 1000:g} km"
        self.text((x + w / 2, y - 16 * self.q.K), lab, size=size, anchor="ms", alpha=alpha)

    def colorbar(self, x, y, w, h, lo, hi, title=None, ticks=None, cmap=None, ramp_kw=None, unit=1000.0, fmt="{:+.0f}",
                 size=30, alpha=1.0):
        """horizontal colour scale. cmap None = the app's diverging ramp; unit scales tick values (1000: m -> mm)"""
        from PIL import Image
        v = np.linspace(lo, hi, 512)
        col = St.diff_color(v, lo, hi, **(ramp_kw or {})) if cmap is None else colormap(cmap)((v - lo) / (hi - lo))
        strip = Image.fromarray(R.to_u8(np.repeat(col[None], 4, 0))).resize((int(w * self.k), int(h * self.k)), Image.BILINEAR)
        strip.putalpha(int(255 * alpha))
        self.im.alpha_composite(strip, (int(x * self.k), int(y * self.k)))
        from PIL import ImageDraw
        self.d = ImageDraw.Draw(self.im)
        self.box(x, y, w, h, fill=None, outline="#475569", width=3, alpha=alpha)
        step = St.nice_step((hi - lo) / 4)
        ticks = ticks if ticks is not None else [t for t in np.arange(np.ceil(lo / step) * step, hi + 1e-9, step)]
        K = self.q.K
        for t in ticks:
            tx = x + (t - lo) / (hi - lo) * w
            self.line([(tx, y + h), (tx, y + h + 10 * K)], color="#475569", width=3, alpha=alpha)
            self.text((tx, y + h + 14 * K), "0" if abs(t) < 1e-12 else fmt.format(t * unit), size=size, anchor="mt", halo=0, alpha=alpha)
        if title:
            self.text((x + w / 2, y - 12 * K), title, size=size, anchor="ms", alpha=alpha)

    def caption(self, s, sub=None, size=52, alpha=1.0, where="bl"):
        """a title (and an optional second line) in a corner: 'bl', 'tl', 'br', 'tr'"""
        K, W, H = self.q.K, self.q.W, self.q.H
        m = 0.045 * H
        x = m if where[1] == "l" else W - m
        ax = "l" if where[1] == "l" else "r"
        y = H - m - (0.75 * size * K if sub else 0) if where[0] == "b" else m + 0.6 * size * K
        self.text((x, y), s, size=size, weight="bold", anchor=ax + "s", alpha=alpha)
        if sub:
            self.text((x, y + 0.80 * size * K), sub, size=0.56 * size, weight="medium", color="#334155", anchor=ax + "s", alpha=alpha)

    def image(self, rgba, xy, alpha=1.0, anchor="lt"):
        """paste an RGBA float image (final pixels, e.g. from matrix()) with its corner / centre at xy.
        anchor: l/m/r then t/m/b"""
        from PIL import Image, ImageDraw
        if alpha <= 0:
            return
        a = np.array(rgba, np.float32)
        a[..., 3] *= alpha
        h, w = a.shape[:2]
        x = xy[0] - {"l": 0, "m": w / 2, "r": w}[anchor[0]]
        y = xy[1] - {"t": 0, "m": h / 2, "b": h}[anchor[1]]
        im = Image.fromarray(R.to_u8(a), "RGBA").resize((w * self.k, h * self.k), Image.LANCZOS)
        self.im.alpha_composite(im, (int(round(x * self.k)), int(round(y * self.k))))
        self.d = ImageDraw.Draw(self.im)

    def over(self, img):
        """composite onto a finished float image; returns float rgb"""
        from PIL import Image
        o = np.asarray(self.im.resize((self.q.W, self.q.H), Image.LANCZOS), np.float32) / 255.0
        a = o[..., 3:4]
        return img * (1 - a) + o[..., :3] * a


# ───────────────────────────────────────── running a shot ─────────────────────────────────────────

def load_shot(path):
    spec = importlib.util.spec_from_file_location("shot_" + re.sub(r"\W", "_", os.path.splitext(os.path.basename(path))[0]), path)
    mod = importlib.util.module_from_spec(spec)
    sys.path.insert(0, os.path.dirname(os.path.abspath(path)))
    spec.loader.exec_module(mod)
    return mod


def shot_q(mod, draft=False, size=None, ss=None):
    W0, H0 = mod.SIZE
    W, H = size or ((W0 // 2, H0 // 2) if draft else (W0, H0))
    W, H = W - W % 2, H - H % 2                                # H.264 wants even sizes
    return Q(W, H, ss=ss or (1 if draft else getattr(mod, "SS", 2)), K=H / 1080.0, draft=draft)


def to_u8(img):
    img = np.asarray(img)
    return img if img.dtype == np.uint8 else R.to_u8(img)


_W = {}


def _init(path, qargs):
    os.environ.setdefault("OMP_NUM_THREADS", "1")
    mod = load_shot(path)
    q = Q(*qargs)
    _W.update(mod=mod, q=q, ctx=mod.setup(q))


def _one(job):
    from PIL import Image
    k, t, out = job
    t0 = time.time()
    img = to_u8(_W["mod"].frame(_W["ctx"], t, _W["q"]))
    Image.fromarray(img).save(out, compress_level=1)
    return k, time.time() - t0


def free_gb():
    try:
        import ctypes

        class MS(ctypes.Structure):
            _fields_ = [("l", ctypes.c_ulong), ("load", ctypes.c_ulong)] + [(n, ctypes.c_ulonglong) for n in
                       ("total", "avail", "tp", "ap", "tv", "av", "ae")]
        m = MS()
        m.l = ctypes.sizeof(MS)
        ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(m))
        return m.avail / 2 ** 30
    except Exception:
        return 16.0


def default_workers(q, layers=4):
    """as many processes as memory allows: a frame holds about 60 buffer-sized float planes per queued surface"""
    per = q.W * q.H * q.ss ** 2 * 4 * 60 * max(1, layers) / 4 / 2 ** 30 + 0.6
    return max(1, min((os.cpu_count() or 4) - 2, int(0.7 * free_gb() / per)))


def stills(path, times, draft=False, size=None, ss=None, tag=""):
    """render single frames of a shot at the given times -> out/<name>/stills/"""
    from PIL import Image
    mod = load_shot(path)
    q = shot_q(mod, draft, size, ss)
    ctx = mod.setup(q)
    d = os.path.join(OUT, mod.NAME, "stills")
    os.makedirs(d, exist_ok=True)
    out = []
    for t in times:
        t0 = time.time()
        f = os.path.join(d, f"{mod.NAME}{tag}_t{t:06.2f}.png")
        im = Image.fromarray(to_u8(mod.frame(ctx, float(t), q)))
        im.save(f)
        im.resize((480, round(480 * q.H / q.W)), Image.LANCZOS).save(f[:-4] + "_small.png")     # the small-view check
        print(f"still t={t:g}s  {q.W}x{q.H} ss{q.ss}  {time.time() - t0:.1f}s  {f}", flush=True)
        out.append(f)
    return out


def render(path, draft=False, size=None, ss=None, workers=None, frames=None, force=False, fps=None, encode=True,
           codec="h264", crf=16, tag=""):
    """render a shot's frames in parallel and encode them. returns the video path (or the frame folder)"""
    import multiprocessing as mp
    mod = load_shot(path)
    q = shot_q(mod, draft, size, ss)
    fps = fps or mod.FPS
    n = int(round(mod.SECONDS * fps))
    name = mod.NAME + ("_draft" if draft else "") + tag
    fdir = os.path.join(OUT, mod.NAME, "frames" + ("_draft" if draft else "") + tag)
    os.makedirs(fdir, exist_ok=True)
    meta = os.path.join(fdir, "_meta.json")
    stamp = dict(W=q.W, H=q.H, ss=q.ss, fps=fps, n=n, mtime=os.path.getmtime(path))
    if force or not os.path.exists(meta) or json.load(open(meta)) != stamp:
        for f in glob.glob(os.path.join(fdir, "f*.png")):
            os.remove(f)
        json.dump(stamp, open(meta, "w"))
    a, b = frames or (0, n)
    jobs = [(k, k / fps, os.path.join(fdir, f"f{k:05d}.png")) for k in range(a, min(b, n))]
    jobs = [j for j in jobs if not os.path.exists(j[2])]
    workers = workers or default_workers(q, getattr(mod, "LAYERS", 4))
    workers = max(1, min(workers, len(jobs)))
    print(f"{name}: {n} frames at {fps} fps, {q.W}x{q.H} ss{q.ss}; {len(jobs)} to render on {workers} processes", flush=True)
    t0 = time.time()
    if jobs:
        os.environ["OMP_NUM_THREADS"] = os.environ["OPENBLAS_NUM_THREADS"] = os.environ["MKL_NUM_THREADS"] = "1"
        qargs = (q.W, q.H, q.ss, q.K, q.draft)
        if workers == 1:
            _init(path, qargs)
            it = map(_one, jobs)
        else:
            pool = mp.get_context("spawn").Pool(workers, initializer=_init, initargs=(path, qargs))
            it = pool.imap_unordered(_one, jobs, chunksize=1)
        done, cost = 0, 0.0
        for k, s in it:
            done += 1
            cost += s
            if done == 1 or done % max(1, len(jobs) // 20) == 0 or done == len(jobs):
                el = time.time() - t0
                print(f"  {done}/{len(jobs)}  {cost / done:.1f} s per frame per process, {el:.0f} s elapsed, "
                      f"about {el / done * (len(jobs) - done):.0f} s left", flush=True)
        if workers > 1:
            pool.close()
            pool.join()
    if not encode or frames:
        return fdir
    return encode_video(fdir, os.path.join(OUT, mod.NAME, name), fps, codec=codec, crf=crf)


def encode_video(fdir, out_base, fps, codec="h264", crf=16, pattern="f%05d.png", start=0):
    """frames -> video. h264: .mp4 that plays everywhere (yuv420p, bt709, faststart).
    prores: .mov ProRes 422 HQ for editing. Frames stay on disk as the lossless master."""
    src = ["-framerate", str(fps), "-start_number", str(start), "-i", os.path.join(fdir, pattern)]
    if codec == "prores":
        out = out_base + ".mov"
        args = ["-c:v", "prores_ks", "-profile:v", "3", "-pix_fmt", "yuv422p10le", "-vendor", "apl0"]
    else:
        out = out_base + ".mp4"
        args = ["-c:v", "libx264", "-preset", "slow", "-crf", str(crf), "-pix_fmt", "yuv420p", "-movflags", "+faststart"]
    cmd = (["ffmpeg", "-y", "-loglevel", "error"] + src +
           ["-vf", "scale=out_color_matrix=bt709:out_range=tv:flags=lanczos", "-colorspace", "bt709", "-color_primaries", "bt709",
            "-color_trc", "bt709", "-color_range", "tv", "-r", str(fps)] + args + [out])
    subprocess.check_call(cmd)
    print(f"wrote {out}  ({os.path.getsize(out) / 1e6:.1f} MB)", flush=True)
    return out


def contact_sheet(fdir, out, n=12, cols=4, width=480):
    """n evenly spaced frames on one sheet with their frame numbers: the quick look at a whole shot"""
    from PIL import Image, ImageDraw, ImageFont
    fs = sorted(glob.glob(os.path.join(fdir, "f*.png")))
    if not fs:
        return None
    pick = [fs[int(round(i * (len(fs) - 1) / max(1, n - 1)))] for i in range(min(n, len(fs)))]
    ims = [Image.open(f).convert("RGB") for f in pick]
    h = int(width * ims[0].size[1] / ims[0].size[0])
    rows = -(-len(ims) // cols)
    sheet = Image.new("RGB", (cols * width + (cols + 1) * 6, rows * h + (rows + 1) * 6), (60, 60, 60))
    font = ImageFont.truetype(os.path.join(FONTS, "Inter-SemiBold.ttf"), 18)
    for i, (im, f) in enumerate(zip(ims, pick)):
        x, y = 6 + (i % cols) * (width + 6), 6 + (i // cols) * (h + 6)
        sheet.paste(im.resize((width, h), Image.LANCZOS), (x, y))
        ImageDraw.Draw(sheet).text((x + 8, y + 6), os.path.basename(f)[1:6], font=font, fill=(255, 255, 255), stroke_width=3, stroke_fill=(0, 0, 0))
    sheet.save(out)
    return out
