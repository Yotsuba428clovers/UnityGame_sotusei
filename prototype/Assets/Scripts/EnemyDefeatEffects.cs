using UnityEngine;
using UnityEngine.Rendering;

// A per-battle set of world-space emitters. Reuse Epic Toon FX artwork, not
// whole prefabs (which can bring legacy shaders, lights and nested emitters).
internal sealed class EnemyDefeatEffects : MonoBehaviour
{
    const int DeathsPerFrame = 24;
    const int AccentsPerFrame = 6;
    ParticleSystem seal, fragments, dust, droplets;
    Camera battleCamera;
    int effectFrame = -1, totalThisFrame, accentThisFrame, sequence;
    Material sealInk, fragmentInk, dustInk, dropletInk;
    static readonly int Tint = Shader.PropertyToID("_Color");
    Mesh focalMesh;
    MeshRenderer focalRenderer;
    MaterialPropertyBlock focalTint;
    float pendingScore = float.PositiveInfinity, nextCrescendo, focalAge, focalScale, focalRoll;
    Vector3 pendingPosition;
    Color pendingColor, focalColor;
    float pendingScale;
    Vector2 focalAspect;
    Enemy.AttackStyle pendingStyle;

    internal int Played { get; private set; }
    internal int Accented { get; private set; }
    internal int Suppressed { get; private set; }

    internal static EnemyDefeatEffects Create(CombatPresentation host, BattleVfxAudioCatalog catalog)
    {
        if (!catalog || !catalog.defeatSparkle || !catalog.defeatFragment || !catalog.defeatDust || !catalog.defeatDroplet)
            return null;

        var root = new GameObject("Enemy defeat FX");
        root.transform.SetParent(host.transform, false);
        var fx = root.AddComponent<EnemyDefeatEffects>();
        fx.battleCamera = Camera.main;
        fx.seal = fx.Emitter(host.effectMaterial, catalog.defeatSparkle, "KO seal", 56, 0f, false, false, out fx.sealInk);
        fx.fragments = fx.Emitter(host.effectMaterial, catalog.defeatFragment, "KO fragments", 120, .17f, false, false, out fx.fragmentInk);
        fx.dust = fx.Emitter(host.effectMaterial, catalog.defeatDust, "KO dust", 40, 0f, true, false, out fx.dustInk);
        fx.droplets = fx.Emitter(host.effectMaterial, catalog.defeatDroplet, "KO droplets", 92, .38f, false, true, out fx.dropletInk);
        fx.BuildCrescendo(host.effectMaterial);
        EnemyCutInVisibility.Track(root);
        return fx;
    }

