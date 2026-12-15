using UnityEngine;

// Visual-only layer. Enemy owns travel, contact, attack timing and cancellation.
// Install after EnemyHitPose binds to the original model, not this new pivot.
[DisallowMultipleComponent]
sealed class SlimeMotion : MonoBehaviour
{
    static readonly int Walk = Animator.StringToHash("Walk");
    Enemy owner;
    Animator animator;
    Transform pivot, global;
    float restZ, walkLift;
    bool tackling;

    internal static void Attach(Enemy enemy, Animator animator)
    {
        if (!enemy || enemy.attackStyle != Enemy.AttackStyle.SlimeTackle || !animator ||
            animator.transform.parent != enemy.transform || enemy.TryGetComponent(out SlimeMotion _)) return;
        Transform model = animator.transform;
        if (model.GetComponentInChildren<Collider>(true) || model.GetComponentInChildren<Rigidbody>(true)) return;

        var motion = enemy.gameObject.AddComponent<SlimeMotion>();
        motion.owner = enemy;
        motion.animator = animator;
        motion.pivot = new GameObject("Slime Motion").transform;
        motion.pivot.SetParent(enemy.transform, false);
        model.SetParent(motion.pivot, false);

        // The walk FBX exports a constant +60 cm Z on its Maya global control.
        // That is not travel. Keep the imported model's rest depth.
        motion.global = model.Find("SLIME_RIG/Slime_Global_ZERO/Slime_Global_CTRL");
        if (!motion.global) motion.global = model.Find("Slime_Global_ZERO/Slime_Global_CTRL");
        if (motion.global) motion.restZ = motion.global.localPosition.z;
    }

    void LateUpdate()
    {
        if (!pivot) return;
        if (global)
        {
            Vector3 p = global.localPosition;
            if (p.z != restZ) { p.z = restZ; global.localPosition = p; }
        }
        if (!owner || !owner.isActiveAndEnabled || owner.IsDead ||
            owner.attackStyle != Enemy.AttackStyle.SlimeTackle)
        {
            ResetPose();
            return;
        }

        bool active = owner.IsLungeWindup || owner.IsLungeDashing || owner.IsLungeRecovering;
        if (tackling && !active) { ResetPose(); return; }
        if (Time.deltaTime <= 0f || owner.MotionHeld || SettingsMenu.BlocksGameplay ||
            (GameManager.Instance && GameManager.Instance.State != GameManager.GameState.Playing)) return;

        tackling = active;
        float t = Mathf.Clamp01(owner.LungeProgress);
        if (owner.IsLungeWindup)
        {
            // Let a hop land, preload over the feet, then hold the threat.
            float load = Mathf.SmoothStep(0f, 1f, t / .78f);
            float settle = 1f - Mathf.SmoothStep(0f, 1f, t / .23f);
            Pose(1f - .36f * load, 1f + .13f * load, walkLift * settle, -.10f * load);
        }
        else if (owner.IsLungeDashing)
        {
            // The first dash step can already touch a nearby target. Snap out of the
            // crouch on that rendered beat rather than one frame after damage.
            float launch = Ease.OutCubic(Mathf.Max(.19f, t) / .36f);
            float brake = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.65f, 1f, t));
            Pose(.64f + .18f * launch - .07f * brake, 1.13f + .26f * launch - .18f * brake,
                .10f * (4f * t * (1f - t)), -.10f * (1f - launch));
        }
        else if (owner.IsLungeRecovering)
        {
            // Catch the weight, spring up, then settle without a second hit.
            float squash = Mathf.SmoothStep(0f, 1f, t / .17f);
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.17f, .49f, t));
            float fall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.49f, .77f, t));
            float rest = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.77f, 1f, t));
            Pose(.75f - .09f * squash + .45f * rise - .145f * fall + .035f * rest,
                 1.21f + .03f * squash - .28f * rise + .06f * fall - .02f * rest,
                 .025f * (rise - fall), 0f);
        }
        else
        {
            float lift = 0f;
            if (owner.IsApproaching && animator && animator.isActiveAndEnabled && animator.isInitialized)
            {
                var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
                if (state.shortNameHash == Walk)
                {
                    // The authored CompressY peaks on frames 5 and 21 of 1-25.
                    // Keep both contacts planted; let the existing shapes do the rest.
                    float f = Mathf.Repeat(state.normalizedTime, 1f) * 24f;
                    float flight = Mathf.InverseLerp(5f, 19f, f);
                    lift = .155f * (4f * flight * (1f - flight));
                }
            }
            walkLift = Mathf.MoveTowards(walkLift, lift, Time.deltaTime * 2.3f);
            Pose(1f, 1f, walkLift, 0f);
        }
    }

    void Pose(float height, float depth, float lift, float offset)
    {
        // Preserve volume. Translation is in world metres regardless of spawner scale.
        Vector3 scale = owner.transform.lossyScale;
        pivot.localPosition = new Vector3(0f, lift / Mathf.Max(.001f, Mathf.Abs(scale.y)),
                                              offset / Mathf.Max(.001f, Mathf.Abs(scale.z)));
        pivot.localScale = new Vector3(1f / (height * depth), height, depth);
    }

    void ResetPose()
    {
        walkLift = 0f;
        tackling = false;
        if (!pivot) return;
        pivot.localPosition = Vector3.zero;
        pivot.localScale = Vector3.one;
    }

    void OnDisable() => ResetPose();
}
