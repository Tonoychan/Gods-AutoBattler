using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Heroes > Build Launch Roster: the 40 launch heroes ("Launch 40 Roles" in the heroes workbook) with their role,
/// attack style, stats and innate skill, and the 34 campaign enemies ("Enemies", Pick = 1) in Assets/Heroes/Enemies.
/// Running it again resets them to the numbers here. The other 20 heroes are switched off (HeroDefinition.seasonal);
/// they and the old innate skills keep their assets. New ones borrow another hero's art (artFrom) until theirs is made:
/// importing art for a hero should clear its artFrom. Docs/Roster.md lists every skill.
/// </summary>
public static partial class RosterHeroGenerator
{
    const string EnemyDir = "Assets/Heroes/Enemies";
    const HeroStatType ATK = HeroStatType.Attack, INT = HeroStatType.Intelligence;
    const DamageType Phys = DamageType.Physical, Magic = DamageType.Magical;

    enum Style { Melee, MeleeMagic, Arrow, Beam }

    [MenuItem("Tools/Heroes/Build Launch Roster")]
    static void BuildLaunchMenu()
    {
        if (EditorUtility.DisplayDialog("Build the launch roster?", "Resets the 40 launch heroes, the 34 campaign enemies and their skills to the numbers in LaunchRoster.cs.", "Build", "Cancel"))
            Debug.Log(BuildLaunchRoster());
    }

    public static string BuildLaunchRoster()
    {
        report.Clear();
        overwrite = true;
        if (!AssetDatabase.IsValidFolder(EnemyDir)) AssetDatabase.CreateFolder("Assets/Heroes", "Enemies");
        try
        {
            LaunchHeroes();
            Enemies40();
        }
        finally { overwrite = false; }
        foreach (var g in AssetDatabase.FindAssets("t:StatusEffectDefinition", new[] { EffectDir })) BorrowIcon(AssetDatabase.LoadAssetAtPath<StatusEffectDefinition>(AssetDatabase.GUIDToAssetPath(g)));
        foreach (var g in AssetDatabase.FindAssets("t:HeroDefinition", new[] { DefDir }))
        {
            var h = AssetDatabase.LoadAssetAtPath<HeroDefinition>(AssetDatabase.GUIDToAssetPath(g));
            if (h.skills.unique == null) continue;   // Hamsa
            h.seasonal = !launch.Contains(h.name);
            EditorUtility.SetDirty(h);
        }
        AssetDatabase.SaveAssets();
        var cat = LevelEditorWindow.RefreshCatalog();
        report.Add($"{cat.heroes.Count} heroes, {cat.seasonal.Count} seasonal, {cat.enemies.Count} enemies");
        return string.Join("\n", report);
    }

    /// <summary>An effect without an icon shows the one of an older effect that does the same kind of thing.</summary>
    static void BorrowIcon(StatusEffectDefinition e)
    {
        if (e.icon != null || e.components.Count == 0) return;
        string like = null;
        foreach (var c in e.components)
            like ??= c switch
            {
                TauntComponent => "Taunt", InterceptComponent => "Guard", SilenceComponent => "Silence", MissChanceComponent => "Blind",
                CritModifierComponent => "CriticalEye", SkillChanceComponent => "ArcaneFocus", RageComponent => "Executioner",
                HealOverTimeComponent => "Regeneration", HealingReceivedComponent => "HealBreak", DamageOverTimeComponent => "Burn",
                DamageTakenModifierComponent t => t.percent < 0f ? "IronSkin" : "HuntersMark",
                DamageDealtModifierComponent => "WarCry",
                StatModifierComponent s => s.percent < 0f ? "Weakness" : s.stat == HeroStatType.Speed ? "SwiftWind" : "WarCry",
                _ => null,
            };
        var from = like != null ? Status(like) : null;
        if (from == null || from.icon == null) return;
        e.icon = from.icon;
        EditorUtility.SetDirty(e);
    }

    /// <summary>Docs/Roster.md: every hero and campaign enemy with its role, stats and innate skill.</summary>
    [MenuItem("Tools/Heroes/Write Roster Document")]
    public static void WriteDocument()
    {
        var cat = GameCatalog.Instance;
        var sb = new System.Text.StringBuilder("# Roster\n\nWritten by Tools > Heroes > Write Roster Document; the numbers live in `Assets/Editor/Heroes/LaunchRoster.cs`.\n");
        void Table(string title, IEnumerable<HeroDefinition> list, bool enemies)
        {
            sb.Append($"\n## {title}\n\n| {(enemies ? "Enemy" : "Hero")} | Role | Attack | HP | ATK | INT | DEF | ARM | SPD | LUK | Innate skill | What it does |\n|---|---|---|---|---|---|---|---|---|---|---|---|\n");
            foreach (var h in list)
            {
                var s = h.baseStats;
                sb.Append($"| {h.displayName} | {h.role} | {(h.attackStyle == HeroAttackStyle.RangedOnly ? "Ranged" : "Melee")}, {(h.Magical ? "magical" : "physical")} | {h.maxHealth} | {s.attack} | {s.intelligence} | {s.defense} | {s.armour} | {s.speed} | {s.luck} | {(h.skills.unique != null ? h.skills.unique.DisplayName : "-")} | {(h.skills.unique != null ? h.skills.unique.description : "-")} |\n");
            }
        }
        Table($"Launch heroes ({cat.heroes.Count})", cat.heroes.OrderBy(h => h.role == HeroRole.Attacker ? 9 : (int)h.role).ThenBy(h => h.displayName), false);
        Table("Campaign enemies (34)", cat.enemies.OrderBy(h => h.displayName), true);
        sb.Append("\nEnemy stats are before the level's multiplier (x0.7 in 1-1 to about x5.7 in 10-10).\n\n## Switched off for now (seasonal)\n\n" + string.Join(", ", cat.seasonal.Select(h => h.displayName)) + "\n\n## Campaign\n\n| Level | Name | Enemies |\n|---|---|---|\n");
        var db = LevelDatabase.Instance;
        for (int i = 0; i < db.Count; i++)
            if (db.Get(i) is { } l && (l.number == 1 || l.number % 5 == 0)) sb.Append($"| {l.Id} | {l.title} | {string.Join(", ", l.enemies.Select(e => e.hero.displayName))} |\n");
        System.IO.File.WriteAllText("Docs/Roster.md", sb.ToString());
    }

    static readonly HashSet<string> launch = new HashSet<string>();
    /// <summary>Defined here (stats, innate skill) but switched off as seasonal: not one of the launch 40 (user, 2026-12-30).</summary>
    static readonly HashSet<string> NotAtLaunch = new HashSet<string> { "Maui" };

    // ================================================================================== heroes

    /// <summary>A role's stats at level 1: hp, main attack (ATK, or INT for magical), the other one, DEF, ARM, SPD, LUK.</summary>
    static (int hp, int main, int off, int def, int arm, int spd, int luk) Base(HeroRole role) => role switch
    {
        HeroRole.Tank => (130, 7, 3, 9, 9, 8, 5),
        HeroRole.Healer => (95, 9, 4, 5, 4, 10, 5),
        HeroRole.Support => (100, 9, 4, 5, 5, 12, 6),
        _ => (90, 13, 4, 4, 4, 11, 7),
    };

    /// <summary>One launch hero: its role's stats, the attack style's (melee +5 HP, +1 DEF; ranged +1 main attack), and its own touch.</summary>
    static void H(string id, string name, HeroRole role, Style style, string artFrom, SkillDefinition skill,
                  int hp = 0, int main = 0, int def = 0, int arm = 0, int spd = 0, int luk = 0)
    {
        if (!NotAtLaunch.Contains(id)) launch.Add(id);
        var b = Base(role);
        bool melee = style == Style.Melee || style == Style.MeleeMagic;
        Define($"{DefDir}/{id}.asset", id, name, role, style, artFrom, skill,
               b.hp + hp + (melee ? 5 : 0), b.main + main + (melee ? 0 : 1), b.off, b.def + def + (melee ? 1 : 0), b.arm + arm, b.spd + spd, b.luk + luk);
    }

