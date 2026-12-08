using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The Town scene, the game's hub: the HUD (profile, coins, settings, Store, FIGHT, and a dock for Heroes, Skills,
/// Backpack and Lineup). Tap the Summon Shrine to open the gacha. Keys: B opens the Backpack,
/// H / S the Heroes / Skills screens. Space x3 opens the hidden debug menu (cheats, Lineup, reset).
/// </summary>
public class TownController : MonoBehaviour
{
    [SerializeField] RectTransform canvasRoot;
    [SerializeField] TownBuilding summonShrine;
    [Tooltip("Allow the hidden debug menu (Space x3): +100 tokens, +5 heroes, reset collection.")]
    [SerializeField] bool debugTools = true;

    UiKit ui;
    GachaScreen gacha;
    BackpackScreen backpack;
    HeroesScreen heroes;
    SkillsScreen skills;
    CampaignScreen campaign;
    DebugMenu debugMenu;
    PlayerNamePrompt namePrompt;
    TownHud hud;
    TMP_Text toast;
    float toastUntil;

    void Start()
    {
        if (GameCatalog.Instance == null) { Debug.LogError("TownController: no GameCatalog in Resources."); return; }
        if (canvasRoot == null) canvasRoot = (RectTransform)FindFirstObjectByType<Canvas>().transform;
        ui = new UiKit(UiTheme.Instance);

        BuildHud();
        if (debugTools) BuildDebugMenu();

        var banner = GachaBanner.Standard;
        if (banner == null) Debug.LogError($"TownController: no gacha banner at Resources/{GachaBanner.DefaultPath}.");
        else gacha = new GachaScreen(ui, canvasRoot, this, banner);   // its debug "+" moved to the debug menu
        backpack = new BackpackScreen(ui, canvasRoot);
        heroes = new HeroesScreen(ui, canvasRoot);
        skills = new SkillsScreen(ui, canvasRoot);
        campaign = new CampaignScreen(ui, canvasRoot, Toast);

        // every building: a name tag, and what tapping it does (only the shrine has a screen so far)
        foreach (var b in FindObjectsByType<TownBuilding>(FindObjectsSortMode.None))
        {
            var building = b;
            if (building == summonShrine) building.onClick.AddListener(OpenGacha);
            else building.onClick.AddListener(() => Toast($"{building.displayName}: coming soon"));
            AddNameTag(building);
        }

        // back from a battle (or the Lineup) started on an area map: reopen that map
        if (CampaignScreen.ReopenArea >= 0)
        {
            campaign.OpenArea(CampaignScreen.ReopenArea);
            CampaignScreen.ReopenArea = -1;
        }

        // first launch: ask for the player's name (on top of everything)
        namePrompt = new PlayerNamePrompt(ui, canvasRoot, _ => hud?.Refresh());
        if (!PlayerNamePrompt.HasName) namePrompt.Open();
    }

    void OnDestroy()
    {
        gacha?.Dispose();
        backpack?.Dispose();
        heroes?.Dispose();
        skills?.Dispose();
        campaign?.Dispose();
        hud?.Dispose();
    }

    void Update()
    {
        if (namePrompt != null && namePrompt.IsOpen) return;   // typing the name: no shortcuts, no debug menu
        HandleKeys();          // before the debug menu, so an Esc that closes the menu doesn't also close the backpack
        debugMenu?.Tick();
        gacha?.Tick();
        backpack?.Tick();
        heroes?.Tick();
        skills?.Tick();
        if (toast != null && toast.text.Length > 0 && Time.unscaledTime > toastUntil) toast.text = "";
        PlaceNameTags();
    }

    // ================================================================ name tags

    readonly System.Collections.Generic.List<(TownBuilding building, RectTransform tag)> nameTags =
        new System.Collections.Generic.List<(TownBuilding, RectTransform)>();

