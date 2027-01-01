using System.Text.Json;
using BattleSim;

/// <summary>
/// Campaign fights on the server (Docs/ServerRewards.md step 2): the device sends the level and its lineup; the server
/// builds both teams (the player's own heroes at their server levels and skills, less those training or on a
/// pilgrimage, plus the hero borrowed from the alliance; the level's enemies from server/campaign-levels.json as Unity
/// LevelBattleController spawns them), runs the fight, pays as Unity LevelRewards / CampaignStars do, and keeps the
/// cleared level and the stars. It answers with the fight's record, which the Battle scene plays.
/// </summary>
sealed class CampaignFights(GameDatabase db, HeroCombatData heroes, WorldAllianceService alliances, IConfiguration config)
{
    sealed class EnemyJson
    {
        public string hero { get; set; } = "";
        public int x { get; set; }
        public int y { get; set; }
        public bool useUnique { get; set; } = true;
        public string[] equipped { get; set; } = [];
        public int skillLevel { get; set; } = 1;
        public bool customStats { get; set; }
        public int maxHealth { get; set; }
        public int attack { get; set; }
        public int defense { get; set; }
        public int speed { get; set; }
        public int armour { get; set; }
        public int intelligence { get; set; }
        public int luck { get; set; }
    }
    sealed class LevelJson { public int index { get; set; } public string id { get; set; } = ""; public int maxRounds { get; set; } = 50; public List<EnemyJson> enemies { get; set; } = []; }
    sealed class RootJson { public List<LevelJson> levels { get; set; } = []; }
    sealed class StarsJson { public List<int> levels { get; set; } = []; public List<int> chests { get; set; } = []; }

    public const int QuickRounds = 15, StarsPerLevel = 3;   // Unity CampaignStars
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    List<LevelJson>? levels;
    List<LevelJson> Levels => levels ??= Load();
    /// <summary>Level i's id ("1-1"), or null past the last.</summary>
    public string? LevelId(int i) => i >= 0 && i < Levels.Count ? Levels[i].id : null;

    List<LevelJson> Load()
    {
        string path = Path.GetFullPath(config["Campaign:LevelsPath"] ?? "../server/campaign-levels.json");
        if (!File.Exists(path)) return [];
        return JsonSerializer.Deserialize<RootJson>(File.ReadAllText(path), Json)?.levels.OrderBy(l => l.index).ToList() ?? [];
    }

    // Unity Progression / BlueprintLiveOps (campaign)
    static int FirstClearCoins(int i) => 100 + 25 * i;
    const float ReplayCoinFactor = 0.5f, LossXpFactor = 0.25f;
    static int LevelXp(int i) => 40 + 15 * i;
    static int Campaign(string field, int fallback) => (int)Blueprint.Number(fallback, "campaign", field);
    static int LevelsPerArea => Math.Max(1, Campaign("levelsPerArea", 10));
    static int FirstClearGems(int i)
    {
        bool boss = (i + 1) % LevelsPerArea == 0;
        if (!boss) return (int)(Blueprint.Raw("campaign", "levelFirstClearGems") ?? 5);
        return (int)(Blueprint.Raw("campaign", "chapterBossGemBase") ?? 10) + (int)(Blueprint.Raw("campaign", "chapterBossGemPerArea") ?? 5) * (i / LevelsPerArea);
    }
    public static int ChestCoins(int area) => 500 * (area + 1);

    /// <summary>Each chapter's hero, given whole on its first clear (its boss stage X-10), or shards when owned (user
    /// 2027-01-02). Blueprint campaign.chapterHeroes (a list by chapter) overrides these. Tutorial heroes of every civ left
    /// out: most players own those already.</summary>
    static readonly string[] DefaultChapterHeroes =
    {
        "Lakshmi", "Ares", "Artemis", "Krishna", "Freya", "Osiris", "Rama", "Baldur", "Set", "Hera",
        "Kali", "Loki", "Guanyin", "Poseidon", "SunWukong", "Hades", "Amaterasu", "Ra", "Durga", "Shiva",
    };
    public const int ChapterHeroShards = 10;

    public static string? ChapterHero(int area)
    {
        if (Blueprint.Root is { } root && root.TryGetProperty("campaign", out var c) && c.ValueKind == JsonValueKind.Object
            && c.TryGetProperty("chapterHeroes", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            var ids = list.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() ?? "" : "").ToList();
            if (ids.Count > 0) return area < ids.Count && ids[area].Length > 0 ? ids[area] : null;
        }
        return area >= 0 && area < DefaultChapterHeroes.Length ? DefaultChapterHeroes[area] : null;
    }

