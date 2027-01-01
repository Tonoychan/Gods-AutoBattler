using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Row of buff/debuff badges next to the hero's name, one per active effect, in the order they were
/// applied. Each badge shows the effect's icon (or its short label on its color) and the rounds left.
/// </summary>
public class StatusEffectBar : MonoBehaviour
{
    [SerializeField] HeroStatusEffects effects;
    [Tooltip("The badges line up to the right of this text.")]
    [SerializeField] TMP_Text nameText;

    [Header("Badge look")]
    [SerializeField] Sprite badgeSprite;
    [SerializeField] TMP_FontAsset font;
    [SerializeField] Material fontMaterial;
    [SerializeField] float badgeSize = 32f;
    [SerializeField] float spacing = 3f;
    [SerializeField] float gapAfterName = 5f;
    [SerializeField] float labelSize = 12f;
    [SerializeField] float roundsSize = 18f;
    [SerializeField] Color buffOutline = new Color(0.35f, 1f, 0.45f);
    [SerializeField] Color debuffOutline = new Color(1f, 0.3f, 0.3f);
    [Tooltip("On: the badges are centred on this object (e.g. above the health bar) instead of following the name.")]
    [SerializeField] bool centred;
    [Tooltip("On: the badges run to the right from where this object is placed (e.g. beside the health bar).")]
    [SerializeField] bool fixedPlace;

    class Badge
    {
        public RectTransform root;
        public Image frame, fill, icon;
        public TMP_Text label, rounds, stacks;
    }

    readonly List<Badge> badges = new List<Badge>();
    RectTransform rect;

    void Awake()
    {
        rect = (RectTransform)transform;
        if (effects == null) effects = GetComponentInParent<HeroStatusEffects>();
    }

    void OnEnable()
    {
        if (effects != null) effects.Changed += Refresh;
        Refresh();
    }

    void OnDisable()
    {
        if (effects != null) effects.Changed -= Refresh;
    }

    public void Refresh()
    {
        if (rect == null) rect = (RectTransform)transform;
        var list = effects != null ? effects.Active : null;
        int n = list != null ? list.Count : 0;

        while (badges.Count < n) badges.Add(CreateBadge());
        for (int i = 0; i < badges.Count; i++)
        {
            bool on = i < n;
            badges[i].root.gameObject.SetActive(on);
            if (on) Fill(badges[i], list[i], i);
        }
        Place();
    }

    // Sits right after the name, vertically centered on it.
    void Place()
    {
        if (fixedPlace) { rect.pivot = new Vector2(0f, 0.5f); return; }
        if (centred)
        {
            // centre the active badges on this object's anchor point
            int n = 0;
            foreach (var b in badges) if (b.root.gameObject.activeSelf) n++;
            float width = n * badgeSize + Mathf.Max(0, n - 1) * spacing;
            rect.pivot = new Vector2(0f, 0.5f);
            var p = rect.anchoredPosition;
            rect.anchoredPosition = new Vector2(-width * 0.5f, p.y);
            return;
        }
        if (nameText == null) return;
        var nameRect = nameText.rectTransform;
        float half = Mathf.Min(nameText.preferredWidth, nameRect.rect.width) * 0.5f;
        Vector3 local = rect.parent.InverseTransformPoint(nameRect.TransformPoint(nameRect.rect.center));
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(local.x + half + gapAfterName, local.y);
    }

    void Fill(Badge b, StatusEffectInstance e, int index)
    {
        var def = e.Definition;
        var icon = e.Source != null && e.Source.icon != null ? e.Source.icon : def.icon;   // the skill's icon: players know their skills
        b.root.anchoredPosition = new Vector2(index * (badgeSize + spacing), 0f);
        b.frame.color = def.kind == EffectKind.Buff ? buffOutline : debuffOutline;
        b.fill.color = icon != null ? new Color(0.1f, 0.1f, 0.12f, 0.9f) : def.color;
        b.icon.sprite = icon;
        b.icon.enabled = icon != null;
        b.label.text = icon != null ? "" : def.shortLabel;
        b.rounds.text = e.Permanent ? "" : e.RoundsLeft.ToString();
        b.stacks.text = e.Stacks > 1 ? "x" + e.Stacks : "";
    }

    Badge CreateBadge()
    {
        var b = new Badge();
        b.root = NewRect("Badge", rect, badgeSize, badgeSize);
        b.root.anchorMin = b.root.anchorMax = new Vector2(0f, 0.5f);
        b.root.pivot = new Vector2(0f, 0.5f);

        b.frame = b.root.gameObject.AddComponent<Image>();
        b.frame.sprite = badgeSprite;
        b.frame.type = Image.Type.Sliced;
        b.frame.raycastTarget = false;

        var fillRt = NewRect("Fill", b.root, 0, 0, stretch: true, inset: 2f);
        b.fill = fillRt.gameObject.AddComponent<Image>();
        b.fill.sprite = badgeSprite;
        b.fill.type = Image.Type.Sliced;
        b.fill.raycastTarget = false;

        var iconRt = NewRect("Icon", b.root, 0, 0, stretch: true, inset: 3f);
        b.icon = iconRt.gameObject.AddComponent<Image>();
        b.icon.preserveAspect = true;
        b.icon.raycastTarget = false;

        b.label = NewText("Label", b.root, labelSize, TextAlignmentOptions.Center, stretch: true);
        b.label.fontStyle = FontStyles.Bold;

        b.rounds = NewText("Rounds", b.root, roundsSize, TextAlignmentOptions.BottomRight, stretch: true);
        b.rounds.fontStyle = FontStyles.Bold;
        b.rounds.rectTransform.offsetMin = new Vector2(0f, -2f);   // inside the badge's bottom-right corner
        b.rounds.rectTransform.offsetMax = new Vector2(-1f, 0f);

        b.stacks = NewText("Stacks", b.root, roundsSize * 0.8f, TextAlignmentOptions.TopLeft, stretch: true);
        b.stacks.fontStyle = FontStyles.Bold;
        b.stacks.color = new Color(1f, 0.95f, 0.6f);
        b.stacks.rectTransform.offsetMin = new Vector2(-5f, 0f);
        b.stacks.rectTransform.offsetMax = new Vector2(0f, 6f);
        return b;
    }

    static RectTransform NewRect(string name, Transform parent, float w, float h, bool stretch = false, float inset = 0f)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        if (stretch)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }
        else rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    TMP_Text NewText(string name, Transform parent, float size, TextAlignmentOptions align, bool stretch)
    {
        var rt = NewRect(name, parent, 0, 0, stretch);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        if (fontMaterial != null) t.fontSharedMaterial = fontMaterial;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }
}
