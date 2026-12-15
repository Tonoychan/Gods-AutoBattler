using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The chat strip on the Town and World Map HUDs: the latest two lines of the world's or your alliance's chat, with
/// World / Alliance tabs on top. The choice is remembered and shared by both HUDs. The HUD wires the strip's own tap
/// (open the Chat screen on <see cref="Tab"/>).
/// </summary>
public class ChatTickerView : MonoBehaviour
{
    [SerializeField] Button worldTab, allianceTab;
    [SerializeField] TMP_Text lines;

    const string TabKey = "hud.chatTab";
    /// <summary>The alliance's chat (true) or the world's. The alliance's by default.</summary>
    public static bool OnAlliance => PlayerPrefs.GetInt(TabKey, 1) == 1;
    /// <summary>The Chat screen tab that matches the strip.</summary>
    public static ChatTab Tab => OnAlliance && Alliance.Service.Mine != null ? ChatTab.Alliance : ChatTab.World;

    void Awake()
    {
        worldTab.onClick.AddListener(() => { PlayerPrefs.SetInt(TabKey, 0); Refresh(); });
        allianceTab.onClick.AddListener(() => { PlayerPrefs.SetInt(TabKey, 1); Refresh(); });
    }

    void OnEnable()
    {
        GameChat.Changed += Refresh;
        ShardChatSync.Changed += Refresh;
        Alliance.Service.Changed += Refresh;
        Refresh();
    }

    void OnDisable()
    {
        GameChat.Changed -= Refresh;
        ShardChatSync.Changed -= Refresh;
        Alliance.Service.Changed -= Refresh;
    }

    public void Refresh()
    {
        if (lines == null) return;
        bool onAlliance = OnAlliance;
        TabLook(worldTab, !onAlliance);
        TabLook(allianceTab, onAlliance);
        List<string> shown;
        if (onAlliance)
        {
            var mine = Alliance.Service.Mine;
            if (mine == null) shown = new List<string> { "<color=#F2D27A>[Alliance]</color> Join an alliance to chat with it." };
            else
            {
                // online: the server's alliance chat (the Chat screen's alliance tab); offline: the device's
                var got = ShardChatSync.Active
                    ? ShardChatSync.Alliance.Select(l => (who: l.playerId == Account.PlayerId ? PlayerProfile.Name : l.senderName, l.text)).ToList()
                    : mine.chat.Select(m => (who: string.IsNullOrEmpty(m.memberId) ? "" : mine.Member(m.memberId)?.name ?? "", m.text)).ToList();
                shown = got.Skip(Math.Max(0, got.Count - 2)).Select(l => l.who.Length > 0
                    ? $"<color=#F2D27A>[Alliance] {l.who}:</color> {l.text}" : $"<color=#F2D27A>[Alliance]</color> {l.text}").ToList();
            }
        }
        else
        {
            IEnumerable<(string who, string text)> worldLines;
            if (ShardChatSync.Active)
            {
                worldLines = ShardChatSync.Global.Select(l =>
                    (l.playerId == Account.PlayerId ? PlayerProfile.Name : l.senderName, l.text));
            }
            else
            {
                worldLines = GameChat.World.Select(l =>
                {
                    var who = l.from == GameChat.Me ? PlayerProfile.Name : GameChat.WorldPerson(l.from)?.name ?? "";
                    return (who, l.text);
                });
            }
            var list = worldLines.ToList();
            shown = list.Skip(Math.Max(0, list.Count - 2)).Select(l =>
                $"<color=#9FE3DE>[World] {l.who}:</color> {l.text}").ToList();
        }
        if (shown.Count == 0) shown.Add("No messages yet. Say hello!");
        lines.text = string.Join("\n", shown);
    }

    /// <summary>The chosen chat tab is bright, the other dimmed.</summary>
    static void TabLook(Button tab, bool on)
    {
        if (tab == null) return;
        if (tab.targetGraphic != null) tab.targetGraphic.color = on ? Color.white : new Color(0.5f, 0.45f, 0.4f);
        var label = tab.GetComponentInChildren<TMP_Text>();
        if (label != null) label.color = on ? Color.white : new Color(0.85f, 0.85f, 0.85f);
    }
}
