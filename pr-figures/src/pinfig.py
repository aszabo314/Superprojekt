"""Pin figure — its source images, seen from straight above (orthographic) with the geometry as it is:
(a) the pair's overlap as loaded with the outline of every pin, (b) one pin on each of the two meshes,
(c) the error inside that pin before / after registration; then the assembled layouts.
Everything goes to out/pin_figure. Look and colours are the pipeline's: pair_view for the overlap, PinView for the pin."""
import os, sys, json, time, numpy as np
from scipy import ndimage as ndi
from PIL import Image
import meshio, render as R, style as St, pins as PN, fill as FILL
from scene import apply, hex2rgb, INK
from views import AZ
from fig4 import S, REF, MOV, COL, DARK, band
from pinview import level_segments

OUT = "pin_figure"
PINS = [p for p in PN.load(S) if tuple(p["pair"]) == (REF, MOV)]
_A = np.radians(AZ)
UP = (-np.cos(_A), -np.sin(_A), 0.0)      # what is "up" in the shared view of Figures 1, 3 and 4 is up here too
EYE_Z = 100.0
TEX = 16384                               # the atlases' own size
SMOOTH_M = 0.05                           # the error field's smoothing, as in fig4.diff_field (2.5 DEM cells)
NODATA = (0.80, 0.81, 0.83)


def cam_at(c, W, H, mpp, ss=2):
    return R.Camera(W, H, eye=[c[0], c[1], EYE_Z], target=[c[0], c[1], 0.0], up=UP, ortho_h=0.5 * H * mpp, ss=ss)


def verts(i, registered):
    return apply(S.T[i], S.V[i]) if registered else S.V[i]


def normals(i, registered):
    return S.N[i] @ S.T[i][:3, :3].T if registered else S.N[i]


def breaks(L, thresh_m, w):
    """depth breaks + mesh boundary as coverage (style.silhouette with a threshold in metres; the frame is no boundary)"""
    e = R.silhouette(L.depth, L.mask, thresh=thresh_m, width=w)
    e[:w], e[-w:], e[:, :w], e[:, -w:] = 0, 0, 0, 0                    # R.silhouette wraps around the frame
    b = (L.mask & ~ndi.binary_erosion(L.mask, iterations=w, border_value=1)).astype(np.float32)
    return np.clip(ndi.gaussian_filter(np.maximum(e, b), 0.5 * L.cam.ss), 0, 1)


def clay(L, N, cam, ao_m, ao_k):
    """the pipeline's shading, scaled so that level ground comes out at 1"""
    g = St.clay(L, N, cam, lo=0.0, hi=1.0, ao_m=ao_m, ao_k=ao_k)
    return g / ((1 - 0.35) * max(0.05, St.cam_light(cam)[2]) + 0.35)


def sample_tex(i, L, FT):
    return meshio.sample_tex(meshio.texture(S.M[i], TEX), L.attr(S.M[i].VT, FT))


def error_color(d, ok, rng, ckw, ss, lw):
    """the diverging ramp with its value isolines; d in metres, NaN-free, ok = measured"""
    lo, hi = rng
    col = St.diff_color(d, lo, hi, **ckw)
    col[~ok] = NODATA
    step = St.nice_step((hi - lo) / 8)
    dl = R.edge_lines(d / step, ok, width=0.9 * lw * ss) * ((d > lo * 0.98) & (d < hi * 0.98))
    return col * (1 - 0.30 * dl)[..., None]


