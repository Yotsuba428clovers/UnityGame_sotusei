using System.Collections.Generic;
using UnityEngine;

// All strokes for one cast use one sprite-material draw. Vertices are in
// owner space; interrupted strokes are separated by actual gaps, not alpha quads.
sealed class UltimateInk : MonoBehaviour
{
    const int Rows = 5;
    Vector3[] vertices;
    Color32[] colors;
    Mesh mesh;
    int steps;
    Color deep, pigment, edge;

    public static UltimateInk Add(GameObject owner, int curves, int steps, Color shadow, Color mid, Color highlight)
    {
        var ink = owner.AddComponent<UltimateInk>();
        ink.steps = steps;
        bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        ink.deep = linear ? shadow.linear : shadow;
        ink.pigment = linear ? mid.linear : mid;
        ink.edge = linear ? highlight.linear : highlight;
        int count = curves * (steps + 1) * Rows;
        ink.vertices = new Vector3[count];
        ink.colors = new Color32[count];
        var triangles = new int[curves * steps * (Rows - 1) * 6];
        int write = 0;
        for (int k = 0; k < curves; k++)
        for (int i = 0; i < steps; i++)
        for (int j = 0; j < Rows - 1; j++)
        {
            int a = (k * (steps + 1) + i) * Rows + j;
            triangles[write++] = a;     triangles[write++] = a + Rows; triangles[write++] = a + 1;
            triangles[write++] = a + 1; triangles[write++] = a + Rows; triangles[write++] = a + Rows + 1;
        }
        ink.mesh = new Mesh { name = "Ultimate brush" };
        ink.mesh.MarkDynamic();
        ink.mesh.vertices = ink.vertices;
        ink.mesh.triangles = triangles;
        owner.AddComponent<MeshFilter>().sharedMesh = ink.mesh;
        var surface = owner.AddComponent<MeshRenderer>();
        surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        surface.receiveShadows = false;
        surface.sortingOrder = 0; // enemy tell keyline and charge draw above this
        if (CombatPresentation.Instance && CombatPresentation.Instance.effectMaterial)
            surface.sharedMaterial = CombatPresentation.Instance.effectMaterial;
        else
        {
            // A preview without the battle manager still has a valid shared material.
            surface.sharedMaterial = CustomCombatVfx.GetSoftGlowMaterial();
            var uv = new Vector2[count];
            for (int i = 0; i < count; ++i) uv[i] = new Vector2(.5f, .5f);
            ink.mesh.uv = uv;
        }
        return ink;
    }

    public void Stroke(int k, int i, Vector3 tip, Vector3 inward, float alpha, float fold, float heat)
    {
        int row = (k * (steps + 1) + i) * Rows;
        vertices[row]     = tip;
        vertices[row + 1] = tip + inward * .20f;
        vertices[row + 2] = tip + inward * .24f;
        vertices[row + 3] = tip + inward * fold;
        vertices[row + 4] = tip + inward;
        Color cap = Color.Lerp(pigment, edge, heat);
        colors[row]     = Alpha(pigment, alpha * .78f);
        colors[row + 1] = Alpha(cap, alpha);
        colors[row + 2] = Alpha(pigment, alpha * .96f);
        colors[row + 3] = Alpha(deep, alpha * .87f);
        colors[row + 4] = Alpha(deep, 0f);
    }

    static Color32 Alpha(Color color, float a) { color.a = a; return color; }
    public void Upload()
    {
        mesh.vertices = vertices;
        mesh.colors32 = colors;
        mesh.RecalculateBounds();
    }

    void OnDestroy() { if (mesh) Destroy(mesh); }
}

public static class ElementUltimates
{
    static VioletStrokes active;
    internal static void SpawnVioletLaserSlash(Vector3 start, Vector3 end, float width = .30f,
                                               float lifetime = .36f, bool finisher = false)
    {
        if ((end - start).sqrMagnitude < .001f) return;
        if (!active)
        {
            var go = new GameObject("Violet after-cuts");
            go.transform.position = start;
            active = go.AddComponent<VioletStrokes>();
            active.Init();
            EnemyCutInVisibility.Track(go);
        }
        active.Strike(start, end, width, lifetime, finisher);
    }

