using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Welcome Gifts popup: seven day cards (the calendar's), Claim, and tomorrow's gift. Built by
/// HyperCasualKit.MakeBeginnerLogin (Docs/RetentionPlan.md step 4).</summary>
public class BeginnerLoginView : MonoBehaviour
{
    public TMP_Text title, subtitle, tomorrow;
    public RectTransform row;
    public Button claim, close, dim;
    public TMP_Text claimLabel;
    public CalendarDayView dayPrefab;
    public RewardTileView tilePrefab;
    public float tileScale = 0.8f;
}
