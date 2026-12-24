using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One pack card on the Store screen.</summary>
public class StorePackView : MonoBehaviour
{
    public Image edge, background, icon;
    public GameObject ribbon;
    public new GameObject tag;   // hides Component.tag on purpose: the prefab wires it by this name
    public TMP_Text tagText, amount, bonus;
    public Button buy;
    public TMP_Text buyLabel;
}
