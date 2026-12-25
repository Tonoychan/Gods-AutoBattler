using System;
using System.Collections.Generic;
using UnityEngine;

public enum MailKind { System, Alliance, Report }

/// <summary>A reward waiting in a mail. Kind is a RewardKind; id is the hero or skill asset name.</summary>
[Serializable]
public class MailAttachment
{
    public RewardKind kind;
    public string id;
    public int amount;

    public static MailAttachment From(RewardItem r) => new MailAttachment
    {
        kind = r.kind,
        amount = r.amount,
        id = r.hero != null ? r.hero.name : r.skill != null ? r.skill.name : r.id,
    };

    /// <summary>For the tiles: hero or skill looked up in the catalog.</summary>
    public RewardItem ToItem()
    {
        var cat = GameCatalog.Instance;
        var item = new RewardItem { kind = kind, amount = amount, id = id };
        if (cat != null && !string.IsNullOrEmpty(id))
        {
            if (kind == RewardKind.HeroShards || kind == RewardKind.Hero) item.hero = cat.Hero(id);
            if (kind == RewardKind.SkillShards || kind == RewardKind.Skill) item.skill = cat.Skill(id);
        }
        return item;
    }
}

/// <summary>One hero in a battle report.</summary>
[Serializable]
public class ReportHero
{
    public string hero;
    public int level;
    public int damage;
    public bool fell;
}

[Serializable]
public class ReportSide
{
    public string name;
    public int power;
    public List<ReportHero> heroes = new List<ReportHero>();
}

/// <summary>One squad of a rally, in fighting order: whose it was (hero = their avatar) and its damage to the boss.</summary>
[Serializable]
public class RallySquad
{
    public string name, hero;
    public bool me;
    public int power;
    public long damage;
    /// <summary>This squad's fight, for Replays.Watch; "" = none.</summary>
    public string replay;
}

/// <summary>A fight result in the Reports tab. Simulated defences (fights that ran while you were away) have no damage.</summary>
[Serializable]
public class MailReport
{
    public enum Outcome { Win, Loss, Draw, DefenceHeld, DefenceLost }

    public string mode;          // "Arena", "Ranked", "Unranked", "Tournament"
    public Outcome outcome;
    public string opponent;
    public string opponentHero;  // the face on the row
    public bool pve;             // a beast or Coin Point, not a player: its face opens no Player card
    public string delta;         // "+5", "-14 ELO"
    public int round, maxRounds;
    public bool simulated;
    public ReportSide mine = new ReportSide();
    public ReportSide theirs = new ReportSide();
    /// <summary>Everything the fight gave (shown only: the player already has it).</summary>
    public List<MailAttachment> rewards = new List<MailAttachment>();
    public List<RallySquad> rally = new List<RallySquad>();   // a rally's squads; empty for other fights
    /// <summary>The fight, for Replays.Watch; "" = none was kept (a rally has one per squad).</summary>
    public string replay;
    /// <summary>In the recorded fight the player's team stands on the right (some defences).</summary>
    public bool mineRight;
    public string info;          // more of what happened: Honor, XP, heroes down

    public bool Good => outcome == Outcome.Win || outcome == Outcome.DefenceHeld;
}

[Serializable]
public class MailItem
{
    public string id;
    public MailKind kind;
    public string title;
    public string body;
    public string from;
    public string tag;           // short chip on alliance mail ("WAR", "BOSS")
    public long sent;            // UTC ticks
    public bool read;
    public bool claimed;
    /// <summary>The items were given before the mail came: shown, nothing to claim.</summary>
    public bool received;
    /// <summary>Signed in, the server pays this mail's gift (a TutorialGifts key, e.g. "welcome_mail"); empty = the device gives it.</summary>
    public string claimKey;
    public List<MailAttachment> items = new List<MailAttachment>();
    public MailReport report;
    /// <summary>A Hamsa's scout report (Reports tab); empty target = not a scout report.</summary>
    public ScoutReport scout;
    public bool IsScout => scout != null && scout.Has;

