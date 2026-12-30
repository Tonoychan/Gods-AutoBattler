using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// FightTest scene: 1v1 skill testing. Pick your hero, toggle its unique skill, equip any two of the 60
/// equipable skills, pick the opponent (a training dummy with lots of HP that never attacks, unless
/// "Dummy fights back" is on to test defensive passives), then press FIGHT. Every roll is logged.
/// Beasts are on both pickers, and the strip on top loops any one animation of your hero (slow, or frame by frame).
/// The setup panel and the skill picker are built in code at start-up, styled with the theme sprites below.
/// </summary>
public class FightTestController : MonoBehaviour
{
    [Header("Battle")]
    [SerializeField] BattleManager battle;
    [SerializeField] HeroCombatant player;
    [SerializeField] HeroCombatant dummy;
    [SerializeField, Min(1)] int dummyHealth = 2000;
    [SerializeField] int[] roundChoices = { 10, 20, 30, 50, 100 };
    [SerializeField] int roundChoice = 2;

    [Header("Choices")]
    [SerializeField] List<HeroDefinition> heroes = new List<HeroDefinition>();
    [SerializeField] List<SkillDefinition> skills = new List<SkillDefinition>();

    [Header("Layout")]
    [Tooltip("Canvas the panel and picker are built in.")]
    [SerializeField] RectTransform canvasRoot;
    [SerializeField] float panelWidth = 440f;

    [Header("Look")]
    [SerializeField] Sprite panelSprite;
    [SerializeField] Sprite violetSprite;
    [SerializeField] Sprite orangeSprite;
    [SerializeField] Sprite greenSprite;
    [SerializeField] TMP_FontAsset titleFont;
    [SerializeField] Material titleMaterial;
    [SerializeField] TMP_FontAsset bodyFont;
    [SerializeField] Material bodyMaterial;

    // state
    int heroIndex, dummyIndex = 1;
    bool useUnique = true, dummyFightsBack, verbose = true;
    readonly SkillDefinition[] slots = new SkillDefinition[SkillLoadout.EquipSlotCount];
    int pickingSlot = -1;
    SkillType filter = SkillType.None;

    // ui
    CanvasGroup setupGroup;
    Image heroPortrait, dummyPortrait;
    TMP_Text heroName, heroStats, dummyName, uniqueLabel, roundsLabel, fightsBackLabel, verboseLabel, infoText;
    readonly TMP_Text[] slotLabels = new TMP_Text[SkillLoadout.EquipSlotCount];
    readonly Image[] slotImages = new Image[SkillLoadout.EquipSlotCount];
    Button stopButton;
    GameObject picker;
    TMP_Text pickerTitle;
    RectTransform pickerContent;
    readonly List<(SkillType type, Image img)> tabs = new List<(SkillType, Image)>();

    static readonly Color Gold = new Color(1f, 0.85f, 0.29f);
    static readonly Color Muted = new Color(0.72f, 0.68f, 0.86f);

    public static Color TypeColor(SkillType t) => t switch
    {
        SkillType.Assault => new Color(1f, 0.54f, 0.29f),
        SkillType.Active => new Color(0.45f, 0.75f, 1f),
        SkillType.Passive => new Color(0.44f, 0.88f, 0.63f),
        SkillType.Command => new Color(1f, 0.81f, 0.25f),
        _ => Color.white,
    };

    // ============================================================== lifecycle

