using System.Text.Json;
using Result = GachaService.GachaResultWire;

/// <summary>
/// Pays a reward of the blueprint's catalog (rewardCatalog) on the server, as Unity BlueprintRewards does on the device
/// (Docs/ServerRewards.md): coins, gems, a hero (its shards when owned), a skill, shards (random when the entry names
/// none), the month's hero. Kinds the device only shows (alliance coins, xp scrolls, upgrade stones) pay nothing here.
/// </summary>
static class ServerRewards
{
    /// <summary>The heroes a reward may pick from: the blueprint's live ones, as the game's catalog (sorted like it).</summary>
    public static List<string> LiveHeroes() => Ids("heroes", e => e.TryGetProperty("live", out var l) && l.ValueKind == JsonValueKind.True);
    public static List<string> Skills() => Ids("skills", _ => true);

    static List<string> Ids(string list, Func<JsonElement, bool> keep)
    {
        var ids = new List<string>();
        if (Blueprint.Root is { } root && root.TryGetProperty(list, out var arr) && arr.ValueKind == JsonValueKind.Array)
            foreach (var e in arr.EnumerateArray())
                if (e.ValueKind == JsonValueKind.Object && keep(e) && Str(e, "id") is { Length: > 0 } id) ids.Add(id);
        ids.Sort(StringComparer.Ordinal);
        return ids;
    }

    static string Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : "";
    static int Int(JsonElement e, string name, int fallback) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : fallback;
    public static JsonElement? Section(string name) => Blueprint.Root is { } r && r.TryGetProperty(name, out var s) && s.ValueKind == JsonValueKind.Object ? s : null;

    /// <summary>The month's hero (Unity BlueprintSignIn.MonthHero): the live heroes by name, from a start hero, one a month.</summary>
    public static string? MonthHero(DateTime when)
    {
        var heroes = LiveHeroes();
        if (heroes.Count == 0) return null;
        var s = Section("signIn");
        string startId = s is { } c ? Str(c, "monthHeroStartId") : "Athena";
        int year = s is { } y ? Int(y, "monthHeroAnchorYear", 2026) : 2026, month = s is { } m ? Int(m, "monthHeroAnchorMonth", 12) : 12;
        int start = Math.Max(0, heroes.IndexOf(startId));
        int months = (when.Year - year) * 12 + (when.Month - month);
        return heroes[((start + months) % heroes.Count + heroes.Count) % heroes.Count];
    }

    public static int OwnedHeroShards => Section("signIn") is { } s ? Math.Max(1, Int(s, "ownedHeroShards", HeroProgression.ShardsPerUnit)) : HeroProgression.ShardsPerUnit;

    /// <summary>Pays one catalog reward; null when the id is unknown or the kind pays nothing on the server.</summary>
    /// <param name="featured">The Arena week's hero, for an "arenaFeaturedHero" entry that names none.</param>
    /// <summary>A catalog reward of type "summon": how many free pulls (paid by the caller through GachaService, as they're
    /// several results); 0 for any other reward.</summary>
    public static int SummonPulls(string rewardId) =>
        Blueprint.Root is { } root && root.TryGetProperty("rewardCatalog", out var cat) && cat.ValueKind == JsonValueKind.Array
        && cat.EnumerateArray().FirstOrDefault(x => x.ValueKind == JsonValueKind.Object && Str(x, "id") == rewardId) is { ValueKind: JsonValueKind.Object } e
        && Str(e, "type").Equals("summon", StringComparison.OrdinalIgnoreCase) ? Math.Clamp(Int(e, "amount", 1), 1, 100) : 0;

