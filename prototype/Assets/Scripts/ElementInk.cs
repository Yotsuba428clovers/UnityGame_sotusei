using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Secondary gestures share a single depth-tested transparent mesh. A cut is
// always drawn separately by the posed sword. No material copies per event.
sealed class ElementInk : MonoBehaviour
{
    enum Mark { Chain, Ember, Fracture, Fork, Vortex, Drift, Dodge, Shift, Solar }

    struct Stroke
    {
        public Mark kind;
        public Vector3 p, axis;
        public Color color;
        public float start, life, scale;
        public Transform actor;
    }

    // Four seats reserved for the player's own cues; crowded chain reactions
    // may evict the oldest secondary stroke but never overwrite an ultimate.
    readonly Stroke[] strokes = new Stroke[16];
    const int Reserved = 4;
    const int MaxRows = 16 * 52;
    readonly List<Vector3> points = new List<Vector3>(MaxRows * 4);
    readonly List<Color32> colors = new List<Color32>(MaxRows * 4);
    readonly List<int> indices = new List<int>(MaxRows * 18);
    Mesh mesh;
    MeshRenderer surface;
    Matrix4x4 toLocal;
    Vector3 right, up, eye;
    Color dark, body, edge;
    float alpha;

    public static void Dodge(Transform actor, Vector3 direction, Element element) =>
        Emit(Mark.Dodge, actor.position, direction, ElementUtil.GetColor(element), .175f, 1f, actor);

    public static void Perfect(Vector3 position, Color color) =>
        Emit(Mark.Drift, position + Vector3.up, Vector3.forward, color, .19f);

    public static void Shift(Vector3 position, Vector3 forward, Element element) =>
        Emit(Mark.Shift, position + Vector3.up * .53f, forward, ElementUtil.GetColor(element), .19f);

    public static void SolarFlare(Vector3 position, Vector3 forward) =>
        Emit(Mark.Solar, position + Vector3.up * .56f, forward, ElementUtil.GetColor(Element.Fire), .47f);

    public static void Chain(Vector3 from, Vector3 to, Color tint)
    {
        if ((to - from).sqrMagnitude > .01f) Emit(Mark.Chain, from, to - from, tint, .16f);
    }

    public static void Reaction(Vector3 center, Element element, float scale, float lifetime, Color tint)
    {
        Mark kind = element == Element.Fire ? Mark.Ember : element == Element.Ice ? Mark.Fracture :
                    element == Element.Wind ? Mark.Vortex : Mark.Fork;
        float life = kind == Mark.Vortex ? .32f : kind == Mark.Fork ? .155f : .235f;
        Emit(kind, center, Vector3.forward, tint, Mathf.Min(lifetime, life), Mathf.Clamp(scale, .55f, 1.35f));
    }

    static void Emit(Mark kind, Vector3 p, Vector3 axis, Color color, float life,
                     float scale = 1f, Transform actor = null)
    {
        var host = CombatPresentation.Instance;
        if (!host || !host.effectMaterial || life <= 0f) return;
        if (!host.ink)
        {
            var go = new GameObject("Astell brush accents");
            go.transform.SetParent(host.transform, false);
            host.ink = go.AddComponent<ElementInk>();
            host.ink.Initialize(host.effectMaterial);
            EnemyCutInVisibility.Track(go);
        }
        var ink = host.ink;
        float now = Time.time;
        bool primary = (int)kind >= (int)Mark.Drift;
        int first = primary ? 0 : Reserved;
        int end = primary ? Reserved : ink.strokes.Length;
        int slot = first;
        for (int i = first; i < end; i++)
        {
            var s = ink.strokes[i];
            if (primary && s.kind == kind) { slot = i; break; }
            if (s.start + s.life < ink.strokes[slot].start + ink.strokes[slot].life) slot = i;
        }
        ink.strokes[slot] = new Stroke { kind = kind, p = p, axis = axis, start = now, life = life,
            color = QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color,
            scale = scale, actor = actor };
        ink.enabled = true;
    }

