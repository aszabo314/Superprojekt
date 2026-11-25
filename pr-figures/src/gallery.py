"""Write out/index.html: a local gallery of every figure with its three variants."""
import os, glob, html
import meshio

# round 5: the chosen variants after the latest adjustments, in reading order
FINAL = [
    ("Teaser · three ways to make the chosen strip consistent", "Raw data, isolated overlap, false colour, pin, histogram; matrix first. The pin is the stacked view; the histogram is cropped with the print scale, and the false-colour band uses that same scale.", True, [
        ("teaser_A_straightened", "A · straightened: upright cuts, rectangular cards, one frame; terrain full-bleed behind the cards"),
        ("teaser_B_slanted", "B · slanted throughout: every cut leans the same way; matrix and histogram in the end caps, pin in a slanted window"),
        ("teaser_C_tiles", "C · tiles: five boxes of one height, nothing overlapping but the matrix"),
    ]),
    ("Figure 1 · Mesh ensemble", "Shared top-down view (from the south-south-east, 65 degrees above the horizon), the same in Figures 3 and 4.", False, [
        ("fig1_mesh_ensemble", "all four scans on the terrain block"),
    ]),
    ("Figure 3 · Registration matrix", "Same view as Figure 1; the clicked pair's overlap highlighted.", False, [
        ("fig3_registration_matrix", "matrix + overview"),
    ]),
    ("Figure 4 · Deviation on the isolated overlap", "Same view again, no mesh-name labels. Mesh 1's scan gap is closed with a stand-in (see README).", True, [
        ("fig4_deviation", "false-colour deviation"),
        ("fig4_wide_texture_deviation", "two-part, full width: the mesh's own colours | false-colour deviation"),
    ]),
    ("Figure 5 · Pin, illustrative", "A vertical exploded view, drawn as if the data lay like this: mesh 4's slab straight below mesh 1's, the pin through both, the lower slab turned about the pin so the correspondence runs off at an angle.", False, [
        ("fig5_pin", "46 cm apart, lower slab turned 190 degrees"),
    ]),
    ("Figure 6 · Histogram: full spectrum and brushed", "Staged for print: axis cropped so zero sits near the middle, a wide neutral zone in the scale, deviations amplified. No mesh-name labels.", True, [
        ("fig6_stacked", "above / below"),
        ("fig6_side_by_side", "next to each other (pin above its histogram)"),
        ("fig6_a_full_spectrum", "state a alone: no brush, deviation map on the pin"),
        ("fig6_b_brushed", "state b alone: brush active"),
    ]),
]
EARLIER = {
    "teaser": ("Teaser · first options", "Option 1 (slices) was chosen and is superseded by the three variants above."),
    "fig1": ("Figure 1 · earlier variants", "1a: all four study scans in place on a simplified terrain block. 1b: the real scans lifted off the terrain they cover. 1c: Victoria Crater at three scales."),
    "fig3": ("Figure 3 · earlier variants", "The matrix as in the app beside the mesh overview with pins."),
    "fig4": ("Figure 4 · earlier variants", "Overlap solid, everything else ghost; 4b/4c carry the false-colour deviation. These still show the real gap in mesh 1."),
    "fig5": ("Figure 5 · earlier variants", "Both meshes at their true positions: cutaway, plain stack and see-through at the wider framing (labelled), and the stacked close-up (5e) that the teaser's pin follows. 5x: the earlier illustrative versions with the lower slab moved aside (superseded)."),
    "fig6": ("Figure 6 · earlier variants", "Histogram with an active brush next to the brushed pin (negative / positive band)."),
}
css = """
body{font-family:Inter,'Helvetica Neue',Arial,sans-serif;margin:0;background:#f4f6f8;color:#0f172a}
main{max-width:1500px;margin:0 auto;padding:28px 24px 80px}
h1{font-size:26px;margin:0 0 4px} h2{font-size:20px;margin:44px 0 4px}
h1.sep{margin-top:72px;padding-top:28px;border-top:2px solid #cbd5e1;font-size:22px;color:#475569}
p{margin:0 0 14px;color:#475569;max-width:900px;line-height:1.45}
.grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(440px,1fr));gap:16px}
.card{background:#fff;border:1px solid #d5dce6;border-radius:8px;padding:12px}
.card img{width:100%;height:auto;display:block;border-radius:4px}
.name{font-weight:600;font-size:14px;margin:10px 0 2px;word-break:break-all}
.cap{font-size:13px;color:#475569;margin:0 0 6px}
.links a{font-size:13px;margin-right:12px;color:#1a56db;text-decoration:none}
.links a:hover{text-decoration:underline}
.wide{grid-template-columns:1fr}
"""


def card(r, b, cap=None):
    links = "".join(f"<a href='{r}{suf}'>{lab}</a>" for suf, lab in ((".png", "full"), ("_notext.png", "no text"), ("_textonly.png", "text only"), ("_textonly.pdf", "text only (PDF)"))
                    if os.path.exists(os.path.join(meshio.OUT, r + suf)))
    return (f"<div class='card'><a href='{r}.png'><img loading='lazy' src='{r}.png' alt='{b}'></a><div class='name'>{b}</div>"
            + (f"<div class='cap'>{html.escape(cap)}</div>" if cap else "") + f"<div class='links'>{links}</div></div>")


parts = [f"<!doctype html><meta charset='utf-8'><title>ScanPin PR figures</title><style>{css}</style><main>",
         "<h1>ScanPin PR figures · adjusted winners</h1><p>Each card is one figure. Links open the complete figure, the illustration without text, and the labels alone (transparent PNG and vector PDF). Files are in <code>out/final/</code>.</p>"]
for t, sub, wide, items in FINAL:
    parts.append(f"<h2>{html.escape(t)}</h2><p>{html.escape(sub)}</p><div class='grid{' wide' if wide else ''}'>")
    for b, cap in items:
        if os.path.exists(os.path.join(meshio.OUT, "final", b + ".png")):
            parts.append(card(f"final/{b}", b, cap))
    parts.append("</div>")
parts.append("<h1 class='sep'>Earlier rounds</h1><p>Everything shown before the winners were picked, unchanged.</p>")
for d, (t, sub) in EARLIER.items():
    parts.append(f"<h2>{html.escape(t)}</h2><p>{html.escape(sub)}</p><div class='grid{' wide' if d == 'teaser' else ''}'>")
    for p in sorted(glob.glob(os.path.join(meshio.OUT, d, "*.png"))):
        b = os.path.basename(p)[:-4]
        if b.endswith("_notext") or b.endswith("_textonly"):
            continue
        parts.append(card(f"{d}/{b}", b))
    parts.append("</div>")
parts.append("</main>")
open(os.path.join(meshio.OUT, "index.html"), "w").write("\n".join(parts))
print("wrote", os.path.join(meshio.OUT, "index.html"))