    public static Result? Pay(GameDatabase db, string playerId, string rewardId, DateTime now, string? featured = null)
    {
        if (Blueprint.Root is not { } root || !root.TryGetProperty("rewardCatalog", out var cat) || cat.ValueKind != JsonValueKind.Array) return null;
        var e = cat.EnumerateArray().FirstOrDefault(x => x.ValueKind == JsonValueKind.Object && Str(x, "id") == rewardId);
        if (e.ValueKind != JsonValueKind.Object) return null;
        int amount = Math.Max(1, Int(e, "amount", 1));
        string Pick(List<string> from, string named) => named.Length > 0 ? named : from.Count > 0 ? from[Random.Shared.Next(from.Count)] : "";
        switch (Str(e, "type").ToLowerInvariant())
        {
            case "coins": db.Grant(playerId, "coins", amount); return new("Coins", null, null, amount, false, false);
            case "gems": db.Grant(playerId, "gems", amount); return new("Gems", null, null, amount, false, false);
            case "hero": return Hero(db, playerId, Str(e, "heroId"), HeroProgression.ShardsPerUnit);
            case "arenafeaturedhero":
                string fh = Str(e, "heroId").Length > 0 ? Str(e, "heroId") : featured ?? "";
                return fh.Length > 0 ? Hero(db, playerId, fh, HeroProgression.ShardsPerUnit) : null;
            case "monthhero": return MonthHero(now) is { } mh ? Hero(db, playerId, mh, OwnedHeroShards) : null;
            case "monthheroshards": return MonthHero(now) is { } ms ? Shards(db, playerId, ms, amount) : null;
            case "heroshards": return Pick(LiveHeroes(), Str(e, "heroId")) is { Length: > 0 } h ? Shards(db, playerId, h, amount) : null;
            case "skill":
                string skill = Str(e, "skillId");
                if (skill.Length == 0) return null;
                bool isNew = !db.OwnsSkill(playerId, skill);
                if (isNew) db.GrantSkill(playerId, skill); else db.GrantSkillShards(playerId, skill, HeroProgression.ShardsPerUnit);
                return isNew ? new("Skill", null, skill, 1, true, false) : new("SkillShards", null, skill, HeroProgression.ShardsPerUnit, false, true);
            case "skillshards":
                string ss = Pick(Skills(), Str(e, "skillId"));
                if (ss.Length == 0) return null;
                db.GrantSkillShards(playerId, ss, amount);
                return new("SkillShards", null, ss, amount, false, false);
            default: return null;   // alliance coins, xp scrolls, upgrade stones: not paid here
        }
    }

    static Result Hero(GameDatabase db, string playerId, string heroId, int ownedShards)
    {
        if (!db.OwnsHero(playerId, heroId)) { db.GrantHero(playerId, heroId); return new("Hero", heroId, null, 1, true, false); }
        db.GrantShards(playerId, heroId, ownedShards);
        return new("HeroShards", heroId, null, ownedShards, false, true);
    }

    static Result Shards(GameDatabase db, string playerId, string heroId, int n) { db.GrantShards(playerId, heroId, n); return new("HeroShards", heroId, null, n, false, false); }
}

/// <summary>
/// The monthly sign-in calendar on the server (Unity PlayerSignIn): day N on the Nth of the player's month, a missed day
/// for coins, each day once. The device sends its offset from UTC, so the day turns at the player's midnight; more
/// than 14 hours either way isn't a real time zone.
/// </summary>
static class SignInRewards
{
    public const string Source = "signin";
    const int LegacyMakeUpCost = 2000;

    public static DateTime LocalNow(int tzMinutes) => EventClock.Now.AddMinutes(Math.Clamp(tzMinutes, -14 * 60, 14 * 60));
    static string Month(DateTime local) => local.ToString("yyyy-MM");

    public static List<int> ClaimedDays(GameDatabase db, string playerId, DateTime local) =>
        db.Claimed(playerId, Source, Month(local) + ":").Select(k => int.TryParse(k[8..], out int d) ? d : 0).Where(d => d > 0).ToList();

    public static (List<Result>? rewards, string? error) Claim(GameDatabase db, string playerId, int day, int tzMinutes)
    {
        var local = LocalNow(tzMinutes);
        var cfg = ServerRewards.Section("signIn");
        var days = cfg is { } c && c.TryGetProperty("dayRewardIds", out var ids) && ids.ValueKind == JsonValueKind.Array
            ? ids.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() ?? "" : "").ToList() : [];
        if (days.Count == 0) return (null, "signin_off");
        if (day < 1 || day > days.Count) return (null, "invalid_day");
        if (day > local.Day) return (null, "not_yet");
        string key = $"{Month(local)}:{day:00}";
        bool makeUp = day < local.Day;
        int cost = cfg is { } m && m.TryGetProperty("makeUpCost", out var mc) && mc.TryGetInt32(out int n) ? Math.Max(0, n) : LegacyMakeUpCost;
        if (makeUp && (db.GetWallet(playerId)?.Coins ?? 0) < cost) return (null, "insufficient_coins");
        if (!db.TryClaim(playerId, Source, key)) return (null, "already_claimed");
        if (makeUp && !db.Spend(playerId, "coins", cost).ok) { db.Unclaim(playerId, Source, key); return (null, "insufficient_coins"); }
        var paid = ServerRewards.Pay(db, playerId, days[day - 1], local);
        return (paid == null ? [] : [paid], null);
    }
}

