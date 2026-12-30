"""RIFE touch-up for a whole hero: reads Assets/SpriteSheets/Production/<folder>/ (its sheets and import.txt), adds an
AI in-between after every pose the clip uses, and writes the next version folder (<Hero>_v<n+1>) with the new sheets
and an import.txt that keeps every clip's length and key frames (Strike, Cast, Fire, holds, loop start). The old
folder is left as it is: delete the new one and reimport to go back.

  ~/tools/rife-venv/Scripts/python tools/art/smooth_hero.py Zeus Hanuman_v2 ...   # folder names under Production
(the venv only adds Pillow: python -m venv ~/tools/rife-venv; ~/tools/rife-venv/Scripts/python -m pip install pillow)
  ... --dry                                                   # only print the plan

Rules: clips play at twice the fps; a pose keeps its old time (held poses stay held), the in-between takes one tick
of it. A gap whose two poses differ a lot (fast weapon swings, falls) stays a snap: RIFE smears those. Animations with
mode = pingpong, or a sheet the clip can't be planned for, are copied as they were."""
import argparse, os, re, shutil, subprocess, sys, tempfile
from collections import deque
from PIL import Image

HOME = os.path.expanduser("~")
FFMPEG = os.path.join(os.environ.get("LOCALAPPDATA", ""), "Microsoft", "WinGet", "Packages",
                      "Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe", "ffmpeg-9.1-full_build", "bin", "ffmpeg.exe")
RIFE = os.path.join(HOME, "tools", "rife-ncnn-vulkan", "rife-ncnn-vulkan.exe")
ROOT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "SpriteSheets", "Production")

# the importer's defaults (ProductionSpriteImporter.DefaultSpecs): fps, rows, rest, loopFrom, holds, events
DEFAULTS = {
    "Idle": (8, 2, 1, 0, "", ""), "Walk": (10, 2, 1, 0, "", ""), "Run": (14, 2, 1, 0, "", ""),
    "Attack": (14, 2, 1, 0, "5:2,8:2", "Strike:5"),
    "RangedAttack": (12, 2, 1, 0, "3:2,4:2,5:3", "ChargeStart:2,Fire:4,EndBeam:7"),
    "Cast": (12, 2, 1, 0, "5:3", "Cast:5"), "Hit": (12, 1, 4, 0, "", ""), "Dodge": (12, 1, 4, 0, "2:2", ""),
    "Stunned": (8, 2, 1, 0, "", ""), "Death": (10, 2, 1, 0, "8:2", ""), "Victory": (10, 2, 1, 5, "", ""),
}
LOOPS = {"Idle", "Walk", "Run", "Stunned"}
TIMING = {"frames", "fps", "holds", "rest", "loopfrom", "rows", "cols", "source"}
SNAP_CHANGE = 0.35   # more silhouette change than this: too far for a clean in-between (Idle 0.01-0.14, swings 0.2-0.66)


def run(*cmd):
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0: sys.exit(f"failed: {' '.join(cmd)}\n{r.stderr[-1500:]}")
    return r


def size(path):
    r = subprocess.run([FFMPEG, "-hide_banner", "-i", path], capture_output=True, text=True)
    m = re.search(r"(\d{2,5})x(\d{2,5})", r.stderr)
    return int(m.group(1)), int(m.group(2))


def frame_list(text):
    out = []
    for part in filter(None, (p.strip() for p in text.split(","))):
        a, _, b = part.partition("-")
        out += list(range(int(a), int(b or a) + 1))
    return out


def pairs(text):
    return {int(k): int(v) for k, v in (p.split(":") for p in filter(None, (q.strip() for q in text.split(","))))}


