using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Backpack screen prefab (parchment). BackpackScreen fills it in.</summary>
public class BackpackView : MonoBehaviour
{
    public Button back;
    public TMP_Text coins, caption, empty;
    [Tooltip("The other resources beside the coins, short amounts (canvas). Stone shows from the Quarry on.")] public TMP_Text gems, food, wood, stone;

    [Header("Tabs: Resources, Hero shards, Skill shards")]
    public Button[] tabs;
    public Image[] tabImages;
    public TMP_Text[] tabLabels;
    [Tooltip("Dot per tab: something there can be combined.")] public GameObject[] tabDots;
    public Sprite chipOn, chipOff;

    [Header("Filters: All, Collecting, Ready, Spare")]
    public GameObject filterRow;
    public Button[] filters;
    public Image[] filterImages;
    public TMP_Text[] filterLabels;

    public ScrollRect scroll;
    public RectTransform content;
    public Sprite cardNormal, cardReady;
    [Tooltip("Speech-bubble messages.")] public CalloutView callout;
}
