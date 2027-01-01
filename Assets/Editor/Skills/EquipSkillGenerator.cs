using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Heroes > Generate Equip Skills
/// Builds the 67 equipable skills from the "Equip skills" sheet (Hindu Gods &amp; Goddesses.xlsx) as normal skill
/// and status-effect assets, so they can be tweaked afterwards in the Skill Creator.
/// "Create missing" never touches assets that already exist; "Overwrite all" resets them to these values.
/// </summary>
public static class EquipSkillGenerator
{
    public const string SkillDir = "Assets/Heroes/Skills/Equip";
    public const string EffectDir = "Assets/Heroes/StatusEffects/Equip";
    const string Fx = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/";

    static bool overwrite;
    static HashSet<string> only;

    /// <summary>Whether an existing asset (file name without extension) gets rewritten.</summary>
    static bool Overwrites(string file) => overwrite && (only == null || only.Contains(file));
    static int created, updated, kept;

    [MenuItem("Tools/Heroes/Generate Equip Skills/Create Missing")]
    static void CreateMissing() => Debug.Log(Generate(false));

    [MenuItem("Tools/Heroes/Generate Equip Skills/Overwrite All")]
    static void OverwriteAll()
    {
        if (EditorUtility.DisplayDialog("Overwrite equip skills?",
                "Resets all 67 equip skills and their status effects to the spreadsheet values. Your edits to them are lost.",
                "Overwrite", "Cancel"))
            Debug.Log(Generate(true));
    }

    /// <param name="onlyFiles">With overwrite: rewrite only these asset files (e.g. "56_Ambush", "ArmourBreak"); null = all.</param>
    public static string Generate(bool overwriteExisting, IEnumerable<string> onlyFiles = null)
    {
        overwrite = overwriteExisting;
        only = onlyFiles != null ? new HashSet<string>(onlyFiles) : null;
        created = updated = kept = 0;
        Folder(SkillDir);
        Folder(EffectDir);

        try
        {
            AssetDatabase.StartAssetEditing();
            BuildAll();
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            AssetDatabase.SaveAssets();
        }
        return $"Equip skills: {created} created, {updated} overwritten, {kept} kept as they were.";
    }