    // Four blinks + return + two diagonals; never leave a renderer per segment.
    sealed class VioletStrokes : MonoBehaviour
    {
        const int Capacity = 7, Steps = 12;
        struct Cut
        {
            public Vector3 a, delta;
            public float width, age, life, skew, lean;
            public bool finisher;
        }
        readonly Cut[] cuts = new Cut[Capacity];
        int next;
        UltimateInk sheet;

        internal void Init()
        {
            sheet = UltimateInk.Add(gameObject, Capacity, Steps, new Color(.15f, .045f, .33f),
                new Color(.69f, .35f, 1f), new Color(1f, .94f, 1f));
        }

        internal void Strike(Vector3 start, Vector3 end, float w, float life, bool finisher)
        {
            cuts[next] = new Cut {
                a = start - transform.position, delta = end - start, width = w,
                life = Mathf.Max(.08f, life), finisher = finisher,
                skew = Random.insideUnitSphere.x * .38f, lean = Random.insideUnitSphere.y * .33f
            };
            next = (next + 1) % Capacity;
        }

        void LateUpdate()
        {
            var view = Camera.main;
            Vector3 eye = view ? view.transform.position - transform.position : Vector3.back * 5f;
            bool alive = false;
            for (int k = 0; k < Capacity; k++)
            {
                ref Cut c = ref cuts[k];
                if (c.life <= 0f) continue;
                float t = Mathf.Clamp01(c.age / c.life);
                if (t >= 1f)
                {
                    for (int i = 0; i <= Steps; i++)
                        sheet.Stroke(k, i, Vector3.zero, Vector3.zero, 0f, .5f, 0f);
                    c.life = 0f;
                    continue;
                }
                alive = true;
                Vector3 side = Vector3.Cross(eye - c.a, c.delta);
                if (side.sqrMagnitude < .001f) side = view ? view.transform.right : Vector3.right;
                side.Normalize();
                float fade = (1f - t) * (1f - t);
                // Erase tail first. Keep the crossed finisher open over the torso.
                float trim = Mathf.SmoothStep(0f, c.finisher ? .17f : .64f, t);
                for (int i = 0; i <= Steps; ++i)
                {
                    float u = i / (float)Steps;
                    float f = Mathf.Lerp(trim, 1f, u);
                    float arc = 4f * u * (1f - u);
                    float breakAt = i == 3 || i == 8 ? .32f : 1f;
                    float center = c.finisher ? Mathf.Lerp(.19f, 1f, Mathf.Clamp01(Mathf.Abs(f - .5f) * 6.8f)) : 1f;
                    float step = i == 4 || i == 9 ? .48f : i == 3 || i == 8 ? -.31f : 0f;
                    float bend = (Mathf.Lerp(c.skew, c.lean, u) + step) * arc;
                    if ((k & 1) == 0) bend = -bend;
                    Vector3 p = c.a + c.delta * f + side * (bend * c.width);
                    Vector3 band = side * (c.width * arc * breakAt * (.52f + .75f * u) * (.4f + .6f * fade));
                    sheet.Stroke(k, i, p - band * .25f, band, fade * center, .70f, fade);
                }
                if (Time.timeScale > 0f && !SettingsMenu.BlocksGameplay) c.age += Time.unscaledDeltaTime;
            }
            if (alive) sheet.Upload();
            else { if (active == this) active = null; Destroy(gameObject); }
        }
    }
}

// Frost: a travelling crest with world-space mist left behind.
public sealed class FrostMistOrb : MonoBehaviour
{
    PlayerCombat caster;
    Vector3 origin, forward;
    float maxDistance, duration, baseDamage;
    float elapsed, nextTickAt;
    readonly HashSet<Enemy> primedOnce = new HashSet<Enemy>();
    readonly List<Enemy> buffer = new List<Enemy>(24);

