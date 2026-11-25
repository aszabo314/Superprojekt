"""Figure assembly: a pixel-coordinate matplotlib canvas with two layers (graphics / text) and
the three-way export every figure needs: full, no-text, text-only (transparent)."""
import os
import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib import font_manager as fm, patheffects as pe
from matplotlib.patches import Circle, Polygon, Rectangle, FancyBboxPatch, PathPatch, Ellipse, Wedge
from matplotlib.collections import LineCollection
from matplotlib.path import Path
import meshio

FONTS = os.path.join(meshio.ROOT, "fonts")
for f in os.listdir(FONTS):
    if f.endswith(".ttf"):
        fm.fontManager.addfont(os.path.join(FONTS, f))
plt.rcParams.update({"font.family": "Inter", "pdf.fonttype": 42, "svg.fonttype": "none",
                     "path.simplify": False, "figure.dpi": 100, "savefig.dpi": 100})

TEXT = "#0f172a"
INK = "#292524"
DPI = 100
TEXT_SCALE = 1.22          # every label is drawn this much larger than its nominal size (print legibility)
TIP_SCALE = 2.0            # same idea for the dot that ends every leader line


def pt(px):
    """font size / line width in points for a size given in figure pixels"""
    return px * 72.0 / DPI


class Fig:
    def __init__(self, W, H, bg="white"):
        self.W, self.H = W, H
        self.fig = plt.figure(figsize=(W / DPI, H / DPI), dpi=DPI)
        self.ax = self.fig.add_axes([0, 0, 1, 1])
        self.ax.set_xlim(0, W)
        self.ax.set_ylim(H, 0)
        self.ax.axis("off")
        self.fig.patch.set_facecolor(bg)
        self.text_artists, self.gfx_artists = [], []

    # ── registration ──
    def _reg(self, a, layer):
        (self.text_artists if layer == "text" else self.gfx_artists).append(a)
        return a

    # ── graphics ──
    def image(self, rgb, x=0, y=0, w=None, h=None, z=0, layer="gfx", interp="lanczos"):
        hh, ww = rgb.shape[:2]
        w, h = (ww if w is None else w), (hh if h is None else h)
        im = self.ax.imshow(np.clip(rgb, 0, 1), extent=(x, x + w, y + h, y), zorder=z, interpolation=interp, aspect="auto")
        self.ax.set_xlim(0, self.W)
        self.ax.set_ylim(self.H, 0)
        return self._reg(im, layer)

    def line(self, pts, color=INK, lw=2, z=5, alpha=1, ls="-", layer="gfx", cap="round", join="round", halo=None, dashes=None):
        pts = np.asarray(pts)
        ln, = self.ax.plot(pts[:, 0], pts[:, 1], color=color, lw=pt(lw), zorder=z, alpha=alpha, ls=ls,
                           solid_capstyle=cap, solid_joinstyle=join, dash_capstyle="butt")
        if dashes is not None:
            ln.set_dashes([d for d in dashes])
        if halo:
            ln.set_path_effects([pe.Stroke(linewidth=pt(lw + 2 * halo[0]), foreground=halo[1], alpha=halo[2] if len(halo) > 2 else 1), pe.Normal()])
        return self._reg(ln, layer)

    def lines(self, segs, color=INK, lw=2, z=5, alpha=1, layer="gfx", colors=None):
        lc = LineCollection(segs, colors=colors if colors is not None else color, linewidths=pt(lw), zorder=z, alpha=alpha, capstyle="round", joinstyle="round")
        self.ax.add_collection(lc)
        return self._reg(lc, layer)

    def patch(self, p, layer="gfx"):
        self.ax.add_patch(p)
        return self._reg(p, layer)

    def circle(self, c, r, fc="none", ec=INK, lw=2, z=5, alpha=1, layer="gfx", ls="-"):
        return self.patch(Circle(c, r, fc=fc, ec=ec, lw=pt(lw), zorder=z, alpha=alpha, ls=ls), layer)

    def poly(self, pts, fc="none", ec=INK, lw=2, z=5, alpha=1, layer="gfx", closed=True, ls="-", hatch=None, join="round"):
        return self.patch(Polygon(np.asarray(pts), closed=closed, fc=fc, ec=ec, lw=pt(lw), zorder=z, alpha=alpha, ls=ls, hatch=hatch, joinstyle=join), layer)

    def rect(self, x, y, w, h, fc="none", ec=INK, lw=2, z=5, alpha=1, layer="gfx", r=0, ls="-", hatch=None):
        if r > 0:
            p = FancyBboxPatch((x + r, y + r), w - 2 * r, h - 2 * r, boxstyle=f"round,pad={r},rounding_size={r}", fc=fc, ec=ec, lw=pt(lw), zorder=z, alpha=alpha, ls=ls, hatch=hatch)
        else:
            p = Rectangle((x, y), w, h, fc=fc, ec=ec, lw=pt(lw), zorder=z, alpha=alpha, ls=ls, hatch=hatch)
        return self.patch(p, layer)

    # ── text (always the text layer unless told otherwise) ──
    def text(self, x, y, s, size=44, color=TEXT, weight="semibold", ha="left", va="center", z=20, halo=6, halo_color="white",
             layer="text", rotation=0, family=None, alpha=1, style="normal"):
        t = self.ax.text(x, y, s, fontsize=pt(size * TEXT_SCALE), color=color, fontweight=weight, ha=ha, va=va, zorder=z, rotation=rotation,
                         alpha=alpha, fontstyle=style, **({"family": family} if family else {}))
        if halo:
            t.set_path_effects([pe.Stroke(linewidth=pt(halo), foreground=halo_color), pe.Normal()])
        return self._reg(t, layer)

    def leader(self, p0, p1, color=TEXT, lw=2.5, z=19, dot=7, halo=3):
        """annotation leader from label anchor p0 to target p1 with an end dot (text layer)"""
        self.line([p0, p1], color=color, lw=lw, z=z, layer="text", halo=(halo, "white") if halo else None, cap="butt")
        if dot:
            self.patch(Circle(p1, dot * TIP_SCALE, fc=color, ec="white", lw=pt(3), zorder=z + 0.1), "text")

    def bbox(self, t):
        """data-space (x0, y0, x1, y1) of a text artist"""
        bb = t.get_window_extent(self.fig.canvas.get_renderer())
        return bb.x0, self.H - bb.y1, bb.x1, self.H - bb.y0

    def label(self, xy, target, s, size=44, ha="left", va="center", color=TEXT, weight="semibold", dot=7, gap=14, lw=3.0, **kw):
        """text at xy with a leader that leaves from the side of the text nearest to the target"""
        t = self.text(xy[0], xy[1], s, size=size, ha=ha, va=va, color=color, weight=weight, **kw)
        x0, y0, x1, y1 = self.bbox(t)
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        tx, ty = target
        if tx > x1 + gap:
            st = (x1 + gap, cy)
        elif tx < x0 - gap:
            st = (x0 - gap, cy)
        elif ty > y1:
            st = (cx, y1 + gap * 0.6)
        else:
            st = (cx, y0 - gap * 0.6)
        self.leader(st, target, color=color, dot=dot, lw=lw)
        return t

    # ── export ──
    def save(self, name, pdf=False, variants=True):
        out = os.path.join(meshio.OUT, name)
        os.makedirs(os.path.dirname(out), exist_ok=True)
        self.fig.savefig(out + ".png", dpi=DPI, facecolor=self.fig.get_facecolor())
        if pdf:
            self.fig.savefig(out + ".pdf", dpi=DPI * 1.5, facecolor=self.fig.get_facecolor())
        if variants and self.text_artists:
            for a in self.text_artists:
                a.set_visible(False)
            self.fig.savefig(out + "_notext.png", dpi=DPI, facecolor=self.fig.get_facecolor())
            for a in self.text_artists:
                a.set_visible(True)
            for a in self.gfx_artists:
                a.set_visible(False)
            self.fig.savefig(out + "_textonly.png", dpi=DPI, transparent=True)
            self.fig.savefig(out + "_textonly.pdf", transparent=True)          # vector labels for typesetting
            for a in self.gfx_artists:
                a.set_visible(True)
        plt.close(self.fig)
        print("saved", out + ".png")
        return out + ".png"


