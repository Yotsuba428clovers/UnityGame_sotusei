using System.Collections.Generic;
using UnityEngine;

// 属性別ULTの専用ロジック＆AAA 3Dビジュアル群（URP フレネル溶解シェーダー＋多層柔らかパーティクル＋BakeMesh キャラ残像）
// ・氷（FrostMistOrb）       ：プラスチック球を廃止し、フレネル半透明氷核＋滞空1.5sの冷気霧帯＋氷晶粒子で前方凍結
// ・雷（LightningBlinkBlitz）：カプセル棒人間を廃止し、本物の等身大 BakeMesh 紫電ホログラム残像＋紫レーザー範囲斬撃
// ・風（WindDomainField）    ：単色壁＆ひし形板を廃止し、AAA風筋フレネル壁＋螺旋上昇する風花光粒パーティクルで自己強化
public static class ElementUltimates
{
    static Mesh cylinderWallMesh;
    static Mesh softSphereMesh;

    internal static Mesh GetCylinderWallMesh()
    {
        if (cylinderWallMesh != null) return cylinderWallMesh;
        const int segs = 44;
        var verts = new Vector3[(segs + 1) * 2];
        var colors = new Color[verts.Length];
        var uvs = new Vector2[verts.Length];
        var tris = new int[segs * 6];
        for (int i = 0; i <= segs; i++)
        {
            float t = i / (float)segs;
            float ang = t * Mathf.PI * 2f;
            float cx = Mathf.Cos(ang), cz = Mathf.Sin(ang);
            int vi = i * 2;
            verts[vi] = new Vector3(cx, 0f, cz);
            verts[vi + 1] = new Vector3(cx, 1f, cz);
            colors[vi] = new Color(1f, 1f, 1f, .85f);
            colors[vi + 1] = new Color(1f, 1f, 1f, .15f);
            uvs[vi] = new Vector2(t * 5f, 0f);
            uvs[vi + 1] = new Vector2(t * 5f, 1f);
            if (i < segs)
            {
                int ti = i * 6;
                tris[ti] = vi; tris[ti + 1] = vi + 1; tris[ti + 2] = vi + 2;
                tris[ti + 3] = vi + 2; tris[ti + 4] = vi + 1; tris[ti + 5] = vi + 3;
            }
        }
        cylinderWallMesh = new Mesh { name = "AAA_WindWallMesh" };
        cylinderWallMesh.vertices = verts;
        cylinderWallMesh.colors = colors;
        cylinderWallMesh.uv = uvs;
        cylinderWallMesh.triangles = tris;
        cylinderWallMesh.RecalculateNormals();
        cylinderWallMesh.RecalculateBounds();
        return cylinderWallMesh;
    }

    internal static Mesh GetSoftSphereMesh()
    {
        if (softSphereMesh != null) return softSphereMesh;
        const int lat = 14, lon = 24;
        var verts = new Vector3[(lat + 1) * (lon + 1)];
        var uvs = new Vector2[verts.Length];
        var cols = new Color[verts.Length];
        var tris = new int[lat * lon * 6];
        int vi = 0;
        for (int y = 0; y <= lat; y++)
        {
            float v = y / (float)lat;
            float phi = (v - .5f) * Mathf.PI;
            float cy = Mathf.Sin(phi), r = Mathf.Cos(phi);
            for (int x = 0; x <= lon; x++)
            {
                float u = x / (float)lon;
                float theta = u * Mathf.PI * 2f;
                verts[vi] = new Vector3(Mathf.Cos(theta) * r * .5f, cy * .5f, Mathf.Sin(theta) * r * .5f);
                uvs[vi] = new Vector2(u * 2f, v);
                cols[vi] = Color.white;
                vi++;
            }
        }
        int ti = 0;
        for (int y = 0; y < lat; y++)
        {
            for (int x = 0; x < lon; x++)
            {
                int a = y * (lon + 1) + x;
                int b = a + lon + 1;
                tris[ti++] = a; tris[ti++] = b; tris[ti++] = a + 1;
                tris[ti++] = a + 1; tris[ti++] = b; tris[ti++] = b + 1;
            }
        }
        softSphereMesh = new Mesh { name = "AAA_SoftSphere" };
        softSphereMesh.vertices = verts;
        softSphereMesh.uv = uvs;
        softSphereMesh.colors = cols;
        softSphereMesh.triangles = tris;
        softSphereMesh.RecalculateNormals();
        return softSphereMesh;
    }

    internal static void SpawnVioletLaserSlash(Vector3 start, Vector3 end, float width = .30f, float lifetime = .36f)
    {
        var go = new GameObject("AAA Violet Ult Laser");
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = CustomCombatVfx.GetSoftGlowMaterial();
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.positionCount = 4;
        line.startWidth = width;
        line.endWidth = width * .42f;
        line.startColor = new Color(.84f, .44f, 1f, .92f);
        line.endColor = new Color(.58f, .18f, 1f, .72f);
        line.SetPosition(0, start);
        line.SetPosition(1, Vector3.Lerp(start, end, .33f) + Random.insideUnitSphere * .14f);
        line.SetPosition(2, Vector3.Lerp(start, end, .66f) + Random.insideUnitSphere * .14f);
        line.SetPosition(3, end);

        var coreGo = new GameObject("Violet Laser Core");
        coreGo.transform.SetParent(go.transform, false);
        var core = coreGo.AddComponent<LineRenderer>();
        core.sharedMaterial = CustomCombatVfx.GetSoftGlowMaterial();
        core.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        core.positionCount = 2;
        core.startWidth = width * .32f;
        core.endWidth = width * .14f;
        core.startColor = Color.white;
        core.endColor = new Color(.94f, .80f, 1f, .90f);
        core.SetPosition(0, start);
        core.SetPosition(1, end);

        go.AddComponent<LaserFadeRunner>().Init(line, core, lifetime);
    }