    /// <summary>Pays every cleared chapter's hero not paid yet (the one just finished, or chapters cleared before the
    /// reward existed), once each through the claim ledger: (hero, shards: 0 = the whole hero).</summary>
    List<object> PayChapterHeroes(string playerId, int highestCleared)
    {
        var paid = new List<object>();
        for (int area = 0; (area + 1) * LevelsPerArea - 1 <= highestCleared && area * LevelsPerArea < Levels.Count; area++)
        {
            if (ChapterHero(area) is not { } hero || !heroes.Catalog.TryGet(hero, out _)) continue;
            if (!db.TryClaim(playerId, "chapter_hero", area.ToString())) continue;
            bool owned = db.OwnsHero(playerId, hero);
            if ((owned ? db.GrantShards(playerId, hero, ChapterHeroShards) : db.GrantHero(playerId, hero)) == null) continue;
            db.LogEvent(playerId, "reward", $"chapter_hero:{area}:{hero}");
            paid.Add(new { chapter = area + 1, hero, shards = owned ? ChapterHeroShards : 0 });
        }
        return paid;
    }

    static StarsJson Stars(string json)
    {
        try { return JsonSerializer.Deserialize<StarsJson>(string.IsNullOrWhiteSpace(json) ? "{}" : json, Json) ?? new(); }
        catch (JsonException) { return new(); }
    }

    /// <summary>A level's enemies as Unity spawns them: the hero's own stats unless the level gives its own (all do now),
    /// its signature skill on or off, the equip skills at the level's skill level, on their cells.</summary>
    List<FightUnit> Enemies(LevelJson l)
    {
        var team = new List<FightUnit>();
        foreach (var e in l.enemies.Take(5))
        {
            var equipped = e.equipped.Select(s => string.IsNullOrWhiteSpace(s) ? null : s).ToArray();
            if (!HeroCombatFactory.TryBuildFightUnit(heroes.Catalog, new MeleeUnitDesc { HeroId = e.hero, Level = 1, Rarity = 0, Column = e.x, UseUnique = e.useUnique, EquippedSkillIds = equipped }, false, out var u, out _))
                continue;
            u.Row = e.y;
            if (e.customStats)
            {
                u.Stats = new HeroStats(e.attack, e.defense, e.speed, e.armour, e.intelligence, e.luck);
                u.MaxHp = u.Hp = Math.Max(1, e.maxHealth);
            }
            u.EquippedSkillLevels = equipped.Select(s => s == null ? 1 : Math.Clamp(e.skillLevel, 1, 11)).ToArray();
            team.Add(u);
        }
        return team;
    }

