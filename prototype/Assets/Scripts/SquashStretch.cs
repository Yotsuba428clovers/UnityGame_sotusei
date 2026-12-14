using UnityEngine;

// 体積保存型の Squash & Stretch（押しつぶし・引き伸ばし）をバネ＆イージングで駆動する汎用コンポーネント
// キャラクター・敵（ボス含む）・コインなどの基本スケールを壊さずに有機的な伸縮反応を与える
public sealed class SquashStretch : MonoBehaviour
{
    public Transform target;
    public float stiffness = 240f;
    public float damping = 16f;
    public bool useUnscaledTime = true;

    Vector3 baseScale = Vector3.one;
    Vector3 currentFactor = Vector3.one;
    Vector3 velocity = Vector3.zero;
    Transform capturedTarget;
    bool initialized;

    public static SquashStretch Attach(GameObject host, Transform visualTarget = null)
    {
        if (host == null) return null;
        var ss = host.GetComponent<SquashStretch>();
        if (ss == null) ss = host.AddComponent<SquashStretch>();
        if (visualTarget != null) ss.target = visualTarget;
        ss.CaptureBase();
        return ss;
    }

    void Awake()
    {
        CaptureBase();
    }

    public void CaptureBase()
    {
        if (target == null) target = transform;
        // AddComponent runs Awake before Attach supplies the visual child. The
        // cached rest scale belongs to that specific Transform, not its host.
        if (initialized && capturedTarget == target) return;
        // Restore only a deformation this instance still owns on a previous target.
        if (initialized && capturedTarget && currentFactor != Vector3.one &&
            capturedTarget.localScale == Vector3.Scale(baseScale, currentFactor))
            capturedTarget.localScale = baseScale;
        capturedTarget = target;
        baseScale = target.localScale;
        currentFactor = Vector3.one;
        velocity = Vector3.zero;
        initialized = true;
    }

    // 縦につぶして横へ広げる（被弾・着地・溜め動作）
    public void Squash(float amount = .26f, float impulse = 0f)
    {
        CaptureBase();
        float a = Mathf.Clamp(amount, .02f, .52f);
        float sy = 1f - a;
        float sxz = 1f / Mathf.Sqrt(Mathf.Max(.25f, sy)); // 体積保存（sx*sy*sz ≒ 1）
        ApplyImpulse(new Vector3(sxz, sy, sxz), impulse);
    }

    // 縦に引き伸ばして横を細くする（跳躍・打上げ・斬撃フィニッシュ）
    public void Stretch(float amount = .24f, float impulse = 0f)
    {
        CaptureBase();
        float a = Mathf.Clamp(amount, .02f, .55f);
        float sy = 1f + a;
        float sxz = 1f / Mathf.Sqrt(sy);
        ApplyImpulse(new Vector3(sxz, sy, sxz), impulse);
    }

    // 任意の軸比率へ一瞬変形させてからバネで元へ戻す（回避の前後伸びなど）
    public void Pulse(Vector3 scaleFactor)
    {
        CaptureBase();
        currentFactor = new Vector3(
            Mathf.Clamp(scaleFactor.x, .45f, 1.85f),
            Mathf.Clamp(scaleFactor.y, .45f, 1.85f),
            Mathf.Clamp(scaleFactor.z, .45f, 1.85f));
        velocity = Vector3.zero;
        ApplyScale();
    }

    void ApplyImpulse(Vector3 targetFactor, float extraVel)
    {
        currentFactor = Vector3.Lerp(currentFactor, targetFactor, .88f);
        if (extraVel != 0f)
            velocity += (targetFactor - Vector3.one) * extraVel;
        ApplyScale();
    }

    public void ResetImmediate()
    {
        if (!initialized) return;
        currentFactor = Vector3.one;
        velocity = Vector3.zero;
        ApplyScale();
    }

    void LateUpdate()
    {
        if (!initialized || target == null) return;
        if (capturedTarget != target) CaptureBase();
        if (SettingsMenu.IsOpen) return;

        float dt = Mathf.Min(useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime, .04f);
        if (dt <= 0f) return;

        Vector3 diff = Vector3.one - currentFactor;
        if (diff.sqrMagnitude < .00001f && velocity.sqrMagnitude < .00001f)
        {
            if (currentFactor != Vector3.one)
            {
                currentFactor = Vector3.one;
                ApplyScale();
            }
            return;
        }

        // 減衰バネ振動（自然なオーバーシュートと収束）
        velocity += (diff * stiffness - velocity * damping) * dt;
        currentFactor += velocity * dt;
        currentFactor.x = Mathf.Clamp(currentFactor.x, .50f, 1.75f);
        currentFactor.y = Mathf.Clamp(currentFactor.y, .50f, 1.75f);
        currentFactor.z = Mathf.Clamp(currentFactor.z, .50f, 1.75f);
        ApplyScale();
    }

    void ApplyScale()
    {
        if (target == null || target != capturedTarget) return;
        target.localScale = new Vector3(
            baseScale.x * currentFactor.x,
            baseScale.y * currentFactor.y,
            baseScale.z * currentFactor.z);
    }

    void OnDisable()
    {
        ResetImmediate();
    }
}
