using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Relic Labyrinth event's screen (event 8), opened from its card on the Live tab. The server has the run: the map, everybody's
/// health, relics, what is offered. Every step answers with the run as it is then, and its stage says which page shows. A fight comes back
/// as a match, which the Battle scene plays, and then this screen opens again.</summary>
public class RelicLabyrinthScreen
{
    public const string Type = "relicLabyrinth";
    const int Lanes = 2, HealOne = 3, HealAll = 4;
    const float SureSeconds = 4f;

    static readonly string[] Kinds = { "fight", "elite", "heal", "relic", "shop", "boss" };
    static readonly string[] KindNames = { "Fight", "Elite fight", "Healing shrine", "Relic shrine", "Merchant", "Floor boss" };
    static string lastResult;   // of the fight just watched
    static List<WorldServer.BrawlHero> lastTeam = new List<WorldServer.BrawlHero>();   // who fought last and where: they go again

    readonly RelicLabyrinthView v;
    readonly FormationBoard board;
    readonly Dictionary<RectTransform, RewardTiles> tiles = new Dictionary<RectTransform, RewardTiles>();
    WorldServer.LabyrinthState s;
    bool busy;
    float sureUntil;               // a second tap on End the run counts until then
    List<HeroDefinition> roster = new List<HeroDefinition>();
    readonly HashSet<string> chosen = new HashSet<string>();
    int mapStep = -1, floorShown;  // the map page: where the player was when it was drawn, and the floor in view
    bool scrollTo;
    string patient;                // the hero to heal at the merchant's

    public Action OpenShop;
    public bool IsOpen => v.gameObject.activeSelf;