    public (object? reply, string? error) Fight(string playerId, int levelIndex, string? loadoutJson)
    {
        if (Levels.Count == 0) return (null, "campaign_off");
        var lvl = Levels.FirstOrDefault(l => l.index == levelIndex);
        if (lvl == null) return (null, "invalid_level");
        if (db.GetProgress(playerId) is not { } p) return (null, "not_ready");
        if (levelIndex > p.HighestCleared + 1) return (null, "Clear the level before first");

        // heroes training at the Gurukul or on a pilgrimage sit the campaign out, as on the device
        var busy = Town.BusyHeroes(db, playerId);
        var loadout = MarchLoadoutJson.Parse(loadoutJson)?.Where(e => !string.IsNullOrWhiteSpace(e.Hero) && !busy.Contains(e.Hero.Trim())).ToList();
        var (mine, error) = EventFights.Mine(db, heroes.Catalog, playerId, loadout is { Count: > 0 } ? JsonSerializer.Serialize(new { entries = loadout }) : null);
        if (mine == null) return (null, error);
        int ownCount = mine.Count;
        string borrowedNote = "";
        if (alliances.TakeBorrowed(playerId) is { } loan && HeroCombatFactory.TryBuildFightUnit(heroes.Catalog, new MeleeUnitDesc { HeroId = loan.hero, Level = loan.level, Rarity = loan.rarity }, true, out var b, out _))
        {
            var taken = mine.Select(u => (u.Column, u.Row)).ToHashSet();
            var free = Enumerable.Range(0, 4).SelectMany(x => Enumerable.Range(0, 4).Select(y => (x, y))).FirstOrDefault(c => !taken.Contains(c), (-1, -1));
            if (free.Item1 >= 0) { (b.Column, b.Row) = free; b.Name = $"{loan.hero} ({loan.memberName})"; mine.Add(b); borrowedNote = $"{loan.hero} Lv {loan.level}, lent by {loan.memberName}, fought with you."; }
        }

        var res = QuickBattleSim.RunMelee(mine, Enemies(lvl), new MeleeSimRequest { Seed = Random.Shared.Next(), MaxRounds = Math.Max(1, lvl.maxRounds) }, heroes.Catalog, heroes.Skills);
        res.Record!.title = $"Stage {lvl.id}";
        res.Record.leftName = db.PlayerName(playerId);
        res.Record.rightName = $"Level {lvl.id}";
        res.Record.backdrop = levelIndex;
        bool won = res.Outcome == SimBattleRunner.Outcome.LeftWon;
        db.LogEvent(playerId, won ? "stage_win" : "stage_lose", levelIndex.ToString());   // the stage funnel (RetentionPlan step 1)
        bool replay = levelIndex <= p.HighestCleared;

        int coins = !won ? 0 : replay ? (int)MathF.Round(FirstClearCoins(levelIndex) * ReplayCoinFactor) : FirstClearCoins(levelIndex);
        int gems = won && !replay ? FirstClearGems(levelIndex) : 0;
        int xp = (int)MathF.Round(LevelXp(levelIndex) * (won ? 1f : LossXpFactor));
        if (coins > 0) db.Grant(playerId, "coins", coins);
        if (gems > 0) db.Grant(playerId, "gems", gems);
        var heroGains = new List<object>();
        foreach (var u in mine.Take(ownCount))
        {
            var before = db.GetHeroes(playerId)?.Progress.FirstOrDefault(x => x.Hero == u.HeroId) ?? default;
            var after = db.AddXp(playerId, u.HeroId!, xp)?.Progress.FirstOrDefault(x => x.Hero == u.HeroId) ?? default;
            heroGains.Add(new { hero = u.HeroId, xp, level = after.Level, levelsGained = Math.Max(0, after.Level - before.Level), atCap = after.Level >= HeroProgression.LevelCap(after.Rarity) });
        }

        // stars: a win, nobody of the team fell, a quick win (Unity CampaignStars.Record); the cleared level
        var stars = Stars(p.StarsJson);
        int bits = 0;
        if (won)
        {
            bool noneFell = res.Record.leftHp.Take(res.Record.left.Count).All(hp => hp > 0);
            bits = 1 | (noneFell ? 2 : 0) | (res.Rounds <= QuickRounds ? 4 : 0);
            while (stars.levels.Count <= levelIndex) stars.levels.Add(0);
            stars.levels[levelIndex] |= bits;
        }
        int highest = won ? Math.Max(p.HighestCleared, levelIndex) : p.HighestCleared;
        db.SetCampaign(playerId, highest, JsonSerializer.Serialize(stars));
        var chapterHeroes = won ? PayChapterHeroes(playerId, highest) : new List<object>();
        if (won) Activity.Report(db, playerId, Activity.CampaignWin);
        QuestRewards.Fought(db, playerId, won);

        return (new
        {
            record = res.Record, won, draw = res.Outcome == SimBattleRunner.Outcome.Draw, replay, rounds = res.Rounds,
            coins, gems, xp, heroes = heroGains, starBits = bits, highestCleared = highest, stars = JsonSerializer.Serialize(stars), borrowed = borrowedNote,
            chapterHeroes,
        }, null);
    }

    /// <summary>A full area's chest (every star of its levels): coins once (Unity CampaignStars.OpenChest).</summary>
    public (int coins, string? error) OpenChest(string playerId, int area)
    {
        if (db.GetProgress(playerId) is not { } p) return (0, "not_ready");
        var stars = Stars(p.StarsJson);
        int first = area * LevelsPerArea, count = Math.Min(LevelsPerArea, Levels.Count - first);
        if (area < 0 || count <= 0) return (0, "invalid_area");
        int Bits(int i) => i < stars.levels.Count ? stars.levels[i] : 0;
        int have = Enumerable.Range(first, count).Sum(i => (Bits(i) & 1) + ((Bits(i) >> 1) & 1) + ((Bits(i) >> 2) & 1));
        if (have < count * StarsPerLevel) return (0, "not_full");
        if (stars.chests.Contains(area) || !db.TryClaim(playerId, "campaign_chest", area.ToString())) return (0, "already_opened");
        stars.chests.Add(area);
        db.SetCampaign(playerId, p.HighestCleared, JsonSerializer.Serialize(stars));
        db.Grant(playerId, "coins", ChestCoins(area));
        return (ChestCoins(area), null);
    }
}
