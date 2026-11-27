using UnityEngine;
using UnityEngine.UI;

// 4属性ごとの固有シンボル・紋章フレーム・矢印などを解像度非依存で描画するuGUIグラフィック
[RequireComponent(typeof(CanvasRenderer))]
public sealed class ElementCrestGraphic : MaskableGraphic
{
    public enum ShapeKind
    {
        Fire,
        Ice,
        Lightning,
        Wind,
        ChamferBox,
        ChamferOutline,
        MedallionSeal,
        ArrowRight,
        HorizontalGradientLeft,
        HorizontalGradientRight,
        DiamondPip,
        SwordSlashIcon,
        DodgeDashIcon,
        CoinEmblem
    }

    public ShapeKind shape = ShapeKind.Fire;
    [Range(1f, 28f)] public float cut = 12f;
    [Range(1f, 10f)] public float stroke = 2f;

    public static ShapeKind FromElement(Element element)
    {
        switch (element)
        {
            case Element.Fire: return ShapeKind.Fire;
            case Element.Ice: return ShapeKind.Ice;
            case Element.Lightning: return ShapeKind.Lightning;
            default: return ShapeKind.Wind;
        }
    }

    public void SetElement(Element element, Color tint)
    {
        shape = FromElement(element);
        color = tint;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (r.width <= 1f || r.height <= 1f) return;

        switch (shape)
        {
            case ShapeKind.Fire: DrawFire(vh, r); break;
            case ShapeKind.Ice: DrawIce(vh, r); break;
            case ShapeKind.Lightning: DrawLightning(vh, r); break;
            case ShapeKind.Wind: DrawWind(vh, r); break;
            case ShapeKind.ChamferBox: DrawChamferBox(vh, r, color); break;
            case ShapeKind.ChamferOutline: DrawChamferOutline(vh, r, color); break;
            case ShapeKind.MedallionSeal: DrawMedallionSeal(vh, r, color); break;
            case ShapeKind.ArrowRight: DrawArrowRight(vh, r, color); break;
            case ShapeKind.HorizontalGradientLeft: DrawGradient(vh, r, color, new Color(color.r, color.g, color.b, 0f)); break;
            case ShapeKind.HorizontalGradientRight: DrawGradient(vh, r, new Color(color.r, color.g, color.b, 0f), color); break;
            case ShapeKind.DiamondPip: DrawDiamond(vh, r.center, new Vector2(r.width * .48f, r.height * .48f), color); break;
            case ShapeKind.SwordSlashIcon: DrawSwordSlash(vh, r); break;
            case ShapeKind.DodgeDashIcon: DrawDodgeDash(vh, r); break;
            case ShapeKind.CoinEmblem: DrawCoinEmblem(vh, r); break;
        }
    }

    static Vector2 P(Rect r, float nx, float ny) => r.center + new Vector2(nx * r.width * .5f, ny * r.height * .5f);

