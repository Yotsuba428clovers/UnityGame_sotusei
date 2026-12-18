using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 雑魚・ボス共通。固有属性・弱点・耐性は持たず、攻撃属性による状態異常だけを受ける。
// 炎:吹き飛ばし 氷:鈍足 雷:スタン 風:引き寄せ
// 氷の必殺技: 凍結(動けず攻撃不可・ノックバックなし)
public class Enemy : MonoBehaviour
{
    public enum AttackStyle { Melee, GroundSlam, WolfLunge, SlimeTackle }
    public AttackStyle attackStyle;
    [Min(.5f)] public float slamRadius=3.6f;
    [Min(1f)] public float lungeDistance = 3.4f;
    public bool showAttackWarning=true;
    public static readonly List<Enemy> All = new List<Enemy>();
    public static Enemy Boss;

    [Header("ステータス")]
    public float maxHp = 60f;
    public float moveSpeed = 3.2f;
    public float bodyRadius = 0.5f;
    [Tooltip("スポナーの身長自動調整の目標高さ(m)。0以下ならプレイヤー身長に合わせる")]
    public float preferredHeight = 0f;
    [Tooltip("スポナー標準HPに対する倍率（1=標準、スライム等の軽量敵は0.8など）")]
    public float spawnerHpMultiplier = 1f;
    [Tooltip("スポナー標準攻撃力に対する倍率")]
    public float spawnerDamageMultiplier = 1f;

    [Header("攻撃")]
    public float attackRange = 1.7f;
    public float attackDamage = 16f;
    public float attackCooldown = 1.35f;
    public float attackWindup = 0.4f;
    public float attackRecovery = 0.4f;   // ダメージ判定の後、動き出すまでの硬直(攻撃モーションの後半の長さ)

    [Header("旧演出の参照（互換用・生成なし）")]
    [Tooltip("既存のシーン・設定ツール用に保持。攻撃演出は共通パーティクルで再生。")]
    public GameObject attackFx;
    [Tooltip("生成位置の基準。未設定なら敵自身。手や武器のTransformを指定できます。")]
    public Transform attackFxOrigin;
    [Tooltip("基準Transformからのローカル位置オフセット。")]
    public Vector3 attackFxOffset = new Vector3(0f, 1f, 1f);
    [Tooltip("基準Transformからの回転オフセット（度）。")]
    public Vector3 attackFxRotation = Vector3.zero;
    [Min(0.01f)] public float attackFxScale = 1f;

    [Header("ボス")]
    public bool isBoss;

    [Header("やられ演出")]
    public AnimationClip deathAnimation;
    [Tooltip("旧撃破Prefabの参照。既存データを保持し、演出は共通パーティクルで再生。")]
    public GameObject customDeathFx;
    public float deathLaunchSpeed = 14f;   // 吹っ飛ぶ水平速度
    public float deathLaunchUp = 9f;       // 上方向の初速
    public float deathSpin = 720f;         // 回転速度(度/秒)
    public float deathTime = 0.9f;         // 消えるまでの時間

    public float Hp { get; private set; }
    Element primer;
    float primeUntil = float.NegativeInfinity;
    public float PrimeRemaining => Mathf.Max(0f, primeUntil - Time.time);
    public Element? PrimedElement => !IsDead && PrimeRemaining > 0f ? primer : (Element?)null;
    public int WardRemaining { get; private set; }
    public int WardCapacity { get; private set; }
    public bool IsSoftWard { get; private set; }
    public float WardGauge01 => IsSoftWard ? softWardGauge :
        WardCapacity > 0 ? WardRemaining / (float)WardCapacity : 0f;
    float softWardGauge;
    public Element ReactionOpener { get; private set; }
    public Element ReactionFinisher { get; private set; }
    public float LastReactionAt { get; private set; } = float.NegativeInfinity;
    public string LastReaction => float.IsNegativeInfinity(LastReactionAt) ? "" : ElementReactions.Name(ReactionOpener, ReactionFinisher);
    public bool IsDead { get; private set; }
    public bool IsFrozen => Time.time < frozenUntil;
    public bool IsBurning => Time.time < burnUntil;
    public bool IsChilled => Time.time < slowUntil;
    public bool IsShocked => Time.time < shockUntil;
    public bool IsWinded => Time.time < windUntil;
    public bool IsBroken => Time.time < breakUntil;
    public bool HitFlash => Time.time < flashUntil;
    public bool IsLungeWindup { get; private set; }
    public bool IsLungeDashing { get; private set; }
    public bool IsLungeRecovering { get; private set; }
    public float WolfBiteContactStart => BiteStart;
    internal bool WolfMotionPaused => Time.unscaledTime < impactPauseUntil;
    public int WolfBiteHitFrame { get; private set; } = -1;
    public bool IsApproaching { get; private set; }
    internal bool MotionHeld => Time.unscaledTime < impactPauseUntil || IsFrozen || IsBroken;
    public float LungeProgress => IsLungeWindup || IsLungeDashing || IsLungeRecovering
        ? Mathf.Clamp01((Time.time - lungePhaseStarted) / Mathf.Max(.001f,
            IsLungeWindup ? WarningDuration : IsLungeDashing ? LungeDuration : attackRecovery))
        : 0f;
    public Element LastAppliedElement { get; private set; }
    public float BreakRemaining { get; private set; } = 100f;
    public void DamageBreak(float amount)
    {
        if(!isBoss||IsDead||WardRemaining>0)return;
        BreakRemaining-=amount;
        if(BreakRemaining<=0)
        {
            BreakRemaining=100;breakUntil=Time.time+3f;stunUntil=Mathf.Max(stunUntil,breakUntil);
            CancelAttack();knockVel=Vector3.zero;
            Element elem = player != null ? player.CurrentElement : LastAppliedElement;
            Color breakCol = ElementUtil.GetColor(elem);
            BreakEyeCutIn.Trigger(elem, isBossBreak: true);
            EnemySparks.Break(transform.position + Vector3.up * 1.4f, breakCol, true);
            CameraFollow.Shake(.36f, .26f);
            StatusCutIn.ShowStatus("BREAK", "ブレイク！", "BOSS BREAK!", "ボスが体勢を崩した！ 大ダメージの好機！", "The boss is staggered — unleash your combo!", elem, 3);
        }
    }
    public float Radius { get { return bodyRadius * transform.localScale.x; } }