    void Initialize(Material shared)
    {
        mesh = new Mesh { name = "Astell pooled ink" };
        mesh.MarkDynamic();
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        surface = gameObject.AddComponent<MeshRenderer>();
        surface.enabled = false;
        surface.sharedMaterial = shared;
        surface.sortingOrder = -1;
        surface.shadowCastingMode = ShadowCastingMode.Off;
        surface.receiveShadows = false;
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        DrawFrame(Time.time, cam ? cam.transform.rotation : Quaternion.identity);
    }

    void DrawFrame(float now, Quaternion camera)
    {
        right = camera * Vector3.right;
        up = camera * Vector3.up;
        eye = camera * Vector3.forward;
        toLocal = transform.worldToLocalMatrix;
        points.Clear(); colors.Clear(); indices.Clear();
        bool active = false;
        for (int i = 0; i < strokes.Length; i++)
        {
            var s = strokes[i];
            if (s.life <= 0f) continue;
            float t = (now - s.start) / s.life;
            if (t >= 1f) { strokes[i] = default; continue; }
            active = true;
            body = s.color;
            dark = Color.Lerp(body * .22f, new Color(.02f, .015f, .073f), .24f);
            edge = Color.Lerp(body, Color.white, .78f);
            alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.22f, 1f, t));
            float push = 1f - (1f - t) * (1f - t);
            float k = s.scale;
            var p = s.p;
            switch (s.kind)
            {
                case Mark.Dodge:
                    if (!s.actor) break;
                    Vector3 path = s.actor.position - p;
                    // A blocked dodge must not leave a fictitious movement trail.
                    if (Vector3.Dot(path, s.axis) < .04f || path.sqrMagnitude > 25f) break;
                    Vector3 side = Vector3.Cross(Vector3.up, s.axis) * .28f;
                    alpha *= .69f;
                    Vector3 foot = p + Vector3.up * .27f;
                    Flick(foot + side, path * .93f, .054f, Vector3.up * .095f);
                    Flick(foot - side + Vector3.up * .28f, path * .68f, .032f, -Vector3.up * .08f);
                    break;
                case Mark.Drift:
                    // A single glint and a broken, off-axis arc in the plane of view.
                    Vector3 slash = right + up * .28f;
                    Flick(p - slash, slash * 2f, .092f, Vector3.zero);
                    Flick(p - up * .68f, up * 1.36f, .064f, Vector3.zero);
                    Curl(p, right, up, .69f + push * .59f, t * 1.9f, 4.8f, .12f, 0f);
                    break;
                case Mark.Shift:
                    Curl(p - Vector3.up * .17f, Flat(s.axis), Vector3.Cross(Vector3.up, Flat(s.axis)),
                         1.04f - .44f * push, .77f + push * 2.9f, 4.6f, .16f, .59f);
                    break;
                case Mark.Chain:
                    Bolt(p, s.axis, .070f, push);
                    break;
                case Mark.Fork:
                    Bolt(p + (up * 1.37f - right * .46f) * k, (-up * 1.75f + right * .58f) * k, .104f, push);
                    break;
                case Mark.Fracture:
                case Mark.Ember:
                    bool fire = s.kind == Mark.Ember;
                    for (int j = -1; j <= 1; j++)
                    {
                        float tilt = j == 0 ? -.12f : j * (fire ? .49f : .82f);
                        Vector3 dir = (up * (j == 0 ? 1.34f : .74f + .13f * j) + right * tilt) * k;
                        Flick(p + dir * (push * .64f - .19f), dir * (1f - push * .38f),
                              (j == 0 ? .17f : .115f) * k,
                              fire ? right * (.17f * k * (j == -1 ? 1f : -1f)) : Vector3.zero);
                    }
                    break;
                case Mark.Vortex:
                    Curl(p - Vector3.up * .32f, Vector3.forward, Vector3.right, (1.33f - .59f * push) * k,
                         4.2f * push, 5.2f, .175f, 1.18f * k);
                    break;
                case Mark.Solar:
                    Sunburst(p, Flat(s.axis), push);
                    break;
            }
        }
        surface.enabled = indices.Count > 0;
        if (surface.enabled)
        {
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
        }
        if (!active) enabled = false;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0;
        return v.sqrMagnitude > .0001f ? v.normalized : Vector3.forward;
    }

    void Sunburst(Vector3 p, Vector3 f, float t)
    {
        var side = Vector3.Cross(Vector3.up, f);
        edge = new Color(1f, .89f, .53f);
        body = new Color(1f, .245f, .007f);
        float r = 1.68f + 5.66f * t;
        float angle = -2.73f + 2.39f * t;
        // Split front, open centre. Do not lay a filled disc over danger cues.
        Curl(p, f, side, r, angle, 3.63f, .47f - .24f * t, .36f);
        Curl(p, f, side, r * .91f, angle + 3.85f, 2.20f, .36f - .18f * t, .20f);
        for (int i = 0; i < 3; i++)
        {
            float a = angle + 1.7f + i * 1.17f;
            var axis = f * Mathf.Cos(a) + side * Mathf.Sin(a);
            Vector3 twist = Vector3.Cross(Vector3.up, axis);
            Flick(p + axis * (r * .88f), (axis * .76f + Vector3.up * (i == 1 ? 1.66f : 1.03f)) *
                  (1f - t * .35f), .205f, twist * .31f);
        }
    }

    void Curl(Vector3 center, Vector3 f, Vector3 side, float radius, float start, float turn, float width, float rise)
    {
        for (int i = 0; i <= 16; i++)
        {
            float u = i / 16f;
            float a = start + turn * u;
            Vector3 radial = f * Mathf.Cos(a) + side * Mathf.Sin(a);
            Vector3 path = center + radial * (radius * (.81f + .19f * u)) + Vector3.up * (rise * u);
            Vector3 across = (radial + Vector3.up * (rise == 0f ? 0f : .78f)).normalized;
            float taper = Mathf.Sin(Mathf.PI * u) * (.58f + .7f * u);
            Row(path, across * (width * taper), i == 0);
        }
    }

    void Flick(Vector3 p, Vector3 v, float w, Vector3 bend)
    {
        Vector3 n = Vector3.Cross(v, eye).normalized * w;
        Row(p, Vector3.zero, true);
        Row(p + v * .34f + bend, n, false);
        Row(p + v * .76f + bend * .54f, n * .41f, false);
        Row(p + v, Vector3.zero, false);
    }

    void Bolt(Vector3 p, Vector3 v, float w, float push)
    {
        // Stable offsets keep the fork attached to the original two contacts.
        Vector3 n = Vector3.Cross(v, eye).normalized;
        float spread = Mathf.Min(.34f, v.magnitude * .14f);
        for (int i = 0; i <= 8; i++)
        {
            float u = i * .125f;
            float kink = Mathf.Sin(i * 2.47f) * Mathf.Sin(u * Mathf.PI);
            var point = p + v * u + n * (spread * kink);
            Row(point, n * (w * (1f - .64f * push) * (1f - u * .73f)), i == 0);
        }
        Vector3 root = p + v * .50f + n * (spread * Mathf.Sin(4f * 2.47f));
        Flick(root, n * (spread * 1.82f) + v * .15f, w * .58f, v * .044f);
    }

    // Each four-colour row runs from the dark trailing edge to a hot ridge.
    void Row(Vector3 p, Vector3 half, bool start)
    {
        int k = points.Count;
        var center = toLocal.MultiplyPoint3x4(p);
        var span = toLocal.MultiplyVector(half);
        points.Add(center - span);
        points.Add(center - span * .19f);
        points.Add(center + span * .37f);
        points.Add(center + span);
        dark.a = alpha * .64f;
        body.a = alpha * .91f;
        edge.a = alpha;
        colors.Add(dark); colors.Add(body); colors.Add(edge); colors.Add(body);
        if (start) return;
        for (int j = k; j < k + 3; j++)
        {
            indices.Add(j - 4); indices.Add(j - 3); indices.Add(j);
            indices.Add(j); indices.Add(j - 3); indices.Add(j + 1);
        }
    }

    void OnDestroy() { if (mesh) Destroy(mesh); }
}
