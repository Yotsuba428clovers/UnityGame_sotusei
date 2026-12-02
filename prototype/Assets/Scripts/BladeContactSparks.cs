using UnityEngine;
using UnityEngine.Rendering;

// One scene-local emitter pair serves every confirmed weapon contact in the crowd.
public sealed class BladeContactSparks : MonoBehaviour
{
    static BladeContactSparks current;
    static readonly Color Amber = new Color(1f, .54f, .12f);
    ParticleSystem sparks, flash;
    Material material;
    Texture2D shape;
    int sequence;

    public static void Play(Vector3 position, Vector3 direction, Element? element, bool accent, float scale)
    {
        var presentation = CombatPresentation.Instance;
        if (!presentation || !presentation.effectMaterial || scale <= 0f) return;
        if (!current || current.transform.parent != presentation.transform)
        {
            var emitter = new GameObject("Blade contact sparks");
            emitter.transform.SetParent(presentation.transform, false);
            current = emitter.AddComponent<BladeContactSparks>();
            current.Initialize(presentation.effectMaterial);
            EnemyCutInVisibility.Track(emitter);
        }
        current.Burst(position, direction, element, accent, scale);
    }

    void Initialize(Material baseMaterial)
    {
        // The thin bright diamond stays crisp in both the stretched chips and crossed flash.
        const int size = 32;
        shape = new Texture2D(size, size, TextureFormat.RGBA32, false) {
            name = "Blade spark falloff", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Abs((x + .5f) / size * 2f - 1f);
            float dy = Mathf.Abs((y + .5f) / size * 2f - 1f);
            float alpha = Mathf.Clamp01((1f - dx - dy) * 4.5f);
            shape.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
        }
        shape.Apply(false, true);
        material = new Material(baseMaterial) { name = "Blade contact", mainTexture = shape };
        sparks = CreateEmitter("Flying chips", true);
        flash = CreateEmitter("Contact glint", false);
    }

    ParticleSystem CreateEmitter(string label, bool stretched)
    {
        var child = new GameObject(label);
        child.transform.SetParent(transform, false);
        var particles = child.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = stretched ? 128 : 48;
        main.startSize3D = !stretched;
        main.gravityModifier = stretched ? .72f : 0f;
        var emission = particles.emission;
        emission.enabled = false;
        var sourceShape = particles.shape;
        sourceShape.enabled = false;
        var taper = particles.sizeOverLifetime;
        taper.enabled = true;
        taper.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = stretched ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        renderer.velocityScale = .055f;
        renderer.lengthScale = 1.7f;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        particles.Play();
        return particles;
    }

    void Burst(Vector3 point, Vector3 direction, Element? element, bool accent, float scale)
    {
        direction.y = 0f;
        direction = direction.sqrMagnitude > .001f ? direction.normalized : Vector3.forward;
        Vector3 side = Vector3.Cross(Vector3.up, direction);
        Color tint = element.HasValue ? ElementUtil.GetColor(element.Value) : Amber;
        Color hotCore = Color.Lerp(tint, Color.white, .62f);
        float phase = Mathf.Repeat(++sequence * .618034f, 1f);
        int count = accent ? 13 : 6;
        for (int i = 0; i < count; i++)
        {
            float fan = Mathf.Repeat(phase + i * .618034f, 1f);
            float rise = Mathf.Repeat(phase + i * .414214f, 1f);
            Vector3 heading = (direction * .72f + side * (fan * 2f - 1f) + Vector3.up * (rise * 1.22f - .12f)).normalized;
            var chip = new ParticleSystem.EmitParams {
                position = point, velocity = heading * ((accent ? 8.5f : 6.2f) + fan * 6.2f) * scale,
                startSize = (.12f + rise * .10f) * scale, startLifetime = .14f + rise * .15f,
                startColor = i % 2 == 0 ? tint : Color.Lerp(tint, hotCore, .35f + rise * .55f)
            };
            sparks.Emit(chip, 1);
        }

        float length = (accent ? 1.6f : .96f) * scale;
        var blade = new ParticleSystem.EmitParams {
            position = point, velocity = Vector3.zero, startLifetime = accent ? .10f : .075f,
            startSize3D = new Vector3(length, .21f * scale, 1f),
            rotation = Mathf.Lerp(-34f, 34f, phase), startColor = Color.white
        };
        flash.Emit(blade, 1);
        blade.rotation += 83f;
        blade.startSize3D *= .65f;
        blade.startColor = Color.Lerp(tint, Color.white, .64f);
        flash.Emit(blade, 1);
    }

    void OnDestroy()
    {
        if (current == this) current = null;
        if (material) Destroy(material);
        if (shape) Destroy(shape);
    }
}
