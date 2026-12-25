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

    Color? claimedInk;

    /// <param name="open">The level is reached.</param>
    /// <param name="need">Not reached yet: what it still takes ("120 more pts"), shown where "Claimed" goes (an empty
    /// space looked unfinished: user).</param>
    public void ShowState(bool paid, bool open, bool isClaimed, bool isLocked, string need = null)
    {
        var c = paid ? divine : free;
        bool ready = open && !isClaimed && !isLocked, waiting = !open && !isClaimed && !isLocked && need != null;
        c.claim.gameObject.SetActive(ready);
        c.claimed.SetActive(isClaimed || waiting);
        if (c.claimed.TryGetComponent<TMP_Text>(out var label))
        {
            claimedInk ??= label.color;
            label.enableAutoSizing = true;   // whatever the words, inside the card
            label.fontSizeMin = 12;
            label.fontSizeMax = 22;
            label.text = isClaimed ? "Claimed" : need;
            label.color = isClaimed ? claimedInk.Value : new Color(0.48f, 0.38f, 0.28f, 0.85f);
        }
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
