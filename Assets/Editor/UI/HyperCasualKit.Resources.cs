using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Town resources (Docs/TownResources.md): placeholder icons for Food, Wood and Stone (drawn once; the real art from
/// Docs/Art/TownBuildingPrompts.md replaces Assets/UI/Icons/Game/Food.png, Wood.png, Stone.png under the same names),
/// registered on UiTheme, and the Town HUD's resource pills.
/// </summary>
public static partial class HyperCasualKit
{
    static void EnsureResourceIcons()
    {
        var t = UiTheme.Instance;
        t.foodIcon = PlaceholderIcon("Food", DrawFood);
        t.woodIcon = PlaceholderIcon("Wood", DrawWood);
        t.stoneIcon = PlaceholderIcon("Stone", DrawStone);
        EditorUtility.SetDirty(t);
        AssetDatabase.SaveAssets();
    }

    /// <summary>The icon at Game/&lt;name&gt;.png: drawn here only when the file isn't there (so real art is never overwritten).</summary>
    static Sprite PlaceholderIcon(string name, System.Func<float, float, Color32> draw)
    {
        string path = $"{GameIconDir}/{name}.png";
        if (!File.Exists(path))
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    tex.SetPixel(x, y, draw((x + 0.5f) / n, (y + 0.5f) / n));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static readonly Color32 IconClear = new Color32(0, 0, 0, 0), IconRim = new Color32(0x4a, 0x2e, 0x16, 255);

    static float Ellipse(float x, float y, float cx, float cy, float rx, float ry) =>
        ((x - cx) * (x - cx)) / (rx * rx) + ((y - cy) * (y - cy)) / (ry * ry);

    // a golden grain mound in a clay bowl, with a green leaf
    static Color32 DrawFood(float x, float y)
    {
        float bowl = Ellipse(x, y, 0.5f, 0.38f, 0.40f, 0.26f);
        float grain = Ellipse(x, y, 0.5f, 0.50f, 0.32f, 0.26f);
        float leaf = Ellipse(x, y, 0.72f, 0.74f, 0.12f, 0.07f);
        if (leaf <= 1f) return leaf > 0.7f ? IconRim : new Color32(0x5c, 0xa8, 0x3c, 255);
        if (grain <= 1f && y > 0.38f) return grain > 0.82f ? IconRim : ((int)(x * 20) + (int)(y * 20)) % 3 == 0 ? new Color32(0xf2, 0xc2, 0x3a, 255) : new Color32(0xe8, 0xa8, 0x22, 255);
        if (bowl <= 1f && y <= 0.42f) return bowl > 0.84f ? IconRim : new Color32(0xb8, 0x5c, 0x2e, 255);
        return IconClear;
    }

    // two stacked logs with pale cut ends
    static Color32 DrawWood(float x, float y)
    {
        Color32 Log(float cy)
        {
            if (y < cy - 0.13f || y > cy + 0.13f) return IconClear;
            float end = Ellipse(x, y, 0.78f, cy, 0.09f, 0.13f);
            if (end <= 1f) return end > 0.65f ? IconRim : (Ellipse(x, y, 0.78f, cy, 0.05f, 0.07f) <= 1f ? new Color32(0xc9, 0x8a, 0x4e, 255) : new Color32(0xe8, 0xc0, 0x86, 255));
            if (x < 0.14f || x > 0.78f) return IconClear;
            bool edge = y < cy - 0.105f || y > cy + 0.105f || x < 0.165f;
            return edge ? IconRim : ((int)(y * 40) % 4 == 0 ? new Color32(0x7a, 0x48, 0x22, 255) : new Color32(0x96, 0x5a, 0x2c, 255));
        }
        var top = Log(0.62f);
        return top.a > 0 ? top : Log(0.36f);
    }

    // a pile of grey cut stones
    static Color32 DrawStone(float x, float y)
    {
        Color32 Block(float cx, float cy, float w, float h, Color32 fill)
        {
            float dx = Mathf.Abs(x - cx) - w, dy = Mathf.Abs(y - cy) - h;
            float d = Mathf.Max(dx, dy);
            if (d > 0f) return IconClear;
            return d > -0.03f ? IconRim : fill;
        }
        var a = Block(0.5f, 0.66f, 0.17f, 0.12f, new Color32(0xb4, 0xb0, 0xa8, 255));
        if (a.a > 0) return a;
        var b = Block(0.32f, 0.38f, 0.17f, 0.14f, new Color32(0x96, 0x92, 0x8a, 255));
        if (b.a > 0) return b;
        return Block(0.68f, 0.38f, 0.17f, 0.14f, new Color32(0xa6, 0xa2, 0x9a, 255));
    }

    /// <summary>
    /// Turns an Upgrade button's cost row (coin + number, from PUpgradeButton) into three resource chips: Food, Wood,
    /// Stone (icon + short amount). Returns the view the screen fills.
    /// </summary>
    static ResourceCostView ResourceCostChips(GameObject costRow)
    {
        for (int i = costRow.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(costRow.transform.GetChild(i).gameObject);
        costRow.GetComponent<HorizontalLayoutGroup>().spacing = 14f;
        var v = costRow.AddComponent<ResourceCostView>();
        var t = UiTheme.Instance;
        Sprite[] icons = { t.foodIcon, t.woodIcon, t.stoneIcon };
        string[] names = { "Food", "Wood", "Stone" };
        v.chips = new GameObject[3];
        v.amounts = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
        {
            var chip = NewUI(names[i], costRow.transform);
            var h = HRow(chip, 3f, TextAnchor.MiddleCenter);
            h.childForceExpandHeight = false;
            var ic = NewUI("Icon", chip.transform);
            var le = ic.AddComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = 30f;
            var img = AddImage(ic, icons[i], false);
            img.preserveAspect = true;
            img.raycastTarget = false;
            var txt = PText(chip.transform, "Amount", "0", 26, Color.white, TextAlignmentOptions.Left, PFont.TitleOutlined);
            txt.gameObject.AddComponent<LayoutElement>();
            v.chips[i] = chip;
            v.amounts[i] = txt;
        }
        return v;
    }

    /// <summary>A small Town HUD pill: resource icon and amount; <paramref name="plus"/> adds a green "+" (child "More")
    /// that opens the resource packs.</summary>
    static TMP_Text ResourcePill(Transform root, string name, Sprite icon, float x, bool plus = false)
    {
        var pill = PImage(root, name, "Pill_Dark", TR, new Vector2(x, -30f), new Vector2(210f, 62f));
        var ic = NewUI("Icon", pill.transform);
        Pin((RectTransform)ic.transform, ML, new Vector2(8f, 0f), new Vector2(46f, 46f));
        var img = AddImage(ic, icon, false);
        img.preserveAspect = true;
        img.raycastTarget = false;
        var v = PText(pill.transform, "Value", "0", 28, Color.white, TextAlignmentOptions.Left, PFont.Black);
        Stretch(v.rectTransform, 62, 0, plus ? 58 : 12, 3);
        if (plus) PButton(pill.transform, "More", "Bar_Fill_Green", "+", 40, MR, new Vector2(-8f, 0f), new Vector2(44f, 44f));
        v.enableAutoSizing = true;
        v.fontSizeMin = 16f;
        v.fontSizeMax = 28f;
        return v;
    }
}
