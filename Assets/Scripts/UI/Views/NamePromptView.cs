using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The name window (first launch and Change Name), parchment look. PlayerNamePrompt fills it in.</summary>
public class NamePromptView : MonoBehaviour
{
    [Tooltip("Null in the parchment popup.")] public Button dim;
    [Tooltip("Hidden on first launch: a name must be picked.")] public Button close;
    public TMP_Text title, sub;
    public TMP_InputField field;
    [Tooltip("Gold button: Begin (free) or Change name with its coin cost.")] public Button ok;
    public TMP_Text okLabel, okCost;
    public GameObject okCostRow;
    [Tooltip("Only when renaming: back out without paying.")] public Button cancel;
    public CalloutView callout;
    [Tooltip("First launch only: the palace picture behind the window.")] public GameObject palace;
}
