using System;
using System.IO;
using CartoonFX;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Draws and builds the World Map's shields (a lotus dome: blue for castles, gold for buildings) and fire (ground fire with smoke) into
/// Resources/Fx: pictures, the smoke material and the MapFx prefabs, for art one unit wide.
/// </summary>
public static class MapFxBuilder
{
    const string Dir = "Assets/Resources/Fx", GroundFire = "Assets/VFXPACK_FIRE_WALLCOEUR/Prefab/VFX_GroundFire_Circle.prefab",
        ComicWord = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Texts/CFXR3 _WOW_.prefab";
    /// <summary>The colours of the shield being drawn.</summary>
    static Color Tint, Light;

    [MenuItem("Tools/Gods/Build World Map Effects")]
    public static void Build()
    {
        BuildShield("CastleShield", "", new Color(0.35f, 0.75f, 1f), new Color(0.85f, 0.97f, 1f));
        BuildShield("BuildingShield", "Gold", new Color(1f, 0.8f, 0.3f), new Color(1f, 0.95f, 0.7f));
        BuildFire();
        BuildWords();
        AssetDatabase.SaveAssets();
    }

    static void BuildShield(string name, string suffix, Color tint, Color light)
    {
        (Tint, Light) = (tint, light);
        var fx = new GameObject(name).AddComponent<MapFx>();
        fx.ground = Child(fx.transform, "Ground");
        var flat = Child(fx.ground, "Flat");
        flat.localScale = new Vector3(1f, 0.52f, 1f);   // the ring lies on the map's tilted ground
        fx.ringArt = Art(flat, "LotusRing", Draw("LotusRing" + suffix, 768, Ring), Vector3.zero, new Vector3(1.5f, 1.5f, 1f), -1);
        fx.ring = fx.ringArt.transform;
        fx.dome = Art(fx.transform, "Dome", Draw("LotusDome" + suffix, 512, Dome), new Vector3(0f, 0.04f, 0f), new Vector3(1.28f, 1.2f, 1f), 5);
        fx.glint = Art(fx.dome.transform, "Glint", Draw("LotusGlint" + suffix, 256, Glint), new Vector3(-0.234f, 0.25f, 0f), Vector3.one * 0.4f, 6);
        Save(fx);
    }

    static void BuildFire()
    {
        var fx = new GameObject("CastleFire").AddComponent<MapFx>();
        fx.ground = Child(fx.transform, "Ground");
        var fire = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(GroundFire), fx.ground);
        PrefabUtility.UnpackPrefabInstance(fire, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        fire.transform.localPosition = Vector3.zero;
        fire.transform.localScale *= 0.3f;
        foreach (var l in fire.GetComponentsInChildren<UnityEngine.Light>(true)) UnityEngine.Object.DestroyImmediate(l);
        foreach (var r in fire.GetComponentsInChildren<Renderer>(true)) r.sortingOrder = 6;
        foreach (var ps in fire.GetComponentsInChildren<ParticleSystem>(true))
        {
            var m = ps.main;
            m.scalingMode = ParticleSystemScalingMode.Hierarchy;
            m.prewarm = m.loop;   // already burning when it comes into view
        }
        Smoke(fx.transform);
        Save(fx);
    }

    /// <summary>The outcome of a fight on the map, as the battle's comic words.</summary>
    static void BuildWords()
    {
        BuildWord("WordWin", "WIN!", 1f, new Color(1f, 0.95f, 0.45f), new Color(1f, 0.6f, 0f), new Color(0.35f, 0.16f, 0f));
        BuildWord("WordDefeat", "DEFEAT", 0.75f, new Color(1f, 0.45f, 0.35f), new Color(0.8f, 0.05f, 0.05f), new Color(0.2f, 0f, 0.02f));
    }