    sealed class LaserFadeRunner : MonoBehaviour
    {
        LineRenderer outer, inner;
        float life, age, w0, w1;

        public void Init(LineRenderer o, LineRenderer i, float duration)
        {
            outer = o; inner = i; life = Mathf.Max(.08f, duration);
            w0 = o.startWidth; w1 = i.startWidth;
        }

        void Update()
        {
            age += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(age / life);
            float remain = 1f - Ease.InQuad(t);
            if (outer != null)
            {
                outer.startWidth = w0 * remain;
                outer.endWidth = w0 * .42f * remain;
                outer.startColor = new Color(.84f, .44f, 1f, remain * .92f);
                outer.endColor = new Color(.58f, .18f, 1f, remain * .72f);
            }
            if (inner != null)
            {
                inner.startWidth = w1 * remain;
                inner.endWidth = w1 * .14f * remain;
                inner.startColor = new Color(1f, 1f, 1f, remain);
                inner.endColor = new Color(.94f, .80f, 1f, remain);
            }
            if (age >= life) Destroy(gameObject);
        }
    }
}

// =========================================================================
// 1. 氷属性ULT：フレネル半透明氷核＋滞空1.5sの冷気霧パーティクル帯＋氷晶粒子
// =========================================================================
public sealed class FrostMistOrb : MonoBehaviour
{
    PlayerCombat caster;
    Vector3 origin, forward;
    float maxDistance, duration, baseDamage;
    float elapsed, nextTickAt, nextTrailAt;
    int trailStep;
    readonly HashSet<Enemy> primedOnce = new HashSet<Enemy>();
    readonly List<Enemy> buffer = new List<Enemy>(24);

    Transform coreTransform, swirlTransform;
    ParticleSystem mistTrailPs, crystalTrailPs;
    Material coreMat, swirlMat;
    BattleVfxAudioCatalog catalog;

    public static FrostMistOrb Spawn(PlayerCombat caster, Vector3 origin, Vector3 forward, float specialDamage)
    {
        Vector3 dir = Vector3.ProjectOnPlane(forward, Vector3.up);
        dir = dir.sqrMagnitude > .001f ? dir.normalized : Vector3.forward;
        float clear = ArenaGeometry.ClearDistance(origin + Vector3.up * 1.0f, dir, 15.5f, .55f);
        float dist = Mathf.Clamp(clear - .35f, 3.2f, 15.5f);

        var go = new GameObject("AAA Frost Mist Elemental Orb");
        go.transform.position = origin + Vector3.up * 1.15f + dir * 1.1f;
        go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

        var orb = go.AddComponent<FrostMistOrb>();
        orb.Init(caster, go.transform.position, dir, dist, specialDamage);
        return orb;
    }

    void Init(PlayerCombat owner, Vector3 startPos, Vector3 dir, float dist, float dmg)
    {
        caster = owner;
        origin = startPos;
        forward = dir;
        maxDistance = dist;
        duration = Mathf.Lerp(.50f, .92f, Mathf.InverseLerp(3.2f, 15.5f, dist));
        baseDamage = dmg;
        catalog = BattleVfxAudioCatalog.Load();

        Color iceEdge = new Color(.32f, .82f, 1f, 1f);
        Color iceCore = new Color(.84f, .98f, 1f, 1f);

        // 1) 内核：フレネル透過＋渦巻く氷ノイズ溶解コア（正面が透ける宝石のような冷気核）
        var core = new GameObject("AAA Frost Fresnel Core");
        core.transform.SetParent(transform, false);
        core.transform.localScale = Vector3.one * 1.25f;
        core.AddComponent<MeshFilter>().sharedMesh = ElementUltimates.GetSoftSphereMesh();
        coreMat = CustomCombatVfx.CreateEnergyMaterial(iceEdge, iceCore, 2.2f, .62f, 2.1f,
            new Vector2(4.8f, 4.8f), new Vector2(1.8f, -1.4f), true);
        var cmr = core.AddComponent<MeshRenderer>();
        cmr.sharedMaterial = coreMat;
        cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        coreTransform = core.transform;

        // 2) 外殻：斜めに渦巻く半透明の氷霧オーラリボン
        var swirl = new GameObject("AAA Frost Swirl Shell");
        swirl.transform.SetParent(transform, false);
        swirl.transform.localRotation = Quaternion.Euler(72f, 0f, 0f);
        swirl.transform.localScale = new Vector3(1.15f, .45f, 1.15f);
        swirl.AddComponent<MeshFilter>().sharedMesh = ElementUltimates.GetCylinderWallMesh();
        swirlMat = CustomCombatVfx.CreateEnergyMaterial(iceEdge, iceCore, 1.8f, .52f, 1.6f,
            new Vector2(6f, 2f), new Vector2(3.2f, .6f), true);
        var smr = swirl.AddComponent<MeshRenderer>();
        smr.sharedMaterial = swirlMat;
        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        swirlTransform = swirl.transform;

        // 3) リアルタイム多層冷気霧 ParticleSystem（飛翔経路に滞空 1.1〜1.65s の本物の冷気ミスト帯を残す）
        mistTrailPs = CreateWorldMistParticles(transform, iceEdge);
        // 4) 氷晶ダイヤモンドダスト ParticleSystem（滞空 0.9〜1.45s で青白く瞬いて溶ける）
        crystalTrailPs = CreateWorldCrystalParticles(transform, iceCore);

        // 発射瞬間の水平水氷斬撃＋ノヴァ
        CombatPulse.Create(origin - Vector3.up * .75f, new Color(.52f, .92f, 1f), 3.4f, .34f);
        CustomCombatVfx.SpawnCrescentWave(origin - Vector3.up * .95f, forward, iceEdge, 2.5f, 0f, 2.5f, .28f);
        if (catalog != null)
        {
            Quaternion look = Quaternion.LookRotation(forward);
            if (catalog.namuElementSlash != null && (int)Element.Ice < catalog.namuElementSlash.Length && catalog.namuElementSlash[(int)Element.Ice] != null)
                Fx.Play(catalog.namuElementSlash[(int)Element.Ice], origin, look, .88f, .60f);
            if (catalog.cfxrSwordSpiral != null && (int)Element.Ice < catalog.cfxrSwordSpiral.Length && catalog.cfxrSwordSpiral[(int)Element.Ice] != null)
                Fx.Play(catalog.cfxrSwordSpiral[(int)Element.Ice], origin, look, .98f, .65f);
            if (catalog.elementNova != null && (int)Element.Ice < catalog.elementNova.Length && catalog.elementNova[(int)Element.Ice] != null)
                Fx.Play(catalog.elementNova[(int)Element.Ice], origin, look, .85f, .80f);
        }

        DamagePopup.SpawnText(origin + Vector3.up * 1.4f, UiLanguage.Pick("氷霧弾 発射！", "FROST MIST ORB!"), new Color(.68f, .96f, 1f), true);
    }

