using UnityEngine;

public class CombatPulse : MonoBehaviour
{
    LineRenderer line;
    LineRenderer charge, keyline;
    float radius,life,elapsed;
    float angle;
    Color tint;
    bool warning;
    bool lunge;
    float halfSweep;
    const float FloorOffset = .055f;
    bool glint;
    bool slamWave;
    float crestWidth;
    const int Points=80;
    Vector3[] positions=new Vector3[Points];
    public static CombatPulse AttackGlint(Vector3 position, float life)
    {
        if (CombatPresentation.Instance == null) return null;
        var go = new GameObject("Enemy Attack Glint");
        go.transform.position = position;
        var pulse = go.AddComponent<CombatPulse>();
        pulse.life = Mathf.Max(.14f, life);
        pulse.tint = new Color(1f, .31f, .13f);
        pulse.glint = true;
        pulse.line = go.AddComponent<LineRenderer>();
        var cross = new GameObject("Glint cross");
        cross.transform.SetParent(go.transform, false);
        pulse.charge = cross.AddComponent<LineRenderer>();
        SetupRay(pulse.line);
        SetupRay(pulse.charge);
        EnemyCutInVisibility.Track(go);
        return pulse;
    }

    static void SetupRay(LineRenderer ray)
    {
        ray.sharedMaterial = CombatPresentation.Instance.effectMaterial;
        ray.useWorldSpace = false;
        ray.positionCount = 3;
        ray.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(.5f, 1f), new Keyframe(1f, 0f));
        ray.widthMultiplier = .055f;
        ray.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ray.sortingOrder = 3;
    }

    public static CombatPulse Create(Vector3 position, Color color, float radius, float life,
        bool warning = false, Vector3 forward = default, float angle = 360f, bool enemyEffect = false)
    {
        if(CombatPresentation.Instance==null)return null;
        var go=new GameObject(warning?"Attack warning":"Impact pulse");go.transform.position=position+Vector3.up*FloorOffset;
        if (forward.sqrMagnitude > .001f) go.transform.rotation = Quaternion.LookRotation(forward);
        var pulse = go.AddComponent<CombatPulse>();
        pulse.radius = radius;
        pulse.life = Mathf.Max(.05f, life);
        pulse.tint = color;
        pulse.warning = warning;
        pulse.angle = angle;
        pulse.line=go.AddComponent<LineRenderer>();pulse.line.sharedMaterial=CombatPresentation.Instance.effectMaterial;
        pulse.line.useWorldSpace=false;pulse.line.loop=true;pulse.line.positionCount=Points;
        pulse.line.widthMultiplier=warning?.09f:.12f;pulse.line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        if(warning)
        {
            var inner=new GameObject("Warning charge");inner.transform.SetParent(go.transform,false);inner.transform.localPosition=Vector3.up*.01f;
            pulse.charge=inner.AddComponent<LineRenderer>();pulse.charge.sharedMaterial=pulse.line.sharedMaterial;
            pulse.charge.useWorldSpace=false;pulse.charge.loop=true;pulse.charge.positionCount=Points;pulse.charge.widthMultiplier=.05f;
            // Above ordinary transparent impact rings, still depth-tested against the arena.
            var edge = new GameObject("Warning keyline");
            edge.transform.SetParent(go.transform, false);
            pulse.keyline = edge.AddComponent<LineRenderer>();
            pulse.keyline.sharedMaterial = pulse.line.sharedMaterial;
            pulse.keyline.useWorldSpace = false;
            pulse.keyline.loop = true;
            pulse.keyline.positionCount = Points;
            pulse.keyline.shadowCastingMode = pulse.charge.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pulse.keyline.sortingOrder = 1;
            pulse.line.sortingOrder = pulse.charge.sortingOrder = 2;
        }
        if (enemyEffect) EnemyCutInVisibility.Track(go);
        if (warning) pulse.DrawWarning(0f);
        else pulse.Draw(.1f, 1f);
        return pulse;
    }

    public void SetWarningCenter(Vector3 center) =>
        transform.position = center + Vector3.up * FloorOffset;

    public void SetLungePath(Vector3 origin, Vector3 direction, float start, float end)
    {
        SetWarningCenter(origin + direction * ((start + end) * .5f));
        transform.rotation = Quaternion.LookRotation(direction);
        float extent = (end - start) * .5f;
        if (lunge && Mathf.Approximately(halfSweep, extent)) return;
        if (!lunge)
        {
            lunge = true;
            charge.loop = false;
            charge.positionCount = 3;
            charge.widthMultiplier = .085f;
        }
        halfSweep = extent;
        DrawWarning(Mathf.Clamp01(elapsed / life));
    }

    // Two semicircles joined by the line renderer's straight sides. Local +Z is forward.
    static void TraceSweep(Vector3[] points, float extent, float size)
    {
        int half = points.Length / 2;
        for (int i = 0; i < half; i++)
        {
            float rad = (i / (float)(half - 1) - .5f) * Mathf.PI;
            points[i] = new Vector3(Mathf.Sin(rad) * size, 0f, extent + Mathf.Cos(rad) * size);
            points[i + half] = -points[i];
        }
    }

    void DrawWarning(float progress)
    {
        // The keyline keeps the thinner contour legible on light paving as well as dark grass.
        line.widthMultiplier = .08f + progress * .055f;
        keyline.widthMultiplier = line.widthMultiplier + .065f;
        keyline.startColor = keyline.endColor = new Color(.15f, .025f, .035f, .76f);
        float alpha = .82f + progress * .18f;
        if (lunge)
        {
            TraceSweep(positions, halfSweep, radius);
            keyline.SetPositions(positions);
            line.SetPositions(positions);
            line.startColor = line.endColor = new Color(tint.r, tint.g, tint.b, alpha);
            // Reuse the charge line as a travelling direction cue.
            float tip = Mathf.Lerp(-halfSweep, halfSweep + radius * .65f, progress);
            charge.SetPosition(0, new Vector3(-.58f, 0f, tip - .58f));
            charge.SetPosition(1, new Vector3(0f, 0f, tip));
            charge.SetPosition(2, new Vector3(.58f, 0f, tip - .58f));
            charge.startColor = charge.endColor = new Color(1f, .83f, .50f, alpha);
            return;
        }
        Draw(radius, alpha);
        keyline.SetPositions(positions);
        for (int i = 0; i < Points; i++) positions[i] *= progress;
        charge.SetPositions(positions);
        charge.startColor = charge.endColor = new Color(1f, .74f, .37f, .78f);
    }

    public static void BossSlam(Vector3 center, float reach)
    {
        if (ArenaGeometry.SampleMeadowFloor(center, out var floor))
            center.y = floor.point.y;

        // A short, bright leading edge and a warm trailing line stay on the floor.
        CreateCrest(center + Vector3.up * .04f, new Color(1f, .91f, .59f), reach, .34f, .145f);
        CreateCrest(center + Vector3.up * .02f, new Color(1f, .45f, .13f), reach * .94f, .43f, .105f);
    }

    static void CreateCrest(Vector3 center, Color color, float reach, float duration, float width)
    {
        var pulse = Create(center, color, reach, duration, enemyEffect: true);
        if (!pulse) return;
        pulse.slamWave = true;
        pulse.crestWidth = width;
        pulse.line.widthMultiplier = width;
    }

    void Draw(float size,float alpha)
    {
        bool sector = angle < 360f;
        int arcPoints = sector ? Points - 1 : Points;
        for (int i = 0; i < arcPoints; i++)
        {
            float fraction = i / (float)(sector ? arcPoints - 1 : arcPoints);
            float radians = (fraction - .5f) * angle * Mathf.Deg2Rad;
            positions[i] = new Vector3(Mathf.Sin(radians) * size, 0f, Mathf.Cos(radians) * size);
        }
        if (sector) positions[Points - 1] = Vector3.zero;
        line.SetPositions(positions);var c=new Color(tint.r,tint.g,tint.b,alpha);line.startColor=line.endColor=c;
    }
    void Update()
    {
        elapsed+=(warning||glint)?Time.deltaTime:Time.unscaledDeltaTime;float p=Mathf.Clamp01(elapsed/life);
        if(glint)
        {
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
            float flare = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, .94f, p));
            float arm = Mathf.Lerp(.18f, .44f, flare);
            Vector3 ray = new Vector3(arm, arm * .24f, 0f);
            Vector3 cross = new Vector3(-ray.y, ray.x, 0f) * .68f;
            line.SetPosition(0, -ray);
            line.SetPosition(1, Vector3.zero);
            line.SetPosition(2, ray);
            charge.SetPosition(0, -cross);
            charge.SetPosition(1, Vector3.zero);
            charge.SetPosition(2, cross);
            line.widthMultiplier = .06f + flare * .045f;
            line.startColor = line.endColor = Color.Lerp(tint, new Color(1f, .95f, .64f), flare);
            charge.startColor = charge.endColor = new Color(1f, .98f, .80f, .58f + flare * .42f);
        }
        else if (warning) DrawWarning(p);
        else if (slamWave)
        {
            line.widthMultiplier = Mathf.Lerp(crestWidth, .06f, p);
            Draw(Mathf.Lerp(.4f, radius, 1f - Mathf.Pow(1f - p, 2)), 1f - p*p);
        }
        else Draw(Mathf.Lerp(.15f,radius,1-Mathf.Pow(1-p,2)),1-p);
        if(p>=1)Destroy(gameObject);
    }
}
