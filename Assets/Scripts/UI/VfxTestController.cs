using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>
/// VFX test bench (SampleScene, object "VfxTest"): shows ONE visual effect at a time.
/// Set <see cref="testIndex"/> and press Play: the scene's own heroes are hidden, a small fight is set up
/// for that test (the caster plus allies / enemies it needs), every chance roll is forced to succeed so the
/// skill fires at every opportunity, and only the tested skill is active. FIGHT replays the same test.
/// The full list is printed to the Console on Play (and shown by the test panel).
///
/// Order: general battle FX first, then every hero's unique skill, then every equip skill.
/// Disable the VfxTest object to get the normal SampleScene back.
/// </summary>
public class VfxTestController : MonoBehaviour
{
    [Tooltip("Which test to run (0-based). The Console lists them all on Play.")]
    [SerializeField] int testIndex;
    [SerializeField] BattleManager battle;
    [SerializeField] RectTransform canvasRoot;
    [SerializeField] float startDelay = 1f;

    [Header("Customize the current test (applied on Play)")]
    [Tooltip("Extra heroes added to the tested hero's team (skills off unless 'Teammates Use Uniques'). Max 5 per team.")]
    [SerializeField] List<HeroDefinition> extraTeammates = new List<HeroDefinition>();
    [Tooltip("Extra heroes added to the opposing team. Max 5 per team.")]
    [SerializeField] List<HeroDefinition> extraEnemies = new List<HeroDefinition>();
    [Tooltip("HP of every enemy. 0 = the test's own value.")]
    [SerializeField, Min(0)] int enemyHp;
    [Tooltip("Attack of every enemy. 0 = the test's own value.")]
    [SerializeField, Min(0)] int enemyAttack;
    [Tooltip("HP of the tested hero. 0 = the test's own value.")]
    [SerializeField, Min(0)] int testedHeroHp;
    [Tooltip("Teammates use their own unique skills (off = only the tested skill is active on that side).")]
    [SerializeField] bool teammatesUseUniques;
    [Tooltip("Equip-skill tests only: the hero who carries the skill (empty = Vishnu), e.g. a ranged hero like Artemis.")]
    [SerializeField] HeroDefinition equipHost;
    [Tooltip("Enemies use their own unique skills.")]
    [SerializeField] bool enemiesUseUniques;

    public class TestCase
    {
        public string title, kind, lookFor;
        public SkillDefinition skill;
        public bool unique;
        public HeroDefinition caster, opponent;
        public BattleManager.AttackMode attacks = BattleManager.AttackMode.Alternate;
        public int allies = 2, enemies = 3;
        public int enemyHp = 120, enemyAtk = 10, casterHp = 100;
        /// <summary>Percent of their HP the enemies start the fight without (0 = full).</summary>
        public float enemyWounds;
        /// <summary>Shield the enemies start the fight with (skills that break shields).</summary>
        public int enemyShield;
        /// <summary>Percent of its HP the tested hero starts without (skills that fire only when it is low).</summary>
        public float casterWounds;
        /// <summary>Percent of their HP the teammates start without (skills that fire when an ally falls).</summary>
        public float allyWounds;
        /// <summary>The opponent (first enemy) uses its own unique skill too.</summary>
        public bool opponentUnique;
        /// <summary>Equip skills given to the opponent (e.g. to put debuffs on the tested team).</summary>
        public SkillDefinition[] opponentEquips;
        public string setupNote = "";
        /// <summary>Optional test-only change to the game data; returns how to undo it (run when the test stops).</summary>
        public System.Func<System.Action> tweak;
        /// <summary>Teammates that join with their own unique skill on (e.g. a stunner to compare effects side by side).</summary>
        public string[] activeTeammates;
    }

    readonly List<HeroCombatant> left = new List<HeroCombatant>(), right = new List<HeroCombatant>();
    List<TestCase> tests;
    UiKit ui;

    public int TestIndex { get => testIndex; set => testIndex = value; }

    void OnDisable()
    {
        SkillDebug.ForceChances = false;
        RestoreImpact();
        RestoreLook();
        undoTweak?.Invoke();
        undoTweak = null;
    }

    // kept on every frame: a script reload during play resets static switches
    void Update() { if (tests != null) SkillDebug.ForceChances = true; }

    void Start()
    {
        var cat = GameCatalog.Instance;
        if (battle == null || cat == null) { Debug.LogError("VfxTest: assign the BattleManager; the GameCatalog must exist."); return; }
        Application.runInBackground = true;
        SkillDebug.ForceChances = true;

        tests = BuildTests(cat);
        testIndex = Mathf.Clamp(testIndex, 0, tests.Count - 1);
        Debug.Log("VFX tests:\n" + string.Join("\n", tests.Select((t, i) => $"{i,3}  {t.kind,-8} {t.title}")));

        // hide the scene's own heroes
        foreach (var c in FindObjectsByType<HeroCombatant>()) c.gameObject.SetActive(false);

        var test = tests[testIndex];
        if (equipHost != null && !test.unique && test.skill != null)
        {
            test.caster = equipHost;
            test.title = $"{test.skill.DisplayName}  ({test.skill.type} equip skill on {equipHost.displayName})";
        }
        undoTweak = test.tweak?.Invoke();
        Build(test, cat);
        battle.SetTeams(left, right);
        battle.SetTeamNames("Test", "Opponents");
        if (test.enemyShield > 0)   // the fight clears shields as it starts: give them at the start of round 1 (each replay too)
            battle.RoundStarted += r => { if (r == 1) foreach (var e in right) if (e != null && !e.Health.IsDead) e.Health.AddShield(test.enemyShield); };
        battle.Attacks = test.attacks;
        battle.Targeting = BattleManager.TargetRule.FrontLine;
        battle.MaxRounds = 20;

        ui = new UiKit(UiTheme.Instance);
        BuildPanel(test);
        StartCoroutine(StartFight());
    }

    IEnumerator StartFight()
    {
        yield return new WaitForSeconds(startDelay);
        battle.Fight();
    }

    // ================================================================ test list

