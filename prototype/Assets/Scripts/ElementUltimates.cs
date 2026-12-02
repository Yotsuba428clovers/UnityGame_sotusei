using System.Collections.Generic;
using UnityEngine;

// 属性別ULTの専用ロジック＆3Dビジュアル群
// ・氷（FrostMistOrb）       ：前方に冷気霧の属性弾を発射し、経路の敵を凍結させ終端で氷霧爆発
// ・雷（LightningBlinkBlitz）：カットイン中に瞬間移動・紫残像・紫レーザー範囲斬撃を連発し終劇雷撃
// ・風（WindDomainField）    ：エメラルドの風領域を展開し、エリア内にいるプレイヤーを大幅自己強化
public static class ElementUltimates
{
    static Material alphaMat;
    static Material additiveMat;
    static Mesh cylinderWallMesh;
    static Mesh leafDiamondMesh;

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
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (additive) mat.EnableKeyword("_BLENDMODE_ADD");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return mat;
    }

    internal static Material GetAlphaMat()
    {
        if (alphaMat != null) return alphaMat;
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        alphaMat = ConfigureUrpTransparent(new Material(shader) { name = "ElementUlt_Alpha" }, false);
        return alphaMat;
    }

    internal static Material GetAdditiveMat()
    {
        if (additiveMat != null) return additiveMat;
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        additiveMat = ConfigureUrpTransparent(new Material(shader) { name = "ElementUlt_Additive" }, true);
        return additiveMat;
    }

    internal static Mesh GetCylinderWallMesh()
    {
        if (cylinderWallMesh != null) return cylinderWallMesh;
        const int segs = 40;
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
            float wave = .65f + .35f * Mathf.Sin(t * Mathf.PI * 6f);
            colors[vi] = new Color(1f, 1f, 1f, .52f * wave);
            colors[vi + 1] = new Color(1f, 1f, 1f, 0f);
            uvs[vi] = new Vector2(t * 4f, 0f);
            uvs[vi + 1] = new Vector2(t * 4f, 1f);
            if (i < segs)
            {
                int ti = i * 6;
                tris[ti] = vi; tris[ti + 1] = vi + 1; tris[ti + 2] = vi + 2;
                tris[ti + 3] = vi + 2; tris[ti + 4] = vi + 1; tris[ti + 5] = vi + 3;
            }
        }
        cylinderWallMesh = new Mesh { name = "WindDomainWallMesh" };
        cylinderWallMesh.vertices = verts;
        cylinderWallMesh.colors = colors;
        cylinderWallMesh.uv = uvs;
        cylinderWallMesh.triangles = tris;
        cylinderWallMesh.RecalculateNormals();
        cylinderWallMesh.RecalculateBounds();
        return cylinderWallMesh;
    }

    internal static Mesh GetLeafDiamondMesh()
    {
        if (leafDiamondMesh != null) return leafDiamondMesh;
        var verts = new[]
        {
            new Vector3(0f, .24f, 0f),
            new Vector3(-.12f, 0f, .04f),
            new Vector3(.12f, 0f, -.04f),
            new Vector3(0f, -.24f, 0f)
        };
        var tris = new[] { 0, 1, 2, 2, 1, 3 };
        var cols = new[]
        {
            new Color(1f, 1f, 1f, 1f),
            new Color(.9f, 1f, .95f, .9f),
            new Color(.9f, 1f, .95f, .9f),
            new Color(.75f, 1f, .85f, .6f)
        };
        leafDiamondMesh = new Mesh { name = "WindLeafDiamond" };
        leafDiamondMesh.vertices = verts;
        leafDiamondMesh.triangles = tris;
        leafDiamondMesh.colors = cols;
        leafDiamondMesh.RecalculateNormals();
        leafDiamondMesh.RecalculateBounds();
        return leafDiamondMesh;
    }

    internal static void SetMatColor(Material mat, Color color)
    {
        if (mat == null) return;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
    }

    internal static void SpawnVioletLaserSlash(Vector3 start, Vector3 end, float width = .34f, float lifetime = .24f)
    {
        var go = new GameObject("Violet Ult Laser");
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = GetAdditiveMat();
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.positionCount = 4;
        line.startWidth = width;
        line.endWidth = width * .45f;
        line.startColor = new Color(.88f, .52f, 1f, 1f);
        line.endColor = new Color(.62f, .22f, 1f, .85f);
        line.SetPosition(0, start);
        line.SetPosition(1, Vector3.Lerp(start, end, .33f) + Random.insideUnitSphere * .18f);
        line.SetPosition(2, Vector3.Lerp(start, end, .66f) + Random.insideUnitSphere * .18f);
        line.SetPosition(3, end);

        var coreGo = new GameObject("Violet Laser Core");
        coreGo.transform.SetParent(go.transform, false);
        var core = coreGo.AddComponent<LineRenderer>();
        core.sharedMaterial = GetAdditiveMat();
        core.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        core.positionCount = 2;
        core.startWidth = width * .36f;
        core.endWidth = width * .16f;
        core.startColor = Color.white;
        core.endColor = new Color(.96f, .84f, 1f, .95f);
        core.SetPosition(0, start);
        core.SetPosition(1, end);

        go.AddComponent<LaserFadeRunner>().Init(line, core, lifetime);
    }

    sealed class LaserFadeRunner : MonoBehaviour
    {
        LineRenderer outer, inner;
        float life, age;
        float w0, w1;

        public void Init(LineRenderer o, LineRenderer i, float duration)
        {
            outer = o; inner = i; life = Mathf.Max(.05f, duration);
            w0 = o.startWidth; w1 = i.startWidth;
        }

        void Update()
        {
            age += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(age / life);
            float remain = 1f - Ease.OutQuad(t);
            if (outer != null)
            {
                outer.startWidth = w0 * remain;
                outer.endWidth = w0 * .45f * remain;
                outer.startColor = new Color(.88f, .52f, 1f, remain);
                outer.endColor = new Color(.62f, .22f, 1f, remain * .8f);
            }
            if (inner != null)
            {
                inner.startWidth = w1 * remain;
                inner.endWidth = w1 * .16f * remain;
                inner.startColor = new Color(1f, 1f, 1f, remain);
                inner.endColor = new Color(.96f, .84f, 1f, remain);
            }
            if (age >= life) Destroy(gameObject);
        }
    }
}

