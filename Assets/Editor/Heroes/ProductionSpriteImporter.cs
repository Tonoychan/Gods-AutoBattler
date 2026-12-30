using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Turns the production art for a hero (one green-screen image per animation, Docs/Art/HeroSpritePrompts_*.md)
/// into one packed sprite atlas and fills the hero's animations with it.
///
/// Input:  Assets/SpriteSheets/Production/&lt;Hero&gt;/&lt;Hero&gt;_&lt;Animation&gt;.png
///         4x2 grid (8 frames), Hit and Dodge 4x1; frames left to right, top row first.
///         Optional import.txt with per-hero fixes, one per line. "frames" lists image frame numbers (1-based);
///         events, holds and loopFrom count positions in the finished clip (1-based):
///           Attack.frames = 1-4,6-8     image frames to use, in order (drop a broken one, repeat one)
///           Attack.Strike = 4           an event on the clip's 4th frame
///           Attack.holds  = 4:2,7:2     clip frame:ticks to hold
///           RangedAttack.source = Cast  take the frames from another animation's image
///           Death.scale   = 1.05        size vs Idle (default: matched automatically)
///           Idle.anchor   = feet        each frame on its own legs (default: where the sheet cell puts it)
///           RangedAttack.anchor = ground  feet, and each frame also on its own ground line (standing clips only)
///           Attack.fps    = 14
///           Hit.rows      = 2           the image has 2 rows instead of the usual 1
///           RangedAttack.firePoint = 0.68,0.94   where the shot leaves (units from the feet), if the tip isn't found
/// Output: Assets/SpriteSheets/Heroes/&lt;Hero&gt;.png (sliced, pivot between the feet) and the HeroDefinition.
///
/// Per frame: chroma key with edge unmixing (no green fringe), the Gemini watermark keyed out with the
/// background, each frame cut along the character's outline (a sword reaching into the next cell stays whole),
/// every animation scaled to the Idle body height and its feet put on one ground line (the blue weapon is
/// ignored when finding the feet, so a dropped sword doesn't sink the body).
/// </summary>
public static class ProductionSpriteImporter
{
    public const string Root = "Assets/SpriteSheets/Production";
    public const string OutFolder = "Assets/SpriteSheets/Heroes";
    const string DefFolder = "Assets/Heroes/Definitions";
    /// <summary>High Beast art: same import, definitions kept out of the heroes folder (the blueprint sync lists that one).</summary>
    public const string BeastRoot = "Assets/SpriteSheets/HighBeasts";
    public const string BeastDefFolder = "Assets/Heroes/Beasts";
    /// <summary>Regular World Map beasts with their own art (not a hero tint): same import, same definitions folder.</summary>
    public const string MobRoot = "Assets/SpriteSheets/Beasts";
    /// <summary>Villains: no skills, no Walk/Cast; definitions in Assets/Heroes/Enemies.</summary>
    public const string VillainRoot = "Assets/SpriteSheets/Villains";
    public const string VillainDefFolder = "Assets/Heroes/Enemies";

    /// <summary>Idle body height in the atlas (pixels). The battle shows heroes about 280 px tall on a 1080p phone.</summary>
    public const float TargetBodyPx = 340f;
    /// <summary>Keeps the old in-game size: the old sheets had 154 px bodies at 100 px/unit (1.54 units).</summary>
    public const float PixelsPerUnit = 220f;
    const int Pad = 4;
    const int MinComponent = 40;

    // ================================================================== specs

    class Spec
    {
        public HeroAnimation anim;
        public int rows = 2, cols = 4, rest = 1, loopFrom;
        public float fps, scale;
        /// <summary>Take the frames from another animation's image (e.g. RangedAttack built from the Cast art).</summary>
        public HeroAnimation? source;
        public HeroAnimation Image => source ?? anim;
        /// <summary>The image's own name when it isn't an animation name (beast art: Stagger, Special1, ...).</summary>
        public string file;
        public string ImageFile => file ?? Image.ToString();
        /// <summary>The art faces left: every frame is mirrored so it faces right like the heroes.</summary>
        public bool flip;
        /// <summary>mode = pingpong: the frames play forward, then back (1-6 → 1..6,5..2), looping smoothly.</summary>
        public bool pingpong;
        /// <summary>anchor = feet: each frame stands on its own legs (Gemini drifted the figure across its cells).</summary>
        public bool feetAnchor;
        /// <summary>anchor = ground: feet anchor plus each frame on its own ground line (never airborne: not for jumps).</summary>
        public bool groundAnchor;
        /// <summary>Set by hand in import.txt (units from the feet) when the weapon tip can't be found.</summary>
        public Vector2? firePoint;
        public List<int> frames;
        public Dictionary<int, int> holds = new Dictionary<int, int>();
        public Dictionary<string, int> events = new Dictionary<string, int>();
    }

    static Spec S(HeroAnimation a, float fps, int rows = 2, int rest = 1, int loopFrom = 0, string holds = "", string events = "")
    {
        var s = new Spec { anim = a, fps = fps, rows = rows, rest = rest, loopFrom = loopFrom };
        ParseHolds(holds, s.holds);
        foreach (var e in events.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = e.Split(':');
            s.events[kv[0].Trim()] = int.Parse(kv[1]);
        }
        return s;
    }

    /// <summary>The production layout (see the prompt doc): frame numbers are 1-based, as in the image.</summary>
    static List<Spec> DefaultSpecs() => new List<Spec>
    {
        S(HeroAnimation.Idle, 8),
        S(HeroAnimation.Walk, 10),
        S(HeroAnimation.Run, 14),
        S(HeroAnimation.Attack, 14, holds: "5:2,8:2", events: "Strike:5"),
        S(HeroAnimation.RangedAttack, 12, holds: "3:2,4:2,5:3", events: "ChargeStart:2,Fire:4,EndBeam:7"),
        S(HeroAnimation.Cast, 12, holds: "5:3", events: "Cast:5"),
        S(HeroAnimation.Hit, 12, rows: 1, rest: 4),
        S(HeroAnimation.Dodge, 12, rows: 1, rest: 4, holds: "2:2"),
        S(HeroAnimation.Stunned, 8),
        S(HeroAnimation.Death, 10, holds: "8:2"),
        S(HeroAnimation.Victory, 10, loopFrom: 5),
    };

    static void ParseHolds(string text, Dictionary<int, int> into)
    {
        foreach (var h in text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = h.Split(':');
            into[int.Parse(kv[0])] = int.Parse(kv[1]);
        }
    }

    static List<int> ParseFrames(string text)
    {
        var list = new List<int>();
        foreach (var part in text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var r = part.Split('-');
            int a = int.Parse(r[0]), b = r.Length > 1 ? int.Parse(r[1]) : a;
            for (int i = a; i <= b; i++) list.Add(i);
        }
        return list;
    }

