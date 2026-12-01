"""Render a shot file.

    python shoot.py shots/NAME.py --still 0 2.5 8      single frames at those seconds (full quality)
    python shoot.py shots/NAME.py --draft              half size, no supersampling: the motion check
    python shoot.py shots/NAME.py                      the final frames and the .mp4

  --draft          half size, ss 1 (about 8 times faster); writes NAME_draft.mp4
  --still T [T..]  only render these times, to out/NAME/stills
  --frames A B     only frames A..B-1 (no encode)
  --workers N      processes (default: what memory allows)
  --size W H       override the final size;  --ss N  override supersampling;  --fps F  override the frame rate
  --prores         also write a ProRes 422 HQ .mov for editing
  --force          re-render frames that already exist
  --sheet          only (re)build the contact sheet from the frames on disk

Run it with the pr-figures interpreter: ..\\pr-figures\\.venv\\Scripts\\python.exe
"""
import argparse, os, sys, time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import shotkit as K


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("shot")
    ap.add_argument("--still", nargs="+", type=float)
    ap.add_argument("--draft", action="store_true")
    ap.add_argument("--frames", nargs=2, type=int)
    ap.add_argument("--workers", type=int)
    ap.add_argument("--size", nargs=2, type=int)
    ap.add_argument("--ss", type=int)
    ap.add_argument("--fps", type=float)
    ap.add_argument("--prores", action="store_true")
    ap.add_argument("--force", action="store_true")
    ap.add_argument("--sheet", action="store_true")
    a = ap.parse_args()
    t0 = time.time()
    size = tuple(a.size) if a.size else None
    if a.still is not None:
        K.stills(a.shot, a.still, draft=a.draft, size=size, ss=a.ss)
    else:
        mod = K.load_shot(a.shot)
        fdir = os.path.join(K.OUT, mod.NAME, "frames" + ("_draft" if a.draft else ""))
        if not a.sheet:
            out = K.render(a.shot, draft=a.draft, size=size, ss=a.ss, workers=a.workers, frames=tuple(a.frames) if a.frames else None,
                           force=a.force, fps=a.fps)
            if a.prores and not a.frames:
                K.encode_video(fdir, os.path.splitext(out)[0], a.fps or mod.FPS, codec="prores")
        sheet = K.contact_sheet(fdir, os.path.join(K.OUT, mod.NAME, mod.NAME + ("_draft" if a.draft else "") + "_sheet.png"))
        if sheet:
            print("sheet", sheet)
    print(f"{time.time() - t0:.0f} s")


if __name__ == "__main__":
    main()
