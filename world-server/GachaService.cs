using System.Text.Json;
/// <summary>Server-side summon rolls (step 4 slice 3).</summary>
sealed class GachaService(GachaPool pool, GachaConfig cfg, GameDatabase db)
{
    static int ShardsPerUnit => HeroProgression.ShardsPerUnit;

    public (bool ok, GachaSummonResponse? body, string? error) Summon(string playerId, GachaSummonRequest req)
    {
        if (!pool.AllowSummon) return (false, null, "summon_disabled");
        if (!db.WalletReady(playerId) || !db.PlayerHeroesSeededPublic(playerId) || db.GetSkills(playerId) == null)
            return (false, null, "not_ready");   // skills too: the reply carries them
        if (req.Pulls is not (1 or 10 or 100)) return (false, null, "invalid_pulls");   // x100: the Shrine's third button (canvas, 2026-12-23)

        // the server's own Shrine level: a changed game can't ask for a lower price
        int expected = SummonCost.PerPull(Town.BuildingLevel(db, playerId, "SummonShrine")) * req.Pulls;
        if (req.CoinCost != expected) return (false, null, "cost_mismatch");
        if (pool.Heroes.Count == 0 && pool.Skills.Count == 0) return (false, null, "empty_pool");

        var (spent, wallet) = db.Spend(playerId, "coins", req.CoinCost);
        if (!spent) return (false, null, "insufficient_coins");

        // the tutorial chooses what its summons give: only an account that is in it may
        // ...and only with the tutorial's own heroes and skill (a changed game can't force a legendary)
        bool tutorial = InTutorial(playerId);
        var allowed = TutorialIds(Civilizations.Of(db, playerId));
        string? Forced(string? id) => tutorial && !string.IsNullOrWhiteSpace(id) && allowed.Contains(id.Trim()) ? id.Trim() : null;
        string? forcedHero = Forced(req.ForcedHero);
        string? forcedHeroShards = Forced(req.ForcedHeroShards);
        string? forcedSkillShards = Forced(req.ForcedSkillShards);

        var results = new List<GachaResultWire>();
        for (int i = 0; i < req.Pulls; i++)
            results.Add(Roll(playerId, ref forcedHero, forcedHeroShards, forcedSkillShards));

        var heroes = db.GetHeroes(playerId);
        var skills = db.GetSkills(playerId);
        Activity.Report(db, playerId, Activity.Summon, results.Count);
        Activity.Report(db, playerId, Activity.CoinsSpent, req.CoinCost);
        return (true, new GachaSummonResponse(wallet!.Value, heroes!.Value, skills!.Value, results), null);
    }

    /// <summary>Summons given as a reward (a milestone's free 10-summon): the usual rolls, nothing spent.</summary>
    public List<GachaResultWire> FreePulls(string playerId, int pulls)
    {
        if (pool.Heroes.Count == 0 && pool.Skills.Count == 0) return [];
        string? none = null;
        var results = Enumerable.Range(0, pulls).Select(_ => Roll(playerId, ref none, null, null)).ToList();
        Activity.Report(db, playerId, Activity.Summon, results.Count);
        return results;
    }

    /// <summary>What the tutorial's summons may give (blueprint onboarding; the game's built-in ones when it has none).
    /// With a civilization: its own three heroes instead of the default ones (a changed game can't pick another civ's).</summary>
    public static HashSet<string> TutorialIds(Civ? civ = null)
    {
        var ids = TutorialDefaults();
        if (civ == null) return ids;
        ids.ExceptWith(Civilizations.TutorialHeroes);   // the default trio is Bharata's: only the player's civ's stay
        ids.UnionWith(civ.tutorial);
        return ids;
    }

