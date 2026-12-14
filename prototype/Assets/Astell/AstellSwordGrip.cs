using UnityEngine;

// The battle Animator still controls states, time, and combat clips. Only the
// visual bones in its run state are replaced with Astell's native Maya poses.
[DefaultExecutionOrder(250)]
public sealed class AstellSwordGrip : MonoBehaviour
{
    [SerializeField] Transform bladeBase, bladeTip;
    [SerializeField] AstellNativePose authoredRun;
    static readonly int RunHash = Animator.StringToHash("RUN00_F");
    Animator animator;
    Transform hand;
    PlayerCombat combat;
    // The mesh's point extends 10.8 cm past the last joint in Maya model space.
    // Use that joint's frame, including the prefab scale, not a world-space reach.
    static readonly Vector3 PointOffset = new Vector3(-.10784f, -.000013f, -.000338f);
    static readonly int BladeAxis = Shader.PropertyToID("_BladeAxis");
    static readonly int BladeGlow = Shader.PropertyToID("_BladeGlow");
    SkinnedMeshRenderer blade;
    MaterialPropertyBlock properties;
    BladeSweep sweep;
    Element presentationElement = Element.Fire;
    Vector3 aim;
    Color swingColor;
    float contactPhase;
    bool cutting, heavy;

    public Vector3 Direction => bladeBase && bladeTip ? (bladeTip.position - bladeBase.position).normalized : transform.forward;
    public void SetPresentationElement(Element element) => presentationElement = element;

    internal void Rest(Vector3 direction)
    {
        aim = direction;
        cutting = false;
    }

    internal void Swing(Vector3 direction, float phase, Color color, bool strong)
    {
        aim = direction;
        contactPhase = phase;
        cutting = true;
        swingColor = color;
        heavy = strong;
    }

    Transform[] bones;
    AstellNativePose.LocalPose[] previous;
    Vector3 previousOffset;
    bool applied, curled;
    int[] fingers;

