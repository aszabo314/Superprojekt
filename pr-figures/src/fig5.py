"""Figure 5 — one pin at its true scale and position: a thin slab cut from each pair mesh (they sit
centimetres apart, as loaded), the flag, a correspondence pick on each mesh with its relief net, the
cut lines and the ghost context. Options differ in how the lower mesh is made visible."""
import os, sys, time, numpy as np
import render as R, figkit as FK, glyphs as G, pins as PN
from scene import Scene, apply, rodrigues, INK
from pinview import PinView, REF, MOV, COL

Q = "--quick" in sys.argv
K = 0.6 if Q else 1.0
S = Scene()
PINS = PN.load(S)


def mix(c0, c1, t):
    return tuple(np.asarray(c0) * (1 - t) + np.asarray(c1) * t)


def picks(pin, registered=False):
    """the two correspondence picks in world space: A on mesh 1, B on mesh 4 (as loaded unless registered)"""
    A, B = np.array(pin["pointA"]), np.array(pin["pointB"])
    if registered:
        B = apply(S.T[MOV], B[None])[0]
    return A, B


def marks(f, pv, pin, K, glass=False, hints=(), pole_h=0.72, rr=0.42, name=None, net=True, xs=1.0, ls=1.0, fs=1.0, maxlen=None):
    # xs / ls / fs enlarge the crosshairs, the line work and the flag (close-up views)
    """all vector overlays of the pin. returns label anchors (screen px)"""
    ink = np.array([41, 37, 36]) / 255
    A, B = picks(pin, pv.registered)
    an = {}
    for dx, dy in hints:                                  # other pins, hinted in the background
        b3 = pv.on_surface(pv.view_xy(dx, dy), REF)
        base, top = pv.scr(b3)[0], pv.scr(b3 + [0, 0, 0.42])[0]
        th = np.linspace(0, 2 * np.pi, 48)
        f.poly(pv.scr(np.array([b3 + 0.075 * np.array([np.cos(t), np.sin(t), 0]) for t in th])), fc="none", ec="#8b93a0", lw=3.0 * K, z=4)
        f.line([base, top], color="#8b93a0", lw=4.0 * K, z=4.1)
        f.circle(top, 11 * K, fc="white", ec="#8b93a0", lw=3.8 * K, z=4.2)
    sA, zA, zbA = pv.depth_at(A)
    sB, zB, zbB = pv.depth_at(pv.disp(B, MOV))
    sA, sB = sA[0], sB[0]
    showB = glass or not (zB[0] > zbB[0] + 0.03)          # a pick buried under the other slab is left out entirely
    rims = []
    for i, pt in ((MOV, B), (REF, A)):
        zref = pv.L[REF].depth if (glass and i == REF) else None
        z = 6 if i == MOV else 8
        if net and (i == REF or showB):
            segs, fade = pv.reveal(i, pt, rr)
            s2, ok = pv.visible(segs, eps=0.02, zref=zref, maxlen=maxlen)
            f.lines(s2, color="white", lw=7.5 * ls * K, z=z, alpha=0.5)
            f.lines(s2, colors=[mix((0.62, 0.62, 0.62), ink, t) for t in fade[ok]], lw=3.8 * ls * K, z=z + 0.1)
        s2, ok = pv.visible(pv.rim(i), eps=0.035, zref=zref, maxlen=maxlen)
        f.lines(s2, color=INK if not (glass and i == REF) else COL[REF], lw=5.0 * ls * K, z=z + 0.2)
        rims.append(s2)
    mr = rims[0]                                          # label anchor: the pin's own cut line, front-left on mesh 4
    an["rim"] = mr[np.argmin(mr[:, 0, 0] - 0.55 * mr[:, 0, 1]), 0]
    if showB:
        f.line([sA, sB], color=INK, lw=4.2 * ls * K, z=9, dashes=(2.2, 1.8), cap="butt", halo=(2.5 * K, "white", 0.85))
        G.crosshair(f, sB, 46 * xs * K, COL[MOV], wt=2.5 * xs ** 0.75 * K, z=9.5)
        an["B"] = sB
    G.crosshair(f, sA, 46 * xs * K, COL[REF], wt=2.5 * xs ** 0.75 * K, z=10)
    an["A"] = sA
    c = pv.c
    onmov = pv.cut is not None and pv.side(c[:2]) >= 0
    base3 = pv.on_surface(c[:2], MOV if onmov else REF)
    base, top = pv.scr(base3)[0], pv.scr(base3 + [0, 0, pole_h])[0]
    G.flag(f, base, top, name=name or pin["name"], s=1.9 * fs * K, size=56 * fs * K, z=11)
    f.circle(base, 9 * fs * K, fc=INK, ec="white", lw=2.5 * K, z=11.5)
    an["flag"] = top
    return an


