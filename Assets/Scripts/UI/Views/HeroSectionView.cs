using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One pantheon on the Heroes screen: a header (name, "4 / 10", an arrow; tap folds it) and its cards' grid.
/// Built by HyperCasualKit.MakeHeroSection.</summary>
public class HeroSectionView : MonoBehaviour
{
    public Button header;
    public TMP_Text title, count;
    [Tooltip("Points down while open, right while folded.")] public RectTransform arrow;
    public RectTransform grid;
}