    public bool HasRewards => items != null && items.Count > 0;
    public bool Claimable => HasRewards && !claimed;
    public DateTime Sent => new DateTime(sent, DateTimeKind.Utc);
}

/// <summary>
/// The player's mailbox: System (game messages and rewards), Alliance (wars, bosses, members) and Reports (fights).
/// Saved in PlayerPrefs. Mail is kept for 30 days; at most 50 reports are kept. Rewards are given on Claim.
/// </summary>
[Serializable]
public class PlayerMail
{
    const string Key = "player.mail";
    public const int KeepDays = 30;
    public const int MaxReports = 50;
    public const int WelcomeCoins = 1000, WelcomeResources = 1000;

    public List<MailItem> mail = new List<MailItem>();
    public bool welcomed;
    public int nextId;

    public static event Action Changed;

    static PlayerMail current;
    public static PlayerMail Current
    {
        get
        {
            if (current == null) { current = Load(); current.Tidy(); }
            return current;
        }
    }

    // ---------------------------------------------------------------- sending

    public static MailItem Send(MailKind kind, string title, string body, string from = null, IList<RewardItem> rewards = null, string tag = null)
    {
        var m = new MailItem { kind = kind, title = title, body = body, from = from ?? (kind == MailKind.Alliance ? "Alliance" : "System"), tag = tag };
        if (rewards != null)
            for (int i = 0; i < rewards.Count; i++)
                if (rewards[i] != null && rewards[i].amount > 0) m.items.Add(MailAttachment.From(rewards[i]));
        Current.Add(m);
        return m;
    }

    /// <summary>A letter showing rewards the player already has.</summary>
    public static MailItem SendReceived(MailKind kind, string title, string body, string from, IList<RewardItem> rewards)
    {
        var m = new MailItem { kind = kind, title = title, body = body, from = from, received = true, claimed = true };
        foreach (var r in rewards) if (r != null && r.amount > 0) m.items.Add(MailAttachment.From(r));
        Current.Add(m);
        return m;
    }

    public static MailItem SendReport(string title, MailReport report)
    {
        var m = new MailItem { kind = MailKind.Report, title = title, from = report != null ? report.mode : "Battle", report = report };
        Current.Add(m);
        BattleHistory.Add(title, report);
        return m;
    }

    /// <summary>A Hamsa's scout report, in the Reports tab.</summary>
    public static MailItem SendScout(ScoutReport scout)
    {
        var m = new MailItem { kind = MailKind.Report, title = $"Scout report · {scout.name}", from = "Hamsa", scout = scout };
        Current.Add(m);
        return m;
    }

    /// <summary>The welcome letter, once per save.</summary>
    public static void Welcome()
    {
        var box = Current;
        if (box.welcomed) return;
        box.welcomed = true;
        Send(MailKind.System, "Welcome to Gods AutoBattler",
             "Welcome, " + PlayerProfile.Name + "! Rewards from the Arena, seasons and events arrive here. Here is a small gift to start.",
             null, new List<RewardItem> { RewardItem.Coins(WelcomeCoins), RewardItem.Of(SaveSync.Currency.Food, WelcomeResources), RewardItem.Of(SaveSync.Currency.Wood, WelcomeResources) })
            .claimKey = "welcome_mail";   // the server pays it once an account (Docs/ServerRewards.md step 5)
    }

    void Add(MailItem m)
    {
        m.id = (++nextId).ToString();
        m.sent = DateTime.UtcNow.Ticks;
        mail.Add(m);
        Tidy();
        Save();
    }

    // ---------------------------------------------------------------- reading

    /// <summary>Newest first.</summary>
    public List<MailItem> List(MailKind kind)
    {
        var list = new List<MailItem>();
        for (int i = mail.Count - 1; i >= 0; i--)
            if (mail[i] != null && mail[i].kind == kind) list.Add(mail[i]);
        return list;
    }

