using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A hero's level and stars over its face (Lineup cells and roster cards): only the earned stars show.</summary>
public class FaceRankView : MonoBehaviour
{
    public TMP_Text level;
    public Image[] stars;

    bool laid;

    /// <summary>Two lines: the stars centred just above the dark strip, the level centred in it. Side by side they ran into
    /// each other on the small roster cards (user).</summary>
    void Lay()
    {
        laid = true;
        if (stars.Length == 0 || stars[0] == null) return;
        var row = (RectTransform)stars[0].transform.parent;
        row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
        row.pivot = new Vector2(0.5f, 0f);
        row.anchoredPosition = new Vector2(0f, 1f);
        if (row.TryGetComponent<HorizontalLayoutGroup>(out var h)) { h.childAlignment = TextAnchor.MiddleCenter; h.spacing = -6f; }
        foreach (var s in stars) ((RectTransform)s.transform).sizeDelta = new Vector2(20f, 20f);
        var lr = level.rectTransform;
        lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.pivot = new Vector2(0.5f, 0.5f);
        lr.offsetMin = new Vector2(4f, 0f); lr.offsetMax = new Vector2(-4f, 0f);
        level.alignment = TextAlignmentOptions.Center;
        level.enableAutoSizing = true;
        level.fontSizeMin = 14;
        level.fontSizeMax = 22;
    }

    public void Show(HeroDefinition hero)
    {
        gameObject.SetActive(hero != null);
        if (hero == null) return;
        if (!laid) Lay();
        var prog = PlayerHeroes.Current.Hero(hero.name);
        level.text = $"Lv.{prog.level}";
        for (int i = 0; i < stars.Length; i++) stars[i].gameObject.SetActive(i <= (int)prog.rarity);
    }
}
