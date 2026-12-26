using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Rewards Obtained" (Design board "Rewards"): dim backdrop with turning light rays, a red ribbon title, a big card
/// for a new hero (if any), a row of reward tiles, and "Tap anywhere to continue". Open it with RewardsPopup.Show.
/// Built by Tools > UI > Parchment > Rebuild Rewards Popup.
/// </summary>
public class RewardsPopupView : MonoBehaviour
{
    public Button tapToClose;
    public RectTransform rays, window;
    public TMP_Text title, hint;

    [Header("Featured hero card")]
    public GameObject heroCard;
    public Image heroPicture;
    public TMP_Text heroName;
    public GameObject newBadge;
    public Image[] stars;
    public Sprite starOn, starOff;

    [Header("Tiles")]
    public RectTransform tiles;
    public RewardTileView tilePrefab;
    [Tooltip("Tile row height (anchored Y) with and without the hero card above it.")]
    public float tileYWithHero = -150f, tileYAlone = 40f;

    public float raySpeed = 12f;
    Action closed;
    float openedAt;

    public void Show(IList<RewardItem> items, string heading, Action onClosed)
    {
        closed = onClosed;
        title.text = string.IsNullOrEmpty(heading) ? "Rewards Obtained" : heading;
        tapToClose.onClick.RemoveAllListeners();
        tapToClose.onClick.AddListener(Close);

        // the first new hero gets the big card; everything else is a tile
        RewardItem featured = null;
        foreach (var r in items) if (r.kind == RewardKind.Hero && r.hero != null) { featured = r; break; }
        heroCard.SetActive(featured != null);
        if (featured != null) ShowHero(featured);

        foreach (Transform c in tiles) Destroy(c.gameObject);
        var made = new List<RewardTileView>();
        foreach (var r in items)
        {
            if (r == featured) continue;
            var t = Instantiate(tilePrefab, tiles, false);
            t.Show(r);
            made.Add(t);
        }
        // no hero card: the tiles move up into its place
        tiles.anchoredPosition = new Vector2(tiles.anchoredPosition.x, featured != null ? tileYWithHero : tileYAlone);
        Rows(made, featured != null);

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        openedAt = Time.unscaledTime;
        StopAllCoroutines();
        StartCoroutine(Appear(made));
    }

    [Tooltip("How tall the tiles may grow (canvas units), with and without the hero card: more rows shrink them to fit.")]
    public float tileRoomWithHero = 330f, tileRoomAlone = 620f;
    const float RowGap = 18f;

    /// <summary>More tiles than fit in a row: rows of the same length, placed by hand (the row's layout is off then), scaled down
    /// when they would be taller than the room (a Claim all of many letters ran off the screen, user).</summary>
    void Rows(List<RewardTileView> made, bool withHero)
    {
        var row = tiles.GetComponent<HorizontalLayoutGroup>();
        var size = ((RectTransform)tilePrefab.transform).rect.size;
        float gap = row != null ? row.spacing : 26f;
        int count = made.Count, fit = Mathf.Max(1, Mathf.FloorToInt((tiles.rect.width + gap) / (size.x + gap)));
        int rows = Mathf.CeilToInt(count / (float)fit);
        tiles.localScale = Vector3.one;
        if (row != null) row.enabled = rows <= 1;
        if (rows <= 1) return;
        int cols = Mathf.CeilToInt(count / (float)rows);   // even rows: 12 make two of 6, not 9 and 3
        for (int i = 0; i < count; i++)
        {
            int r = i / cols, c = i % cols, inRow = Mathf.Min(cols, count - r * cols);
            var rt = (RectTransform)made[i].transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2((c - (inRow - 1) / 2f) * (size.x + gap), ((rows - 1) / 2f - r) * (size.y + RowGap));
        }
        float tall = rows * size.y + (rows - 1) * RowGap, room = withHero ? tileRoomWithHero : tileRoomAlone;
        float scale = Mathf.Min(1f, room / tall);
        tiles.localScale = Vector3.one * scale;
        // under the hero card the first row stays where one row would be and the others go below it (they covered its stars)
        // (the rows' top edge where one row's top edge was: the row's middle, plus half a tile, less the scaled rows' half height)
        if (withHero) tiles.anchoredPosition += new Vector2(0f, size.y / 2f - ((rows - 1) / 2f * (size.y + RowGap) + size.y / 2f) * scale);
    }

    void ShowHero(RewardItem r)
    {
        heroPicture.sprite = HeroMenuArt.Portrait(r.hero);
        heroPicture.preserveAspect = true;
        heroName.text = r.hero.displayName;
        int lit = (int)PlayerHeroes.Current.RarityOf(r.hero.name) + 1;
        for (int i = 0; i < stars.Length; i++) stars[i].sprite = i < lit ? starOn : starOff;
        if (newBadge != null) newBadge.SetActive(true);
    }

    IEnumerator Appear(List<RewardTileView> made)
    {
        hint.alpha = 0f;
        foreach (var t in made) t.transform.localScale = Vector3.zero;
        if (heroCard.activeSelf) heroCard.transform.localScale = Vector3.zero;   // hidden until its own pop, or it blinks
        yield return Pop(window, 0.22f);
        if (heroCard.activeSelf) yield return Pop((RectTransform)heroCard.transform, 0.25f);
        foreach (var t in made) { StartCoroutine(Pop((RectTransform)t.transform, 0.18f)); yield return new WaitForSecondsRealtime(0.07f); }
        for (float a = 0f; a < 1f; a += Time.unscaledDeltaTime * 3f) { hint.alpha = a; yield return null; }
        hint.alpha = 1f;
    }

    /// <summary>Grows from nothing with a small overshoot.</summary>
    static IEnumerator Pop(RectTransform rt, float seconds)
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / seconds)
        {
            float s = 1f + 1.7f * Mathf.Pow(t - 1f, 3f) + 0.7f * Mathf.Pow(t - 1f, 2f);   // ease-out back
            rt.localScale = Vector3.one * s;
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    void Update()
    {
        if (rays != null) rays.Rotate(0f, 0f, -raySpeed * Time.unscaledDeltaTime);
    }

    void Close()
    {
        if (Time.unscaledTime - openedAt < 0.4f) return;   // the tap that opened it doesn't close it at once
        var cb = closed;
        closed = null;
        Destroy(gameObject);
        cb?.Invoke();
    }
}
