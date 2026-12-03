using UnityEditor;
using UnityEngine;

/// <summary>Curve bindings the shared hero clips use.</summary>
public static class HeroClipUtility
{
    public static readonly EditorCurveBinding ProgressBinding =
        EditorCurveBinding.FloatCurve("", typeof(HeroSpriteAnimator), nameof(HeroSpriteAnimator.progress));
    public static readonly EditorCurveBinding AnimationIdBinding =
        EditorCurveBinding.FloatCurve("", typeof(HeroSpriteAnimator), nameof(HeroSpriteAnimator.animationId));
}
