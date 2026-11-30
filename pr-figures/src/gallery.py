"""Write out/index.html: a local gallery of every figure with its three variants."""
import os, glob, html
import meshio

# every ensemble and version of the rejected designs; the chosen set is the last entry of FINAL: (title, note, wide, folder, [(file, caption)])
NEW = [
    ("Rejected designs · eight meshes", "Symbolic screenshots of four alternatives that were tried and dropped, sized for print: fewer things in view, larger lettering. All show one staged ensemble: the four study scans plus four fabricated ones (see README).", False, "rejected", [
        ("rejected_a_pair_list", "list instead of matrix: one row per pair, 11 of 28 in view; each row ends in a go-to button"),
        ("rejected_a_pair_tree", "variant: one branch per mesh, 11 of 64 rows in view"),
        ("rejected_b_node_link_spring", "node-link diagram, force-directed layout; muted dashes = no overlap"),
        ("rejected_b_node_link_circle", "variant: the same graph on a circle"),
        ("rejected_c_transparency", "3D transparency: every scan half transparent in its colour; zoomed onto the crowded part"),
        ("rejected_d_depth_complexity", "3D depth complexity: hidden scans tint the front one, colours multiply"),
        ("rejected_d_depth_complexity_mixed", "variant: hidden scans as one averaged tint"),
        ("same_ensemble_matrix", "for comparison, not a rejected design: the same ensemble as the matrix"),
    ]),
    ("Graph, list and matrix · six meshes", "The four study scans plus two fabricated ones: 15 pairs, 11 overlapping. No 3D views for this size.", False, "rejected/six", [
        ("rejected_b_node_link_spring", "node-link diagram, force-directed layout; muted dashes = no overlap"),
        ("rejected_b_node_link_circle", "the same graph on a circle"),
        ("rejected_a_pair_list", "the list: all 15 rows"),
        ("same_ensemble_matrix", "the matrix"),
    ]),
    ("Graph, list and matrix · five meshes", "The four study scans plus one fabricated one: 10 pairs, 7 overlapping.", False, "rejected/five", [
        ("rejected_b_node_link_spring", "node-link diagram, force-directed layout; muted dashes = no overlap"),
        ("rejected_b_node_link_circle", "the same graph on a circle"),
        ("rejected_a_pair_list", "the list: all 10 rows"),
        ("same_ensemble_matrix", "the matrix"),
    ]),
    ("Rejected designs · four meshes, the real data", "The same designs on the four study scans exactly as they are: six pairs, two of them without overlap, at most three scans over one spot.", False, "rejected/four_real", [
        ("rejected_a_pair_list", "list instead of matrix"),
        ("rejected_b_node_link", "node-link diagram; muted dashes = no overlap"),
        ("rejected_c_transparency", "3D transparency"),
        ("rejected_d_depth_complexity", "3D depth complexity"),
        ("same_ensemble_matrix", "for comparison: the matrix"),
    ]),
    ("Rejected designs · four meshes, staged overlap", "Four meshes in the real colours, but meshes 2 to 4 enlarged and pushed together until all four meet in the middle. Every pair overlaps, so nothing is muted.", False, "rejected/four_staged", [
        ("rejected_a_pair_list", "list instead of matrix"),
        ("rejected_b_node_link", "node-link diagram"),
        ("rejected_c_transparency", "3D transparency"),
        ("rejected_d_depth_complexity", "3D depth complexity"),
        ("same_ensemble_matrix", "for comparison: the matrix"),
    ]),
]
# under decision, shown first: (title, note, wide, folder, [(file, caption)])
OPEN = []
# the names three finals carry in the paper's folder: shown when the pipeline's own file has been renamed to them
ALIAS = {"fig1_mesh_ensemble": "mesh_ensemble", "fig3_registration_matrix": "registration_matrix", "fig7_workflow_overlap_stop": "workflow_overlap_stop",
         "fig5_pin": "pin", "fig6_a_full_spectrum": "histogram_full_spectrum", "fig6_b_brushed": "histogram_brushed"}
