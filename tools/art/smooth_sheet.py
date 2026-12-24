"""Makes an animation sheet smoother: cuts its poses, has RIFE draw an in-between in each gap (except the ones you skip,
e.g. across a fast weapon swing, where RIFE smears the weapon), and writes a new 4-column sheet plus the import.txt lines
that keep the timing (key frames, holds and loop start moved to their new place; the animation keeps its length).
Needs ffmpeg (winget Gyan.FFmpeg) and rife-ncnn-vulkan with the rife-v4.6 model (paths below or --ffmpeg / --rife).

  python -I tools/art/smooth_sheet.py SRC.png OUT.png --anim Attack --cols 4 --rows 2 --fps 14 \
      --holds 5:2,8:2 --events Strike:5 --skip 4,5          # once
  ... --anim Run --fps 14 --loop                              # loop: also fills the gap from the last pose to the first
  ... --anim Victory --fps 10 --loop-from 5                   # frames 1-4 once, then 5-8 loop
--skip 4,5 leaves the gaps after poses 4 and 5 empty (4->5 and 5->6): a snap instead of a smeared in-between.
--poses 3-8 uses only those poses (e.g. to leave out poses that hold the weapon in the other hand).
The new fps is (frames now / poses used) x the old fps. Check every in-between by eye before using a sheet."""
import argparse, os, shutil, subprocess, sys, tempfile

HOME = os.path.expanduser("~")
FFMPEG = os.path.join(os.environ.get("LOCALAPPDATA", ""), "Microsoft", "WinGet", "Packages",
                      "Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe", "ffmpeg-9.1-full_build", "bin", "ffmpeg.exe")
RIFE = os.path.join(HOME, "tools", "rife-ncnn-vulkan", "rife-ncnn-vulkan.exe")


def run(*cmd):
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        sys.exit(f"failed: {' '.join(cmd)}\n{r.stderr[-2000:]}")


def size(ff, path):
    # ffmpeg prints "Stream ... 2720x1536" for a PNG; no ffprobe needed
    r = subprocess.run([ff, "-hide_banner", "-i", path], capture_output=True, text=True)
    for tok in r.stderr.replace(",", " ").split():
        if tok.count("x") == 1 and all(p.isdigit() for p in tok.split("x")):
            w, h = tok.split("x")
            if int(w) > 16 and int(h) > 16: return int(w), int(h)
    sys.exit("can't read the size of " + path)


def plan(poses, skip, loop, loop_from):
    """The new frame list: ("pose", i) or ("mid", i, j); and where each pose lands (1-based)."""
    seq, where = [], {}
    for k, i in enumerate(poses):
        seq.append(("pose", i)); where[i] = len(seq)
        if k + 1 < len(poses) and i not in skip: seq.append(("mid", i, poses[k + 1]))
    last = poses[-1]
    if loop and last not in skip: seq.append(("mid", last, poses[0]))
    if loop_from and last not in skip: seq.append(("mid", last, loop_from))
    return seq, where


