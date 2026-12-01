"""Look catalogue: every look of shotkit on one dataset, as a labelled sheet in out/catalog/<dataset>.png.
The quickest way to see what a dataset is and what the looks do to it.

    python catalog.py                 all datasets
    python catalog.py study           one dataset
    python catalog.py study -62 40    with a viewing direction (az el)
"""
import os, sys, time
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import shotkit as K

W, H = 960, 540


def tile(S, pose, q, draw, title):
    t0 = time.time()
    f = K.Frame(S, pose, q)
    extra = draw(f)
    img = f.finish(**(extra or {}))
    o = K.Overlay(q)
    o.text((16, 30), title, size=44, weight="bold")
    print(f"   {title}: {time.time() - t0:.1f}s", flush=True)
    return o.over(img)


def sheet(dataset, az=-62.0, el=40.0):
    from PIL import Image
    S = K.Scene(dataset, registered=(dataset == "study"))
    q = K.Q(W, H, ss=2, K=0.5)
    pose = S.frame(az, el, margin=0.05)
    its = S.items
    a, b = its[0], its[min(len(its) - 1, 3 if dataset == "study" else 1)]
    g = S.grid()
    pri = lambda k: 0.002 * pose.height_m() * (len(its) - k)
    lo, hi = S.bounds()

    def tex(**kw):
        return lambda f: [f.surface(it, "texture", priority=pri(k), **kw) for k, it in enumerate(its)] and None

    def clay(f):
        for k, it in enumerate(its):
            f.surface(it, "clay", priority=pri(k), iso="auto")

    def tinted(f):
        for k, it in enumerate(its):
            f.surface(it, "clay", tint=0.45, priority=pri(k), rim=0.6)

    def flat(f):
        for k, it in enumerate(its):
            f.surface(it, "flat", priority=pri(k), rim=0.6)

    def ghosts(f):
        for it in its:
            f.ghost(it)
        return dict(shadow=0)

    def overlap(f):                                    # the figures' pair view: one mesh solid where another covers it
        for it in its:
            f.ghost(it)
        f.surface(b, "texture", gray=True, where=f.field(b, g.sdf(a), cval=-9.0) > 0)

    def error(f):
        for it in its:
            f.ghost(it)
        d = g.diff(b, a)
        v = d[np.isfinite(d)]
        r = float(np.percentile(np.abs(v), 95)) if v.size else 1.0
        f.surface(b, "scalar", values=f.field(b, d), rng=(-r, r), where=f.field(b, g.sdf(a), cval=-9.0) > 0)

    def height(f):
        for k, it in enumerate(its):
            f.surface(it, "scalar", values=it.V[:, 2], rng=(lo[2], hi[2]), cmap="viridis", value_iso=False, iso="auto", priority=pri(k))

    def fading(f):
        for k, it in enumerate(its):
            f.surface(it, "texture", opacity=1.0 if k == 0 else 0.5, priority=pri(k))

    def marks(f):
        for k, it in enumerate(its):
            f.surface(it, "white", priority=pri(k), iso="auto", iso_alpha=0.16)
        f.outline(g.sdf(b), color=K.ACCENT, fill=(K.ACCENT, 0.16))
        c = (lo[:2] + hi[:2]) / 2
        f.ring(c, 0.06 * pose.height_m())

    tiles = [("texture (colour, pale figure range)", tex()), ("texture, natural range", tex(tex_range=(0.0, 1.0), shading=0.6)),
             ("texture, gray=True", tex(gray=True)), ("clay + elevation lines", clay), ("clay, tint=0.45, rim", tinted),
             ("flat identity colour", flat), ("ghost", ghosts), ("ghosts + solid overlap (where=)", overlap),
             ("scalar: height difference, diverging ramp", error), ("scalar: height, cmap='viridis'", height),
             ("opacity=0.5 on all but the first", fading), ("white + draped outline, tint, ring", marks)]
    print("==", dataset, [it.name[:24] for it in its], pose, flush=True)
    ims = [tile(S, pose, q, d, t) for t, d in tiles]
    cols = 3
    rows = -(-len(ims) // cols)
    out = np.ones((rows * H + (rows + 1) * 8, cols * W + (cols + 1) * 8, 3), np.float32) * 0.35
    for i, im in enumerate(ims):
        y, x = 8 + (i // cols) * (H + 8), 8 + (i % cols) * (W + 8)
        out[y:y + H, x:x + W] = im
    d = os.path.join(K.OUT, "catalog")
    os.makedirs(d, exist_ok=True)
    f = os.path.join(d, dataset.replace(" ", "_") + ".png")
    Image.fromarray(K.to_u8(out)).save(f)
    print("wrote", f, flush=True)


if __name__ == "__main__":
    a = sys.argv[1:]
    for ds in ([a[0]] if a else K.datasets()):
        sheet(ds, *(float(x) for x in a[1:3]))
