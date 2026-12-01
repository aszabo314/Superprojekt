"""Pin view with both pair meshes at their true positions: the pin's cylinder cuts a thin slab out of each
mesh, the slabs are depth-composited (they sit centimetres apart), and an optional vertical cut plane removes
part of the upper slab so the lower one shows. Shared by Figure 5 (full fidelity) and Figure 6 (brushed)."""
import numpy as np
from scipy import ndimage as ndi
import meshio, render as R, style as St
from scene import Scene, apply, hex2rgb, PAL, GOLD, INK, RES

REF, MOV = 0, 3
COL = {REF: GOLD, MOV: PAL[3]}
DARK = {REF: "#8a5a00", MOV: "#8f3d68"}


def level_segments(V, F, s, level=0.0):
    """marching triangles: segments (n,2,3) where the per-vertex scalar s crosses `level`"""
    d = s[F] - level
    out = []
    for a, b, c in ((0, 1, 2), (1, 2, 0), (2, 0, 1)):          # vertex a alone on its side
        m = (np.sign(d[:, a]) != np.sign(d[:, b])) & (np.sign(d[:, a]) != np.sign(d[:, c])) & (d[:, a] != 0)
        fa, fb, fc = F[m, a], F[m, b], F[m, c]
        ta = (d[m, a] / (d[m, a] - d[m, b]))[:, None]
        tc = (d[m, a] / (d[m, a] - d[m, c]))[:, None]
        out.append(np.stack([V[fa] + ta * (V[fb] - V[fa]), V[fa] + tc * (V[fc] - V[fa])], 1))
    return np.concatenate(out) if out else np.zeros((0, 2, 3))


