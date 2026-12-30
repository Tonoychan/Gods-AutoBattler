"""Re-cut a Gemini sheet whose weapon (or cape) crosses into a neighbouring cell. Every cell is cut `pad` px wider on
both sides, and only the connected pieces whose centre lies in the cell are kept (body, what it holds, a tip poking
out behind the head), so a neighbour's hair or shield edge reaching into the wider window is dropped. Writes a sheet with the same grid and wider cells,
ready for smooth_hero.py.

  ~/tools/rife-venv/Scripts/python tools/art/recut_sheet.py in.png out.png --cols 4 --rows 2 --pad 120

shortcut: a piece is given to the cell its centre lies in, so a weapon far out in the next cell goes to the wrong
frame: check the result; pieces under 300 px are dropped as noise."""
import argparse
from collections import deque
from PIL import Image


def is_bg(p):
    r, g, b = p[:3]
    return g > 150 and r < 140 and b < 140 and g > r + 40 and g > b + 40


def main():
    a = argparse.ArgumentParser()
    a.add_argument("src"); a.add_argument("dst")
    a.add_argument("--cols", type=int, default=4); a.add_argument("--rows", type=int, default=2)
    a.add_argument("--pad", type=int, default=120)
    o = a.parse_args()
    im = Image.open(o.src).convert("RGB")
    cw, ch, pad = im.width // o.cols, im.height // o.rows, o.pad
    out = Image.new("RGB", (o.cols * (cw + 2 * pad), o.rows * ch), (0, 255, 0))
    for r in range(o.rows):
        for c in range(o.cols):
            x0 = max(0, c * cw - pad); x1 = min(im.width, (c + 1) * cw + pad)
            win = im.crop((x0, r * ch, x1, (r + 1) * ch)); w, h = win.size; px = win.load()
            fg = [[not is_bg(px[x, y]) for x in range(w)] for y in range(h)]
            seen = [[False] * w for _ in range(h)]; keep = []
            for y in range(h):
                for x in range(w):
                    if not fg[y][x] or seen[y][x]: continue
                    q = deque([(x, y)]); seen[y][x] = True; pts = []
                    while q:
                        cx, cy = q.popleft(); pts.append((cx, cy))
                        for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                            if 0 <= nx < w and 0 <= ny < h and fg[ny][nx] and not seen[ny][nx]:
                                seen[ny][nx] = True; q.append((nx, ny))
                    mid = x0 + sum(p[0] for p in pts) / len(pts)
                    # every piece centred in this cell (a weapon tip poking out behind the head is its own blob)
                    if c * cw <= mid < (c + 1) * cw and len(pts) >= 300: keep += pts
            cell = Image.new("RGB", (cw + 2 * pad, ch), (0, 255, 0)); cp = cell.load()
            off = pad - (c * cw - x0)          # keeps the figure where it was in its own cell
            for x, y in keep: cp[x + off, y] = px[x, y]
            out.paste(cell, (c * (cw + 2 * pad), r * ch))
    out.save(o.dst)


if __name__ == "__main__":
    main()
