"""Pre-shapes the Hindi column of Assets/Localization/ui-strings.tsv (TextMeshPro has no Indic shaping: vowel signs
and conjuncts would draw in the wrong place). Each run of Devanagari goes through HarfBuzz with Noto Sans Devanagari
Bold; a shaped glyph that has a code point in the font is written as that character, any other one (conjuncts,
reordered vowel-sign forms) gets a Private Use Area code that a patched copy of the font maps to it.

Writes: Assets/Localization/ui-strings.hi-shaped.tsv (English key -> shaped Hindi; the importer uses it for "hi")
        Assets/UI/Fonts/Noto/NotoSansDevanagari-Bold.ttf (the original from tools/loc plus the PUA entries)
Then run Tools > Localization > Import Strings in Unity.

Run from the repo root after changing Hindi text:  python tools/loc/shape_hindi.py
Needs: pip install uharfbuzz fonttools   (not with python -I: they sit in the user site-packages)
Limit: mark offsets (GPOS) are dropped; player-typed Hindi (names, chat) is not shaped.
"""
import os
import sys

import uharfbuzz as hb
from fontTools.ttLib import TTFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "tools", "loc", "NotoSansDevanagari-Bold.ttf")
OUT_FONT = os.path.join(ROOT, "Assets", "UI", "Fonts", "Noto", "NotoSansDevanagari-Bold.ttf")
TSV = os.path.join(ROOT, "Assets", "Localization", "ui-strings.tsv")
OUT_TSV = os.path.join(ROOT, "Assets", "Localization", "ui-strings.hi-shaped.tsv")
# fonts drawn before the Devanagari fallback: the PUA codes must be free in them
PRIMARY = ["Assets/UI/Fonts/LilitaOne/LilitaOne-Regular.ttf", "Assets/UI/Fonts/Nunito/Nunito-Black.ttf", "Assets/UI/Fonts/Nunito/Nunito-ExtraBold.ttf"]
PUA_START = 0xE900


def is_deva(ch):
    # Devanagari, Vedic extensions, ZWNJ / ZWJ and the dotted circle stay inside a run
    c = ord(ch)
    return 0x0900 <= c <= 0x097F or 0xA8E0 <= c <= 0xA8FF or c in (0x200C, 0x200D, 0x25CC)


def main():
    face = hb.Face(hb.Blob.from_file_path(SRC))
    font = hb.Font(face)
    tt = TTFont(SRC)
    order = tt.getGlyphOrder()
    back = {}   # glyph name -> a code point that draws it unshaped
    for cp, name in sorted(tt.getBestCmap().items()):
        back.setdefault(name, cp)

    taken = set()
    for p in PRIMARY:
        taken |= set(TTFont(os.path.join(ROOT, p)).getBestCmap())
    pua, next_cp = {}, PUA_START

    def code_for(name):
        nonlocal next_cp
        if name in back:
            return back[name]
        if name not in pua:
            while next_cp in taken:
                next_cp += 1
            pua[name] = next_cp
            next_cp += 1
        return pua[name]

    def shape_run(run):
        buf = hb.Buffer()
        buf.add_str(run)
        buf.direction, buf.script, buf.language = "ltr", "deva", "hi"
        hb.shape(font, buf, {})
        out = []
        for info in buf.glyph_infos:
            name = order[info.codepoint]
            if name == ".notdef":
                sys.exit(f"shape_hindi: the font has no glyph for part of {run!r}")
            out.append(chr(code_for(name)))
        return "".join(out)

    def shape(text):
        out, run = [], []
        for ch in text:
            if is_deva(ch):
                run.append(ch)
                continue
            if run:
                out.append(shape_run("".join(run)))
                run = []
            out.append(ch)
        if run:
            out.append(shape_run("".join(run)))
        return "".join(out)

    # the picker's own label first, so its codes never move (Loc.Languages holds the result as escapes)
    native = shape("हिन्दी")
    rows = [l.rstrip("\n").split("\t") for l in open(TSV, encoding="utf-8") if l.strip() and not l.startswith("#")]
    head, hi = rows[0], rows[0].index("hi")
    shaped = [(r[0], shape(r[hi].replace("\\n", "\n")).replace("\n", "\\n")) for r in rows[1:] if len(r) > hi and r[hi].strip()]

    with open(OUT_TSV, "w", encoding="utf-8", newline="\n") as f:
        f.write("# Made by tools/loc/shape_hindi.py from ui-strings.tsv: do not edit by hand.\n")
        f.write("en\thi\n")
        for en, s in shaped:
            f.write(f"{en}\t{s}\n")

    for table in tt["cmap"].tables:
        if table.isUnicode():
            for name, cp in pua.items():
                table.cmap[cp] = name
    tt.save(OUT_FONT)
    print("Loc.Languages name for hi: " + "".join(f"\\u{ord(c):04X}" for c in native))
    print(f"shape_hindi: {len(shaped)} strings shaped, {len(pua)} glyphs given PUA codes U+{PUA_START:04X}..U+{next_cp - 1:04X}")


if __name__ == "__main__":
    main()