# ───────────────────────── (b), (c): one pin ─────────────────────────
class Crop:
    """a square frame on the pin centre, side = pin diameter x `frame`. Rendered with a margin that is cut off at the
    end, so shading and smoothing see the real surroundings instead of the frame."""

    def __init__(self, pin, px=2000, frame=1.10, ss=2, pad_m=0.30):
        self.pin, self.px, self.ss = pin, px, ss
        self.c, self.r = np.array(pin["centre"], float), float(pin["radius"])
        self.mpp = 2 * self.r * frame / px
        self.pad = int(round(pad_m / self.mpp))
        self.n = px + 2 * self.pad
        self.cam = cam_at(self.c, self.n, self.n, self.mpp, ss)
        self.lw = px / 1000.0                                           # line weights follow the image size
        yy, xx = (np.mgrid[0:self.n * ss, 0:self.n * ss] + 0.5) / ss - self.n / 2
        self.rho = np.hypot(xx, yy) * self.mpp                          # metres from the pin axis, per ss pixel
        self._L = {}

    def layer(self, i, registered):
        key = (i, registered)
        if key not in self._L:
            V = verts(i, registered)
            near = np.hypot(V[:, 0] - self.c[0], V[:, 1] - self.c[1]) < self.r + 1.6
            fm = near[S.F[i]].any(1)
            self._L[key] = (R.rasterize(self.cam, V, S.F[i][fm]), S.M[i].FT[fm], S.F[i][fm], V)
        return self._L[key]

    def cut(self, img):
        """ss image with margin -> final image without"""
        img = R.down(img, self.ss)
        return img[self.pad:self.pad + self.px, self.pad:self.pad + self.px]

    def screen(self, P):
        """world points -> pixels of the final image"""
        return self.cam.screen(np.atleast_2d(P))[0] - self.pad

    def disk(self, r=None):
        return self.rho < (self.r if r is None else r)

    def alpha(self):
        """coverage of the pin circle in the final image (anti-aliased)"""
        return self.cut(np.clip((self.r - self.rho) / self.mpp * self.ss + 0.5, 0, 1).astype(np.float32))

    def grey(self, i, registered, textured=True):
        L, FT, _, _ = self.layer(i, registered)
        g = np.clip(clay(L, St.pix_normals(L, normals(i, registered)), self.cam, (0.03, 0.18), (0.40, 0.35)), 0, 1.2)
        if textured:
            tn = St.tex_norm(sample_tex(i, L, FT), L.mask & self.disk(), lo=0.60, hi=1.05, p=(2, 99))
            return np.clip(tn * (0.42 + 0.58 * g), 0, 1), L
        return np.clip(g, 0, 1), L

    def textured(self, i, registered=False):
        """mesh i alone in its own colours"""
        g, L = self.grey(i, registered)
        g = g * (1 - 0.6 * breaks(L, 0.21, int(round(self.lw * self.ss))))
        return self.cut(np.repeat(np.where(L.mask, g, 1.0)[..., None], 3, 2).astype(np.float32))

    def field(self, registered):
        """signed error of mesh 4 against mesh 1 (m): vertical distance per pixel, smoothed as in the other figures"""
        Lm, Lr = self.layer(MOV, registered)[0], self.layer(REF, True)[0]
        ok = Lm.mask & Lr.mask
        d, _ = R.nblur(np.where(ok, Lr.depth, 0) - np.where(ok, Lm.depth, 0), ok, SMOOTH_M / self.mpp * self.ss)
        return np.where(ok, d, 0).astype(np.float32), ok, Lm

    def error(self, registered, rng, ckw):
        d, ok, L = self.field(registered)
        g, _ = self.grey(MOV, registered, textured=False)
        rgb = error_color(d, ok, rng, ckw, self.ss, self.lw) * (0.64 + 0.36 * g)[..., None]
        rgb *= (1 - 0.28 * breaks(L, 0.21, int(round(self.lw * self.ss))))[..., None]
        rgb[~L.mask] = 1.0
        return self.cut(rgb.astype(np.float32))

    def stats(self, registered):
        """the error inside the pin circle (mm): percentiles 2, 50, 98 and the share of the circle that is measured"""
        d, ok, _ = self.field(registered)
        m = self.disk()
        return np.percentile(d[m & ok] * 1000, (2, 50, 98)), float((m & ok).sum() / m.sum())

    # ── the pin's surface lines: its sphere's cut with the mesh, and the relief net of the picked point ──
    def lines(self, i, registered, pt, rr=0.42):
        L, _, F, V = self.layer(i, registered)
        d = np.linalg.norm(V - self.c, axis=1)
        ring = level_segments(V, F[(np.abs(d - self.r) < 0.6)[F].any(1)], d - self.r)
        dp = np.linalg.norm(V - pt, axis=1)
        Fn = F[(dp < rr * 1.25)[F].any(1)]
        net = [level_segments(V, Fn, dp - k * rr) for k in (0.2, 0.6, 1.0)]
        for n in ((1, 0, 0), (0, 1, 0)):
            c = level_segments(V, Fn, (V - pt) @ np.array(n, float))
            net.append(c[np.linalg.norm(c.mean(1) - pt, axis=1) < rr * 1.12])
        net = np.concatenate(net)
        m = net.mean(1)
        net = net[np.hypot(m[:, 0] - self.c[0], m[:, 1] - self.c[1]) < self.r * 0.985]
        dm = np.linalg.norm(net.mean(1) - pt, axis=1)
        fade = np.where(dm <= rr, 1.0 - 0.55 * (dm / rr) ** 1.5, np.clip(0.45 * (1 - (dm - rr) / (0.12 * rr)), 0, 1))
        out = []
        for segs in (ring, net):                                        # only what lies on the top surface is seen from above
            s, z = self.cam.screen(segs.mean(1))
            p = np.clip((s * self.ss).astype(int), 0, self.n * self.ss - 1)
            out.append(z <= L.depth[p[:, 1], p[:, 0]] + 0.02)
        to2 = lambda sg: np.stack([self.screen(sg[:, 0]), self.screen(sg[:, 1])], 1)
        return to2(ring[out[0]]), to2(net[out[1]]), fade[out[1]]


