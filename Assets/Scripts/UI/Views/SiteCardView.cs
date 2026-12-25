using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The World Map card of a beast or a rally boss (built by HyperCasualKit.WorldMap.cs): picture, X/Y, name,
/// kind and level chips, power, the boss's HP, the rewards as icon tiles, Scout and Attack/Rally, Share.
/// </summary>
public class SiteCardView : MonoBehaviour
{
    public struct Reward { public RewardKind kind; public string amount, tag; }

    public struct Data
    {
        public Sprite picture;
        public string name, coords, kind, level;
        public Color kindColor;
        public int power;
        /// <summary>Null = no HP bar (beasts, depots).</summary>
        public string hpText;
        public float hp;
        public string rewardsLabel;
        /// <summary>A green tag right of the rewards' title (a beast's twist, "Pays Food"); null = none.</summary>
        public string rewardsTag;
        public List<Reward> rewards;
        public string actionLabel;
        /// <summary>Null hides the button.</summary>
        public Action action, scout, shareGlobal, shareAlliance;
        /// <summary>Set while the Hamsa is out: Scout is grey and tapping it says this.</summary>
        public string scoutBusy;
        /// <summary>A strip with a few words over the buttons; null = none. raidsPerDay above 0: the day's raids on top of it.</summary>
        public string note;
        public int raidsLeft, raidsPerDay;
    }

    public RectTransform panel;
    public Image picture;
    public TMP_Text title, coords, kind, level, power, hpText, rewardsLabel, actionLabel, shareTitle;
    public Image kindChip;
    public RectTransform levelChip, powerPill, rewardsRow, rewardsTag;
    public TMP_Text rewardsTagText;
    public GameObject hpRoot, sharePanel;
    public UiProgressBar hpBar;
    public SiteRewardView[] tiles;
    public Button action, scout, share, close, shareGlobal, shareAlliance;
    public Image scoutImage;
    public RectTransform noteStrip;
    public TMP_Text note, raids;
    public GameObject raidsRow;
    public Image[] pips;
    public Sprite coinIcon, gemIcon, xpIcon, shardIcon;

    /// <summary>Tells the HUD the card was closed with its X.</summary>
    public Action closed;
    /// <summary>Shows a short message (the HUD's toast).</summary>
    public Action<string> say;

    public bool Open => gameObject.activeSelf;

    void Awake()
    {
        Wire(close, () => { Hide(); closed?.Invoke(); });
        Wire(share, () => sharePanel.SetActive(!sharePanel.activeSelf));
    }

    public void Hide() => gameObject.SetActive(false);

