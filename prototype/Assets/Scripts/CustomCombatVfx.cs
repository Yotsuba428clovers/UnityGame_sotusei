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

    static Material ConfigureUrpTransparent(Material mat, bool additive)
    {
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (additive) mat.EnableKeyword("_BLENDMODE_ADD");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return mat;
    }

    static Material GetAdditiveMaterial()
    {
        if (additiveMat != null) return additiveMat;
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        additiveMat = ConfigureUrpTransparent(new Material(shader) { name = "CustomCombatVfx_Additive" }, true);
        return additiveMat;
    }

    // 昼間の草原でも鮮やかセルカラーがくっきり映える Alpha-Blend マテリアル
    static Material GetAlphaMaterial()
    {
        if (alphaMat != null) return alphaMat;
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        alphaMat = ConfigureUrpTransparent(new Material(shader) { name = "CustomCombatVfx_Alpha" }, false);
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