def with_lines(crop, img, i, registered, pt, ls=1.4):
    """the surface lines drawn over an image in Figure 5's line style (white under ink)"""
    import figkit as FK
    ring, net, fade = crop.lines(i, registered, pt)
    f = FK.Fig(crop.px, crop.px)
    f.fig.patch.set_alpha(0)
    ink = np.array([41, 37, 36]) / 255
    f.lines(net, color="white", lw=7.5 * ls, z=6, alpha=0.5)
    f.lines(net, colors=[tuple(np.array([0.62] * 3) * (1 - t) + ink * t) for t in fade], lw=3.8 * ls, z=6.1)
    f.lines(ring, color="white", lw=8.5 * ls, z=6.2, alpha=0.5)
    f.lines(ring, color=INK, lw=5.0 * ls, z=6.3)
    f.fig.canvas.draw()
    a = np.asarray(f.fig.canvas.buffer_rgba(), np.float32) / 255
    FK.plt.close(f.fig)
    return img * (1 - a[..., 3:]) + a[..., :3] * a[..., 3:]


def save(img, name, alpha=None):
    path = os.path.join(meshio.OUT, OUT, name)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    a = R.to_u8(img)
    if alpha is not None:
        a = np.dstack([a, R.to_u8(alpha)])
    Image.fromarray(a).save(path, optimize=True)
    print("saved", path)
    return path


# ───────────────────────── (a): the pair's overlap, as loaded ─────────────────────────
def overview_frame(long_px, margin, registered=False):
    """centre (world xy), size (px) and metres per pixel of a frame on the whole solid overlap"""
    m = (FILL.sdf(S, REF) > 0.04) & (S.sdf(MOV, registered) > 0.10)
    ys, xs = np.where(m)
    xy = S.px2xy(np.stack([xs, ys], 1) + 0.5)
    up = np.array(UP[:2])
    right = np.array([up[1], -up[0]])
    u, v = xy @ right, xy @ up
    c = (u.min() + u.max()) / 2 * right + (v.min() + v.max()) / 2 * up
    wm, hm = np.ptp(u), np.ptp(v)
    pad = margin * max(wm, hm)
    mpp = (max(wm, hm) + 2 * pad) / long_px
    return c, int(np.ceil((wm + 2 * pad) / mpp)), int(np.ceil((hm + 2 * pad) / mpp)), mpp


def frame_on(names, pad=0.9):
    """a frame on the named pins: their circles plus pad metres on every side. centre (world xy), width, height (m)"""
    up = np.array(UP[:2])
    right = np.array([up[1], -up[0]])
    P = [p for p in PINS if p["name"] in names]
    u = np.array([np.array(p["centre"][:2]) @ right for p in P])
    v = np.array([np.array(p["centre"][:2]) @ up for p in P])
    r = max(p["radius"] for p in P) + pad
    return (u.min() + u.max()) / 2 * right + (v.min() + v.max()) / 2 * up, np.ptp(u) + 2 * r, np.ptp(v) + 2 * r