// =========================================================================
// 1. 氷属性ULT：前方に冷気霧の属性弾を発射（動画2準拠）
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

    Transform coreTransform, shellTransform;
    readonly List<Material> ownedMats = new List<Material>();
    BattleVfxAudioCatalog catalog;

    public static FrostMistOrb Spawn(PlayerCombat caster, Vector3 origin, Vector3 forward, float specialDamage)
    {
        Vector3 dir = Vector3.ProjectOnPlane(forward, Vector3.up);
        dir = dir.sqrMagnitude > .001f ? dir.normalized : Vector3.forward;
        float clear = ArenaGeometry.ClearDistance(origin + Vector3.up * 1.0f, dir, 16f, .55f);
        float dist = Mathf.Clamp(clear - .35f, 3.2f, 16f);

        var go = new GameObject("Frost Mist Elemental Orb");
        go.transform.position = origin + Vector3.up * 1.15f + dir * 1.15f;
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
        duration = Mathf.Lerp(.48f, .92f, Mathf.InverseLerp(3.2f, 16f, dist));
        baseDamage = dmg;
        catalog = BattleVfxAudioCatalog.Load();

        // 内核：冷光アイスブルーの球体
        var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        core.name = "Frost Core";
        Destroy(core.GetComponent<Collider>());
        core.transform.SetParent(transform, false);
        core.transform.localScale = Vector3.one * 1.35f;
        var coreMat = new Material(ElementUltimates.GetAdditiveMat());
        ElementUltimates.SetMatColor(coreMat, new Color(.78f, .97f, 1f, .95f));
        var cmr = core.GetComponent<MeshRenderer>();
        cmr.sharedMaterial = coreMat;
        cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ownedMats.Add(coreMat);
        coreTransform = core.transform;

        // 外殻：冷気の霧ドーム（大きく柔らかい半透明の氷霧オーラ）
        var mist = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        mist.name = "Frost Mist Aura";
        Destroy(mist.GetComponent<Collider>());
        mist.transform.SetParent(transform, false);
        mist.transform.localScale = new Vector3(2.85f, 2.35f, 3.35f);
        var mistMat = new Material(ElementUltimates.GetAlphaMat());
        ElementUltimates.SetMatColor(mistMat, new Color(.44f, .84f, 1f, .38f));
        var mmr = mist.GetComponent<MeshRenderer>();
        mmr.sharedMaterial = mistMat;
        mmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ownedMats.Add(mistMat);
        shellTransform = mist.transform;

        // 回転する氷霧の帯リング×2
        for (int i = 0; i < 2; i++)
        {
            var ring = new GameObject("Frost Ring " + i);
            ring.transform.SetParent(mist.transform, false);
            ring.transform.localRotation = Quaternion.Euler(i == 0 ? 74f : -68f, i * 45f, 0f);
            ring.transform.localScale = new Vector3(.62f, .24f, .62f);
            ring.AddComponent<MeshFilter>().sharedMesh = ElementUltimates.GetCylinderWallMesh();
            var rMat = new Material(ElementUltimates.GetAdditiveMat());
            ElementUltimates.SetMatColor(rMat, new Color(.65f, .94f, 1f, .72f));
            var rmr = ring.AddComponent<MeshRenderer>();
            rmr.sharedMaterial = rMat;
            rmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ownedMats.Add(rMat);
        }

        // 発射瞬間の氷霧ノヴァ＋水平水氷斬撃（適正サイズ・爆破なし・滑らかフェードアウト）
        CombatPulse.Create(origin - Vector3.up * .75f, new Color(.52f, .92f, 1f), 3.6f, .34f);
        CustomCombatVfx.SpawnCrescentWave(origin - Vector3.up * .95f, forward, new Color(.56f, .94f, 1f), 2.7f, 0f, 2.8f, .30f);
        if (catalog != null)
        {
            Quaternion look = Quaternion.LookRotation(forward);
            if (catalog.namuElementSlash != null && (int)Element.Ice < catalog.namuElementSlash.Length && catalog.namuElementSlash[(int)Element.Ice] != null)
                Fx.Play(catalog.namuElementSlash[(int)Element.Ice], origin, look, .95f, .65f);
            if (catalog.cfxrSwordSpiral != null && (int)Element.Ice < catalog.cfxrSwordSpiral.Length && catalog.cfxrSwordSpiral[(int)Element.Ice] != null)
                Fx.Play(catalog.cfxrSwordSpiral[(int)Element.Ice], origin, look, 1.05f, .70f);
            if (catalog.elementNova != null && (int)Element.Ice < catalog.elementNova.Length && catalog.elementNova[(int)Element.Ice] != null)
                Fx.Play(catalog.elementNova[(int)Element.Ice], origin, look, .95f, .85f);
        }

        DamagePopup.SpawnText(origin + Vector3.up * 1.4f, UiLanguage.Pick("氷霧弾 発射！", "FROST MIST ORB!"), new Color(.68f, .96f, 1f), true);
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
            float pulse = 1.25f + Mathf.Sin(elapsed * 22f) * .16f;
            coreTransform.localScale = Vector3.one * pulse;
            coreTransform.Rotate(0f, 260f * Time.deltaTime, 120f * Time.deltaTime);
        }
        if (shellTransform != null)
        {
            float grow = Mathf.Lerp(.85f, 1.38f, t);
            shellTransform.localScale = new Vector3(2.85f * grow, 2.35f * grow, 3.35f * grow);
            shellTransform.Rotate(0f, -190f * Time.deltaTime, 85f * Time.deltaTime);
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
                ? (flat.sqrMagnitude > .01f ? flat.normalized * 4.4f : forward * 4.4f)
                : forward * 1.6f;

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

        Vector3 ground = pos - Vector3.up * 1.0f;
        Color iceCol = ElementUtil.GetColor(Element.Ice);
        if (catalog != null)
        {
            if (catalog.elementSoulGhost != null && (int)Element.Ice < catalog.elementSoulGhost.Length && catalog.elementSoulGhost[(int)Element.Ice] != null)
                Fx.Play(catalog.elementSoulGhost[(int)Element.Ice], pos, Quaternion.identity, 1.25f, 1.30f);
            if (catalog.cfxrSwordCrossHit != null && (int)Element.Ice < catalog.cfxrSwordCrossHit.Length && catalog.cfxrSwordCrossHit[(int)Element.Ice] != null)
                Fx.Play(catalog.cfxrSwordCrossHit[(int)Element.Ice], pos, Quaternion.identity, 1.15f, .70f);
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
        CameraFollow.ShakeDirectional(forward, .38f, .26f);
        Rumble.Play(.48f, .72f, .22f);

        Destroy(gameObject);
    }

    void OnDestroy()
    {
        for (int i = 0; i < ownedMats.Count; i++)
            if (ownedMats[i] != null) Destroy(ownedMats[i]);
    }
}

