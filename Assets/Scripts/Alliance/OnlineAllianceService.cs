using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Step 6.1: when the world-server is reachable it owns who is in which alliance (create, join, apply, leave,
/// ranks, settings). Everything else (help, shards, shop, boss, quests, wars) still runs on the device copy of the
/// alliance until later slices. Once the server has owned the membership, the device's bot alliances are gone
/// for good and membership changes wait for the server. Never online at all = the offline bot prototype.
/// </summary>
public class OnlineAllianceService : LocalAllianceService
{
    const float PollSeconds = 15f;
    const string Offline = "The alliance server can't be reached. Try again in a moment.";

    static bool Online => WorldOnlinePolicy.UseAuthoritativeWorld;
    float nextPoll;
    bool polling, profileSent;

    public override void Tick()
    {
        base.Tick();
        if (Online && !polling && Time.unscaledTime >= nextPoll) _ = Poll();
    }

    /// <summary>Fetches membership and the browse list (members see joins, kicks and rank changes within a poll).</summary>
    async Task Poll()
    {
        polling = true;
        nextPoll = Time.unscaledTime + PollSeconds;
        try
        {
            if (!profileSent && World.Online != null)
            {
                // the server lists members by their castle profile (name, face, power): make sure it has ours
                var refused = await World.Online.PushCastleProfileAsync();
                profileSent = refused == null;   // refused (e.g. heroes still syncing at boot): try again next poll
                if (refused != null) Debug.LogWarning("Alliance: castle profile refused: " + refused);
            }
            var state = await WorldServer.GetAllianceAsync();
            var browse = state == null ? null : await WorldServer.BrowseAlliancesAsync();
            if (state != null) Apply(state, browse);
        }
        catch (Exception e) { Debug.LogWarning("Alliance poll failed: " + e.Message); }
        finally { polling = false; }
    }

    /// <summary>Asks for a fresh poll soon (e.g. when the alliance screen opens).</summary>
    public void PollSoon() => nextPoll = 0f;

    void Apply(WorldServer.AllianceStateWire st, WorldServer.AllianceBrowseWire browse)
    {
        ApplyServer(Info(st.mine), Account.PlayerId, (AllianceRank)st.rank, st.joinCooldown, st.pending,
            browse?.alliances?.Select(Info).Where(a => a != null).ToList());
    }

    /// <summary>JsonUtility fills a missing object with an empty one: no id = no alliance.</summary>
    static AllianceInfo Info(WorldServer.AllianceWire w)
    {
        if (w == null || string.IsNullOrEmpty(w.id)) return null;
        return new AllianceInfo
        {
            id = w.id, name = w.name, tag = w.tag, motto = w.motto, notice = w.notice, emblem = w.emblem, color = w.color,
            level = Math.Max(1, w.level), xp = w.xp, approval = w.approval, minPower = w.minPower,
            members = (w.members ?? new WorldServer.AllianceMemberWire[0]).Select(Member).ToList(),
            applicants = (w.applicants ?? new WorldServer.AllianceMemberWire[0]).Select(Member).ToList(),
        };
    }

    static AllianceMember Member(WorldServer.AllianceMemberWire m) => new AllianceMember
    {
        id = m.id, name = m.name, hero = m.hero, rank = (AllianceRank)m.rank, power = m.power, activity = 0f,
        lastSeen = DateTime.TryParse(m.lastSeenUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t.ToUniversalTime().Ticks : 0,
    };

    /// <summary>One membership action on the server; its reply carries the new state.</summary>
    string Act(string path, object body)
    {
        var (state, error) = WorldServer.AllianceAction(path, body);
        if (error == "offline") return Offline;
        if (state != null) Apply(state, null);
        PollSoon();   // the browse list too
        return error;
    }

    /// <summary>Online: the server. Offline after the server owned the membership: wait. Never online: the bot prototype.</summary>
    string Route(Func<string> server, Func<string> local) => Online ? server() : ServerOwned ? Offline : local();

    static string ServerId(string memberId) => memberId == "player" ? Account.PlayerId : memberId;

    public override string Join(string allianceId) =>
        Route(() => TownFeatures.IsUnlocked(TownFeatures.Alliances)
                ? Act("/alliance/join", new WorldServer.AlliancePlayerBody { allianceId = allianceId })
                : $"Alliances open at Town Hall {Buildings.Roman(TownFeatures.RequiredTownHall(TownFeatures.Alliances))}",
            () => base.Join(allianceId));

    public override string Create(string name, string tag, int emblem, int color, string notice, bool approval, int minPower) =>
        Route(() =>
        {
            if (!TownFeatures.IsUnlocked(TownFeatures.Alliances)) return $"Alliances open at Town Hall {Buildings.Roman(TownFeatures.RequiredTownHall(TownFeatures.Alliances))}";
            var err = Act("/alliance/create", new WorldServer.AllianceCreateBody { name = name, tag = tag, emblem = emblem, color = color, notice = notice, approval = approval, minPower = minPower });
            if (err == null) _ = SaveSync.SyncWalletAsync();   // the server took the coins: pull the wallet
            return err;
        }, () => base.Create(name, tag, emblem, color, notice, approval, minPower));

    public override string Leave() => Route(() => Act("/alliance/leave", null), base.Leave);

    public override string UpdateSettings(string notice, int emblem, int color, bool approval, int minPower) =>
        Route(() => Act("/alliance/settings", new WorldServer.AllianceSettingsBody { notice = notice, emblem = emblem, color = color, approval = approval, minPower = minPower }),
            () => base.UpdateSettings(notice, emblem, color, approval, minPower));

    public override string Accept(string id) => Route(() => Act("/alliance/accept", Who(id)), () => base.Accept(id));
    public override string Reject(string id) => Route(() => Act("/alliance/reject", Who(id)), () => base.Reject(id));
    public override string Promote(string id) => Route(() => Act("/alliance/promote", Who(id)), () => base.Promote(id));
    public override string Demote(string id) => Route(() => Act("/alliance/demote", Who(id)), () => base.Demote(id));
    public override string Kick(string id) => Route(() => Act("/alliance/kick", Who(id)), () => base.Kick(id));

    static WorldServer.AlliancePlayerBody Who(string memberId) => new WorldServer.AlliancePlayerBody { playerId = ServerId(memberId) };
}
