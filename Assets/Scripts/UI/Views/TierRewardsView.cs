using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Rewards by rank (Design board "ArenaRewards"): one row per rank tier with its chest and what it holds; the
/// player's tier is highlighted. Used by the Arena weekly chest and the Ranked season ladder. Open with TierRewards.Show.
/// </summary>
public class TierRewardsView : MonoBehaviour
{
    public Button close;
    public TMP_Text title, note, footer;
    public RectTransform rows;
    public TierRowView rowTemplate;
    [Tooltip("Common, Rare, Epic, Divine.")] public Sprite[] chests;
    public Color rowColor = Color.white, mineColor = Color.white, rankColor = Color.white;
    [Tooltip("Reward tiles are shown at this size inside a row.")] public float tileSize = 84f;

    readonly List<TierRowView> made = new List<TierRowView>();

    void Awake() => close.onClick.AddListener(() => gameObject.SetActive(false));

    public void Show(string heading, string top, string bottom, IList<TierRewards.Tier> tiers, int mine, string youLabel)
    {
        title.text = heading;
        note.text = top;
        footer.text = bottom;
        rowTemplate.gameObject.SetActive(false);
        while (made.Count < tiers.Count) made.Add(Instantiate(rowTemplate, rows, false));
        for (int i = 0; i < made.Count; i++)
        {
            var row = made[i];
            row.gameObject.SetActive(i < tiers.Count);
            if (i >= tiers.Count) continue;
            var t = tiers[i];
            bool me = i == mine;
            row.background.color = me ? mineColor : rowColor;
            row.rank.text = t.rank;
            row.you.gameObject.SetActive(me);
            row.you.text = youLabel;
            row.chest.sprite = chests[Mathf.Clamp(t.chest, 0, chests.Length - 1)];
            row.chest.color = t.dim ? new Color(0.8f, 0.8f, 0.8f) : Color.white;
            row.chest.rectTransform.localScale = Vector3.one * (t.dim ? 0.85f : 1f);
            foreach (Transform c in row.items) Destroy(c.gameObject);
            foreach (var item in t.items)
            {
                var slot = new GameObject("Slot", typeof(RectTransform), typeof(LayoutElement));
                slot.transform.SetParent(row.items, false);
                var le = slot.GetComponent<LayoutElement>();
                le.preferredWidth = le.preferredHeight = tileSize;
                var tile = Instantiate(UiScreens.Instance.rewardTile, slot.transform, false);
                var rt = (RectTransform)tile.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.localScale = Vector3.one * (tileSize / Mathf.Max(1f, rt.rect.width));
                tile.Show(item);
            }
        }
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }
}
