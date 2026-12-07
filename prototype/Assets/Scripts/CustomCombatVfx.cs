using System.Collections.Generic;
using UnityEngine;

// AAA タイトル級の独自プロシージャル VFX 群（URP 専用シェーダー＋柔らかパーティクル＋BakeMesh キャラ残像）
// ・半透明（フレネル透過＋エッジソフト＋ノイズ溶解）
// ・多層パーティクル（ソフトグロー・霧クラウド・高速スパークの長い余韻）
// ・滞在時間の緩急（斬撃は短くキレ良く溶解、粒子と霧は 0.7〜1.6 秒の美しい余韻でフェードアウト）
public static class CustomCombatVfx
{
    static Shader energyShader;
    static Shader holoShader;
    static Texture2D softGlowTex;
    static Texture2D softMistTex;
    static Material softGlowMat;
    static Material softMistMat;
    static Material additiveFallbackMat;
    static Mesh crescentMesh;
    static Mesh diamondShardMesh;
    static Mesh domeMesh;

    public static Shader GetEnergyShader()
    {
        if (energyShader == null) energyShader = Shader.Find("Custom/AAA_EnergySlash");
        if (energyShader == null) energyShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (energyShader == null) energyShader = Shader.Find("Sprites/Default");
        return energyShader;
    }

    public static Shader GetHoloShader()
    {
        if (holoShader == null) holoShader = Shader.Find("Custom/AAA_HoloAfterimage");
        if (holoShader == null) holoShader = GetEnergyShader();
        return holoShader;
    }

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

