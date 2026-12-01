import sys, numpy as np
sys.path.insert(0, 'src')
import pinfig as PF
from pinfig import *
from PIL import Image
import fig4
SC = sys.argv[1]; Image.MAX_IMAGE_PIXELS = None
# is the atlas colour or grey?
for i in (REF, MOV):
    im = Image.open(S.M[i].atlas); im.draft("RGB", (2048, 2048)); a = np.asarray(im.convert("RGB").resize((1024, 1024)), np.int16)
    print("mesh", i + 1, "atlas channel spread: max |R-G| %d, |G-B| %d, mean %.2f" % (np.abs(a[..., 0] - a[..., 1]).max(), np.abs(a[..., 1] - a[..., 2]).max(), np.abs(a[..., 0] - a[..., 2]).mean()))
sdfR, sdfM, sdfRt = FILL.sdf(S, REF), S.sdf(MOV, registered=False), S.sdf(REF)
for p in PINS:
    cr = Crop(p, px=640, ss=2)
    A, B = np.array(p["pointA"]), np.array(p["pointB"])
    Breg = apply(S.T[MOV], B[None])[0]
    (b2, b50, b98), cov = cr.stats(False)
    (a2, a50, a98), _ = cr.stats(True)
    c = cr.c
    tri = []
    for i in (REF, MOV):
        L, FT, F, V = cr.layer(i, False)
        cen = V[F].mean(1)
        inn = np.hypot(cen[:, 0] - c[0], cen[:, 1] - c[1]) < cr.r
        e = V[F[inn]]; t = S.M[i].VT[FT[inn]]
        a3 = 0.5 * np.linalg.norm(np.cross(e[:, 1] - e[:, 0], e[:, 2] - e[:, 0]), axis=1)
        a2_ = 0.5 * np.abs((t[:, 1, 0] - t[:, 0, 0]) * (t[:, 2, 1] - t[:, 0, 1]) - (t[:, 2, 0] - t[:, 0, 0]) * (t[:, 1, 1] - t[:, 0, 1]))
        ok = a3 > 1e-9
        tri.append((int(inn.sum()), float(np.median(np.sqrt(a2_[ok] * TEX * TEX / a3[ok]))), float((L.mask & cr.disk()).sum() / cr.disk().sum())))
    print(f"{p['name']}: centre {np.round(c, 2)}  A-B as loaded: horiz {np.hypot(*(A - B)[:2]) * 1000:.0f} mm, vert {(B - A)[2] * 1000:+.0f} mm; after reg: horiz {np.hypot(*(A - Breg)[:2]) * 1000:.0f} mm, vert {(Breg - A)[2] * 1000:+.0f} mm")
    print(f"     error before p2/50/98 {b2:+.0f}/{b50:+.0f}/{b98:+.0f} mm, after {a2:+.0f}/{a50:+.0f}/{a98:+.0f} mm, measured share {cov:.3f}")
    print(f"     mesh 1: {tri[0][0]} triangles, {tri[0][1]:.0f} texel/m, covered {tri[0][2]:.3f};  mesh 4: {tri[1][0]} triangles, {tri[1][1]:.0f} texel/m, covered {tri[1][2]:.3f}")
    print(f"     border distance from the pin circle: mesh 1 {float(S.sample(sdfRt, c[None, :2])[0]) - cr.r:+.2f} m, mesh 4 {float(S.sample(sdfM, c[None, :2])[0]) - cr.r:+.2f} m")
    rng = (-0.15, 0.15)
    tiles = [cr.textured(REF), cr.textured(MOV), cr.error(False, rng, dict(dead=0.010, gamma=1.0)), cr.error(True, rng, dict(dead=0.010, gamma=1.0))]
    # debug marks: picked points
    for k, (img, pt) in enumerate(zip(tiles[:2], (A, B))):
        s = cr.screen(pt)[0].astype(int)
        img[s[1] - 14:s[1] + 15, s[0] - 1:s[0] + 2] = (1, 0, 0); img[s[1] - 1:s[1] + 2, s[0] - 14:s[0] + 15] = (1, 0, 0)
    a = cr.alpha()[..., None]
    row = np.concatenate([t * (0.35 + 0.65 * a) + (1 - (0.35 + 0.65 * a)) for t in tiles], 1)
    Image.fromarray(R.to_u8(row)).save(f"{SC}/x1_{p['name']}.png")
