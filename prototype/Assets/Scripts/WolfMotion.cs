using UnityEngine;

[DefaultExecutionOrder(-10)]
[DisallowMultipleComponent]
public sealed class WolfMotion : MonoBehaviour
{
    [SerializeField] AstellNativePose runCycle;
    Enemy enemy;
    Transform visualRoot;
    Transform hips, chest, neck, head, tail1, tail2, tail3;
    Transform frontUprL, frontLwrL, frontUprR, frontLwrR, rearUprL, rearLwrL, rearUprR, rearLwrR;
    Quaternion baseVisualRot, baseHips, baseChest, baseNeck, baseHead, baseTail1, baseTail2, baseTail3;
    Quaternion baseFrontUprL, baseFrontLwrL, baseFrontUprR, baseFrontLwrR, baseRearUprL, baseRearLwrL, baseRearUprR, baseRearLwrR;
    Vector3 baseVisualPos, lastWorldPos;
    WolfAuthoredRun authored;
    WolfBitePose bite;
    float gallopPhase, idlePhase, blendRun;

    void Start()
    {
        enemy = GetComponent<Enemy>();
        if (transform.childCount == 0) { enabled = false; return; }
        visualRoot = transform.GetChild(0);
        baseVisualPos = visualRoot.localPosition;
        baseVisualRot = visualRoot.localRotation;
        foreach (var tr in visualRoot.GetComponentsInChildren<Transform>(true))
        {
            switch (tr.name)
            {
                case "hips": hips=tr; baseHips=tr.localRotation; break;
                case "chest": chest=tr; baseChest=tr.localRotation; break;
                case "neck1": neck=tr; baseNeck=tr.localRotation; break;
                case "head": head=tr; baseHead=tr.localRotation; break;
                case "tail1": tail1=tr; baseTail1=tr.localRotation; break;
                case "tail2": tail2=tr; baseTail2=tr.localRotation; break;
                case "tail3": tail3=tr; baseTail3=tr.localRotation; break;
                case "frontUpr.L": frontUprL=tr; baseFrontUprL=tr.localRotation; break;
                case "frontLwr.L": frontLwrL=tr; baseFrontLwrL=tr.localRotation; break;
                case "frontUpr.R": frontUprR=tr; baseFrontUprR=tr.localRotation; break;
                case "frontLwr.R": frontLwrR=tr; baseFrontLwrR=tr.localRotation; break;
                case "rearUpr.L": rearUprL=tr; baseRearUprL=tr.localRotation; break;
                case "rearLwr.L": rearLwrL=tr; baseRearLwrL=tr.localRotation; break;
                case "rearUpr.R": rearUprR=tr; baseRearUprR=tr.localRotation; break;
                case "rearLwr.R": rearLwrR=tr; baseRearLwrR=tr.localRotation; break;
            }
        }
        authored = new WolfAuthoredRun(visualRoot,runCycle);
        bite = new WolfBitePose(visualRoot);
        gallopPhase = Random.Range(0f,Mathf.PI*2f);
        idlePhase = Random.Range(0f,Mathf.PI*2f);
        lastWorldPos = transform.position;
        authored.Hold(lastWorldPos);
    }