    public static Material CreateEnergyMaterial(Color edgeColor, Color coreColor, float glow = 2.0f, float alpha = 0.85f,
        float fresnel = 0f, Vector2? noiseScale = null, Vector2? scroll = null, bool additive = true)
    {
        var mat = new Material(GetEnergyShader()) { name = "AAA_EnergyInst" };
        Vector2 ns = noiseScale ?? new Vector2(4.2f, 2.4f);
        Vector2 sc = scroll ?? new Vector2(1.8f, 0.9f);
        if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", coreColor);
        if (mat.HasProperty("_EdgeColor")) mat.SetColor("_EdgeColor", edgeColor);
        if (mat.HasProperty("_Glow")) mat.SetFloat("_Glow", glow);
        if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
        if (mat.HasProperty("_Dissolve")) mat.SetFloat("_Dissolve", 0f);
        if (mat.HasProperty("_NoiseScale")) mat.SetVector("_NoiseScale", new Vector4(ns.x, ns.y, 0f, 0f));
        if (mat.HasProperty("_ScrollSpeed")) mat.SetVector("_ScrollSpeed", new Vector4(sc.x, sc.y, 0f, 0f));
        if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", fresnel);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", edgeColor);
        return mat;
    }

    public static Material CreateHoloMaterial(Color tint, float glow = 2.2f, float alpha = 0.82f)
    {
        var mat = new Material(GetHoloShader()) { name = "AAA_HoloInst" };
        Color rim = Color.Lerp(tint, Color.white, 0.38f);
        Color core = new Color(tint.r * 0.42f, tint.g * 0.42f, tint.b * 0.42f, 1f);
        if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", rim);
        if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", core);
        if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", 2.3f);
        if (mat.HasProperty("_Glow")) mat.SetFloat("_Glow", glow);
        if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
        if (mat.HasProperty("_Dissolve")) mat.SetFloat("_Dissolve", 0f);
        return mat;
    }

    // 1. AAA 流動ノイズ溶解・三日月斬撃波＋空間に残る属性スパーク粒子（余韻 0.7〜1.0s）
    public static void SpawnCrescentWave(Vector3 origin, Vector3 forward, Color tint, float radius = 2.3f, float rollDeg = 10f, float travel = 1.9f, float duration = .28f)
    {
        if (crescentMesh == null) crescentMesh = BuildCrescentMesh();
        Vector3 dir = forward.sqrMagnitude > .001f ? forward.normalized : Vector3.forward;
        Quaternion rot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, rollDeg);
        Vector3 startPos = origin + Vector3.up * 1.05f + dir * .45f;

        var go = new GameObject("AAA Crescent Wave");
        go.transform.SetPositionAndRotation(startPos, rot);
        go.AddComponent<MeshFilter>().sharedMesh = crescentMesh;
        var mr = go.AddComponent<MeshRenderer>();
        var mat = CreateEnergyMaterial(tint, Color.Lerp(tint, Color.white, .75f), 2.1f, .86f, 0f,
            new Vector2(5.5f, 2.2f), new Vector2(3.6f, 1.4f), true);
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        go.AddComponent<CrescentWaveRunner>().Init(mat, tint, dir, radius, travel, duration);

        // 斬撃が通過した空間に漂う繊細な発光スパーク粒子（斬撃本体より長い 0.7〜1.0s の余韻）
        SpawnLingeringSparks(startPos + dir * (travel * .45f), dir, tint, 14, radius * .62f, .72f, 1.05f, .16f);
    }

    // 2. AAA ヒットインパクト（柔らかな光暈＋放射状に散って減速フェードするスパーク粒子）
    public static void SpawnAnimeImpactBurst(Vector3 position, Color tint, float scale = 1.15f)
    {
        var go = new GameObject("AAA Impact Sparks");
        go.transform.position = position;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = .2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.36f, .68f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.4f * scale, 7.6f * scale);
        main.startSize = new ParticleSystem.MinMaxCurve(.14f * scale, .34f * scale);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(tint, Color.white, .65f), tint);
        main.gravityModifier = .45f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)14) });
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .16f * scale;

        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.dampen = .18f;
        limit.limit = 1.2f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(tint, .35f), new GradientColorKey(tint, 1f) },
            new[] { new GradientAlphaKey(.95f, 0f), new GradientAlphaKey(.85f, .45f), new GradientAlphaKey(0f, 1f) });
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.1f));

        var pr = ps.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Stretch;
        pr.velocityScale = .09f;
        pr.lengthScale = 1.6f;
        pr.sharedMaterial = GetSoftGlowMaterial();
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();

        // 中心のソフトグロー閃光1粒（眩しすぎず上品に一瞬光って0.24sで溶ける）
        SpawnSoftCoreFlash(position, tint, scale * 1.35f, .24f);
    }

    // 3. AAA 結晶破片バースト（HDR発光クリスタル＋舞い散る光粉余韻 1.0〜1.4s）
    public static void SpawnShatterShards(Vector3 center, Color tint, int count = 12, float spread = 4.5f)
    {
        if (diamondShardMesh == null) diamondShardMesh = BuildDiamondShardMesh();
        var root = new GameObject("AAA Shatter Shards");
        root.transform.position = center + Vector3.up * 1.05f;

        var mat = CreateEnergyMaterial(tint, Color.Lerp(tint, Color.white, .7f), 2.3f, .92f, 1.5f,
            new Vector2(3f, 3f), new Vector2(1.2f, 1.2f), true);
        root.AddComponent<ShardBurstRunner>().Init(diamondShardMesh, mat, count, spread);

        SpawnLingeringSparks(center + Vector3.up * 1.0f, Vector3.up, tint, 18, spread * .42f, .85f, 1.35f, .22f);
    }

    // 4. AAA フレネル半透明・ノイズ溶解 衝撃波ドーム＋余韻光粒（正面が透けて敵が見える！）
    public static void SpawnShockwaveDome(Vector3 center, Color tint, float maxRadius = 4.6f, float duration = .48f)
    {
        if (domeMesh == null) domeMesh = BuildHemisphereMesh();
        var go = new GameObject("AAA Fresnel Shockwave Dome");
        go.transform.position = center + Vector3.up * .05f;
        go.AddComponent<MeshFilter>().sharedMesh = domeMesh;
        var mr = go.AddComponent<MeshRenderer>();
        var mat = CreateEnergyMaterial(tint, Color.Lerp(tint, Color.white, .65f), 2.0f, .62f, 2.5f,
            new Vector2(6.0f, 3.5f), new Vector2(1.4f, -2.2f), true);
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        go.AddComponent<ShockwaveDomeRunner>().Init(mat, maxRadius, duration);
        SpawnLingeringSparks(center + Vector3.up * .65f, Vector3.up, tint, 18, maxRadius * .45f, .80f, 1.25f, .20f);
    }

    // 5. AAA 本物の等身大キャラクター BakeMesh フレネル溶解残像（雷ULT・ジャスト回避・シフトスラッシュ用）
    public static void SpawnCharacterAfterimage(Transform characterRoot, Color tint, float duration = .68f)
    {
        if (characterRoot == null) return;
        var smrs = characterRoot.GetComponentsInChildren<SkinnedMeshRenderer>(false);
        if (smrs == null || smrs.Length == 0) return;

        var ghostRoot = new GameObject("AAA Character Holo Afterimage");
        ghostRoot.transform.position = characterRoot.position;
        ghostRoot.transform.rotation = characterRoot.rotation;

        var mat = CreateHoloMaterial(tint, 2.3f, .78f);
        var bakedMeshes = new List<Mesh>(smrs.Length);

        for (int i = 0; i < smrs.Length; i++)
        {
            var s = smrs[i];
            if (s == null || !s.enabled || !s.gameObject.activeInHierarchy) continue;
            var baked = new Mesh { name = "BakedAfterimage_" + s.name };
            s.BakeMesh(baked, true);
            bakedMeshes.Add(baked);

            var part = new GameObject(s.name + "_Ghost");
            part.transform.SetParent(ghostRoot.transform, false);
            part.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
            part.AddComponent<MeshFilter>().sharedMesh = baked;
            var mr = part.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        if (bakedMeshes.Count == 0)
        {
            Object.Destroy(mat);
            Object.Destroy(ghostRoot);
            return;
        }

        ghostRoot.AddComponent<HoloAfterimageRunner>().Init(mat, bakedMeshes, duration);
        // 残像の輪郭から立ち昇る繊細な属性スパーク粒子（余韻 0.7〜1.0s）
        SpawnLingeringSparks(characterRoot.position + Vector3.up * 1.0f, Vector3.up, tint, 16, .65f, .65f, 1.0f, .16f);
    }

    // 汎用：空間に漂って余韻を残す柔らかな発光パーティクル（滞在時間 0.65〜1.35s で自然にフェードアウト）
    public static void SpawnLingeringSparks(Vector3 pos, Vector3 driftDir, Color tint, int count, float radius, float minLife, float maxLife, float size)
    {
        var go = new GameObject("AAA Lingering Sparks");
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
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

    static void SpawnSoftCoreFlash(Vector3 pos, Color tint, float size, float life)
    {
        var go = new GameObject("AAA Soft Core Flash");
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = .1f;
        main.startLifetime = life;
        main.startSpeed = 0f;
        main.startSize = size;
        main.startColor = Color.Lerp(tint, Color.white, .55f);
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        emission.rateOverTime = 0f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(tint, .45f), new GradientColorKey(tint, 1f) },
            new[] { new GradientAlphaKey(.72f, 0f), new GradientAlphaKey(.35f, .45f), new GradientAlphaKey(0f, 1f) });
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, .45f, 1f, 1.35f));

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
    // 6. Tripo 3D立体VFXメッシュ群（URPフレネル発光シェーダー＋滑らかイージング駆動）
    // =========================================================================
    static Vector3 GroundSnap(Vector3 pos, float yOffset = 0f)
    {
        if (ArenaGeometry.SampleMeadowFloor(pos, out var floor))
            pos.y = floor.point.y + yOffset;
        else
            pos.y += yOffset;
        return pos;
    }

    // 6a. 炎：地面から螺旋状に噴き上がる紅蓮の3D火柱（原神・リリンク風）
    public static void SpawnFirePillar(Vector3 worldPos, float scale = 1f, float duration = .82f)
    {
        var cat = BattleVfxAudioCatalog.Load();
        if (cat == null || cat.tripoFirePillar == null) return;
        Vector3 ground = GroundSnap(worldPos, 0f);
        var go = Object.Instantiate(cat.tripoFirePillar, ground, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        go.name = "Tripo Fire Pillar VFX";
        EnemyCutInVisibility.Track(go);
        var runner = go.AddComponent<TripoVfxMeshRunner>();
        runner.ConfigureErupt(
            startScale: new Vector3(scale * .42f, scale * .06f, scale * .42f),
            peakScale: new Vector3(scale * 1.06f, scale * 1.18f, scale * 1.06f),
            endScale: new Vector3(scale * .82f, scale * 1.38f, scale * .82f),
            riseOffset: new Vector3(0f, .28f * scale, 0f),
            spinDegPerSec: 185f,
            duration: duration,
            baseAlpha: .94f,
            overrideColor: null,
            shatterOnEnd: false);
    }

    // 6b. 氷：鋭利な氷晶クラスターが突き上げる3Dフロストスパイク（原神・スタレ風）
    public static void SpawnIceSpire(Vector3 worldPos, float scale = 1f, float duration = .92f, bool shatterOnEnd = true)
    {
        var cat = BattleVfxAudioCatalog.Load();
        if (cat == null || cat.tripoIceSpire == null) return;
        Vector3 ground = GroundSnap(worldPos, -.04f);
        var go = Object.Instantiate(cat.tripoIceSpire, ground, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        go.name = "Tripo Ice Spire VFX";
        EnemyCutInVisibility.Track(go);
        var runner = go.AddComponent<TripoVfxMeshRunner>();
        runner.ConfigureErupt(
            startScale: new Vector3(scale * .35f, scale * .05f, scale * .35f),
            peakScale: new Vector3(scale * 1.02f, scale * 1.08f, scale * 1.02f),
            endScale: new Vector3(scale * .96f, scale * .88f, scale * .96f),
            riseOffset: Vector3.zero,
            spinDegPerSec: 14f,
            duration: duration,
            baseAlpha: .84f,
            overrideColor: null,
            shatterOnEnd: shatterOnEnd,
            shatterColor: ElementUtil.GetColor(Element.Ice));
    }

    // 6b-2. 氷結中の敵を包む3D氷晶監獄（EnemyStatusVisualから持続管理）
    public static TripoIcePrison AttachIcePrison(Transform enemyTransform, float scale = .88f)
    {
        var cat = BattleVfxAudioCatalog.Load();
        if (cat == null || cat.tripoIceSpire == null || enemyTransform == null) return null;
        var go = Object.Instantiate(cat.tripoIceSpire, enemyTransform, false);
        go.name = "Tripo Ice Prison";
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        EnemyCutInVisibility.Track(go);
        var prison = go.AddComponent<TripoIcePrison>();
        prison.Init(scale);
        return prison;
    }

    // 6c. 雷：天空から斜めに突き刺さる紫雷の裁き槍（原神・ZZZ風・純紫厳守）
    public static void SpawnThunderLance(Vector3 targetPos, float scale = 1f, float duration = .70f, float tiltDeg = 14f, Color? tintOverride = null)
    {
        var cat = BattleVfxAudioCatalog.Load();
        if (cat == null || cat.tripoThunderLance == null) return;
        Vector3 ground = GroundSnap(targetPos, -.08f);
        Quaternion rot = Quaternion.Euler(Random.Range(-tiltDeg, tiltDeg), Random.Range(0f, 360f), Random.Range(-tiltDeg, tiltDeg));
        Vector3 dropAxis = rot * Vector3.up;
        var go = Object.Instantiate(cat.tripoThunderLance, ground + dropAxis * (4.6f * scale), rot);
        go.name = "Tripo Thunder Lance VFX";
        EnemyCutInVisibility.Track(go);
        var runner = go.AddComponent<TripoVfxMeshRunner>();
        // X幅を1.45倍してどのカメラ角度からも堂々たる紫雷槍のシルエットを保つ
        Vector3 targetScale = new Vector3(scale * 1.45f, scale * 1.05f, scale * 1.15f);
        runner.ConfigureSlam(
            groundPos: ground,
            startOffset: dropAxis * (4.6f * scale),
            targetScale: targetScale,
            duration: duration,
            baseAlpha: .95f,
            overrideColor: tintOverride);
    }

    // 6d. 風：多層回転する翠風サイクロン渦（原神・万葉/ウェンティ風）
    public static void SpawnWindCyclone(Vector3 worldPos, float scale = 1f, float duration = .90f, int tiers = 2, Color? tintOverride = null)
    {
        var cat = BattleVfxAudioCatalog.Load();
        if (cat == null || cat.tripoWindCyclone == null) return;
        Vector3 ground = GroundSnap(worldPos, .24f);
        int count = Mathf.Clamp(tiers, 1, 3);
        for (int i = 0; i < count; i++)
        {
            float layerScale = scale * (.82f + i * .26f);
            float yStart = i * (.62f * scale);
            var go = Object.Instantiate(cat.tripoWindCyclone, ground + Vector3.up * yStart,
                Quaternion.Euler(i == 0 ? 0f : (i == 1 ? 7f : -7f), i * 115f + Random.Range(0f, 60f), 0f));
            go.name = "Tripo Wind Cyclone " + i;
            EnemyCutInVisibility.Track(go);
            var runner = go.AddComponent<TripoVfxMeshRunner>();
            runner.ConfigureErupt(
                startScale: new Vector3(layerScale * .28f, layerScale * .35f, layerScale * .28f),
                peakScale: new Vector3(layerScale * 1.05f, layerScale * 1.10f, layerScale * 1.05f),
                endScale: new Vector3(layerScale * 1.32f, layerScale * 1.45f, layerScale * 1.32f),
                riseOffset: new Vector3(0f, (.55f + i * .45f) * scale, 0f),
                spinDegPerSec: (i % 2 == 0 ? 390f : -310f),
                duration: duration,
                baseAlpha: .84f - i * .10f,
                overrideColor: tintOverride,
                shatterOnEnd: false);
        }
    }

    // 6e. 立体魔法陣リング（全属性色に動的ティント・シフト斬り/回避/ULT/反応/ブレイク用）
    public static void SpawnArcaneSigil(Vector3 center, Color color, float scale = 1f, float duration = .76f,
        bool vertical = false, Vector3 forward = default, float spinDegPerSec = 170f)
    {
        var cat = BattleVfxAudioCatalog.Load();
        if (cat == null || cat.tripoArcaneSigil == null) return;
        Quaternion rot;
        if (vertical)
        {
            Vector3 dir = forward.sqrMagnitude > .001f ? forward.normalized
                : (Camera.main != null ? -Camera.main.transform.forward : Vector3.forward);
            rot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
        }
        else
        {
            center = GroundSnap(center, .18f);
            rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        }

        var go = Object.Instantiate(cat.tripoArcaneSigil, center, rot);
        go.name = "Tripo Arcane Sigil VFX";
        EnemyCutInVisibility.Track(go);
        var runner = go.AddComponent<TripoVfxMeshRunner>();
        runner.ConfigureErupt(
            startScale: Vector3.one * (scale * .22f),
            peakScale: Vector3.one * (scale * 1.08f),
            endScale: Vector3.one * (scale * 1.28f),
            riseOffset: vertical ? Vector3.zero : new Vector3(0f, .24f * scale, 0f),
            spinDegPerSec: spinDegPerSec,
            duration: duration,
            baseAlpha: .90f,
            overrideColor: color,
            shatterOnEnd: false);
    }

    // 6f. 元素反応専用の2色共鳴3D魔法陣（起点属性の外輪 × 発動属性の逆回転内輪・リリンク/スタレ風）
    public static void SpawnDualReactionSigil(Vector3 center, Element opener, Element finisher, float scale = 1f)
    {
        Color cOpen = ElementUtil.GetColor(opener);
        Color cFin = ElementUtil.GetColor(finisher);
        SpawnArcaneSigil(center, cOpen, scale * 1.28f, .86f, false, default, 145f);
        SpawnArcaneSigil(center + Vector3.up * .35f, cFin, scale * .86f, .74f, false, default, -260f);
    }

    // 6g. 風領域の中央シンボルとして常駐回転する3D翠風サイクロン＆魔法陣（終了時フェード連動）
    public static GameObject AttachWindDomainCore(Transform parent, float radius)
    {
        var cat = BattleVfxAudioCatalog.Load();
        if (cat == null || parent == null) return null;
        var holder = new GameObject("Tripo Wind Domain Core");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = Vector3.zero;
        var ctrl = holder.AddComponent<TripoWindDomainCore>();
        ctrl.Init(cat.tripoWindCyclone, cat.tripoArcaneSigil, radius);
        return holder;
    }

    // ---- プロシージャル立体メッシュビルダー（滑らかなUV付き） ----
    static Mesh BuildCrescentMesh()
    {
        const int segs = 28;
        var verts = new Vector3[(segs + 1) * 2];
        var uvs = new Vector2[verts.Length];
        var cols = new Color[verts.Length];
        var tris = new int[segs * 6];
        for (int i = 0; i <= segs; i++)
        {
            float t = i / (float)segs;
            float ang = Mathf.Lerp(-82f, 82f, t) * Mathf.Deg2Rad;
            float taper = Mathf.Sin(t * Mathf.PI);
            float outerR = 1.0f;
            float innerR = Mathf.Lerp(.92f, .42f, taper);
            float sx = Mathf.Sin(ang), cz = Mathf.Cos(ang);
            int vi = i * 2;
            verts[vi] = new Vector3(sx * innerR, 0f, cz * innerR);
            verts[vi + 1] = new Vector3(sx * outerR, 0f, cz * outerR);
            uvs[vi] = new Vector2(t, 0f);
            uvs[vi + 1] = new Vector2(t, 1f);
            float tipAlpha = Mathf.Pow(taper, 0.72f);
            cols[vi] = new Color(1f, 1f, 1f, tipAlpha * .25f);
            cols[vi + 1] = new Color(1f, 1f, 1f, tipAlpha);
            if (i < segs)
            {
                int ti = i * 6;
                tris[ti] = vi; tris[ti + 1] = vi + 1; tris[ti + 2] = vi + 2;
                tris[ti + 3] = vi + 2; tris[ti + 4] = vi + 1; tris[ti + 5] = vi + 3;
            }
        }
        var mesh = new Mesh { name = "AAA_CrescentMesh" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh BuildDiamondShardMesh()
    {
        var verts = new[]
        {
            new Vector3(0f, .22f, 0f), new Vector3(.09f, 0f, 0f), new Vector3(0f, 0f, .09f),
            new Vector3(-.09f, 0f, 0f), new Vector3(0f, 0f, -.09f), new Vector3(0f, -.22f, 0f)
        };
        var uvs = new[]
        {
            new Vector2(.5f, 1f), new Vector2(0f, .5f), new Vector2(.5f, .5f),
            new Vector2(1f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, 0f)
        };
        var tris = new[]
        {
            0,1,2, 0,2,3, 0,3,4, 0,4,1,
            5,2,1, 5,3,2, 5,4,3, 5,1,4
        };
        var cols = new Color[verts.Length];
        for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
        var mesh = new Mesh { name = "AAA_DiamondShard" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        return mesh;
    }

    static Mesh BuildHemisphereMesh()
    {
        const int rings = 10, slices = 28;
        var verts = new Vector3[(rings + 1) * (slices + 1)];
        var uvs = new Vector2[verts.Length];
        var cols = new Color[verts.Length];
        var tris = new int[rings * slices * 6];
        int vi = 0;
        for (int r = 0; r <= rings; r++)
        {
            float vr = r / (float)rings;
            float phi = vr * Mathf.PI * .5f;
            float y = Mathf.Sin(phi);
            float rad = Mathf.Cos(phi);
            float alpha = Mathf.Sin(vr * Mathf.PI) * .9f + (1f - vr) * .25f;
            for (int s = 0; s <= slices; s++)
            {
                float us = s / (float)slices;
                float theta = us * Mathf.PI * 2f;
                verts[vi] = new Vector3(Mathf.Cos(theta) * rad, y * .68f, Mathf.Sin(theta) * rad);
                uvs[vi] = new Vector2(us * 2f, vr);
                cols[vi] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
                vi++;
            }
        }
        int ti = 0;
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < slices; s++)
            {
                int a = r * (slices + 1) + s;
                int b = a + slices + 1;
                tris[ti++] = a; tris[ti++] = b; tris[ti++] = a + 1;
                tris[ti++] = a + 1; tris[ti++] = b; tris[ti++] = b + 1;
            }
        }
        var mesh = new Mesh { name = "AAA_FresnelDome" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        return mesh;
    }
}

sealed class CrescentWaveRunner : MonoBehaviour
{
    Material mat;
    Vector3 startPos, dir;
    float radius, travel, duration, elapsed;

    public void Init(Material m, Color c, Vector3 forward, float rad, float moveDist, float life)
    {
        mat = m; startPos = transform.position; dir = forward;
        radius = rad; travel = moveDist; duration = Mathf.Max(.12f, life);
        transform.localScale = Vector3.one * (radius * .55f);
    }

    void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        float p = Mathf.Clamp01(elapsed / duration);
        float ease = Ease.OutCubic(p);
        transform.position = startPos + dir * (travel * ease);
        float s = Mathf.Lerp(radius * .62f, radius * 1.06f, ease);
        transform.localScale = new Vector3(s, s * .65f, s);

        if (mat != null)
        {
            // 後半にかけてノイズ・エロージョン溶解しながら滑らかに消える
            float dissolve = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - .22f) / .78f));
            float alpha = (1f - Ease.InQuad(p)) * .88f;
            if (mat.HasProperty("_Dissolve")) mat.SetFloat("_Dissolve", dissolve);
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
        }
        if (p >= 1f) Destroy(gameObject);
    }

    void OnDestroy() { if (mat != null) Destroy(mat); }
}