/// <summary>
/// The 7-day beginner login (Docs/RetentionPlan.md step 4): one reward a day for an account's first seven days of play,
/// from the blueprint's beginnerLogin.dayRewardIds (reward catalog ids). One claim per local day; a missed day loses
/// nothing (the next claim is the next day's reward); over after seven. Claim keys: "d{day}:{yyyyMMdd}".
/// </summary>
static class BeginnerLogin
{
    public const string Source = "beginner";

    public static List<string> DayRewardIds()
    {
        var cfg = ServerRewards.Section("beginnerLogin");
        if (cfg is not { } c || (c.TryGetProperty("enabled", out var en) && en.ValueKind == JsonValueKind.False)) return [];
        return c.TryGetProperty("dayRewardIds", out var ids) && ids.ValueKind == JsonValueKind.Array
            ? ids.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() ?? "" : "").ToList() : [];
    }

    public sealed record Entry(string id, string type, int amount, string heroId, string skillId);
    public sealed record State(int claimed, int days, bool canClaim, bool done, List<string> rewardIds, List<Entry> rewards);

    /// <summary>The catalog entries behind the days (the game shows them even when its own catalog copy lacks them).</summary>
    static List<Entry> Entries(List<string> ids)
    {
        var list = new List<Entry>();
        if (Blueprint.Root is not { } root || !root.TryGetProperty("rewardCatalog", out var cat) || cat.ValueKind != JsonValueKind.Array) return list;
        foreach (var id in ids)
        {
            var e = cat.EnumerateArray().FirstOrDefault(x => x.ValueKind == JsonValueKind.Object && x.TryGetProperty("id", out var i) && i.GetString() == id);
            if (e.ValueKind != JsonValueKind.Object) continue;
            string S(string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
            list.Add(new Entry(id, S("type"), e.TryGetProperty("amount", out var a) && a.TryGetInt32(out int n) ? n : 1, S("heroId"), S("skillId")));
        }
        return list;
    }

    public static State Of(GameDatabase db, string playerId, DateTime local)
    {
        var ids = DayRewardIds();
        var keys = db.Claimed(playerId, Source, "d");
        bool today = keys.Any(k => k.EndsWith(":" + local.ToString("yyyyMMdd")));
        bool done = ids.Count == 0 || keys.Count >= ids.Count;
        return new State(keys.Count, ids.Count, !done && !today, done, ids, Entries(ids));
    }

    public static (List<Result>? rewards, string? error) Claim(GameDatabase db, string playerId, DateTime local)
    {
        var st = Of(db, playerId, local);
        if (st.days == 0) return (null, "beginner_off");
        if (st.done) return (null, "done");
        if (!st.canClaim) return (null, "come_back_tomorrow");
        int day = st.claimed + 1;
        if (!db.TryClaim(playerId, Source, $"d{day}:{local:yyyyMMdd}")) return (null, "already_claimed");
        var paid = ServerRewards.Pay(db, playerId, st.rewardIds[day - 1], local);
        return (paid == null ? [] : [paid], null);
    }
}

/// <summary>
/// The tutorial's gifts on the server (Unity TownController / Onboarding), each once an account: the start coins, the
/// coins for two x10 summons, the end's Food and Wood, and Level 0's prize (the third hero, coins, XP for the team; its
/// fight is still the device's until campaign fights move to the server, Docs/ServerRewards.md step 2). A tutorial
/// summon may top the coins up to its price, once per step and only while the account is in the tutorial. Also once:
/// the Welcome letter's gift (Unity PlayerMail.Welcome) and the start's Food, Wood and Stone (TownController
/// GrantStartingResources: Stone too for a player past the tutorial, who had it by Mail).
/// </summary>
static class TutorialRewards
{
    public const string Source = "tutorial";
    public const int FinishGift = 2000;   // Unity TownController.TutorialGift
    public const int WelcomeCoins = 1000, WelcomeResources = 1000;   // Unity PlayerMail
    public const int StartFoodWood = 5000, StartStone = 2000;         // Unity TownController.GrantStartingResources

