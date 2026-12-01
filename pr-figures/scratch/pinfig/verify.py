import sys, os, json, glob, numpy as np
sys.path.insert(0, "src")
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
SC = sys.argv[1]
o = "out/pin_figure/"
meta = json.load(open(o + "pin_meta.json"))
files = sorted(glob.glob(o + "pin_*.png"))
print(len(files), "source images")
thumbs = []
for f in files:
    im = Image.open(f)
    a = np.asarray(im)
    info = f"{os.path.basename(f):38s} {im.format} {im.mode:4s} {im.size[0]}x{im.size[1]}"
    if im.mode == "RGBA":
        al = a[..., 3]
        yy, xx = np.mgrid[0:a.shape[0], 0:a.shape[1]]
        rho = np.hypot(xx + 0.5 - 1000, yy + 0.5 - 1000)
        r = meta["crops"]["pin_radius_px"]
        info += f"  alpha: inside-all-opaque {bool((al[rho < r - 1] == 255).all())}, outside-all-clear {bool((al[rho > r + 1] == 0).all())}, circle fits frame {r < 1000}"
        sq = np.asarray(Image.open(f.replace("_circle", "")))
        info += f", rgb equals square version {bool((a[..., :3] == sq).all())}"
        ck = (((xx // 100) + (yy // 100)) % 2 * 40 + 200)[..., None].astype(np.float32)        # checkerboard shows what is transparent
        a = (a[..., :3] * (al[..., None] / 255.0) + ck * (1 - al[..., None] / 255.0)).astype(np.uint8)
    print(info)
    t = Image.fromarray(a).resize((int(600 * a.shape[1] / a.shape[0]), 600), Image.LANCZOS)
    thumbs.append(np.asarray(t))
rows = [np.concatenate(thumbs[:2] + [np.full((600, 600 * 8 - sum(t.shape[1] for t in thumbs[:2]), 3), 255, np.uint8)], 1),
        np.concatenate(thumbs[2:10], 1), np.concatenate(thumbs[10:] + [np.full((600, 600 * 8 - 600 * len(thumbs[10:]), 3), 255, np.uint8)], 1)]
Image.fromarray(np.concatenate(rows, 0)).save(SC + "/sheet.png")
print([os.path.basename(f) for f in files])
# overview: the pins image differs from the base only at the rings, and the rings sit where the meta file says
b, p = (np.asarray(Image.open(o + n)).astype(np.int16) for n in ("pin_a_overview_base.png", "pin_a_overview_pins.png"))
diff = np.abs(b - p).max(-1) > 0
yy, xx = np.nonzero(diff)
worst = 0
for q in meta["overview"]["pins"]:
    d = np.hypot(xx - q["x"], yy - q["y"])
    m = d < q["radius_px"] + 60
    ring_r = d[m].mean()
    worst = max(worst, abs(xx[m].mean() - q["x"]), abs(yy[m].mean() - q["y"]))
    print(f"  {q['id']}: changed pixels centred {xx[m].mean() - q['x']:+.2f}, {yy[m].mean() - q['y']:+.2f} px off the meta position, mean ring radius {ring_r:.1f} (meta {q['radius_px']})")
far = np.ones(len(xx), bool)
for q in meta["overview"]["pins"]:
    far &= np.hypot(xx - q["x"], yy - q["y"]) > q["radius_px"] + 60
print("  pixels changed away from any ring:", int(far.sum()))
# the error images against the pipeline's own field (fig4.diff_field on the 2 cm grid)
import pinfig as PF, fig4
pin = next(q for q in PF.PINS if q["name"] == meta["pin"]["id"])
cr = PF.Crop(pin, px=500)
for reg in (False, True):
    d, ok, _ = cr.field(reg)
    n = cr.n * cr.ss
    ys, xs = np.mgrid[20:n:40, 20:n:40]
    P = np.stack([(xs.ravel() + 0.5) / cr.ss, (ys.ravel() + 0.5) / cr.ss], 1)
    u, v = (P[:, 0] - cr.n / 2) * cr.mpp, (cr.n / 2 - P[:, 1]) * cr.mpp
    xy = cr.c[:2] + u[:, None] * cr.cam.R[0][:2] + v[:, None] * cr.cam.R[1][:2]
    ref = fig4.S.sample(fig4.diff_field(reg), xy, cval=np.nan)
    mine = d[ys.ravel(), xs.ravel()]
    m = np.isfinite(ref) & ok[ys.ravel(), xs.ravel()] & (np.hypot(u, v) < cr.r)
    print(f"  error field {'after ' if reg else 'before'}: {m.sum()} points in the pin, mine - pipeline: median {np.median(mine[m] - ref[m]) * 1000:+.1f} mm, |diff| p95 {np.percentile(np.abs(mine[m] - ref[m]), 95) * 1000:.1f} mm, corr {np.corrcoef(mine[m], ref[m])[0, 1]:.3f}")
# picked points: the meta pixel maps back to the stored world point
for n, key in (("pin_b_mesh1", "pointA"), ("pin_b_mesh4", "pointB")):
    q = meta["crops"]["picked_point"][n]
    mpp = meta["crops"]["metres_per_pixel"]
    right, up = np.array(meta["camera"]["image_right_world"][:2]), np.array(meta["camera"]["image_up_world"][:2])
    xy = np.array(meta["pin"]["centre_world_m"][:2]) + (q["x"] - 1000) * mpp * right - (q["y"] - 1000) * mpp * up
    print(f"  {n}: pixel ({q['x']}, {q['y']}) -> world {np.round(xy, 4)}, stored {np.round(pin[key][:2], 4)}")
print("layout:", sorted(os.listdir(o + "layout")))
print("previews:", sorted(os.listdir(o + "previews")))
