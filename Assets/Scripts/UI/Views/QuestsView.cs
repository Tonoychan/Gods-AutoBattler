using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Quests (Design board "Daily Quests"): Daily / Weekly / Story tabs, the activity bar with five chests (Daily and
/// Weekly), and the quests in one scrolling column. QuestsScreen fills it in.
/// Built by Tools > UI > Parchment > Rebuild Quests Screen.
/// </summary>
public class QuestsView : MonoBehaviour
{
    public Button back;
    public TMP_Text resetTimer;

    [Header("Divine Path (hidden while no season runs)")]
    public GameObject passPill;
    public TMP_Text passLevel, passName, passGain;
    [Tooltip("\"40 / 100 to level 15\" on the Divine Path bar.")] public TMP_Text passProgress;
    public UiProgressBar passBar;

    [Header("Tabs (Daily, Weekly, Story)")]
    public Button[] tabs;
    public Image[] tabImages;
    public TMP_Text[] tabLabels;
    public GameObject[] tabBadges;
    public TMP_Text[] tabBadgeTexts;
    public Sprite tabOn, tabOff;
    public Color tabOnText = new Color(0.29f, 0.21f, 0.15f), tabOffText = Color.white;

    [Header("Activity (Daily and Weekly)")]
    public GameObject activityPanel;
    public TMP_Text activity;
    public UiProgressBar activityBar;
    public Button[] chests;
    public Image[] chestIcons;
    public TMP_Text[] chestPoints;
    [Tooltip("A ready chest shakes like it is trying to burst open: a burst every this many seconds.")]
    public float shakeEvery = 1.4f, shakeTime = 0.55f, shakeAngle = 9f;
    [Tooltip("Closed / open chest pictures, smallest to biggest.")]
    public Sprite[] chestClosed, chestOpen;
    [Tooltip("Chest pictures drawn facing the other way: shown mirrored so every chest faces the same side.")]
    public Sprite[] mirroredChests;

    [Header("Chest preview (tap a chest)")]
    [Tooltip("Full-screen and see-through: a tap anywhere closes it.")]
    public Button chestTip;
    public RectTransform chestTipBox, chestTipItems;
    public RewardTileView tipTilePrefab;

    [Header("Quest list")]
    [Tooltip("The scroll area: its top moves up on the Story tab, where there is no activity bar.")]
    public RectTransform listArea;
    public float listTopWithActivity = 194f, listTopAlone = 24f;
    [Tooltip("The Divine Path bar's room above the activity strip (0 while no season runs).")] public float passRoom = 96f;
    public ScrollRect scroll;
    public RectTransform list;
    public QuestRowView rowPrefab;
    [Tooltip("Icons by quest kind (Quests.Win, Quests.Summon, ...): kindNames[i] uses kindIcons[i].")]
    public string[] kindNames;
    public Sprite[] kindIcons;

    [Header("Claim animation")]
    [Tooltip("What flies from a claimed quest to the activity number.")]
    public Sprite flySprite;
    [Tooltip("Where the flying pieces are drawn (on top of everything).")]
    public RectTransform flyLayer;

    public CalloutView callout;

    /// <summary>Called once a second while open (the reset timer).</summary>
    public Action tick;
    float next;

    public Sprite KindIcon(string kind)
    {
        if (kindNames == null) return null;
        int i = Array.IndexOf(kindNames, kind);
        return i >= 0 && i < kindIcons.Length ? kindIcons[i] : null;
    }

    /// <summary>Shows a chest picture, mirrored if that picture faces the other way.</summary>
    public void SetChest(int i, Sprite s)
    {
        chestIcons[i].sprite = s;
        bool flip = mirroredChests != null && Array.IndexOf(mirroredChests, s) >= 0;
        chestIcons[i].rectTransform.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
    }

    bool[] ready;

    public void SetChestReady(int i, bool on)
    {
        if (ready == null || ready.Length != chests.Length) ready = new bool[chests.Length];
        ready[i] = on;
    }

    void Update()
    {
        // ready chests shake now and then, as if the lid is trying to burst open (on the holder, so a mirrored
        // picture stays mirrored and the button's hover scale isn't fought)
        if (ready != null)
            for (int i = 0; i < ready.Length; i++)
            {
                var holder = (RectTransform)chests[i].transform.parent;
                float angle = 0f, lift = 0f, squash = 0f;
                if (ready[i])
                {
                    // each chest on its own beat so they don't shake in unison
                    float t = (Time.unscaledTime + i * 0.37f) % shakeEvery;
                    if (t < shakeTime)
                    {
                        float k = t / shakeTime, fade = 1f - k;
                        angle = Mathf.Sin(k * Mathf.PI * 7f) * shakeAngle * fade;
                        lift = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 3.5f)) * 10f * fade;
                        squash = Mathf.Sin(k * Mathf.PI * 7f) * 0.06f * fade;
                    }
                }
                holder.localRotation = Quaternion.Euler(0f, 0f, angle);
                holder.localScale = new Vector3(1f + squash, 1f - squash, 1f);
                var art = (RectTransform)chestIcons[i].transform;
                art.anchoredPosition = new Vector2(0f, lift);
            }
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 1f;
        tick?.Invoke();
    }
}