# round 5: the chosen variants after the latest adjustments, in reading order
FINAL = [
    ("Teaser · the chosen one", "Matrix and histogram in the same floating card, the pin in a round window, the pair view behind all three. In the matrix no mesh is singled out; the heads of the selected pair are blue.", True, [
        ("teaser_D_pin_first", "matrix, pin, own colours | error map, histogram"),
    ]),
    ("Teaser · the three straightened variants (superseded)", "Raw data, isolated overlap, false colour, pin, histogram; matrix first. Kept as they were, with the gold box around mesh 1 in the matrix.", True, [
        ("teaser_A_straightened", "A · straightened: upright cuts, rectangular cards, one frame; terrain full-bleed behind the cards"),
        ("teaser_B_slanted", "B · slanted throughout: every cut leans the same way; matrix and histogram in the end caps, pin in a slanted window"),
        ("teaser_C_tiles", "C · tiles: five boxes of one height, nothing overlapping but the matrix"),
    ]),
    ("Figure 1 · Mesh ensemble", "Shared top-down view (from the south-south-east, 65 degrees above the horizon), the same in Figures 3 and 4.", False, [
        ("fig1_mesh_ensemble", "all four scans on the terrain block"),
    ]),
    ("Figure 3 · Registration matrix", "Same view as Figure 1; the clicked pair's overlap highlighted. No mesh is singled out; the heads of the selected pair are blue. No cell legend.", False, [
        ("fig3_registration_matrix", "matrix + overview"),
    ]),
    ("Figure 4 · Deviation on the isolated overlap", "Same view again, no mesh-name labels; the colour bar reads error (mm). Mesh 1's scan gap is closed with a stand-in (see README).", True, [
        ("fig4_deviation", "false-colour deviation"),
        ("fig4_wide_texture_deviation", "two-part, full width: the mesh's own colours | false-colour deviation"),
        ("focus_textured", "the wide figure's left part alone, without pins"),
        ("focus_overlay", "its right part alone, with the scale and the pins"),
        ("focus_overlay_no_pins", "the same without pins"),
    ]),
    ("Figure 5 · Pin, illustrative", "A vertical exploded view, drawn as if the data lay like this: mesh 4's slab straight below mesh 1's, the pin through both, the lower slab turned about the pin so the correspondence runs off at an angle.", False, [
        ("fig5_pin", "46 cm apart, lower slab turned 190 degrees"),
    ]),
    ("Figure 6 · Histogram: full spectrum and brushed", "Staged for print: axis cropped so zero sits near the middle, a wide neutral zone in the scale, deviations amplified. No mesh-name labels.", True, [
        ("fig6_stacked", "above / below"),
        ("fig6_side_by_side", "next to each other (pin above its histogram)"),
        ("fig6_a_full_spectrum", "state a alone: no brush, deviation map on the pin"),
        ("fig6_b_brushed", "state b alone: brush active, the map filtered to the band"),
    ]),
    ("Figure 7 · Workflow", "The pictogram flowchart: the overlap as its own stop, the result as one registered model plus its accuracy statement.", True, [
        ("fig7_workflow_overlap_stop", "overview, mesh pair, overlap, pin, correspondence, accuracy, decision, result"),
    ]),
    ("Rejected designs · the chosen set", "All five on six meshes (the four study scans plus two fabricated ones), with the same overlap selected in every image: meshes 2 and 4. Files are in out/final/rejected.", False, [
        ("rejected/rejected_a_pair_list", "list instead of matrix; the selected pair is one row of 15"),
        ("rejected/rejected_b_node_link_circle", "node-link diagram; the selected pair is the blue edge"),
        ("rejected/same_ensemble_matrix", "for comparison: the matrix; the selected pair is the blue cell, its two heads are blue too"),
        ("rejected/rejected_c_transparency", "3D transparency, every scan in its own photo instead of an identity colour; the selected overlap is outlined in blue"),
        ("rejected/rejected_d_depth_complexity", "3D depth complexity; the selected overlap is outlined in blue"),
    ]),
]
EARLIER = {
    "teaser": ("Teaser · first options", "Option 1 (slices) was chosen; the three straightened variants and round 8 both start from it."),
    "fig1": ("Figure 1 · earlier variants", "1a: all four study scans in place on a simplified terrain block. 1b: the real scans lifted off the terrain they cover. 1c: Victoria Crater at three scales."),
    "fig3": ("Figure 3 · earlier variants", "The matrix as in the app beside the mesh overview with pins; fig3c is the final as it was with pins, fig3d two other colourings without them, fig3e two other sizes of the matrix."),
    "fig4": ("Figure 4 · earlier variants", "Overlap solid, everything else ghost; 4b/4c carry the false-colour deviation. These still show the real gap in mesh 1."),
    "fig5": ("Figure 5 · earlier variants", "Both meshes at their true positions: cutaway, plain stack and see-through at the wider framing (labelled), and the stacked close-up (5e) that the teaser's pin follows. 5x: the earlier illustrative versions with the lower slab moved aside (superseded)."),
    "fig7": ("Figure 7 · first variants", "A rendered thumbnails, B flat pictograms (chosen; superseded by the version above), C one example run unrolled into two rows; these three have no overlap stop and still mark every pin in the result. Also the alternative with pair selection and overlap merged in one box."),
    "rejected/round1": ("Rejected designs · first round", "The same images with everything in view and small lettering: all 28 list rows, the whole ensemble in the 3D views."),
    "rejected/lists_with_numbers/*": ("Rejected designs · lists that end in a number", "The lists before the go-to button replaced the overlap area in the last column; one per ensemble."),
    "teaser_round8": ("Teaser · round 8 suggestions", "Where the pin's window goes so that the error map sits next to the histogram. D was chosen (above, with the changed matrix); D2 has the cut slanted, E the pin last, F the pin on the cut."),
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


def card(r, b, cap=None, img=None):
    img = img or r
    links = "".join(f"<a href='{r}{suf}'>{lab}</a>" for suf, lab in ((".png", "full"), ("_notext.png", "no text"), ("_textonly.png", "text only"), ("_textonly.pdf", "text only (PDF)"))
                    if os.path.exists(os.path.join(meshio.OUT, r + suf)))
    return (f"<div class='card'><a href='{img}.png'><img loading='lazy' src='{img}.png' alt='{b}'></a><div class='name'>{os.path.basename(img)}</div>"
            + (f"<div class='cap'>{html.escape(cap)}</div>" if cap else "") + f"<div class='links'>{links}</div></div>")


parts = [f"<!doctype html><meta charset='utf-8'><title>ScanPin PR figures</title><style>{css}</style><main>",
         "<h1>ScanPin PR figures · adjusted winners</h1><p>Each card is one figure. Links open the complete figure, the illustration without text, and the labels alone (transparent PNG and vector PDF). Files are in <code>out/final/</code>.</p>"]
for t, sub, wide, d, items in OPEN:
    parts.append(f"<h2>{html.escape(t)}</h2><p>{html.escape(sub)}</p><div class='grid{' wide' if wide else ''}'>")
    parts += [card(f"{d}/{b}", b, cap) for b, cap in items if os.path.exists(os.path.join(meshio.OUT, d, b + ".png"))]
    parts.append("</div>")
for t, sub, wide, items in FINAL:
    parts.append(f"<h2>{html.escape(t)}</h2><p>{html.escape(sub)}</p><div class='grid{' wide' if wide else ''}'>")
    for b, cap in items:
        if os.path.exists(os.path.join(meshio.OUT, "final", b + ".png")):
            parts.append(card(f"final/{b}", b, cap))
        elif os.path.exists(os.path.join(meshio.OUT, "final", ALIAS.get(b, "-") + ".png")):
            parts.append(card(f"final/{b}", b, cap, img=f"final/{ALIAS[b]}"))
    parts.append("</div>")
parts.append("<h1 class='sep'>Rejected designs · every ensemble</h1><p>What the chosen set above was picked from, unchanged and without a selected overlap.</p>")
for t, sub, wide, d, items in NEW:
    parts.append(f"<h2>{html.escape(t)}</h2><p>{html.escape(sub)}</p><div class='grid{' wide' if wide else ''}'>")
    parts += [card(f"{d}/{b}", b, cap) for b, cap in items if os.path.exists(os.path.join(meshio.OUT, d, b + ".png"))]
    parts.append("</div>")
parts.append("<h1 class='sep'>Earlier rounds</h1><p>Everything shown before the winners were picked, unchanged.</p>")
for d, (t, sub) in EARLIER.items():
    parts.append(f"<h2>{html.escape(t)}</h2><p>{html.escape(sub)}</p><div class='grid{' wide' if d.startswith('teaser') else ''}'>")
    for p in sorted(glob.glob(os.path.join(meshio.OUT, d, "*.png"))):
        b = os.path.basename(p)[:-4]
        if b.endswith("_notext") or b.endswith("_textonly"):
            continue
        parts.append(card(os.path.relpath(p, meshio.OUT)[:-4], b, os.path.basename(os.path.dirname(p)) if "*" in d else None))
    parts.append("</div>")
parts.append("</main>")
open(os.path.join(meshio.OUT, "index.html"), "w").write("\n".join(parts))
print("wrote", os.path.join(meshio.OUT, "index.html"))
