using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Backpack screen prefab. BackpackScreen fills it in.</summary>
public class BackpackView : MonoBehaviour
{
    public Button back;
    public TMP_Text coins, caption, message, empty;
    [Tooltip("Resources, Hero Shards, Skill Shards.")]
    public Button[] tabs;
    [Tooltip("Green dot per tab: something there can be combined.")]
    public GameObject[] tabDots;
    public GameObject filterRow;
    [Tooltip("All, Collecting, Ready, Spare.")]
    public Button[] filters;
    public ScrollRect scroll;
    public RectTransform content;
}
