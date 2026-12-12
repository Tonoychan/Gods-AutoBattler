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

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        openedAt = Time.unscaledTime;
        StopAllCoroutines();
        StartCoroutine(Appear(made));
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