    PlayerCombat player;
    Vector3 knockVel;
    static int effectFrame = -1, damagePopups, deathEffects;
    static float nextGlobalEnemySwing;
    CombatPulse activeGlint;
    float airTime, airHeight, airOffset, lungeGroundY;
    float impactPauseUntil;
    float nextAttack, stunUntil, slowUntil, burnUntil, flashUntil, frozenUntil;
    float nextScorchTick;
    int scorchTicks;
    float shockUntil, windUntil, breakUntil;
    float nextWardPopupAt;
    Coroutine attack;
    Vector3 lastHitDir;   // 最後に受けた攻撃の方向
    Vector3 hitTrembleOffset;
    SquashStretch squash;
    Collider[] cols;
    Animator anim;
    EnemyHitPose hitPose;
    bool hasSpeedParam;
    CombatPulse activeWarning;
    internal EnemySpawner openingWave;
    float WarningDuration => Mathf.Max(attackWindup, .44f);
    float MeleeHitRadius => attackRange + .6f;
    const float BiteStart = .22f, BiteRadius = 1.85f;
    const float TackleRadius = 1.2f;
    float lungePhaseStarted;
    float LungeDuration => attackStyle == AttackStyle.SlimeTackle ? .18f : .20f;
    float GlintHeight => isBoss ? 2.55f : attackStyle == AttackStyle.WolfLunge ? 1.15f : 1.55f;

    // 柱・障害物回避ステアリング＆スタック脱出用状態
    int avoidSign = 1;
    float avoidCommitUntil;
    float forceAvoidUntil;
    float stuckTimer;
    Vector3 lastProgressPos;