    const int CrestSteps = 16;
    UltimateInk crest;
    ParticleSystem mistTrailPs, crystalTrailPs;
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
        EnemyCutInVisibility.Track(go);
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

        mistTrailPs = CreateWorldMistParticles(transform, iceEdge);
        crystalTrailPs = CreateWorldCrystalParticles(transform, iceCore);

        crest = UltimateInk.Add(gameObject, 3, CrestSteps, new Color(.05f, .22f, .49f), iceEdge, iceCore);
        DrawCrest(0f);
        if (catalog)
            Fx.Play(CustomCombatVfx.Pick(catalog.namuElementSlash, Element.Ice), origin,
                    Quaternion.LookRotation(forward), .77f, .48f);
        DamagePopup.SpawnText(origin + Vector3.up * 1.4f, UiLanguage.Pick("氷霧弾 発射！", "FROST MIST ORB!"), new Color(.68f, .96f, 1f), true);
    }

    // Sickle crest cut from two planes, with a detached chip on each wing.
    // The broad leading edge follows actual travel; its receding ends shear
    // backwards so it still reads as a cut from a side-on view.
    void DrawCrest(float t)
    {
        float swell = Mathf.SmoothStep(.48f, 1f, t * 6f);
        float release = Mathf.SmoothStep(0f, 1f, (t - .76f) / .24f);
        float reach = swell * (1.54f + .45f * release);
        float roll = Mathf.Lerp(-.31f, .20f, t);
        float alpha = .94f - release * .52f;
        for (int i = 0; i <= CrestSteps; ++i)
        {
            float u = i / (float)CrestSteps;
            float x = u * 2f - 1f;
            float shape = 1f - x * x;
            float facet = i % 4 == 2 ? .30f : 0f;
            Vector3 lip = new Vector3(x * reach, .43f * shape + roll * x - .20f, .32f - x * x * .68f);
            Vector3 fold = new Vector3(-x * .24f, -.56f, -.76f) * (shape * swell);
            crest.Stroke(0, i, lip, fold, alpha, .50f + facet, .96f);
            for (int k = 1; k <= 2; ++k)
            {
                float side = k == 1 ? 1f : -1f;
                Vector3 p = new Vector3(side * reach * (.49f + .64f * u),
                    side * roll + .12f - .47f * u - .19f * u * u, -.28f - .95f * u);
                Vector3 blade = new Vector3(-side * .07f, -.10f, -.13f) * (1f - Mathf.Abs(u * 2f - 1f));
                crest.Stroke(k, i, p, blade, alpha * .88f, .64f, .93f);
            }
        }
        crest.Upload();
    }

    static ParticleSystem CreateWorldMistParticles(Transform parent, Color iceCol)
    {
        var go = new GameObject("AAA Frost Mist Trail");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.50f, .82f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.35f, 1.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(.82f, 1.52f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(.74f, .95f, 1f, .34f),
            new Color(iceCol.r, iceCol.g, iceCol.b, .26f));
        main.gravityModifier = -.06f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 42;

        var emission = ps.emission;
        emission.rateOverTime = 16f;
        emission.rateOverDistance = 1.45f;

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
        main.startLifetime = new ParticleSystem.MinMaxCurve(.33f, .69f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.8f, 2.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(.10f, .26f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, iceCore);
        main.gravityModifier = -.12f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 52;

        var emission = ps.emission;
        emission.rateOverTime = 23f;
        emission.rateOverDistance = 1.7f;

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
        if (Time.deltaTime > 0f) DrawCrest(t);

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
        DetachAndLetFade(mistTrailPs, .95f);
        DetachAndLetFade(crystalTrailPs, .80f);

        Vector3 ground = pos - Vector3.up * 1.0f;
        Color iceCol = ElementUtil.GetColor(Element.Ice);
        if (catalog)
        {
            var burst = catalog.frostUltExplosion ? catalog.frostUltExplosion :
                        CustomCombatVfx.Pick(catalog.cfxrElementHitAir, Element.Ice);
            Fx.Play(burst, ground + Vector3.up * .44f, Quaternion.identity, .73f, .74f);
        }
        CombatPulse.Create(ground + Vector3.up * .15f, iceCol, 6.2f, .42f);
        CombatPresentation.StrikeSound(true, 1.0f);
        CameraFollow.ShakeDirectional(forward, .36f, .24f);
        Rumble.Play(.48f, .72f, .22f);

        Destroy(gameObject);
    }

    static void DetachAndLetFade(ParticleSystem ps, float destroyAfter)
    {
        if (ps == null) return;
        ps.transform.SetParent(null, true);
        EnemyCutInVisibility.Track(ps.gameObject);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(ps.gameObject, destroyAfter);
    }
}

