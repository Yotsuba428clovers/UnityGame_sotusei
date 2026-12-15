using UnityEngine;

// 右スティックで回り込めるTPSカメラ + トラウマ減衰Perlin＆方向性キックScreen Shake + イージングFOVパンチ
public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public bool firstPerson;
    public float eyeHeight = 1.65f;
    public float distance = 7.5f;
    public float height = 1.22f;
    public float sensitivity = 140f;
    public float minPitch = -10f;
    public float maxPitch = 55f;
    public float followSmooth = 12f;

    static CameraFollow instance;
    PlayerInputs input;
    float yaw, pitch = 18f;
    float shakeTrauma, shakeMaxMag, shakeDecayRate = 2.6f, shakeSeed;
    Vector3 kickOffset, kickVelocity;
    Vector3 smoothed;
    bool init;
    Camera view;
    float baseFov, punch, punchRemaining, punchDuration = .2f;
    bool victory;
    bool victoryPrelude;
    bool ultimateShot;
    PlayerCombat combat;
    Transform head;
    Vector3 victoryPosition;
    Vector3 victorySmoothedPosition;
    float resultOffset;
    float crowdDistance, crowdTarget, nextCrowdCheck;
    // Hold a clear shoulder through a blink instead of oscillating at a pillar.
    static readonly float[] ShotSides = { 0f, 32f, -32f, 65f, -65f, 95f, -95f, 135f, -135f, 180f };
    float lightningSide, portraitSide, wallSide;
    Vector3 lightningMark;
    Quaternion victoryRotation;
    Renderer[] playerRenderers;
    UnityEngine.Rendering.ShadowCastingMode[] originalShadows;

    void Start()
    {
        sensitivity = GameSettings.Sensitivity;
        SetFirstPerson(GameSettings.FirstPerson(firstPerson));
    }

    public void SetInitialThirdPersonView(float angle, float orbitDistance)
    {
        pitch = Mathf.Clamp(angle, minPitch, maxPitch);
        distance = Mathf.Max(1f, orbitDistance);
    }

    public void SetFirstPerson(bool enabled)
    {
        RestorePlayerModel();
        firstPerson = enabled;
        init = false;
        if (victory || victoryPrelude) return;
        if (!firstPerson)
        {
            baseFov = 55f;
            if (view != null) { view.fieldOfView = baseFov; view.nearClipPlane = .1f; }
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            return;
        }
        if (!firstPerson || target == null) return;
        yaw = target.eulerAngles.y;
        pitch = 0f;
        if (view != null) { baseFov = 75f; view.fieldOfView = baseFov; view.nearClipPlane = .05f; }
        if (!ultimateShot) HidePlayerModel();
    }

    void HidePlayerModel()
    {
        playerRenderers = target.GetComponentsInChildren<Renderer>();
        originalShadows = new UnityEngine.Rendering.ShadowCastingMode[playerRenderers.Length];
        for (int i = 0; i < playerRenderers.Length; i++)
        {
            originalShadows[i] = playerRenderers[i].shadowCastingMode;
            playerRenderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }
    }

    void RestorePlayerModel()
    {
        if (playerRenderers == null) return;
        for (int i = 0; i < playerRenderers.Length; i++)
            if (playerRenderers[i] != null) playerRenderers[i].shadowCastingMode = originalShadows[i];
        playerRenderers = null;
    }

    public void BeginVictory(Transform player)
    {
        RestorePlayerModel();
        victoryPrelude = false;
        victory = true;
        victorySmoothedPosition = transform.position;
        resultOffset = 0f;
        shakeTrauma = punchRemaining = 0f;
        kickOffset = kickVelocity = Vector3.zero;
        Vector3 focus = player.position + Vector3.up * 1.1f;
        victoryPosition = player.position + player.forward * 4.6f + Vector3.up * 1.55f;
        victoryRotation = Quaternion.LookRotation(focus - victoryPosition);
    }

    public void HoldBossDefeat()
    {
        victoryPrelude = true;
        shakeTrauma = punchRemaining = 0f;
        kickOffset = kickVelocity = Vector3.zero;
    }

    public void SetResultFraming(float progress)
    {
        resultOffset = 1.2f * Ease.InOutCubic(progress);
    }

    void Awake()
    {
        instance = this;
        view = GetComponent<Camera>();
        if (view != null) baseFov = view.fieldOfView;
        shakeSeed = Random.Range(1f, 99f);
    }

    public static void Punch(float amount, float seconds)
    {
        if (instance == null) return;
        instance.punch = Mathf.Max(instance.punch, amount);
        instance.punchDuration = Mathf.Max(.06f, seconds);
        instance.punchRemaining = Mathf.Max(instance.punchRemaining, seconds);
    }

    // トラウマ2乗イージング減衰＋Perlinノイズ＋ロール揺れによる Screen Shake
    public static void Shake(float magnitude, float time)
    {
        if (instance == null || magnitude <= 0f) return;
        float add = Mathf.Clamp01(magnitude * 2.5f);
        instance.shakeTrauma = Mathf.Clamp01(Mathf.Max(instance.shakeTrauma, add) + add * .25f);
        instance.shakeMaxMag = Mathf.Max(instance.shakeMaxMag, magnitude * 1.38f);
        instance.shakeDecayRate = Mathf.Clamp(1.1f / Mathf.Max(.08f, time), 1.4f, 5.5f);
    }

    // 攻撃方向・被弾方向へ一瞬カメラを弾く方向性キック＋Screen Shake
    public static void ShakeDirectional(Vector3 worldDir, float magnitude, float time)
    {
        Shake(magnitude, time);
        if (instance == null) return;
        Vector3 dir = worldDir.sqrMagnitude > .001f ? worldDir.normalized : instance.transform.forward;
        instance.kickVelocity += dir * (magnitude * 11f);
    }

    // Sample the completed movement, not the stick (a buffered dodge can
    // release the stick before the enemy connects). A straight backstep only
    // gets a small, neutral drift. Never alter the input yaw or pitch.
    internal static float DodgeBearing()
    {
        var c = instance;
        if (!c || !c.target || !c.target.TryGetComponent(out CharacterController body)) return .4f;
        Vector3 velocity = Vector3.ProjectOnPlane(body.velocity, Vector3.up);
        float side = Vector3.Dot(velocity.normalized, c.transform.right);
        return Mathf.Abs(side) > .18f ? Mathf.Sign(side) * Mathf.Lerp(.45f, 1f, Mathf.Abs(side)) : .4f;
    }

    void LateUpdate()
    {
        if (target != null && combat == null)
        {
            combat = target.GetComponent<PlayerCombat>();
            var animator = target.GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman) head = animator.GetBoneTransform(HumanBodyBones.Head);
        }
        bool showUltimate = target != null && combat != null && combat.IsUltimateWindup && !victory && !victoryPrelude;
        // 雷ULT後半の瞬間移動範囲斬撃中は敵も映し、範囲攻撃の爽快感を直接見せる
        bool hideEnemiesForCutIn = showUltimate && !(combat.UltimateElement == Element.Lightning && combat.UltimateWindupProgress > .24f);
        EnemyCutInVisibility.SetHidden(hideEnemiesForCutIn);
        if (SettingsMenu.BlocksGameplay) return;
        if (victoryPrelude) return;
        if (victory)
        {
            float blend = 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
            victorySmoothedPosition = Vector3.Lerp(victorySmoothedPosition, victoryPosition, blend);
            transform.position = victorySmoothedPosition + victoryRotation * Vector3.right * resultOffset;
            transform.rotation = Quaternion.Slerp(transform.rotation, victoryRotation, blend);
            if (view != null) view.fieldOfView = Mathf.Lerp(view.fieldOfView, 38f, blend);
            return;
        }
        if (target == null) return;
        if (showUltimate)
        {
            if (!ultimateShot) { RestorePlayerModel(); portraitSide = 0f; }
            ultimateShot = true;
            FrameUltimate(combat.UltimateElement, combat.UltimateWindupProgress);
            if (hideEnemiesForCutIn) FitUltimatePortrait();
            return;
        }
        bool lightningReturn = ultimateShot && !firstPerson && combat && combat.UltimateElement == Element.Lightning;
        if (ultimateShot)
        {
            ultimateShot = false;
            view.fieldOfView = baseFov;
            if (firstPerson) HidePlayerModel();
            else init = false; // Follow the current actor position at the cut, not the old boom anchor.
        }
        if (input == null) input = target.GetComponent<PlayerInputs>();

        float dt = Time.unscaledDeltaTime;
        if (view != null)
        {
            punchRemaining = Mathf.Max(0f, punchRemaining - dt);
            float punchRatio = punchRemaining > 0f ? Ease.OutCubic(punchRemaining / Mathf.Max(.01f, punchDuration)) : 0f;
            float targetFov = baseFov - punch * punchRatio;
            if (punchRemaining <= 0f) punch = 0f;
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, targetFov, 1f - Mathf.Exp(-14f * dt));
        }
        if (input != null)
        {
            Vector2 l = input.Look;
            Vector2 mouse = input.MouseLook;
            float mouseDegreesPerPixel = sensitivity * .0015f;
            yaw += l.x * sensitivity * dt + mouse.x * mouseDegreesPerPixel;
            pitch = Mathf.Clamp(pitch - l.y * sensitivity * dt - mouse.y * mouseDegreesPerPixel, firstPerson ? -75f : minPitch, firstPerson ? 75f : maxPitch);
        }

        Vector3 focus = target.position + Vector3.up * height;
        bool anchored = !init;
        if (anchored) { smoothed = focus; init = true; }
        smoothed = Vector3.Lerp(smoothed, focus, 1f - Mathf.Exp(-followSmooth * dt));

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pos = target.position + Vector3.up * eyeHeight;
        if (!firstPerson)
        {
            if (Time.unscaledTime >= nextCrowdCheck)
            {
                nextCrowdCheck = Time.unscaledTime + .20f;
                int close = 0;
                foreach (var enemy in Enemy.All)
                {
                    if (!enemy || enemy.IsDead || !enemy.isActiveAndEnabled) continue;
                    if ((enemy.transform.position - target.position).sqrMagnitude < 28f && ++close >= 8) break;
                }
                // Preserve the old 5.55 m packed view and the 6 m boss slam's safe margin.
                float room = Mathf.Max(0f, 4.65f - distance);
                var boss = Enemy.Boss;
                float bossWeight = boss && !boss.IsDead
                    ? Mathf.InverseLerp(144f, 64f, (boss.transform.position - target.position).sqrMagnitude)
                    : 0f;
                crowdTarget = Mathf.Lerp(room * bossWeight, room + .90f, Mathf.InverseLerp(4f, 8f, close));
            }
            crowdDistance = Mathf.Lerp(crowdDistance, crowdTarget, 1f - Mathf.Exp(-4f * dt));
            float orbit = distance + crowdDistance;
            Vector3 direction = rot * Vector3.back;
            float clear = ArenaGeometry.ClearDistance(smoothed, direction, orbit, .20f);
            // A compressed boom at a pillar can put the lens inside Astell on
            // the very frame a blink returns. Latch a clear shoulder at cuts,
            // ease during play, and release only once the straight view has room.
            float threshold = wallSide == 0f ? 3.05f : 3.70f;
            if (clear < Mathf.Min(orbit, threshold) || wallSide != 0f)
            {
                float goal = wallSide;
                bool seeking = clear < Mathf.Min(orbit, threshold);
                Vector3 rescue = smoothed;
                if (seeking)
                    rescue = ClearShot(smoothed, target.position + Vector3.up * .26f, direction * orbit, .20f, ref goal);
                else goal = 0f;
                float rate = goal == 0f ? 120f : 300f;
                wallSide = anchored ? goal : Mathf.MoveTowardsAngle(wallSide, goal, rate * dt);
                wallSide = Mathf.DeltaAngle(0f, wallSide);
                rot = Quaternion.Euler(pitch, yaw + wallSide, 0f);
                direction = rot * Vector3.back;
                clear = ArenaGeometry.ClearDistance(smoothed, direction, orbit, .20f);

                // Easing through a pillar is worse than cutting to a clear shoulder.
                // Only skip the ease when the current lens would be inside the actor framing.
                if (seeking && clear < Mathf.Min(orbit, 2.55f) &&
                    (rescue - smoothed).sqrMagnitude > Mathf.Pow(Mathf.Max(2.65f, clear + .40f), 2f))
                {
                    wallSide = Mathf.DeltaAngle(0f, goal);
                    rot = Quaternion.Euler(pitch, yaw + wallSide, 0f);
                    direction = rot * Vector3.back;
                    clear = ArenaGeometry.ClearDistance(smoothed, direction, orbit, .20f);
                }
            }
            pos = smoothed + direction * Mathf.Max(0f, clear - (clear < orbit ? .12f : 0f));
        }

        // 方向性インパクトキックのバネ減衰
        Vector3 steady = pos;
        float clampedDt = Mathf.Min(dt, .04f);
        kickVelocity += (-210f * kickOffset - 18f * kickVelocity) * clampedDt;
        kickOffset += kickVelocity * clampedDt;
        if (kickOffset.sqrMagnitude > .00001f) pos += Vector3.ClampMagnitude(kickOffset, .45f);

        // トラウマ2乗イージング＋Perlinノイズ＋微細なロール揺れ
        if (shakeTrauma > 0f)
        {
            float shake = shakeTrauma * shakeTrauma;
            float tNoise = Time.unscaledTime * 34f;
            float nx = (Mathf.PerlinNoise(shakeSeed, tNoise) - .5f) * 2f;
            float ny = (Mathf.PerlinNoise(shakeSeed + 17.3f, tNoise) - .5f) * 2f;
            float nRoll = (Mathf.PerlinNoise(shakeSeed + 41.7f, tNoise * .85f) - .5f) * 2f;
            Vector3 localShake = (rot * new Vector3(nx, ny, 0f)) * (shake * shakeMaxMag);
            pos += localShake;
            rot = rot * Quaternion.Euler(0f, 0f, nRoll * shake * Mathf.Clamp(shakeMaxMag * 6.5f, 0f, 2.6f));

            shakeTrauma = Mathf.Max(0f, shakeTrauma - shakeDecayRate * dt);
            if (shakeTrauma <= 0f) shakeMaxMag = 0f;
        }
        // Translate rather than rotate: nearby silhouettes travel faster than
        // the distant skyline. Drop the offset at walls and on cinematic cuts.
        if (!firstPerson)
        {
            Vector3 impulse = pos - steady;
            float span = impulse.magnitude;
            if (span > .01f)
            {
                Vector3 axis = impulse / span;
                float clear = ArenaGeometry.ClearDistance(steady, axis, span, .18f);
                if (clear < span) pos = steady + axis * Mathf.Max(0f, clear - .03f);
            }
        }
        var director = CombatPresentation.Instance;
        if (!firstPerson && !lightningReturn && director && Mathf.Abs(director.DodgeSlip) > .005f)
        {
            Vector3 shift = rot * Vector3.right * (.20f * director.DodgeSlip);
            Vector3 proposed = pos + shift;
            Vector3 ray = proposed - smoothed;
            float span = ray.magnitude;
            if (span > 2.9f && ArenaGeometry.ClearDistance(smoothed, ray / span, span, .20f) >= span &&
                ArenaGeometry.ClearDistance(pos, shift.normalized, shift.magnitude, .16f) >= shift.magnitude &&
                BossBlock(LightningBoss(), smoothed, proposed) <= 0f)
                pos = proposed;
        }
        if (lightningReturn)
        {
            // Test the actual return lens, including impact shake. Only a blocked
            // cut needs a new bearing; never steer against the player's next input.
            Bounds body = LightningBoss();
            if (BossBlock(body, smoothed, pos) > 0f)
            {
                float side = wallSide;
                Vector3 boom = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back * (distance + crowdDistance);
                pos = ClearShot(smoothed, target.position + Vector3.up * .26f, boom, .20f, ref side, body);
                rot = Quaternion.AngleAxis(side - wallSide, Vector3.up) * rot;
                yaw += side;
                wallSide = 0f;
            }
        }
        transform.SetPositionAndRotation(pos, rot);
    }

    // Keep the hair silhouette inside the shot even during a tilted, animated zoom.
    // Use the actual head pose in camera space, not a fixed character height.
    void FitUltimatePortrait()
    {
        if (!head || !view) return;
        Vector3 crown = transform.InverseTransformPoint(head.position + Vector3.up * .165f);
        if (crown.z <= .05f) return;
        const float halfFrame = .82f; // 9% headroom at the top of the frame.
        float minimumFov = 2f * Mathf.Atan2(crown.y, crown.z * halfFrame) * Mathf.Rad2Deg;
        view.fieldOfView = Mathf.Max(view.fieldOfView, Mathf.Min(minimumFov, 58f));
    }

    // Stone_Prefab creates its upright capsule from its renderers at runtime.
    // Enemy.Radius is a much smaller steering radius. Do not change arena casts:
    // those deliberately ignore enemies for movement, targeting and wall checks.
    static Bounds LightningBoss()
    {
        Enemy boss = Enemy.Boss;
        if (!boss || boss.IsDead || !boss.isActiveAndEnabled ||
            !boss.TryGetComponent(out CapsuleCollider body) || !body.enabled || body.isTrigger || body.direction != 1)
            return default;
        return body.bounds;
    }

    static float BossBlock(Bounds body, Vector3 anchor, Vector3 lens)
    {
        float radius = body.extents.x;
        if (radius <= 0f) return 0f;
        // Protect the near plane, even when the blink began INSIDE the capsule.
        float stem = Mathf.Max(0f, body.extents.y - radius);
        Vector3 rel = lens - body.center;
        rel.y -= Mathf.Clamp(rel.y, -stem, stem);
        float intrusion = radius + .32f - rel.magnitude;

        // A clear lens can still look through the giant. From inside its
        // footprint prefer an outward ray, not a line through the opposite side.
        Vector3 start = anchor - body.center;
        Vector3 travel = lens - anchor;
        start.y = travel.y = 0f;
        float along = Mathf.Clamp01(-Vector3.Dot(start, travel) / Mathf.Max(.0001f, travel.sqrMagnitude));
        float crossed = Mathf.Min(radius, start.magnitude) - (start + travel * along).magnitude;
        return Mathf.Max(intrusion * 2f, crossed - .05f);
    }

    // Retain a good bearing at occluders. Only a blocked shot tries other
    // shoulders. A second sight line keeps boots visible in the rush.
    static Vector3 ClearShot(Vector3 anchor, Vector3 ankle, Vector3 offset, float radius, ref float held,
        Bounds body = default)
    {
        float boom = offset.magnitude;
        Vector3 axis = offset / boom;
        bool testLegs = ankle != anchor;
        float best = float.NegativeInfinity;
        float chosen = held;
        Vector3 pos = anchor;
        for (int i = -1; i < ShotSides.Length; ++i)
        {
            float side = i < 0 ? held : ShotSides[i];
            if (i >= 0 && side == held) continue;
            Vector3 ray = Quaternion.AngleAxis(side, Vector3.up) * axis;
            float clear = ArenaGeometry.ClearDistance(anchor, ray, boom, radius);
            float length = clear < boom ? Mathf.Max(.01f, clear - .12f) : boom;
            Vector3 candidate = anchor + ray * length;
            Vector3 sight = candidate - ankle;
            float span = sight.magnitude;
            bool legsClear = !testLegs || ArenaGeometry.ClearDistance(ankle, sight / span, span, .09f) >= span;
            float blocked = BossBlock(body, anchor, candidate);
            float score = length - (legsClear ? 0f : 1.2f);
            if (blocked > 0f) score -= 2f + 4f * blocked;
            if (score <= best) continue;
            best = score;
            chosen = side;
            pos = candidate;
            if (legsClear && blocked <= 0f && length >= boom * .96f) break;
        }
        held = chosen;
        return pos;
    }

    void FrameLightningRush(float t)
    {
        // Translate with each cut. Keeping the boom on a shallow arc prevents a
        // ten-metre blink toward the lens from pitching the shot into the floor.
        float release = Ease.InOutQuad(Mathf.InverseLerp(.58f, 1f, t));
        float azimuth = yaw + Mathf.Lerp(-19f, 15f, Ease.OutCubic(t)) * (1f - release);
        float elevation = Mathf.Lerp(12f, Mathf.Clamp(pitch, 9f, 20f), Ease.OutQuad(t));
        float boom = Mathf.Lerp(4.95f, Mathf.Clamp(distance + crowdDistance, 3.9f, 5.55f), release);
        Vector3 anchor = target.position + Vector3.up * Mathf.Lerp(1.03f, height, release);
        if ((target.position - lightningMark).sqrMagnitude > .25f)
        {
            lightningSide = 0f;
            lightningMark = target.position;
        }

        Vector3 offset = Quaternion.Euler(elevation, azimuth, 0f) * Vector3.back * boom;
        Vector3 pos = ClearShot(anchor, target.position + Vector3.up * .26f, offset, .20f, ref lightningSide, LightningBoss());
        // Lead only across the screen: a trail cannot change the shot's pitch.
        Vector3 right = Quaternion.AngleAxis(azimuth + lightningSide, Vector3.up) * Vector3.right;
        float trail = Vector3.Dot(combat.UltimateOrigin - target.position, right);
        float lead = Mathf.Clamp(trail * .14f, -.66f, .66f) * (1f - release) * Mathf.Clamp01((pos - anchor).magnitude / 3f);
        Vector3 aim = anchor + right * lead;
        float roll = Mathf.Sin(t * Mathf.PI * 5f) * 1.7f * (1f - release);
        transform.SetPositionAndRotation(pos, Quaternion.LookRotation(aim - pos) * Quaternion.Euler(0f, 0f, roll));
        view.fieldOfView = Mathf.Lerp(53f, baseFov, release);
    }

    void FrameUltimate(Element elem, float progress)
    {
        float sweep = Ease.InOutCubic(progress);
        Vector3 face = head != null ? head.position : target.position + Vector3.up * eyeHeight;

        if (elem == Element.Lightning)
        {
            // The attack teleports four times. Do not bank the four unused gameplay
            // impulses and play them on top of the real impact when control returns.
            kickVelocity = kickOffset = Vector3.zero;
            init = false; // Re-anchor on the final teleport, not a stale pre-cast follow point.
            if (progress <= .24f)
            {
                lightningSide = 0f;
                lightningMark = target.position;
                float p = Ease.OutQuint(progress / .24f);
                Vector3 focus = face - Vector3.up * .20f;
                Vector3 bearing = Quaternion.AngleAxis(Mathf.Lerp(42f, 12f, p), Vector3.up) * target.forward;
                Vector3 offset = bearing * Mathf.Lerp(1.95f, 1.15f, p) + Vector3.up * .04f;
                Vector3 pos = ClearShot(focus, focus, offset, .10f, ref portraitSide);
                transform.SetPositionAndRotation(pos, Quaternion.LookRotation(focus - pos) * Quaternion.Euler(0f, 0f, Mathf.Lerp(-8f, 4f, p)));
                view.fieldOfView = Mathf.Lerp(42f, 29f, p);
            }
            else FrameLightningRush(Mathf.InverseLerp(.24f, 1f, progress));
            return;
        }

        if (elem == Element.Ice)
        {
            // 氷ULT（動画2準拠）：低め前方サイドからグッと迫り、霧弾発射直前に正面へ構える
            Vector3 focus = face - Vector3.up * Mathf.Lerp(.28f, .18f, sweep);
            Vector3 bearing = Quaternion.AngleAxis(Mathf.Lerp(38f, -14f, sweep), Vector3.up) * target.forward;
            Vector3 offset = bearing * Mathf.Lerp(2.25f, 1.18f, Ease.OutCubic(progress)) + Vector3.up * Mathf.Lerp(-.24f, .02f, sweep);
            float clear = ArenaGeometry.ClearDistance(focus, offset.normalized, offset.magnitude, .08f);
            Vector3 pos = focus + offset.normalized * Mathf.Max(.14f, clear - .04f);
            Quaternion facing = Quaternion.LookRotation(focus - pos) * Quaternion.Euler(0f, 0f, Mathf.Lerp(-6f, 4f, sweep));
            transform.SetPositionAndRotation(pos, facing);
            view.fieldOfView = Mathf.Lerp(45f, 30f, Ease.OutCubic(progress));
            return;
        }

        if (elem == Element.Wind)
        {
            // 風ULT（動画3準拠）：抜刀クローズアップから肩越しへ180°回り込み、広がる風領域を見渡す
            Vector3 focus = face - Vector3.up * Mathf.Lerp(.24f, .30f, sweep);
            Vector3 bearing = Quaternion.AngleAxis(Mathf.Lerp(58f, 168f, sweep), Vector3.up) * target.forward;
            Vector3 offset = bearing * Mathf.Lerp(1.85f, 3.65f, Ease.InOutQuad(progress)) + Vector3.up * Mathf.Lerp(-.06f, .48f, sweep);
            float clear = ArenaGeometry.ClearDistance(focus, offset.normalized, offset.magnitude, .12f);
            Vector3 pos = focus + offset.normalized * Mathf.Max(.18f, clear - .06f);
            Quaternion facing = Quaternion.LookRotation(focus - pos) * Quaternion.Euler(0f, 0f, Mathf.Lerp(-5f, 2f, sweep));
            transform.SetPositionAndRotation(pos, facing);
            view.fieldOfView = Mathf.Lerp(42f, 58f, Ease.InOutQuad(progress));
            return;
        }

        // 炎ULT（そのまま維持）
        {
            Vector3 focus = face - Vector3.up * Mathf.Lerp(.34f, .14f, sweep) + target.right * .10f;
            Vector3 bearing = Quaternion.AngleAxis(Mathf.Lerp(49f, 16f, sweep), Vector3.up) * target.forward;
            Vector3 offset = bearing * Mathf.Lerp(2.10f, 1.30f, sweep) + Vector3.up * Mathf.Lerp(-.12f, .06f, sweep);
            float clear = ArenaGeometry.ClearDistance(focus, offset.normalized, offset.magnitude, .08f);
            Vector3 position = focus + offset.normalized * Mathf.Max(.12f, clear - .04f);
            Quaternion facing = Quaternion.LookRotation(focus - position) * Quaternion.Euler(0f, 0f, Mathf.Lerp(-6f, 2f, sweep));
            transform.SetPositionAndRotation(position, facing);
            view.fieldOfView = Mathf.Lerp(42f, 34f, sweep);
        }
    }

    void OnDisable()
    {
        if (instance == this) EnemyCutInVisibility.SetHidden(false);
    }

    void OnDestroy() { RestorePlayerModel(); if (instance == this) instance = null; }
}
