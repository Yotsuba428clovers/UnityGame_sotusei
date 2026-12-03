using UnityEngine;
using UnityEngine.UI;

// 参考画像①（Overwatch風スラントHUD）と②（最新RPG斜め大型バナー＆ブラックドック）を
// どの解像度でもシャープに描画するためのベクター品質 UGUI グラフィック群

// 1. 斜めスラント四辺形（平行四辺形 / 左辺のみ斜めカット / 右辺のみ斜めカット / 水平グラデーション対応）
[RequireComponent(typeof(CanvasRenderer))]
public sealed class SlantedPanelGraphic : MaskableGraphic
{
    public float leftSkew = 18f;   // 正: 上辺が左へ寄り、下辺が右へ寄る（\ 形状） / 負: 右上がり（/ 形状）
    public float rightSkew = 18f;
    public Color rightColor = Color.white;
    public bool useHorizontalGradient;
    public bool outlineOnly;
    public float stroke = 2f;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (r.width <= 1f || r.height <= 1f) return;

        // 4隅の頂点（左下・左上・右上・右下）
        float lTop = r.xMin + Mathf.Max(0f, -leftSkew);
        float lBot = r.xMin + Mathf.Max(0f, leftSkew);
        float rTop = r.xMax - Mathf.Max(0f, rightSkew);
        float rBot = r.xMax - Mathf.Max(0f, -rightSkew);

        Vector2 bl = new Vector2(lBot, r.yMin);
        Vector2 tl = new Vector2(lTop, r.yMax);
        Vector2 tr = new Vector2(rTop, r.yMax);
        Vector2 br = new Vector2(rBot, r.yMin);

        Color cLeft = color;
        Color cRight = useHorizontalGradient ? new Color(rightColor.r, rightColor.g, rightColor.b, rightColor.a * color.a) : color;

        if (!outlineOnly)
        {
            AddQuad(vh, bl, tl, tr, br, cLeft, cLeft, cRight, cRight);
        }
        else
        {
            float s = Mathf.Max(1f, stroke);
            AddSegment(vh, bl, tl, s, cLeft, cLeft);
            AddSegment(vh, tl, tr, s, cLeft, cRight);
            AddSegment(vh, tr, br, s, cRight, cRight);
            AddSegment(vh, br, bl, s, cRight, cLeft);
        }
    }

    static void AddQuad(VertexHelper vh, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Color c0, Color c1, Color c2, Color c3)
    {
        int i = vh.currentVertCount;
        vh.AddVert(p0, c0, Vector2.zero);
        vh.AddVert(p1, c1, Vector2.up);
        vh.AddVert(p2, c2, Vector2.one);
        vh.AddVert(p3, c3, Vector2.right);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    static void AddSegment(VertexHelper vh, Vector2 a, Vector2 b, float width, Color ca, Color cb)
    {
        Vector2 dir = (b - a).normalized;
        Vector2 n = new Vector2(-dir.y, dir.x) * (width * .5f);
        AddQuad(vh, a - n, a + n, b + n, b - n, ca, ca, cb, cb);
    }
}

// 2. Overwatch 風・斜めカット セグメント分割 HP バー（10ブロック分割＋ダメージ遅延トレイル内蔵）
[RequireComponent(typeof(CanvasRenderer))]
public sealed class SegmentedHpBarGraphic : MaskableGraphic
{
    [Range(1, 20)] public int segments = 10;
    public float gap = 4.5f;
    public float slant = 7.5f;
    [Range(0f, 1f)] public float fill = 1f;
    [Range(0f, 1f)] public float trail = 1f;

    public Color emptyColor = new Color(.14f, .18f, .24f, .55f);
    public Color fillColor = new Color(.97f, .98f, 1f, .98f);
    public Color trailColor = new Color(1f, .52f, .18f, .92f);

    public void SetValues(float currentFill, float currentTrail, Color activeFillColor)
    {
        fill = Mathf.Clamp01(currentFill);
        trail = Mathf.Clamp01(Mathf.Max(currentFill, currentTrail));
        fillColor = activeFillColor;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (r.width <= 4f || r.height <= 2f || segments < 1) return;

        float usableW = r.width - slant;
        float segW = (usableW - gap * (segments - 1)) / segments;
        if (segW <= 1f) return;

        for (int s = 0; s < segments; s++)
        {
            float segStart = s / (float)segments;
            float segEnd = (s + 1) / (float)segments;
            float x0 = r.xMin + s * (segW + gap);
            float x1 = x0 + segW;

            // 背景空きスロット
            AddSlantedRect(vh, x0, x1, r.yMin, r.yMax, slant, emptyColor);

            // ダメージ遅延トレイル
            float trailAmt = Mathf.InverseLerp(segStart, segEnd, trail);
            if (trailAmt > 0.005f)
            {
                float tx1 = Mathf.Lerp(x0, x1, trailAmt);
                AddSlantedRect(vh, x0, tx1, r.yMin, r.yMax, slant, trailColor);
            }

            // 現在HP塗り
            float fillAmt = Mathf.InverseLerp(segStart, segEnd, fill);
            if (fillAmt > 0.005f)
            {
                float fx1 = Mathf.Lerp(x0, x1, fillAmt);
                AddSlantedRect(vh, x0, fx1, r.yMin, r.yMax, slant, fillColor);
            }
        }
    }

    static void AddSlantedRect(VertexHelper vh, float x0, float x1, float yMin, float yMax, float skew, Color c)
    {
        int i = vh.currentVertCount;
        vh.AddVert(new Vector2(x0, yMin), c, Vector2.zero);
        vh.AddVert(new Vector2(x0 + skew, yMax), c, Vector2.up);
        vh.AddVert(new Vector2(x1 + skew, yMax), c, Vector2.one);
        vh.AddVert(new Vector2(x1, yMin), c, Vector2.right);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }
}

// 3. Overwatch 風・刻み目目盛り付き円形 ULT メーター（外周ティック＋チャージ弧）
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RadialTickRingGraphic : MaskableGraphic
{
    public int tickCount = 36;
    [Range(0f, 1f)] public float fill = 1f;
    [Range(.05f, .45f)] public float tickLengthRatio = .16f;
    public float tickWidth = 2.6f;
    public Color inactiveColor = new Color(1f, 1f, 1f, .18f);

    public void SetFill(float amount, Color activeCol)
    {
        fill = Mathf.Clamp01(amount);
        color = activeCol;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        float outerR = Mathf.Min(r.width, r.height) * .5f;
        if (outerR <= 2f || tickCount < 4) return;
        float innerR = outerR * (1f - tickLengthRatio);
        Vector2 c = r.center;

        for (int i = 0; i < tickCount; i++)
        {
            float frac = i / (float)tickCount;
            // 上端(90°)から時計回りに進む
            float ang = (90f - frac * 360f) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            Vector2 perp = new Vector2(-dir.y, dir.x) * (tickWidth * .5f);
            bool lit = frac < fill;
            Color tc = lit ? color : inactiveColor;
            float rIn = (i % 9 == 0) ? innerR * .90f : innerR; // 4方位の主目盛りを少し長く

            Vector2 p0 = c + dir * rIn - perp;
            Vector2 p1 = c + dir * outerR - perp;
            Vector2 p2 = c + dir * outerR + perp;
            Vector2 p3 = c + dir * rIn + perp;

            int idx = vh.currentVertCount;
            vh.AddVert(p0, tc, Vector2.zero);
            vh.AddVert(p1, tc, Vector2.up);
            vh.AddVert(p2, tc, Vector2.one);
            vh.AddVert(p3, tc, Vector2.right);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }
    }
}