    /// <summary>A small name plate at the front of each building's footprint.</summary>
    void AddNameTag(TownBuilding b)
    {
        var tag = UiKit.Make("Tag_" + b.id, canvasRoot);
        tag.SetSiblingIndex(0);   // behind the HUD and popups
        tag.pivot = new Vector2(0.5f, 0.5f);
        tag.sizeDelta = new Vector2(Mathf.Max(170f, b.displayName.Length * 15f + 40f), 40f);
        UiKit.Img(tag, ui.Panel, new Color(0.14f, 0.07f, 0.26f, 0.88f)).raycastTarget = false;
        var label = ui.Text(tag, b.displayName, 22, UiKit.Gold, TextAlignmentOptions.Center, true);
        UiKit.Stretch(label.rectTransform, 8, 2, 8, 4);
        label.raycastTarget = false;
        nameTags.Add((b, tag));
    }

    void PlaceNameTags()
    {
        var cam = Camera.main;
        if (cam == null || nameTags.Count == 0) return;
        float scale = canvasRoot.GetComponentInParent<Canvas>().scaleFactor;
        foreach (var (b, tag) in nameTags)
        {
            // at the front edge of the building (its collider follows the painted outline, not the image border)
            var col = b.GetComponent<Collider2D>();
            var world = new Vector3(b.transform.position.x, col != null ? col.bounds.min.y : b.transform.position.y, 0f);
            Vector2 screen = cam.WorldToScreenPoint(world);
            tag.anchorMin = tag.anchorMax = Vector2.zero;
            tag.anchoredPosition = screen / scale + new Vector2(0f, 6f);
        }
    }

    // ================================================================ layout

    /// <summary>The Glass Dock HUD (see <see cref="TownHud"/>) and a toast line for short messages.</summary>
    void BuildHud()
    {
        toast = ui.Text(canvasRoot, "", 28, new Color(1f, 0.85f, 0.55f), TextAlignmentOptions.Center, true);
        var trt = toast.rectTransform;
        trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
        trt.pivot = new Vector2(0.5f, 1f);
        trt.anchoredPosition = new Vector2(0f, -30f);
        trt.sizeDelta = new Vector2(1400f, 50f);
        toast.outlineWidth = 0.2f;
        toast.outlineColor = new Color(0.08f, 0.03f, 0.18f);
        toast.raycastTarget = false;


        hud = new TownHud(ui, canvasRoot, new TownHud.Actions
        {
            profile = () => namePrompt?.Open(TownHud.PlayerName),   // change your name
            settings = () => Toast("Settings: coming soon"),
            store = () => Toast("Store: coming soon"),
            fight = Fight,
            heroes = () => Toggle(heroes.IsOpen, heroes.Open),
            skills = () => Toggle(skills.IsOpen, skills.Open),
            backpack = () => Toggle(backpack.IsOpen, backpack.Open),
            lineup = () => SceneManager.LoadScene(GameScenes.Lineup),
        });
        toast.transform.SetAsLastSibling();   // messages show over the HUD
    }