    static HashSet<string> TutorialDefaults()
    {
        var ids = new HashSet<string> { "Hanuman", "Ganesha", "Vishnu", "20_WarCry" };   // Onboarding.Legacy*Id
        if (Blueprint.Root is not { } root || !root.TryGetProperty("onboarding", out var o) || o.ValueKind != JsonValueKind.Object) return ids;
        foreach (var key in new[] { "firstHeroId", "secondHeroId", "thirdHeroId", "firstSkillId" })
            if (o.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } id) ids.Add(id.Trim());
        if (o.TryGetProperty("gachaPulls", out var pulls) && pulls.ValueKind == JsonValueKind.Array)
            foreach (var p in pulls.EnumerateArray())
                if (p.ValueKind == JsonValueKind.Object && p.TryGetProperty("forcedId", out var f) && f.ValueKind == JsonValueKind.String && f.GetString() is { Length: > 0 } fid)
                    ids.Add(fid.Trim());
        return ids;
    }

    /// <summary>The tutorial ends with two heroes, and its end starts the new player's tasks.</summary>
    bool InTutorial(string playerId) => InTutorialPublic(db, playerId);
    public static bool InTutorialPublic(GameDatabase db, string playerId) => db.NewPlayerRun(playerId) == null && (db.GetHeroes(playerId)?.Owned.Count ?? 0) <= 2;

    GachaResultWire Roll(string playerId, ref string? forcedHero, string? forcedHeroShards, string? forcedSkillShards)
    {
        if (!string.IsNullOrEmpty(forcedHeroShards) && pool.Heroes.Contains(forcedHeroShards))
        {
            db.GrantShards(playerId, forcedHeroShards, 1);
            return new GachaResultWire("HeroShards", forcedHeroShards, null, 1, false, false);
        }
        if (!string.IsNullOrEmpty(forcedSkillShards) && pool.Skills.Contains(forcedSkillShards))
        {
            db.GrantSkillShards(playerId, forcedSkillShards, 1);
            return new GachaResultWire("SkillShards", null, forcedSkillShards, 1, false, false);
        }

        bool anyHero = pool.Heroes.Count > 0;
        bool anySkill = pool.Skills.Count > 0;
        string kind;
        if (!string.IsNullOrEmpty(forcedHero) && pool.Heroes.Contains(forcedHero))
            kind = "Hero";
        else
        {
            kind = RollKind(anyHero, anySkill);
            forcedHero = null;
        }

        if (kind == "Hero")
        {
            string id = forcedHero ?? PickHero(playerId);
            forcedHero = null;
            return Hero(playerId, id);
        }
        return kind == "Skill" ? Skill(playerId) : kind == "HeroShards" ? HeroShards(playerId, PickHero(playerId)) : SkillShards(playerId);
    }

    /// <summary>A hero for a summon: the player's civilization gets its patron share of them (Docs/Civilizations.md), the
    /// rest from the whole pool as before.</summary>
    string PickHero(string playerId)
    {
        var civ = Civilizations.Of(db, playerId);
        if (civ != null && Random.Shared.Next(100) < Civilizations.PatronShare)
        {
            var mine = pool.Heroes.Where(h => Civilizations.Owns(civ, h)).ToList();
            if (mine.Count > 0) return Pick(mine);
        }
        return Pick(pool.Heroes);
    }

    /// <summary>A whole hero, or its shards for who owns it.</summary>
    GachaResultWire Hero(string playerId, string id)
    {
        if (!db.OwnsHero(playerId, id))
        {
            db.GrantHero(playerId, id);
            return new GachaResultWire("Hero", id, null, 1, true, false);
        }
        db.GrantShards(playerId, id, ShardsPerUnit);
        return new GachaResultWire("Hero", id, null, ShardsPerUnit, false, true);
    }

    GachaResultWire Skill(string playerId)
    {
        string id = Pick(pool.Skills);
        if (!db.OwnsSkill(playerId, id))
        {
            db.GrantSkill(playerId, id);
            return new GachaResultWire("Skill", null, id, 1, true, false);
        }
        db.GrantSkillShards(playerId, id, ShardsPerUnit);
        return new GachaResultWire("Skill", null, id, ShardsPerUnit, false, true);
    }

    int Shards() => Random.Shared.Next(cfg.ShardsMin, cfg.ShardsMax + 1);

    GachaResultWire HeroShards(string playerId, string id)
    {
        int n = Shards();
        db.GrantShards(playerId, id, n);
        return new GachaResultWire("HeroShards", id, null, n, false, false);
    }

    GachaResultWire SkillShards(string playerId)
    {
        string id = Pick(pool.Skills);
        int n = Shards();
        db.GrantSkillShards(playerId, id, n);
        return new GachaResultWire("SkillShards", null, id, n, false, false);
    }

    // ---------------------------------------------------------------- the summon festival

    /// <summary>Summons on the festival's banner. count: summons since its hero last came, moved on here.</summary>
    public (GachaSummonResponse? body, string? error) Festival(string playerId, int pulls, FestivalConfig c, ref int count)
    {
        if (!pool.AllowSummon || pool.Heroes.Count == 0 || pool.Skills.Count == 0) return (null, "Summoning is closed for now");
        if (!db.WalletReady(playerId) || !db.PlayerHeroesSeededPublic(playerId)) return (null, "Your account isn't ready yet");
        if (pulls is not (1 or 10)) return (null, "Summon 1 or 10 at a time");
        int cost = SummonCost.PerPull(Town.BuildingLevel(db, playerId, "SummonShrine")) * pulls;
        var (spent, wallet) = db.Spend(playerId, "coins", cost);
        if (!spent) return (null, "Not enough coins");
        var results = new List<GachaResultWire>();
        for (int i = 0; i < pulls; i++) results.Add(FestivalRoll(playerId, c, ref count));
        Activity.Report(db, playerId, Activity.Summon, pulls);
        Activity.Report(db, playerId, Activity.CoinsSpent, cost);
        return (new GachaSummonResponse(wallet!.Value, db.GetHeroes(playerId)!.Value, db.GetSkills(playerId)!.Value, results), null);
    }

    GachaResultWire FestivalRoll(string playerId, FestivalConfig c, ref int count)
    {
        double roll = Random.Shared.NextDouble() * 100;
        if (++count >= c.guarantee || (roll -= c.heroRate) < 0) { count = 0; return Hero(playerId, c.hero!); }
        if ((roll -= c.otherRate) < 0) return Hero(playerId, Other(c));
        if ((roll -= c.skillRate) < 0) return Skill(playerId);
        if ((roll -= c.heroShardRate) < 0) return HeroShards(playerId, Random.Shared.NextDouble() * 100 < c.ownShards ? c.hero! : Other(c));
        return SkillShards(playerId);
    }

    string Other(FestivalConfig c) => pool.Heroes.Where(h => h != c.hero).ToList() is { Count: > 0 } rest ? Pick(rest) : c.hero!;

    /// <summary>What the player may read before paying: every chance of the festival beside the usual one, in percent.</summary>
    public IEnumerable<object> Chances(FestivalConfig c)
    {
        float all = cfg.HeroWeight + cfg.SkillWeight + cfg.HeroShardWeight + cfg.SkillShardWeight, k = all > 0f ? 100f / all : 0f;
        int others = pool.Heroes.Count(h => h != c.hero), total = Math.Max(1, pool.Heroes.Count);
        float usual = pool.Heroes.Contains(c.hero!) ? cfg.HeroWeight * k / total : 0f;
        object Row(string kind, float festival, float normal, int n = 0) => new { kind, festival, normal, count = n };
        return
        [
            Row("hero", c.heroRate, usual), Row("others", c.otherRate, cfg.HeroWeight * k - usual, others), Row("skill", c.skillRate, cfg.SkillWeight * k), Row("heroShards", c.heroShardRate, cfg.HeroShardWeight * k, (int)c.ownShards),
            Row("skillShards", 100f - c.heroRate - c.otherRate - c.skillRate - c.heroShardRate, cfg.SkillShardWeight * k),
        ];
    }

    string RollKind(bool anyHero, bool anySkill)
    {
        float h = anyHero ? cfg.HeroWeight : 0f;
        float s = anySkill ? cfg.SkillWeight : 0f;
        float hs = anyHero ? cfg.HeroShardWeight : 0f;
        float ss = anySkill ? cfg.SkillShardWeight : 0f;
        float total = h + s + hs + ss;
        if (total <= 0f) return anyHero ? "HeroShards" : "SkillShards";
        float roll = (float)Random.Shared.NextDouble() * total;
        if ((roll -= h) < 0f) return "Hero";
        if ((roll -= s) < 0f) return "Skill";
        if ((roll -= hs) < 0f) return "HeroShards";
        return anySkill ? "SkillShards" : "HeroShards";
    }

    static string Pick(IReadOnlyList<string> ids) => ids[Random.Shared.Next(ids.Count)];

    public sealed record GachaSummonRequest(
        int Pulls,
        int CoinCost,
        int ShrineLevel,
        string? ForcedHero,
        string? ForcedHeroShards,
        string? ForcedSkillShards);

    public sealed record GachaResultWire(
        string Kind,
        string? HeroId,
        string? SkillId,
        int Amount,
        bool IsNew,
        bool Duplicate);

    public sealed record GachaSummonResponse(
        GameDatabase.WalletRow Wallet,
        GameDatabase.HeroesSnapshot Heroes,
        GameDatabase.SkillsSnapshot Skills,
        List<GachaResultWire> Results);
}