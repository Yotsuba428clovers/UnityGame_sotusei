using UnityEngine;
using UnityEngine.UI;

// A transparent matte over the live character shot. Geometry uses viewport coordinates.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class UltimateCutIn : MaskableGraphic
{
    Color element;
    float progress;

    public static UltimateCutIn Create(Transform parent)
    {
        var canvas = new GameObject("ULT Cut-in", typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(parent, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25;
        var graphic = new GameObject("Cinematic matte", typeof(RectTransform), typeof(UltimateCutIn)).GetComponent<UltimateCutIn>();
        graphic.transform.SetParent(canvas.transform, false);
        graphic.rectTransform.anchorMin = Vector2.zero;
        graphic.rectTransform.anchorMax = Vector2.one;
        graphic.rectTransform.sizeDelta = Vector2.zero;
        graphic.raycastTarget = false;
        return graphic;
    }

    public void DrawFrame(Color tint, float phase)
    {
        element = tint;
        progress = phase;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        float w = r.width, h = r.height;
        Color shadow = new Color(.02f, .025f, .055f, .36f);
        Color night = new Color(.015f, .02f, .04f, .94f);
        void Strip(float low, float high, Color bottom, Color top)
        {
            Quad(mesh, r, new Vector2(0, low), new Vector2(0, high), new Vector2(w, high), new Vector2(w, low),
                bottom, top, top, bottom);
        }
        Strip(0, h * .065f, night, night);
        Strip(h * .935f, h, night, night);
        Strip(h * .065f, h * .37f, shadow, Color.clear);
        Strip(h * .63f, h * .935f, Color.clear, shadow);

        Color glint = Color.Lerp(element, Color.white, .45f);
        // Short tapered glints drift across the edges, leaving the face clear.
        for (int i = 0; i < 22; i++)
        {
            float t = Mathf.Repeat(i * .618f + progress * .76f, 1f);
            float y = Mathf.Repeat(i * .371f, .22f) + .09f;
            if ((i & 1) == 0) y = 1f - y;
            Vector2 tip = new Vector2(t * w, (y + (t - .5f) * .12f) * h);
            Vector2 tail = tip - new Vector2(w, h * .48f) * (.014f + .009f * (i % 4));
            Vector2 mid = Vector2.Lerp(tip, tail, .25f);
            Color light = glint;
            light.a = .63f * Mathf.Sin(t * Mathf.PI);
            Quad(mesh, r, tail, mid + Vector2.up * h * .0018f, tip, mid - Vector2.up * h * .0018f,
                Color.clear, light, light, Color.clear);
        }
        if (progress > .80f)
        {
            float t = Mathf.InverseLerp(.80f, 1f, progress);
            float x = Mathf.Lerp(-.45f, 1.15f, t) * w;
            Vector2 start = new Vector2(x, h * .065f), end = start + new Vector2(.42f*w, .87f*h);
            Vector2 width = Vector2.right * (.006f + .025f * t) * w;
            Quad(mesh, r, start-width, end-width, end+width, start+width, Color.clear, Color.clear, glint, glint);
        }
    }

    static void Quad(VertexHelper mesh, Rect rect, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
        Color ca, Color cb, Color cc, Color cd)
    {
        int i = mesh.currentVertCount;
        mesh.AddVert(rect.min + a, ca, Vector2.zero);
        mesh.AddVert(rect.min + b, cb, Vector2.zero);
        mesh.AddVert(rect.min + c, cc, Vector2.zero);
        mesh.AddVert(rect.min + d, cd, Vector2.zero);
        mesh.AddTriangle(i, i+1, i+2);
        mesh.AddTriangle(i, i+2, i+3);
    }
}
