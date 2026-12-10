using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One quest in the Quests list: icon, name, progress bar, reward, and a Go / Claim / Done button.</summary>
public class QuestRowView : MonoBehaviour
{
    public Image background, iconBack, icon;
    public TMP_Text title, progress, points;
    [Tooltip("Coin shown before the reward on Story quests (they pay coins, not activity points).")]
    public GameObject coin;
    public UiProgressBar bar;
    public Button button;
    public Image buttonImage;
    public TMP_Text buttonLabel;
    public Sprite goSprite, claimSprite, doneSprite;
    public Color rowNormal = Color.white, rowClaim = Color.white, rowDone = Color.white;

    public enum State { Go, Claim, Done }

    public void SetState(State s)
    {
        buttonImage.sprite = s == State.Go ? goSprite : s == State.Claim ? claimSprite : doneSprite;
        buttonLabel.text = s == State.Go ? "Go" : s == State.Claim ? "Claim" : "Done";
        buttonLabel.color = s == State.Done ? new Color(0.54f, 0.48f, 0.38f) : Color.white;
        background.color = s == State.Claim ? rowClaim : s == State.Done ? rowDone : rowNormal;
        button.interactable = s != State.Done;
    }
}
