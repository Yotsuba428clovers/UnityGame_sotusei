using UnityEngine;
using UnityEngine.UI;

// 属性反応（永久凍土！等）や状態異常発生時に、操作を止めず画面上段を斜めに切り裂く爽快カットイン演出
public sealed class StatusCutIn : MonoBehaviour
{
    public static StatusCutIn Instance { get; private set; }

    // 斜めに傾斜したスラッシュ帯＋高速スピード線を描画する専用グラフィック
    [RequireComponent(typeof(CanvasRenderer))]
    sealed class SlashBannerGraphic : MaskableGraphic
    {
        public Color leftColor = new Color(.25f, .75f, 1f, 1f);
        public Color rightColor = new Color(.95f, .82f, .25f, 1f);
        public float phase;
        public bool dualElement;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            if (r.width <= 1f || r.height <= 1f) return;

            float skew = r.height * .46f;
            float x0 = r.xMin, x1 = r.xMax, y0 = r.yMin, y1 = r.yMax;

            // 外周の強烈な属性グロウ帯
            Color glowL = new Color(leftColor.r, leftColor.g, leftColor.b, .48f * color.a);
            Color glowR = new Color(rightColor.r, rightColor.g, rightColor.b, .28f * color.a);
            AddSkewedQuad(vh, x0 - 38f, x1 + 38f, y0 - 14f, y1 + 14f, skew, glowL, glowR);

            // 本体：高コントラストな濃紺＋鮮やかな属性グラデーション
            Color bodyL = Color.Lerp(new Color(.025f, .045f, .10f, .95f), leftColor, .38f);
            Color bodyR = Color.Lerp(new Color(.018f, .030f, .072f, .86f), rightColor, dualElement ? .30f : .18f);
            bodyL.a *= color.a;
            bodyR.a *= color.a;
            AddSkewedQuad(vh, x0, x1, y0, y1, skew, bodyL, bodyR);

            // 左側の鮮やかな属性アクセントウェッジ（アニメカットイン風の斜め斬撃帯）
            Color wedge = Color.Lerp(leftColor, Color.white, .22f);
            wedge.a = .96f * color.a;
            AddSkewedQuad(vh, x0, x0 + 28f, y0, y1, skew, wedge, wedge);
            Color wedge2 = Color.Lerp(rightColor, Color.white, .38f);
            wedge2.a = .90f * color.a;
            AddSkewedQuad(vh, x0 + 36f, x0 + 46f, y0, y1, skew, wedge2, wedge2);

            // 上下の煌めく金属ゴールド＋属性エネルギーライン
            Color railL = Color.Lerp(leftColor, Color.white, .62f);
            Color railR = Color.Lerp(rightColor, new Color(1f, .92f, .55f), .60f);
            railL.a = .98f * color.a;
            railR.a = .85f * color.a;
            AddSkewedQuad(vh, x0 - 18f, x1 + 26f, y1 - 5f, y1 + 1.5f, skew, railL, railR);
            AddSkewedQuad(vh, x0 - 24f, x1 + 16f, y0 - 1.5f, y0 + 4.5f, skew, railR, railL);

            // ドーパミンを刺激する高速スピード線（閃光ストリーク）
            for (int i = 0; i < 14; i++)
            {
                float seed = Mathf.Repeat(i * .37f + phase * 2.2f, 1f);
                float sx = Mathf.Lerp(x0 + 50f, x1 - 40f, seed);
                float len = 85f + (i % 4) * 65f;
                float sy = Mathf.Lerp(y0 + 10f, y1 - 10f, Mathf.Repeat(i * .618f, 1f));
                float thick = (i % 3 == 0) ? 3.8f : 2.1f;
                Color streak = Color.Lerp(i % 2 == 0 ? leftColor : rightColor, Color.white, .72f);
                streak.a = Mathf.Sin(seed * Mathf.PI) * .78f * color.a;
                AddSkewedQuad(vh, sx - len * .5f, sx + len * .5f, sy - thick * .5f, sy + thick * .5f, skew * (thick / r.height),
                    new Color(streak.r, streak.g, streak.b, 0f), streak);
            }
        }