    void Start()
    {
        if (battle == null || player == null || dummy == null) { Debug.LogError("FightTestController: assign the battle and both heroes."); return; }
        heroes = heroes.Where(h => h != null && !h.seasonal).ToList();
        // the villains (campaign enemies with their own art), after the heroes
        heroes.AddRange(GameCatalog.Instance.enemies.Where(e => e != null && !e.name.EndsWith("Foe") && !heroes.Contains(e)).OrderBy(e => e.name));
        firstBeast = heroes.Count;
        // the regular beasts, then the High Beasts
        heroes.AddRange(GameCatalog.Instance.beasts.Where(b => b != null).OrderBy(b => BeastTypes.Bosses.Any(x => x.look == b.name)));
        if (firstBeast < heroes.Count) heroIndex = firstBeast;
        skills = skills.Where(s => s != null && s.category == SkillCategory.Equipable)
                       .OrderBy(s => s.type).ThenBy(s => s.name).ToList();
        if (heroes.Count == 0) { Debug.LogError("FightTestController: no heroes to choose from."); return; }
        dummyIndex = Mathf.Min(dummyIndex, heroes.Count - 1);

        Application.runInBackground = true;      // keep long test fights running while you read the log elsewhere
        battle.SetTeams(new[] { player }, new[] { dummy });
        battle.FightStarted += OnFightStarted;
        battle.FightEnded += OnFightEnded;

        BuildPanel();
        BuildAnimationStrip();
        BuildPicker();
        Apply();

        var log = battle.BattleLog;
        if (log != null)
        {
            log.Clear();
            log.Add("<b><color=#ffd84a>FIGHT TEST</color></b> <color=#9aa4b5>— pick a hero and up to two equip skills on the left, then press FIGHT.</color>");
            log.Add($"<color=#9aa4b5>The dummy has {dummyHealth} HP and never attacks (turn on 'Dummy fights back' to test defensive passives). " +
                    "Grey lines show skills that rolled and didn't trigger.</color>");
        }
    }

    void OnDestroy()
    {
        if (battle == null) return;
        battle.FightStarted -= OnFightStarted;
        battle.FightEnded -= OnFightEnded;
    }

    void OnFightStarted()
    {
        StopPreview();
        Apply();     // the battle resets heroes from their definitions: make sure the test setup is what fights
        if (setupGroup != null) { setupGroup.interactable = false; setupGroup.alpha = 0.55f; }
        if (stripGroup != null) { stripGroup.interactable = false; stripGroup.alpha = 0.55f; }
        if (stopButton != null) stopButton.interactable = true;
        ClosePicker();
    }

    void OnFightEnded()
    {
        if (setupGroup != null) { setupGroup.interactable = true; setupGroup.alpha = 1f; }
        if (stripGroup != null) { stripGroup.interactable = true; stripGroup.alpha = 1f; }
        if (stopButton != null) stopButton.interactable = false;
    }

    // ============================================================== apply the setup to the heroes

    void Apply()
    {
        var heroDef = heroes[heroIndex];
        var dummyDef = heroes[dummyIndex];

        player.Hero.Initialize(heroDef);
        dummy.Hero.Initialize(dummyDef, null, dummyHealth, dummyDef.displayName + (dummyFightsBack ? "" : " (Dummy)"));
        dummy.IsDummy = !dummyFightsBack;

        if (player.Skills != null)
        {
            player.Skills.SetUnique(useUnique ? heroDef.skills.unique : null);
            for (int i = 0; i < slots.Length; i++) player.Skills.Equip(i, slots[i]);
        }
        if (dummy.Skills != null)
        {
            dummy.Skills.SetUnique(null);
            for (int i = 0; i < slots.Length; i++) dummy.Skills.Equip(i, null);
        }

        battle.MaxRounds = roundChoices[Mathf.Clamp(roundChoice, 0, roundChoices.Length - 1)];
        battle.VerboseLog = verbose;
        battle.DecideByHealth = dummyFightsBack;   // a passive 2000 HP dummy would always "win" on HP
        battle.SetTeamNames("", "");
        RefreshLabels();
        FillAnimationStrip();
    }

    // ============================================================== animation strip: loops one animation of your hero

    const float EndPause = 0.4f;   // one-shot animations rest on their last frame before they start over
    static readonly float[] PreviewSpeeds = { 1f, 0.5f, 0.25f };

    int firstBeast;
    HeroAnimation? preview;
    float previewTime;
    int previewSpeed, stepFrame = -1;   // stepFrame >= 0: held on that frame
    CanvasGroup stripGroup;
    RectTransform animRow;
    TMP_Text speedLabel, frameLabel;