    static ParticleSystem CreateWorldMistParticles(Transform parent, Color iceCol)
    {
        var go = new GameObject("AAA Frost Mist Trail");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.15f, 1.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.35f, 1.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.35f, 2.35f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(.74f, .95f, 1f, .34f),
            new Color(iceCol.r, iceCol.g, iceCol.b, .26f));
        main.gravityModifier = -.06f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 90;

        var emission = ps.emission;
        emission.rateOverTime = 28f;
        emission.rateOverDistance = 3.2f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .85f;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = .45f;
        noise.frequency = .85f;
        noise.scrollSpeed = .4f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(.82f, .97f, 1f), 0f), new GradientColorKey(iceCol, .5f), new GradientColorKey(new Color(.55f, .88f, 1f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.34f, .16f), new GradientAlphaKey(.22f, .64f), new GradientAlphaKey(0f, 1f) });
        colLife.color = new ParticleSystem.MinMaxGradient(g);

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, .65f, 1f, 1.65f));

        var pr = ps.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.sharedMaterial = CustomCombatVfx.GetSoftMistMaterial();
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    static ParticleSystem CreateWorldCrystalParticles(Transform parent, Color iceCore)
    {
        var go = new GameObject("AAA Frost Crystal Dust");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.90f, 1.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.8f, 2.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(.10f, .26f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, iceCore);
        main.gravityModifier = -.12f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;

        var emission = ps.emission;
        emission.rateOverTime = 42f;
        emission.rateOverDistance = 4.5f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .95f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(.58f, .94f, 1f), .4f), new GradientColorKey(new Color(.35f, .80f, 1f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.92f, .12f), new GradientAlphaKey(.65f, .65f), new GradientAlphaKey(0f, 1f) });
        colLife.color = new ParticleSystem.MinMaxGradient(g);

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, .85f, 1f, .05f));

        var pr = ps.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.sharedMaterial = CustomCombatVfx.GetSoftGlowMaterial();
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    void Update()
    {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(.05f, duration));
        float eased = Ease.OutQuad(t);
        Vector3 pos = origin + forward * (maxDistance * eased);
        if (ArenaGeometry.SampleMeadowFloor(pos, out var floor))
            pos.y = floor.point.y + 1.15f;
        transform.position = pos;

        if (coreTransform != null)
        {
            float pulse = Mathf.Lerp(1.15f, 1.48f, t) + Mathf.Sin(elapsed * 18f) * .08f;
            coreTransform.localScale = Vector3.one * pulse;
            coreTransform.Rotate(0f, 220f * Time.deltaTime, 90f * Time.deltaTime);
        }
        if (swirlTransform != null)
        {
            swirlTransform.Rotate(0f, -260f * Time.deltaTime, 0f, Space.Self);
        }
        // 終端付近でコアが自然に溶け始める
        if (t > .78f)
        {
            float d = Mathf.InverseLerp(.78f, 1f, t) * .65f;
            if (coreMat != null && coreMat.HasProperty("_Dissolve")) coreMat.SetFloat("_Dissolve", d);
            if (swirlMat != null && swirlMat.HasProperty("_Dissolve")) swirlMat.SetFloat("_Dissolve", d);
        }

        // 飛翔中の冷気霧トレイル（0.085秒間隔で氷霧リング＋2回に1回Tripo氷晶スパイクが地面から隆起）
        if (elapsed >= nextTrailAt)
        {
            nextTrailAt = elapsed + .085f;
            trailStep++;
            CombatPulse.Create(pos - Vector3.up * .85f, new Color(.58f, .92f, 1f), 3.1f + t * 1.4f, .44f);
            if (trailStep % 2 == 1)
                CustomCombatVfx.SpawnIceSpire(pos, .52f + t * .28f, .72f, false);
            if (catalog != null && catalog.elementHitMagic != null && (int)Element.Ice < catalog.elementHitMagic.Length && catalog.elementHitMagic[(int)Element.Ice] != null)
                Fx.Play(catalog.elementHitMagic[(int)Element.Ice], pos, Quaternion.identity, .85f);
        }

        // 経路上の敵を冷気霧で連続ヒット＆凍結
        if (elapsed >= nextTickAt)
        {
            nextTickAt = elapsed + .12f;
            HitEnemiesInRadius(pos, 3.7f, baseDamage * .30f, 2.6f, false);
        }

        if (t >= 1f) Detonate(pos);
    }

    void HitEnemiesInRadius(Vector3 center, float radius, float dmg, float freezeDur, bool isFinalBlast)
    {
        buffer.Clear();
        buffer.AddRange(Enemy.All);
        float r2 = radius * radius;
        float windMul = caster != null && caster.InWindDomain ? 1.35f : 1f;
        foreach (var enemy in buffer)
        {
            if (enemy == null || enemy.IsDead) continue;
            Vector3 target = enemy.AttackTargetFrom(center);
            Vector3 flat = target - center;
            flat.y = 0f;
            if (flat.sqrMagnitude > r2) continue;

            Vector3 push = isFinalBlast
                ? (flat.sqrMagnitude > .01f ? flat.normalized * 4.2f : forward * 4.2f)
                : forward * 1.5f;

            bool hit;
            if (isFinalBlast || primedOnce.Add(enemy))
                hit = enemy.ApplyElementHit(Element.Ice, dmg * windMul, push, caster, true);
            else
                hit = enemy.TakeHit(dmg * windMul, Element.Ice, push, Element.Ice, DamagePopup.DamageKind.Ultimate);

            if (!hit) continue;
            enemy.Freeze(freezeDur);
            enemy.Chill(4.8f);
            if (enemy.isBoss && !enemy.IsDead && !enemy.IsBroken)
                enemy.DamageBreak(isFinalBlast ? 36f : 12f);
            GameManager.Instance?.AddCombo(1);
        }
    }

    void Detonate(Vector3 pos)
    {
        HitEnemiesInRadius(pos, 6.2f, baseDamage * .88f, 3.4f, true);

        // 飛翔中に残した冷気霧・氷晶パーティクルを親から切り離し、自然な余韻（1.6s）で最後まで溶けきらせる！
        DetachAndLetFade(mistTrailPs, 2.0f);
        DetachAndLetFade(crystalTrailPs, 1.8f);

        Vector3 ground = pos - Vector3.up * 1.0f;
        Color iceCol = ElementUtil.GetColor(Element.Ice);
        if (catalog != null)
        {
            if (catalog.elementSoulGhost != null && (int)Element.Ice < catalog.elementSoulGhost.Length && catalog.elementSoulGhost[(int)Element.Ice] != null)
                Fx.Play(catalog.elementSoulGhost[(int)Element.Ice], pos, Quaternion.identity, 1.20f, 1.35f);
            if (catalog.cfxrSwordCrossHit != null && (int)Element.Ice < catalog.cfxrSwordCrossHit.Length && catalog.cfxrSwordCrossHit[(int)Element.Ice] != null)
                Fx.Play(catalog.cfxrSwordCrossHit[(int)Element.Ice], pos, Quaternion.identity, 1.10f, .70f);
            if (catalog.elementNova != null && (int)Element.Ice < catalog.elementNova.Length && catalog.elementNova[(int)Element.Ice] != null)
                Fx.Play(catalog.elementNova[(int)Element.Ice], ground + Vector3.up * .2f, Quaternion.identity, 1.15f, .95f);
            if (catalog.cfxrFallingStars != null)
                Fx.PlayTinted(catalog.cfxrFallingStars, pos + Vector3.up * .3f, Quaternion.identity, 1.0f, iceCol, .92f, 1.15f);
        }
        // 終端氷爆：3基のTripo氷晶スパイククラウン＋氷結立体魔法陣
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        CustomCombatVfx.SpawnArcaneSigil(ground, iceCol, 1.60f, 1.10f, false, default, 120f);
        CustomCombatVfx.SpawnIceSpire(ground, 1.25f, 1.18f, true);
        CustomCombatVfx.SpawnIceSpire(ground + right * 2.2f + forward * .8f, .88f, 1.04f, false);
        CustomCombatVfx.SpawnIceSpire(ground - right * 2.2f + forward * .8f, .88f, 1.04f, false);
        CombatPulse.Create(ground + Vector3.up * .2f, new Color(.62f, .96f, 1f), 5.2f, .46f);
        CustomCombatVfx.SpawnShockwaveDome(ground, new Color(.56f, .94f, 1f), 4.8f, .44f);
        CustomCombatVfx.SpawnShatterShards(ground, new Color(.68f, .96f, 1f), 14, 4.8f);
        CombatPresentation.StrikeSound(true, 1.0f);
        CameraFollow.ShakeDirectional(forward, .36f, .24f);
        Rumble.Play(.48f, .72f, .22f);

        Destroy(gameObject);
    }

    static void DetachAndLetFade(ParticleSystem ps, float destroyAfter)
    {
        if (ps == null) return;
        ps.transform.SetParent(null, true);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(ps.gameObject, destroyAfter);
    }

    void OnDestroy()
    {
        if (coreMat != null) Destroy(coreMat);
        if (swirlMat != null) Destroy(swirlMat);
    }
}