    static HeroDefinition Define(string path, string id, string name, HeroRole role, Style style, string artFrom, SkillDefinition skill,
                                 int hp, int main, int off, int def, int arm, int spd, int luk)
    {
        var h = Load<HeroDefinition>(path, out bool fresh);
        h.displayName = name;
        h.role = role;
        h.attackStyle = style == Style.Melee || style == Style.MeleeMagic ? HeroAttackStyle.MeleeOnly : HeroAttackStyle.RangedOnly;
        h.rangedShot = style == Style.Arrow ? RangedShot.Arrow : RangedShot.Beam;
        h.magicalMelee = style == Style.MeleeMagic;
        bool magical = h.Magical;
        h.maxHealth = hp;
        h.baseStats = new HeroStats(magical ? off : main, def, spd, arm, magical ? main : off, luk);
        h.skills = new SkillLoadout { unique = skill, equipped = new SkillDefinition[SkillLoadout.EquipSlotCount] };
        if (artFrom != null && (fresh || h.artFrom != null))   // still on placeholder art
        {
            var art = AssetDatabase.LoadAssetAtPath<HeroDefinition>($"{DefDir}/{artFrom}.asset") ?? AssetDatabase.LoadAssetAtPath<HeroDefinition>($"Assets/Heroes/Beasts/{artFrom}.asset");
            h.artFrom = art;
            h.animations = art.animations.Select(a => new HeroAnimationFrames { animation = a.animation, fps = a.fps, frames = a.frames.ToList(), events = a.events.ToList(), loopFrom = a.loopFrom }).ToList();
            (h.visualScale, h.hudOffsetX, h.firePoint, h.avatarBackground, h.faceRect, h.faceUv) = (art.visualScale, art.hudOffsetX, art.firePoint, art.avatarBackground, art.faceRect, art.faceUv);
        }
        // beasts have no shooting art: their swing plays instead, with the shot at its strike frame
        if (h.attackStyle == HeroAttackStyle.RangedOnly && !h.Has(HeroAnimation.RangedAttack) && h.GetAnimation(HeroAnimation.Attack) is { } swing)
        {
            int fire = Mathf.Max(1, swing.events.FirstOrDefault(e => e.name == "Strike")?.frame ?? swing.frames.Count / 2);
            h.animations.Add(new HeroAnimationFrames
            {
                animation = HeroAnimation.RangedAttack, fps = swing.fps * 0.7f, frames = swing.frames.ToList(),
                events = new[] { ("ChargeStart", 0), ("Fire", fire), ("EndBeam", Mathf.Max(fire, swing.frames.Count - 1)) }.Select(e => new HeroAnimationEvent { name = e.Item1, frame = e.Item2 }).ToList(),
            });
        }
        EditorUtility.SetDirty(h);
        if (skill == null && !path.StartsWith(EnemyDir)) report.Add($"{id}: no skill");
        if (h.attackStyle == HeroAttackStyle.RangedOnly && !h.Has(HeroAnimation.RangedAttack)) report.Add($"{id}: no ranged animation in {artFrom}'s art");
        return h;
    }

    static SkillDefinition Kept(string file)
    {
        var s = AssetDatabase.LoadAssetAtPath<SkillDefinition>($"{SkillDir}/{file}.asset");
        if (s == null) report.Add($"missing skill {file}");
        return s;
    }