    void BuildAnimationStrip()
    {
        var strip = Make("AnimationStrip", canvasRoot);
        strip.anchorMin = new Vector2(0, 1);
        strip.anchorMax = new Vector2(1, 1);
        strip.pivot = new Vector2(0.5f, 1);
        strip.offsetMin = new Vector2(panelWidth + 40, -372);
        strip.offsetMax = new Vector2(-20, -220);
        Img(strip, panelSprite, Color.white);
        stripGroup = strip.gameObject.AddComponent<CanvasGroup>();
        var col = Make("Column", strip);
        Stretch(col, 20, 14, 20, 14);
        var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 8;
        v.childControlHeight = v.childControlWidth = true;
        v.childForceExpandHeight = false;

        animRow = Row(col, 56);
        var tools = Row(col, 52);
        Width(Btn(tools, "Heroes / Beasts", orangeSprite, () => { heroIndex = heroIndex < firstBeast ? firstBeast : 0; Apply(); }, 52, 20).gameObject, 200);
        var speed = Btn(tools, "", violetSprite, () => { previewSpeed = (previewSpeed + 1) % PreviewSpeeds.Length; stepFrame = -1; ShowSpeed(); }, 52, 20);
        Width(speed.gameObject, 150);
        speedLabel = speed.GetComponentInChildren<TMP_Text>();
        Width(Btn(tools, "Next frame", violetSprite, StepPreview, 52, 20).gameObject, 150);
        frameLabel = Text(tools, "", 22, Color.white, TextAlignmentOptions.Left);
        Flex(frameLabel.gameObject);
        ShowSpeed();
    }

    void ShowSpeed() => speedLabel.text = $"Speed {PreviewSpeeds[previewSpeed]:0.##}x";

    /// <summary>A button for each animation the chosen hero has art for.</summary>
    void FillAnimationStrip()
    {
        if (preview.HasValue && !heroes[heroIndex].Has(preview.Value)) StopPreview();
        foreach (Transform c in animRow) Destroy(c.gameObject);
        foreach (var a in heroes[heroIndex].animations.Where(a => a.HasFrames).Select(a => a.animation))
        {
            var anim = a;
            Flex(Btn(animRow, anim.ToString(), preview == anim ? greenSprite : violetSprite, () => PlayPreview(anim), 56, 20).gameObject);
        }
    }

    void PlayPreview(HeroAnimation anim)
    {
        preview = anim;
        previewTime = 0f;
        stepFrame = -1;
        player.GetComponentInChildren<Animator>().enabled = false;   // the strip drives the frames instead
        FillAnimationStrip();
    }

    void StepPreview()
    {
        if (!preview.HasValue) PlayPreview(HeroAnimation.Idle);
        var data = heroes[heroIndex].GetAnimation(preview.Value);
        stepFrame = (player.GetComponentInChildren<HeroSpriteAnimator>().CurrentFrame + 1) % data.frames.Count;
    }

    void StopPreview()
    {
        if (!preview.HasValue) return;
        preview = null;
        frameLabel.text = "";
        player.GetComponentInChildren<Animator>().enabled = true;
        var beam = player.GetComponentInChildren<RangedBeamAttack>();
        if (beam != null) beam.OverrideImpact = null;
        FillAnimationStrip();
    }

    void Update()
    {
        if (!preview.HasValue) return;
        var data = heroes[heroIndex].GetAnimation(preview.Value);
        var view = player.GetComponentInChildren<HeroSpriteAnimator>();
        bool cycles = preview is HeroAnimation.Idle or HeroAnimation.Walk or HeroAnimation.Run or HeroAnimation.Stunned;
        previewTime += Time.unscaledDeltaTime * PreviewSpeeds[previewSpeed];
        if (previewTime >= data.Duration + (cycles ? 0f : EndPause)) previewTime = 0f;
        var beam = player.GetComponentInChildren<RangedBeamAttack>();
        if (beam != null) { beam.target = dummy.Visual; beam.OverrideImpact = () => { }; }   // a shot is only for show here

        view.animationId = (int)preview.Value;
        // a hair inside the frame, so rounding can't show its neighbour
        float seconds = stepFrame >= 0 ? data.FrameStartTime(stepFrame) + 0.1f / data.fps : previewTime;
        view.progress = Mathf.Clamp01(seconds / data.Duration);
        int frame = data.FrameAtProgress(view.progress);
        var events = data.events.Where(e => e.frame == frame).Select(e => e.name);
        frameLabel.text = $"   {preview}  ·  frame {frame + 1} / {data.frames.Count}  ·  {data.Duration:0.00}s  <color=#ffe27a>{string.Join(", ", events)}</color>";
    }