    /// <summary>import.txt "background = magenta": this folder's art is keyed on magenta instead of green.</summary>
    static bool magentaBg;

    static void ApplyOverrides(string file, List<Spec> specs, List<string> log)
    {
        magentaBg = false;
        if (!File.Exists(file)) return;
        foreach (var raw in File.ReadAllLines(file))
        {
            var line = raw.Split('#')[0].Trim();
            if (line.Length == 0) continue;
            if (line.Replace(" ", "").Equals("background=magenta", StringComparison.OrdinalIgnoreCase)) { magentaBg = true; continue; }
            int eq = line.IndexOf('='), dot = line.IndexOf('.');
            if (eq < 0 || dot < 0 || dot > eq) { log.Add($"  ⚠ import.txt: can't read '{raw}'"); continue; }
            string animName = line.Substring(0, dot).Trim(), key = line.Substring(dot + 1, eq - dot - 1).Trim(), val = line.Substring(eq + 1).Trim();
            // beast art: a line may name the image's own pose (Special1.holds) once a file line has mapped it
            var spec = specs.FirstOrDefault(s => s.anim.ToString().Equals(animName, StringComparison.OrdinalIgnoreCase))
                    ?? specs.FirstOrDefault(s => string.Equals(s.file, animName, StringComparison.OrdinalIgnoreCase));
            if (spec == null) { log.Add($"  ⚠ import.txt: unknown animation '{animName}'"); continue; }
            switch (key.ToLowerInvariant())
            {
                case "frames": spec.frames = ParseFrames(val); break;
                case "holds": spec.holds.Clear(); ParseHolds(val, spec.holds); break;
                case "scale": spec.scale = float.Parse(val, CultureInfo.InvariantCulture); break;
                case "fps": spec.fps = float.Parse(val, CultureInfo.InvariantCulture); break;
                case "rest": spec.rest = int.Parse(val); break;
                case "rows": spec.rows = int.Parse(val); break;   // e.g. a Hit image drawn as a 4x2 grid
                case "cols": spec.cols = int.Parse(val); break;
                case "file": spec.file = val; break;               // Hit.file = Stagger
                case "flip": spec.flip = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                case "firepoint":
                    var xy = val.Split(',');
                    spec.firePoint = new Vector2(float.Parse(xy[0], CultureInfo.InvariantCulture), float.Parse(xy[1], CultureInfo.InvariantCulture));
                    break;
                case "loopfrom": spec.loopFrom = int.Parse(val); break;
                case "mode": spec.pingpong = val.Equals("pingpong", StringComparison.OrdinalIgnoreCase); break;
                case "source":
                    if (!Enum.TryParse(val, true, out HeroAnimation from)) { log.Add($"  ⚠ import.txt: unknown source '{val}'"); break; }
                    spec.source = from;
                    // the grid and rest pose come with the image
                    var src = DefaultSpecs().First(s => s.anim == from);
                    spec.rows = src.rows; spec.cols = src.cols; spec.rest = src.rest;
                    break;
                // frames already sit where their sheet cell puts them (rest pose's feet, not each frame's body)
                case "anchor":
                    if (val.Equals("feet", StringComparison.OrdinalIgnoreCase)) spec.feetAnchor = true;
                    else if (val.Equals("ground", StringComparison.OrdinalIgnoreCase)) spec.feetAnchor = spec.groundAnchor = true;
                    else if (!val.Equals("sheet", StringComparison.OrdinalIgnoreCase)) log.Add($"  ⚠ import.txt: anchor is sheet, feet or ground ('{raw}')");
                    break;
                default:   // an event, e.g. Strike = 4
                    if (int.TryParse(val, out int at)) spec.events[key] = at;
                    else log.Add($"  ⚠ import.txt: unknown key '{key}' in '{raw}'");
                    break;
            }
        }
    }

    // ================================================================== menu

    [MenuItem("Tools/Heroes/Import High Beast Sprites")]
    static void ImportBeastsMenu()
    {
        foreach (var folder in LatestFolders(BeastRoot))
            Debug.Log(Import(folder, null, BeastRoot));
    }

    [MenuItem("Tools/Heroes/Import Beast Sprites")]
    static void ImportMobsMenu()
    {
        foreach (var folder in LatestFolders(MobRoot))
            Debug.Log(Import(folder, null, MobRoot));
    }

    [MenuItem("Tools/Heroes/Import Villain Sprites")]
    static void ImportVillainsMenu()
    {
        foreach (var folder in LatestFolders(VillainRoot))
            Debug.Log(Import(folder, null, VillainRoot));
    }

    [MenuItem("Tools/Heroes/Import Production Sprites")]
    static void ImportAllMenu()
    {
        if (!AssetDatabase.IsValidFolder(Root)) { Debug.LogWarning($"No {Root} folder"); return; }
        foreach (var folder in LatestFolders())
            Debug.Log(Import(folder));
    }

    /// <summary>"Agni_v2" → ("Agni", 2); "Agni" → ("Agni", 1).</summary>
    public static (string hero, int version) ParseFolder(string folder)
    {
        int at = folder.LastIndexOf("_v", StringComparison.OrdinalIgnoreCase);
        if (at > 0 && int.TryParse(folder.Substring(at + 2), out int v)) return (folder.Substring(0, at), v);
        return (folder, 1);
    }

    /// <summary>One folder per hero: the highest version (a redo goes in &lt;Hero&gt;_v2, _v3, ... next to the old art).</summary>
    public static List<string> LatestFolders(string root = Root) =>
        AssetDatabase.GetSubFolders(root).Select(Path.GetFileName)
            .GroupBy(f => ParseFolder(f).hero)
            .Select(g => g.OrderByDescending(f => ParseFolder(f).version).First())
            .ToList();

    // ================================================================== import

    class Frame
    {
        public int orig, row, col;
        public bool any;
        public int x0, y0, w, h;          // bbox in the source image (bottom-up y)
        public bool[] mask;               // bbox-local: pixels that belong to this frame
        public int lowest = int.MaxValue, top = int.MinValue;
        public float lowCx;
        public bool hasTip;
        public int tipX, tipY;            // tip of the blue weapon
        public float tipDist;
        public int peakX, peakY = int.MinValue;   // highest pixel of anything (fire point without a crystal weapon)
    }

    class Out
    {
        public HeroAnimation anim;
        public int index;
        public Color32[] px;
        public int w, h;
        public Vector2 pivot;             // pixels from the bottom-left
        public RectInt placed;
    }

