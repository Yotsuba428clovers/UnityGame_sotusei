using UnityEngine;

// Existing catalog particles for combat; runtime particles only for small, soft accents.
public static class CustomCombatVfx
{
    static Texture2D softGlowTex;
    static Texture2D softMistTex;
    static Material softGlowMat;
    static Material softMistMat;
    static Material additiveFallbackMat;

    // 柔らかな円形グローテクスチャ（角張った四角パーティクルを完全に排除）
    public static Texture2D GetSoftGlowTexture()
    {
        if (softGlowTex != null) return softGlowTex;
        const int sz = 64;
        softGlowTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "AAA_SoftGlowTex" };
        var cols = new Color32[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float u = (x + .5f) / sz * 2f - 1f;
                float v = (y + .5f) / sz * 2f - 1f;
                float d = Mathf.Sqrt(u * u + v * v);
                float core = Mathf.Pow(Mathf.Clamp01(1f - d), 2.4f);
                float halo = Mathf.Pow(Mathf.Clamp01(1f - d), 1.25f) * .45f;
                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(core + halo) * 255f), 0, 255);
                cols[y * sz + x] = new Color32(255, 255, 255, a);
            }
        }
        softGlowTex.SetPixels32(cols);
        softGlowTex.Apply();
        return softGlowTex;
    }

    // 柔らかな雲・霧パーティクルテクスチャ（氷霧弾・風霧の多層半透明用）
    public static Texture2D GetSoftMistTexture()
    {
        if (softMistTex != null) return softMistTex;
        const int sz = 64;
        softMistTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "AAA_SoftMistTex" };
        var cols = new Color32[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float u = (x + .5f) / sz * 2f - 1f;
                float v = (y + .5f) / sz * 2f - 1f;
                float d = Mathf.Sqrt(u * u + v * v);
                float radial = Mathf.Pow(Mathf.Clamp01(1f - d), 1.6f);
                float puff = Mathf.PerlinNoise((x / (float)sz) * 3.4f + 1.7f, (y / (float)sz) * 3.4f + 2.3f);
                float wisp = Mathf.PerlinNoise((x / (float)sz) * 7.2f + 5.1f, (y / (float)sz) * 7.2f + 0.9f);
                float a = Mathf.Clamp01(radial * (.48f + puff * .42f + wisp * .22f));
                cols[y * sz + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        softMistTex.SetPixels32(cols);
        softMistTex.Apply();
        return softMistTex;
    }

    public static Material GetSoftGlowMaterial()
    {
        if (softGlowMat != null) return softGlowMat;
        Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (s == null) s = Shader.Find("Sprites/Default");
        softGlowMat = new Material(s) { name = "AAA_SoftGlowParticleMat" };
        SetupParticleMaterial(softGlowMat, GetSoftGlowTexture(), true);
        return softGlowMat;
    }

    public static Material GetSoftMistMaterial()
    {
        if (softMistMat != null) return softMistMat;
        Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (s == null) s = Shader.Find("Sprites/Default");
        softMistMat = new Material(s) { name = "AAA_SoftMistParticleMat" };
        SetupParticleMaterial(softMistMat, GetSoftMistTexture(), false);
        return softMistMat;
    }

    static void SetupParticleMaterial(Material mat, Texture2D tex, bool additive)
    {
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        mat.renderQueue = 3000;
    }

    internal static GameObject Pick(GameObject[] choices, Element element)
    {
        int index = (int)element;
        return choices != null && (uint)index < (uint)choices.Length ? choices[index] : null;
    }

    public static void PlayElementChange(Vector3 position, Vector3 forward, Element element)
    {
        var catalog = BattleVfxAudioCatalog.Load();
        var swirl = catalog ? Pick(catalog.elementShiftWhirlwind, element) : null;
        if (swirl)
        {
            Quaternion rotation = forward.sqrMagnitude > .001f ? Quaternion.LookRotation(forward) : Quaternion.identity;
            Fx.PlayTinted(swirl, position + Vector3.up * .66f, rotation * Quaternion.Euler(90f, 0f, 0f),
                          .43f, ElementUtil.GetColor(element), .62f, .42f);
        }
        else SpawnLingeringSparks(position + Vector3.up * .75f, Vector3.up, ElementUtil.GetColor(element),
                                  11, .54f, .26f, .45f, .14f);
    }

    public static void SpawnCrescentWave(Vector3 origin, Vector3 forward, Color tint, float radius = 2.3f, float rollDeg = 10f, float travel = 1.9f, float duration = .28f)
    {
        var catalog = BattleVfxAudioCatalog.Load();
        if (!catalog || !catalog.lightSlash) return;
        Vector3 dir = forward.sqrMagnitude > .001f ? forward.normalized : Vector3.forward;
        Quaternion rot = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, rollDeg);
        Fx.PlayTinted(catalog.lightSlash, origin + Vector3.up * 1.05f + dir * (travel * .36f),
                      rot, radius * .25f, tint, .8f, duration);
    }

    public static void SpawnCharacterAfterimage(Transform characterRoot, Color tint, float duration = .68f)
    {
        if (!characterRoot) return;
        SpawnLingeringSparks(characterRoot.position + Vector3.up * .92f,
            -characterRoot.forward, tint, 14, .46f, duration * .48f, duration, .18f);
    }

    public static void SpawnLingeringSparks(Vector3 pos, Vector3 driftDir, Color tint, int count, float radius, float minLife, float maxLife, float size)
    {
        var go = new GameObject("AAA Lingering Sparks");
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        EnemyCutInVisibility.Track(go);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = .2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.8f, 2.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * .55f, size * 1.35f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(tint, Color.white, .55f), tint);
        main.gravityModifier = -.16f; // ふわりと上昇する魔法粒子
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = Mathf.Max(.2f, radius);

        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        Vector3 drift = driftDir.normalized * .8f;
        velocity.x = drift.x;
        velocity.y = drift.y;
        velocity.z = drift.z;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = .55f;
        noise.frequency = 1.4f;
        noise.scrollSpeed = .6f;

        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.dampen = .12f;
        limit.limit = .9f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(tint, .28f), new GradientColorKey(tint, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.90f, .14f), new GradientAlphaKey(.65f, .62f), new GradientAlphaKey(0f, 1f) });
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, .7f, 1f, .05f));

        var pr = ps.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.sharedMaterial = GetSoftGlowMaterial();
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
    }

    // 6. 魔剣の剣先に追従する滑らかなエネルギーリボン軌跡
    public static SwordRibbonTrail AttachSwordTrail(Renderer[] swordRenderers)
    {
        if (swordRenderers == null || swordRenderers.Length == 0 || swordRenderers[0] == null) return null;
        var target = swordRenderers[0].transform;
        var existing = target.GetComponentInChildren<SwordRibbonTrail>();
        if (existing != null) return existing;

        var go = new GameObject("AAA Sword Ribbon Trail");
        go.transform.SetParent(target, false);
        var trail = go.AddComponent<SwordRibbonTrail>();
        trail.Initialize(target, GetAdditiveFallback());
        return trail;
    }

    static Material GetAdditiveFallback()
    {
        if (additiveFallbackMat != null) return additiveFallbackMat;
        Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (s == null) s = Shader.Find("Sprites/Default");
        additiveFallbackMat = new Material(s) { name = "AAA_RibbonMat" };
        SetupParticleMaterial(additiveFallbackMat, GetSoftGlowTexture(), true);
        return additiveFallbackMat;
    }
    // =========================================================================
    static Vector3 GroundSnap(Vector3 pos, float yOffset = 0f)
    {
        if (ArenaGeometry.SampleMeadowFloor(pos, out var floor))
            pos.y = floor.point.y + yOffset;
        else
            pos.y += yOffset;
        return pos;
    }

    // Legacy reaction entry points now emit a single compact stock contact effect.
    // Cap crowd chains independently of damage, status application and per-hit audio.
    static int burstFrame = -1;
    static int bursts;

    static void ReactionBurst(Vector3 pos, Element element, float scale, float lifetime, Color? tint = null)
    {
        if (burstFrame != Time.frameCount)
        {
            burstFrame = Time.frameCount;
            bursts = 0;
        }
        if (bursts >= 3) return;
        bursts++;

        var catalog = BattleVfxAudioCatalog.Load();
        var puff = catalog ? Pick(catalog.cfxrElementHitAir, element) : null;
        Vector3 center = GroundSnap(pos, .86f);
        if (puff)
        {
            var view = Camera.main;
            Quaternion rot = view ? view.transform.rotation : Quaternion.identity;
            float size = Mathf.Clamp(scale * .42f, .25f, .64f);
            float life = Mathf.Min(.56f, lifetime);
            if (tint.HasValue) Fx.PlayTinted(puff, center, rot, size, tint.Value, .65f, life);
            else Fx.Play(puff, center, rot, size, life);
        }
        else SpawnLingeringSparks(center, Vector3.up, tint ?? ElementUtil.GetColor(element),
                                  9, .32f, .22f, .44f, .13f);
    }

    public static void SpawnFirePillar(Vector3 worldPos, float scale = 1f, float duration = .82f)
    {
        ReactionBurst(worldPos, Element.Fire, scale, duration);
    }

    public static void SpawnIceSpire(Vector3 worldPos, float scale = 1f, float duration = .92f, bool shatterOnEnd = true)
    {
        ReactionBurst(worldPos, Element.Ice, scale, duration);
    }

    public static void SpawnThunderLance(Vector3 targetPos, float scale = 1f, float duration = .70f, float tiltDeg = 14f, Color? tintOverride = null)
    {
        ReactionBurst(targetPos, Element.Lightning, scale, duration, tintOverride ?? ElementUtil.GetColor(Element.Lightning));
    }

    public static void SpawnWindCyclone(Vector3 worldPos, float scale = 1f, float duration = .90f, int tiers = 2, Color? tintOverride = null)
    {
        ReactionBurst(worldPos, Element.Wind, scale, duration, tintOverride);
    }

    public static void SpawnShatterShards(Vector3 center, Color tint, int count = 12, float spread = 4.5f)
    {
        SpawnLingeringSparks(center + Vector3.up * .35f, Vector3.up, tint,
                              Mathf.Min(count, 16), spread * .14f, .26f, .49f, .16f);
    }

    public static void SpawnShockwaveDome(Vector3 center, Color tint, float maxRadius = 4.6f, float duration = .48f)
    {
        CombatPulse.Create(center + Vector3.up * .16f, tint, maxRadius, duration);
    }

    public static void SpawnArcaneSigil(Vector3 center, Color color, float scale = 1f, float duration = .76f,
        bool vertical = false, Vector3 forward = default, float spinDegPerSec = 170f)
    {
        Vector3 contact = vertical ? center : GroundSnap(center, .32f);
        SpawnLingeringSparks(contact, vertical ? forward : Vector3.up, color,
                              12, scale * .47f, duration * .35f, duration * .72f, .16f);
    }

    public static TripoIcePrison AttachIcePrison(Transform enemyTransform, float scale = .88f)
    {
        if (!enemyTransform) return null;
        var go = new GameObject("Frost motes");
        go.transform.SetParent(enemyTransform, false);
        var prison = go.AddComponent<TripoIcePrison>();
        prison.Init(scale);
        EnemyCutInVisibility.Track(go);
        return prison;
    }
}

