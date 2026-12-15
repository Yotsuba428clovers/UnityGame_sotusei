using System.Collections.Generic;
using UnityEngine;

// Presentation only. Enemy supplies the same normalized lunge time used by hit registration.
internal sealed class WolfBitePose
{
    struct Pose
    {
        public float drop, setback, body, hips, chest, neck, head, reach, front, elbow, rear, hock, tail;
        public Pose(float drop, float setback, float body, float hips, float chest, float neck, float head, float reach,
            float front, float elbow, float rear, float hock, float tail)
        {
            this.drop = drop; this.setback = setback; this.body = body; this.hips = hips; this.chest = chest;
            this.neck = neck; this.head = head; this.reach = reach; this.front = front; this.elbow = elbow;
            this.rear = rear; this.hock = hock; this.tail = tail;
        }
        public static Pose Mix(Pose a, Pose b, float t)
        {
            return new Pose(Mathf.Lerp(a.drop,b.drop,t),Mathf.Lerp(a.setback,b.setback,t),Mathf.Lerp(a.body,b.body,t),
                Mathf.Lerp(a.hips,b.hips,t),Mathf.Lerp(a.chest,b.chest,t),Mathf.Lerp(a.neck,b.neck,t),Mathf.Lerp(a.head,b.head,t),
                Mathf.Lerp(a.reach,b.reach,t),Mathf.Lerp(a.front,b.front,t),Mathf.Lerp(a.elbow,b.elbow,t),
                Mathf.Lerp(a.rear,b.rear,t),Mathf.Lerp(a.hock,b.hock,t),Mathf.Lerp(a.tail,b.tail,t));
        }
    }
    static readonly Pose Compressed = new Pose(-.084f,-.018f,3f,-5f,8f,2f,3f,-.045f,-10f,24f,17f,-29f,-9f);
    static readonly Pose Loaded = new Pose(-.094f,-.061f,2f,-8f,9f,-9f,-12f,-.075f,2f,26f,23f,-34f,-17f);
    static readonly Pose Reaching = new Pose(.018f,.018f,-5f,5f,-5f,-9f,-15f,.050f,-26f,4f,30f,-8f,9f);
    static readonly Pose Contact = new Pose(.032f,.043f,4f,8f,2f,3f,20f,.086f,-30f,6f,33f,-6f,12f);
    static readonly Pose Release = new Pose(.014f,.018f,3f,5f,3f,5f,5f,.041f,-18f,15f,19f,5f,6f);
    static readonly Pose Landing = new Pose(-.052f,0f,4f,-1f,8f,1f,6f,.008f,-12f,27f,13f,-15f,-5f);
    static readonly Pose Settle = new Pose(-.029f,0f,1f,-2f,4f,0f,1f,0f,-4f,12f,6f,-7f,-2f);

    struct Saved
    {
        public Transform t;
        public Vector3 pos;
        public Quaternion rot;
        public Saved(Transform t) { this.t = t; pos = t.localPosition; rot = t.localRotation; }
    }

    readonly Transform visual, hips, chest, neckBase, neckMid, neckTip, head, tail;
    readonly Transform frontL, frontR, elbowL, elbowR, rearL, rearR, hockL, hockR, jaw;
    readonly Transform[] affected;
    readonly Saved[] previous;
    int savedCount;
    bool contactHandled;

    public WolfBitePose(Transform visualRoot)
    {
        visual = visualRoot;
        if (!visual) { affected = new Transform[0]; previous = new Saved[0]; return; }
        var bones = new Dictionary<string,Transform>();
        foreach (Transform bone in visual.GetComponentsInChildren<Transform>(true))
            if (!bones.ContainsKey(bone.name)) bones.Add(bone.name, bone);
        hips = Find(bones,"hips"); chest = Find(bones,"chest");
        neckBase = Find(bones,"neck_01"); neckMid = Find(bones,"neck1"); neckTip = Find(bones,"neck_03");
        head = Find(bones,"head"); tail = Find(bones,"tail1");
        frontL = Find(bones,"frontUpr.L"); frontR = Find(bones,"frontUpr.R");
        elbowL = Find(bones,"frontLwr.L"); elbowR = Find(bones,"frontLwr.R");
        rearL = Find(bones,"rearUpr.L"); rearR = Find(bones,"rearUpr.R");
        hockL = Find(bones,"rearLwr.L"); hockR = Find(bones,"rearLwr.R");
        // Optional for a later authored rig. The current skin does not contain a jaw joint.
        // Never bend the entire muzzle mesh in place of a separately rigged lower jaw.
        jaw = FindJaw(head);
        affected = new[] { visual, hips, chest, neckBase, neckMid, neckTip, head, tail, frontL, frontR,
            elbowL, elbowR, rearL, rearR, hockL, hockR, jaw };
        previous = new Saved[affected.Length];
    }

