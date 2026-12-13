using UnityEngine;

// Uncompressed local joint samples. Humanoid retargeting omits Maya's intermediate
// bones and the sword is a separate chain, not a child of the wrist.
public sealed class AstellNativePose : ScriptableObject
{
    [System.Serializable]
    public struct LocalPose
    {
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 scale;

        public LocalPose(Transform bone)
        {
            position = bone.localPosition;
            rotation = bone.localRotation;
            scale = bone.localScale;
        }

        public void Write(Transform bone)
        {
            bone.SetLocalPositionAndRotation(position, rotation);
            bone.localScale = scale;
        }

        public static LocalPose Blend(LocalPose a, LocalPose b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return new LocalPose {
                position = Vector3.LerpUnclamped(a.position, b.position, t),
                rotation = Quaternion.SlerpUnclamped(a.rotation, b.rotation, t),
                scale = Vector3.LerpUnclamped(a.scale, b.scale, t)
            };
        }
    }

    [HideInInspector] public string[] paths;
    [HideInInspector] public LocalPose[] samples;
    public float frameRate;
    public Vector3 wristInBlade;
    public Quaternion bladeInHand;
    public int FrameCount => paths != null && paths.Length > 0 && samples != null ? samples.Length / paths.Length : 0;

    public Transform[] Bind(Transform model)
    {
        if (!model || FrameCount == 0 || samples.Length % paths.Length != 0) return null;
        var bones = new Transform[paths.Length];
        for (int i = 0; i < paths.Length; i++)
        {
            bones[i] = model.Find(paths[i]);
            if (!bones[i]) return null;
        }
        return bones;
    }

    // Bind once for runtime playback. Use phase 0 for a one-frame pose.
    public void Apply(Transform[] bones, float phase, float weight = 1f)
    {
        if (bones == null || bones.Length != paths.Length || weight <= 0f) return;
        int last = FrameCount - 1;
        float frame = Mathf.Clamp01(phase) * last;
        int left = Mathf.FloorToInt(frame);
        int a = left * bones.Length, b = Mathf.Min(last, left + 1) * bones.Length;
        for (int i = 0; i < bones.Length; i++)
        {
            LocalPose pose = LocalPose.Blend(samples[a + i], samples[b + i], frame - left);
            if (weight < 1f) pose = LocalPose.Blend(new LocalPose(bones[i]), pose, weight);
            pose.Write(bones[i]);
        }
    }
}

