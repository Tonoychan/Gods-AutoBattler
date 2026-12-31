using UnityEngine;

/// <summary>POCO status effect (Unity uses a ScriptableObject).</summary>
public class StatusEffectDefinition
{
    public string name = "effect";
    public string displayName = "Effect";
    public EffectKind kind = EffectKind.Debuff;
    public Color color = new(0.9f, 0.4f, 0.2f);
    public int defaultDuration = 2;
    public bool lastsWholeFight;
    public bool survivesCycles;   // Unity: not cleared at a new cycle
    public int maxStacks = 1;
    public bool isControl;
    public bool countsTurns;
    public bool removable = true;
    public bool endsWhenCasterFalls;
    public List<StatusEffectComponent> components = new();

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public string ColoredName => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{DisplayName}</color>";
}