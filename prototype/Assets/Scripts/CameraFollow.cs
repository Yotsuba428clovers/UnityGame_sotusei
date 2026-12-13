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
            if (!ultimateShot) RestorePlayerModel();
            ultimateShot = true;
            FrameUltimate(combat.UltimateElement, combat.UltimateWindupProgress);
            if (hideEnemiesForCutIn) FitUltimatePortrait();
            return;
        }
        if (ultimateShot)
        {
            ultimateShot = false;
            view.fieldOfView = baseFov;
            if (firstPerson) HidePlayerModel();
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
        if (!init) { smoothed = focus; init = true; }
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
                // The closer default shows the costume. Only dense packs widen it.
                crowdTarget = Mathf.InverseLerp(4f, 8f, close) * .90f;
            }
            crowdDistance = Mathf.Lerp(crowdDistance, crowdTarget, 1f - Mathf.Exp(-4f * dt));
            float orbit = distance + crowdDistance;
            Vector3 direction = rot * Vector3.back;
            float clear = ArenaGeometry.ClearDistance(smoothed, direction, orbit, .20f);
            pos = smoothed + direction * Mathf.Max(0f, clear - (clear < orbit ? .12f : 0f));
        }

        // 方向性インパクトキックのバネ減衰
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

    void FrameUltimate(Element elem, float progress)
    {
        float sweep = Ease.InOutCubic(progress);
        Vector3 face = head != null ? head.position : target.position + Vector3.up * eyeHeight;

        if (elem == Element.Lightning)
        {
            // 雷ULT（動画1準拠）：冒頭は鋭く顔へ寄り、後半は瞬間移動範囲斬撃全体を激しいFOVモーションブラーで俯瞰
            if (progress <= .24f)
            {
                float p = Ease.OutQuint(progress / .24f);
                Vector3 focus = face - Vector3.up * .20f;
                Vector3 bearing = Quaternion.AngleAxis(Mathf.Lerp(42f, 12f, p), Vector3.up) * target.forward;
                Vector3 offset = bearing * Mathf.Lerp(1.95f, 1.15f, p) + Vector3.up * .04f;
                Vector3 pos = focus + offset;
                transform.SetPositionAndRotation(pos, Quaternion.LookRotation(focus - pos) * Quaternion.Euler(0f, 0f, Mathf.Lerp(-8f, 4f, p)));
                view.fieldOfView = Mathf.Lerp(42f, 29f, p);
            }
            else
            {
                float p = (progress - .24f) / .76f;
                // Each blink is a cut. Follow the torso rather than an empty arena
                // origin, leaving room on the return side for the previous trail.
                Vector3 center = combat.UltimateOrigin + Vector3.up * .93f;
                Vector3 actor = target.position + Vector3.up * .93f;
                // A distant blink can land ten metres from the cast origin.
                // Bound the composition offset so the actor remains in view.
                center = actor + Vector3.ClampMagnitude(center - actor, 4.5f);
                Vector3 focus = Vector3.Lerp(center, actor, .68f);
                float orbit = Mathf.Lerp(-21f, 23f, Ease.OutCubic(p));
                Vector3 backDir = Quaternion.AngleAxis(orbit, Vector3.up) * (-combat.UltimateForward);
                // Lift over near-side plinths instead of swinging behind them.
                float pullDist = Mathf.Lerp(3.25f, 3.95f, Ease.OutQuad(p));
                Vector3 camPos = Vector3.Lerp(center, actor, .90f) + backDir * pullDist
                               + Vector3.up * Mathf.Lerp(3.50f, 4.05f, p);
                // 瞬間移動ラッシュに合わせた微細なモーションシェイク＆ダッチロール
                camPos += new Vector3(Mathf.Sin(Time.unscaledTime * 62f), Mathf.Cos(Time.unscaledTime * 54f), 0f) * .085f;
                float roll = Mathf.Sin(p * Mathf.PI * 5f) * 2.5f;
                transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(focus - camPos) * Quaternion.Euler(0f, 0f, roll));
                // 強烈なFOV伸縮でスピード・モーションブラー感を演出
                view.fieldOfView = Mathf.Lerp(56f, 48f, Ease.OutQuad(p));
            }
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