def overview(long_px=4400, margin=0.05, ss=2, registered=False, vignette=0.09, ref_w=1790.0, window=None):
    """fig4.pair_view from straight above, without the height exaggeration: mesh 4's surface solid on the overlap
    (mesh 1's gap closed, as in Figure 4 and the teaser), both meshes as ghosts elsewhere.
    ref_w: the canvas width the pipeline's line weights were made for. window = (centre, width, height) in metres:
    that part alone instead of the whole overlap. returns rgb, camera, metres per pixel"""
    if window is None:
        c, W, H, mpp = overview_frame(long_px, margin, registered)
    else:
        c, mpp = window[0], max(window[1:]) / long_px
        W, H = int(round(window[1] / mpp)), int(round(window[2] / mpp))
    cam = cam_at(c, W, H, mpp, ss)
    lw = long_px / ref_w
    page = np.ones((H * ss, W * ss, 3), np.float32)
    # seen from straight above a pixel IS a ground position, so the footprints are read per pixel, not per surface
    # point: borders come out as clean lines whatever the mesh's own ragged edge does
    yy, xx = np.mgrid[0:H * ss, 0:W * ss].astype(np.float32)
    u, v = ((xx + 0.5) / ss - W / 2) * mpp, (H / 2 - (yy + 0.5) / ss) * mpp
    xy = np.stack([c[0] + u * cam.R[0][0] + v * cam.R[1][0], c[1] + u * cam.R[0][1] + v * cam.R[1][1]], -1)
    del yy, xx, u, v
    sd = {REF: S.sample(FILL.sdf(S, REF), xy, cval=-9.0).astype(np.float32), MOV: S.sample(S.sdf(MOV, registered), xy, cval=-9.0).astype(np.float32)}
    del xy
    Ls = {REF: R.rasterize(cam, *FILL.mesh(S, REF)), MOV: R.rasterize(cam, verts(MOV, registered), S.F[MOV])}
    solid = Ls[MOV].mask & (sd[REF] > 0.04) & (sd[MOV] > 0.10)
    # pinholes under 0.1 m2 (what fill.py leaves open): where mesh 1 has one, mesh 4's surface is shown all the same;
    # where mesh 4 itself has one it stays open, but it is not outlined as if the overlap ended there
    lab, n = ndi.label(ndi.binary_fill_holes(solid) & ~solid)
    small = np.isin(lab, 1 + np.where(ndi.sum(np.ones_like(solid), lab, range(1, n + 1)) < 0.10 / (mpp / ss) ** 2)[0])
    solid |= small & Ls[MOV].mask
    whole = solid | small
    del lab, small
    gms = {REF: Ls[REF].mask & (sd[REF] > 0.10), MOV: Ls[MOV].mask & (sd[MOV] > 0.10) & ~solid}
    w1 = max(1, int(round(lw * ss)))
    for k, i in enumerate((REF, MOV)):                # ghosts: flat identity tint ...
        R.over(page, hex2rgb(COL[i]), (0.15, 0.20)[k] * gms[i])
    for i in (REF, MOV):                              # ... elevation isolines and contours ...
        L = Ls[i]
        zs, _ = R.nblur(np.where(L.mask, EYE_Z - L.depth, 0), L.mask, 2.0 * lw * ss)
        R.over(page, hex2rgb(DARK[i]), 0.50 * R.edge_lines(zs / 0.10, L.mask, width=1.0 * lw * ss) * gms[i])
        R.over(page, hex2rgb(DARK[i]), 0.85 * breaks(L, 0.20, w1) * gms[i])
    every = np.ones(solid.shape, bool)
    for i in (REF, MOV):                              # ... and the footprint borders
        R.over(page, (1, 1, 1), 0.8 * band(sd[i] - 0.10, every, 7.5 * lw * ss))
        R.over(page, hex2rgb(COL[i]), band(sd[i] - 0.10, every, 4.2 * lw * ss))
    L = Ls[MOV]
    g = np.clip(clay(L, St.pix_normals(L, normals(MOV, registered).astype(np.float32)), cam, (0.08, 0.5), (0.35, 0.35)), 0, 1.25)
    tn = St.tex_norm(sample_tex(MOV, L, S.M[MOV].FT), solid, lo=0.60, hi=1.04, p=(2, 99))
    grey = np.clip(tn * (0.50 + 0.50 * g), 0, 1) * (1 - 0.55 * breaks(L, 0.20, w1) * solid)
    sh = St.drop_shadow(whole, ss, dx=0, dy=int(round(7 * lw)), blur=10 * lw, strength=0.22)
    page *= (1 - sh * ~whole)[..., None]
    page[solid] = grey[solid][:, None]
    if window is None:
        page *= (1 - 0.85 * St.boundary(whole, 1.8 * lw, ss))[..., None]
    else:                                             # where the frame cuts the overlap there is no outline to draw
        w = max(1, int(round(1.8 * lw * ss)))
        edge = (whole & ~ndi.binary_erosion(whole, iterations=w, border_value=1)).astype(np.float32)
        page *= (1 - 0.85 * ndi.gaussian_filter(edge, 0.45 * ss))[..., None]
    if vignette:                                      # the ghosts fade out toward the frame
        yy, xx = np.mgrid[0:H * ss, 0:W * ss].astype(np.float32)
        d = np.minimum(np.minimum(xx, W * ss - 1 - xx) / (vignette * W * ss), np.minimum(yy, H * ss - 1 - yy) / (vignette * H * ss))
        page = 1 - (1 - page) * np.where(solid, 1, np.clip(d, 0, 1) ** 1.5)[..., None]
    return R.down(page, ss), cam, mpp


def ring(img, cxy, r, ink_w, halo_w, color=INK):
    """a circle outline drawn into an image: ink over a white halo (the pipeline's duplex mark)"""
    H, W = img.shape[:2]
    x0, x1 = max(0, int(cxy[0] - r - halo_w - 2)), min(W, int(cxy[0] + r + halo_w + 3))
    y0, y1 = max(0, int(cxy[1] - r - halo_w - 2)), min(H, int(cxy[1] + r + halo_w + 3))
    k = 4
    yy, xx = (np.mgrid[y0 * k:y1 * k, x0 * k:x1 * k] + 0.5) / k
    d = np.abs(np.hypot(xx - cxy[0], yy - cxy[1]) - r)
    sub = img[y0:y1, x0:x1]
    for w, col, a in ((halo_w, (1, 1, 1), 0.9), (ink_w, hex2rgb(color), 1.0)):
        cov = (d < w / 2).astype(np.float32).reshape(y1 - y0, k, x1 - x0, k).mean((1, 3))
        R.over(sub, col, a * cov)
    return img


def picks(pin, registered=False):
    """the pin's two correspondence picks in world space: A on mesh 1, B on mesh 4 (as loaded unless registered)"""
    A, B = np.array(pin["pointA"]), np.array(pin["pointB"])
    return A, (apply(S.T[MOV], B[None])[0] if registered else B)


# ───────────────────────── previews, the full set, the meta file ─────────────────────────
RANGE_MM = (-100.0, 100.0)                # one fixed range for both error images
CKW = dict(dead=0.010, gamma=1.0)         # the print ramp of Figure 6 and the teaser: neutral within 10 mm, linear after


def tiles(pin, px, rng=RANGE_MM):
    cr = Crop(pin, px=px)
    r = (rng[0] / 1000, rng[1] / 1000)
    return cr, [cr.textured(REF), cr.textured(MOV), cr.error(False, r, CKW), cr.error(True, r, CKW)]


