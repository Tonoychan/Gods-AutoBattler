using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The "Rewards Obtained" popup (Design board "Rewards"): dim backdrop, turning gold rays, red ribbon, a big card for
/// a new hero, a row of rarity-coloured reward tiles, "Tap anywhere to continue".
/// Tools > UI > Parchment > Rebuild Rewards Popup
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Rewards Popup", priority = 43)]
    public static void RebuildRewards()
    {
        var reg = Screens();
        BuildRewards(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildRewards(UiScreens reg, bool overwrite)
    {
        if (ParchmentKit.S("Rays") == null) ParchmentKit.MakeRays();
        reg.rewardTile = SavePrefab<RewardTileView>(MakeRewardTile(), ItemDir, "RewardTile", overwrite);
        reg.rewardsPopup = SavePrefab<RewardsPopupView>(MakeRewardsPopup(reg.rewardTile), ScreenDir, "RewardsPopup", overwrite);
    }

    const float RewardTileSize = 150f;

    /// <summary>A rarity-coloured square with the icon, the count bottom-right, a shard crystal top-left and the name below.</summary>
    static GameObject MakeRewardTile()
    {
        var go = NewUI("RewardTile");
        Size(go, RewardTileSize + 20f, RewardTileSize + 48f);
        var v = go.AddComponent<RewardTileView>();
        v.chests = new[] { GameIcon("Chest_Common"), GameIcon("Chest_Rare"), GameIcon("Chest_Epic"), GameIcon("Chest_Divine") };
        v.frame = ParchmentKit.S("Avatar_Ring");
        v.heroChoice = GameIcon("Nav_Heroes");
        v.tierBacks = new Sprite[6];
        for (int i = 0; i < 6; i++) v.tierBacks[i] = ParchmentKit.S("Rarity_" + (Rarity)i);
        v.coins = GameIcon("CoinStack");   // a coin reward reads as a pile of coins
        v.gems = GameIcon("GemPile");
        v.allianceCoins = GameIcon("AllianceCoin");
        v.heroShard = GameIcon("HeroShard");
        v.skillShard = GameIcon("SkillBook");
        v.xpScroll = GameIcon("XpScroll");
        v.upgradeStone = GameIcon("UpgradeStone");

        var tile = NewUI("Tile", go.transform);
        Pin((RectTransform)tile.transform, TC, Vector2.zero, new Vector2(RewardTileSize, RewardTileSize));
        v.background = AddImage(tile, v.tierBacks[0], true);
        v.background.raycastTarget = false;

        var clip = PClip(tile.transform, "Clip", 6f, 18f);
        var ic = NewUI("Icon", clip);
        Stretch((RectTransform)ic.transform, 16, 14, 16, 18);
        v.icon = AddImage(ic, v.coins, false);
        v.icon.preserveAspect = true;
        v.icon.raycastTarget = false;

        var mark = NewUI("ShardMark", tile.transform);
        Pin((RectTransform)mark.transform, TL, new Vector2(6f, -6f), new Vector2(44f, 44f));
        AddImage(mark, v.heroShard, false).raycastTarget = false;
        v.shardMark = mark;
        mark.SetActive(false);

        v.quantity = PText(tile.transform, "Quantity", "x1", 32, Color.white, TextAlignmentOptions.BottomRight, PFont.TitleOutlined);
        Stretch(v.quantity.rectTransform, 6, 6, 12, 6);

        v.label = PText(go.transform, "Label", "Reward", 22, ParchmentKit.Hex("F6ECDB"), TextAlignmentOptions.Center, PFont.Black,
                        BC, new Vector2(0f, 0f), new Vector2(RewardTileSize + 40f, 40f));
        v.label.enableAutoSizing = true;
        v.label.fontSizeMin = 14;
        v.label.fontSizeMax = 22;
        var sh = v.label.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.6f);
        sh.effectDistance = new Vector2(0f, -2f);
        return go;
    }

    static GameObject MakeRewardsPopup(RewardTileView tilePrefab)
    {
        var root = NewUI("RewardsPopup");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<RewardsPopupView>();
        v.tilePrefab = tilePrefab;

        // the whole screen is the "tap to continue" button
        var dim = root.AddComponent<Image>();
        dim.color = new Color(0.06f, 0.04f, 0.02f, 0.9f);   // linear colour space: needs more than the design's 0.72 to read as dark
        v.tapToClose = root.AddComponent<Button>();
        v.tapToClose.transition = Selectable.Transition.None;
        v.tapToClose.targetGraphic = dim;

        var rays = PImage(root.transform, "Rays", "Rays", MC, new Vector2(0f, 150f), new Vector2(1700f, 1700f));
        rays.color = new Color(1f, 0.84f, 0.47f, 0.18f);
        v.rays = rays.rectTransform;
        v.rays.pivot = new Vector2(0.5f, 0.5f);

        var win = NewUI("Window", root.transform);
        Stretch((RectTransform)win.transform, 0, 0, 0, 0);
        v.window = (RectTransform)win.transform;

        // red ribbon with darker folded tails behind its ends
        foreach (var (side, x) in new[] { ("TailL", -392f), ("TailR", 392f) })
        {
            var tail = PImage(win.transform, side, "Button_Red", TC, new Vector2(x, -82f), new Vector2(110f, 84f));
            tail.color = ParchmentKit.Hex("A8301F");
        }
        var ribbon = PImage(win.transform, "Ribbon", "Button_Red", TC, new Vector2(0f, -56f), new Vector2(720f, 112f));
        v.title = PText(ribbon.transform, "Title", "Rewards Obtained", 60, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.title.rectTransform, 30, 0, 30, 14);
        v.title.enableAutoSizing = true;
        v.title.fontSizeMin = 32;
        v.title.fontSizeMax = 60;

        // the new-hero card: gold back, full-figure menu art, dark name strip, stars, NEW badge
        var card = PImage(win.transform, "HeroCard", "Rarity_Legendary", TC, new Vector2(0f, -200f), new Vector2(280f, 370f));
        v.heroCard = card.gameObject;
        var cardClip = PClip(card.transform, "Clip", 7f, 18f);
        var pic = NewUI("Picture", cardClip);
        Stretch((RectTransform)pic.transform, 0, 0, 0, 60);
        v.heroPicture = AddImage(pic, null, false);
        v.heroPicture.preserveAspect = true;
        v.heroPicture.raycastTarget = false;
        var strip = PSolid(cardClip, "NameStrip", new Color(0.12f, 0.07f, 0.04f, 0.75f));
        BottomStrip(strip.rectTransform, 0, 0, 0, 96);
        v.heroName = PText(strip.transform, "Name", "Hero", 34, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined);
        Stretch(v.heroName.rectTransform, 16, 4, 10, 40);
        var starRow = NewUI("Stars", strip.transform);
        Pin((RectTransform)starRow.transform, BL, new Vector2(14f, 10f), new Vector2(240f, 32f));
        var hl = HRow(starRow, 2f, TextAnchor.MiddleLeft);
        hl.childControlWidth = hl.childControlHeight = false;
        v.starOn = ParchmentKit.S("Star");
        v.starOff = ParchmentKit.S("Star_Off");
        v.stars = new Image[6];
        for (int i = 0; i < 6; i++)
        {
            var s = NewUI("Star" + i, starRow.transform);
            Size(s, 30f, 32f);
            v.stars[i] = AddImage(s, v.starOff, false);
            v.stars[i].raycastTarget = false;
        }
        var badge = PImage(card.transform, "New", "Button_Red", TR, new Vector2(-8f, -8f), new Vector2(92f, 46f));
        var badgeText = PText(badge.transform, "Text", "NEW", 26, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(badgeText.rectTransform, 0, 0, 0, 6);
        v.newBadge = badge.gameObject;

        // the reward tiles, centred in a row
        var row = NewUI("Tiles", win.transform);
        v.tiles = (RectTransform)row.transform;
        Pin(v.tiles, MC, new Vector2(0f, v.tileYWithHero), new Vector2(1800f, RewardTileSize + 48f));
        var h = HRow(row, 26f, TextAnchor.MiddleCenter);
        h.childControlWidth = h.childControlHeight = false;
        h.childForceExpandWidth = h.childForceExpandHeight = false;

        v.hint = PText(root.transform, "Hint", "Tap anywhere to continue", 30, ParchmentKit.Hex("E8D6BB"), TextAlignmentOptions.Center, PFont.Black,
                       BC, new Vector2(0f, 50f), new Vector2(1000f, 44f));
        return root;
    }
}