sealed class ShardBurstRunner : MonoBehaviour
{
    Material mat;
    Transform[] shards;
    Vector3[] vels, spins;
    float elapsed;
    const float Duration = .88f;

    public void Init(Mesh mesh, Material sharedMat, int count, float spread)
    {
        mat = sharedMat;
        shards = new Transform[count]; vels = new Vector3[count]; spins = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Shard " + i);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            float ang = (i / (float)count) * Mathf.PI * 2f + Random.Range(-.2f, .2f);
            float spd = Random.Range(spread * .50f, spread * 1.15f);
            vels[i] = new Vector3(Mathf.Cos(ang) * spd, Random.Range(2.8f, 6.2f), Mathf.Sin(ang) * spd);
            spins[i] = new Vector3(Random.Range(-540f, 540f), Random.Range(-540f, 540f), Random.Range(-540f, 540f));
            go.transform.localScale = Vector3.one * Random.Range(.65f, 1.35f);
            shards[i] = go.transform;
        }
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        elapsed += dt;
        float p = Mathf.Clamp01(elapsed / Duration);
        float shrink = 1f - Ease.InQuad(Mathf.Clamp01((p - .45f) / .55f));
        for (int i = 0; i < shards.Length; i++)
        {
            if (shards[i] == null) continue;
            vels[i].y -= 16f * dt;
            shards[i].localPosition += vels[i] * dt;
            shards[i].Rotate(spins[i] * dt, Space.Self);
            shards[i].localScale = Vector3.one * (Mathf.Max(.01f, shrink) * (0.75f + (i % 3) * .22f));
        }
        if (mat != null)
        {
            if (mat.HasProperty("_Dissolve")) mat.SetFloat("_Dissolve", Ease.InQuad(p));
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", (1f - Ease.InQuad(p)) * .92f);
        }
        if (p >= 1f) Destroy(gameObject);
    }

    void OnDestroy() { if (mat != null) Destroy(mat); }
}

