using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The World Map's card for a tapped empty spot: its coordinates, Share, Send troops and Teleport.</summary>
public class TileCardView : MonoBehaviour
{
    public TMP_Text title;
    public Button shareWorld, shareAlliance, troops, teleport, close;

    public bool Open => gameObject.activeSelf;

    /// <summary>A null alliance action hides its button (no alliance); the others close up.</summary>
    public void Show(string place, Action world, Action alliance, Action send, Action move)
    {
        gameObject.SetActive(true);
        title.text = place;
        Wire(shareWorld, world);
        Wire(shareAlliance, alliance);
        Wire(troops, send);
        Wire(teleport, move);
    }

    static void Wire(Button b, Action a)
    {
        b.gameObject.SetActive(a != null);
        b.onClick.RemoveAllListeners();
        if (a != null) b.onClick.AddListener(() => a());
    }
}