def preview(names, px=620):
    """one sheet per candidate: mesh 1 | mesh 4 | error before | error after, inside the pin circle"""
    import figkit as FK
    for n in names:
        pin = next(p for p in PINS if p["name"] == n)
        cr, ts = tiles(pin, px)
        a = cr.alpha()[..., None]
        g, top = 24, 96
        f = FK.Fig(4 * px + 5 * g, px + top + g)
        for k, (t, lab) in enumerate(zip(ts, ("mesh 1", "mesh 4", "error before", "error after"))):
            f.image(t * a + (1 - a), g + k * (px + g), top, z=1)
            f.text(g + k * (px + g) + px / 2, top - 30, lab, size=34, ha="center", weight="medium", halo=0)
        f.text(g, 34, n, size=44, weight="bold", halo=0)
        f.save(f"{OUT}/previews/candidate_{n}", variants=False)


ZOOM = ("P4", "P1", "P3")                 # the closer overview is framed on these pins
RING = (7.5, 16.0)                        # a pin's outline in the overview images: ink and white casing, x the line scale


def with_pins(img, plist, lw):
    out = img.copy()
    for p in plist:
        ring(out, (p["x"], p["y"]), p["radius_px"], RING[0] * lw, RING[1] * lw)
    return out


def save_overview(meta, key, stem, img, cam, mpp, long_px, name, **more):
    """base image, the same with every pin whose circle lies in the frame, and their pixel positions"""
    plist = []
    for p in PINS:
        s, r = cam.screen(np.array(p["centre"])[None])[0][0], p["radius"] / mpp
        if r < s[0] < cam.W - r and r < s[1] < cam.H - r:
            plist.append(dict(id=p["name"], x=round(float(s[0]), 2), y=round(float(s[1]), 2), radius_px=round(r, 2),
                              centre_world_m=[round(v, 4) for v in p["centre"]], radius_m=p["radius"],
                              chosen=p["name"] == meta.get("pin", {}).get("id", name)))
    save(img, stem + "_base.png")
    save(with_pins(img, plist, long_px / 1790.0), stem + "_pins.png")
    meta[key] = dict(files=[stem + "_base.png", stem + "_pins.png"], size_px=[cam.W, cam.H], metres_per_pixel=mpp,
                     centre_world_xy_m=[round(float(v), 4) for v in cam.target[:2]],
                     state="before registration (mesh 4 as loaded)", **more, pins=plist)


def build(name, long_px=4400, parts="azbc"):
    """parts: 'a' = the overview, 'z' = the closer overview, 'bc' = the pin's images, 'r' = only the pin outlines again on
    the saved overviews; the meta file keeps what is not rendered again"""
    pin = next(p for p in PINS if p["name"] == name)
    A, B = picks(pin)
    path = os.path.join(meshio.OUT, OUT, "pin_meta.json")
    meta = json.load(open(path)) if os.path.exists(path) else {}
    meta["pair"] = dict(first_mesh=dict(number=REF + 1, id=S.names[REF]), second_mesh=dict(number=MOV + 1, id=S.names[MOV]))
    if "a" in parts:
        img, cam, mpp = overview(long_px)
        save_overview(meta, "overview", "pin_a_overview", img, cam, mpp, long_px, name)
    if "z" in parts:                                      # ghosts run to the frame: a cut-out has no edge to fade toward
        img, cam, mpp = overview(4000, vignette=0, window=frame_on(ZOOM))
        save_overview(meta, "overview_zoom", "pin_a_overview_zoom", img, cam, mpp, 4000, name, framed_on=list(ZOOM))
    if "r" in parts:
        for key in ("overview", "overview_zoom"):
            o = meta[key]
            base = np.asarray(Image.open(os.path.join(meshio.OUT, OUT, o["files"][0])), np.float32) / 255
            save(with_pins(base, o["pins"], max(o["size_px"]) / 1790.0), o["files"][1])
    if "b" in parts:
        build_bc(meta, pin, A, B)
    meta = {k: meta[k] for k in ("pair", "pin", "overview", "overview_zoom", "crops", "error", "camera") if k in meta}
    json.dump(meta, open(path, "w"), indent=1)
    print("saved", path)
    return meta


