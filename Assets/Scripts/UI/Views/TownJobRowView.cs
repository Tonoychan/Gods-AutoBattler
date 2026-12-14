using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One line of the Town HUD's "Upgrading" tracker: a building upgrade or the research in progress.</summary>
public class TownJobRowView : MonoBehaviour
{
    public Button button;
    public Image icon;
    public TMP_Text title;
    public UiProgressBar bar;
    public TMP_Text time;
    [Tooltip("Asks the alliance to help with this job; shown while it can.")] public Button help;
}
