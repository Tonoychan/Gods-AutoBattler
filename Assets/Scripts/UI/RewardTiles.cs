using System.Collections.Generic;
using UnityEngine;

/// <summary>A row of small reward tiles in a layout group: made once, refilled after.</summary>
public class RewardTiles
{
    readonly RectTransform parent;
    readonly RewardTileView prefab;
    readonly float size;
    readonly List<RewardTileView> tiles = new List<RewardTileView>();

    public RewardTiles(RectTransform parent, RewardTileView prefab, float size)
    {
        this.parent = parent;
        this.prefab = prefab;
        this.size = size;
    }

    public void Show(IList<RewardItem> items)
    {
        while (tiles.Count < items.Count)
        {
            var slot = new GameObject("Slot", typeof(RectTransform));
            slot.transform.SetParent(parent, false);
            ((RectTransform)slot.transform).sizeDelta = new Vector2(size, size);
            var t = Object.Instantiate(prefab, slot.transform, false);
            var rt = (RectTransform)t.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);   // its picture sits at the top, the name under it
            rt.anchoredPosition = Vector2.zero;
            rt.localScale = Vector3.one * (size / t.background.rectTransform.rect.width);
            if (t.label != null) t.label.gameObject.SetActive(false);
            tiles.Add(t);
        }
        for (int i = 0; i < tiles.Count; i++)
        {
            tiles[i].transform.parent.gameObject.SetActive(i < items.Count);
            if (i < items.Count) tiles[i].Show(items[i]);
        }
    }
}
