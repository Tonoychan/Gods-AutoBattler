# Languages (Unity Localization)

**Languages:** English, Hindi, Spanish, Portuguese (Brazil), Indonesian, Korean, Japanese, Vietnamese, French,
Simplified Chinese (`Loc.Languages`). The player picks one in Profile > Settings > Language. It's saved in
PlayerPrefs `settings.language`, and the game stays in English until the player picks another.

## How it works
- Unity Localization 1.5.14 (it brings Addressables): 10 Locales, one String Table Collection **"UI"** keyed by the
  English text (`Assets/Localization/`).
- Source of the text: **`Assets/Localization/ui-strings.tsv`**, one column per locale code, `en` first, `\n` for
  a line break. After editing it, run **Tools > Localization > Import Strings** (it also makes any missing locale,
  table or font).
- `Loc` (Assets/Scripts/UI/Loc.cs) watches every TextMeshPro text (`TMPro_EventManager.TEXT_CHANGED_EVENT`). When a
  text shows an English string the table has, it shows the chosen language's instead; switching back restores the
  English. So prefab labels and exact strings from code need no changes. Text put together at runtime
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
- **Hindi is mis-shaped:** TextMeshPro has no Indic shaping, so vowel signs and conjuncts draw in the wrong place
  (हिन्दी shows as हनिदी). Fixing it needs a shaping step (pre-shaping the strings, or a text engine with HarfBuzz).
  Until then Hindi is readable only in part.
- Long translations can run past their buttons (e.g. キャンペーン on the Campaign button); labels without auto-size
  need a look per language.
- Build size: the four Noto fonts add about 18 MB. A static subset of only the characters used would be much smaller
  (Docs/BuildSizePlan.md).
- Phone builds: the string tables are Addressables content, built with the player by default. Check the first
  Android build shows a language other than English.