    void RefreshLabels()
    {
        var heroDef = heroes[heroIndex];
        var dummyDef = heroes[dummyIndex];
        heroName.text = heroDef.displayName;
        var s = heroDef.baseStats;
        heroStats.text = $"HP {heroDef.maxHealth} · ATK {s.attack} · DEF {s.defense} · SPD {s.speed}\nARM {s.armour} · INT {s.intelligence} · LUK {s.luck}";
        SetPortrait(heroPortrait, heroDef);
        dummyName.text = $"{dummyDef.displayName}  <size=70%><color=#ffe27a>{dummyHealth} HP</color></size>";
        SetPortrait(dummyPortrait, dummyDef);

        var unique = heroDef.skills != null ? heroDef.skills.unique : null;
        uniqueLabel.text = unique == null ? "<color=#9aa4b5>Unique: none</color>"
            : $"Unique: <color=#{Hex(unique.color)}>{unique.DisplayName}</color>  <size=75%>{(useUnique ? "<color=#8dff9a>ON</color>" : "<color=#ff8a8a>OFF</color>")}</size>";

        for (int i = 0; i < slots.Length; i++)
        {
            var sk = slots[i];
            slotLabels[i].text = sk == null
                ? $"<color=#9aa4b5>Slot {i + 1}: empty</color>  <size=70%>(tap to equip)</size>"
                : $"<size=70%><color=#{Hex(TypeColor(sk.type))}>{sk.type.ToString().ToUpper()}</color></size>\n<color=#{Hex(sk.color)}><b>{sk.DisplayName}</b></color>";
            slotImages[i].sprite = sk == null ? violetSprite : greenSprite;
        }

        roundsLabel.text = $"Max rounds: <color=#ffe27a>{roundChoices[roundChoice]}</color>";
        fightsBackLabel.text = $"Dummy fights back: {(dummyFightsBack ? "<color=#8dff9a>ON</color>" : "<color=#ff8a8a>OFF</color>")}";
        verboseLabel.text = $"Detailed log: {(verbose ? "<color=#8dff9a>ON</color>" : "<color=#ff8a8a>OFF</color>")}";

        var lines = new List<string>();
        if (useUnique && unique != null) lines.Add(SkillLine(unique, "UNIQUE"));
        foreach (var sk in slots) if (sk != null) lines.Add(SkillLine(sk, sk.type.ToString().ToUpper()));
        if (lines.Count == 0) lines.Add("<color=#9aa4b5>No skills: the hero only makes normal attacks.</color>");
        infoText.text = string.Join("\n", lines);
    }

    static string SkillLine(SkillDefinition s, string tag) =>
        $"<color=#{Hex(s.color)}><b>{s.DisplayName}</b></color> <size=75%><color=#{Hex(TypeColor(s.type))}>{tag}</color></size>\n" +
        $"<size=85%><color=#d8d2f0>{s.description}</color></size>";

    static void SetPortrait(Image img, HeroDefinition def)
    {
        if (img == null) return;
        img.sprite = def != null ? def.PreviewSprite : null;
        img.enabled = img.sprite != null;
    }

    static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

    // ============================================================== setup panel