    public static string FirstSkill => OnboardingId("firstSkillId", "20_WarCry");
    public static int Level0Coins => Onboarding("level0Coins", 500);

    static int Onboarding(string name, int fallback) =>
        ServerRewards.Section("onboarding") is { } o && o.TryGetProperty(name, out var v) && v.TryGetInt32(out int n) ? Math.Max(0, n) : fallback;
    static string OnboardingId(string name, string fallback) =>
        ServerRewards.Section("onboarding") is { } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s.Trim() : fallback;

    public static (List<Result>? rewards, string? error) Claim(GameDatabase db, string playerId, string gift, int step, int pulls, List<string>? team)
    {
        int perPull = SummonCost.PerPull(Town.BuildingLevel(db, playerId, "SummonShrine"));
        string key = gift == "topup" ? $"topup:{step}" : gift;
        if (gift is not ("start_coins" or "summon_coins" or "finish_gift" or "level0" or "topup" or "welcome_mail" or "start_resources")) return (null, "invalid_gift");
        if (gift == "topup" && (pulls is not (1 or 10) || !GachaService.InTutorialPublic(db, playerId))) return (null, "not_in_tutorial");
        int topUp = gift == "topup" ? Math.Max(0, perPull * pulls - (db.GetWallet(playerId)?.Coins ?? 0)) : 0;
        if (gift == "topup" && topUp == 0) return ([], null);   // enough coins already: nothing to give, the step stays open
        if (!db.TryClaim(playerId, Source, key)) return (null, "already_claimed");
        var paid = new List<Result>();
        void Pay(string kind, string wire, int n) { if (n <= 0) return; db.Grant(playerId, kind, n); paid.Add(new(wire, null, null, n, false, false)); }
        void Coins(int n) => Pay("coins", "Coins", n);
        switch (gift)
        {
            case "start_coins": Coins(Onboarding("startCoins", 200)); break;
            case "summon_coins": Coins(perPull * 10 * 2); break;
            case "topup": Coins(topUp); break;
            case "finish_gift":
                Pay("food", "Food", FinishGift); Pay("wood", "Wood", FinishGift);
                NewPlayer.StartAfterTutorial(db, playerId, EventClock.Now);   // the server's own end of the tutorial
                break;
            case "welcome_mail": Coins(WelcomeCoins); Pay("food", "Food", WelcomeResources); Pay("wood", "Wood", WelcomeResources); break;
            case "start_resources":
                Pay("food", "Food", StartFoodWood); Pay("wood", "Wood", StartFoodWood);
                if (!GachaService.InTutorialPublic(db, playerId)) Pay("stone", "Stone", StartStone);
                break;
            case "level0":
                // the player's civilization's third hero (Docs/Civilizations.md), else the blueprint's / built-in one
                string third = Civilizations.Of(db, playerId)?.tutorial is { Count: > 2 } trio ? trio[2] : OnboardingId("thirdHeroId", "Vishnu");
                bool isNew = !db.OwnsHero(playerId, third);
                db.GrantHero(playerId, third);   // owned already: its shards, as on the device
                paid.Add(isNew ? new("Hero", third, null, 1, true, false) : new("HeroShards", third, null, HeroProgression.ShardsPerUnit, false, true));
                Coins(Onboarding("level0Coins", 500));
                int xp = Onboarding("level0XpPerHero", 100);
                foreach (var h in (team ?? []).Distinct().Take(5))
                    if (db.OwnsHero(playerId, h)) db.AddXp(playerId, h, xp);   // a hero the player doesn't own gets nothing
                break;
        }
        return (paid, null);
    }
}

/// <summary>
/// A blueprint with the tutorial off (featureFlags.allowTutorial false, e.g. Development): what the tutorial gives comes
/// in one Welcome letter instead, once, when a new player picks their civilization: its three starting heroes, the
/// first skill, Level 0's coins and the finish gift. The new player's 7 days start then, as the tutorial's end would.
/// The tutorial's own finish and Level 0 gifts are marked claimed, so nothing is paid twice if it's switched back on.
/// </summary>
static class SkippedTutorial
{
    public const string Key = "skipped_mail";
    public const string Title = "Your first heroes";
    public const string Body = "Welcome! The tutorial is off here, so its gifts come in this letter: your civilization's three heroes, a skill and a start on coins, Food and Wood. Claim them, then head to the Campaign.";

