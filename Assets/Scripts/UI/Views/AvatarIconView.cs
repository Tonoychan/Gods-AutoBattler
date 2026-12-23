using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A player / hero avatar: the hero's face over its scenic backdrop (HeroDefinition.avatarBackground), clipped to a
/// rounded square with a frame. Used by the Town HUD, the Profile screen and the hero tiles.
/// </summary>
public class AvatarIconView : MonoBehaviour
{
    public Image background, face, frame;
    public TMP_Text initial;
    public GameObject lockIcon;

    // parchment look: a brown tile behind letters ("+3"), a dark outline, gold when picked
    static readonly Color EmptyBg = new Color(0.48f, 0.36f, 0.27f);
    static readonly Color PickedFrame = new Color(1f, 0.8f, 0.25f);
    static readonly Color IdleFrame = new Color(0.23f, 0.16f, 0.12f);   // dark brown outline

    /// <summary>Shows <paramref name="hero"/> (null: the letter <paramref name="fallback"/> on a plain backdrop).</summary>
    public void Show(HeroDefinition hero, bool owned = true, string fallback = "?")
    {
        bool has = hero != null;
        background.sprite = has ? hero.avatarBackground : null;
        background.color = !has || hero.avatarBackground == null ? EmptyBg : owned ? Color.white : new Color(0.3f, 0.33f, 0.36f);
        face.enabled = has;
        if (has)
        {
            face.sprite = HeroMenuArt.Face(hero);   // sharp portrait crop where the hero has one
            face.color = owned ? Color.white : new Color(0.22f, 0.25f, 0.28f);
        }
        if (initial != null)
        {
            initial.gameObject.SetActive(!has);
            initial.text = fallback;
        }
        if (lockIcon != null) lockIcon.SetActive(has && !owned);
    }

    /// <summary>A frame the player has won: a thick ring in its colour (after SetPicked). Empty: none.</summary>
    public void SetOrnate(string id)
    {
        if (frame == null) return;
        bool on = !string.IsNullOrEmpty(id);
        frame.pixelsPerUnitMultiplier = on ? 0.6f : 1.4f;
        if (on) frame.color = AvatarFrames.Tint(id);
    }

    /// <summary>After Show: greyed but still recognisable (a hero away on a duty).</summary>
    public void Dim() => face.color = background.color = new Color(0.5f, 0.5f, 0.5f);

    /// <summary>Gold frame for the selected avatar, a soft white one otherwise.</summary>
    public void SetPicked(bool picked)
    {
        if (frame != null) frame.color = picked ? PickedFrame : IdleFrame;
    }
}