    public static List<TestCase> BuildTests(GameCatalog cat)
    {
        HeroDefinition H(string n) => cat.heroes.FirstOrDefault(h => h.name == n) ?? cat.heroes[0];
        var list = new List<TestCase>
        {
            new TestCase { title = "Melee attack + Remover of Obstacles (Ganesha)", kind = "GENERAL",
                caster = H("Ganesha"), skill = H("Ganesha").skills.unique, unique = true, opponent = H("Hanuman"),
                attacks = BattleManager.AttackMode.Melee, allies = 0, enemies = 1, enemyHp = 1000,
                opponentEquips = new[] { cat.equipSkills.FirstOrDefault(s => s.name.EndsWith("_VenomEdge")) },
                setupNote = "Hanuman has 1000 HP and Venom Edge (poisons on every hit), so Ganesha always has a debuff to cleanse.",
                lookFor = "Melee: dash in, swing, hit flash, damage numbers (gold CRIT), MISS on a dodge, return home. " +
                          "Ganesha's skill fires every turn: the poison is removed from him." },
            new TestCase { title = "Ranged beam attack", kind = "GENERAL", caster = H("Saraswati"), opponent = H("Lakshmi"),
                attacks = BattleManager.AttackMode.Ranged, allies = 0, enemies = 1, enemyHp = 200,
                lookFor = "Charge glow on the caster, beam / orb travels to the target, sparks and impact burst, damage numbers." },
            new TestCase { title = "Death and victory", kind = "GENERAL", caster = H("Durga"), opponent = H("Agni"),
                attacks = BattleManager.AttackMode.Alternate, allies = 1, enemies = 2, enemyHp = 25,
                lookFor = "Death animation and fade on each fallen enemy, then the winners' celebration." },
        };

        foreach (var h in cat.heroes)
            if (h.skills?.unique != null) list.Add(ForSkill(h.skills.unique, h, true));

        var host = cat.heroes.FirstOrDefault(x => x.name == "Vishnu") ?? cat.heroes[0];
        foreach (var s in cat.equipSkills) list.Add(ForSkill(s, host, false));
        // charm next to a stun: Hanuman's Gada Leap stuns, so both looks can be compared side by side
        foreach (var t in list.Where(t => t.skill != null && t.skill.name == "ArrowofDesire"))
        {
            t.activeTeammates = new[] { "Hanuman" };
            t.setupNote += (t.setupNote.Length > 0 ? " " : "") + "Hanuman's Gada Leap (stun) is on too, to compare the two looks.";
        }
        // buff removers need enemies with buffs: the opponent raises Battle Banner (buffs its whole team) at the start
        var banner = cat.equipSkills.FirstOrDefault(s => s.name.EndsWith("_BattleBanner"));
        foreach (var t in list.Where(t => t.skill != null && banner != null &&
                                          t.skill.targeting.side == TargetSide.Enemies &&
                                          (t.skill.actions.OfType<RemoveEffectsAction>().Any(a => a.kind == EffectKind.Buff) ||
                                           t.skill.actions.Any(a => a is StealBuffAction))))
        {
            t.opponent = H("Agni");
            t.opponentEquips = new[] { banner };
            if (t.skill.actions.Any(a => a is StealBuffAction)) t.allies = Mathf.Max(t.allies, 2);   // someone to hand the buffs to
            t.setupNote += (t.setupNote.Length > 0 ? " " : "") + "Agni raises Battle Banner at the start, so the enemies have buffs to remove.";
        }
        // control resisters need control to resist: the opponent stuns with Stunning Bash
        var bash = cat.equipSkills.FirstOrDefault(s => s.name.EndsWith("_StunningBash"));
        foreach (var t in list.Where(t => t.skill != null && bash != null && t.opponentEquips == null &&
                                          t.skill.actions.Any(a => a is ApplyEffectAction ae && ae.effect != null && ae.effect.components.Any(c => c is ControlResistComponent))))
        {
            t.opponentEquips = new[] { bash };
            t.setupNote += (t.setupNote.Length > 0 ? " " : "") + "The opponent has Stunning Bash, so there are stuns to resist.";
        }
        // debuff removers need allies with debuffs: the opponent poisons on every hit and curses
        var debuffers = new[] { "_VenomEdge", "_WeakeningCurse" }
            .Select(n => cat.equipSkills.FirstOrDefault(s => s.name.EndsWith(n))).Where(s => s != null).ToArray();
        foreach (var t in list.Where(t => t.skill != null && debuffers.Length > 0 && t.opponentEquips == null &&
                                          t.skill.targeting.side != TargetSide.Enemies &&
                                          t.skill.actions.OfType<RemoveEffectsAction>().Any(a => a.kind == EffectKind.Debuff)))
        {
            t.opponent = H("Agni");
            t.opponentEquips = debuffers;
            t.setupNote += (t.setupNote.Length > 0 ? " " : "") + "Agni has Venom Edge and Weakening Curse, so your heroes get debuffs to remove.";
        }
        // test-only tweaks: make slow-building effects show up within a short fight
        foreach (var t in list.Where(t => t.skill != null))
            foreach (var a in t.skill.actions.OfType<HealTeamAtStacksAction>())
            {
                var act = a;
                t.tweak = () => { int old = act.stacks; act.stacks = 3; return () => act.stacks = old; };
                t.setupNote += (t.setupNote.Length > 0 ? " " : "") + "For this test the full-moon heal comes at 3 stacks (normally " + act.stacks + ").";
            }

        return list;
    }

    static TestCase ForSkill(SkillDefinition s, HeroDefinition caster, bool unique)
    {
        var t = new TestCase
        {
            title = $"{s.DisplayName}  ({(unique ? caster.displayName + "'s unique" : s.type + " equip skill")})",
            kind = unique ? "UNIQUE" : s.type.ToString().ToUpper(),
            skill = s, unique = unique, caster = caster,
            lookFor = s.description,
        };
        // the setup each kind of trigger needs to show up quickly
        switch (s.trigger)
        {
            case HeroFallsTrigger ft when ft.watch == FallWatch.AllyFalls:
                t.allyWounds = 85; t.enemyAtk = 14; t.setupNote = "Teammates start at 15% HP so one falls quickly."; break;
            case HeroFallsTrigger _:
                t.enemyHp = 30; t.enemies = 4; t.setupNote = "Enemies have low HP so they fall quickly."; break;
            case HealthThresholdTrigger ht when ht.watch == HealthWatch.Allies:
                // the enemies hit whoever stands in front: start the teammates low so one of them drops past the line
                t.allyWounds = Mathf.Clamp(85f - ht.healthPercent, 0f, 90f); t.casterHp = 300; t.enemyAtk = 14;
                t.setupNote = $"Teammates start at {100f - t.allyWounds:0}% HP so one drops below {ht.healthPercent:0}% quickly."; break;
            case HealthThresholdTrigger _:
            case StartAndHealthTrigger _:
            case WouldDieTrigger _:
                t.enemyAtk = 18; t.setupNote = "Enemies hit hard so health thresholds are reached."; break;
            case RoundEndTrigger _:
                t.enemyAtk = 14; t.setupNote = "Enemies hit a bit harder so there is damage to heal."; break;
        }
        // the hero alone against a full row, unless the skill needs teammates (ally targets, team passives, a hero falling)
        bool needsAllies = s.targeting.side == TargetSide.Allies || s.passiveForTeam || s.trigger is HeroFallsTrigger
            || s.actions.Any(a => a is ApplyEffectAction ae && ae.effect != null && ae.effect.components.Any(c => c is InterceptComponent))   // guards an ally
            || s.actions.Any(a => a is ApplyEffectAction ae && ae.effect != null && ae.effect.components.Any(c => c is ShareDamageComponent))   // takes an ally's damage (Shared Burden)
            || s.actions.Any(a => a != null && a.elsewhere && a.elsewhereTargets != null && a.elsewhereTargets.side == TargetSide.Allies);   // also helps the team
        if (!needsAllies) { t.allies = 0; t.enemies = 5; t.casterHp = Mathf.Max(t.casterHp, 300); }   // alone vs 5: lasts long enough to watch
        if (s.trigger is AttackTrigger at && at.ownerBelowPercent > 0f)
        {
            // below the lowest HP step the skill has, so every extra target shows (e.g. Rage of War: 70 / 40 / 15)
            float low = at.ownerBelowPercent;
            if (s.targeting.moreBelowOwnerHp != null) foreach (float p in s.targeting.moreBelowOwnerHp) low = Mathf.Min(low, p);
            float start = Mathf.Max(5f, low - 5f);
            t.casterWounds = 100f - start;
            t.casterHp = 500; t.enemyAtk = 2;   // low but sturdy: 5 enemies must not finish him before he attacks
            t.setupNote = $"{caster.displayName} starts at {start:0}% HP, already low enough for the whole skill.";
        }
        if (s.actions.Any(a => a is ExecuteAction)) { t.enemyWounds = 85; t.setupNote = "Enemies start at 15% HP, already in execute range."; }
        if (s.actions.Any(a => a is ShatterShieldAction)) { t.enemyShield = 40; t.setupNote = "Enemies start with a 40 shield, so there is a shield to shatter."; }
        if (s.actions.Any(a => a is HealAction) && t.enemyAtk < 14) { t.enemyAtk = 14; t.setupNote = "Enemies hit harder so there is damage to heal."; }
        return t;
    }

