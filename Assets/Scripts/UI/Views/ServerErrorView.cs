using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The "something went wrong" popup when the server refuses a change. Built by HyperCasualKit.MakeServerError.</summary>
public class ServerErrorView : MonoBehaviour
{
    public TMP_Text title, message;
    public Button restart;
}
