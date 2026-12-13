namespace UnityEngine;

public struct Color
{
    public float r, g, b, a;
    public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
    public static Color white => new(1f, 1f, 1f, 1f);
    public static Color red => new(1f, 0f, 0f, 1f);
}

public struct Vector2
{
    public float x, y;
    public Vector2(float x, float y) { this.x = x; this.y = y; }
}

public struct Vector2Int
{
    public int x, y;
    public Vector2Int(int x, int y) { this.x = x; this.y = y; }
}

public class GameObject
{
    public string name = "";
}

public static class ColorUtility
{
    public static string ToHtmlStringRGB(Color c) =>
        $"{(int)(c.r * 255):x2}{(int)(c.g * 255):x2}{(int)(c.b * 255):x2}";
}

[AttributeUsage(AttributeTargets.Field)]
public sealed class RangeAttribute : Attribute
{
    public RangeAttribute(float min, float max) { }
}

[AttributeUsage(AttributeTargets.Field)]
public sealed class TooltipAttribute : Attribute
{
    public TooltipAttribute(string text) { }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Field)]
public sealed class SerializeReferenceAttribute : Attribute { }

[AttributeUsage(AttributeTargets.Class)]
public sealed class CreateAssetMenuAttribute : Attribute
{
    public CreateAssetMenuAttribute() { }
    public string fileName { get; set; } = "";
    public string menuName { get; set; } = "";
}