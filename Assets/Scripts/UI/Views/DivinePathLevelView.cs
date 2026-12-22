using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One level of the Divine Path: its free reward, its number on the line, its Divine reward.</summary>
public class DivinePathLevelView : MonoBehaviour
{
    [Serializable] public class Cell { public Image line, back; public RectTransform tile; public Button claim; public GameObject claimed, locked; public CanvasGroup group; }

    public Cell free, divine;
    public Image lockIcon, ring, disc, lineLeft, lineRight;
    public TMP_Text number;
    public Color reached, notReached, discReached, discNot, freeBack, freeReady, freeDone, freeLine, readyLine, divineBack, divineLine;

    RewardTiles freeTile, divineTile;

    public void ShowReward(bool paid, RewardTileView prefab, RewardItem item)
    {
        var tiles = paid ? divineTile ??= new RewardTiles(divine.tile, prefab, 126f) : freeTile ??= new RewardTiles(free.tile, prefab, 126f);
        tiles.Show(item != null ? new[] { item } : new RewardItem[0]);
    }

    /// <param name="open">The level is reached.</param>
    public void ShowState(bool paid, bool open, bool isClaimed, bool isLocked)
    {
        var c = paid ? divine : free;
        bool ready = open && !isClaimed && !isLocked;
        c.claim.gameObject.SetActive(ready);
        c.claimed.SetActive(isClaimed);
        c.locked.SetActive(isLocked);
        c.group.alpha = isClaimed ? 0.6f : 1f;
        c.back.color = isClaimed ? freeDone : ready ? freeReady : paid ? divineBack : freeBack;
        c.line.color = ready ? readyLine : paid ? divineLine : freeLine;
    }

    public void ShowNumber(string text, bool open, bool nextOpen, bool first, bool last)
    {
        number.text = text;
        ring.color = open ? reached : notReached;
        disc.color = open ? discReached : discNot;
        lineLeft.color = open ? reached : notReached;
        lineRight.color = nextOpen ? reached : notReached;
        lineLeft.enabled = !first;
        lineRight.enabled = !last;
    }
}
