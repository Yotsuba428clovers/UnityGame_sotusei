using UnityEngine;
using UnityEngine.Rendering;

// A tapered transparent sheet follows the blade. Sampling the swept angle also keeps
// the silhouette curved when a fast swing crosses several degrees in a single frame.
sealed class BladeSweep : MonoBehaviour
{
    const int Sections = 15;
    const int Rows = 4;
    readonly Vector3[] vertices = new Vector3[Sections * Rows];
    readonly Color32[] colors = new Color32[Sections * Rows];
    Mesh mesh;
    MeshRenderer surface;
    Renderer bladeRenderer;

    public void Initialize(Renderer blade, Material material)
    {
        bladeRenderer = blade;
        mesh = new Mesh { name = "Blade sweep" };
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        var triangles = new int[(Sections - 1) * (Rows - 1) * 6];
        int index = 0;
        for (int i = 0; i < Sections - 1; i++)
        for (int row = 0; row < Rows - 1; row++)
        {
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
    }

    public void Hide() => surface.enabled = false;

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
        Color edge = Color.Lerp(ink, Color.white, .83f);
        Color shadow = Color.Lerp(ink * .48f, new Color(.08f, .10f, .28f), .24f);
        for (int i = 0; i < Sections; i++)
        {
            float u = i / (Sections - 1f);
            Vector3 direction = AttackPose.BladeDirection(forward, Mathf.Lerp(tail, swing, u), side, rising, heavy, false);
            float width = Mathf.Sin(Mathf.PI * u) * (heavy ? .40f : .26f);
            float alpha = Mathf.SmoothStep(0f, 1f, u * 4f) * opacity;
            int j = i * Rows;
            Vector3 tip = transform.InverseTransformPoint(grip + direction * 1.24f);
            Vector3 inward = transform.InverseTransformVector(direction * width);
            vertices[j] = tip - inward;
            vertices[j + 1] = tip - inward * .67f;
            vertices[j + 2] = tip - inward * .13f;
            vertices[j + 3] = tip;
            colors[j] = WithAlpha(shadow, alpha * .08f);
            colors[j + 1] = WithAlpha(shadow, alpha * .82f);
            colors[j + 2] = WithAlpha(ink, alpha * .92f);
            colors[j + 3] = WithAlpha(edge, alpha);
        }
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
