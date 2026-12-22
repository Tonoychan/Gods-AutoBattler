using TMPro;
using UnityEngine;

/// <summary>The Live tab of the Events screen: the week's headline event large on the left, the others as rows.
/// Built by HyperCasualKit.LiveEvents.cs (Rebuild Events Screen).</summary>
public class LiveEventsView : MonoBehaviour
{
    public EventCardView headline, rowTemplate;
    public RectTransform rows;
    public TMP_Text empty;
    public Sprite openButton, soonButton;
}