sealed class ShockwaveDomeRunner : MonoBehaviour
{
    Material mat;
    float maxRadius, duration, elapsed;

    public void Init(Material domeM, float rad, float life)
    {
        mat = domeM; maxRadius = rad; duration = Mathf.Max(.18f, life);
        transform.localScale = Vector3.one * .35f;
    }

    void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        float p = Mathf.Clamp01(elapsed / duration);
        float r = Mathf.Lerp(.45f, maxRadius, Ease.OutExpo(p));
        transform.localScale = new Vector3(r, r * Mathf.Lerp(.82f, .48f, p), r);
        if (mat != null)
        {
            if (mat.HasProperty("_Dissolve")) mat.SetFloat("_Dissolve", Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - .18f) / .82f)));
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", (1f - Ease.InQuad(p)) * .62f);
        }
        if (p >= 1f) Destroy(gameObject);
    }

    void OnDestroy() { if (mat != null) Destroy(mat); }
}

sealed class HoloAfterimageRunner : MonoBehaviour
{
    Material mat;
    List<Mesh> bakedMeshes;
    float duration, elapsed;

    public void Init(Material m, List<Mesh> meshes, float life)
    {
        mat = m; bakedMeshes = meshes; duration = Mathf.Max(.2f, life);
    }

    void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        float p = Mathf.Clamp01(elapsed / duration);
        if (mat != null)
        {
            // 0.15s 保ってから 0.85s かけてノイズ溶解＋フレネル透過で美しく消える
            float dissolve = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - .12f) / .88f));
            float alpha = (1f - Ease.InQuad(p)) * .80f;
            if (mat.HasProperty("_Dissolve")) mat.SetFloat("_Dissolve", dissolve);
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
        }
        if (p >= 1f) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (mat != null) Destroy(mat);
        if (bakedMeshes != null)
            for (int i = 0; i < bakedMeshes.Count; i++)
                if (bakedMeshes[i] != null) Destroy(bakedMeshes[i]);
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