def fig5(name, option="split", pin_name="P5", az=-78, el=30, textured=True, labels=True, W=2400, H=1750, half_w=1.22,
         shift=(0.0, 0.17), hints=((-0.62, 1.22), (0.98, 1.08)), **mk):
    W, H = int(W * K), int(H * K)
    pin = next(p for p in PINS if p["name"] == pin_name)
    A, B = picks(pin)
    cut = None
    if option == "split":                                 # remove the part of mesh 1's slab that faces the camera, between the two picks
        cam = R.Camera.orbit(W, H, pin["centre"], 60, az, el, ortho_h=1)
        n = -cam.R[2][:2] / np.linalg.norm(cam.R[2][:2])
        cut = ((A[:2] + B[:2]) / 2, n)
    pv = PinView(S, pin, W, H, az=az, el=el, half_w=half_w, cut=cut, centre_shift=shift)
    glass = option == "glass"
    f = FK.Fig(W, H)
    f.image(pv.render("full", textured, ref="glass" if glass else "solid"))
    an = marks(f, pv, pin, K, glass=glass, hints=hints, **mk)
    if labels:
        r = pv.r
        tR = pv.scr(pv.on_surface(pv.view_xy(0.74 * r, 0.52 * r), REF))[0]
        tM = pv.scr(pv.on_surface(pv.view_xy(0.60 * r, -0.62 * r), MOV))[0] if option == "split" else \
            pv.scr(pv.on_surface(pv.view_xy(0.42 * r, -0.985 * r), MOV) + [0, 0, -0.012])[0]
        for i, tgt, ly in ((REF, tR, 0.36), (MOV, tM, 0.74)):
            x0, y0, w, h = FK.chip(f, 0.80 * W, ly * H, "Mesh 1" if i == REF else "Mesh 4", COL[i], size=46 * K)
            f.leader((x0, y0 + h / 2), tgt, color=COL[i], lw=4 * K, dot=9 * K)
        lx, ly = 0.025 * W, 0.42 * H
        t = f.text(lx, ly, "correspondence\npoints" if "B" in an else "correspondence\npoint", size=46 * K, weight="bold", va="center")
        x1 = f.bbox(t)[2]
        if "B" in an:
            f.leader((x1 + 14 * K, ly - 28 * K), an["A"] + [-58 * K, -6 * K], lw=3.2 * K, dot=0)
            f.leader((x1 + 14 * K, ly + 28 * K), an["B"] + [-58 * K, 6 * K], lw=3.2 * K, dot=0)
        else:
            f.leader((x1 + 14 * K, ly), an["A"] + [-58 * K, 0], lw=3.2 * K, dot=0)
        f.label((0.025 * W, 0.74 * H), an["rim"] + [3 * K, 0], "cut line", size=46 * K, weight="bold", lw=3.2 * K)
        f.label((0.025 * W, 0.90 * H), pv.scr(pv.on_surface(pv.view_xy(-1.0, -0.42), REF))[0], "ghost", size=46 * K, weight="bold", lw=3.2 * K)
    f.save(name)


# ───────── round 6: the illustrative pin — the two slabs shown far apart ─────────
def explode(pin, az, el, rot, right, back, down, tilt=0.0):
    """where mesh 4's slab is DISPLAYED: turned by `rot` degrees about the pin's vertical axis, tipped by `tilt`
    degrees, then moved right / away from the camera / down (view-aligned metres)"""
    c = np.array(pin["centre"], float)
    cam = R.Camera.orbit(100, 100, c, 60, az, el, ortho_h=1)
    r = np.append(cam.R[0][:2] / np.linalg.norm(cam.R[0][:2]), 0.0)
    b = np.append(cam.R[2][:2] / np.linalg.norm(cam.R[2][:2]), 0.0)
    a = np.radians(rot)
    Rm = rodrigues(np.radians(tilt) * b) @ np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]])
    X = np.eye(4)
    X[:3, :3] = Rm
    X[:3, 3] = c - Rm @ c + right * r + back * b - np.array([0, 0, down])
    return X