def build_bc(meta, pin, A, B):
    name = pin["name"]
    cr = Crop(pin)
    al = cr.alpha()
    r = (RANGE_MM[0] / 1000, RANGE_MM[1] / 1000)
    out = {}
    for i, pt in ((REF, A), (MOV, B)):
        t = cr.textured(i)
        out[f"pin_b_mesh{i + 1}"] = t
        out[f"pin_b_mesh{i + 1}_lines"] = with_lines(cr, t, i, False, pt)
    out["pin_c_error_before"] = cr.error(False, r, CKW)
    out["pin_c_error_after"] = cr.error(True, r, CKW)
    for k, v in out.items():
        save(v, k + ".png")
        save(v, k + "_circle.png", alpha=al)
    sA, sB = cr.screen(A)[0], cr.screen(B)[0]
    (b2, b50, b98), cov = cr.stats(False)
    (a2, a50, a98), _ = cr.stats(True)
    meta["pin"] = dict(id=name, centre_world_m=[round(v, 4) for v in pin["centre"]], radius_m=pin["radius"],
                       anchor_mesh=REF + 1, world_frame="local study frame, metres, z up (mesh 1's frame minus the cached origin)",
                       world_origin_offset=[float(v) for v in S.origin])
    meta["crops"] = dict(size_px=[cr.px, cr.px], metres_per_pixel=cr.mpp, frame_side_m=cr.px * cr.mpp,
                         pin_centre_px=[cr.px / 2, cr.px / 2], pin_radius_px=round(cr.r / cr.mpp, 2),
                         state_b="before registration (mesh 4 as loaded)",
                         picked_point=dict(pin_b_mesh1=dict(x=round(float(sA[0]), 2), y=round(float(sA[1]), 2), world_m=[round(v, 4) for v in A]),
                                           pin_b_mesh4=dict(x=round(float(sB[0]), 2), y=round(float(sB[1]), 2), world_m=[round(v, 4) for v in B])))
    meta["error"] = dict(quantity="signed vertical distance of mesh 4 from mesh 1, smoothed (sigma 0.05 m)", unit="mm",
                         color_range=list(RANGE_MM), neutral_zone=[-CKW["dead"] * 1000, CKW["dead"] * 1000],
                         ramp="ScanPin diverging ramp (CET-D01 coolwarm): blue = mesh 4 below mesh 1, red = above; linear outside the neutral zone",
                         isoline_step=St.nice_step((RANGE_MM[1] - RANGE_MM[0]) / 8),
                         inside_pin_before=dict(p2=round(float(b2), 1), median=round(float(b50), 1), p98=round(float(b98), 1)),
                         inside_pin_after=dict(p2=round(float(a2), 1), median=round(float(a50), 1), p98=round(float(a98), 1)))
    meta["camera"] = dict(projection="orthographic, straight down", image_up_world=[round(v, 5) for v in UP],
                          image_right_world=[round(float(v), 5) for v in cr.cam.R[0]],
                          pixel_to_world="xy = centre + (x - width/2) * metres_per_pixel * image_right - (y - height/2) * metres_per_pixel * image_up"
                                         "; centre = overview.centre_world_xy_m or, for the crops, the pin centre",
                          image_up_degrees_west_of_north=round(float(np.degrees(np.arctan2(-UP[0], UP[1]))), 2),
                          light="fixed to the camera: from the upper left of the image, the same in every image")
    for key in ("overview", "overview_zoom"):
        for p in meta.get(key, {}).get("pins", []):
            p["chosen"] = p["id"] == name


# ───────────────────────── the assembled figure ─────────────────────────
# Built from the saved images and pin_meta.json alone: every mark sits where the meta file says.
def tangent(c1, r1, c2, r2, upper):
    """the outer tangent of two circles that passes above (upper) or below both: its two touching points"""
    d = np.asarray(c2, float) - c1
    L = np.linalg.norm(d)
    d /= L
    k = (r1 - r2) / L
    n = k * d + (-1 if upper else 1) * np.sqrt(1 - k * k) * np.array([-d[1], d[0]]) * np.sign(d[0])
    return np.asarray(c1) + r1 * n, np.asarray(c2) + r2 * n


def scale_bar(f, x, y, metres, ppm, label, K=1.0):
    w = metres * ppm
    f.line([(x, y), (x + w, y)], color=INK, lw=6 * K, z=9, cap="butt")
    for xx in (x, x + w):
        f.line([(xx, y - 13 * K), (xx, y + 13 * K)], color=INK, lw=4 * K, z=9, cap="butt")
    f.text(x + w + 22 * K, y + 1 * K, label, size=40 * K, weight="semibold", halo=0)


def touch(c1, r1, c2, r2, side):
    """the outer tangent of two circles that touches the second one farthest to the left (side -1) or right (+1)"""
    d = np.asarray(c2, float) - c1
    L = np.linalg.norm(d)
    d /= L
    k = (r1 - r2) / L
    ns = [k * d + s * np.sqrt(1 - k * k) * np.array([-d[1], d[0]]) for s in (-1, 1)]
    n = max(ns, key=lambda n: side * n[0])
    return np.asarray(c1) + r1 * n, np.asarray(c2) + r2 * n