// =========================================================================
// Tripo 3D VFXメッシュ汎用アニメーター（噴出・落下突き刺し・回転・滑らか透明フェード）
// =========================================================================
sealed class TripoVfxMeshRunner : MonoBehaviour
{
    readonly System.Collections.Generic.List<Material> mats = new System.Collections.Generic.List<Material>();
    readonly System.Collections.Generic.List<Color> baseColors = new System.Collections.Generic.List<Color>();
    readonly System.Collections.Generic.List<Color> rimColors = new System.Collections.Generic.List<Color>();

    bool slamMode;
    Vector3 anchorPos, startOffset, riseOffset;
    Vector3 startScale, peakScale, endScale;
    float spinDegPerSec, duration, elapsed, baseAlpha;
    bool shatterOnEnd, shattered;
    Color shatterColor;

    void CloneMaterials(Color? overrideColor, float alpha)
    {
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            var sm = r.sharedMaterials;
            var inst = new Material[sm.Length];
            for (int i = 0; i < sm.Length; i++)
            {
                if (sm[i] == null) continue;
                var m = new Material(sm[i]);
                Color bc = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                Color rc = m.HasProperty("_RimColor") ? m.GetColor("_RimColor") : Color.white;
                if (overrideColor.HasValue)
                {
                    Color oc = overrideColor.Value;
                    bc = new Color(oc.r, oc.g, oc.b, alpha);
                    rc = Color.Lerp(oc, Color.white, .32f);
                    rc.a = 1f;
                    if (m.HasProperty("_TintMix")) m.SetFloat("_TintMix", Mathf.Max(m.GetFloat("_TintMix"), .68f));
                }
                else
                {
                    bc.a = alpha;
                }
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", bc);
                if (m.HasProperty("_RimColor")) m.SetColor("_RimColor", rc);
                mats.Add(m);
                baseColors.Add(bc);
                rimColors.Add(rc);
                inst[i] = m;
            }
            r.sharedMaterials = inst;
        }
    }

    public void ConfigureErupt(Vector3 startScale, Vector3 peakScale, Vector3 endScale,
        Vector3 riseOffset, float spinDegPerSec, float duration, float baseAlpha,
        Color? overrideColor, bool shatterOnEnd, Color shatterColor = default)
    {
        slamMode = false;
        anchorPos = transform.position;
        this.startScale = startScale;
        this.peakScale = peakScale;
        this.endScale = endScale;
        this.riseOffset = riseOffset;
        this.spinDegPerSec = spinDegPerSec;
        this.duration = Mathf.Max(.18f, duration);
        this.baseAlpha = baseAlpha;
        this.shatterOnEnd = shatterOnEnd;
        this.shatterColor = shatterColor;
        transform.localScale = startScale;
        CloneMaterials(overrideColor, baseAlpha);
    }

    public void ConfigureSlam(Vector3 groundPos, Vector3 startOffset, Vector3 targetScale,
        float duration, float baseAlpha, Color? overrideColor)
    {
        slamMode = true;
        anchorPos = groundPos;
        this.startOffset = startOffset;
        peakScale = targetScale;
        this.duration = Mathf.Max(.22f, duration);
        this.baseAlpha = baseAlpha;
        transform.position = groundPos + startOffset;
        transform.localScale = new Vector3(targetScale.x * .65f, targetScale.y * 1.45f, targetScale.z * .65f);
        CloneMaterials(overrideColor, baseAlpha);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        elapsed += dt;
        float p = Mathf.Clamp01(elapsed / duration);

        float alphaMul;
        float flash = 0f;

        if (slamMode)
        {
            const float slamFrac = .14f;
            if (p < slamFrac)
            {
                float sp = p / slamFrac;
                float eased = sp * sp * sp; // InCubic 高速落下突き刺し
                transform.position = anchorPos + Vector3.Lerp(startOffset, Vector3.zero, eased);
                transform.localScale = Vector3.Lerp(
                    new Vector3(peakScale.x * .65f, peakScale.y * 1.45f, peakScale.z * .65f),
                    peakScale, eased);
                alphaMul = Mathf.Lerp(.35f, 1f, sp);
            }
            else
            {
                float after = (p - slamFrac) / (1f - slamFrac);
                // 着弾直後の高周波雷振動＋フラッシュ
                float vib = Mathf.Clamp01(1f - after * 3.5f) * .06f;
                Vector3 jitter = vib > .001f ? new Vector3(Mathf.Sin(elapsed * 190f) * vib, 0f, Mathf.Cos(elapsed * 165f) * vib) : Vector3.zero;
                transform.position = anchorPos + jitter;
                float squash = Mathf.Clamp01(after / .12f);
                Vector3 impactStretch = new Vector3(peakScale.x * 1.25f, peakScale.y * .86f, peakScale.z * 1.25f);
                transform.localScale = after < .12f
                    ? Vector3.Lerp(impactStretch, peakScale, Ease.OutQuad(squash))
                    : Vector3.Lerp(peakScale, new Vector3(peakScale.x * .72f, peakScale.y * 1.15f, peakScale.z * .72f), after);
                flash = Mathf.Clamp01(1f - after * 5.2f) * .65f;
                alphaMul = after > .42f ? 1f - Ease.InQuad((after - .42f) / .58f) : 1f;
            }
        }
        else
        {
            const float popFrac = .22f;
            if (p < popFrac)
            {
                float ep = Ease.OutBack(p / popFrac, 1.55f);
                transform.localScale = Vector3.LerpUnclamped(startScale, peakScale, ep);
                flash = (1f - p / popFrac) * .35f;
            }
            else
            {
                float tp = (p - popFrac) / (1f - popFrac);
                transform.localScale = Vector3.Lerp(peakScale, endScale, Ease.OutQuad(tp));
            }
            transform.position = anchorPos + riseOffset * Ease.OutCubic(p);
            if (Mathf.Abs(spinDegPerSec) > .01f)
                transform.Rotate(0f, spinDegPerSec * dt, 0f, Space.Self);
            alphaMul = p > .52f ? 1f - Ease.InQuad((p - .52f) / .48f) : 1f;

            if (shatterOnEnd && !shattered && p >= .78f)
            {
                shattered = true;
                CustomCombatVfx.SpawnShatterShards(anchorPos, shatterColor.a > .01f ? shatterColor : Color.white, 7, 3.0f);
            }
        }

        ApplyVisual(alphaMul, flash);
        if (p >= 1f) Destroy(gameObject);
    }

    void ApplyVisual(float alphaMul, float whiteFlash)
    {
        for (int i = 0; i < mats.Count; i++)
        {
            var m = mats[i];
            if (m == null) continue;
            Color bc = Color.Lerp(baseColors[i], Color.white, whiteFlash);
            bc.a = baseAlpha * Mathf.Clamp01(alphaMul);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", bc);
            if (m.HasProperty("_RimColor"))
            {
                Color rc = Color.Lerp(rimColors[i], Color.white, whiteFlash);
                rc.a = 1f;
                m.SetColor("_RimColor", rc);
            }
        }
    }

    void OnDestroy()
    {
        for (int i = 0; i < mats.Count; i++)
            if (mats[i] != null) Destroy(mats[i]);
    }
}