def fig5x(name, rot=180.0, right=0.40, back=-0.05, down=0.42, tilt=0.0, pin_name="P5", az=-78, el=30, W=2400, H=1900,
          pole_h=0.50, mov_ghost=0.0, textured=True, wall=0.045, fit=1.06, through=False, **mk):
    """the pin as an illustration, sold as if the data lay like this: mesh 4's slab sits well below mesh 1's (and, with
    right / back, aside), turned about the pin, so the two picks of the one rock are at clearly different places.
    Both slabs are the true cut-outs. through: the pin's pole runs on through the upper slab into the lower one."""
    W, H = int(W * K), int(H * K)
    pin = next(p for p in PINS if p["name"] == pin_name)
    c, r = np.array(pin["centre"], float), pin["radius"]
    X = explode(pin, az, el, rot, right, back, down, tilt)
    cam = R.Camera.orbit(W, H, c, 60, az, el, ortho_h=1)
    t = X[:3, :3] @ c + X[:3, 3] - c                           # how far the slab's centre moved
    sx, sy = float(t @ cam.R[0]), float(t @ cam.R[1])
    se = np.sin(np.radians(el))
    x0, x1 = min(-r, sx - r), max(r, sx + r)                   # frame both slabs and the flag (view-plane metres)
    y0, y1 = min(-r * se, sy - r * se) - 0.11, pole_h * np.cos(np.radians(el)) + 0.05
    half_w = max((x1 - x0) / 2, (y1 - y0) / 2 * W / H) * fit
    pv = PinView(S, pin, W, H, az=az, el=el, half_w=half_w, wall=(wall, wall), registered=True, mov_X=X,
                 centre_shift=((x0 + x1) / 2, (y0 + y1) / 2))
    f = FK.Fig(W, H)
    f.image(pv.render("full", textured, ghost_fade=1.5, contact=(0.17, 24.0 * K, 0.36), mov_ghost=mov_ghost))
    g = 1.0 / half_w                                           # mark sizes follow the zoom
    mk = {**dict(xs=2.5 * g, ls=1.25 * g ** 0.5, fs=1.2 * g ** 0.5, maxlen=0.012), **mk}
    marks(f, pv, pin, K, hints=(), pole_h=pole_h, **mk)
    if through:                                                # only the stretch the upper slab does not hide is drawn
        p0, p1 = pv.on_surface(c[:2], REF), pv.disp(pv.on_surface(c[:2], MOV), MOV)
        pts = np.linspace(p0, p1, 160)
        s2, ok = pv.visible(np.stack([pts[:-1], pts[1:]], 1), eps=0.004)
        ps = 1.9 * mk["fs"] * K
        if len(s2):
            f.lines(s2, color="white", lw=9 * ps, z=10.6)
            f.lines(s2, color=INK, lw=4.2 * ps, z=10.7)
        sb = pv.scr(p1)[0]
        px = np.clip((sb * pv.ss).astype(int), 0, [W * pv.ss - 1, H * pv.ss - 1])
        if not pv.ext[REF][px[1], px[0]]:                      # where it lands, unless the upper slab covers the spot
            f.circle(sb, 9 * mk["fs"] * K, fc=INK, ec="white", lw=2.5 * K, z=11.5)
    f.save(name)
    print(f"  {os.path.basename(name)}: half width {half_w:.2f} m, slab moved {sx:+.2f} m right, {sy:+.2f} m up on screen")


if __name__ == "__main__":
    out = "_draft" if Q else "fig5"
    which = [a for a in sys.argv[1:] if not a.startswith("--")] or ["a", "b", "c", "d", "e", "x", "f"]
    fin = "_draft" if Q else "final"
    t = time.time()
    if "a" in which:
        fig5(f"{out}/fig5a_pin_cutaway_textured", "split")
    if "b" in which:
        fig5(f"{out}/fig5b_pin_cutaway_clay", "split", textured=False)
    if "c" in which:
        fig5(f"{out}/fig5c_pin_stacked", "stacked")
    if "d" in which:
        fig5(f"{out}/fig5d_pin_seethrough", "glass")
    if "e" in which:                                   # round 5: the stacked pin up close (true positions); the teaser's pin uses this look
        fig5(f"{out}/fig5e_pin_stacked_closeup", "stacked", labels=False, hints=(), half_w=0.76, H=1720, shift=(0.0, 0.045),
             pole_h=0.58, xs=2.9, ls=1.3, fs=1.25)
    if "x" in which:                                   # round 6 (superseded): slab moved aside as well as down; kept for reference
        fig5x(f"{out}/fig5x_pin_apart_below_right")
        fig5x(f"{out}/fig5x_pin_apart_with_ghost", mov_ghost=1.0)
        fig5x(f"{out}/fig5x_pin_apart_beside", rot=-115.0, right=1.02, back=0.0, down=0.26, tilt=7.0, H=1500)
    if "f" in which:                                   # round 7: straight below, turned about the pin, the pin through both
        VERT = dict(right=0.0, back=0.0, through=True, W=2200)
        fig5x(f"{fin}/fig5_pin", rot=190.0, down=0.46, el=26, H=2320, **VERT)
    print(f"{time.time() - t:.1f}s")
