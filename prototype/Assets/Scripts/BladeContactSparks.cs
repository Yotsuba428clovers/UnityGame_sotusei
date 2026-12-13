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

    // Billboards turn clockwise in screen space. Keep the glint aligned with the
    // projected strike, even off-centre; use a diagonal for head-on contacts.
    static float GlintAngle(Vector3 point, Vector3 direction, float phase)
    {
        var view = Camera.main;
        if (view)
        {
            Vector3 a = view.WorldToScreenPoint(point);
            Vector3 b = view.WorldToScreenPoint(point + direction);
            Vector2 axis = b - a;
            if (a.z > 0f && b.z > 0f && axis.sqrMagnitude > 1f)
                return Mathf.Atan2(-axis.y, axis.x) * Mathf.Rad2Deg;
        }
        return Mathf.Lerp(-34f, 34f, phase);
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
            float spread = fan * 2f - 1f;
            float speed = (accent ? 8.5f : 6.2f) + fan * 6.2f;
            float size = .12f + rise * .10f;
            float life = .14f + rise * .15f;
            // Shape the same six/thirteen chips instead of stacking more prefabs.
            Vector3 heading;
            switch (element)
            {
                case Element.Fire: // Rising embers.
                    heading = direction * .52f + side * spread * .76f + Vector3.up * (.57f + rise);
                    speed *= .85f;
                    break;
                case Element.Ice: // Two fans of broad, splitting shards.
                    float split = (i % 2 == 0 ? 1f : -1f) * (.65f + fan * .65f);
                    heading = direction * .56f + side * split + Vector3.up * (rise * 1.34f - .22f);
                    size *= 1.18f;
                    break;
                case Element.Lightning: // A quick central spike and two narrow forks.
                    int fork = i % 3 - 1;
                    heading = direction * .74f + side * (fork + spread * .17f)
                        + Vector3.up * ((fork == 0 ? 1f : .1f) + rise * .32f);
                    speed *= 1.4f;
                    life *= .55f;
                    size *= .78f;
                    break;
                case Element.Wind: // A low, sweeping arc.
                    heading = direction * .68f + side * spread * 1.65f + Vector3.up * (.05f + fan * .32f);
                    size *= .76f;
                    break;
                default:
                    heading = direction * .72f + side * spread + Vector3.up * (rise * 1.22f - .12f);
                    break;
            }

            // White-hot fragments die out first, leaving the element colour visible.
            bool hot = i % 3 == 0;
            var chip = new ParticleSystem.EmitParams {
                position = point, velocity = heading.normalized * (speed * scale),
                startSize = size * scale, startLifetime = hot ? life * .60f : life,
                startColor = hot ? hotCore : tint
            };
            sparks.Emit(chip, 1);
        }

        float length = (accent ? 1.6f : .96f) * scale;
        var blade = new ParticleSystem.EmitParams {
            position = point, velocity = Vector3.zero, startLifetime = accent ? .085f : .06f,
            startSize3D = new Vector3(length, .21f * scale, 1f),
            rotation = GlintAngle(point, direction, phase), startColor = Color.white
        };
        flash.Emit(blade, 1);
        blade.rotation += 83f;
        blade.startSize3D *= .65f;
        blade.startLifetime = accent ? .14f : .10f;
        blade.startColor = tint;
        flash.Emit(blade, 1);
    }

    void OnDestroy()
    {
        if (current == this) current = null;
        if (material) Destroy(material);
        if (shape) Destroy(shape);
    }
}