// =========================================================================
// 2. 雷属性ULT：本物の等身大 BakeMesh 紫電ホログラム残像＋紫レーザー範囲斬撃
// =========================================================================
public sealed class LightningBlinkBlitz : MonoBehaviour
{
    static readonly float[] BlinkBeats = { .25f, .43f, .61f, .79f };
    static readonly Vector2[] FallbackOffsets =
    {
        new Vector2(3.6f, 2.8f),
        new Vector2(-3.8f, 3.6f),
        new Vector2(3.2f, -2.4f),
        new Vector2(-2.6f, 4.4f)
    };

    PlayerCombat caster;
    CharacterController cc;
    Vector3 origin, forward;
    float baseDamage;
    int nextBeat;
    bool finished;
    readonly List<Enemy> buffer = new List<Enemy>(32);
    BattleVfxAudioCatalog catalog;

    public static LightningBlinkBlitz Run(PlayerCombat caster, Vector3 origin, Vector3 forward, float specialDamage)
    {
        var existing = caster.GetComponent<LightningBlinkBlitz>();
        if (existing != null) existing.ForceRestoreAndDestroy();

        var blitz = caster.gameObject.AddComponent<LightningBlinkBlitz>();
        blitz.Init(caster, origin, forward, specialDamage);
        return blitz;
    }

