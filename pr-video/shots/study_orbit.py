"""Study set, one move: the four rover scans in their photo textures, from a wide view down to the
overlap of scans 1 and 4. The plainest shot there is: one look, one camera path, mesh chips that follow."""
import numpy as np
import shotkit as K

NAME, SIZE, FPS, SECONDS = "study_orbit", (1920, 1080), 30, 9.0


def setup(q):
    S = K.Scene("study", registered=True)
    wide = S.frame(az=-62, el=38, margin=0.05)
    close = S.frame(az=-20, el=58, items=[S[3]], margin=0.10)
    path = K.Path(wide).wait(0.8).to(close, 6.2).wait(2.0)
    anchors = [it.V[np.argmin(np.linalg.norm(it.V - it.V.mean(0), axis=1))] for it in S.items]   # a vertex near each scan's middle
    return dict(S=S, path=path, anchors=anchors)


def frame(c, t, q):
    S = c["S"]
    f = K.Frame(S, c["path"].at(t), q)
    for k, it in enumerate(S.items):
        f.surface(it, "texture", priority=0.03 * (len(S.items) - k))   # a fixed winner where scans coincide, or they flicker
    img = f.finish()
    o = K.Overlay(q)
    a = 1 - K.ramp(t, 0.8, 2.4)                                        # chips leave as the move starts
    for it, p in zip(S.items, c["anchors"]):
        xy = f.screen(p)[0]
        o.chip_to((xy[0] + 40 * q.K, xy[1] - 90 * q.K), xy, it.label, it.color, alpha=a)
    o.scalebar(f, (0.045 * q.W, 0.93 * q.H))
    return o.over(img)
