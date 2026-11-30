using UnityEngine;

public class CombatPulse : MonoBehaviour
{
    LineRenderer line;
    LineRenderer charge;
    float radius,life,elapsed;
    float angle;
    Color tint;
    bool warning;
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
        pulse.radius = .55f;
        pulse.life = Mathf.Max(.14f, life);
        pulse.tint = new Color(1f, .24f, .16f, 1f);
        pulse.glint = true;
        pulse.angle = 360f;
        pulse.line = go.AddComponent<LineRenderer>();
        pulse.line.sharedMaterial = CombatPresentation.Instance.effectMaterial;
        pulse.line.useWorldSpace = false;
        pulse.line.loop = true;
        pulse.line.positionCount = Points;
        pulse.line.widthMultiplier = .055f;
        pulse.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // 鋭い十字の紅金閃光スパーク（カメラ方向へ自動ビルボード）
        var star = new GameObject("Glint Cross");
        star.transform.SetParent(go.transform, false);
        pulse.charge = star.AddComponent<LineRenderer>();
        pulse.charge.sharedMaterial = pulse.line.sharedMaterial;
        pulse.charge.useWorldSpace = false;
        pulse.charge.loop = false;
        pulse.charge.positionCount = 5;
        pulse.charge.widthMultiplier = .05f;
        pulse.charge.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        EnemyCutInVisibility.Track(go);
        return pulse;
    }

    public static CombatPulse Create(Vector3 position, Color color, float radius, float life,
        bool warning = false, Vector3 forward = default, float angle = 360f, bool enemyEffect = false)
    {
        if(CombatPresentation.Instance==null)return null;
        var go=new GameObject(warning?"Attack warning":"Impact pulse");go.transform.position=position+Vector3.up*.055f;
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
        }
        if (enemyEffect) EnemyCutInVisibility.Track(go);
        pulse.Draw(warning?radius:.1f,1);return pulse;
    }
    public static void BossSlam(Vector3 center, float reach)
    {
        if (ArenaGeometry.SampleMeadowFloor(center, out var floor))
            center.y = floor.point.y;

        // A bright leading edge and a broader ochre wake travel over the paving.
        CreateCrest(center + Vector3.up * .14f, new Color(1f, .91f, .59f), reach, .39f, .35f);
        CreateCrest(center + Vector3.up * .10f, new Color(.89f, .46f, .17f), reach * .94f, .57f, .65f);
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
            float ringR = Mathf.Lerp(radius, .12f, p);
            float alpha = Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI);
            Color col = Color.Lerp(tint, new Color(1f, .92f, .42f, 1f), p * .65f);
            line.widthMultiplier = .038f + alpha * .052f;
            for (int i = 0; i < Points; i++)
            {
                float rad = i / (float)Points * Mathf.PI * 2f;
                positions[i] = new Vector3(Mathf.Cos(rad) * ringR, Mathf.Sin(rad) * ringR, 0f);
            }
            line.SetPositions(positions);
            var c = new Color(col.r, col.g, col.b, .35f + alpha * .65f);
            line.startColor = line.endColor = c;

            float arm = Mathf.Lerp(.18f, .64f, Mathf.Sin(p * Mathf.PI));
            charge.SetPosition(0, new Vector3(-arm, 0f, 0f));
            charge.SetPosition(1, new Vector3(arm, 0f, 0f));
            charge.SetPosition(2, Vector3.zero);
            charge.SetPosition(3, new Vector3(0f, -arm * .85f, 0f));
            charge.SetPosition(4, new Vector3(0f, arm * .85f, 0f));
            charge.startColor = charge.endColor = new Color(1f, .96f, .72f, alpha);
        }
        else if(warning)
        {
            line.widthMultiplier=.08f+p*.16f;Draw(radius,.45f+p*.55f);
            for(int i=0;i<Points;i++)positions[i]*=p;
            charge.SetPositions(positions);charge.startColor=charge.endColor=new Color(tint.r,tint.g,tint.b,.7f);
        }
        else if (slamWave)
        {
            line.widthMultiplier = Mathf.Lerp(crestWidth, .06f, p);
            Draw(Mathf.Lerp(.4f, radius, 1f - Mathf.Pow(1f - p, 2)), 1f - p*p);
        }
        else Draw(Mathf.Lerp(.15f,radius,1-Mathf.Pow(1-p,2)),1-p);
        if(p>=1)Destroy(gameObject);
    }
}
