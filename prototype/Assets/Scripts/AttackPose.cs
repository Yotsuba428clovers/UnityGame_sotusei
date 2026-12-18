using UnityEngine;

// Aligns the weapon and gripping arm with the hit window over the Animator's body pose.
sealed class AttackPose
{
    readonly Transform root, chest, arm, forearm, hand, sword;
    readonly AstellSwordGrip nativeGrip;
    readonly TrailRenderer trail;
    readonly BladeSweep sweepVisual;
    Quaternion chestRest, armRest, forearmRest;
    bool posedChest, posedArm;
    struct SwingPose
    {
        public Quaternion chest, arm, forearm;
    }
    SwingPose lastSwing, entryPose;
    Vector3 entryBlade;
    bool linkedSwing;

    public void BeginSwing(bool linked)
    {
        linkedSwing = linked;
        entryPose = lastSwing;
        if (nativeGrip) entryBlade = root.InverseTransformDirection(nativeGrip.Direction);
        else if (sword != null) entryBlade = root.InverseTransformDirection(sword.forward);
    }

    public AttackPose(Transform root, Animator animator, Renderer[] swords)
    {
        this.root = root;
        if (animator != null && animator.isHuman)
        {
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            arm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            forearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }
        else if (animator != null)
        {
            foreach (Transform bone in animator.GetComponentsInChildren<Transform>())
            {
                switch (bone.name)
                {
                    case "Character1_Spine2": chest = bone; break;
                    case "Character1_RightArm": arm = bone; break;
                    case "Character1_RightForeArm": forearm = bone; break;
                    case "Character1_RightHand": hand = bone; break;
                }
            }
        }

        nativeGrip = root.GetComponentInChildren<AstellSwordGrip>();
        if (nativeGrip) return;

        if (swords == null || swords.Length != 1 || swords[0] == null || swords[0].name != "MagicSword")
            return;

        // QuickSetup's blade is separate from the rig. Keep its original dimensions in world space.
        sword = swords[0].transform;
        var tip = new GameObject("Blade trail").transform;
        tip.SetParent(sword, false);
        tip.localPosition = Vector3.forward * .48f;
        if (CombatPresentation.Instance != null)
        {
            var sweepObject = new GameObject("Sword cutting arc");
            sweepObject.transform.SetParent(root, false);
            sweepVisual = sweepObject.AddComponent<BladeSweep>();
            sweepVisual.Initialize(swords[0], CombatPresentation.Instance.effectMaterial);
            trail = tip.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = CombatPresentation.Instance.effectMaterial;
            trail.time = .16f;
            trail.minVertexDistance = .06f;
            trail.startWidth = .38f;
            trail.endWidth = 0f;
            trail.emitting = false;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    public void Restore()
    {
        if (posedChest) chest.localRotation = chestRest;
        if (posedArm)
        {
            arm.localRotation = armRest;
            forearm.localRotation = forearmRest;
        }
        posedChest = posedArm = false;
    }

    public void Rest()
    {
        sweepVisual?.Hide();
        if (trail != null) trail.emitting = false;
        Vector3 direction = (root.forward + root.up * .25f).normalized;
        if (nativeGrip) nativeGrip.Rest(direction);
        else if (sword && hand) SetSword(hand.position, direction);
    }

    public void Dodge(float progress)
    {
        if (chest != null)
        {
            chestRest = chest.localRotation;
            chest.rotation = Quaternion.AngleAxis(25f * Mathf.Sin(progress * Mathf.PI), root.right) * chest.rotation;
            posedChest = true;
        }
        Rest();
    }

    public static Vector3 BladeDirection(Vector3 forward, float swing, float side, bool rising, bool heavy, bool special)
    {
        float yaw = Mathf.Lerp(80f, -92f, swing) * side;
        float pitch = rising ? Mathf.Lerp(-58f, 72f, swing) :
            special ? Mathf.Lerp(-7f, -16f, swing) :
            heavy ? Mathf.Lerp(65f, -31f, swing) : Mathf.Lerp(22f, -14f, swing);
        Vector3 horizontal = Quaternion.AngleAxis(special ? -yaw : yaw, Vector3.up) * forward;
        return horizontal * Mathf.Cos(pitch * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(pitch * Mathf.Deg2Rad);
    }

    // These are offsets from the sword shoulder in combat-facing space.
    // Let the authored body clips own the feet while the hand and blade describe
    // different paths: diagonal cross, returning cut, then an upward finisher.
    struct LightStroke
    {
        public readonly Vector2 bladeFrom, bladeTo;
        public readonly Vector3 handFrom, handTo;
        public readonly Vector2 chestPitch;
        public readonly float reach, followThrough;

        public LightStroke(Vector2 bladeFrom, Vector2 bladeTo, Vector3 handFrom, Vector3 handTo,
            Vector2 chestPitch, float reach, float followThrough)
        {
            this.bladeFrom = bladeFrom;
            this.bladeTo = bladeTo;
            this.handFrom = handFrom;
            this.handTo = handTo;
            this.chestPitch = chestPitch;
            this.reach = reach;
            this.followThrough = followThrough;
        }
    }

    static readonly LightStroke[] LightStrokes = {
        new LightStroke(new Vector2(76f, 39f), new Vector2(-80f, -31f),
            new Vector3(.30f, -.06f, .19f), new Vector3(-.23f, -.30f, .31f),
            new Vector2(-6f, 10f), .15f, .60f),
        new LightStroke(new Vector2(-71f, -25f), new Vector2(76f, 23f),
            new Vector3(-.21f, -.28f, .30f), new Vector3(.31f, -.01f, .23f),
            new Vector2(4f, -3f), .12f, .63f),
        new LightStroke(new Vector2(35f, -61f), new Vector2(-43f, 73f),
            new Vector3(.23f, -.36f, .21f), new Vector3(-.08f, .36f, .28f),
            new Vector2(12f, -11f), .21f, .69f)
    };

    static Vector3 LightBladeDirection(Vector3 forward, Vector2 angles)
    {
        Vector3 horizontal = Quaternion.AngleAxis(angles.x, Vector3.up) * forward;
        float pitch = angles.y * Mathf.Deg2Rad;
        return horizontal * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
    }

    public void Apply(float progress, float impact, Vector3 forward, bool reverse, bool rising, bool heavy, bool special,
        Color color, int lightStep)
    {
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        bool nativeLight = nativeGrip && lightStep >= 1 && lightStep <= LightStrokes.Length;
        LightStroke stroke = nativeLight ? LightStrokes[lightStep - 1] : default;
        // The path's fastest point is the unchanged gameplay contact, not the
        // anticipation or follow-through; hit-stop holds the actual contact pose.
        float swing = nativeLight ? Mathf.SmoothStep(0f, 1f, (progress - impact + .16f) / .32f)
            : Mathf.SmoothStep(0f, 1f, (progress - impact + .13f) / .30f);
        float entry = Mathf.SmoothStep(0f, 1f, progress / (nativeLight && linkedSwing ? .17f : .14f));
        float settle = special ? 0f : Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(nativeLight ? stroke.followThrough : impact + .27f, 1f, progress));
        float weight = nativeLight ? (linkedSwing ? 1f : entry) * (1f - settle) :
            Mathf.Min(Mathf.Clamp01(progress * 9f), Mathf.Clamp01((1f - progress) * 4f));
        float side = reverse ? -1f : 1f;
        Vector2 bladeAngles = nativeLight ? Vector2.Lerp(stroke.bladeFrom, stroke.bladeTo, swing) : default;
        float sweep = nativeLight ? bladeAngles.x : Mathf.Lerp(80f, -92f, swing) * side;
        Vector3 horizontal = Quaternion.AngleAxis(sweep, Vector3.up) * forward;
        Vector3 blade = nativeLight ? LightBladeDirection(forward, bladeAngles) :
            BladeDirection(forward, swing, side, rising, heavy, special);
        blade = Vector3.Slerp(blade, (forward + Vector3.up * .25f).normalized, settle);
        if (!special && entry < 1f && entryBlade.sqrMagnitude > .5f)
            blade = Vector3.Slerp(root.TransformDirection(entryBlade), blade, entry);

        if (chest != null)
        {
            chestRest = chest.localRotation;
            chest.rotation = Quaternion.AngleAxis(sweep * weight * .27f, Vector3.up) * chest.rotation;
            if (!special)
            {
                // Load on the rear shoulder, drive through contact, settle back onto the feet.
                float lean = nativeLight ? Mathf.Lerp(stroke.chestPitch.x, stroke.chestPitch.y, swing)
                    : Mathf.Lerp(heavy || rising ? -13f : -6f, rising ? -5f : 11f, swing);
                chest.rotation = Quaternion.AngleAxis(lean * weight, right) * chest.rotation;
            }
            if (linkedSwing) chest.localRotation = Quaternion.Slerp(entryPose.chest, chest.localRotation, entry);
            lastSwing.chest = chest.localRotation;
            posedChest = true;
        }
        if (arm != null && forearm != null && hand != null)
        {
            armRest = arm.localRotation;
            forearmRest = forearm.localRotation;
            posedArm = true;
            Vector3 shoulder = arm.position;
            Vector3 reach = shoulder + horizontal * .43f + forward * .16f +
                Vector3.up * Mathf.Clamp(blade.y * .47f - .08f, -.38f, .40f);
            if (nativeLight)
            {
                Vector3 gripPath = Vector3.Lerp(stroke.handFrom, stroke.handTo, swing);
                float drive = Mathf.Sin(Mathf.PI * swing) * stroke.reach;
                reach = shoulder + right * gripPath.x + Vector3.up * gripPath.y +
                    forward * (gripPath.z + drive);
            }
            BendArm(Vector3.Lerp(hand.position, reach, weight), right, nativeLight);
            if (linkedSwing)
            {
                arm.localRotation = Quaternion.Slerp(entryPose.arm, arm.localRotation, entry);
                forearm.localRotation = Quaternion.Slerp(entryPose.forearm, forearm.localRotation, entry);
            }
            lastSwing.arm = arm.localRotation;
            lastSwing.forearm = forearm.localRotation;
        }
        if (nativeGrip)
        {
            nativeGrip.Swing(blade, progress - impact, color, heavy || rising || special);
            return;
        }
        if (sword != null)
        {
            Vector3 grip = hand != null ? hand.position : root.position + Vector3.up + horizontal * .40f;
            SetSword(grip, blade);
            if (special) sweepVisual?.Hide();
            else sweepVisual?.Draw(grip, forward, swing, side, rising, heavy, color,
                1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(impact + .13f, impact + .27f, progress)));
        }
        if (trail != null)
        {
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
            trail.emitting = special && swing > 0f && swing < 1f;
        }
    }

    void BendArm(Vector3 target, Vector3 right, bool retainBend)
    {
        Vector3 shoulder = arm.position;
        float upper = Vector3.Distance(shoulder, forearm.position);
        float lower = Vector3.Distance(forearm.position, hand.position);
        Vector3 reach = target - shoulder;
        if (upper < .01f || lower < .01f || reach.sqrMagnitude < .0001f) return;

        float maxReach = (upper + lower) * (retainBend ? .96f : 1f) - .001f;
        float distance = Mathf.Clamp(reach.magnitude, Mathf.Abs(upper - lower) + .001f, maxReach);
        Vector3 axis = reach.normalized;
        float along = (upper * upper - lower * lower + distance * distance) / (2f * distance);
        float bend = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        Vector3 pole = Vector3.ProjectOnPlane(right - Vector3.up, axis).normalized;
        Vector3 elbow = shoulder + axis * along + pole * bend;
        arm.rotation = Quaternion.FromToRotation(forearm.position - shoulder, elbow - shoulder) * arm.rotation;
        forearm.rotation = Quaternion.FromToRotation(hand.position - forearm.position,
            shoulder + axis * distance - forearm.position) * forearm.rotation;
    }

    void SetSword(Vector3 grip, Vector3 direction)
    {
        sword.SetPositionAndRotation(grip + direction * .56f, Quaternion.LookRotation(direction, root.up));
    }
}
