using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The World Map's card for a tapped empty spot: its coordinates, Share, Send troops and Teleport.</summary>
public class TileCardView : MonoBehaviour
{
    public TMP_Text title;
    public Button shareWorld, shareAlliance, troops, teleport, close;
    [Tooltip("A few words sent with the coordinates when shared (user).")] public TMP_InputField note;

    public const int NoteLength = 80;
    /// <summary>What Share sends: the place, then the typed note if there is one.</summary>
    public string ShareText(string place) => note != null && note.text.Trim().Length > 0 ? $"{place} · {note.text.Trim()}" : place;

    public bool Open => gameObject.activeSelf;

    /// <summary>A null alliance action hides its button (no alliance); the others close up.</summary>
    public void Show(string place, Action world, Action alliance, Action send, Action move)
    {
        gameObject.SetActive(true);
        title.text = place;
        if (note != null) { note.text = ""; note.gameObject.SetActive(true); }   // a new spot, a new note
        if (labels != null) SetLabels();   // back to Share / Send troops / Teleport
        Wire(shareWorld, world);
        Wire(shareAlliance, alliance);
        Wire(troops, send);
        Wire(teleport, move);
    }

    string[] labels;

    /// <summary>A camping squad's orders on the same card (user): Attack, Guard, March, Return; no note.</summary>
    public void ShowOrders(string place, Action attack, Action guard, Action march, Action back)
    {
        Show(place, attack, guard, march, back);
        if (note != null) note.gameObject.SetActive(false);
        SetLabels("Attack", "Guard", "March", "Return");
    }

    void SetLabels(params string[] text)
    {
        var buttons = new[] { shareWorld, shareAlliance, troops, teleport };
        labels ??= System.Array.ConvertAll(buttons, b => b.GetComponentInChildren<TMP_Text>(true).text);
        for (int i = 0; i < buttons.Length; i++) buttons[i].GetComponentInChildren<TMP_Text>(true).text = text.Length > i ? text[i] : labels[i];
    }

    static void Wire(Button b, Action a)
    {
        b.gameObject.SetActive(a != null);
        b.onClick.RemoveAllListeners();
        if (a != null) b.onClick.AddListener(() => a());
    }
}