    static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        Folder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }

    // ================================================================================== the 60 skills

    static void BuildAll()
    {
        // ---------------- shared status effects ----------------
        var stun = AssetDatabase.LoadAssetAtPath<StatusEffectDefinition>("Assets/Heroes/StatusEffects/Stun.asset");
        if (stun != null && !stun.isControl) { stun.isControl = true; EditorUtility.SetDirty(stun); }
        if (stun != null && stun.applyVfx == null) { stun.applyVfx = Prefab("Impacts/CFXR Hit D 3D (Yellow)"); stun.applyVfxSize = 0.3f; EditorUtility.SetDirty(stun); }

        var bleed = Eff("Bleed", "Bleed", EffectKind.Debuff, "BLD", "#d23a3a", 2, "Takes 8% ATK physical damage each round.",
                        new[] { Dot(DamageType.Physical, 0.08f) }, vfx: "Liquids/CFXR2 Blood Shape Splash", vfxSize: 0.3f);
        var poison = Eff("Poison", "Poison", EffectKind.Debuff, "PSN", "#7bd13a", 3, "Takes 5% ATK magical damage each round. Stacks up to 3.",
                         new[] { Dot(DamageType.Magical, 0.05f) }, stacks: 3, vfx: "Misc/CFXR2 Poison Cloud", vfxSize: 0.25f);
        var burn = Eff("Burn", "Burn", EffectKind.Debuff, "BRN", "#ff7a1a", 2, "Takes 8% ATK magical damage each round.",
                       new[] { Dot(DamageType.Magical, 0.08f) }, vfx: "Fire/CFXR3 Hit Fire B (Air)", vfxSize: 0.3f);
        var armourBreak = Eff("ArmourBreak", "Armour Break", EffectKind.Debuff, "AR-", "#b08a5a", 3, "-20% armour.",
                              new[] { Stat(HeroStatType.Armour, -20) }, vfx: "Sword Trails/Plain/CFXR4 Sword Hit PLAIN (Cross)", vfxSize: 0.3f);
        var disarm = Eff("Disarm", "Disarm", EffectKind.Debuff, "DSM", "#c9c9c9", 2, "Can't make normal attacks. Skills still work.",
                         new StatusEffectComponent[] { new DisarmComponent() }, control: true, turns: true, vfx: "Misc/CFXR3 Hit Misc A", vfxSize: 0.3f);
        disarm.headMark = StunMarks.Style.Disarmed; disarm.applyText = "Disarmed!";   // crossed-out sword over the head (user, 2026-12-31)
        var silence = Eff("Silence", "Silence", EffectKind.Debuff, "SIL", "#8a7dff", 2, "Skills can't trigger.",
                          new StatusEffectComponent[] { new SilenceComponent() }, control: true, turns: true, vfx: "Texts/CFXR2 _CURSED_", vfxSize: 0.22f);
        var healBreak = Eff("HealBreak", "Heal Break", EffectKind.Debuff, "HB", "#b2486e", 2, "-30% healing received.",
                            new StatusEffectComponent[] { new HealingReceivedComponent { percent = -30 } }, vfx: "Misc/CFXR2 Broken Heart", vfxSize: 0.3f);
        healBreak.applyText = "Heal Break!";
        var momentum = Eff("Momentum", "Momentum", EffectKind.Buff, "MOM", "#ffb347", 1, "+3% ATK per stack, up to 10 stacks. Lasts the cycle.",
                           new[] { Stat(HeroStatType.Attack, 3) }, whole: true, stacks: 10);
        var mark = Eff("HuntersMark", "Hunter's Mark", EffectKind.Debuff, "MRK", "#ff5252", 2, "Takes +15% damage from all sources.",
                       new StatusEffectComponent[] { new DamageTakenModifierComponent { appliesTo = DamageFilter.All, percent = 15 } },
                       vfx: "Misc/CFXR Flash", vfxSize: 0.3f);
        var warCry = Eff("WarCry", "War Cry", EffectKind.Buff, "WAR", "#ff9440", 2, "+10% ATK.", new[] { Stat(HeroStatType.Attack, 10) });
        var blind = Eff("Blind", "Blind", EffectKind.Debuff, "BLN", "#5f5f6e", 1, "Misses every attack and damaging skill.",
                        new StatusEffectComponent[] { new MissChanceComponent { chancePercent = 100 } }, turns: true,
                        vfx: "Misc/CFXR3 Hit Misc F Smoke", vfxSize: 0.35f);
        var confuse = Eff("Confuse", "Confuse", EffectKind.Debuff, "CNF", "#d98cff", 1, "50% chance its attack hits its own ally (itself if it has none).",
                          new StatusEffectComponent[] { new ConfuseComponent { chancePercent = 50, target = ConfuseTarget.OwnAlly } }, control: true, turns: true,
                          vfx: "Magic Misc/CFXR4 Falling Stars", vfxSize: 0.3f);
        // Chaos Chant's own confuse: it always hits its own ally (user, 2026-12-31); the shared Confuse (Eris) stays 50%
        var chaosConfuse = Eff("ChaosConfuse", "Confuse", EffectKind.Debuff, "CNF", "#d98cff", 1, "Its attack hits its own ally (itself if it has none).",
                          new StatusEffectComponent[] { new ConfuseComponent { chancePercent = 100, target = ConfuseTarget.OwnAlly } }, control: true, turns: true,
                          vfx: "Magic Misc/CFXR4 Falling Stars", vfxSize: 0.3f);
        chaosConfuse.headMark = StunMarks.Style.Hash;
        var weakness = Eff("Weakness", "Weakness", EffectKind.Debuff, "WK", "#8c6bb0", 2, "-15% ATK.", new[] { Stat(HeroStatType.Attack, -15) },
                           vfx: "Eerie/CFXR2 Souls Escape", vfxSize: 0.3f);
        // purple flash in place of the skulls (user, 2026-12-31); a Lana Studio prefab, outside the Fx folder Prefab() reads
        weakness.applyVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Lana Studio/Hyper Casual FX/Prefabs/Flash/Flash_blue_purple.prefab");
        weakness.applyVfxSize = 0.09f;
        var sundered = Eff("Sundered", "Sundered", EffectKind.Debuff, "SND", "#c46a3a", 2, "-15% armour and -15% defense (magic resist).",
                           new[] { Stat(HeroStatType.Armour, -15), Stat(HeroStatType.Defense, -15) });
        var roar = Eff("TauntingRoar", "Taunting Roar", EffectKind.Buff, "ROR", "#e85d3a", 2, "Enemies must attack this hero. Takes 35% less damage.",   // 2 rounds; -35% (balance pass, 2027-01-01)
                       new StatusEffectComponent[] { new TauntComponent(), new DamageTakenModifierComponent { percent = -35 } });

        // passives: last the whole cycle, can't be dispelled
        StatusEffectDefinition P(string file, string name, string label, string hex, string desc, params StatusEffectComponent[] c) =>
            Eff(file, name, EffectKind.Buff, label, hex, 1, desc, c, whole: true, removable: false);

        var ironSkin = P("IronSkin", "Iron Skin", "IRN", "#a7b4c2", "-12% physical damage taken.",
                         new DamageTakenModifierComponent { appliesTo = DamageFilter.Physical, percent = -12 });
        var spiritWard = P("SpiritWard", "Spirit Ward", "SPW", "#9fb8ff", "-12% magical damage taken.",
                           new DamageTakenModifierComponent { appliesTo = DamageFilter.Magical, percent = -12 });
        var evasion = P("Evasion", "Evasion", "EVA", "#8ee6ff", "+12% dodge chance.", new DodgeModifierComponent { dodgeChance = 12 });
        var vampiric = P("VampiricAura", "Vampiric Aura", "VAM", "#c2185b", "Heals 50% of damage dealt.", new LifestealComponent { percent = 50 });   // was 15 (user, 2026-12-31)
        var thorns = P("Thorns", "Thorns", "THN", "#6fae3e", "Reflects 10% of physical damage taken to every enemy.",
                       new ReflectDamageComponent { appliesTo = DamageFilter.Physical, percent = 10, toAllEnemies = true });
        var lastStand = P("LastStand", "Last Stand", "LST", "#ff6b3d", "+25% damage while below 30% HP.",
                          new ConditionalDamageComponent { condition = DamageCondition.SelfBelowHealth, healthPercent = 30, percent = 25 });
        var unshakable = P("Unshakable", "Unshakable", "UNS", "#d8d8f0", "50% chance to resist stun, silence, disarm, confuse, charm or bind.",
                           new ControlResistComponent { chancePercent = 50 });
        var critEye = P("CriticalEye", "Critical Eye", "CEY", "#ffd54a", "+25% crit chance.", new CritModifierComponent { critChance = 25 });   // was 10: Brutal Crits outclassed it (user, 2026-12-31)
        var brutal = P("BrutalCrits", "Brutal Crits", "BRU", "#ff8a1a", "+15% crit chance. Crits deal +30% extra damage.", new CritModifierComponent { critChance = 15, critDamage = 30 });   // +15% chance added (user, 2026-12-31)
        var regen = P("Regeneration", "Regeneration", "RGN", "#5fe07a", "Heals 5% max HP at the end of every round.",
                      new HealOverTimeComponent { amount = new SkillAmount(ValueSource.TargetMaxHealth, HeroStatType.Intelligence, 5f) });   // 12% won every fight; 5% (balance pass, 2027-01-01)
        var counter = P("CounterStance", "Counter Stance", "CTR", "#ff9a50", "When hit: 20% chance to counterattack for 70% physical damage.",
                        new CounterAttackComponent { chancePercent = 20, power = 0.7f });
        var precision = P("Precision", "Precision", "PRC", "#ffe7a0", "Its attacks can't be dodged. +10% crit chance.", new DodgeModifierComponent { ignoreTargetDodge = 100 }, new CritModifierComponent { critChance = 10 });   // was 5 (user, 2026-12-31)
        var arcane = P("ArcaneFocus", "Arcane Focus", "ARC", "#b088ff", "+10% magical damage.",
                       new DamageDealtModifierComponent { appliesTo = DamageFilter.Magical, percent = 10 });
        var burden = P("SharedBurden", "Shared Burden", "SHB", "#7fa6c9", "Takes 20% of the damage dealt to its lowest-HP ally.",
                       new ShareDamageComponent { percent = 20 });
        var executioner = P("Executioner", "Executioner", "EXE", "#d02f2f", "+20% damage against targets below 50% HP.",
                            new ConditionalDamageComponent { condition = DamageCondition.TargetBelowHealth, healthPercent = 50, percent = 20 });
        var steadyGuard = Eff("SteadyGuard", "Steady Guard", EffectKind.Buff, "STG", "#8fb3d9", 1, "+4.5% defense per stack, up to 45% (10 stacks).",
                              new[] { Stat(HeroStatType.Defense, 4.5f) }, whole: true, stacks: 10, removable: false);
        var bloodlust = Eff("Bloodlust", "Bloodlust", EffectKind.Buff, "BLU", "#b3001b", 1, "+15% ATK for the whole fight. Stacks up to 2.",
                            new[] { Stat(HeroStatType.Attack, 15) }, whole: true, stacks: 2);   // no burst: the skill's red flare is the look
        bloodlust.survivesCycles = true;   // the whole fight, not cleared at a new cycle (user, 2026-12-31)

        // commands
        var banner = Eff("BattleBanner", "Battle Banner", EffectKind.Buff, "BAN", "#ffcf40", 1, "+8% ATK per stack for the whole fight; one more stack every 10 rounds.",
                         new[] { Stat(HeroStatType.Attack, 8) }, whole: true, stacks: 10);   // 50 rounds max = 5 stacks
        banner.survivesCycles = true;   // a stack at the start of each 10-round cycle, kept all fight (user, 2027-01-01)
        var shieldWall = Eff("ShieldWall", "Shield Wall", EffectKind.Buff, "SHW", "#7fc4ff", 3, "Shield of 8% max HP; what is left disappears when it ends.",
                             new StatusEffectComponent[] { new TimedShieldComponent { amount = new SkillAmount(ValueSource.TargetMaxHealth, HeroStatType.Intelligence, 8f) } });   // no burst: the shield look is enough (user, 2027-01-01)
        var frailty = Eff("Frailty", "Frailty", EffectKind.Debuff, "FRL", "#9e6b8f", 3, "-40% healing received; all buffs 50% weaker (shields not).",
                          new StatusEffectComponent[] { new HealingReceivedComponent { percent = -40 }, new BuffPowerComponent { percent = -50 } });   // user, 2027-01-01
        var clearMind = Eff("ClearMind", "Clear Mind", EffectKind.Buff, "CLM", "#c8f0ff", 1, "Immune to control effects (stun, silence, disarm, confuse, charm, bind).",
                            new StatusEffectComponent[] { new ControlResistComponent { chancePercent = 100 } });
        var vengeful = Eff("VengefulSpirits", "Vengeful Spirits", EffectKind.Buff, "VEN", "#9ad0ff", 1, "+10% ATK per stack, no stack limit.",
                           new[] { Stat(HeroStatType.Attack, 10) }, whole: true, stacks: 999);   // buff aura only, no skulls (user, 2027-01-01)
        var hex = Eff("TwilightHex", "Twilight Hex", EffectKind.Debuff, "HEX", "#6a4fb0", 2, "-50% ATK.", new[] { Stat(HeroStatType.Attack, -50) },
                      vfx: "Texts/CFXR2 _CURSED_", vfxSize: 0.22f);

        // ---------------- ASSAULT (after the normal attack) ----------------
        const string assault = "#ff8a4a";
        Skill(1, "Twin Strike", SkillType.Assault, assault, "35% chance after a normal attack: attack the same target again for 80% physical damage.",
              AfterAttack(35), AttackTarget(), SkillDelivery.Melee, V("Sword Trails/Plain/CFXR4 Sword Hit PLAIN (Cross)", 0.35f),
              Dmg(DamageType.Physical, 0.8f));
        Skill(2, "Cleave", SkillType.Assault, assault, "30% chance after a normal attack: hit up to 2 enemies next to the target for 60% physical damage each.",
              AfterAttack(30), new SkillTargeting { side = TargetSide.Enemies, count = TargetCount.Several, number = 2, pick = TargetPick.Nearest, excludeAttackTarget = true },
              SkillDelivery.Mirror, V("Sword Trails/Plain/CFXR4 Sword Hit PLAIN (Cross)", 0.35f), Dmg(DamageType.Physical, 0.6f));
        Skill(3, "Rending Blow", SkillType.Assault, "#d23a3a", "30% chance after a normal attack: Bleed (8% ATK physical per round) for 2 rounds.",
              AfterAttack(30), AttackTarget(), SkillDelivery.Instant, V("Impacts/CFXR Hit A (Red)", 0.35f, SkillVfxStyle.Slash, "#b3121c"), Apply(bleed));   // blood-red slash + red spray, then the bleed (user, 2026-12-31)
        Skill(4, "Armour Breaker", SkillType.Assault, "#b08a5a", "30% chance after a normal attack: -20% armour for 3 rounds.",
              AfterAttack(30), AttackTarget(), SkillDelivery.Instant, null, Apply(armourBreak, 3));
        Skill(5, "Stunning Bash", SkillType.Assault, "#f2cc26", "20% chance after a normal attack: Stun for 2 rounds.",
              AfterAttack(20), AttackTarget(), SkillDelivery.Instant, OnTop(V("Texts/CFXR2 _WHAM_ 3", 0.22f)), Apply(stun, 2));   // WHAM! over every hero (user, 2026-12-31)
        Skill(6, "Spark Touch", SkillType.Assault, "#7ad7ff", "35% chance after a normal attack: +70% magical damage.",
              AfterAttack(35), AttackTarget(), SkillDelivery.Instant, V("Electric/CFXR3 Hit Electric C (Air)", 0.4f), Dmg(DamageType.Magical, 0.7f, HeroStatType.Intelligence));
        Skill(7, "Venom Edge", SkillType.Assault, "#7bd13a", "35% chance after a normal attack: Poison (5% ATK magical per round) for 3 rounds. Stacks up to 3.",
              AfterAttack(35), AttackTarget(), SkillDelivery.Instant, V("Texts/CFXR4 _POISONED_", 0.22f, SkillVfxStyle.Slash, "#5fd11f"), Apply(poison));   // toxic green slash + POISONED! (user, 2026-12-31)
        Skill(8, "Ember Strike", SkillType.Assault, "#ff7a1a", "25% chance after a normal attack: Burn (8% ATK magical per round) for 2 rounds.",
              AfterAttack(25), AttackTarget(), SkillDelivery.Instant, V("Fire/CFXR3 Hit Fire B (Air)", 0.35f, SkillVfxStyle.Slash, "#ff7a1a"), Apply(burn));   // a flaming slash, then the flames catch (user, 2026-12-31)
        Skill(9, "Executioner's Edge", SkillType.Assault, "#d02f2f", "Always: +20% damage against enemies below 50% HP.",
              new PassiveTrigger(), Self(), SkillDelivery.Instant, null, Apply(executioner));
        Skill(10, "Disarming Strike", SkillType.Assault, "#c9c9c9", "16% chance after a normal attack: Disarm for 2 rounds (can't normal attack; skills still work).",
              AfterAttack(16), AttackTarget(), SkillDelivery.Instant, null, Apply(disarm, 2));   // 2 rounds (user, 2026-12-31)
        Skill(11, "Hush Blow", SkillType.Assault, "#8a7dff", "20% chance after a normal attack: Silence for 2 rounds.",
              AfterAttack(20), AttackTarget(), SkillDelivery.Instant, null, Apply(silence, 2));   // 2 rounds (user, 2026-12-31)
        Skill(12, "Shield Shatter", SkillType.Assault, "#9fd8ff", "30% chance after a normal attack: destroys a shielded enemy's whole shield (Hamsa or any hero with a shield first). " +
              "If no enemy has a shield: 25% INT magical damage to the attacked target.",
              AfterAttack(30), new SkillTargeting { side = TargetSide.Enemies, count = TargetCount.One, pick = TargetPick.Shielded, includeSummons = true },
              SkillDelivery.Instant, V("Electric/CFXR3 Hit Electric C (Air)", 0.3f),
              new ShatterShieldAction { percent = 100, onlyIfShielded = false, fallbackMagicalPower = 0.25f });   // whole shield, 25% fallback (user, 2026-12-31)
        Skill(13, "Momentum", SkillType.Assault, "#ffb347", "40% chance after a normal attack: +3% ATK for the rest of the cycle, up to 10 stacks.",
              AfterAttack(40), Self(), SkillDelivery.Instant, null, Apply(momentum));
        Skill(14, "Heal Breaker", SkillType.Assault, "#b2486e", "30% chance after a normal attack: -30% healing received for 2 rounds.",
              AfterAttack(30), AttackTarget(), SkillDelivery.Instant, null, Apply(healBreak));   // the red broken-heart burst stays (user, 2026-12-31: better than a green heart)

        // ---------------- ACTIVE (chance on the hero's turn, before the attack) ----------------
        Skill(15, "Fire Arrow Volley", SkillType.Active, "#ff6a2a", "35% chance on turn: flaming arrows hit 2 random enemies for 90% magical damage and Burn them (8% ATK magical per round) for 2 rounds.",
              OnTurn(35), Enemies(TargetCount.Several, TargetPick.Random, 2), SkillDelivery.Ranged, V("Fire/CFXR3 Hit Fire B (Air)", 0.45f, SkillVfxStyle.Arrow),
              Dmg(DamageType.Magical, 0.9f, HeroStatType.Intelligence), Apply(burn, 2, onlyIfLanded: true));   // flaming arrows + burn (user, 2026-12-31)
        Skill(16, "Thunderclap", SkillType.Active, "#7ad7ff", "25% chance on turn: 70% magical damage to all enemies.",
              OnTurn(25), Enemies(TargetCount.All), SkillDelivery.Instant, V("Electric/CFXR3 Hit Electric C (Air)", 0.45f, SkillVfxStyle.ChainLightning, "#7ad7ff", shake: true),   // chain lightning, look A (user, 2026-12-31)
              Dmg(DamageType.Magical, 0.7f, HeroStatType.Intelligence));
        Skill(17, "Piercing Spear", SkillType.Active, "#e0e6ff", "35% chance on turn: 150% physical damage to one enemy, ignoring ALL armour.",
              OnTurn(35), Enemies(TargetCount.One), SkillDelivery.Melee, V("Impacts/CFXR Hit A (Red)", 0.4f, SkillVfxStyle.Thrust, "#4585f2"),   // matches the asset
              Dmg(DamageType.Physical, 1.5f, pen: 100));   // all armour (user, 2026-12-31)
        Skill(18, "Hunter's Mark", SkillType.Active, "#ff5252", "40% chance on turn: the lowest-HP enemy takes +15% damage from all sources for 2 rounds.",
              OnTurn(40), Enemies(TargetCount.One, TargetPick.LowestHealth), SkillDelivery.Instant, null, Apply(mark));
        Skill(19, "Earthshaker", SkillType.Active, "#c9a25f", "25% chance on turn: 70% physical damage to all enemies, 15% chance to stun each.",
              OnTurn(25), new SkillTargeting { side = TargetSide.Enemies, count = TargetCount.All },   // all enemies, not just the front row (user, 2026-12-31)
              SkillDelivery.Instant, V("Impacts/CFXR2 Ground Hit", 0.5f, SkillVfxStyle.EarthShatter, "#c9a25f"),
              Dmg(DamageType.Physical, 0.7f), Apply(stun, 1, chance: 15, onlyIfLanded: true));
        Skill(20, "War Cry", SkillType.Active, "#ff9440", "40% chance on turn: all allies +10% ATK for 2 rounds.",
              OnTurn(40), Allies(TargetCount.All), SkillDelivery.Instant, null, Apply(warCry));
        Skill(21, "Healing Light", SkillType.Active, "#66ff88", "45% chance on turn: heal the lowest-HP ally for 7% of their max HP.",
              OnTurn(45), Allies(TargetCount.One, TargetPick.LowestHealthPercent), SkillDelivery.Instant, V("Light/CFXR3 Hit Light B (Air)", 0.4f),
              Heal(7));
        Skill(22, "Rejuvenate", SkillType.Active, "#8cffb0", "10% chance on turn: heal all allies for 10% of their max HP.",
              OnTurn(10), Allies(TargetCount.All), SkillDelivery.Instant, V(null, 0.4f, SkillVfxStyle.OutlineGlow), Heal(10));   // matches the asset
        Skill(23, "Purge", SkillType.Active, "#fff2a8", "60% chance on turn: remove all debuffs from 2 allies (debuffed allies first, otherwise random).",
              OnTurn(60), Allies(TargetCount.Several, TargetPick.MostDebuffs, 2), SkillDelivery.Instant, null,
              new RemoveEffectsAction { kind = EffectKind.Debuff, count = 0, onlyIfSomethingToRemove = false });
        Skill(24, "Dispel", SkillType.Active, "#c0a8ff", "50% chance on turn: remove all buffs from one enemy.",
              OnTurn(50), Enemies(TargetCount.One), SkillDelivery.Instant, V("Misc/CFXR Magic Poof", 0.35f),
              new RemoveEffectsAction { kind = EffectKind.Buff, count = 0 });
        Skill(25, "Smoke Screen", SkillType.Active, "#8a8a9a", "25% chance on turn: Blind 2 random enemies (they miss everything) for 1 round.",
              OnTurn(25), Enemies(TargetCount.Several, TargetPick.Random, 2), SkillDelivery.Instant, null, Apply(blind, 1));
        Skill(26, "Guardian Ward", SkillType.Active, "#9fd8ff", "40% chance on turn: shield the lowest-HP ally for 10% of their max HP.",
              OnTurn(40), Allies(TargetCount.One, TargetPick.LowestHealthPercent), SkillDelivery.Instant, null,
              new ShieldAction { amount = new SkillAmount(ValueSource.TargetMaxHealth, HeroStatType.Intelligence, 10f) });
        Skill(27, "Chaos Chant", SkillType.Active, "#d98cff", "20% chance when an enemy attacks this hero: Confuse that attacker for 1 round (it attacks its own ally, or itself if it has none).",
              new AttackedTrigger { chancePercent = 20 }, new SkillTargeting { side = TargetSide.Enemies, count = TargetCount.One, pick = TargetPick.TriggerSource },
              SkillDelivery.Instant, null, Apply(chaosConfuse, 1));   // matches the asset (when attacked); 100% own ally (user, 2026-12-31)
        Skill(28, "Weakening Curse", SkillType.Active, "#8c6bb0", "35% chance on turn: one enemy -15% ATK for 2 rounds.",
              OnTurn(35), Enemies(TargetCount.One), SkillDelivery.Instant, null, Apply(weakness));
        Skill(29, "Sunder", SkillType.Active, "#c46a3a", "50% chance on turn: 2 enemies -15% armour and magic resist for 2 rounds.",
              OnTurn(50), Enemies(TargetCount.Several, TargetPick.Random, 2), SkillDelivery.Instant, null,   // no burst: matches the asset (user kept it plain, 2026-12-31)
              Apply(sundered));
        Skill(30, "Meteor Fall", SkillType.Active, "#ff4a1a", "10% chance on turn: a meteor hits one enemy for 200% magical damage; the ground cracks and it is Stunned and Burns (8% ATK magical) for 1 round. 10% chance to strike again.",
              OnTurn(10), Enemies(TargetCount.One), SkillDelivery.Instant, V("Explosions/CFXR3 Fire Explosion B", 0.6f, SkillVfxStyle.Meteor, shake: true),
              Dmg(DamageType.Magical, 2f, HeroStatType.Intelligence, again: 10), Apply(burn, 1, onlyIfLanded: true),
              Apply(stun, 1, onlyIfLanded: true));   // 10%, burn + stun 1 round, cracks on impact (user, 2026-12-31)
        Skill(31, "Assassinate", SkillType.Active, "#ff4d6d", "25% chance on turn: slips behind the rearmost enemy and strikes it for 160% physical damage.",
              OnTurn(25), new SkillTargeting { side = TargetSide.Enemies, count = TargetCount.One, pick = TargetPick.Farthest },
              SkillDelivery.Melee, Behind(V("Liquids/CFXR2 Blood Shape Splash", 0.35f)), Dmg(DamageType.Physical, 1.6f));   // rearmost, from behind (user, 2026-12-31)
        Skill(32, "Rally", SkillType.Active, "#ffd27a", "30% chance on turn: one random ally gets an extra normal attack this round.",
              OnTurn(30), Allies(TargetCount.One, TargetPick.Random), SkillDelivery.Instant, V("Texts/CFXR3 _WOW_", 0.22f), new ExtraAttackAction());
        Skill(33, "Taunting Roar", SkillType.Active, "#e85d3a", "30% chance on turn: taunt all enemies for 2 rounds; the hero takes 50% less damage while it lasts.",
              OnTurn(30), Self(), SkillDelivery.Instant, null, Apply(roar, 2));   // no burst: matches the asset (user, 2026-12-31)

        // ---------------- PASSIVE (self) ----------------
        const string passive = "#6fe0a0";
        SkillDefinition Passive(int n, string name, string desc, StatusEffectDefinition fx, string hex = passive) =>
            Skill(n, name, SkillType.Passive, hex, desc, new PassiveTrigger(), Self(), SkillDelivery.Instant, null, Apply(fx));

        Passive(34, "Iron Skin", "Always: -12% physical damage taken.", ironSkin, "#a7b4c2");
        Passive(35, "Spirit Ward", "Always: -12% magical damage taken.", spiritWard, "#9fb8ff");
        Passive(36, "Evasion", "Always: +12% dodge chance.", evasion, "#8ee6ff");
        Passive(37, "Vampiric Aura", "Always: heal self for 50% of damage dealt.", vampiric, "#c2185b");
        Passive(38, "Thorns", "When hit: reflect 10% of physical damage taken to every enemy.", thorns, "#6fae3e");
        var secondWind = Skill(39, "Second Wind", SkillType.Passive, "#66ff88", "The first time below 30% HP: heal self to full HP. Once per match.",
              new HealthThresholdTrigger { watch = HealthWatch.Self, healthPercent = 30, timing = TriggerTiming.Immediately, oncePerHero = true },
              Self(), SkillDelivery.Instant, V(null, 0.45f, SkillVfxStyle.OutlineGlow), Heal(100));   // full heal, was 60% (user, 2026-12-31); green glow as the asset
        if (secondWind != null) { secondWind.maxUsesPerBattle = 1; secondWind.resetsEachCycle = false; }
        Passive(40, "Last Stand", "While below 30% HP: +25% damage.", lastStand, "#ff6b3d");
        Passive(41, "Unshakable", "When hit by control: 50% chance to resist stun, silence, disarm, confuse, charm or bind.", unshakable, "#d8d8f0");
        Passive(42, "Critical Eye", "Always: +25% crit chance.", critEye, "#ffd54a");
        Passive(43, "Brutal Crits", "Always: +15% crit chance, and crits deal +30% extra damage.", brutal, "#ff8a1a");
        Passive(44, "Regeneration", "End of every round: heal self for 5% of max HP.", regen, "#5fe07a");
        Passive(45, "Counter Stance", "When hit: 20% chance to counterattack for 70% physical damage.", counter, "#ff9a50");
        Skill(46, "Fortify", SkillType.Passive, "#7fc4ff", "20% chance at the start of every round: shield self for 10% of max HP.",
              Chance(20), Self(), SkillDelivery.Instant, null,
              new ShieldAction { amount = new SkillAmount(ValueSource.TargetMaxHealth, HeroStatType.Intelligence, 10f) });
        Skill(47, "Steady Guard", SkillType.Passive, "#8fb3d9", "Every round: +4.5% defense, up to 45% (reached at round 10).",
              Rounds(), Self(), SkillDelivery.Instant, null, Apply(steadyGuard));
        Skill(48, "Bloodlust", SkillType.Passive, "#b3001b", "When this hero defeats an enemy: +15% ATK for the whole fight. Stacks up to 2.",
              new HeroFallsTrigger { watch = FallWatch.HeroDefeatsEnemy }, Self(), SkillDelivery.Instant, V(null, 0.4f, SkillVfxStyle.OutlineGlow, "#ff1f3d"), Apply(bloodlust));   // red flare on each kill (user, 2026-12-31)
        Passive(49, "Precision", "Always: its attacks can't be dodged, and +10% crit chance.", precision, "#ffe7a0");
        Passive(50, "Arcane Focus", "Always: +10% magical damage.", arcane, "#b088ff");
        Passive(51, "Shared Burden", "When the lowest-HP ally is hit: take 20% of that damage instead of them.", burden, "#7fa6c9");

        // ---------------- COMMAND (team-wide, on set rounds) ----------------
        Skill(52, "Battle Banner", SkillType.Command, "#ffcf40", "Start of battle: all allies +8% ATK, and +8% more every 10 rounds, for the whole fight.",
              Rounds(1), Allies(TargetCount.All), SkillDelivery.Instant, null, Apply(banner));
        Skill(53, "Shield Wall", SkillType.Command, "#7fc4ff", "20% chance at the start of every round: all allies get a shield of 8% of their max HP for 3 rounds.",
              Chance(20), Allies(TargetCount.All), SkillDelivery.Instant, null, Apply(shieldWall, 3));
        Skill(54, "Healing Rain", SkillType.Command, "#66e0ff", "15% chance at the start of every round: heal all allies for 5% of their max HP.",
              Chance(15), Allies(TargetCount.All), SkillDelivery.Instant, null, Heal(5));
        Skill(55, "Holy Ground", SkillType.Command, "#fff2a8", "25% chance at the start of every round: remove all debuffs from 2 allies (debuffed allies first, otherwise random).",
              Chance(25), Allies(TargetCount.Several, TargetPick.MostDebuffs, 2), SkillDelivery.Instant, null,
              new RemoveEffectsAction { kind = EffectKind.Debuff, count = 0, onlyIfSomethingToRemove = false });
        Skill(56, "Ambush", SkillType.Command, "#e0503a", "30% chance at the start of every round: 60% physical damage to all enemies.",
              Chance(30), Enemies(TargetCount.All), SkillDelivery.Instant, V(null, 0.35f, SkillVfxStyle.Slash, "#e0503a"),   // one red slash on every enemy (user, 2027-01-01)
              Dmg(DamageType.Physical, 0.6f));
        Skill(57, "Curse of Frailty", SkillType.Command, "#9e6b8f", "15% chance at the start of every round: all enemies -40% healing received and all their buffs 50% weaker (shields not) for 3 rounds.",
              Chance(15), Enemies(TargetCount.All), SkillDelivery.Instant, null, Apply(frailty, 3));
        Skill(58, "Clear Mind", SkillType.Command, "#c8f0ff", "35% chance at the start of every round: all allies are immune to control effects (stun, silence, disarm, confuse, charm, bind) for 1 round.",
              Chance(35), Allies(TargetCount.All), SkillDelivery.Instant, null, Apply(clearMind, 1));
        Skill(59, "Vengeful Spirits", SkillType.Command, "#9ad0ff", "When an ally falls: all remaining allies +10% ATK. No stack limit.",
              new HeroFallsTrigger { watch = FallWatch.AllyFalls }, Allies(TargetCount.All), SkillDelivery.Instant, null, Apply(vengeful));
        Skill(60, "Twilight Hex", SkillType.Command, "#6a4fb0", "Every 5th round (rounds 5 and 10): enemies below 50% HP get -50% ATK for 2 rounds.",
              Rounds(5, 10), new SkillTargeting { side = TargetSide.Enemies, count = TargetCount.All, maxHealthPercent = 50 },
              SkillDelivery.Instant, null, Apply(hex));

        // counters (2027-01-01): every mechanic in the game has an answer that reliably reaches it
        SkillDefinition Aura(int n, string name, string desc, StatusEffectDefinition fx, string hex) =>   // a passive on every ally
            Skill(n, name, SkillType.Passive, hex, desc, new PassiveTrigger(), Allies(TargetCount.All), SkillDelivery.Instant, null, Apply(fx));
        var soulSeal = Ico(Eff("SoulSeal", "Soul Seal", EffectKind.Debuff, "SEL", "#b0202a", 2, "Can't be revived or saved from death.",
                               new StatusEffectComponent[] { new SoulSealComponent() }), "skill_338");
        Ico(Skill(61, "Soul Seal", SkillType.Assault, "#b0202a", "Every normal attack: the target can't be revived or saved from death for 2 rounds.",
                  AfterAttack(100), AttackTarget(), SkillDelivery.Instant, null, Apply(soulSeal, 2)), "skill_338");
        Ico(Aura(62, "Death Ward", "Always: no ally can be instantly defeated, and allies below 30% HP take 20% less damage.",
                 Ico(P("DeathWard", "Death Ward", "DWD", "#9fe0ff", "Can't be instantly defeated. Below 30% HP: -20% damage taken.",
                       new DeathWardComponent(), new DamageTakenModifierComponent { percent = -20, belowHealthPercent = 30 }), "skill_208"), "#9fe0ff"), "skill_208");
        Ico(Aura(63, "Keen Sight", "Always: all allies' normal attacks ignore taunts and bodyguards, and deal +50% damage to summons and clones.",
                 Ico(P("KeenSight", "Keen Sight", "KEN", "#7fd3ff", "Attacks ignore taunts and guards. +50% damage to summons.",
                       new KeenSightComponent { summonBonusPercent = 50 }), "skill_012"), "#7fd3ff"), "skill_012");
        Ico(Aura(64, "Stalwart", "Always: enemies get -10% crit chance and -25% crit damage against all allies.",
                 Ico(P("Stalwart", "Stalwart", "STW", "#6fa8ff", "Attackers: -10% crit chance, -25% crit damage.",
                       new StalwartComponent { critChance = 10, critDamage = 25 }), "skill_026"), "#6fa8ff"), "skill_026");
        var chilled = Ico(Eff("Chilled", "Chilled", EffectKind.Debuff, "CHL", "#a8e4ff", 2, "-30% speed. Can't get extra attacks.",
                              new StatusEffectComponent[] { Stat(HeroStatType.Speed, -30), new NoExtraAttackComponent() }), "skill_274");
        Ico(Skill(65, "Chilling Wind", SkillType.Active, "#a8e4ff", "30% chance on turn: all enemies -30% speed and can't get extra attacks for 2 rounds.",
                  OnTurn(30), Enemies(TargetCount.All), SkillDelivery.Instant, null, Apply(chilled, 2)), "skill_274");
        Ico(Aura(66, "Piercing Will", "Always: all allies' hits ignore the target's damage reduction, and break immunity.",
                 Ico(P("PiercingWill", "Piercing Will", "PRC", "#c98bff", "Hits ignore damage reduction and break immunity.",
                       new PiercingWillComponent { ignorePercent = 100 }), "skill_399"), "#c98bff"), "skill_399");
        var suppressed = Ico(Eff("Suppressed", "Suppressed", EffectKind.Debuff, "SUP", "#d0303a", 3, "Passive skills don't work.",
                                 new StatusEffectComponent[] { new SuppressPassivesComponent() }), "skill_344");
        Ico(Skill(67, "Suppress", SkillType.Active, "#d0303a", "40% chance on turn: the enemy with the most passive skills loses them for 3 rounds.",
                  OnTurn(40), Enemies(TargetCount.One, TargetPick.MostPassives), SkillDelivery.Instant, null, Apply(suppressed, 3)), "skill_344");
    }

    // ================================================================================== helpers

    static GameObject Prefab(string rel)
    {
        if (string.IsNullOrEmpty(rel)) return null;
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(Fx + rel + ".prefab");
        if (go == null) Debug.LogWarning($"EquipSkillGenerator: missing prefab {rel}");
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
                                      bool turns = false, bool removable = true, string vfx = null, float vfxSize = 0.35f)
    {
        var e = Load<StatusEffectDefinition>($"{EffectDir}/{file}.asset", out bool fresh);
        if (!fresh && !Overwrites(file)) { kept++; return e; }
        if (fresh) created++; else updated++;
        e.displayName = name;
        e.description = desc;
        e.kind = kind;
        // icon kept: icons are hand-assigned after generation
        e.shortLabel = label;
        e.color = Hex(hex);
        e.defaultDuration = Mathf.Max(1, duration);
        e.lastsWholeFight = whole;
        e.maxStacks = Mathf.Max(1, stacks);
        e.isControl = control;
        e.countsTurns = turns;
        e.removable = removable;
        e.applyVfx = Prefab(vfx);
        e.applyVfxSize = vfxSize;
        e.components = new List<StatusEffectComponent>(comps);
        EditorUtility.SetDirty(e);
        return e;
    }

    static SkillDefinition Skill(int n, string name, SkillType type, string hex, string desc, SkillTrigger trigger, SkillTargeting targeting,
                      SkillDelivery delivery, SkillVfx vfx, params SkillAction[] actions)
    {
        string file = $"{n:00}_{new string(name.Where(char.IsLetterOrDigit).ToArray())}";
        var s = Load<SkillDefinition>($"{SkillDir}/{file}.asset", out bool fresh);
        if (!fresh && !Overwrites(file)) { kept++; return null; }
        if (fresh) created++; else updated++;
        s.displayName = name;
        s.description = desc;
        // icon kept: icons are hand-assigned after generation
        s.color = Hex(hex);
        s.category = SkillCategory.Equipable;
        s.type = type;
        s.trigger = trigger;
        s.cooldownRounds = 0;
        s.maxUsesPerBattle = 0;
        s.resetsEachCycle = true;
        s.targeting = targeting;
        s.delivery = delivery;
        s.vfx = vfx ?? new SkillVfx();
        s.actions = actions.ToList();
        EditorUtility.SetDirty(s);
        return s;
    }

    static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;

    static SkillVfx OnTop(SkillVfx v) { v.impactOnTop = true; return v; }
    static SkillVfx Behind(SkillVfx v) { v.fromBehind = true; return v; }
    static SkillVfx V(string prefab, float size, SkillVfxStyle style = SkillVfxStyle.None, string color = null, bool shake = false) => new SkillVfx
    {
        style = style,
        impactPrefab = Prefab(prefab),
        impactPrefabSize = size,
        color = color != null ? Hex(color) : new Color(0, 0, 0, 0),
        cameraShake = shake || style == SkillVfxStyle.Shockwave,
        size = 1f,
    };

    // triggers
    static SkillTrigger AfterAttack(float chance) => new AttackTrigger { chancePercent = chance, everyNthAttack = 1 };
    static SkillTrigger OnTurn(float chance) => new ChanceTrigger { chancePercent = chance };
    static SkillTrigger Rounds(params int[] rounds) => new RoundStartTrigger { rounds = rounds.ToList() };
    static SkillTrigger Chance(float chance, params int[] rounds) => new RoundStartTrigger { rounds = rounds.ToList(), chancePercent = chance };

    // targeting
    /// <summary>Gives a new skill or effect its icon (Assets/500FreeSkillIcons/Icons/&lt;file&gt;.png) when it has none.</summary>
    static T Ico<T>(T asset, string file) where T : ScriptableObject
    {
        if (asset == null) return null;   // skipped by an "only these files" run
        var so = new SerializedObject(asset);
        var icon = so.FindProperty("icon");
        if (icon != null && icon.objectReferenceValue == null)
        {
            icon.objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/500FreeSkillIcons/Icons/{file}.png");
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        return asset;
    }

    static SkillTargeting Self() => new SkillTargeting { side = TargetSide.Self };
    static SkillTargeting AttackTarget() => new SkillTargeting { side = TargetSide.Enemies, count = TargetCount.One, pick = TargetPick.AttackTarget };
    static SkillTargeting Enemies(TargetCount count, TargetPick pick = TargetPick.BattleDefault, int number = 2) =>
        new SkillTargeting { side = TargetSide.Enemies, count = count, pick = pick, number = number };
    static SkillTargeting Allies(TargetCount count, TargetPick pick = TargetPick.Random, int number = 2) =>
        new SkillTargeting { side = TargetSide.Allies, count = count, pick = pick, number = number, includeSelf = true };

    // actions
    static SkillAction Dmg(DamageType type, float mult, HeroStatType stat = HeroStatType.Attack, float pen = 0f, float again = 0f) =>
        new DamageAction
        {
            damageType = type, amount = new SkillAmount(ValueSource.CasterStat, stat, mult),
            armourPenetrationPercent = pen, strikeAgainChancePercent = again,
        };
    static SkillAction Apply(StatusEffectDefinition fx, int rounds = 0, float chance = 100f, bool onlyIfLanded = false) =>
        new ApplyEffectAction { effect = fx, durationRounds = rounds, chancePercent = chance, onlyIfDamageLanded = onlyIfLanded };
    static SkillAction Heal(float percentOfMax) =>
        new HealAction { amount = new SkillAmount(ValueSource.TargetMaxHealth, HeroStatType.Intelligence, percentOfMax) };

    // effect components
    static StatusEffectComponent Stat(HeroStatType stat, float percent) => new StatModifierComponent { stat = stat, percent = percent };
    static StatusEffectComponent Dot(DamageType type, float atkMultiplier) =>
        new DamageOverTimeComponent { amount = new SkillAmount(ValueSource.CasterStat, HeroStatType.Attack, atkMultiplier), damageType = type };
}
