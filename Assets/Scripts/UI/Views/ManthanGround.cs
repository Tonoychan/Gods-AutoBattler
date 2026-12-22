using UnityEngine;
using UnityEngine.UI;

/// <summary>A flat piece of ground: the polygon between its points, filled with a repeated tile (one tile = tile units of width and height).</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class ManthanGround : MaskableGraphic
{
    public Texture texture;
    public Vector2[] points;
    public Vector2 tile = new Vector2(150f, 75f), offset = new Vector2(0.5f, 0f);

    public override Texture mainTexture => texture != null ? texture : base.mainTexture;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (points == null || points.Length < 3) return;
        foreach (var p in points) vh.AddVert(p, color, new Vector2(p.x / tile.x, p.y / tile.y) + offset);
        for (int i = 2; i < points.Length; i++) vh.AddTriangle(0, i - 1, i);
    }

    /// <summary>Grass with a faint diamond, as the World Map's ground.</summary>
    public static Texture2D Grass()
    {
        const int W = 128, H = 64;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "ManthanGrass", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
        var px = new Color32[W * H];
        var rnd = new System.Random(7);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float e = Mathf.Abs(x + 0.5f - W * 0.5f) / W + Mathf.Abs(y + 0.5f - H * 0.5f) / H, n = (float)rnd.NextDouble() * 0.05f;
                var g = new Color(0.47f + n, 0.70f + n, 0.31f + n * 0.5f);
                if (Mathf.Abs(e - 0.5f) < 0.012f) g *= 0.88f;
                g.a = 1f;
                px[y * W + x] = g;
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
