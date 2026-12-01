"""Vector re-creation of the app's pair matrix, following
wwwroot/style.css and GuiRail.fs. `u` = figure pixels per CSS pixel."""
import numpy as np
import figkit as FK
from scene import GOLD_DARK, GOLD_PALE, ACCENT

SLATE = "#94a3b8"
SEL_PALE = "#e8effc"
REG, POS, IMP = "reg", "pos", "imp"


def panel(f, x, y, w, h, title, u, z=2, size=10):
    """.home-nav chrome: 2px slate frame, pale head with an uppercase sublabel. returns body origin"""
    hh = 18 * u
    f.rect(x, y, w, h, fc="white", ec=SLATE, lw=2 * u, z=z, r=4 * u)
    f.rect(x + u, y + u, w - 2 * u, hh, fc="#f8fafc", ec="none", lw=0, z=z + 0.1)
    f.line([(x + u, y + hh + u), (x + w - u, y + hh + u)], color="#e6eaf0", lw=1 * u, z=z + 0.2, cap="butt")
    f.text(x + 8 * u, y + hh / 2 + 1.2 * u, title.upper(), size=size * u, color="#64748b", weight="medium", z=z + 0.3, halo=0)
    return x + 6 * u, y + hh + 6 * u


def matrix_size(n, u):
    return (36 + 3 + n * 22 + (n - 1) * 3 + 4) * u, (22 + 3 + n * 22 + (n - 1) * 3 + 8) * u


def matrix(f, x, y, u, colors, states, root=0, sel=None, quality=None, hover=None, z=3, sel_heads=False):
    """the pair matrix. states[(i,j)] for i<j in {REG,POS,IMP}; quality[(i,j)] in 0..1.
    root: the mesh whose two heads sit in a gold box (None: no mesh is singled out).
    sel_heads: the heads of the selected cell's row and column carry the selection blue.
    returns dict of cell rects {(i,j): (x,y,w,h)} for callouts"""
    n = len(colors)
    c, g, hw = 22 * u, 3 * u, 36 * u
    quality = quality or {}
    rects = {}

    def head(hx, hy, w, i, col):
        if i == root:
            f.rect(hx, hy, w, c, fc=GOLD_PALE, ec=GOLD_DARK, lw=1 * u, z=z, r=3 * u)
        elif sel_heads and sel is not None and i == sel[1 if col else 0]:
            e = u if col else 0                   # a column head is only as wide as its swatch and number
            f.rect(hx - e, hy, w + 2 * e, c, fc=SEL_PALE, ec=ACCENT, lw=2 * u, z=z, r=3 * u)
        sw = 8 * u
        if col:                                   # column head: swatch + number centred in the cell width
            tot = sw + 2 * u + 8 * u
            sx = hx + (w - tot) / 2
        else:
            sx = hx + 4 * u
        f.rect(sx, hy + (c - sw) / 2, sw, sw, fc=colors[i], ec="none", lw=0, z=z + 0.1, r=2 * u)
        f.text(sx + sw + (2 if col else 3) * u, hy + c / 2 + 0.6 * u, str(i + 1), size=10.5 * u, color="#334155", weight="semibold", z=z + 0.2, halo=0)

    x0, y0 = x + hw + g, y + c + g
    for j in range(n):
        head(x0 + j * (c + g), y, c, j, True)
    for i in range(n):
        cy = y0 + i * (c + g)
        head(x, cy, hw, i, False)
        for j in range(n):
            cx = x0 + j * (c + g)
            if j < i:
                continue
            if j == i:
                f.rect(cx, cy, c, c, fc="#f4f6f8", ec="#cbd5e1", lw=1 * u, z=z, r=3 * u, ls=(0, (3, 2.5)))
                f.line([(cx + 0.14 * c, cy + 0.86 * c), (cx + 0.86 * c, cy + 0.14 * c)], color="#cbd5e1", lw=1.8 * u, z=z + 0.1, cap="butt")
                continue
            st = states[(i, j)]
            rects[(i, j)] = (cx, cy, c, c)
            if st == IMP:
                f.rect(cx, cy, c, c, fc="#eef1f4", ec="none", lw=0, z=z, r=3 * u)
            elif st == POS:
                f.rect(cx + 0.75 * u, cy + 0.75 * u, c - 1.5 * u, c - 1.5 * u, fc="white", ec=SLATE, lw=1.5 * u, z=z, r=3 * u)
            elif st == REG:
                q = quality.get((i, j), 0.7)
                a = 0.30 + 0.65 * q
                fc = tuple(1 - a * (1 - v) for v in (15 / 255, 23 / 255, 42 / 255))
                f.rect(cx + 0.5 * u, cy + 0.5 * u, c - u, c - u, fc=fc, ec="#0f172a", lw=1 * u, z=z, r=3 * u)
            if hover == (i, j):
                f.rect(cx + u, cy + u, c - 2 * u, c - 2 * u, fc="none", ec="#60a5fa", lw=2 * u, z=z + 0.5, r=3 * u)
            if sel == (i, j):
                f.rect(cx - 1 * u, cy - 1 * u, c + 2 * u, c + 2 * u, fc="none", ec=ACCENT, lw=4 * u, z=z + 0.4, r=4 * u, alpha=0.35)
                f.rect(cx + u, cy + u, c - 2 * u, c - 2 * u, fc="none", ec=ACCENT, lw=2 * u, z=z + 0.5, r=3 * u)
    return rects


def cursor(f, x, y, s, z=30):
    """arrow pointer with its tip at (x, y)"""
    pts = np.array([(0, 0), (0, 16.5), (4.3, 12.6), (7.3, 19.4), (10.1, 18.2), (7.2, 11.5), (12.6, 11.5)]) * s / 19.4
    f.poly(pts + (x + 2.5 * s / 19.4, y + 3.5 * s / 19.4), fc="#0f172a", ec="none", z=z - 0.1, alpha=0.18)
    f.poly(pts + (x, y), fc="white", ec="#0f172a", lw=max(1.6, s * 0.055), z=z, join="miter")