class Clip:
    def __init__(self, anim):
        fps, rows, rest, loop_from, holds, events = DEFAULTS[anim]
        self.anim, self.fps, self.rows, self.cols, self.rest, self.loop_from = anim, fps, rows, 4, rest, loop_from
        self.holds = pairs(holds)
        self.events = {k: int(v) for k, v in (e.split(":") for e in events.split(",") if e)}
        self.frames, self.source, self.pingpong, self.keep, self.set = None, None, False, [], set()
        self.file = None   # the sheet's own name when it isn't the animation's (beasts: Cast.file = Skill)


def read_import(path):
    clips, other = {}, []
    if not os.path.exists(path): return clips, other
    lines = [raw.rstrip("\n") for raw in open(path, encoding="utf-8")]
    # first pass: which sheet names belong to which clip (beasts: Hit.file = Stagger, then Stagger.holds = ...)
    alias = {}
    for raw in lines:
        line = raw.split("#")[0].strip()
        key, _, val = line.partition("=")
        anim, _, k = key.strip().partition(".")
        if anim in DEFAULTS and k.strip().lower() == "file": alias[val.strip()] = anim
    for raw in lines:
        line = raw.strip()
        if not line or line.startswith("#"): other.append(raw); continue
        key, _, val = line.split("#")[0].partition("=")   # a comment may follow the value
        anim, _, k = key.strip().partition(".")
        anim, k, val = alias.get(anim, anim), k.strip(), val.strip()
        if anim not in DEFAULTS: other.append(raw); continue
        c = clips.setdefault(anim, Clip(anim))
        kl = k.lower()
        c.set.add(k)
        if kl == "frames": c.frames = frame_list(val)
        elif kl == "fps": c.fps = float(val)
        elif kl == "holds": c.holds = pairs(val)
        elif kl == "rest": c.rest = int(val)
        elif kl == "loopfrom": c.loop_from = int(val)
        elif kl == "rows": c.rows = int(val)
        elif kl == "cols": c.cols = int(val)
        elif kl == "source": c.source = val
        elif kl == "file": c.file = val
        elif kl == "mode": c.pingpong = val.lower() == "pingpong"; c.keep.append(f"{anim}.{k} = {val}")
        elif re.fullmatch(r"-?\d+", val) and kl not in ("scale",): c.events[k] = int(val)
        else: c.keep.append(f"{anim}.{k} = {val}")   # scale, anchor, firePoint, flip ...
    return clips, other


def _avg(a, b, mode):
    fc = (f"[0]format=rgba,colorkey=0x00FF00:0.35:0.05,alphaextract[a];[1]format=rgba,colorkey=0x00FF00:0.35:0.05,alphaextract[b];"
          f"[a][b]blend=all_mode={mode},signalstats,metadata=mode=print")
    r = subprocess.run([FFMPEG, "-hide_banner", "-i", a, "-i", b, "-filter_complex", fc, "-f", "null", "-"],
                       capture_output=True, text=True)
    return float(re.findall(r"YAVG=([\d.]+)", r.stderr)[-1])


def change(a, b):
    """How much of the two silhouettes differs (0 = same outline, 1 = no overlap)."""
    return _avg(a, b, "difference") / max(_avg(a, b, "lighten"), 1e-6)


SLIVER = 0.015   # a part touching the cell edge is dropped only if smaller than this share of the figure
ACTION_SNAP = 0.18   # Attack / Cast / RangedAttack: weapons move far, RIFE ghosts them sooner (user, 2026-12-29)
BG = (0, 255, 0)   # the key colour of the sheet being smoothed (set per folder: green, or magenta for some beasts)


