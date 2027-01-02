using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Profile popup (from the Town HUD's face) in the parchment look, with three tabs: Profile (face, name, Change Name,
/// power, stats, avatar grid), Battles (HyperCasualKit.Battles.cs) and Settings (sound effects, music, button sounds, version + player id).
///   Tools > UI > Parchment > Rebuild Profile
/// Writes Items/AvatarTile and Screens/Profile (overwriting them).
/// </summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Profile", priority = 50)]
    public static void RebuildProfile()
    {
        var reg = Screens();
        reg.avatarTile = SavePrefab<AvatarTileView>(MakeAvatarTile(), ItemDir, "AvatarTile", true);
        reg.profile = SavePrefab<ProfileView>(MakeProfile(), ScreenDir, "Profile", true);
        reg.namePrompt = SavePrefab<NamePromptView>(MakeNamePrompt(), ScreenDir, "NamePrompt", true);
        reg.currencyRefill = SavePrefab<CurrencyRefillView>(MakeCurrencyRefill(), ScreenDir, "CurrencyRefill", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Profile rebuilt (parchment).");
    }

    [MenuItem("Tools/UI/Parchment/Rebuild Loading Screen", priority = 50)]
    public static void RebuildLoading()
    {
        var reg = Screens();
        reg.loading = SavePrefab<LoadingView>(MakeLoading(), ScreenDir, "Loading", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Loading screen rebuilt.");
    }

    [MenuItem("Tools/UI/Parchment/Rebuild Server Error Popup", priority = 50)]
    public static void RebuildServerError()
    {
        var reg = Screens();
        reg.serverError = SavePrefab<ServerErrorView>(MakeServerError(), ScreenDir, "ServerError", true);
        reg.consent = SavePrefab<ConsentPopupView>(MakeConsent(), ScreenDir, "Consent", true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Server error popup rebuilt.");
    }

    /// <summary>Parchment modal: title, message, one Restart button (no close: the game must reload the server's data).</summary>
    static GameObject MakeServerError()
    {
        var root = NewUI("ServerError");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<ServerErrorView>();
        var p = PModal(root, new Vector2(1000f, 560f), "Something went wrong", out var dim, out var close, out var title);
        if (dim != null) dim.interactable = false;
        if (close != null) close.gameObject.SetActive(false);
        v.title = title;
        v.message = PText(p, "Message", "Your game and the server got out of step.\nRestart to load your latest saved progress.", 34, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
        TopStrip(v.message.rectTransform, 60, 60, 60, 200);
        (v.restart, _) = PButton(p, "Restart", "Button_Gold", "Restart", 40, BC, new Vector2(0f, 40f), new Vector2(380f, 110f));
        return root;
    }

    /// <summary>The one-time "share usage data?" question (Docs/RetentionPlan.md step 1).</summary>
    static GameObject MakeConsent()
    {
        var root = NewUI("Consent");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<ConsentPopupView>();
        var p = PModal(root, new Vector2(1100f, 600f), "Help us improve the game", out var dim, out var close, out var title);
        if (dim != null) dim.interactable = false;
        if (close != null) close.gameObject.SetActive(false);
        v.title = title;
        v.message = PText(p, "Message", "May we collect anonymous usage data (how far you get, how long you play) and crash reports? " +
                          "It helps us fix problems and make the game better. You can change this any time in Settings.",
                          32, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black);
        v.message.textWrappingMode = TextWrappingModes.Normal;
        TopStrip(v.message.rectTransform, 70, 50, 70, 250);
        (v.decline, _) = PButton(p, "Decline", "Button_Red", "No thanks", 36, BC, new Vector2(-230f, 40f), new Vector2(360f, 110f));
        (v.allow, _) = PButton(p, "Allow", "Button_Gold", "Allow", 40, BC, new Vector2(230f, 40f), new Vector2(360f, 110f));
        return root;
    }

    /// <summary>Black screen: game title, a green bar and a status line.</summary>
    static GameObject MakeLoading()
    {
        var root = NewUI("Loading");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var img = root.AddComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = true;   // nothing behind it can be tapped while loading
        var v = root.AddComponent<LoadingView>();
        // canvas P_Loading: the heavenly palace behind a light dim, five heroes on each side of the title, so big (user)
        // that they stand below the bottom edge and mostly their heads and shoulders show
        PalaceBackdrop(root.transform);
        var heroes = NewUI("Heroes", root.transform);
        ((RectTransform)heroes.transform).Fill();
        var anim = heroes.AddComponent<LoadingHeroes>();
        // name, picture centre in the 1920 frame, bottom edge (below the screen), size: the back row first, the front draws over it
        (string name, float x, float bottom, float size)[] lefts = { ("Vishnu", 170, 260, 600), ("Rama", 460, 170, 600), ("Shiva", 50, -170, 660), ("Krishna", 330, -220, 670), ("Hanuman", 640, -190, 650) };
        RectTransform Hero((string name, float x, float bottom, float size) e, bool right)
        {
            var slot = NewUI(e.name, heroes.transform);
            var at = right ? new Vector2(1f, 0f) : Vector2.zero;
            Pin((RectTransform)slot.transform, at, new Vector2(right ? -(e.x - e.size / 2f) : e.x - e.size / 2f, e.bottom), new Vector2(e.size, e.size));
            var move = NewUI("Hero", slot.transform);
            ((RectTransform)move.transform).Fill();
            var def = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(e.name) : null;
            var img = AddImage(move, def != null ? HeroMenuArt.Portrait(def) : null, false);
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (def == null) img.enabled = false;
            if (right) move.transform.localScale = new Vector3(-1f, 1f, 1f);   // the right side looks in, at the title
            return (RectTransform)move.transform;
        }
        // the right side mirrors the left: same places measured from the right edge
        string[] rightNames = { "Durga", "Indra", "Kali", "Ganesha", "Agni" };
        anim.left = new RectTransform[lefts.Length];
        anim.right = new RectTransform[lefts.Length];
        for (int i = 0; i < lefts.Length; i++)
        {
            anim.left[i] = Hero(lefts[i], false);
            anim.right[i] = Hero((rightNames[i], lefts[i].x, lefts[i].bottom, lefts[i].size), true);
        }
        PText(root.transform, "Title", "Gods AutoBattler", 120, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, MC, new Vector2(0f, 110f), new Vector2(1600f, 170f));
        v.bar = PBar(root.transform, "Bar", "Bar_Fill_Green", 4f);
        Pin((RectTransform)v.bar.transform, MC, new Vector2(0f, -50f), new Vector2(820f, 44f));
        v.status = PText(root.transform, "Status", "Loading…", 34, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined, MC, new Vector2(0f, -120f), new Vector2(1200f, 60f));
        return root;
    }

    const string LoadingBackgroundPath = "Assets/Art/LoadingBackground.jpg";

    /// <summary>The palace picture filling the screen (kept in shape) under a light dim: the loading screen and the first name window.</summary>
    static GameObject PalaceBackdrop(Transform parent)
    {
        var holder = NewUI("Palace", parent);
        ((RectTransform)holder.transform).Fill();
        var bg = NewUI("Background", holder.transform);
        ((RectTransform)bg.transform).Fill();
        var bgImg = AddImage(bg, LoadingBackground(), false);
        bgImg.raycastTarget = false;
        var fit = bg.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = bgImg.sprite != null ? bgImg.sprite.rect.width / bgImg.sprite.rect.height : 16f / 9f;
        var dim = PSolid(holder.transform, "Dim", new Color(0.08f, 0.05f, 0.02f, 0.35f));
        dim.rectTransform.Fill();
        dim.raycastTarget = false;
        holder.AddComponent<RectMask2D>();   // the picture is wider than the screen: nothing spills out
        return holder;
    }

    /// <summary>The loading screen's picture (from the design canvas), imported as a sprite.</summary>
    static Sprite LoadingBackground()
    {
        if (AssetImporter.GetAtPath(LoadingBackgroundPath) is TextureImporter imp && imp.textureType != TextureImporterType.Sprite)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 2048;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(LoadingBackgroundPath);
    }

    /// <summary>A volume slider: dark track, gold fill, round cream knob with a dark rim.</summary>
    static Slider PSlider(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = NewUI(name, parent);
        Pin((RectTransform)go.transform, anchor, pos, size);
        var slider = go.AddComponent<Slider>();

        var track = PImage(go.transform, "Track", "Bar_Track");
        var trt = track.rectTransform;
        trt.anchorMin = new Vector2(0f, 0.5f);
        trt.anchorMax = new Vector2(1f, 0.5f);
        trt.sizeDelta = new Vector2(0f, 30f);
        track.raycastTarget = true;   // tap anywhere on the track to jump there

        var fillArea = NewUI("FillArea", go.transform);
        var fa = (RectTransform)fillArea.transform;
        fa.anchorMin = new Vector2(0f, 0.5f);
        fa.anchorMax = new Vector2(1f, 0.5f);
        fa.sizeDelta = new Vector2(-8f, 22f);
        var fill = PImage(fillArea.transform, "Fill", "Bar_Fill_Gold");
        var frt = fill.rectTransform;
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = new Vector2(0f, 1f);
        frt.sizeDelta = Vector2.zero;

        float knob = size.y;
        var handleArea = NewUI("HandleArea", go.transform);
        var ha = (RectTransform)handleArea.transform;
        ha.anchorMin = Vector2.zero;
        ha.anchorMax = Vector2.one;
        ha.offsetMin = new Vector2(knob / 2f, 0f);
        ha.offsetMax = new Vector2(-knob / 2f, 0f);
        var rim = PImage(handleArea.transform, "Knob", "Circle", MC, Vector2.zero, new Vector2(knob, knob), true);
        rim.color = ParchmentKit.Frame;
        var face = PImage(rim.transform, "Face", "Circle", MC, Vector2.zero, new Vector2(knob - 12f, knob - 12f));
        face.color = ParchmentKit.Card;

        slider.fillRect = frt;
        slider.handleRect = rim.rectTransform;
        slider.targetGraphic = rim;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 0.8f;
        var colors = slider.colors;
        colors.highlightedColor = new Color(1f, 0.95f, 0.85f);
        colors.pressedColor = new Color(0.85f, 0.8f, 0.7f);
        slider.colors = colors;
        return slider;
    }

    /// <summary>An on/off switch (UiToggle): a rounded track and a white knob that slides across.</summary>
    static UiToggle PToggle(Transform parent, string name, Vector2 anchor, Vector2 pos)
    {
        var size = new Vector2(124f, 62f);
        var track = PImage(parent, name, "Toggle_Track", anchor, pos, size, true);
        CornerRadius(track, size.y / 2f);
        var t = track.gameObject.AddComponent<UiToggle>();
        t.track = track;
        t.onColor = ParchmentKit.Teal;
        t.offColor = ParchmentKit.Line;
        var knob = PImage(track.transform, "Knob", "Circle", MC, Vector2.zero, new Vector2(50f, 50f));
        knob.color = Color.white;
        t.knob = knob.rectTransform;
        t.offX = -(size.x - size.y) / 2f;
        t.onX = (size.x - size.y) / 2f;
        t.button = PTap(track.gameObject, track, null, 1.04f);
        t.button.transition = Selectable.Transition.None;   // the track colour is the toggle's own
        return t;
    }

    /// <summary>The name window: first launch (free, can't be skipped) and Change Name (coin cost, Cancel / X).</summary>
    static GameObject MakeNamePrompt()
    {
        var root = NewUI("NamePrompt");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<NamePromptView>();
        var p = PModal(root, new Vector2(1100f, 640f), "Welcome, traveller", out v.dim, out v.close, out var title);
        v.title = title;
        v.sub = PText(p, "Sub", "What should the gods call you?", 32, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        TopStrip(v.sub.rectTransform, 40, 40, 40, 48);

        var bg = PImage(p, "NameField", "Input", TC, new Vector2(0f, -120f), new Vector2(760f, 100f), true);
        CornerRadius(bg, 24f);
        var area = NewUI("TextArea", bg.transform);
        Stretch((RectTransform)area.transform, 30, 10, 30, 10);
        area.AddComponent<RectMask2D>();
        var ph = PText(area.transform, "Placeholder", "Enter your name", 38, new Color(ParchmentKit.InkSoft.r, ParchmentKit.InkSoft.g, ParchmentKit.InkSoft.b, 0.5f), TextAlignmentOptions.Center, PFont.Black);
        ph.rectTransform.Fill();
        var text = PText(area.transform, "Text", "", 40, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title);
        text.rectTransform.Fill();
        var f = bg.gameObject.AddComponent<TMP_InputField>();
        f.targetGraphic = bg;
        f.textViewport = (RectTransform)area.transform;
        f.textComponent = text;
        f.placeholder = ph;
        f.characterLimit = PlayerNamePrompt.MaxLength;
        f.lineType = TMP_InputField.LineType.SingleLine;
        f.caretColor = ParchmentKit.Ink;
        f.customCaretColor = true;
        f.caretWidth = 3;
        f.selectionColor = new Color(ParchmentKit.Teal.r, ParchmentKit.Teal.g, ParchmentKit.Teal.b, 0.35f);
        v.field = f;
        var rule = PText(p, "Rule", $"{PlayerNamePrompt.MinLength}-{PlayerNamePrompt.MaxLength} letters, numbers, spaces, - or _", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        TopStrip(rule.rectTransform, 40, 236, 40, 34);

        v.ok = PUpgradeButton(p, BC, new Vector2(0f, 36f), new Vector2(400f, 110f), out _, out var okLabel, out v.okCostRow, out var okCost);
        okLabel.text = "Begin";
        v.okLabel = okLabel;
        v.okCost = okCost;
        (v.cancel, _) = PButton(p, "Cancel", "Button_Brown", "Cancel", 36, BC, new Vector2(-230f, 36f), new Vector2(300f, 110f));

        v.callout = PCallout(root.transform);
        v.callout.gameObject.SetActive(false);
        return root;
    }

    // ================================================================ items

    static GameObject MakeAvatarTile()
    {
        var go = NewUI("AvatarTile");
        Size(go, 140f, 184f);
        var v = go.AddComponent<AvatarTileView>();
        var hit = AddImage(go, null, false);
        hit.color = new Color(0f, 0f, 0f, 0.001f);
        var icon = NestItem(AvatarIconPrefab(), go.transform, "Avatar");
        Pin((RectTransform)icon.transform, TC, Vector2.zero, new Vector2(132f, 132f));
        v.avatar = icon.GetComponent<AvatarIconView>();
        v.heroName = PText(go.transform, "Name", "Hero", 21, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Black, BC, new Vector2(0f, 4f), new Vector2(150f, 34f));
        v.heroName.enableAutoSizing = true;
        v.heroName.fontSizeMin = 13;
        v.heroName.fontSizeMax = 21;
        v.button = PTap(go, hit, null, 1.05f);
        return go;
    }

    // ================================================================ screen

    static GameObject MakeProfile()
    {
        var root = NewUI("Profile");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<ProfileView>();
        var p = PModal(root, new Vector2(1600f, 950f), "Profile", out v.dim, out v.close, out _);
        v.chipOn = ParchmentKit.S("Card_Highlight");
        v.chipOff = ParchmentKit.S("Bar_Track");

        // tabs
        var chips = NewUI("Tabs", p);
        TopStrip((RectTransform)chips.transform, 28, 20, 28, 64);
        var ch = HRow(chips, 12f, TextAnchor.MiddleLeft);
        ch.childControlWidth = ch.childControlHeight = false;
        string[] names = { "Profile", "Battles", "Settings" };
        v.tabs = new Button[3];
        v.tabImages = new Image[3];
        v.tabLabels = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
        {
            var chip = PImage(chips.transform, names[i], i == 0 ? "Card_Highlight" : "Bar_Track", true);
            chip.rectTransform.sizeDelta = new Vector2(220f, 64f);
            var label = PText(chip.transform, "Label", names[i], 28, i == 0 ? ParchmentKit.Ink : PCream, TextAlignmentOptions.Center, PFont.Black);
            label.rectTransform.Fill();
            v.tabImages[i] = chip;
            v.tabLabels[i] = label;
            v.tabs[i] = PTap(chip.gameObject, chip);
        }
        const float top = 104f;

        // ---------------------------------------------------------------- Profile page
        var page = NewUI("ProfilePage", p);
        Stretch((RectTransform)page.transform, 0, top, 0, 0);
        v.profilePage = page;
        var pg = page.transform;

        const float cardW = 520f;
        var card = PImage(pg, "You", "Card_Outlined");
        var crt = card.rectTransform;
        crt.anchorMin = Vector2.zero;
        crt.anchorMax = new Vector2(0f, 1f);
        crt.pivot = new Vector2(0f, 0.5f);
        crt.offsetMin = new Vector2(28f, 24f);
        crt.offsetMax = new Vector2(28f + cardW, 0f);
        var big = NestItem(AvatarIconPrefab(), card.transform, "Avatar");
        Pin((RectTransform)big.transform, TC, new Vector2(0f, -22f), new Vector2(160f, 160f));
        v.avatar = big.GetComponent<AvatarIconView>();
        v.playerName = PText(card.transform, "Name", "Player", 44, ParchmentKit.Ink, TextAlignmentOptions.Center, PFont.Title, TC, new Vector2(0f, -190f), new Vector2(cardW - 40f, 58f));
        v.playerName.enableAutoSizing = true;
        v.playerName.fontSizeMin = 24;
        v.playerName.fontSizeMax = 44;

        // power pill
        var pw = PImage(card.transform, "Power", "Pill_Dark", TC, new Vector2(0f, -254f), new Vector2(320f, 56f));
        var bolt = NewUI("Bolt", pw.transform);
        Pin((RectTransform)bolt.transform, ML, new Vector2(18f, 0f), new Vector2(38f, 38f));
        var bi = AddImage(bolt, HudIcon("Bolt"), false);
        bi.color = ParchmentKit.Gold;
        bi.raycastTarget = false;
        PText(pw.transform, "Label", "Power", 22, PCream, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(64f, 1f), new Vector2(110f, 36f));
        v.power = PText(pw.transform, "Value", "0", 32, Color.white, TextAlignmentOptions.Right, PFont.TitleOutlined, MR, new Vector2(-22f, 1f), new Vector2(170f, 44f));

        // stats
        TextMeshProUGUI Stat(string label, float y)
        {
            var row = NewUI(label, card.transform);
            TopStrip((RectTransform)row.transform, 32, y, 32, 44);
            PText(row.transform, "Label", label, 24, ParchmentKit.InkSoft, TextAlignmentOptions.MidlineLeft, PFont.Black).rectTransform.Fill();
            var value = PText(row.transform, "Value", "-", 25, ParchmentKit.Ink, TextAlignmentOptions.MidlineRight, PFont.Black);
            value.rectTransform.Fill();
            value.overflowMode = TextOverflowModes.Ellipsis;
            var line = PImage(row.transform, "Line", "Card");
            line.color = ParchmentKit.Line;
            var lr = line.rectTransform;
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = new Vector2(1f, 0f);
            lr.sizeDelta = new Vector2(0f, 2f);
            lr.anchoredPosition = Vector2.zero;
            return value;
        }
        // player level: star with the number, the XP bar, "120 / 340 XP"
        var xpRow = NewUI("PlayerLevel", card.transform);
        TopStrip((RectTransform)xpRow.transform, 32, 326, 32, 60);
        var star = PImage(xpRow.transform, "Star", "Star_Blue", ML, new Vector2(0f, 0f), new Vector2(56f, 56f));
        
        v.level = PText(star.transform, "Value", "1", 26, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        v.level.rectTransform.Fill();
        PText(xpRow.transform, "Label", "Player level", 22, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(70f, 0f), new Vector2(200f, 32f));
        v.xpText = PText(xpRow.transform, "Xp", "0 / 100 XP", 22, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black, TR, new Vector2(0f, 0f), new Vector2(200f, 32f));
        v.xpBar = PBar(xpRow.transform, "Bar", "Bar_Fill_Green", 4f);
        var brt = (RectTransform)v.xpBar.transform;
        brt.anchorMin = new Vector2(0f, 0f); brt.anchorMax = new Vector2(1f, 0f); brt.pivot = new Vector2(0.5f, 0f);
        brt.offsetMin = new Vector2(70f, 0f); brt.offsetMax = new Vector2(0f, 24f);

        v.statHeroes = Stat("Heroes", 392);
        v.statCampaign = Stat("Campaign", 436);
        v.statAlliance = Stat("Alliance", 480);
        // the civilization (Docs/Civilizations.md), with Change while a change is allowed
        v.statCiv = Stat("Civilization", 524);
        v.statCiv.rectTransform.offsetMax = new Vector2(-136f, 0f);
        (v.civChange, v.civChangeLabel) = PButton(v.statCiv.transform.parent, "Change", "Button_Teal", "Change", 22, MR, new Vector2(0f, 3f), new Vector2(126f, 42f));

        v.rename = PUpgradeButton(card.transform, BC, new Vector2(0f, 22f), new Vector2(360f, 100f), out _, out var renameLabel, out v.renameCostRow, out var renameCost);
        renameLabel.text = "Change name";
        v.renameLabel = renameLabel;
        v.renameCost = renameCost;

        // avatar grid (right)
        const float gx = 28f + cardW + 28f;
        PText(pg, "Title", "Choose your face", 34, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(gx, -2f), new Vector2(900f, 46f));
        v.count = PText(pg, "Count", "", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(gx + 2f, -50f), new Vector2(900f, 34f));
        v.grid = VerticalScroll(pg, "Faces", gx, 92, 28, 24, out v.scroll);
        var g = v.grid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(140f, 184f);
        g.spacing = new Vector2(12f, 14f);
        g.padding = new RectOffset(6, 6, 6, 12);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 6;
        g.childAlignment = TextAnchor.UpperCenter;

        // ---------------------------------------------------------------- Settings page
        var sp = NewUI("SettingsPage", p);
        Stretch((RectTransform)sp.transform, 0, top, 0, 0);
        v.settingsPage = sp;
        var box = PImage(sp.transform, "Box", "Card_Outlined");
        const float rowH = 100f;   // six rows (sound, music, buttons, usage data, notifications, language) fit above the version line
        TopStrip(box.rectTransform, 28, 0, 28, 6 * rowH + 20f);
        RectTransform Row(string title, string hint, int index)
        {
            var row = NewUI(title, box.transform);
            var rrt = (RectTransform)row.transform;
            TopStrip(rrt, 40, 10 + index * rowH, 40, rowH);
            PText(row.transform, "Title", title, 34, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, ML, new Vector2(0f, 20f), new Vector2(600f, 46f));
            PText(row.transform, "Hint", hint, 22, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(0f, -24f), new Vector2(620f, 34f));
            if (index > 0)
            {
                var line = PImage(row.transform, "Line", "Card");
                line.color = ParchmentKit.Line;
                var lr = line.rectTransform;
                lr.anchorMin = new Vector2(0f, 1f);
                lr.anchorMax = Vector2.one;
                lr.sizeDelta = new Vector2(0f, 2f);
                lr.anchoredPosition = Vector2.zero;
            }
            return rrt;
        }
        const float sliderW = 620f;
        var sfx = Row("Sound effects", "Battle hits, skills and button ticks", 0);
        v.sfxSlider = PSlider(sfx, "Slider", MR, new Vector2(-120f, 0f), new Vector2(sliderW, 60f));
        v.sfxValue = PText(sfx, "Value", "100%", 30, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title, MR, Vector2.zero, new Vector2(100f, 44f));
        var music = Row("Music", "No music yet: this is ready for when it arrives", 1);
        v.musicSlider = PSlider(music, "Slider", MR, new Vector2(-120f, 0f), new Vector2(sliderW, 60f));
        v.musicValue = PText(music, "Value", "100%", 30, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Title, MR, Vector2.zero, new Vector2(100f, 44f));
        var buttons = Row("Button sounds", "The tick when you hover or tap a button", 2);
        v.buttonSounds = PToggle(buttons, "Toggle", MR, new Vector2(-8f, 0f));
        var usage = Row("Share usage data", "Anonymous play data and crash reports, to improve the game", 3);
        v.shareUsage = PToggle(usage, "Toggle", MR, new Vector2(-8f, 0f));
        var notes = Row("Notifications", "Chest full, upgrades done and your daily reward", 4);
        v.notifications = PToggle(notes, "Toggle", MR, new Vector2(-8f, 0f));
        var lang = Row("Language", "The game's text; some translations are drafts", 5);
        (v.language, v.languageLabel) = PButton(lang, "Pick", "Button_Teal", "English", 28, MR, new Vector2(-8f, 0f), new Vector2(380f, 72f));

        // the language picker: the ten languages, each in its own script (Loc.Languages)
        var pick = PImage(sp.transform, "LanguagePicker", "Card_Outlined", MC, new Vector2(0f, 30f), new Vector2(920f, 580f), true);
        v.languagePicker = pick.gameObject;
        PText(pick.transform, "Title", "Language", 36, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(32f, -22f), new Vector2(600f, 50f));
        (v.languageClose, _) = PButton(pick.transform, "Close", "Button_Red", "X", 36, TR, new Vector2(-16f, -14f), new Vector2(72f, 72f));
        v.languageOptions = new Button[Loc.Languages.Length];
        for (int i = 0; i < Loc.Languages.Length; i++)
            (v.languageOptions[i], _) = PButton(pick.transform, "Lang_" + Loc.Languages[i].code, "Button_Teal", Loc.Languages[i].name, 28,
                TL, new Vector2(32f + (i % 2) * 436f, -104f - (i / 2) * 90f), new Vector2(420f, 78f));
        pick.gameObject.SetActive(false);

        v.info = PText(sp.transform, "Info", "Version 0.1 · Player ID", 23, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        BottomStrip(v.info.rectTransform, 28, 30, 28, 36);
        sp.SetActive(false);

        v.battles = MakeBattles(p, root.transform, top);
        return root;
    }
}
