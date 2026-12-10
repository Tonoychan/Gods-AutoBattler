using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Opened from the Town HUD's avatar: the player's name (CHANGE NAME costs coins, see
/// <see cref="PlayerNamePrompt.RenameCost"/>), power, and a grid of every hero's avatar to pick from. Owned
/// heroes can be picked; the rest are shown dimmed with a lock.
/// Layout: the Profile and AvatarTile prefabs (Assets/UI/Prefabs); this class fills them in.
/// </summary>
public class ProfileScreen
{
    readonly ProfileView v;
    readonly List<(HeroDefinition hero, AvatarTileView tile)> tiles = new List<(HeroDefinition, AvatarTileView)>();

    public bool IsOpen => v.gameObject.activeSelf;

    public ProfileScreen(UiKit ui, RectTransform canvasRoot, Action openRename)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.profile, canvasRoot, false);
        v.name = "ProfileScreen";
        UiKit.Stretch((RectTransform)v.transform);
        v.dim.onClick.AddListener(Close);
        v.close.onClick.AddListener(Close);
        v.rename.onClick.AddListener(() => openRename?.Invoke());

        foreach (var h in GameCatalog.Instance.heroes)
        {
            if (h == null) continue;
            var hero = h;
            var tile = UnityEngine.Object.Instantiate(UiScreens.Instance.avatarTile, v.grid, false);
            tile.name = h.name;
            tile.button.onClick.AddListener(() => Pick(hero));
            tiles.Add((h, tile));
        }
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Refresh();
        v.scroll.verticalNormalizedPosition = 1f;
    }

    public void Close() => v.gameObject.SetActive(false);

    public void Refresh()
    {
        if (!IsOpen) return;
        var inv = PlayerInventory.Current;
        var current = PlayerAvatar.Current();
        var n = PlayerProfile.Name;
        v.avatar.Show(current, true, n.Length > 0 ? n.Substring(0, 1).ToUpper() : "?");
        v.avatar.SetPicked(true);
        v.playerName.text = n;
        v.power.text = PlayerPower.Total().ToString("N0");
        v.renameLabel.text = PlayerNamePrompt.HasName ? $"CHANGE NAME  ·  {PlayerNamePrompt.RenameCost:N0} coins" : "SET NAME  ·  free";

        int owned = 0;
        foreach (var (hero, tile) in tiles)
        {
            bool own = inv.OwnsHero(hero.name);
            if (own) owned++;
            bool picked = current == hero;
            tile.avatar.Show(hero, own);
            tile.avatar.SetPicked(picked);
            tile.heroName.text = own ? hero.displayName : "Not owned";
            tile.heroName.color = picked ? HyperColors.Title : own ? Color.white : HyperColors.Muted;
        }
        v.count.text = owned == 0 ? "Summon heroes to unlock their faces" : $"{owned} of {tiles.Count} faces unlocked  ·  tap one to use it";
    }

    void Pick(HeroDefinition hero)
    {
        if (!PlayerInventory.Current.OwnsHero(hero.name)) return;   // locked
        PlayerAvatar.Set(hero.name);
        Refresh();
    }
}