    static void BuildWord(string name, string word, float size, Color top, Color bottom, Color back)
    {
        var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ComicWord));   // not linked to the prefab: its letters are replaced
        go.GetComponentInChildren<CFXR_ParticleText>(true).UpdateText(word, size, top, bottom, back);
        PrefabUtility.SaveAsPrefabAsset(go, $"{Dir}/{name}.prefab");
        UnityEngine.Object.DestroyImmediate(go);
    }

    /// <summary>Soft dark puffs rising from the roof.</summary>
    static void Smoke(Transform parent)
    {
        var ps = Child(parent, "Smoke").gameObject.AddComponent<ParticleSystem>();
        ps.transform.localPosition = new Vector3(0f, 0.12f, 0f);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main;
        m.scalingMode = ParticleSystemScalingMode.Hierarchy;
        m.prewarm = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
        m.startSpeed = 0f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.26f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.2f, 0.18f, 0.18f, 0.4f), new Color(0.38f, 0.35f, 0.35f, 0.4f));
        var e = ps.emission;
        e.rateOverTime = 11f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 0.07f;
        var v = ps.velocityOverLifetime;
        v.enabled = true;
        v.x = new ParticleSystem.MinMaxCurve(0.04f, 0.13f);
        v.y = new ParticleSystem.MinMaxCurve(0.36f, 0.48f);
        v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.7f));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = SmokeMaterial();
        r.sortingOrder = 4;
    }

    static Material SmokeMaterial()
    {
        string path = $"{Dir}/SmokePuff.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Sprites/Default")), path);
        mat.mainTexture = Draw("SmokePuff", 128, Puff).texture;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ------------------------------------------------------------------ pictures (x, y from -1 to 1)

    static Color Dome(float x, float y)
    {
        float d = Mathf.Sqrt(x * x + y * y);
        if (d > 1f) return new Color(Tint.r, Tint.g, Tint.b, 0f);
        float line = Mathf.Exp(-Mathf.Pow((d - 0.965f) / 0.014f, 2f));
        float a = (0.05f + 0.5f * Mathf.Pow(d, 7f) + 0.1f * Mathf.Clamp01(y) * d) * Mathf.Clamp01((1f - d) * 60f);
        return Color.Lerp(new Color(Tint.r, Tint.g, Tint.b, a), new Color(1f, 0.99f, 0.9f, 0.95f), line * 0.9f);
    }

    /// <summary>A crescent: the dome's highlight.</summary>
    static Color Glint(float x, float y)
    {
        float r = Mathf.Sqrt((x - 0.75f) * (x - 0.75f) + (y + 0.75f) * (y + 0.75f)), ang = Mathf.Atan2(y + 0.75f, x - 0.75f);
        return new Color(Light.r, Light.g, Light.b, 0.85f * Mathf.Exp(-Mathf.Pow((r - 1.35f) / 0.07f, 2f)) * Mathf.Exp(-Mathf.Pow((ang - 2.36f) / 0.32f, 2f)));
    }

    /// <summary>Sixteen lotus petals between two thin circles.</summary>
    static Color Ring(float x, float y)
    {
        float d = Mathf.Sqrt(x * x + y * y);
        float across = Mathf.Repeat(Mathf.Atan2(y, x) / (2f * Mathf.PI) * 16f, 1f) * 2f - 1f, along = (d - 0.7f) / 0.24f;
        float half = along < 0f || along > 1f ? 0f : Mathf.Sin(Mathf.Pow(along, 0.62f) * Mathf.PI) * 0.92f;
        float petal = half > 0f && Mathf.Abs(across) < half ? 1f : 0f;
        float rim = half > 0f ? Mathf.Exp(-Mathf.Pow((Mathf.Abs(across) - half) / 0.1f, 2f)) : 0f;
        float circles = Mathf.Exp(-Mathf.Pow((d - 0.69f) / 0.009f, 2f)) + Mathf.Exp(-Mathf.Pow((d - 0.965f) / 0.008f, 2f));
        float glow = d < 1f ? 0.22f * Mathf.Exp(-Mathf.Pow((d - 0.8f) / 0.2f, 2f)) : 0f;
        var c = Color.Lerp(Tint, Light, Mathf.Clamp01(rim + circles));
        c.a = Mathf.Clamp01(glow + petal * 0.42f + rim * 0.9f + circles * 0.95f) * Mathf.Clamp01((1f - d) * 60f);
        return c;
    }

    static Color Puff(float x, float y)
    {
        float d = Mathf.Sqrt(x * x + y * y) + 0.06f * Mathf.Sin(Mathf.Atan2(y, x) * 5f), shade = 0.85f + 0.25f * Mathf.Clamp01(y * 0.6f + 0.4f);
        return new Color(shade, shade, shade, Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.55f, 0.95f, d)));
    }

    // ------------------------------------------------------------------ helpers

    static Sprite Draw(string name, int n, Func<float, float, Color> f)
    {
        string path = $"{Dir}/{name}.png";
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++) tex.SetPixel(x, y, f((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = n;   // one unit across
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static SpriteRenderer Art(Transform parent, string name, Sprite sprite, Vector3 at, Vector3 size, int order)
    {
        var sr = Child(parent, name).gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.transform.localPosition = at;
        sr.transform.localScale = size;
        sr.sortingOrder = order;
        return sr;
    }

    static void Save(MapFx fx)
    {
        PrefabUtility.SaveAsPrefabAsset(fx.gameObject, $"{Dir}/{fx.name}.prefab");
        UnityEngine.Object.DestroyImmediate(fx.gameObject);
    }
}
