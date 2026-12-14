using UnityEngine;
using UnityEngine.Rendering;

// A tapered transparent sheet follows the blade. Sampling the swept angle also keeps
// the silhouette curved when a fast swing crosses several degrees in a single frame.
sealed class BladeSweep : MonoBehaviour
{
    // A continuous tapered body and two detached calligraphic strokes share
    // the original mesh, texture and draw. No extra renderer per attack.
    const int Sections = 23;
    const int Rows = 13;
    const int Strips = Rows - 3;
    readonly Vector3[] vertices = new Vector3[Sections * Rows];
    readonly Color32[] colors = new Color32[Sections * Rows];
    Mesh mesh;
    bool linear;
    MeshRenderer surface;
    Renderer bladeRenderer;
    PlayerCombat owner;

    public void Initialize(Renderer blade, Material material)
    {
        bladeRenderer = blade;
        owner = GetComponentInParent<PlayerCombat>();
        linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        mesh = new Mesh { name = "Blade sweep" };
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        var triangles = new int[(Sections - 1) * Strips * 6];
        int index = 0;
        for (int i = 0; i < Sections - 1; i++)
        for (int row = 0; row < Rows - 1; row++)
        {
            if (row == 1 || row == 10) continue; // negative space between strokes
            int a = i * Rows + row;
            triangles[index++] = a;
            triangles[index++] = a + Rows;
            triangles[index++] = a + 1;
            triangles[index++] = a + 1;
            triangles[index++] = a + Rows;
            triangles[index++] = a + Rows + 1;
        }
        mesh.triangles = triangles;
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        surface = gameObject.AddComponent<MeshRenderer>();
        surface.sharedMaterial = material;
        surface.shadowCastingMode = ShadowCastingMode.Off;
        surface.receiveShadows = false;
        surface.enabled = false;
        // Suppress legacy prefab arcs only after the native blade is ready.
        if (owner && CombatPresentation.Instance && blade.GetComponentInParent<AstellSwordGrip>())
            CombatPresentation.Instance.posedSweep = this;
    }

    struct Sample
    {
        public Vector3 hilt, axis;
        public float phase;
    }
    readonly Sample[] history = new Sample[64];
    int count;

    public void Hide()
    {
        count = 0;
        surface.enabled = false;
    }

