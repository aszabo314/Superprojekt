"""contact sheet of PNGs: montage.py out.png cols cellw file1 file2 ..."""
import sys
from PIL import Image
out, cols, cw = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
ims = []
for p in sys.argv[4:]:
    im = Image.open(p).convert("RGB")
    im = im.resize((cw, int(im.height * cw / im.width)), Image.LANCZOS)
    ims.append(im)
rows = [ims[i:i + cols] for i in range(0, len(ims), cols)]
H = sum(max(i.height for i in r) for r in rows)
sheet = Image.new("RGB", (cw * cols, H), "white")
y = 0
for r in rows:
    for k, im in enumerate(r):
        sheet.paste(im, (k * cw, y))
    y += max(i.height for i in r)
sheet.save(out)