// =========================================================================
// 凍結中の敵を包む3D氷晶監獄（解除・撃破時に結晶破片を散らして砕け散る）
// =========================================================================
public sealed class TripoIcePrison : MonoBehaviour
{
    readonly System.Collections.Generic.List<Material> mats = new System.Collections.Generic.List<Material>();
    readonly System.Collections.Generic.List<Color> baseColors = new System.Collections.Generic.List<Color>();
    float targetScale = .88f;
    float age;
    bool shattering;
    float shatterAge;
    const float BaseAlpha = .62f; // 敵シルエットを明瞭に保ちつつ氷結感を演出

    public void Init(float scale)
    {
        targetScale = scale;
        transform.localScale = new Vector3(scale * .4f, scale * .08f, scale * .4f);
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            var sm = r.sharedMaterials;
            var inst = new Material[sm.Length];
            for (int i = 0; i < sm.Length; i++)
            {
                if (sm[i] == null) continue;
                var m = new Material(sm[i]);
                Color bc = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : new Color(.78f, .95f, 1f, BaseAlpha);
                bc.a = BaseAlpha;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", bc);
                mats.Add(m);
                baseColors.Add(bc);
                inst[i] = m;
            }
            r.sharedMaterials = inst;
        }
    }

    public void ShatterAndDestroy()
    {
        if (shattering) return;
        shattering = true;
        shatterAge = 0f;
        transform.SetParent(null, true);
        CustomCombatVfx.SpawnShatterShards(transform.position, ElementUtil.GetColor(Element.Ice), 10, 3.8f);
    }

    void Update()
    {
        if (shattering)
        {
            shatterAge += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(shatterAge / .18f);
            float s = targetScale * (1f + p * .28f);
            transform.localScale = Vector3.one * s;
            SetAlpha(BaseAlpha * (1f - Ease.InQuad(p)));
            if (p >= 1f) Destroy(gameObject);
            return;
        }

        age += Time.deltaTime;
        float pop = Ease.OutBack(Mathf.Clamp01(age / .16f), 1.6f);
        float breathe = 1f + Mathf.Sin(age * 4.5f) * .025f;
        transform.localScale = Vector3.one * (targetScale * pop * breathe);
    }

    void SetAlpha(float a)
    {
        for (int i = 0; i < mats.Count; i++)
        {
            if (mats[i] == null) continue;
            Color bc = baseColors[i];
            bc.a = a;
            if (mats[i].HasProperty("_BaseColor")) mats[i].SetColor("_BaseColor", bc);
        }
    }

    void OnDestroy()
    {
        for (int i = 0; i < mats.Count; i++)
            if (mats[i] != null) Destroy(mats[i]);
    }
}

