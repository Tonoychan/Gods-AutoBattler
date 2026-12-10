using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Summon drop-rates popup.</summary>
public class SummonInfoView : MonoBehaviour
{
    public Button dim, close;
    public TMP_Text title, note;
    [Tooltip("Whole hero, whole skill, hero shards, skill shards.")]
    public TMP_Text[] categoryLabels, categoryValues;
    public Button heroTab, skillTab;
    public TMP_Text heroTabLabel, skillTabLabel;
    public ScrollRect scroll;
    public RectTransform list;
    [Tooltip("Tab button sprites: the open tab and the others.")] public Sprite tabOn, tabOff;
}
