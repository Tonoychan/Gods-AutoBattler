using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Mirror Brawl (phase 4 design board), two pages: the ladder (the week's heroes and skills, three opponents, chests by wins, the
/// board) and the player's team (the grid, two skills a hero, the pool). MirrorBrawlScreen fills it in; built by HyperCasualKit.MirrorBrawl.cs.</summary>
public class MirrorBrawlView : MonoBehaviour
{
    [Serializable] public class Foe { public GameObject root; public AvatarIconView face; public TMP_Text title, rating, win, lose, fightLabel; public Button fight; }
    [Serializable] public class SkillTile { public HoldButton hold; public Image icon, back; public TMP_Text title, sub; }
    [Serializable] public class HeroRow { public Button button; public Image back; public AvatarIconView face; public TMP_Text title, role; public Button[] slots; public Image[] icons, slotBacks; public GameObject[] plus; }
    [Serializable] public class Cell { public Button button; public Image back; public AvatarIconView face; public DragHandle drag; }

    public Button back, tokens;
    public TMP_Text title, timer, tokensText;
    public GameObject ladderPage, teamPage;

    [Header("The week")]
    public TMP_Text weekSub;
    public AvatarIconView[] heroes;
    public Button[] heroTaps;
    public TMP_Text[] roles;
    public SkillTile[] skills;
    public TMP_Text defence, defenceSub;
    public Button changeTeam;

    [Header("The ladder")]
    public TMP_Text rating;
    public TMP_Text place, fightsLeft, last;
    public Image[] fightDots;
    public Color dotFull, dotUsed;
    public Button reroll;
    public Foe[] foes;
    public TMP_Text wins, toNext;
    public UiProgressBar bar;
    public PowerSurgeView.Chest[] chests;
    public Sprite[] chestArt;
    public Sprite openChest;

    [Header("The board")]
    public BoardRowView rowTemplate;
    public BoardRowView mine;
    public RectTransform rows;
    public Button rankRewards;

    [Header("The team")]
    [Tooltip("Lane by lane from the top; in a lane the back first, the front last.")] public Cell[] cells;
    public Color cellEmpty, cellTaken, cellPicked;
    public RectTransform ghost;
    public AvatarIconView ghostFace;
    public HeroRow[] team;
    public Color rowNormal, rowPicked, slotNormal, slotPicked;
    public TMP_Text poolTitle, saveLabel;
    public SkillTile[] pool;
    public Color poolFree, poolUsed;
    public Button save;

    public CalloutView callout;

    /// <summary>Called once a second while open.</summary>
    public Action tick;
    float nextTick;

    void Update()
    {
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 1f;
        tick?.Invoke();
    }
}
