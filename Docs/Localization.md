# Languages (Unity Localization)

**Languages:** English, Hindi, Spanish, Portuguese (Brazil), Indonesian, Korean, Japanese, Vietnamese, French,
Simplified Chinese (`Loc.Languages`). The player picks one in Profile > Settings > Language. It's saved in
PlayerPrefs `settings.language`, and the game stays in English until the player picks another.

## How it works
- Unity Localization 1.5.14 (it brings Addressables): 10 Locales, one String Table Collection **"UI"** keyed by the
  English text (`Assets/Localization/`).
- Source of the text: **`Assets/Localization/ui-strings.tsv`**, one column per locale code, `en` first, `\n` for
  a line break. After editing it:
  1. `python tools/loc/shape_hindi.py` (only when Hindi changed; needs `pip install uharfbuzz fonttools`),
  2. **Tools > Localization > Import Strings** (it also makes any missing locale, table or font),
  3. **Tools > Localization > Check Languages**: every screen in every language, listing translated labels that
     still overflow once shrunk (`Logs/LanguageCheck.txt`). Shorten those translations in the TSV.
- `Loc` (Assets/Scripts/UI/Loc.cs) watches every TextMeshPro text (`TMPro_EventManager.TEXT_CHANGED_EVENT`). When a
  text shows an English string the table has, it shows the chosen language's instead; switching back restores the
  English. So prefab labels and exact strings from code need no changes. The swap is applied just before the
  canvases render: a text set inside TextMeshPro's own callback isn't drawn.
- **Long words:** a translated label may shrink to fit its box, down to 65% of its size (`Loc.MinShrink`); English
  gets each label's own size settings back.
- **Hindi shaping:** TextMeshPro can't shape Devanagari, so `tools/loc/shape_hindi.py` shapes the Hindi column with
  HarfBuzz ahead of time. Joined glyphs (conjuncts, moved vowel signs) get Private Use Area codes U+E900.., which a
  patched copy of Noto Sans Devanagari Bold maps to them (source font in `tools/loc/`). The result goes to
  `ui-strings.hi-shaped.tsv`, which the importer uses for `hi`. The picker's own हिन्दी label is shaped the same way
  (`Loc.Languages`). Limits: mark offsets are dropped (fine in tests so far), and Hindi that players type (names,
  chat) isn't shaped. Text put together at runtime
  ("4 of 5 left today") needs `Loc.T("...")` on its parts, or a table entry per whole sentence.
- Typed text (input fields) is never translated.
- **Fonts:** Noto Sans Bold for Devanagari, Korean, Japanese and Simplified Chinese (`Assets/UI/Fonts/Noto`, SIL
  OFL), as dynamic TextMeshPro fallbacks in TMP Settings. The chosen language's font goes first, because Japanese and
  Chinese share characters but draw them differently. Vietnamese, Spanish, Portuguese, French and Indonesian draw
  with the game's own fonts.

## Status (2027-01-02)
- 143 core strings translated, as DRAFTS for native speakers: Town HUD and its buttons, common buttons
  (Claim, Go, Upgrade...), screen titles, Profile / Settings, Store, Lineup, Skills words, rarities, resources.
- **Tools > Localization > Export Untranslated** writes `Logs/untranslated.tsv`: on 2027-01-02, 1,180 prefab texts
  weren't in the table yet. Many of them are sample names and numbers that the game replaces, so they need no
  translation. Text built in code isn't in that list.
- Hindi fixed 2027-01-02 (pre-shaped, see above): Town HUD and Settings checked in Play.
- Long words: Check Languages found 3 labels still overflowing after shrinking (Indonesian "Next", Vietnamese and
  French "Chat"); shortened. All 9 languages now pass on all 68 screens for the 143 strings.
- Build size: the four Noto fonts add about 18 MB (Devanagari is 0.25 MB of that). A static subset of only the characters used would be much smaller
  (Docs/BuildSizePlan.md).
- Phone builds: the string tables are Addressables content, built with the player by default. Check the first
  Android build shows a language other than English.
