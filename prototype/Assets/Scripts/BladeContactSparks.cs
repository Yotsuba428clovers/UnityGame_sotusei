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
        renderer.sortingOrder = 0; // warning outline/charge are reserved at 1/2
        renderer.velocityScale = .032f;
        renderer.lengthScale = 1.48f;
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
        Color shade = Color.Lerp(tint * .44f, new Color(.04f, .04f, .18f), .12f);
        int count = accent ? 9 : 4;
        for (int i = 0; i < count; i++)
        {
            float fan = Mathf.Repeat(phase + i * .618034f, 1f);
            float rise = Mathf.Repeat(phase + i * .414214f, 1f);
            float spread = fan * 2f - 1f;
            float speed = (accent ? 9.2f : 6.4f) + fan * 6.4f;
            float size = .068f + rise * .068f;
            float life = .105f + rise * .125f;
            // A small number of long and short chips, with clear air between.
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
                    size *= 1.15f;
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
            bool hot = i % 4 == 0;
            var chip = new ParticleSystem.EmitParams {
                position = point, velocity = heading.normalized * (speed * scale),
                startSize = size * scale, startLifetime = hot ? life * .60f : life,
                startColor = hot ? hotCore : i % 3 == 1 ? Color.Lerp(tint, shade, .80f) : tint
            };
            sparks.Emit(chip, 1);
        }

        float length = (accent ? 2.04f : 1.02f) * scale;
        var blade = new ParticleSystem.EmitParams {
            position = point, velocity = Vector3.zero, startLifetime = accent ? .105f : .067f,
            startSize3D = new Vector3(length, (accent ? .24f : .14f) * scale, 1f),
            rotation = GlintAngle(point, direction, phase), startColor = Color.white
        };
        flash.Emit(blade, 1);
        blade.rotation += 83f;
        blade.startSize3D *= .65f;
        blade.startLifetime = accent ? .14f : .10f;
        blade.startColor = tint;
        flash.Emit(blade, 1);

        // Only the first confirmed heavy/finisher or killing contact gets
        // one travelling, off-axis star. Reuse the existing 48-particle pool:
        // no extra emitter, camera flash, prefab, light, or new time scale.
        if (!accent) return;
        float sign = phase < .5f ? 1f : -1f;
        Vector3 drift = side * sign + Vector3.up * (element == Element.Wind ? .31f :
            element == Element.Fire ? 1.27f : .72f);
        blade.position = point + drift * (.32f * scale);
        blade.velocity = drift * (4.7f * scale);
        blade.startSize3D = new Vector3(.44f * scale, .068f * scale, 1f);
        blade.startLifetime = element == Element.Lightning ? .13f : .20f;
        blade.rotation = 12f * sign;
        blade.startColor = hotCore;
        flash.Emit(blade, 1);
        blade.rotation += 90f;
        blade.startSize3D *= .78f;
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
