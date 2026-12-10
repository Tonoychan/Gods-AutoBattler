using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Profile popup (from the Town HUD's avatar). ProfileScreen fills it in.</summary>
public class ProfileView : MonoBehaviour
{
    public Button dim, close, rename;
    public AvatarIconView avatar;
    public TMP_Text playerName, power, renameLabel, count;
    public ScrollRect scroll;
    public RectTransform grid;
}
