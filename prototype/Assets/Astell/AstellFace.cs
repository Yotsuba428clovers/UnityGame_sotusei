using System.Collections.Generic;
using UnityEngine;

/// Mirrors the connected controls in main_chara_rig.mb. The facial rig uses
/// blend shapes; eye aim and the head transform belong to the body animator.
[DisallowMultipleComponent, DefaultExecutionOrder(275)]
public sealed class AstellFace : MonoBehaviour
{
    [Header("Procedural layers")]
    public bool automaticBlink = true;
    public bool combatReactions = true;

    [Header("Maya controls (0–1). Key these instead of individual meshes.")]
    [Range(0, 1)] public float blink_L, blink_R;
    [Range(0, 1)] public float mouse_A, mouse_I, mouse_U, mouse_E, mouse_O;
    [Range(0, 1)] public float surprised, Stinking;

    static readonly string[] Controls = {
        "blink_L", "blink_R", "mouse_A", "mouse_I", "mouse_U", "mouse_E", "mouse_O", "surprised", "Stinking"
    };

    struct Binding
    {
        public SkinnedMeshRenderer renderer;
        public int index, control;
        public float previous;
    }

    Binding[] bindings;
    readonly float[] pose = new float[9];
    PlayerCombat combat;
    System.Random random;
    float blinkTime, hp, flinch, open, emotion;

    void OnEnable()
    {
        random = new System.Random(GetInstanceID());
        blinkTime = -1.4f - (float)random.NextDouble();
        OnTransformParentChanged();
        var found = new List<Binding>(44);
        foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh mesh = skin.sharedMesh;
            if (!mesh) continue;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string channel = mesh.GetBlendShapeName(i);
                string key = channel.Substring(channel.LastIndexOf('.') + 1);
                // The Maya tongue target spells U differently from its driver.
                if (channel == "tougn1.mosue_U") key = "mouse_U";
                int control = System.Array.IndexOf(Controls, key);
                if (control >= 0)
                    found.Add(new Binding { renderer = skin, index = i, control = control });
            }
        }
        bindings = found.ToArray();
    }

    void OnTransformParentChanged()
    {
        combat = GetComponentInParent<PlayerCombat>();
        hp = combat ? combat.Hp : 0f;
        flinch = open = emotion = 0f;
    }

    void LateUpdate() => Tick(combat ? Time.deltaTime : Time.unscaledDeltaTime);

    void Tick(float dt)
    {
        bool battle = combatReactions && combat && combat.isActiveAndEnabled;
        if (battle && combat.Hp < hp) flinch = .27f;
        if (combat) hp = combat.Hp;
        bool dead = battle && combat.IsDead;
        bool hit = battle && flinch > 0f && !dead;
        bool attack = battle && !hit && combat.IsAttackActive;
        bool heavy = attack && combat.IsHeavyMove;
        bool cast = attack && !heavy && combat.LightComboStep == 0;
        flinch = Mathf.Max(0f, flinch - dt);

        blinkTime += dt;
        if (blinkTime > .18f) blinkTime = -2.5f - 2.7f * (float)random.NextDouble();
        float blink = 0f;
        if (automaticBlink && !attack && !hit && blinkTime > 0f)
            blink = Mathf.SmoothStep(0f, 1f, Mathf.Min(blinkTime / .06f, (.18f - blinkTime) / .095f));

        // Leave the eyes open for the close-up during the ultimate windup.
        float mouth = hit ? .33f : cast ? (combat.IsUltimateWindup ? .26f : .7f) : heavy ? .42f : attack ? .17f : 0f;
        open = Mathf.MoveTowards(open, mouth, dt * 6f);
        float target = hit ? (flinch > .18f ? .4f : -.72f) : heavy ? -.32f : attack ? -.16f : 0f;
        emotion = Mathf.MoveTowards(emotion, target, dt * (hit ? 14f : 5f));

        // Source emotion_C_ctl is a single signed axis. Explicit animation
        // takes priority per region (eyes / mouth) over automatic reactions.
        bool eyesKeyed = blink_L > 0 || blink_R > 0 || surprised > 0 || Stinking > 0;
        float close = dead ? 1f : blink;
        pose[0] = eyesKeyed ? blink_L : close;
        pose[1] = eyesKeyed ? blink_R : close;
        bool mouthKeyed = mouse_A + mouse_I + mouse_U + mouse_E + mouse_O > 0;
        pose[2] = mouthKeyed ? mouse_A : open;
        pose[3] = mouse_I;
        pose[4] = mouse_U;
        pose[5] = mouse_E;
        pose[6] = mouse_O;
        float axis = eyesKeyed ? surprised - Stinking : emotion * (1f - close);
        pose[7] = Mathf.Max(0f, axis);
        pose[8] = Mathf.Max(0f, -axis);
        Write();
    }

    void OnDisable()
    {
        System.Array.Clear(pose, 0, pose.Length);
        Write();
    }

    void Write()
    {
        if (bindings == null) return;
        for (int i = 0; i < bindings.Length; i++)
        {
            ref Binding b = ref bindings[i];
            if (!b.renderer) continue;
            float weight = Mathf.Clamp01(pose[b.control]) * 100f;
            if (weight == 0f && b.previous == 0f) continue;
            // Yield to an existing non-neutral clip or a separate facial track.
            float current = b.renderer.GetBlendShapeWeight(b.index);
            if (current != 0f && !Mathf.Approximately(current, b.previous)) continue;
            if (current != weight) b.renderer.SetBlendShapeWeight(b.index, weight);
            b.previous = weight;
        }
    }
}