    public MailItem Find(string id) => mail.Find(m => m != null && m.id == id);

    /// <summary>Unread mail plus read mail still holding rewards: what the red badges count.</summary>
    public int Waiting(MailKind kind)
    {
        int n = 0;
        foreach (var m in mail)
            if (m != null && m.kind == kind && (!m.read || m.Claimable)) n++;
        return n;
    }

    public int WaitingAll() => Waiting(MailKind.System) + Waiting(MailKind.Alliance) + Waiting(MailKind.Report);

    public int ClaimableCount(MailKind kind)
    {
        int n = 0;
        foreach (var m in mail) if (m != null && m.kind == kind && m.Claimable) n++;
        return n;
    }

    public void MarkRead(MailItem m)
    {
        if (m == null || m.read) return;
        m.read = true;
        Save();
    }

    // ---------------------------------------------------------------- claiming

    /// <summary>Gives the mail's rewards and returns what was given (for the Rewards popup). Null when there is nothing,
    /// or when the server must pay it and can't be reached (it waits).</summary>
    public async System.Threading.Tasks.Task<List<RewardItem>> ClaimAsync(MailItem m)
    {
        if (m == null || !m.Claimable) return null;
        var given = new List<RewardItem>();
        if (!await GiveAsync(m, given)) return null;
        Save();
        return given;
    }

    public async System.Threading.Tasks.Task<List<RewardItem>> ClaimAllAsync(MailKind kind)
    {
        var given = new List<RewardItem>();
        bool any = false;
        foreach (var m in mail.ToArray())
            if (m != null && m.kind == kind && m.Claimable) any |= await GiveAsync(m, given);
        if (!any) return null;
        Save();
        return given;
    }

    /// <summary>The claim key of a held event letter: this + the server's letter id.</summary>
    public const string EventClaimPrefix = "event:";

    /// <summary>A server gift is paid by the server when signed in; anything else is given here.</summary>
    static async System.Threading.Tasks.Task<bool> GiveAsync(MailItem m, List<RewardItem> given)
    {
        if (m.claimKey != null && m.claimKey.StartsWith(EventClaimPrefix))
        {
            // only the server pays an event prize: never on the device, not even offline
            if (!Account.SignedIn) return false;
            await SaveSync.DrainAsync();
            var (got, err) = await WorldServer.ClaimEventMailAsync(m.claimKey.Substring(EventClaimPrefix.Length));
            if (err == null && got?.given != null)
            {
                given.AddRange(WorldServer.EventRewardWire.Items(got.given));
                LiveEvents.TakeRewards();   // the wallet, heroes and skills as the server has them now
            }
            else if (err != "already_claimed") { Debug.LogWarning($"Event letter {m.claimKey} not claimed: {err}"); return false; }
            m.claimed = m.read = true;   // claimed already (another device): nothing more to give
            return true;
        }
        if (string.IsNullOrEmpty(m.claimKey) || !Account.SignedIn) { Give(m, given); return true; }
        await SaveSync.DrainAsync();   // the reply replaces the inventory: it must already include earlier changes
        var (reply, error) = await WorldServer.ClaimTutorialAsync(m.claimKey, 0, 0, null);
        if (error == null && reply?.claim?.wallet != null)
        {
            SaveSync.ApplyGachaSummon(reply.claim);
            given.AddRange(WorldServer.ToRewardItems(reply.claim.results));
        }
        else if (error != "already_claimed") { Debug.LogWarning($"Mail {m.claimKey} not claimed: {error}"); return false; }
        m.claimed = m.read = true;   // already claimed (another device, a new save): nothing more to give
        return true;
    }