// =========================================================================
// 風領域の中央シンボル：緩やかに回転する3D翠風サイクロン＆翠風立体魔法陣
// =========================================================================
public sealed class TripoWindDomainCore : MonoBehaviour
{
    Transform cycloneTr, sigilTr;
    readonly System.Collections.Generic.List<Material> mats = new System.Collections.Generic.List<Material>();
    readonly System.Collections.Generic.List<Color> baseColors = new System.Collections.Generic.List<Color>();

    public void Init(GameObject cyclonePrefab, GameObject sigilPrefab, float radius)
    {
        Color windCol = ElementUtil.GetColor(Element.Wind);
        if (cyclonePrefab != null)
        {
            var c = Object.Instantiate(cyclonePrefab, transform, false);
            c.name = "Domain Cyclone";
            c.transform.localPosition = Vector3.up * .30f;
            float sc = Mathf.Clamp(radius * .14f, .95f, 1.45f);
            c.transform.localScale = new Vector3(sc, sc * 1.35f, sc);
            cycloneTr = c.transform;
            CollectMats(c, null, .56f);
        }
        if (sigilPrefab != null)
        {
            var s = Object.Instantiate(sigilPrefab, transform, false);
            s.name = "Domain Sigil";
            s.transform.localPosition = Vector3.up * .12f;
            float sc = Mathf.Clamp(radius * .24f, 1.6f, 2.35f);
            s.transform.localScale = new Vector3(sc, sc * .65f, sc);
            sigilTr = s.transform;
            CollectMats(s, windCol, .62f);
        }
    }

