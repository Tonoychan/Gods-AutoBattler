using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Academy research screen. ResearchScreen lays the tree out inside <see cref="treeContent"/> and fills the details.</summary>
public class ResearchView : MonoBehaviour
{
    public Button back;
    public TMP_Text subtitle, coins, slotText;
    public ScrollRect treeScroll;
    public RectTransform treeContent;

    [Header("Details")]
    public Image iconBg, icon, tagBg;
    public TMP_Text researchName, what, tagText, stat, now, next, nextHead, cost, time;
    public RectTransform pips, requirements;
    public Button research;
    public TMP_Text researchLabel;
    public GameObject busy;
    public TMP_Text busyLabel, busyLeft;
    public UiProgressBar busyBar;
}