// EnemyStatusVisual owns the lifetime. Keep the actor and its warning footprint visible.
public sealed class TripoIcePrison : MonoBehaviour
{
    ParticleSystem mist;
    public void Init(float scale)
    {
        transform.localPosition = Vector3.up * (.48f * scale);
        mist = gameObject.AddComponent<ParticleSystem>();
        mist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = mist.main;
        main.loop = true;
        main.maxParticles = 16;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.38f, .76f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.08f, .38f);
        main.startSize = new ParticleSystem.MinMaxCurve(.10f * scale, .22f * scale);
        main.gravityModifier = -.18f;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(.3f, .85f, 1f), Color.white);
        var emission = mist.emission;
        emission.rateOverTime = 15f;
        var shape = mist.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .60f * scale;
        shape.radiusThickness = .20f;
        var size = mist.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        var pr = mist.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = CustomCombatVfx.GetSoftGlowMaterial();
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mist.Play();
    }

    public void ShatterAndDestroy()
    {
        if (mist)
        {
            var main = mist.main;
            main.loop = false;
            main.stopAction = ParticleSystemStopAction.Destroy;
            mist.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        Destroy(gameObject, .85f);
    }
}

public sealed class SwordRibbonTrail : MonoBehaviour
{
    TrailRenderer tipTrail, midTrail;

