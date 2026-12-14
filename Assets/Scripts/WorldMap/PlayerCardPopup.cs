using System;
using System.Linq;
using UnityEngine;

/// <summary>
/// Opens the Player card (<see cref="PlayerCardView"/>) for another player. One instance per canvas, made on first use.
/// A null action hides its button.
/// </summary>
public static class PlayerCardPopup
{
    public struct Data
    {
        /// <summary>Their castle id: the key of your record against them.</summary>
        public string id;
        public string name, tag, status;
        public Color statusColor;
        public HeroDefinition avatar;
        public int power, honor;
        public PlayerCardInfo info;
        public Action message, invite, scout, attack;
    }

    static PlayerCardView view;

    public static bool IsOpen => view != null && view.gameObject.activeSelf;

    public static void Close() { if (view != null) view.gameObject.SetActive(false); }

    public static void Open(RectTransform canvas, Data d)
    {
        if (view == null)
        {
            var prefab = UiScreens.Instance != null ? UiScreens.Instance.playerCard : null;
            if (prefab == null) { Debug.LogWarning("PlayerCard prefab missing from UiScreens: run Tools > UI > Parchment > Rebuild Player Card."); return; }
            view = UnityEngine.Object.Instantiate(prefab, canvas, false);
            view.name = "PlayerCard";
            UiKit.Stretch((RectTransform)view.transform);
            view.close.onClick.AddListener(Close);
        }
        view.transform.SetAsLastSibling();
        Fill(d);
        view.gameObject.SetActive(true);
    }

    static void Fill(Data d)
    {
        var v = view;
        var info = d.info ?? new PlayerCardInfo();
        v.title.text = d.name;
        v.avatar.Show(d.avatar, true, string.IsNullOrEmpty(d.name) ? "?" : d.name.Substring(0, 1));
        v.level.text = info.level.ToString();
        bool hasTag = !string.IsNullOrEmpty(d.tag);
        v.tagChip.SetActive(hasTag);
        if (hasTag) v.tagText.text = string.IsNullOrEmpty(info.allianceName) ? $"[{d.tag}]" : $"[{d.tag}] {info.allianceName}";
        v.sub.text = $"Player level {info.level} · Town Hall {Buildings.Roman(Mathf.Max(1, info.townHall))}";
        v.status.text = d.status;
        v.statusDot.color = d.statusColor;
        v.power.text = d.power.ToString("N0");
        v.honor.text = d.honor.ToString("N0");
        v.arena.text = info.arenaRank > 0 ? $"#{info.arenaRank}" : "-";

        var used = (info.heroes ?? new System.Collections.Generic.List<HeroUse>()).Where(h => h != null && !string.IsNullOrEmpty(h.hero)).ToList();
        for (int i = 0; i < v.heroes.Length; i++)
        {
            var slot = v.heroes[i];
            bool on = i < used.Count;
            slot.root.SetActive(on);
            if (!on) continue;
            var h = used[i];
            slot.face.Show(GameCatalog.Instance.Hero(h.hero), true, h.hero.Substring(0, 1));
            slot.level.text = $"Lv {h.level}";
            slot.fights.text = h.fights == 1 ? "1 fight" : $"{h.fights} fights";
            for (int s = 0; s < slot.stars.Length; s++) slot.stars[s].sprite = s <= h.rarity ? v.star : v.starOff;
        }
        v.heroesEmpty.gameObject.SetActive(used.Count == 0);

        v.vsTitle.text = $"YOU VS {d.name.ToUpperInvariant()}";
        var rec = HeroFights.RecordOf(d.id);
        if (rec == null)
        {
            v.vsRecord.text = "No fights yet";
            v.vsLast.text = "";
        }
        else
        {
            v.vsRecord.text = $"<color=#2E6B1F>{Plural(rec.wins, "win")}</color> · <color=#B23A2E>{Plural(rec.losses, "loss")}</color>";
            v.vsLast.text = $"Last: you {(rec.lastWon ? "won" : "lost")}, {Ago(rec.last)}";
        }

        Wire(v.message, d.message);
        Wire(v.invite, d.invite);
        Wire(v.scout, d.scout);
        Wire(v.attack, d.attack);
    }

    static void Wire(UnityEngine.UI.Button b, Action a)
    {
        b.gameObject.SetActive(a != null);
        b.onClick.RemoveAllListeners();
        if (a != null) b.onClick.AddListener(() => { Close(); a(); });
    }

    static string Plural(int n, string word) => n == 1 ? $"1 {word}" : $"{n} {(word == "loss" ? "losses" : word + "s")}";

    static string Ago(long ticks)
    {
        var t = DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc);
        return t.TotalMinutes < 1 ? "just now" : t.TotalHours < 1 ? $"{(int)t.TotalMinutes} min ago"
            : t.TotalDays < 1 ? $"{(int)t.TotalHours} h ago" : $"{(int)t.TotalDays} d ago";
    }
}