    // ================================================================ setup

    // 5 spots per side on lanes A-C (front column first)
    static readonly Vector2Int[] Cells = { new Vector2Int(0, 1), new Vector2Int(0, 2), new Vector2Int(1, 0), new Vector2Int(1, 2), new Vector2Int(2, 1) };
    static readonly string[] AllyPool = { "Lakshmi", "Hanuman", "Apollo", "Athena" };   // launch heroes only (seasonal ones are not in the catalog list)
    static readonly string[] EnemyPool = { "Ganesha", "Ares", "Thor", "Odin", "Anubis", "Set" };

    void Build(TestCase t, GameCatalog cat)
    {
        HeroDefinition H(string n) => cat.heroes.FirstOrDefault(h => h.name == n);
        int hp = enemyHp > 0 ? enemyHp : t.enemyHp;
        int atk = enemyAttack > 0 ? enemyAttack : t.enemyAtk;

        // the tested hero in the front centre lane, teammates around it
        var caster = Spawn(cat, t.caster, Cells[0], true);
        caster.Hero.Initialize(t.caster, t.caster.baseStats, testedHeroHp > 0 ? testedHeroHp : t.casterHp);
        if (t.casterWounds > 0f) { var r = new float[FightRules.Count]; r[FightRules.Wounds] = t.casterWounds; caster.Effects.Rules = r; }
        if (t.skill == null) caster.Skills.SetUnique(null);
        else if (t.unique) caster.Skills.SetUnique(t.skill);
        else { caster.Skills.SetUnique(null); caster.Skills.Equip(0, t.skill); }
        left.Add(caster);

        var active = t.activeTeammates ?? new string[0];
        var allies = active.Select(H).Where(h => h != null && h != t.caster).ToList();   // these first, so they always make the team
        allies.AddRange(AllyPool.Select(H).Where(h => h != null && h != t.caster && !allies.Contains(h)).Take(Mathf.Max(0, t.allies - allies.Count)));
        allies.AddRange(extraTeammates.Where(h => h != null));
        foreach (var (def, i) in allies.Take(Cells.Length - 1).Select((d, i) => (d, i)))
        {
            var a = Spawn(cat, def, Cells[i + 1], true);
            a.Skills.SetUnique(teammatesUseUniques || active.Contains(def.name) ? def.skills.unique : null);
            if (t.allyWounds > 0f) { var r = new float[FightRules.Count]; r[FightRules.Wounds] = t.allyWounds; a.Effects.Rules = r; }
            left.Add(a);
        }

        var enemies = t.opponent != null ? new List<HeroDefinition> { t.opponent } : new List<HeroDefinition>();
        enemies.AddRange(EnemyPool.Select(H).Where(h => h != null && h != t.caster && !enemies.Contains(h)).Take(Mathf.Max(0, t.enemies - enemies.Count)));
        enemies = enemies.Take(t.enemies).ToList();
        enemies.AddRange(extraEnemies.Where(h => h != null));
        foreach (var (def, i) in enemies.Take(Cells.Length).Select((d, i) => (d, i)))
        {
            var e = Spawn(cat, def, Cells[i], false);
            var st = def.baseStats;
            st.attack = atk;
            e.Hero.Initialize(def, st, hp);
            if (t.enemyWounds > 0f)   // the battle's "wounds" rule: they start the fight without this share of their HP
            {
                var rules = new float[FightRules.Count];
                rules[FightRules.Wounds] = t.enemyWounds;
                e.Effects.Rules = rules;
            }
            bool opponent = i == 0 && t.opponent != null;
            e.Skills.SetUnique(enemiesUseUniques || (opponent && t.opponentUnique) ? def.skills.unique : null);
            if (opponent && t.opponentEquips != null)
                for (int s = 0; s < t.opponentEquips.Length && s < SkillLoadout.EquipSlotCount; s++) e.Skills.Equip(s, t.opponentEquips[s]);
            right.Add(e);
        }
    }

    static Vector3 CellPosition(Vector2Int cell, bool leftSide)
    {
        float outward = 2.7f + cell.x * 1.95f + (FormationGrid.Rows - 1 - cell.y) * 0.25f;
        return new Vector3(leftSide ? -outward : outward, -0.3f - cell.y * 1.0f, 0f);
    }

    HeroCombatant Spawn(GameCatalog cat, HeroDefinition def, Vector2Int cell, bool leftSide)
    {
        var go = Instantiate(cat.heroPrefab, CellPosition(cell, leftSide), Quaternion.identity, transform);
        go.name = (leftSide ? "T_" : "O_") + def.name;
        var hero = go.GetComponent<Hero>();
        var c = go.GetComponent<HeroCombatant>();
        hero.Initialize(def);
        var sr = hero.Visual != null ? hero.Visual.GetComponent<SpriteRenderer>() : null;
        if (sr != null) { sr.flipX = !leftSide; sr.sortingOrder = 2 + cell.y * 2; }
        var hud = go.GetComponentInChildren<HeroHUD>(true);
        if (hud != null) hud.SetSide(leftSide);   // as BattleSetup: else the bar guesses from facing and turns green on the walk home
        c.GridCell = cell;
        c.Row = cell.x == 0 ? FormationRow.Front : FormationRow.Back;
        c.RecordHome();
        return c;
    }

    // ================================================================ panel