    void Init(PlayerCombat owner, Vector3 startPos, Vector3 dir, float dmg)
    {
        caster = owner;
        cc = owner.GetComponent<CharacterController>();
        origin = startPos;
        forward = dir.sqrMagnitude > .001f ? dir.normalized : Vector3.forward;
        baseDamage = dmg;
        catalog = BattleVfxAudioCatalog.Load();
    }

    void Update()
    {
        if (finished || caster == null || caster.IsDead)
        {
            ForceRestoreAndDestroy();
            return;
        }

        if (!caster.IsUltimateWindup || caster.UltimateElement != Element.Lightning)
        {
            FinishFinalJudgment();
            return;
        }

        float p = caster.UltimateWindupProgress;
        while (nextBeat < BlinkBeats.Length && p >= BlinkBeats[nextBeat])
        {
            ExecuteBlinkSlash(nextBeat);
            nextBeat++;
        }
    }

    void ExecuteBlinkSlash(int beat)
    {
        Vector3 prevPos = caster.transform.position;
        Vector3 targetPos = PickBlinkTarget(beat);
        Color violet = ElementUtil.GetColor(Element.Lightning);

        // 1) カプセル棒人間を完全廃止 → 実際のプレイヤーモデルポーズを BakeMesh した本物の紫電フレネル溶解残像！
        CustomCombatVfx.SpawnCharacterAfterimage(caster.transform, violet, .72f);

        // 2) 移動軌跡の紫レーザー閃光
        ElementUltimates.SpawnVioletLaserSlash(prevPos + Vector3.up * 1.1f, targetPos + Vector3.up * 1.1f, .40f, .36f);

        // 3) プレイヤーを安全に瞬間移動
        TeleportPlayer(targetPos, origin);

        // 4) 空間を切り裂く3D紫レーザー＋流動ノイズ三日月斬撃＋紫回転斬り
        Vector3 slashCenter = Vector3.Lerp(origin, targetPos, .5f);
        Vector3 slashDir = targetPos - prevPos; slashDir.y = 0f;
        slashDir = slashDir.sqrMagnitude > .01f ? slashDir.normalized : forward;
        Vector3 right = Vector3.Cross(Vector3.up, slashDir).normalized;

        ElementUltimates.SpawnVioletLaserSlash(
            slashCenter - right * 4.8f + Vector3.up * (1.7f + (beat % 2) * .6f),
            slashCenter + right * 4.8f + Vector3.up * (.6f + ((beat + 1) % 2) * .8f), .32f, .36f);
        ElementUltimates.SpawnVioletLaserSlash(
            targetPos - slashDir * 3.5f + Vector3.up * 2.0f,
            targetPos + slashDir * 4.0f + Vector3.up * .4f, .28f, .34f);

        CustomCombatVfx.SpawnCrescentWave(targetPos, slashDir, violet, 3.0f, beat % 2 == 0 ? 14f : -14f, 2.2f, .26f);
        CustomCombatVfx.SpawnThunderLance(slashCenter, .92f, .64f, 18f);
        CombatPulse.Create(targetPos + Vector3.up * .35f, violet, 3.8f, .30f);

        if (catalog != null)
        {
            if (catalog.cfxrSwordCrossHit != null && (int)Element.Lightning < catalog.cfxrSwordCrossHit.Length && catalog.cfxrSwordCrossHit[(int)Element.Lightning] != null)
                Fx.PlayTinted(catalog.cfxrSwordCrossHit[(int)Element.Lightning], slashCenter + Vector3.up * 1.1f, Quaternion.identity, .90f, violet, .96f, .60f);
            if (catalog.elementShiftWhirlwind != null && (int)Element.Lightning < catalog.elementShiftWhirlwind.Length && catalog.elementShiftWhirlwind[(int)Element.Lightning] != null)
                Fx.Play(catalog.elementShiftWhirlwind[(int)Element.Lightning], targetPos + Vector3.up * 1.0f, Quaternion.LookRotation(slashDir), 1.15f, .65f);
            if (catalog.elementSwordSpin != null && (int)Element.Lightning < catalog.elementSwordSpin.Length && catalog.elementSwordSpin[(int)Element.Lightning] != null)
                Fx.Play(catalog.elementSwordSpin[(int)Element.Lightning], targetPos + Vector3.up * 1.05f, Quaternion.LookRotation(slashDir), 1.05f, .62f);
        }

        DealAoEHit(origin, 9.2f, baseDamage * .26f, false);

        CombatPresentation.StrikeSound(true, .88f);
        CameraFollow.ShakeDirectional(slashDir, .22f, .14f);
        Rumble.Play(.25f, .58f, .10f);
    }

