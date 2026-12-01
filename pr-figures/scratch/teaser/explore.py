"""scratch: how the pair view frames in the strip at a few zooms / elevations"""
import sys, time, numpy as np
sys.path.insert(0, sys.argv[1])
import teaser as T, figkit as FK, fig6
from fig4 import pair_view, frame_overlap

W, H = 1800, 530
for tag, el, fm, fx in (("a", 60, 4.2, 0.5), ("b", 60, 5.4, 0.5), ("c", 48, 4.6, 0.5), ("d", 65, 6.4, 0.5)):
    t = time.time()
    v, box = frame_overlap(W, H, fx, 0.5, az=-62, el=el, frame_m=fm)
    iso, cam, _ = pair_view(W, H, mode="texture", tex_lo=0.42, fill=True, feather=-0.04, vignette=0, **v)
    st = dict(rng=(fig6.RNG[0] / 1000, fig6.RNG[1] / 1000), ckw=fig6.CK_M, gain=fig6.GAIN)
    dev, _, _ = pair_view(W, H, mode="diff", fill=True, vignette=0, **st, **v)
    img = iso.copy()
    img[:, W // 2:] = dev[:, W // 2:]
    f = FK.Fig(W, H)
    f.image(img)
    T.flags(f, cam, s=1.9)
    f.save(f"_draft/tx_{tag}_el{el}_fm{fm}")
    print(tag, box[0] / [W, H], box[1] / [W, H], f"{time.time() - t:.1f}s")
