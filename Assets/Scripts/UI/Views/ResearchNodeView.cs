using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One research in the tree: a round node with its icon, name and level.</summary>
public class ResearchNodeView : MonoBehaviour
{
    public Button button;
    public Image ring, fill, icon, levelBg;
    public GameObject lockBadge, selection;
    public TMP_Text researchName, level;
}
