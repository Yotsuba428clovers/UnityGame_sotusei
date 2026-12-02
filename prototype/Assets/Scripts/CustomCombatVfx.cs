using UnityEngine;

// Epic Toon FX に依存しない独自プロシージャル3Dアニメエフェクト群（URP対応）
// 参考動画の「鮮やか発色＋黒インク芯のアニメ斬撃弧」「トゲ状インパクトスターバースト」「立体クリスタル破片」「衝撃波ドーム」「魔剣リボン軌跡」を再現
public static class CustomCombatVfx
{
    static Material additiveMat;
    static Material alphaMat;
    static Mesh crescentMesh;
    static Mesh diamondShardMesh;
    static Mesh domeMesh;
    static Mesh ribbonMesh;
    static Mesh starBurstMesh;

    static Material GetAdditiveMaterial()
    {
        if (additiveMat != null) return additiveMat;
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        additiveMat = new Material(shader) { name = "CustomCombatVfx_Additive" };
        if (additiveMat.HasProperty("_Surface")) additiveMat.SetFloat("_Surface", 1f);
        if (additiveMat.HasProperty("_Blend")) additiveMat.SetFloat("_Blend", 2f); // Additive
        if (additiveMat.HasProperty("_Cull")) additiveMat.SetFloat("_Cull", 0f);
        if (additiveMat.HasProperty("_ZWrite")) additiveMat.SetFloat("_ZWrite", 0f);
        if (additiveMat.HasProperty("_BaseColor")) additiveMat.SetColor("_BaseColor", Color.white);
        return additiveMat;
    }

    // 昼間の草原でも漆黒インク＆鮮やかセルカラーがくっきり映える Alpha-Blend マテリアル
    static Material GetAlphaMaterial()
    {
        if (alphaMat != null) return alphaMat;
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        alphaMat = new Material(shader) { name = "CustomCombatVfx_Alpha" };
        if (alphaMat.HasProperty("_Surface")) alphaMat.SetFloat("_Surface", 1f);
        if (alphaMat.HasProperty("_Blend")) alphaMat.SetFloat("_Blend", 0f); // Alpha
        if (alphaMat.HasProperty("_Cull")) alphaMat.SetFloat("_Cull", 0f);
        if (alphaMat.HasProperty("_ZWrite")) alphaMat.SetFloat("_ZWrite", 0f);
        if (alphaMat.HasProperty("_BaseColor")) alphaMat.SetColor("_BaseColor", Color.white);
        return alphaMat;
    }

    // 1. アニメ調2層3D三日月斬撃波（鮮やかなセル発色アーク＋内側の漆黒インク芯＋白熱エッジ）
    public static void SpawnCrescentWave(Vector3 origin, Vector3 forward, Color tint, float radius = 2.6f, float rollDeg = 12f, float travel = 2.2f, float duration = .28f)
    {
        if (crescentMesh == null) crescentMesh = BuildCrescentMesh();
        Vector3 dir = forward.sqrMagnitude > .001f ? forward.normalized : Vector3.forward;
        Quaternion rot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, rollDeg);
        Vector3 startPos = origin + Vector3.up * 1.05f + dir * .55f;

