using UnityEngine;
using UnityEngine.UI;

// 属性ごとに完全に異なる演出を描くULT専用シネマティックマット＆モーションブラー・レーザー斬撃オーバーレイ
// 炎：従来の紅蓮シネマティック / 氷：霧＆氷結晶 / 雷：ラジアルモーションブラー＆紫レーザー斬撃網 / 風：エメラルド風流＆舞う光葉
[RequireComponent(typeof(CanvasRenderer))]
public sealed class UltimateCutIn : MaskableGraphic
{
    Element elementKind = Element.Fire;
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

    public void DrawFrame(Element kind, Color tint, float phase)
    {
        elementKind = kind;
        element = tint;
        progress = Mathf.Clamp01(phase);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        if (r.width <= 1f || r.height <= 1f) return;

        switch (elementKind)
        {
            case Element.Ice: DrawIceCutIn(mesh, r); break;
            case Element.Lightning: DrawLightningMotionBlurCutIn(mesh, r); break;
            case Element.Wind: DrawWindDomainCutIn(mesh, r); break;
            default: DrawFireCutIn(mesh, r); break;
        }
    }

    // 炎（そのまま維持）
    void DrawFireCutIn(VertexHelper mesh, Rect r)
    {
        float w = r.width, h = r.height;
        Color shadow = new Color(.02f, .025f, .055f, .36f);
        Color night = new Color(.015f, .02f, .04f, .94f);
        Strip(mesh, r, 0, h * .065f, night, night);
        Strip(mesh, r, h * .935f, h, night, night);
        Strip(mesh, r, h * .065f, h * .37f, shadow, Color.clear);
        Strip(mesh, r, h * .63f, h * .935f, Color.clear, shadow);

        Color glint = Color.Lerp(element, Color.white, .45f);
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
            Vector2 start = new Vector2(x, h * .065f), end = start + new Vector2(.42f * w, .87f * h);
            Vector2 width = Vector2.right * (.006f + .025f * t) * w;
            Quad(mesh, r, start - width, end - width, end + width, start + width, Color.clear, Color.clear, glint, glint);
        }
    }

    // 氷：冷気霧グラデーション＋氷結晶スパーク＋発射時の白青放射バースト（動画2準拠）
    void DrawIceCutIn(VertexHelper mesh, Rect r)
    {
        float w = r.width, h = r.height;
        Color deepFrost = new Color(.03f, .08f, .16f, .92f);
        Color mist = new Color(.62f, .90f, 1f, .34f);
        Color iceBright = new Color(.78f, .96f, 1f, 1f);

        Strip(mesh, r, 0, h * .06f, deepFrost, deepFrost);
        Strip(mesh, r, h * .94f, h, deepFrost, deepFrost);
        // 画面下部から湧き上がる冷気の霧帯
        Strip(mesh, r, h * .06f, h * .42f, mist, Color.clear);
        Strip(mesh, r, h * .72f, h * .94f, Color.clear, new Color(.14f, .32f, .54f, .42f));

        // 漂う氷晶ダイヤモンド＆霧の筋
        for (int i = 0; i < 28; i++)
        {
            float t = Mathf.Repeat(i * .473f + progress * 1.1f, 1f);
            float x = Mathf.Lerp(w * 1.05f, -w * .05f, t);
            float y = (Mathf.Repeat(i * .719f, .76f) + .12f) * h;
            float sz = (6f + (i % 4) * 4.5f) * Mathf.Sin(t * Mathf.PI);
            Color c = iceBright;
            c.a = .72f * Mathf.Sin(t * Mathf.PI);
            Diamond(mesh, r, new Vector2(x, y), sz * 1.6f, sz * .55f, c);
        }

        // 霧弾発射直前〜瞬間の放射状フロスト集中線
        if (progress > .55f)
        {
            float p = Mathf.InverseLerp(.55f, 1f, progress);
            Vector2 center = new Vector2(w * .52f, h * .50f);
            for (int i = 0; i < 24; i++)
            {
                float ang = (i / 24f) * Mathf.PI * 2f + progress * .4f;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 perp = new Vector2(-dir.y, dir.x);
                float inner = Mathf.Lerp(w * .38f, w * .12f, p);
                float outer = w * .72f;
                Color c = iceBright; c.a = (.25f + p * .55f) * (i % 2 == 0 ? 1f : .55f);
                Quad(mesh, r,
                    center + dir * inner,
                    center + dir * outer + perp * (8f + p * 18f),
                    center + dir * outer - perp * (8f + p * 18f),
                    center + dir * inner,
                    Color.clear, c, c, Color.clear);
            }
        }
    }

    // 雷：画面全体のラジアルモーションブラー＋紫レーザー斬撃網＋暗紫ナイトマット（動画1準拠）
    void DrawLightningMotionBlurCutIn(VertexHelper mesh, Rect r)
    {
        float w = r.width, h = r.height;
        Color violetNight = new Color(.06f, .02f, .12f, .88f);
        Color violetDark = new Color(.09f, .03f, .18f, .44f);
        Color electro = new Color(.78f, .38f, 1f, 1f);
        Color electroHot = new Color(.95f, .82f, 1f, 1f);

        Strip(mesh, r, 0, h * .055f, violetNight, violetNight);
        Strip(mesh, r, h * .945f, h, violetNight, violetNight);
        Strip(mesh, r, h * .055f, h * .34f, violetDark, Color.clear);
        Strip(mesh, r, h * .66f, h * .945f, Color.clear, violetDark);

        // 1) ラジアル・モーションブラー（画面外周から中心へ向かう高速44本の紫白ブラー筋）
        Vector2 center = new Vector2(w * .5f, h * .5f);
        float blurPower = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI);
        for (int i = 0; i < 44; i++)
        {
            float ang = (i / 44f) * Mathf.PI * 2f + Mathf.Floor(progress * 12f) * .17f;
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float inner = w * (.18f + (i % 3) * .07f);
            float outer = w * .76f;
            float spread = (10f + (i % 4) * 8f) * (.55f + blurPower * .75f);
            Color streak = (i % 3 == 0) ? electroHot : electro;
            streak.a = (.16f + blurPower * .34f) * (i % 2 == 0 ? 1f : .55f);
            Quad(mesh, r,
                center + dir * inner,
                center + dir * outer + perp * spread,
                center + dir * outer - perp * spread,
                center + dir * inner,
                Color.clear, streak, streak, Color.clear);
        }

        // 2) 瞬間移動連撃に合わせて画面を縦横に引き裂く紫白レーザー斬撃（動画1上段）
        if (progress >= .20f)
        {
            float[,] slashes =
            {
                { .22f, -.05f, .25f, 1.05f, .78f },
                { .34f, 1.05f, .18f, -.05f, .84f },
                { .46f, .12f,  .98f, .74f,  .02f },
                { .58f, -.04f, .68f, 1.04f, .32f },
                { .70f, .88f,  .96f, .24f,  .04f },
                { .82f, -.05f, .48f, 1.05f, .52f }
            };
            for (int s = 0; s < slashes.GetLength(0); s++)
            {
                float startP = slashes[s, 0];
                float age = (progress - startP) / .24f;
                if (age < 0f || age > 1f) continue;

                float intensity = Mathf.Sin(age * Mathf.PI);
                Vector2 a = new Vector2(slashes[s, 1] * w, slashes[s, 2] * h);
                Vector2 b = new Vector2(slashes[s, 3] * w, slashes[s, 4] * h);
                Vector2 dir = (b - a).normalized;
                Vector2 n = new Vector2(-dir.y, dir.x);
                float outerHalf = (18f + intensity * 26f);
                float coreHalf = (4f + intensity * 8f);

                Color glow = electro; glow.a = intensity * .78f;
                Color core = Color.white; core.a = intensity * .98f;
                Quad(mesh, r, a - n * outerHalf, b - n * outerHalf, b + n * outerHalf, a + n * outerHalf, Color.clear, glow, glow, Color.clear);
                Quad(mesh, r, a - n * coreHalf, b - n * coreHalf, b + n * coreHalf, a + n * coreHalf, core, core, core, core);
            }
        }
    }

    // 風：エメラルド風流リボン＋舞い上がる翡翠＆黄金の光葉（動画3準拠）
    void DrawWindDomainCutIn(VertexHelper mesh, Rect r)
    {
        float w = r.width, h = r.height;
        Color windDeep = new Color(.02f, .09f, .08f, .86f);
        Color emeraldMist = new Color(.22f, .86f, .64f, .28f);
        Color emeraldBright = new Color(.56f, 1f, .82f, 1f);
        Color autumnGold = new Color(1f, .82f, .36f, 1f);

        Strip(mesh, r, 0, h * .055f, windDeep, windDeep);
        Strip(mesh, r, h * .945f, h, windDeep, windDeep);
        Strip(mesh, r, h * .055f, h * .34f, emeraldMist, Color.clear);
        Strip(mesh, r, h * .66f, h * .945f, Color.clear, emeraldMist);

        // 画面を横切る流麗なエメラルド風の筋
        for (int i = 0; i < 16; i++)
        {
            float t = Mathf.Repeat(i * .37f + progress * 1.45f, 1f);
            float x = Mathf.Lerp(-w * .2f, w * 1.2f, t);
            float y = (.14f + (i / 16f) * .72f + Mathf.Sin(t * Mathf.PI * 2f + i) * .04f) * h;
            float len = w * (.14f + (i % 3) * .06f);
            float thick = 3f + (i % 3) * 2.5f;
            Color c = emeraldBright; c.a = .55f * Mathf.Sin(t * Mathf.PI);
            Quad(mesh, r, new Vector2(x - len, y - thick), new Vector2(x, y - thick * .4f),
                new Vector2(x, y + thick * .4f), new Vector2(x - len, y + thick), Color.clear, c, c, Color.clear);
        }

        // 舞い散る黄金・翡翠の葉（ダイヤ光片）
        for (int i = 0; i < 20; i++)
        {
            float t = Mathf.Repeat(i * .618f + progress * .9f, 1f);
            float x = Mathf.Lerp(w * 1.05f, -w * .05f, t);
            float y = (.12f + Mathf.Repeat(i * .41f, .76f) + Mathf.Sin(t * 6.28f + i) * .05f) * h;
            Color leaf = (i % 3 == 0) ? autumnGold : emeraldBright;
            leaf.a = .82f * Mathf.Sin(t * Mathf.PI);
            Diamond(mesh, r, new Vector2(x, y), 14f, 6f, leaf);
        }
    }

    static void Strip(VertexHelper mesh, Rect r, float low, float high, Color bottom, Color top)
    {
        float w = r.width;
        Quad(mesh, r, new Vector2(0, low), new Vector2(0, high), new Vector2(w, high), new Vector2(w, low),
            bottom, top, top, bottom);
    }

    static void Diamond(VertexHelper mesh, Rect r, Vector2 center, float rx, float ry, Color col)
    {
        Quad(mesh, r,
            center + new Vector2(-rx, 0f), center + new Vector2(0f, ry),
            center + new Vector2(rx, 0f), center + new Vector2(0f, -ry),
            col, col, col, col);
    }

    static void Quad(VertexHelper mesh, Rect rect, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
        Color ca, Color cb, Color cc, Color cd)
    {
        int i = mesh.currentVertCount;
        mesh.AddVert(rect.min + a, ca, Vector2.zero);
        mesh.AddVert(rect.min + b, cb, Vector2.zero);
        mesh.AddVert(rect.min + c, cc, Vector2.zero);
        mesh.AddVert(rect.min + d, cd, Vector2.zero);
        mesh.AddTriangle(i, i + 1, i + 2);
        mesh.AddTriangle(i, i + 2, i + 3);
    }
}
