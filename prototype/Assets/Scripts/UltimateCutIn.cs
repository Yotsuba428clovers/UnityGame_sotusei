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

    // Echo the split orange/gold curls of ElementInk.Sunburst. The gesture
    // starts at the guard, rolls up the left edge and answers on the right.
    void DrawFireCutIn(VertexHelper mesh, Rect r)
    {
        float clear = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.87f, .985f, progress));
        if (clear <= 0f) return;
        float bar = r.height * .052f * clear;
        Color night = new Color(.015f, .02f, .04f, .94f * clear);
        Strip(mesh, r, 0f, bar, night, night);
        Strip(mesh, r, r.height - bar, r.height, night, night);
        Strip(mesh, r, bar, r.height * .30f, new Color(.045f, .018f, .04f, .32f * clear), Color.clear);

        FireWake(mesh, r, false, clear);
        FireWake(mesh, r, true, clear);
    }

    void FireWake(VertexHelper mesh, Rect r, bool right, float clear)
    {
        // Unequal arcs, not a ring. Keep even the sparks out of the portrait.
        Vector2 a = right ? new Vector2(.805f, .78f) : new Vector2(.285f, .17f);
        Vector2 b = right ? new Vector2(1.08f, .69f) : new Vector2(-.06f, .36f);
        Vector2 c = right ? new Vector2(.95f, .31f) : new Vector2(.04f, .71f);
        Vector2 d = right ? new Vector2(.735f, .16f) : new Vector2(.265f, .93f);
        float u = Mathf.Min(r.width, r.height * 1.78f);
        float age = Mathf.InverseLerp(right ? .645f : .485f, right ? .985f : .967f, progress);
        float strike = Mathf.SmoothStep(0f, 1f, age / .36f);
        Color sun = new Color(1f, .89f, .53f);
        Color fire = Color.Lerp(element, new Color(1f, .245f, .007f), .75f);

        Vector2 Curve(float t)
        {
            float s = 1f - t;
            return Vector2.Scale(r.size, a * (s * s * s) + b * (3f * t * s * s)
                + c * (3f * t * t * s) + d * (t * t * t));
        }

        // A few coals run ahead of the sweep. No random reseeding on held frames.
        for (int i = 0; i < 10; ++i)
        {
            float t = Mathf.Repeat(i * .618f + progress * (.47f + .10f * (i % 3)) + .43f * strike, 1f);
            Vector2 tip = Curve(t) + Vector2.right * (u * .042f * Mathf.Sin(i * 4.3f + 3f * t));
            Vector2 dir = (Curve(t) - Curve(t - .01f)).normalized;
            Vector2 side = new Vector2(-dir.y, dir.x) * (u * (.00065f + .00042f * (i % 4)));
            Vector2 tail = tip - dir * (u * (.008f + .006f * (i % 3) + .015f * strike));
            Vector2 mid = Vector2.Lerp(tip, tail, .26f);
            Color ember = i % 3 == 0 ? fire : sun;
            ember.a = clear * (.69f + .30f * strike) * Mathf.Sin(t * Mathf.PI);
            Quad(mesh, r, tail, mid + side, tip, mid - side, Color.clear, ember, ember, Color.clear);
        }

        if (age <= 0f || age >= 1f) return;
        float head = Ease.OutQuad(age / .76f);
        float tailEnd = Ease.InQuad(Mathf.InverseLerp(.29f, 1f, age));
        float alpha = strike * clear * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.80f, 1f, age)));
        const int count = 24, rows = 8;
        for (int i = 0; i <= count; ++i)
        {
            float f = i / (float)count;
            float t = Mathf.Lerp(tailEnd, head, f);
            Vector2 center = r.min + Curve(t);
            Vector2 tangent = (Curve(t + .005f) - Curve(t - .005f)).normalized;
            Vector2 outward = new Vector2(-tangent.y, tangent.x);
            float taper = 4f * f * (1f - f);
            float width = u * (right ? .010f : .014f) * taper * (.42f + .58f * f) * (head - tailEnd);
            float lick = Mathf.Max(0f, Mathf.Sin((right ? 12f : 18f) * t - age * 2f));
            Vector2 plume = (outward - tangent * .88f) * (width * 1.85f * lick * lick * lick);
            Vector2 n = outward * width;
            float glow = alpha * Mathf.Min(1f, 6f * taper);
            Color haze = new Color(1f, .15f, .01f, 0f);
            Color rim = new Color(.95f, .075f, .015f, .68f * glow);
            fire.a = .97f * glow;
            sun.a = glow;
            int v = mesh.currentVertCount;
            mesh.AddVert(center - n * 1.75f, haze, Vector2.zero);
            mesh.AddVert(center - n * .57f, fire, Vector2.zero);
            mesh.AddVert(center - n * .28f, sun, Vector2.zero);
            mesh.AddVert(center + n * .03f, sun, Vector2.zero);
            mesh.AddVert(center + n * .45f, fire, Vector2.zero);
            mesh.AddVert(center + n * .98f + plume, rim, Vector2.zero);
            mesh.AddVert(center + n * 1.55f + plume, new Color(1f, .3f, .03f, .22f * glow), Vector2.zero);
            mesh.AddVert(center + n * 3.45f + plume, haze, Vector2.zero);
            if (i == 0) continue;
            for (int k = v; k < v + rows - 1; ++k)
            {
                mesh.AddTriangle(k - rows, k - rows + 1, k + 1);
                mesh.AddTriangle(k - rows, k + 1, k);
            }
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

    // Normalized authored lightning paths: x measures in from the chosen side,
    // y from the bottom, z is local stroke pressure. The forks share trunk knots.
    static readonly Vector3[] SkyLeader = {
        new Vector3(.304f, 1.008f, .10f), new Vector3(.157f, .867f, .87f),
        new Vector3(.198f, .866f, .69f), new Vector3(.100f, .700f, 1.0f),
        new Vector3(.151f, .732f, .89f), new Vector3(.061f, .536f, .92f),
        new Vector3(.103f, .563f, .65f), new Vector3(.014f, .333f, .01f)
    };
    static readonly Vector3[] SkyCrown = {
        new Vector3(.157f, .867f, .51f), new Vector3(.245f, .906f, .50f),
        new Vector3(.228f, .878f, .33f), new Vector3(.352f, .829f, .01f)
    };
    static readonly Vector3[] SkyRoot = {
        new Vector3(.100f, .700f, .68f), new Vector3(.048f, .765f, .46f),
        new Vector3(.054f, .725f, .27f), new Vector3(-.004f, .780f, .01f)
    };
    static readonly Vector3[] SkyFork = {
        new Vector3(.061f, .536f, .60f), new Vector3(.160f, .553f, .53f),
        new Vector3(.141f, .523f, .34f), new Vector3(.205f, .527f, .27f),
        new Vector3(.254f, .449f, .01f)
    };
    static readonly Vector3[] SideLeader = {
        new Vector3(-.015f, .826f, .11f), new Vector3(.076f, .725f, .78f),
        new Vector3(.056f, .791f, .67f), new Vector3(.151f, .667f, 1.0f),
        new Vector3(.125f, .741f, .87f), new Vector3(.208f, .558f, .92f),
        new Vector3(.172f, .595f, .65f), new Vector3(.257f, .348f, .01f)
    };
    static readonly Vector3[] SideCrown = {
        new Vector3(.076f, .725f, .66f), new Vector3(.110f, .881f, .49f),
        new Vector3(.132f, .839f, .40f), new Vector3(.207f, 1.002f, .01f)
    };
    static readonly Vector3[] SideRoot = {
        new Vector3(.151f, .667f, .61f), new Vector3(.078f, .571f, .55f),
        new Vector3(.108f, .575f, .39f), new Vector3(.044f, .498f, .23f),
        new Vector3(.027f, .403f, .01f)
    };
    static readonly Vector3[] SideFork = {
        new Vector3(.208f, .558f, .55f), new Vector3(.249f, .585f, .43f),
        new Vector3(.231f, .539f, .28f), new Vector3(.283f, .486f, .01f)
    };

    void DrawLightningMotionBlurCutIn(VertexHelper mesh, Rect r)
    {
        // Same four clocks as LightningBlinkBlitz. A brief open interval
        // between discharges and a clean handoff to the world-space judgment.
        for (int beat = 0; beat < 4; beat++)
        {
            float age = progress - (.25f + .18f * beat);
            bool last = beat == 3;
            float duration = last ? .157f : .115f;
            if (age <= -.035f || age >= duration) continue;
            float strike = Mathf.SmoothStep(0f, 1f, (age + .035f) / .035f);
            float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.021f, duration, age));
            float alpha = strike * (1f - release);
            if (alpha < .01f) return;

            // Switch between a descending fork and a lateral break. Only the
            // fourth blink links both edges; the actor and floor stay clear.
            float width = Mathf.Min(r.width * .0036f, r.height * .0060f);
            width *= (.68f + .32f * alpha) * (last ? 1.20f : .90f + beat * .06f);
            float side = (beat & 1) == 0 ? 1f : -1f;
            DrawBolt(mesh, r, side, beat == 0 || last, width, alpha, strike, release);
            if (last) DrawBolt(mesh, r, -side, false, width * .88f, alpha, strike, release);
            return;
        }
    }

    void DrawBolt(VertexHelper mesh, Rect r, float side, bool sky, float width, float alpha,
                  float strike, float release)
    {
        // Source-to-tip progression; knots stay attached on both the rise
        // and the broken dying stroke. No random flicker during a held frame.
        Vector2 size = new Vector2(r.width * side, r.height);
        Vector2 edge = r.min + (side > 0f ? Vector2.zero : Vector2.right * r.width);
        Color violet = Color.Lerp(element, new Color(.34f, .22f, 1f), .27f);
        BoltStrip(mesh, sky ? SkyLeader : SideLeader, edge, size, width, violet, alpha, strike, release, 0f);
        BoltStrip(mesh, sky ? SkyCrown : SideCrown, edge, size, width, violet, alpha, strike, release, .15f);
        BoltStrip(mesh, sky ? SkyRoot : SideRoot, edge, size, width, violet, alpha, strike, release, .40f);
        BoltStrip(mesh, sky ? SkyFork : SideFork, edge, size, width, violet, alpha, strike, release, .68f);
    }

    // A shared, capped miter at every elbow keeps the white core continuous
    // even at the tight reversals. Eight vertices per knot, same UI material.
    static void BoltStrip(VertexHelper mesh, Vector3[] path, Vector2 edge, Vector2 size,
                          float width, Color violet, float alpha, float strike, float release, float start)
    {
        const int rows = 8;
        Vector2 uv = Vector2.zero;
        Vector2 incoming = Vector2.zero;
        for (int i = 0; i < path.Length; i++)
        {
            Vector3 p = path[i];
            Vector2 center = edge + new Vector2(size.x * p.x, size.y * p.y);
            Vector2 outgoing = incoming;
            if (i + 1 < path.Length)
            {
                Vector3 delta = path[i + 1] - p;
                outgoing = new Vector2(size.x * delta.x, size.y * delta.y).normalized;
            }
            if (i == 0) incoming = outgoing;
            Vector2 tangent = (incoming + outgoing).normalized;
            Vector2 normal = new Vector2(-tangent.y, tangent.x);
            float t = Mathf.Lerp(start, 1f, i / (path.Length - 1f));
            float live = Mathf.SmoothStep(0f, 1f, (strike - .64f * t) / .36f)
                       * (1f - Mathf.SmoothStep(0f, 1f, (release - .46f * t) / .54f));
            normal *= width * p.z * (.36f + .64f * live) / Mathf.Max(.60f, Vector2.Dot(incoming, tangent));
            incoming = outgoing;

            float a = alpha * live;
            Color haze = new Color(.44f, .16f, 1f, 0f);
            Color rim = new Color(.30f, .09f, .83f, .57f * a);
            violet.a = .99f * a;
            Color heart = new Color(1f, .96f, 1f, a);
            int j = mesh.currentVertCount;
            mesh.AddVert(center - normal * 2.65f, haze, uv);
            mesh.AddVert(center - normal * 1.22f, rim, uv);
            mesh.AddVert(center - normal * .78f, violet, uv);
            mesh.AddVert(center - normal * .26f, heart, uv);
            mesh.AddVert(center + normal * .26f, heart, uv);
            mesh.AddVert(center + normal * .78f, violet, uv);
            mesh.AddVert(center + normal * 1.22f, rim, uv);
            mesh.AddVert(center + normal * 2.65f, haze, uv);
            if (i == 0) continue;
            for (int k = j; k < j + rows - 1; k++)
            {
                mesh.AddTriangle(k - rows, k - rows + 1, k + 1);
                mesh.AddTriangle(k - rows, k + 1, k);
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