        // 外層：鮮やかな属性カラーのアニメ斬撃アーク（Alpha Blend で昼間でも高彩度）
        var go = new GameObject("Custom Anime Crescent");
        go.transform.SetPositionAndRotation(startPos, rot);
        go.AddComponent<MeshFilter>().sharedMesh = crescentMesh;
        var mr = go.AddComponent<MeshRenderer>();
        var mat = new Material(GetAlphaMaterial());
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // 内層：参考動画のような黒インク芯アーク（視覚的コントラストを劇的に引き締める）
        var inkGo = new GameObject("Anime Ink Core");
        inkGo.transform.SetParent(go.transform, false);
        inkGo.transform.localPosition = new Vector3(0f, .02f, -.12f);
        inkGo.transform.localScale = new Vector3(.84f, 1.05f, .84f);
        inkGo.AddComponent<MeshFilter>().sharedMesh = crescentMesh;
        var inkMr = inkGo.AddComponent<MeshRenderer>();
        var inkMat = new Material(GetAlphaMaterial());
        inkMr.sharedMaterial = inkMat;
        inkMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        go.AddComponent<CrescentWaveRunner>().Init(mat, inkMat, tint, dir, radius, travel, duration);
    }

    // 2. 参考動画5〜6枚目の「トゲ状アニメ衝撃スターバースト」（漆黒スパイク＋鮮やか属性リング＋白熱コア）
    public static void SpawnAnimeImpactBurst(Vector3 position, Color tint, float scale = 1.6f)
    {
        if (starBurstMesh == null) starBurstMesh = BuildStarBurstMesh();
        var root = new GameObject("Custom Anime Impact Burst");
        root.transform.position = position;

        // 背面：漆黒インクの鋭いトゲシルエット
        root.AddComponent<MeshFilter>().sharedMesh = starBurstMesh;
        var inkMr = root.AddComponent<MeshRenderer>();
        var inkMat = new Material(GetAlphaMaterial());
        inkMr.sharedMaterial = inkMat;
        inkMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // 前面：鮮やかな属性＋白熱コアのスターバースト
        var coreGo = new GameObject("Core Burst");
        coreGo.transform.SetParent(root.transform, false);
        coreGo.transform.localScale = Vector3.one * .72f;
        coreGo.transform.localEulerAngles = new Vector3(0f, 0f, 16f);
        coreGo.AddComponent<MeshFilter>().sharedMesh = starBurstMesh;
        var coreMr = coreGo.AddComponent<MeshRenderer>();
        var coreMat = new Material(GetAdditiveMaterial());
        coreMr.sharedMaterial = coreMat;
        coreMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        root.AddComponent<AnimeImpactRunner>().Init(inkMat, coreMat, tint, scale);
    }

    // 3. 結界粉砕・ボスブレイク時の3Dクリスタル結晶破片バースト
    public static void SpawnShatterShards(Vector3 center, Color tint, int count = 16, float spread = 5.5f)
    {
        if (diamondShardMesh == null) diamondShardMesh = BuildDiamondShardMesh();
        var root = new GameObject("Custom Shatter Shards");
        root.transform.position = center + Vector3.up * 1.1f;

        var mat = new Material(GetAdditiveMaterial());
        Color bright = Color.Lerp(tint, new Color(1f, .94f, .62f), .45f);
        mat.SetColor("_BaseColor", bright);
        root.AddComponent<ShardBurstRunner>().Init(diamondShardMesh, mat, bright, count, spread);
    }

    // 4. 3D拡大衝撃波ドーム＋上昇光柱リボン
    public static void SpawnShockwaveDome(Vector3 center, Color tint, float maxRadius = 4.6f, float duration = .38f)
    {
        if (domeMesh == null) domeMesh = BuildHemisphereMesh();
        if (ribbonMesh == null) ribbonMesh = BuildVerticalRibbonMesh();

        var root = new GameObject("Custom Shockwave Dome");
        root.transform.position = center + Vector3.up * .06f;

        root.AddComponent<MeshFilter>().sharedMesh = domeMesh;
        var mr = root.AddComponent<MeshRenderer>();
        var mat = new Material(GetAdditiveMaterial());
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var pillarMats = new Material[6];
        var pillars = new Transform[6];
        for (int i = 0; i < 6; i++)
        {
            float ang = i * 60f * Mathf.Deg2Rad;
            var pGo = new GameObject("Light Pillar " + i);
            pGo.transform.SetParent(root.transform, false);
            pGo.transform.localPosition = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (maxRadius * .42f);
            pGo.transform.localRotation = Quaternion.Euler(0f, -i * 60f, 0f);
            pGo.AddComponent<MeshFilter>().sharedMesh = ribbonMesh;
            var pmr = pGo.AddComponent<MeshRenderer>();
            var pmat = new Material(GetAdditiveMaterial());
            pmr.sharedMaterial = pmat;
            pmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pillars[i] = pGo.transform;
            pillarMats[i] = pmat;
        }

        root.AddComponent<ShockwaveDomeRunner>().Init(mat, tint, maxRadius, duration, pillars, pillarMats);
    }

    // 5. 魔剣ブレード先端のリアルタイム発光リボン軌跡トレイル
    public static SwordRibbonTrail AttachSwordTrail(Renderer[] swordRenderers)
    {
        if (swordRenderers == null || swordRenderers.Length == 0 || swordRenderers[0] == null) return null;
        Transform sword = swordRenderers[0].transform;
        var existing = sword.GetComponentInChildren<SwordRibbonTrail>();
        if (existing != null) return existing;

        var go = new GameObject("Custom Sword Ribbon Trail");
        go.transform.SetParent(sword, false);
        go.transform.localPosition = new Vector3(0f, 0f, .52f);
        var trail = go.AddComponent<TrailRenderer>();
        trail.sharedMaterial = GetAlphaMaterial();
        trail.time = .17f;
        trail.minVertexDistance = .05f;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.widthCurve = new AnimationCurve(
            new Keyframe(0f, .48f),
            new Keyframe(.35f, .32f),
            new Keyframe(1f, 0f));
        trail.emitting = false;

        var ctrl = go.AddComponent<SwordRibbonTrail>();
        ctrl.Configure(trail);
        return ctrl;
    }

    // --- プロシージャルメッシュ群 ---
    static Mesh BuildCrescentMesh()
    {
        const int segs = 30;
        var verts = new Vector3[(segs + 1) * 2];
        var cols = new Color[(segs + 1) * 2];
        var tris = new int[segs * 6];

        for (int i = 0; i <= segs; i++)
        {
            float u = i / (float)segs;
            float angle = Mathf.Lerp(-88f, 88f, u) * Mathf.Deg2Rad;
            float taper = Mathf.Sin(u * Mathf.PI);
            float outerR = 1.0f;
            float innerR = 1.0f - (.52f * taper + .05f);

            Vector3 dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            verts[i * 2] = dir * outerR;
            verts[i * 2 + 1] = dir * innerR;

            cols[i * 2] = new Color(1f, 1f, 1f, Mathf.Pow(taper, .65f));
            cols[i * 2 + 1] = new Color(1f, 1f, 1f, taper * .15f);

            if (i < segs)
            {
                int t = i * 6;
                int v = i * 2;
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v + 1; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }
        }
        var mesh = new Mesh { name = "ProceduralCrescentWave" };
        mesh.vertices = verts;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        return mesh;
    }

    static Mesh BuildStarBurstMesh()
    {
        const int points = 10;
        var verts = new Vector3[points * 2 + 1];
        var cols = new Color[verts.Length];
        var tris = new int[points * 2 * 3];
        verts[0] = Vector3.zero;
        cols[0] = Color.white;

        for (int i = 0; i < points * 2; i++)
        {
            float ang = i / (float)(points * 2) * Mathf.PI * 2f;
            bool outer = (i % 2) == 0;
            float r = outer ? (i % 4 == 0 ? 1.0f : .72f) : .24f;
            verts[i + 1] = new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, 0f);
            cols[i + 1] = outer ? new Color(1f, 1f, 1f, .85f) : Color.white;

            int next = (i + 1) % (points * 2) + 1;
            tris[i * 3] = 0;
            tris[i * 3 + 1] = i + 1;
            tris[i * 3 + 2] = next;
        }
        var mesh = new Mesh { name = "ProceduralAnimeStarBurst" };
        mesh.vertices = verts;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        return mesh;
    }

    static Mesh BuildDiamondShardMesh()
    {
        var verts = new[]
        {
            new Vector3(0f, .24f, 0f), new Vector3(.10f, 0f, 0f), new Vector3(0f, 0f, .10f),
            new Vector3(-.10f, 0f, 0f), new Vector3(0f, 0f, -.10f), new Vector3(0f, -.24f, 0f)
        };
        var tris = new[]
        {
            0,1,2, 0,2,3, 0,3,4, 0,4,1,
            5,2,1, 5,3,2, 5,4,3, 5,1,4
        };
        var cols = new Color[verts.Length];
        for (int i = 0; i < cols.Length; i++)
            cols[i] = i == 0 || i == 5 ? Color.white : new Color(1f, 1f, 1f, .75f);
        var mesh = new Mesh { name = "ProceduralDiamondShard" };
        mesh.vertices = verts;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        return mesh;
    }

    static Mesh BuildHemisphereMesh()
    {
        const int rings = 8, slices = 20;
        var verts = new Vector3[(rings + 1) * (slices + 1)];
        var cols = new Color[verts.Length];
        var tris = new int[rings * slices * 6];
        int vi = 0;
        for (int r = 0; r <= rings; r++)
        {
            float vr = r / (float)rings;
            float phi = vr * Mathf.PI * .5f;
            float y = Mathf.Sin(phi);
            float rad = Mathf.Cos(phi);
            float alpha = Mathf.Pow(1f - vr, 1.35f) * .68f;
            for (int s = 0; s <= slices; s++)
            {
                float theta = s / (float)slices * Mathf.PI * 2f;
                verts[vi] = new Vector3(Mathf.Cos(theta) * rad, y * .68f, Mathf.Sin(theta) * rad);
                cols[vi] = new Color(1f, 1f, 1f, alpha);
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
        var mesh = new Mesh { name = "ProceduralShockwaveDome" };
        mesh.vertices = verts;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        return mesh;
    }

    static Mesh BuildVerticalRibbonMesh()
    {
        var verts = new[]
        {
            new Vector3(-.16f, 0f, 0f), new Vector3(.16f, 0f, 0f),
            new Vector3(-.05f, 2.8f, 0f), new Vector3(.05f, 2.8f, 0f)
        };
        var cols = new[]
        {
            new Color(1f, 1f, 1f, .95f), new Color(1f, 1f, 1f, .95f),
            new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0f)
        };
        var tris = new[] { 0, 2, 1, 1, 2, 3 };
        var mesh = new Mesh { name = "ProceduralLightRibbon" };
        mesh.vertices = verts;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        return mesh;
    }
}

