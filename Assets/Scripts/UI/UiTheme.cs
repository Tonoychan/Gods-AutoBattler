using TMPro;
using UnityEngine;

/// <summary>The game's UI look (sprites and fonts), shared by the screens that build their UI in code (see UiKit).</summary>
[CreateAssetMenu(fileName = "UiTheme", menuName = "Heroes/UI Theme")]
public class UiTheme : ScriptableObject
{
    public const string ResourcePath = "UiTheme";
    public Sprite panelSprite, violetSprite, orangeSprite, greenSprite;
    public TMP_FontAsset titleFont, bodyFont;
    public Material titleMaterial, bodyMaterial;

    static UiTheme instance;
    public static UiTheme Instance => instance != null ? instance : instance = Resources.Load<UiTheme>(ResourcePath);
}
