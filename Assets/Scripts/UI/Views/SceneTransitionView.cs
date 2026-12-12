using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The cloud scene transition (built by HyperCasualKit.MakeSceneTransition). SceneTransition drives it.</summary>
public class SceneTransitionView : MonoBehaviour
{
    public Canvas canvas;
    [Tooltip("Cloud banks: each covers ~3/4 of the screen, so closed they overlap in the middle.")]
    public RectTransform left, right;
    [Tooltip("Bottom-right 'Loading....' + running hero, shown while the clouds are closed.")]
    public GameObject loading;
    public TMP_Text label;
    public Image hero;
}
