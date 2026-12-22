using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Trial of the Trimurti (design board "Trial of the Trimurti"): the floors on the left, the next fight in the middle, the
/// sections and the week's chests on the right. TrimurtiTowerScreen fills it in; built by HyperCasualKit.TrimurtiTower.cs.</summary>
public class TrimurtiTowerView : MonoBehaviour
{
    [Serializable] public class Floor { public GameObject root, boss, won; public Image line, back; public TMP_Text number, you; public AvatarIconView[] foes; }
    [Serializable] public class Section { public GameObject root, locked; public AvatarIconView face; public TMP_Text title, range, text, count; public UiProgressBar bar; public Image lockIcon; }
    [Serializable] public class Chest { public GameObject root; public Button tap, claim; public Image art; public TMP_Text label, state; public Sprite closed, open; }

    public Button back, tokens;
    public TMP_Text title, tokensText;
    [Tooltip("Top floor first.")] public Floor[] floors;
    public Color wonText, lostText, nowBack, nowLine, wonBack, otherBack, bossLine, otherLine;

    [Header("The next floor")]
    public Image arena;
    public TMP_Text floorTitle, level, twist, bossText, last, fightLabel;
    public Image[] foes;
    public GameObject bossBox;
    public RectTransform firstWin, bossWin;
    public RewardTileView tilePrefab;
    public TeamStripView team;
    public Button fight;

    [Header("Sections and the week")]
    public Section[] sections;
    public TMP_Text reset, climbed, barText;
    public UiProgressBar bar;
    public Chest[] chests;
    public CalloutView callout;

    /// <summary>Called once a second while open.</summary>
    public Action tick;
    float next;

    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 1f;
        tick?.Invoke();
    }
}