// Lightning: short inter-beat trails and a crossed final release.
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
        ElementUltimates.SpawnVioletLaserSlash(prevPos + Vector3.up * 1.1f,
                                              targetPos + Vector3.up * 1.1f, .29f, .22f);
        TeleportPlayer(targetPos, origin);

        Vector3 slashDir = targetPos - prevPos; slashDir.y = 0f;
        slashDir = slashDir.sqrMagnitude > .01f ? slashDir.normalized : forward;
        if (catalog)
        {
            Quaternion slice = Quaternion.LookRotation(slashDir) *
                               Quaternion.Euler(65f, 0f, beat % 2 == 0 ? 26f : -26f);
            Fx.Play(CustomCombatVfx.Pick(catalog.elementSlash, Element.Lightning),
                    targetPos + Vector3.up, slice, .77f, .32f);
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
            ElementUltimates.SpawnVioletLaserSlash(from + Vector3.up * 1.1f, origin + Vector3.up * 1.1f, .30f, .25f);
            TeleportPlayer(origin, origin + forward * 3f);
            caster.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            ElementUltimates.SpawnVioletLaserSlash(origin - right * 4.5f + Vector3.up * 2.65f,
                origin + right * 4.5f + Vector3.up * .32f, .38f, .33f, true);
            ElementUltimates.SpawnVioletLaserSlash(origin + right * 4.5f + Vector3.up * 2.65f,
                origin - right * 4.5f + Vector3.up * .32f, .30f, .42f, true);
            if (catalog)
                Fx.PlayTinted(CustomCombatVfx.Pick(catalog.cfxrElementHitAir, Element.Lightning),
                              origin + Vector3.up, Quaternion.identity, .78f, violet, .83f, .59f);
            CombatPulse.Create(origin + Vector3.up * .15f, violet, 9.8f, .42f);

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

// Wind: open sight lines, drifting leaves, and an exact boundary at the buff radius.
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

    const int WindSteps = 20;
    UltimateInk streams;
    float lastGust, castBearing;
    LineRenderer perimeterRing;
    ParticleSystem windMotesPs;
    readonly List<GameObject> attachedVfx = new List<GameObject>();
    readonly List<Enemy> buffer = new List<Enemy>(32);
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
        EnemyCutInVisibility.Track(go);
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

        var catalog = BattleVfxAudioCatalog.Load();
        if (catalog && catalog.cfxrWindLeavesShield)
            attachedVfx.Add(Fx.PlayAttached(catalog.cfxrWindLeavesShield, transform, Vector3.up * .95f, radius * .12f, null, 0f, .48f));

        // Sample once: turning after deployment must not redirect the field.
        Vector3 facing = owner ? owner.transform.forward : Vector3.forward;
        castBearing = Mathf.Atan2(facing.z, facing.x) - 1.42f;
        nextBuffPulseAt = Time.time + .95f; // no second personal circle at launch

        // The gameplay perimeter stays unbroken at its exact radius.
        var ringGo = new GameObject("AAA Wind Perimeter Ring");
        ringGo.transform.SetParent(transform, false);
        perimeterRing = ringGo.AddComponent<LineRenderer>();
        perimeterRing.sharedMaterial = CombatPresentation.Instance ? CombatPresentation.Instance.effectMaterial :
                                       CustomCombatVfx.GetSoftGlowMaterial();
        perimeterRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        perimeterRing.loop = true;
        perimeterRing.useWorldSpace = false;
        perimeterRing.positionCount = 56;
        perimeterRing.startWidth = .075f;
        perimeterRing.endWidth = .075f;
        perimeterRing.startColor = new Color(.48f, 1f, .76f, .54f);
        perimeterRing.endColor = new Color(.48f, 1f, .76f, .54f);
        for (int i = 0; i < 56; i++)
        {
            float a = (i / 56f) * Mathf.PI * 2f;
            perimeterRing.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, .12f, Mathf.Sin(a) * radius));
        }

        streams = UltimateInk.Add(gameObject, 2, WindSteps, new Color(.04f, .31f, .28f), windCol, new Color(.87f, 1f, .84f));
        DrawWind(1f);
        windMotesPs = CreateWindMotesParticles(transform, radius, windCol);

        HUD.ShowTacticalGuide(
            "風領域を展開！ エリア内で攻撃力+35%・攻撃速度+35%・移動+25%・HP継続回復！",
            "WIND DOMAIN ACTIVE! Inside: ATK +35%, ATK SPD +35%, Move +25%, HP Regen!",
            4.5f);
    }

    // One lifted, blade-shaped opening sweeps out from the caster's right.
    // The quieter return joins it at the perimeter, never across the dodge lane.
    void DrawWind(float fade)
    {
        float age = duration - remaining;
        float gust = 1f - Mathf.SmoothStep(0f, 1f, (age - lastGust) / .52f);
        float spread = Mathf.SmoothStep(.29f, 1f, age / .54f);
        float opening = 1f - Mathf.SmoothStep(0f, 1f, (age - .175f) / .40f);
        float orbit = castBearing + age * 1.15f + .22f * Mathf.Sin(Mathf.PI * age);
        for (int k = 0; k < 2; k++)
        {
            float blade = k == 0 ? opening : 0f;
            float weight = k == 0 ? 1f : Mathf.SmoothStep(0f, 1f, (age - .36f) / .23f);
            float sweep = k == 0 ? 1.82f + .33f * blade : 1.22f;
            float turn = orbit + k * Mathf.PI - .86f * blade;
            float opacity = (.52f + .35f * gust + .12f * blade) * fade * weight;
            for (int i = 0; i <= WindSteps; i++)
            {
                float u = i / (float)WindSteps;
                float s = Mathf.Sin(Mathf.PI * u);
                float rad = turn + sweep * u;
                Vector3 outwards = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                float dist = radius * spread * (.83f + .14f * u - .08f * blade * (1f - u));
                float rise = (.11f + .22f * gust + blade * (.22f + .64f * u)) * s;
                float height = .14f + rise + .14f * u + blade * (.08f + .12f * u);
                float width = s * (.17f + .35f * gust + blade * (.28f + .82f * u)) * weight;
                var tip = outwards * dist + Vector3.up * height;
                var fold = (-outwards * .46f - Vector3.up * .56f) * width;
                streams.Stroke(k, i, tip, fold, opacity, .65f, .78f + .22f * blade);
            }
        }
        streams.Upload();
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
        main.startSize = new ParticleSystem.MinMaxCurve(.11f, .23f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(.56f, 1f, .78f, .88f),
            new Color(1f, .88f, .52f, .82f)); // エメラルド＋秋葉ゴールド
        main.gravityModifier = -.08f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 48;

        var emission = ps.emission;
        emission.rateOverTime = 15f;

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
        if (perimeterRing != null)
        {
            Color rc = new Color(.48f, 1f, .76f, .54f * fade);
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
            lastGust = duration - remaining;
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
        if (Time.deltaTime > 0f) DrawWind(fade);
    }

    void OnDestroy()
    {
        if (Active == this) Active = null;
    }
}