    /// <summary>A new innate skill in its own file; the icon is borrowed from an existing skill.</summary>
    static SkillDefinition New(string file, string name, string hex, string icon, string desc, SkillTrigger trigger, SkillTargeting targeting,
                               SkillVfx vfx, params SkillAction[] actions)
    {
        var s = Skill(file, hex, desc, trigger, targeting, SkillDelivery.Instant, vfx, actions);
        s.displayName = name;
        s.passiveForTeam = false;
        var from = AssetDatabase.FindAssets(icon + " t:SkillDefinition").Select(g => AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(x => x.name == icon);
        if (from == null || from.icon == null) report.Add($"{file}: no icon {icon}");
        else s.icon = from.icon;
        return s;
    }

    static SkillDefinition With(this SkillDefinition s, StatusEffectDefinition passive, bool team = false) { s.passiveEffect = passive; s.passiveForTeam = team; return s; }
    static SkillDefinition By(this SkillDefinition s, SkillDelivery delivery) { s.delivery = delivery; return s; }
    static SkillDefinition Once(this SkillDefinition s, bool perCycle = true) { s.maxUsesPerBattle = 1; s.resetsEachCycle = perCycle; return s; }

    static SkillAction On(SkillTargeting where, SkillAction a) { a.elsewhere = true; a.elsewhereTargets = where; return a; }
    static SkillTargeting Others(int n, TargetPick pick = TargetPick.Random) => new SkillTargeting { side = TargetSide.Enemies, count = TargetCount.Several, number = n, pick = pick, excludeAttackTarget = true };
    static SkillTargeting NotSelf(SkillTargeting t) { t.includeSelf = false; return t; }
    static SkillTargeting Row(SkillTargeting t, RowFilter row) { t.row = row; return t; }
    static SkillTargeting Source() => new SkillTargeting { side = TargetSide.Allies, count = TargetCount.One, pick = TargetPick.TriggerSource };

    static SkillAction Hit(DamageType type, float power, float pen = 0f) => Dmg(type, power, type == Magic ? INT : ATK, pen);
    static SkillAction Shield(float percentOfTarget) => new ShieldAction { amount = new SkillAmount(ValueSource.TargetMaxHealth, INT, percentOfTarget) };
    static SkillAction Cleanse(int count) => new RemoveEffectsAction { kind = EffectKind.Debuff, count = count, onlyIfSomethingToRemove = false };
    static SkillAction Maybe(float chance, StatusEffectDefinition fx, int rounds) => new ApplyEffectAction { effect = fx, durationRounds = rounds, chancePercent = chance, onlyIfDamageLanded = true };
    static StatusEffectComponent Taken(float percent, DamageFilter type = DamageFilter.All) => new DamageTakenModifierComponent { appliesTo = type, percent = percent };
    static StatusEffectComponent Dealt(float percent, DamageFilter type = DamageFilter.All) => new DamageDealtModifierComponent { appliesTo = type, percent = percent };
    static StatusEffectComponent[] Power(float percent, params StatusEffectComponent[] more) => new[] { Stat(ATK, percent), Stat(INT, percent) }.Concat(more).ToArray();
    static StatusEffectComponent[] C(params StatusEffectComponent[] c) => c;
    static StatusEffectComponent Burning(float power, HeroStatType stat) => new DamageOverTimeComponent { damageType = Magic, amount = new SkillAmount(ValueSource.CasterStat, stat, power) };
    static StatusEffectDefinition Status(string file) =>
        AssetDatabase.LoadAssetAtPath<StatusEffectDefinition>($"{EffectDir}/{file}.asset") ?? AssetDatabase.LoadAssetAtPath<StatusEffectDefinition>($"{EffectDir}/Equip/{file}.asset");

    const EffectKind Buff = EffectKind.Buff, Debuff = EffectKind.Debuff;

    static void LaunchHeroes()
    {
        launch.Clear();
        StatusEffectDefinition stun = Status("Stun"), charm = Status("Charm"), taunt = Status("Taunt");

        // ---------------- tanks
        H("Athena", "Athena", HeroRole.Tank, Style.Melee, "Rukmini",
          New("AegisGuard", "Aegis Guard", "#d9c27a", "53_ShieldWall", "30% chance when an ally is attacked: steps in front of them and takes the hit instead, with 50% less damage.",
              new PassiveTrigger(), Self(), null,
              Apply(Eff("AegisGuard", "Aegis Guard", Buff, "AEG", "#d9c27a", 1, "30% chance to take an attack for an ally, with 50% less damage.",
                        C(new InterceptComponent { chancePercent = 30, damageReduction = 50 }), whole: true, removable: false))), arm: 1, main: 1, spd: 1, luk: -1);
        H("Poseidon", "Poseidon", HeroRole.Tank, Style.MeleeMagic, "Varuna",
          // was Tidal Wall (taunt + less damage, too close to Heimdall's): innate skills are unique (user, 2026-12-31)
          New("TidalWall", "Tidal Wave", "#3fa9f5", "46_Fortify", "25% chance each round: a tidal wave crashes over all enemies for 50% magical damage, and all allies gain +5% max HP for the rest of the cycle (stacks up to 3 times).",
              OnTurn(25), Enemies(TargetCount.All), V(null, 0.1f, SkillVfxStyle.FieldRain, "#3fa9f5"), Hit(Magic, 0.5f),   // rain over the whole battlefield, droplets on every enemy (user, 2026-12-31)
              On(Allies(TargetCount.All), Apply(Eff("TidesBlessing", "Tide's Blessing", Buff, "TDE", "#3fa9f5", 1, "+5% max HP per stack, up to 3.",
                  C(new MaxHealthModifierComponent { percent = 5 }), whole: true, stacks: 3).Icon("skill_047")))), main: 1, hp: 5, arm: -1);   // icon: a swirl of water
        H("Heimdall", "Heimdall", HeroRole.Tank, Style.Melee, "Vishvakarma",
          New("GjallarhornWatch", "Gjallarhorn Watch", "#ffd34a", "33_TauntingRoar", "Every 5th round (5, 10, 15...): gains a shield of 25% of his max HP and forces all enemies to attack him that round.",
              new RoundStartTrigger { rounds = new List<int> { 5, 10 } }, Self(), V("Light/CFXR3 Hit Light B (Air)", 0.45f), Shield(25), Apply(taunt, 1)), def: 1, spd: -1);   // rounds 5 + 10 of each 10-round cycle = every 5th round (user, 2026-12-30)
        H("Baldur", "Baldur", HeroRole.Tank, Style.Melee, "Kamadeva",
          New("Untouchable", "Untouchable", "#fff0b0", "41_Unshakable", "20% chance when hit: becomes immune to all damage until his next turn. Passive: always takes 15% less magical damage.",
              new AttackedTrigger { chancePercent = 20 }, Self(), V("Light/CFXR3 Hit Light B (Air)", 0.4f),
              Apply(Eff("Untouchable", "Untouchable", Buff, "IMM", "#ffc93c", 1, "Immune to all damage until his next turn.", C(Taken(-100)), turns: true).Glowing(), 1))
              .With(Eff("PureLight", "Pure Light", Buff, "LGT", "#fff0b0", 1, "-15% magical damage taken.", C(Taken(-15, DamageFilter.Magical)), whole: true, removable: false)), luk: 3, hp: -5);
        H("Ganesha", "Ganesha", HeroRole.Tank, Style.Melee, null,
          New("RemoverOfObstacles40", "Remover of Obstacles", "#ffb347", "RemoverOfObstacles", "30% chance each round: removes all debuffs from himself and the 2 most-debuffed allies, and gains a shield of 10% of his max HP.",
              OnTurn(30), Self(), V("Light/CFXR3 Hit Light B (Air)", 0.4f), Cleanse(0), Shield(10),
              On(NotSelf(Allies(TargetCount.Several, TargetPick.MostDebuffs, 2)), Cleanse(0))), hp: 10, spd: -1, main: -1, arm: 1);
        H("Hanuman", "Hanuman", HeroRole.Tank, Style.Melee, null,
          New("MountainBearer", "Mountain Bearer", "#d98a3a", "GadaLeap", "When his HP drops below 50% (once per cycle): grows giant, +40% defence, and forces all enemies to attack him for 2 rounds.",
              new HealthThresholdTrigger { watch = HealthWatch.Self, healthPercent = 50, oncePerHero = true }, Self(), V("Impacts/CFXR2 Ground Hit", 0.5f, shake: true),
              Apply(Eff("MountainBearer", "Mountain Bearer", Buff, "GNT", "#d98a3a", 2, "+40% defence; enemies must attack him.", C(Stat(HeroStatType.Defense, 40), new TauntComponent())), 2)).Once(), main: 2, spd: 1, def: -1);
        H("Gilgamesh", "Gilgamesh", HeroRole.Tank, Style.Melee, "Kartik",
          New("TwoThirdsDivine", "Two-Thirds Divine", "#e0a93a", "34_IronSkin", "Always takes 20% less damage; each time he is attacked he gains +3% attack (up to 10 stacks).",
              new AttackedTrigger { chancePercent = 100 }, Self(), null,
              Apply(Eff("KingsFury", "King's Fury", Buff, "FRY", "#e0a93a", 1, "+3% attack per stack, up to 10.", Power(3), whole: true, stacks: 10)))
              .With(Eff("TwoThirdsDivine", "Two-Thirds Divine", Buff, "DIV", "#ffe08a", 1, "-20% damage taken.", C(Taken(-20)), whole: true, removable: false)), main: 2, hp: -10, luk: 1);

        // ---------------- healers
        H("Apollo", "Apollo", HeroRole.Healer, Style.Arrow, "Surya",
          New("HealingHymn", "Healing Hymn", "#ffd86a", "21_HealingLight", "30% chance each round: heals the 2 lowest-HP allies for 9% of their max HP.",
              OnTurn(30), Allies(TargetCount.Several, TargetPick.LowestHealthPercent, 2), V("Light/CFXR3 LightGlow A (Loop)", 0.7f, SkillVfxStyle.OutlineGlow, "#FFC740"), Heal(9)), main: 1, luk: 1, hp: -5);
        H("Isis", "Isis", HeroRole.Healer, Style.Beam, "Parvati",
          New("WingsOfIsis", "Wings of Isis", "#5fc9c0", "26_GuardianWard", "When an ally drops below 30% HP (once per ally): wraps that ally in her wings: heals 9% of their max HP and gives a shield of 7% of their max HP.",
              new HealthThresholdTrigger { watch = HealthWatch.Allies, healthPercent = 30, oncePerHero = true }, Source(), V(null, 0.45f, SkillVfxStyle.WingWrap), Heal(9), Shield(7)), def: 1, hp: 5, spd: -1);   // teal outline flare (WingWrap.Current)
        H("Guanyin", "Guanyin", HeroRole.Healer, Style.Beam, "Yamuna",
          New("VaseOfPureWater", "Vase of Pure Water", "#8fdcff", "54_HealingRain", "35% chance each round: heals all allies for 6% of their max HP and removes 1 debuff from each.",
              OnTurn(35), Allies(TargetCount.All), V(null, 0f), Heal(6), Cleanse(1)), main: -1, hp: 5, arm: 1);   // no splash: the heal look + the cleanse sparkles
        H("Osiris", "Osiris", HeroRole.Healer, Style.MeleeMagic, "Yama",
          New("Resurrection", "Resurrection", "#6fbf6a", "39_SecondWind", "The first ally to fall (once per cycle): revives that ally with 25% HP.",
              new HeroFallsTrigger { watch = FallWatch.AllyFalls }, Self(), V("Light/CFXR3 Hit Light B (Air)", 0.5f), new ReviveAction { healthPercent = 25 }).Once(), hp: 10, def: 1, spd: -2);
        H("Lakshmi", "Lakshmi", HeroRole.Healer, Style.MeleeMagic, null,
          New("LotusBlessing", "Lotus Blessing", "#ff9ccf", "FortunesBloom", "30% chance each round: heals the lowest-HP ally for 16% of their max HP; healing above full HP becomes a shield.",
              OnTurn(30), Allies(TargetCount.One, TargetPick.LowestHealthPercent), V("Light/CFXR3 Hit Light B (Air)", 0.4f),
              new HealAction { amount = new SkillAmount(ValueSource.TargetMaxHealth, INT, 16f), overflowToShield = true }), luk: 4, main: -1);
        H("ChangE", "Chang'e", HeroRole.Healer, Style.Beam, "Chandra",
          New("MoonlightElixir", "Moonlight Elixir", "#cfd8ff", "44_Regeneration", "25% chance each round: all allies heal 4% of their max HP at the end of each round for 3 rounds.",
              OnTurn(25), Allies(TargetCount.All), V("Magic Misc/CFXR4 Falling Stars", 0.3f),
              Apply(Eff("MoonlightElixir", "Moonlight Elixir", Buff, "ELX", "#cfd8ff", 3, "Heals 4% of max HP each round.",
                        C(new HealOverTimeComponent { amount = new SkillAmount(ValueSource.TargetMaxHealth, INT, 4f) })), 3)), spd: 2, hp: -5);

        // ---------------- supports
        H("Hera", "Hera", HeroRole.Support, Style.Beam, "Annapurna",
          New("QueensDecree", "Queen's Decree", "#b06ad9", "52_BattleBanner", "25% chance each round: all allies gain +15% attack and +10% defence for 2 rounds.",
              OnTurn(25), Allies(TargetCount.All), V("Light/CFXR3 Hit Light B (Air)", 0.35f),
              Apply(Eff("QueensDecree", "Queen's Decree", Buff, "DEC", "#b06ad9", 2, "+15% attack, +10% defence.", Power(15, Stat(HeroStatType.Defense, 10))), 2)), hp: 5, def: 1, spd: -1);
        H("Aphrodite", "Aphrodite", HeroRole.Support, Style.Beam, "Radha",
          New("EnchantingKiss", "Enchanting Kiss", "#ff6fae", "ArrowofDesire", "20% chance on each attack: charms the target, it attacks its own ally for 1 round.",
              AfterAttack(20), AttackTarget(), V("Assets/kdmonteal/CasualRewardFX/Prefabs/Reward/FX_HeartPop.prefab", 0.5f, SkillVfxStyle.OutlineGlow, "#FF6BB8"), Apply(charm, 1)), luk: 3, hp: -5);
        H("Hermes", "Hermes", HeroRole.Support, Style.Melee, "Vayu",
          New("SwiftMessenger", "Swift Messenger", "#9be3ff", "32_Rally", "25% chance each round: a random ally gets an extra attack this round. Passive: all allies have +10% speed.",
              OnTurn(25), NotSelf(Allies(TargetCount.One)), V("Nature/CFXR4 Wind Trails", 0.4f), new ExtraAttackAction())
              .With(Eff("WingedSandals", "Winged Sandals", Buff, "WNG", "#9be3ff", 1, "+10% speed while Hermes stands.", C(Stat(HeroStatType.Speed, 10)), whole: true, removable: false, auraOfCaster: true), team: true), spd: 4, hp: -10);
        H("Odin", "Odin", HeroRole.Support, Style.Melee, "Kubera",
          // was All-Seeing Eye (a mark, too close to Artemis's Hunter's Mark): innate skills are unique (user, 2026-12-30)
          New("AllSeeingEye", "Ravens' Foresight", "#6aa0ff", "42_CriticalEye", "30% chance each round: his ravens scout ahead: for 2 rounds all allies' attacks can't be dodged and they get +15% crit chance.",
              OnTurn(30), Allies(TargetCount.All), V(null, 0.35f, SkillVfxStyle.OutlineGlow, "#6aa0ff"),
              Apply(Eff("RavensForesight", "Ravens' Foresight", Buff, "RAV", "#6aa0ff", 2, "Attacks can't be dodged, +15% crit chance.",
                        C(new DodgeModifierComponent { ignoreTargetDodge = 100 }, new CritModifierComponent { critChance = 15 })).Icon("skill_182"), 2)), hp: 5, main: 1, spd: -1);   // icon: a raven in flight
        H("Loki", "Loki", HeroRole.Support, Style.Melee, "Shiva",
          New("TrickstersTheft", "Trickster's Theft", "#58c46a", "24_Dispel", "20% chance each round: steals 1 buff from every enemy and gives them to random allies.",
              OnTurn(20), Enemies(TargetCount.All), V("Misc/CFXR Magic Poof", 0.35f), new StealBuffAction()), luk: 3, spd: 1, def: -1);
        H("Thoth", "Thoth", HeroRole.Support, Style.Beam, "Saraswati",
          New("ScribesInsight", "Scribe's Insight", "#e8c86a", "50_ArcaneFocus", "25% chance each round: all allies' skills, innate and equipped, get +10% trigger chance for 2 rounds.",
              OnTurn(25), Allies(TargetCount.All), V("Magic Misc/CFXR4 Falling Stars", 0.3f, SkillVfxStyle.Hieroglyphs),   // golden hieroglyphs float up (user, 2026-12-31)
              Apply(Eff("ScribesInsight", "Scribe's Insight", Buff, "INS", "#e8c86a", 2, "+10% trigger chance on all skills, innate and equipped.", C(new SkillChanceComponent { points = 10 })), 2)), main: 1, hp: -5);
        H("Brahma", "Brahma", HeroRole.Support, Style.MeleeMagic, null, Kept("ActOfCreation"), hp: 5, spd: -2, main: 1);
        H("Vishnu", "Vishnu", HeroRole.Support, Style.Melee, null, Kept("PreserversGrace"), hp: 5, def: 1, spd: -2);
        H("Krishna", "Krishna", HeroRole.Support, Style.Melee, null,
          New("CharioteersCounsel", "Charioteer's Counsel", "#ffd34a", "SudarshanaChakra", "30% chance each round: the ally with the highest attack gets an extra attack with +20% crit chance.",
              OnTurn(30), NotSelf(Allies(TargetCount.One, TargetPick.HighestAttack)), V("Light/CFXR3 Hit Light B (Air)", 0.35f),
              Apply(Eff("CharioteersCounsel", "Charioteer's Counsel", Buff, "CRT", "#ffd34a", 1, "+20% crit chance.", C(new CritModifierComponent { critChance = 20 })), 1), new ExtraAttackAction()), luk: 2, spd: 1, hp: -5);

        // ---------------- attackers
        H("Zeus", "Zeus", HeroRole.Attacker, Style.Beam, "Indra",
          New("Thunderbolt", "Thunderbolt", "#7ad7ff", "Vajra", "25% chance on each attack: lightning strikes the target for 200% magical damage and chains to 2 more enemies for 80% each.",
              AfterAttack(25), AttackTarget(), V("Electric/CFXR3 Hit Electric C (Air)", 0.5f, SkillVfxStyle.ChainLightning, shake: true), Hit(Magic, 2f), On(Others(2), Hit(Magic, 0.8f))), spd: -1, hp: 5);
        H("Hades", "Hades", HeroRole.Attacker, Style.Beam, "Vishnu",
          New("TollOfTheDead", "Toll of the Dead", "#8a5cff", "DeathsDecree", "When any enemy dies: absorbs its soul, +15% magical damage (stacks up to 3), and heals 10% of his max HP.",
              new HeroFallsTrigger { watch = FallWatch.EnemyFalls }, Self(), V(null, 0.35f, SkillVfxStyle.SoulDrain),   // the soul flies in, then the flare
              Apply(Eff("TollOfTheDead", "Toll of the Dead", Buff, "SOU", "#8a5cff", 1, "+15% magical damage per soul, up to 3.", C(Dealt(15, DamageFilter.Magical)), whole: true, stacks: 3)), Heal(10)), hp: 10, spd: -2, def: 1);
        H("Ares", "Ares", HeroRole.Attacker, Style.Melee, "Agni",
          New("RageOfWar", "Rage of War", "#e0443a", "40_LastStand", "+3% attack for every 10% HP he has lost; below 70% HP he also charges 1 more enemy, below 40% HP 2 more, below 15% HP 3 more.",
              new AttackTrigger { chancePercent = 100, ownerBelowPercent = 70 }, MoreBelow(Others(1), 40, 15), V("Impacts/CFXR Hit A (Red)", 0.35f), Hit(Phys, 1f)).By(SkillDelivery.Melee)
              .With(Eff("RageOfWar", "Rage of War", Buff, "RGE", "#e0443a", 1, "+3% damage per 10% HP lost.", C(new RageComponent { percent = 3 }), whole: true, removable: false)), hp: 10, luk: -1);
        H("Artemis", "Artemis", HeroRole.Attacker, Style.Arrow, "Sita",
          New("ArtemisMark", "Hunter's Mark", "#9be36b", "18_HuntersMark", "30% chance on each attack: marks the target, it takes +25% damage from all allies for 2 rounds.",
              AfterAttack(30), AttackTarget(), V(null, 0f),   // no impact flash: the reticle + "Marked!" are the look
              Apply(Eff("ArtemisMark", "Hunter's Mark", Debuff, "MRK", "#9be36b", 2, "+25% damage taken.", C(Taken(25))).Look(StunMarks.Style.Target, "Marked!"), 2)), spd: 2, luk: 1, hp: -5);
        H("Thor", "Thor", HeroRole.Attacker, Style.Melee, "Brahma",
          New("MjolnirsThunder", "Mjolnir's Thunder", "#6fd3ff", "16_Thunderclap", "25% chance on each attack: slams the ground, 150% physical damage to the target and 60% to all front-row enemies, with a 30% chance to stun each.",
              AfterAttack(25), AttackTarget(), V("Electric/CFXR3 Hit Electric C (Air)", 0.45f, SkillVfxStyle.EarthShatter, "#6fd3ff", shake: true), Hit(Phys, 1.5f), Maybe(30, stun, 1),   // ground slam: the row shatters, sparks on each (user, 2026-12-31)
              On(FrontOthers(), Hit(Phys, 0.6f)), On(FrontOthers(), Maybe(30, stun, 1))), hp: 10, spd: -1);
        H("Freya", "Freya", HeroRole.Attacker, Style.MeleeMagic, "Bhudevi",
          New("ValkyriesChoice", "Valkyrie's Choice", "#ffb0d0", "59_VengefulSpirits", "When an ally falls: gains +25% attack and a shield of 20% of her max HP (stacks).",
              new HeroFallsTrigger { watch = FallWatch.AllyFalls }, Self(), V("Light/CFXR3 Hit Light B (Air)", 0.45f),
              Apply(Eff("ValkyriesChoice", "Valkyrie's Choice", Buff, "VAL", "#ffb0d0", 1, "+25% attack per stack.", Power(25), whole: true, stacks: 99)), Shield(20)), hp: 5, def: 1, luk: 1);
        H("Ra", "Ra", HeroRole.Attacker, Style.Beam, "Rama",
          New("SolarFlare", "Solar Flare", "#ffcf40", "BlazingDawn", "25% chance each round: scorches all enemies for 60% magical damage and burns them (10% of attack per round for 2 rounds).",
              OnTurn(25), Enemies(TargetCount.All), V("Fire/CFXR3 Hit Fire B (Air)", 0.4f, SkillVfxStyle.SunBeam, "#ffcf40"), Hit(Magic, 0.6f),
              Apply(Eff("SolarFlare", "Solar Burn", Debuff, "SUN", "#ff8a2a", 2, "Burns for 10% of Ra's attack each round.", C(Burning(0.1f, INT))).Flames(), 2)), spd: -1, hp: 5);   // flames, not the default tick (a poison cloud)
        H("Anubis", "Anubis", HeroRole.Attacker, Style.Melee, "Ganesha",
          New("WeighingOfTheHeart", "Weighing of the Heart", "#c9a227", "31_Assassinate", "When he attacks an enemy below 20% HP: instantly defeats it.",
              AfterAttack(100), AttackTarget(), V("Eerie/CFXR2 Skull Head Alt", 0.45f, shake: true), new ExecuteAction { healthPercent = 20 }), def: 1, main: -1, spd: 1);
        H("Set", "Set", HeroRole.Attacker, Style.Melee, "Kali",
          New("Sandstorm", "Sandstorm", "#d9b25a", "25_SmokeScreen", "20% chance each round: hits all enemies for 50% physical damage and blinds them, 30% chance to miss for 2 rounds.",
              OnTurn(20), Enemies(TargetCount.All), V("Misc/CFXR3 Hit Misc F Smoke", 0.4f, SkillVfxStyle.Sandstorm, "#d9b25a"), Hit(Phys, 0.5f),
              Apply(Eff("SandBlind", "Sand in the Eyes", Debuff, "SND", "#d9b25a", 2, "30% chance to miss.", C(new MissChanceComponent { chancePercent = 30 })), 2)), luk: 1, spd: 1, hp: -5);
        H("Shiva", "Shiva", HeroRole.Attacker, Style.MeleeMagic, null, Kept("Tandava"), hp: 5, spd: -1);
        H("Rama", "Rama", HeroRole.Attacker, Style.Arrow, null, Kept("KodandaArrow"), luk: 1);
        H("Durga", "Durga", HeroRole.Attacker, Style.Melee, null,
          New("EightArmedFury", "Eight-Armed Fury", "#ff7a3a", "TenArmedFury", "Each attack also hits 2 random enemies for 25% physical damage.",
              AfterAttack(100), Others(2), V("Impacts/CFXR Hit A (Red)", 0.3f), Hit(Phys, 0.25f)).By(SkillDelivery.Mirror), hp: 5, def: 1, luk: -1);
        H("Kali", "Kali", HeroRole.Attacker, Style.Melee, null, Kept("Bloodthirst"), main: 1, hp: -5, spd: 1);
        H("SunWukong", "Sun Wukong", HeroRole.Attacker, Style.Melee, "Hanuman",
          New("SeventyTwoTransformations", "Seventy-Two Transformations", "#ffb347", "37_VampiricAura", "20% chance each round: 2 clones each attack a different enemy for 50% of his damage, with a 50% chance to turn it to stone (stunned) for 2 rounds, then vanish.",
              OnTurn(20), Enemies(TargetCount.Several, TargetPick.Random, 2), V("Misc/CFXR Magic Poof", 0.35f, SkillVfxStyle.ClonePop), Hit(Phys, 0.5f),
              Maybe(50, Eff("Petrified", "Turned to Stone", Debuff, "STN", "#9a958c", 2, "Can't act: a stone statue.", C(new SkipTurnComponent()), control: true).Statue(), 2)), spd: 2, luk: 2, hp: -5);   // a clone pops up by each of 2 enemies; the hit one may become a stone Wukong statue (user, 2026-12-31)
        H("Amaterasu", "Amaterasu", HeroRole.Attacker, Style.Beam, "Ganga",
          New("SunsRadiance", "Sun's Radiance", "#ffe27a", "17_PiercingSpear", "25% chance on each attack: a beam through the whole enemy row for 130% magical damage.",
              AfterAttack(25), Row(Enemies(TargetCount.All), RowFilter.AttackTargetsRow), V("Light/CFXR3 Hit Light B (Air)", 0.4f, SkillVfxStyle.Shockwave, "#FFED6B", toward: true), Hit(Magic, 1.3f)), hp: -5, main: 1);
        H("Susanoo", "Susanoo", HeroRole.Attacker, Style.Melee, "Varuna",
          New("StormBlade", "Storm Blade", "#5aa9e6", "01_TwinStrike", "30% chance on each attack: strikes twice; the second hit deals 180% damage and ignores 30% armour.",
              AfterAttack(30), AttackTarget(), V("Impacts/CFXR Impact Glowing HDR (Blue)", 0.35f, SkillVfxStyle.SlashFlurry), Hit(Phys, 1.8f, 30f)).By(SkillDelivery.Melee), luk: 2, def: -1);
        H("Quetzalcoatl", "Quetzalcoatl", HeroRole.Attacker, Style.Beam, "Krishna",
          New("FeatheredGale", "Feathered Gale", "#4fd1a5", "SwiftWind", "25% chance each round: a gale hits all enemies for 70% magical damage and reduces their attack by 10% for 2 rounds.",
              OnTurn(25), Enemies(TargetCount.All), V("Nature/CFXR4 Wind Trails", 0.4f, SkillVfxStyle.Serpent, "#2fbf8a"), Hit(Magic, 0.7f),   // the feathered serpent swoops through every enemy (user, 2026-12-31)
              Apply(Eff("FeatheredGale", "Feathered Gale", Debuff, "GAL", "#4fd1a5", 2, "-10% attack.", Power(-10)), 2)), spd: 1, main: -1);
        H("Maui", "Maui", HeroRole.Attacker, Style.Melee, "Hanuman",
          New("HookOfMaui", "Hook of Maui", "#e08a4a", "14_HealBreaker", "20% chance on each attack: hooks the lowest-HP back-row enemy, pulls it to the front row and hits it for 160% physical damage.",
              AfterAttack(20), Row(Enemies(TargetCount.One, TargetPick.LowestHealth), RowFilter.Back), V("Impacts/CFXR2 Ground Hit", 0.4f, shake: true), new PullForwardAction(), Hit(Phys, 1.6f)), hp: 10, luk: 1, spd: -1);
        report.Add($"launch heroes: {launch.Count}");
    }

    static StatusEffectDefinition Look(this StatusEffectDefinition e, StunMarks.Style mark, string text) { e.headMark = mark; e.applyText = text; return e; }
    /// <summary>The effect's own icon from the skill icon set (kept over BorrowIcon's shared pick).</summary>
    static StatusEffectDefinition Icon(this StatusEffectDefinition e, string file)
    {
        e.icon = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/500FreeSkillIcons/Icons/{file}.png");
        EditorUtility.SetDirty(e);
        return e;
    }
    /// <summary>A burn's look (as Sacred Flame): flames burst on each tick and a small fire burns at the feet while it lasts.</summary>
    static StatusEffectDefinition Flames(this StatusEffectDefinition e)
    {
        var fire = AssetDatabase.LoadAssetAtPath<GameObject>(Fx + "Fire/CFXR Fire.prefab");
        e.tickVfx = fire; e.tickVfxCount = 3; e.tickVfxSize = 0.14f;
        e.idleVfx = fire; e.idleVfxSize = 0.12f;
        EditorUtility.SetDirty(e);
        return e;
    }
    /// <summary>Petrified: hidden behind a stone Sun Wukong statue (placeholder: his idle frame tinted stone grey until the art comes).</summary>
    static StatusEffectDefinition Statue(this StatusEffectDefinition e)
    {
        var art = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Statues/StoneWukong.png");
        var idle = AssetDatabase.LoadAssetAtPath<HeroDefinition>(DefDir + "/SunWukong.asset")?.GetAnimation(HeroAnimation.Idle);
        e.statueSprite = art != null ? art : idle != null && idle.frames.Count > 0 ? idle.frames[0].sprite : null;
        e.statueTint = art != null ? Color.white : new Color(0.62f, 0.6f, 0.57f);
        e.applyText = "Stone!";
        e.quietApply = true;
        EditorUtility.SetDirty(e);
        return e;
    }
    static StatusEffectDefinition Glowing(this StatusEffectDefinition e) { e.glowWhileActive = true; return e; }
    static SkillTargeting MoreBelow(SkillTargeting t, params float[] hp) { t.moreBelowOwnerHp = hp; return t; }
    static SkillTargeting FrontOthers() { var t = Row(Enemies(TargetCount.All), RowFilter.Front); t.excludeAttackTarget = true; return t; }

    // ================================================================================== campaign enemies

    /// <summary>One enemy: base stats before the level's multiplier (Tools > Levels > Generate Campaign).</summary>
    static HeroDefinition E(string id, string name, HeroRole role, Style style, string artFrom, SkillDefinition skill, int hp, int main, int def, int arm, int spd, float size = 1f)
    {
        var h = Define($"{EnemyDir}/{id}.asset", id, name, role, style, artFrom, skill, hp, main, 5, def, arm, spd, 5);
        if (h.artFrom != null) h.visualScale = h.artFrom.visualScale;   // every enemy at hero size (user, 2026-12-29); size is no longer used
        return h;
    }

    static void Enemies40()
    {
        StatusEffectDefinition stun = Status("Stun"), taunt = Status("Taunt"), poison = Status("Poison"), bleed = Status("Bleed"), bind = Status("Bind"), confuse = Status("Confuse"), guard = Status("Guard"), armourBreak = Status("ArmourBreak");
        foreach (var (fx, n) in new[] { (stun, "Stun"), (taunt, "Taunt"), (poison, "Poison"), (bleed, "Bleed"), (bind, "Bind"), (confuse, "Confuse"), (guard, "Guard"), (armourBreak, "ArmourBreak") })
            if (fx == null) report.Add("missing effect " + n);
        const HeroRole T = HeroRole.Tank, A = HeroRole.Attacker, S = HeroRole.Support;

        // ---------------- beasts: the rank and file
        E("RakshasaFoe", "Rakshasa", A, Style.Melee, "Rakshasa", New("SavageSlash", "Savage Slash", "#d0483a", "02_Cleave", "25% chance on each attack: slashes again for 70% physical damage.",
            AfterAttack(25), AttackTarget(), V("Impacts/CFXR Hit A (Red)", 0.35f), Hit(Phys, 0.7f)), 92, 11, 5, 5, 10);
        E("NagaFoe", "Naga", A, Style.Melee, "Naga", New("VenomBite", "Venom Bite", "#5fbf4a", "07_VenomEdge", "30% chance on each attack: poisons the target for 2 rounds.",
            AfterAttack(30), AttackTarget(), V("Misc/CFXR2 Poison Cloud", 0.3f), Apply(poison, 2)), 90, 10, 5, 4, 11);
        E("CyclopsFoe", "Cyclops", T, Style.Melee, "Cyclops", New("CrushingClub", "Crushing Club", "#c98a4a", "19_Earthshaker", "Every 3rd attack: crushes the target for 150% physical damage.",
            new AttackTrigger { chancePercent = 100, everyNthAttack = 3 }, AttackTarget(), V("Impacts/CFXR2 Ground Hit", 0.45f, shake: true), Hit(Phys, 1.5f)), 128, 9, 7, 6, 7);
        E("MinotaurFoe", "Minotaur", A, Style.Melee, "Minotaur", New("LabyrinthCharge", "Labyrinth Charge", "#a8603a", "56_Ambush", "25% chance on each attack: charges a back-row enemy for 110% physical damage.",
            AfterAttack(25), Enemies(TargetCount.One, TargetPick.BackRow), V("Impacts/CFXR2 Ground Hit", 0.4f), Hit(Phys, 1.1f)), 98, 11, 5, 6, 10);
        E("DraugrFoe", "Draugr", A, Style.Melee, "Draugr", New("Undying", "Undying", "#7fa3a8", "39_SecondWind", "When it would die (once per battle): rises again with 15% HP.",
            new WouldDieTrigger { watch = HealthWatch.Self }, Self(), null, Heal(15)).Once(perCycle: false), 92, 10, 6, 6, 8);
        E("TrollFoe", "Troll", T, Style.Melee, "Troll", New("StoneHide", "Stone Hide", "#8d8d7a", "34_IronSkin", "Always takes 20% less physical damage and heals 3% of its max HP each round.",
            new PassiveTrigger(), Self(), null, Apply(Eff("StoneHide", "Stone Hide", Buff, "STN", "#8d8d7a", 1, "-20% physical damage taken; heals 3% each round.",
                C(Taken(-20, DamageFilter.Physical), new HealOverTimeComponent { amount = new SkillAmount(ValueSource.TargetMaxHealth, INT, 3f) }), whole: true, removable: false))), 125, 8, 7, 7, 7);
        E("AmmitFoe", "Ammit", A, Style.Melee, "Ammit", New("Devour", "Devour", "#b5863a", "09_ExecutionersEdge", "When it attacks an enemy below 12% HP: devours it at once.",
            AfterAttack(100), AttackTarget(), V("Eerie/CFXR2 Skull Head Alt", 0.4f), new ExecuteAction { healthPercent = 12 }), 104, 11, 6, 5, 9);
        E("ScorpionManFoe", "Scorpion Man", A, Style.Arrow, "ScorpionMan", New("PoisonArrow", "Poison Arrow", "#8abf3a", "15_FireArrowVolley", "30% chance on each attack: a poisoned arrow, poison for 3 rounds.",
            AfterAttack(30), AttackTarget(), V("Misc/CFXR2 Poison Cloud", 0.3f), Apply(poison, 3)), 82, 12, 4, 4, 11);
        E("OniFoe", "Oni", A, Style.Melee, "Oni", New("IronClub", "Iron Club", "#d04a5a", "04_ArmourBreaker", "25% chance on each attack: smashes for 50% physical damage and breaks the target's armour for 2 rounds.",
            AfterAttack(25), AttackTarget(), V("Impacts/CFXR2 Ground Hit", 0.4f), Hit(Phys, 0.5f), Apply(armourBreak, 2)), 108, 11, 6, 5, 8);

        // ---------------- villains: lead the teams
        E("Ravana", "Ravana", A, Style.Beam, "Rakshasa", New("TenHeadedWrath", "Ten-Headed Wrath", "#b03ad0", "TenArmedFury", "Each attack also hits 2 other enemies for 35% magical damage.",
            AfterAttack(100), Others(2), V("Fire/CFXR3 Hit Fire B (Air)", 0.35f), Hit(Magic, 0.35f)), 150, 13, 7, 6, 11, 1.25f);
        E("Mahishasura", "Mahishasura", T, Style.Melee, "Minotaur", New("BuffaloCharge", "Buffalo Charge", "#8a5a3a", "05_StunningBash", "25% chance on each attack: gores the target for 80% physical damage with a 40% chance to stun.",
            AfterAttack(25), AttackTarget(), V("Impacts/CFXR2 Ground Hit", 0.45f, shake: true), Hit(Phys, 0.8f), Maybe(40, stun, 1)), 155, 10, 8, 8, 9, 1.15f);
        E("Hiranyakashipu", "Hiranyakashipu", T, Style.Melee, "Oni", New("BoonOfInvincibility", "Boon of Invincibility", "#ffcf4a", "41_Unshakable", "When his HP drops below 40% (once per cycle): takes 60% less damage for 2 rounds.",
            new HealthThresholdTrigger { watch = HealthWatch.Self, healthPercent = 40, oncePerHero = true }, Self(), V("Light/CFXR3 Hit Light B (Air)", 0.45f),
            Apply(Eff("BoonOfInvincibility", "Boon of Invincibility", Buff, "BOO", "#ffcf4a", 2, "-60% damage taken.", C(Taken(-60))), 2)).Once(), 150, 10, 9, 8, 9, 1.15f);
        E("Kumbhakarna", "Kumbhakarna", T, Style.Melee, "Troll", New("WakingGiant", "Waking Giant", "#6f8f5a", "19_Earthshaker", "Every 3rd attack shakes the whole front row for 90% physical damage. Always takes 10% less damage.",
            new AttackTrigger { chancePercent = 100, everyNthAttack = 3 }, Row(Enemies(TargetCount.All), RowFilter.Front), V("Impacts/CFXR2 Ground Hit", 0.5f, SkillVfxStyle.Shockwave, "#6f8f5a"), Hit(Phys, 0.9f))
            .With(Eff("GiantsHide", "Giant's Hide", Buff, "GIA", "#6f8f5a", 1, "-10% damage taken.", C(Taken(-10)), whole: true, removable: false)), 185, 10, 8, 8, 5, 1.3f);
        var raktabija = E("Raktabija", "Raktabija", A, Style.Melee, "Oni", null, 135, 11, 6, 5, 10, 1.1f);
        HeroCreatorWindow.CreateOrUpdatePrefab(raktabija);
        E("Raktabija", "Raktabija", A, Style.Melee, "Oni", New("BloodClones", "Blood Clones", "#c0001a", "37_VampiricAura", "35% chance when attacked: his blood becomes a clone with 15% of his HP that takes hits for him for 2 rounds (one at a time).",
            new AttackedTrigger { chancePercent = 35 }, Self(), V("Liquids/CFXR2 Blood Shape Splash", 0.4f),
            new SummonAction { prefab = SummonPrefab("Raktabija"), healthPercentOfCaster = 15, lifetimeRounds = 2, onlyOneAtATime = true, applyEffect = guard }), 135, 11, 6, 5, 10, 1.1f);
        E("Narakasura", "Narakasura", A, Style.Melee, "Yama", New("TyrantsAssault", "Tyrant's Assault", "#a02a3a", "03_RendingBlow", "30% chance on each attack: strikes again for 60% physical damage and makes the target bleed for 2 rounds.",
            AfterAttack(30), AttackTarget(), V("Impacts/CFXR Hit A (Red)", 0.4f), Hit(Phys, 0.6f), Apply(bleed, 2)), 140, 12, 7, 7, 10, 1.15f);
        E("Bhasmasura", "Bhasmasura", A, Style.Melee, "Draugr", New("TouchOfAsh", "Touch of Ash", "#9a9a9a", "31_Assassinate", "When he attacks an enemy below 15% HP: turns it to ash.",
            AfterAttack(100), AttackTarget(), V("Fire/CFXR3 Hit Fire B (Air)", 0.45f, shake: true), new ExecuteAction { healthPercent = 15 }), 120, 13, 5, 5, 12, 1.1f);
        E("Medusa", "Medusa", S, Style.Arrow, "Naga", New("PetrifyingGaze", "Petrifying Gaze", "#8fae7a", "05_StunningBash", "20% chance on each attack: turns the target to stone, it loses its next turn.",
            AfterAttack(20), AttackTarget(), V("Misc/CFXR Flash", 0.4f), Apply(stun, 1)), 115, 12, 5, 5, 11, 1.1f);
        E("Kronos", "Kronos", A, Style.Beam, "Cyclops", New("SlowingOfTime", "Slowing of Time", "#7a6ad0", "28_WeakeningCurse", "25% chance each round: all enemies take 40% magical damage and lose 30% speed for 2 rounds.",
            OnTurn(25), Enemies(TargetCount.All), V("Magic Misc/CFXR3 Magic Aura A (Runic)", 0.3f, SkillVfxStyle.Shockwave, "#7a6ad0"), Hit(Magic, 0.4f),
            Apply(Eff("SlowedTime", "Slowed Time", Debuff, "SLO", "#7a6ad0", 2, "-30% speed.", C(Stat(HeroStatType.Speed, -30))), 2)), 160, 13, 7, 6, 8, 1.25f);
        E("Circe", "Circe", S, Style.Beam, "Radha", New("BeastPotion", "Beast Potion", "#b06ad9", "60_TwilightHex", "25% chance each round: turns the enemy with the highest attack into an animal, no skills and -30% attack for 1 round.",
            OnTurn(25), Enemies(TargetCount.One, TargetPick.HighestAttack), V("Misc/CFXR Magic Poof", 0.4f),
            Apply(Eff("BeastPotion", "Beast Potion", Debuff, "PIG", "#b06ad9", 1, "No skills, -30% attack.", Power(-30, new SilenceComponent()), control: true, turns: true), 1)), 110, 12, 5, 5, 11);
        E("Eris", "Eris", S, Style.Beam, "Kali", New("GoldenApple", "Golden Apple", "#e8c04a", "27_ChaosChant", "25% chance each round: confuses a random enemy for 2 rounds.",
            OnTurn(25), Enemies(TargetCount.One, TargetPick.Random), V("Misc/CFXR Magic Poof", 0.35f), Apply(confuse, 2)), 112, 12, 5, 5, 12);
        HeroCreatorWindow.CreateOrUpdatePrefab(AssetDatabase.LoadAssetAtPath<HeroDefinition>($"{EnemyDir}/NagaFoe.asset"));
        E("Echidna", "Echidna", S, Style.Beam, "Naga", New("MotherOfMonsters", "Mother of Monsters", "#7a9a4a", "59_VengefulSpirits", "30% chance each round: calls a serpent with 25% of her HP that enemies must attack, for 2 rounds (one at a time).",
            OnTurn(30), Self(), V("Misc/CFXR2 Poison Cloud", 0.4f),
            new SummonAction { prefab = SummonPrefab("NagaFoe"), healthPercentOfCaster = 25, lifetimeRounds = 2, onlyOneAtATime = true, applyEffect = taunt }), 135, 12, 6, 5, 9, 1.2f);
        E("Surtr", "Surtr", A, Style.Melee, "Agni", New("FlamesOfRagnarok", "Flames of Ragnarok", "#ff5a1a", "08_EmberStrike", "35% chance on each attack: burns the target for 15% of his attack each round for 3 rounds (stacks up to 3).",
            AfterAttack(35), AttackTarget(), V("Fire/CFXR3 Hit Fire B (Air)", 0.45f),
            Apply(Eff("RagnarokBurn", "Ragnarok's Fire", Debuff, "RAG", "#ff5a1a", 3, "Burns for 15% of Surtr's attack each round.", C(Burning(0.15f, ATK)), stacks: 3).Flames(), 3)), 145, 13, 6, 6, 9, 1.2f);   // flames, not the default tick (a poison cloud)
        E("Hel", "Hel", S, Style.Beam, "Yamuna", New("QueenOfTheDead", "Queen of the Dead", "#6a7a9a", "59_VengefulSpirits", "The first ally to fall (once per cycle): returns with 35% HP.",
            new HeroFallsTrigger { watch = FallWatch.AllyFalls }, Self(), V("Eerie/CFXR2 Souls Escape", 0.4f), new ReviveAction { healthPercent = 35 }).Once(), 125, 12, 6, 5, 10, 1.1f);
        E("Thrym", "Thrym", T, Style.Melee, "Troll", New("FrozenGrip", "Frozen Grip", "#8fd8ff", "29_Sunder", "25% chance when attacked: freezes the attacker, it can't act on its next turn.",
            new AttackedTrigger { chancePercent = 25 }, new SkillTargeting { side = TargetSide.Enemies, count = TargetCount.One, pick = TargetPick.TriggerSource }, V("Ice/CFXR3 Hit Ice B (Air)", 0.45f), Apply(bind, 1)), 165, 10, 8, 8, 7, 1.25f);
        E("Sekhmet", "Sekhmet", A, Style.Melee, "Ammit", New("Rampage", "Rampage", "#d0302a", "48_Bloodlust", "Always: +4% damage for every 10% HP she has lost, and heals for 12% of the damage she deals.",
            new PassiveTrigger(), Self(), null, Apply(Eff("Rampage", "Rampage", Buff, "RMP", "#d0302a", 1, "+4% damage per 10% HP lost; 12% lifesteal.",
                C(new RageComponent { percent = 4 }, new LifestealComponent { percent = 12 }), whole: true, removable: false))), 135, 13, 6, 5, 12, 1.15f);
        E("Pazuzu", "Pazuzu", A, Style.Beam, "Rakshasa", New("PlagueWind", "Plague Wind", "#a8b04a", "SwiftWind", "25% chance each round: a foul wind hits all enemies for 50% magical damage with a 30% chance to poison each.",
            OnTurn(25), Enemies(TargetCount.All), V("Misc/CFXR2 Poison Cloud", 0.4f, SkillVfxStyle.Shockwave, "#a8b04a"), Hit(Magic, 0.5f), Maybe(30, poison, 2)), 130, 13, 6, 5, 12, 1.15f);
        E("Humbaba", "Humbaba", T, Style.Melee, "Minotaur", New("CedarGuardian", "Cedar Guardian", "#4a8a4a", "33_TauntingRoar", "At the start of rounds 1 and 6 of each cycle: gains a shield of 15% of his max HP and forces all enemies to attack him for 1 round.",
            new RoundStartTrigger { rounds = new List<int> { 1, 6 } }, Self(), V("Nature/CFXR3 Shield Leaves A (Lit)", 0.4f), Shield(15), Apply(taunt, 1)), 165, 10, 9, 8, 7, 1.25f);
        E("BabaYaga", "Baba Yaga", S, Style.Beam, "Annapurna", New("WitchsHex", "Witch's Hex", "#8a4ad0", "57_CurseofFrailty", "30% chance each round: hexes 2 enemies, +20% damage taken and -40% healing received for 2 rounds.",
            OnTurn(30), Enemies(TargetCount.Several, TargetPick.Random, 2), V("Eerie/CFXR2 Skull Head Alt", 0.35f),
            Apply(Eff("WitchsHex", "Witch's Hex", Debuff, "HEX", "#8a4ad0", 2, "+20% damage taken, -40% healing received.", C(Taken(20), new HealingReceivedComponent { percent = -40 })), 2)), 120, 12, 6, 5, 10);

        // ---------------- high beasts: bosses
        E("HydraFoe", "Hydra", T, Style.Melee, "Hydra", New("RegrowingHeads", "Regrowing Heads", "#3aa08a", "44_Regeneration", "Each attack also bites another enemy for 40% physical damage. Heals 4% of its max HP each round.",
            AfterAttack(100), Others(1), V("Impacts/CFXR Hit A (Red)", 0.35f), Hit(Phys, 0.4f))
            .With(Eff("RegrowingHeads", "Regrowing Heads", Buff, "HED", "#3aa08a", 1, "Heals 4% of max HP each round.",
                C(new HealOverTimeComponent { amount = new SkillAmount(ValueSource.TargetMaxHealth, INT, 4f) }), whole: true, removable: false)), 230, 12, 8, 7, 9, 1.3f);
        E("CerberusFoe", "Cerberus", A, Style.Melee, "Cerberus", New("TripleBite", "Triple Bite", "#e05a3a", "02_Cleave", "Each attack also bites 2 other enemies for 35% physical damage.",
            AfterAttack(100), Others(2), V("Impacts/CFXR Hit A (Red)", 0.35f), Hit(Phys, 0.35f)), 215, 12, 7, 7, 11, 1.3f);
        E("FenrirFoe", "Fenrir", A, Style.Melee, "Fenrir", New("Unchained", "Unchained", "#7a8ab0", "40_LastStand", "Below 50% HP each attack bites again for 60% physical damage. Always: +4% damage for every 10% HP lost.",
            new AttackTrigger { chancePercent = 100, ownerBelowPercent = 50 }, AttackTarget(), V("Impacts/CFXR Hit A (Red)", 0.4f), Hit(Phys, 0.6f))
            .With(Eff("Unchained", "Unchained", Buff, "FEN", "#7a8ab0", 1, "+4% damage per 10% HP lost.", C(new RageComponent { percent = 4 }), whole: true, removable: false)), 210, 13, 7, 6, 13, 1.3f);
        E("JormungandrFoe", "Jormungandr", T, Style.Melee, "Jormungandr", New("WorldVenom", "World Venom", "#4a9a6a", "07_VenomEdge", "35% chance each round: poisons all enemies for 2 rounds.",
            OnTurn(35), Enemies(TargetCount.All), V("Misc/CFXR2 Poison Cloud", 0.4f, SkillVfxStyle.Shockwave, "#4a9a6a"), Apply(poison, 2)), 240, 12, 8, 8, 8, 1.3f);
        E("OrochiFoe", "Yamata no Orochi", A, Style.Melee, "Orochi", New("EightHeads", "Eight Heads", "#c0503a", "TenArmedFury", "40% chance each round: its heads strike 4 enemies for 45% physical damage.",
            OnTurn(40), Enemies(TargetCount.Several, TargetPick.Random, 4), V("Impacts/CFXR Hit A (Red)", 0.4f), Hit(Phys, 0.45f)), 235, 12, 7, 7, 10, 1.3f);
        E("VritraFoe", "Vritra", T, Style.Melee, "Vritra", New("DroughtCoil", "Drought Coil", "#c0903a", "DarkCurrent", "30% chance each round: all enemies receive 50% less healing for 2 rounds. Always takes 20% less damage.",
            OnTurn(30), Enemies(TargetCount.All), V("Fire/CFXR3 Hit Fire B (Air)", 0.35f, SkillVfxStyle.Shockwave, "#c0903a"),
            Apply(Eff("Drought", "Drought", Debuff, "DRY", "#c0903a", 2, "-50% healing received.", C(new HealingReceivedComponent { percent = -50 })), 2))
            .With(Eff("DragonScales", "Dragon Scales", Buff, "SCL", "#c0903a", 1, "-20% damage taken.", C(Taken(-20)), whole: true, removable: false)), 245, 12, 8, 8, 8, 1.3f);
    }

    static GameObject SummonPrefab(string id)
    {
        var p = AssetDatabase.FindAssets(id + " t:Prefab").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(x => System.IO.Path.GetFileNameWithoutExtension(x) == id);
        if (p == null) report.Add("no prefab for " + id);
        return p != null ? AssetDatabase.LoadAssetAtPath<GameObject>(p) : null;
    }
}
