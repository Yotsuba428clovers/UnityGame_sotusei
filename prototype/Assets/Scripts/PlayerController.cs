using UnityEngine;
using System.Collections.Generic;

// 移動・回避。カメラ基準の移動。
[RequireComponent(typeof(CharacterController), typeof(PlayerInputs))]
public class PlayerController : MonoBehaviour
{
    [Header("移動")]
    public float moveSpeed = 7f;
    public float turnSpeed = 14f;
    public float gravity = -25f;

    [Header("回避")]
    public float dodgeSpeed = 17f;
    public float dodgeDuration = 0.25f;
    public float dodgeCooldown = 0.45f;

    public Transform cameraTransform;

    public bool IsDodging { get; private set; }
    public float DodgeStarted { get; private set; } = float.NegativeInfinity;
    public float DodgeProgress => Mathf.Clamp01((Time.time - DodgeStarted) / Mathf.Max(.01f, dodgeDuration));
    public bool Locked { get; set; }
    public bool IsStaggered { get { return Time.time < staggerUntil; } }
    float staggerUntil;

    public void StaggerFor(float duration)
    {
        staggerUntil = Mathf.Max(staggerUntil, Time.time + duration);
    }

    public void EndBattle()
    {
        Locked = true;
        IsDodging = false;
    }

