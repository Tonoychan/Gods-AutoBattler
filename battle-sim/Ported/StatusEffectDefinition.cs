using UnityEngine;

/// <summary>POCO status effect (Unity uses a ScriptableObject).</summary>
public sealed class StatusEffectDefinition
{
    public string name = "effect";
    public string displayName = "Effect";
    public EffectKind kind = EffectKind.Debuff;
    public Color color = new(0.9f, 0.4f, 0.2f);
    public int defaultDuration = 2;
    public bool lastsWholeFight;
    public int maxStacks = 1;
    public bool isControl;
    public bool removable = true;

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public string ColoredName => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{DisplayName}</color>";
}

/// <summary>Stub until status components are ported (1b.5+).</summary>
public class StatusEffectComponent { }

public sealed class StatusEffectInstance
{
    public StatusEffectDefinition Definition = null!;
    public HeroCombatant Target = null!;
    public HeroCombatant? Caster;
    public int RoundsLeft;
    public int Stacks = 1;
}