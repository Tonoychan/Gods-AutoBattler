using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One bottom corner of the battle HUD (your team left, the enemy right): the last skills that side used (they fade
/// after a few seconds) and the buffs/debuffs on that side, one line per effect. Built by HyperCasualKit.Battle.
/// </summary>
public class BattleSideView : MonoBehaviour
{
    [Serializable]
    public class Row
    {
        public GameObject root;
        public CanvasGroup group;
        public Image frame, icon;
        public TMP_Text title, info, rounds;
    }

    public Row[] feed;        // recent skills, newest at the bottom
    public Row[] effects;     // active effects, buffs first
    public TMP_Text more;
    public Color buffFrame = new Color(0.35f, 1f, 0.45f), debuffFrame = new Color(1f, 0.3f, 0.3f), skillFrame = new Color(1f, 0.85f, 0.4f);

    const float Show = 3f, Fade = 1f;   // seconds a used skill stays, then fades out

    readonly List<(Sprite icon, string text, float at)> used = new List<(Sprite, string, float)>();

    /// <summary>A skill this side just used (the newest goes to the bottom of the list).</summary>
    public void AddSkill(Sprite icon, string text)
    {
        used.Add((icon, text, Time.unscaledTime));
        if (used.Count > feed.Length) used.RemoveAt(0);
    }

    /// <summary>The effects on this side now, already grouped and sorted.</summary>
    public void ShowEffects(IReadOnlyList<(Sprite icon, string name, string info, bool buff, string rounds)> list)
    {
        for (int i = 0; i < effects.Length; i++)
        {
            var r = effects[i];
            bool on = i < list.Count;
            r.root.SetActive(on);
            if (!on) continue;
            var e = list[i];
            Fill(r, e.icon, e.name, e.info, e.buff ? buffFrame : debuffFrame);
            if (r.rounds != null && r.rounds.text != e.rounds) r.rounds.text = e.rounds;
        }
        int extra = list.Count - effects.Length;
        more.gameObject.SetActive(extra > 0);
        if (extra > 0) more.text = $"+{extra} more";
    }

    public void Clear()
    {
        used.Clear();
        ShowEffects(Array.Empty<(Sprite, string, string, bool, string)>());
    }

    RectTransform canvasRect;

    // full size on wide phones (canvas 2400+ wide); on narrower screens (16:9 tablets) it shrinks towards its corner
    // so it stays clear of the heroes, who stand closer to the edges there
    void FitToScreen()
    {
        if (canvasRect == null)
        {
            var c = GetComponentInParent<Canvas>();
            if (c == null) return;
            canvasRect = (RectTransform)c.rootCanvas.transform;
        }
        float k = Mathf.Clamp(canvasRect.rect.width / 2400f, 0.75f, 1f);
        if (!Mathf.Approximately(transform.localScale.x, k)) transform.localScale = new Vector3(k, k, 1f);
    }

    void Update()
    {
        FitToScreen();
        float now = Time.unscaledTime;
        used.RemoveAll(u => now - u.at > Show + Fade);
        // newest at the bottom: fill the rows from the last one up
        for (int i = 0; i < feed.Length; i++)
        {
            int k = used.Count - feed.Length + i;
            var r = feed[i];
            bool on = k >= 0;
            r.root.SetActive(on);
            if (!on) continue;
            var u = used[k];
            Fill(r, u.icon, u.text, "", skillFrame);
            r.group.alpha = Mathf.Clamp01(1f - (now - u.at - Show) / Fade);
        }
    }

    static void Fill(Row r, Sprite icon, string title, string info, Color frame)
    {
        r.frame.color = frame;
        r.icon.sprite = icon;
        r.icon.enabled = icon != null;
        if (r.title.text != title) r.title.text = title;
        if (r.info != null && r.info.text != info) r.info.text = info;
    }
}