    void LateUpdate()
    {
        if (!enemy || !visualRoot) return;
        Vector3 worldPos = transform.position;
        float dt = Time.deltaTime;
        if (enemy.IsDead || enemy.IsFrozen || enemy.WolfMotionPaused || dt <= .0001f)
        {
            // Preserve the current evaluated picture and ignore displacement during a pause.
            // A pause triggered by this exact contact must not swallow the first bite picture.
            authored.Hold(worldPos);
            lastWorldPos = worldPos;
            if (!enemy.IsDead && !enemy.IsFrozen && enemy.WolfBiteHitFrame == Time.frameCount)
            {
                bite.Restore();
                bite.Apply(enemy,Mathf.Max(dt,.0001f));
            }
            return;
        }
        bite.Restore();
        authored.Restore();

        float speed = Vector3.ProjectOnPlane(worldPos-lastWorldPos,Vector3.up).magnitude/dt;
        lastWorldPos = worldPos;
        bool attackPose = enemy.IsLungeWindup || enemy.IsLungeDashing || enemy.IsLungeRecovering;
        idlePhase += 3.2f*dt;
        if (authored.Ready)
        {
            // Neutral breathing is the base for the authored clip. No extra bob or procedural gait.
            float breathe = Mathf.Sin(idlePhase)*1.4f;
            if (attackPose) breathe = 0f;
            Pitch(chest,baseChest,breathe);
            Pitch(neck,baseNeck,-breathe*.35f);
            Pitch(head,baseHead,-breathe*.20f);
            Tail(attackPose ? 0f : Mathf.Sin(idlePhase*1.3f)*9f,0f);
            authored.Apply(worldPos,transform.forward,dt,attackPose);
        }
        else
        {
            // Safe fallback only for a missing/mismatched clip. Never overlay this gait on authored motion.
            float target = attackPose ? 0f : Mathf.Clamp01(speed/3.2f);
            blendRun = Mathf.Lerp(blendRun,target,1f-Mathf.Exp(-14f*dt));
            if (!attackPose) gallopPhase += dt*(4.5f+speed*2.4f);
            float fl = Mathf.Sin(gallopPhase), fr = Mathf.Sin(gallopPhase+.55f);
            float rl = Mathf.Sin(gallopPhase+Mathf.PI), rr = Mathf.Sin(gallopPhase+Mathf.PI+.55f);
            Pitch(frontUprL,baseFrontUprL,fl*36f*blendRun);
            Pitch(frontUprR,baseFrontUprR,fr*36f*blendRun);
            Pitch(frontLwrL,baseFrontLwrL,Mathf.Max(0f,-fl)*42f*blendRun);
            Pitch(frontLwrR,baseFrontLwrR,Mathf.Max(0f,-fr)*42f*blendRun);
            Pitch(rearUprL,baseRearUprL,rl*38f*blendRun);
            Pitch(rearUprR,baseRearUprR,rr*38f*blendRun);
            Pitch(rearLwrL,baseRearLwrL,Mathf.Max(0f,rl)*38f*blendRun);
            Pitch(rearLwrR,baseRearLwrR,Mathf.Max(0f,rr)*38f*blendRun);
            float spine = Mathf.Sin(gallopPhase+.3f)*10f*blendRun;
            float breath = attackPose ? 0f : Mathf.Sin(idlePhase)*2.5f*(1f-blendRun);
            Pitch(hips,baseHips,-spine*.6f); Pitch(chest,baseChest,spine+breath);
            Pitch(neck,baseNeck,-spine*.5f); Pitch(head,baseHead,-spine*.4f);
            Tail(attackPose ? 0f : Mathf.Sin(idlePhase*1.3f+gallopPhase*.4f)*(14f+8f*blendRun),
                Mathf.Cos(gallopPhase)*8f*blendRun);
            visualRoot.localPosition=baseVisualPos+Vector3.up*(Mathf.Abs(fl)*.075f*blendRun);
            visualRoot.localRotation=baseVisualRot*Quaternion.Euler(Mathf.Sin(gallopPhase-.4f)*5.5f*blendRun,0f,0f);
        }

        bite.Apply(enemy,dt);
    }

    void OnDisable()
    {
        bite?.Restore();
        authored?.Restore();
    }

    void Tail(float yaw,float pitch)
    {
        if (tail1) tail1.localRotation=baseTail1*Quaternion.Euler(pitch,yaw*.6f,0f);
        if (tail2) tail2.localRotation=baseTail2*Quaternion.Euler(pitch*.7f,yaw*.9f,0f);
        if (tail3) tail3.localRotation=baseTail3*Quaternion.Euler(pitch*.5f,yaw*1.1f,0f);
    }

    static void Pitch(Transform bone,Quaternion neutral,float angle)
    {
        if (bone) bone.localRotation=neutral*Quaternion.Euler(angle,0f,0f);
    }
}