def main():
    a = argparse.ArgumentParser()
    a.add_argument("src"); a.add_argument("out")
    a.add_argument("--anim", required=True)
    a.add_argument("--cols", type=int, default=4); a.add_argument("--rows", type=int, default=2)
    a.add_argument("--count", type=int, help="poses on the sheet (default cols x rows)")
    a.add_argument("--fps", type=float, required=True)
    a.add_argument("--holds", default=""); a.add_argument("--events", default="")
    a.add_argument("--rest", type=int); a.add_argument("--skip", default=""); a.add_argument("--poses", default="")
    a.add_argument("--loop", action="store_true"); a.add_argument("--loop-from", type=int, default=0)
    a.add_argument("--ffmpeg", default=FFMPEG); a.add_argument("--rife", default=RIFE)
    a.add_argument("--model", default="rife-v4.6")
    a.add_argument("--keep-corner", action="store_true", help="don't wipe the sheet's bottom-right corner (Gemini's star)")
    o = a.parse_args()
    n = o.count or o.cols * o.rows
    skip = {int(x) for x in o.skip.split(",") if x.strip()}
    poses = [x for part in o.poses.split(",") if part.strip()
             for x in range(int(part.split("-")[0]), int(part.split("-")[-1]) + 1)] if o.poses else list(range(1, n + 1))
    w, h = size(o.ffmpeg, o.src)
    cw, ch = w // o.cols, h // o.rows
    tmp = tempfile.mkdtemp(prefix="smooth-")
    try:
        src = o.src
        if not o.keep_corner:
            # Gemini's star watermark sits in the sheet's bottom-right corner; RIFE would carry it into an in-between
            src = os.path.join(tmp, "src.png")
            run(o.ffmpeg, "-v", "error", "-y", "-i", o.src, "-vf",
                f"drawbox=x={int(w * 0.94)}:y={int(h * 0.885)}:w={w}:h={h}:color=0x00FF00:t=fill", src)
        # the poses, as plain RGB (rife-ncnn-vulkan misreads PNGs with an alpha channel); a few pixels off each edge
        # and green put back, so old sheets' grid lines never reach RIFE (it carries them into its in-betweens)
        e = 6
        for k in range(n):
            r, c = divmod(k, o.cols)
            run(o.ffmpeg, "-v", "error", "-y", "-i", src,
                "-vf", f"crop={cw - 2 * e}:{ch - 2 * e}:{c * cw + e}:{r * ch + e},pad={cw}:{ch}:{e}:{e}:color=0x00FF00",
                "-pix_fmt", "rgb24", os.path.join(tmp, f"p{k + 1}.png"))
        seq, where = plan(poses, skip, o.loop, o.loop_from)
        model = os.path.join(os.path.dirname(o.rife), o.model)
        for idx, item in enumerate(seq, 1):
            dst = os.path.join(tmp, f"s{idx:03d}.png")
            if item[0] == "pose": shutil.copy(os.path.join(tmp, f"p{item[1]}.png"), dst)
            else: run(o.rife, "-0", os.path.join(tmp, f"p{item[1]}.png"), "-1", os.path.join(tmp, f"p{item[2]}.png"),
                      "-o", dst, "-m", model)
        cols = 4
        rows = -(-len(seq) // cols)
        run(o.ffmpeg, "-v", "error", "-y", "-i", os.path.join(tmp, "s%03d.png"),
            "-vf", f"tile={cols}x{rows}:color=0x00FF00", "-frames:v", "1", o.out)
    finally:
        shutil.rmtree(tmp, ignore_errors=True)

    # import.txt: more frames in the same time (holds stretched by the same factor; a pose left out drops its hold)
    ratio = len(seq) / len(poses)
    def remap(text):
        out = []
        for part in filter(None, (p.strip() for p in text.split(","))):
            key, val = part.split(":")
            if int(key) in where: out.append(f"{where[int(key)]}:{max(1, round(int(val) * ratio))}")
        return ",".join(out)
    lines = [f"{o.anim}.cols = {cols}", f"{o.anim}.rows = {rows}", f"{o.anim}.frames = 1-{len(seq)}",
             f"{o.anim}.fps = {round(o.fps * ratio, 2):g}"]
    if o.holds and remap(o.holds): lines.append(f"{o.anim}.holds = {remap(o.holds)}")
    for part in filter(None, (p.strip() for p in o.events.split(","))):
        name, frame = part.split(":")
        if int(frame) in where: lines.append(f"{o.anim}.{name} = {where[int(frame)]}")
    if o.rest and o.rest in where: lines.append(f"{o.anim}.rest = {where[o.rest]}")
    if o.loop_from: lines.append(f"{o.anim}.loopFrom = {where[o.loop_from]}")
    mids = sum(1 for s in seq if s[0] == "mid")
    print(f"# {o.anim}: {len(poses)} poses + {mids} RIFE in-betweens = {len(seq)} frames" + (f" (gaps after {sorted(skip)} kept)" if skip else ""))
    print("\n".join(lines))


if __name__ == "__main__":
    main()
