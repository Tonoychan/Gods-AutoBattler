using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Tools > Heroes > Generate Roster Heroes
/// Turns the sprite sheets in Assets/SpriteSheets into heroes: slices each sheet into a 6-column grid
/// (rows found from the art), builds the HeroDefinition with the standard animation rows, creates the hero's
/// unique skill from the "Top 60" sheet (Hindu Gods &amp; Goddesses.xlsx) and its prefab.
/// Existing heroes and skills are kept unless overwrite is on.
/// </summary>
public static partial class RosterHeroGenerator
{
    const string SheetDir = "Assets/SpriteSheets";
    const string DefDir = "Assets/Heroes/Definitions";
    const string SkillDir = "Assets/Heroes/Skills";
    const string EffectDir = "Assets/Heroes/StatusEffects";
    const string Fx = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/";
    const int Columns = 6;
    const int ExpectedRows = 17;
    const int Pad = 4;

    /// <summary>Sheet file prefix -> hero asset / display name.</summary>
    public static readonly (string sheet, string hero)[] Roster =
    {
        ("Agni", "Agni"), ("Annapurna", "Annapurna"), ("Bhudevi", "Bhudevi"), ("Chandra", "Chandra"), ("Ganga", "Ganga"),
        ("Indra", "Indra"), ("Kali", "Kali"), ("Kamadeva", "Kamadeva"), ("Krishna", "Krishna"), ("Kubera", "Kubera"),
        ("Radha", "Radha"), ("Ram", "Rama"), ("Rukmini", "Rukmini"), ("Sita", "Sita"), ("Surya", "Surya"),
        ("Varuna", "Varuna"), ("Vayu", "Vayu"), ("Vishvakarma", "Vishvakarma"), ("Yama", "Yama"), ("Yamuna", "Yamuna"),
    };

    static bool overwrite;
    static readonly List<string> report = new List<string>();

    [MenuItem("Tools/Heroes/Generate Roster Heroes/Create Missing")]
    static void CreateMissing() => Debug.Log(Generate(false));

    [MenuItem("Tools/Heroes/Generate Roster Heroes/Overwrite All")]
    static void OverwriteAll()
    {
        if (EditorUtility.DisplayDialog("Overwrite roster heroes?", "Re-slices the sheets and resets these 20 heroes, their unique skills and effects. Your edits to them are lost.", "Overwrite", "Cancel"))
            Debug.Log(Generate(true));
    }

    public static string Generate(bool overwriteExisting, bool slice = true, bool heroes = true, bool skills = true, bool prefabs = true)
    {
        overwrite = overwriteExisting;
        report.Clear();
        if (slice)
            foreach (var (sheet, _) in Roster) Slice(sheet);
        Dictionary<string, SkillDefinition> uniques = skills ? BuildSkills() : new Dictionary<string, SkillDefinition>();
        AssetDatabase.SaveAssets();
        if (heroes)
            foreach (var (sheet, hero) in Roster) BuildHero(sheet, hero, uniques.TryGetValue(hero, out var s) ? s : null);
        AssetDatabase.SaveAssets();
        if (prefabs)
            foreach (var (_, hero) in Roster)
            {
                var def = AssetDatabase.LoadAssetAtPath<HeroDefinition>($"{DefDir}/{hero}.asset");
                if (def != null) HeroCreatorWindow.CreateOrUpdatePrefab(def);
            }
        return "Roster heroes:\n" + string.Join("\n", report);
    }

    // ================================================================================== slicing

    /// <summary>Rows of art, top to bottom (Unity pixel coords: top > bottom).</summary>
    public static List<(int top, int bottom)> FindRows(Texture2D tex)
    {
        var px = tex.GetPixels32();
        int w = tex.width, h = tex.height;
        var counts = new int[h];
        for (int y = 0; y < h; y++)
        {
            int c = 0;
            for (int x = 0; x < w; x++) if (px[y * w + x].a > 40) c++;
            counts[y] = c;
        }
        var bands = new List<(int top, int bottom)>();
        int start = -1;
        for (int y = h - 1; y >= -1; y--)
        {
            bool on = y >= 0 && counts[y] > 2;
            if (on && start < 0) start = y;
            if (!on && start >= 0) { bands.Add((start, y + 1)); start = -1; }
        }
        bands.RemoveAll(b => b.top - b.bottom < 24);              // sparkles between rows

        // two rows touching: split tall bands at their emptiest line near the middle
        float pitch = h / (float)ExpectedRows;
        for (int i = 0; i < bands.Count; i++)
        {
            var b = bands[i];
            if (b.top - b.bottom < pitch * 1.5f) continue;
            int mid = (b.top + b.bottom) / 2, best = mid;
            for (int y = mid - (int)(pitch * 0.35f); y <= mid + (int)(pitch * 0.35f); y++)
                if (y > b.bottom && y < b.top && counts[y] < counts[best]) best = y;
            bands[i] = (b.top, best + 1);
            bands.Insert(i + 1, (best - 1, b.bottom));
        }
        return bands;
    }