class PinView:
    """registered=False shows the moving mesh as loaded (the state a pin is placed in).
    cut = (point_xy, normal_xy): the REF slab is kept only behind that vertical plane (normal points at the part removed).
    mov_X: a 4x4 rigid transform that DISPLAYS the moving mesh somewhere else (the illustrative, far-apart Figure 5).
    Everything is still cut and measured where the mesh really lies; only its picture moves. Positions handed out by this
    class are in that true frame unless they come from disp()."""

    def __init__(self, S, pin, W, H, az=-78, el=30, half_w=1.2, ss=2, ctx=4.2, wall=(0.04, 0.04), registered=False,
                 cut=None, centre_shift=(0.0, 0.0), mov_X=None):
        self.S, self.pin, self.W, self.H, self.ss, self.registered, self.cut = S, pin, W, H, ss, registered, cut
        self.X = {REF: None, MOV: None if mov_X is None else np.asarray(mov_X, float)}
        self.c, self.r, self.el = np.array(pin["centre"]), pin["radius"], el
        cam = R.Camera.orbit(W, H, self.c, 60, az, el, ortho_h=half_w * H / W, ss=ss)
        self.cam = R.Camera.orbit(W, H, self.c + centre_shift[0] * cam.R[0] + centre_shift[1] * cam.R[1], 60, az, el, ortho_h=half_w * H / W, ss=ss)
        self.ppm = float(self.cam.px_per_m(self.c[None])[0])          # final px per metre
        self.sub, self.L, self.P, self.dist, self.disk = {}, {}, {}, {}, {}
        self.ext, self.extz, self.is_top, self.wall_px = {}, {}, {}, {}
        dpp = np.tan(np.radians(el)) / (self.ppm * ss)                # view depth gained per ss-pixel of downward sweep
        for i, wm in zip((REF, MOV), wall):
            V = apply(S.T[i], S.V[i]) if (registered or i == REF) else S.V[i]
            near = np.hypot(V[:, 0] - self.c[0], V[:, 1] - self.c[1]) < ctx
            fm = near[S.F[i]].all(1)
            L = R.rasterize(self.cam, self.disp(V, i), S.F[i][fm])
            P = L.attr(V)
            self.sub[i] = dict(V=V, F=S.F[i][fm], FT=S.M[i].FT[fm])
            self.L[i], self.P[i] = L, P
            self.dist[i] = np.where(L.mask, np.hypot(P[..., 0] - self.c[0], P[..., 1] - self.c[1]), 1e9)
            d = L.mask & (self.dist[i] < self.r)
            if i == REF and cut is not None:
                d &= self.side(P[..., :2]) < 0
            self.disk[i] = d
            # vertical extrusion = the slab mask swept down the screen, carrying depth so slabs composite correctly
            t = max(2, int(round(wm * np.cos(np.radians(el)) * self.ppm * ss)))
            best = np.where(d, L.depth, np.inf).astype(np.float32)
            # walls hang only from true cut edges (surface continues beyond), not from holes or rock silhouettes
            src = d & ndi.binary_dilation(L.mask & ~d, iterations=2)
            top0 = np.where(src, L.depth, np.inf).astype(np.float32)
            kb = np.zeros(d.shape, np.int16)
            for k in range(1, t + 1):
                cand = np.full_like(best, np.inf)
                cand[k:] = top0[:-k] + k * dpp
                upd = cand < best
                best[upd] = cand[upd]
                kb[upd] = k
            self.ext[i], self.extz[i], self.is_top[i], self.wall_px[i] = np.isfinite(best), best, kb == 0, (kb, t)
        self.zbuf = np.minimum(self.extz[REF], self.extz[MOV])

    # ── helpers ──
    def side(self, xy):
        p, n = self.cut
        return (xy[..., 0] - p[0]) * n[0] + (xy[..., 1] - p[1]) * n[1]

    def disp(self, P, i):
        """true position(s) on mesh i -> where the mesh is displayed (any shape (..., 3))"""
        if self.X[i] is None:
            return P
        P = np.asarray(P, float)
        return (P.reshape(-1, 3) @ self.X[i][:3, :3].T + self.X[i][:3, 3]).reshape(P.shape)

    def scr(self, P):
        return self.cam.screen(np.atleast_2d(np.asarray(P, float)))[0]

    def on_surface(self, xy, i):
        return np.array([xy[0], xy[1], float(self.S.height(i, np.array([xy]), self.registered or i == REF)[0])])

    def view_xy(self, right, back):
        """world xy at view-aligned ground offsets from the pin centre (right of / behind it)"""
        r = self.cam.R[0][:2] / np.linalg.norm(self.cam.R[0][:2])
        b = self.cam.R[2][:2] / np.linalg.norm(self.cam.R[2][:2])
        return self.c[:2] + right * r + back * b

    def depth_at(self, P):
        """(screen px, view depth, nearest composited depth there) for world points"""
        s, z = self.cam.screen(np.atleast_2d(P))
        px = np.clip((s * self.ss).astype(int), 0, [self.W * self.ss - 1, self.H * self.ss - 1])
        return s, z, self.zbuf[px[:, 1], px[:, 0]]

    def visible(self, segs, eps=0.03, zref=None, maxlen=None):
        """project 3D segments and keep those whose midpoint passes the depth test. returns (2D segments, which):
        `which` selects the kept segments' per-segment data (a mask; with maxlen, indices, as pieces repeat).
        maxlen (m): longer segments are cut up first — a stretched triangle yields one long segment, and when another
        slab covers part of it the midpoint alone decides wrongly"""
        if len(segs) == 0:
            return np.zeros((0, 2, 2)), np.zeros(0, bool)
        if maxlen:
            n = np.maximum(1, np.ceil(np.linalg.norm(segs[:, 1] - segs[:, 0], axis=1) / maxlen)).astype(int)
            parts, src = [], []
            for k in np.unique(n):
                sel = np.where(n == k)[0]
                a, d = segs[sel, 0][:, None], (segs[sel, 1] - segs[sel, 0])[:, None]
                t = np.linspace(0, 1, k + 1)[None, :, None]
                parts.append(np.stack([(a + d * t[:, :-1]).reshape(-1, 3), (a + d * t[:, 1:]).reshape(-1, 3)], 1))
                src.append(np.repeat(sel, k))
            segs, src = np.concatenate(parts), np.concatenate(src)
        s, z, zb = self.depth_at(segs.mean(1))
        if zref is not None:
            px = np.clip((s * self.ss).astype(int), 0, [self.W * self.ss - 1, self.H * self.ss - 1])
            zb = zref[px[:, 1], px[:, 0]]
        ok = z <= zb + eps
        return np.stack([self.scr(segs[ok, 0]), self.scr(segs[ok, 1])], 1), (src[ok] if maxlen else ok)

    # ── geometry of the pin's figures (3D segments on mesh i) ──
    def _kept(self, segs, i):
        if i == REF and self.cut is not None and len(segs):
            return segs[self.side(segs.mean(1)[:, :2]) < 0]
        return segs

    def rim(self, i):
        """the cut line: pin cylinder ∩ mesh i (plus the straight edge of a cut-away slab)"""
        s = self.sub[i]
        rho = np.hypot(s["V"][:, 0] - self.c[0], s["V"][:, 1] - self.c[1])
        segs = self._kept(level_segments(s["V"], s["F"], rho - self.r), i)
        if i == REF and self.cut is not None:
            near = (rho < self.r * 1.15)[s["F"]].any(1)
            e = level_segments(s["V"], s["F"][near], self.side(s["V"][:, :2]))
            m = e.mean(1)
            segs = np.concatenate([segs, e[np.hypot(m[:, 0] - self.c[0], m[:, 1] - self.c[1]) < self.r]])
        return self.disp(segs, i)

    def reveal(self, i, pt, rr=0.42):
        """a correspondence point's relief net: 3 sphere rings + 2 vertical plane cuts, with a fade weight"""
        s = self.sub[i]
        d = np.linalg.norm(s["V"] - pt, axis=1)
        F = s["F"][(d < rr * 1.25)[s["F"]].any(1)]
        segs = [level_segments(s["V"], F, d - k * rr) for k in (0.2, 0.6, 1.0)]
        for n in ((1, 0, 0), (0, 1, 0)):
            c = level_segments(s["V"], F, (s["V"] - pt) @ np.array(n, float))
            segs.append(c[np.linalg.norm(c.mean(1) - pt, axis=1) < rr * 1.12])
        segs = np.concatenate(segs)
        m = segs.mean(1)
        segs = segs[np.hypot(m[:, 0] - self.c[0], m[:, 1] - self.c[1]) < self.r * 0.985]          # the net lives on the slab
        segs = self._kept(segs, i)
        dm = np.linalg.norm(segs.mean(1) - pt, axis=1)
        fade = np.where(dm <= rr, 1.0 - 0.55 * (dm / rr) ** 1.5, np.clip(0.45 * (1 - (dm - rr) / (0.12 * rr)), 0, 1))
        return self.disp(segs, i), fade

    # ── raster ──
    def shade(self, i, textured=True, lo=0.60):
        L, s = self.L[i], self.sub[i]
        N = St.pix_normals(L, self.S.N[i] if self.X[i] is None else self.S.N[i] @ self.X[i][:3, :3].T)
        g = St.clay(L, N, self.cam, lo=0.0, hi=1.0, ao_m=(0.03, 0.18), ao_k=(0.40, 0.35))
        l = St.cam_light(self.cam)
        g = np.clip(g / ((1 - 0.35) * max(0.05, l[2]) + 0.35), 0, 1.2)
        if textured:
            t = meshio.sample_tex(meshio.texture(self.S.M[i], 8192), L.attr(self.S.M[i].VT, s["FT"]))
            tn = St.tex_norm(t, self.disk[i], lo=lo, hi=1.05, p=(2, 99))
            return np.clip(tn * (0.42 + 0.58 * g), 0, 1)
        return np.clip(0.56 + 0.44 * g, 0, 1)

    def _wall_rgb(self, i, base):
        kb, t = self.wall_px[i]
        return np.asarray(base, np.float32)[None, None] * (0.98 - 0.26 * np.clip(kb / max(1, t), 0, 1))[..., None]

    def render(self, mode="full", textured=True, ref="solid", ghost_fade=1.7, iso=0.05, white=0.70, vignette=0.10, tint=0.06, field=None,
               contact=(0.09, 7.0, 0.30), mov_ghost=0.0, band=None, band_edge=(2.4, 0.85)):
        """mode 'full': both slabs shaded, depth-composited; ref='glass' draws the REF slab as a see-through ghost.
        mode 'brushed': the app's colour isolation — MOV near-white on top, REF reduced to a gold rim band.
        mode 'map': as 'brushed', but MOV carries the deviation map; field = (DEM-grid deviation in m, lo, hi[, ramp options]).
        band = (lo, hi) in the field's unit: the map filtered to that value range. Only where the value lies inside does the
        map show, exactly as without a band; everywhere else the slab is the whitened surface of 'brushed'. The kept areas
        get an outline of band_edge = (width in px, strength). self.band_mask is their coverage at final resolution.
        contact = (drop in m, blur in px, strength) of the upper slab's shadow on the lower one.
        mov_ghost > 0 also draws the moving mesh's surroundings as a ghost (for a displaced moving mesh)."""
        ss, Hs, Ws = self.ss, self.H * self.ss, self.W * self.ss
        page = np.ones((Hs, Ws, 3), np.float32)
        full = mode == "full"
        # context: the REF mesh around the pin as ghost, fading with distance
        L, P = self.L[REF], self.P[REF]
        gm = L.mask & (self.dist[REF] >= self.r)
        a = np.clip(1 - (self.dist[REF] - self.r) / ghost_fade, 0, 1) ** 1.3 * gm
        R.over(page, hex2rgb(COL[REF]) if full else (0.5, 0.5, 0.5), (0.20 if full else 0.07) * a)
        zs, _ = R.nblur(P[..., 2], L.mask, 2.0 * ss)
        iso_ref = R.edge_lines(zs / iso, L.mask, width=1.0 * ss)
        sil_ref = np.clip(St.silhouette(L, rel=0.0035, width_px=1.0), 0, 1)
        lc = hex2rgb(DARK[REF]) if full else np.array([0.35, 0.35, 0.37], np.float32)
        R.over(page, lc, (0.55 if full else 0.35) * iso_ref * a)
        R.over(page, lc, (0.80 if full else 0.5) * sil_ref * a)
        if mov_ghost:                                      # the displaced mesh continues around its slab too
            Lm = self.L[MOV]
            am = np.clip(1 - (self.dist[MOV] - self.r) / (0.6 * ghost_fade), 0, 1) ** 1.3 * (Lm.mask & (self.dist[MOV] >= self.r)) * mov_ghost
            R.over(page, hex2rgb(COL[MOV]), 0.20 * am)
            zm, _ = R.nblur(Lm.attr(self.disp(self.sub[MOV]["V"], MOV))[..., 2], Lm.mask, 2.0 * ss)
            R.over(page, hex2rgb(DARK[MOV]), 0.55 * R.edge_lines(zm / iso, Lm.mask, width=1.0 * ss) * am)
            R.over(page, hex2rgb(DARK[MOV]), 0.80 * np.clip(St.silhouette(Lm, rel=0.0035, width_px=1.0), 0, 1) * am)
        both = self.ext[REF] | self.ext[MOV]
        sh = St.drop_shadow(both, ss, dx=0, dy=int(0.5 * self.wall_px[MOV][1] / ss) + 5, blur=9, strength=0.30)
        page *= (1 - sh * ~both)[..., None]
        # the slabs
        rgb = {}
        for i in (REF, MOV):
            if full:
                g = self.shade(i, textured)
                top = np.repeat(g[..., None], 3, 2) * (1 - tint) + hex2rgb(COL[i]) * tint * g[..., None]
                wallc = self._wall_rgb(i, hex2rgb(COL[i]))
            elif i == MOV and mode == "map":
                g = self.shade(i, False)
                d = self.S.sample(field[0], self.P[i][..., :2], cval=np.nan)
                top = St.diff_color(np.nan_to_num(d), field[1], field[2], **(field[3] if len(field) > 3 else {}))
                top[~np.isfinite(d)] = (0.80, 0.81, 0.83)
                top = top * (0.64 + 0.36 * np.clip((g - 0.56) / 0.44, 0, 1.1))[..., None]
                dl = R.edge_lines(np.nan_to_num(d) / St.nice_step((field[2] - field[1]) / 8), self.L[i].mask & np.isfinite(d), width=0.9 * ss)
                top = top * (1 - 0.30 * dl)[..., None]
                if band is not None:
                    keep = self.L[i].mask & np.isfinite(d) & (np.nan_to_num(d) >= band[0]) & (np.nan_to_num(d) <= band[1])
                    keep = ndi.binary_opening(keep, iterations=ss)             # no specks of a pixel or two
                    v = white + (1 - white) * np.clip((g - 0.56) / 0.44, 0, 1) ** 1.6
                    zs, _ = R.nblur(self.P[i][..., 2], self.L[i].mask, 2.0 * ss)
                    v = v * (1 - 0.16 * R.edge_lines(zs / 0.04, self.L[i].mask, width=1.0 * ss))
                    top = np.where(keep[..., None], top, np.repeat(v[..., None], 3, 2))
                    top = top * (1 - band_edge[1] * St.boundary(keep, band_edge[0], ss))[..., None]
                    self.band_mask = R.down((keep & self.ext[i] & self.is_top[i]).astype(np.float32), ss)
                wallc = self._wall_rgb(i, (0.80, 0.80, 0.82))
            elif i == MOV:
                g = self.shade(i, False)
                v = white + (1 - white) * np.clip((g - 0.56) / 0.44, 0, 1) ** 1.6
                zs, _ = R.nblur(self.P[i][..., 2], self.L[i].mask, 2.0 * ss)
                v = v * (1 - 0.16 * R.edge_lines(zs / 0.04, self.L[i].mask, width=1.0 * ss))
                top = np.repeat(v[..., None], 3, 2)
                wallc = self._wall_rgb(i, (0.80, 0.80, 0.82))
            else:
                top = None
                wallc = self._wall_rgb(i, hex2rgb(COL[REF]))
            sil = np.clip(St.silhouette(self.L[i], rel=0.0035, width_px=1.0), 0, 1)
            if top is not None:
                top = top * (1 - (0.6 if full else 0.28) * sil)[..., None]
            rgb[i] = (top, wallc)
        if full and ref == "solid":
            for i in (REF, MOV):
                win = self.ext[i] & (self.extz[i] <= self.zbuf)
                top, wallc = rgb[i]
                page[win & self.is_top[i]] = top[win & self.is_top[i]]
                page[win & ~self.is_top[i]] = wallc[win & ~self.is_top[i]]
            # the upper slab's contact shadow on whatever lies just below it
            other = self.ext[MOV] & (self.extz[MOV] <= self.zbuf) & self.is_top[MOV]
            gap = int(contact[0] * np.cos(np.radians(self.el)) * self.ppm * ss)
            cs = R.gblur(ndi.shift(self.ext[REF].astype(np.float32), (gap, 0), order=0), contact[1] * ss)
            page *= (1 - contact[2] * cs * other)[..., None]
            for i in (REF, MOV):
                vis = self.ext[i] & (self.extz[i] <= self.zbuf)
                page *= (1 - 0.75 * St.boundary(vis, 1.6, ss))[..., None]
        elif full:                                         # glass: MOV solid, REF as a see-through ghost above it
            top, wallc = rgb[MOV]
            page[self.ext[MOV] & self.is_top[MOV]] = top[self.ext[MOV] & self.is_top[MOV]]
            page[self.ext[MOV] & ~self.is_top[MOV]] = wallc[self.ext[MOV] & ~self.is_top[MOV]]
            page *= (1 - 0.75 * St.boundary(self.ext[MOV], 1.6, ss))[..., None]
            gl = self.disk[REF] & (self.L[REF].depth <= self.extz[MOV] + 1e-3)
            R.over(page, hex2rgb(COL[REF]), 0.30 * gl)
            R.over(page, hex2rgb(DARK[REF]), 0.75 * iso_ref * gl)
            R.over(page, hex2rgb(DARK[REF]), 0.85 * sil_ref * gl)
        else:                                              # brushed: gold rim band first, the white slab over it
            w = self.ext[REF] & ~self.is_top[REF]
            page[w] = rgb[REF][1][w]
            page *= (1 - 0.6 * St.boundary(self.ext[REF], 1.4, ss))[..., None]
            top, wallc = rgb[MOV]
            page[self.ext[MOV] & self.is_top[MOV]] = top[self.ext[MOV] & self.is_top[MOV]]
            page[self.ext[MOV] & ~self.is_top[MOV]] = wallc[self.ext[MOV] & ~self.is_top[MOV]]
            page *= (1 - 0.75 * St.boundary(self.ext[MOV], 1.6, ss))[..., None]
        if vignette:                                       # context fades out toward the frame
            yy, xx = np.mgrid[0:Hs, 0:Ws]
            d = np.minimum(np.minimum(xx, Ws - 1 - xx) / (vignette * Ws), np.minimum(yy, Hs - 1 - yy) / (vignette * Hs))
            page = 1 - (1 - page) * np.where(both, 1, np.clip(d, 0, 1) ** 1.4)[..., None]
        return R.down(page, ss)
