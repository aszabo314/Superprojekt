"""Pin vocabulary as vector glyphs (screen space): flag, crosshair, mini pin."""
import numpy as np
import figkit as FK
from scene import INK


def crosshair(f, xy, r, color, wt=1.0, z=12, alpha=1.0):
    """the app's open-centre triplex locator: white rim / ink / identity core"""
    x, y = xy
    for lw, col in ((7.2 * wt, "white"), (3.9 * wt, INK), (1.9 * wt, color)):
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            f.line([(x + dx * 0.32 * r, y + dy * 0.32 * r), (x + dx * r, y + dy * r)], color=col, lw=lw, z=z, cap="butt", alpha=alpha)
        z += 0.01


def mini_pin(f, base, top, s=1.0, z=10, color=INK, head="white"):
    """overview-scale pin: pole + round head"""
    f.line([base, top], color="white", lw=6.5 * s, z=z, cap="round")
    f.line([base, top], color=color, lw=3.0 * s, z=z + 0.01, cap="round")
    f.circle(base, 3.2 * s, fc=color, ec="white", lw=1.2 * s, z=z + 0.02)
    f.circle(top, 8.5 * s, fc=head, ec=color, lw=3.2 * s, z=z + 0.03)


def flag(f, base, top, name=None, s=1.0, z=14, color=INK, banner=True, size=None, side=1):
    """pin flag: pole with the app's top ring, plus a name banner (banner text = text layer)"""
    f.line([base, top], color="white", lw=9 * s, z=z, cap="round")
    f.line([base, top], color=color, lw=4.2 * s, z=z + 0.01, cap="round")
    f.circle(top, 11 * s, fc="white", ec=color, lw=4.2 * s, z=z + 0.03)
    if banner and name is not None:
        size = size or 40 * s
        w, h = FK._text_w(f, name, size, "bold") + size * FK.TEXT_SCALE * 0.7, size * FK.TEXT_SCALE * 1.42
        x0 = top[0] + 4 * s if side > 0 else top[0] - 4 * s - w
        y0 = top[1] + 17 * s
        f.rect(x0, y0, w, h, fc=color, ec="white", lw=2.5 * s, z=z + 0.02, r=h * 0.16, layer="text")
        f.text(x0 + w / 2, y0 + h / 2 + size * 0.04, name, size=size, color="white", weight="bold", ha="center", halo=0, z=z + 0.05)