    void CollectMats(GameObject go, Color? overrideColor, float alpha)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            var sm = r.sharedMaterials;
            var inst = new Material[sm.Length];
            for (int i = 0; i < sm.Length; i++)
            {
                if (sm[i] == null) continue;
                var m = new Material(sm[i]);
                Color bc = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                if (overrideColor.HasValue)
                {
                    Color oc = overrideColor.Value;
                    bc = new Color(oc.r, oc.g, oc.b, alpha);
                    if (m.HasProperty("_RimColor")) m.SetColor("_RimColor", Color.Lerp(oc, Color.white, .35f));
                    if (m.HasProperty("_TintMix")) m.SetFloat("_TintMix", .85f);
                }
                else bc.a = alpha;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", bc);
                mats.Add(m);
                baseColors.Add(bc);
                inst[i] = m;
            }
            r.sharedMaterials = inst;
        }
    }

    public void SetFade(float fade)
    {
        float f = Mathf.Clamp01(fade);
        for (int i = 0; i < mats.Count; i++)
        {
            if (mats[i] == null) continue;
            Color bc = baseColors[i];
            bc.a *= f;
            if (mats[i].HasProperty("_BaseColor")) mats[i].SetColor("_BaseColor", bc);
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (cycloneTr != null) cycloneTr.Rotate(0f, 165f * dt, 0f, Space.Self);
        if (sigilTr != null) sigilTr.Rotate(0f, -42f * dt, 0f, Space.Self);
    }

    void OnDestroy()
    {
        for (int i = 0; i < mats.Count; i++)
            if (mats[i] != null) Destroy(mats[i]);
    }
}
