"""Fix cropped animations of one hero in one go: re-cut each original Gemini sheet with wider cells (recut_sheet.py),
RIFE it with the original import.txt lines for that animation (smooth_hero.py), copy the new sheets into the live
folder and merge their timing into its import.txt (hand-set lines like scale / firePoint / flip are kept).
Then reimport with ProductionSpriteImporter.Import("<folder>").

  ~/tools/rife-venv/Scripts/python tools/art/fix_crops.py Anubis Attack,Hit,Cast,Victory [--pad 160]
  originals: D:/God-Autobatter New Art/Heroes/<Hero> (or --orig DIR); live folder: newest Production/<Hero>_vN"""
import argparse, glob, os, re, shutil, subprocess, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
PROD = os.path.join(HERE, "..", "..", "Assets", "SpriteSheets", "Production")
ROWS = {"Hit": 1}                                   # smooth_hero.DEFAULTS: Hit is one row unless import.txt says so
KEEP = {"scale", "firepoint", "flip", "anchor"}    # hand-set lines that stay in the live import.txt


def lines_for(path, anim):
    if not os.path.exists(path): return []
    return [l for l in open(path) if l.startswith(anim + ".")]


def main():
    a = argparse.ArgumentParser()
    a.add_argument("hero"); a.add_argument("anims"); a.add_argument("--pad", type=int, default=160)
    a.add_argument("--orig"); a.add_argument("--kind", default="Heroes", choices=["Heroes", "Villains", "Beasts", "HighBeast"])
    o = a.parse_args()
    orig = o.orig or f"D:/God-Autobatter New Art/{o.kind}/{o.hero}"
    prod = PROD.replace("Production", {"Heroes": "Production", "HighBeast": "HighBeasts"}.get(o.kind, o.kind))
    live = [p for p in glob.glob(os.path.join(prod, f"{o.hero}_v*")) if os.path.isdir(p)]
    live = max(live, key=lambda p: int(re.findall(r"_v(\d+)$", p)[0]))
    work = tempfile.mkdtemp(); src = os.path.join(work, "src", o.hero); out = os.path.join(work, "out")
    os.makedirs(src); os.makedirs(out)
    anims = o.anims.split(","); txt = []
    for an in anims:
        old = lines_for(os.path.join(orig, "import.txt"), an); txt += old
        rows = next((int(l.split("=")[1]) for l in old if l.startswith(f"{an}.rows")), ROWS.get(an, 2))
        cols = next((int(l.split("=")[1]) for l in old if l.startswith(f"{an}.cols")), 4)
        subprocess.run([sys.executable, "-I", os.path.join(HERE, "recut_sheet.py"), os.path.join(orig, f"{o.hero}_{an}.png"),
                        os.path.join(src, f"{o.hero}_{an}.png"), "--cols", str(cols), "--rows", str(rows),
                        "--pad", str(o.pad)], check=True)
    open(os.path.join(src, "import.txt"), "w").writelines(txt)
    r = subprocess.run([sys.executable, os.path.join(HERE, "smooth_hero.py"), o.hero, "--root", os.path.join(work, "src"),
                        "--out", out], capture_output=True, text=True)
    print(r.stdout[-800:], r.stderr[-800:])
    if r.returncode: sys.exit(1)
    new = open(os.path.join(out, "import.txt")).readlines()
    # no own RangedAttack art: smooth_hero built it from the fixed Cast, so it changes too
    if "Cast" in anims and not os.path.exists(os.path.join(orig, f"{o.hero}_RangedAttack.png")) \
            and os.path.exists(os.path.join(out, f"{o.hero}_RangedAttack.png")):
        anims.append("RangedAttack")
    dst = os.path.join(live, "import.txt"); cur = open(dst).readlines()
    for an in anims:
        shutil.copy(os.path.join(out, f"{o.hero}_{an}.png"), live)
        keep = [l for l in cur if l.startswith(an + ".") and l.split("=")[0].split(".")[1].strip().lower() in KEEP]
        fresh = [l for l in new if l.startswith(an + ".")]
        at = next((i for i, l in enumerate(cur) if l.startswith(an + ".")), len(cur))
        cur = [l for l in cur[:at] if not l.startswith(an + ".")] + fresh + keep + [l for l in cur[at:] if not l.startswith(an + ".")]
    open(dst, "w").writelines(cur)
    print("updated", os.path.basename(live), ", ".join(anims))


if __name__ == "__main__":
    main()
