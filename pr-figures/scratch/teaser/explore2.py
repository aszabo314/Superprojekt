"""scratch: other azimuths, so the overlap lies along the strip"""
import sys, time, numpy as np
sys.path.insert(0, sys.argv[1])
import teaser as T, figkit as FK, fig6
from fig4 import pair_view, frame_overlap

W, H = 1800, 530
for tag, az, el, fm in (("e", 28, 60, 3.6), ("f", -152, 60, 3.6), ("g", -105, 60, 3.6), ("h", -20, 60, 3.6)):
    v, box = frame_overlap(W, H, 0.5, 0.5, az=az, el=el, frame_m=fm)
    iso, cam, _ = pair_view(W, H, mode="texture", tex_lo=0.42, fill=True, feather=-0.04, vignette=0, **v)
    st = dict(rng=(fig6.RNG[0] / 1000, fig6.RNG[1] / 1000), ckw=fig6.CK_M, gain=fig6.GAIN)
    dev, _, _ = pair_view(W, H, mode="diff", fill=True, vignette=0, **st, **v)
    img = iso.copy()
    img[:, W // 2:] = dev[:, W // 2:]
    f = FK.Fig(W, H)
    f.image(img)
    T.flags(f, cam, s=1.9)
    f.save(f"_draft/tx_{tag}_az{az}_el{el}_fm{fm}")
    print(tag, box[0] / [W, H], box[1] / [W, H])
