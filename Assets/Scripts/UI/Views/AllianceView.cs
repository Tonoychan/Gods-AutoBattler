using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Alliance screen shell: background, header, coin pills, and the containers its views are built into.</summary>
public class AllianceView : MonoBehaviour
{
    public Button back;
    public TMP_Text subtitle, coins, allianceCoins;
    [Tooltip("Shown when not in an alliance (join / create).")]
    public RectTransform outside;
    [Tooltip("Shown in an alliance (the hub).")]
    public RectTransform inside;

    [Header("Look (parchment): sprites the screen swaps at runtime")]
    [Tooltip("Confirm / positive button (HELP, ACCEPT, OPEN).")] public Sprite green;
    [Tooltip("Main call-to-action button (ASK, CHOOSE, FIGHT).")] public Sprite orange;
    [Tooltip("Secondary button (CHECK-IN, +100).")] public Sprite blue;
    public Sprite red, grey;
    [Tooltip("Panel tabs.")] public Sprite tabOn, tabOff;
    [Tooltip("Toggle chips (filters, who can join).")] public Sprite chipOn, chipOff;
    [Tooltip("Emblem picker frames.")] public Sprite ringOn, ringOff;
    [Tooltip("Row progress fills: gold (yours, funded) and green (progress).")] public Sprite barGold, barGreen;
    public Color tabOnText = new Color(0.23f, 0.16f, 0.12f), tabOffText = Color.white;
    public Color chipOnText = Color.white, chipOffText = new Color(0.23f, 0.16f, 0.12f);
    [Tooltip("Item pictures: coins, alliance coins, skill shards, hero shards.")]
    public Sprite coinIcon, allianceCoinIcon, skillShardIcon, heroShardIcon;
    [Tooltip("Expedition map: stop disc, tick on cleared stops, the reward chest closed / open.")]
    public Sprite stageDisc, stageTick, chestClosed, chestOpen;
    [Tooltip("Font for text the screen makes at runtime (notes, map numbers).")]
    public TMP_FontAsset bodyFont, titleFont;
}