    CharacterController cc;
    PlayerInputs input;
    Animator anim;
    PlayerCombat combat;
    SquashStretch squash;
    bool hasSpeedParam;
    float vy, dodgeEnd, nextDodge, slowUntil, slowMul = 1f;
    Vector3 dodgeDir;
    bool turnForDodge;
    float dodgeSpeedNow;
    Vector3 lungeDir;
    float lungeTotal, lungeDuration, lungeElapsed, lungeApplied;
    const float DodgeLandingContactGrace = .08f;
    readonly List<Collider> ignoredEnemies = new List<Collider>();
    Collider[] nearby = new Collider[32];
    public bool DodgeReady => !Locked && !IsStaggered && !IsDodging && Time.time >= nextDodge;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        input = GetComponent<PlayerInputs>();
    }

    void Start()
    {
        combat = GetComponent<PlayerCombat>();
        anim = GetComponentInChildren<Animator>();
        squash = SquashStretch.Attach(gameObject, anim != null ? anim.transform : transform);
        hasSpeedParam = AnimHelper.Has(anim, "Speed", AnimatorControllerParameterType.Float);
    }

    // 攻撃中などに移動を遅くする
    public void SlowFor(float duration, float multiplier)
    {
        slowUntil = Time.time + duration;
        slowMul = multiplier;
    }

    // 1フレーム瞬間移動ではなく、EaseOutCubic 曲線で滑らかに踏み込む
    public void StepForward(float distance, float duration = .12f)
    {
        if (distance <= 0.001f) return;
        lungeDir = transform.forward;
        lungeTotal = distance;
        lungeDuration = Mathf.Max(.04f, duration);
        lungeElapsed = 0f;
        lungeApplied = 0f;
    }

    // An impact may resolve before Update on the input frame. Use the same
    // readiness / cancel checks either way so script order cannot eat the tap.
    internal bool TryDodgeOnContact()
    {
        if (!isActiveAndEnabled || !Application.isFocused || SettingsMenu.BlocksGameplay ||
            !DodgeReady) return false;
        if (input.Dodge) RememberDodgeDirection(InputDirection());
        else if (combat == null || !combat.HasBufferedDodge) return false;
        return StartReadyDodge();
    }

    internal bool DodgeProtectsNow => IsDodging && Time.time < dodgeEnd;
    internal bool IsInDodgeFinishGrace(float grace) =>
        !Locked && !IsStaggered && !float.IsNegativeInfinity(DodgeStarted) &&
        Time.time >= dodgeEnd && Time.time - dodgeEnd <= grace;

    void RememberDodgeDirection(Vector3 dir)
    {
        turnForDodge = dir.sqrMagnitude > .01f;
        dodgeDir = turnForDodge ? dir.normalized : -transform.forward;
    }

    bool StartReadyDodge()
    {
        if (combat != null && !combat.TryCancelForDodge()) return false;
        nextDodge = Time.time + dodgeCooldown;
        BeginDodge();
        return true;
    }

    void BeginDodge()
    {
        IsDodging = true;
        lungeTotal = 0f;
        DodgeStarted = Time.time;
        dodgeEnd = Time.time + dodgeDuration;
        dodgeSpeedNow = dodgeSpeed;
        if (turnForDodge) FaceDirection(dodgeDir);
        squash?.Pulse(new Vector3(.88f, .86f, 1.24f));
        AnimHelper.Trigger(anim, "Dodge");
        if (combat) ElementInk.Dodge(transform, dodgeDir, combat.CurrentElement);
    }

    int QueryBodies(float padding)
    {
        Vector3 center = transform.TransformPoint(cc.center);
        Vector3 end = Vector3.up * Mathf.Max(0f, cc.height * .5f - cc.radius);
        // Include the support directly below the rounded sole: a low enemy can be
        // inside the controller's step range without overlapping its standing body.
        Vector3 soleReach = Vector3.up * (cc.stepOffset + .14f);
        int count;
        while ((count = Physics.OverlapCapsuleNonAlloc(center - end - soleReach, center + end,
            cc.radius + padding, nearby, Physics.AllLayers, QueryTriggerInteraction.Ignore)) == nearby.Length)
            System.Array.Resize(ref nearby, nearby.Length * 2);
        return count;
    }

    void IgnoreDodgeContacts(float distance)
    {
        int count = QueryBodies(distance + cc.skinWidth);
        for (int i = 0; i < count; i++)
        {
            var other = nearby[i];
            if (!other.GetComponentInParent<Enemy>() || Physics.GetIgnoreCollision(cc, other)) continue;
            Physics.IgnoreCollision(cc, other, true);
            if (!ignoredEnemies.Contains(other)) ignoredEnemies.Add(other);
        }
    }

    void KeepDodgeContactsIgnored()
    {
        // Floor recovery can disable/re-enable the controller, losing its pair filters.
        foreach (var other in ignoredEnemies)
            if (other && other.enabled && other.gameObject.activeInHierarchy &&
                !Physics.GetIgnoreCollision(cc, other))
                Physics.IgnoreCollision(cc, other, true);
    }

    void RestoreClearedContacts()
    {
        if (ignoredEnemies.Count == 0) return;
        int count = QueryBodies(cc.skinWidth + .03f);
        for (int i = ignoredEnemies.Count - 1; i >= 0; i--)
        {
            var other = ignoredEnemies[i];
            // Don't make a body solid while it is still beside or underneath the sole.
            if (other && System.Array.IndexOf(nearby, other, 0, count) >= 0) continue;
            if (other) Physics.IgnoreCollision(cc, other, false);
            ignoredEnemies.RemoveAt(i);
        }
    }

    void OnDisable()
    {
        IsDodging = false;
        foreach (var other in ignoredEnemies)
            if (cc && other) Physics.IgnoreCollision(cc, other, false);
        ignoredEnemies.Clear();
    }

    public void FaceDirection(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(dir);
    }

    public Vector3 InputDirection()
    {
        Vector2 m = input.Move;
        if (m.sqrMagnitude < 0.0004f) return Vector3.zero;
        Transform cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
        Vector3 f = cam != null ? Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized : Vector3.forward;
        Vector3 r = cam != null ? Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized : Vector3.right;
        Vector3 d = f * m.y + r * m.x;
        return d.sqrMagnitude > 1f ? d.normalized : d;
    }

    void Update()
    {
        if (SettingsMenu.BlocksGameplay || !Application.isFocused) return;
        bool blocked = Locked || IsStaggered;
        Vector3 dir = blocked ? Vector3.zero : InputDirection();

        // Snapshot camera-relative steering on the tap itself. A released stick,
        // a camera turn or subsequent movement must not redirect a buffered dodge.
        if (DodgeReady && input.Dodge)
            RememberDodgeDirection(dir);

        if (DodgeReady && (input.Dodge || (combat != null && combat.HasBufferedDodge)))
            StartReadyDodge();

        Vector3 vel = Vector3.zero;
        if (IsDodging)
        {
            if (Time.time >= dodgeEnd)
            {
                IsDodging = false;
                squash?.Squash(.10f);
            }
            else
            {
                // 回避速度に EaseOutQuad を掛け、初速のキレと終盤の自然な着地減速を両立
                float speedCurve = Mathf.Lerp(1.48f, .44f, Ease.OutQuad(DodgeProgress));
                vel = dodgeDir * (dodgeSpeedNow * speedCurve);
            }
        }
        else if (!blocked)
        {
            float mul = combat != null && combat.IsAttackPaused ? 0f : Time.time < slowUntil ? slowMul : 1f;
            float windMoveMul = combat != null && combat.InWindDomain ? 1.25f : 1f;
            vel = dir * moveSpeed * windMoveMul * mul;
            if (dir.sqrMagnitude > 0.01f && mul > 0.2f)
            {
                var follow = cameraTransform != null ? cameraTransform.GetComponent<CameraFollow>() : null;
                Vector3 facing = follow != null && follow.firstPerson ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up) : dir;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(facing), turnSpeed * Time.deltaTime);
            }
        }

        if (cc.isGrounded && vy < 0f) vy = -2f;
        vy += gravity * Time.deltaTime;
        vel.y = vy;
        Vector3 displacement = vel * Time.deltaTime;

        // イージング踏み込み（Hit Stop 中は一時停止）
        if (lungeTotal > 0f && !IsDodging && (combat == null || !combat.IsAttackPaused))
        {
            lungeElapsed = Mathf.Min(lungeDuration, lungeElapsed + Time.deltaTime);
            float targetDist = lungeTotal * Ease.OutCubic(lungeElapsed / lungeDuration);
            float deltaDist = targetDist - lungeApplied;
            lungeApplied = targetDist;
            if (deltaDist > 0f) displacement += lungeDir * deltaDist;
            if (lungeElapsed >= lungeDuration) lungeTotal = 0f;
        }
        // This short landing window affects only body contacts, not movement speed
        // or damage immunity. Walls and terrain still use the normal controller.
        bool phasingBodies = IsDodging || IsInDodgeFinishGrace(DodgeLandingContactGrace);
        bool crossingEnemies = phasingBodies || ignoredEnemies.Count > 0;
        KeepDodgeContactsIgnored();
        int steps = crossingEnemies ? Mathf.Max(1, Mathf.CeilToInt(displacement.magnitude / .25f)) : 1;
        Vector3 step = displacement / steps;
        for (int i = 0; i < steps; i++)
        {
            if (phasingBodies) IgnoreDodgeContacts(step.magnitude);
            float previousY = transform.position.y;
            cc.Move(step);
            if (crossingEnemies && ArenaGeometry.SampleMeadowFloor(transform.position, out var floor) &&
                floor.normal.y >= Mathf.Cos(cc.slopeLimit * Mathf.Deg2Rad) &&
                floor.point.y <= previousY + cc.stepOffset && transform.position.y < floor.point.y - .025f)
            {
                cc.Move(Vector3.up * (floor.point.y - transform.position.y + .015f));
                vy = -2f;
            }
        }
        if (!IsDodging) RestoreClearedContacts();

        // ゴーレム等との物理重なり押し出しによる地面すり抜けを防ぐフェイルセーフ床復帰
        ClampAboveArenaFloor();

        if (hasSpeedParam) anim.SetFloat("Speed", new Vector3(vel.x, 0f, vel.z).magnitude);
    }

    void ClampAboveArenaFloor()
    {
        if (cc == null || !cc.enabled) return;
        float floorY;
        if (ArenaGeometry.SampleMeadowFloor(transform.position, out var meadow))
        {
            floorY = meadow.point.y;
        }
        else if (Physics.Raycast(transform.position + Vector3.up * 6f, Vector3.down, out var hit, 18f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            hit.collider.GetComponentInParent<Enemy>() == null &&
            hit.collider.GetComponentInParent<PlayerController>() == null)
        {
            floorY = hit.point.y;
        }
        else return;

        // 足元が床面より 0.14m 以上潜り込んでいたら即座に床の上へ復帰させる
        if (transform.position.y < floorY - .14f)
        {
            cc.enabled = false;
            Vector3 p = transform.position;
            p.y = floorY + .05f;
            transform.position = p;
            cc.enabled = true;
            vy = -2f;
        }
    }
}
