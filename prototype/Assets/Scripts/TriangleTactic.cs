using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Two planted seals and the player's feet form the current attack area.
public sealed class TriangleTactic : MonoBehaviour
{
    const float MaxEdge = 18f;
    const float MinEdge = 2f;
    const int EdgeSamples = 8;
    static readonly Color WaitingColor = new Color(.35f, .82f, 1f, .7f);
    static readonly Color ReadyColor = new Color(1f, .84f, .28f);
    readonly List<Enemy> enclosed = new List<Enemy>();
    Vector3 first, second;
    PlayerCombat combat;
    GameObject field;
    LineRenderer outline, firstSeal, secondSeal;
    float nextPreview, cooldownUntil, flashUntil;
    public int MarkCount { get; private set; }
    public int TargetCount => enclosed.Count;
    public bool Ready { get; private set; }
    public bool OutOfRange { get; private set; }
    public bool HasTriangle { get; private set; }
    public float CooldownRemaining => Mathf.Max(0f, cooldownUntil - Time.time);

    void Awake() => combat = GetComponent<PlayerCombat>();

    public void PlaceOrStrike()
    {
        if (CooldownRemaining > 0f) return;
        Vector3 here = Floor(transform.position);
        if (MarkCount == 0 || TooFar(here))
        {
            first = here;
            MarkCount = 1;
        }
        else if (MarkCount == 1)
        {
            if (DistanceXZ(first, here) < MinEdge || !ArenaGeometry.ClearPath(first, here)) return;
            second = here;
            MarkCount = 2;
        }
        else
        {
            RefreshTargets(here);
            if (Ready) Strike(here);
            return;
        }
        RefreshTargets(here);
        DrawField(here);
        CombatPulse.Create(here, WaitingColor, .8f, .25f);
    }

    void RefreshTargets(Vector3 here)
    {
        enclosed.Clear();
        Ready = false;
        HasTriangle = false;
        OutOfRange = TooFar(here);
        if (MarkCount != 2 || OutOfRange) return;
        float area = Cross(first, second, here);
        float edge = DistanceXZ(first, second);
        float left = DistanceXZ(first, here), right = DistanceXZ(second, here);
        if (Mathf.Abs(area) < edge * 1.5f || Mathf.Min(left, right) < MinEdge ||
            !ArenaGeometry.ClearPath(first, here) ||
            !ArenaGeometry.ClearPath(second, here)) return;

        HasTriangle = true;
        Vector3 center = (first + second + here) / 3f;
        float sign = Mathf.Sign(area);
        foreach (var enemy in Enemy.All)
        {
            if (!enemy || enemy.IsDead) continue;
            Vector3 point = enemy.AttackTargetFrom(center);
            if (Cross(first, second, point) * sign < -.01f || Cross(second, here, point) * sign < -.01f ||
                Cross(here, first, point) * sign < -.01f || !ArenaGeometry.ClearPath(here, point)) continue;
            enclosed.Add(enemy);
            if (enemy.isBoss && enemy.IsBroken) Ready = true;
        }
        Ready |= TargetCount >= 3;
    }

    void Strike(Vector3 here)
    {
        DrawField(here);
        var tint = Color.Lerp(ElementUtil.GetColor(combat.CurrentElement), Color.white, .45f);
        var game = GameManager.Instance;
        // TakeHit may remove a defeated enemy from Enemy.All. Use the resolved target snapshot.
        int hits = 0;
        foreach (var enemy in enclosed)
        {
            if (!enemy || enemy.IsDead) continue;
            Vector3 point = enemy.AttackTargetFrom(here);
            if (!enemy.TakeHit(72f, combat.CurrentElement, Vector3.zero)) continue;
            hits++;
            enemy.Interrupt(.65f);
            if (hits <= 8) CombatPresentation.LightningArc(point + Vector3.up * 2.6f, point + Vector3.up * .3f, tint);
            game?.AddCombo(1);
        }
        combat.AddGauge(Mathf.Min(24, 4 * hits));
        if (game && game.State == GameManager.GameState.Playing)
            game.ShowBanner(UiLanguage.Pick($"包囲撃  ×{hits}", $"ENCIRCLEMENT  ×{hits}"), 1f);
        CombatPresentation.StrikeSound(true, 1f);
        CameraFollow.Shake(.12f, .18f);
        cooldownUntil = Time.time + 8f;
        flashUntil = Time.time + .32f;
        if (outline)
        {
            outline.startColor = outline.endColor = tint;
            outline.widthMultiplier = .28f;
        }
        enclosed.Clear();
        MarkCount = 0;
        Ready = false;
    }