def layout_vertical(name, mark=True, color=None, scheme="ink", wov=1100, feature_m=0.07):
    """the pin on each mesh, large, under a smaller overview that shows where it lies; zoom lines join the pin's circle
    to both views. mark: a ring on the picked point of each mesh says "the same feature" (False: no mark, 'dot': a dot).
    color: the mark's colour (default: the selection blue, the figure's one colour; with scheme 'blue' the pins, lines
    and rims are blue instead and the mark is ink). wov: width of the overview, in pixels of the 2400 px figure"""
    import figkit as FK
    from scene import ACCENT
    Image.MAX_IMAGE_PIXELS = None
    src = os.path.join(meshio.OUT, OUT)
    meta = json.load(open(os.path.join(src, "pin_meta.json")))
    z = meta["overview_zoom"]
    pinc, featc = (INK, color or ACCENT) if scheme == "ink" else (ACCENT, color or INK)
    W, M, G, gap = 2400, 50, 150, 70
    hov = int(round(wov * z["size_px"][1] / z["size_px"][0]))
    x0 = (W - wov) // 2
    D = (W - 2 * M - gap) / 2
    cy = M + hov + G + D / 2
    pos = [(M + D / 2, cy), (W - M - D / 2, cy)]
    f = FK.Fig(W, int(cy + D / 2 + 215))
    ov = Image.open(os.path.join(src, z["files"][0])).resize((wov, hov), Image.LANCZOS)
    f.image(np.asarray(ov, np.float32) / 255, x0, M, z=1)
    f.rect(x0, M, wov, hov, ec="#64748b", lw=3, z=1.5)
    k = wov / z["size_px"][0]
    chosen = None
    for p in z["pins"]:
        c, r = np.array([x0 + p["x"] * k, M + p["y"] * k]), p["radius_px"] * k
        f.circle(c, r, ec="white", lw=17, z=5, alpha=0.95)
        f.circle(c, r, ec=pinc, lw=8.5, z=5.1)
        if p["chosen"]:
            chosen = (c, r + 4.5)
    F = int(round(D * meta["crops"]["size_px"][0] / (2 * meta["crops"]["pin_radius_px"])))
    kc = F / meta["crops"]["size_px"][0]
    for i, n, (x, y) in ((REF, "pin_b_mesh1", pos[0]), (MOV, "pin_b_mesh4", pos[1])):
        im = Image.open(os.path.join(src, n + "_circle.png")).resize((F, F), Image.LANCZOS)
        f.image(np.asarray(im, np.float32) / 255, int(round(x - F / 2)), int(round(y - F / 2)), z=3)
        f.circle((x, y), D / 2, ec=pinc, lw=10, z=8)
        q = meta["crops"]["picked_point"][n]
        c = (x - F / 2 + q["x"] * kc, y - F / 2 + q["y"] * kc)
        r = feature_m / meta["crops"]["metres_per_pixel"] * kc
        if mark == "dot":
            f.circle(c, 0.42 * r, fc=featc, ec="white", lw=7, z=12)
        elif mark:                                        # colour between white between ink: it holds on sand and on bright rock
            for lw, col in ((31, INK), (26, "white"), (16, featc)):
                f.circle(c, r, ec=col, lw=lw, z=12)
        FK.chip(f, x, y + D / 2 + 105, f"Mesh {i + 1}", COL[i], size=66, ha="center")
    for side, j in ((-1, 0), (1, 1)):                     # the chosen pin opens onto its two views
        a, b = touch(chosen[0], chosen[1], np.array(pos[j]), D / 2 + 5, side)
        f.line([a, b], color=pinc, lw=5.5, z=6, halo=(3.5, "white", 0.95), cap="butt")
    # the overview's bar stands beside it: inside, the left zoom line would run through whatever lies in that corner
    wb = 2.0 * k / z["metres_per_pixel"]
    scale_bar(f, x0 - 55 - 185 - wb, M + hov - 32, 2.0, k / z["metres_per_pixel"], "2 m", K=1.5)
    w = 0.2 * kc / meta["crops"]["metres_per_pixel"]
    scale_bar(f, W / 2 - w / 2 - 95, cy + D / 2 + 105, 0.2, kc / meta["crops"]["metres_per_pixel"], "20 cm", K=1.5)
    f.save(f"{OUT}/layout/{name}")


