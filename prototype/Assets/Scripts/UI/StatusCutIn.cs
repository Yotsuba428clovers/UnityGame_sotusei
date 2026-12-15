using UnityEngine;
using UnityEngine.UI;

// Feedback belongs in the HUD margin; the actor, boss and aim line stay clear.
public sealed class StatusCutIn : MonoBehaviour
{
    public static StatusCutIn Instance { get; private set; }

    [RequireComponent(typeof(CanvasRenderer))]
    sealed class SlashBannerGraphic : MaskableGraphic
    {
        public Color leftColor, rightColor;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            if (r.width <= 1f || r.height <= 1f) return;

            const float skew = 10f;
            Color left = Color.Lerp(new Color(.024f, .047f, .095f, .94f), leftColor, .10f);
            Color right = Color.Lerp(new Color(.018f, .031f, .067f, .91f), rightColor, .075f);
            AddSkewedQuad(vh, r.xMin, r.xMax, r.yMin, r.yMax, skew, left, right);
            AddSkewedQuad(vh, r.xMin, r.xMin + 5f, r.yMin, r.yMax, skew, leftColor, leftColor);
            AddSkewedQuad(vh, r.xMin, r.xMax, r.yMin, r.yMin + 2f, .18f, leftColor, rightColor);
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
    Vector2 restingPosition;
    SlashBannerGraphic slashBg;
    ElementCrestGraphic iconFrom, iconTo, arrowIcon;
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
        // Same 1600 x 900 Expand canvas as HUD. Leave the upper left to tutorial missions.
        bool tutorial = BattleLoadout.IsTutorial;
        bannerRoot = new GameObject("Slash Banner Root", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        bannerRoot.SetParent(transform, false);
        bannerRoot.anchorMin = bannerRoot.anchorMax = new Vector2(tutorial ? 1f : 0f, 1f);
        restingPosition = tutorial ? new Vector2(-257f, -184f) : new Vector2(245f, -81f);
        bannerRoot.anchoredPosition = restingPosition;
        bannerRoot.sizeDelta = new Vector2(438f, 114f);
        group = bannerRoot.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        slashBg = new GameObject("Slash Graphic", typeof(RectTransform), typeof(CanvasRenderer), typeof(SlashBannerGraphic)).GetComponent<SlashBannerGraphic>();
        slashBg.transform.SetParent(bannerRoot, false);
        slashBg.rectTransform.anchorMin = Vector2.zero;
        slashBg.rectTransform.anchorMax = Vector2.one;
        slashBg.rectTransform.sizeDelta = Vector2.zero;
        slashBg.raycastTarget = false;

        iconFrom = MakeCrest("Icon From", bannerRoot, new Vector2(-179f, 8f), 30f);
        arrowIcon = MakeCrest("Arrow", bannerRoot, new Vector2(-145f, 8f), 18f);
        arrowIcon.shape = ElementCrestGraphic.ShapeKind.ArrowRight;
        arrowIcon.rectTransform.sizeDelta = new Vector2(18f, 11f);
        arrowIcon.color = new Color(1f, .96f, .76f, 1f);
        iconTo = MakeCrest("Icon To", bannerRoot, new Vector2(-111f, 8f), 30f);

        tagLabel = MakeLabel("Tag", bannerRoot, new Vector2(6f, 40f), new Vector2(398f, 24f), 17,
            new Color(1f, .92f, .58f), false);
        titleLabel = MakeLabel("Main Title", bannerRoot, new Vector2(60f, 9f), new Vector2(290f, 38f), 30,
            Color.white, true);
        // Reserve a second line for longer descriptions in both languages.
        subtitleLabel = MakeLabel("Subtitle", bannerRoot, new Vector2(6f, -31f), new Vector2(398f, 46f), 18,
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
        t.verticalOverflow = VerticalWrapMode.Truncate;

        var outline = t.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(.02f, .03f, .07f, .96f);
        outline.effectDistance = isDisplay ? new Vector2(1.2f, -1.2f) : new Vector2(.7f, -.7f);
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
        slashBg.SetVerticesDirty();
        iconFrom.rectTransform.anchoredPosition = new Vector2(dual ? -179f : -169f, 8f);
        iconFrom.rectTransform.sizeDelta = Vector2.one * (dual ? 30f : 34f);
        iconFrom.SetElement(from, Color.Lerp(accentPrimary, Color.white, .15f));
        arrowIcon.gameObject.SetActive(dual);
        iconTo.gameObject.SetActive(dual);
        if (dual) iconTo.SetElement(to, Color.Lerp(accentSecondary, Color.white, .15f));
        titleLabel.rectTransform.anchoredPosition = new Vector2(dual ? 60f : 33f, 9f);
        titleLabel.rectTransform.sizeDelta = new Vector2(dual ? 290f : 344f, 38f);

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

        // A short edge slide only; no global tint, camera shake, or oversized title pop.
        float alpha = enterEase * (1f - exitEase);
        group.alpha = alpha;
        float side = restingPosition.x < 0f ? 1f : -1f;
        bannerRoot.anchoredPosition = restingPosition + Vector2.right * (side * 8f * (1f - alpha));
    }
}