    public RelicLabyrinthScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.relicLabyrinth, canvasRoot, false);
        v.name = "RelicLabyrinth";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Close);
        v.tokens.onClick.AddListener(() => OpenShop?.Invoke());
        for (int i = 0; i < v.picks.Length; i++) { int n = i; v.picks[i].button.onClick.AddListener(() => Choose(n)); }
        v.strongest.onClick.AddListener(() => { chosen.Clear(); foreach (var h in Strongest()) chosen.Add(h.name); FillPicks(); });
        v.start.onClick.AddListener(Start);
        for (int i = 0; i < v.nodes.Length; i++) { int n = i; v.nodes[i].button.onClick.AddListener(() => Enter(n)); }
        for (int i = 0; i < v.floorTabs.Length; i++) { int n = i; v.floorTabs[i].button.onClick.AddListener(() => { v.callout.Hide(); (floorShown, scrollTo) = (n, true); FillMap(); }); }
        v.stop.onClick.AddListener(Stop);
        for (int i = 0; i < v.rest.Length; i++) { int n = i; v.rest[i].send.onClick.AddListener(() => SendIn(n)); }
        v.fight.onClick.AddListener(Fight);
        for (int i = 0; i < v.offers.Length; i++) { int n = i; v.offers[i].take.onClick.AddListener(() => _ = Ask(() => WorldServer.LabyrinthAsync("/relic", n), At(v.offers[n].take))); }
        for (int i = 0; i < v.wares.Length; i++) { int n = i; v.wares[i].buy.onClick.AddListener(() => _ = Ask(() => WorldServer.LabyrinthAsync("/buy", n), At(v.wares[n].buy))); }
        for (int i = 0; i < v.shopHeroes.Length; i++) { int n = i; v.shopHeroes[i].button.onClick.AddListener(() => { patient = s.heroes[n].hp > 0f ? s.heroes[n].hero : null; FillShop(); }); }
        v.buyOne.onClick.AddListener(() =>
        {
            if (patient == null) { v.callout.Say("Tap the hero to heal first", At(v.buyOne)); return; }
            string who = patient;
            _ = Ask(() => WorldServer.LabyrinthAsync("/buy", HealOne, who), At(v.buyOne));
        });
        v.buyAll.onClick.AddListener(() => _ = Ask(() => WorldServer.LabyrinthAsync("/buy", HealAll), At(v.buyAll)));
        v.leave.onClick.AddListener(() => _ = Ask(() => WorldServer.LabyrinthAsync("/leave"), At(v.leave)));
        v.take.onClick.AddListener(Take);
        foreach (var row in new[] { v.mapRelics, v.offerRelics, v.overRelics, v.fightRelics.Select(r => r.tile).ToArray() })
            for (int i = 0; i < row.Length; i++) { int n = i; var t = row[i]; t.button.onClick.AddListener(() => { if (s != null && n < s.relics.Length) v.callout.Say($"{s.relics[n].name}\n{s.relics[n].text}", At(t.button)); }); }
        board = new FormationBoard(v.cells, (RectTransform)v.transform, v.ghost, v.ghostFace) { tapped = TapHero, moved = FillTeam, canMove = () => !busy, team = new WorldServer.BrawlHero[0] };
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        roster = GameCatalog.Instance.heroes.Where(h => h != null && PlayerInventory.Current.OwnsHero(h.name)).OrderByDescending(h => PlayerPower.HeroPower(h)).ToList();
        chosen.RemoveWhere(n => roster.All(h => h.name != n));
        if (s != null) Fill(); else ShowPage(null);
        Load();
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.callout.Hide();
        v.gameObject.SetActive(false);
        LiveEvents.Refresh(true);
    }

    static RectTransform At(Component c) => (RectTransform)c.transform;

    // ---------------------------------------------------------------- the server

    /// <summary>One call at a time; the reply's run is shown. Null when it was refused (and said why) or another call is going.</summary>
    async Task<WorldServer.LabyrinthReply> Ask(Func<Task<(WorldServer.LabyrinthReply reply, string error)>> call, RectTransform at)
    {
        if (busy) return null;
        busy = true;
        try
        {
            var (reply, error) = await call();
            if (reply?.state == null)
            {
                if (v == null || !IsOpen) return null;
                v.callout.Say(error, at);
                (reply, _) = await WorldServer.LabyrinthAsync("");   // what it is really like now
                if (reply?.state != null) s = reply.state;
                if (v != null && IsOpen && s != null) Fill();
                return null;
            }
            s = reply.state;
            sureUntil = 0f;
            if (v == null || !IsOpen) return null;
            // a fight: the page stays as it was until the battle has been shown, else its result shows while the battle loads (user)
            if (reply.fight?.record == null) Fill();
            return reply;
        }
        finally { busy = false; }
    }

    async void Load()
    {
        if (await Ask(() => WorldServer.LabyrinthAsync(""), v.chipBox) == null) return;
        if (lastResult != null) v.callout.Say(lastResult, v.chipBox);
        lastResult = null;
    }

    async void Start()
    {
        if (s == null) return;
        if (chosen.Count == 0) { v.callout.Say("Choose your heroes first", At(v.start)); return; }
        lastTeam.Clear();
        mapStep = -1;
        if (await Ask(() => WorldServer.StartLabyrinthAsync(roster.Where(h => chosen.Contains(h.name)).Select(h => h.name).ToArray()), At(v.start)) != null) LiveEvents.Refresh(true);
    }

    async void Enter(int node)
    {
        if (s == null) return;
        int step = FloorStart(floorShown) + node / Lanes, room = node % Lanes;
        if (step >= s.steps.Length || room >= s.steps[step].rooms.Length) return;
        var at = At(v.nodes[node].button);
        string kind = s.steps[step].rooms[room];
        int id = step * Lanes + room;
        if (id == Here) { v.callout.Say(kind == "start" ? About(kind, step) : "Your team is here", at); return; }
        if (!s.open.Contains(id))
        {
            string why = kind == "boss" ? "Clear every room of this floor first" : "Go there along a path, from a room next to it";
            v.callout.Say((Been(id) ? "Cleared. " : About(kind, step) + "\n") + why, at);
            return;
        }
        bool fresh = !Been(id);
        if (await Ask(() => WorldServer.LabyrinthAsync("/enter", id), at) != null && fresh && kind == "heal") v.callout.Say($"Everybody who stands heals {s.shrineHeal}%", at);
    }

    string About(string kind, int step) => kind switch
    {
        "fight" => "A fight, for run gold", "elite" => "A harder fight, for more run gold and a relic", "heal" => $"Heals everybody who stands by {s.shrineHeal}%",
        "relic" => "Choose one of three relics", "shop" => "Sells relics and healing for run gold", "start" => "Your team set out from here", _ => $"{HeroName(s.floors[FloorOf(step)].boss)}, the boss of this floor",
    };

    void Stop()
    {
        if (Time.unscaledTime < sureUntil) { _ = Ask(() => WorldServer.LabyrinthAsync("/stop"), At(v.stop)); return; }
        sureUntil = Time.unscaledTime + SureSeconds;
        v.stopLabel.text = "Tap again";
        v.callout.Say(s.cleared > 0 ? "You get the reward of the floors you have cleared." : "No floor is cleared yet: you would get nothing.", At(v.stop));
    }

    async void Fight()
    {
        if (board.team.Length == 0) { v.callout.Say("Send a hero in first", At(v.fight)); return; }
        string json = SquadLoadoutWrap.Json(Equipped());
        lastTeam = board.team.ToList();
        var reply = await Ask(() => WorldServer.FightLabyrinthAsync(json), At(v.fight));
        if (reply?.fight?.record == null) return;
        lastResult = reply.fight.text;
        Quests.Report(Quests.Battle);
        if (Replays.Watch(reply.fight.record, false, reply.fight.head, reply.fight.text) == null) { EventFightScreen.Reopen = Type; return; }
        lastResult = null;   // it counted, only the show is missing
        Fill();
        v.callout.Say($"{reply.fight.text}\nThis fight can't be shown, but it counted.", v.chipBox);
    }

    async void Take()
    {
        var reply = await Ask(() => WorldServer.LabyrinthAsync("/reward"), At(v.take));
        if (reply == null) return;
        if (reply.rewards != null && reply.rewards.Length > 0) RewardsPopup.Show(v.transform, WorldServer.EventRewardWire.Items(reply.rewards), "Relic Labyrinth");
        LiveEvents.TakeRewards();
        LiveEvents.Refresh(true);
    }

    // ---------------------------------------------------------------- words and pictures

    static DateTime Utc(string iso) => new DateTime(WorldMarchMapper.Ticks(iso), DateTimeKind.Utc);
    static HeroDefinition Hero(string id) => GameCatalog.Instance != null ? GameCatalog.Instance.Hero(id) : null;
    static string HeroName(string id) => Hero(id) is HeroDefinition h ? h.displayName : id;
    static string Some(int n, string one, string more = null) => $"{n} {(n == 1 ? one : more ?? one + "s")}";

    void Tick()
    {
        v.tokensText.text = LiveEvents.Tokens.ToString("N0");
        if (s == null || busy) return;
        if (Utc(s.endsUtc) <= LiveEvents.Now) { Close(); return; }   // cleared floors are paid by Mail
        Times();
        if (s.stage == "none" && !s.canStart && Utc(s.resetUtc) <= LiveEvents.Now) Load();
    }

    void Times()
    {
        string left = LiveEvents.Left(Utc(s.resetUtc));
        if (s.stage == "none")
        {
            Chip("New map in " + LiveEvents.Left(Utc(s.endsUtc)));
            v.startLabel.text = s.canStart ? "Enter the Labyrinth" : "Next run in " + left;
        }
        v.overNext.text = "Next run in " + left;
        if (sureUntil > 0f && Time.unscaledTime >= sureUntil) { sureUntil = 0f; v.stopLabel.text = "End the run"; }
    }

    void Chip(string text) => KurukshetraDraftScreen.Chip(v.title, v.chip, v.chipBox, text);

    void Tiles(RectTransform row, WorldServer.EventRewardWire[] rewards, float size)
    {
        if (!tiles.TryGetValue(row, out var t)) tiles[row] = t = new RewardTiles(row, v.tilePrefab, size);
        t.Show(WorldServer.EventRewardWire.Items(rewards));
    }

    void Health(RelicLabyrinthView.HealthBar b, float hp)
    {
        b.bar.Value = hp;
        b.fill.sprite = hp > 0.5f ? v.barGood : hp > 0.25f ? v.barLow : v.barBad;
    }

    void Mates(RelicLabyrinthView.Mate[] row)
    {
        for (int i = 0; i < row.Length; i++)
        {
            var m = row[i];
            m.root.SetActive(i < s.heroes.Length);
            if (i >= s.heroes.Length) continue;
            var h = s.heroes[i];
            bool stands = h.hp > 0f;
            m.face.Show(Hero(h.hero));
            m.face.SetPicked(false);
            m.fade.alpha = stands ? 1f : 0.45f;
            m.health.bar.gameObject.SetActive(stands);
            m.fallen.gameObject.SetActive(!stands);
            Health(m.health, h.hp);
        }
    }

    static Color RarityColor(string r) => r switch { "epic" => new Color32(0x7A, 0x4F, 0xC8, 0xFF), "rare" => new Color32(0x2F, 0x6F, 0xB8, 0xFF), _ => new Color32(0x6F, 0x75, 0x80, 0xFF) };
    static Color RarityBack(string r) => r switch { "epic" => new Color32(0xE6, 0xDB, 0xF8, 0xFF), "rare" => new Color32(0xD6, 0xE6, 0xF7, 0xFF), _ => new Color32(0xEE, 0xF0, 0xF2, 0xFF) };
    static string RarityName(string r) => r switch { "epic" => "Epic", "rare" => "Rare", _ => "Common" };

    void Show(RelicLabyrinthView.RelicTile t, WorldServer.LabyrinthRelic r)
    {
        t.rim.color = RarityColor(r.rarity);
        t.back.color = RarityBack(r.rarity);
        t.icon.sprite = v.icons[Mathf.Max(0, Array.IndexOf(v.iconNames, r.icon))];
    }

    void Relics(RelicLabyrinthView.RelicTile[] row)
    {
        for (int i = 0; i < row.Length; i++)
        {
            row[i].root.SetActive(i < s.relics.Length);
            if (i < s.relics.Length) Show(row[i], s.relics[i]);
        }
    }

    // ---------------------------------------------------------------- the pages

    void ShowPage(GameObject page)
    {
        foreach (var p in new[] { v.startPage, v.mapPage, v.fightPage, v.relicPage, v.shopPage, v.overPage }) p.SetActive(p == page);
        v.tokens.gameObject.SetActive(page == null || page == v.startPage);
        if (page == null) { v.title.text = "Relic Labyrinth"; Chip("One moment"); }
    }

    /// <summary>The floor of the room the player is in, from 1.</summary>
    int FloorNow => FloorOf(HereStep) + 1;

    /// <summary>A room as the server counts it: step * Lanes + room. path: every room the team went to, in order (world-server
    /// RelicLabyrinth.Id); a room in it is cleared.</summary>
    bool Been(int id) => Array.IndexOf(s.path, id) >= 0;
    /// <summary>The room the team is in.</summary>
    int Here => s.path.Length == 0 ? 0 : s.path[s.path.Length - 1];
    int HereStep => Here / Lanes;
    string RoomNow => s.path.Length > 0 && HereStep < s.steps.Length ? s.steps[HereStep].rooms[Here % Lanes] : "";

    void Fill()
    {
        string room = RoomNow;
        v.title.text = s.stage switch { "fight" => $"Floor {FloorNow}: {KindNames[Mathf.Max(0, Array.IndexOf(Kinds, room))].ToLowerInvariant()}", "relic" => "Choose a relic", "shop" => "The merchant", "over" => "The run is over", _ => s.name };
        Chip(s.stage switch
        {
            "map" => "Choose where to go: the bright rooms are open", "fight" => "Health and falls carry over",
            "relic" => room == "relic" ? $"Relic shrine, floor {FloorNow}" : "For your victory", "shop" => "Run gold is gone when the run ends", "over" => "Relics and run gold are gone", _ => "",
        });
        switch (s.stage)
        {
            case "map": ShowPage(v.mapPage); FillMap(); break;
            case "fight": ShowPage(v.fightPage); FillFight(); break;
            case "relic": ShowPage(v.relicPage); FillRelics(); break;
            case "shop": ShowPage(v.shopPage); FillShop(); break;
            case "over": ShowPage(v.overPage); FillOver(); break;
            default: ShowPage(v.startPage); FillStart(); break;
        }
        Times();
    }

    /// <summary>The floors with what they pay. cleared: how many the run has done, -1 = there is no run.</summary>
    void Floors(RelicLabyrinthView.Floor[] rows, int cleared)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            var f = rows[i];
            f.root.SetActive(i < s.floors.Length);
            if (i >= s.floors.Length) continue;
            if (f.face != null) f.face.Show(Hero(s.floors[i].boss));
            f.title.text = $"Floor {i + 1}";
            f.sub.text = cleared < 0 ? HeroName(s.floors[i].boss) : i < cleared ? "Cleared" : "Not this time";
            f.fade.alpha = cleared < 0 || i < cleared ? 1f : 0.55f;
            Tiles(f.items, s.floors[i].rewards, 84f);
        }
    }

    void FillStart()
    {
        if (chosen.Count == 0) foreach (var h in Strongest()) chosen.Add(h.name);
        FillPicks();
        Floors(v.floors, -1);
        v.start.interactable = s.canStart;
        v.best.text = s.best > 0 ? $"Best run this week: floor {s.best}" : "Your best run will show here";
    }

    /// <summary>The ten to take along: a team by role, then the strongest of the others.</summary>
    List<HeroDefinition> Strongest()
    {
        var first = LineupController.PickTeam(roster);
        return first.Concat(roster.Where(h => !first.Contains(h))).Take(s != null ? s.maxHeroes : 10).ToList();
    }

    void Choose(int i)
    {
        string name = roster[i].name;
        if (!chosen.Remove(name))
        {
            if (chosen.Count >= s.maxHeroes) { v.callout.Say($"At most {s.maxHeroes} heroes. Tap one to leave them home.", At(v.picks[i].button)); return; }
            chosen.Add(name);
        }
        FillPicks();
    }

    void FillPicks()
    {
        for (int i = 0; i < v.picks.Length; i++)
        {
            var p = v.picks[i];
            p.root.SetActive(i < roster.Count);
            if (i >= roster.Count) continue;
            bool on = chosen.Contains(roster[i].name);
            p.face.Show(roster[i]);
            p.face.SetPicked(on);
            p.label.text = roster[i].displayName;
            p.level.text = $"Level {PlayerHeroes.Current.Level(roster[i].name)}";
            p.tick.SetActive(on);
        }
        v.count.text = $"{chosen.Count} of {(s != null ? s.maxHeroes : 10)}";
    }

    // ---- the map

    /// <summary>The first step of a floor (from 0), counted by the bosses before it.</summary>
    int FloorStart(int floor)
    {
        int step = 0;
        for (; floor > 0 && step < s.steps.Length; step++) if (s.steps[step].rooms[0] == "boss") floor--;
        return step;
    }

    /// <summary>The floor a step is on, from 0.</summary>
    int FloorOf(int step) => Mathf.Min(s.floors.Length - 1, s.steps.Take(step).Count(x => x.rooms[0] == "boss"));

    /// <summary>Which rooms of the next step a room is joined to (world-server RelicLabyrinth.Leads).</summary>
    static bool Leads(int from, int fromCount, int to, int toCount) => fromCount != toCount || Mathf.Abs(from - to) <= 1;

    MapMarkerView marker;   // the team on the map: the campaign's marker (user)

    void FillMap()
    {
        int now = Mathf.Min(HereStep, s.steps.Length - 1);
        if (mapStep != s.path.Length) (mapStep, floorShown, scrollTo) = (s.path.Length, FloorOf(now), true);   // the player went on: follow them
        int start = FloorStart(floorShown), count = Mathf.Min(FloorStart(floorShown + 1) - start, v.nodes.Length / Lanes);
        Canvas.ForceUpdateCanvases();   // its size: the page has just been shown
        var window = v.mapScroll.viewport.rect;
        float w = Mathf.Max(v.stepWidth, window.width / count), h = window.height;
        v.map.sizeDelta = new Vector2(w * count, 0f);
        float roomSize = v.roomSize;
        // the marker stands on its room, its feet a little below the middle; the top line sits low enough for it and its bubble
        // reach: from the room's middle up to the top of the marker's bubble (MapMarkerView puts it height + 46 over the feet, bobbing 6)
        float figure = roomSize * 1.2f, feet = roomSize * 0.3f, reach = figure + 46f + 6f + 40f - feet;
        float top = Mathf.Max(0f, (reach + 10f + 14f - h / 4f) / 0.75f);   // the top line's middle: top + (h - top) / 4 - 14 down
        Vector2 Spot(int i, int room) => new Vector2((i + 0.5f) * w, -top - (h - top) * (room + 0.5f) / s.steps[start + i].rooms.Length + 14f);
        for (int i = 0; i < v.nodes.Length; i++)
        {
            var n = v.nodes[i];
            int step = start + i / Lanes, room = i % Lanes, id = step * Lanes + room;
            bool on = i / Lanes < count && room < s.steps[step].rooms.Length;
            n.root.gameObject.SetActive(on);
            if (!on) continue;
            string kind = s.steps[step].rooms[room];
            int k = Mathf.Max(0, Array.IndexOf(Kinds, kind));
            bool boss = kind == "boss", startRoom = kind == "start", done = Been(id), next = s.open.Contains(id) && !done;
            n.root.anchoredPosition = Spot(i / Lanes, room);
            float size = roomSize * (boss ? 1.4f : 1f);   // not the scale: the button's own animation sets that
            n.root.sizeDelta = Vector2.one * size;
            n.back.rectTransform.sizeDelta = Vector2.one * (size - 14f);
            n.icon.rectTransform.sizeDelta = Vector2.one * size * 0.57f;
            n.back.color = startRoom ? v.ringDone : v.roomColors[k];
            // the start: where the team stood before the first room, with the face of its first hero
            n.icon.sprite = boss ? HeroMenuArt.Face(Hero(s.floors[floorShown].boss)) : startRoom && s.heroes.Length > 0 ? HeroMenuArt.Face(Hero(s.heroes[0].hero)) : v.roomIcons[k];
            n.ring.color = done ? v.ringDone : next ? v.ringNext : v.ringLater;
            n.label.text = startRoom ? "Start" : KindNames[k];
            n.label.color = next ? v.textNext : Color.white;
            n.fade.alpha = done || next || s.open.Contains(id) ? 1f : 0.55f;   // where the team can't go yet is dimmer
        }
        // the paths: each room to the rooms of the next step it is joined to; the team walks them both ways.
        // Bright: the ones it walked, and the ones it can take now.
        var walked = new HashSet<(int, int)>();
        for (int k = 1; k < s.path.Length; k++) { walked.Add((s.path[k - 1], s.path[k])); walked.Add((s.path[k], s.path[k - 1])); }
        int line = 0;
        for (int i = 0; i + 1 < count; i++)
        {
            int step = start + i, froms = s.steps[step].rooms.Length, tos = s.steps[step + 1].rooms.Length;
            for (int a = 0; a < froms; a++)
                for (int b = 0; b < tos && line < v.lines.Length; b++)
                {
                    if (!Leads(a, froms, b, tos)) continue;
                    int x = step * Lanes + a, y = (step + 1) * Lanes + b;
                    bool done = walked.Contains((x, y)), next = x == Here && s.open.Contains(y) || y == Here && s.open.Contains(x);
                    var l = v.lines[line++];
                    Vector2 p = Spot(i, a), q = Spot(i + 1, b);
                    l.gameObject.SetActive(true);
                    l.rectTransform.anchoredPosition = p;
                    l.rectTransform.sizeDelta = new Vector2((q - p).magnitude, done || next ? 10f : 6f);
                    l.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(q.y - p.y, q.x - p.x) * Mathf.Rad2Deg);
                    l.color = next ? v.lineNext : done ? v.lineDone : v.lineLater;
                }
        }
        for (; line < v.lines.Length; line++) v.lines[line].gameObject.SetActive(false);
        // shortcut: the marker stands on the room and doesn't walk the path (MapMarkerView.WalkFrom needs a map with a height); walk it when asked
        bool shown = s.path.Length > 0 && HereStep >= start && HereStep < start + count;
        if (shown && marker == null && UiScreens.Instance.mapMarker != null)
        {
            marker = UnityEngine.Object.Instantiate(UiScreens.Instance.mapMarker, v.map, false);
            marker.name = "Team";
            marker.height = figure;
            marker.Show(s.heroes.Length > 0 ? Hero(s.heroes[0].hero) : PlayerAvatar.Current());
            foreach (var g in marker.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;   // taps go to the room under it
        }
        if (marker != null)
        {
            marker.gameObject.SetActive(shown);
            var rt = (RectTransform)marker.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            if (shown) rt.anchoredPosition = Spot(HereStep - start, Here % Lanes) - new Vector2(0f, feet);
            rt.SetAsLastSibling();
        }
        if (scrollTo)
        {
            scrollTo = false;
            float room = v.map.rect.width - window.width, at = floorShown == FloorOf(now) ? (now - start + 0.5f) * w - window.width * 0.4f : 0f;
            v.mapScroll.StopMovement();
            v.mapScroll.horizontalNormalizedPosition = room > 1f ? Mathf.Clamp01(at / room) : 0f;
        }
        for (int f = 0; f < v.floorTabs.Length; f++)
        {
            v.floorTabs[f].button.gameObject.SetActive(f < s.floors.Length);
            v.floorTabs[f].back.sprite = f == floorShown ? v.tabOn : v.tabOff;
            v.floorTabs[f].label.text = $"Floor {f + 1}" + (f < s.cleared ? ": cleared" : "");
        }
        int mine = FloorOf(now);
        int first = FloorStart(mine), end = FloorStart(mine + 1), all = 0;
        for (int st = first; st < end; st++) if (s.steps[st].rooms[0] is not ("start" or "boss")) all += s.steps[st].rooms.Length;   // the boss ends the floor, not a room of it
        int gone = s.path.Distinct().Count(id => id / Lanes >= first && id / Lanes < end && s.steps[id / Lanes].rooms[0] is not ("start" or "boss"));
        v.roomNow.text = $"Floor {mine + 1}: {gone} of {all} rooms cleared";
        Mates(v.mapHeroes);
        v.standing.text = $"{s.heroes.Count(x => x.hp > 0f)} of {s.heroes.Length} standing";
        Relics(v.mapRelics);
        v.gold.text = s.gold.ToString("N0");
        v.stopLabel.text = "End the run";
    }

    // ---- before a fight

    WorldServer.LabyrinthHero Mine(string hero) => s.heroes.First(h => h.hero == hero);

    /// <summary>Those who fought last and still stand, filled up with the best of the others.</summary>
    void MakeTeam()
    {
        var standing = s.heroes.Where(h => h.hp > 0f).OrderByDescending(h => h.power * h.hp).Select(h => h.hero).ToList();
        var team = lastTeam.Where(t => standing.Contains(t.hero)).ToList();
        if (team.Count == 0)
        {
            var picks = LineupController.PickTeam(standing.Select(Hero).Where(h => h != null)).OrderBy(d => d.role == HeroRole.Tank ? 0 : d.attackStyle == HeroAttackStyle.RangedOnly || d.role == HeroRole.Healer ? 2 : 1).ToList();
            Vector2Int[] slots = { new(0, 1), new(0, 2), new(1, 1), new(1, 2), new(2, 1) };   // as the Lineup's Auto
            for (int i = 0; i < picks.Count; i++) team.Add(new WorldServer.BrawlHero { hero = picks[i].name, x = slots[i].x, y = slots[i].y });
        }
        board.team = team.ToArray();
        foreach (var h in standing) if (board.team.Length < FormationGrid.MaxUnits && board.team.All(t => t.hero != h)) Place(h);
        board.picked = -1;
    }

    /// <summary>Puts a hero on the first free cell, the front first.</summary>
    void Place(string hero)
    {
        for (int x = 0; x < FormationGrid.Columns; x++)
            foreach (int y in new[] { 1, 2, 0, 3 })
            {
                if (board.team.Any(t => t.x == x && t.y == y)) continue;
                board.team = board.team.Append(new WorldServer.BrawlHero { hero = hero, x = x, y = y }).ToArray();
                return;
            }
    }

    /// <summary>The first tap picks a hero, the second sends them to rest.</summary>
    void TapHero(int n)
    {
        if (board.picked == n)
        {
            board.team = board.team.Where((_, i) => i != n).ToArray();
            board.picked = -1;
        }
        else board.picked = n;
        FillTeam();
    }

    List<WorldServer.LabyrinthHero> Resting() => s.heroes.Where(h => board.team.All(t => t.hero != h.hero)).OrderByDescending(h => h.hp > 0f).ToList();

    void SendIn(int i)
    {
        string hero = Resting()[i].hero;
        if (board.team.Length < FormationGrid.MaxUnits) Place(hero);
        else if (board.picked < 0) { v.callout.Say("Five fight at a time: tap the one who rests instead", At(v.rest[i].send)); return; }
        else
        {
            var old = board.team[board.picked];
            board.team[board.picked] = new WorldServer.BrawlHero { hero = hero, x = old.x, y = old.y };
            board.picked = -1;
        }
        FillTeam();
    }

    /// <summary>The team with the skills each carries; slots left empty get the best skills nobody on it has.</summary>
    List<LineupEntry> Equipped()
    {
        var owned = PlayerInventory.Current.OwnedSkills(GameCatalog.Instance).ToList();
        var used = new HashSet<string>();
        var list = board.team.Select(t => new LineupEntry { hero = t.hero, cell = new Vector2Int(t.x, t.y) }).ToList();
        foreach (var e in list)
            for (int k = 0; k < SkillLoadout.EquipSlotCount; k++)
                e.SetEquipped(k, PlayerLoadouts.Current.Get(e.hero, k) is string skill && owned.Any(o => o.name == skill) && used.Add(skill) ? skill : null);
        var free = new Queue<SkillDefinition>(owned.Where(o => !used.Contains(o.name)).OrderByDescending(o => PlayerHeroes.Current.SkillLevel(o.name)));
        foreach (var e in list)
            for (int k = 0; k < SkillLoadout.EquipSlotCount && free.Count > 0; k++)
                if (string.IsNullOrEmpty(e.GetEquipped(k))) e.SetEquipped(k, free.Dequeue().name);
        return list;
    }

    void FillFight()
    {
        MakeTeam();
        for (int i = 0; i < v.foes.Length; i++)
        {
            var f = v.foes[i];
            f.root.SetActive(i < s.foes.Length);
            if (i >= s.foes.Length) continue;
            f.face.Show(Hero(s.foes[i].hero));
            f.level.text = $"Level {s.foes[i].level}";
            Health(f.health, s.foes[i].hp);
        }
        string room = RoomNow;
        v.fightTitle.text = KindNames[Mathf.Max(0, Array.IndexOf(Kinds, room))];
        v.foePower.text = $"Power {s.foes.Sum(f => f.power * f.hp):N0}";
        bool last = room == "boss" && s.cleared == s.floors.Length - 1;
        v.winText.text = $"{s.winGold} run gold" + (last ? " and the last reward" : room == "boss" ? ", a relic and the floor's reward" : room == "elite" ? " and a relic to choose" : "");
        for (int i = 0; i < v.fightRelics.Length; i++)
        {
            var r = v.fightRelics[i];
            r.root.SetActive(i < s.relics.Length);
            if (i >= s.relics.Length) continue;
            Show(r.tile, s.relics[i]);
            r.title.text = s.relics[i].name;
            r.text.text = s.relics[i].text;
        }
        v.noRelics.gameObject.SetActive(s.relics.Length == 0);
        FillTeam();
    }

    void FillTeam()
    {
        board.Fill(v.cellEmpty, v.cellTaken, v.cellPicked);
        for (int i = 0; i < v.cells.Length; i++)
        {
            int who = board.HeroAt(i);
            v.cellHealth[i].bar.gameObject.SetActive(who >= 0);
            if (who >= 0) Health(v.cellHealth[i], Mine(board.team[who].hero).hp);
        }
        v.myPower.text = $"Power {board.team.Sum(t => Mine(t.hero).power * Mine(t.hero).hp):N0}";
        v.myFull.text = $"{board.team.Sum(t => Mine(t.hero).power):N0} at full health";
        var resting = Resting();
        for (int i = 0; i < v.rest.Length; i++)
        {
            var r = v.rest[i];
            r.root.SetActive(i < resting.Count);
            if (i >= resting.Count) continue;
            var h = resting[i];
            bool stands = h.hp > 0f;
            r.face.Show(Hero(h.hero));
            r.title.text = HeroName(h.hero);
            r.power.text = stands ? $"Power {h.power * h.hp:N0}" : "";
            r.percent.text = stands ? $"{Mathf.Max(1, Mathf.RoundToInt(h.hp * 100f))}%" : "";
            r.health.bar.gameObject.SetActive(stands);
            Health(r.health, h.hp);
            r.fallen.gameObject.SetActive(!stands);
            r.send.gameObject.SetActive(stands);
            r.fade.alpha = stands ? 1f : 0.55f;
        }
    }

    // ---- relics, the merchant, the end

    void FillRelics()
    {
        for (int i = 0; i < v.offers.Length; i++)
        {
            var o = v.offers[i];
            o.root.SetActive(i < s.offer.Length);
            if (i >= s.offer.Length) continue;
            var r = s.offer[i];
            Show(o.tile, r);
            o.rim.color = o.pill.color = RarityColor(r.rarity);
            o.rarity.text = RarityName(r.rarity);
            o.title.text = r.name;
            o.text.text = r.text;
            o.label.text = "Take " + r.name;
        }
        Relics(v.offerRelics);
    }

    void FillShop()
    {
        for (int i = 0; i < v.wares.Length; i++)
        {
            var w = v.wares[i];
            w.root.SetActive(i < s.shop.Length);
            if (i >= s.shop.Length) continue;
            var r = s.shop[i];
            Show(w.tile, r);
            w.title.text = r.name;
            w.rarity.text = RarityName(r.rarity);
            w.rarity.color = RarityColor(r.rarity);
            w.text.text = r.text;
            w.price.text = r.sold ? "Sold" : r.price.ToString();
            w.buy.interactable = !r.sold && s.gold >= r.price;
        }
        v.shopGold.text = s.gold.ToString("N0");
        v.healOne.text = s.healOnePrice.ToString();
        v.healAll.text = s.healAllPrice.ToString();
        v.healAllText.text = $"{s.shopHeal}% of their health";
        v.buyOne.interactable = s.gold >= s.healOnePrice;
        v.buyAll.interactable = s.gold >= s.healAllPrice;
        Mates(v.shopHeroes);
        for (int i = 0; i < v.shopHeroes.Length && i < s.heroes.Length; i++) v.shopHeroes[i].face.SetPicked(s.heroes[i].hero == patient);
    }

    void FillOver()
    {
        bool all = s.cleared >= s.floors.Length;
        v.overTitle.text = all ? "Labyrinth cleared!" : s.cleared > 0 ? $"Floor {s.cleared} cleared" : "No floor cleared";
        v.overSub.text = s.cleared > 0 && s.cleared >= s.best ? "Your best run this week!" : s.best > 0 ? $"Your best this week: floor {s.best}" : "Next time will go better!";
        v.overRooms.text = Mathf.Max(0, s.path.Distinct().Count() - 1).ToString();   // not the start
        v.overFights.text = s.fights.ToString();
        v.overRelicCount.text = s.relics.Length.ToString();
        v.overGold.text = s.earned.ToString("N0");
        Mates(v.overHeroes);
        Relics(v.overRelics);
        v.overNote.text = (s.heroes.All(h => h.hp <= 0f) ? "All your heroes have fallen. They are" : "Your heroes are") + " well again for your next run.";
        Floors(v.overFloors, s.cleared);
        Tiles(v.overItems, s.prize, 136f);
        v.takeLabel.text = s.cleared > 0 ? "Take the reward" : "Close the run";
    }
}
