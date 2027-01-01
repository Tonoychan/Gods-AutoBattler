using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// The player's civilization on the device (Docs/Civilizations.md): the server's state (the list, the perks, the choice),
/// kept in PlayerPrefs so the tutorial and the Town's numbers know it before the server answers. The server decides:
/// summons, perks in fights, Town times all run there; the device only shows and estimates with the same numbers.
/// </summary>
public static class CivClient
{
    [Serializable] public class Perks { public int hp, attack, lowHpDamage, startShield, yagna, research, march, build, food, wood, stone, coins; }
    [Serializable] public class Civ { public string id, name, color; public string[] heroes, tutorial; public Perks perks; }
    [Serializable] public class State { public string civ, chosenUtc, nextChangeUtc; public int changes, changeGems, patronShare; public bool canChange; public Civ[] civs; }
    [Serializable] class Body { public string civ; }
    [Serializable] class ChangeReply { public State state; public WorldServer.WalletReply wallet; }
    [Serializable] class ErrorWire { public string error; }

    public const string Key = "civ.state";
    static State current;
    static readonly Perks None = new Perks();

    /// <summary>The last state seen (from the server, else from the last session), or null.</summary>
    public static State Current
    {
        get
        {
            if (current == null && PlayerPrefs.HasKey(Key))
                try { current = JsonUtility.FromJson<State>(PlayerPrefs.GetString(Key)); } catch (ArgumentException) { }
            return current;
        }
    }

    public static Civ Get(string id) => Current?.civs?.FirstOrDefault(c => c.id == id);
    /// <summary>The player's civilization, or null (not chosen yet, or no server game).</summary>
    public static Civ Mine => string.IsNullOrEmpty(Current?.civ) ? null : Get(Current.civ);
    /// <summary>The player's perks; all zero without a civilization.</summary>
    public static Perks MyPerks => Mine?.perks ?? None;
    /// <summary>A server game that has the list but no choice yet: the choice screen comes first.</summary>
    public static bool NeedsChoice => Current != null && string.IsNullOrEmpty(Current.civ) && Current.civs is { Length: > 0 };
    /// <summary>The tutorial's hero i (0 first, 1 second, 2 third) for the player's civ, or null for the default one.</summary>
    public static string TutorialHero(int i) => Mine?.tutorial is { } t && i < t.Length ? t[i] : null;
    public static bool Owns(Civ civ, string heroId) => civ?.heroes != null && heroId != null && civ.heroes.Contains(heroId);
    /// <summary>The Town's numbers: a factor on a time (build, research) or an amount (production, blessing length).</summary>
    public static float Faster(int percent) => 1f - percent / 100f;
    public static float More(int percent) => 1f + percent / 100f;

    static void Keep(State s)
    {
        if (s == null) return;
        current = s;
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(s));
        PlayerPrefs.Save();
    }

    /// <summary>Asks the server (a server game only). False when it didn't answer.</summary>
    public static async Task<bool> Refresh()
    {
        if (!Account.SignedIn) return false;
        var (sent, text) = await WorldServer.SendAsync("/civ", "{}");
        if (sent != WorldServer.Sent.Ok || string.IsNullOrEmpty(text)) return false;
        Keep(JsonUtility.FromJson<State>(text));
        return true;
    }

    /// <summary>The first choice. Null, or why not.</summary>
    public static async Task<string> Choose(string id)
    {
        var (sent, text) = await WorldServer.SendAsync("/civ/choose", JsonUtility.ToJson(new Body { civ = id }));
        if (sent == WorldServer.Sent.Offline) return "The server didn't answer. Try again in a moment.";
        if (sent == WorldServer.Sent.Refused) return JsonUtility.FromJson<ErrorWire>(text)?.error ?? "Refused";
        Keep(JsonUtility.FromJson<State>(text));
        Tracking.Event("civ_chosen", ("civ", id));
        return null;
    }

    /// <summary>A later change (free once early on, then gems). Null, or why not.</summary>
    public static async Task<string> Change(string id)
    {
        var (sent, text) = await WorldServer.SendAsync("/civ/change", JsonUtility.ToJson(new Body { civ = id }));
        if (sent == WorldServer.Sent.Offline) return "The server didn't answer. Try again in a moment.";
        if (sent == WorldServer.Sent.Refused) return JsonUtility.FromJson<ErrorWire>(text)?.error ?? "Refused";
        var r = JsonUtility.FromJson<ChangeReply>(text);
        Keep(r?.state);
        if (r?.state != null) SaveSync.ApplyFromServer(r.wallet);   // the gems a paid change took
        Tracking.Event("civ_changed", ("civ", id));
        return null;
    }

    /// <summary>The perks as short lines for cards and the Profile: "+5% HP for Kemet heroes", "+10% stone".</summary>
    public static string[] PerkLines(Civ c)
    {
        var p = c?.perks ?? None;
        string own = c != null ? $"{c.name} heroes" : "your heroes";
        var lines = new System.Collections.Generic.List<string>();
        if (p.hp > 0) lines.Add($"+{p.hp}% HP for {own}");
        if (p.attack > 0) lines.Add($"+{p.attack}% attack for {own}");
        if (p.lowHpDamage > 0) lines.Add($"+{p.lowHpDamage}% damage below half HP ({own})");
        if (p.startShield > 0) lines.Add($"{own} start fights with a {p.startShield}% shield");
        if (p.yagna > 0) lines.Add($"Yagna blessings last {p.yagna}% longer");
        if (p.research > 0) lines.Add($"Research {p.research}% faster");
        if (p.march > 0) lines.Add($"World Map marches {p.march}% faster");
        if (p.build > 0) lines.Add($"Building upgrades {p.build}% faster");
        if (p.food > 0) lines.Add($"+{p.food}% food");
        if (p.wood > 0) lines.Add($"+{p.wood}% wood");
        if (p.stone > 0) lines.Add($"+{p.stone}% stone");
        if (p.coins > 0) lines.Add($"+{p.coins}% gold from the Coin Mine");
        return lines.ToArray();
    }

    public static Color ColorOf(Civ c) => c != null && ColorUtility.TryParseHtmlString("#" + c.color, out var col) ? col : Color.grey;

    /// <summary>Reset All Game Data: a new account chooses again.</summary>
    public static void Forget() { current = null; PlayerPrefs.DeleteKey(Key); }
}