    static Transform Find(Dictionary<string,Transform> bones, string name)
    {
        return bones.TryGetValue(name,out Transform t) ? t : null;
    }
    static Transform FindJaw(Transform head)
    {
        if (!head) return null;
        foreach (var t in head.GetComponentsInChildren<Transform>(true))
            if (string.Equals(t.name,"jaw",System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t.name,"lowerJaw",System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t.name,"mandible",System.StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    // Call first in the host's LateUpdate, before sampling locomotion or leaving on pause/freeze.
    public void Restore()
    {
        for (int i = 0; i < savedCount; i++)
        {
            Saved s = previous[i];
            if (s.t) { s.t.localPosition = s.pos; s.t.localRotation = s.rot; }
        }
        savedCount = 0;
    }

    // Call after locomotion. This helper never writes the actor root, hurtboxes, or Enemy state.
    public bool Apply(Enemy enemy, float dt)
    {
        if (!enemy || !visual || dt <= 0f || enemy.IsDead || enemy.IsFrozen) return false;
        bool windup = enemy.IsLungeWindup, dash = enemy.IsLungeDashing, recovery = enemy.IsLungeRecovering;
        if (!dash) contactHandled = false;
        if (!windup && !dash && !recovery) return false;
        foreach (Transform bone in affected)
            if (bone) previous[savedCount++] = new Saved(bone);
        Transform actor = enemy.transform;
        float progress = Mathf.Clamp01(enemy.LungeProgress);
        float contact = Mathf.Clamp(enemy.WolfBiteContactStart,.001f,.6f);
        bool hitNow = enemy.WolfBiteHitFrame == Time.frameCount;
        Pose pose;
        float gape;
        if (windup)
        {
            pose = progress <= .48f ? Pose.Mix(default(Pose),Compressed,Smooth(progress/.48f)) :
                Pose.Mix(Compressed,Loaded,Smooth((progress-.48f)/.52f));
            gape = Smooth((progress-.48f)/.52f)*25f;
        }
        else if (dash)
        {
            float anticipationEnd = contact * .62f;
            float extendEnd = Mathf.Lerp(contact,1f,.38f);
            float landStart = Mathf.Lerp(contact,1f,.59f);
            if (progress < anticipationEnd)
                pose = Pose.Mix(Loaded,Reaching,Smooth(progress/anticipationEnd));
            else if (progress < contact)
            {
                Pose aim = Contact;
                aim.head = -5f; aim.neck = -2.5f;
                pose = Pose.Mix(Reaching,aim,Smooth((progress-anticipationEnd)/(contact-anticipationEnd)));
            }
            else if (progress < extendEnd)
                pose = Pose.Mix(Contact,Release,Smooth((progress-contact)/(extendEnd-contact)));
            else
                pose = Pose.Mix(Release,Landing,Smooth((progress-landStart)/(1f-landStart)));
            // Closure is tied to Enemy's first eligible contact frame even if it misses.
            gape = progress < anticipationEnd ? Mathf.Lerp(25f,34f,Smooth(progress/anticipationEnd)) :
                (progress < contact ? Mathf.Lerp(34f,19f,Smooth((progress-anticipationEnd)/(contact-anticipationEnd))) : 0f);
            bool firstEligible = !contactHandled && progress >= contact;
            if (firstEligible) contactHandled = true;
            if (firstEligible || hitNow)
            {
                // Explicit snap survives frame rates that skip the exact boundary. A late real hit
                // gets a secondary muzzle check without replaying the leap.
                pose.head = Mathf.Max(pose.head,Contact.head);
                pose.neck = Mathf.Max(pose.neck,Contact.neck);
                gape = 0f;
            }
        }
        else
        {
            pose = progress <= .23f ? Pose.Mix(Landing,Settle,Smooth(progress/.23f)) :
                Pose.Mix(Settle,default(Pose),Smooth((progress-.23f)/.57f));
            gape = 0f;
        }

        Vector3 right = actor.right;
        Displace(visual,actor.up*pose.drop + actor.forward*pose.setback);
        Pitch(visual,right,pose.body);
        Pitch(hips,right,pose.hips); Pitch(chest,right,pose.chest);
        Pitch(neckBase,right,pose.neck*.22f); Pitch(neckMid,right,pose.neck*.48f); Pitch(neckTip,right,pose.neck*.30f);
        Displace(head,actor.forward*pose.reach);
        Pitch(head,right,pose.head);
        Pitch(jaw,right,gape);
        Pitch(frontL,right,pose.front); Pitch(frontR,right,pose.front*.89f);
        Pitch(elbowL,right,pose.elbow); Pitch(elbowR,right,pose.elbow*.91f);
        Pitch(rearL,right,pose.rear); Pitch(rearR,right,pose.rear*.90f);
        Pitch(hockL,right,pose.hock); Pitch(hockR,right,pose.hock*.91f);
        Pitch(tail,right,pose.tail);
        return true;
    }

    static float Smooth(float t) { t = Mathf.Clamp01(t); return t*t*(3f-2f*t); }
    static void Pitch(Transform bone, Vector3 worldAxis, float angle)
    {
        if (bone) bone.rotation = Quaternion.AngleAxis(angle,worldAxis)*bone.rotation;
    }
    static void Displace(Transform bone, Vector3 worldDelta)
    {
        if (bone) bone.position += worldDelta;
    }
}
