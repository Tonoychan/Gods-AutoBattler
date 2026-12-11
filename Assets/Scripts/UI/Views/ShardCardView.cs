using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One shard stack (or the coins) in the Backpack: picture, name, and a shard bar, Combine or spare count.</summary>
public class ShardCardView : MonoBehaviour
{
    [Tooltip("Tapping the card opens the hero / skill details.")] public Button button;
    public Image background;
    [Tooltip("Hero shards: the hero's face.")] public AvatarIconView avatar;
    [Tooltip("Skill shards and coins: an icon in a rounded square.")] public GameObject iconRoot;
    public Image icon;
    public GameObject shardMark;
    public TMP_Text cardName, sub;
    public GameObject barRoot;
    public UiProgressBar bar;
    public TMP_Text barCount;
    public Button combine;
    [Tooltip("Spare shards (kept for star-ups) or the coin count.")] public GameObject countRoot;
    public TMP_Text countText;
}
