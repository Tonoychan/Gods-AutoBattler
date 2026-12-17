using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One training slot card in the Gurukul: training, ready, empty or locked (GurukulScreen shows the parts).</summary>
public class GurukulSlotView : MonoBehaviour
{
    public Image edge, background;
    [Tooltip("The hero: rarity card and portrait.")] public GameObject heroBox;
    public Image frame, face;
    public GameObject plusBox, lockBox;
    public Button plus;
    public TMP_Text heading, level, line;
    public GameObject barRow;
    public UiProgressBar bar;
    public Image barFill;
    public TMP_Text timeBig, timeSmall;
    public Button button;
    public Image buttonImage;
    public TMP_Text buttonLabel;
}