def chip_size(f, label, size, sw=True, weight="bold"):
    s = size * TEXT_SCALE
    pad, sq = s * 0.32, (s * 0.62 if sw else 0)
    return pad + (sq + pad * 0.7 if sw else 0) + _text_w(f, label, size, weight) + pad, s * 1.5


def chip(f, x, y, label, color, size=44, ha="left", layer="text", z=22, sw=True, weight="bold"):
    """identity chip: white rounded box with a colour swatch + label, like the app's matrix heads.
    (x, y) = left-centre (ha='left'), right-centre ('right') or centre ('center'). returns (x0, y0, w, h)."""
    s = size * TEXT_SCALE
    pad, sq = s * 0.32, (s * 0.62 if sw else 0)
    w, h = chip_size(f, label, size, sw, weight)
    x0 = x if ha == "left" else x - w if ha == "right" else x - w / 2
    f.rect(x0, y - h / 2, w, h, fc="white", ec="#94a3b8", lw=2, z=z, layer=layer, r=h * 0.22)
    if sw:
        f.rect(x0 + pad, y - sq / 2, sq, sq, fc=color, ec="none", lw=0, z=z + 0.1, layer=layer, r=sq * 0.18)
    f.text(x0 + pad + (sq + pad * 0.7 if sw else 0), y + s * 0.02, label, size=size, weight=weight, z=z + 0.2, halo=0, layer=layer)
    return x0, y - h / 2, w, h


def _text_w(f, s, size, weight):
    t = f.ax.text(0, 0, s, fontsize=pt(size * TEXT_SCALE), fontweight=weight)
    r = f.fig.canvas.get_renderer()
    w = t.get_window_extent(r).width
    t.remove()
    return w