    void BuildPanel(TestCase t)
    {
        if (canvasRoot == null) return;
        var panel = UiKit.Make("VfxTestPanel", canvasRoot);
        UiKit.Place(panel, 24, 20, 470, 250);
        UiKit.Img(panel, ui.Panel, Color.white);
        var col = UiKit.Column(panel, 6);
        UiKit.Stretch(col, 22, 16, 22, 16);

        var head = ui.Text(col, $"VFX TEST <color=#ffe27a>{testIndex + 1}</color> / {tests.Count}   <size=70%><color=#9aa4b5>{t.kind}</color></size>",
                           26, UiKit.Gold, TextAlignmentOptions.Left, true);
        UiKit.Height(head.rectTransform, 32);
        var name = ui.Text(col, t.skill != null ? $"<color=#{UiKit.Hex(t.skill.color)}>{t.title}</color>" : t.title, 24, Color.white, TextAlignmentOptions.Left, true);
        name.textWrappingMode = TextWrappingModes.Normal;
        UiKit.Height(name.rectTransform, 30);

        string body = $"<color=#d8d2f0>Look for:</color> {t.lookFor}";
        if (t.skill != null) body += $"\n<color=#9aa4b5>Fires: {t.skill.trigger?.Describe()} <i>(chances forced to 100%)</i></color>";
        if (t.setupNote.Length > 0) body += $"\n<color=#9aa4b5>{t.setupNote}</color>";
        body += "\n<color=#9aa4b5>Press FIGHT to replay.</color>";
        var txt = ui.Text(col, body, 17, Color.white, TextAlignmentOptions.TopLeft);
        txt.textWrappingMode = TextWrappingModes.Normal;
        UiKit.Layout(txt.gameObject).flexibleHeight = 1;

        if (t.title == "Death and victory") BuildDeathPicker(panel);   // only the general test (not e.g. Death's Decree)
        else if (t.skill != null && LookOptions.ContainsKey(t.skill.name)) BuildLookPicker(panel, t.skill);
        else if (t.skill != null && t.skill.name == "SudarshanaChakra") BuildChakraPicker(panel, t.skill);
        else if (t.skill != null && t.skill.name == "Tandava") BuildAreaPicker(panel, t.skill);
        else if (t.skill != null && t.skill.vfx != null && ImpactOptionsFor(t.skill) != null) BuildImpactPicker(panel, t.skill);
        else if (t.skill != null && t.skill.actions.OfType<ApplyEffectAction>().Any(a => a.effect != null && a.effect.components.Any(c => c is SkipTurnComponent)))
            BuildStunPicker(panel);
        else if (t.skill != null && t.skill.actions.OfType<ApplyEffectAction>().Any(a => a.effect != null && a.effect.kind == EffectKind.Debuff))
            BuildDebuffPicker(panel);
        BuildToonSwitch(panel);
    }