    void BuildPanel()
    {
        var panel = Make("TestSetupPanel", canvasRoot);
        panel.anchorMin = new Vector2(0, 0);
        panel.anchorMax = new Vector2(0, 1);
        panel.pivot = new Vector2(0, 0.5f);
        panel.offsetMin = new Vector2(20, 20);
        panel.offsetMax = new Vector2(20 + panelWidth, -20);
        Img(panel, panelSprite, Color.white);

        var column = Make("Column", panel);
        Stretch(column, 26, 22, 26, 22);
        var v = column.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 8;
        v.childControlHeight = v.childControlWidth = true;
        v.childForceExpandHeight = false;
        v.childForceExpandWidth = true;

        var title = Text(column, "FIGHT TEST", 44, Gold, TextAlignmentOptions.Center, true);
        Height(title.rectTransform, 50);
        var sub = Text(column, "1 v 1 · skill lab", 20, Muted, TextAlignmentOptions.Center);
        Height(sub.rectTransform, 24);

        Header(column, "YOUR HERO");
        heroName = Selector(column, () => Cycle(ref heroIndex, -1), () => Cycle(ref heroIndex, 1), out heroPortrait);
        heroStats = Text(column, "", 18, Muted, TextAlignmentOptions.Center);
        Height(heroStats.rectTransform, 44);

        var uniqueBtn = Btn(column, "", violetSprite, () => { useUnique = !useUnique; Apply(); }, 52, 22);
        uniqueLabel = uniqueBtn.GetComponentInChildren<TMP_Text>();

        Header(column, "EQUIP SLOTS");
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i;
            var row = Row(column, 64);
            var b = Btn(row, "", greenSprite, () => OpenPicker(slot), 64, 22);
            Flex(b.gameObject);
            slotLabels[i] = b.GetComponentInChildren<TMP_Text>();
            slotImages[i] = b.GetComponent<Image>();
            var clear = Btn(row, "X", violetSprite, () => { slots[slot] = null; Apply(); }, 64, 26);
            Width(clear.gameObject, 64);
        }

        Header(column, "OPPONENT");
        dummyName = Selector(column, () => Cycle(ref dummyIndex, -1), () => Cycle(ref dummyIndex, 1), out dummyPortrait);

        var opts = Row(column, 48);
        var fb = Btn(opts, "", violetSprite, () => { dummyFightsBack = !dummyFightsBack; Apply(); }, 48, 19);
        Flex(fb.gameObject);
        fightsBackLabel = fb.GetComponentInChildren<TMP_Text>();
        var vb = Btn(opts, "", violetSprite, () => { verbose = !verbose; Apply(); }, 48, 19);
        Flex(vb.gameObject);
        verboseLabel = vb.GetComponentInChildren<TMP_Text>();

        var roundsRow = Row(column, 48);
        Width(Btn(roundsRow, "<", violetSprite, () => { roundChoice = (roundChoice + roundChoices.Length - 1) % roundChoices.Length; Apply(); }, 48, 24).gameObject, 56);
        roundsLabel = Text(roundsRow, "", 22, Color.white, TextAlignmentOptions.Center);
        Flex(roundsLabel.gameObject);
        Width(Btn(roundsRow, ">", violetSprite, () => { roundChoice = (roundChoice + 1) % roundChoices.Length; Apply(); }, 48, 24).gameObject, 56);

        Header(column, "EQUIPPED");
        infoText = Text(column, "", 19, Color.white, TextAlignmentOptions.TopLeft);
        infoText.textWrappingMode = TextWrappingModes.Normal;
        var infoLe = infoText.gameObject.AddComponent<LayoutElement>();
        infoLe.flexibleHeight = 1;
        infoLe.minHeight = 60;

        stopButton = Btn(column, "STOP", orangeSprite, () => battle.Stop(), 60, 28);
        stopButton.interactable = false;

