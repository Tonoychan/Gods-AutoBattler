using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One day on the sign-in calendar: day number, the reward tile, and its state (claimed tick, today's
/// Claim strip, or a missed day's make-up price).</summary>
public class CalendarDayView : MonoBehaviour
{
    public Button button;
    public Image background;
    public TMP_Text day;
    [Tooltip("Where the reward tile goes (a RewardTile is put here at runtime).")]
    public RectTransform rewardSlot;
    public GameObject claimed;
    public RectTransform tick;
    public GameObject todayStrip, missedStrip;
    public TMP_Text missedPrice;
    public Sprite normalBack, bigBack, todayBack;
    public Color dayColor = new Color(0.54f, 0.42f, 0.30f), bigDayColor = new Color(0.75f, 0.48f, 0.10f);

    [HideInInspector] public RewardTileView tile;

    public void Set(int n, bool big, PlayerSignIn.DayState state)
    {
        day.text = $"Day {n}";
        day.color = big ? bigDayColor : dayColor;
        background.sprite = state == PlayerSignIn.DayState.Today ? todayBack : big ? bigBack : normalBack;
        claimed.SetActive(state == PlayerSignIn.DayState.Claimed);
        todayStrip.SetActive(state == PlayerSignIn.DayState.Today);
        missedStrip.SetActive(state == PlayerSignIn.DayState.Missed);
        if (tile != null)
        {
            var g = tile.GetComponent<CanvasGroup>();
            if (g == null) g = tile.gameObject.AddComponent<CanvasGroup>();
            g.alpha = state == PlayerSignIn.DayState.Claimed ? 0.6f : 1f;
        }
    }
}
