using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CollectionUi;

/// <summary>
/// The skill details popup (from the Heroes screen): a big skill card, type / trigger / slot / level, the effect,
/// and CHANGE SKILL / UNEQUIP / UPGRADE (coins; equip slots only).
/// </summary>
public class SkillPopup
{
    readonly UiKit ui;
    readonly GameObject overlay;
    readonly RectTransform card, buttons;
    readonly TMP_Text title, cardName, info, effect;
    RectTransform gem;

    public bool IsOpen => overlay.activeSelf;

    public SkillPopup(UiKit ui, RectTransform canvasRoot)
    {
        this.ui = ui;
        var o = UiKit.Make("SkillPopup", canvasRoot);
        UiKit.Stretch(o);
        var dim = UiKit.Img(o, null, new Color(0.03f, 0.01f, 0.09f, 0.75f));
        var dimBtn = o.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.targetGraphic = dim;
        dimBtn.onClick.AddListener(Close);
        overlay = o.gameObject;

        var win = At(UiKit.Make("Window", o), Center, Vector2.zero, new Vector2(1180f, 600f));
        Rounded(win, new Color(0.15f, 0.09f, 0.32f, 1f), 28f);
        Frame(win, new Color(1f, 0.82f, 0.48f, 0.6f), 28f);
        win.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;   // clicks inside don't close

        title = ui.Text(win, "", 40, TitleGold, TextAlignmentOptions.Center, true);
        At(title.rectTransform, Top, new Vector2(0f, -22f), new Vector2(900f, 56f));
        var x = GachaScreen.RoundButton(win, "Close", new Color(0f, 0f, 0f, 0.3f), 60f, Close);
        At(x, TopRight, new Vector2(-22f, -20f), new Vector2(60f, 60f));
        GachaScreen.AddRing(x, new Color(1f, 0.82f, 0.48f, 0.55f));
        var xt = ui.Text(x, "×", 40, Gold, TextAlignmentOptions.Center, true);
        UiKit.Stretch(xt.rectTransform, 0, 0, 0, 5);

        card = At(UiKit.Make("Card", win), TopLeft, new Vector2(36f, -100f), new Vector2(280f, 360f));
        Rounded(card, new Color(0.23f, 0.13f, 0.47f), 22f);
        Frame(card, Gold, 22f);
        cardName = ui.Text(card, "", 24, TitleGold, TextAlignmentOptions.Center, true);
        At(cardName.rectTransform, Bottom, new Vector2(0f, 26f), new Vector2(250f, 64f));
        cardName.textWrappingMode = TextWrappingModes.Normal;

        info = ui.Text(win, "", 23, Color.white, TextAlignmentOptions.TopLeft);
        At(info.rectTransform, TopLeft, new Vector2(350f, -100f), new Vector2(790f, 116f));
        info.lineSpacing = 10f;

        var box = At(UiKit.Make("Effect", win), TopLeft, new Vector2(350f, -228f), new Vector2(790f, 232f));
        effect = EffectBox(ui, box);

        buttons = At(UiKit.Make("Buttons", win), Bottom, new Vector2(0f, 28f), new Vector2(1100f, 70f));
        var h = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 18;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;

        overlay.SetActive(false);
    }

    /// <param name="slot">"Signature" or "Equip slot 2" etc.</param>
    /// <param name="change">CHANGE SKILL (null hides it).</param>
    /// <param name="unequip">UNEQUIP (null hides it).</param>
    /// <param name="say">Shows a message (upgrades); null for a signature skill, which has no levels.</param>
    public void Show(SkillDefinition s, string slot, string heroName, Action change, Action unequip, Action<string> say)
    {
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        title.text = s.DisplayName;
        cardName.text = s.DisplayName;
        if (gem != null) UnityEngine.Object.Destroy(gem.gameObject);
        gem = Gem(ui, card, s, 150f);
        At(gem, Center, new Vector2(0f, 36f), new Vector2(150f, 150f));

        string typeHex = UiKit.Hex(TypeColor(s));
        info.text = $"<color=#cbb8f0>Skill type:</color> <b><color=#{typeHex}>{TypeName(s)}</color></b>        " +
                    (say != null ? $"<color=#cbb8f0>Skill level:</color> <b>{PlayerHeroes.Current.SkillLevel(s.name)}</b> / {Progression.MaxSkillLevel}\n" : "\n") +
                    $"<color=#cbb8f0>Slot:</color> <b>{slot}</b> <color=#cbb8f0>on</color> <b>{heroName}</b>\n" +
                    $"<color=#cbb8f0>Trigger:</color> <b>{Trigger(s)}</b>";
        effect.text = Effect(say != null ? SkillScaler.ForPlayer(s) : s) + (say != null ? $"\n\n<color=#ffd27a>{SkillScaler.LevelBonus(PlayerHeroes.Current.SkillLevel(s.name))}</color>" : "");

        foreach (Transform c in buttons) UnityEngine.Object.Destroy(c.gameObject);
        if (change != null) Button("CHANGE SKILL", false, change, 280f);
        if (unequip != null) Button("UNEQUIP", false, unequip, 220f);
        if (say != null)
        {
            int lvl = PlayerHeroes.Current.SkillLevel(s.name);
            bool max = lvl >= Progression.MaxSkillLevel;
            Button(max ? "MAX LEVEL" : $"UPGRADE · {Progression.SkillUpgradeCost(lvl)} COINS", true, () =>
            {
                if (max) { say("Already at the max level"); return; }
                if (!PlayerInventory.Current.OwnsSkill(s.name)) { say("Summon this skill first"); return; }
                if (!PlayerHeroes.Current.UpgradeSkill(s.name)) { say($"Need {Progression.SkillUpgradeCost(lvl)} coins ({PlayerInventory.Current.coins} now)"); return; }
                say($"{s.DisplayName} is now level {lvl + 1}");
                Show(s, slot, heroName, change, unequip, say);
            }, 360f);
        }

        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
    }

    void Button(string text, bool main, Action onClick, float width)
    {
        var b = ActionButton(ui, buttons, text, main, () => onClick?.Invoke());
        UiKit.Width(b.gameObject, width);
        UiKit.Height((RectTransform)b.transform, 68f);
    }

    public void Close() => overlay.SetActive(false);
}
