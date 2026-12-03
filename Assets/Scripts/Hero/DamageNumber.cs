using System;
using TMPro;
using UnityEngine;

/// <summary>
/// One floating combat number: pops in, rises, drifts sideways and fades out,
/// then hands itself back to its pool. Lives on a world-space TextMeshPro.
/// </summary>
[RequireComponent(typeof(TextMeshPro))]
public class DamageNumber : MonoBehaviour
{
    [SerializeField] float lifetime = 0.9f;
    [SerializeField] float riseDistance = 1.2f;
    [SerializeField] float maxDrift = 0.5f;
    [Tooltip("Scale over normalized lifetime (pop-in, settle, shrink).")]
    [SerializeField] AnimationCurve scaleCurve = new AnimationCurve(
        new Keyframe(0f, 0.3f), new Keyframe(0.12f, 1.35f), new Keyframe(0.3f, 1f),
        new Keyframe(0.8f, 1f), new Keyframe(1f, 0.7f));
    [Tooltip("Alpha over normalized lifetime.")]
    [SerializeField] AnimationCurve alphaCurve = new AnimationCurve(
        new Keyframe(0f, 1f), new Keyframe(0.6f, 1f), new Keyframe(1f, 0f));

    TextMeshPro text;
    Vector3 start, drift;
    float age, sizeMultiplier = 1f;
    Color baseColor;
    Action<DamageNumber> release;

    public TextMeshPro Text => text != null ? text : (text = GetComponent<TextMeshPro>());

    public void Play(Vector3 worldPosition, string label, Color color, float size, Action<DamageNumber> onFinished)
    {
        BattleVisuals.BusyFor(lifetime);
        Text.text = label;
        baseColor = color;
        Text.color = color;
        sizeMultiplier = size;
        release = onFinished;

        start = worldPosition;
        drift = new Vector3(UnityEngine.Random.Range(-maxDrift, maxDrift), 0f, 0f);
        age = 0f;

        transform.position = start;
        transform.localScale = Vector3.one * scaleCurve.Evaluate(0f) * sizeMultiplier;
        gameObject.SetActive(true);
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / lifetime);

        // fast rise that eases out
        float rise = 1f - (1f - t) * (1f - t);
        transform.position = start + Vector3.up * (rise * riseDistance) + drift * t;
        transform.localScale = Vector3.one * scaleCurve.Evaluate(t) * sizeMultiplier;

        Color c = baseColor;
        c.a *= alphaCurve.Evaluate(t);
        Text.color = c;

        if (t >= 1f)
        {
            gameObject.SetActive(false);
            if (release != null) release(this);
            else Destroy(gameObject);
        }
    }
}
