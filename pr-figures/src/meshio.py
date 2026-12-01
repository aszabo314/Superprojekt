"""OBJ loading + npz cache. World frame = OBJ coords + centroid (the app's 'server frame')."""
import os, re, glob, numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, ".."))
DATA = os.path.normpath(os.path.join(ROOT, "..", "src", "Superserver", "data"))
CACHE = os.path.join(ROOT, "cache")
OUT = os.path.join(ROOT, "out")
os.makedirs(CACHE, exist_ok=True)
os.makedirs(OUT, exist_ok=True)


def _parse_obj(path):
    vs, vts, fv, ft = [], [], [], []
    with open(path, "r", errors="ignore") as f:
        for line in f:
            if line.startswith("v "):
                p = line.split()
                vs.append((float(p[1]), float(p[2]), float(p[3])))
            elif line.startswith("vt "):
                p = line.split()
                vts.append((float(p[1]), float(p[2])))
            elif line.startswith("f "):
                p = line.split()[1:]
                idx = [q.split("/") for q in p]
                vi = [int(q[0]) for q in idx]
                ti = [int(q[1]) if len(q) > 1 and q[1] else 0 for q in idx]
                for k in range(1, len(vi) - 1):
                    fv.append((vi[0], vi[k], vi[k + 1]))
                    ft.append((ti[0], ti[k], ti[k + 1]))
    V = np.asarray(vs, np.float64)
    VT = np.asarray(vts, np.float64) if vts else np.zeros((0, 2))
    F = np.asarray(fv, np.int64)
    FT = np.asarray(ft, np.int64)
    F = np.where(F < 0, F + len(V) + 1, F) - 1
    FT = np.where(FT < 0, FT + len(VT) + 1, FT) - 1
    return V, VT, F, FT


class Mesh:
    def __init__(self, name, V, F, VT, FT, centroid, atlas):
        self.name, self.V, self.F, self.VT, self.FT = name, V, F, VT, FT
        self.centroid, self.atlas = centroid, atlas

    @property
    def W(self):
        """world-frame vertices (float64)"""
        return self.V + self.centroid

    def vnormals(self):
        V, F = self.V, self.F
        n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
        acc = np.zeros_like(V)
        for k in range(3):
            for c in range(3):
                acc[:, c] += np.bincount(F[:, k], weights=n[:, c], minlength=len(V))
        l = np.linalg.norm(acc, axis=1, keepdims=True)
        return acc / np.maximum(l, 1e-20)


def texture(M, size=4096):
    """greyscale atlas as float32 (size x size), cached"""
    from PIL import Image
    Image.MAX_IMAGE_PIXELS = None
    key = os.path.join(CACHE, "tex_" + re.sub(r"[^A-Za-z0-9]+", "_", M.atlas[len(DATA):]) + f"_{size}.npy")
    if os.path.exists(key):
        return np.load(key)
    im = Image.open(M.atlas)
    im.draft("L", (size, size))
    im = im.convert("L").resize((size, size), Image.LANCZOS)
    a = np.asarray(im, np.uint8)
    np.save(key, a)
    return a


def sample_tex(tex, uv):
    """bilinear sample; uv (...,2) in [0,1], v up"""
    h, w = tex.shape
    x = np.clip(uv[..., 0] % 1.0 * w - 0.5, 0, w - 1.001)
    y = np.clip((1 - uv[..., 1] % 1.0) * h - 0.5, 0, h - 1.001)
    x0, y0 = x.astype(np.int32), y.astype(np.int32)
    fx, fy = (x - x0).astype(np.float32), (y - y0).astype(np.float32)
    t = tex
    a = t[y0, x0] * (1 - fx) + t[y0, x0 + 1] * fx
    b = t[y0 + 1, x0] * (1 - fx) + t[y0 + 1, x0 + 1] * fx
    return ((a * (1 - fy) + b * fy) / 255.0).astype(np.float32)


def load(dataset, mesh):
    key = os.path.join(CACHE, f"{dataset}__{mesh}.npz".replace(" ", "_"))
    folder = os.path.join(DATA, dataset, mesh)
    objs = sorted(glob.glob(os.path.join(folder, "*.obj")))
    cfile = glob.glob(os.path.join(folder, "*centroid.txt"))
    centroid = np.zeros(3)
    if cfile:
        centroid = np.array([float(x) for x in open(cfile[0]).read().split()[:3]])
    base = os.path.splitext(objs[0])[0]
    atlas = next((p for p in (base + "_atlas.jpg", base + ".jpg") if os.path.exists(p)), None)
    if os.path.exists(key):
        z = np.load(key)
        V, VT, F, FT = z["V"], z["VT"], z["F"], z["FT"]
    else:
        V, VT, F, FT = _parse_obj(objs[0])
        ok = ~np.isnan(V[F]).any(axis=(1, 2))
        F, FT = F[ok], FT[ok]
        np.savez(key, V=V, VT=VT, F=F, FT=FT)
    return Mesh(mesh, V, F, VT, FT, centroid, atlas)


def meshes(dataset):
    folder = os.path.join(DATA, dataset)
    return sorted(d for d in os.listdir(folder) if os.path.isdir(os.path.join(folder, d)))


if __name__ == "__main__":
    for ds in ("study", "VictoriaCrater", "ScanPin - UserStory"):
        print("==", ds)
        for m in meshes(ds):
            M = load(ds, m)
            W = M.W
            e = M.V[M.F]
            area = 0.5 * np.linalg.norm(np.cross(e[:, 1] - e[:, 0], e[:, 2] - e[:, 0]), axis=1)
            el = np.linalg.norm(e[:, 1] - e[:, 0], axis=1)
            print(f"  {m}: V={len(M.V)} F={len(M.F)} VT={len(M.VT)}")
            print(f"     local min {M.V.min(0).round(2)} max {M.V.max(0).round(2)}")
            print(f"     world min {W.min(0).round(2)} max {W.max(0).round(2)}")
            print(f"     area3d={area.sum():.1f} m2  median edge={np.median(el):.3f} m  p95 edge={np.percentile(el,95):.3f}")