    // the toon (cel) shader on the code-drawn effects, on / off; replays the fight
    void BuildToonSwitch(RectTransform panel)
    {
        var box = UiKit.Make("ToonSwitch", panel.parent);
        UiKit.Place(box, 24, 400, 470, 64);
        UiKit.Img(box, ui.Panel, Color.white);
        var row = UiKit.Row(box, 44, 8);
        UiKit.Stretch(row, 18, 10, 18, 10);
        var label = ui.Text(row, "Toon shader", 18, Color.white, TextAlignmentOptions.Left);
        UiKit.Flex(label.gameObject);
        foreach (bool on in new[] { true, false })
        {
            bool pick = on;
            var b = ui.Btn(row, on ? "ON" : "OFF", SkillVfxPlayer.Toon == on ? ui.Orange : ui.Violet, () =>
            {
                SkillVfxPlayer.Toon = pick;
                UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);   // replay with the new look
            }, 44, 22);
            UiKit.Flex(b.gameObject);
        }
    }

    // knock-down style picker (death test): each button switches the style and replays the fight
    static readonly (BattleFx.DeathStyle style, string label, string name)[] DeathOptions =
    {
        (BattleFx.DeathStyle.DustPuff, "A", "Dust puff + white flash"),
        (BattleFx.DeathStyle.MagicPoof, "B", "Magic poof cloud"),
        (BattleFx.DeathStyle.StarFlash, "C", "Star sparkle burst"),
        (BattleFx.DeathStyle.KnockoutStars, "D", "Dust + circling stars (KO)"),
        (BattleFx.DeathStyle.Ring, "E", "Ring only"),
        (BattleFx.DeathStyle.SoulsEscape, "Old", "Souls escape (current)"),
    };

    // ---------------------------------------------------------------- impact effect picker (skill tests)
    // the burst a skill plays on its targets; each button swaps it on the skill for this run (put back on exit)

    const string Lana = "Assets/Lana Studio/Hyper Casual FX/Prefabs/";
    static readonly (string label, string name, string path, float size)[] HealImpactOptions =
    {
        ("A", "Green-gold star flash", Lana + "Flash/Flash_star_ellow_green.prefab", 0.08f),
        ("B", "Warm round glow", Lana + "Flash/Flash_round_ellow.prefab", 0.08f),
        ("C", "Golden shine", Lana + "Shine/Shine_ellow.prefab", 0.06f),
        ("D", "Soft sparkles", Lana + "Sparkle/Sparkle_ellow.prefab", 0.11f),
        ("E", "None (heal effect only)", "", 0.4f),
        ("Old", "Light burst (current)", "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Light/CFXR3 Hit Light B (Air).prefab", 0.4f),
    };

    // Toll of the Dead: how the fallen enemy's soul reaches Hades (no burst prefab; Old = the souls-escape skulls)
    static readonly (string label, string name, string path, float size)[] SoulOptions =
    {
        ("A", "Soul wisp flies in", "", 0.35f),
        ("B", "Purple outline flare", "", 0.35f),
        ("C", "Wisp, then the flare", "", 0.35f),
        ("Old", "current", "", 0.35f),
    };

    // Tidal Wave: what hits the enemies without the 360 ring (allies get droplets from Tide's Blessing either way)
    static readonly (string label, string name, string path, float size)[] TideOptions =
    {
        ("A", "Water slash", "Assets/NamuFX/Simple Stylized Slash vol2/Prefabs/Slash_Water.prefab", 0.9f),
        ("B", "Rain falls on them", "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Nature/CFXR4 Rain Falling.prefab", 0.3f),
        ("C", "Big water splash", "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Liquids/CFXR Water Splash (Smaller).prefab", 0.8f),
        ("D", "Burst of bubbles", "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Magic Misc/CFXR4 Bouncing Glows Bubble (Blue Purple).prefab", 0.5f),
        ("E", "Droplets only", "Assets/Lana Studio/Hyper Casual FX/Prefabs/Water/Water_blast_blue.prefab", 0.1f),
        ("Old", "current", "", 0.1f),
    };

    // Wings of Isis: how the ally is wrapped (no burst prefab; Old = the light burst)
    static readonly (string label, string name, string path, float size)[] WingOptions =
    {
        ("A", "Wings fold around the ally", "", 0.45f),
        ("B", "Teal outline flare", "", 0.45f),
        ("C", "Wings, with the flare", "", 0.45f),
        ("Old", "current", "", 0.45f),
    };

    const string CfxFire = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Fire/";
    static readonly (string label, string name, string path, float size)[] FireTrialOptions =
    {
        ("A", "Fire shield dome", CfxFire + "CFXR Fire.prefab", 0.13f),
        ("B", "Golden dome, no flames", "", 0.13f),
        ("C", "Fire lotus", "", 0.13f),
        ("D", "Fire lotus, then the dome", CfxFire + "CFXR Fire.prefab", 0.13f),
        ("Old", "current", "", 0.45f),
    };

    const string Cfxr2 = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/";
    // Dark Current: the splash on the target (played as the skill's own burst; the debuff's small splash is muted)
    const string Liquids = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/";
    static readonly (string label, string name, string path, float size)[] DarkCurrentOptions =
    {
        ("A", "Bigger water splash", Liquids + "Liquids/CFXR Water Splash (Smaller).prefab", 0.75f),
        ("B", "Water blast", Lana + "Water/Water_blast_blue.prefab", 0.1f),
        ("C", "Dark bubbles", Liquids + "Magic Misc/CFXR4 Bouncing Glows Bubble (Blue Purple).prefab", 0.5f),
        ("D", "Water ripples", Liquids + "Liquids/CFXR Water Ripples.prefab", 0.6f),
        ("Old", "current", "", 0.4f),
    };

    // Noose of Varuna: what holds the bound enemy for as long as the bind lasts (no burst when it lands)
    static readonly (string label, string name, string path, float size)[] BindOptions =
    {
        ("A", "Green leafy vines", "", 0.4f),
        ("B", "Water coils (Varuna)", "", 0.4f),
        ("C", "Thorny vines", "", 0.4f),
        ("D", "Golden rope noose", "", 0.4f),
        ("Old", "current", "", 0.4f),
    };
    static readonly Dictionary<string, VineBind.Style> BindLooks = new Dictionary<string, VineBind.Style>
    {
        { "A", VineBind.Style.Leafy }, { "B", VineBind.Style.Water }, { "C", VineBind.Style.Thorny }, { "D", VineBind.Style.Rope },
    };

    static readonly (string label, string name, string path, float size)[] BlindOptions =
    {
        ("A", "Sun flare", Cfxr2 + "Fire/CFXR4 Sun.prefab", 0.6f),
        ("B", "Golden shine rays", Lana + "Shine/Shine_ellow.prefab", 0.07f),
        ("C", "Yellow flash", Lana + "Flash/Flash_ellow.prefab", 0.09f),
        ("D", "Light burst", Cfxr2 + "Light/CFXR3 Hit Light B (Air).prefab", 0.4f),
        ("E", "Sparkles circling the head (like stun), no hit burst", "", 0.09f),
        ("Old", "current", "", 0.4f),
    };


    // Hush Blow: what floats over the silenced enemy for as long as the silence lasts (no burst when it lands)
    static readonly (string label, string name, string path, float size)[] SilenceOptions =
    {
        ("A", "Speech bubble crossed out", "", 0.4f),
        ("B", "Gold padlock (skills locked)", "", 0.4f),
        ("C", "\"...\" dots rising (speechless)", "", 0.4f),
        ("Old", "current", "", 0.4f),
    };
    static readonly Dictionary<string, StunMarks.Style> SilenceLooks = new Dictionary<string, StunMarks.Style>
    {
        { "A", StunMarks.Style.Muted }, { "B", StunMarks.Style.Locked }, { "C", StunMarks.Style.Speechless },
    };
    // Weakening Curse: the burst when the curse lands, in place of the Weakness debuff's skulls (user, 2026-12-31)
    static readonly (string label, string name, string path, float size)[] CurseOptions =
    {
        ("A", "Purple rune circle", Cfxr2 + "Magic Misc/CFXR3 Magic Aura A (Runic).prefab", 0.4f),
        ("B", "Dark bubbles rising", Cfxr2 + "Magic Misc/CFXR4 Bouncing Glows Bubble (Blue Purple).prefab", 0.5f),
        ("C", "Purple flash", Lana + "Flash/Flash_blue_purple.prefab", 0.09f),
        ("D", "Magic poof", Cfxr2 + "Misc/CFXR Magic Poof.prefab", 0.5f),
        ("E", "Dark smoke puff", Cfxr2 + "Misc/CFXR3 Hit Misc F Smoke.prefab", 0.5f),
        ("Old", "current", "", 0.4f),
    };

    /// <summary>The choices offered for a skill's impact effect, or null for none.</summary>
    static (string label, string name, string path, float size)[] ImpactOptionsFor(SkillDefinition skill) =>
        skill.name == "TollOfTheDead" ? SoulOptions
        : skill.name == "TidalWall" ? TideOptions
        : skill.name == "WingsOfIsis" ? WingOptions
        : skill.actions.Any(a => a is HealAction) ? HealImpactOptions
        : skill.name == "AgniPariksha" ? FireTrialOptions
        : skill.name == "BlazingDawn" ? BlindOptions
        : skill.name == "NooseofVaruna" ? BindOptions
        : skill.name == "DarkCurrent" ? DarkCurrentOptions
        : skill.name == "28_WeakeningCurse" ? CurseOptions
        : skill.name == "11_HushBlow" ? SilenceOptions : null;

    static readonly Dictionary<SkillDefinition, int> impactChoice = new Dictionary<SkillDefinition, int>();
    System.Action undoTweak;
    SkillDefinition swappedSkill;
    GameObject originalImpact;
    float originalImpactSize;
    readonly List<(StatusEffectDefinition effect, GameObject vfx, StunMarks.Style mark, bool quiet, VineBind.Style bind)> mutedEffects =
        new List<(StatusEffectDefinition, GameObject, StunMarks.Style, bool, VineBind.Style)>();

    void BuildImpactPicker(RectTransform panel, SkillDefinition skill)
    {
        var options = ImpactOptionsFor(skill).ToArray();
        // remember the skill's own effect, then put in the chosen one for this run
        swappedSkill = skill;
        originalImpact = skill.vfx.impactPrefab;
        originalImpactSize = skill.vfx.impactPrefabSize;
        originalStyle = skill.vfx.style;
        // "Old" is always the skill's own current effect
#if UNITY_EDITOR
        options[options.Length - 1] = ("Old", originalImpact != null ? originalImpact.name + " (current)" : "None (current)",
                                       originalImpact != null ? UnityEditor.AssetDatabase.GetAssetPath(originalImpact) : "", originalImpactSize);
#endif
        if (!impactChoice.TryGetValue(skill, out int choice))
        {
            choice = options.Length - 1;   // start on the current one
            for (int i = 0; i < options.Length; i++)
                if (originalImpact != null && options[i].path.EndsWith(originalImpact.name + ".prefab")) choice = i;
        }
        var cur = options[choice];
#if UNITY_EDITOR
        skill.vfx.impactPrefab = cur.path.Length > 0 ? UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(cur.path) : null;
#endif
        skill.vfx.impactPrefabSize = cur.size;
        // A-D: the fire trial look (dome / lotus / both); the prefab is the small flames around the dome
        bool trial = skill.name == "AgniPariksha" && cur.label != "Old";
        skill.vfx.style = trial ? SkillVfxStyle.FireTrial : originalStyle;
        if (trial) FireTrial.Current = cur.name.Contains("then") ? FireTrial.Look.Both : cur.name.Contains("lotus") ? FireTrial.Look.Lotus : FireTrial.Look.Dome;
        if (skill.name == "TidalWall" && cur.label != "Old") skill.vfx.style = SkillVfxStyle.None;   // no ring: just the chosen hit
        if (skill.name == "WingsOfIsis" && cur.label != "Old")
        {
            skill.vfx.style = SkillVfxStyle.WingWrap;
            WingWrap.Current = cur.label == "A" ? WingWrap.Look.Wings : cur.label == "B" ? WingWrap.Look.Flare : WingWrap.Look.Both;
        }
        if (skill.name == "TollOfTheDead" && cur.label != "Old")
        {
            skill.vfx.style = SkillVfxStyle.SoulDrain;
            SoulWisp.Current = cur.label == "A" ? SoulWisp.Look.Wisp : cur.label == "B" ? SoulWisp.Look.Flare : SoulWisp.Look.Both;
        }
        // Blazing Dawn's new looks replace the blind's smoke puff too (Old keeps it); E also marks the head like a stun
        mutedEffects.Clear();
        bool vineTest = skill.name == "NooseofVaruna";
        bool silenceTest = skill.name == "11_HushBlow";
        if ((skill.name == "BlazingDawn" || skill.name == "DarkCurrent" || skill.name == "28_WeakeningCurse" || vineTest || silenceTest) && cur.label != "Old")
            foreach (var a in skill.actions)
                if (a is ApplyEffectAction ae && ae.effect != null)
                {
                    var e = ae.effect;
                    mutedEffects.Add((e, e.applyVfx, e.headMark, e.quietApply, e.bindMark));
                    e.applyVfx = null;
                    if (silenceTest) e.headMark = SilenceLooks[cur.label];   // the mark stays over the head while silenced
                    else if (!vineTest && cur.label == "E") { e.headMark = StunMarks.Style.Dazzle; e.quietApply = true; }
                    if (vineTest) { e.quietApply = true; e.bindMark = BindLooks[cur.label]; }   // the vines are the whole look
                }

        var box = UiKit.Make("ImpactPicker", panel.parent);
        UiKit.Place(box, 24, 280, 470, 110);
        UiKit.Img(box, ui.Panel, Color.white);
        var col = UiKit.Column(box, 6);
        UiKit.Stretch(col, 18, 12, 18, 12);
        var label = ui.Text(col, $"Skill effect: <color=#ffe27a>{cur.label}</color>  {cur.name}", 18, Color.white, TextAlignmentOptions.Left);
        UiKit.Height(label.rectTransform, 26);
        var row = UiKit.Row(col, 48, 8);
        for (int i = 0; i < options.Length; i++)
        {
            int pick = i;
            var b = ui.Btn(row, options[i].label, i == choice ? ui.Orange : ui.Violet, () =>
            {
                impactChoice[skill] = pick;
                UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);   // replay with the new effect
            }, 48, 22);
            UiKit.Flex(b.gameObject);
        }
    }

    void RestoreImpact()
    {
        if (swappedSkill == null) return;
        swappedSkill.vfx.impactPrefab = originalImpact;
        swappedSkill.vfx.impactPrefabSize = originalImpactSize;
        swappedSkill.vfx.style = originalStyle;
        foreach (var m in mutedEffects) { m.effect.applyVfx = m.vfx; m.effect.headMark = m.mark; m.effect.quietApply = m.quiet; m.effect.bindMark = m.bind; }
        mutedEffects.Clear();
        swappedSkill = null;
    }

    // ---------------------------------------------------------------- look picker (the skill review, 2026-12-30)
    // per skill: whole-look options (style + colour + burst); Old = the skill as it is. KEEP writes the shown option to the
    // skill asset; without KEEP the skill is put back when Play stops.

    public class LookOption
    {
        public string label, name;
        public SkillVfxStyle style;
        public Color color;
        public float size = 1f;
        public string hit;
        public float hitSize = 0.4f;
        public bool shake = true;
        public AreaStrike.Look area = AreaStrike.Look.ThirdEye;
        public bool towardTargets;
    }

    static LookOption O(string label, string name, SkillVfxStyle style, Color color, string hit, float hitSize, float size = 1f, bool shake = true,
                        AreaStrike.Look area = AreaStrike.Look.ThirdEye)
        => new LookOption { label = label, name = name, style = style, color = color, hit = hit, hitSize = hitSize, size = size, shake = shake, area = area };

    const string HeartPop = "Assets/kdmonteal/CasualRewardFX/Prefabs/Reward/FX_HeartPop.prefab";
    static readonly Color Love = new Color(1f, 0.42f, 0.72f, 1f);
    static readonly Color Sun = new Color(1f, 0.78f, 0.25f, 1f), SunFire = new Color(1f, 0.55f, 0.15f, 1f), SunBright = new Color(1f, 0.93f, 0.42f, 1f);
    static readonly Color AmbushRed = new Color(0.878f, 0.314f, 0.227f, 1f);   // Ambush's #e0503a
    static readonly Color Storm = new Color(0.478f, 0.843f, 1f, 1f);   // Thunderclap's #7ad7ff
    public static readonly Dictionary<string, LookOption[]> LookOptions = new Dictionary<string, LookOption[]>
    {
        ["SunsRadiance"] = new[]
        {
            O("A", "Light pillars of the sun", SkillVfxStyle.AreaStrike, Sun, Cfxr + "Light/CFXR3 Hit Light B (Air).prefab", 0.35f, 1.1f),
            O("B", "Sunburst wave across the row", SkillVfxStyle.Shockwave, Sun, Cfxr + "Light/CFXR3 Hit Light B (Air).prefab", 0.4f),
            O("C", "Falling suns", SkillVfxStyle.Meteor, SunFire, Cfxr + "Fire/CFXR4 Sun.prefab", 0.5f),
            O("D", "Radiant glow + sun burst", SkillVfxStyle.OutlineGlow, Sun, Cfxr + "Fire/CFXR4 Sun.prefab", 0.6f, 1f, false),
            Toward(O("E", "Sun slash toward the enemy row", SkillVfxStyle.Shockwave, SunBright, Cfxr + "Light/CFXR3 Hit Light B (Air).prefab", 0.4f)),
        },
        ["EnchantingKiss"] = new[]
        {
            O("A", "Pink glow + heart pop", SkillVfxStyle.OutlineGlow, Love, HeartPop, 0.5f, 1f, false),
            O("B", "Kiss arrow through the heart", SkillVfxStyle.Thrust, Love, HeartPop, 0.45f, 1f, false),
            O("C", "Sparkling love zap", SkillVfxStyle.Zap, Love, HeartPop, 0.45f, 1f, false),
            Toward(O("D", "Wave of love toward the target", SkillVfxStyle.Shockwave, Love, HeartPop, 0.5f, 0.8f, false)),
        },
        ["HealingHymn"] = new[]
        {
            O("A", "Golden sparkles twinkling over the healed", SkillVfxStyle.OutlineGlow, Sun, "Assets/kdmonteal/CasualRewardFX/Prefabs/Reward/FX_SparkleTwinkle.prefab", 0.6f, 1f, false),
            Toward(O("B", "Sun-ray wave from Apollo to the healed", SkillVfxStyle.Shockwave, SunBright, Cfxr + "Light/CFXR3 Hit Light B (Air).prefab", 0.35f, 0.8f, false)),
            O("C", "Soft golden halo blooming on the healed", SkillVfxStyle.OutlineGlow, Sun, Cfxr + "Light/CFXR3 LightGlow A (Loop).prefab", 0.7f, 1f, false),
        },
        ["56_Ambush"] = new[]   // shadow strikes: hidden attackers cut every enemy at once (user, 2026-12-31)
        {
            O("A", "One red slash on every enemy", SkillVfxStyle.Slash, AmbushRed, "", 0.35f, 1f, false),
            O("B", "Red slash + small blood hit on every enemy", SkillVfxStyle.Slash, AmbushRed, Cfxr + "Impacts/CFXR Hit A (Red).prefab", 0.35f, 1f, true),
            O("C", "Flurry of 7 quick cuts on every enemy", SkillVfxStyle.SlashFlurry, AmbushRed, "", 0.35f, 1f, true),
            O("D", "Red slash + the old explosion", SkillVfxStyle.Slash, AmbushRed, Cfxr + "Explosions/CFXR Explosion 1.prefab", 0.4f, 1f, true),
        },
        ["16_Thunderclap"] = new[]   // user: replace the 360-degree ring (2026-12-31)
        {
            O("A", "Lightning chains through every enemy", SkillVfxStyle.ChainLightning, Storm, Cfxr + "Electric/CFXR3 Hit Electric C (Air).prefab", 0.45f),
            O("B", "Lightning zaps every enemy at once", SkillVfxStyle.Zap, Storm, Cfxr + "Electric/CFXR Electrified 3.prefab", 0.45f),
            O("C", "Blue light pillars on every enemy", SkillVfxStyle.AreaStrike, Storm, Cfxr + "Electric/CFXR3 Hit Electric C (Air).prefab", 0.35f, 1f, true, AreaStrike.Look.ThirdEye),
            Toward(O("D", "Thunder wave toward the enemy row only", SkillVfxStyle.Shockwave, Storm, Cfxr + "Electric/CFXR Electrified 3.prefab", 0.45f)),
            O("E", "Spark rain + blue glow on every enemy", SkillVfxStyle.OutlineGlow, Storm, Cfxr + "Electric/CFXR2 Sparks Rain.prefab", 0.5f),
        },
    };
    static LookOption Toward(LookOption o) { o.towardTargets = true; return o; }
    static readonly Dictionary<string, int> lookChoice = new Dictionary<string, int>();   // survives the scene reload of a replay
    static readonly HashSet<string> lookKept = new HashSet<string>();
    SkillDefinition lookSkill;
    SkillVfx lookOriginal;

    static SkillVfx CopyVfx(SkillVfx v) => (SkillVfx)typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(v, null);

    void BuildLookPicker(RectTransform panel, SkillDefinition skill)
    {
        var options = LookOptions[skill.name];
        lookSkill = skill;
        lookOriginal = originalLooks.TryGetValue(skill.name, out var o) ? o : originalLooks[skill.name] = CopyVfx(skill.vfx);
        int choice = lookChoice.TryGetValue(skill.name, out int c) ? c : options.Length;   // Old first
        if (choice < options.Length)
        {
            var cur = options[choice];
            var v = CopyVfx(lookOriginal);
            v.style = cur.style; v.towardTargets = cur.towardTargets; v.color = cur.color; v.size = cur.size; v.cameraShake = cur.shake; v.impactPrefabSize = cur.hitSize;
#if UNITY_EDITOR
            v.impactPrefab = string.IsNullOrEmpty(cur.hit) ? null : UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(cur.hit);
#endif
            if (cur.style == SkillVfxStyle.AreaStrike) AreaStrike.Current = cur.area;
            skill.vfx = v;
        }
        else skill.vfx = CopyVfx(lookOriginal);

        var box = UiKit.Make("LookPicker", panel.parent);
        UiKit.Place(box, 24, 280, 470, 110);
        UiKit.Img(box, ui.Panel, Color.white);
        var col = UiKit.Column(box, 6);
        UiKit.Stretch(col, 18, 12, 18, 12);
        string name = choice < options.Length ? options[choice].name : "as it is (current)";
        string kept = lookKept.Contains(skill.name) ? "  <color=#7dff9a>KEPT</color>" : "";
        var label = ui.Text(col, $"Look: <color=#ffe27a>{(choice < options.Length ? options[choice].label : "Old")}</color>  {name}{kept}", 18, Color.white, TextAlignmentOptions.Left);
        UiKit.Height(label.rectTransform, 26);
        var row = UiKit.Row(col, 48, 6);
        for (int i = 0; i <= options.Length; i++)
        {
            int pick = i;
            var b = ui.Btn(row, i < options.Length ? options[i].label : "Old", i == choice ? ui.Orange : ui.Violet, () =>
            {
                lookChoice[skill.name] = pick;
                lookKept.Remove(skill.name);
                UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);   // replay with the new look
            }, 48, 22);
            UiKit.Flex(b.gameObject);
        }
        var keep = ui.Btn(row, "KEEP", ui.Orange, () =>
        {
            lookKept.Add(skill.name);
            originalLooks[skill.name] = CopyVfx(skill.vfx);    // the shown look is the skill's look from now on
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(skill);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(skill);
#endif
            label.text = $"Look: <color=#ffe27a>{(choice < options.Length ? options[choice].label : "Old")}</color>  {name}  <color=#7dff9a>KEPT</color>";
        }, 48, 22);
        UiKit.Flex(keep.gameObject);
    }

    static readonly Dictionary<string, SkillVfx> originalLooks = new Dictionary<string, SkillVfx>();   // as the asset was before this review

    // Play mode skips the domain reload here: without this, a look from an earlier session came back on stop
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetLookPicker() { originalLooks.Clear(); lookChoice.Clear(); lookKept.Clear(); impactChoice.Clear(); }

    void RestoreLook()
    {
        if (lookSkill == null) return;
        if (!lookKept.Contains(lookSkill.name) && originalLooks.TryGetValue(lookSkill.name, out var o)) lookSkill.vfx = CopyVfx(o);
        lookSkill = null;
    }

    // ---------------------------------------------------------------- area strike picker (Tandava)
    // each option: the build-up / strike look + the burst on every enemy; Old = the skill as it is

    static readonly (string label, string name, AreaStrike.Look look, string hit, float size)[] AreaOptions =
    {
        ("A", "Ground stomp: shock ring + screen shake", AreaStrike.Look.Stomp, Cfxr + "Impacts/CFXR2 Ground Hit.prefab", 0.35f),
        ("B", "Ring of fire spreading out", AreaStrike.Look.FireRing, Cfxr + "Fire/CFXR3 Hit Fire B (Air).prefab", 0.3f),
        ("C", "Third eye: light pillars from the sky", AreaStrike.Look.ThirdEye, Cfxr + "Light/CFXR3 Hit Light B (Air).prefab", 0.3f),
        ("D", "Cosmic: field darkens, all burst at once", AreaStrike.Look.Cosmic, Cfxr + "Electric/CFXR3 Hit Electric C (Air).prefab", 0.22f),
        ("Old", "Shockwave (current)", AreaStrike.Look.Stomp, null, 0f),
    };
    static int areaChoice = 2;   // C, the chosen look

    void BuildAreaPicker(RectTransform panel, SkillDefinition skill)
    {
        swappedSkill = skill;
        originalImpact = skill.vfx.impactPrefab;
        originalImpactSize = skill.vfx.impactPrefabSize;
        originalStyle = skill.vfx.style;
        var cur = AreaOptions[areaChoice];
        if (cur.hit != null)
        {
#if UNITY_EDITOR
            skill.vfx.impactPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(cur.hit);
#endif
            skill.vfx.impactPrefabSize = cur.size;
            skill.vfx.style = SkillVfxStyle.AreaStrike;
            AreaStrike.Current = cur.look;
        }

        var box = UiKit.Make("AreaPicker", panel.parent);
        UiKit.Place(box, 24, 280, 470, 110);
        UiKit.Img(box, ui.Panel, Color.white);
        var col = UiKit.Column(box, 6);
        UiKit.Stretch(col, 18, 12, 18, 12);
        var label = ui.Text(col, $"Tandava: <color=#ffe27a>{cur.label}</color>  {cur.name}", 18, Color.white, TextAlignmentOptions.Left);
        UiKit.Height(label.rectTransform, 26);
        var row = UiKit.Row(col, 48, 8);
        for (int i = 0; i < AreaOptions.Length; i++)
        {
            int pick = i;
            var b = ui.Btn(row, AreaOptions[i].label, i == areaChoice ? ui.Orange : ui.Violet, () =>
            {
                areaChoice = pick;
                UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);   // replay with the new look
            }, 48, 22);
            UiKit.Flex(b.gameObject);
        }
    }

    // ---------------------------------------------------------------- chakra picker (Sudarshana Chakra)
    // each option: the flying chakra's look + the burst on every enemy it hits; Old = the skill as it is

    const string Cfxr = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/";
    static readonly (string label, string name, ChakraThrow.Look look, string hit, float size)[] ChakraOptions =
    {
        ("A", "Golden disc, straight bounces, slash hits", ChakraThrow.Look.Disc, Cfxr + "Sword Trails/Plain/CFXR4 Sword Hit PLAIN (Cross).prefab", 0.3f),
        ("B", "Arcing bounces with a glowing trail", ChakraThrow.Look.Arc, Cfxr + "Impacts/CFXR Hit D 3D (Yellow).prefab", 0.25f),
        ("C", "Boomerang: bounces, flies back to Krishna", ChakraThrow.Look.Boomerang, Cfxr + "Sword Trails/Plain/CFXR4 Sword Hit PLAIN (Cross).prefab", 0.3f),
        ("D", "Blazing disc with sparks, fire slashes", ChakraThrow.Look.Blazing, Cfxr + "Sword Trails/Fire/CFXR4 Sword Hit FIRE (Cross).prefab", 0.3f),
        ("Old", "Spin trail on each enemy (current)", ChakraThrow.Look.Disc, null, 0f),
    };
    static int chakraChoice = 2;   // C, the chosen look
    SkillVfxStyle originalStyle;

    void BuildChakraPicker(RectTransform panel, SkillDefinition skill)
    {
        swappedSkill = skill;
        originalImpact = skill.vfx.impactPrefab;
        originalImpactSize = skill.vfx.impactPrefabSize;
        originalStyle = skill.vfx.style;
        var cur = ChakraOptions[chakraChoice];
        if (cur.hit != null)
        {
#if UNITY_EDITOR
            skill.vfx.impactPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(cur.hit);
#endif
            skill.vfx.impactPrefabSize = cur.size;
            skill.vfx.style = SkillVfxStyle.Chakra;
            ChakraThrow.Current = cur.look;
        }

        var box = UiKit.Make("ChakraPicker", panel.parent);
        UiKit.Place(box, 24, 280, 470, 110);
        UiKit.Img(box, ui.Panel, Color.white);
        var col = UiKit.Column(box, 6);
        UiKit.Stretch(col, 18, 12, 18, 12);
        var label = ui.Text(col, $"Chakra: <color=#ffe27a>{cur.label}</color>  {cur.name}", 18, Color.white, TextAlignmentOptions.Left);
        UiKit.Height(label.rectTransform, 26);
        var row = UiKit.Row(col, 48, 8);
        for (int i = 0; i < ChakraOptions.Length; i++)
        {
            int pick = i;
            var b = ui.Btn(row, ChakraOptions[i].label, i == chakraChoice ? ui.Orange : ui.Violet, () =>
            {
                chakraChoice = pick;
                UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);   // replay with the new look
            }, 48, 22);
            UiKit.Flex(b.gameObject);
        }
    }

    // stun look picker: the marks drawn with the stars over a stunned hero
    static readonly (StunMarks.Style style, string label, string name)[] StunOptions =
    {
        (StunMarks.Style.Hash, "A", "Stars + # scribbles"),
        (StunMarks.Style.Swirl, "B", "Stars + spinning swirl"),
        (StunMarks.Style.Lines, "C", "Stars + shock lines"),
        (StunMarks.Style.None, "Old", "Stars only (current)"),
    };

    void BuildStunPicker(RectTransform panel)
    {
        var box = UiKit.Make("StunPicker", panel.parent);
        UiKit.Place(box, 24, 280, 470, 110);
        UiKit.Img(box, ui.Panel, Color.white);
        var col = UiKit.Column(box, 6);
        UiKit.Stretch(col, 18, 12, 18, 12);
        var cur = StunOptions.First(o => o.style == StunMarks.Current);
        var label = ui.Text(col, $"Stun look: <color=#ffe27a>{cur.label}</color>  {cur.name}", 18, Color.white, TextAlignmentOptions.Left);
        UiKit.Height(label.rectTransform, 26);
        var row = UiKit.Row(col, 48, 8);
        foreach (var o in StunOptions)
        {
            var opt = o;
            var b = ui.Btn(row, opt.label, opt.style == StunMarks.Current ? ui.Orange : ui.Violet, () =>
            {
                StunMarks.Current = opt.style;
                UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);   // replay with the new look
            }, 48, 22);
            UiKit.Flex(b.gameObject);
        }
    }

    void BuildDeathPicker(RectTransform panel)
    {
        var box = UiKit.Make("DeathPicker", panel.parent);
        UiKit.Place(box, 24, 280, 470, 110);
        UiKit.Img(box, ui.Panel, Color.white);
        var col = UiKit.Column(box, 6);
        UiKit.Stretch(col, 18, 12, 18, 12);
        var cur = DeathOptions.First(o => o.style == BattleFx.Style);
        var label = ui.Text(col, $"Knock-down style: <color=#ffe27a>{cur.label}</color>  {cur.name}", 18, Color.white, TextAlignmentOptions.Left);
        UiKit.Height(label.rectTransform, 26);
        var row = UiKit.Row(col, 48, 8);
        foreach (var o in DeathOptions)
        {
            var opt = o;
            var b = ui.Btn(row, opt.label, opt.style == BattleFx.Style ? ui.Orange : ui.Violet, () =>
            {
                BattleFx.Style = opt.style;
                UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);   // replay with the new style
            }, 48, 22);
            UiKit.Flex(b.gameObject);
        }
    }

    // how every debuff shows when it lands (shown on tests whose skill puts a debuff on)
    static readonly (SkillVfxPlayer.DebuffLook look, string label, string name)[] DebuffOptions =
    {
        (SkillVfxPlayer.DebuffLook.RedOutline, "A", "Red outline glow"),
        (SkillVfxPlayer.DebuffLook.RedOutlineTint, "B", "Red outline + body flushes red (chosen)"),
        (SkillVfxPlayer.DebuffLook.RedTint, "C", "Body flushes red only"),
        (SkillVfxPlayer.DebuffLook.Ring, "Old", "Closing ring (before)"),
    };

    void BuildDebuffPicker(RectTransform panel)
    {
        var box = UiKit.Make("DebuffPicker", panel.parent);
        UiKit.Place(box, 24, 280, 470, 110);
        UiKit.Img(box, ui.Panel, Color.white);
        var col = UiKit.Column(box, 6);
        UiKit.Stretch(col, 18, 12, 18, 12);
        var cur = DebuffOptions.First(o => o.look == SkillVfxPlayer.DebuffApply);
        var label = ui.Text(col, $"Debuff look (all debuffs): <color=#ffe27a>{cur.label}</color>  {cur.name}", 18, Color.white, TextAlignmentOptions.Left);
        UiKit.Height(label.rectTransform, 26);
        var row = UiKit.Row(col, 48, 8);
        foreach (var o in DebuffOptions)
        {
            var opt = o;
            var b = ui.Btn(row, opt.label, opt.look == SkillVfxPlayer.DebuffApply ? ui.Orange : ui.Violet, () =>
            {
                SkillVfxPlayer.DebuffApply = opt.look;
                UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);   // replay with the new look
            }, 48, 22);
            UiKit.Flex(b.gameObject);
        }
    }
}