def layout(name, mode="columns", lines=False):
    """columns: a | b (mesh 1 over mesh 4) | c (before over after).  strip: one row of five.
    lines: (b) uses the versions with the pin's surface lines"""
    import figkit as FK, glyphs as G
    from fig4 import colorbar
    Image.MAX_IMAGE_PIXELS = None
    src = os.path.join(meshio.OUT, OUT)
    meta = json.load(open(os.path.join(src, "pin_meta.json")))
    M = 60
    if mode == "strip":
        D, T, hov = 760, 112, 1010
        wov = int(round(hov * meta["overview"]["size_px"][0] / meta["overview"]["size_px"][1]))
        xs = np.cumsum([M + wov + 170 + D / 2, D + 70, D + 150, D + 70])
        pos = [(x, T + D / 2) for x in xs]                            # mesh 1, mesh 4, before, after
        W, H = int(xs[-1] + D / 2 + M), T + hov + 50
        fan = [0, 0]
        bar_y, tags = T + D + 150, (M, xs[0] - D / 2, xs[2] - D / 2)
    else:
        D, T, G_ = 780, 112, 124
        hov = 2 * D + G_
        wov = int(round(hov * meta["overview"]["size_px"][0] / meta["overview"]["size_px"][1]))
        xb, xc = M + wov + 180 + D / 2, M + wov + 180 + D / 2 + D + 130
        y1, y2 = T + D / 2, T + D + G_ + D / 2
        pos = [(xb, y1), (xb, y2), (xc, y1), (xc, y2)]
        W, H = int(xc + D / 2 + M), T + hov + 236
        fan = [0, 1]                                                  # the zoom opens onto both meshes' views
        bar_y, tags = T + hov + 118, (M, xb - D / 2, xc - D / 2)
    f = FK.Fig(W, H)
    # (a) the overview: the base image, the pins as vector rings at the positions of the meta file
    ov = Image.open(os.path.join(src, "pin_a_overview_base.png")).resize((wov, hov), Image.LANCZOS)
    f.image(np.asarray(ov, np.float32) / 255, M, T, z=1)
    k = hov / meta["overview"]["size_px"][1]
    chosen = None
    for p in meta["overview"]["pins"]:
        c, r = np.array([M + p["x"] * k, T + p["y"] * k]), p["radius_px"] * k
        f.circle(c, r, ec="white", lw=14 if p["chosen"] else 11, z=5, alpha=0.9)
        f.circle(c, r, ec=INK, lw=7.5 if p["chosen"] else 4.5, z=5.1)
        if p["chosen"]:
            chosen = (c, r + 3.5)
    # (b), (c): the circle versions, dropped in; the frame is 10 % wider than the pin
    F = int(round(D * meta["crops"]["size_px"][0] / (2 * meta["crops"]["pin_radius_px"])))
    kc = F / meta["crops"]["size_px"][0]
    sfx = "_lines" if lines else ""
    files = ("pin_b_mesh1" + sfx, "pin_b_mesh4" + sfx, "pin_c_error_before", "pin_c_error_after")
    for (x, y), n in zip(pos, files):
        im = Image.open(os.path.join(src, n + "_circle.png")).resize((F, F), Image.LANCZOS)
        f.image(np.asarray(im, np.float32) / 255, int(round(x - F / 2)), int(round(y - F / 2)), z=3)
        f.circle((x, y), D / 2, ec=INK, lw=5, z=8)
    for i, n, (x, y) in ((REF, "pin_b_mesh1", pos[0]), (MOV, "pin_b_mesh4", pos[1])):
        q = meta["crops"]["picked_point"][n]
        G.crosshair(f, (x - F / 2 + q["x"] * kc, y - F / 2 + q["y"] * kc), 56, COL[i], wt=2.7, z=12)
        FK.chip(f, x, y - D / 2 - 56, f"Mesh {i + 1}", COL[i], size=42, ha="center")
    for lab, (x, y) in (("before registration", pos[2]), ("after registration", pos[3])):
        f.text(x, y - D / 2 - 54, lab, size=42, ha="center", weight="semibold", halo=0)
    # zoom lines: the chosen pin opens onto its enlargement(s)
    for upper, j in ((True, fan[0]), (False, fan[1])):
        a, b = tangent(chosen[0], chosen[1], np.array(pos[j]), D / 2 + 2.5, upper)
        f.line([a, b], color=INK, lw=3.4, z=6, halo=(2.6, "white", 0.9), cap="butt")
    # scales and the legend
    scale_bar(f, M + 8, bar_y if mode != "strip" else T + hov - 6, 2.0, k / meta["overview"]["metres_per_pixel"], "2 m")
    xl = pos[1 if mode == "columns" else 0][0] - D / 2 + 8
    scale_bar(f, xl, bar_y, 0.2, kc / meta["crops"]["metres_per_pixel"], "20 cm")
    lo, hi = (v / 1000 for v in meta["error"]["color_range"])
    x0, x1 = (pos[3][0] - D / 2, pos[3][0] + D / 2) if mode == "columns" else (pos[2][0] - D / 2, pos[3][0] + D / 2)
    bw = min(760, x1 - x0 - 60)
    colorbar(f, (x0 + x1) / 2 - bw / 2, bar_y - 22, bw, 46, lo, hi, 1.0, title="error (mm)", ticks=[lo, lo / 2, 0, hi / 2, hi],
             ckw=dict(dead=meta["error"]["neutral_zone"][1] / 1000, gamma=1.0))
    for t, x in zip("abc", tags):
        f.text(x, 50, t, size=58, weight="bold", halo=0)
    f.save(f"{OUT}/layout/{name}")


if __name__ == "__main__":
    t = time.time()
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    pin = next((a.split("=")[1] for a in sys.argv[1:] if a.startswith("--pin=")), "P3")
    if "preview" in args:
        preview(["P3", "P5", "P1"])
    if "build" in args:
        build(pin, parts=next((a.split("=")[1] for a in sys.argv[1:] if a.startswith("--parts=")), "abc"))
    if "vertical" in args:
        layout_vertical("pin_figure_vertical")
        layout_vertical("pin_figure_vertical_no_mark", mark=False)
    if "layout" in args:
        layout("pin_figure_columns", "columns")
        layout("pin_figure_strip", "strip")
        layout("pin_figure_columns_surface_lines", "columns", lines=True)
    print(f"{time.time() - t:.1f}s")
