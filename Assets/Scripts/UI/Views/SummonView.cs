using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Summon screen prefab. GachaScreen fills it in; the banner sets the background picture and portal.</summary>
public class SummonView : MonoBehaviour
{
    [Tooltip("The banner picture (EnvelopeParent); the portal is placed on it.")]
    public Image background;
    public GameObject mainView;
    public Button back, log, info, addCoins;
    public TMP_Text coins, bannerTitle, message, hint;
    [Tooltip("'Shrine II': the Summon Shrine's level, which sets the price.")] public TMP_Text shrineLevel;
    public Button pullOne, pullTen, pullHundred;
    public TMP_Text pullOneLabel, pullTenLabel, pullHundredLabel;

    [Header("Results")]
    public GameObject resultsView;
    public Button skip;
    public TMP_Text resultsTitle, resultsSummary;
    [Tooltip("The coins left, top right of the results (canvas).")] public TMP_Text resultsCoins;
    public RectTransform grid;
    public Button done, again;
    public TMP_Text againLabel;

    [Header("Summon festival")]
    public SummonFestivalView festival;
}