    public void Show(Data d)
    {
        gameObject.SetActive(true);
        sharePanel.SetActive(false);
        picture.sprite = d.picture;
        picture.enabled = d.picture != null;
        picture.preserveAspect = true;
        title.text = d.name;
        coords.text = d.coords;
        kind.text = d.kind;
        kindChip.color = d.kindColor;
        level.text = d.level;
        power.text = d.power.ToString("N0");
        powerPill.gameObject.SetActive(d.power > 0);   // nobody known to be there
        // chips sized to their words, the power pill after them
        var kc = kindChip.rectTransform;
        kc.sizeDelta = new Vector2(kind.GetPreferredValues(d.kind).x + 32f, kc.sizeDelta.y);
        levelChip.anchoredPosition = new Vector2(kc.anchoredPosition.x + kc.sizeDelta.x + 10f, levelChip.anchoredPosition.y);
        levelChip.sizeDelta = new Vector2(level.GetPreferredValues(d.level).x + 32f, levelChip.sizeDelta.y);
        float px = levelChip.anchoredPosition.x + levelChip.sizeDelta.x + 10f;
        powerPill.anchoredPosition = new Vector2(px, powerPill.anchoredPosition.y);
        powerPill.sizeDelta = new Vector2(Mathf.Max(200f, panel.sizeDelta.x - px - 26f), powerPill.sizeDelta.y);

        bool boss = d.hpText != null;
        hpRoot.SetActive(boss);
        if (boss) { hpBar.SetInstant(Mathf.Clamp01(d.hp)); hpText.text = d.hpText; }
        // the boss card is taller: the HP bar sits above the rewards
        panel.sizeDelta = new Vector2(panel.sizeDelta.x, d.note != null ? (d.action == null && d.scout == null && d.scoutBusy == null ? 416f : 512f) : boss ? 450f : 404f);
        noteStrip.gameObject.SetActive(d.note != null);
        if (d.note != null) SetRaids(d.raidsLeft, d.raidsPerDay, d.note);
        rewardsRow.anchoredPosition = new Vector2(rewardsRow.anchoredPosition.x, boss ? -206f : -154f);

        rewardsLabel.text = d.rewardsLabel;
        bool tagged = !string.IsNullOrEmpty(d.rewardsTag);
        if (rewardsTag != null)
        {
            rewardsTag.gameObject.SetActive(tagged);
            if (tagged)
            {
                rewardsTagText.text = d.rewardsTag;
                rewardsTag.sizeDelta = new Vector2(rewardsTagText.GetPreferredValues(d.rewardsTag).x + 24f, rewardsTag.sizeDelta.y);
            }
            rewardsLabel.rectTransform.sizeDelta = new Vector2(500f - (tagged ? rewardsTag.sizeDelta.x + 12f : 0f), rewardsLabel.rectTransform.sizeDelta.y);
        }
        // four chips are 116 wide, the icon left of the words; five or six share the row (500) and stack: a small icon
        // on top, the words under it (side by side there was no room for "2.4–4.8K": the chips ran out of the box)
        int count = d.rewards?.Count ?? 0;
        bool stack = count > 4;
        float w = stack ? (500f - (count - 1) * 12f) / count : 116f, ic = stack ? 24f : 42f;
        var ml = new Vector2(0f, 0.5f);
        for (int i = 0; i < tiles.Length; i++)
        {
            // minWidth too: the frame sprite's own minimum would otherwise widen the chips
            if (tiles[i].GetComponent<LayoutElement>() is LayoutElement le) le.preferredWidth = le.minWidth = w;
            var icon = tiles[i].icon.rectTransform;
            Place(icon, stack ? new Vector2(0.5f, 1f) : ml, stack ? new Vector2(0f, -3f) : new Vector2(8f, 0f), new Vector2(ic, ic));
            // the chip is 64 tall: stacked, the icon fills its top 28, the amount and the line under it share the rest
            foreach (var (txt, h) in new[] { (tiles[i].amount, stack ? 20f : 32f), (tiles[i].tagText, stack ? 14f : 18f) })
            {
                var rt = txt.rectTransform;
                Place(rt, stack ? new Vector2(0.5f, 0.5f) : ml, new Vector2(stack ? 0f : ic + 12f, rt.anchoredPosition.y), new Vector2(stack ? w - 8f : w - ic - 16f, h));
                txt.alignment = stack ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
            }
        }
        for (int i = 0; i < tiles.Length; i++)
        {
            bool on = d.rewards != null && i < d.rewards.Count;
            tiles[i].gameObject.SetActive(on);
            if (!on) continue;
            var r = d.rewards[i];
            tiles[i].icon.sprite = r.kind switch
            {
                RewardKind.Gems => gemIcon,
                RewardKind.XpScroll => xpIcon,
                RewardKind.HeroShards => shardIcon,
                RewardKind.Food => UiTheme.Instance.foodIcon,
                RewardKind.Wood => UiTheme.Instance.woodIcon,
                RewardKind.Stone => UiTheme.Instance.stoneIcon,
                _ => coinIcon,
            };
            tiles[i].amount.text = r.amount;
            bool sub = !string.IsNullOrEmpty(r.tag);
            tiles[i].tagChip.SetActive(sub);
            tiles[i].tagText.text = r.tag ?? "";
            var art = tiles[i].amount.rectTransform;   // with a line under it ("each", "20%") the amount sits higher
            art.anchoredPosition = new Vector2(art.anchoredPosition.x, stack ? (sub ? -6f : -12f) : sub ? 7f : 0f);
            var trt = tiles[i].tagText.rectTransform;   // stacked: the line at the chip's foot
            trt.anchoredPosition = new Vector2(trt.anchoredPosition.x, stack ? -24f : -16f);
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        action.gameObject.SetActive(d.action != null);
        if (d.action != null) actionLabel.text = d.actionLabel;
        Wire(action, d.action);
        scout.gameObject.SetActive(d.scout != null || d.scoutBusy != null);
        bool busy = d.scoutBusy != null;
        scoutImage.color = busy ? new Color(0.62f, 0.62f, 0.62f) : Color.white;
        string busyText = d.scoutBusy;
        Wire(scout, busy ? () => say?.Invoke(busyText) : d.scout);

        shareTitle.text = $"Share {d.coords} to";
        Wire(shareGlobal, () => { sharePanel.SetActive(false); d.shareGlobal?.Invoke(); });
        shareAlliance.interactable = d.shareAlliance != null;
        Wire(shareAlliance, () => { sharePanel.SetActive(false); d.shareAlliance?.Invoke(); });
    }

    /// <summary>The strip over the buttons.</summary>
    public void SetRaids(int left, int perDay, string text)
    {
        note.text = text;
        raidsRow.SetActive(perDay > 0);
        note.rectTransform.offsetMax = new Vector2(note.rectTransform.offsetMax.x, perDay > 0 ? -36f : -6f);
        raids.text = $"{left} of {perDay}";
        for (int i = 0; i < pips.Length; i++)
        {
            pips[i].gameObject.SetActive(i < perDay && perDay <= pips.Length);
            pips[i].color = i < perDay - left ? UsedPip : LeftPip;   // used up from the left
        }
    }
    static readonly Color LeftPip = new Color(0.88f, 0.57f, 0.16f), UsedPip = new Color(0.85f, 0.69f, 0.44f, 0.45f);

    /// <summary>Only the HP line and the Scout state, so an open card can tick.</summary>
    public void SetLive(float hp, string hpLine, string scoutBusy, Action scoutAction)
    {
        if (hpRoot.activeSelf) { hpBar.Value = Mathf.Clamp01(hp); hpText.text = hpLine; }
        bool busy = scoutBusy != null;
        scoutImage.color = busy ? new Color(0.62f, 0.62f, 0.62f) : Color.white;
        Wire(scout, busy ? () => say?.Invoke(scoutBusy) : scoutAction);
    }

    static void Wire(Button b, Action a)
    {
        if (b == null) return;
        b.onClick.RemoveAllListeners();
        if (a != null) b.onClick.AddListener(() => a());
    }
}
