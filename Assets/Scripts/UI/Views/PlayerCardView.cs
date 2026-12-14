using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Player card popup (Design board "Player card"): another player's face, level, alliance, Town Hall, status,
/// power / honor / Arena rank, their most used heroes and your record against them, with Message, Invite, Scout and
/// Attack. Built by HyperCasualKit.MakePlayerCard; <see cref="PlayerCardPopup"/> fills it in.
/// </summary>
public class PlayerCardView : MonoBehaviour
{
    [Serializable]
    public class HeroSlot
    {
        public GameObject root;
        public AvatarIconView face;
        public TMP_Text level, fights;
        public Image[] stars;
    }

    public Button close, message, invite, scout, attack;
    public TextMeshProUGUI title;
    public AvatarIconView avatar;
    public TMP_Text playerName, level, sub, status, power, honor, arena, vsTitle, vsRecord, vsLast, heroesEmpty;
    public GameObject tagChip;
    public TMP_Text tagText;
    public Image statusDot;
    public HeroSlot[] heroes;
    public Sprite star, starOff;
}
