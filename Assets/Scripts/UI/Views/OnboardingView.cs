using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Tutorial overlay (built by HyperCasualKit.MakeOnboarding). OnboardingOverlay drives it.</summary>
public class OnboardingView : MonoBehaviour
{
    [Tooltip("Full-screen, invisible: swallows every tap outside the highlighted spot.")] public Image blocker;
    [Tooltip("Dark layer with a soft round hole (texture made at runtime), sized and moved over the target.")] public Image dim;
    public Image ring;
    [Tooltip("Bobbing arrow pointing down at the target.")] public RectTransform pointer;
    [Tooltip("Invisible button over the target: the only thing that reacts.")] public Button catcher;
    public Image guide;
    public RectTransform bubble;
    public TMP_Text text, hint;
    [Tooltip("Skip the tutorial (shown only where OnboardingOverlay.Skip is set).")] public Button skip;
    public TMP_Text skipLabel;
    [Tooltip("Seconds before each tutorial step appears (taps stay blocked meanwhile), so steps don't snap in too fast.")]
    public float stepDelay = 0.3f;

    /// <summary>Set by OnboardingOverlay: animates the ring and pointer in whatever scene it is in.</summary>
    public System.Action tick;
    void Update() => tick?.Invoke();
}
