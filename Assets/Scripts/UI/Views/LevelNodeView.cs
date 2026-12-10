using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One level on the campaign map: a numbered disc, a tick when cleared, and its stars underneath.</summary>
public class LevelNodeView : MonoBehaviour
{
    public Button button;
    public GameObject selection, check;
    public Image disc, face;
    public TMP_Text label;
    [Tooltip("The three goal stars under the disc (hidden until the level is cleared).")]
    public Image[] stars;
    public GameObject starRow;
    public Sprite starOn, starOff;

    public void ShowStars(int count, bool visible)
    {
        if (starRow != null) starRow.SetActive(visible);
        if (stars == null) return;
        for (int i = 0; i < stars.Length; i++) if (stars[i] != null) stars[i].sprite = i < count ? starOn : starOff;
    }
}
