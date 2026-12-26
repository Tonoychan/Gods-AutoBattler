using UnityEngine;

/// <summary>On a frosted glass Image (material "UI/Glass"): keeps <see cref="GlassBlur"/> running while it is on screen.</summary>
public class GlassPanel : MonoBehaviour
{
    void OnEnable() => GlassBlur.AddUser();
    void OnDisable() => GlassBlur.RemoveUser();
}
