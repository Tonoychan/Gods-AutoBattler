using System;
using System.Collections.Generic;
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

    /// <summary>Opens a private chat with someone; set by the scene that has a chat screen (Town, World Map).</summary>
    public static Action<ChatPerson> OpenChat;

    /// <summary>
    /// The card of a player met anywhere (chat, alliance, Arena, PvP, Mail). If they have a castle on the World Map
    /// (same id or name), the card uses it: status, honor, their real card, and Attack (which goes to the map).
    /// Otherwise a made-up card from what the caller knows (power &lt;= 0: near your own).
    /// </summary>
    public static void OpenPerson(RectTransform canvas, string id, string name, string hero, string tag, int power,
        IEnumerable<HeroUse> team = null)
    {
        if (string.IsNullOrEmpty(name)) return;
        var w = World.Service;
        var c = w.State.castles.FirstOrDefault(x => !x.isPlayer && (x.id == id || x.name == name));
        var person = new ChatPerson { id = c != null ? c.id : id, name = name, hero = c != null ? c.avatar : hero, tag = c != null ? c.tag ?? "" : tag ?? "" };
        var d = new Data
        {
            id = person.id, name = name, tag = person.tag,
            avatar = GameCatalog.Instance.Hero(person.hero),
            message = OpenChat != null && GameChat.CanMessage(person.id) ? () => OpenChat(person) : (Action)null,   // online: real players only
        };
        if (c != null)
        {
            long now = DateTime.UtcNow.Ticks;
            bool shielded = c.Shielded(now);
            d.info = PlayerCardInfo.Of(c, w);
            d.power = c.power;
            d.honor = c.honor >= 0 ? c.honor : WorldRules.BotHonor(c.power);
            d.status = shielded ? "Shielded" : "Peaceful";
            d.statusColor = shielded ? new Color(0.18f, 0.5f, 0.82f) : new Color(0.24f, 0.6f, 0.16f);
            if (!w.IsAlly(c))
            {
                string castleId = c.id;
                d.scout = () => World.GoTo(castleId, false);   // the map opens on their castle card, Scout is there
                if (!shielded) d.attack = () => World.GoTo(castleId, true);
            }
        }
        else
        {
            if (power <= 0) power = Mathf.Max(100, Mathf.RoundToInt(PlayerPower.Total() * (0.6f + (PlayerCardInfo.Hash(id ?? name) % 80) / 100f)));
            d.power = power;
            d.honor = -1;
            d.info = PlayerCardInfo.Made(id ?? name, power, tag, team);
        }
        Open(canvas, d);
    }

    /// <summary>A face that opens this player's card (on the face's canvas); <paramref name="me"/> = your own face, not tappable.</summary>
    public static void TapPerson(AvatarIconView face, bool me, string id, string name, string hero, string tag, int power,
        IEnumerable<HeroUse> team = null)
    {
        if (face == null) return;
        Tap(face, me ? (Action)null : () =>
        {
            var canvas = face.GetComponentInParent<Canvas>();
            if (canvas != null) OpenPerson((RectTransform)canvas.rootCanvas.transform, id, name, hero, tag, power, team);
        });
    }

    /// <summary>Makes a face tappable (it gets a Button if it has none) to open a player's card.</summary>
    public static void Tap(AvatarIconView face, Action open)
    {
        if (face == null) return;
        var b = face.GetComponent<UnityEngine.UI.Button>();
        if (b == null)
        {
            var img = face.GetComponent<UnityEngine.UI.Image>();
            if (img == null) return;
            img.raycastTarget = true;
            b = face.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = img;
            b.transition = UnityEngine.UI.Selectable.Transition.None;
        }
        b.onClick.RemoveAllListeners();
        b.interactable = open != null;
        // a Button this added (Transition.None): with nothing to open, let taps through to the row under the face
        if (b.transition == UnityEngine.UI.Selectable.Transition.None && b.targetGraphic != null) b.targetGraphic.raycastTarget = open != null;
        if (open != null) b.onClick.AddListener(() => open());
    }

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
        v.playerName.text = d.name;
        v.avatar.Show(d.avatar, true, string.IsNullOrEmpty(d.name) ? "?" : d.name.Substring(0, 1));
        v.level.text = info.level.ToString();
        bool hasTag = !string.IsNullOrEmpty(d.tag);
        v.tagChip.SetActive(hasTag);
        if (hasTag)
        {
            v.tagText.text = string.IsNullOrEmpty(info.allianceName) ? $"[{d.tag}]" : $"[{d.tag}] {info.allianceName}";
            // the chip sits right after the name, as wide as its text
            var n = v.playerName.rectTransform;
            var chip = (RectTransform)v.tagChip.transform;
            v.playerName.ForceMeshUpdate();   // auto-sizing: the width it is drawn at, not at full size
            float nameW = Mathf.Min(v.playerName.textBounds.size.x, n.sizeDelta.x);
            float chipW = Mathf.Min(v.tagText.GetPreferredValues(v.tagText.text).x + 66f, 560f);
            float x = n.anchoredPosition.x + nameW + 18f;
            chip.sizeDelta = new Vector2(Mathf.Min(chipW, 1338f - x), chip.sizeDelta.y);   // stays inside the 1368 px panel
            chip.anchoredPosition = new Vector2(x, chip.anchoredPosition.y);
        }
        v.sub.text = $"Town Hall {Mathf.Max(1, info.townHall)}";   // the level is the badge on the avatar
        v.status.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(d.status));   // no castle known: no status
        v.status.text = d.status ?? "";
        v.statusDot.color = d.statusColor;
        v.power.text = d.power.ToString("N0");
        v.honor.text = d.honor >= 0 ? d.honor.ToString("N0") : "-";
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