    void Start()
    {
        if (!bladeBase || !bladeTip) return;
        combat = GetComponentInParent<PlayerCombat>();
        foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.rootBone != bladeBase) continue;
            blade = skin;
            properties = new MaterialPropertyBlock();
            break;
        }

        // A showcase pose has no PlayerCombat. Its independent sword chain is
        // already posed by the artist, and gets the same sheen without reposing.
        if (!combat) return;
        if (blade && CombatPresentation.Instance && CombatPresentation.Instance.effectMaterial)
        {
            var arc = new GameObject("Astell blade sweep");
            arc.transform.SetParent(combat.transform, false);
            sweep = arc.AddComponent<BladeSweep>();
            sweep.Initialize(blade, CombatPresentation.Instance.effectMaterial);
        }
        animator = GetComponentInChildren<Animator>();
        if (!animator) return;
        if (animator.isHuman) hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        if (authoredRun) bones = authoredRun.Bind(animator.transform);
        if (bones == null) return;
        previous = new AstellNativePose.LocalPose[bones.Length];
        var digits = new System.Collections.Generic.List<int>(19);
        if (hand)
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != hand && bones[i].IsChildOf(hand)) digits.Add(i);
        fingers = digits.ToArray();
    }

    // Restore auxiliary bones too: Humanoid does not necessarily key these in idle.
    void Update() => Restore();
    void OnDisable()
    {
        Restore();
        if (sweep) sweep.Hide();
        if (blade)
        {
            blade.GetPropertyBlock(properties);
            properties.SetVector(BladeGlow, Vector4.zero);
            blade.SetPropertyBlock(properties);
        }
    }

    void Restore()
    {
        if (curled)
        {
            foreach (int i in fingers)
                if (bones[i]) previous[i].Write(bones[i]);
            curled = false;
        }
        if (!applied || !animator) return;
        animator.transform.localPosition = previousOffset;
        for (int i = 0; i < bones.Length; i++)
            if (bones[i]) previous[i].Write(bones[i]);
        applied = false;
    }

    float RunWeight(out float phase)
    {
        phase = 0f;
        if (bones == null || !animator.isInitialized ||
            (combat && (combat.IsAttackActive || combat.IsDodgingNow || combat.IsDead))) return 0f;
        var state = animator.GetCurrentAnimatorStateInfo(0);
        bool inRun = state.shortNameHash == RunHash;
        if (inRun) phase = Mathf.Repeat(state.normalizedTime, 1f);
        if (!animator.IsInTransition(0)) return inRun ? 1f : 0f;
        var next = animator.GetNextAnimatorStateInfo(0);
        float blend = Mathf.SmoothStep(0f, 1f, animator.GetAnimatorTransitionInfo(0).normalizedTime);
        if (next.shortNameHash != RunHash) return inRun ? 1f - blend : 0f;
        phase = Mathf.Repeat(next.normalizedTime, 1f);
        return blend;
    }

    void LateUpdate()
    {
        if (!bladeBase || !bladeTip) return;
        if (combat && animator) PoseBlade();
        if (!blade) return;
        Vector3 hilt = bladeBase.position;
        Vector3 point = bladeTip.TransformPoint(PointOffset);
        Vector3 length = point - hilt;
        bool visible = blade.enabled && blade.gameObject.activeInHierarchy && !blade.forceRenderingOff &&
            blade.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        if (!visible || length.sqrMagnitude < .00001f)
        {
            if (sweep) sweep.Hide();
            return;
        }

        // The property block lights only the original skinned metal. No line,
        // secondary sword, material instance, or separately rendered ULT glint.
        bool strike = combat && combat.IsAttackActive && cutting && !combat.IsDodgingNow;
        Color tint = strike ? swingColor : ElementUtil.GetColor(combat ? combat.CurrentElement : presentationElement);
        float time = combat ? Time.time : Time.unscaledTime;
        float power = .25f + .035f * Mathf.Sin(time * 3f);
        float glint = Mathf.Repeat(time * .72f, 2.8f) - .25f;
        if (strike)
        {
            float pulse = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(contactPhase) / .23f);
            power += (heavy ? 1.2f : .84f) * pulse;
            glint = Mathf.Lerp(.10f, 1.13f, Mathf.InverseLerp(-.13f, .05f, contactPhase));
            if (combat.IsUltimateWindup)
            {
                glint = combat.UltimateWindupProgress;
                power += .65f * glint;
            }
        }
        if (combat && combat.IsDead) power = 0f;
        Vector3 axis = length / length.sqrMagnitude;
        Color glow = tint.linear * power;
        blade.GetPropertyBlock(properties);
        properties.SetVector(BladeAxis, new Vector4(axis.x, axis.y, axis.z, -Vector3.Dot(axis, hilt)));
        properties.SetVector(BladeGlow, new Vector4(glow.r, glow.g, glow.b, glint));
        blade.SetPropertyBlock(properties);

        if (!sweep) return;
        // Pre-sample the entry pose to bridge a skipped windup frame.
        // The visible window remains narrower inside BladeSweep.
        if (strike && contactPhase >= -.30f && contactPhase <= .26f)
            sweep.Follow(hilt, point, contactPhase, tint, heavy);
        else sweep.Hide();
    }

    void PoseBlade()
    {
        float weight = RunWeight(out float phase);
        if (weight > 0f)
        {
            previousOffset = animator.transform.localPosition;
            for (int i = 0; i < bones.Length; i++) previous[i] = new AstellNativePose.LocalPose(bones[i]);
            applied = true;
            // The prefab's Humanoid floor offset isn't part of the Maya cycle.
            // Keep the gameplay root and controller untouched.
            var offset = previousOffset;
            offset.y *= 1f - weight;
            animator.transform.localPosition = offset;
            authoredRun.Apply(bones, phase, weight);
            if (weight >= 1f) return;
        }

        if (!hand || aim.sqrMagnitude < .00001f) return;
        Vector3 axis = bladeTip.position - bladeBase.position;
        if (axis.sqrMagnitude < .00001f) return;
        Vector3 direction = aim;
        var swing = Quaternion.FromToRotation(axis, direction) * bladeBase.rotation;
        if (bones != null)
        {
            // Keep the authored closed grip on Humanoid clips. Only the digits
            // are overridden; the wrist and swing direction remain untouched.
            foreach (int i in fingers)
            {
                if (!applied && !curled) previous[i] = new AstellNativePose.LocalPose(bones[i]);
                authoredRun.samples[i].Write(bones[i]);
            }
            curled = !applied;
            // Rotate the weapon around the palm, not around the wrist. The
            // blade's first joint is the socket between Astell's curled fingers.
            bladeBase.rotation = Quaternion.Slerp(swing, hand.rotation * authoredRun.bladeInHand, weight);
            bladeBase.position = hand.TransformPoint(-(authoredRun.bladeInHand * authoredRun.wristInBlade));
        }
        else
        {
            bladeBase.rotation = swing;
            bladeBase.position = hand.position + direction * .095f;
        }
    }
}
