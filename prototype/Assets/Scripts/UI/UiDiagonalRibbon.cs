using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 動画の動的UIを象徴する「斜めライン帯＋流れる菱形装飾＋背景の微細な光粒」を描画・駆動するコンポーネント
// Time.unscaledDeltaTime を使うため、ポーズ中（Time.timeScale == 0）でも滑らかに動き続ける
public sealed class UiDiagonalRibbon : MonoBehaviour
{
    RectTransform ribbonTrack;
    RectTransform scrollGroup;
    Text[] watermarkLabels;
    readonly List<RectTransform> motes = new List<RectTransform>();
    readonly List<Vector2> moteVel = new List<Vector2>();
    readonly List<Image> moteImgs = new List<Image>();
    readonly List<float> motePhase = new List<float>();

    float scrollOffset;
    float targetAngle = 11f;
    float currentAngle = 11f;
    float targetY = -255f;
    float currentY = -255f;
    string currentWord = "MENU";

    static readonly Color RailColor = new Color(.94f, .92f, .88f, .52f);
    static readonly Color RailSoft = new Color(.94f, .92f, .88f, .20f);
    static readonly Color BandFill = new Color(.05f, .06f, .085f, .52f);
    static readonly Color WatermarkColor = new Color(.96f, .94f, .88f, .38f);

    public static UiDiagonalRibbon Create(Transform parent, string word, float yPos = -255f, float angleDeg = 11f, int moteCount = 26)
    {
        var go = new GameObject("Dynamic Diagonal Ribbon", typeof(RectTransform));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var ribbon = go.AddComponent<UiDiagonalRibbon>();
        ribbon.currentWord = word;
        ribbon.targetY = ribbon.currentY = yPos;
        ribbon.targetAngle = ribbon.currentAngle = angleDeg;
        ribbon.Build(moteCount);
        return ribbon;
    }

    public void SetMode(string word, float yPos, float angleDeg)
    {
        currentWord = word;
        targetY = yPos;
        targetAngle = angleDeg;
        if (watermarkLabels != null)
        {
            foreach (var lbl in watermarkLabels)
                if (lbl != null) lbl.text = word;
        }
    }