    public void FinishFinalJudgment()
    {
        if (finished) return;
        finished = true;

        if (caster != null && !caster.IsDead)
        {
            Color violet = ElementUtil.GetColor(Element.Lightning);
            Vector3 from = caster.transform.position;
            CustomCombatVfx.SpawnCharacterAfterimage(caster.transform, violet, .78f);
            ElementUltimates.SpawnVioletLaserSlash(from + Vector3.up * 1.1f, origin + Vector3.up * 1.1f, .44f, .42f);
            TeleportPlayer(origin, origin + forward * 3f);
            caster.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            ElementUltimates.SpawnVioletLaserSlash(origin - right * 6.0f + Vector3.up * 2.8f, origin + right * 6.0f + Vector3.up * .5f, .48f, .46f);
            ElementUltimates.SpawnVioletLaserSlash(origin + right * 6.0f + Vector3.up * 2.8f, origin - right * 6.0f + Vector3.up * .5f, .48f, .46f);
            ElementUltimates.SpawnVioletLaserSlash(origin - forward * 5.2f + Vector3.up * 2.2f, origin + forward * 6.2f + Vector3.up * .6f, .42f, .42f);

            if (catalog != null)
            {
                if (catalog.elementSoulGhost != null && (int)Element.Lightning < catalog.elementSoulGhost.Length && catalog.elementSoulGhost[(int)Element.Lightning] != null)
                    Fx.Play(catalog.elementSoulGhost[(int)Element.Lightning], origin + Vector3.up * 1.1f, Quaternion.identity, 1.25f, 1.40f);
                if (catalog.lightningUltExplosion != null)
                    Fx.Play(catalog.lightningUltExplosion, origin + Vector3.up * .85f, Quaternion.identity, 1.15f, 1.15f);
                if (catalog.elementNova != null && (int)Element.Lightning < catalog.elementNova.Length && catalog.elementNova[(int)Element.Lightning] != null)
                    Fx.Play(catalog.elementNova[(int)Element.Lightning], origin + Vector3.up * .25f, Quaternion.identity, 1.25f, 1.00f);
                if (catalog.cfxrSparksRain != null)
                    Fx.PlayTinted(catalog.cfxrSparksRain, origin + Vector3.up * 2.0f, Quaternion.identity, 1.15f, violet, .96f, 1.20f);
            }

            // 終劇：3本の特大紫雷槍が周囲へ同時降臨＋特大紫雷立体魔法陣（雷カラー厳守）
            CustomCombatVfx.SpawnArcaneSigil(origin, violet, 1.78f, 1.12f, false, default, -220f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 lancePos = origin + (Quaternion.Euler(0f, i * 120f + 30f, 0f) * forward) * 3.1f;
                CustomCombatVfx.SpawnThunderLance(lancePos, 1.22f, .96f, 12f);
            }
            CustomCombatVfx.SpawnShockwaveDome(origin, violet, 6.2f, .44f);
            CombatPulse.Create(origin + Vector3.up * .25f, violet, 6.8f, .42f);

            DealAoEHit(origin, 9.8f, baseDamage * .96f, true);
            DamagePopup.SpawnText(origin + Vector3.up * 2.5f, UiLanguage.Pick("雷迅・紫電乱舞！", "VIOLET THUNDER BLITZ!"), new Color(.88f, .62f, 1f), true);
            CombatPresentation.StrikeSound(true, 1.0f);
            CameraFollow.Shake(.42f, .26f);
            Rumble.Play(.62f, .86f, .26f);
        }

        Destroy(this);
    }

    void ForceRestoreAndDestroy()
    {
        if (!finished && caster != null)
            TeleportPlayer(origin, origin + forward * 3f);
        finished = true;
        Destroy(this);
    }

    Vector3 PickBlinkTarget(int beat)
    {
        buffer.Clear();
        for (int i = 0; i < Enemy.All.Count; i++)
        {
            var e = Enemy.All[i];
            if (e == null || e.IsDead) continue;
            Vector3 d = e.transform.position - origin; d.y = 0f;
            if (d.sqrMagnitude <= 8.8f * 8.8f) buffer.Add(e);
        }

        Vector3 desired;
        if (buffer.Count > 0)
        {
            Enemy pick = buffer[beat % buffer.Count];
            Vector3 radial = Vector3.ProjectOnPlane(pick.transform.position - origin, Vector3.up);
            Vector3 dir = radial.sqrMagnitude > .1f ? radial.normalized : Quaternion.Euler(0f, beat * 95f, 0f) * forward;
            desired = pick.transform.position + dir * 1.45f;
        }
        else
        {
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector2 off = FallbackOffsets[beat % FallbackOffsets.Length];
            desired = origin + right * off.x + forward * off.y;
        }

        Vector3 delta = Vector3.ProjectOnPlane(desired - origin, Vector3.up);
        float dist = delta.magnitude;
        if (dist > .1f)
        {
            float clear = ArenaGeometry.ClearDistance(origin + Vector3.up * .85f, delta / dist, dist, .45f);
            desired = origin + (delta / dist) * Mathf.Max(0f, clear - .2f);
        }
        if (ArenaGeometry.SampleMeadowFloor(desired, out var floor))
            desired.y = floor.point.y;
        else
            desired.y = origin.y;
        return desired;
    }

    void TeleportPlayer(Vector3 dest, Vector3 lookAt)
    {
        if (caster == null) return;
        bool hadCc = cc != null && cc.enabled;
        if (hadCc) cc.enabled = false;
        caster.transform.position = dest;
        Vector3 look = Vector3.ProjectOnPlane(lookAt - dest, Vector3.up);
        if (look.sqrMagnitude > .01f)
            caster.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
        if (hadCc) cc.enabled = true;
    }

    void DealAoEHit(Vector3 center, float radius, float dmg, bool finalBurst)
    {
        buffer.Clear();
        buffer.AddRange(Enemy.All);
        float r2 = radius * radius;
        float windMul = caster != null && caster.InWindDomain ? 1.35f : 1f;
        Color violet = ElementUtil.GetColor(Element.Lightning);
        int arcs = 0;

        foreach (var enemy in buffer)
        {
            if (enemy == null || enemy.IsDead) continue;
            Vector3 target = enemy.AttackTargetFrom(center);
            Vector3 flat = target - center; flat.y = 0f;
            if (flat.sqrMagnitude > r2) continue;

            Vector3 knock = finalBurst
                ? (flat.sqrMagnitude > .01f ? flat.normalized * 4.6f : forward * 4.6f)
                : Vector3.zero;
            bool ok = finalBurst
                ? enemy.ApplyElementHit(Element.Lightning, dmg * windMul, knock, caster, true)
                : enemy.TakeHit(dmg * windMul, Element.Lightning, knock, Element.Lightning, DamagePopup.DamageKind.Ultimate);
            if (!ok) continue;

            if (!enemy.isBoss) enemy.Interrupt(finalBurst ? .68f : .45f);
            else if (!enemy.IsDead && !enemy.IsBroken) enemy.DamageBreak(finalBurst ? 32f : 10f);

            GameManager.Instance?.AddCombo(1);
            if (arcs < 5)
            {
                arcs++;
                CombatPresentation.LightningArc(caster.transform.position + Vector3.up * 1.1f, target + Vector3.up * 1.0f, violet);
            }
        }
    }
}

