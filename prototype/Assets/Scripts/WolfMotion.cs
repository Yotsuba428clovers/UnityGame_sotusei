using UnityEngine;

// オオカミ専用の四足骨格アニメーション制御（実ボーン駆動）
// ・移動中：前脚・後脚・背骨・尻尾が連動する本格的な四足ギャロップ走行
// ・突進予兆（IsLungeWindup）：低く身を屈めてバネを溜め、獲物を睨むクラウチ姿勢
// ・飛びかかり中（IsLungeDashing）：前脚を突き出し後脚を蹴り上げる空中噛みつきポーズ
// ・待機中：自然な呼吸と尻尾の揺らぎ
public sealed class WolfMotion : MonoBehaviour
{
    Enemy enemy;
    Transform visualRoot;
    Vector3 baseVisualPos;
    Quaternion baseVisualRot;

    // 四足骨格ボーン参照
    Transform hips, chest, neck, head;
    Transform tail1, tail2, tail3;
    Transform frontUprL, frontLwrL, frontUprR, frontLwrR;
    Transform rearUprL, rearLwrL, rearUprR, rearLwrR;

    Quaternion baseHips, baseChest, baseNeck, baseHead;
    Quaternion baseTail1, baseTail2, baseTail3;
    Quaternion baseFrontUprL, baseFrontLwrL, baseFrontUprR, baseFrontLwrR;
    Quaternion baseRearUprL, baseRearLwrL, baseRearUprR, baseRearLwrR;

    float gallopPhase;
    float idlePhase;
    float blendRun;
    float blendWindup;
    float blendDash;
    Vector3 lastWorldPos;

    void Start()
    {
        enemy = GetComponent<Enemy>();
        if (transform.childCount > 0)
        {
            visualRoot = transform.GetChild(0);
            baseVisualPos = visualRoot.localPosition;
            baseVisualRot = visualRoot.localRotation;
        }

        // FBX内の全ボーンを名前で自動バインド
        foreach (var tr in GetComponentsInChildren<Transform>(true))
        {
            switch (tr.name)
            {
                case "hips": hips = tr; baseHips = tr.localRotation; break;
                case "chest": chest = tr; baseChest = tr.localRotation; break;
                case "neck1": neck = tr; baseNeck = tr.localRotation; break;
                case "head": head = tr; baseHead = tr.localRotation; break;
                case "tail1": tail1 = tr; baseTail1 = tr.localRotation; break;
                case "tail2": tail2 = tr; baseTail2 = tr.localRotation; break;
                case "tail3": tail3 = tr; baseTail3 = tr.localRotation; break;
                case "frontUpr.L": frontUprL = tr; baseFrontUprL = tr.localRotation; break;
                case "frontLwr.L": frontLwrL = tr; baseFrontLwrL = tr.localRotation; break;
                case "frontUpr.R": frontUprR = tr; baseFrontUprR = tr.localRotation; break;
                case "frontLwr.R": frontLwrR = tr; baseFrontLwrR = tr.localRotation; break;
                case "rearUpr.L": rearUprL = tr; baseRearUprL = tr.localRotation; break;
                case "rearLwr.L": rearLwrL = tr; baseRearLwrL = tr.localRotation; break;
                case "rearUpr.R": rearUprR = tr; baseRearUprR = tr.localRotation; break;
                case "rearLwr.R": rearLwrR = tr; baseRearLwrR = tr.localRotation; break;
            }
        }

        gallopPhase = Random.Range(0f, Mathf.PI * 2f);
        idlePhase = Random.Range(0f, Mathf.PI * 2f);
        lastWorldPos = transform.position;
    }