    void Build(int moteCount)
    {
        // 背景を漂う柔らかな光粒（動画の下部ボケ光＋微細な浮遊パーティクル表現）
        var moteRoot = new GameObject("Ambient Motes", typeof(RectTransform)).GetComponent<RectTransform>();
        moteRoot.SetParent(transform, false);
        moteRoot.anchorMin = Vector2.zero;
        moteRoot.anchorMax = Vector2.one;
        moteRoot.offsetMin = moteRoot.offsetMax = Vector2.zero;

        // 下端の柔らかなアンビエントグロー
        var glow = new GameObject("Bottom Glow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        glow.rectTransform.SetParent(moteRoot, false);
        glow.rectTransform.anchorMin = new Vector2(0f, 0f);
        glow.rectTransform.anchorMax = new Vector2(1f, 0f);
        glow.rectTransform.pivot = new Vector2(.5f, 0f);
        glow.rectTransform.sizeDelta = new Vector2(0f, 180f);
        glow.color = new Color(.48f, .44f, .36f, .10f);
        glow.raycastTarget = false;

        for (int i = 0; i < moteCount; i++)
        {
            var m = new GameObject("Mote " + i, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            m.rectTransform.SetParent(moteRoot, false);
            float sz = Random.Range(3f, 9f);
            m.rectTransform.sizeDelta = new Vector2(sz, sz);
            m.rectTransform.anchoredPosition = new Vector2(Random.Range(-820f, 820f), Random.Range(-460f, 460f));
            m.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
            m.color = new Color(.98f, .94f, .82f, Random.Range(.06f, .24f));
            m.raycastTarget = false;
            motes.Add(m.rectTransform);
            moteVel.Add(new Vector2(Random.Range(6f, 22f), Random.Range(8f, 26f)));
            moteImgs.Add(m);
            motePhase.Add(Random.Range(0f, 6.28f));
        }

        // 斜めレール帯本体
        ribbonTrack = new GameObject("Ribbon Track", typeof(RectTransform)).GetComponent<RectTransform>();
        ribbonTrack.SetParent(transform, false);
        ribbonTrack.sizeDelta = new Vector2(2400f, 74f);
        ribbonTrack.anchoredPosition = new Vector2(0f, currentY);
        ribbonTrack.localEulerAngles = new Vector3(0f, 0f, currentAngle);

        // 帯の半透明ベース
        var fill = new GameObject("Band Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        fill.rectTransform.SetParent(ribbonTrack, false);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
        fill.color = BandFill;
        fill.raycastTarget = false;

        // 上下の細線レール
        AddRail(ribbonTrack, "Top Rail", 36f, 1.5f, RailColor);
        AddRail(ribbonTrack, "Bottom Rail", -36f, 1.5f, RailColor);
        AddRail(ribbonTrack, "Outer Hairline Top", 44f, 1f, RailSoft);
        AddRail(ribbonTrack, "Outer Hairline Bottom", -44f, 1f, RailSoft);

        // 帯の中をゆっくり流れる装飾グループ（テキスト＋スラッシュ＋3連菱形）
        scrollGroup = new GameObject("Scroll Group", typeof(RectTransform)).GetComponent<RectTransform>();
        scrollGroup.SetParent(ribbonTrack, false);
        scrollGroup.sizeDelta = new Vector2(2400f, 70f);
        scrollGroup.anchoredPosition = Vector2.zero;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        const int repeats = 5;
        const float pitch = 560f;
        watermarkLabels = new Text[repeats];

        for (int i = 0; i < repeats; i++)
        {
            float bx = (i - 2) * pitch;

            // ワード（MENU / SETTINGS など）
            var txtGo = new GameObject("Watermark " + i, typeof(RectTransform), typeof(Text));
            var tr = txtGo.GetComponent<RectTransform>();
            tr.SetParent(scrollGroup, false);
            tr.sizeDelta = new Vector2(210f, 44f);
            tr.anchoredPosition = new Vector2(bx - 135f, 0f);
            var txt = txtGo.GetComponent<Text>();
            txt.font = font;
            txt.text = currentWord;
            txt.fontSize = 26;
            txt.fontStyle = FontStyle.Normal;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = WatermarkColor;
            txt.raycastTarget = false;
            watermarkLabels[i] = txt;

            // // スラッシュ装飾
            AddIcon(scrollGroup, "Slash L " + i, bx + 10f, 0f, 26f, 18f, UiIconGraphic.Kind.Slashes, 1.4f, RailColor);

            // — ◇ ◇ ◇ — 菱形オーナメント
            AddRailSegment(scrollGroup, bx + 54f, 0f, 32f, 1.2f, RailColor);
            AddIcon(scrollGroup, "Dia 1 " + i, bx + 88f, 0f, 14f, 14f, UiIconGraphic.Kind.Diamond, 1.2f, RailColor);
            AddIcon(scrollGroup, "Dia 2 " + i, bx + 114f, 0f, 18f, 18f, UiIconGraphic.Kind.Diamond, 1.4f, new Color(1f, .96f, .82f, .62f));
            AddIcon(scrollGroup, "Dia 3 " + i, bx + 140f, 0f, 14f, 14f, UiIconGraphic.Kind.Diamond, 1.2f, RailColor);
            AddRailSegment(scrollGroup, bx + 174f, 0f, 32f, 1.2f, RailColor);
        }
    }

    static void AddRail(Transform parent, string name, float y, float h, Color c)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.rectTransform.SetParent(parent, false);
        img.rectTransform.anchorMin = new Vector2(0f, .5f);
        img.rectTransform.anchorMax = new Vector2(1f, .5f);
        img.rectTransform.sizeDelta = new Vector2(0f, h);
        img.rectTransform.anchoredPosition = new Vector2(0f, y);
        img.color = c;
        img.raycastTarget = false;
    }

    static void AddRailSegment(Transform parent, float x, float y, float w, float h, Color c)
    {
        var img = new GameObject("Seg", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.rectTransform.SetParent(parent, false);
        img.rectTransform.sizeDelta = new Vector2(w, h);
        img.rectTransform.anchoredPosition = new Vector2(x, y);
        img.color = c;
        img.raycastTarget = false;
    }

    static void AddIcon(Transform parent, string name, float x, float y, float w, float h, UiIconGraphic.Kind kind, float thickness, Color c)
    {
        var icon = new GameObject(name, typeof(RectTransform), typeof(UiIconGraphic)).GetComponent<UiIconGraphic>();
        icon.rectTransform.SetParent(parent, false);
        icon.rectTransform.sizeDelta = new Vector2(w, h);
        icon.rectTransform.anchoredPosition = new Vector2(x, y);
        icon.kind = kind;
        icon.thickness = thickness;
        icon.color = c;
        icon.raycastTarget = false;
    }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        float blend = 1f - Mathf.Exp(-8f * dt);

        if (ribbonTrack != null)
        {
            currentAngle = Mathf.Lerp(currentAngle, targetAngle, blend);
            currentY = Mathf.Lerp(currentY, targetY, blend);
            ribbonTrack.anchoredPosition = new Vector2(0f, currentY);
            ribbonTrack.localEulerAngles = new Vector3(0f, 0f, currentAngle);
        }

        if (scrollGroup != null)
        {
            scrollOffset = (scrollOffset + dt * 24f) % 560f;
            scrollGroup.anchoredPosition = new Vector2(scrollOffset, 0f);
        }

        float now = Time.unscaledTime;
        for (int i = 0; i < motes.Count; i++)
        {
            var r = motes[i];
            Vector2 p = r.anchoredPosition + moteVel[i] * dt;
            if (p.x > 860f) p.x = -860f;
            if (p.y > 490f) p.y = -490f;
            r.anchoredPosition = p;
            var col = moteImgs[i].color;
            col.a = .08f + (.5f + .5f * Mathf.Sin(now * 1.4f + motePhase[i])) * .16f;
            moteImgs[i].color = col;
        }
    }
}