        // everything but STOP locks during a fight
        setupGroup = column.gameObject.AddComponent<CanvasGroup>();
        var stopGroup = stopButton.gameObject.AddComponent<CanvasGroup>();
        stopGroup.ignoreParentGroups = true;
    }

    void Cycle(ref int index, int step)
    {
        index = (index + step + heroes.Count) % heroes.Count;
        Apply();
    }

    TMP_Text Selector(RectTransform parent, System.Action prev, System.Action next, out Image portrait)
    {
        var row = Row(parent, 76);
        Width(Btn(row, "<", violetSprite, () => prev(), 64, 26).gameObject, 56);
        var mid = Make("Hero", row);
        Flex(mid.gameObject);
        var h = mid.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 8;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false;
        var pr = Make("Portrait", mid);
        portrait = pr.gameObject.AddComponent<Image>();
        portrait.preserveAspect = true;
        portrait.raycastTarget = false;
        Width(pr.gameObject, 64);
        var label = Text(mid, "", 28, Color.white, TextAlignmentOptions.Left, true);
        Flex(label.gameObject);
        Width(Btn(row, ">", violetSprite, () => next(), 64, 26).gameObject, 56);
        return label;
    }

    void Header(RectTransform parent, string text)
    {
        var t = Text(parent, text, 18, new Color(1f, 0.89f, 0.48f), TextAlignmentOptions.Left);
        t.characterSpacing = 6;
        Height(t.rectTransform, 26);
    }

    // ============================================================== skill picker

    void BuildPicker()
    {
        var overlay = Make("SkillPicker", canvasRoot);
        Stretch(overlay, 0, 0, 0, 0);
        var dim = Img(overlay, null, new Color(0.06f, 0.02f, 0.16f, 0.78f));
        var dimBtn = overlay.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.targetGraphic = dim;
        dimBtn.onClick.AddListener(ClosePicker);
        picker = overlay.gameObject;

        var win = Make("Window", overlay);
        win.anchorMin = win.anchorMax = new Vector2(0.5f, 0.5f);
        win.sizeDelta = new Vector2(1240, 900);
        Img(win, panelSprite, Color.white);
        win.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;   // clicks inside don't close

        var col = Make("Column", win);
        Stretch(col, 34, 30, 34, 30);
        var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 12;
        v.childControlHeight = v.childControlWidth = true;
        v.childForceExpandHeight = false;

        var top = Row(col, 56);
        pickerTitle = Text(top, "", 38, Gold, TextAlignmentOptions.Left, true);
        Flex(pickerTitle.gameObject);
        Width(Btn(top, "None", violetSprite, () => Choose(null), 56, 22).gameObject, 130);
        Width(Btn(top, "X", orangeSprite, ClosePicker, 56, 26).gameObject, 70);

        var tabRow = Row(col, 52);
        foreach (var t in new[] { SkillType.None, SkillType.Assault, SkillType.Active, SkillType.Passive, SkillType.Command })
        {
            var type = t;
            int n = t == SkillType.None ? skills.Count : skills.Count(s => s.type == t);
            string label = (t == SkillType.None ? "ALL" : t.ToString().ToUpper()) + $" <size=70%>({n})</size>";
            var b = Btn(tabRow, label, violetSprite, () => { filter = type; Populate(); }, 52, 20);
            Flex(b.gameObject);
            tabs.Add((type, b.GetComponent<Image>()));
        }

        // scrolling grid
        var scroll = Make("Scroll", col);
        var scrollLe = scroll.gameObject.AddComponent<LayoutElement>();
        scrollLe.flexibleHeight = 1;
        var sr = scroll.gameObject.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.scrollSensitivity = 45;
        sr.movementType = ScrollRect.MovementType.Clamped;
        var viewport = Make("Viewport", scroll);
        Stretch(viewport, 0, 0, 0, 0);
        viewport.gameObject.AddComponent<RectMask2D>();
        Img(viewport, null, new Color(0, 0, 0, 0.001f));
        pickerContent = Make("Content", viewport);
        pickerContent.anchorMin = new Vector2(0, 1);
        pickerContent.anchorMax = new Vector2(1, 1);
        pickerContent.pivot = new Vector2(0.5f, 1);
        pickerContent.sizeDelta = Vector2.zero;
        var grid = pickerContent.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(576, 104);
        grid.spacing = new Vector2(12, 10);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        pickerContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        sr.viewport = viewport;
        sr.content = pickerContent;

        picker.SetActive(false);
    }

    void OpenPicker(int slot)
    {
        if (battle.IsFighting) return;
        pickingSlot = slot;
        pickerTitle.text = $"Equip slot {slot + 1}";
        picker.SetActive(true);
        picker.transform.SetAsLastSibling();
        Populate();
    }

    void ClosePicker()
    {
        pickingSlot = -1;
        if (picker != null) picker.SetActive(false);
    }

    void Choose(SkillDefinition s)
    {
        if (pickingSlot < 0) return;
        // a skill sits in one slot only: picking the one from the other slot swaps them
        for (int i = 0; i < slots.Length; i++)
            if (i != pickingSlot && s != null && slots[i] == s) slots[i] = slots[pickingSlot];
        slots[pickingSlot] = s;
        ClosePicker();
        Apply();
    }

    void Populate()
    {
        foreach (var (type, img) in tabs) img.color = type == filter ? Color.white : new Color(0.62f, 0.6f, 0.75f);
        for (int i = pickerContent.childCount - 1; i >= 0; i--) Destroy(pickerContent.GetChild(i).gameObject);

        foreach (var s in skills.Where(s => filter == SkillType.None || s.type == filter))
        {
            var skill = s;
            bool here = pickingSlot >= 0 && slots[pickingSlot] == s;
            bool other = !here && slots.Contains(s);
            string tag = here ? "  <size=70%><color=#8dff9a>EQUIPPED</color></size>" : other ? "  <size=70%><color=#ffe27a>IN OTHER SLOT</color></size>" : "";
            string label = $"<color=#{Hex(s.color)}><b>{s.DisplayName}</b></color>  <size=65%><color=#{Hex(TypeColor(s.type))}>{s.type.ToString().ToUpper()}</color></size>{tag}\n" +
                           $"<size=72%><color=#e6dcff>{s.description}</color></size>";
            var b = Btn(pickerContent, label, here ? greenSprite : violetSprite, () => Choose(skill), 104, 22);
            var t = b.GetComponentInChildren<TMP_Text>();
            t.alignment = TextAlignmentOptions.MidlineLeft;
            t.margin = new Vector4(22, 6, 18, 8);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.lineSpacing = -8;
        }
        var sr = pickerContent.GetComponentInParent<ScrollRect>();
        if (sr != null) sr.verticalNormalizedPosition = 1f;
    }

    // ============================================================== ui helpers

    static RectTransform Make(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;   // UI
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    static void Stretch(RectTransform rt, float left, float top, float right, float bottom)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    static Image Img(RectTransform rt, Sprite sprite, Color color)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        if (sprite != null) img.type = Image.Type.Sliced;
        return img;
    }

    TMP_Text Text(RectTransform parent, string text, float size, Color color, TextAlignmentOptions align, bool title = false)
    {
        var rt = Make("Text", parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        var font = title && titleFont != null ? titleFont : bodyFont;
        if (font != null) t.font = font;
        var mat = title && titleMaterial != null ? titleMaterial : bodyMaterial;
        if (mat != null && (title ? titleFont != null : bodyFont != null)) t.fontSharedMaterial = mat;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.richText = true;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    Button Btn(RectTransform parent, string label, Sprite sprite, UnityEngine.Events.UnityAction onClick, float height, float fontSize)
    {
        var rt = Make("Button", parent);
        var img = Img(rt, sprite, Color.white);
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var colors = b.colors;
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.7f);
        b.colors = colors;
        b.onClick.AddListener(onClick);
        rt.gameObject.AddComponent<UiButtonFx>();
        Height(rt, height);

        var t = Text(rt, label, fontSize, Color.white, TextAlignmentOptions.Center);
        Stretch(t.rectTransform, 12, 4, 12, 8);
        return b;
    }

    static RectTransform Row(RectTransform parent, float height)
    {
        var rt = Make("Row", parent);
        var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 8;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        Height(rt, height);
        return rt;
    }

    static void Height(RectTransform rt, float h)
    {
        var le = rt.GetComponent<LayoutElement>();
        if (le == null) le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = h;
        le.flexibleHeight = 0;
    }

    static void Width(GameObject go, float w)
    {
        var le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = w;
        le.flexibleWidth = 0;
    }

    static void Flex(GameObject go)
    {
        var le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        le.flexibleWidth = 1;
        le.minWidth = 10;
    }
}
