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
    // Warnings use the actual attack silhouette. Only the inner timing mark moves.
    public static readonly Color DangerRed = new Color(1f, .035f, .025f);
    static readonly Color WarningBlue = new Color(.025f, .115f, 1f);
    static readonly int TintId = Shader.PropertyToID("_Color");
    static readonly int[] FillIndices = CreateIndices();
    float contactDelay, expirySlack;
    Mesh areaMesh;
    MeshRenderer area;
    MaterialPropertyBlock areaTint;
    static int[] CreateIndices()
    {
        // A disk or capsule is convex. For a sector, the last point is its apex.
        var indices = new int[(Points - 2) * 3];
        for (int i = 0; i < Points - 2; i++)
        {
            indices[i * 3] = Points - 1;
            indices[i * 3 + 1] = i;
            indices[i * 3 + 2] = i + 1;
        }
        return indices;
    }

    void OnDestroy()
    {
        if (areaMesh) Destroy(areaMesh);
    }

    // In scaled seconds, not a fixed fraction of the animation: red reads the
    // same on a slime and a boss. Wolves also have a short pre-bite dash.
    float Urgency => Mathf.SmoothStep(0f, 1f,
        Mathf.InverseLerp(.34f, .20f, life - elapsed + contactDelay));

    public static CombatPulse AttackGlint(Vector3 position, float life, float contactDelay = 0f)
    {
        if (CombatPresentation.Instance == null) return null;
        var go = new GameObject("Enemy Attack Glint");
        go.transform.position = position;
        var pulse = go.AddComponent<CombatPulse>();
        pulse.life = Mathf.Max(.14f, life);
        pulse.tint = DangerRed;
        pulse.contactDelay = contactDelay;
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
        bool warning = false, Vector3 forward = default, float angle = 360f, bool enemyEffect = false,
        float contactDelay = 0f, float expirySlack = 0f)
    {
        if(CombatPresentation.Instance==null)return null;
        var go=new GameObject(warning?"Attack warning":"Impact pulse");go.transform.position=position+Vector3.up*FloorOffset;
        if (forward.sqrMagnitude > .001f) go.transform.rotation = Quaternion.LookRotation(forward);
        var pulse = go.AddComponent<CombatPulse>();
        pulse.radius = radius;
        pulse.life = Mathf.Max(.05f, life);
        pulse.tint = color;
        pulse.warning = warning;
        pulse.contactDelay = contactDelay;
        pulse.expirySlack = expirySlack;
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
            pulse.keyline.sortingOrder = 2;
            pulse.line.sortingOrder = pulse.charge.sortingOrder = 3;
            var fill = new GameObject("Warning area");
            fill.transform.SetParent(go.transform, false);
            pulse.areaMesh = new Mesh { name = "Enemy warning contour" };
            fill.AddComponent<MeshFilter>().sharedMesh = pulse.areaMesh;
            pulse.area = fill.AddComponent<MeshRenderer>();
            pulse.area.sharedMaterial = pulse.line.sharedMaterial;
            pulse.area.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pulse.area.receiveShadows = false;
            pulse.area.sortingOrder = 1;
            pulse.areaTint = new MaterialPropertyBlock();
            pulse.RefreshWarningShape();
            pulse.areaMesh.triangles = FillIndices;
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
            charge.transform.localScale = Vector3.one;
            charge.loop = false;
            charge.positionCount = 3;
            charge.widthMultiplier = .085f;
        }
        halfSweep = extent;
        RefreshWarningShape();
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

    void RefreshWarningShape()
    {
        if (lunge && halfSweep > .001f) TraceSweep(positions, halfSweep, radius);
        else TraceArc(radius);
        line.SetPositions(positions);
        keyline.SetPositions(positions);
        if (!lunge) charge.SetPositions(positions);
        areaMesh.vertices = positions;
        areaMesh.bounds = new Bounds(Vector3.zero, new Vector3(radius * 2f, .10f, (radius + halfSweep) * 2f));
    }

    void DrawWarning(float progress)
    {
        float urgent = Urgency;
        Color danger = Color.Lerp(WarningBlue, tint, urgent);
        line.widthMultiplier = .080f + urgent * .050f;
        keyline.widthMultiplier = line.widthMultiplier + .05f;
        keyline.startColor = keyline.endColor = new Color(.025f, .022f, .075f, .84f);
        line.startColor = line.endColor = danger;
        // Keep overlapping floors translucent; the outline still carries the danger and range.
        danger.a = Mathf.Lerp(.04f, .075f, urgent);
        areaTint.SetColor(TintId, danger);
        area.SetPropertyBlock(areaTint);
        charge.startColor = charge.endColor = Color.Lerp(
            new Color(.63f, .77f, 1f, .78f), new Color(1f, .91f, .62f, .96f), urgent);

        if (lunge)
        {
            // Direction and remaining travel stay visible; never shrink the bite footprint.
            float tip = Mathf.Lerp(-halfSweep, halfSweep + radius * .65f, progress);
            charge.SetPosition(0, new Vector3(-.58f, 0f, tip - .58f));
            charge.SetPosition(1, new Vector3(0f, 0f, tip));
            charge.SetPosition(2, new Vector3(.58f, 0f, tip - .58f));
        }
        else
        {
            charge.widthMultiplier = .052f + urgent * .026f;
            charge.transform.localScale = Vector3.one * Mathf.Lerp(.93f, .08f, progress);
        }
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

    void TraceArc(float size)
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
    }

    void Draw(float size,float alpha)
    {
        TraceArc(size);
        line.SetPositions(positions);var c=new Color(tint.r,tint.g,tint.b,alpha);line.startColor=line.endColor=c;
    }
    void Update()
    {
        elapsed+=(warning||glint)?Time.deltaTime:Time.unscaledDeltaTime;float p=Mathf.Clamp01(elapsed/life);
        if(glint)
        {
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
            float flare = Urgency;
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
            line.startColor = line.endColor = Color.Lerp(WarningBlue, tint, flare);
            charge.startColor = charge.endColor = new Color(1f, .98f, .80f, .58f + flare * .42f);
        }
        else if (warning) DrawWarning(p);
        else if (slamWave)
        {
            line.widthMultiplier = Mathf.Lerp(crestWidth, .06f, p);
            Draw(Mathf.Lerp(.4f, radius, 1f - Mathf.Pow(1f - p, 2)), 1f - p*p);
        }
        else Draw(Mathf.Lerp(.15f,radius,1-Mathf.Pow(1-p,2)),1-p);
        if(elapsed>=life+expirySlack)Destroy(gameObject);
    }
}