    void LateUpdate()
    {
        bool playing = !combat.IsDead && (!GameManager.Instance || GameManager.Instance.State == GameManager.GameState.Playing);
        bool visible = playing && !combat.IsUltimateWindup && (MarkCount > 0 || Time.time < flashUntil);
        if (field && field.activeSelf != visible) field.SetActive(visible);
        if (!visible || MarkCount == 0 || Time.time < nextPreview) return;
        nextPreview = Time.time + .06f;
        Vector3 here = Floor(transform.position);
        RefreshTargets(here);
        DrawField(here);
    }

    void DrawField(Vector3 here)
    {
        var presentation = CombatPresentation.Instance;
        if (!presentation) return;
        if (!field)
        {
            field = new GameObject("Triangle seals");
            firstSeal = NewLine("First seal", presentation.effectMaterial);
            secondSeal = NewLine("Second seal", presentation.effectMaterial);
            outline = NewLine("Encirclement boundary", presentation.effectMaterial);
        }
        field.SetActive(true);
        Color color = Ready ? ReadyColor : WaitingColor;
        DrawSeal(firstSeal, first, color);
        secondSeal.enabled = MarkCount == 2;
        if (secondSeal.enabled) DrawSeal(secondSeal, second, color);
        outline.enabled = !OutOfRange;
        if (!outline.enabled) return;
        outline.loop = MarkCount == 2;
        outline.widthMultiplier = Ready ? .14f : .07f;
        outline.startColor = outline.endColor = color;
        outline.positionCount = MarkCount == 2 ? EdgeSamples * 3 : EdgeSamples + 1;
        if (MarkCount == 1)
        {
            DrawEdge(first, here, 0);
            outline.SetPosition(EdgeSamples, here);
        }
        else
        {
            DrawEdge(first, second, 0);
            DrawEdge(second, here, EdgeSamples);
            DrawEdge(here, first, EdgeSamples * 2);
        }
    }

    LineRenderer NewLine(string name, Material material)
    {
        var line = new GameObject(name).AddComponent<LineRenderer>();
        line.transform.SetParent(field.transform, false);
        line.sharedMaterial = material;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.loop = true;
        line.numCornerVertices = 2;
        return line;
    }

    static void DrawSeal(LineRenderer line, Vector3 at, Color color)
    {
        line.startColor = line.endColor = color;
        line.widthMultiplier = .13f;
        line.positionCount = 4;
        line.SetPosition(0, at + Vector3.forward * .5f);
        line.SetPosition(1, at + Vector3.right * .5f);
        line.SetPosition(2, at + Vector3.back * .5f);
        line.SetPosition(3, at + Vector3.left * .5f);
    }

    void DrawEdge(Vector3 from, Vector3 to, int start)
    {
        for (int i = 0; i < EdgeSamples; i++)
        {
            var point = Vector3.Lerp(from, to, i / (float)EdgeSamples);
            if (ArenaGeometry.SampleMeadowFloor(point, out var hit)) point.y = hit.point.y + .09f;
            outline.SetPosition(start + i, point);
        }
    }

    static Vector3 Floor(Vector3 point)
    {
        if (ArenaGeometry.SampleMeadowFloor(point, out var hit)) point.y = hit.point.y;
        return point + Vector3.up * .09f;
    }
    static float Cross(Vector3 a, Vector3 b, Vector3 p) => (b.x-a.x)*(p.z-a.z) - (b.z-a.z)*(p.x-a.x);
    static float DistanceXZ(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x,a.z), new Vector2(b.x,b.z));
    bool TooFar(Vector3 here) => (MarkCount > 0 && DistanceXZ(first, here) > MaxEdge) ||
        (MarkCount == 2 && DistanceXZ(second, here) > MaxEdge);

    public void ResetField()
    {
        MarkCount = 0;
        Ready = false;
        HasTriangle = OutOfRange = false;
        enclosed.Clear();
        nextPreview = cooldownUntil = flashUntil = 0f;
        if (field) field.SetActive(false);
    }
    void OnDisable() => ResetField();
    void OnDestroy() { if (field) Destroy(field); }
}
