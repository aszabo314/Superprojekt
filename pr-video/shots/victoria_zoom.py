"""Victoria Crater, three nested scales in one move: the orbiter mesh, the super-resolved crater, the rover
scan on its rim. Shows a long zoom (distance is interpolated in log space) and meshes dissolving in."""
import numpy as np
import shotkit as K

NAME, SIZE, FPS, SECONDS = "victoria_zoom", (1920, 1080), 30, 12.0


def setup(q):
    S = K.Scene("VictoriaCrater")
    hi, sr, rover = S["HiRISE"], S["HiRISE_SuperRes"], S["MER-B"]
    wide = S.frame(az=-70, el=42, items=[hi], margin=0.04)
    crater = S.frame(az=-40, el=38, items=[sr], margin=0.08)
    ground = S.frame(az=-10, el=24, items=[rover], margin=0.12)
    path = K.Path(wide).wait(1.0).to(crater, 4.5, hold=False).to(ground, 5.0).wait(1.5)
    return dict(S=S, hi=hi, sr=sr, rover=rover, path=path)


def frame(c, t, q):
    S, pose = c["S"], c["path"].at(t)
    f = K.Frame(S, pose, q)
    h = pose.height_m()                                   # the finer mesh wins a tie by a fraction of the view
    f.surface(c["hi"], "texture", tex_size=8192)
    f.surface(c["sr"], "texture", opacity=K.ramp(t, 1.5, 3.5), priority=0.01 * h)
    f.surface(c["rover"], "texture", opacity=K.ramp(t, 5.5, 7.5), priority=0.02 * h, tex_range=(0.35, 1.0))
    img = f.finish()
    o = K.Overlay(q)
    o.scalebar(f, (0.045 * q.W, 0.93 * q.H))
    o.caption("Victoria Crater", "orbiter · super-resolution · rover scan", alpha=1 - K.ramp(t, 2.0, 3.5), where="tl")
    return o.over(img)