        static void AddSkewedQuad(VertexHelper vh, float x0, float x1, float y0, float y1, float skew, Color left, Color right)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(new Vector2(x0, y0), left, Vector2.zero);
            vh.AddVert(new Vector2(x0 + skew, y1), left, Vector2.zero);
            vh.AddVert(new Vector2(x1 + skew, y1), right, Vector2.zero);
            vh.AddVert(new Vector2(x1, y0), right, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }
    }

    Canvas canvas;
    CanvasGroup group;
    RectTransform bannerRoot;
    RectTransform titleRect;
    RectTransform emblemSpin;
    SlashBannerGraphic slashBg;
    ElementCrestGraphic iconFrom, iconTo, arrowIcon, sealBg;
    Image flashOverlay;
    Text tagLabel, titleLabel, subtitleLabel;

    bool active;
    float elapsed;
    float duration = 1.25f;
    int currentPriority;
    string lastKey = "";
    float lastShownAt = float.NegativeInfinity;
    float lastStatusAt = float.NegativeInfinity;
    Color accentPrimary = Color.white;
    Color accentSecondary = Color.white;
    PlayerCombat cachedPlayer;

    public static StatusCutIn Create(Transform parent)
    {
        if (Instance != null) return Instance;
        var go = new GameObject("Status & Reaction Cut-In", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(parent, false);
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 32;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        return go.AddComponent<StatusCutIn>();
    }

    void Awake()
    {
        Instance = this;
        canvas = GetComponent<Canvas>();
        BuildUI();
        group.alpha = 0f;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void BuildUI()
    {
        // カットイン発生瞬間の斜めフラッシュ光膜
        var flashGo = new GameObject("Cut-In Edge Flash", typeof(RectTransform), typeof(Image));
        flashGo.transform.SetParent(transform, false);
        flashOverlay = flashGo.GetComponent<Image>();
        flashOverlay.raycastTarget = false;
        flashOverlay.color = Color.clear;
        var fr = flashOverlay.rectTransform;
        fr.anchorMin = Vector2.zero;
        fr.anchorMax = Vector2.one;
        fr.sizeDelta = Vector2.zero;

        // 画面上段（中央の敵への視界を塞がない位置）を斜めに斬るカットイン本体
        bannerRoot = new GameObject("Slash Banner Root", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        bannerRoot.SetParent(transform, false);
        bannerRoot.anchorMin = bannerRoot.anchorMax = new Vector2(.5f, .5f);
        bannerRoot.anchoredPosition = new Vector2(0f, 198f);
        bannerRoot.sizeDelta = new Vector2(980f, 136f);
        group = bannerRoot.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        slashBg = new GameObject("Slash Graphic", typeof(RectTransform), typeof(CanvasRenderer), typeof(SlashBannerGraphic)).GetComponent<SlashBannerGraphic>();
        slashBg.transform.SetParent(bannerRoot, false);
        slashBg.rectTransform.anchorMin = Vector2.zero;
        slashBg.rectTransform.anchorMax = Vector2.one;
        slashBg.rectTransform.sizeDelta = Vector2.zero;
        slashBg.raycastTarget = false;

        // 左側：回転する太陽紋章リングと属性シンボル
        emblemSpin = new GameObject("Emblem Seal", typeof(RectTransform), typeof(ElementCrestGraphic)).GetComponent<RectTransform>();
        emblemSpin.SetParent(bannerRoot, false);
        emblemSpin.anchoredPosition = new Vector2(-318f, 0f);
        emblemSpin.sizeDelta = new Vector2(114f, 114f);
        sealBg = emblemSpin.GetComponent<ElementCrestGraphic>();
        sealBg.shape = ElementCrestGraphic.ShapeKind.MedallionSeal;
        sealBg.stroke = 2.4f;
        sealBg.color = new Color(1f, .92f, .64f, .65f);
        sealBg.raycastTarget = false;

        iconFrom = MakeCrest("Icon From", bannerRoot, new Vector2(-346f, 0f), 50f);
        arrowIcon = MakeCrest("Arrow", bannerRoot, new Vector2(-300f, 0f), 28f);
        arrowIcon.shape = ElementCrestGraphic.ShapeKind.ArrowRight;
        arrowIcon.rectTransform.sizeDelta = new Vector2(28f, 16f);
        arrowIcon.color = new Color(1f, .96f, .76f, 1f);
        iconTo = MakeCrest("Icon To", bannerRoot, new Vector2(-252f, 0f), 50f);

        // 上段タグライン（属性反応 / 状態異常 / 結界破壊）
        tagLabel = MakeLabel("Tag", bannerRoot, new Vector2(72f, 44f), new Vector2(610f, 28f), 19,
            new Color(1f, .92f, .58f), false);

        // メイン技名（例：「永久凍土！」「霜伝い！」「凍結！」）
        titleLabel = MakeLabel("Main Title", bannerRoot, new Vector2(74f, 2f), new Vector2(620f, 76f), 58,
            Color.white, true);
        titleRect = titleLabel.rectTransform;

        // 下段の短い効果説明
        subtitleLabel = MakeLabel("Subtitle", bannerRoot, new Vector2(76f, -42f), new Vector2(610f, 28f), 18,
            new Color(.90f, .95f, 1f), false);
    }

    static ElementCrestGraphic MakeCrest(string name, Transform parent, Vector2 pos, float size)
    {
        var g = new GameObject(name, typeof(RectTransform), typeof(ElementCrestGraphic)).GetComponent<ElementCrestGraphic>();
        g.transform.SetParent(parent, false);
        g.rectTransform.anchoredPosition = pos;
        g.rectTransform.sizeDelta = new Vector2(size, size);
        g.raycastTarget = false;
        return g;
    }

    static Text MakeLabel(string name, Transform parent, Vector2 pos, Vector2 size, int fontSize, Color tint, bool isDisplay)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        t.transform.SetParent(parent, false);
        t.rectTransform.anchoredPosition = pos;
        t.rectTransform.sizeDelta = size;
        t.alignment = TextAnchor.MiddleLeft;
        t.fontSize = fontSize;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = Mathf.Min(16, fontSize);
        t.resizeTextMaxSize = fontSize;
        t.color = tint;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;

        var outline = t.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(.02f, .03f, .07f, .96f);
        outline.effectDistance = isDisplay ? new Vector2(2.6f, -2.6f) : new Vector2(1.4f, -1.4f);

        var shadow = t.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, .88f);
        shadow.effectDistance = isDisplay ? new Vector2(4f, -4f) : new Vector2(2f, -2f);
        return t;
    }

    // 属性反応カットイン（最高優先度：永久凍土！・霜伝い！・爆芯！等）
    public static void ShowReaction(Element opener, Element finisher, bool focusedBonus, bool wardBroken)
    {
        var self = Instance;
        if (self == null) return;
        string key = "R_" + (int)opener + "_" + (int)finisher;
        if (self.active && self.currentPriority >= 3 && self.lastKey == key && Time.unscaledTime - self.lastShownAt < .42f)
            return;

        string name = ElementReactions.Name(opener, finisher);
        string desc = ElementReactions.Description(opener, finisher);
        string tag;
        if (wardBroken)
            tag = UiLanguage.Pick("✦ 結界破壊 ＆ 属性反応！", "✦ WARD BREAK & ELEMENT REACTION!");
        else if (focusedBonus)
            tag = UiLanguage.Pick("✦ 単属性特化リアクション（追加ダメージ＋35%）", "✦ FOCUSED REACTION (+35% BONUS DMG)");
        else
            tag = UiLanguage.Pick("✦ 属性反応発動！", "✦ ELEMENTAL REACTION!");

        string ex = UiLanguage.English ? "!" : "！";
        self.TriggerInternal(
            key: key,
            priority: 3,
            durationSec: 1.38f,
            tagText: tag,
            mainText: name + ex,
            subText: desc,
            from: opener,
            to: finisher,
            dual: true);
    }

    // 状態異常カットイン（凍結！・炎上！・感電！・ブレイク！等）
    public static void ShowStatus(string key, string jaTitle, string enTitle, string jaSub, string enSub, Element element, int priority = 1)
    {
        var self = Instance;
        if (self == null) return;

        // 反応カットイン再生中は通常状態異常で上書きしない（優先度制御）
        if (self.active && self.currentPriority > priority && self.elapsed < self.duration * .78f)
            return;

        float cooldown = priority >= 2 ? .85f : 1.45f;
        if (priority <= 1 && Time.unscaledTime - self.lastStatusAt < cooldown)
            return;
        if (self.lastKey == key && Time.unscaledTime - self.lastShownAt < cooldown)
            return;

        if (priority <= 1) self.lastStatusAt = Time.unscaledTime;

        string tag = priority >= 2
            ? UiLanguage.Pick("◆ 状態異常・行動不能！", "◆ STATUS EFFECT · DISABLED!")
            : UiLanguage.Pick("◆ 状態異常付与！", "◆ STATUS INFLICTED!");

        self.TriggerInternal(
            key: key,
            priority: priority,
            durationSec: priority >= 2 ? 1.15f : .92f,
            tagText: tag,
            mainText: UiLanguage.Pick(jaTitle, enTitle),
            subText: UiLanguage.Pick(jaSub, enSub),
            from: element,
            to: element,
            dual: false);
    }

    void TriggerInternal(string key, int priority, float durationSec, string tagText, string mainText, string subText,
        Element from, Element to, bool dual)
    {
        lastKey = key;
        lastShownAt = Time.unscaledTime;
        currentPriority = priority;
        duration = durationSec;
        elapsed = 0f;
        active = true;

        accentPrimary = ElementUtil.GetColor(from);
        accentSecondary = ElementUtil.GetColor(to);

        slashBg.leftColor = accentPrimary;
        slashBg.rightColor = accentSecondary;
        slashBg.dualElement = dual;

        if (dual)
        {
            iconFrom.rectTransform.anchoredPosition = new Vector2(-354f, 0f);
            iconFrom.rectTransform.sizeDelta = new Vector2(48f, 48f);
            iconFrom.SetElement(from, Color.Lerp(accentPrimary, Color.white, .15f));
            arrowIcon.gameObject.SetActive(true);
            iconTo.gameObject.SetActive(true);
            iconTo.rectTransform.anchoredPosition = new Vector2(-248f, 0f);
            iconTo.rectTransform.sizeDelta = new Vector2(48f, 48f);
            iconTo.SetElement(to, Color.Lerp(accentSecondary, Color.white, .15f));
            emblemSpin.anchoredPosition = new Vector2(-301f, 0f);
        }
        else
        {
            iconFrom.rectTransform.anchoredPosition = new Vector2(-304f, 0f);
            iconFrom.rectTransform.sizeDelta = new Vector2(62f, 62f);
            iconFrom.SetElement(from, Color.Lerp(accentPrimary, Color.white, .18f));
            arrowIcon.gameObject.SetActive(false);
            iconTo.gameObject.SetActive(false);
            emblemSpin.anchoredPosition = new Vector2(-304f, 0f);
        }

        sealBg.color = Color.Lerp(accentPrimary, new Color(1f, .92f, .62f), .5f);
        sealBg.SetVerticesDirty();

        Font bodyFont = UiLanguage.English ? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") : UiLanguage.JapaneseFont;
        tagLabel.font = bodyFont;
        tagLabel.text = tagText;
        tagLabel.color = Color.Lerp(accentSecondary, new Color(1f, .94f, .65f), .65f);

        titleLabel.font = UiLanguage.DisplayFont;
        titleLabel.text = mainText;
        titleLabel.color = Color.Lerp(Color.white, accentSecondary, .18f);

        subtitleLabel.font = bodyFont;
        subtitleLabel.text = subText;
        subtitleLabel.color = new Color(.92f, .96f, 1f, .95f);

        UpdateVisuals(0f);
    }

    void Update()
    {
        if (!active) return;

        if (cachedPlayer == null) cachedPlayer = FindFirstObjectByType<PlayerCombat>();
        var gm = GameManager.Instance;
        bool blocked = SettingsMenu.IsOpen || (cachedPlayer != null && cachedPlayer.IsUltimateWindup) || (gm != null && gm.ResultVisible);
        if (canvas != null) canvas.enabled = !blocked;
        if (blocked) return;

        elapsed += Time.unscaledDeltaTime;
        if (elapsed >= duration)
        {
            active = false;
            currentPriority = 0;
            group.alpha = 0f;
            flashOverlay.color = Color.clear;
            return;
        }
        UpdateVisuals(elapsed);
    }

    void UpdateVisuals(float t)
    {
        const float enterTime = .11f;
        const float exitTime = .20f;

        float enterP = Mathf.Clamp01(t / enterTime);
        float enterEase = 1f - Mathf.Pow(1f - enterP, 3f);
        float exitP = t > duration - exitTime ? Mathf.Clamp01((t - (duration - exitTime)) / exitTime) : 0f;
        float exitEase = exitP * exitP;

        // 高速スラッシュ進入（左から斬り込み、退場時は右へ抜け去る）
        float slideX = Mathf.Lerp(-320f, 0f, enterEase) + exitEase * 240f;
        // 発生直後の微振動で打撃感を強調
        float shake = t < .16f ? Mathf.Sin(t * 95f) * (1f - t / .16f) * 6f : 0f;
        bannerRoot.anchoredPosition = new Vector2(slideX, 205f + shake);

        float alpha = enterEase * (1f - exitEase);
        group.alpha = alpha;

        // タイトル文字のインパクト弾性ポップ（1.42x → 0.96x → 1.0x）
        float titleScale = t < .16f
            ? Mathf.Lerp(1.44f, 1f, 1f - Mathf.Pow(1f - t / .16f, 3f))
            : 1f + Mathf.Sin(t * 7f) * .014f;
        titleRect.localScale = Vector3.one * titleScale;

        // 紋章の高速スピン
        emblemSpin.localEulerAngles = new Vector3(0f, 0f, -t * 115f);

        slashBg.phase = t;
        slashBg.color = new Color(1f, 1f, 1f, alpha);
        slashBg.SetVerticesDirty();

        // 発生瞬間の属性カラー閃光フラッシュ
        float flashA = t < .16f ? (1f - t / .16f) * (currentPriority >= 3 ? .22f : .11f) : 0f;
        flashOverlay.color = new Color(accentPrimary.r, accentPrimary.g, accentPrimary.b, flashA);
    }
}