    void BuildCrescendo(Material ink)
    {
        var child = new GameObject("KO focal burst");
        child.transform.SetParent(transform, false);
        focalRenderer = child.AddComponent<MeshRenderer>();
        focalRenderer.sharedMaterial = ink;
        focalRenderer.shadowCastingMode = ShadowCastingMode.Off;
        focalRenderer.receiveShadows = false;
        focalRenderer.enabled = false;
        focalTint = new MaterialPropertyBlock();

        // Seven asymmetric, tapered rays. The bright middle and short cutouts
        // leave the enemy and its surroundings visible instead of laying down a disk.
        var lengths = new[] { .79f, .43f, .57f, .33f, .69f, .39f, .49f };
        var vertices = new Vector3[lengths.Length * 5];
        var colors = new Color[vertices.Length];
        var indices = new int[lengths.Length * 12];
        for (int i = 0; i < lengths.Length; i++)
        {
            float angle = i * .8976f + (i % 2 == 0 ? .07f : -.13f);
            var along = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle));
            var across = new Vector3(-along.y, along.x);
            float width = i % 3 == 0 ? .080f : .044f;
            int v = i * 5;
            vertices[v] = along * .105f;
            vertices[v + 1] = along * .29f + across * width;
            vertices[v + 2] = along * lengths[i];
            vertices[v + 3] = along * .24f - across * width * .72f;
            vertices[v + 4] = along * .33f;
            colors[v] = Color.white;
            colors[v + 1] = new Color(1f, 1f, 1f, .53f);
            colors[v + 2] = new Color(1f, 1f, 1f, .27f);
            colors[v + 3] = new Color(1f, 1f, 1f, .58f);
            colors[v + 4] = Color.white;
            int t = i * 12;
            indices[t] = v; indices[t + 1] = v + 1; indices[t + 2] = v + 4;
            indices[t + 3] = v + 1; indices[t + 4] = v + 2; indices[t + 5] = v + 4;
            indices[t + 6] = v; indices[t + 7] = v + 4; indices[t + 8] = v + 3;
            indices[t + 9] = v + 4; indices[t + 10] = v + 2; indices[t + 11] = v + 3;
        }
        focalMesh = new Mesh {
            name = "Knockout ink rays", vertices = vertices, colors = colors, triangles = indices
        };
        focalMesh.RecalculateBounds();
        focalMesh.UploadMeshData(true);
        child.AddComponent<MeshFilter>().sharedMesh = focalMesh;
    }

    void QueueCrescendo(Vector3 center, Vector3 pop, Color tint, float scale, Enemy.AttackStyle style)
    {
        if (!battleCamera || Time.unscaledTime < nextCrescendo) return;
        Vector3 uv = battleCamera.WorldToViewportPoint(center);
        if (uv.z <= battleCamera.nearClipPlane || uv.x < .075f || uv.x > .925f ||
            uv.y < .10f || uv.y > .88f) return;

        float score = uv.z + Mathf.Abs(uv.x - .50f) * 4f + Mathf.Abs(uv.y - .47f) * 3f;
        if (pendingScore <= score) return;
        pendingScore = score;
        pendingPosition = pop;
        pendingColor = tint;
        pendingScale = scale;
        pendingStyle = style;
    }

    void LateUpdate()
    {
        if (pendingScore < float.PositiveInfinity)
        {
            pendingScore = float.PositiveInfinity;
            nextCrescendo = Time.unscaledTime + .145f;
            focalAge = 0f;
            focalScale = pendingScale;
            focalColor = Color.Lerp(pendingColor, Color.white, .27f);
            // Slime splashes spread horizontally; wolf reads as a raking strike.
            focalAspect = pendingStyle == Enemy.AttackStyle.SlimeTackle ? new Vector2(1.17f, .73f) :
                pendingStyle == Enemy.AttackStyle.WolfLunge ? new Vector2(1.06f, .87f) : new Vector2(.92f, 1.10f);
            focalRoll = pendingStyle == Enemy.AttackStyle.WolfLunge ? -25f : 9f;
            focalRenderer.transform.position = pendingPosition;
            focalRenderer.enabled = true;
            Emit(seal, pendingPosition, Vector3.up * .28f, Color.Lerp(pendingColor, Color.white, .52f),
                .99f * focalScale, .18f);
        }
        else if (focalRenderer.enabled)
        {
            focalAge += Time.deltaTime;
        }

        if (!focalRenderer.enabled || !battleCamera) return;
        float t = Mathf.Clamp01(focalAge / .21f);
        if (t >= 1f) { focalRenderer.enabled = false; return; }
        float size = focalScale * Mathf.Lerp(.90f, 1.63f, 1f - (1f - t) * (1f - t));
        focalRenderer.transform.localScale = new Vector3(size * focalAspect.x, size * focalAspect.y, 1f);
        focalRenderer.transform.rotation = battleCamera.transform.rotation * Quaternion.Euler(0f, 0f, focalRoll);
        Color color = focalColor;
        color.a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.14f, 1f, t));
        focalTint.SetColor(Tint, color);
        focalRenderer.SetPropertyBlock(focalTint);
    }

    ParticleSystem Emitter(Material basis, Texture texture, string label, int capacity, float gravity, bool isDust,
        bool stretch, out Material ink)
    {
        ink = new Material(basis) { name = label, mainTexture = texture };
        var child = new GameObject(label);
        child.transform.SetParent(transform, false);
        var ps = child.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.maxParticles = capacity;
        main.gravityModifier = gravity;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = isDust
            ? new ParticleSystem.MinMaxCurve(1.55f, AnimationCurve.EaseInOut(0f, .4f, 1f, 1f))
            : new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(.40f, .86f), new Keyframe(1f, .14f)));

        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(isDust ? .60f : 1f, 0f), new GradientAlphaKey(1f, .18f),
                new GradientAlphaKey(0f, 1f) });
        fade.color = new ParticleSystem.MinMaxGradient(gradient);

        if (isDust)
        {
            var atlas = ps.textureSheetAnimation;
            atlas.enabled = true;
            atlas.numTilesX = atlas.numTilesY = 2;
            atlas.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            atlas.startFrame = new ParticleSystem.MinMaxCurve(0f, .999f);
        }
        else if (!stretch && gravity > 0f)
        {
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
        }

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = ink;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        if (stretch)
        {
            renderer.velocityScale = .025f;
            renderer.lengthScale = 1.23f;
        }
        ps.Play();
        return ps;
    }

    internal void Play(Vector3 feet, Vector3 ground, Vector3 lastHit, Vector3 towardViewer, float radius,
        Enemy.AttackStyle style, Element element)
    {
        if (effectFrame != Time.frameCount)
        {
            effectFrame = Time.frameCount;
            totalThisFrame = accentThisFrame = 0;
        }
        if (totalThisFrame++ >= DeathsPerFrame)
        {
            Suppressed++;
            return;
        }

        bool slime = style == Enemy.AttackStyle.SlimeTackle;
        bool wolf = style == Enemy.AttackStyle.WolfLunge;
        Color family = slime ? new Color(.39f, .86f, 1f) :
            wolf ? new Color(.70f, .90f, 1f) : new Color(1f, .76f, .42f);
        Color tint = Color.Lerp(family, ElementUtil.GetColor(element), .21f);
        float scale = Mathf.Clamp(radius / .45f, .76f, 1.38f);
        float h = slime ? .56f : wolf ? .77f : 1.08f;
        bool accent = accentThisFrame < AccentsPerFrame;
        if (accent) { accentThisFrame++; Accented++; }
        Played++;

        // Place the brief knockout mark in front of the silhouette. No camera
        // response or full-screen layer; warnings remain separate and visible.
        Vector3 center = feet + Vector3.up * (h * scale);
        if (!battleCamera) battleCamera = Camera.main;
        if (battleCamera)
            towardViewer = (battleCamera.transform.position - center).normalized;
        Vector3 pop = center + towardViewer * (radius + .08f);
        Vector3 drift = Vector3.ProjectOnPlane(lastHit, Vector3.up).normalized;
        float phase = Mathf.Repeat(++sequence * .618034f, 1f) * Mathf.PI * 2f;

        QueueCrescendo(center, pop, tint, scale, style);
        Emit(seal, pop, Vector3.up * .55f, Color.Lerp(tint, Color.white, .68f),
            (accent ? .93f : .52f) * scale, accent ? .19f : .145f);
        int count = accent ? (slime ? 7 : 8) : 3;
        for (int i = 0; i < count; i++)
        {
            float jitter = Mathf.Repeat(i * .414214f + sequence * .381966f, 1f);
            float a = phase + i * 2.39996f;
            Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float spread = wolf ? 2.98f : slime ? 2.10f : 2.45f;
            float punch = accent && i < 3 ? 1.22f : 1f;
            Vector3 velocity = (radial * (spread + jitter * 1.1f) +
                Vector3.up * (1.15f + jitter * 1.95f) + drift * (wolf ? 1.65f : .73f)) * (scale * punch);
            if ((i & 1) == 0)
                Emit(slime ? droplets : fragments, pop + radial * (.13f * scale), velocity,
                    Color.Lerp(tint, Color.white, .19f), (.115f + jitter * .115f) * scale * punch, .31f + jitter * .19f);
            else
                Emit(slime ? droplets : fragments, center + radial * (.21f * scale), velocity * .76f,
                    tint, (.11f + jitter * .09f) * scale * punch, .29f + jitter * .16f);
        }
        // Dust stays on the floor and only accompanies the first few kills in
        // a burst; it never makes a shoulder-high cloud over the next attack.
        if (!accent || slime) return;
        var mist = new Color(.58f, .62f, .65f, wolf ? .26f : .20f);
        for (int i = 0; i < 2; i++)
        {
            float a = phase + i * 2.64f;
            Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Emit(dust, ground + Vector3.up * .14f + radial * (.25f * scale),
                radial * (1.1f * scale) + drift * .53f + Vector3.up * .20f, mist,
                (.58f + i * .16f) * scale, .40f + i * .08f);
        }
    }

    static void Emit(ParticleSystem ps, Vector3 position, Vector3 velocity, Color color, float size, float life)
    {
        ps.Emit(new ParticleSystem.EmitParams
        {
            position = position, velocity = velocity, startColor = color, startSize = size, startLifetime = life
        }, 1);
    }

    void OnDestroy()
    {
        if (focalMesh) Destroy(focalMesh);
        if (sealInk) Destroy(sealInk);
        if (fragmentInk) Destroy(fragmentInk);
        if (dustInk) Destroy(dustInk);
        if (dropletInk) Destroy(dropletInk);
    }
}
