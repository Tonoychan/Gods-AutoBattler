using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The civilization choice (Docs/Civilizations.md): four cards (the civ's colour, name, line, its three starting
/// heroes, its perks), tap one, then CHOOSE. Built by HyperCasualKit.MakeCivChoice.</summary>
public class CivChoiceView : MonoBehaviour
{
    [Serializable]
    public class Card
    {
        public Button button;
        public Image background, band;
        [Tooltip("The gold rim while this card is picked.")] public GameObject picked;
        public TMP_Text name, line, perks;
        public Image[] faces;
    }

    public TMP_Text title, note;
    public Card[] cards;
    public Button choose;
    [Tooltip("Only when changing: the first choice can't be skipped.")] public Button close;
    public TMP_Text chooseLabel;
}
