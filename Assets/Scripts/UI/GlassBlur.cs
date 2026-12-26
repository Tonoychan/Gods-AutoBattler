using UnityEngine;

/// <summary>
/// The blurred picture behind every frosted glass panel (shader "UI/Glass" reads it as _GlassBlurTex).
/// While at least one <see cref="GlassPanel"/> is on screen, a hidden camera copies the main camera into a quarter-size
/// texture, which is blurred (3 Kawase steps) one frame later. No panel on screen: the camera is off
/// and the panels show plain smoked grey.
/// </summary>
public class GlassBlur : MonoBehaviour
{
    const int Downsample = 4, Passes = 3;   // about the design's blur (CSS blur 16px on the half-size board)
    static readonly int BlurTex = Shader.PropertyToID("_GlassBlurTex"), Offset = Shader.PropertyToID("_Offset");

    static GlassBlur instance;
    static int users;
    static Texture2D fallback;

    Material blur;
    Camera capture;
    RenderTexture source, a, b;
    bool captured;

    public static void AddUser() { users++; if (instance == null) Create(); }
    public static void RemoveUser() { users = Mathf.Max(0, users - 1); }

    static void Create()
    {
        var go = new GameObject("GlassBlur") { hideFlags = HideFlags.DontSave };
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GlassBlur>();
    }

    void Awake()
    {
        blur = Resources.Load<Material>("Glass/GlassBlurPass");
        if (fallback == null)
        {
            fallback = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            fallback.SetPixel(0, 0, new Color(0.32f, 0.32f, 0.32f, 1f));
            fallback.Apply();
        }
        Shader.SetGlobalTexture(BlurTex, fallback);
    }

    void LateUpdate()
    {
        var main = Camera.main;
        if (users == 0 || main == null || blur == null)
        {
            if (capture != null) capture.enabled = false;
            captured = false;
            Shader.SetGlobalTexture(BlurTex, fallback);
            return;
        }
        int w = Mathf.Max(16, Screen.width / Downsample), h = Mathf.Max(16, Screen.height / Downsample);
        if (source == null || source.width != w || source.height != h) MakeTextures(w, h);

        // last frame's copy of the town, blurred
        if (captured)
        {
            Graphics.Blit(source, a);
            for (int i = 0; i < Passes; i++)
            {
                blur.SetFloat(Offset, i);
                Graphics.Blit(a, b, blur);
                (a, b) = (b, a);
            }
            Shader.SetGlobalTexture(BlurTex, a);
        }
        else Shader.SetGlobalTexture(BlurTex, fallback);

        // copy this frame (renders before the main camera, at a quarter of the size)
        if (capture == null)
        {
            var go = new GameObject("GlassBlurCamera") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            capture = go.AddComponent<Camera>();
        }
        capture.CopyFrom(main);
        capture.targetTexture = source;
        capture.depth = main.depth - 1;
        capture.enabled = true;
        captured = true;
    }

    void MakeTextures(int w, int h)
    {
        Release();
        source = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { name = "GlassSource" };
        a = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = "GlassBlurA", filterMode = FilterMode.Bilinear };
        b = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = "GlassBlurB", filterMode = FilterMode.Bilinear };
        captured = false;
    }

    void Release()
    {
        foreach (var rt in new[] { source, a, b })
            if (rt != null) { rt.Release(); Destroy(rt); }
        source = a = b = null;
    }

    void OnDestroy() => Release();
}