    void Awake() { EnemyCutInVisibility.Track(gameObject); }
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); if (Boss == this) Boss = null; hitPose?.Clear(); CancelAttack(); }
    void ClearWarning()
    {
        if (activeWarning != null) Destroy(activeWarning.gameObject);
        activeWarning = null;
        ClearGlint();
    }
    void ClearGlint()
    {
        if (activeGlint != null) Destroy(activeGlint.gameObject);
        activeGlint = null;
    }
    void CancelAttack()
    {
        if (attack != null) StopCoroutine(attack);
        attack = null;
        IsLungeWindup = false;
        IsLungeRecovering = false;
        if (IsLungeDashing) LandLunge();
        ClearWarning();
    }

    // Colliderが無いPrefabでも攻撃が当たるように、見た目の大きさに合わせて自動で付ける
    void EnsureCollider()
    {
        if (GetComponentInChildren<Collider>() != null) return;   // 既にあれば何もしない

        var rs = GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);

        Vector3 s = transform.lossyScale;
        var col = gameObject.AddComponent<CapsuleCollider>();
        float sy = Mathf.Max(0.0001f, s.y);
        col.radius = Mathf.Max(b.size.x, b.size.z) * 0.5f / Mathf.Max(0.0001f, Mathf.Max(s.x, s.z));
        col.height = Mathf.Max(b.size.y / sy, col.radius * 2f);
        Vector3 localCenter = transform.InverseTransformPoint(b.center);
        // 巨大ボス等のコライダー底面が地面より下へ突き抜けてプレイヤーを床下へ押し出すのを防ぐ
        localCenter.y = Mathf.Max(localCenter.y, col.height * 0.5f);
        col.center = localCenter;
    }
    void Start()
    {
        Hp = maxHp;
        EnsureCollider();
        cols = GetComponentsInChildren<Collider>();
        if (isBoss) Boss = this;
        player = FindFirstObjectByType<PlayerCombat>();
        anim = GetComponentInChildren<Animator>();
        if (anim != null) anim.applyRootMotion = false;   // モデルだけが動いて、当たり判定が置いていかれるのを防ぐ
        hasSpeedParam = AnimHelper.Has(anim, "Speed", AnimatorControllerParameterType.Float);
        hitPose = new EnemyHitPose(transform, anim);
        if (attackStyle == AttackStyle.SlimeTackle) SlimeMotion.Attach(this, anim);
        avoidSign = (GetInstanceID() & 1) == 0 ? 1 : -1;
        lastProgressPos = transform.position;

        if(GetComponent<EnemyStatusVisual>()==null)gameObject.AddComponent<EnemyStatusVisual>();
        squash = SquashStretch.Attach(gameObject);
        if (isBoss && player != null) StartCoroutine(PreventSpawnOverlapWithPlayer());
    }

    // ボス出現直後にプレイヤーと重なっていた場合、離れるまで一時的に物理衝突を無視して地面すり抜けを防ぐ
    IEnumerator PreventSpawnOverlapWithPlayer()
    {
        var playerCc = player != null ? player.GetComponent<CharacterController>() : null;
        if (playerCc == null || cols == null || cols.Length == 0) yield break;

        bool anyOverlapping = false;
        Bounds pb = playerCc.bounds;
        pb.Expand(.5f);
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] != null && cols[i].enabled && cols[i].bounds.Intersects(pb))
            {
                anyOverlapping = true;
                Physics.IgnoreCollision(playerCc, cols[i], true);
            }
        }
        if (!anyOverlapping) yield break;

        float limit = Time.time + 3.0f;
        while (Time.time < limit && !IsDead && playerCc != null)
        {
            yield return null;
            pb = playerCc.bounds;
            pb.Expand(.25f);
            bool stillTouching = false;
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null && cols[i].enabled && cols[i].bounds.Intersects(pb))
                {
                    stillTouching = true;
                    break;
                }
            }
            if (!stillTouching) break;
        }

        if (playerCc != null && cols != null)
            for (int i = 0; i < cols.Length; i++)
                if (cols[i] != null) Physics.IgnoreCollision(playerCc, cols[i], false);
    }

    void ClearTremble()
    {
        if (hitTrembleOffset.sqrMagnitude > 0f)
        {
            transform.position -= hitTrembleOffset;
            hitTrembleOffset = Vector3.zero;
        }
    }

    void Update()
    {
        IsApproaching = false;
        TickMovement();
        // A stationary slime must not run its walk loop during its charge or recovery.
        if (attackStyle == AttackStyle.SlimeTackle && hasSpeedParam)
            anim.SetFloat("Speed", IsApproaching ? 1f : 0f);
    }

    void TickMovement()
    {
        ClearTremble();
        hitPose?.Restore();
        if (SettingsMenu.BlocksGameplay || (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing)) return;
        if (IsDead) return;
        if (scorchTicks > 0 && Time.time >= nextScorchTick)
        {
            scorchTicks--;
            nextScorchTick += .5f;
            ApplyDamage(8f, Element.Fire, DamagePopup.DamageKind.DoT);
            if (IsDead) return;
        }

        if (Time.unscaledTime < impactPauseUntil)
        {
            // Hit Stop 中はアニメ・ノックバックを停止しつつ、打撃の衝撃で小刻みに微振動させる
            if (anim != null) anim.speed = 0f;
            Vector3 side = lastHitDir.sqrMagnitude > .001f ? Vector3.Cross(Vector3.up, lastHitDir).normalized : transform.right;
            float amp = (isBoss ? .035f : .065f) * Mathf.Sin(Time.unscaledTime * 115f);
            hitTrembleOffset = side * amp;
            transform.position += hitTrembleOffset;
            return;
        }
        if (anim != null) anim.speed = IsFrozen || IsBroken ? 0f : (IsChilled ? 0.55f : 1f);
        if (player == null || player.IsDead)
        {
            if (hasSpeedParam && attackStyle != AttackStyle.SlimeTackle) anim.SetFloat("Speed", 0f, 0.1f, Time.deltaTime);
            return;
        }

        Vector3 to = player.transform.position - transform.position;
        to.y = 0f;
        float dist = to.magnitude;
        Vector3 dir = dist > 0.01f ? to / dist : transform.forward;
        bool stunned = Time.time < stunUntil || airTime > 0f;

        // Keep a committed dash on its indicated track instead of drifting with the pack.
        // A strike can still knock the attacker away or interrupt it.
        Vector3 move = IsFrozen ? Vector3.zero : knockVel + (IsLungeDashing ? Vector3.zero : Separation());
        // イージング指数減衰（EaseOut）：初速で勢いよく吹き飛び、摩擦で滑らかに減速停止する
        knockVel = Vector3.Lerp(knockVel, Vector3.zero, 1f - Mathf.Exp(-10.5f * Time.deltaTime));
        if (knockVel.sqrMagnitude < .04f) knockVel = Vector3.zero;

        float walkSpeed = 0f;
        if (!stunned && attack == null)
        {
            float speed = moveSpeed * (Time.time < slowUntil ? 0.45f : 1f);
            bool hasClearLine = ArenaGeometry.ClearPath(transform.position, player.transform.position);
            bool shouldChase = dist > attackRange * 0.8f || !hasClearLine;
            Vector3 moveDir = shouldChase ? ComputeSteerDirection(dir) : dir;
            if (moveDir.sqrMagnitude > .001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDir), 10f * Time.deltaTime);
            if (shouldChase)
            {
                move += moveDir * speed;
                walkSpeed = speed;
                TrackObstacleStuck();
            }
            else
            {
                stuckTimer = 0f;
                lastProgressPos = transform.position;
            }
            if (dist <= attackRange && Time.time >= nextAttack && (isBoss || Time.time >= nextGlobalEnemySwing) && hasClearLine)
            {
                if (!isBoss)
                    nextGlobalEnemySwing = Time.time + (openingWave && openingWave.ReserveOpeningRead()
                        ? WarningDuration + .08f : .24f);
                attack = StartCoroutine(AttackRoutine());
            }
        }
        if (hasSpeedParam && attackStyle != AttackStyle.SlimeTackle) anim.SetFloat("Speed", walkSpeed, 0.1f, Time.deltaTime);
        Vector3 position = transform.position;
        Vector3 step = move * Time.deltaTime;
        if (step.sqrMagnitude > .000001f)
        {
            float distance = step.magnitude;
            Vector3 heading = step / distance;
            float probeRad = Mathf.Min(.45f, Radius);
            Vector3 probeOrigin = position + Vector3.up * (.75f - airOffset);
            float clear = ArenaGeometry.ClearDistance(probeOrigin, heading, distance, probeRad);
            if (clear >= distance * .35f)
            {
                position += heading * clear;
            }
            else
            {
                // 柱や壁に正面衝突した場合は左右へ滑らかに壁ずりスライドして引っかかりを防ぐ
                Vector3 slideA = Quaternion.Euler(0f, 68f * avoidSign, 0f) * heading;
                Vector3 slideB = Quaternion.Euler(0f, -68f * avoidSign, 0f) * heading;
                float clearA = ArenaGeometry.ClearDistance(probeOrigin, slideA, distance, probeRad);
                float clearB = ArenaGeometry.ClearDistance(probeOrigin, slideB, distance, probeRad);
                if (clearA >= clearB && clearA > .002f) position += slideA * clearA;
                else if (clearB > .002f) { avoidSign = -avoidSign; position += slideB * clearB; }
                else position += heading * clear;
            }
        }
        if (step.sqrMagnitude > .000001f && ArenaGeometry.SampleMeadowFloor(position, out var meadow))
            position.y = meadow.point.y + airOffset;
        if (airTime > 0f && !IsFrozen)
        {
            airTime = Mathf.Max(0f, airTime - Time.deltaTime);
            float progress = 1f - airTime / .45f;
            position.y -= airOffset;
            airOffset = 4f * airHeight * progress * (1f - progress);
            position.y += airOffset;
            if (airTime <= 0f) squash?.Squash(.28f, 3f);
        }
        IsApproaching = attackStyle == AttackStyle.SlimeTackle && walkSpeed > 0f && attack == null && !MotionHeld &&
            Vector3.ProjectOnPlane(position - transform.position, Vector3.up).sqrMagnitude > .0000001f;
        transform.position = position;
    }

    void LateUpdate()
    {
        // The small warning glint travels with an attacker displaced during windup.
        if (activeGlint)
            activeGlint.transform.position = transform.position + Vector3.up * GlintHeight;
        // Separation can move a melee attacker during windup. Slams stay at their original point.
        if (activeWarning && attackStyle == AttackStyle.Melee)
            activeWarning.SetWarningCenter(transform.position);
        if (IsDead || hitPose == null) return;
        bool held = Time.unscaledTime < impactPauseUntil || IsFrozen || SettingsMenu.BlocksGameplay ||
            (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing);
        hitPose.Sample(held ? 0f : Time.deltaTime);
    }
    static readonly float[] SteerAngles = { 35f, 65f, 95f, 125f };

    // 柱や壁の後ろで直線移動が塞がれたとき、左右へ回り込んでプレイヤーへ到達する障害物回避ステアリング
    Vector3 ComputeSteerDirection(Vector3 directDir)
    {
        Vector3 probeOrigin = transform.position + Vector3.up * .75f;
        float probeRadius = Mathf.Clamp(Radius * .70f, .28f, .52f);
        float lookAhead = Mathf.Clamp(Radius + 1.6f, 1.9f, 3.4f);

        float directClear = ArenaGeometry.ClearDistance(probeOrigin, directDir, lookAhead, probeRadius);
        if (Time.time >= forceAvoidUntil && directClear >= lookAhead * .92f)
            return directDir;

        Vector3 bestDir = directDir;
        float bestScore = (directClear / lookAhead) * 1.4f;
        int bestSign = avoidSign;
        bool committed = Time.time < avoidCommitUntil;

        for (int s = 0; s < 2; s++)
        {
            int sign = s == 0 ? avoidSign : -avoidSign;
            for (int i = 0; i < SteerAngles.Length; i++)
            {
                Vector3 cand = Quaternion.Euler(0f, SteerAngles[i] * sign, 0f) * directDir;
                float clear = ArenaGeometry.ClearDistance(probeOrigin, cand, lookAhead, probeRadius);
                if (clear < .45f) continue;

                float openness = clear / lookAhead;
                float forwardness = Vector3.Dot(cand, directDir);
                float sideBias = (sign == avoidSign) ? (committed ? .42f : .18f) : 0f;
                // 少し進んだ先からプレイヤーへ通じている方向を優遇し、柱の角を素早く回り込む
                Vector3 nextProbe = probeOrigin + cand * Mathf.Min(clear * .8f, 1.5f);
                float cornerBonus = ArenaGeometry.ClearDistance(nextProbe, directDir, 2.2f, probeRadius * .75f) >= 2.0f ? .45f : 0f;

                float score = openness * 1.85f + forwardness * .55f + sideBias + cornerBonus;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDir = cand;
                    bestSign = sign;
                }
            }
        }

        if (bestSign != avoidSign && !committed)
            avoidSign = bestSign;
        if (bestDir != directDir)
            avoidCommitUntil = Mathf.Max(avoidCommitUntil, Time.time + .70f);
        return bestDir;
    }

    // 移動中なのに一定時間ほとんど前進できない場合は強制的に回避方向を強めてスタックを解消
    void TrackObstacleStuck()
    {
        stuckTimer += Time.deltaTime;
        if (stuckTimer < .55f) return;
        stuckTimer = 0f;
        Vector3 delta = transform.position - lastProgressPos;
        delta.y = 0f;
        lastProgressPos = transform.position;
        if (delta.sqrMagnitude < .28f * .28f)
        {
            avoidSign = -avoidSign;
            avoidCommitUntil = Time.time + 1.05f;
            forceAvoidUntil = Time.time + .90f;
        }
    }

    // 敵同士が重なりすぎないように
    Vector3 Separation()
    {
        Vector3 push = Vector3.zero;
        Vector3 position = transform.position;
        float radius = Radius;
        for (int i = 0; i < All.Count; i++)
        {
            Enemy o = All[i];
            if (o == this) continue;
            Vector3 d = position - o.transform.position;
            d.y = 0f;
            float min = radius + o.Radius;
            float squared = d.sqrMagnitude;
            if (squared >= min * min || squared <= .000001f) continue;
            float distance = Mathf.Sqrt(squared);
            push += d * ((min - distance) / distance);
        }
        return push * 4f;
    }

    void DamagePlayer()
    {
        float before = player.Hp;
        player.TakeDamage(attackDamage);
        if (player.Hp >= before) return;
        if (attackStyle == AttackStyle.WolfLunge) WolfBiteHitFrame = Time.frameCount;
        Vector3 point = player.transform.position + Vector3.up * .9f;
        Vector3 direction = Vector3.ProjectOnPlane(point - transform.position, Vector3.up).normalized;
        EnemySparks.Contact(point - direction * .24f, direction);
    }

    float ClearLungeDistance(Vector3 direction, float distance) =>
        ArenaGeometry.ClearDistance(transform.position + Vector3.up * .65f, direction, distance, Mathf.Min(.42f, Radius));

    IEnumerator AttackRoutine()
    {
        if (attackStyle == AttackStyle.WolfLunge || attackStyle == AttackStyle.SlimeTackle)
        {
            yield return LungeRoutine();
            yield break;
        }

        Vector3 impactPosition=transform.position;
        nextAttack = Time.time + attackCooldown + Random.Range(0f, 0.5f);
        AnimHelper.Trigger(anim, "Attack");
        squash?.Squash(.14f);
        CombatPresentation.Sound(2,transform.position);
        float windup = WarningDuration;
        if(showAttackWarning)
        {
            activeWarning = CombatPulse.Create(impactPosition, CombatPulse.DangerRed,
                attackStyle == AttackStyle.GroundSlam ? slamRadius : MeleeHitRadius, windup, true, enemyEffect: true);
            activeGlint=CombatPulse.AttackGlint(transform.position + Vector3.up * (isBoss ? 2.55f : 1.55f), windup);
        }
        yield return new WaitForSeconds(windup);   // 攻撃モーションの「当たる瞬間」まで
        ClearWarning();
        if (!IsDead && player != null)
        {
            squash?.Stretch(.18f, 2f);
            bool slam = attackStyle == AttackStyle.GroundSlam;
            CombatPresentation.Sound(slam ? 3 : 0, transform.position);
            if (slam)
            {
                CombatPulse.BossSlam(impactPosition, slamRadius);
                EnemySparks.Slam(impactPosition, slamRadius);
            }
            else
                EnemySparks.Scuff(transform.position + transform.forward * .7f, transform.forward);
            if(slam && Camera.main!=null && Vector3.Distance(Camera.main.transform.position,impactPosition)<20)
                CameraFollow.Shake(.16f,.22f);
            Vector3 d = player.transform.position - (slam?impactPosition:transform.position);
            d.y = 0f;
            if (d.magnitude <= (slam ? slamRadius : MeleeHitRadius) &&
                ArenaGeometry.ClearPath(transform.position, player.transform.position)) DamagePlayer();
        }
        yield return new WaitForSeconds(attackRecovery);   // モーションの残りが終わるまで動かない
        attack = null;
    }

    // オオカミの飛びかかりとスライムの体当たりは予告経路と壁判定を共有。
    IEnumerator LungeRoutine()
    {
        // The slime commits early to a grounded body check. Its visual child alone hops.
        bool tackle = attackStyle == AttackStyle.SlimeTackle;
        float hitRadius = tackle ? TackleRadius : BiteRadius;
        float hitStart = tackle ? 0f : BiteStart;
        float dashDuration = LungeDuration;
        nextAttack = Time.time + attackCooldown + Random.Range(0f, tackle ? .5f : .35f);
        lungePhaseStarted = Time.time;
        IsLungeWindup = true;
        if (!tackle)
        {
            AnimHelper.Trigger(anim, "Attack");
            squash?.Squash(.22f);
        }
        CombatPresentation.Sound(2, transform.position);

        float windup = WarningDuration;
        Vector3 lungeDir = transform.forward;
        if (player != null)
        {
            Vector3 toP = Vector3.ProjectOnPlane(player.transform.position - transform.position, Vector3.up);
            if (toP.sqrMagnitude > .01f)
            {
                lungeDir = toP.normalized;
                transform.rotation = Quaternion.LookRotation(lungeDir);
            }
        }

        if (showAttackWarning)
        {
            // Hold the red floor through active contact. Offset the longer lifetime
            // so red still begins .20s before the earliest possible impact.
            float hold = dashDuration;
            activeWarning = CombatPulse.Create(transform.position, CombatPulse.DangerRed,
                hitRadius, windup + hold, true, enemyEffect: true, contactDelay: hitStart * dashDuration - hold, expirySlack: tackle ? 0f : .20f);
            activeGlint = CombatPulse.AttackGlint(transform.position + Vector3.up * GlintHeight,
                windup, hitStart * dashDuration);
        }

        // 予兆中は低く身を屈めながらターゲット方向へ微追尾
        Vector3 pathOrigin = transform.position;
        float pathEnd = lungeDistance;
        float trackUntil = windup * (tackle ? .28f : .65f);
        for (float t = 0f; t < windup; t += Time.deltaTime)
        {
            if (IsDead || IsFrozen) { CancelAttack(); yield break; }
            if (player != null && t < trackUntil)
            {
                Vector3 toP = Vector3.ProjectOnPlane(player.transform.position - transform.position, Vector3.up);
                if (toP.sqrMagnitude > .01f)
                {
                    lungeDir = Vector3.Slerp(lungeDir, toP.normalized, Time.deltaTime * 8f).normalized;
                    transform.rotation = Quaternion.LookRotation(lungeDir);
                }
            }
            // Follow the actual aim, including its final locked phase. A wall can stop
            // the wolf before bites activate, in which case the path becomes a disk.
            pathOrigin = transform.position;
            pathEnd = ClearLungeDistance(lungeDir, lungeDistance);
            if (activeWarning)
                activeWarning.SetLungePath(pathOrigin, lungeDir, Mathf.Min(pathEnd, lungeDistance * hitStart), pathEnd);
            yield return null;
        }

        ClearGlint();
        IsLungeWindup = false;
        if (IsDead || IsFrozen) { CancelAttack(); yield break; }

        // 高速跳躍突進フェーズ（壁・柱を貫通しないようClearDistanceで安全移動）
        IsLungeDashing = true;
        lungePhaseStarted = Time.time;
        if (!tackle) squash?.Stretch(.24f, 2.2f);
        CombatPresentation.Sound(0, transform.position);
        float dashSpeed = lungeDistance / dashDuration;
        bool hitPlayer = false;
        lungeGroundY = transform.position.y;
        float remaining = pathEnd;

        for (float t = 0f; t < dashDuration;)
        {
            if (IsDead || IsFrozen) break;
            float stepTime = Time.deltaTime;
            if (tackle && stepTime <= 0f) { yield return null; continue; }
            float p = Mathf.Clamp01(t / dashDuration);
            // A partial last frame must never extend the bite past the previewed end.
            float stepDist = Mathf.Min(remaining, dashSpeed * stepTime);
            remaining -= stepDist;
            float clear = ClearLungeDistance(lungeDir, stepDist);
            Vector3 nextPos = transform.position + lungeDir * clear;
            if (ArenaGeometry.SampleMeadowFloor(nextPos, out var floor)) lungeGroundY = floor.point.y;
            float jumpArc = tackle ? 0f : Mathf.Sin(p * Mathf.PI) * .48f;
            nextPos.y = lungeGroundY + jumpArc;
            transform.position = nextPos;

            // 突進中の接触判定（1回のみヒット）
            if (!hitPlayer && player != null && p >= hitStart)
            {
                Vector3 toPlayer = player.transform.position - transform.position;
                toPlayer.y = 0f;
                // Sweep the whole step even on a slow frame. Displacement may interrupt
                // contact but must never redirect it beyond the last preview.
                if (tackle)
                    toPlayer += lungeDir * Mathf.Clamp(-Vector3.Dot(toPlayer, lungeDir), 0f, clear);
                Vector3 fromPath = Vector3.ProjectOnPlane(player.transform.position - pathOrigin, Vector3.up);
                float along = Mathf.Clamp(Vector3.Dot(fromPath, lungeDir), Mathf.Min(pathEnd, lungeDistance * hitStart), pathEnd);
                if (toPlayer.sqrMagnitude <= hitRadius * hitRadius &&
                    (fromPath - lungeDir * along).sqrMagnitude <= hitRadius * hitRadius &&
                    ArenaGeometry.ClearPath(transform.position, player.transform.position))
                {
                    hitPlayer = true;
                    if (tackle) remaining = 0f;
                    ClearWarning();
                    DamagePlayer();
                }
            }
            yield return null;
            // Use the actual step duration for the tackle; preserve wolf cadence.
            t += tackle ? stepTime : Time.deltaTime;
        }

        // 着地と硬直
        LandLunge();
        ClearWarning();
        if (!tackle) squash?.Squash(.16f);

        if (!hitPlayer && !IsDead)
        {
            EnemySparks.Scuff(transform.position + lungeDir * .55f, lungeDir);
        }

        IsLungeRecovering = true;
        lungePhaseStarted = Time.time;
        yield return new WaitForSeconds(attackRecovery);
        IsLungeRecovering = false;
        attack = null;
    }

    // Storm Court does not use the MeadowFloor layer; restore the takeoff plane there.
    // This also runs if a freeze, launch or interruption cancels the coroutine midair.
    void LandLunge()
    {
        Vector3 p = transform.position;
        p.y = ArenaGeometry.SampleMeadowFloor(p, out var floor) ? floor.point.y : lungeGroundY;
        transform.position = p;
        IsLungeDashing = false;
    }

    // 凍結: 動けず、攻撃もできない(ボスは凍結時間が短い)
    public void Freeze(float duration)
    {
        if (IsDead) return;
        bool newlyFrozen = !IsFrozen;
        frozenUntil = Mathf.Max(frozenUntil, Time.time + (isBoss ? duration * 0.3f : duration));
        stunUntil = Mathf.Max(stunUntil, frozenUntil);
        CancelAttack();
        knockVel = Vector3.zero;
        windUntil=0;
        if (newlyFrozen)
            StatusCutIn.ShowStatus("FREEZE", "凍結！", "FROZEN!", "氷結により敵の動きを完全に封じた！", "Target is frozen solid and immobilized!", Element.Ice, 2);
    }

    public void Interrupt(float duration)
    {
        if (IsDead) return;
        stunUntil = Mathf.Max(stunUntil, Time.time + duration);
        CancelAttack();
    }

    public void PauseOnHit(float until)
    {
        if (!IsDead) impactPauseUntil = Mathf.Max(impactPauseUntil, until);
    }

    public void Launch(float height)
    {
        if (IsDead || IsFrozen || isBoss || airTime > 0f) return;
        airTime = .45f;
        airHeight = height;
        squash?.Stretch(.28f, 3f);
        Interrupt(airTime);
    }

    public void PullToward(Vector3 destination, float maxDistance)
    {
        if (IsDead || IsFrozen || isBoss) return;
        Vector3 offset = Vector3.ProjectOnPlane(destination - transform.position, Vector3.up);
        float distance = Mathf.Min(offset.magnitude, maxDistance);
        float speed = Mathf.Sqrt(2f * 25f * distance);
        knockVel = offset.normalized * speed;
        if (distance > .01f) hitPose?.Contact(offset, Mathf.Clamp01(distance / 2f), isBoss, WardRemaining > 0);
        Interrupt(speed / 25f);
    }

    // A large enemy can be in sword range even when its root is several metres away.
    public Vector3 AttackTargetFrom(Vector3 origin)
    {
        if (!isBoss || cols == null) return transform.position;

        Vector3 nearest = transform.position;
        float bestDistance = float.PositiveInfinity;
        foreach (var body in cols)
        {
            if (body == null || !body.enabled || body.isTrigger || !body.gameObject.activeInHierarchy)
                continue;
            Bounds bounds = body.bounds;
            var sample = new Vector3(origin.x, bounds.center.y, origin.z);
            Vector3 surface = body.ClosestPoint(sample);
            surface.y = transform.position.y;
            float distance = (surface - origin).sqrMagnitude;
            if (distance >= bestDistance) continue;
            nearest = surface;
            bestDistance = distance;
        }
        return nearest;
    }

    public void Scorch()
    {
        if (IsDead || WardRemaining > 0) return;
        scorchTicks = 3;
        nextScorchTick = Time.time + .5f;
        burnUntil = Mathf.Max(burnUntil, Time.time + 1.5f);
    }

    public void SetWard(int segments)
    {
        WardCapacity = Mathf.Max(0, segments);
        WardRemaining = WardCapacity;
        IsSoftWard = false;
        softWardGauge = 0f;
    }

    internal void SetSoftWard()
    {
        SetWard(1);
        IsSoftWard = true;
        softWardGauge = 1f;
    }

    bool ChipSoftWard(float amount)
    {
        if (!IsSoftWard || WardRemaining <= 0 || IsDead || amount <= 0f) return false;
        softWardGauge = Mathf.Max(0f, softWardGauge - amount);
        if (softWardGauge > .0001f) return false;

        softWardGauge = 0f;
        WardRemaining = 0;
        knockVel = Vector3.zero;
        Interrupt(.56f);
        squash?.Squash(.23f, 5f);
        CombatPresentation.SoftWardBreak(transform.position + Vector3.up * .92f);
        return true;
    }

    // Only an explicit weapon strike can consume a primer. Splash, upgrades and DOT
    // use TakeHit/ApplyDamage, so one swing can never complete its own reaction.
    public bool ApplyElementHit(Element element, float damage, Vector3 knockback, PlayerCombat caster, bool ultimate = false, bool wardCounter = false)
    {
        if (IsDead) return false;
        bool softProtected = IsSoftWard && WardRemaining > 0;
        var opening = PrimedElement;
        if (!opening.HasValue)
        {
            primer = element;
            primeUntil = Time.time + ElementReactions.Window;
            if (softProtected && damage > 0f)
            {
                ChipSoftWard(ultimate || wardCounter ? 1f : .60f);
                if (!ultimate) return true;
            }
            if (WardRemaining > 0 && !IsSoftWard)
            {
                DamagePopup.SpawnText(transform.position + Vector3.up * (2.55f * transform.localScale.y),
                    UiLanguage.Pick("刻印！あと1撃！", "PRIMED! +1 HIT!"),
                    ElementUtil.GetColor(element), false);
                HUD.ShowTacticalGuide(
                    "属性を刻印！ 4秒以内にもう一度 強攻撃 [△/G] で属性反応＆結界破壊！",
                    "ELEMENT PRIMED! Land one more Strong hit [△/G] within 4s to shatter the ward!",
                    4.0f);
            }
            // Leave room for a follow-up on a regular opponent. ULT keeps its burst damage.
            return TakeHit(ultimate ? damage : damage * .45f, element, knockback,
                element, ultimate ? DamagePopup.DamageKind.Ultimate : DamagePopup.DamageKind.Elemental);
        }

        primeUntil = float.NegativeInfinity;
        ReactionOpener = opening.Value;
        ReactionFinisher = element;
        LastReactionAt = Time.time;
        if (softProtected) ChipSoftWard(1f);
        bool wardBroken = false; // Legacy break presentation is for hard wards only.
        if (WardRemaining > 0 && !IsSoftWard)
        {
            WardRemaining--;
            wardBroken = WardRemaining == 0;
            if (wardBroken)
            {
                BreakEyeCutIn.Trigger(element, isBossBreak: false);
                EnemySparks.Break(transform.position + Vector3.up * .92f, ElementUtil.GetColor(element), false);
                HUD.ShowTacticalGuide("結界を破壊！ そのまま斬り伏せろ！", "WARD SHATTERED! Press the attack!", 2.4f);
            }
            else
                HUD.ShowTacticalGuide(
                    $"結界を1層破壊！（残り{WardRemaining}） もう一度属性反応を当てよう！",
                    $"WARD CRACKED! ({WardRemaining} left) Trigger another reaction!",
                    3.5f);
        }
        if (caster != null) caster.RecordReaction(opening.Value, element);
        // Apply the incoming weapon status before the reaction refines it. The
        // effect can still propagate if this hit defeats the contact target.
        // A ward absorbs the ordinary breaking strike; the reaction and an
        // ultimate still get their normal payoff after shattering it.
        if (!softProtected || ultimate)
            TakeHit(damage, element, knockback, element,
                ultimate ? DamagePopup.DamageKind.Ultimate : DamagePopup.DamageKind.Elemental);
        ElementReactions.Resolve(this, opening.Value, element, caster, wardBroken);
        return true;
    }

    public void Chill(float duration)
    {
        slowUntil = Mathf.Max(slowUntil, Time.time + duration);
    }

    // 戻り値 = 生存中の敵が命中を受け付けたか。属性による弱点倍率はない。
    public bool TakeHit(float damage, Element? element, Vector3 knockback,
        Element? displayElement = null, DamagePopup.DamageKind damageKind = DamagePopup.DamageKind.Elemental, Color? customPopupColor = null)
    {
        if (IsDead) return false;

        Vector3 flat = knockback;
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.0001f) lastHitDir = flat.normalized;

        float bossResist = isBoss ? 0.25f : 1f;

        if (damage > 0f && !IsFrozen)
        {
            Vector3 away = flat;
            if (away.sqrMagnitude < .0001f && player != null)
                away = transform.position - player.transform.position;
            float force = Mathf.Max(Mathf.InverseLerp(.1f, 2f, flat.magnitude),
                Mathf.InverseLerp(15f, 75f, damage));
            hitPose?.Contact(away, force, isBoss, WardRemaining > 0);
        }

        // knockbackは「後退距離(m)」として扱い、指数減衰（k=10.5）で正確にその距離を滑る初速へ変換
        Vector3 knockDir = flat.sqrMagnitude > .0001f ? flat.normalized :
            (player != null ? Vector3.ProjectOnPlane(transform.position - player.transform.position, Vector3.up).normalized : -transform.forward);
        float dist = (knockback.magnitude > .01f ? knockback.magnitude : (damage > 0f ? .38f : 0f)) * bossResist;
        if (Time.time < frozenUntil) dist = 0f;   // 凍結中は吹っ飛ばない
        flashUntil = Time.time + 0.06f;
        if (element.HasValue) LastAppliedElement = element.Value;

        if (damage > 0f && !IsFrozen)
            squash?.Squash(dist >= 1.4f || damage >= 50f ? (isBoss ? .18f : .30f) : (isBoss ? .10f : .19f), 4f);

        switch (element)
        {
            case Element.Fire:
                burnUntil = Time.time + .65f;
                StatusCutIn.ShowStatus("BURN", "炎上！", "BURNING!", "紅蓮の炎が敵を焼き尽くす！", "Engulfed in searing flames!", Element.Fire, 1);
                break;
            case Element.Ice:
                slowUntil = Time.time + 3f;
                StatusCutIn.ShowStatus("CHILL", "氷結・鈍足！", "CHILLED!", "冷気が敵の動きを鈍らせる！", "Chilled and slowed by frost!", Element.Ice, 1);
                break;
            case Element.Lightning:
                shockUntil=Time.time+(isBoss?.2f:.6f);
                if (!isBoss) Interrupt(shockUntil - Time.time);
                StatusCutIn.ShowStatus("SHOCK", "感電スタン！", "SHOCKED!", "雷撃で敵の行動を中断！", "Staggered by a lightning jolt!", Element.Lightning, 1);
                break;
            case Element.Wind:
                dist *= 1.65f;
                windUntil=Time.time+Mathf.Max(isBoss?.1f:.25f, dist * .14f);
                if (!isBoss) Interrupt(.25f);
                StatusCutIn.ShowStatus("WIND", "烈風吹き飛ばし！", "GALE BLOW!", "強風が敵陣を巻き上げる！", "Swept away by fierce winds!", Element.Wind, 1);
                break;
        }
        if (dist > 0.01f && knockDir.sqrMagnitude > .001f)
            knockVel = knockDir * (dist * 10.5f);

        ApplyDamage(damage, displayElement ?? element, damageKind, customPopupColor);
        return true;
    }

    static void RefreshEffectBudget()
    {
        if (effectFrame == Time.frameCount) return;
        effectFrame = Time.frameCount;
        damagePopups = deathEffects = 0;
    }

    void ApplyDamage(float dmg, Element? popupElement = null,
        DamagePopup.DamageKind damageKind = DamagePopup.DamageKind.Elemental, Color? customPopupColor = null)
    {
        if (dmg <= 0f || IsDead) return;
        if (IsSoftWard && WardRemaining > 0)
        {
            if (damageKind == DamagePopup.DamageKind.Ultimate)
                ChipSoftWard(1f);
            else
            {
                if (damageKind == DamagePopup.DamageKind.Light) ChipSoftWard(.25f);
                return;
            }
        }
        if (WardRemaining > 0)
        {
            // 結界で無効化されたことを明確に伝え、「無敵バグ」と誤認させない
            if (Time.time >= nextWardPopupAt)
            {
                nextWardPopupAt = Time.time + .42f;
                CombatPresentation.WardDeflect(transform.position);
                if (!PrimedElement.HasValue)
                {
                    DamagePopup.SpawnText(transform.position + Vector3.up * (2.3f * transform.localScale.y),
                        UiLanguage.Pick("結界！", "WARD!"),
                        new Color(1f, .84f, .34f), false);
                    HUD.ShowTacticalGuide(
                        "金色の「結界」は通常攻撃を弾く！ 強攻撃 [△/G] を2回当てて「属性反応」で結界を砕け！",
                        "GOLDEN WARD BLOCKS NORMAL HITS! Land 2 Strong hits [△/G] to shatter it with a Reaction!",
                        5.5f);
                }
            }
            return;
        }
        Hp -= dmg;
        RefreshEffectBudget();
        if (damagePopups++ < 14)
        {
            DamagePopup.SpawnElemental(
                transform.position + Vector3.up * (2.2f * transform.localScale.y),
                dmg, popupElement, damageKind, customPopupColor);
        }
        if (Hp <= 0f) Die();
    }

    void Die()
    {
        if (IsDead) return;
        IsDead = true;
        ClearTremble();
        if (squash != null) { squash.ResetImmediate(); squash.enabled = false; }
        hitPose?.Clear();
        CancelAttack();
        All.Remove(this);
        if (Boss == this) Boss = null;
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
        CoinDrop.Spawn(transform.position - Vector3.up * airOffset, player);
        var presentation = CombatPresentation.Instance;
        bool authoredDefeat = !isBoss && presentation &&
            presentation.TryPlayEnemyDefeat(transform.position, transform.position - Vector3.up * airOffset,
                lastHitDir, Radius, attackStyle, LastAppliedElement);
        if (!authoredDefeat && player != null && deathEffects++ < 10)
            EnemySparks.Defeat(transform.position, lastHitDir, isBoss);
        if (GameManager.Instance != null) GameManager.Instance.OnEnemyKilled(this);
        string foeName = isBoss ? "STONE GUARDIAN"
            : name.Contains("Wolf") ? UiLanguage.Pick("ウルフ", "WOLF")
            : name.Contains("Slime") ? UiLanguage.Pick("スライム", "SLIME")
            : UiLanguage.Pick("スケルトン", "SKELETON");
        HUD.PushFeed(isBoss ? "BOSS K.O." : "ELIMINATED", foeName, isBoss ? new Color(1f, .82f, .24f) : new Color(.14f, .80f, .98f));
        StartCoroutine(DeathRoutine());
    }

    // やられ演出: 最後に受けた攻撃の方向へ吹っ飛び、回転しながら縮んで消える
    IEnumerator DeathRoutine()
    {
        Vector3 s = transform.localScale;
        if (deathAnimation != null && anim != null && anim.HasState(0, Animator.StringToHash("Base Layer.Die")))
        {
            anim.speed = 1f;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var parameter in anim.parameters)
                if (parameter.type == AnimatorControllerParameterType.Trigger) anim.ResetTrigger(parameter.nameHash);
            anim.Play("Base Layer.Die", 0, 0f);
            yield return new WaitForSeconds(deathAnimation.length + .25f);
            const float fadeTime = .35f;
            float elapsed = 0f;
            while (elapsed < fadeTime)
            {
                elapsed += Time.deltaTime;
                transform.localScale = s * (1f - Mathf.Clamp01(elapsed / fadeTime));
                yield return null;
            }
            Destroy(gameObject);
            yield break;
        }
        float k = isBoss ? 0.3f : 1f;   // ボスは控えめに
        if (lastHitDir == Vector3.zero) lastHitDir = -transform.forward;

        Vector3 vel = lastHitDir * deathLaunchSpeed * k + Vector3.up * deathLaunchUp * k;
        Vector3 spinAxis = Vector3.Cross(Vector3.up, lastHitDir);   // 吹っ飛ぶ向きに倒れる回転軸
        if (spinAxis.sqrMagnitude < 0.001f) spinAxis = Vector3.right;
        spinAxis.Normalize();

        float groundY = transform.position.y;
        float t = 0f;
        while (t < deathTime)
        {
            float dt = Time.deltaTime;
            t += dt;

            vel.y -= 30f * dt;   // 重力
            transform.position += vel * dt;
            if (transform.position.y < groundY)
            {
                Vector3 p = transform.position;
                p.y = groundY;
                transform.position = p;
                vel.y = 0f;
            }
            transform.Rotate(spinAxis, deathSpin * k * dt, Space.World);

            // 最後の30%で縮んで消える
            float shrink = Mathf.Clamp01((t / deathTime - 0.7f) / 0.3f);
            transform.localScale = s * (1f - shrink);
            yield return null;
        }
        Destroy(gameObject);
    }

}

