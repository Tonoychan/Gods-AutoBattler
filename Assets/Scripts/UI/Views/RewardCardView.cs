using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A hero / skill / shard / coin reward card (Summon results, Backpack).</summary>
public class RewardCardView : MonoBehaviour
{
    public Image background, picture;
    public TMP_Text cardName, cornerTag, badge;
    public GameObject shardMark;
    [Tooltip("Card backs: a new whole hero, a new whole skill, and shards (or a duplicate).")]
    public Sprite heroBack, skillBack, shardBack;

    public enum Kind { Hero, Skill, Shards }

    /// <summary>Shows the card back for this kind of reward (white tint: the sprite carries the colour).</summary>
    public void SetKind(Kind kind)
    {
        var s = kind == Kind.Hero ? heroBack : kind == Kind.Skill ? skillBack : shardBack;
        if (s == null) return;
        background.sprite = s;
        background.color = Color.white;
    }
}
