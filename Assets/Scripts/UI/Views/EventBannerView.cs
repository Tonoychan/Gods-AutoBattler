using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Town's event banner, top middle: turns through the running headline events (EventLook.headline), each with
/// its line, time left and progress. A tap opens the event. Part of the Town HUD prefab.</summary>
public class EventBannerView : MonoBehaviour
{
    const float TurnSeconds = 6f;

    public Button button;
    [Tooltip("Takes the event's colour.")] public Image tint;
    public Image art;
    public TMP_Text title, sub, timer, percent;
    public UiProgressBar bar;
    [Header("Callout (canvas design)")]
    [Tooltip("The full card; hidden while small.")] public GameObject card;
    [Tooltip("The small pill: name, time and percent.")] public GameObject pill;
    public Image pillTint, tailTint;
    public RectTransform tail;
    public TMP_Text pillTitle, pillSub;
    [Tooltip("\"–\" on the card / \"+\" on the pill.")] public Button minimize, expand;

    /// <summary>Made small by the player: stays small for the session.</summary>
    static bool small;

    List<LiveEvent> list = new List<LiveEvent>();
    int at;
    string shownId;
    float turn, tick;

    void Awake()
    {
        button.onClick.AddListener(() => { if (at < list.Count) list[at].Look.open(list[at]); });
        if (minimize != null) minimize.onClick.AddListener(() => { small = true; Size(); });
        if (expand != null) expand.onClick.AddListener(() => { small = false; Size(); });
        Size();
    }

    void Size()
    {
        if (card != null) card.SetActive(!small);
        if (pill != null) pill.SetActive(small);
    }

    /// <summary>Takes the running events; hides itself when there are none, or not allowed.</summary>
    public void Refresh(bool allowed)
    {
        var id = at < list.Count ? list[at].id : null;
        list = LiveEvents.List.Where(e => e.Active && e.Look.headline && e.Look.open != null).ToList();
        at = Mathf.Max(0, list.FindIndex(e => e.id == id));   // stays on the one it shows
        bool on = allowed && list.Count > 0;
        gameObject.SetActive(on);
        if (on) Show();
    }

    void Show()
    {
        var e = list[at];
        var hero = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(e.hero.Length > 0 ? e.hero : e.Look.hero) : null;
        tint.color = e.Look.color;
        art.sprite = hero != null ? HeroMenuArt.Portrait(hero) : null;
        art.enabled = art.sprite != null;
        title.text = e.name;
        sub.text = e.note.Length > 0 ? e.note : e.Look.sub;
        bar.gameObject.SetActive(e.goal > 0);
        if (e.goal > 0)
        {
            if (e.id == shownId) bar.Value = e.score / (float)e.goal;
            else bar.SetInstant(e.score / (float)e.goal);   // another event's bar: no slide from the last one
            percent.text = $"{Mathf.FloorToInt(Mathf.Min(1f, e.score / (float)e.goal) * 100f)}%";
        }
        shownId = e.id;
        timer.text = LiveEvents.Left(e.end);
        if (pillTint != null) pillTint.color = e.Look.color;
        if (tailTint != null) tailTint.color = e.Look.color;
        if (pillTitle != null) pillTitle.text = e.name;
        PillSub();
    }

    void PillSub()
    {
        if (pillSub == null || at >= list.Count) return;
        var e = list[at];
        pillSub.text = e.goal > 0 ? $"{timer.text} · {percent.text}" : timer.text;
    }

    void Update()
    {
        if (Time.unscaledTime < tick || list.Count == 0) return;
        tick = Time.unscaledTime + 1f;
        if (list.Any(e => !e.Active)) { LiveEvents.Drop(); return; }   // comes back through Changed
        if (list.Count > 1 && Time.unscaledTime >= turn)
        {
            turn = Time.unscaledTime + TurnSeconds;
            at = (at + 1) % list.Count;
            Show();
        }
        timer.text = LiveEvents.Left(list[at].end);
        PillSub();
    }
}