sealed class CrescentWaveRunner : MonoBehaviour
{
    Material mat, inkMat;
    Color tint;
    Vector3 startPos, dir;
    float radius, travel, duration, elapsed;

    public void Init(Material mainM, Material inkM, Color c, Vector3 forward, float rad, float moveDist, float life)
    {
        mat = mainM; inkMat = inkM; tint = c; startPos = transform.position; dir = forward;
        radius = rad; travel = moveDist; duration = Mathf.Max(.08f, life);
        transform.localScale = Vector3.one * (radius * .55f);
    }

    void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        float p = Mathf.Clamp01(elapsed / duration);
        float ease = Ease.OutCubic(p);
        transform.position = startPos + dir * (travel * ease);
        float s = Mathf.Lerp(radius * .62f, radius * 1.05f, ease);
        transform.localScale = new Vector3(s, s * .65f, s);

        float alpha = (1f - Ease.InQuad(p)) * .86f;
        Color c = Color.Lerp(Color.white, tint, Mathf.Clamp01(p * 1.6f));
        c.a = alpha;
        mat.SetColor("_BaseColor", c);
        if (inkMat != null)
        {
            // 黒インクを廃止し、属性と完全一致する深い同系色コアへ統一
            Color deepTint = new Color(tint.r * .52f, tint.g * .52f, tint.b * .52f, alpha * .52f);
            inkMat.SetColor("_BaseColor", deepTint);
        }
        if (p >= 1f) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (mat != null) Destroy(mat);
        if (inkMat != null) Destroy(inkMat);
    }
}