    // Follow the *posed* sword, not a synthetic attack arc. Retain samples in
    // attack time so hit-stop holds a crisp trail and never grows a second one.
    public void Follow(Vector3 hilt, Vector3 point, float phase, Color ink, bool heavy)
    {
        if (count > 0)
        {
            var prev = history[count - 1];
            if (phase < prev.phase || (hilt - prev.hilt).sqrMagnitude > 1.44f)
                count = 0; // new swing or lightning teleport
            else if (phase == prev.phase) return; // keep the held pose intact
        }
        if (count == history.Length)
        {
            System.Array.Copy(history, 1, history, 0, history.Length - 1);
            count--;
        }
        history[count++] = new Sample { hilt = hilt, axis = point - hilt, phase = phase };
        if (count < 2 || phase <= -.125f)
        {
            surface.enabled = false;
            return;
        }
        bool wrap = owner && owner.IsExtendedSweep;
        float reach = wrap ? .244f : heavy ? .217f : .167f;
        float tail = Mathf.Max(-.14f, Mathf.Max(history[0].phase, phase - reach));
        // Tight entry, broad contact, then shear toward the moving point.
        // The attack clock, rather than deltaTime, holds the entire shape on a stop.
        float flash = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(phase - .045f) / .152f);
        float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(wrap ? .146f : .104f, .26f, phase));
        float opacity = Mathf.SmoothStep(0f, 1f, (phase + .124f) / .089f) * (1f - release);
        float span = (wrap ? .65f : heavy ? .56f : .388f) * (.66f + .34f * flash);
        int right = 1;
        for (int i = 0; i < Sections; i++)
        {
            float u = i / (Sections - 1f);
            float t = Mathf.Lerp(tail, phase, u);
            while (right < count - 1 && history[right].phase < t) right++;
            var a = history[right - 1];
            var b = history[right];
            float blend = Mathf.InverseLerp(a.phase, b.phase, t);
            Vector3 axis = Vector3.Slerp(a.axis, b.axis, blend);
            Vector3 tip = Vector3.Lerp(a.hilt, b.hilt, blend) + axis;
            // Sample travel over the visible tail rather than the preloaded entry pose.
            if (i == 0)
            {
                float distanceUnit = Mathf.Max(.05f, (point - hilt).magnitude * .44f);
                opacity *= Mathf.SmoothStep(0f, 1f, Vector3.Distance(point, tip) / distanceUnit);
                if (opacity < .01f) { surface.enabled = false; return; }
            }
            // A long fine tail carries a broad, chisel-cut leading head.
            float shoulder = Mathf.Sin(Mathf.PI * u * (.78f + .14f * u)) * u;
            float width = (shoulder * 1.42f + .085f * u) * span * (1f - .60f * release);
            float bevel = .15f * width * (1f - u);
            SetSection(i, u, tip + axis * bevel, axis * width, ink, opacity * (.83f + .17f * flash));
        }
        Show();
    }

    public void Draw(Vector3 grip, Vector3 forward, float swing, float side, bool rising,
        bool heavy, Color ink, float opacity)
    {
        if (swing < .015f || opacity < .015f || !bladeRenderer.enabled ||
            bladeRenderer.forceRenderingOff || bladeRenderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
        {
            Hide();
            return;
        }
        float tail = Mathf.Max(0f, swing - (heavy ? .63f : .48f));
        for (int i = 0; i < Sections; i++)
        {
            float u = i / (Sections - 1f);
            Vector3 direction = AttackPose.BladeDirection(forward, Mathf.Lerp(tail, swing, u), side, rising, heavy, false);
            float width = Mathf.Sin(Mathf.PI * u) * (heavy ? .40f : .26f);
            SetSection(i, u, grip + direction * 1.24f, direction * width, ink, opacity);
        }
        Show();
    }

    void SetSection(int i, float u, Vector3 worldTip, Vector3 worldInward, Color ink, float opacity)
    {
        // Preserve the equipped hue even on the deliberately pale light combo.
        Color body = new Color(Mathf.Max(0f, ink.r * 1.38f - .38f),
                               Mathf.Max(0f, ink.g * 1.38f - .38f),
                               Mathf.Max(0f, ink.b * 1.38f - .38f));
        // Sprites/Default consumes raw mesh colours. In linear projects the
        // back of the cut needs dark pigment, not a washed-out pastel band.
        if (linear) body = body.linear;
        Color edge = Color.Lerp(ink, Color.white, .85f);
        Color shade = Color.Lerp(body * .25f, new Color(.007f, .014f, .084f), .19f);
        float alpha = Mathf.SmoothStep(0f, 1f, u * 4.5f) * opacity;
        int j = i * Rows;
        Vector3 tip = transform.InverseTransformPoint(worldTip);
        Vector3 inward = transform.InverseTransformVector(worldInward);

        // The broken inner filament, ink fold and razor edge each terminate
        // at a different point along the stroke; let the scene breathe between.
        float inner = Mathf.Clamp01(1f - Mathf.Abs(u - .50f) * 4.6f);
        float outer = Mathf.Clamp01(1f - Mathf.Abs(u - .33f) * 4.4f);
        float bite = Mathf.Max(0f, 1f - Mathf.Abs(u - .225f) * 19f)
                   + Mathf.Max(0f, 1f - Mathf.Abs(u - .41f) * 20f);
        float facet = Mathf.Max(0f, 1f - Mathf.Abs(u - .32f) * 10f)
                    + Mathf.Max(0f, 1f - Mathf.Abs(u - .66f) * 11f)
                    + Mathf.Max(0f, 1f - Mathf.Abs(u - .82f) * 14f);
        float fold = .46f + .33f * (1f - u) - .11f * bite;
        float rim = .074f + .18f * u * u;
        float seam = Mathf.Lerp(rim, fold, .31f + .47f * facet);
        Color pigment = Color.Lerp(shade, body, Mathf.SmoothStep(.14f, 1f, u * 1.40f));
        float white = Mathf.SmoothStep(.06f, 1f, (u - .22f) * 1.62f);
        vertices[j]      = tip - inward * (1.05f + .19f * inner);
        vertices[j + 1]  = tip - inward * (1.05f + .11f * inner);
        vertices[j + 2]  = tip - inward * (1f - .22f * bite);
        vertices[j + 3]  = tip - inward * (fold + .03f);
        vertices[j + 4]  = tip - inward * fold;
        vertices[j + 5]  = tip - inward * (seam + .018f);
        vertices[j + 6]  = tip - inward * seam;
        vertices[j + 7]  = tip - inward * (rim + .03f);
        vertices[j + 8]  = tip - inward * rim;
        vertices[j + 9]  = tip - inward * .032f;
        vertices[j + 10] = tip;
        vertices[j + 11] = tip + inward * (.055f + outer * .07f);
        vertices[j + 12] = tip + inward * (.055f + outer * .13f);
        colors[j]      = WithAlpha(shade, alpha * inner * .75f);
        colors[j + 1]  = WithAlpha(pigment, alpha * inner * .95f);
        colors[j + 2]  = WithAlpha(shade, alpha * .30f);
        colors[j + 3]  = WithAlpha(shade, alpha * .86f);
        colors[j + 4]  = WithAlpha(Color.Lerp(shade, pigment, .78f), alpha * .91f);
        colors[j + 5]  = WithAlpha(pigment, alpha * .96f);
        colors[j + 6]  = WithAlpha(Color.Lerp(pigment, edge, white * (.14f + .31f * facet)), alpha);
        colors[j + 7]  = WithAlpha(Color.Lerp(pigment, ink, white), alpha);
        colors[j + 8]  = WithAlpha(Color.Lerp(pigment, edge, white), alpha);
        colors[j + 9]  = WithAlpha(Color.Lerp(body, edge, white), alpha);
        colors[j + 10] = WithAlpha(body, alpha * .70f);
        colors[j + 11] = WithAlpha(shade, alpha * outer * .88f);
        colors[j + 12] = WithAlpha(body, alpha * outer);
    }

    void Show()
    {
        mesh.vertices = vertices;
        mesh.colors32 = colors;
        mesh.RecalculateBounds();
        surface.enabled = true;
    }

    static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}