// =========================================================================
// 3. 風属性ULT：AAA フレネル流動風壁＋螺旋上昇光粒パーティクル＋エリア自己強化
// =========================================================================
public sealed class WindDomainField : MonoBehaviour
{
    public static WindDomainField Active { get; private set; }
    public static bool HasActive => Active != null && Active.remaining > 0f;
    public static float Remaining => Active != null ? Mathf.Max(0f, Active.remaining) : 0f;
    public static bool IsInside(Vector3 worldPos)
    {
        if (!HasActive) return false;
        Vector3 d = worldPos - Active.center;
        d.y = 0f;
        return d.sqrMagnitude <= Active.radius * Active.radius;
    }

    public static void ClearActive()
    {
        if (Active != null)
        {
            Destroy(Active.gameObject);
            Active = null;
        }
    }

    PlayerCombat caster;
    Vector3 center;
    float radius = 8.5f;
    float duration = 10f;
    float remaining;
    float nextBuffPulseAt, nextWindSlashTickAt;

    Transform wallTransform;
    Material wallMat;
    LineRenderer perimeterRing;
    ParticleSystem windMotesPs;
    readonly List<GameObject> attachedVfx = new List<GameObject>();
    readonly List<Enemy> buffer = new List<Enemy>(32);
    TripoWindDomainCore domainCore;
    bool domainFadeTriggered;

    public static WindDomainField Deploy(Vector3 origin, PlayerCombat owner, float duration = 10f, float radius = 8.5f)
    {
        ClearActive();

        Vector3 ground = origin;
        if (ArenaGeometry.SampleMeadowFloor(origin, out var floor))
            ground.y = floor.point.y + .06f;

        var go = new GameObject("AAA Wind Sanctuary Domain");
        go.transform.position = ground;
        var field = go.AddComponent<WindDomainField>();
        field.Init(ground, owner, duration, radius);
        Active = field;
        return field;
    }

