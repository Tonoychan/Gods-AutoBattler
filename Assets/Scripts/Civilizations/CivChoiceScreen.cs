using System;
using UnityEngine;

/// <summary>
/// Picking a civilization (Docs/Civilizations.md): once at the start (before the tutorial's first summon, or once for an
/// older account), and again from the Profile when a change is allowed. Tap a card, then CHOOSE; the server decides.
/// </summary>
public class CivChoiceScreen
{
    static readonly (string id, string line)[] Lines =
    {
        ("bharata", "Dharma and endurance"), ("hellas", "Glory and the strike"),
        ("asgard", "The raid and the rage"), ("kemet", "The sun and the afterlife"),
    };

    readonly CivChoiceView v;
    readonly Action<string> toast;
    CivClient.Civ[] civs;
    int picked = -1;
    bool change, busy;
    Action done;

    public bool IsOpen => v != null && v.gameObject.activeSelf;

    public CivChoiceScreen(Transform canvasRoot, Action<string> toast)
    {
        this.toast = toast;
        if (UiScreens.Instance == null || UiScreens.Instance.civChoice == null) return;
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.civChoice, canvasRoot, false);
        v.name = "CivChoice";
        UiKit.Stretch((RectTransform)v.transform);
        // the Boot scene has no EventSystem (the Town does): without one nothing here can be tapped
        if (UnityEngine.Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            v.gameObject.AddComponent<UnityEngine.EventSystems.EventSystem>().gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        for (int i = 0; i < v.cards.Length; i++) { int n = i; v.cards[i].button.onClick.AddListener(() => Pick(n)); }
        v.choose.onClick.AddListener(() => _ = Confirm());
        if (v.close != null) v.close.onClick.AddListener(Close);
        v.gameObject.SetActive(false);
    }

    /// <summary>The first choice (nothing else until it's made), or a change (closable). done: after a choice.</summary>
    public void Open(bool change, Action done)
    {
        if (v == null || CivClient.Current?.civs == null) { done?.Invoke(); return; }
        this.change = change;
        this.done = done;
        civs = CivClient.Current.civs;
        picked = change ? Array.FindIndex(civs, c => c.id == CivClient.Current.civ) : -1;
        var cat = GameCatalog.Instance;
        for (int i = 0; i < v.cards.Length; i++)
        {
            var card = v.cards[i];
            bool on = i < civs.Length;
            card.button.gameObject.SetActive(on);
            if (!on) continue;
            var c = civs[i];
            card.band.color = CivClient.ColorOf(c);
            card.name.text = c.name;
            card.line.text = Array.Find(Lines, l => l.id == c.id).line ?? "";
            card.perks.text = "• " + string.Join("\n• ", CivClient.PerkLines(c));
            for (int f = 0; f < card.faces.Length; f++)
            {
                var h = c.tutorial != null && f < c.tutorial.Length && cat != null ? cat.Hero(c.tutorial[f]) : null;
                card.faces[f].gameObject.SetActive(h != null);
                if (h != null) card.faces[f].sprite = HeroMenuArt.Face(h);
            }
        }
        v.title.text = change ? "Change your civilization" : "Choose your civilization";
        if (v.close != null) v.close.gameObject.SetActive(change);
        var s = CivClient.Current;
        v.note.text = change
            ? (s.changeGems > 0 ? $"A change costs {s.changeGems} gems. Heroes you own stay yours." : "Your free change. Heroes you own stay yours.")
            : "It picks your first three heroes, gives more of its heroes in summons, and three small perks. You can change once in your first 7 days.";
        Refresh();
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
    }

    public void Close() { if (v != null) v.gameObject.SetActive(false); }

    void Pick(int i) { picked = i; Refresh(); }

    void Refresh()
    {
        for (int i = 0; i < v.cards.Length && civs != null && i < civs.Length; i++)
        {
            v.cards[i].picked.SetActive(i == picked);
            v.cards[i].background.color = i == picked ? new Color(1f, 0.93f, 0.7f) : Color.white;   // the picked card glows gold
        }
        bool ok = picked >= 0 && !(change && civs[picked].id == CivClient.Current.civ);
        v.choose.interactable = ok && !busy;
        v.chooseLabel.text = picked >= 0 ? $"Choose {civs[picked].name}" : "Pick one";
    }

    async System.Threading.Tasks.Task Confirm()
    {
        if (busy || picked < 0) return;
        busy = true;
        Refresh();
        try
        {
            string id = civs[picked].id, error = change ? await CivClient.Change(id) : await CivClient.Choose(id);
            if (v == null) return;
            if (error != null) { if (toast != null) toast(error); else v.note.text = error; return; }   // Boot has no toast
            Close();
            done?.Invoke();
        }
        finally { busy = false; if (v != null) Refresh(); }
    }
}
