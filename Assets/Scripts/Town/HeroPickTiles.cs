using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A grid of owned-hero tiles (the Heroes roster's HeroTile prefab) to pick from: Gurukul and Tirtha Hall.</summary>
public class HeroPickTiles
{
    readonly RectTransform grid;
    readonly Action<string, HeroTileView> onPick;
    readonly List<(HeroTileView tile, string hero)> tiles = new List<(HeroTileView, string)>();

    public HeroPickTiles(RectTransform grid, Action<string, HeroTileView> onPick) { this.grid = grid; this.onPick = onPick; }

    /// <summary>Owned heroes, best rarity then level first.</summary>
    public static List<HeroDefinition> Owned() => PlayerInventory.Current.OwnedHeroes(GameCatalog.Instance)
        .OrderByDescending(h => (int)PlayerHeroes.Current.RarityOf(h.name)).ThenByDescending(h => PlayerHeroes.Current.Level(h.name)).ToList();

    /// <summary>Shows the heroes: <paramref name="tag"/> gives a hero's greyed-out tag ("TRAINING"...) or null when it
    /// can be picked; <paramref name="ring"/> marks the picked ones.</summary>
    public void Show(List<HeroDefinition> list, Func<string, string> tag, Func<string, bool> ring)
    {
        Build(list);
        var teams = HeroDuties.Teams();
        foreach (var (t, id) in tiles)
        {
            ShowTeams(t, teams.TryGetValue(id, out var inTeams) ? inTeams : null);
            string why = tag(id);
            t.face.color = why == null || ring(id) ? Color.white : new Color(1f, 1f, 1f, 0.4f);   // picked ones stay bright
            t.lockedTag.SetActive(why != null);
            if (why != null) t.lockedText.text = why;
            if (t.level != null) t.level.text = $"Lv.{PlayerHeroes.Current.Level(id)}";
            Ring(t, ring(id));
        }
    }

    void Build(List<HeroDefinition> list)
    {
        if (tiles.Count == list.Count && tiles.Select(t => t.hero).SequenceEqual(list.Select(h => h.name))) return;
        foreach (var (t, _) in tiles) UnityEngine.Object.Destroy(t.gameObject);
        tiles.Clear();
        var hv = UiScreens.Instance.heroes;
        foreach (var h in list)
        {
            var t = UnityEngine.Object.Instantiate(UiScreens.Instance.heroTile, grid, false);
            t.name = h.name;
            string id = h.name;
            t.button.onClick.AddListener(() => onPick(id, t));
            int r = (int)PlayerHeroes.Current.RarityOf(id);
            if (t.frame != null && hv != null && hv.rarityFrames != null && r < hv.rarityFrames.Length) t.frame.sprite = hv.rarityFrames[r];
            t.face.sprite = HeroMenuArt.Portrait(h);
            if (t.backdrop != null) t.backdrop.gameObject.SetActive(false);
            t.heroName.text = LiveGameData.DisplayName(h);
            if (t.stars != null && hv != null)
                for (int i = 0; i < t.stars.Length; i++) t.stars[i].sprite = i <= r ? hv.star : hv.starOff;
            if (t.upBadge != null) t.upBadge.SetActive(false);
            if (t.dot != null) t.dot.SetActive(false);
            tiles.Add((t, id));
        }
    }

    /// <summary>The corner badge names the teams the hero is in, one a line; it can still be picked.</summary>
    static void ShowTeams(HeroTileView t, string teams)
    {
        t.inTeam.SetActive(teams != null);
        if (teams == null) return;
        var text = t.inTeam.GetComponentInChildren<TMP_Text>(true);
        text.text = teams;
        ((RectTransform)t.inTeam.transform).sizeDelta = text.GetPreferredValues(teams) + new Vector2(28f, 12f);
    }

    /// <summary>The picked tile's orange ring (the HeroTile prefab has no selection of its own).</summary>
    static void Ring(HeroTileView t, bool on)
    {
        if (t.selection != null) { t.selection.SetActive(on); return; }
        var o = t.frame.GetComponent<Outline>();
        if (o == null) o = t.frame.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0.88f, 0.54f, 0.07f);
        o.effectDistance = new Vector2(7f, -7f);
        o.enabled = on;
    }

    /// <summary>A hero's rarity card and portrait in a HeroBox (frame + face).</summary>
    public static void ShowHero(Image frame, Image face, string id)
    {
        var def = GameCatalog.Instance.Hero(id);
        var frames = UiScreens.Instance.heroes != null ? UiScreens.Instance.heroes.rarityFrames : null;
        int r = (int)PlayerHeroes.Current.RarityOf(id);
        frame.sprite = frames != null && r < frames.Length ? frames[r] : null;
        face.sprite = def != null ? HeroMenuArt.Portrait(def) : null;
        face.enabled = face.sprite != null;
    }
}