    static void Slice(string sheet)
    {
        string path = $"{SheetDir}/{sheet}_SpriteSheet.png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) { report.Add($"  {sheet}: sheet not found"); return; }
        bool sliced = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Any(s => s.name == $"{sheet}_r01_c0");
        if (sliced && !overwrite) { report.Add($"  {sheet}: already sliced"); return; }

        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(path));
        var rows = FindRows(tex);
        int cw = tex.width / Columns;
        var px = tex.GetPixels32();

        var rects = new List<SpriteRect>();
        for (int r = 0; r < rows.Count; r++)
        {
            int above = r > 0 ? (rows[r - 1].bottom + rows[r].top) / 2 : tex.height - 1;
            int below = r < rows.Count - 1 ? (rows[r].bottom + rows[r + 1].top) / 2 : 0;
            int top = Mathf.Min(above, rows[r].top + Pad);
            int bottom = Mathf.Max(below, rows[r].bottom - Pad);
            int height = top - bottom + 1;
            for (int c = 0; c < Columns; c++)
            {
                if (!HasArt(px, tex.width, c * cw, cw, rows[r].bottom, rows[r].top)) continue;   // the last row is short
                rects.Add(new SpriteRect
                {
                    name = $"{sheet}_r{r + 1:00}_c{c}",
                    rect = new Rect(c * cw, bottom, cw, height),
                    alignment = SpriteAlignment.Custom,
                    pivot = new Vector2(0.5f, (rows[r].bottom - bottom) / (float)height),
                    spriteID = GUID.Generate(),
                });
            }
        }
        Object.DestroyImmediate(tex);

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.maxTextureSize = 4096;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var dp = factory.GetSpriteEditorDataProviderFromObject(importer);
        dp.InitSpriteEditorDataProvider();
        dp.SetSpriteRects(rects.ToArray());
        var names = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
        names?.SetNameFileIdPairs(rects.Select(x => new SpriteNameFileIdPair(x.name, x.spriteID)));
        dp.Apply();
        importer.SaveAndReimport();
        report.Add($"  {sheet}: sliced {rows.Count} rows, {rects.Count} frames" + (rows.Count != ExpectedRows ? $"  ⚠ expected {ExpectedRows} rows" : ""));
    }

    static bool HasArt(Color32[] px, int w, int x0, int cw, int y0, int y1)
    {
        int n = 0;
        for (int y = y0; y <= y1; y += 2)
            for (int x = x0; x < x0 + cw; x += 2)
                if (px[y * w + x].a > 40 && ++n > 40) return true;
        return false;
    }

    // ================================================================================== hero definitions

    static void BuildHero(string sheet, string heroName, SkillDefinition unique)
    {
        string path = $"{DefDir}/{heroName}.asset";
        var def = AssetDatabase.LoadAssetAtPath<HeroDefinition>(path);
        bool fresh = def == null;
        // a hero with production art (Tools/Heroes/Import Production Sprites) has no old sheet to rebuild from
        bool production = ProductionSpriteImporter.LatestFolders().Any(f => ProductionSpriteImporter.ParseFolder(f).hero == heroName);
        if (!fresh && (!overwrite || production))
        {
            if (def.skills.unique == null && unique != null) { def.skills.unique = unique; EditorUtility.SetDirty(def); }
            report.Add($"  {heroName}: definition kept");
            return;
        }
        if (fresh)
        {
            def = ScriptableObject.CreateInstance<HeroDefinition>();
            AssetDatabase.CreateAsset(def, path);
        }

        var sprites = AssetDatabase.LoadAllAssetsAtPath($"{SheetDir}/{sheet}_SpriteSheet.png").OfType<Sprite>()
                                   .ToDictionary(s => s.name, s => s);
        Sprite F(int row, int col) => sprites.TryGetValue($"{sheet}_r{row:00}_c{col}", out var s) ? s : null;
        HeroFrame Fr(int row, int col, int hold = 1) => new HeroFrame(F(row, col), hold);

        def.displayName = heroName;
        def.maxHealth = 100;
        def.baseStats = new HeroStats(10, 5, 10, 5, 10, 5);
        def.skills = new SkillLoadout { unique = unique, equipped = new SkillDefinition[SkillLoadout.EquipSlotCount] };
        def.visualScale = 2f;
        def.hudOffsetX = 0.1f;
        def.firePoint = new Vector2(0.6f, 0.74f);

        // same rows as the first ten heroes: 1 idle, 5-7 fall / get up, 13 ranged, 14 melee
        def.animations = new List<HeroAnimationFrames>
        {
            Anim(HeroAnimation.Idle, 8, new[] { Fr(1, 0), Fr(1, 1), Fr(1, 2), Fr(1, 3), Fr(1, 4), Fr(1, 5, 2) }),
            Anim(HeroAnimation.Attack, 14, new[] { Fr(14, 0), Fr(14, 1), Fr(14, 2), Fr(14, 3), Fr(14, 4), Fr(14, 5, 2) }, ("Strike", 3)),
            Anim(HeroAnimation.Hit, 10, new[] { Fr(5, 2), Fr(7, 1), Fr(7, 2, 2) }),
            Anim(HeroAnimation.Death, 10, new[] { Fr(5, 2), Fr(5, 3), Fr(5, 4), Fr(5, 5), Fr(6, 0), Fr(6, 1), Fr(6, 2), Fr(6, 3), Fr(6, 4), Fr(6, 5), Fr(7, 0, 2) }),
            Anim(HeroAnimation.RangedAttack, 10, new[] { Fr(13, 0), Fr(13, 1), Fr(13, 2, 3), Fr(13, 3), Fr(13, 4, 4), Fr(13, 5, 2) },
                 ("ChargeStart", 1), ("Fire", 3), ("EndBeam", 5)),
        };
        int missing = def.animations.Sum(a => a.frames.Count(f => f.sprite == null));
        EditorUtility.SetDirty(def);
        report.Add($"  {heroName}: definition {(fresh ? "created" : "overwritten")}" + (unique != null ? $", unique: {unique.DisplayName}" : "  ⚠ no unique skill") +
                   (missing > 0 ? $"  ⚠ {missing} frames missing" : ""));
    }

    static HeroAnimationFrames Anim(HeroAnimation anim, float fps, HeroFrame[] frames, params (string name, int frame)[] events) => new HeroAnimationFrames
    {
        animation = anim,
        fps = fps,
        frames = frames.ToList(),
        events = events.Select(e => new HeroAnimationEvent { name = e.name, frame = e.frame }).ToList(),
    };

    // ================================================================================== unique skills

    static Dictionary<string, SkillDefinition> BuildSkills()
    {
        var map = new Dictionary<string, SkillDefinition>();
        var bind = AssetDatabase.LoadAssetAtPath<StatusEffectDefinition>($"{EffectDir}/Bind.asset");
        var charm = AssetDatabase.LoadAssetAtPath<StatusEffectDefinition>($"{EffectDir}/Charm.asset");
        var blind = AssetDatabase.LoadAssetAtPath<StatusEffectDefinition>($"{EffectDir}/Equip/Blind.asset");

        // ---------------- effects ----------------
        var bloodthirst = Eff("Bloodthirst", "Bloodthirst", EffectKind.Buff, "BTH", "#c0001a", 1, "+20% ATK per stack for the rest of the cycle (no stack limit).",
                              new[] { Stat(HeroStatType.Attack, 20) }, whole: true, stacks: 999, vfx: "Eerie/CFXR2 Skull Head Alt", vfxSize: 0.3f);
        var agniPariksha = Eff("AgniPariksha", "Agni Pariksha", EffectKind.Buff, "AGP", "#ffb347", 1, "Immune to all debuffs until her next turn.",
                               new StatusEffectComponent[] { new ImmunityComponent { allDebuffs = true } }, turns: true, vfx: "Fire/CFXR3 Hit Fire B (Air)", vfxSize: 0.3f);
        var purity = Eff("FireTested", "Fire-Tested", EffectKind.Buff, "PUR", "#ffd27a", 1, "Reflects 20% of magical damage taken to the attacker.",
                         new StatusEffectComponent[] { new ReflectDamageComponent { appliesTo = DamageFilter.Magical, percent = 20 } }, whole: true, removable: false);
        var devotion = Eff("EternalDevotion", "Eternal Devotion", EffectKind.Buff, "DEV", "#ff7ab8", 1, "+5% damage dealt this round.",
                           new StatusEffectComponent[] { new DamageDealtModifierComponent { appliesTo = DamageFilter.All, percent = 5 } });
        var royal = Eff("RoyalBlessing", "Royal Blessing", EffectKind.Buff, "RYL", "#ffd700", 1, "+10% max HP per stack (healed by the same amount), up to +20%.",
                        new StatusEffectComponent[] { new MaxHealthModifierComponent { percent = 10, healByGain = true } }, whole: true, stacks: 2,
                        vfx: "Light/CFXR3 Hit Light B (Air)", vfxSize: 0.3f);
        var waxing = Eff("WaxingMoon", "Waxing Moon", EffectKind.Buff, "MON", "#cfd8ff", 1, "+5% magical damage per stack, up to 8 stacks (full moon).",
                         new StatusEffectComponent[] { new DamageDealtModifierComponent { appliesTo = DamageFilter.Magical, percent = 5 } }, whole: true, stacks: 8);
        var sacredBurn = Eff("SacredFlame", "Sacred Flame", EffectKind.Debuff, "SFL", "#ff5a1a", 3, "Burns for 10% of Agni's ATK as magical damage each round. Stacks up to 3.",
                             new[] { Dot(DamageType.Magical, 0.10f) }, stacks: 3, vfx: "Fire/CFXR3 Hit Fire B (Air)", vfxSize: 0.3f);
        var swiftWind = Eff("SwiftWind", "Swift Wind", EffectKind.Buff, "WND", "#bff5ff", 1, "+25% chance to dodge any attack, physical or magical.",
                            new StatusEffectComponent[] { new DodgeModifierComponent { dodgeChance = 25 } }, whole: true, removable: false);
        var forge = Eff("DivineForge", "Divine Forge", EffectKind.Buff, "FRG", "#d9a441", 1, "+15% armour and +10% physical damage per stack, up to 3 stacks.",
                        new StatusEffectComponent[] { Stat(HeroStatType.Armour, 15), new DamageDealtModifierComponent { appliesTo = DamageFilter.Physical, percent = 10 } },
                        whole: true, stacks: 3, vfx: "Impacts/CFXR2 Ground Hit", vfxSize: 0.25f);
        var darkCurrent = Eff("DarkCurrent", "Dark Current", EffectKind.Debuff, "DRK", "#3a3f8f", 2, "-50% healing received.",
                              new StatusEffectComponent[] { new HealingReceivedComponent { percent = -50 } }, vfx: "Liquids/CFXR Water Splash (Smaller)", vfxSize: 0.3f);
        var endurance = Eff("EarthsEndurance", "Earth's Endurance", EffectKind.Buff, "ERT", "#8a6b3a", 1, "-25% physical damage taken.",
                            new StatusEffectComponent[] { new DamageTakenModifierComponent { appliesTo = DamageFilter.Physical, percent = -25 } }, whole: true, removable: false);
        var embrace = Eff("EarthsEmbrace", "Earth's Embrace", EffectKind.Buff, "EMB", "#a8865a", 1, "-5% physical damage taken while Bhudevi is alive.",
                          new StatusEffectComponent[] { new DamageTakenModifierComponent { appliesTo = DamageFilter.Physical, percent = -5 } }, whole: true, removable: false,
                          auraOfCaster: true);

        // ---------------- skills ----------------
        map["Kali"] = Skill("Bloodthirst", "#c0001a", "When her team defeats an enemy: +20% ATK (stacks, no limit) and heals 15% of her max HP.",
                            new HeroFallsTrigger { watch = FallWatch.EnemyFalls }, Self(), SkillDelivery.Instant, V("Eerie/CFXR2 Skull Head Alt", 0.4f),
                            Apply(bloodthirst), Heal(15));
        map["Rama"] = Skill("Kodanda Arrow", "#7ad7ff", "20% chance on each attack: fires an arrow that never misses, deals 180% physical damage and ignores all armour.",
                            AfterAttack(20), AttackTarget(), SkillDelivery.Ranged, V("Impacts/CFXR Impact Glowing HDR (Blue)", 0.4f),
                            new DamageAction { damageType = DamageType.Physical, amount = new SkillAmount(ValueSource.CasterStat, HeroStatType.Attack, 1.8f),
                                               canDodge = false, armourPenetrationPercent = 100 });
        map["Krishna"] = Skill("Sudarshana Chakra", "#ffd34a", "25% chance each round: throws a chakra that bounces between up to 4 enemies for 20% magical damage per hit.",
                               OnTurn(25), Enemies(TargetCount.Several, TargetPick.Random, 4), SkillDelivery.Instant,
                               V("Sword Trails/Plain/CFXR4 Sword Trail PLAIN (360 Thin Spiral)", 0.3f),
                               Dmg(DamageType.Magical, 0.2f, HeroStatType.Intelligence));
        var sita = Skill("Agni Pariksha", "#ffb347", "30% chance each round: immune to debuffs until her next turn. Passive: always reflects 20% of magical damage taken.",
                         OnTurn(30), Self(), SkillDelivery.Instant, V("Fire/CFXR3 Hit Fire B (Air)", 0.45f), Apply(agniPariksha, 1));
        if (sita != null) { sita.passiveEffect = purity; EditorUtility.SetDirty(sita); }
        map["Sita"] = sita;
        map["Radha"] = Skill("Eternal Devotion", "#ff7ab8", "Every round: heals the ally with the highest attack for 5% of their max HP and gives them +5% damage for that round.",
                             OnTurn(100), Allies(TargetCount.One, TargetPick.HighestAttack), SkillDelivery.Instant, V("Misc/CFXR2 Broken Heart", 0.3f),
                             Heal(5), Apply(devotion, 1));
        map["Rukmini"] = Skill("Royal Blessing", "#ffd700", "15% chance each round: all allies gain +10% max HP and heal by the same amount (up to +20%).",
                               OnTurn(15), Allies(TargetCount.All), SkillDelivery.Instant, null, Apply(royal));
        map["Surya"] = Skill("Blazing Dawn", "#ffcf40", "20% chance on each attack: blinds the target, it misses all its attacks for 2 rounds.",
                             AfterAttack(20), AttackTarget(), SkillDelivery.Instant, V("Misc/CFXR Flash", 0.4f), Apply(blind, 2));
        map["Chandra"] = Skill("Waxing Moon", "#cfd8ff", "40% chance each round: +5% magical damage (up to 8 stacks). At 8 stacks (full moon), heals all allies for 20% max HP once.",
                               OnTurn(40), Self(), SkillDelivery.Instant, V("Magic Misc/CFXR4 Falling Stars", 0.3f),
                               Apply(waxing), new HealTeamAtStacksAction { effect = waxing, stacks = 8, healPercent = 20 });
        map["Indra"] = Skill("Vajra", "#7ad7ff", "20% chance on each attack: lightning chains to 3 enemies for 130% magical damage each, 10% chance to strike a second time.",
                             AfterAttack(20), Enemies(TargetCount.Several, TargetPick.Random, 3), SkillDelivery.Instant,
                             V("Electric/CFXR3 Hit Electric C (Air)", 0.45f, shake: true), Dmg(DamageType.Magical, 1.3f, HeroStatType.Intelligence, again: 10));
        map["Agni"] = Skill("Sacred Flame", "#ff5a1a", "40% chance on each attack: Burn for 10% of Agni's attack as magical damage per round for 3 rounds (stacks up to 3).",
                            AfterAttack(40), AttackTarget(), SkillDelivery.Instant, null, Apply(sacredBurn));
        map["Vayu"] = Skill("Swift Wind", "#bff5ff", "Always: 25% chance to dodge an incoming attack, physical or magical.",
                            new PassiveTrigger(), Self(), SkillDelivery.Instant, null, Apply(swiftWind));
        map["Varuna"] = Skill("Noose of Varuna", "#3fa9f5", "20% chance each round: binds the enemy with the highest attack so it can't attack for 1 round.",
                              OnTurn(20), Enemies(TargetCount.One, TargetPick.HighestAttack), SkillDelivery.Instant, null, Apply(bind, 1));
        map["Yama"] = Skill("Death's Decree", "#8b0000", "When he attacks an enemy below 15% HP: instantly defeats it.",
                            AfterAttack(100), AttackTarget(), SkillDelivery.Instant, V("Eerie/CFXR2 Skull Head Alt", 0.45f, shake: true),
                            new ExecuteAction { healthPercent = 15 });
        map["Kubera"] = Skill("Treasure Vault", "#ffd34a", "40% chance each round: shield of 6% of his max HP; half of those times (20% overall) a random ally also gets a 3% shield. " +
                              "Each shield stacks up to 2 times.",
                              OnTurn(40), Self(), SkillDelivery.Instant, V("Misc/CFXR3 Hit Misc A", 0.3f),
                              new ShieldAction { amount = new SkillAmount(ValueSource.TargetMaxHealth, HeroStatType.Intelligence, 6f), maxStacks = 2 },
                              new ShieldAction { amount = new SkillAmount(ValueSource.TargetMaxHealth, HeroStatType.Intelligence, 3f), maxStacks = 2,
                                                 chancePercent = 50, randomAllyInstead = true });
        map["Kamadeva"] = Skill("Arrow of Desire", "#ff6fae", "20% chance on each attack: charms the target, it attacks its own ally for 1 round.",
                                AfterAttack(20), AttackTarget(), SkillDelivery.Instant, null, Apply(charm, 1));
        map["Vishvakarma"] = Skill("Divine Forge", "#d9a441", "At the start of the battle, and when his HP first drops below 75% and below 20%: all allies gain +15% armour and +10% physical damage (stacks up to 3).",
                                   new StartAndHealthTrigger { healthPercents = new List<float> { 75, 20 } }, Allies(TargetCount.All), SkillDelivery.Instant,
                                   V("Impacts/CFXR2 Ground Hit", 0.45f, SkillVfxStyle.Shockwave, "#d9a441"), Apply(forge));
        map["Ganga"] = Skill("Purifying Flow", "#5fd3ff", "25% chance each round: heals all allies for 8% max HP; healing above full HP becomes a shield.",
                             OnTurn(25), Allies(TargetCount.All), SkillDelivery.Instant, V("Liquids/CFXR Water Splash (Smaller)", 0.35f),
                             new HealAction { amount = new SkillAmount(ValueSource.TargetMaxHealth, HeroStatType.Intelligence, 8f), overflowToShield = true });
        map["Yamuna"] = Skill("Dark Current", "#3a3f8f", "60% chance on each attack: the target's healing received is cut by 50% for 2 rounds.",
                              AfterAttack(60), AttackTarget(), SkillDelivery.Instant, null, Apply(darkCurrent));
        var bhudevi = Skill("Earth's Endurance", "#8a6b3a", "Always: takes 25% less physical damage; while she is alive, all allies take 5% less physical damage.",
                            new PassiveTrigger(), new SkillTargeting { side = TargetSide.Allies, count = TargetCount.All, includeSelf = false },
                            SkillDelivery.Instant, null, Apply(embrace));
        if (bhudevi != null) { bhudevi.passiveEffect = endurance; EditorUtility.SetDirty(bhudevi); }
        map["Bhudevi"] = bhudevi;
        map["Annapurna"] = Skill("Endless Feast", "#9be36b", "End of each round: heals the ally with the lowest HP for 12% of their max HP.",
                                 new RoundEndTrigger(), Allies(TargetCount.One, TargetPick.LowestHealthPercent), SkillDelivery.Instant,
                                 V("Light/CFXR3 Hit Light B (Air)", 0.4f), Heal(12));

        return map;
    }

    // ================================================================================== helpers

    static GameObject Prefab(string rel)
    {
        if (string.IsNullOrEmpty(rel)) return null;
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(rel.StartsWith("Assets/") ? rel : Fx + rel + ".prefab");   // or a full path
        if (go == null) Debug.LogWarning($"RosterHeroGenerator: missing prefab {rel}");
        return go;
    }

    static T Load<T>(string path, out bool fresh) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        fresh = a == null;
        if (fresh)
        {
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
        }
        return a;
    }

    static StatusEffectDefinition Eff(string file, string name, EffectKind kind, string label, string hex, int duration, string desc,
                                      StatusEffectComponent[] comps, bool whole = false, int stacks = 1, bool control = false,
                                      bool turns = false, bool removable = true, string vfx = null, float vfxSize = 0.35f, bool auraOfCaster = false)
    {
        var e = Load<StatusEffectDefinition>($"{EffectDir}/{file}.asset", out bool fresh);
        if (!fresh && !overwrite) return e;
        e.displayName = name;
        e.description = desc;
        e.kind = kind;
        e.icon = null;
        e.shortLabel = label;
        e.color = Hex(hex);
        e.defaultDuration = Mathf.Max(1, duration);
        e.lastsWholeFight = whole;
        e.maxStacks = Mathf.Max(1, stacks);
        e.isControl = control;
        e.countsTurns = turns;
        e.removable = removable;
        e.endsWhenCasterFalls = auraOfCaster;
        e.applyVfx = Prefab(vfx);
        e.applyVfxSize = vfxSize;
        e.components = new List<StatusEffectComponent>(comps);
        EditorUtility.SetDirty(e);
        return e;
    }

    static SkillDefinition Skill(string name, string hex, string desc, SkillTrigger trigger, SkillTargeting targeting,
                                 SkillDelivery delivery, SkillVfx vfx, params SkillAction[] actions)
    {
        string file = new string(name.Where(char.IsLetterOrDigit).ToArray());
        var s = Load<SkillDefinition>($"{SkillDir}/{file}.asset", out bool fresh);
        if (!fresh && !overwrite) return s;     // kept, but still assigned to its hero
        s.displayName = name;
        s.description = desc;
        s.icon = null;
        s.color = Hex(hex);
        s.category = SkillCategory.Unique;
        s.type = SkillType.None;
        s.trigger = trigger;
        s.cooldownRounds = 0;
        s.maxUsesPerBattle = 0;
        s.resetsEachCycle = true;
        s.targeting = targeting;
        s.delivery = delivery;
        s.vfx = vfx ?? new SkillVfx();
        s.actions = actions.ToList();
        s.passiveEffect = null;
        EditorUtility.SetDirty(s);
        return s;
    }

    static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;

    static SkillVfx V(string prefab, float size, SkillVfxStyle style = SkillVfxStyle.None, string color = null, bool shake = false,
                      bool toward = false, bool tintSlam = false) => new SkillVfx
    {
        towardTargets = toward,
        tintSlam = tintSlam,
        style = style,
        impactPrefab = Prefab(prefab),
        impactPrefabSize = size,
        color = color != null ? Hex(color) : new Color(0, 0, 0, 0),
        cameraShake = shake || style == SkillVfxStyle.Shockwave,
        size = 1f,
    };

    static SkillTrigger AfterAttack(float chance) => new AttackTrigger { chancePercent = chance, everyNthAttack = 1 };
    static SkillTrigger OnTurn(float chance) => new ChanceTrigger { chancePercent = chance };

    static SkillTargeting Self() => new SkillTargeting { side = TargetSide.Self };
    static SkillTargeting AttackTarget() => new SkillTargeting { side = TargetSide.Enemies, count = TargetCount.One, pick = TargetPick.AttackTarget };
    static SkillTargeting Enemies(TargetCount count, TargetPick pick = TargetPick.BattleDefault, int number = 2) =>
        new SkillTargeting { side = TargetSide.Enemies, count = count, pick = pick, number = number };
    static SkillTargeting Allies(TargetCount count, TargetPick pick = TargetPick.Random, int number = 2) =>
        new SkillTargeting { side = TargetSide.Allies, count = count, pick = pick, number = number, includeSelf = true };

    static SkillAction Dmg(DamageType type, float mult, HeroStatType stat = HeroStatType.Attack, float pen = 0f, float again = 0f) =>
        new DamageAction { damageType = type, amount = new SkillAmount(ValueSource.CasterStat, stat, mult), armourPenetrationPercent = pen, strikeAgainChancePercent = again };
    static SkillAction Apply(StatusEffectDefinition fx, int rounds = 0) => new ApplyEffectAction { effect = fx, durationRounds = rounds };
    static SkillAction Heal(float percentOfMax) => new HealAction { amount = new SkillAmount(ValueSource.TargetMaxHealth, HeroStatType.Intelligence, percentOfMax) };

    static StatusEffectComponent Stat(HeroStatType stat, float percent) => new StatModifierComponent { stat = stat, percent = percent };
    static StatusEffectComponent Dot(DamageType type, float atkMultiplier) =>
        new DamageOverTimeComponent { amount = new SkillAmount(ValueSource.CasterStat, HeroStatType.Attack, atkMultiplier), damageType = type };
}
