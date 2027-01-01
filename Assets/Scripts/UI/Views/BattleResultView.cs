using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The end-of-battle screen: stars over a VICTORY / DEFEAT / DRAW ribbon, a row per hero (damage dealt, XP gained),
/// the rewards, and what to do next (Stats, Replay, Town and the big button: Next Stage, Try Again or Back).
/// </summary>
public class BattleResultView : MonoBehaviour
{
    public RectTransform panel;
    public TMP_Text head, subtitle;

    [Header("Banner")]
    public Image ribbon;
    [Tooltip("The ribbon's coloured middle (the ribbon itself is its dark edge).")] public Image ribbonFill;
    [Tooltip("A red wash over the whole screen on a defeat.")] public GameObject defeatTint;
    public Image[] stars;
    public Sprite starOn, starOff;

    [Header("Team")]
    public RectTransform rows;
    public BattleResultRowView rowPrefab;

    [Header("Rewards")]
    public GameObject coinTile, xpTile, gemTile;
    public TMP_Text coinValue, xpValue, gemValue;
    [Tooltip("Lines under the reward tiles (first clear / replay note, alliance rewards).")]
    public TMP_Text rewards;
    [Tooltip("Hero level-ups and notes (e.g. 'That was the last level so far').")]
    public TMP_Text levelUps, endNote;

    [Header("Defeat advice (RetentionPlan step 6)")]
    [Tooltip("HOW TO WIN: shown on a campaign defeat that has tips.")] public GameObject tips;
    public GameObject[] tipRows;
    public TMP_Text[] tipTexts;
    public Button[] tipGo;

    [Header("Buttons")]
    public Button log, town;
    [Tooltip("The big teal button: Next Stage, Try Again, Town or Back to Alliance.")]
    public Button primary;
    public TMP_Text primaryLabel, logLabel, townLabel;

    // kept so older code and prefabs still load; the big button replaces them
    [HideInInspector] public Button next, back;
    [HideInInspector] public TMP_Text backLabel;

    /// <summary>Lights the first 'count' stars.</summary>
    public void SetStars(int count, bool show = true)
    {
        if (stars == null) return;
        for (int i = 0; i < stars.Length; i++)
        {
            if (stars[i] == null) continue;
            stars[i].gameObject.SetActive(show);
            stars[i].sprite = i < count ? starOn : starOff;
        }
    }
}