    public void Initialize(Transform sword, Material mat)
    {
        tipTrail = CreateRibbon("Tip Ribbon", sword, mat, Vector3.forward * .52f, .34f, .24f);
        midTrail = CreateRibbon("Core Ribbon", sword, mat, Vector3.forward * .34f, .16f, .16f);
    }

    static TrailRenderer CreateRibbon(string name, Transform parent, Material mat, Vector3 localPos, float width, float time)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var tr = go.AddComponent<TrailRenderer>();
        tr.sharedMaterial = mat;
        tr.time = time;
        tr.minVertexDistance = .04f;
        tr.startWidth = width;
        tr.endWidth = 0f;
        tr.numCornerVertices = 4;
        tr.emitting = false;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return tr;
    }

    public void SetState(bool active, Color color, bool heavy)
    {
        if (tipTrail == null) return;
        tipTrail.emitting = active;
        midTrail.emitting = active;
        tipTrail.startWidth = heavy ? .42f : .24f;
        tipTrail.time = heavy ? .26f : .18f;
        Color outer = new Color(color.r, color.g, color.b, heavy ? .85f : .58f);
        Color inner = new Color(Mathf.Lerp(color.r, 1f, .7f), Mathf.Lerp(color.g, 1f, .7f), Mathf.Lerp(color.b, 1f, .7f), heavy ? .92f : .72f);
        tipTrail.startColor = outer;
        tipTrail.endColor = new Color(color.r, color.g, color.b, 0f);
        midTrail.startColor = inner;
        midTrail.endColor = new Color(1f, 1f, 1f, 0f);
    }
}