    void Init(Vector3 ground, PlayerCombat owner, float dur, float rad)
    {
        center = ground;
        caster = owner;
        duration = dur;
        remaining = dur;
        radius = rad;

        Color windCol = ElementUtil.GetColor(Element.Wind);
        Color windCore = new Color(.78f, 1f, .88f, 1f);

        var catalog = BattleVfxAudioCatalog.Load();
        if (catalog != null)
        {
            // 敵の視界を白飛びさせない上品な半透明＆適正サイズで多層合成
            if (catalog.windDomainField != null)
                attachedVfx.Add(Fx.PlayAttached(catalog.windDomainField, transform, Vector3.up * .10f, radius * .25f, null, 0f, .62f));
            if (catalog.windDomainCircle != null)
                attachedVfx.Add(Fx.PlayAttached(catalog.windDomainCircle, transform, Vector3.up * .12f, radius * .28f, null, 0f, .70f));
            if (catalog.cfxrWindRunicAura != null)
                attachedVfx.Add(Fx.PlayAttached(catalog.cfxrWindRunicAura, transform, Vector3.up * .14f, radius * .14f, windCol, .92f, .30f));
            if (catalog.cfxrWindTrails != null)
                attachedVfx.Add(Fx.PlayAttached(catalog.cfxrWindTrails, transform, Vector3.up * .85f, radius * .15f, windCol, .85f, .52f));
            if (catalog.cfxrWindLeavesShield != null)
                attachedVfx.Add(Fx.PlayAttached(catalog.cfxrWindLeavesShield, transform, Vector3.up * .95f, radius * .16f, null, 0f, .80f));
            if (catalog.elementSoulGhost != null && (int)Element.Wind < catalog.elementSoulGhost.Length && catalog.elementSoulGhost[(int)Element.Wind] != null)
                Fx.Play(catalog.elementSoulGhost[(int)Element.Wind], ground + Vector3.up * 1.1f, Quaternion.identity, 1.15f, 1.30f);
            if (catalog.elementNova != null && (int)Element.Wind < catalog.elementNova.Length && catalog.elementNova[(int)Element.Wind] != null)
                Fx.Play(catalog.elementNova[(int)Element.Wind], ground + Vector3.up * .25f, Quaternion.identity, 1.10f, .95f);
        }

        // 1) 外周の AAA フレネル流動風カーテン壁（正面は透けて奥が見え、輪郭だけに風筋が流れる）
        var wall = new GameObject("AAA Wind Wall Curtain");
        wall.transform.SetParent(transform, false);
        wall.transform.localScale = new Vector3(radius, 2.8f, radius);
        wall.AddComponent<MeshFilter>().sharedMesh = ElementUltimates.GetCylinderWallMesh();
        wallMat = CustomCombatVfx.CreateEnergyMaterial(windCol, windCore, 1.65f, .34f, 1.9f,
            new Vector2(8.0f, 2.2f), new Vector2(1.4f, -.95f), true);
        var wmr = wall.AddComponent<MeshRenderer>();
        wmr.sharedMaterial = wallMat;
        wmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        wallTransform = wall.transform;

        // 2) 足元の繊細なソフトグロー境界リング
        var ringGo = new GameObject("AAA Wind Perimeter Ring");
        ringGo.transform.SetParent(transform, false);
        perimeterRing = ringGo.AddComponent<LineRenderer>();
        perimeterRing.sharedMaterial = CustomCombatVfx.GetSoftGlowMaterial();
        perimeterRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        perimeterRing.loop = true;
        perimeterRing.useWorldSpace = false;
        perimeterRing.positionCount = 56;
        perimeterRing.startWidth = .20f;
        perimeterRing.endWidth = .20f;
        perimeterRing.startColor = new Color(.48f, 1f, .76f, .78f);
        perimeterRing.endColor = new Color(.48f, 1f, .76f, .78f);
        for (int i = 0; i < 56; i++)
        {
            float a = (i / 56f) * Mathf.PI * 2f;
            perimeterRing.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, .12f, Mathf.Sin(a) * radius));
        }

        // 3) 安っぽい単色ひし形板24枚を廃止 → 領域内を螺旋上昇する柔らかな光粒＆風花 ParticleSystem（滞在 1.8〜2.6s）
        windMotesPs = CreateWindMotesParticles(transform, radius, windCol);

        // 展開瞬間の風ドーム＋中央の常駐3D翠風サイクロン＆翠風魔法陣＋戦術ガイド
        var coreGo = CustomCombatVfx.AttachWindDomainCore(transform, radius);
        if (coreGo != null) domainCore = coreGo.GetComponent<TripoWindDomainCore>();
        CustomCombatVfx.SpawnWindCyclone(ground, 1.38f, 1.08f, 3);
        CustomCombatVfx.SpawnShockwaveDome(ground, new Color(.42f, .98f, .70f), radius, .48f);
        CombatPulse.Create(ground + Vector3.up * .25f, new Color(.42f, .98f, .70f), radius, .46f);
        DamagePopup.SpawnText(ground + Vector3.up * 2.2f,
            UiLanguage.Pick("風領域 展開！", "WIND DOMAIN!"),
            new Color(.52f, 1f, .76f), true);
        HUD.ShowTacticalGuide(
            "風領域を展開！ エリア内で攻撃力+35%・攻撃速度+35%・移動+25%・HP継続回復！",
            "WIND DOMAIN ACTIVE! Inside: ATK +35%, ATK SPD +35%, Move +25%, HP Regen!",
            4.5f);
    }

    static ParticleSystem CreateWindMotesParticles(Transform parent, float radius, Color windCol)
    {
        var go = new GameObject("AAA Wind Sanctuary Motes");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.35f, .95f);
        main.startSize = new ParticleSystem.MinMaxCurve(.14f, .34f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(.56f, 1f, .78f, .88f),
            new Color(1f, .88f, .52f, .82f)); // エメラルド＋秋葉ゴールド
        main.gravityModifier = -.08f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 96;

        var emission = ps.emission;
        emission.rateOverTime = 26f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius * .96f;
        shape.radiusThickness = .82f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.orbitalY = new ParticleSystem.MinMaxCurve(.65f); // 領域内を優雅に螺旋旋回！
        vel.y = new ParticleSystem.MinMaxCurve(1.1f);

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(windCol, 0f), new GradientColorKey(new Color(.95f, .96f, .68f), .5f), new GradientColorKey(windCol, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.82f, .18f), new GradientAlphaKey(.70f, .72f), new GradientAlphaKey(0f, 1f) });
        colLife.color = new ParticleSystem.MinMaxGradient(g);

        var pr = ps.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.sharedMaterial = CustomCombatVfx.GetSoftGlowMaterial();
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    void Update()
    {
        if (SettingsMenu.BlocksGameplay) return;
        remaining -= Time.deltaTime;
        if (remaining <= 0f)
        {
            if (Active == this) Active = null;
            Destroy(gameObject);
            return;
        }

        float fade = remaining < 1.3f ? Mathf.Clamp01(remaining / 1.3f) : 1f;
        if (!domainFadeTriggered && remaining <= 1.3f)
        {
            domainFadeTriggered = true;
            if (windMotesPs != null) windMotesPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            for (int i = 0; i < attachedVfx.Count; i++)
                Fx.TriggerFadeOut(attachedVfx[i], 1.25f);
        }
        float pulse = .88f + .12f * Mathf.Sin(Time.time * 4.0f);

        if (domainCore != null) domainCore.SetFade(fade);
        if (wallTransform != null && wallMat != null)
        {
            wallTransform.Rotate(0f, 22f * Time.deltaTime, 0f);
            if (wallMat.HasProperty("_Alpha")) wallMat.SetFloat("_Alpha", .34f * fade * pulse);
            if (wallMat.HasProperty("_Dissolve")) wallMat.SetFloat("_Dissolve", 1f - fade);
        }
        if (perimeterRing != null)
        {
            Color rc = new Color(.48f, 1f, .76f, .78f * fade);
            perimeterRing.startColor = rc;
            perimeterRing.endColor = rc;
        }

        // プレイヤーが領域内にいる間、足元に柔らかなエメラルドオーラ
        if (caster != null && !caster.IsDead && IsInside(caster.transform.position) && Time.time >= nextBuffPulseAt)
        {
            nextBuffPulseAt = Time.time + .95f;
            CombatPulse.Create(caster.transform.position + Vector3.up * .16f, new Color(.45f, 1f, .74f), 1.9f, .46f);
        }

        if (Time.time >= nextWindSlashTickAt)
        {
            nextWindSlashTickAt = Time.time + 2.0f;
            buffer.Clear();
            buffer.AddRange(Enemy.All);
            float r2 = radius * radius;
            foreach (var enemy in buffer)
            {
                if (enemy == null || enemy.IsDead) continue;
                Vector3 d = enemy.transform.position - center; d.y = 0f;
                if (d.sqrMagnitude > r2) continue;
                enemy.TakeHit(22f, Element.Wind, Vector3.zero, Element.Wind, DamagePopup.DamageKind.DoT);
                enemy.PullToward(center, 1.4f);
            }
        }
    }

    void OnDestroy()
    {
        if (Active == this) Active = null;
        if (wallMat != null) Destroy(wallMat);
    }
}
