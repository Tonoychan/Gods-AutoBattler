using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Writes Screens/Onboarding: the tutorial overlay (dim with a hole, ring, pointer, Vishvakarma and his speech bubble).</summary>
public static partial class HyperCasualKit
{
    [MenuItem("Tools/UI/Parchment/Rebuild Onboarding", priority = 50)]
    public static void RebuildOnboarding()
    {
        var reg = Screens();
        reg.onboarding = SavePrefab<OnboardingView>(MakeOnboarding(), ScreenDir, "Onboarding", true);
        reg.ruinedBuilding = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Town/Ruins.png");
        EditorUtility.SetDirty(reg);
        AssetDatabase.SaveAssets();
        Debug.Log("Onboarding rebuilt.");
    }

    static GameObject MakeOnboarding()
    {
        var root = NewUI("Onboarding");
        Stretch((RectTransform)root.transform, 0, 0, 0, 0);
        var v = root.AddComponent<OnboardingView>();

        v.blocker = root.AddComponent<Image>();
        v.blocker.color = new Color(0f, 0f, 0f, 0f);
        v.blocker.raycastTarget = true;

        var dim = NewUI("Dim", root.transform);
        v.dim = dim.AddComponent<Image>();
        v.dim.color = new Color(0.05f, 0.03f, 0.02f, 1f);   // the hole texture's alpha does the dimming
        v.dim.raycastTarget = false;

        var ring = NewUI("Ring", root.transform);
        v.ring = ring.AddComponent<Image>();
        v.ring.raycastTarget = false;

        var catcher = NewUI("Catcher", root.transform);
        var hit = catcher.AddComponent<Image>();
        hit.color = new Color(1f, 1f, 1f, 0f);
        v.catcher = catcher.AddComponent<Button>();
        v.catcher.transition = Selectable.Transition.None;

        var ptr = PArrow(root.transform, "Pointer", ParchmentKit.Hex("FFC23A"), 90f, BL, Vector2.zero, new Vector2(110f, 90f));
        ptr.raycastTarget = false;
        ptr.gameObject.AddComponent<Outline>().effectColor = ParchmentKit.Ink;
        v.pointer = ptr.rectTransform;

        var guide = NewUI("Vishvakarma", root.transform);
        Pin((RectTransform)guide.transform, BL, new Vector2(-30f, -20f), new Vector2(690f, 930f));   // 50% bigger (canvas), grows upwards
        v.guide = guide.AddComponent<Image>();
        v.guide.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/HeroUi/Vishvakarma_Portrait.png");
        v.guide.preserveAspect = true;
        v.guide.raycastTarget = false;

        var bubble = PImage(root.transform, "Bubble", "Card", BL, new Vector2(610f, 200f), new Vector2(780f, 230f));   // 230 right, clear of the bigger guide
        CornerRadius(bubble, 26f);
        bubble.color = ParchmentKit.Parchment;
        bubble.raycastTarget = false;
        bubble.gameObject.AddComponent<Outline>().effectColor = ParchmentKit.Ink;
        v.bubble = bubble.rectTransform;
        var chip = PImage(bubble.transform, "Name", "Card", TL, new Vector2(22f, 22f), new Vector2(230f, 46f));
        CornerRadius(chip, 14f);
        chip.color = ParchmentKit.Hex("5B4636");
        var nm = PText(chip.transform, "Label", "Vishvakarma", 28, Color.white, TextAlignmentOptions.Center, PFont.Title);
        Stretch(nm.rectTransform, 6, 2, 6, 4);
        v.text = PText(bubble.transform, "Text", "…", 30, ParchmentKit.Ink, TextAlignmentOptions.TopLeft, PFont.Black);
        Stretch(v.text.rectTransform, 30, 40, 30, 46);
        v.text.textWrappingMode = TextWrappingModes.Normal;
        v.hint = PText(bubble.transform, "Hint", "Tap to continue", 24, ParchmentKit.InkSoft, TextAlignmentOptions.BottomRight, PFont.Black);
        Stretch(v.hint.rectTransform, 30, 180, 26, 12);
        // Skip (user 2027-01-02): top right, above everything; TownController decides when it shows and what it does
        (v.skip, v.skipLabel) = PButton(root.transform, "Skip", "Button_Red", "Skip", 30, TR, new Vector2(-24f, -24f), new Vector2(230f, 72f));
        v.skip.gameObject.SetActive(false);
        return root;
    }
}
