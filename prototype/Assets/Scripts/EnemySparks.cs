using UnityEngine;
using UnityEngine.Rendering;

// Share two world-space emitters across every enemy. Reuse only the existing
// Epic Toon FX soft streak and glow textures, never a complete prefab or mesh.
public sealed class EnemySparks : MonoBehaviour
{
    static EnemySparks current;
    ParticleSystem streak, glow;
    Material streakInk, glowInk;
    int sequence;
    static readonly Color Ember = new Color(1f, .38f, .13f);
    static readonly Color Gold = new Color(1f, .81f, .32f);

    static EnemySparks Get()
    {
        var host = CombatPresentation.Instance;
        if (!host || !host.effectMaterial) return null;
        if (current && current.transform.parent == host.transform) return current;
        var root = new GameObject("Enemy ink");
        root.transform.SetParent(host.transform, false);
        current = root.AddComponent<EnemySparks>();
        var sample = Resources.Load<GameObject>("SwordHitMiniRed");
        if (sample)
        {
            foreach (var r in sample.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (!r.sharedMaterial || !r.sharedMaterial.mainTexture) continue;
                if (r.name == "Sparks") current.streakInk = Ink(host, r);
                else if (r.name == "Glow") current.glowInk = Ink(host, r);
            }
        }
        current.streak = current.Emitter(current.streakInk, true);
        current.glow = current.Emitter(current.glowInk, false);
        EnemyCutInVisibility.Track(root);
        return current;
    }

    static Material Ink(CombatPresentation host, ParticleSystemRenderer source) =>
        new Material(host.effectMaterial) { name = "Enemy " + source.name, mainTexture = source.sharedMaterial.mainTexture };

    ParticleSystem Emitter(Material ink, bool stretch)
    {
        if (!ink) return null;
        var child = new GameObject(stretch ? "Enemy sparks" : "Enemy glow");
        child.transform.SetParent(transform, false);
        var ps = child.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main;
        m.playOnAwake = false;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        m.maxParticles = stretch ? 160 : 80;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = ink;
        r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        r.velocityScale = .036f;
        r.lengthScale = 1.1f;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    static void Dot(ParticleSystem ps, Vector3 pos, Vector3 velocity, Color color, float size, float life)
    {
        if (!ps) return;
        ps.Emit(new ParticleSystem.EmitParams {
            position = pos, velocity = velocity, startColor = color, startSize = size, startLifetime = life
        }, 1);
    }

    // An attacker can miss. Only actual HP loss warrants the hot contact flash.
    public static void Contact(Vector3 pos, Vector3 direction)
    {
        var fx = Get();
        if (!fx) return;
        // Lift the burst just in front of the struck silhouette. A rear attack
        // otherwise hides the entire flash inside the body, especially on slams.
        Camera cam = Camera.main;
        if (cam) pos += (cam.transform.position - pos).normalized * .73f;
        Dot(fx.glow, pos, Vector3.zero, new Color(1f, .85f, .56f), .92f, .105f);
        fx.Scatter(pos, Ember, 9, 4.7f, .22f, direction * 2.5f);
    }

    public static void Scuff(Vector3 ground, Vector3 direction)
    {
        Get()?.Scatter(ground + Vector3.up * .12f, new Color(1f, .64f, .32f, .72f), 5, 1.6f, .18f, direction * 1.65f);
    }

    public static void Slam(Vector3 center, float reach)
    {
        var fx = Get();
        if (!fx) return;
        Vector3 origin = center + Vector3.up * .13f;
        float extent = Mathf.Min(6f, reach);
        fx.Scatter(origin, Gold, 24, extent * 2f, .36f, Vector3.zero);
        Dot(fx.glow, origin, Vector3.zero, Ember, 2.2f, .16f);
    }

    public static void Break(Vector3 center, Color element, bool boss)
    {
        var fx = Get();
        if (!fx) return;
        Dot(fx.glow, center, Vector3.up * .8f, Color.Lerp(Gold, Color.white, .47f), boss ? 2.6f : 1.3f, .18f);
        fx.Scatter(center, element, boss ? 24 : 10, boss ? 7f : 4f, .34f, Vector3.up * .8f);
    }

    public static void Defeat(Vector3 feet, Vector3 direction, bool boss)
    {
        var fx = Get();
        if (!fx) return;
        float k = boss ? 1.85f : 1f;
        Vector3 center = feet + Vector3.up * (.72f * k);
        fx.Scatter(center, new Color(.46f, .88f, 1f), boss ? 18 : 7, 2.5f * k, .37f, direction * .75f);
        for (int i = 0; i < (boss ? 12 : 5); i++)
        {
            float t = Mathf.Repeat(++fx.sequence * .618034f, 1f);
            Vector3 p = center + new Vector3(Mathf.Cos(i * 2.4f) * .35f, t - .5f, Mathf.Sin(i * 2.4f) * .35f) * k;
            Dot(fx.glow, p, Vector3.up * (1.2f + t), new Color(.67f, .94f, 1f, .84f), (.22f + t * .30f) * k, .38f + t * .32f);
        }
    }

    public static void Status(Vector3 feet, float radius, bool ice, float phase)
    {
        var fx = Get();
        if (!fx) return;
        Vector3 radial = new Vector3(Mathf.Sin(phase), 0f, Mathf.Cos(phase)) * radius;
        var tint = ice ? new Color(.60f, .93f, 1f) : Gold;
        Vector3 p = feet + radial + Vector3.up * (ice ? .92f : .18f);
        Dot(fx.streak, p, Vector3.up * (ice ? -1.15f : 1.5f), tint, .085f, .45f);
        Dot(fx.glow, p, Vector3.up * (ice ? -.72f : 1.1f), tint, .27f, .44f);
    }

    void Scatter(Vector3 center, Color tint, int count, float speed, float life, Vector3 drift)
    {
        float phase = Mathf.Repeat(++sequence * .618034f, 1f);
        for (int i = 0; i < count; i++)
        {
            float t = Mathf.Repeat(phase + i * .414214f, 1f);
            float a = i * 2.39996f + phase * 6.28318f;
            Vector3 v = new Vector3(Mathf.Cos(a), .14f + t * .47f, Mathf.Sin(a));
            Color color = i % 3 == 0 ? Color.Lerp(tint, Color.white, .65f) : tint;
            Dot(streak, center, v * (speed * (.64f + t * .36f)) + drift, color, .075f + t * .06f, life * (.68f + t * .32f));
        }
    }

    void OnDestroy()
    {
        if (current == this) current = null;
        if (streakInk) Destroy(streakInk);
        if (glowInk) Destroy(glowInk);
    }
}
