using UnityEngine;
using UnityEngine.UI;

// メニュー・設定画面用の細線アイコン群とライン装飾を解像度非依存で描画するuGUIグラフィック
[RequireComponent(typeof(CanvasRenderer))]
public sealed class UiIconGraphic : MaskableGraphic
{
    public enum Kind
    {
        Play,
        Gear,
        Gamepad,
        Retry,
        Home,
        Close,
        Speaker,
        Monitor,
        Globe,
        Diamond,
        DiamondFilled,
        Slashes,
        Line,
        BackArrow,
        Frame
    }

    public Kind kind = Kind.Play;
    [Range(.5f, 8f)] public float thickness = 2f;

    public void Set(Kind value)
    {
        kind = value;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (r.width <= .5f || r.height <= .5f) return;
        Color32 c = color;
        float t = thickness;
        float s = Mathf.Min(r.width, r.height) * .5f;
        Vector2 o = r.center;

        switch (kind)
        {
            case Kind.Play:
                Seg(vh, o + V(-.62f, -.62f, s), o + V(-.62f, .62f, s), t, c);
                Seg(vh, o + V(-.36f, -.70f, s), o + V(-.36f, .70f, s), t, c);
                Seg(vh, o + V(-.36f, .70f, s), o + V(.72f, 0f, s), t, c);
                Seg(vh, o + V(.72f, 0f, s), o + V(-.36f, -.70f, s), t, c);
                break;
            case Kind.Gear:
                Arc(vh, o, s * .56f, t, 0f, 360f, 36, c);
                Arc(vh, o, s * .22f, t, 0f, 360f, 20, c);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f * Mathf.Deg2Rad;
                    Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Seg(vh, o + d * s * .62f, o + d * s * .9f, t * 1.5f, c);
                }
                break;
            case Kind.Gamepad:
                {
                    Vector2 a = o + V(-.9f, .42f, s), b = o + V(.9f, .42f, s);
                    Vector2 d = o + V(-.9f, -.22f, s), e = o + V(.9f, -.22f, s);
                    Seg(vh, a, b, t, c);
                    Seg(vh, a, d, t, c);
                    Seg(vh, b, e, t, c);
                    Seg(vh, d, o + V(-.55f, -.55f, s), t, c);
                    Seg(vh, e, o + V(.55f, -.55f, s), t, c);
                    Seg(vh, o + V(-.55f, -.55f, s), o + V(-.25f, -.22f, s), t, c);
                    Seg(vh, o + V(.55f, -.55f, s), o + V(.25f, -.22f, s), t, c);
                    Seg(vh, o + V(-.25f, -.22f, s), o + V(.25f, -.22f, s), t, c);
                    Seg(vh, o + V(-.68f, .1f, s), o + V(-.30f, .1f, s), t, c);
                    Seg(vh, o + V(-.49f, -.09f, s), o + V(-.49f, .29f, s), t, c);
                    Arc(vh, o + V(.38f, .18f, s), s * .08f, t, 0f, 360f, 12, c);
                    Arc(vh, o + V(.6f, 0f, s), s * .08f, t, 0f, 360f, 12, c);
                }
                break;
            case Kind.Retry:
                Arc(vh, o, s * .66f, t, 60f, 350f, 36, c);
                {
                    float a = 60f * Mathf.Deg2Rad;
                    Vector2 tip = o + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s * .66f;
                    Seg(vh, tip, tip + V(-.36f, .06f, s), t, c);
                    Seg(vh, tip, tip + V(.04f, -.36f, s), t, c);
                }
                Arc(vh, o, s * .12f, t, 0f, 360f, 12, c);
                break;
            case Kind.Home:
                Seg(vh, o + V(-.8f, .02f, s), o + V(0f, .78f, s), t, c);
                Seg(vh, o + V(0f, .78f, s), o + V(.8f, .02f, s), t, c);
                Seg(vh, o + V(-.6f, .14f, s), o + V(-.6f, -.72f, s), t, c);
                Seg(vh, o + V(.6f, .14f, s), o + V(.6f, -.72f, s), t, c);
                Seg(vh, o + V(-.6f, -.72f, s), o + V(.6f, -.72f, s), t, c);
                Seg(vh, o + V(-.18f, -.72f, s), o + V(-.18f, -.2f, s), t, c);
                Seg(vh, o + V(.18f, -.72f, s), o + V(.18f, -.2f, s), t, c);
                Seg(vh, o + V(-.18f, -.2f, s), o + V(.18f, -.2f, s), t, c);
                break;
            case Kind.Close:
                Seg(vh, o + V(-.55f, -.55f, s), o + V(.55f, .55f, s), t, c);
                Seg(vh, o + V(-.55f, .55f, s), o + V(.55f, -.55f, s), t, c);
                break;
            case Kind.Speaker:
                Seg(vh, o + V(-.8f, .25f, s), o + V(-.8f, -.25f, s), t, c);
                Seg(vh, o + V(-.8f, .25f, s), o + V(-.45f, .25f, s), t, c);
                Seg(vh, o + V(-.8f, -.25f, s), o + V(-.45f, -.25f, s), t, c);
                Seg(vh, o + V(-.45f, .25f, s), o + V(-.05f, .65f, s), t, c);
                Seg(vh, o + V(-.45f, -.25f, s), o + V(-.05f, -.65f, s), t, c);
                Seg(vh, o + V(-.05f, .65f, s), o + V(-.05f, -.65f, s), t, c);
                Arc(vh, o + V(-.05f, 0f, s), s * .38f, t, -45f, 45f, 10, c);
                Arc(vh, o + V(-.05f, 0f, s), s * .7f, t, -45f, 45f, 14, c);
                break;
            case Kind.Monitor:
                Seg(vh, o + V(-.85f, .6f, s), o + V(.85f, .6f, s), t, c);
                Seg(vh, o + V(-.85f, -.35f, s), o + V(.85f, -.35f, s), t, c);
                Seg(vh, o + V(-.85f, .6f, s), o + V(-.85f, -.35f, s), t, c);
                Seg(vh, o + V(.85f, .6f, s), o + V(.85f, -.35f, s), t, c);
                Seg(vh, o + V(0f, -.35f, s), o + V(0f, -.66f, s), t, c);
                Seg(vh, o + V(-.36f, -.66f, s), o + V(.36f, -.66f, s), t, c);
                break;
            case Kind.Globe:
                Arc(vh, o, s * .8f, t, 0f, 360f, 36, c);
                Seg(vh, o + V(-.8f, 0f, s), o + V(.8f, 0f, s), t, c);
                Seg(vh, o + V(0f, -.8f, s), o + V(0f, .8f, s), t, c);
                Ellipse(vh, o, s * .36f, s * .8f, t, c);
                break;
            case Kind.Diamond:
                Seg(vh, o + V(0f, .9f, s), o + V(.9f, 0f, s), t, c);
                Seg(vh, o + V(.9f, 0f, s), o + V(0f, -.9f, s), t, c);
                Seg(vh, o + V(0f, -.9f, s), o + V(-.9f, 0f, s), t, c);
                Seg(vh, o + V(-.9f, 0f, s), o + V(0f, .9f, s), t, c);
                Quad(vh, o + V(0f, .34f, s), o + V(.34f, 0f, s), o + V(0f, -.34f, s), o + V(-.34f, 0f, s), c);
                break;
            case Kind.DiamondFilled:
                Quad(vh, o + new Vector2(0f, r.height * .5f), o + new Vector2(r.width * .5f, 0f),
                    o + new Vector2(0f, -r.height * .5f), o + new Vector2(-r.width * .5f, 0f), c);
                break;
            case Kind.Slashes:
                for (int i = 0; i < 3; i++)
                {
                    float x = r.xMin + r.width * (.18f + i * .3f);
                    Seg(vh, new Vector2(x - r.height * .28f, r.yMin), new Vector2(x + r.height * .28f, r.yMax), t, c);
                }
                break;
            case Kind.Line:
                Seg(vh, new Vector2(r.xMin, o.y), new Vector2(r.xMax, o.y), t, c);
                break;
            case Kind.BackArrow:
                Arc(vh, o, s * .62f, t, -60f, 200f, 30, c);
                {
                    float a = 200f * Mathf.Deg2Rad;
                    Vector2 tip = o + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s * .62f;
                    Seg(vh, tip, tip + V(.02f, .4f, s), t, c);
                    Seg(vh, tip, tip + V(.38f, .02f, s), t, c);
                }
                break;
            case Kind.Frame:
                Seg(vh, new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), t, c);
                Seg(vh, new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), t, c);
                Seg(vh, new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), t, c);
                Seg(vh, new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), t, c);
                break;
        }
    }

    static Vector2 V(float x, float y, float s) => new Vector2(x * s, y * s);

    static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col)
    {
        int i = vh.currentVertCount;
        vh.AddVert(a, col, Vector2.zero);
        vh.AddVert(b, col, Vector2.zero);
        vh.AddVert(c, col, Vector2.zero);
        vh.AddVert(d, col, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    public static void Seg(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color32 col)
    {
        Vector2 dir = b - a;
        if (dir.sqrMagnitude < .0001f) return;
        dir.Normalize();
        Vector2 n = new Vector2(-dir.y, dir.x) * thickness * .5f;
        // 端点を僅かに延長して折れ線の継ぎ目に隙間が出ないようにする
        Vector2 ext = dir * thickness * .5f;
        Quad(vh, a - ext - n, a - ext + n, b + ext + n, b + ext - n, col);
    }

    static void Arc(VertexHelper vh, Vector2 center, float radius, float thickness, float fromDeg, float toDeg, int segments, Color32 col)
    {
        float inner = radius - thickness * .5f, outer = radius + thickness * .5f;
        for (int i = 0; i < segments; i++)
        {
            float a0 = Mathf.Lerp(fromDeg, toDeg, i / (float)segments) * Mathf.Deg2Rad;
            float a1 = Mathf.Lerp(fromDeg, toDeg, (i + 1) / (float)segments) * Mathf.Deg2Rad;
            Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
            Vector2 d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
            Quad(vh, center + d0 * inner, center + d0 * outer, center + d1 * outer, center + d1 * inner, col);
        }
    }

    static void Ellipse(VertexHelper vh, Vector2 center, float rx, float ry, float thickness, Color32 col)
    {
        const int segments = 32;
        for (int i = 0; i < segments; i++)
        {
            float a0 = i / (float)segments * Mathf.PI * 2f;
            float a1 = (i + 1) / (float)segments * Mathf.PI * 2f;
            Seg(vh, center + new Vector2(Mathf.Cos(a0) * rx, Mathf.Sin(a0) * ry),
                center + new Vector2(Mathf.Cos(a1) * rx, Mathf.Sin(a1) * ry), thickness, col);
        }
    }
}