    void LateUpdate()
    {
        if (enemy == null || enemy.IsDead || enemy.IsFrozen) return;
        float dt = Time.deltaTime;
        if (dt <= 0.0001f) return;

        float horizSpeed = Vector3.ProjectOnPlane(transform.position - lastWorldPos, Vector3.up).magnitude / dt;
        lastWorldPos = transform.position;

        bool windup = enemy.IsLungeWindup;
        bool dashing = enemy.IsLungeDashing;
        float targetRun = (!windup && !dashing) ? Mathf.Clamp01(horizSpeed / 3.2f) : 0f;

        float k = 1f - Mathf.Exp(-14f * dt);
        blendRun = Mathf.Lerp(blendRun, targetRun, k);
        blendWindup = Mathf.Lerp(blendWindup, windup ? 1f : 0f, k);
        blendDash = Mathf.Lerp(blendDash, dashing ? 1f : 0f, k);

        gallopPhase += dt * (4.5f + horizSpeed * 2.4f);
        idlePhase += dt * 3.2f;

        // 1. 四足ギャロップの各脚スイング角（左右わずかな位相差で野獣らしい回転ギャロップ）
        float fl = Mathf.Sin(gallopPhase);
        float fr = Mathf.Sin(gallopPhase + .55f);
        float rl = Mathf.Sin(gallopPhase + Mathf.PI);
        float rr = Mathf.Sin(gallopPhase + Mathf.PI + .55f);

        // 前脚（走行 + 予兆クラウチ + 空中突進リーチ）
        float fUprLAng = fl * 36f * blendRun + (-22f) * blendWindup + (-48f) * blendDash;
        float fLwrLAng = Mathf.Max(0f, -fl) * 42f * blendRun + 44f * blendWindup + 18f * blendDash;
        float fUprRAng = fr * 36f * blendRun + (-22f) * blendWindup + (-44f) * blendDash;
        float fLwrRAng = Mathf.Max(0f, -fr) * 42f * blendRun + 44f * blendWindup + 18f * blendDash;

        // 後脚（走行 + バネ溜めクラウチ + 空中後方キック）
        float rUprLAng = rl * 38f * blendRun + (-32f) * blendWindup + 52f * blendDash;
        float rLwrLAng = Mathf.Max(0f, rl) * 38f * blendRun + 46f * blendWindup + (-24f) * blendDash;
        float rUprRAng = rr * 38f * blendRun + (-32f) * blendWindup + 48f * blendDash;
        float rLwrRAng = Mathf.Max(0f, rr) * 38f * blendRun + 46f * blendWindup + (-24f) * blendDash;

        ApplyPitch(frontUprL, baseFrontUprL, fUprLAng);
        ApplyPitch(frontLwrL, baseFrontLwrL, fLwrLAng);
        ApplyPitch(frontUprR, baseFrontUprR, fUprRAng);
        ApplyPitch(frontLwrR, baseFrontLwrR, fLwrRAng);
        ApplyPitch(rearUprL, baseRearUprL, rUprLAng);
        ApplyPitch(rearLwrL, baseRearLwrL, rLwrLAng);
        ApplyPitch(rearUprR, baseRearUprR, rUprRAng);
        ApplyPitch(rearLwrR, baseRearLwrR, rLwrRAng);

        // 2. 背骨・胸・首・頭の連動（ギャロップ時の伸び縮み＋クラウチ低頭＋噛みつき前傾）
        float spineFlex = Mathf.Sin(gallopPhase + .3f) * 10f * blendRun;
        float breath = Mathf.Sin(idlePhase) * 2.5f * (1f - blendRun);
        ApplyPitch(hips, baseHips, -spineFlex * .6f + 10f * blendWindup - 12f * blendDash);
        ApplyPitch(chest, baseChest, spineFlex + breath - 8f * blendWindup + 10f * blendDash);
        ApplyPitch(neck, baseNeck, -spineFlex * .5f + 16f * blendWindup - 14f * blendDash);
        ApplyPitch(head, baseHead, -spineFlex * .4f - 10f * blendWindup + 12f * blendDash);

        // 3. 尻尾の流れるようなウェーブ
        float tailYaw = Mathf.Sin(idlePhase * 1.3f + gallopPhase * .4f) * (14f + 8f * blendRun);
        float tailPitch = Mathf.Cos(gallopPhase) * 8f * blendRun - 12f * blendWindup + 14f * blendDash;
        if (tail1 != null) tail1.localRotation = baseTail1 * Quaternion.Euler(tailPitch, tailYaw * .6f, 0f);
        if (tail2 != null) tail2.localRotation = baseTail2 * Quaternion.Euler(tailPitch * .7f, tailYaw * .9f, 0f);
        if (tail3 != null) tail3.localRotation = baseTail3 * Quaternion.Euler(tailPitch * .5f, tailYaw * 1.1f, 0f);

        // 4. 全体の跳ね・クラウチ沈み込み・突進ピッチ
        if (visualRoot != null)
        {
            float bounceY = Mathf.Abs(Mathf.Sin(gallopPhase)) * .075f * blendRun - .10f * blendWindup + .05f * blendDash;
            float bodyPitch = Mathf.Sin(gallopPhase - .4f) * 5.5f * blendRun - 7f * blendWindup + 12f * blendDash;
            visualRoot.localPosition = baseVisualPos + new Vector3(0f, bounceY, 0f);
            visualRoot.localRotation = baseVisualRot * Quaternion.Euler(bodyPitch, 0f, 0f);
        }
    }

    static void ApplyPitch(Transform bone, Quaternion baseRot, float deg)
    {
        if (bone != null) bone.localRotation = baseRot * Quaternion.Euler(deg, 0f, 0f);
    }
}
