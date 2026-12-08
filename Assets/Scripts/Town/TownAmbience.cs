using UnityEngine;

/// <summary>
/// Life around the Town: marigold petals drifting down across the view, fireflies wandering by the trees at the
/// edges, and glints on the lotus pond. Each can be turned off in the Inspector.
/// </summary>
public class TownAmbience : MonoBehaviour
{
    public bool petals = true;
    public bool fireflies = true;
    public bool pondShimmer = true;
    [Tooltip("The pond's middle in world units, and its size.")]
    public Vector2 pondCentre = new Vector2(7.94f, -1.76f);
    public Vector2 pondSize = new Vector2(1.6f, 0.7f);

    const int AboveBuildings = 500;

    float nextGlint;
    SpriteRenderer[] glints;
    float[] glintStart;

    void Start()
    {
        SkillVfxPlayer.BuildAssets();
        var cam = Camera.main;
        float halfH = cam != null ? cam.orthographicSize : 6f;
        float halfW = halfH * (cam != null ? cam.aspect : 16f / 9f);
        if (petals) Petals(halfW, halfH);
        if (fireflies) Fireflies(halfW, halfH);
        if (pondShimmer) PondSetup();
    }

    void Update()
    {
        if (!pondShimmer || glints == null) return;
        float t = Time.time;
        if (t > nextGlint)
        {
            nextGlint = t + Random.Range(0.15f, 0.5f);
            for (int i = 0; i < glints.Length; i++)
                if (t - glintStart[i] > 0.6f)
                {
                    glintStart[i] = t;
                    var p = Random.insideUnitCircle;
                    glints[i].transform.position = new Vector3(pondCentre.x + p.x * pondSize.x * 0.5f, pondCentre.y + p.y * pondSize.y * 0.5f, 0f);
                    break;
                }
        }
        for (int i = 0; i < glints.Length; i++)
        {
            float k = Mathf.Sin(Mathf.Clamp01((t - glintStart[i]) / 0.6f) * Mathf.PI);
            glints[i].transform.localScale = Vector3.one * 0.22f * k;
            SkillVfxPlayer.SetColor(glints[i], new Color(0.85f, 1f, 1f), 0.8f * k);
        }
    }

    // ================================================================ petals

    void Petals(float halfW, float halfH)
    {
        var ps = Particles("Petals", AboveBuildings, PetalMaterial());
        ps.transform.position = new Vector3(-halfW * 0.25f, halfH + 0.5f, 0f);
        var main = ps.main;
        main.startLifetime = 16f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var orange = new Color(1f, 0.62f, 0.15f);
        var yellow = new Color(1f, 0.82f, 0.3f);
        main.startColor = new ParticleSystem.MinMaxGradient(orange, yellow);
        main.maxParticles = 30;
        var em = ps.emission; em.rateOverTime = 0.9f;
        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(halfW * 2.4f, 0.1f, 0.1f);
        var vel = ps.velocityOverLifetime;    // fall slowly, drift to the right
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.9f, -0.6f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var noise = ps.noise;                 // flutter
        noise.enabled = true;
        noise.strength = 0.45f;
        noise.frequency = 0.35f;
        noise.scrollSpeed = 0.3f;
        var rot = ps.rotationOverLifetime;    // tumble
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Fade(0.05f, 0.9f);
        ps.Simulate(10f);   // start with petals already on screen
        ps.Play();
    }

    static Material petalMat;

    /// <summary>Petals are solid (alpha blended), not glowing: the petal shape with an unlit sprite shader.</summary>
    static Material PetalMaterial()
    {
        if (petalMat != null) return petalMat;
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        petalMat = new Material(shader) { mainTexture = SkillVfxPlayer.PetalSprite.texture, name = "TownPetal" };
        return petalMat;
    }

    // ================================================================ fireflies

    void Fireflies(float halfW, float halfH)
    {
        // two swarms, in the trees on the left and right
        foreach (float side in new[] { -1f, 1f })
        {
            var ps = Particles("Fireflies", AboveBuildings - 1, SkillVfxPlayer.GlowMat);
            ps.transform.position = new Vector3(side * (halfW - 1.6f), 0.5f, 0f);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.18f);
            main.startColor = new Color(0.85f, 1f, 0.45f);
            main.maxParticles = 12;
            var em = ps.emission; em.rateOverTime = 1.4f;
            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(2.6f, halfH * 1.6f, 0.1f);
            var noise = ps.noise;              // lazy wandering
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.4f;
            noise.scrollSpeed = 0.15f;
            var col = ps.colorOverLifetime;    // blink on and off
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0.2f, 0.45f),
                              new GradientAlphaKey(0.9f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ps.Simulate(5f);
            ps.Play();
        }
    }

    // ================================================================ pond

    void PondSetup()
    {
        glints = new SpriteRenderer[4];
        glintStart = new float[4];
        for (int i = 0; i < glints.Length; i++)
        {
            glints[i] = SkillVfxPlayer.MakeSprite(transform, SkillVfxPlayer.StarSprite, SkillVfxPlayer.StarMat, Color.white, -50);
            glintStart[i] = -10f;
        }
    }

    // ================================================================ helpers

    ParticleSystem Particles(string name, int order, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        pr.sortingOrder = order;
        return ps;
    }

    static Gradient Fade(float inAt, float outAt)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inAt), new GradientAlphaKey(1f, outAt), new GradientAlphaKey(0f, 1f) });
        return g;
    }
}
