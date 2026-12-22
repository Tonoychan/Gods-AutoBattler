// Minimal stand-ins so ported game math compiles outside Unity (step 1b). Not used by the Unity client.
namespace UnityEngine;

[AttributeUsage(AttributeTargets.Field)]
public sealed class MinAttribute : Attribute
{
    public MinAttribute(double min) { }
}

public static class Mathf
{
    public static int RoundToInt(float v) => (int)MathF.Round(v);
    public static float Max(float a, float b) => MathF.Max(a, b);
    public static int Max(int a, int b) => Math.Max(a, b);
    public static int Min(int a, int b) => Math.Min(a, b);
    public static float Min(float a, float b) => MathF.Min(a, b);
    public static float Clamp01(float v) => Math.Clamp(v, 0f, 1f);
    public static int Clamp(int v, int min, int max) => Math.Clamp(v, min, max);
    public static int FloorToInt(float v) => (int)MathF.Floor(v);
    public static int CeilToInt(float v) => (int)MathF.Ceiling(v);
    public static bool Approximately(float a, float b) => MathF.Abs(a - b) < 0.0001f;
    public static float Abs(float v) => MathF.Abs(v);
}