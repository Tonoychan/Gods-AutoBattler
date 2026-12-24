using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The knockout bracket over the Events screen (BracketView prefab, Design board "Bracket"): quarterfinals, semis,
/// the final, the champion. Your path is gold, other winners' paths brown, knocked-out players faded.
/// </summary>
public class PvpBracket
{
    readonly BracketView v;

    public bool IsOpen => v != null && v.gameObject.activeSelf;

    public PvpBracket(RectTransform parent)
    {
        var prefab = UiScreens.Instance != null ? UiScreens.Instance.bracket : null;
        if (prefab == null)
        {
            Debug.LogError("PvpBracket: UiScreens has no bracket prefab (Tools > UI > Parchment > Rebuild Bracket).");
            return;
        }
        v = Object.Instantiate(prefab, parent, false);
        v.name = "Bracket";
        UiKit.Stretch((RectTransform)v.transform);
        v.back.onClick.AddListener(Back);
        v.fight.onClick.AddListener(Fight);
        v.giveUp.onClick.AddListener(GiveUp);
        v.gameObject.SetActive(false);
    }

    public void Show()
    {
        if (v == null) return;
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        Refresh();
    }

    public void Hide()
    {
        if (v != null) v.gameObject.SetActive(false);
    }

    public void Refresh()
    {
        var pic = Pvp.Picture();
        if (pic == null || pic.cards == null) { Hide(); return; }
        v.title.text = pic.title;
        string left = Pvp.TournamentLeft();
        v.status.text = pic.inProgress ? "Your next fight: " + pic.status + (left.Length > 0 ? " · " + left : "") : pic.status;
        v.actions.SetActive(pic.inProgress);
        string round = pic.status.Split('·')[0].Trim();
        v.fightLabel.text = pic.inProgress && round.Length > 0 ? "Fight " + round.ToLowerInvariant() : "Fight";

        var cat = GameCatalog.Instance;
        for (int i = 0; i < v.seats.Length && i < pic.cards.Length; i++)
            if (v.seats[i] != null) Paint(v.seats[i], pic.cards[i], cat, i);

        var champ = pic.cards.Length > 14 ? pic.cards[14] : null;
        bool decided = champ != null && !champ.waiting;
        v.championTrophy.SetActive(!decided);
        v.championFace.gameObject.SetActive(decided);
        if (decided) v.championFace.Show(cat != null ? cat.Hero(champ.hero) : null, true, PvpUi.Initial(champ.name));
        v.championName.text = decided ? (champ.player ? champ.name + " (you)" : champ.name) : "Not decided yet";
        v.championNote.text = decided ? (champ.player ? "You won the tournament!" : "Champion") : WinsLeft(pic);

        for (int i = 0; i < v.wires.Length; i++)
        {
            int id = v.wireMatch[i];
            Pvp.BracketCard card = id < 15 ? Card(pic, id) : Card(pic, id - 15);
            bool lit = card != null && !card.waiting && (id >= 15 || card.won);
            v.wires[i].color = !lit ? PvpUi.Line : card.player ? PvpUi.Gold : PvpUi.Brown;
        }
    }

    static Pvp.BracketCard Card(Pvp.BracketPicture pic, int i) => i >= 0 && i < pic.cards.Length ? pic.cards[i] : null;

    static string WinsLeft(Pvp.BracketPicture pic)
    {
        if (!pic.inProgress) return "";
        int left = pic.cards[12] != null && pic.cards[12].current ? 1 : pic.cards[8] != null && pic.cards[8].current ? 2 : 3;
        return left == 1 ? "Win 1 more fight" : $"Win {left} more fights";
    }

    void Paint(BracketSeatView s, Pvp.BracketCard card, GameCatalog cat, int index)
    {
        bool empty = card == null || card.waiting;
        s.face.gameObject.SetActive(!empty);
        s.tagChip.gameObject.SetActive(!empty);
        s.group.alpha = !empty && card.lost ? 0.55f : 1f;
        if (empty)
        {
            s.background.color = new Color(PvpUi.Line.r, PvpUi.Line.g, PvpUi.Line.b, 0.45f);
            s.title.text = "To be decided";
            s.title.color = PvpUi.InkSoft;
            s.sub.text = "";
            return;
        }
        var hero = cat != null ? cat.Hero(card.hero) : null;
        s.face.Show(hero, true, PvpUi.Initial(card.name));
        s.face.SetPicked(card.current);
        s.title.text = card.player ? card.name + " (you)" : card.name;
        s.title.color = PvpUi.Ink;
        s.sub.text = "Power " + card.power.ToString("N0");
        s.background.color = card.player && !card.lost ? PvpUi.YouRow : new Color32(0xFB, 0xF6, 0xEC, 0xFF);
        if (card.won) { s.tag.text = "WON"; s.tagChip.color = PvpUi.Green; }
        else if (card.lost) { s.tag.text = "OUT"; s.tagChip.color = PvpUi.Grey; }
        else if (card.current) { s.tag.text = "NEXT"; s.tagChip.color = PvpUi.Gold; }
        else { s.tag.text = "WAIT"; s.tagChip.color = PvpUi.Teal; }
    }

    void Back()
    {
        Pvp.DismissBracket();
        Hide();
    }

    bool busy;

    async void ServerFight()
    {
        if (busy) return;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.PvpTourneyFightAsync();
            if (reply?.fight == null) { if (v.callout != null) v.callout.Say(error ?? "The fight didn't start", (RectTransform)v.fight.transform); return; }
            PvpUi.Watch(reply, reply.state?.tourney?.ranked ?? false, true);
        }
        finally { busy = false; }
    }

    async void ServerGiveUp()
    {
        var (reply, _) = await WorldServer.PvpForfeitAsync();
        Pvp.TakeServer(reply);
        Refresh();
    }

    void Fight()
    {
        if (Pvp.ServerMode) { ServerFight(); return; }
        bool go = Pvp.ContinueTournament(out string error);
        if (!string.IsNullOrEmpty(error))
        {
            if (v.callout != null) v.callout.Say(error, (RectTransform)v.fight.transform);
            return;
        }
        if (go) SceneTransition.Load(GameScenes.Battle);
    }

    void GiveUp()
    {
        if (Pvp.ServerMode) { ServerGiveUp(); return; }
        Pvp.ForfeitRun();
        Refresh();
    }
}