sealed class AnimeImpactRunner : MonoBehaviour
{
    Material inkMat, coreMat;
    Color tint;
    float targetScale, elapsed;
    const float Duration = .22f;

    public void Init(Material ink, Material core, Color col, float scale)
    {
        inkMat = ink; coreMat = core; tint = col; targetScale = scale;
        transform.localScale = Vector3.one * (scale * .25f);
    }

    void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        float p = Mathf.Clamp01(elapsed / Duration);
        if (Camera.main != null)
            transform.rotation = Camera.main.transform.rotation * Quaternion.Euler(0f, 0f, p * 26f);

        float pop = Ease.OutBack(Mathf.Clamp01(p / .45f), 1.8f);
        float shrink = 1f - Ease.InQuad(Mathf.Clamp01((p - .55f) / .45f));
        transform.localScale = Vector3.one * (targetScale * pop * Mathf.Max(.05f, shrink));

        float alpha = 1f - Ease.InQuad(p);
        inkMat.SetColor("_BaseColor", new Color(tint.r * .45f, tint.g * .45f, tint.b * .45f, alpha * .55f));
        Color cc = Color.Lerp(Color.white, tint, p * .8f);
        cc.a = alpha * .92f;
        coreMat.SetColor("_BaseColor", cc);
        if (p >= 1f) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (inkMat != null) Destroy(inkMat);
        if (coreMat != null) Destroy(coreMat);
    }
}