def clean_edges(path, e):
    """Erase pieces of a NEIGHBOUR's pose that reach into this cell (a weapon tip across the border): any part of the
    picture touching the cell's left or right edge that isn't joined to the biggest figure becomes green again.
    The importer cuts frames along the outline and drops them; RIFE would draw them into its in-betweens."""
    im = Image.open(path).convert("RGB")
    W, H = im.size
    s = 2   # label on a half-size grid: fast enough, joins the same parts
    w, h = W // s, H // s
    small = im.resize((w, h), Image.NEAREST).load()
    fg = bytearray(w * h)
    for y in range(h):
        for x in range(w):
            r, g, b = small[x, y]
            is_bg = (g > r + 60 and g > b + 60) if BG == (0, 255, 0) else (r > g + 60 and b > g + 60)
            fg[y * w + x] = 0 if is_bg else 1
    label = [0] * (w * h)
    sizes, edge = [0], [False]
    for i in range(w * h):
        if not fg[i] or label[i]: continue
        n = len(sizes); sizes.append(0); edge.append(False)
        q = deque([i]); label[i] = n
        while q:
            j = q.popleft(); sizes[n] += 1
            x, y = j % w, j // w
            if x <= e // s + 1 or x >= w - e // s - 2: edge[n] = True
            for k in (j - 1 if x > 0 else -1, j + 1 if x < w - 1 else -1, j - w, j + w):
                if 0 <= k < w * h and fg[k] and not label[k]:
                    label[k] = n; q.append(k)
    if len(sizes) <= 2: return
    big = max(range(1, len(sizes)), key=lambda n: sizes[n])
    # only slivers: a weapon dropped on the ground or a spell piece is a real part of this pose (user, 2026-12-29)
    drop = {n for n in range(1, len(sizes)) if n != big and edge[n] and sizes[n] < sizes[big] * SLIVER}
    if not drop: return
    px = im.load()
    for y in range(H):
        for x in range(W):
            if label[min(y // s, h - 1) * w + min(x // s, w - 1)] in drop: px[x, y] = BG
    im.save(path)


def wipe_star(src, dst):
    """The Gemini star sits in the sheet's bottom-right corner: erase only light, separate pieces lying wholly inside
    that corner. A pose that reaches into the corner (a lying Death) keeps its feet and weapon (user, 2026-12-29)."""
    im = Image.open(src).convert("RGB")
    W, H = im.size
    x0, y0 = int(W * 0.94), int(H * 0.885)
    px = im.load()
    def bg(p):
        r, g, b = p
        return (g > r + 60 and g > b + 60) if BG == (0, 255, 0) else (r > g + 60 and b > g + 60)
    seen = set()
    for sy in range(y0, H):
        for sx in range(x0, W):
            if (sx, sy) in seen or bg(px[sx, sy]): continue
            part, q, inside = [], deque([(sx, sy)]), True
            seen.add((sx, sy))
            while q:
                x, y = q.popleft(); part.append((x, y))
                for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                    if not (0 <= nx < W and 0 <= ny < H) or (nx, ny) in seen or bg(px[nx, ny]): continue
                    if nx < x0 or ny < y0: inside = False; continue   # joined to art outside the corner: a pose
                    seen.add((nx, ny)); q.append((nx, ny))
            if not inside: continue
            light = sum(1 for x, y in part if min(px[x, y]) > 150)
            if light >= len(part) * 0.5:
                for x, y in part: px[x, y] = BG
    im.save(dst)


def smooth(hero, folder, out_dir, dry, root=ROOT):
    global BG
    src_dir = os.path.join(root, folder)
    clips, other = read_import(os.path.join(src_dir, "import.txt"))
    magenta = any(l.replace(" ", "").lower() == "background=magenta" for l in other)
    BG = (255, 0, 255) if magenta else (0, 255, 0)
    hexbg = "0xFF00FF" if magenta else "0x00FF00"
    # RangedAttack with no sheet of its own is built from the Cast sheet (the importer does the same)
    if not os.path.exists(os.path.join(src_dir, f"{hero}_RangedAttack.png")) and os.path.exists(os.path.join(src_dir, f"{hero}_Cast.png")):
        r = clips.setdefault("RangedAttack", Clip("RangedAttack"))
        if r.source is None:
            r.source = "Cast"
            if "holds" not in r.set: r.holds = {4: 2, 5: 4, 6: 2}
            for k, v in {"ChargeStart": 3, "Fire": 5, "EndBeam": 7}.items():
                if k not in r.set: r.events[k] = v
    lines = list(other)
    report = []
    tmp = tempfile.mkdtemp(prefix="rife-")
    try:
        for anim in DEFAULTS:
            c = clips.get(anim) or Clip(anim)
            image = os.path.join(src_dir, f"{hero}_{c.file or c.source or anim}.png")
            if c.source and not c.file:
                src_clip = clips.get(c.source)
                if src_clip and src_clip.file: image = os.path.join(src_dir, f"{hero}_{src_clip.file}.png")
            if not os.path.exists(image): continue
            if c.source:   # the source's grid comes with it
                sc = clips.get(c.source) or Clip(c.source)
                c.rows, c.cols = sc.rows, sc.cols
                if c.rest == DEFAULTS[anim][2]: c.rest = sc.rest
            out_png = os.path.join(out_dir, f"{hero}_{c.file or anim}.png")   # keep the sheet's own name (beasts: Skill)
            if c.file: lines.append(f"{anim}.file = {c.file}")
            if c.pingpong:
                if not dry: shutil.copy(image, out_png)
                lines += [f"{anim}.cols = {c.cols}", f"{anim}.rows = {c.rows}", f"{anim}.fps = {c.fps:g}", f"{anim}.rest = {c.rest}"]
                if c.frames: lines.append(f"{anim}.frames = " + ",".join(map(str, c.frames)))
                if c.holds: lines.append(f"{anim}.holds = " + ",".join(f"{k}:{v}" for k, v in c.holds.items()))
                lines += [f"{anim}.{n} = {v}" for n, v in c.events.items()]
                lines += c.keep; report.append(f"{anim}: pingpong, copied"); continue
            w, h = size(image)
            cw, ch = w // c.cols, h // c.rows
            n = c.cols * c.rows
            clip = c.frames or list(range(1, n + 1))
            # entries: consecutive repeats of a pose become one entry with their ticks added
            entries = []   # [pose, ticks, [clip positions]]
            for pos, f in enumerate(clip, 1):
                t = c.holds.get(pos, 1)
                if entries and entries[-1][0] == f: entries[-1][1] += t; entries[-1][2].append(pos)
                else: entries.append([f, t, [pos]])
            # cut the poses this clip uses (RGB, edges trimmed, the corner star wiped)
            clean = os.path.join(tmp, f"{anim}_src.png")
            if not dry: wipe_star(image, clean)
            e = 6
            cut = {}
            for f in sorted({x[0] for x in entries}):
                r_, col = divmod(f - 1, c.cols)
                p = os.path.join(tmp, f"{anim}_p{f}.png"); cut[f] = p
                if not dry:
                    run(FFMPEG, "-v", "error", "-y", "-i", clean, "-vf",
                        f"crop={cw - 2 * e}:{ch - 2 * e}:{col * cw + e}:{r_ * ch + e},pad={cw}:{ch}:{e}:{e}:color={hexbg}",
                        "-pix_fmt", "rgb24", p)
                    clean_edges(p, e)
            # where each entry leads (next entry; loops wrap to the start or to loopFrom)
            loop_entry = None
            if c.loop_from:
                loop_entry = next((i for i, en in enumerate(entries) if c.loop_from in en[2]), None)
            seq, snaps = [], 0
            for i, (f, t, _) in enumerate(entries):
                nxt = i + 1 if i + 1 < len(entries) else (0 if anim in LOOPS else loop_entry)
                mid = None
                if nxt is not None and entries[nxt][0] != f:
                    g = entries[nxt][0]
                    if dry or change(cut[f], cut[g]) <= (ACTION_SNAP if anim in ("Attack", "Cast", "RangedAttack") else SNAP_CHANGE): mid = g
                    else: snaps += 1
                seq.append(("pose", f, 2 * t - (1 if mid else 0), i))
                if mid: seq.append(("mid", f, mid, 1))
            # new sheet
            if not dry:
                for k, item in enumerate(seq, 1):
                    dst = os.path.join(tmp, f"{anim}_s{k:03d}.png")
                    if item[0] == "pose": shutil.copy(cut[item[1]], dst)
                    else: run(RIFE, "-0", cut[item[1]], "-1", cut[item[2]], "-o", dst, "-m",
                              os.path.join(os.path.dirname(RIFE), "rife-v4.6"))
                rows = -(-len(seq) // 4)
                run(FFMPEG, "-v", "error", "-y", "-i", os.path.join(tmp, f"{anim}_s%03d.png"),
                    "-vf", f"tile=4x{rows}:color={hexbg}", "-frames:v", "1", out_png)
            # import.txt for it
            where = {}   # entry index -> new clip position
            holds = []
            for k, item in enumerate(seq, 1):
                if item[0] == "pose":
                    where[item[3]] = k
                    if item[2] > 1: holds.append(f"{k}:{item[2]}")
            pos_new = {p: where[i] for i, en in enumerate(entries) for p in en[2]}
            rows = -(-len(seq) // 4)
            lines += [f"{anim}.cols = 4", f"{anim}.rows = {rows}", f"{anim}.frames = 1-{len(seq)}",
                      f"{anim}.fps = {c.fps * 2:g}"]
            if holds: lines.append(f"{anim}.holds = {','.join(holds)}")
            for name, p in c.events.items():
                if p in pos_new: lines.append(f"{anim}.{name} = {pos_new[p]}")
            rest_i = next((i for i, en in enumerate(entries) if en[0] == c.rest), 0)
            lines.append(f"{anim}.rest = {where[rest_i]}")
            if loop_entry is not None: lines.append(f"{anim}.loopFrom = {where[loop_entry]}")
            lines += c.keep
            mids = sum(1 for s in seq if s[0] == "mid")
            report.append(f"{anim}: {len(entries)} poses + {mids} in-betweens" + (f", {snaps} snaps kept" if snaps else ""))
    finally:
        shutil.rmtree(tmp, ignore_errors=True)
    if not dry:
        made = {os.path.basename(f) for f in os.listdir(out_dir)}
        for f in os.listdir(src_dir):
            if f.endswith(".png") and f not in made and not any(f == f"{hero}_{c.file}.png" for c in clips.values() if c.file):
                shutil.copy(os.path.join(src_dir, f), os.path.join(out_dir, f))   # Intro, Reference: kept as they are
        with open(os.path.join(out_dir, "import.txt"), "w", encoding="utf-8") as fh:
            fh.write(f"# RIFE touch-up of {folder} (tools/art/smooth_hero.py): every clip plays at 2x fps, same length\n")
            fh.write("\n".join(lines) + "\n")
    return report


def main():
    a = argparse.ArgumentParser()
    a.add_argument("folders", nargs="+"); a.add_argument("--dry", action="store_true")
    a.add_argument("--out", help="write here (replacing its sheets and import.txt) instead of the next version folder")
    a.add_argument("--root", default=ROOT, help="sheet folder root (default Production; e.g. Assets/SpriteSheets/Villains)")
    o = a.parse_args()
    for folder in o.folders:
        m = re.fullmatch(r"(.+?)(?:_v(\d+))?", folder)
        hero, ver = m.group(1), int(m.group(2) or 1)
        out_dir = o.out or os.path.join(o.root, f"{hero}_v{ver + 1}")
        if os.path.exists(out_dir) and not o.dry and not o.out: sys.exit(f"{out_dir} exists already")
        if not o.dry: os.makedirs(out_dir, exist_ok=True)
        print(f"{folder} -> {hero}_v{ver + 1}")
        for line in smooth(hero, folder, out_dir, o.dry, o.root): print("  " + line)


if __name__ == "__main__":
    main()