    public static bool TutorialOff => !Blueprint.On(true, "featureFlags", "allowTutorial");

    /// <summary>
    /// The player skipped the tutorial halfway (user 2027-01-02): what it hasn't given yet comes in one letter (the civ's
    /// heroes not owned, the first skill, Level 0's coins, the finish gift) and the 7 days start. Null, or why not.
    /// </summary>
    public static string? SkipNow(GameDatabase db, EventBoards boards, string playerId)
    {
        if (db.Claimed(playerId, TutorialRewards.Source, "finish_gift").Contains("finish_gift")) return "tutorial_done";
        if (!db.TryClaim(playerId, TutorialRewards.Source, Key)) return "already_skipped";
        var rewards = new List<EventReward>();
        foreach (var h in Civilizations.Of(db, playerId)?.tutorial ?? ["Hanuman", "Ganesha", "Vishnu"])
            if (!db.OwnsHero(playerId, h)) rewards.Add(new EventReward("hero", 1, h));
        if (!db.OwnsSkill(playerId, TutorialRewards.FirstSkill)) rewards.Add(new EventReward("skill", 1, TutorialRewards.FirstSkill));
        if (db.TryClaim(playerId, TutorialRewards.Source, "level0")) rewards.Add(new EventReward("coins", TutorialRewards.Level0Coins));
        if (db.TryClaim(playerId, TutorialRewards.Source, "finish_gift"))
        {
            rewards.Add(new EventReward("food", TutorialRewards.FinishGift));
            rewards.Add(new EventReward("wood", TutorialRewards.FinishGift));
        }
        boards.MailHeld(playerId, Title, "You skipped the tutorial, so what it still had for you is in this letter. Claim it, then head to the Campaign.", rewards);
        NewPlayer.StartAfterTutorial(db, playerId, EventClock.Now);
        db.Track(playerId, Analytics.Achievements, "achievement", "tutorial_skipped");
        return null;
    }

    public static void MailIfSkipped(GameDatabase db, EventBoards boards, string playerId, Civ civ)
    {
        if (!TutorialOff || (db.GetHeroes(playerId)?.Owned.Count ?? 0) > 0) return;   // heroes already: they played it
        if (!db.TryClaim(playerId, TutorialRewards.Source, Key)) return;
        db.TryClaim(playerId, TutorialRewards.Source, "finish_gift");
        db.TryClaim(playerId, TutorialRewards.Source, "level0");
        var rewards = civ.tutorial.Select(h => new EventReward("hero", 1, h)).ToList();
        rewards.Add(new EventReward("skill", 1, TutorialRewards.FirstSkill));
        rewards.Add(new EventReward("coins", TutorialRewards.Level0Coins));
        rewards.Add(new EventReward("food", TutorialRewards.FinishGift));
        rewards.Add(new EventReward("wood", TutorialRewards.FinishGift));
        boards.MailHeld(playerId, Title, Body, rewards);
        NewPlayer.StartAfterTutorial(db, playerId, EventClock.Now);
    }
}

/// <summary>The Town Hall's gems for each feature it unlocks (Unity TownFeatures.Claim), once each, only once open.</summary>
static class TownHallRewards
{
    public const string Source = "townhall";
    public const int UnlockGems = 10;   // Unity TownFeatures.UnlockGems

    public static (List<Result>? rewards, string? error) Claim(GameDatabase db, string playerId, string feature)
    {
        if (!Town.KnownFeature(feature)) return (null, "invalid_feature");
        if (!Town.FeatureOpenFor(db, playerId, feature)) return (null, "not_open");
        if (!db.TryClaim(playerId, Source, feature)) return (null, "already_claimed");
        db.Track(playerId, Analytics.Achievements, "achievement", $"town_hall_feature:{feature}");
        db.Grant(playerId, "gems", UnlockGems);
        return ([new("Gems", null, null, UnlockGems, false, false)], null);
    }

    public static List<string> Claimed(GameDatabase db, string playerId) => db.Claimed(playerId, Source, "");
}
