using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Sharper hero art for menus, made by Tools > Heroes > Import Production Sprites (twice the battle size):
///   Resources/HeroUi/&lt;Hero&gt;_Portrait  the first Idle frame (Heroes cards)
///   Resources/HeroUi/&lt;Hero&gt;_Idle      every Idle frame (the Heroes stage); load one hero at a time and Release it
/// Heroes still on the old sprite sheets have none: these fall back to the battle sprites.
/// </summary>
public static class HeroMenuArt
{
    public const string Folder = "HeroUi";

    /// <summary>Whose pictures it uses: its own, or a placeholder hero's.</summary>
    static string Art(HeroDefinition h) => h.artFrom != null ? h.artFrom.name : h.name;

    static readonly Dictionary<string, Sprite> portraits = new Dictionary<string, Sprite>();
    static readonly Dictionary<string, Sprite> faces = new Dictionary<string, Sprite>();

    /// <summary>A sharp head-and-shoulders crop for avatars: the hero's faceRect (set on the battle sprite) mapped onto
    /// the sharp portrait, which is the same first Idle frame at about twice the size. Falls back to FaceSprite.</summary>
    public static Sprite Face(HeroDefinition h)
    {
        if (h == null) return null;
        if (faces.TryGetValue(h.name, out var f)) return f != null ? f : h.FaceSprite;
        var p = Resources.Load<Sprite>($"{Folder}/{Art(h)}_Portrait");
        var pv = h.PreviewSprite;
        if (p != null && pv != null && h.faceRect.width >= 4f)
        {
            float k = p.rect.width / pv.rect.width;
            var r = new Rect(p.rect.x + (h.faceRect.x - pv.rect.x) * k, p.rect.y + (h.faceRect.y - pv.rect.y) * k,
                             h.faceRect.width * k, h.faceRect.height * k);
            // keep it inside the portrait (a face near the edge would otherwise run off the texture)
            r.x = Mathf.Clamp(r.x, p.rect.x, p.rect.xMax - Mathf.Min(r.width, p.rect.width));
            r.y = Mathf.Clamp(r.y, p.rect.y, p.rect.yMax - Mathf.Min(r.height, p.rect.height));
            r.width = Mathf.Min(r.width, p.rect.width);
            r.height = Mathf.Min(r.height, p.rect.height);
            f = Sprite.Create(p.texture, r, new Vector2(0.5f, 0.5f), p.pixelsPerUnit);
            f.name = h.name + "_SharpFace";
        }
        faces[h.name] = f;
        return f != null ? f : h.FaceSprite;
    }

    /// <summary>The card picture: the sharp portrait, or the battle Idle sprite.</summary>
    public static Sprite Portrait(HeroDefinition h)
    {
        if (h == null) return null;
        if (!portraits.TryGetValue(h.name, out var s))
            portraits[h.name] = s = Resources.Load<Sprite>($"{Folder}/{Art(h)}_Portrait");
        return s != null ? s : h.PreviewSprite;
    }

    /// <summary>The sharp Idle frames in order (index = frame), or the battle Idle frames.</summary>
    public static Sprite[] Idle(HeroDefinition h)
    {
        if (h == null) return new Sprite[0];
        var sharp = Resources.LoadAll<Sprite>($"{Folder}/{Art(h)}_Idle");
        if (sharp != null && sharp.Length > 0)
            return sharp.OrderBy(s => int.TryParse(s.name.Substring(s.name.LastIndexOf('_') + 1), out int i) ? i : 0).ToArray();
        var anim = h.GetAnimation(HeroAnimation.Idle);
        return anim != null ? anim.frames.Where(f => f.sprite != null).Select(f => f.sprite).ToArray() : new Sprite[0];
    }

    /// <summary>Frees a sharp Idle sheet that is no longer on screen (battle sprites are left alone).</summary>
    public static void Release(Sprite[] frames)
    {
        if (frames == null || frames.Length == 0 || frames[0] == null) return;
        var tex = frames[0].texture;
        if (tex != null && tex.name.EndsWith("_Idle")) Resources.UnloadAsset(tex);
    }
}