    /// <summary>Imports one hero folder. previewPath: optional PNG with every animation on a ground line, to check.</summary>
    public static string Import(string folder, string previewPath = null, string root = Root)
    {
        string dir = $"{root}/{folder}";
        string defFolder = root == Root ? DefFolder : root == VillainRoot ? VillainDefFolder : BeastDefFolder;
        string hero = ParseFolder(folder).hero;
        var log = new List<string> { folder == hero ? $"{hero}:" : $"{hero} (from {folder}):" };
        var specs = DefaultSpecs();
        // No ranged-attack art (the usual case: Gemini swaps the weapon hand in that pose): use the Cast art,
        // the weapon raised high, the shot leaving from its tip. import.txt can still change any of it.
        if (!File.Exists($"{dir}/{hero}_RangedAttack.png") && File.Exists($"{dir}/{hero}_Cast.png"))
        {
            var ranged = specs.First(s => s.anim == HeroAnimation.RangedAttack);
            var cast = specs.First(s => s.anim == HeroAnimation.Cast);
            ranged.source = HeroAnimation.Cast;
            ranged.rows = cast.rows; ranged.cols = cast.cols; ranged.rest = cast.rest;
            ranged.holds = new Dictionary<int, int> { { 4, 2 }, { 5, 4 }, { 6, 2 } };
            ranged.events = new Dictionary<string, int> { { "ChargeStart", 3 }, { "Fire", 5 }, { "EndBeam", 7 } };
            log.Add("  RangedAttack: no image, built from the Cast art");
        }
        ApplyOverrides($"{dir}/import.txt", specs, log);
        specs = specs.Where(s => File.Exists($"{dir}/{hero}_{s.ImageFile}.png")).ToList();
        if (!specs.Any(s => s.anim == HeroAnimation.Idle)) return $"{hero}: no {hero}_Idle.png, nothing imported";

        var outs = new List<Out>();
        var result = new Dictionary<HeroAnimation, (Spec spec, List<Out> frames)>();
        float idleHeight = 0f;
        Vector2? firePoint = null;
        var ownFits = FitMarks(Directory.GetFiles(dir, "*.png"));
        var ownCores = markCores;
        // Gemini puts the same star in the same place on images of a size, so the other folders' Idle sheets of
        // that size are asked too, and the fit that sees most of it wins (Vritra's tail covers most of its own)
        {
            var others = Directory.GetDirectories(root).Where(d => Path.GetFileName(d) != folder)
                .SelectMany(d => Directory.GetFiles(d, "*_Idle.png")).ToArray();
            var otherFits = FitMarks(others);
            var otherCores = markCores;
            foreach (var kv in otherFits)
                if (!ownCores.TryGetValue(kv.Key, out int own) || otherCores[kv.Key] > own) ownFits[kv.Key] = kv.Value;
        }
        markFits = ownFits;

        try
        {
            foreach (var spec in specs.OrderBy(s => s.anim == HeroAnimation.Idle ? 0 : 1))
            {
                EditorUtility.DisplayProgressBar("Production sprites", $"{hero} {spec.anim}", outs.Count / 90f);
                var list = ProcessImage($"{dir}/{hero}_{spec.ImageFile}.png", spec, ref idleHeight, log, out var tip);
                if (list == null) continue;
                if (tip.HasValue) firePoint = tip;
                if (spec.firePoint.HasValue) firePoint = spec.firePoint;
                outs.AddRange(list);
                result[spec.anim] = (spec, list);
            }
        }
        finally { EditorUtility.ClearProgressBar(); }

        // ---- pack and write the atlas
        string atlasPath = $"{OutFolder}/{hero}.png";
        if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/SpriteSheets", "Heroes");
        var (aw, ah) = Pack(outs);
        var atlas = new Texture2D(aw, ah, TextureFormat.RGBA32, false);
        var clear = new Color32[aw * ah];
        foreach (var o in outs)
            for (int y = 0; y < o.h; y++)
                Array.Copy(o.px, y * o.w, clear, (o.placed.y + y) * aw + o.placed.x, o.w);
        atlas.SetPixels32(clear);
        atlas.Apply();
        File.WriteAllBytes(atlasPath, atlas.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(atlas);
        AssetDatabase.ImportAsset(atlasPath, ImportAssetOptions.ForceSynchronousImport);
        log.Add($"  atlas {aw}x{ah}, {outs.Count} frames");

        SliceAtlas(atlasPath, hero, outs, aw > 2048 || ah > 2048 ? 4096 : 2048);

        // ---- the hero's animations
        var sprites = AssetDatabase.LoadAllAssetsAtPath(atlasPath).OfType<Sprite>().ToDictionary(s => s.name);
        var def = AssetDatabase.LoadAssetAtPath<HeroDefinition>($"{defFolder}/{hero}.asset");
        if (def == null) log.Add($"  ⚠ no {defFolder}/{hero}.asset: atlas made, definition not updated");
        else
        {
            Undo.RecordObject(def, "Import production sprites");
            foreach (var kv in result)
            {
                var spec = kv.Value.spec;
                var kept = spec.frames ?? Enumerable.Range(1, spec.rows * spec.cols).ToList();
                var data = def.GetAnimation(kv.Key);
                if (data == null) { data = new HeroAnimationFrames { animation = kv.Key }; def.animations.Add(data); }
                data.fps = spec.fps;
                data.frames = kv.Value.frames.Select(o =>
                    new HeroFrame(sprites.TryGetValue(SpriteName(hero, o), out var sp) ? sp : null,
                                  spec.holds.TryGetValue(o.index + 1, out int hold) ? hold : 1)).ToList();
                int last = Math.Max(0, data.frames.Count - 1);
                data.events = spec.events.Select(e => new HeroAnimationEvent { name = e.Key, frame = Mathf.Clamp(e.Value - 1, 0, last) }).ToList();
                data.loopFrom = spec.loopFrom > 0 ? Mathf.Clamp(spec.loopFrom - 1, 0, last) : 0;
                string ev = data.events.Count > 0 ? "  " + string.Join(", ", data.events.Select(e => $"{e.name}@{e.frame + 1}")) : "";
                log.Add($"  {kv.Key}: {data.frames.Count} frames, {data.Duration:0.00}s{ev}");
            }
            // animations this art doesn't have (e.g. no Dodge image) would keep frames of the old art, or of
            // sprites this import just removed: drop them (the game falls back, e.g. the dodge is a code-made hop)
            int dropped = def.animations.RemoveAll(a => !result.ContainsKey(a.animation));
            if (dropped > 0) log.Add($"  removed {dropped} animation(s) with no art in this folder");
            def.animations.Sort((a, b) => ((int)a.animation).CompareTo((int)b.animation));
            if (firePoint.HasValue) def.firePoint = firePoint.Value;
            def.hudOffsetX = 0f;   // the pivot is between the feet now
            def.artFrom = null;   // its own art now, no placeholder
            EditorUtility.SetDirty(def);
            FacePortraitGenerator.Generate(def, 0.46f, 0.24f);   // chibi production art: big head, tall headwear
            AssetDatabase.SaveAssets();
            log.Add($"  fire point {def.firePoint}, face {def.faceRect}");
        }

        WriteMenuArt(dir, hero, specs.First(sp => sp.anim == HeroAnimation.Idle), log);
        if (!string.IsNullOrEmpty(previewPath)) WritePreview(previewPath, result);
        return string.Join("\n", log);
    }

    // ================================================================== menu art

    public const string MenuArtFolder = "Assets/Resources/" + HeroMenuArt.Folder;

    /// <summary>
    /// Sharper Idle art for the menus (Heroes cards and stage), twice the battle size: Resources/HeroUi/&lt;Hero&gt;_Idle
    /// (every Idle frame, loaded only while that hero is on the stage) and &lt;Hero&gt;_Portrait (the first frame, for cards).
    /// Battles never load these.
    /// </summary>
    static void WriteMenuArt(string dir, string hero, Spec idle, List<string> log)
    {
        float height = 0f;
        var frames = ProcessImage($"{dir}/{hero}_{idle.ImageFile}.png", idle, ref height, new List<string>(), out _, TargetBodyPx * 2f);
        if (frames == null || frames.Count == 0) return;
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(MenuArtFolder)) AssetDatabase.CreateFolder("Assets/Resources", HeroMenuArt.Folder);

        string sheet = $"{MenuArtFolder}/{hero}_Idle.png";
        var (aw, ah) = Pack(frames);
        var px = new Color32[aw * ah];
        foreach (var o in frames)
            for (int y = 0; y < o.h; y++)
                Array.Copy(o.px, y * o.w, px, (o.placed.y + y) * aw + o.placed.x, o.w);
        WritePng(sheet, aw, ah, px);
        SliceAtlas(sheet, hero, frames, 4096);

        var first = frames.OrderBy(o => o.index).First();
        string portrait = $"{MenuArtFolder}/{hero}_Portrait.png";
        WritePng(portrait, first.w, first.h, first.px);
        var imp = (TextureImporter)AssetImporter.GetAtPath(portrait);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.SaveAndReimport();
        log.Add($"  menu art: {frames.Count} Idle frames {first.w}x{first.h} ({aw}x{ah} sheet) + portrait");
    }

