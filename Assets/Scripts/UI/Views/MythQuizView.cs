using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Myth Quiz (design boards "Myth Quiz: question" and "answer and fact"): one window, two pages. MythQuizScreen fills
/// it in; built by HyperCasualKit.MythQuiz.cs.</summary>
public class MythQuizView : MonoBehaviour
{
    [Serializable] public class Answer { public Button button; public Image back; public TMP_Text letter, text, note; }

    public Button close;
    public TMP_Text title;

    [Header("The question")]
    public GameObject questionPage;
    public TMP_Text question, timer, message;
    public Answer[] answers;
    public GameObject prizes;
    public RectTransform rightTiles, wrongTiles;

    [Header("The answer")]
    public GameObject answerPage;
    public Image heroArt;
    public TMP_Text heroName, verdict, fact, next;
    public Answer solution, mine;
    public RectTransform gotTiles;
    public Button done;

    public RewardTileView tilePrefab;
    public Color rightText, wrongText;
    public CalloutView callout;

    /// <summary>Called once a second while open.</summary>
    public Action tick;
    float nextTick;

    void Update()
    {
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 1f;
        tick?.Invoke();
    }
}