    /// <summary>The cheats, in the hidden debug menu (Space x3).</summary>
    void BuildDebugMenu()
    {
        debugMenu = new DebugMenu(ui, canvasRoot);
        debugMenu.Add("+100 " + PlayerInventory.TokenName.ToUpper() + "S", ui.Green, () =>
        {
            PlayerInventory.Current.AddTokens(100);
            return $"+100 {PlayerInventory.TokenName}s (now {PlayerInventory.Current.tokens})";
        });
        debugMenu.Add("+1000 COINS", ui.Green, () =>
        {
            PlayerInventory.Current.AddCoins(1000);
            return $"+1000 coins (now {PlayerInventory.Current.coins:N0})";
        });
        debugMenu.Add("+5 RANDOM HEROES", ui.Orange, () =>
        {
            // five random heroes you don't own yet, to test the Town walkers / Lineup without summoning
            var inv = PlayerInventory.Current;
            var cat = GameCatalog.Instance;
            var add = cat.heroes.Where(h => h != null && !inv.OwnsHero(h.name)).OrderBy(_ => Random.value).Take(5).ToList();
            foreach (var h in add) inv.GrantHero(h.name, false);
            inv.Save();
            return add.Count > 0 ? "New heroes: " + string.Join(", ", add.Select(h => h.displayName)) : "You own every hero";
        });
        debugMenu.Add("+5 RANDOM SKILLS", ui.Orange, () =>
        {
            // five random equip skills you don't own yet, to test the Skills / Heroes screens without summoning
            var inv = PlayerInventory.Current;
            var cat = GameCatalog.Instance;
            var add = cat.equipSkills.Where(s => s != null && !inv.OwnsSkill(s.name)).OrderBy(_ => Random.value).Take(5).ToList();
            foreach (var s in add) inv.GrantSkill(s.name, false);
            inv.Save();
            return add.Count > 0 ? "New skills: " + string.Join(", ", add.Select(s => s.DisplayName)) : "You own every skill";
        });
        debugMenu.Add("+500 XP TO TEAM", ui.Green, () =>
        {
            // XP for every owned hero in the Lineup, to test levels / the rarity cap
            var inv = PlayerInventory.Current;
            var team = PlayerLineup.Load().entries.Select(e => e.hero).Where(inv.OwnsHero).ToList();
            if (team.Count == 0) return "No owned heroes in the Lineup";
            foreach (var id in team) PlayerHeroes.Current.AddXp(id, 500, false);
            PlayerHeroes.Current.Save();
            return $"+500 XP to {team.Count} heroes";
        });
        debugMenu.Add("+50 SHARDS TO TEAM", ui.Green, () =>
        {
            // spare shards for every owned hero in the Lineup, to test star-ups
            var inv = PlayerInventory.Current;
            var team = PlayerLineup.Load().entries.Select(e => e.hero).Where(inv.OwnsHero).ToList();
            if (team.Count == 0) return "No owned heroes in the Lineup";
            foreach (var id in team) inv.AddHeroShards(id, 50, false);
            inv.Save();
            return $"+50 shards to {team.Count} heroes";
        });
        debugMenu.Add("GO TO LINEUP", ui.Violet, () =>
        {
            SceneManager.LoadScene(GameScenes.Lineup);
            return null;
        });
        debugMenu.Add("RESET COLLECTION", ui.Violet, () =>
        {
            PlayerInventory.ResetAll();
            return "Collection reset: no tokens, heroes, skills or shards";
        });
    }

    /// <summary>B: Backpack, H: Heroes, S: Skills (until the HUD icons exist). Esc closes the open screen.</summary>
    void HandleKeys()
    {
        var kb = Keyboard.current;
        if (kb == null || (debugMenu != null && debugMenu.IsOpen) || (gacha != null && gacha.IsOpen)) return;

        if (campaign.IsOpen && !kb.escapeKey.wasPressedThisFrame) return;   // the campaign screens use Esc only
        if (kb.bKey.wasPressedThisFrame) Toggle(backpack.IsOpen, backpack.Open);
        else if (kb.hKey.wasPressedThisFrame) Toggle(heroes.IsOpen, heroes.Open);
        else if (kb.sKey.wasPressedThisFrame) Toggle(skills.IsOpen, skills.Open);
        else if (kb.escapeKey.wasPressedThisFrame)
        {
            if (campaign.IsOpen) campaign.Back();
            else if (heroes.IsOpen) heroes.Back();
            else if (skills.IsOpen) skills.Back();
            else if (backpack.IsOpen) backpack.Close();
        }
    }

    /// <summary>One screen at a time: the key closes its screen if open, else closes the others and opens it.</summary>
    void Toggle(bool isOpen, System.Action open)
    {
        CloseScreens();
        if (!isOpen) open();
    }

    void CloseScreens()
    {
        backpack.Close();
        heroes.Close();
        skills.Close();
        campaign.Close();
    }

    // ================================================================ actions

    /// <summary>FIGHT: opens the Area select (then an area's map, where a level is picked and started).</summary>
    void Fight()
    {
        var db = LevelDatabase.Instance;
        if (db == null || db.Count == 0) { Toast("No levels yet"); return; }
        CloseScreens();
        campaign.Open();
    }

    void OpenGacha()
    {
        if (gacha == null || gacha.IsOpen || backpack.IsOpen || heroes.IsOpen || skills.IsOpen || campaign.IsOpen) return;
        gacha.Open();
    }

    void OpenBackpack()
    {
        if (gacha != null && gacha.IsOpen) return;
        backpack.Open();
    }

    void Toast(string msg)
    {
        toast.text = msg;
        toast.transform.SetAsLastSibling();   // over any open screen
        toastUntil = Time.unscaledTime + 2.5f;
    }
}
