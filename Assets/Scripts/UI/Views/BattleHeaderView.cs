using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The battle HUD: pause (top left) with the stage and round, the team-health bars (top middle: your team's health on
/// the left, the enemy's on the right, each out of its own starting health), and the speed button (top right). Pause opens a small panel: Resume or Leave battle.
/// </summary>
public class BattleHeaderView : MonoBehaviour
{
    [Tooltip("Leave battle (in the pause panel).")] public Button back;
    public TMP_Text title;
    public TMP_Text round;

    [Header("Team health")]
    public RectTransform playerFill, enemyFill, divider;
    public TMP_Text playerTotal, enemyTotal, leftLabel, rightLabel;

    [Header("Controls")]
    public Button pause, speed, skip;
    public TMP_Text speedLabel;

    [Header("Countdown")]
    [Tooltip("Covers the fight, under the buttons: a tap starts it at once.")] public Button countdown;
    public TMP_Text countdownText;
    public GameObject countdownHint;

    [Header("Bottom corners: recent skills and active effects")]
    public BattleSideView leftSide, rightSide;

    [Header("Pause panel")]
    public GameObject pausePanel;
    public Button resume;

    float shownPlayer = -1f, shownEnemy = -1f;

    /// <summary>Each side's health still standing and its full health. The bars ease towards the new values
    /// (call every frame): yours drains from the right, the enemy's from the left, towards the VS.</summary>
    public void SetTeamHealth(int player, int enemy, int playerMax, int enemyMax)
    {
        float p = playerMax > 0 ? Mathf.Clamp01(player / (float)playerMax) : 0f;
        float e = enemyMax > 0 ? Mathf.Clamp01(enemy / (float)enemyMax) : 0f;
        float k = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
        shownPlayer = shownPlayer < 0f ? p : Mathf.Lerp(shownPlayer, p, k);
        shownEnemy = shownEnemy < 0f ? e : Mathf.Lerp(shownEnemy, e, k);
        if (playerFill != null)
        {
            playerFill.anchorMax = new Vector2(shownPlayer, 1f);
            playerFill.gameObject.SetActive(shownPlayer > 0.005f);
        }
        if (enemyFill != null)
        {
            enemyFill.anchorMin = new Vector2(1f - shownEnemy, 0f);
            enemyFill.gameObject.SetActive(shownEnemy > 0.005f);
        }
        if (playerTotal != null) playerTotal.text = player.ToString("N0");
        if (enemyTotal != null) enemyTotal.text = enemyMax >= HeroHealth.Endless ? $"-{enemyMax - enemy:N0}" : enemy.ToString("N0");
    }
}
