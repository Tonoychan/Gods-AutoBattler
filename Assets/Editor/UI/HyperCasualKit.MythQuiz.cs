using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The Myth Quiz window (design boards "Myth Quiz"). Prefab: Screens/MythQuiz.</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Myth Quiz", priority = 46)]
    public static void RebuildMythQuiz()
    {
        var reg = Screens();
        BuildMythQuiz(reg, true);
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
    }

    static void BuildMythQuiz(UiScreens reg, bool overwrite)
    {
        if (reg.rewardTile == null) BuildRewards(reg, false);
        reg.mythQuiz = SavePrefab<MythQuizView>(MakeMythQuiz(reg.rewardTile), ScreenDir, "MythQuiz", overwrite);
    }

    static MythQuizView.Answer QuizAnswer(Transform parent, string name, Color back, Color line, string note)
    {
        var frame = PImage(parent, name, "Card", true);
        CornerRadius(frame, 24f);
        frame.color = line;
        var fill = PImage(frame.transform, "Fill", "Card");
        CornerRadius(fill, 19f);
        fill.color = back;
        Stretch(fill.rectTransform, 5, 5, 5, 5);
        var tag = PImage(fill.transform, "Letter", "Card", ML, new Vector2(18f, 0f), new Vector2(62f, 62f));
        CornerRadius(tag, 16f);
        tag.color = ParchmentKit.Hex("3D9A5A");
        var letter = PText(tag.transform, "Text", "A", 36, Color.white, TextAlignmentOptions.Center, PFont.Title);
        Stretch(letter.rectTransform, 0, 0, 0, 2);
        var text = PText(fill.transform, "Text", "Govardhan", 32, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black);
        Stretch(text.rectTransform, 100, 4, note.Length > 0 ? 210 : 16, 6);
        text.textWrappingMode = TextWrappingModes.Normal;
        text.enableAutoSizing = true;
        text.fontSizeMin = 22f;
        text.fontSizeMax = 32f;
        var side = PText(fill.transform, "Note", note, 24, ParchmentKit.Ink, TextAlignmentOptions.Right, PFont.Black, MR, new Vector2(-22f, 0f), new Vector2(190f, 50f));
        return new MythQuizView.Answer { button = PTap(frame.gameObject, frame, null, 1.015f), back = fill, letter = letter, text = text, note = side };
    }

    static RectTransform TileRow(Transform parent, string name)
    {
        var go = NewUI(name, parent);
        var hl = go.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 14f;
        hl.childAlignment = TextAnchor.MiddleLeft;
        hl.childControlWidth = hl.childControlHeight = false;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        return (RectTransform)go.transform;
    }

    static GameObject MakeMythQuiz(RewardTileView tile)
    {
        var root = NewUI("MythQuiz");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<MythQuizView>();
        v.tilePrefab = tile;
        v.rightText = ParchmentKit.Hex("2C7A45");
        v.wrongText = ParchmentKit.Hex("A8322A");
        var panel = PModal(root, new Vector2(1590f, 940f), "Myth Quiz", out _, out v.close, out var title);
        v.title = title;
        var line = ParchmentKit.Line;

        // ---------------------------------------------------------------- the question
        var q = NewUI("Question", panel);
        Stretch((RectTransform)q.transform, 40, 30, 40, 30);
        v.questionPage = q;
        var box = PImage(q.transform, "Box", "Card");
        CornerRadius(box, 28f);
        box.color = ParchmentKit.Hex("3D6B4A");
        TopStrip(box.rectTransform, 0, 0, 0, 250);
        PText(box.transform, "Label", "Question of the day", 26, ParchmentKit.Hex("D3F0DA"), TextAlignmentOptions.Left, PFont.Black, TL, new Vector2(36f, -22f), new Vector2(500f, 40f));
        v.question = PText(box.transform, "Text", "Which hill did Krishna lift?", 46, Color.white, TextAlignmentOptions.TopLeft, PFont.Title);
        Stretch(v.question.rectTransform, 36, 72, 36, 18);
        v.question.textWrappingMode = TextWrappingModes.Normal;
        v.question.enableAutoSizing = true;
        v.question.fontSizeMin = 32f;
        v.question.fontSizeMax = 46f;
        var timer = PImage(box.transform, "Timer", "Pill_Dark", TR, new Vector2(-24f, -18f), new Vector2(420f, 52f));
        v.timer = PText(timer.transform, "Text", "Next question in 09:41:20", 24, Color.white, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.timer.rectTransform, 8, 0, 8, 3);
        v.answers = new MythQuizView.Answer[4];
        for (int i = 0; i < 4; i++)
        {
            var a = QuizAnswer(q.transform, "Answer" + (i + 1), ParchmentKit.Card, line, "");
            var rt = (RectTransform)a.button.transform;
            int col = i % 2, row = i / 2;
            rt.anchorMin = new Vector2(col / 2f, 1f);
            rt.anchorMax = new Vector2((col + 1) / 2f, 1f);
            rt.offsetMin = new Vector2(col == 0 ? 0f : 11f, -276f - row * 138f - 118f);
            rt.offsetMax = new Vector2(col == 0 ? -11f : 0f, -276f - row * 138f);
            v.answers[i] = a;
        }
        var prizes = NewUI("Prizes", q.transform);
        BottomStrip((RectTransform)prizes.transform, 0, 0, 0, 110);
        v.prizes = prizes;
        PText(prizes.transform, "Right", "One try. Right answer", 28, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(4f, 0f), new Vector2(320f, 50f));
        v.rightTiles = TileRow(prizes.transform, "RightTiles");
        Pin(v.rightTiles, ML, new Vector2(330f, 0f), new Vector2(400f, 90f));
        PText(prizes.transform, "Wrong", "Wrong answer", 28, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, ML, new Vector2(800f, 0f), new Vector2(220f, 50f));
        v.wrongTiles = TileRow(prizes.transform, "WrongTiles");
        Pin(v.wrongTiles, ML, new Vector2(1020f, 0f), new Vector2(400f, 90f));
        v.message = PText(q.transform, "Message", "", 34, ParchmentKit.InkSoft, TextAlignmentOptions.Center, PFont.Black);
        Stretch(v.message.rectTransform, 20, 20, 20, 20);
        v.message.textWrappingMode = TextWrappingModes.Normal;

        // ---------------------------------------------------------------- the answer
        var r = NewUI("Answer", panel);
        Stretch((RectTransform)r.transform, 40, 30, 40, 30);
        v.answerPage = r;
        var hero = PImage(r.transform, "Hero", "Card");
        CornerRadius(hero, 28f);
        hero.color = ParchmentKit.Hex("2F6FB0");
        var hrt = hero.rectTransform;
        hrt.anchorMin = Vector2.zero;
        hrt.anchorMax = new Vector2(0f, 1f);
        hrt.offsetMin = Vector2.zero;
        hrt.offsetMax = new Vector2(440f, 0f);
        var clip = PClip(hero.transform, "Clip", 0f, 28f);
        var rays = NewUI("Rays", clip);
        Pin((RectTransform)rays.transform, MC, new Vector2(0f, 20f), new Vector2(1000f, 1000f));
        var ri = AddImage(rays, ParchmentKit.S("Rays"), false);
        ri.color = new Color(1f, 1f, 1f, 0.18f);
        ri.raycastTarget = false;
        v.heroArt = AddImage(NewUI("Art", clip), null, false);
        v.heroArt.preserveAspect = true;
        v.heroArt.raycastTarget = false;
        Stretch(v.heroArt.rectTransform, 24, 30, 24, 110);
        v.heroName = PText(hero.transform, "Name", "Krishna", 48, Color.white, TextAlignmentOptions.Center, PFont.TitleOutlined);
        BottomStrip(v.heroName.rectTransform, 16, 26, 16, 70);
        v.heroName.enableAutoSizing = true;
        v.heroName.fontSizeMin = 28f;
        v.heroName.fontSizeMax = 48f;

        var side = NewUI("Side", r.transform);
        Stretch((RectTransform)side.transform, 480, 0, 0, 0);
        v.verdict = PText(side.transform, "Verdict", "Right!", 62, v.rightText, TextAlignmentOptions.Left, PFont.Title);
        TopStrip(v.verdict.rectTransform, 4, 0, 4, 80);
        v.solution = QuizAnswer(side.transform, "Solution", ParchmentKit.Hex("BFE5C4"), ParchmentKit.Hex("2C7A45"), "Right answer");
        TopStrip((RectTransform)v.solution.button.transform, 0, 92, 0, 104);
        v.mine = QuizAnswer(side.transform, "Mine", ParchmentKit.Hex("F6C9C2"), ParchmentKit.Hex("A8322A"), "Your answer");
        TopStrip((RectTransform)v.mine.button.transform, 0, 208, 0, 104);
        foreach (var a in new[] { v.solution, v.mine }) a.button.enabled = false;   // not interactable = false: that greys the coloured line
        var know = PImage(side.transform, "Fact", "Card");
        CornerRadius(know, 24f);
        know.color = ParchmentKit.Card;
        TopStrip(know.rectTransform, 0, 328, 0, 262);
        PText(know.transform, "Label", "Did you know?", 34, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Title, TL, new Vector2(28f, -18f), new Vector2(500f, 46f));
        v.fact = PText(know.transform, "Text", "Krishna held up Govardhan hill for seven days.", 30, ParchmentKit.InkSoft, TextAlignmentOptions.TopLeft, PFont.Black);
        Stretch(v.fact.rectTransform, 28, 72, 28, 16);
        v.fact.textWrappingMode = TextWrappingModes.Normal;
        v.fact.enableAutoSizing = true;
        v.fact.fontSizeMin = 22f;
        v.fact.fontSizeMax = 30f;
        v.next = PText(side.transform, "Next", "Next question in 09:41:20", 24, ParchmentKit.InkSoft, TextAlignmentOptions.Left, PFont.Black);
        BottomStrip(v.next.rectTransform, 6, 116, 6, 36);
        PText(side.transform, "Got", "You got", 30, ParchmentKit.Ink, TextAlignmentOptions.Left, PFont.Black, BL, new Vector2(6f, 26f), new Vector2(140f, 50f));
        v.gotTiles = TileRow(side.transform, "GotTiles");
        Pin(v.gotTiles, BL, new Vector2(150f, 2f), new Vector2(460f, 100f));
        (v.done, _) = PButton(side.transform, "Done", "Button_Teal", "Done", 38, BR, new Vector2(0f, 6f), new Vector2(280f, 92f));
        r.SetActive(false);

        v.callout = PCallout(root.transform);
        return root;
    }
}
