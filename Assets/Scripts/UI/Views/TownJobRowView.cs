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
    [Tooltip("A rally: call it off while it gathers, and open the list of its squads.")] public Button cancel, expand;
    public RectTransform expandArrow;

    /// <summary>Makes room on the right for a rally's two buttons.</summary>
    public void ShowRally(bool canCancel, bool open)
    {
        expand.gameObject.SetActive(true);
        cancel.gameObject.SetActive(canCancel);
        expandArrow.localRotation = Quaternion.Euler(0f, 0f, open ? -90f : 90f);
        title.rectTransform.offsetMax = new Vector2(-222f, title.rectTransform.offsetMax.y);
        var b = (RectTransform)bar.transform;
        b.offsetMax = new Vector2(-222f, b.offsetMax.y);
        time.rectTransform.offsetMin = new Vector2(284f, time.rectTransform.offsetMin.y);
        time.rectTransform.offsetMax = new Vector2(-114f, time.rectTransform.offsetMax.y);
    }
}