sealed class ShardBurstRunner : MonoBehaviour
{
    Material mat;
    Color tint;
    Transform[] shards;
    Vector3[] vels;
    Vector3[] spins;
    float elapsed;
    const float Duration = .78f;

    public void Init(Mesh mesh, Material sharedMat, Color col, int count, float spread)
    {
        mat = sharedMat; tint = col;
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
            float spd = Random.Range(spread * .55f, spread * 1.25f);
            vels[i] = new Vector3(Mathf.Cos(ang) * spd, Random.Range(3.2f, 6.8f), Mathf.Sin(ang) * spd);
            spins[i] = new Vector3(Random.Range(-540f, 540f), Random.Range(-540f, 540f), Random.Range(-540f, 540f));
            float sz = Random.Range(.75f, 1.55f);
            go.transform.localScale = new Vector3(sz, sz * 1.45f, sz);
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
            vels[i].y -= 16f * dt;
            shards[i].localPosition += vels[i] * dt;
            shards[i].Rotate(spins[i] * dt, Space.Self);
            shards[i].localScale = Vector3.one * shrink;
        }

        Color c = tint;
        c.a = (1f - Ease.InQuad(p)) * .95f;
        mat.SetColor("_BaseColor", c);
        if (p >= 1f) Destroy(gameObject);
    }

    void OnDestroy() { if (mat != null) Destroy(mat); }
}

sealed class ShockwaveDomeRunner : MonoBehaviour
{
    Material domeMat;
    Material[] pillarMats;
    Transform[] pillars;
    Color tint;
    float maxRadius, duration, elapsed;

    public void Init(Material mat, Color col, float maxR, float life, Transform[] pTrs, Material[] pMats)
    {
        domeMat = mat; tint = col; maxRadius = maxR; duration = Mathf.Max(.12f, life);
        pillars = pTrs; pillarMats = pMats;
    }

    void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        float p = Mathf.Clamp01(elapsed / duration);
        float ease = Ease.OutQuint(p);
        float r = Mathf.Lerp(.45f, maxRadius, ease);
        transform.localScale = new Vector3(r, r * Mathf.Lerp(1.1f, .55f, p), r);

        float alpha = (1f - Ease.InQuad(p)) * .78f;
        Color c = Color.Lerp(Color.white, tint, p * .8f);
        c.a = alpha;
        domeMat.SetColor("_BaseColor", c);

        for (int i = 0; i < pillars.Length; i++)
        {
            if (pillars[i] == null) continue;
            pillars[i].localScale = new Vector3(1f - p * .6f, Mathf.Lerp(.3f, 1.45f, ease), 1f);
            Color pc = Color.Lerp(tint, Color.white, .35f);
            pc.a = (1f - Ease.InQuad(p)) * .88f;
            pillarMats[i].SetColor("_BaseColor", pc);
        }

        if (p >= 1f) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (domeMat != null) Destroy(domeMat);
        if (pillarMats != null)
            foreach (var m in pillarMats) if (m != null) Destroy(m);
    }
}

public sealed class SwordRibbonTrail : MonoBehaviour
{
    TrailRenderer trail;
    readonly Gradient grad = new Gradient();

    public void Configure(TrailRenderer target) { trail = target; }

    public void SetState(bool swinging, Color tint, bool intense)
    {
        if (trail == null) return;
        trail.emitting = swinging;
        if (!swinging) return;
        trail.time = intense ? .22f : .14f;
        trail.widthMultiplier = intense ? 1.65f : 1.05f;
        Color core = Color.Lerp(tint, Color.white, intense ? .50f : .28f);
        grad.SetKeys(
            new[] { new GradientColorKey(core, 0f), new GradientColorKey(tint, .50f), new GradientColorKey(new Color(.04f, .05f, .09f), 1f) },
            new[] { new GradientAlphaKey(.96f, 0f), new GradientAlphaKey(.72f, .45f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = grad;
    }
}
