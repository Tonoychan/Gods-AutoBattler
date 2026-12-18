using UnityEngine;

/// <summary>
/// A World Map effect on a castle or Neutral-Building: the shield (a dome over a slowly turning lotus ring: blue on castles, gold on buildings) or the
/// fire of a castle hit lately. Prefabs in Resources/Fx, built by Tools > Gods > Build World Map Effects for art one
/// unit wide. The renderers' orders are relative to the art they stand on.
/// </summary>
public class MapFx : MonoBehaviour
{
    [Tooltip("Shield only: the ring under the art, its turning picture, the dome and its highlight.")]
    public Transform ground, ring;
    public SpriteRenderer ringArt, dome, glint;

    /// <summary>The colour of art that burns.</summary>
    public static readonly Color Scorched = new Color(0.86f, 0.74f, 0.68f);

    const float RingDegreesPerSecond = 11f;

    public static GameObject Shield(SpriteRenderer art, float width, float baseDrop, bool building) => Spawn(building ? "BuildingShield" : "CastleShield", art, width, baseDrop);
    public static GameObject Fire(SpriteRenderer art, float width, float baseDrop) => Spawn("CastleFire", art, width, baseDrop);

    /// <summary>A comic word over a fight's target, like the battle's POW: WIN! or DEFEAT.</summary>
    public static void Outcome(Vector3 target, bool won) =>
        BattleFx.Spawn(Resources.Load<GameObject>(won ? "Fx/WordWin" : "Fx/WordDefeat"), target + Vector3.up * 1.6f, 2.2f, 31010);

    /// <param name="width">How wide the art is drawn.</param>
    /// <param name="baseDrop">How far the middle of its base is under the middle of its picture.</param>
    static GameObject Spawn(string prefab, SpriteRenderer art, float width, float baseDrop)
    {
        var fx = Instantiate(Resources.Load<MapFx>("Fx/" + prefab));
        var t = fx.transform;
        t.position = art.bounds.center;
        t.localScale = Vector3.one * width;
        foreach (var r in fx.GetComponentsInChildren<Renderer>(true)) r.sortingOrder += art.sortingOrder;
        fx.ground.localPosition = Vector3.down * (baseDrop / width);
        if (fx.dome != null)
        {
            // tall art (a temple) gets a taller dome
            var s = fx.dome.transform.localScale;
            s.y = Mathf.Max(s.y, art.bounds.size.y / width * 1.15f);
            fx.dome.transform.localScale = s;
        }
        t.SetParent(art.transform, true);
        return fx.gameObject;
    }

    void Update()
    {
        if (dome == null) return;
        ring.localRotation = Quaternion.Euler(0f, 0f, Time.time * RingDegreesPerSecond);
        float p = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI);
        dome.color = new Color(1f, 1f, 1f, 0.78f + 0.22f * p);
        ringArt.color = new Color(1f, 1f, 1f, 1f - 0.2f * p);
        glint.color = new Color(1f, 1f, 1f, 0.55f + 0.45f * p);
    }
}
