using UnityEngine;

/// <summary>
/// Stops a particle effect early and fades its live particles out over a short time, then removes it
/// (used when the status effect that spawned it is removed).
/// </summary>
public class ParticleFadeOut : MonoBehaviour
{
    const float Duration = 0.3f;

    ParticleSystem[] systems;
    ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[64];
    float age;

    public static void Start(GameObject go)
    {
        if (go == null || go.GetComponent<ParticleFadeOut>() != null) return;
        var f = go.AddComponent<ParticleFadeOut>();
        f.systems = go.GetComponentsInChildren<ParticleSystem>(true);
        foreach (var ps in f.systems) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
    }

    void LateUpdate()
    {
        float step = Time.deltaTime / Mathf.Max(0.01f, Duration - age);   // share of the remaining alpha to take off this frame
        age += Time.deltaTime;
        if (age >= Duration) { Destroy(gameObject); return; }
        foreach (var ps in systems)
        {
            if (ps == null) continue;
            int n = ps.particleCount;
            if (n == 0) continue;
            if (buffer.Length < n) buffer = new ParticleSystem.Particle[n];
            n = ps.GetParticles(buffer, n);
            for (int i = 0; i < n; i++)
            {
                Color32 c = buffer[i].startColor;
                c.a = (byte)Mathf.Max(0, c.a - Mathf.CeilToInt(c.a * Mathf.Clamp01(step)));
                buffer[i].startColor = c;
            }
            ps.SetParticles(buffer, n);
        }
    }
}
