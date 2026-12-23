using DG.Tweening;
using UnityEngine;

/// <summary>Loading screen (canvas P_Loading): the heroes slide in from their side one after another, then bob up and
/// down until the screen goes away. Real time, so it runs while the game is paused or loading.</summary>
public class LoadingHeroes : MonoBehaviour
{
    [Tooltip("Each hero's moving part; left ones come from the left, right ones from the right.")]
    public RectTransform[] left, right;
    [Tooltip("The face tiles and whose faces they show (filled when shown: the sharp face crops are made at run time).")]
    public AvatarIconView[] faces;
    public string[] heroes;
    const float Slide = 760f, In = 1.1f, Step = 0.15f, Rise = 16f;
    static readonly float[] Bob = { 1.6f, 1.85f, 2.1f };

    void OnEnable()
    {
        var cat = GameCatalog.Instance;
        for (int i = 0; i < faces.Length && i < heroes.Length; i++)
        {
            var def = cat != null ? cat.Hero(heroes[i]) : null;
            faces[i].gameObject.SetActive(def != null);
            if (def != null) faces[i].Show(def);
        }
        Play(left, -1f);
        Play(right, 1f);
    }

    void Play(RectTransform[] heroes, float side)
    {
        for (int i = 0; i < heroes.Length; i++)
        {
            var h = heroes[i];
            h.DOKill();
            h.anchoredPosition = new Vector2(side * Slide, 0f);
            float bob = Bob[i % Bob.Length];
            // a nested tween can't loop forever: the bob starts on its own once the hero has arrived
            h.DOAnchorPosX(0f, In).SetEase(Ease.OutCubic).SetDelay(i * Step).SetUpdate(true)
                .OnComplete(() => h.DOAnchorPosY(Rise, bob).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true));
        }
    }

    void OnDisable()
    {
        foreach (var h in left) h.DOKill();
        foreach (var h in right) h.DOKill();
    }
}
