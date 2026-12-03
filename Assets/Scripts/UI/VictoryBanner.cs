using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The end-of-fight card: pops in with a bounce ("VICTORY" + who won, or "DRAW"), the trophy wiggles,
/// then it fades away after a few seconds or when clicked. Runs on unscaled time (battle speed doesn't matter).
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class VictoryBanner : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] RectTransform card;
    [SerializeField] TMP_Text title;
    [SerializeField] TMP_Text subtitle;
    [SerializeField] Image ribbon;
    [SerializeField] RectTransform icon;
    [SerializeField] float showSeconds = 4f;
    [SerializeField] Color drawRibbon = new Color(0.75f, 0.75f, 0.8f);

    CanvasGroup group;
    float age = -1f, fadeFrom = -1f;
    Color ribbonColor = Color.white;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (ribbon != null) ribbonColor = ribbon.color;
        HideNow();
    }

    /// <param name="winnerColor">Team color for the subtitle; null for a draw.</param>
    public void Show(string heading, string details, Color? winnerColor)
    {
        if (group == null) Awake();
        gameObject.SetActive(true);
        if (title != null) title.text = heading;
        if (subtitle != null)
        {
            subtitle.text = details;
            subtitle.color = Color.white;
        }
        if (ribbon != null) ribbon.color = winnerColor.HasValue ? ribbonColor : drawRibbon;
        if (icon != null) icon.gameObject.SetActive(winnerColor.HasValue);
        age = 0f;
        fadeFrom = -1f;
        group.alpha = 0f;
        group.blocksRaycasts = true;
    }

    public void Hide()
    {
        if (age >= 0f && fadeFrom < 0f) fadeFrom = age;
    }

    public void HideNow()
    {
        age = fadeFrom = -1f;
        if (group != null) { group.alpha = 0f; group.blocksRaycasts = false; }
        if (card != null) card.localScale = Vector3.one;
    }

    public void OnPointerClick(PointerEventData e) => Hide();

    void Update()
    {
        if (age < 0f) return;
        age += Time.unscaledDeltaTime;
        if (fadeFrom < 0f && age > showSeconds) fadeFrom = age;

        // pop in: overshoot then settle
        float k = Mathf.Clamp01(age / 0.45f) - 1f;
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float pop = 0.3f + 0.7f * (1f + c3 * k * k * k + c1 * k * k);   // ease-out-back from 30%
        float alpha = Mathf.Clamp01(age / 0.15f);
        if (fadeFrom >= 0f)
        {
            float f = Mathf.Clamp01((age - fadeFrom) / 0.35f);
            alpha *= 1f - f;
            pop *= 1f - 0.15f * f;
            if (f >= 1f) { HideNow(); return; }
        }
        group.alpha = alpha;
        if (card != null) card.localScale = Vector3.one * Mathf.Max(0.01f, pop);
        if (icon != null) icon.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(age * 5f) * 8f * Mathf.Exp(-age * 0.8f));
    }
}
