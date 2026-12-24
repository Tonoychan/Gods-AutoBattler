using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One tab in the Events screen's strip (Calendar, then one per event), as on the PvP screen.</summary>
public class EventTabView : MonoBehaviour
{
    public Button button;
    public Image image;
    public TMP_Text label;
    public LayoutElement layout;
    [Tooltip("Red dot: rewards to claim.")] public GameObject dot;
    public TMP_Text dotText;
}
