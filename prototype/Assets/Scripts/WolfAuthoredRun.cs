using UnityEngine;

// WolfModel and wolf_run_ani share the same 54-joint purebind_armature.
// The FBX has no animation curves. WolfNativeRun preserves the matching
// Maya cycle (work/wolf_run_cycle.mb, frames 1-17, sampled every half frame).
// The project's native pose reader only writes those bound joint paths.
sealed class WolfAuthoredRun
{
    // In Maya each planted toe travels back 6.75 cm/frame for a 16-frame cycle.
    const float Stride = 1.08f;
    readonly Transform model;
    readonly AstellNativePose cycle;
    readonly Transform[] joints;
    readonly AstellNativePose.LocalPose[] neutral;
    Vector3 previous;
    float phase, weight;
    bool applied;

    public bool Ready => joints != null;

    public WolfAuthoredRun(Transform visualRoot, AstellNativePose runCycle)
    {
        if (!visualRoot || !runCycle || runCycle.FrameCount < 2) return;
        model = visualRoot;
        cycle = runCycle;
        joints = cycle.Bind(model);
        if (joints == null) return;
        neutral = new AstellNativePose.LocalPose[joints.Length];
        for (int i = 0; i < joints.Length; i++)
            neutral[i] = new AstellNativePose.LocalPose(joints[i]);
        previous = model.parent ? model.parent.position : model.position;
        // Desynchronize the pack without consuming the combat RNG.
        phase = (model.GetInstanceID() & 255) / 256f;
    }

    public void Hold(Vector3 position) => previous = position;

    // Restore before the idle/bite pass. A partial stop never interpolates
    // against its own previous pose; the root and collider are never touched.
    public void Restore()
    {
        if (!applied) return;
        for (int i = 0; i < joints.Length; i++) neutral[i].Write(joints[i]);
        applied = false;
    }

    public void Apply(Vector3 position, Vector3 forward, float dt, bool suppress)
    {
        if (!Ready || dt <= .0001f) return;
        Vector3 delta = position - previous;
        previous = position;
        delta.y = 0f;
        float stride = Stride * Mathf.Abs(model.lossyScale.z);
        // Ignore displacement from a leap, a teleport or a backwards hit.
        float travel = suppress || stride < .001f || delta.sqrMagnitude > stride * stride
            ? 0f : Mathf.Max(0f, Vector3.Dot(delta, forward));
        if (travel > 0f) phase = Mathf.Repeat(phase + travel / stride, 1f);
        float target = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.25f, 1.4f, travel / dt));
        weight = Mathf.MoveTowards(weight, target, dt / (suppress ? .07f : .095f));
        if (weight <= 0f) return;
        cycle.Apply(joints, phase, weight);
        applied = true;
    }
}
