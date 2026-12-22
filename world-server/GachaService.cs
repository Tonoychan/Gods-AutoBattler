/// <summary>Server-side summon rolls (step 4 slice 3).</summary>
sealed class GachaService(GachaPool pool, GachaConfig cfg, GameDatabase db)
{
    static int ShardsPerUnit => HeroProgression.ShardsPerUnit;

    public (bool ok, GachaSummonResponse? body, string? error) Summon(string playerId, GachaSummonRequest req)
    {
        if (!pool.AllowSummon) return (false, null, "summon_disabled");
        if (!db.WalletReady(playerId) || !db.PlayerHeroesSeededPublic(playerId))
            return (false, null, "not_ready");
        if (req.Pulls is < 1 or > 10) return (false, null, "invalid_pulls");

        int expected = SummonCost.PerPull(req.ShrineLevel) * req.Pulls;
        if (req.CoinCost != expected) return (false, null, "cost_mismatch");
        if (pool.Heroes.Count == 0 && pool.Skills.Count == 0) return (false, null, "empty_pool");

        var (spent, wallet) = db.Spend(playerId, "coins", req.CoinCost);
        if (!spent) return (false, null, "insufficient_coins");

        string? forcedHero = string.IsNullOrWhiteSpace(req.ForcedHero) ? null : req.ForcedHero.Trim();
        string? forcedHeroShards = string.IsNullOrWhiteSpace(req.ForcedHeroShards) ? null : req.ForcedHeroShards.Trim();
        string? forcedSkillShards = string.IsNullOrWhiteSpace(req.ForcedSkillShards) ? null : req.ForcedSkillShards.Trim();

        var results = new List<GachaResultWire>();
        for (int i = 0; i < req.Pulls; i++)
            results.Add(Roll(playerId, ref forcedHero, forcedHeroShards, forcedSkillShards));

        var heroes = db.GetHeroes(playerId);
        var skills = db.GetSkills(playerId);
        Activity.Report(db, playerId, Activity.Summon, results.Count);
        Activity.Report(db, playerId, Activity.CoinsSpent, req.CoinCost);
        return (true, new GachaSummonResponse(wallet!.Value, heroes!.Value, skills!.Value, results), null);
    }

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

        switch (kind)
        {
            case "Hero":
            {
                string id = forcedHero ?? Pick(pool.Heroes);
                forcedHero = null;
                bool owned = db.OwnsHero(playerId, id);
                if (!owned)
                {
                    db.GrantHero(playerId, id);
                    return new GachaResultWire("Hero", id, null, 1, true, false);
                }
                db.GrantShards(playerId, id, ShardsPerUnit);
                return new GachaResultWire("Hero", id, null, ShardsPerUnit, false, true);
            }
            case "Skill":
            {
                string id = Pick(pool.Skills);
                bool owned = db.OwnsSkill(playerId, id);
                if (!owned)
                {
                    db.GrantSkill(playerId, id);
                    return new GachaResultWire("Skill", null, id, 1, true, false);
                }
                db.GrantSkillShards(playerId, id, ShardsPerUnit);
                return new GachaResultWire("Skill", null, id, ShardsPerUnit, false, true);
            }
            case "HeroShards":
            {
                string id = Pick(pool.Heroes);
                int n = Random.Shared.Next(cfg.ShardsMin, cfg.ShardsMax + 1);
                db.GrantShards(playerId, id, n);
                return new GachaResultWire("HeroShards", id, null, n, false, false);
            }
            default:
            {
                string id = Pick(pool.Skills);
                int n = Random.Shared.Next(cfg.ShardsMin, cfg.ShardsMax + 1);
                db.GrantSkillShards(playerId, id, n);
                return new GachaResultWire("SkillShards", null, id, n, false, false);
            }
        }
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