// =========================================================================
// 2. 雷属性ULT：カットイン中に瞬間移動・紫残像・紫レーザー範囲斬撃（動画1準拠）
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

        // 1) 瞬間移動前の位置に紫発光残像（ゴーストシルエット）を残す
        SpawnVioletAfterimage(prevPos, caster.transform.rotation);

        // 2) 移動元→移動先を結ぶ太い紫モーションブラー閃光＆レーザー斬撃
        ElementUltimates.SpawnVioletLaserSlash(prevPos + Vector3.up * 1.1f, targetPos + Vector3.up * 1.1f, .46f, .32f);

        // 3) プレイヤーを安全に瞬間移動させ、中心・敵の方へ向ける
        TeleportPlayer(targetPos, origin);

        // 4) アリーナ空間を縦横無尽に切り裂く3D紫レーザー斬撃網＋紫回転斬り
        Color violet = ElementUtil.GetColor(Element.Lightning);
        Vector3 slashCenter = Vector3.Lerp(origin, targetPos, .5f);
        Vector3 slashDir = (targetPos - prevPos); slashDir.y = 0f;
        slashDir = slashDir.sqrMagnitude > .01f ? slashDir.normalized : forward;
        Vector3 right = Vector3.Cross(Vector3.up, slashDir).normalized;

        ElementUltimates.SpawnVioletLaserSlash(
            slashCenter - right * 5.2f + Vector3.up * (1.8f + (beat % 2) * .7f),
            slashCenter + right * 5.2f + Vector3.up * (.6f + ((beat + 1) % 2) * .9f), .38f, .34f);
        ElementUltimates.SpawnVioletLaserSlash(
            targetPos - slashDir * 3.8f + Vector3.up * 2.2f,
            targetPos + slashDir * 4.4f + Vector3.up * .4f, .34f, .30f);

        CustomCombatVfx.SpawnCrescentWave(targetPos, slashDir, violet, 3.0f, beat % 2 == 0 ? 14f : -14f, 2.2f, .26f);
        CustomCombatVfx.SpawnThunderLance(slashCenter, .92f, .64f, 18f);
        CombatPulse.Create(targetPos + Vector3.up * .35f, violet, 3.8f, .30f);

        if (catalog != null)
        {
            if (catalog.cfxrSwordCrossHit != null && (int)Element.Lightning < catalog.cfxrSwordCrossHit.Length && catalog.cfxrSwordCrossHit[(int)Element.Lightning] != null)
                Fx.PlayTinted(catalog.cfxrSwordCrossHit[(int)Element.Lightning], slashCenter + Vector3.up * 1.1f, Quaternion.identity, .95f, violet, .96f, .58f);
            if (catalog.elementShiftWhirlwind != null && (int)Element.Lightning < catalog.elementShiftWhirlwind.Length && catalog.elementShiftWhirlwind[(int)Element.Lightning] != null)
                Fx.Play(catalog.elementShiftWhirlwind[(int)Element.Lightning], targetPos + Vector3.up * 1.0f, Quaternion.LookRotation(slashDir), 1.15f, .65f);
            if (catalog.elementSwordSpin != null && (int)Element.Lightning < catalog.elementSwordSpin.Length && catalog.elementSwordSpin[(int)Element.Lightning] != null)
                Fx.Play(catalog.elementSwordSpin[(int)Element.Lightning], targetPos + Vector3.up * 1.05f, Quaternion.LookRotation(slashDir), 1.05f, .62f);
        }

        // 5) カットイン中の範囲雷斬撃ヒット（9.2m 範囲）
        DealAoEHit(origin, 9.2f, baseDamage * .26f, false);

        CombatPresentation.StrikeSound(true, .88f);
        CameraFollow.ShakeDirectional(slashDir, .24f, .14f);
        Rumble.Play(.25f, .58f, .10f);
    }

    public void FinishFinalJudgment()
    {
        if (finished) return;
        finished = true;

        if (caster != null && !caster.IsDead)
        {
            Vector3 from = caster.transform.position;
            SpawnVioletAfterimage(from, caster.transform.rotation);
            ElementUltimates.SpawnVioletLaserSlash(from + Vector3.up * 1.1f, origin + Vector3.up * 1.1f, .52f, .38f);
            TeleportPlayer(origin, origin + forward * 3f);
            caster.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

            // 終劇：X字交差の特大紫レーザー＋紫雷爆発ドーム＋紫ノヴァ
            Color violet = ElementUtil.GetColor(Element.Lightning);
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            ElementUltimates.SpawnVioletLaserSlash(origin - right * 6.5f + Vector3.up * 3.0f, origin + right * 6.5f + Vector3.up * .5f, .55f, .44f);
            ElementUltimates.SpawnVioletLaserSlash(origin + right * 6.5f + Vector3.up * 3.0f, origin - right * 6.5f + Vector3.up * .5f, .55f, .44f);
            ElementUltimates.SpawnVioletLaserSlash(origin - forward * 5.8f + Vector3.up * 2.4f, origin + forward * 6.8f + Vector3.up * .6f, .50f, .40f);

            if (catalog != null)
            {
                if (catalog.elementSoulGhost != null && (int)Element.Lightning < catalog.elementSoulGhost.Length && catalog.elementSoulGhost[(int)Element.Lightning] != null)
                    Fx.Play(catalog.elementSoulGhost[(int)Element.Lightning], origin + Vector3.up * 1.1f, Quaternion.identity, 1.25f, 1.35f);
                if (catalog.lightningUltExplosion != null)
                    Fx.Play(catalog.lightningUltExplosion, origin + Vector3.up * .85f, Quaternion.identity, 1.20f, 1.10f);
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
            CameraFollow.Shake(.44f, .28f);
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
                ? (flat.sqrMagnitude > .01f ? flat.normalized * 4.8f : forward * 4.8f)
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

    static void SpawnVioletAfterimage(Vector3 pos, Quaternion rot)
    {
        var ghost = new GameObject("Violet Afterimage");
        ghost.transform.SetPositionAndRotation(pos + Vector3.up * .98f, rot);

        // 胴体シルエット（紫の半透明光柱カプセル）
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(ghost.transform, false);
        body.transform.localScale = new Vector3(.62f, .92f, .44f);
        var mat = new Material(ElementUltimates.GetAdditiveMat());
        ElementUltimates.SetMatColor(mat, new Color(.78f, .36f, 1f, .88f));
        var mr = body.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // 残像の剣光
        var sword = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(sword.GetComponent<Collider>());
        sword.transform.SetParent(ghost.transform, false);
        sword.transform.localPosition = new Vector3(.45f, .18f, .55f);
        sword.transform.localRotation = Quaternion.Euler(28f, 18f, -35f);
        sword.transform.localScale = new Vector3(.08f, .12f, 1.55f);
        var smr = sword.GetComponent<MeshRenderer>();
        smr.sharedMaterial = mat;
        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ghost.AddComponent<AfterimageFadeRunner>().Init(mat, .36f);
    }

    sealed class AfterimageFadeRunner : MonoBehaviour
    {
        Material mat;
        float life, age;
        public void Init(Material m, float duration) { mat = m; life = duration; }
        void Update()
        {
            age += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(age / Mathf.Max(.05f, life));
            float a = (1f - Ease.OutQuad(t)) * .88f;
            ElementUltimates.SetMatColor(mat, new Color(.78f, .36f, 1f, a));
            transform.localScale = new Vector3(1f + t * .28f, 1f + t * .08f, 1f + t * .28f);
            if (age >= life)
            {
                if (mat != null) Destroy(mat);
                Destroy(gameObject);
            }
        }
    }
}

// =========================================================================
// 3. 風属性ULT：エリア展開＆エリア内の大幅自己強化（動画3準拠）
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
    Material wallMat, ringMat, leafMat;
    LineRenderer perimeterRing;
    readonly List<Transform> leaves = new List<Transform>();
    readonly List<float> leafAngles = new List<float>();
    readonly List<float> leafRadii = new List<float>();
    readonly List<float> leafSpeeds = new List<float>();
    readonly List<float> leafHeights = new List<float>();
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

        var go = new GameObject("Wind Sanctuary Domain");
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

        var catalog = BattleVfxAudioCatalog.Load();
        if (catalog != null)
        {
            Color windCol = ElementUtil.GetColor(Element.Wind);
            // 視界を白飛びさせず敵がハッキリ見える控えめ透過＆適正サイズの風領域レイヤー
            if (catalog.windDomainField != null)
                attachedVfx.Add(Fx.PlayAttached(catalog.windDomainField, transform, Vector3.up * .12f, radius * .26f, null, 0f, .70f));
            if (catalog.windDomainCircle != null)
                attachedVfx.Add(Fx.PlayAttached(catalog.windDomainCircle, transform, Vector3.up * .14f, radius * .30f, null, 0f, .75f));
            if (catalog.cfxrWindRunicAura != null)
                attachedVfx.Add(Fx.PlayAttached(catalog.cfxrWindRunicAura, transform, Vector3.up * .15f, radius * .14f, windCol, .92f, .32f));
            if (catalog.cfxrWindTrails != null)
                attachedVfx.Add(Fx.PlayAttached(catalog.cfxrWindTrails, transform, Vector3.up * .85f, radius * .15f, windCol, .85f, .55f));
            if (catalog.cfxrWindLeavesShield != null)
                attachedVfx.Add(Fx.PlayAttached(catalog.cfxrWindLeavesShield, transform, Vector3.up * .95f, radius * .16f, null, 0f, .80f));
            if (catalog.elementSoulGhost != null && (int)Element.Wind < catalog.elementSoulGhost.Length && catalog.elementSoulGhost[(int)Element.Wind] != null)
                Fx.Play(catalog.elementSoulGhost[(int)Element.Wind], ground + Vector3.up * 1.1f, Quaternion.identity, 1.15f, 1.25f);
            if (catalog.elementNova != null && (int)Element.Wind < catalog.elementNova.Length && catalog.elementNova[(int)Element.Wind] != null)
                Fx.Play(catalog.elementNova[(int)Element.Wind], ground + Vector3.up * .25f, Quaternion.identity, 1.15f, .95f);
        }

        // 外周の半透明エメラルド風カーテン壁（エリア境界を一目で把握できる）
        var wall = new GameObject("Wind Wall Curtain");
        wall.transform.SetParent(transform, false);
        wall.transform.localScale = new Vector3(radius, 3.1f, radius);
        wall.AddComponent<MeshFilter>().sharedMesh = ElementUltimates.GetCylinderWallMesh();
        wallMat = new Material(ElementUltimates.GetAdditiveMat());
        ElementUltimates.SetMatColor(wallMat, new Color(.34f, .96f, .68f, .46f));
        var wmr = wall.AddComponent<MeshRenderer>();
        wmr.sharedMaterial = wallMat;
        wmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        wallTransform = wall.transform;

        // 地面の明瞭なエメラルド境界リング（LineRenderer 48分割）
        var ringGo = new GameObject("Wind Perimeter Ring");
        ringGo.transform.SetParent(transform, false);
        perimeterRing = ringGo.AddComponent<LineRenderer>();
        ringMat = new Material(ElementUltimates.GetAdditiveMat());
        perimeterRing.sharedMaterial = ringMat;
        perimeterRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        perimeterRing.loop = true;
        perimeterRing.useWorldSpace = false;
        perimeterRing.positionCount = 48;
        perimeterRing.startWidth = .24f;
        perimeterRing.endWidth = .24f;
        perimeterRing.startColor = new Color(.48f, 1f, .76f, .92f);
        perimeterRing.endColor = new Color(.48f, 1f, .76f, .92f);
        for (int i = 0; i < 48; i++)
        {
            float a = (i / 48f) * Mathf.PI * 2f;
            perimeterRing.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, .14f, Mathf.Sin(a) * radius));
        }

        // 領域内を螺旋上昇するエメラルド＆秋葉ゴールドの光葉パーティクル24枚（動画3の紅葉＆風流を再現）
        leafMat = new Material(ElementUltimates.GetAdditiveMat());
        Mesh leafMesh = ElementUltimates.GetLeafDiamondMesh();
        for (int i = 0; i < 24; i++)
        {
            var leaf = new GameObject("Wind Leaf " + i);
            leaf.transform.SetParent(transform, false);
            leaf.AddComponent<MeshFilter>().sharedMesh = leafMesh;
            var lmr = leaf.AddComponent<MeshRenderer>();
            lmr.sharedMaterial = leafMat;
            lmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float sc = Random.Range(.95f, 1.75f);
            leaf.transform.localScale = new Vector3(sc, sc * 1.2f, sc);
            leaves.Add(leaf.transform);
            leafAngles.Add(i * (Mathf.PI * 2f / 24f));
            leafRadii.Add(Random.Range(radius * .28f, radius * .98f));
            leafSpeeds.Add(Random.Range(1.2f, 2.3f));
            leafHeights.Add(Random.Range(.3f, 3.6f));
        }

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

        float fade = remaining < 1.2f ? Mathf.Clamp01(remaining / 1.2f) : 1f;
        if (!domainFadeTriggered && remaining <= 1.2f)
        {
            domainFadeTriggered = true;
            for (int i = 0; i < attachedVfx.Count; i++)
                Fx.TriggerFadeOut(attachedVfx[i], 1.15f);
        }
        float pulse = .85f + .15f * Mathf.Sin(Time.time * 4.5f);

        if (domainCore != null) domainCore.SetFade(fade);
        if (wallTransform != null)
        {
            wallTransform.Rotate(0f, 34f * Time.deltaTime, 0f);
            ElementUltimates.SetMatColor(wallMat, new Color(.34f, .96f, .68f, .24f * fade * pulse));
        }
        if (perimeterRing != null)
        {
            Color rc = new Color(.48f, 1f, .76f, .90f * fade);
            perimeterRing.startColor = rc;
            perimeterRing.endColor = rc;
        }
        if (leafMat != null)
            ElementUltimates.SetMatColor(leafMat, Color.Lerp(new Color(.52f, 1f, .76f, .88f * fade), new Color(1f, .86f, .46f, .88f * fade), .32f + .25f * Mathf.Sin(Time.time * 3f)));

        for (int i = 0; i < leaves.Count; i++)
        {
            if (leaves[i] == null) continue;
            leafAngles[i] += leafSpeeds[i] * Time.deltaTime;
            leafHeights[i] = Mathf.Repeat(leafHeights[i] + Time.deltaTime * (1.1f + (i % 3) * .35f), 4.0f);
            float r = leafRadii[i] + Mathf.Sin(Time.time * 2.2f + i) * .35f;
            leaves[i].localPosition = new Vector3(Mathf.Cos(leafAngles[i]) * r, .25f + leafHeights[i], Mathf.Sin(leafAngles[i]) * r);
            leaves[i].localRotation = Quaternion.Euler(Time.time * 120f + i * 31f, leafAngles[i] * Mathf.Rad2Deg, Time.time * 85f);
        }

        // プレイヤーが領域内にいる間、足元にエメラルド自己強化オーラを脈動表示
        if (caster != null && !caster.IsDead && IsInside(caster.transform.position) && Time.time >= nextBuffPulseAt)
        {
            nextBuffPulseAt = Time.time + .85f;
            CombatPulse.Create(caster.transform.position + Vector3.up * .18f, new Color(.45f, 1f, .74f), 2.1f, .42f);
        }

        // 2.0秒ごとに領域内の敵へ疾風の継続ダメージ＆軽い引き寄せ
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
        if (ringMat != null) Destroy(ringMat);
        if (leafMat != null) Destroy(leafMat);
    }
}
