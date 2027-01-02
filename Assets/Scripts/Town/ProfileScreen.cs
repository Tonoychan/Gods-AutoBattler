using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Opened from the Town HUD's avatar. Three tabs:
///   Profile: the player's face, name (Change Name costs coins, see <see cref="PlayerNamePrompt.RenameCost"/>), power,
///   a few stats, and a grid of every hero's face to pick from (owned ones; the rest dimmed with a lock).
///   Battles: the last fights with their replay and log (<see cref="BattlesPage"/>).
///   Settings: sound effects volume, music volume (for later), button sounds on/off, and the version + player id.
/// Layout: the Profile and AvatarTile prefabs (built by HyperCasualKit.MakeProfile); this class fills them in.
/// </summary>
public class ProfileScreen
{
    readonly ProfileView v;
    readonly List<(HeroDefinition hero, AvatarTileView tile)> tiles = new List<(HeroDefinition, AvatarTileView)>();
    readonly BattlesPage battles;
    int tab;

    public bool IsOpen => v.gameObject.activeSelf;

    public ProfileScreen(UiKit ui, RectTransform canvasRoot, Action openRename, Action openCiv = null)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.profile, canvasRoot, false);
        v.name = "ProfileScreen";
        UiKit.Stretch((RectTransform)v.transform);
        if (v.dim != null) v.dim.onClick.AddListener(Close);
        v.close.onClick.AddListener(Close);
        v.rename.onClick.AddListener(() => openRename?.Invoke());
        if (v.civChange != null) v.civChange.onClick.AddListener(() => openCiv?.Invoke());
        for (int i = 0; i < v.tabs.Length; i++)
        {
            int index = i;
            v.tabs[i].onClick.AddListener(() => ShowTab(index));
        }

        battles = new BattlesPage(v.battles);
        foreach (var h in GameCatalog.Instance.heroes)
        {
            if (h == null) continue;
            var hero = h;
            var tile = UnityEngine.Object.Instantiate(UiScreens.Instance.avatarTile, v.grid, false);
            tile.name = h.name;
            tile.button.onClick.AddListener(() => Pick(hero));
            tiles.Add((h, tile));
        }

        // settings: apply as they move; a tick at the new volume so you hear it
        v.sfxSlider.onValueChanged.AddListener(x =>
        {
            GameSettings.SfxVolume = x;
            v.sfxValue.text = Percent(x);
            var lib = BattleFxLibrary.Instance;
            if (lib != null) BattleSfx.Play(lib.uiClick, 1f, 0f);
        });
        v.musicSlider.onValueChanged.AddListener(x => { GameSettings.MusicVolume = x; v.musicValue.text = Percent(x); });
        v.buttonSounds.Changed += on => GameSettings.ButtonSounds = on;
        if (v.shareUsage != null) v.shareUsage.Changed += on => Tracking.Consent = on ? Tracking.ConsentState.Allowed : Tracking.ConsentState.Declined;
        if (v.notifications != null) v.notifications.Changed += on => PhoneNotifications.On = on;
        if (v.language != null)
        {
            Loc.Changed += RefreshLanguage;   // RefreshLanguage ignores a destroyed view
            v.language.onClick.AddListener(() => v.languagePicker.SetActive(true));
            v.languageClose.onClick.AddListener(() => v.languagePicker.SetActive(false));
            for (int i = 0; i < v.languageOptions.Length && i < Loc.Languages.Length; i++)
            {
                string code = Loc.Languages[i].code;
                v.languageOptions[i].onClick.AddListener(() => { v.languagePicker.SetActive(false); Loc.SetLanguage(code); });
            }
        }
        v.gameObject.SetActive(false);
        if (BattlesPage.Reopen != 0) { Open(); ShowTab(1); }   // back from watching a replay
    }

    static string Percent(float x) => Mathf.RoundToInt(x * 100f) + "%";

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        ShowTab(0);
        v.scroll.verticalNormalizedPosition = 1f;
    }

    public void Close() => v.gameObject.SetActive(false);

    void ShowTab(int index)
    {
        tab = index;
        for (int i = 0; i < v.tabs.Length; i++)
        {
            bool on = i == tab;
            v.tabImages[i].sprite = on ? v.chipOn : v.chipOff;
            v.tabLabels[i].color = on ? new Color(0.23f, 0.16f, 0.12f) : new Color(0.91f, 0.84f, 0.73f);
        }
        v.profilePage.SetActive(tab == 0);
        v.battles.gameObject.SetActive(tab == 1);
        v.settingsPage.SetActive(tab == 2);
        if (tab == 0) Refresh();
        else if (tab == 1) battles.Show();
        else ShowSettings();
    }

    void ShowSettings()
    {
        // set without notifying, so opening the tab doesn't play the tick or rewrite the save
        v.sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
        v.musicSlider.SetValueWithoutNotify(GameSettings.MusicVolume);
        v.sfxValue.text = Percent(GameSettings.SfxVolume);
        v.musicValue.text = Percent(GameSettings.MusicVolume);
        v.buttonSounds.SetInstant(GameSettings.ButtonSounds);
        if (v.shareUsage != null) v.shareUsage.SetInstant(Tracking.Consent == Tracking.ConsentState.Allowed);
        if (v.notifications != null) v.notifications.SetInstant(PhoneNotifications.On);
        RefreshLanguage();
        var bp = LiveGameData.LoadedFromServer
            ? $"  ·  Blueprint {LiveGameData.Workspace} rev{LiveGameData.BlueprintVersion}"
            : "";
        string account = Account.SignedIn ? $"Guest account {Account.PlayerId}" : $"Player ID {GameSettings.PlayerId} (offline)";
        string stage = GameEnvironment.Stage == GameStage.Production ? "" : $" ({GameEnvironment.Stage})";
        string kingdom = string.IsNullOrEmpty(World.Online?.Shard.kingdom) ? "" : World.Online.Shard.kingdom + "  ·  ";
        v.info.text = $"{kingdom}Version {Application.version}{stage}  ·  {account}{bp}";
    }

    public void Refresh()
    {
        if (!IsOpen || tab != 0) return;
        var inv = PlayerInventory.Current;
        var current = PlayerAvatar.Current();
        var n = PlayerProfile.Name;
        v.avatar.Show(current, true, n.Length > 0 ? n.Substring(0, 1).ToUpper() : "?");
        v.avatar.SetPicked(true);
        v.avatar.SetOrnate(AvatarFrames.Worn);
        v.playerName.text = n;
        v.power.text = PlayerPower.Total().ToString("N0");
        if (v.xpBar != null)
        {
            var (into, need) = PlayerXp.Progress;
            v.level.text = PlayerXp.Level.ToString();
            v.xpText.text = $"{into:N0} / {need:N0} XP";
            v.xpBar.Value = need > 0 ? (float)into / need : 0f;   // snaps on open; slides if XP arrives while open
        }

        bool named = PlayerNamePrompt.HasName;
        v.renameLabel.text = named ? "Change name" : "Set name";
        v.renameCostRow.SetActive(false);   // the name prompt that opens next shows the price

        int owned = 0;
        foreach (var (hero, tile) in tiles)
        {
            bool own = inv.OwnsHero(hero.name);
            if (own) owned++;
            bool picked = current == hero;
            tile.avatar.Show(hero, own);
            tile.avatar.SetPicked(picked);
            tile.heroName.text = own ? hero.displayName : "Locked";
            tile.heroName.color = picked ? new Color(0.6f, 0.35f, 0.07f) : own ? new Color(0.23f, 0.16f, 0.12f) : new Color(0.42f, 0.32f, 0.25f, 0.7f);
        }
        v.count.text = owned == 0 ? "Summon heroes to unlock their faces" : $"{owned} of {tiles.Count} faces unlocked · tap one to use it";

        v.statHeroes.text = $"{owned} / {tiles.Count}";
        int cleared = PlayerProgress.HighestCleared + 1;
        v.statCampaign.text = cleared <= 0 ? "Not started" : $"{cleared} level{(cleared == 1 ? "" : "s")} cleared";
        var mine = Alliance.Service != null ? Alliance.Service.Mine : null;
        v.statAlliance.text = mine != null ? $"[{mine.tag}] {mine.name}" : "None yet";
        if (v.statCiv != null)
        {
            var s = CivClient.Current;
            var civ = CivClient.Mine;
            v.statCiv.text = civ != null ? $"<color=#{civ.color}>{civ.name}</color>" : s != null ? "Not chosen" : "-";
            bool can = s != null && (CivClient.NeedsChoice || s.canChange);
            v.civChange.gameObject.SetActive(can);
            if (can) v.civChangeLabel.text = CivClient.NeedsChoice ? "Choose" : s.changeGems > 0 ? $"{s.changeGems} gems" : "Change";
        }
    }

    void Pick(HeroDefinition hero)
    {
        if (!PlayerInventory.Current.OwnsHero(hero.name)) return;   // locked
        PlayerAvatar.Set(hero.name);
        Refresh();
    }

    /// <summary>The Language button shows the chosen language; its own option can't be picked again.</summary>
    void RefreshLanguage()
    {
        if (v.language == null) return;
        v.languageLabel.text = Loc.CurrentName;
        for (int i = 0; i < v.languageOptions.Length && i < Loc.Languages.Length; i++)
            v.languageOptions[i].interactable = Loc.Languages[i].code != Loc.Current;
    }
}