    static void WritePng(string path, int w, int h, Color32[] px)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
    }

    /// <summary>The light-cyan crystal of the heroes' weapons. Strict on purpose: blue-skinned heroes (Krishna,
    /// Vishnu, Shiva...) must not count as weapon, or their body height and ground line come out wrong.</summary>
    // ================================================================== Gemini watermark

    // The sparkle is a see-through white star, the same in every image of a size, in the bottom-right corner.
    // Where it lies on the green screen its strength shows (screen r,b ~0, so a = min(r,b)/255); those strengths,
    // fitted per image, undo it: over the screen it keys out with the green, over
    // the art (Orochi's tail tip) the art comes back instead of a hole.
    const float MarkW = 0.12f, MarkH = 0.14f;
    public static Vector2Int lastMarkCentre;   // for checking: where the star's centre was found (box-local)
    static int lastMarkCore;
    static float[] lastMarkSeen;   // the last image's measured strengths (-1 where the art hides the star)

    /// <summary>The folder's star shape at this image's own strength (the median of what shows inside it).</summary>
    static float[] Restrength(float[] shape, float[] seen)
    {
        float top = 0f;
        foreach (float v in shape) top = Math.Max(top, v);
        // what shows of it against the shape there, wherever it shows (only its bottom point on Vritra's sheets)
        var ratio = new List<float>();
        for (int i = 0; i < shape.Length; i++) if (shape[i] >= top * 0.3f && seen[i] > 0.05f) ratio.Add(seen[i] / shape[i]);
        if (top <= 0f || ratio.Count < 10) return shape;
        ratio.Sort();
        float k = ratio[ratio.Count / 2];
        var a = new float[shape.Length];
        for (int i = 0; i < a.Length; i++) a[i] = shape[i] * k;
        return a;
    }
    static Dictionary<(int, int), float[]> markFits = new Dictionary<(int, int), float[]>();
    static Dictionary<(int, int), int> markCores = new Dictionary<(int, int), int>();

    /// <summary>One fit per image size: the star is in the same place in every image, so it's taken from the image
    /// that shows the most of it on the screen (in Orochi's Death it lies almost all on the art).</summary>
    static Dictionary<(int, int), float[]> FitMarks(string[] files)
    {
        var fits = new Dictionary<(int, int), float[]>();
        var cores = markCores = new Dictionary<(int, int), int>();
        foreach (var file in files)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(file));
            int W = tex.width, H = tex.height;
            var px = tex.GetPixels32();
            UnityEngine.Object.DestroyImmediate(tex);
            lastMarkCore = 0;
            var a = MeasureWatermark(px, W, H);
            if (lastMarkCore > (cores.TryGetValue((W, H), out int c) ? c : 0)) { cores[(W, H)] = lastMarkCore; fits[(W, H)] = a; }
        }
        return fits;
    }

    static (int x0, int bw, int bh) MarkBox(int W, int H) { int bw = (int)(W * MarkW), bh = (int)(H * MarkH); return (W - bw, bw, bh); }

    /// <summary>The star's strength where it lies on the screen in this image (it moves a little between images).</summary>
    static float[] MeasureWatermark(Color32[] px, int W, int H)
    {
        var (x0, bw, bh) = MarkBox(W, H);
        var a = new float[bw * bh];
        for (int y = 0; y < bh; y++)
        for (int x = 0; x < bw; x++)
        {
            var p = px[y * W + x0 + x];
            a[y * bw + x] = -1f;
            if (p.g < 235 || p.g - Math.Max(p.r, p.b) < 25) continue;   // not over the screen here (a bright star is ~200,255,200)
            if (Math.Abs(p.r - p.b) > 14) continue;   // white adds red and blue alike; the art's soft edge doesn't
            a[y * bw + x] = Math.Min(p.r, p.b) / 255f;
        }
        FillBySymmetry(a, bw, bh);
        return a;
    }

    /// <summary>
    /// The measured strengths are patchy (the art covers parts of the star, its soft edges leak in), so the star is
    /// fitted instead: a 4-point sparkle with curved sides, (|dx|/R)^p + (|dy|/R)^p <= 1, of one strength.
    /// A first guess from its strong core on the open screen (lowest point's x and rightmost point's y are its
    /// centre, the rightmost point its size, the core's median its strength), then the curve, size and centre
    /// that best match the pixels seen on the screen. a: measured strength, or -1 where the art hides it.
    /// </summary>
    static void FillBySymmetry(float[] a, int bw, int bh)
    {
        int cx = -1, cy = -1, minY = int.MaxValue, maxX = -1;
        var core = new List<float>();
        for (int y = 0; y < bh; y++)
        for (int x = 0; x < bw; x++)
        {
            float v = a[y * bw + x];
            if (v < 0.3f) continue;
            core.Add(v);
            if (y < minY) { minY = y; cx = x; }
            if (x > maxX) { maxX = x; cy = y; }
        }
        var seen = (float[])a.Clone();
        lastMarkSeen = seen;
        Array.Clear(a, 0, a.Length);
        if (core.Count < 50) return;   // no sparkle in this image
        core.Sort();
        lastMarkCore = core.Count;
        float A = core[core.Count / 2], R0 = maxX - cx + 1f;
        if (R0 < 8f) return;

        float Model(float u, float w, float p, float R) => A * Mathf.Clamp01((1.06f - (Mathf.Pow(u / R, p) + Mathf.Pow(w / R, p))) / 0.1f);
        float best = float.MaxValue, bp = 0.66f, bR = R0; int bx = cx, by = cy;
        int span = (int)(R0 * 1.2f);
        foreach (float p in new[] { 0.5f, 0.58f, 0.66f, 0.75f, 0.85f, 1f })
        foreach (float rs in new[] { 0.94f, 1f, 1.06f, 1.12f })
        for (int ox = -2; ox <= 2; ox++)
        for (int oy = -2; oy <= 2; oy++)
        {
            float R = R0 * rs, err = 0f;
            int ccx = cx + ox, ccy = cy + oy;
            for (int y = Math.Max(0, ccy - span); y < Math.Min(bh, ccy + span); y++)
            for (int x = Math.Max(0, ccx - span); x < Math.Min(bw, ccx + span); x++)
            {
                float v = seen[y * bw + x];
                if (v < 0f) continue;
                float d = Model(Mathf.Abs(x - ccx), Mathf.Abs(y - ccy), p, R) - v;
                err += d * d;
            }
            if (err < best) { best = err; bp = p; bR = R; bx = ccx; by = ccy; }
        }
        lastMarkCentre = new Vector2Int(bx, by);
        for (int y = 0; y < bh; y++)
        for (int x = 0; x < bw; x++)
            a[y * bw + x] = Model(Mathf.Abs(x - bx), Mathf.Abs(y - by), bp, bR);
    }

    /// <summary>
    /// Inside the star, where its strength is even and known, the white is taken off the pixel (the frame's own
    /// art comes back; over the screen it turns green and keys out). Its soft edge can't be undone that exactly:
    /// there (and a few pixels round it) a pixel over the screen is made screen green, and one over the art is
    /// taken from the same spot of the cell to its left, the neighbouring pose.
    /// </summary>
    static void RemoveWatermark(Color32[] px, int W, int H, float[] a, int cellW)
    {
        var (x0, bw, bh) = MarkBox(W, H);
        float A = 0f;
        foreach (float v in a) A = Math.Max(A, v);
        if (A <= 0f) return;
        const int grow = 3;
        for (int y = 0; y < bh; y++)
        for (int x = 0; x < bw; x++)
        {
            int i = y * W + x0 + x;
            float k = a[y * bw + x];
            var p = px[i];
            if (k >= A * 0.97f && k <= 0.95f)
            {
                byte U(byte c) => (byte)Mathf.Clamp(Mathf.RoundToInt((c - k * 255f) / (1f - k)), 0, 255);
                px[i] = new Color32(U(p.r), U(p.g), U(p.b), p.a);
                continue;
            }
            bool near = false;
            for (int dy = -grow; dy <= grow && !near; dy++)
            for (int dx = -grow; dx <= grow && !near; dx++)
            {
                int xx = x + dx, yy = y + dy;
                near = xx >= 0 && yy >= 0 && xx < bw && yy < bh && a[yy * bw + xx] > 0.02f;
            }
            if (!near) continue;
            if (p.g > Math.Max(p.r, p.b) + 20) px[i] = new Color32(0, 255, 0, 255);
            else if (x0 + x - cellW >= 0) px[i] = px[i - cellW];
        }
    }

    static bool IsWeapon(float r, float g, float b) => b > 0.8f && g > 0.72f && r < 0.75f && b > r + 0.2f;

    static string SpriteName(string hero, Out o) => $"{hero}_{o.anim}_{o.index}";

    // ================================================================== one image

    static List<Out> ProcessImage(string path, Spec spec, ref float idleHeight, List<string> log, out Vector2? firePoint, float bodyPx = TargetBodyPx)
    {
        firePoint = null;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        int W = tex.width, H = tex.height, N = W * H;
        var src = tex.GetPixels32();
        // the star's place and shape are the same in every image of the folder; only its strength differs
        // shortcut: no watermark removal on magenta art (the fit reads it off the green screen); redraw on green if it shows
        if (!magentaBg && markFits.TryGetValue((W, H), out var markShape))
        {
            MeasureWatermark(src, W, H);
            RemoveWatermark(src, W, H, Restrength(markShape, lastMarkSeen), W / spec.cols);
        }
        UnityEngine.Object.DestroyImmediate(tex);

        // ---- chroma key: pure bright green = background (the watermark sparkle too); edge pixels are unmixed
        var bg = new bool[N];
        for (int i = 0; i < N; i++)
        {
            var p = src[i];
            bg[i] = magentaBg
                ? Math.Min(p.r, p.b) > 190 && Math.Min(p.r, p.b) - p.g > 110
                : p.g > 190 && p.g - Math.Max(p.r, p.b) > 110;
        }
        // dark grid lines between the cells (Gemini draws them now and then): a column or row that is mostly
        // dark is background too, or a weapon touching a line drags the whole grid into that frame
        // (its soft edge, black blended into green, goes with it: no red or blue in it)
        // (black or a darker green: e.g. 0,120,0)
        bool Dark(Color32 p) => Math.Max(p.r, Math.Max(p.g, p.b)) < 90 || (Math.Max(p.r, p.b) < 50 && p.g <= 190);
        bool LineEdge(Color32 p) => Math.Max(p.r, p.b) < 90 && (p.g < 90 || p.g - Math.Max(p.r, p.b) > 40);
        var lineCols = new List<int>(); var lineRows = new List<int>();
        // only where a grid line can be (the cell borders and the image edges): a dark body spanning both rows
        // (Cerberus) has mostly-dark columns too, and keying those cut see-through lines through it
        static bool NearBorder(int v, int size, int cells)
        {
            float cell = size / (float)cells, off = v % cell;
            return Math.Min(off, cell - off) < size * 0.02f;
        }
        for (int x = 0; x < W; x++)
        {
            int n = 0;
            for (int y = 0; y < H; y++) if (Dark(src[y * W + x])) n++;
            if (n > H * 0.6f && NearBorder(x, W, spec.cols)) lineCols.Add(x);
        }
        for (int y = 0; y < H; y++)
        {
            int n = 0;
            for (int x = 0; x < W; x++) if (Dark(src[y * W + x])) n++;
            if (n > W * 0.6f && NearBorder(y, H, spec.rows)) lineRows.Add(y);
        }
        foreach (int lx in lineCols)
            for (int x = Math.Max(0, lx - 2); x <= Math.Min(W - 1, lx + 2); x++)
                for (int y = 0; y < H; y++) if (LineEdge(src[y * W + x])) bg[y * W + x] = true;
        foreach (int ly in lineRows)
            for (int y = Math.Max(0, ly - 2); y <= Math.Min(H - 1, ly + 2); y++)
                for (int x = 0; x < W; x++) if (LineEdge(src[y * W + x])) bg[y * W + x] = true;
        var near = Dilate(bg, W, H, 2);
        var R = new float[N]; var G = new float[N]; var B = new float[N]; var A = new float[N];
        for (int i = 0; i < N; i++)
        {
            if (bg[i]) continue;
            var p = src[i];
            float r = p.r / 255f, g = p.g / 255f, b = p.b / 255f, a = 1f;
            if (near[i])
            {
                // p = a·F + (1-a)·green: a non-green foreground has no excess green, so the excess is the background share
                float excess = Mathf.Max(0f, magentaBg ? Mathf.Min(r, b) - g : g - Mathf.Max(r, b));
                a = Mathf.Clamp01(1f - excess);
                if (a < 0.04f) continue;
                float screen = 1f - a;
                r = Mathf.Clamp01((magentaBg ? r - screen : r) / a);
                b = Mathf.Clamp01((magentaBg ? b - screen : b) / a);
                g = Mathf.Clamp01((magentaBg ? g : g - screen) / a);
            }
            R[i] = r; G[i] = g; B[i] = b; A[i] = a;
        }

        // ---- connected pieces, each given to the cell its mass sits in
        int cw = W / spec.cols, ch = H / spec.rows;
        var label = new int[N];
        var stack = new int[N];
        var frames = new Frame[spec.rows * spec.cols];
        for (int f = 0; f < frames.Length; f++) frames[f] = new Frame { orig = f + 1, row = f / spec.cols, col = f % spec.cols };
        var pieces = new List<(int id, int frame, int minX, int minY, int maxX, int maxY)>();
        int nextId = 0;
        for (int start = 0; start < N; start++)
        {
            if (A[start] <= 0.5f || label[start] != 0) continue;
            int id = ++nextId, sp = 0, count = 0;
            long sx = 0, sy = 0;
            int minX = W, minY = H, maxX = -1, maxY = -1;
            label[start] = id; stack[sp++] = start;
            while (sp > 0)
            {
                int i = stack[--sp], x = i % W, y = i / W;
                count++; sx += x; sy += y;
                if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                    int j = ny * W + nx;
                    if (label[j] != 0 || A[j] <= 0.5f) continue;
                    label[j] = id; stack[sp++] = j;
                }
            }
            if (count < MinComponent) continue;   // specks and stray sparks
            int cx = (int)(sx / count), cyTop = H - 1 - (int)(sy / count);
            // the Gemini watermark sparkle in the bottom-right corner, when it isn't green enough to be keyed out
            if (count < 4000 && minX > W * 0.9f && maxY < H * 0.12f) continue;
            int col = Mathf.Clamp(cx / cw, 0, spec.cols - 1), row = Mathf.Clamp(cyTop / ch, 0, spec.rows - 1);
            pieces.Add((id, row * spec.cols + col, minX, minY, maxX, maxY));
        }

        foreach (var fr in frames)
        {
            var mine = pieces.Where(p => p.frame == fr.orig - 1).ToList();
            if (mine.Count == 0) continue;
            var ids = new HashSet<int>(mine.Select(p => p.id));
            fr.x0 = Math.Max(0, mine.Min(p => p.minX) - 3); fr.y0 = Math.Max(0, mine.Min(p => p.minY) - 3);
            int x1 = Math.Min(W - 1, mine.Max(p => p.maxX) + 3), y1 = Math.Min(H - 1, mine.Max(p => p.maxY) + 3);
            fr.w = x1 - fr.x0 + 1; fr.h = y1 - fr.y0 + 1;
            var own = new bool[fr.w * fr.h];
            for (int y = 0; y < fr.h; y++)
            for (int x = 0; x < fr.w; x++)
                own[y * fr.w + x] = ids.Contains(label[(fr.y0 + y) * W + fr.x0 + x]);
            // its soft edge pixels too (not opaque, within 2 px of the piece)
            var grown = Dilate(own, fr.w, fr.h, 2);
            fr.mask = new bool[own.Length];
            for (int y = 0; y < fr.h; y++)
            for (int x = 0; x < fr.w; x++)
            {
                int l = y * fr.w + x, i = (fr.y0 + y) * W + fr.x0 + x;
                fr.mask[l] = own[l] || (grown[l] && label[i] == 0 && A[i] > 0f);
            }
            fr.any = true;

            // body measures (the blue weapon is left out)
            long sumX = 0; int n = 0;
            for (int pass = 0; pass < 3; pass++)
            for (int y = 0; y < fr.h; y++)
            for (int x = 0; x < fr.w; x++)
            {
                int l = y * fr.w + x, i = (fr.y0 + y) * W + fr.x0 + x;
                if (!own[l] || A[i] <= 0.5f) continue;
                bool blue = IsWeapon(R[i], G[i], B[i]);
                int gx = fr.x0 + x, gy = fr.y0 + y;
                if (pass == 0)
                {
                    if (gy > fr.peakY) { fr.peakY = gy; fr.peakX = gx; }
                    if (blue) continue;
                    if (gy < fr.lowest) fr.lowest = gy;
                    if (gy > fr.top) fr.top = gy;
                }
                else if (pass == 1)
                {
                    if (!blue && gy < fr.lowest + 0.4f * (fr.top - fr.lowest)) { sumX += gx; n++; }
                }
                else if (blue)
                {
                    // the weapon's tip: its pixel farthest from the chest (works for a thrust, a raised blade, ...)
                    float cx = n > 0 ? sumX / (float)n + 0.5f : fr.x0 + fr.w / 2f, cy = (fr.lowest + fr.top) * 0.5f;
                    float d = (gx - cx) * (gx - cx) + (gy - cy) * (gy - cy);
                    if (!fr.hasTip || d > fr.tipDist) { fr.hasTip = true; fr.tipX = gx; fr.tipY = gy; fr.tipDist = d; }
                }
            }
            fr.lowCx = n > 0 ? sumX / (float)n + 0.5f : fr.x0 + fr.w / 2f;
        }

        var restFrame = frames.FirstOrDefault(f => f.orig == spec.rest && f.any) ?? frames.FirstOrDefault(f => f.any);
        if (restFrame == null) { log.Add($"  ⚠ {spec.anim}: no art found"); return null; }

        // ---- scale: the rest pose (the one closest to Idle) gets the Idle body height
        float restHeight = restFrame.top - restFrame.lowest + 1;
        if (spec.anim == HeroAnimation.Idle) idleHeight = restHeight;
        float k = spec.scale > 0f ? bodyPx / idleHeight * spec.scale : bodyPx / restHeight;
        if (bodyPx != TargetBodyPx) k = Mathf.Min(k, 1f);   // menu art: never blown up past the source

        // ---- ground line per grid row (lowest body pixel: airborne frames stay airborne)
        var baseline = new int[spec.rows];
        for (int r = 0; r < spec.rows; r++)
        {
            var inRow = frames.Where(f => f.any && f.row == r).ToList();
            baseline[r] = inRow.Count > 0 ? inRow.Min(f => f.lowest) : 0;
        }
        // the body's horizontal anchor: where the rest pose's legs stand, relative to its cell
        float offX = restFrame.lowCx - (restFrame.col + 0.5f) * cw;

        var kept = spec.frames ?? Enumerable.Range(1, frames.Length).ToList();
        if (spec.pingpong && kept.Count > 2) kept = kept.Concat(Enumerable.Reverse(kept).Skip(1).Take(kept.Count - 2)).ToList();
        var list = new List<Out>();
        int fireAt = spec.anim == HeroAnimation.RangedAttack && spec.events.TryGetValue("Fire", out int fire) ? fire : -1;
        foreach (int orig in kept)
        {
            var fr = frames.FirstOrDefault(f => f.orig == orig);
            if (fr == null || !fr.any) { log.Add($"  ⚠ {spec.anim}: frame {orig} is empty, skipped"); continue; }
            float ax = spec.feetAnchor ? fr.lowCx : (fr.col + 0.5f) * cw + offX;
            // anchor = ground: every frame on its own lowest pixel (a RIFE'd sheet mixes frames drawn at different heights in one row)
            float ay = spec.groundAnchor ? fr.lowest : baseline[fr.row];
            var o = Resample(fr, k, ax, ay, W, R, G, B, A);
            o.anim = spec.anim;
            o.index = list.Count;
            list.Add(o);

            // the beam leaves from the weapon tip of the Fire frame (events count clip positions, 1-based);
            // a weapon that isn't crystal (a wooden staff, a bow) has no tip found: use the top of the raised pose
            if (list.Count == fireAt)
            {
                int tx = fr.hasTip ? fr.tipX : fr.peakX, ty = fr.hasTip ? fr.tipY : fr.peakY;
                firePoint = new Vector2((tx + 1 - ax) * k / PixelsPerUnit, (ty + 0.5f - ay) * k / PixelsPerUnit);
                if (!fr.hasTip) log.Add($"  {spec.anim}: no crystal weapon found, the shot leaves from the top of the pose");
            }
        }
        if (spec.flip)
            foreach (var o in list)
            {
                for (int y = 0; y < o.h; y++) Array.Reverse(o.px, y * o.w, o.w);
                o.pivot.x = o.w - o.pivot.x;
            }
        if (spec.flip && firePoint.HasValue) firePoint = new Vector2(-firePoint.Value.x, firePoint.Value.y);
        string scaleNote = Mathf.Abs(k * idleHeight / bodyPx - 1f) > 0.02f ? $" (×{k * idleHeight / bodyPx:0.00} vs Idle)" : "";
        log.Add($"  read {spec.anim}: {list.Count} frames{scaleNote}");
        return list;
    }

    /// <summary>Area-filtered downscale of one frame (premultiplied, so no dark or green halos).</summary>
    static Out Resample(Frame fr, float k, float ax, float ay, int W, float[] R, float[] G, float[] B, float[] A)
    {
        int dw = Mathf.CeilToInt(fr.w * k) + 2, dh = Mathf.CeilToInt(fr.h * k) + 2;
        int taps = Mathf.Max(2, Mathf.CeilToInt(1f / k));
        var pr = new float[dw * dh]; var pg = new float[dw * dh]; var pb = new float[dw * dh]; var pa = new float[dw * dh];

        void Sample(float sx, float sy, ref float r, ref float g, ref float b, ref float a)
        {
            // bilinear on pixel centers, frame pixels only
            float fx = sx - fr.x0 - 0.5f, fy = sy - fr.y0 - 0.5f;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            for (int j = 0; j < 2; j++)
            for (int i = 0; i < 2; i++)
            {
                int lx = x0 + i, ly = y0 + j;
                if (lx < 0 || ly < 0 || lx >= fr.w || ly >= fr.h || !fr.mask[ly * fr.w + lx]) continue;
                float wgt = (i == 0 ? 1f - tx : tx) * (j == 0 ? 1f - ty : ty);
                int s = (fr.y0 + ly) * W + fr.x0 + lx;
                float al = A[s] * wgt;
                r += R[s] * al; g += G[s] * al; b += B[s] * al; a += al;
            }
        }

        for (int dy = 0; dy < dh; dy++)
        for (int dx = 0; dx < dw; dx++)
        {
            float r = 0, g = 0, b = 0, a = 0;
            for (int ty = 0; ty < taps; ty++)
            for (int tx = 0; tx < taps; tx++)
            {
                float sx = fr.x0 + (dx - 1 + (tx + 0.5f) / taps) / k;
                float sy = fr.y0 + (dy - 1 + (ty + 0.5f) / taps) / k;
                Sample(sx, sy, ref r, ref g, ref b, ref a);
            }
            float n = taps * taps;
            int d = dy * dw + dx;
            pr[d] = r / n; pg[d] = g / n; pb[d] = b / n; pa[d] = a / n;
        }

        // trim to the visible pixels
        int minX = dw, minY = dh, maxX = -1, maxY = -1;
        for (int y = 0; y < dh; y++)
        for (int x = 0; x < dw; x++)
            if (pa[y * dw + x] > 0.004f) { minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y); }
        if (maxX < 0) { minX = minY = 0; maxX = maxY = 0; }
        int ow = maxX - minX + 1, oh = maxY - minY + 1;
        var px = new Color32[ow * oh];
        var known = new bool[ow * oh];
        for (int y = 0; y < oh; y++)
        for (int x = 0; x < ow; x++)
        {
            int d = (y + minY) * dw + x + minX;
            float a = pa[d];
            if (a <= 0.004f) continue;
            px[y * ow + x] = new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(pr[d] / a) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(pg[d] / a) * 255f),
                                         (byte)Mathf.RoundToInt(Mathf.Clamp01(pb[d] / a) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
            known[y * ow + x] = true;
        }
        Bleed(px, known, ow, oh, 3);

        // anchor (continuous source coordinates) → output pixels
        var pivot = new Vector2((ax - fr.x0) * k + 1f - minX, (ay - fr.y0) * k + 1f - minY);
        return new Out { px = px, w = ow, h = oh, pivot = pivot };
    }

    /// <summary>Gives see-through pixels next to the art its colour (alpha stays 0), so filtering never pulls in black.</summary>
    static void Bleed(Color32[] px, bool[] known, int w, int h, int passes)
    {
        for (int p = 0; p < passes; p++)
        {
            var add = new List<(int, Color32)>();
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (known[i]) continue;
                int r = 0, g = 0, b = 0, n = 0;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h || !known[ny * w + nx]) continue;
                    var c = px[ny * w + nx]; r += c.r; g += c.g; b += c.b; n++;
                }
                if (n > 0) add.Add((i, new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 0)));
            }
            foreach (var (i, c) in add) { px[i] = c; known[i] = true; }
        }
    }

    static bool[] Dilate(bool[] m, int w, int h, int radius)
    {
        var a = new bool[m.Length];
        for (int y = 0; y < h; y++)
        {
            int run = -1;   // last set x
            for (int x = 0; x < w; x++) { if (m[y * w + x]) run = x; if (run >= 0 && x - run <= radius) a[y * w + x] = true; }
            run = int.MaxValue;
            for (int x = w - 1; x >= 0; x--) { if (m[y * w + x]) run = x; if (run != int.MaxValue && run - x <= radius) a[y * w + x] = true; }
        }
        var b = new bool[m.Length];
        for (int x = 0; x < w; x++)
        {
            int run = -1;
            for (int y = 0; y < h; y++) { if (a[y * w + x]) run = y; if (run >= 0 && y - run <= radius) b[y * w + x] = true; }
            run = int.MaxValue;
            for (int y = h - 1; y >= 0; y--) { if (a[y * w + x]) run = y; if (run != int.MaxValue && run - y <= radius) b[y * w + x] = true; }
        }
        return b;
    }

    // ================================================================== atlas

    /// <summary>Shelf packing, tallest first. Returns the atlas size (width 2048 when it fits, else 4096).</summary>
    static (int w, int h) Pack(List<Out> outs)
    {
        long area = outs.Sum(o => (long)(o.w + Pad) * (o.h + Pad));
        int width = area < 2048L * 1900 ? 2048 : 4096;
        int x = Pad, y = Pad, shelf = 0;
        foreach (var o in outs.OrderByDescending(o => o.h))
        {
            if (x + o.w + Pad > width) { x = Pad; y += shelf + Pad; shelf = 0; }
            o.placed = new RectInt(x, y, o.w, o.h);
            x += o.w + Pad;
            shelf = Math.Max(shelf, o.h);
        }
        int height = y + shelf + Pad;
        height = (height + 3) / 4 * 4;   // block compression wants multiples of 4
        return (width, height);
    }

    static void SliceAtlas(string path, string hero, List<Out> outs, int maxSize)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.maxTextureSize = maxSize;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.npotScale = TextureImporterNPOTScale.None;

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var dp = factory.GetSpriteEditorDataProviderFromObject(importer);
        dp.InitSpriteEditorDataProvider();
        // keep sprite IDs of frames that already exist, so references survive a re-import
        var old = dp.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);
        var rects = outs.Select(o => new SpriteRect
        {
            name = SpriteName(hero, o),
            rect = new Rect(o.placed.x, o.placed.y, o.w, o.h),
            alignment = SpriteAlignment.Custom,
            pivot = new Vector2(o.pivot.x / o.w, o.pivot.y / o.h),
            spriteID = old.TryGetValue(SpriteName(hero, o), out var id) ? id : GUID.Generate(),
        }).ToArray();
        dp.SetSpriteRects(rects);
        dp.GetDataProvider<ISpriteNameFileIdDataProvider>()?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
        dp.Apply();
        importer.SaveAndReimport();
    }

    // ================================================================== preview

    /// <summary>Every animation as a row, frames standing on one red ground line, on a dark background.</summary>
    static void WritePreview(string path, Dictionary<HeroAnimation, (Spec spec, List<Out> frames)> result)
    {
        const float s = 0.5f;
        int cell = Mathf.CeilToInt(480 * s), rowH = Mathf.CeilToInt(460 * s);
        int cols = result.Values.Max(v => v.frames.Count), rows = result.Count;
        int W = cols * cell, H = rows * rowH;
        var px = Enumerable.Repeat(new Color32(38, 34, 52, 255), W * H).ToArray();
        int r = 0;
        foreach (var kv in result.OrderBy(k => (int)k.Key))
        {
            int groundY = H - (r + 1) * rowH + Mathf.RoundToInt(70 * s);
            for (int x = 0; x < W; x++) px[groundY * W + x] = new Color32(200, 60, 60, 255);
            for (int c = 0; c < kv.Value.frames.Count; c++)
            {
                var o = kv.Value.frames[c];
                int ox = c * cell + cell / 2 - Mathf.RoundToInt(o.pivot.x * s);
                int oy = groundY - Mathf.RoundToInt(o.pivot.y * s);
                int ow = Mathf.CeilToInt(o.w * s), oh = Mathf.CeilToInt(o.h * s);
                for (int y = 0; y < oh; y++)
                for (int x = 0; x < ow; x++)
                {
                    int tx = ox + x, ty = oy + y;
                    if (tx < 0 || ty < 0 || tx >= W || ty >= H) continue;
                    var p = o.px[Mathf.Min(o.h - 1, (int)(y / s)) * o.w + Mathf.Min(o.w - 1, (int)(x / s))];
                    if (p.a == 0) continue;
                    var d = px[ty * W + tx];
                    float a = p.a / 255f;
                    px[ty * W + tx] = new Color32((byte)(d.r + (p.r - d.r) * a), (byte)(d.g + (p.g - d.g) * a), (byte)(d.b + (p.b - d.b) * a), 255);
                }
            }
            r++;
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }
}
