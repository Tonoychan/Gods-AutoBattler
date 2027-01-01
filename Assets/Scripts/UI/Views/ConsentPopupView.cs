using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The one-time "share usage data?" question (analytics + crash reports). Built by HyperCasualKit.MakeConsent.</summary>
public class ConsentPopupView : MonoBehaviour
{
    public TMP_Text title, message;
    public Button allow, decline;
}
