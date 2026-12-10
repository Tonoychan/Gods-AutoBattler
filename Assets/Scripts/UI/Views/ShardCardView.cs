using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One shard stack (or the coins) in the Backpack.</summary>
public class ShardCardView : MonoBehaviour
{
    public Image background, frame, picture;
    public GameObject shardMark;
    public TMP_Text cardName, sub, bigCount;
    public GameObject barRoot;
    public UiProgressBar bar;
    public TMP_Text barCount;
    public Button combine;
}
