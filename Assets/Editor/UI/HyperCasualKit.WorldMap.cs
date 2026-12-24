using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// The World Map: Screens/WorldMapHud.prefab (parchment look) and Assets/Scenes/WorldMap.unity.
///   Tools > UI > Parchment > Rebuild World Map
/// </summary>
public static partial class HyperCasualKit
{
    const string WorldMapScene = "Assets/Scenes/WorldMap.unity";

    [MenuItem("Tools/UI/Parchment/Rebuild World Map", priority = 60)]
    public static void RebuildWorldMap()
    {
        BuildKit(false);
        Directory.CreateDirectory(ScreenDir);
        var path = $"{ScreenDir}/WorldMapHud.prefab";
        var root = MakeWorldMapHud();
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        BuildWorldMapScene(path);
    }

    /// <summary>Only the HUD prefab: the map scene is left as it is.</summary>
    [MenuItem("Tools/UI/Parchment/Rebuild World Map HUD only", priority = 61)]
    public static void RebuildWorldMapHud()
    {
        BuildKit(false);
        var root = MakeWorldMapHud();
        PrefabUtility.SaveAsPrefabAsset(root, $"{ScreenDir}/WorldMapHud.prefab");
        Object.DestroyImmediate(root);
    }

    /// <summary>The card for a tapped empty spot (bottom middle): its coordinates over a row of buttons.</summary>
    static TileCardView MakeTileCard(Transform root)
    {
        var card = PImage(root, "TileCard", "Panel", BC, new Vector2(0f, 24f), new Vector2(1010f, 304f), true);
        var v = card.gameObject.AddComponent<TileCardView>();
        v.title = PText(card.transform, "Place", "X 0 · Y 0", 36, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
        TopStrip(v.title.rectTransform, 80, 20, 80, 50);
        var close = Kit("IconButton_Close", card.transform);
        close.name = "Close";
        Pin((RectTransform)close.transform, TR, new Vector2(-8f, -8f), new Vector2(56f, 56f));
        v.close = close.GetComponent<Button>();
        // a note to send with the coordinates (user): "Gather here", "Big beast"...
        var bg = PImage(card.transform, "Note", "Input", TL, Vector2.zero, Vector2.zero, true);
        CornerRadius(bg, 18f);
        TopStrip(bg.rectTransform, 24, 82, 24, 76);
        var area = NewUI("TextArea", bg.transform);
        Stretch((RectTransform)area.transform, 22, 6, 22, 6);
        area.AddComponent<RectMask2D>();
        var ph = PText(area.transform, "Placeholder", "Add a note to share with it (optional)", 28, new Color(ParchmentKit.InkSoft.r, ParchmentKit.InkSoft.g, ParchmentKit.InkSoft.b, 0.55f), TextAlignmentOptions.Left, PFont.Black);
        ph.rectTransform.Fill();
        var text = PText(area.transform, "Text", "", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
        text.rectTransform.Fill();
        var f = bg.gameObject.AddComponent<TMP_InputField>();
        f.targetGraphic = bg;
        f.textViewport = (RectTransform)area.transform;
        f.textComponent = text;
        f.placeholder = ph;
        f.characterLimit = TileCardView.NoteLength;
        f.lineType = TMP_InputField.LineType.SingleLine;
        f.caretColor = ParchmentKit.Ink;
        f.customCaretColor = true;
        f.caretWidth = 3;
        f.selectionColor = new Color(ParchmentKit.Teal.r, ParchmentKit.Teal.g, ParchmentKit.Teal.b, 0.35f);
        v.note = f;
        var row = NewUI("Buttons", card.transform);
        BottomStrip((RectTransform)row.transform, 24, 28, 24, 84);
        var h = row.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 16f;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = true;
        (v.shareWorld, _) = PButton(row.transform, "ShareWorld", "Button_Teal", "Share: World", 27, MC, Vector2.zero, new Vector2(220f, 84f));
        (v.shareAlliance, _) = PButton(row.transform, "ShareAlliance", "Button_Teal", "Share: Alliance", 27, MC, Vector2.zero, new Vector2(220f, 84f));
        (v.troops, _) = PButton(row.transform, "Troops", "Button_Gold", "Send troops", 27, MC, Vector2.zero, new Vector2(220f, 84f));
        (v.teleport, _) = PButton(row.transform, "Teleport", "Button_Gold", "Teleport", 27, MC, Vector2.zero, new Vector2(220f, 84f));
        card.gameObject.SetActive(false);
        return v;
    }

    static GameObject MakeWorldMapHud()
    {
        var t = UiTheme.Instance;
        var root = NewUI("WorldMapHud");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var view = root.AddComponent<WorldMapHudView>();
        var so = new SerializedObject(view);
        void Ref(string field, Object value) => so.FindProperty(field).objectReferenceValue = value;

        // ---------------------------------------------------------------- player (top left), as on the Town HUD
        var icon = NestItem(AvatarIconPrefab(), root.transform, "Avatar");
        Pin((RectTransform)icon.transform, TL, new Vector2(24f, -20f), new Vector2(116f, 116f));
        var avatarHit = icon.GetComponent<Image>();
        avatarHit.raycastTarget = true;
        Ref("profile", PTap(icon, avatarHit, null, 1.04f));
        Ref("avatarIcon", icon.GetComponent<AvatarIconView>());
        var namePill = PImage(root.transform, "Name", "Card_Outlined", TL, new Vector2(152f, -22f), new Vector2(300f, 46f));
        var name = PText(namePill.transform, "Text", "Player", 24, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
        Stretch(name.rectTransform, 12, 0, 12, 2);
        Ref("playerName", name);
        var powerPill = PImage(root.transform, "Power", "Pill_DarkSolid", TL, new Vector2(152f, -76f), new Vector2(300f, 50f));
        var bolt = NewUI("Bolt", powerPill.transform);
        Pin((RectTransform)bolt.transform, ML, new Vector2(14f, 0f), new Vector2(36f, 36f));
        var bi = AddImage(bolt, HudIcon("Bolt"), false);
        bi.color = ParchmentKit.Hex("9FE0FF");
        bi.raycastTarget = false;
        var power = PText(powerPill.transform, "Value", "0", 28, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(power.rectTransform, 60, 0, 14, 3);
        Ref("power", power);
        var honorPill = PImage(root.transform, "Honor", "Pill_DarkSolid", TL, new Vector2(152f, -132f), new Vector2(300f, 50f), true);
        Ref("honorButton", PTap(honorPill.gameObject, honorPill, null, 1.04f));   // opens the Honor shop
        var hi = NewUI("Icon", honorPill.transform);
        Pin((RectTransform)hi.transform, ML, new Vector2(14f, 0f), new Vector2(36f, 36f));
        var hii = AddImage(hi, HudIcon("Swords"), false);
        hii.color = ParchmentKit.Hex("FFD36B");
        hii.raycastTarget = false;
        var honor = PText(honorPill.transform, "Value", "0", 28, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(honor.rectTransform, 60, 0, 14, 3);
        Ref("honor", honor);

        // ---------------------------------------------------------------- Builders, Research, Marches (left, under the player), as on the Town HUD
        Ref("trackers", Trackers(root.transform, new Vector2(24f, -204f)));

        // ---------------------------------------------------------------- server + tile (beside the player: the resources need the middle)
        var coordPill = PImage(root.transform, "Coords", "Pill_DarkSolid", TL, new Vector2(464f, -24f), new Vector2(344f, 58f));
        var coords = PText(coordPill.transform, "Text", "Server #1 · X 0 · Y 0", 26, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(coords.rectTransform, 12, 0, 12, 3);
        Fit(coords, 18f);
        Ref("coords", coords);

        // ---------------------------------------------------------------- your rally: who joined, when it sets off (under the coords)
        var rallyPill = PImage(root.transform, "Rally", "Pill_DarkSolid", TC, new Vector2(0f, -88f), new Vector2(640f, 84f), true);
        rallyPill.color = ParchmentKit.Hex("8A3A2A");
        var rallyText = PText(rallyPill.transform, "Text", "Rally", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(rallyText.rectTransform, 16, 4, 16, 6);
        rallyText.raycastTarget = false;
        rallyPill.gameObject.SetActive(false);
        Ref("rallyPill", rallyPill.gameObject);
        Ref("invasion", MakeInvasionBanner(root.transform));
        Ref("siege", MakeSiegeBanner(root.transform));
        Ref("dragon", MakeDragonBanner(root.transform));
        Ref("hunt", MakeHuntBanner(root.transform));
        Ref("rallyTap", PTap(rallyPill.gameObject, rallyPill, null, 1.02f));
        Ref("rallyText", rallyText);

        // ---------------------------------------------------------------- gems + coins (top right)
        void Currency(string field, string label, Sprite sprite, float x)
        {
            var pill = PImage(root.transform, label, "Pill_DarkSolid", TR, new Vector2(x, -24f), new Vector2(250f, 58f));
            var ic = NewUI("Icon", pill.transform);
            Pin((RectTransform)ic.transform, ML, new Vector2(8f, 0f), new Vector2(44f, 44f));
            AddImage(ic, sprite, false).raycastTarget = false;
            var v = PText(pill.transform, "Value", "0", 28, Color.white, TextAlignmentOptions.Left, PFont.Black);
            Stretch(v.rectTransform, 62, 0, 66, 3);
            Ref(field, v);
            PStorePlus(pill.transform, field == "coins");
        }
        Currency("gems", "Gems", t.gemIcon != null ? t.gemIcon : GameIcon("GemPile"), -24f);
        Currency("coins", "Coins", t.coinIcon, -286f);
        // the Town's resources left of them; Stone last: hidden until the Quarry opens, so no gap
        EnsureResourceIcons();
        int slot = 0;
        foreach (var (field, sprite) in new[] { ("food", t.foodIcon), ("wood", t.woodIcon), ("stone", t.stoneIcon) })
        {
            var text = ResourcePill(root.transform, char.ToUpper(field[0]) + field.Substring(1), sprite, 0f);
            var pill = text.transform.parent.GetComponent<Image>();
            pill.sprite = ParchmentKit.S("Pill_DarkSolid");
            Pin(pill.rectTransform, TR, new Vector2(-546f - 178f * slot++, -24f), new Vector2(170f, 58f));
            Ref(field, text);
        }

        // ---------------------------------------------------------------- Mail, Quests, Events, Deals (right, as on the Town HUD)
        void Side(string field, string label, string icon, float y)
        {
            var b = PImage(root.transform, label, "Button_Square", TR, new Vector2(-32f, y), new Vector2(104f, 104f), true);
            var ic = NewUI("Icon", b.transform);
            Pin((RectTransform)ic.transform, MC, new Vector2(0f, 4f), new Vector2(82f, 82f));
            AddImage(ic, GameIcon(icon), false).raycastTarget = false;
            // on a dark pill (as the stats top left): map labels pass under these buttons and ran into the text
            PImage(b.transform, "LabelBack", "Pill_DarkSolid", BC, new Vector2(0f, -32f), new Vector2(116f, 34f));
            PText(b.transform, "Label", label, 26, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, -34f), new Vector2(180f, 38f));
            Ref(field, PTap(b.gameObject, b, null, 1.05f));
            if (field == "mail" || field == "quests")
            {
                var dot = PDot(b.transform, TR, new Vector2(12f, 12f), 46f);
                var n = PText(dot.transform, "Count", "1", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
                Stretch(n.rectTransform, 0, 0, 0, 3);
                Ref(field + "Dot", dot);
                Ref(field + "Count", n);
                dot.SetActive(false);
            }
            else if (field == "events" || field == "deals")
            {
                var dot = PDot(b.transform, TR, new Vector2(8f, 8f), 34f);   // today's sign-in / a deal is waiting
                Ref(field + "Dot", dot);
                dot.SetActive(false);
            }
        }
        Side("quests", "Quests", "Tile_Quests", -112f);
        Side("events", "Events", "Nav_Events", -258f);
        Side("mail", "Mail", "Nav_Mail", -404f);
        Side("deals", "Shop", "Tile_Gifts", -550f);   // named Shop (user, 2026-12-23); opens Deals

        // chat strip bottom left, as on the Town HUD
        var chatStrip = ChatTicker(root.transform, new Vector2(24f, 24f));
        chatStrip.GetComponent<Image>().sprite = ParchmentKit.S("Pill_DarkSolid");   // as the other pills over the map
        Ref("chat", chatStrip.GetComponent<Button>());

        // ---------------------------------------------------------------- My Castle + Town (bottom right)
        var mine = PImage(root.transform, "MyCastle", "Button_Square", BR, new Vector2(-226f, 24f), new Vector2(132f, 132f), true);
        var mi = NewUI("Icon", mine.transform);
        Pin((RectTransform)mi.transform, MC, new Vector2(0f, 12f), new Vector2(76f, 76f));
        AddImage(mi, HudIcon("Eye"), false).raycastTarget = false;
        PText(mine.transform, "Label", "My Castle", 24, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, 6f), new Vector2(170f, 32f));
        Ref("myCastle", PTap(mine.gameObject, mine, null, 1.05f));

        var town = PImage(root.transform, "Town", "Button_Gold", BR, new Vector2(-24f, 24f), new Vector2(180f, 170f), true);
        var ti = NewUI("Icon", town.transform);
        Pin((RectTransform)ti.transform, TC, new Vector2(0f, -10f), new Vector2(104f, 96f));
        AddImage(ti, GameIcon("Nav_Campaign"), false).raycastTarget = false;
        PText(town.transform, "Label", "Town", 38, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, 22f), new Vector2(180f, 46f));
        Ref("town", PTap(town.gameObject, town, null, 1.05f));

        // ---------------------------------------------------------------- info card (bottom middle)
        var card = PImage(root.transform, "Card", "Panel", BC, new Vector2(0f, 24f), new Vector2(760f, 300f), true);
        Ref("card", card.gameObject);
        var pic = PImage(card.transform, "IconBack", "Card", ML, new Vector2(26f, 6f), new Vector2(190f, 190f));
        CornerRadius(pic, 18f);
        var picIcon = NewUI("Icon", pic.transform);
        Stretch((RectTransform)picIcon.transform, 10, 10, 10, 10);
        var cardIcon = AddImage(picIcon, null, false);
        cardIcon.raycastTarget = false;
        Ref("cardIcon", cardIcon);
        var cardAv = NestItem(AvatarIconPrefab(), pic.transform, "Avatar");
        Stretch((RectTransform)cardAv.transform, 10, 10, 10, 10);
        cardAv.SetActive(false);
        Ref("cardAvatar", cardAv.GetComponent<AvatarIconView>());
        var title = PText(card.transform, "Title", "Name", 36, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Title);
        Stretch(title.rectTransform, 236, 26, 80, 180);
        Ref("cardTitle", title);
        var sub = PText(card.transform, "Sub", "Kind", 24, ParchmentKit.Hex("8A5A2B"), TextAlignmentOptions.TopLeft, PFont.Black);
        Stretch(sub.rectTransform, 236, 72, 30, 146);
        Ref("cardSub", sub);
        var body = PText(card.transform, "Body", "Details", 23, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Body);
        Stretch(body.rectTransform, 236, 108, 232, 28);
        body.textWrappingMode = TextWrappingModes.Normal;
        Ref("cardBody", body);
        (var act, var actLabel) = PButton(card.transform, "Action", "Button_Teal", "Enter", 30, BR, new Vector2(-28f, 30f), new Vector2(200f, 84f));
        Ref("cardAction", act);
        Ref("cardActionLabel", actLabel);
        var close = Kit("IconButton_Close", card.transform);
        close.name = "Close";
        Pin((RectTransform)close.transform, TR, new Vector2(-8f, -8f), new Vector2(56f, 56f));
        Ref("cardClose", close.GetComponent<Button>());

        // ---------------------------------------------------------------- castle card (a Player-Castle: yours or another player's)
        var cc = PImage(root.transform, "CastleCard", "Panel", BC, new Vector2(0f, 24f), new Vector2(780f, 340f), true);
        Ref("castleCard", cc.gameObject);
        var ccAv = NestItem(AvatarIconPrefab(), cc.transform, "Avatar");
        Pin((RectTransform)ccAv.transform, TL, new Vector2(34f, -30f), new Vector2(168f, 168f));
        Ref("castleAvatar", ccAv.GetComponent<AvatarIconView>());
        var ccHit = ccAv.GetComponent<Image>();
        ccHit.raycastTarget = true;
        Ref("castleProfile", PTap(ccAv, ccHit, null, 1.04f));   // opens the Player card (yours: the Profile)
        Ref("castleLevel", PLevelBadge(ccAv.transform, TR, new Vector2(14f, 14f), 56f));
        var you = PImage(cc.transform, "You", "Button_Teal", TL, new Vector2(72f, -180f), new Vector2(92f, 36f));
        PText(you.transform, "Label", "YOU", 20, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, MC, new Vector2(0f, 2f), new Vector2(92f, 30f));
        Ref("castleYou", you.gameObject);
        var cpill = PImage(cc.transform, "Coords", "Pill_Dark", TL, new Vector2(26f, -226f), new Vector2(184f, 50f));
        cpill.color = ParchmentKit.Hex("6E5A48");
        var ccoords = PText(cpill.transform, "Text", "X 0 · Y 0", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(ccoords.rectTransform, 8, 0, 8, 3);
        Ref("castleCoords", ccoords);

        var cname = PText(cc.transform, "Name", "Name", 40, ParchmentKit.Ink, TextAlignmentOptions.MidlineLeft, PFont.Title, TL, new Vector2(226f, -30f), new Vector2(360f, 56f));
        cname.textWrappingMode = TextWrappingModes.NoWrap;
        cname.overflowMode = TextOverflowModes.Ellipsis;
        Ref("castleName", cname);
        var chip = PImage(cc.transform, "Tag", "Button_Square", TL, new Vector2(420f, -36f), new Vector2(124f, 44f));
        var chipIcon = NewUI("Icon", chip.transform);
        Pin((RectTransform)chipIcon.transform, ML, new Vector2(12f, 2f), new Vector2(20f, 22f));
        var chipImg = AddImage(chipIcon, HudIcon("Shield"), false);
        chipImg.color = ParchmentKit.Hex("8A5A2B");
        chipImg.raycastTarget = false;
        var chipText = PText(chip.transform, "Text", "[TAG]", 22, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
        Stretch(chipText.rectTransform, 34, 0, 8, 5);
        Ref("castleTagChip", chip.gameObject);
        Ref("castleTag", chipText);

        TextMeshProUGUI StatPill(string name, string icon, string tint, float x, string label)
        {
            var p = PImage(cc.transform, name, "Pill_Dark", TL, new Vector2(x, -92f), new Vector2(255f, 54f));
            p.color = ParchmentKit.Hex("6E5A48");   // darker on the cream panel than on the map
            var ic = NewUI("Icon", p.transform);
            Pin((RectTransform)ic.transform, ML, new Vector2(16f, 1f), new Vector2(30f, 30f));
            var im = AddImage(ic, HudIcon(icon), false);
            im.color = ParchmentKit.Hex(tint);
            im.preserveAspect = true;
            im.raycastTarget = false;
            var v = PText(p.transform, "Value", "0", 28, Color.white, TextAlignmentOptions.MidlineLeft, PFont.Black);
            Stretch(v.rectTransform, 56, 0, 10, 3);
            PText(p.transform, "Label", label, 16, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, -22f), new Vector2(200f, 20f));
            Ref(name == "Power" ? "castlePowerPill" : name == "Honor" ? "castleHonorPill" : "castleDefencePill", p.rectTransform);
            return v;
        }
        Ref("castlePower", StatPill("Power", "Bolt", "9FE0FF", 226f, "POWER"));
        Ref("castleHonor", StatPill("Honor", "Swords", "FFD36B", 491f, "HONOR"));
        Ref("castleDefence", StatPill("Defence", "Shield", "B9E58C", 580f, "DEFENCE PTS"));

        var st = PImage(cc.transform, "Status", "Card_Outlined", TL, new Vector2(226f, -172f), new Vector2(300f, 46f));
        var dot = PImage(st.transform, "Dot", "Circle", ML, new Vector2(16f, 1f), new Vector2(14f, 14f));
        dot.type = Image.Type.Simple;
        Ref("castleStatusDot", dot);
        var stText = PText(st.transform, "Text", "Status", 22, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineLeft, PFont.Black);
        Stretch(stText.rectTransform, 40, 0, 10, 3);
        stText.textWrappingMode = TextWrappingModes.NoWrap;
        Ref("castleStatus", stText);

        (var dz, var dzLabel) = DouseButton(cc.transform, TL, new Vector2(536f, -166f), new Vector2(214f, 58f));
        Ref("castleDouse", dz);
        Ref("castleDouseLabel", dzLabel);

        (var cAct, var cActLabel) = PButton(cc.transform, "Action", "Button_Teal", "Attack", 32, BR, new Vector2(-30f, 28f), new Vector2(210f, 84f));
        Ref("castleAction", cAct);
        Ref("castleActionLabel", cActLabel);
        (var scout, var scoutLabel) = PButton(cc.transform, "Scout", "Button_Gold", "Scout", 30, BR, new Vector2(-256f, 28f), new Vector2(180f, 84f));
        scoutLabel.rectTransform.offsetMin = new Vector2(52f, scoutLabel.rectTransform.offsetMin.y);
        var eye = NewUI("Eye", scout.transform);
        Pin((RectTransform)eye.transform, ML, new Vector2(18f, 4f), new Vector2(40f, 26f));
        var eyeImg = AddImage(eye, HudIcon("Eye"), false);
        eyeImg.preserveAspect = true;
        eyeImg.raycastTarget = false;
        Ref("castleScout", scout);
        // own castle only: set the Castle Defence lineup (same slot as Scout, which only opponents have)
        (var defL, var defLLabel) = PButton(cc.transform, "DefenceLineup", "Button_Gold", "Defence Lineup", 26, BR, new Vector2(-256f, 28f), new Vector2(270f, 84f));
        defLLabel.rectTransform.offsetMin = new Vector2(56f, defLLabel.rectTransform.offsetMin.y);
        var shi = NewUI("Shield", defL.transform);
        Pin((RectTransform)shi.transform, ML, new Vector2(20f, 4f), new Vector2(32f, 34f));
        var shiImg = AddImage(shi, HudIcon("Shield"), false);
        shiImg.preserveAspect = true;
        shiImg.raycastTarget = false;
        Ref("castleDefenceLineup", defL);

        var cClose = Kit("IconButton_Close", cc.transform);
        cClose.name = "Close";
        Pin((RectTransform)cClose.transform, TR, new Vector2(-8f, -8f), new Vector2(60f, 60f));
        Ref("castleClose", cClose.GetComponent<Button>());
        var share = NewUI("Share", cc.transform);
        Pin((RectTransform)share.transform, TR, new Vector2(-76f, -8f), new Vector2(60f, 60f));
        var shareImg = AddImage(share, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Hyper_Casual_UI/Sprites/Icons/Share.png"), false);
        Ref("castleShare", PTap(share, shareImg, null, 1.06f));

        var shp = PImage(cc.transform, "SharePanel", "Panel", TR, new Vector2(-8f, -74f), new Vector2(300f, 214f), true);
        Ref("sharePanel", shp.gameObject);
        var shpShadow = shp.gameObject.AddComponent<Shadow>();
        shpShadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
        shpShadow.effectDistance = new Vector2(0f, -8f);
        var spTitle = PText(shp.transform, "Title", "Share to", 20, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineLeft, PFont.Black, TL, new Vector2(24f, -18f), new Vector2(252f, 30f));
        Ref("shareTitle", spTitle);
        Button ShareRow(string name, string text, float y)
        {
            var r = PImage(shp.transform, name, "Card_Outlined", TL, new Vector2(20f, y), new Vector2(260f, 58f), true);
            var l = PText(r.transform, "Label", text, 24, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
            Stretch(l.rectTransform, 10, 0, 10, 3);
            return PTap(r.gameObject, r, l, 1.03f);
        }
        Ref("shareGlobal", ShareRow("Global", "Global chat", -58f));
        Ref("shareAlliance", ShareRow("Alliance", "Alliance chat", -126f));
        cc.gameObject.SetActive(false);
        Ref("siteCard", MakeSiteCard(root.transform));
        Ref("tileCard", MakeTileCard(root.transform));

        // ---------------------------------------------------------------- Squads button (left of My Castle)
        var sq = PImage(root.transform, "Squads", "Button_Square", BR, new Vector2(-376f, 24f), new Vector2(132f, 132f), true);
        var si = NewUI("Icon", sq.transform);
        Pin((RectTransform)si.transform, MC, new Vector2(0f, 12f), new Vector2(84f, 84f));
        AddImage(si, GameIcon("Tile_War"), false).raycastTarget = false;
        PText(sq.transform, "Label", "Squads", 24, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, 6f), new Vector2(170f, 32f));
        Ref("squadsButton", PTap(sq.gameObject, sq, null, 1.05f));

        // Find beside Squads (user, 2026-12-23): beasts, High Beasts and resource points by level
        EnsureFindIcon();
        var fd = PImage(root.transform, "Find", "Button_Square", BR, new Vector2(-526f, 24f), new Vector2(132f, 132f), true);
        var fi = NewUI("Icon", fd.transform);
        Pin((RectTransform)fi.transform, MC, new Vector2(0f, 12f), new Vector2(84f, 84f));
        AddImage(fi, GameIcon("Find"), false).raycastTarget = false;
        PText(fd.transform, "Label", "Find", 24, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, BC, new Vector2(0f, 6f), new Vector2(170f, 32f));
        Ref("find", PTap(fd.gameObject, fd, null, 1.05f));

        // ---------------------------------------------------------------- Squads panel (middle)
        var panel = PImage(root.transform, "SquadsPanel", "Panel", MC, new Vector2(0f, 0f), new Vector2(1340f, 930f), true);
        Ref("squads", panel.gameObject);
        PText(panel.transform, "Title", "Squads", 44, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title, TC, new Vector2(0f, -26f), new Vector2(600f, 56f));
        Ref("squadsHint", PText(panel.transform, "Hint", "Pick a squad", 24, ParchmentKit.Hex("8A5A2B"), TextAlignmentOptions.Center, PFont.Black, TC, new Vector2(0f, -84f), new Vector2(1000f, 34f)));
        var pc = PImage(panel.transform, "Close", "Button_Square", TR, new Vector2(-18f, -18f), new Vector2(64f, 64f), true);
        var pci = NewUI("Icon", pc.transform);
        Stretch((RectTransform)pci.transform, 14, 14, 14, 14);
        AddImage(pci, t.closeIcon, false).raycastTarget = false;
        Ref("squadsClose", PTap(pc.gameObject, pc, null, 1.06f));
        var rowsProp = so.FindProperty("squadRows");
        rowsProp.arraySize = WorldRules.MaxSquads;
        for (int i = 0; i < WorldRules.MaxSquads; i++)
            rowsProp.GetArrayElementAtIndex(i).objectReferenceValue = MakeSquadRow(panel.transform, i, new Vector2(0f, -136f - i * 164f));
        (var heal, var healLabel) = PButton(panel.transform, "Heal", "Button_Gold", "No heroes down", 28, BC, new Vector2(0f, 26f), new Vector2(440f, 84f));
        healLabel.rectTransform.offsetMin = new Vector2(70f, healLabel.rectTransform.offsetMin.y);
        var hg = NewUI("Gem", heal.transform);
        Pin((RectTransform)hg.transform, ML, new Vector2(26f, 3f), new Vector2(46f, 46f));
        var hgi = AddImage(hg, GameIcon("GemPile"), false);
        hgi.preserveAspect = true;
        hgi.raycastTarget = false;
        Ref("healButton", heal);
        Ref("healLabel", healLabel);

        // ---------------------------------------------------------------- Honor shop (middle)
        var sp = PImage(root.transform, "HonorShop", "Panel", MC, Vector2.zero, new Vector2(1340f, 800f), true);
        Ref("shop", sp.gameObject);
        // canvas WorldMap_Shop: title and where Honor comes from on the left, the Honor pill on the right, filter tabs, a 4-column grid
        PText(sp.transform, "Title", "Honor Shop", 46, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(40f, -26f), new Vector2(800f, 56f));
        PText(sp.transform, "Sub", "Earned by beating Player-Castles", 20, ParchmentKit.Hex("8A5A2B"), TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(40f, -84f), new Vector2(800f, 30f));
        var bal = PImage(sp.transform, "Balance", "Card", TL, new Vector2(900f, -30f), new Vector2(330f, 60f));
        CornerRadius(bal, 30f);
        bal.color = ParchmentKit.Hex("2B1F17");
        bal.raycastTarget = false;
        PText(bal.transform, "Label", "HONOR", 20, ParchmentKit.Hex("F2D27A"), TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(22f, 0f), new Vector2(90f, 50f));
        Ref("shopHonor", PText(bal.transform, "Value", "0", 34, Color.white, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(124f, 0f), new Vector2(190f, 56f)));
        string[] filters = { "All", "Castle", "Heroes & coins" };
        float[] fw = { 110f, 150f, 250f };
        var tabsProp = so.FindProperty("shopTabs");
        var tabImgProp = so.FindProperty("shopTabImages");
        tabsProp.arraySize = tabImgProp.arraySize = filters.Length;
        for (int i = 0, x = 40; i < filters.Length; x += (int)fw[i] + 12, i++)
        {
            var tab = PImage(sp.transform, "Tab" + filters[i].Split(' ')[0], "Card", TL, new Vector2(x, -128f), new Vector2(fw[i], 52f));
            CornerRadius(tab, 26f);
            tab.color = ParchmentKit.Hex(i == 0 ? "F2D27A" : "FFF8EA");
            var tl = PText(tab.transform, "Label", filters[i], 24, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
            tl.rectTransform.Fill();
            tabsProp.GetArrayElementAtIndex(i).objectReferenceValue = PTap(tab.gameObject, tab, null, 1.03f);
            tabImgProp.GetArrayElementAtIndex(i).objectReferenceValue = tab;
        }
        var itemsArea = NewUI("Items", sp.transform);
        Pin((RectTransform)itemsArea.transform, TL, new Vector2(40f, -200f), new Vector2(1268f, 576f));
        var items = VerticalScroll(itemsArea.transform, "Grid", 0, 0, 0, 0, out _).gameObject;
        var grid = items.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(290f, 330f);
        grid.spacing = new Vector2(20f, 20f);
        grid.padding = new RectOffset(2, 18, 2, 12);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 4;
        var sc = PImage(sp.transform, "Close", "Button_Square", TR, new Vector2(-18f, -18f), new Vector2(64f, 64f), true);
        var sci = NewUI("Icon", sc.transform);
        Stretch((RectTransform)sci.transform, 14, 14, 14, 14);
        AddImage(sci, t.closeIcon, false).raycastTarget = false;
        Ref("shopClose", PTap(sc.gameObject, sc, null, 1.06f));
        var cardsProp = so.FindProperty("shopCards");
        cardsProp.arraySize = HonorShop.Items.Length;
        for (int i = 0; i < HonorShop.Items.Length; i++)
            cardsProp.GetArrayElementAtIndex(i).objectReferenceValue = MakeShopCard(items.transform, HonorShop.Items[i], i);

        // ---------------------------------------------------------------- Neutral-Building panel (middle)
        var bp = PImage(root.transform, "BuildingPanel", "Panel", MC, Vector2.zero, new Vector2(1340f, 930f), true);
        Ref("building", bp.gameObject);
        Ref("buildingTitle", PText(bp.transform, "Title", "Shrine", 44, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title, TC, new Vector2(0f, -24f), new Vector2(1000f, 56f)));
        Ref("buildingSub", PText(bp.transform, "Sub", "Small Neutral-Building", 25, ParchmentKit.Hex("8A5A2B"), TextAlignmentOptions.Center, PFont.Black, TC, new Vector2(0f, -82f), new Vector2(1200f, 34f)));
        var info = PText(bp.transform, "Info", "Buff", 23, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Body, TC, new Vector2(0f, -120f), new Vector2(1200f, 64f));
        info.textWrappingMode = TextWrappingModes.Normal;
        Ref("buildingInfo", info);
        var bc = PImage(bp.transform, "Close", "Button_Square", TR, new Vector2(-18f, -18f), new Vector2(64f, 64f), true);
        var bci = NewUI("Icon", bc.transform);
        Stretch((RectTransform)bci.transform, 14, 14, 14, 14);
        AddImage(bci, t.closeIcon, false).raycastTarget = false;
        Ref("buildingClose", PTap(bc.gameObject, bc, null, 1.06f));
        var brows = so.FindProperty("buildingRows");
        brows.arraySize = 5;
        for (int i = 0; i < 5; i++)
            brows.GetArrayElementAtIndex(i).objectReferenceValue = MakeBuildingRow(bp.transform, i, new Vector2(0f, -196f - i * 116f));
        (var atk, _) = PButton(bp.transform, "Attack", "Button_Teal", "Attack", 32, BC, new Vector2(-220f, 26f), new Vector2(400f, 90f));
        (var def, var defLabel) = PButton(bp.transform, "Defend", "Button_Gold", "Place my lineup", 30, BC, new Vector2(220f, 26f), new Vector2(400f, 90f));
        Ref("attack", atk);
        Ref("defend", def);
        (var bScout, var bScoutLabel) = PButton(bp.transform, "Scout", "Button_Gold", "Scout", 30, BC, new Vector2(0f, 26f), new Vector2(240f, 90f));
        bScoutLabel.rectTransform.offsetMin = new Vector2(56f, bScoutLabel.rectTransform.offsetMin.y);
        var bEye = NewUI("Eye", bScout.transform);
        Pin((RectTransform)bEye.transform, ML, new Vector2(22f, 4f), new Vector2(40f, 26f));
        var bEyeImg = AddImage(bEye, HudIcon("Eye"), false);
        bEyeImg.preserveAspect = true;
        bEyeImg.raycastTarget = false;
        Ref("buildingScout", bScout);
        Ref("defendLabel", defLabel);

        // ---------------------------------------------------------------- toast (over the map, under the coords)
        Ref("findPanel", MakeFindPanel(root.transform));   // over the chat strip and corner buttons, under the toast

        var toastPill = PImage(root.transform, "Toast", "Pill_DarkSolid", TC, new Vector2(0f, -110f), new Vector2(600f, 64f));   // readable over an open panel too
        toastPill.raycastTarget = false;
        var toast = PText(toastPill.transform, "Text", "Message", 32, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        toast.raycastTarget = false;
        Ref("toast", toast);

        so.ApplyModifiedPropertiesWithoutUndo();
        return root;
    }

    /// <summary>An upright card in the Honor Shop's grid: icon, name, what it does, the price button.</summary>
    static ShopCardView MakeShopCard(Transform parent, HonorShop.Item it, int index)
    {
        var bg = PImage(parent, "Item" + (index + 1), "Card_Outlined", true);
        var card = bg.gameObject.AddComponent<ShopCardView>();
        card.background = bg;
        var ic = NewUI("Icon", bg.transform);
        Pin((RectTransform)ic.transform, TC, new Vector2(0f, -18f), new Vector2(96f, 96f));
        card.icon = AddImage(ic, AssetDatabase.LoadAssetAtPath<Sprite>($"{IconDir}/{it.icon}.png"), false);
        card.icon.preserveAspect = true;
        if (it.icon.StartsWith("Hud_")) card.icon.color = ParchmentKit.Hex("5AA8E6");   // HUD icons are white shapes made for tinting
        card.icon.raycastTarget = false;
        card.itemName = PText(bg.transform, "Title", it.name, 28, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title, TC, new Vector2(0f, -122f), new Vector2(250f, 36f));
        card.note = PText(bg.transform, "Desc", it.desc, 17, ParchmentKit.Hex("8A5A2B"), TextAlignmentOptions.Top, PFont.Black, TC, new Vector2(0f, -164f), new Vector2(250f, 66f));
        card.note.textWrappingMode = TextWrappingModes.Normal;
        (card.button, card.buttonLabel) = PButton(bg.transform, "Buy", it.honor > 0 ? "Button_Gold" : "Button_Teal", it.Price, 30, BC, new Vector2(0f, 16f), new Vector2(250f, 76f));
        return card;
    }

    static BuildingRowView MakeBuildingRow(Transform parent, int index, Vector2 pos)
    {
        var bg = PImage(parent, "Slot" + (index + 1), "Card_Outlined", TC, pos, new Vector2(1260f, 104f));
        var row = bg.gameObject.AddComponent<BuildingRowView>();
        row.back = bg;
        row.title = PText(bg.transform, "Title", $"Slot {index + 1}", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(28f, 0f), new Vector2(460f, 44f));
        row.power = PText(bg.transform, "Power", "Power 0", 26, ParchmentKit.Hex("2E6DA4"), TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(500f, 0f), new Vector2(260f, 40f));
        row.status = PText(bg.transform, "Status", "Ready", 26, ParchmentKit.Hex("8A5A2B"), TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(770f, 0f), new Vector2(250f, 40f));
        (row.remove, _) = PButton(bg.transform, "Remove", "Button_Square", "Remove", 24, MR, new Vector2(-18f, 0f), new Vector2(170f, 72f));
        return row;
    }

    /// <summary>The card of a beast or a rally boss: picture, X/Y, name, kind + level chips, power, HP (boss), reward tiles,
    /// Scout and Attack/Rally, Share and Close. Laid out from the approved design (World map canvas, BeastCard/BossCard).</summary>
    static SiteCardView MakeSiteCard(Transform parent)
    {
        var p = PImage(parent, "SiteCard", "Panel", BC, new Vector2(0f, 24f), new Vector2(780f, 404f), true);
        var v = p.gameObject.AddComponent<SiteCardView>();
        v.panel = p.rectTransform;
        var t = p.transform;

        var frame = PImage(t, "PictureBack", "Card", TL, new Vector2(26f, -26f), new Vector2(184f, 206f));
        CornerRadius(frame, 18f);
        var picGo = NewUI("Picture", frame.transform);
        Stretch((RectTransform)picGo.transform, 6, 6, 6, 6);
        v.picture = AddImage(picGo, null, false);
        v.picture.raycastTarget = false;
        var cp = PImage(t, "Coords", "Pill_Dark", TL, new Vector2(26f, -244f), new Vector2(184f, 50f));
        cp.color = ParchmentKit.Hex("6E5A48");
        v.coords = PText(cp.transform, "Text", "X 0 · Y 0", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.coords.rectTransform, 8, 0, 8, 3);

        v.title = PText(t, "Name", "Name", 40, ParchmentKit.Ink, TextAlignmentOptions.MidlineLeft, PFont.Title, TL, new Vector2(230f, -28f), new Vector2(400f, 56f));
        v.title.textWrappingMode = TextWrappingModes.NoWrap;
        v.title.overflowMode = TextOverflowModes.Ellipsis;

        TextMeshProUGUI Chip(string name, string text, string color, float x, out Image img)
        {
            img = PImage(t, name, "Chip", TL, new Vector2(x, -94f), new Vector2(110f, 48f));
            CornerRadius(img, 14f);
            img.color = ParchmentKit.Hex(color);
            var l = PText(img.transform, "Text", text, 22, Color.white, TextAlignmentOptions.Center, PFont.Black);
            Stretch(l.rectTransform, 4, 0, 4, 3);
            l.textWrappingMode = TextWrappingModes.NoWrap;
            return l;
        }
        v.kind = Chip("Kind", "Beast", "4E8F3A", 230f, out v.kindChip);
        v.level = Chip("Level", "Lv 1", "8A5A2B", 350f, out var lvImg);
        v.levelChip = lvImg.rectTransform;

        var pp = PImage(t, "Power", "Pill_Dark", TL, new Vector2(470f, -94f), new Vector2(284f, 48f));
        pp.color = ParchmentKit.Hex("6E5A48");
        v.powerPill = pp.rectTransform;
        var bolt = NewUI("Icon", pp.transform);
        Pin((RectTransform)bolt.transform, ML, new Vector2(14f, 1f), new Vector2(26f, 28f));
        var boltImg = AddImage(bolt, HudIcon("Bolt"), false);
        boltImg.color = ParchmentKit.Hex("9FE0FF");
        boltImg.preserveAspect = true;
        boltImg.raycastTarget = false;
        v.power = PText(pp.transform, "Value", "0", 26, Color.white, TextAlignmentOptions.MidlineLeft, PFont.Black);
        Stretch(v.power.rectTransform, 48, 0, 76, 3);
        var plbl = PText(pp.transform, "Label", "POWER", 15, ParchmentKit.Hex("CFC4B6"), TextAlignmentOptions.MidlineRight, PFont.Black);
        Stretch(plbl.rectTransform, 0, 0, 16, 2);

        // boss only: shared HP and its heal timer
        var hp = NewUI("Hp", t);
        Pin((RectTransform)hp.transform, TL, new Vector2(230f, -156f), new Vector2(524f, 36f));
        v.hpRoot = hp;
        v.hpBar = PBar(hp.transform, "Bar", "Bar_Fill_Red", 4f);
        Stretch((RectTransform)v.hpBar.transform, 0, 0, 0, 0);
        v.hpText = PText(hp.transform, "Text", "HP", 18, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        Stretch(v.hpText.rectTransform, 6, 0, 6, 2);

        // the rewards in a framed box (canvas WorldMap_Beast): a title, the type's twist as a green tag, wide chips
        var box = PImage(t, "Rewards", "Card", TL, new Vector2(230f, -154f), new Vector2(524f, 128f));
        CornerRadius(box, 18f);
        box.color = ParchmentKit.Hex("F3E4C8");
        box.raycastTarget = false;
        v.rewardsRow = box.rectTransform;
        v.rewardsLabel = PText(box.transform, "Label", "Win rewards", 24, ParchmentKit.Ink, TextAlignmentOptions.MidlineLeft, PFont.Title, TL, new Vector2(12f, -8f), new Vector2(330f, 32f));
        v.rewardsLabel.enableAutoSizing = true;
        v.rewardsLabel.fontSizeMin = 13;
        v.rewardsLabel.fontSizeMax = 24;
        var tag = PImage(box.transform, "Tag", "Card", TR, new Vector2(-12f, -11f), new Vector2(150f, 26f));
        CornerRadius(tag, 13f);
        tag.color = ParchmentKit.Hex("4F7426");
        tag.raycastTarget = false;
        v.rewardsTag = tag.rectTransform;
        v.rewardsTagText = PText(tag.transform, "Text", "Pays Food", 16, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.rewardsTagText.rectTransform, 10, 0, 10, 1);
        var chips = NewUI("Chips", box.transform);
        Pin((RectTransform)chips.transform, TL, new Vector2(12f, -52f), new Vector2(500f, 64f));
        HRow(chips, 12f, TextAnchor.MiddleLeft);
        v.tiles = new SiteRewardView[6];
        for (int i = 0; i < v.tiles.Length; i++)
        {
            var tile = PImage(chips.transform, "Reward" + (i + 1), "Card_Outlined", true);
            tile.color = ParchmentKit.Hex("FFFAF0");
            tile.raycastTarget = false;
            tile.gameObject.AddComponent<LayoutElement>().preferredWidth = 116f;
            var rv = tile.gameObject.AddComponent<SiteRewardView>();
            rv.icon = PIcon(tile.transform, "Icon", null, ML, new Vector2(8f, 0f), 42f, Color.white);
            rv.amount = PText(tile.transform, "Amount", "0", 26, ParchmentKit.Ink, TextAlignmentOptions.MidlineLeft, PFont.Title, ML, new Vector2(56f, 0f), new Vector2(56f, 32f));
            rv.amount.textWrappingMode = TextWrappingModes.NoWrap;
            rv.amount.enableAutoSizing = true;
            rv.amount.fontSizeMin = 14;
            rv.amount.fontSizeMax = 26;
            rv.tagText = PText(tile.transform, "Tag", "each", 13, ParchmentKit.Hex("8A5A2B"), TextAlignmentOptions.MidlineLeft, PFont.Black, ML, new Vector2(56f, -16f), new Vector2(56f, 18f));
            rv.tagChip = rv.tagText.gameObject;
            v.tiles[i] = rv;
        }
        v.coinIcon = GameIcon("Coin");
        v.gemIcon = GameIcon("GemPile");
        v.xpIcon = GameIcon("XpScroll");
        v.shardIcon = GameIcon("HeroShard");

        // over the buttons: what to know first, for a depot with the day's raids
        var strip = PImage(t, "Note", "Card", TL, new Vector2(26f, -302f), new Vector2(728f, 90f));
        CornerRadius(strip, 16f);
        v.noteStrip = strip.rectTransform;
        v.note = PText(strip.transform, "Text", "", 18, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineLeft, PFont.Black);
        v.note.textWrappingMode = TextWrappingModes.Normal;
        Stretch(v.note.rectTransform, 18, 6, 18, 6);
        var raidsRow = NewUI("Raids", strip.transform);
        Pin((RectTransform)raidsRow.transform, TL, new Vector2(18f, -6f), new Vector2(692f, 32f));
        v.raidsRow = raidsRow;
        PText(raidsRow.transform, "Label", "Raids left today", 22, ParchmentKit.Ink, TextAlignmentOptions.MidlineLeft, PFont.Black, TL, Vector2.zero, new Vector2(200f, 32f));
        v.raids = PText(raidsRow.transform, "Count", "9 of 9", 22, ParchmentKit.Ink, TextAlignmentOptions.MidlineRight, PFont.Black, TR, Vector2.zero, new Vector2(100f, 32f));
        v.pips = new Image[12];
        for (int i = 0; i < v.pips.Length; i++)
        {
            v.pips[i] = PImage(raidsRow.transform, "Pip" + (i + 1), "Chip", TL, new Vector2(204f + i * 32f, -8f), new Vector2(26f, 16f));
            CornerRadius(v.pips[i], 8f);
        }

        (v.action, v.actionLabel) = PButton(t, "Action", "Button_Teal", "Attack", 32, BR, new Vector2(-30f, 28f), new Vector2(210f, 84f));
        TextMeshProUGUI scoutLabel;
        (v.scout, scoutLabel) = PButton(t, "Scout", "Button_Gold", "Scout", 30, BR, new Vector2(-256f, 28f), new Vector2(180f, 84f));
        v.scoutImage = v.scout.GetComponent<Image>();
        scoutLabel.rectTransform.offsetMin = new Vector2(52f, scoutLabel.rectTransform.offsetMin.y);
        var eye = NewUI("Eye", v.scout.transform);
        Pin((RectTransform)eye.transform, ML, new Vector2(18f, 4f), new Vector2(40f, 26f));
        var eyeImg = AddImage(eye, HudIcon("Eye"), false);
        eyeImg.preserveAspect = true;
        eyeImg.raycastTarget = false;

        var close = Kit("IconButton_Close", t);
        close.name = "Close";
        Pin((RectTransform)close.transform, TR, new Vector2(-8f, -8f), new Vector2(60f, 60f));
        v.close = close.GetComponent<Button>();
        var share = NewUI("Share", t);
        Pin((RectTransform)share.transform, TR, new Vector2(-76f, -8f), new Vector2(60f, 60f));
        var shareImg = AddImage(share, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Hyper_Casual_UI/Sprites/Icons/Share.png"), false);
        v.share = PTap(share, shareImg, null, 1.06f);

        var shp = PImage(t, "SharePanel", "Panel", TR, new Vector2(-8f, -74f), new Vector2(300f, 214f), true);
        v.sharePanel = shp.gameObject;
        var sh = shp.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.3f);
        sh.effectDistance = new Vector2(0f, -8f);
        v.shareTitle = PText(shp.transform, "Title", "Share to", 20, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineLeft, PFont.Black, TL, new Vector2(24f, -18f), new Vector2(252f, 30f));
        Button ShareRow(string name, string text, float y)
        {
            var r = PImage(shp.transform, name, "Card_Outlined", TL, new Vector2(20f, y), new Vector2(260f, 58f), true);
            var l = PText(r.transform, "Label", text, 24, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
            Stretch(l.rectTransform, 10, 0, 10, 3);
            return PTap(r.gameObject, r, l, 1.03f);
        }
        v.shareGlobal = ShareRow("Global", "Global chat", -58f);
        v.shareAlliance = ShareRow("Alliance", "Alliance chat", -126f);
        shp.gameObject.SetActive(false);
        p.gameObject.SetActive(false);
        return v;
    }

    static SquadRowView MakeSquadRow(Transform parent, int index, Vector2 pos)
    {
        var bg = PImage(parent, "Squad" + (index + 1), "Card_Outlined", TC, pos, new Vector2(1260f, 150f));
        var row = bg.gameObject.AddComponent<SquadRowView>();
        row.title = PText(bg.transform, "Title", $"Squad {index + 1}", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(24f, -14f), new Vector2(220f, 40f));
        var body = NewUI("Content", bg.transform);
        Stretch((RectTransform)body.transform, 0, 0, 0, 0);
        row.content = body;
        var bt = body.transform;

        // power in the dark pill with the bolt, like the castle card
        var pp = PImage(bt, "Power", "Pill_Dark", TL, new Vector2(24f, -58f), new Vector2(210f, 42f));
        pp.color = ParchmentKit.Hex("6E5A48");
        var bolt = NewUI("Icon", pp.transform);
        Pin((RectTransform)bolt.transform, ML, new Vector2(12f, 1f), new Vector2(24f, 24f));
        var bi = AddImage(bolt, HudIcon("Bolt"), false);
        bi.color = ParchmentKit.Hex("9FE0FF");
        bi.preserveAspect = true;
        bi.raycastTarget = false;
        row.power = PText(pp.transform, "Value", "0", 24, Color.white, TextAlignmentOptions.MidlineLeft, PFont.Black);
        Stretch(row.power.rectTransform, 44, 0, 8, 3);
        row.status = PText(bt, "Status", "Ready", 21, ParchmentKit.Hex("8A5A2B"), TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(24f, -106f), new Vector2(240f, 34f));

        row.faces = new AvatarIconView[5];
        row.downMarks = new GameObject[5];
        row.dutyTags = new GameObject[5];
        row.dutyTexts = new TMP_Text[5];
        row.downTimers = new TMP_Text[5];
        row.healCosts = new TMP_Text[5];
        row.heals = new Button[5];
        for (int f = 0; f < 5; f++)
        {
            var face = NestItem(AvatarIconPrefab(), bt, "Hero" + (f + 1));
            Pin((RectTransform)face.transform, ML, new Vector2(250f + f * 108f, 4f), new Vector2(98f, 98f));
            face.GetComponent<Image>().raycastTarget = false;
            row.faces[f] = face.GetComponent<AvatarIconView>();

            (row.dutyTags[f], row.dutyTexts[f]) = DutyTag(bt, ML, new Vector2(250f + f * 108f, -30f), 98f);
            // a down hero: red DOWN ribbon, the time left, and a gold button that heals just this hero
            // a sibling over the face, not a child: the avatar icon clips its children, and the heal button hangs below it
            var dm = NewUI("Down" + (f + 1), bt);
            Pin((RectTransform)dm.transform, ML, new Vector2(250f + f * 108f, 4f), new Vector2(98f, 98f));
            row.downMarks[f] = dm;
            var rib = PImage(dm.transform, "Ribbon", "Pill_Dark", TC, new Vector2(0f, -8f), new Vector2(86f, 30f));
            rib.color = ParchmentKit.Hex("D64545");
            rib.rectTransform.localEulerAngles = new Vector3(0f, 0f, 8f);
            var rt = PText(rib.transform, "Text", "DOWN", 18, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
            Stretch(rt.rectTransform, 0, 0, 0, 2);
            row.downTimers[f] = PText(dm.transform, "Time", "0:00", 20, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, MC, new Vector2(0f, -2f), new Vector2(98f, 28f));
            (row.heals[f], row.healCosts[f]) = PButton(dm.transform, "Heal", "Button_Gold", "0", 20, BC, new Vector2(0f, -22f), new Vector2(94f, 42f));
            row.healCosts[f].rectTransform.offsetMin = new Vector2(38f, row.healCosts[f].rectTransform.offsetMin.y);
            row.healCosts[f].alignment = TextAlignmentOptions.MidlineLeft;
            var g = NewUI("Gem", row.heals[f].transform);
            Pin((RectTransform)g.transform, ML, new Vector2(10f, 2f), new Vector2(26f, 26f));
            var gi = AddImage(g, GameIcon("GemPile"), false);
            gi.preserveAspect = true;
            gi.raycastTarget = false;
            dm.SetActive(false);
        }
        // Auto, Edit, March; the faces moved 20 left to make room for Auto
        (row.auto, _) = PButton(bt, "Auto", "Button_Gold", "Auto", 30, MR, new Vector2(-352f, 0f), new Vector2(120f, 84f));
        (row.edit, _) = PButton(bt, "Edit", "Button_Gold", "Edit", 30, MR, new Vector2(-208f, 0f), new Vector2(130f, 84f));
        (row.march, row.marchLabel) = PButton(bt, "March", "Button_Teal", "March", 30, MR, new Vector2(-24f, 0f), new Vector2(170f, 84f));

        // tapped March with a down hero in the squad: a callout over the button
        var co = PImage(bt, "MarchCallout", "Pill_Dark", MR, new Vector2(-8f, 92f), new Vector2(330f, 78f));
        co.color = ParchmentKit.Hex("3B2A1E");
        var ct = PText(co.transform, "Text", WorldRules.DownHeroMessage, 19, Color.white, TextAlignmentOptions.Center, PFont.Black);
        ct.textWrappingMode = TextWrappingModes.Normal;
        Stretch(ct.rectTransform, 18, 6, 18, 8);
        row.marchCallout = co.gameObject;
        co.gameObject.SetActive(false);

        // a locked slot: one short line with a lock (the row shrinks; see WorldMapController.FillSquads)
        var lk = NewUI("Locked", bg.transform);
        Pin((RectTransform)lk.transform, ML, new Vector2(270f, 0f), new Vector2(700f, 50f));
        var li = NewUI("Lock", lk.transform);
        Pin((RectTransform)li.transform, ML, new Vector2(0f, 0f), new Vector2(34f, 34f));
        var lim = AddImage(li, HudIcon("Lock"), false);
        lim.color = ParchmentKit.Hex("8A5A2B");
        lim.preserveAspect = true;
        lim.raycastTarget = false;
        row.lockedText = PText(lk.transform, "Text", "Unlocks at Town Hall IV", 26, ParchmentKit.Hex("8A5A2B"), TextAlignmentOptions.MidlineLeft, PFont.Black);
        Stretch(row.lockedText.rectTransform, 48, 0, 0, 0);
        row.locked = lk;
        lk.SetActive(false);
        return row;
    }

    static void BuildWorldMapScene(string hudPath)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var hud = AssetDatabase.LoadAssetAtPath<GameObject>(hudPath).GetComponent<WorldMapHudView>();   // after NewScene: it unloads assets loaded before it

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.2f, 0.3f, 0.16f);
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        var mapCam = camGo.AddComponent<WorldMapCamera>();

        // UI: the same canvas setup as the Town
        var canvasGo = new GameObject("Canvas", typeof(RectTransform));
        canvasGo.layer = 5;
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvasGo.AddComponent<GraphicRaycaster>();
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();

        var map = new GameObject("WorldMap").AddComponent<WorldMapController>();
        var so = new SerializedObject(map);
        so.FindProperty("canvasRoot").objectReferenceValue = canvasGo.transform;
        so.FindProperty("hudPrefab").objectReferenceValue = hud;
        so.FindProperty("mapCamera").objectReferenceValue = mapCam;
        Sprite Art(string file) => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Town/{file}.png");
        so.FindProperty("castleSprite").objectReferenceValue = Art("TownHall");
        so.FindProperty("coinPointSprite").objectReferenceValue = Art("CoinMine");
        var b = so.FindProperty("buildingSprites");
        b.arraySize = 4;
        b.GetArrayElementAtIndex(0).objectReferenceValue = GameIcon("Tile_Temples");
        b.GetArrayElementAtIndex(1).objectReferenceValue = GameIcon("Tile_Temples");
        b.GetArrayElementAtIndex(2).objectReferenceValue = Art("SummonShrine");
        b.GetArrayElementAtIndex(3).objectReferenceValue = Art("Academy");
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, WorldMapScene);
        if (!EditorBuildSettings.scenes.Any(s => s.path == WorldMapScene))
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(WorldMapScene, true)).ToArray();
        Debug.Log("World Map built: " + WorldMapScene);
    }
}