    static void AddTri(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color32 col)
    {
        int i = vh.currentVertCount;
        vh.AddVert(a, col, Vector2.zero);
        vh.AddVert(b, col, Vector2.zero);
        vh.AddVert(c, col, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
    }

    static void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col)
    {
        int i = vh.currentVertCount;
        vh.AddVert(a, col, Vector2.zero);
        vh.AddVert(b, col, Vector2.zero);
        vh.AddVert(c, col, Vector2.zero);
        vh.AddVert(d, col, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    static void AddSegment(VertexHelper vh, Vector2 a, Vector2 b, float width, Color32 col)
    {
        Vector2 dir = b - a;
        float len = dir.magnitude;
        if (len < .001f) return;
        Vector2 n = new Vector2(-dir.y, dir.x) / len * (width * .5f);
        AddQuad(vh, a - n, a + n, b + n, b - n, col);
    }

    static void DrawDiamond(VertexHelper vh, Vector2 center, Vector2 halfSize, Color32 col)
    {
        AddQuad(vh,
            center + new Vector2(0f, halfSize.y),
            center + new Vector2(halfSize.x, 0f),
            center + new Vector2(0f, -halfSize.y),
            center + new Vector2(-halfSize.x, 0f), col);
    }

    // 炎：三つ又に立ち昇る紅蓮の焔と中心の火核ダイヤ
    void DrawFire(VertexHelper vh, Rect r)
    {
        Color32 main = color;
        Color coreCol = Color.Lerp(color, Color.white, .48f);
        coreCol.a = color.a;
        Color32 core = coreCol;

        Vector2 baseCenter = P(r, 0f, -.86f);
        // 中央の主炎
        AddQuad(vh, baseCenter, P(r, -.34f, -.18f), P(r, .04f, .94f), P(r, .30f, -.10f), main);
        // 左の副炎翼
        AddTri(vh, P(r, -.16f, -.72f), P(r, -.72f, -.04f), P(r, -.44f, .54f), main);
        AddTri(vh, P(r, -.16f, -.72f), P(r, -.44f, .54f), P(r, -.18f, .06f), main);
        // 右の副炎翼
        AddTri(vh, P(r, .14f, -.70f), P(r, .20f, .02f), P(r, .54f, .44f), main);
        AddTri(vh, P(r, .14f, -.70f), P(r, .54f, .44f), P(r, .70f, -.14f), main);
        // 内側の明るい火核
        DrawDiamond(vh, P(r, 0f, -.22f), new Vector2(r.width * .13f, r.height * .22f), core);
    }

    // 氷：六花の氷晶スターと結晶枝
    void DrawIce(VertexHelper vh, Rect r)
    {
        Color32 main = color;
        Color coreCol = Color.Lerp(color, Color.white, .52f);
        coreCol.a = color.a;
        Color32 core = coreCol;

        float radius = Mathf.Min(r.width, r.height) * .46f;
        for (int i = 0; i < 6; i++)
        {
            float rad = (90f + i * 60f) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float len = (i % 2 == 0) ? radius : radius * .86f;
            float w = radius * .17f;

            // 結晶の槍先
            AddQuad(vh, r.center, r.center + dir * (len * .55f) + perp * w, r.center + dir * len, r.center + dir * (len * .55f) - perp * w, main);
            // 結晶の枝ヒゲ
            Vector2 branchBase = r.center + dir * (len * .52f);
            Vector2 b1 = Quaternion.Euler(0f, 0f, 38f) * dir;
            Vector2 b2 = Quaternion.Euler(0f, 0f, -38f) * dir;
            AddSegment(vh, branchBase, branchBase + b1 * (radius * .26f), Mathf.Max(1.6f, radius * .085f), main);
            AddSegment(vh, branchBase, branchBase + b2 * (radius * .26f), Mathf.Max(1.6f, radius * .085f), main);
        }
        DrawDiamond(vh, r.center, new Vector2(radius * .26f, radius * .26f), core);
    }

    // 雷：八角スパーク環を貫く鋭い稲妻の刃
    void DrawLightning(VertexHelper vh, Rect r)
    {
        Color32 main = color;
        Color ringCol = new Color(color.r, color.g, color.b, color.a * .42f);
        Color coreCol = Color.Lerp(color, Color.white, .55f);
        coreCol.a = color.a;

        // 外周の細い八角スパークリング
        float rad = Mathf.Min(r.width, r.height) * .40f;
        float ringW = Mathf.Max(1.5f, rad * .08f);
        for (int i = 0; i < 8; i++)
        {
            float a0 = (22.5f + i * 45f) * Mathf.Deg2Rad;
            float a1 = (22.5f + (i + 1) * 45f) * Mathf.Deg2Rad;
            AddSegment(vh,
                r.center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * rad,
                r.center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * rad,
                ringW, ringCol);
        }

        // 稲妻本体（上段＋下段の鋭角ジグザグ）
        AddTri(vh, P(r, .26f, .94f), P(r, -.52f, .04f), P(r, .04f, .04f), main);
        AddTri(vh, P(r, .26f, .94f), P(r, .04f, .04f), P(r, .20f, .28f), coreCol);
        AddTri(vh, P(r, -.06f, .16f), P(r, .50f, .16f), P(r, -.28f, -.94f), main);
        AddTri(vh, P(r, -.06f, .16f), P(r, .16f, .16f), P(r, -.28f, -.94f), coreCol);
    }

    // 風：双弧の疾風クレセントと中心の風眼
    void DrawWind(VertexHelper vh, Rect r)
    {
        Color32 main = color;
        Color coreCol = Color.Lerp(color, Color.white, .45f);
        coreCol.a = color.a;

        float radius = Mathf.Min(r.width, r.height) * .42f;
        DrawCrescentArc(vh, r.center + new Vector2(0f, radius * .06f), radius, 25f, 195f, radius * .28f, main);
        DrawCrescentArc(vh, r.center - new Vector2(0f, radius * .06f), radius, 205f, 375f, radius * .28f, main);
        // 内側の補助風刃
        DrawCrescentArc(vh, r.center, radius * .60f, 65f, 215f, radius * .15f, coreCol);
        DrawCrescentArc(vh, r.center, radius * .60f, 245f, 395f, radius * .15f, coreCol);
        DrawDiamond(vh, r.center, new Vector2(radius * .20f, radius * .20f), coreCol);
    }

    static void DrawCrescentArc(VertexHelper vh, Vector2 center, float radius, float startDeg, float endDeg, float maxThick, Color32 col)
    {
        const int steps = 12;
        for (int i = 0; i < steps; i++)
        {
            float t0 = (float)i / steps;
            float t1 = (float)(i + 1) / steps;
            float w0 = Mathf.Sin(t0 * Mathf.PI) * maxThick;
            float w1 = Mathf.Sin(t1 * Mathf.PI) * maxThick;
            float a0 = Mathf.Lerp(startDeg, endDeg, t0) * Mathf.Deg2Rad;
            float a1 = Mathf.Lerp(startDeg, endDeg, t1) * Mathf.Deg2Rad;
            Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
            Vector2 d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
            AddQuad(vh,
                center + d0 * (radius - w0 * .5f),
                center + d0 * (radius + w0 * .5f),
                center + d1 * (radius + w1 * .5f),
                center + d1 * (radius - w1 * .5f), col);
        }
    }

    void DrawChamferBox(VertexHelper vh, Rect r, Color32 col)
    {
        float c = Mathf.Min(cut, Mathf.Min(r.width, r.height) * .45f);
        Vector2[] pts = GetOctagon(r, c);
        int centerIdx = vh.currentVertCount;
        vh.AddVert(r.center, col, Vector2.zero);
        for (int i = 0; i < pts.Length; i++) vh.AddVert(pts[i], col, Vector2.zero);
        for (int i = 0; i < pts.Length; i++)
            vh.AddTriangle(centerIdx, centerIdx + 1 + i, centerIdx + 1 + (i + 1) % pts.Length);
    }

    void DrawChamferOutline(VertexHelper vh, Rect r, Color32 col)
    {
        float c = Mathf.Min(cut, Mathf.Min(r.width, r.height) * .45f);
        Vector2[] outer = GetOctagon(r, c);
        Rect innerRect = new Rect(r.x + stroke, r.y + stroke, Mathf.Max(1f, r.width - stroke * 2f), Mathf.Max(1f, r.height - stroke * 2f));
        float ic = Mathf.Max(1f, c - stroke * .7f);
        Vector2[] inner = GetOctagon(innerRect, ic);
        for (int i = 0; i < 8; i++)
        {
            int next = (i + 1) % 8;
            AddQuad(vh, inner[i], outer[i], outer[next], inner[next], col);
        }
    }

    static Vector2[] GetOctagon(Rect r, float c)
    {
        return new[]
        {
            new Vector2(r.xMin + c, r.yMax),
            new Vector2(r.xMax - c, r.yMax),
            new Vector2(r.xMax, r.yMax - c),
            new Vector2(r.xMax, r.yMin + c),
            new Vector2(r.xMax - c, r.yMin),
            new Vector2(r.xMin + c, r.yMin),
            new Vector2(r.xMin, r.yMin + c),
            new Vector2(r.xMin, r.yMax - c)
        };
    }

    // タイトル・出撃ボタン用の太陽紋章シール（二重八芒星＋四方ダイヤ）
    void DrawMedallionSeal(VertexHelper vh, Rect r, Color32 col)
    {
        float rad = Mathf.Min(r.width, r.height) * .46f;
        float w = Mathf.Max(1.5f, stroke);
        Color faint = new Color(color.r, color.g, color.b, color.a * .55f);

        // 回転させた二つの正方形（八芒星）
        for (int rot = 0; rot < 2; rot++)
        {
            float baseDeg = rot * 45f;
            float rUse = rot == 0 ? rad : rad * .86f;
            Color32 ringCol = rot == 0 ? col : (Color32)faint;
            for (int i = 0; i < 4; i++)
            {
                float a0 = (baseDeg + i * 90f) * Mathf.Deg2Rad;
                float a1 = (baseDeg + (i + 1) * 90f) * Mathf.Deg2Rad;
                AddSegment(vh,
                    r.center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * rUse,
                    r.center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * rUse,
                    w, ringCol);
            }
        }
        // 四方の槍先ダイヤと中心の太陽核で視認性の高い紋章にする
        DrawDiamond(vh, r.center, new Vector2(rad * .34f, rad * .34f), col);
        for (int i = 0; i < 4; i++)
        {
            float a = (i * 90f) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 perp = new Vector2(-dir.y, dir.x);
            AddQuad(vh,
                r.center + dir * (rad * .52f),
                r.center + dir * (rad * .82f) + perp * (rad * .13f),
                r.center + dir * (rad * 1.08f),
                r.center + dir * (rad * .82f) - perp * (rad * .13f), col);
        }
    }

    static void DrawArrowRight(VertexHelper vh, Rect r, Color32 col)
    {
        float shaftH = r.height * .20f;
        AddQuad(vh,
            new Vector2(r.xMin, r.center.y - shaftH * .5f),
            new Vector2(r.xMin, r.center.y + shaftH * .5f),
            new Vector2(r.center.x + r.width * .08f, r.center.y + shaftH * .5f),
            new Vector2(r.center.x + r.width * .08f, r.center.y - shaftH * .5f), col);
        AddTri(vh,
            new Vector2(r.center.x - r.width * .02f, r.center.y + r.height * .40f),
            new Vector2(r.xMax, r.center.y),
            new Vector2(r.center.x - r.width * .02f, r.center.y - r.height * .40f), col);
    }

    static void DrawGradient(VertexHelper vh, Rect r, Color32 left, Color32 right)
    {
        int i = vh.currentVertCount;
        vh.AddVert(new Vector2(r.xMin, r.yMin), left, Vector2.zero);
        vh.AddVert(new Vector2(r.xMin, r.yMax), left, Vector2.zero);
        vh.AddVert(new Vector2(r.xMax, r.yMax), right, Vector2.zero);
        vh.AddVert(new Vector2(r.xMax, r.yMin), right, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    // 通常攻撃ボタン用：斜めの魔剣＋斬撃弧アイコン
    void DrawSwordSlash(VertexHelper vh, Rect r)
    {
        Color32 main = color;
        Color arcCol = new Color(color.r, color.g, color.b, color.a * .55f);
        float rad = Mathf.Min(r.width, r.height) * .42f;
        DrawCrescentArc(vh, r.center, rad, -25f, 135f, rad * .18f, arcCol);

        // 刀身（左下から右上へ貫く鋭い菱形ブレード）
        AddQuad(vh, P(r, -.30f, -.30f), P(r, -.06f, .06f), P(r, .72f, .72f), P(r, .06f, -.06f), main);
        // 鍔（クロスガード）
        AddSegment(vh, P(r, -.50f, -.04f), P(r, -.04f, -.50f), Mathf.Max(3f, r.width * .09f), main);
        // 柄（グリップ）
        AddSegment(vh, P(r, -.32f, -.32f), P(r, -.64f, -.64f), Mathf.Max(3.2f, r.width * .10f), main);
    }

    // 回避ボタン用：疾風ステップの二重シェブロンアイコン
    void DrawDodgeDash(VertexHelper vh, Rect r)
    {
        Color32 front = color;
        Color backCol = new Color(color.r, color.g, color.b, color.a * .55f);
        float w = Mathf.Max(3f, r.width * .11f);
        // 前方シェブロン
        AddSegment(vh, P(r, -.02f, .52f), P(r, .54f, 0f), w, front);
        AddSegment(vh, P(r, .54f, 0f), P(r, -.02f, -.52f), w, front);
        // 後方残像シェブロン
        AddSegment(vh, P(r, -.56f, .44f), P(r, -.08f, 0f), w * .85f, backCol);
        AddSegment(vh, P(r, -.08f, 0f), P(r, -.56f, -.44f), w * .85f, backCol);
    }

    // コインカウンター用：八角の黄金硬貨＋中央星紋エンブレム
    void DrawCoinEmblem(VertexHelper vh, Rect r)
    {
        Color32 outer = color;
        Color innerCol = Color.Lerp(color, new Color(.38f, .24f, .04f, 1f), .45f);
        innerCol.a = color.a;
        Color starCol = Color.Lerp(color, Color.white, .55f);
        starCol.a = color.a;

        float rad = Mathf.Min(r.width, r.height) * .46f;
        const int sides = 16;
        int c0 = vh.currentVertCount;
        vh.AddVert(r.center, outer, Vector2.zero);
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            vh.AddVert(r.center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad, outer, Vector2.zero);
        }
        for (int i = 0; i < sides; i++)
            vh.AddTriangle(c0, c0 + 1 + i, c0 + 1 + (i + 1) % sides);

        // 内側リング凹み
        int c1 = vh.currentVertCount;
        vh.AddVert(r.center, innerCol, Vector2.zero);
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            vh.AddVert(r.center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * .74f), innerCol, Vector2.zero);
        }
        for (int i = 0; i < sides; i++)
            vh.AddTriangle(c1, c1 + 1 + i, c1 + 1 + (i + 1) % sides);

        // 中央の四芒星ダイヤ
        DrawDiamond(vh, r.center, new Vector2(rad * .42f, rad * .42f), starCol);
    }
}
