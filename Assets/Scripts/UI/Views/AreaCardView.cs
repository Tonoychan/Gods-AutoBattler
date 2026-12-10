using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One tall area card on the campaign area select.</summary>
public class AreaCardView : MonoBehaviour
{
    public Button button;
    public Image art, light;
    public AspectRatioFitter artFit;
    public Image badge;
    public TMP_Text badgeText, title, range, done, why;
    public GameObject progressRoot, lockRoot, openFrame;
    public UiProgressBar progress;
    [Tooltip("The area's stars, beside the cleared count.")] public TMPro.TMP_Text stars;
    [Tooltip("The 'Area N' ribbon: an open area, a locked one.")] public Sprite badgeOpen, badgeLocked;
}
