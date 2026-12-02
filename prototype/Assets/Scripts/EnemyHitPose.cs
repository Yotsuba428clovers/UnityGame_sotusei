using System.Collections.Generic;
using UnityEngine;

// Additive visual layer. The Animator owns the underlying walk, attack and death clips.
sealed class EnemyHitPose
{
    enum Joint { Torso, Head, LeftShoulder, RightShoulder, RigidModel }

    struct Channel
    {
        public Transform bone;
        public Joint joint;
        public Quaternion baseRotation;
        public Vector3 basePosition;
    }

    readonly Transform root;
    readonly Channel[] channels;
    Vector3 direction;
    float angle, duration, elapsed;
    int contactFrame = -1;
    bool applied;

    public EnemyHitPose(Transform root, Animator animator)
    {
        this.root = root;
        var rig = new List<Channel>(4);
        if (animator != null)
        {
            Transform[] bones = animator.GetComponentsInChildren<Transform>(true);
            Bind(Joint.Torso, HumanBodyBones.Spine, "Spine02");
            Bind(Joint.Head, HumanBodyBones.Head, "Head");
            Bind(Joint.LeftShoulder, HumanBodyBones.LeftShoulder, "LeftShoulder");
            Bind(Joint.RightShoulder, HumanBodyBones.RightShoulder, "RightShoulder");

            void Bind(Joint joint, HumanBodyBones humanoid, string boneName)
            {
                Transform bone = animator.isHuman ? animator.GetBoneTransform(humanoid) : null;
                if (bone == null)
                    foreach (var candidate in bones)
                        if (candidate.name == boneName) { bone = candidate; break; }
                if (VisualOnly(bone)) rig.Add(new Channel { bone = bone, joint = joint });
            }
        }
        // Unrigged actors and Generic-rig creatures (such as Slimes) without humanoid Spine/Head can still tip around their feet.
        if (rig.Count == 0)
            foreach (Transform child in root)
                if (VisualOnly(child) && (child.GetComponentInChildren<MeshRenderer>() != null || child.GetComponentInChildren<SkinnedMeshRenderer>() != null))
                    rig.Add(new Channel { bone = child, joint = Joint.RigidModel });

        channels = rig.ToArray();
    }

    bool VisualOnly(Transform bone) => bone != null && bone != root &&
        bone.GetComponentInChildren<Collider>(true) == null &&
        bone.GetComponentInChildren<Rigidbody>(true) == null;

    public void Contact(Vector3 away, float force, bool boss, bool warded)
    {
        if (channels.Length == 0) return;
        float newAngle = Mathf.Lerp(15f, 43f, Mathf.Clamp01(force));
        if (boss) newAngle *= .47f;
        if (warded) newAngle *= .28f;
        // Follow-up passives may hit in the very same frame as their source strike.
        if (contactFrame == Time.frameCount && newAngle < angle) return;
        contactFrame = Time.frameCount;
        away.y = 0;
        direction = away.sqrMagnitude > .0001f ? away.normalized : -root.forward;
        angle = newAngle;
        duration = Mathf.Lerp(.23f, .44f, Mathf.Clamp01(force)) * (boss ? 1.22f : 1f);
        elapsed = 0f;
    }

    public void Restore()
    {
        if (!applied) return;
        for (int i = 0; i < channels.Length; i++)
        {
            ref Channel c = ref channels[i];
            if (c.bone == null) continue;
            c.bone.localRotation = c.baseRotation;
            if (c.joint == Joint.RigidModel) c.bone.localPosition = c.basePosition;
        }
        applied = false;
    }

    public void Clear()
    {
        Restore();
        duration = 0f;
        contactFrame = -1;
    }

    public void Sample(float deltaTime)
    {
        if (elapsed >= duration) return;
        float t = elapsed / duration;
        Vector3 axis = Vector3.Cross(Vector3.up, direction);
        float body = Envelope(t);
        float head = Envelope(Mathf.Clamp01((t - .09f) / .91f));
        float side = Vector3.Dot(direction, root.right);
        for (int i = 0; i < channels.Length; i++)
        {
            ref Channel c = ref channels[i];
            if (c.bone == null) continue;
            c.baseRotation = c.bone.localRotation;
            Quaternion bend = Quaternion.AngleAxis(angle * body, axis);
            switch (c.joint)
            {
                case Joint.Torso:
                    bend *= Quaternion.AngleAxis(-angle * side * body * .3f, Vector3.up);
                    break;
                case Joint.Head:
                    // Neck initially resists the blow, then follows the chest.
                    bend = Quaternion.AngleAxis(angle * (head * .63f - body * .46f), axis);
                    break;
                case Joint.LeftShoulder:
                case Joint.RightShoulder:
                    float handedness = c.joint == Joint.LeftShoulder ? -1f : 1f;
                    bend = Quaternion.AngleAxis(-angle * handedness * body * (.28f + .18f * side * handedness),
                        root.forward);
                    break;
                case Joint.RigidModel:
                    c.basePosition = c.bone.localPosition;
                    c.bone.position = root.position + bend * (c.bone.position - root.position);
                    break;
            }
            c.bone.rotation = bend * c.bone.rotation;
        }
        applied = true;
        elapsed += deltaTime;
    }

    // Snap into contact, recoil past the rest pose, then settle.
    static float Envelope(float t)
    {
        if (t < .16f) return Mathf.SmoothStep(.62f, 1f, t / .16f);
        if (t < .72f) return Mathf.SmoothStep(1f, -.13f, (t - .16f) / .56f);
        return Mathf.SmoothStep(-.13f, 0f, (t - .72f) / .28f);
    }
}