    static void Give(MailItem m, List<RewardItem> given)
    {
        var inv = PlayerInventory.Current;
        foreach (var a in m.items)
        {
            if (a == null || a.amount <= 0) continue;
            var item = a.ToItem();
            switch (a.kind)
            {
                case RewardKind.Coins: inv.AddCoins(a.amount); break;
                case RewardKind.Gems: inv.AddGems(a.amount); break;
                case RewardKind.Food: inv.AddResource(SaveSync.Currency.Food, a.amount, "mail"); break;
                case RewardKind.Wood: inv.AddResource(SaveSync.Currency.Wood, a.amount, "mail"); break;
                case RewardKind.Stone: inv.AddResource(SaveSync.Currency.Stone, a.amount, "mail"); break;
                case RewardKind.HeroShards: if (item.hero != null) inv.AddHeroShards(item.hero.name, a.amount); break;
                case RewardKind.SkillShards: if (item.skill != null) inv.AddSkillShards(item.skill.name, a.amount); break;
                case RewardKind.Hero:
                    if (item.hero == null) break;
                    if (!inv.GrantHero(item.hero.name))   // already owned: a full stack of shards instead
                    {
                        inv.AddHeroShards(item.hero.name, PlayerInventory.ShardsPerUnit);
                        item = RewardItem.HeroShards(item.hero, PlayerInventory.ShardsPerUnit);
                    }
                    break;
                case RewardKind.Skill:
                    if (item.skill == null) break;
                    if (!inv.GrantSkill(item.skill.name))
                    {
                        inv.AddSkillShards(item.skill.name, PlayerInventory.ShardsPerUnit);
                        item = RewardItem.SkillShards(item.skill, PlayerInventory.ShardsPerUnit);
                    }
                    break;
                default: continue;   // kinds the mailbox does not hand out
            }
            given.Add(item);
        }
        m.claimed = true;
        m.read = true;
    }

    // ---------------------------------------------------------------- deleting

    /// <summary>Removes read mail with nothing left to claim. Returns how many went.</summary>
    public int DeleteRead(MailKind kind)
    {
        int n = mail.RemoveAll(m => m != null && m.kind == kind && m.read && !m.Claimable);
        if (n > 0) Save();
        return n;
    }

    public bool Delete(MailItem m)
    {
        if (m == null || m.Claimable) return false;   // claim first
        bool ok = mail.Remove(m);
        if (ok) Save();
        return ok;
    }

    /// <summary>Drops mail older than 30 days (unclaimed rewards go with it) and the oldest reports past 50.</summary>
    void Tidy()
    {
        long cutoff = DateTime.UtcNow.AddDays(-KeepDays).Ticks;
        mail.RemoveAll(m => m == null || m.sent < cutoff);
        int reports = 0;
        for (int i = mail.Count - 1; i >= 0; i--)
            if (mail[i].kind == MailKind.Report && ++reports > MaxReports) mail.RemoveAt(i);
    }

    // ---------------------------------------------------------------- save

    static PlayerMail Load()
    {
        string json = PlayerPrefs.GetString(Key, "");
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                var box = JsonUtility.FromJson<PlayerMail>(json);
                if (box != null)
                {
                    box.mail ??= new List<MailItem>();
                    return box;
                }
            }
            catch (Exception e) { Debug.LogWarning("Mail save could not be read: " + e.Message); }
        }
        return new PlayerMail();
    }

    public void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        current = null;
        Changed?.Invoke();
    }

    /// <summary>"3h ago", "yesterday", "5 days ago".</summary>
    public static string Ago(DateTime utc)
    {
        var d = DateTime.UtcNow - utc;
        if (d.TotalMinutes < 1) return "just now";
        if (d.TotalHours < 1) return $"{(int)d.TotalMinutes}m ago";
        if (d.TotalDays < 1) return $"{(int)d.TotalHours}h ago";
        if (d.TotalDays < 2) return "yesterday";
        return $"{(int)d.TotalDays} days ago";
    }

    /// <summary>"expires in 6 days".</summary>
    public static string Expires(DateTime utc)
    {
        int days = KeepDays - (int)(DateTime.UtcNow - utc).TotalDays;
        return days <= 1 ? "expires today" : $"expires in {days} days";
    }
}
