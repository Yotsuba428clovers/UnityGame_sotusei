using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using DG.Tweening;
using DgEase = DG.Tweening.Ease;

// 戦闘HUD：原神風の円形アクションボタン群（PS配置デフォルト）、常時コンボガイド、コインカウンター、エンドレス対応
public class HUD : MonoBehaviour
{
    public static HUD Instance { get; private set; }
    public Font font;

    PlayerCombat player;
    EnemySpawner spawner;
    Canvas canvas;
    RectTransform root;

    // 左上：HP・バフ
    RectTransform hpPanelRoot;
    Image hpFill, hpTrail, buffsBg;
    Text hpLabel, buffsLabel;
    float lastPlayerHp = -1f;
    string lastBannerShown = "";
    float lastLightFlashAt, lastHeavyFlashAt, lastSwitchFlashAt;

    // 上部中央：ウェーブ/エンドレス・ボス・戦術ガイド
    Image objectiveFill, bossFill;
    Text killsLabel, waveLabel, bossLabel, banner;
    RectTransform bossPanel;
    CanvasGroup guideGroup;
    Text guideLabel;
    string guideJa = "", guideEn = "";
    float guideUntil = float.NegativeInfinity;

    // 右上：獲得コインカウンター
    RectTransform coinRoot;
    Text coinCountLabel, coinGainLabel;
    int lastCoins = -1;
    float coinPopScale = 1f;
    float coinGainAlpha;

    // 左中段：常時表示コンボ＆反応ガイド
    Text comboGuideHeader;
    readonly Text[] guideKeys = new Text[5];
    readonly Text[] guideDescs = new Text[5];
    readonly Image[] guideRowBgs = new Image[5];

    // 左下：ヒットコンボ数（DMC / ZZZ 風スタイリッシュランク連動）
    CanvasGroup comboGroup;
    Text comboLabel, comboRankLabel;
    Image comboEdgeBar;
    int previousCombo;

    // 右下：原神風・円形アクションクラスタ（□通常 / △属性強 / ×回避 / ○必殺技 / L1・R1属性オーブ）
    RectTransform lightBtnRoot, heavyBtnRoot, dodgeBtnRoot, ultBtnRoot;
    BattleRingGraphic lightRing, heavyRing, dodgeRing, dodgeDisc;
    BattleRingGraphic ultChargeRing, ultReadyGlow, ultInnerRing;
    ElementCrestGraphic heavyElementCrest, ultElementCrest;
    Text ultChargeLabel, ultKeyLabel;
    readonly RectTransform[] orbRoots = new RectTransform[2];
    readonly BattleRingGraphic[] orbRings = new BattleRingGraphic[2];
    readonly BattleRingGraphic[] orbDiscs = new BattleRingGraphic[2];
    readonly ElementCrestGraphic[] orbCrests = new ElementCrestGraphic[2];
    readonly Text[] orbNameLabels = new Text[2];

    // 直近反応ストリップ
    CanvasGroup reactionStrip;
    Text reactionName;
    ElementCrestGraphic openerCrest, finisherCrest;
    float shownReaction = float.NegativeInfinity;

    // リザルト画面（S/A/B/C ランクスタンプ＋スコア内訳）
    RectTransform clearPanel, rankStampRoot;
    CanvasGroup clearGroup;
    Text clearStats, resultHeading, rankLetterLabel, rankTitleLabel;
    BattleRingGraphic rankRing;
    Button retryButton;

    float displayedHp = 1f, trailingHp = 1f, displayedCharge;
    bool wasReady;
    Font latinFont;

    static readonly Color Gold = new Color(.90f, .78f, .46f, 1f);
    static readonly Color GoldBright = new Color(1f, .90f, .54f, 1f);
    static readonly Color Celadon = new Color(.46f, .94f, .80f, 1f);
    static readonly Color White = new Color(.97f, .96f, .90f, 1f);
    static readonly Color Silver = new Color(.80f, .86f, .91f, 1f);
    static readonly Color Dark = new Color(.035f, .052f, .088f, .86f);
    static readonly Color DarkGlass = new Color(.030f, .048f, .082f, .74f);

    // PSコントローラー記号バッジ色
    static readonly Color PsSquare = new Color(.92f, .62f, .82f, 1f);
    static readonly Color PsTriangle = new Color(.46f, .92f, .74f, 1f);
    static readonly Color PsCross = new Color(.56f, .78f, 1f, 1f);
    static readonly Color PsCircle = new Color(1f, .56f, .46f, 1f);

    void Awake() { Instance = this; }
    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (hpPanelRoot != null) hpPanelRoot.DOKill();
        if (comboLabel != null) comboLabel.rectTransform.DOKill();
        if (coinRoot != null) coinRoot.DOKill();
        if (ultBtnRoot != null) ultBtnRoot.DOKill();
        if (ultInnerRing != null) ultInnerRing.rectTransform.DOKill();
        if (banner != null) banner.rectTransform.DOKill();
        if (rankStampRoot != null) rankStampRoot.DOKill();
    }

    public static void ShowTacticalGuide(string japanese, string english, float seconds)
    {
        var self = Instance;
        if (self == null) return;
        self.guideJa = japanese;
        self.guideEn = english;
        self.guideUntil = Time.unscaledTime + seconds;
    }

    RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var r = go.GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = anchor;
        r.sizeDelta = size;
        r.anchoredPosition = pos;
        return r;
    }

    Image Box(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        var r = Rect(name, parent, anchor, pos, size);
        var image = r.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    Text Label(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, Color color,
        TextAnchor align = TextAnchor.MiddleCenter, bool localize = true, bool useDisplay = false)
    {
        var r = Rect(name, parent, anchor, pos, size);
        var text = r.gameObject.AddComponent<Text>();
        text.font = useDisplay ? UiLanguage.DisplayFont : (latinFont != null ? latinFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = align;
        text.raycastTarget = false;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Min(12, fontSize);
        text.resizeTextMaxSize = fontSize;
        var shadow = r.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, .85f);
        shadow.effectDistance = new Vector2(1.2f, -1.2f);
        if (localize) LocalizedLabel.Bind(text);
        return text;
    }

    BattleRingGraphic Ring(string name, Transform parent, float diameter, Color color, float thickness)
    {
        var r = Rect(name, parent, new Vector2(.5f, .5f), Vector2.zero, Vector2.one * diameter);
        var ring = r.gameObject.AddComponent<BattleRingGraphic>();
        ring.color = color;
        ring.thickness = thickness;
        ring.raycastTarget = false;
        return ring;
    }

    ElementCrestGraphic Crest(string name, Transform parent, Vector2 pos, float size, ElementCrestGraphic.ShapeKind kind, Color col)
    {
        var g = Rect(name, parent, new Vector2(.5f, .5f), pos, Vector2.one * size).gameObject.AddComponent<ElementCrestGraphic>();
        g.shape = kind;
        g.color = col;
        g.raycastTarget = false;
        return g;
    }

    Image Bar(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        var track = Box(name, parent, anchor, pos, size, new Color(.08f, .09f, .12f, .88f));
        var fill = Box("Fill", track.transform, new Vector2(0f, .5f), Vector2.zero, size, color);
        fill.rectTransform.pivot = new Vector2(0f, .5f);
        return fill;
    }

    static void SetBar(Image image, float amount, float width)
    {
        image.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width * Mathf.Clamp01(amount));
    }

    Button ResultButton(string name, Vector2 position, string label, UnityEngine.Events.UnityAction action)
    {
        var r = Rect(name, clearPanel, new Vector2(.5f, .5f), position, new Vector2(248f, 54f));
        var face = r.gameObject.AddComponent<ElementCrestGraphic>();
        face.shape = ElementCrestGraphic.ShapeKind.ChamferBox;
        face.cut = 10f;
        face.color = new Color(.14f, .17f, .23f, .96f);
        face.raycastTarget = true;

        var rim = Rect("Rim", r, new Vector2(.5f, .5f), Vector2.zero, new Vector2(248f, 54f)).gameObject.AddComponent<ElementCrestGraphic>();
        rim.shape = ElementCrestGraphic.ShapeKind.ChamferOutline;
        rim.cut = 10f;
        rim.stroke = 1.6f;
        rim.color = Gold;
        rim.raycastTarget = false;

        var button = r.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.transition = Selectable.Transition.None;
        var motion = r.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = face;
        motion.normal = new Color(.14f, .17f, .23f, .96f);
        motion.highlighted = new Color(.28f, .24f, .14f, 1f);
        motion.hoverScale = 1.05f;
        button.onClick.AddListener(action);
        Label("Label", r, new Vector2(.5f, .5f), Vector2.zero,
            new Vector2(220f, 50f), 21, White, TextAnchor.MiddleCenter, true, true).text = label;
        return button;
    }

    void Start()
    {
        latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        spawner = GetComponent<EnemySpawner>();

        var go = new GameObject("Battle HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        root = go.GetComponent<RectTransform>();

        BuildTopHealthAndObjective();
        BuildCoinCounter();
        BuildComboGuide();
        BuildHitComboCounter();
        BuildGenshinActionCluster();
        BuildResultPanel();
        PlayBattleHudIntro();
    }

    // 戦闘開始時：各HUD要素が最寄りの画面端から段差をつけて軽快に滑り込む
    void PlayBattleHudIntro()
    {
        var items = new System.Collections.Generic.List<RectTransform>();
        for (int i = 0; i < root.childCount; i++)
        {
            var child = root.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeSelf) continue;
            string n = child.name;
            if (n == "Combo" || n == "Reaction record" || n == "Tactical guide" ||
                n == "Boss health" || n == "Stage results" || n == "Battle banner" || n == "Wind buff")
                continue;
            items.Add(child);
        }
        UiMotion.StaggerIn(items, .06f, .028f, r => UiMotion.AnchorOffset(r, 64f), .36f, false);
    }

    void BuildTopHealthAndObjective()
    {
        // 左上：HPバー
        var hp = Rect("Health", root, new Vector2(0f, 1f), new Vector2(44f, -48f), new Vector2(520f, 48f));
        hp.pivot = new Vector2(0f, .5f);
        hpPanelRoot = hp;
        Box("HP label backing", hp, new Vector2(0f, .5f), new Vector2(78f, 0f), new Vector2(156f, 38f), new Color(.22f, .20f, .12f, .78f));
        hpLabel = Label("HP", hp, new Vector2(0f, .5f), new Vector2(78f, 0f), new Vector2(150f, 38f), 21, White);
        hpFill = Bar("Health bar", hp, new Vector2(0f, .5f), new Vector2(328f, 0f), new Vector2(320f, 14f), new Color(.38f, .95f, .24f));
        hpTrail = Box("Damage trail", hpFill.transform.parent, new Vector2(0f, .5f), Vector2.zero, new Vector2(320f, 14f), new Color(.88f, .56f, .26f));
        hpTrail.rectTransform.pivot = new Vector2(0f, .5f);
        hpTrail.transform.SetAsFirstSibling();
        Box("Gold health rule", hp, new Vector2(0f, .5f), new Vector2(328f, -14f), new Vector2(320f, 1.5f), new Color(.90f, .80f, .50f, .55f));
        buffsBg = Box("Wind buff", root, new Vector2(0f, 1f), new Vector2(44f, -98f), new Vector2(500f, 34f), new Color(.03f, .055f, .085f, .78f));
        buffsBg.rectTransform.pivot = new Vector2(0f, .5f);
        buffsBg.gameObject.SetActive(false);
        buffsLabel = Label("Wind buff text", buffsBg.transform, new Vector2(0f, .5f), new Vector2(12f, 0f), new Vector2(476f, 30f), 18, GoldBright, TextAnchor.MiddleLeft, false);
        buffsLabel.rectTransform.pivot = new Vector2(0f, .5f);

        // 上部中央：ウェーブ / エンドレス進捗
        var objective = Rect("Stage objective", root, new Vector2(.5f, 1f), new Vector2(0f, -54f), new Vector2(380f, 78f));
        Box("Objective backing", objective, new Vector2(.5f, .5f), Vector2.zero, new Vector2(380f, 78f), Dark);
        Box("Objective gold top", objective, new Vector2(.5f, 1f), new Vector2(0f, -1f), new Vector2(380f, 2f), Gold);
        waveLabel = Label("Wave count", objective, new Vector2(.5f, .5f), new Vector2(-88f, 10f), new Vector2(182f, 36f), 23, GoldBright, TextAnchor.MiddleCenter, false, true);
        killsLabel = Label("K.O. count", objective, new Vector2(.5f, .5f), new Vector2(92f, 10f), new Vector2(178f, 36f), 22, White, TextAnchor.MiddleCenter, false);
        objectiveFill = Bar("Stage progress", objective, new Vector2(.5f, .5f), new Vector2(0f, -20f), new Vector2(326f, 5f), Gold);

        // ボスHPバー
        bossPanel = Rect("Boss health", root, new Vector2(.5f, 1f), new Vector2(0f, -126f), new Vector2(540f, 48f));
        Box("Boss backing", bossPanel, new Vector2(.5f, .5f), Vector2.zero, new Vector2(540f, 48f), Dark);
        bossLabel = Label("Boss name", bossPanel, new Vector2(.5f, .5f), new Vector2(0f, 8f), new Vector2(500f, 28f), 20, White);
        bossFill = Bar("Boss HP", bossPanel, new Vector2(.5f, .5f), new Vector2(0f, -13f), new Vector2(505f, 7f), new Color(1f, .39f, .24f));
        bossPanel.gameObject.SetActive(false);

        // 戦術ガイド帯
        var guideBox = Box("Tactical guide", root, new Vector2(.5f, 1f), new Vector2(0f, -120f), new Vector2(860f, 38f), new Color(.035f, .055f, .095f, .88f));
        Box("Guide gold edge L", guideBox.transform, new Vector2(0f, .5f), new Vector2(2f, 0f), new Vector2(4f, 38f), Gold);
        Box("Guide gold edge R", guideBox.transform, new Vector2(1f, .5f), new Vector2(-2f, 0f), new Vector2(4f, 38f), Gold);
        guideGroup = guideBox.gameObject.AddComponent<CanvasGroup>();
        guideGroup.alpha = 0f;
        guideGroup.blocksRaycasts = false;
        guideLabel = Label("Guide text", guideBox.transform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(820f, 32f), 18, new Color(1f, .95f, .72f), TextAnchor.MiddleCenter, false);

        banner = Label("Battle banner", root, new Vector2(.5f, .5f), new Vector2(0f, 145f), new Vector2(1300f, 96f), 62, White, TextAnchor.MiddleCenter, true, true);
    }

    // 右上：獲得コインカウンター（「← タイトル」ボタンの左隣に十分な余白を取って配置）
    void BuildCoinCounter()
    {
        coinRoot = Rect("Coin Counter", root, new Vector2(1f, 1f), new Vector2(-348f, -44f), new Vector2(176f, 44f));
        var bg = coinRoot.gameObject.AddComponent<ElementCrestGraphic>();
        bg.shape = ElementCrestGraphic.ShapeKind.ChamferBox;
        bg.cut = 9f;
        bg.color = Dark;
        bg.raycastTarget = false;

        var rim = Rect("Coin Rim", coinRoot, new Vector2(.5f, .5f), Vector2.zero, new Vector2(176f, 44f)).gameObject.AddComponent<ElementCrestGraphic>();
        rim.shape = ElementCrestGraphic.ShapeKind.ChamferOutline;
        rim.cut = 9f;
        rim.stroke = 1.6f;
        rim.color = Gold;
        rim.raycastTarget = false;

        Crest("Coin Icon", coinRoot, new Vector2(-62f, 0f), 26f, ElementCrestGraphic.ShapeKind.CoinEmblem, GoldBright);
        coinCountLabel = Label("Coin Count", coinRoot, new Vector2(.5f, .5f), new Vector2(16f, 0f), new Vector2(112f, 34f), 24, GoldBright, TextAnchor.MiddleRight, false, true);
        coinCountLabel.text = "0";

        coinGainLabel = Label("Coin Gain Pop", coinRoot, new Vector2(.5f, .5f), new Vector2(-114f, 0f), new Vector2(64f, 28f), 19, new Color(1f, .96f, .58f, 0f), TextAnchor.MiddleRight, false, true);
        coinGainLabel.text = "+1";
    }

    // 左中段：常時表示コンボ＆属性反応ガイド（PSコントローラー配置デフォルト）
    void BuildComboGuide()
    {
        var panel = Rect("Combo Guide", root, new Vector2(0f, .5f), new Vector2(24f, 14f), new Vector2(320f, 228f));
        panel.pivot = new Vector2(0f, .5f);

        var bg = panel.gameObject.AddComponent<ElementCrestGraphic>();
        bg.shape = ElementCrestGraphic.ShapeKind.ChamferBox;
        bg.cut = 10f;
        bg.color = new Color(.030f, .048f, .085f, .86f);
        bg.raycastTarget = false;

        Box("Guide Spine", panel, new Vector2(0f, .5f), new Vector2(2f, 0f), new Vector2(3f, 206f), Gold);
        Box("Guide Rule", panel, new Vector2(.5f, 1f), new Vector2(0f, -34f), new Vector2(294f, 1.2f), new Color(.90f, .78f, .46f, .42f));

        comboGuideHeader = Label("Combo Header", panel, new Vector2(.5f, 1f), new Vector2(4f, -18f), new Vector2(296f, 24f), 15, GoldBright, TextAnchor.MiddleLeft, false, true);

        float[] rowY = { 56f, 19f, -18f, -55f, -90f };
        for (int i = 0; i < 5; i++)
        {
            guideRowBgs[i] = Box("Row Highlight " + i, panel, new Vector2(.5f, .5f), new Vector2(2f, rowY[i]), new Vector2(300f, 32f), Color.clear);
            guideKeys[i] = Label("Row Key " + i, panel, new Vector2(.5f, .5f), new Vector2(-78f, rowY[i]), new Vector2(138f, 28f), 15, GoldBright, TextAnchor.MiddleLeft, false);
            guideDescs[i] = Label("Row Desc " + i, panel, new Vector2(.5f, .5f), new Vector2(72f, rowY[i]), new Vector2(158f, 28f), 14, White, TextAnchor.MiddleLeft, false);
        }
    }

    void BuildHitComboCounter()
    {
        var combo = Rect("Combo", root, new Vector2(0f, 0f), new Vector2(44f, 102f), new Vector2(236f, 104f));
        combo.pivot = new Vector2(0f, .5f);
        comboGroup = combo.gameObject.AddComponent<CanvasGroup>();
        comboGroup.alpha = 0f;
        Box("Combo panel", combo, new Vector2(.5f, .5f), Vector2.zero, new Vector2(236f, 104f), DarkGlass);
        comboEdgeBar = Box("Combo gold edge", combo, new Vector2(0f, .5f), Vector2.zero, new Vector2(5f, 104f), Gold);
        comboRankLabel = Label("Combo rank", combo, new Vector2(.5f, 1f), new Vector2(8f, -18f), new Vector2(204f, 24f), 16, GoldBright, TextAnchor.MiddleLeft, false, true);
        comboLabel = Label("Hit count", combo, new Vector2(.5f, .5f), new Vector2(8f, -10f), new Vector2(204f, 70f), 50, White, TextAnchor.MiddleLeft, true, true);
    }

    // 右下：原神風・円形アクションボタン群（デフォルトPS配置：□通常 / △属性強 / ×回避 / ○必殺 / L1・R1属性切替）
    void BuildGenshinActionCluster()
    {
        // ① 通常攻撃（□）：右下の主円ボタン
        lightBtnRoot = BuildCircleActionButton("Action Light", new Vector2(-102f, 96f), 96f,
            ElementCrestGraphic.ShapeKind.SwordSlashIcon, White, "□", PsSquare,
            out lightRing, out _, out _);

        // ② 属性強攻撃 / 元素スキル（△）：通常攻撃の左上
        heavyBtnRoot = BuildCircleActionButton("Action Heavy", new Vector2(-202f, 174f), 84f,
            ElementCrestGraphic.ShapeKind.Fire, GoldBright, "△", PsTriangle,
            out heavyRing, out _, out heavyElementCrest);

        // ③ 回避 / ダッシュ（×）：通常攻撃の左隣
        dodgeBtnRoot = BuildCircleActionButton("Action Dodge", new Vector2(-216f, 72f), 74f,
            ElementCrestGraphic.ShapeKind.DodgeDashIcon, Silver, "×", PsCross,
            out dodgeRing, out dodgeDisc, out _);

        // ④ 必殺技 / 元素爆発（○）：通常攻撃の真上に鎮座するチャージ円環オーブ
        ultBtnRoot = Rect("Action Ultimate", root, new Vector2(1f, 0f), new Vector2(-98f, 226f), new Vector2(108f, 108f));
        ultReadyGlow = Ring("Ready aura", ultBtnRoot, 126f, new Color(1f, .76f, .24f, 0f), .09f);
        Ring("Ult outer rim", ultBtnRoot, 112f, new Color(.94f, .86f, .62f, .65f), .022f);
        Ring("Ult disc", ultBtnRoot, 104f, new Color(.03f, .048f, .085f, .92f), 1f);
        Ring("Ult track", ultBtnRoot, 100f, new Color(.20f, .26f, .35f, .85f), .10f);
        ultChargeRing = Ring("Ult charge fill", ultBtnRoot, 100f, Celadon, .10f);
        ultChargeRing.fill = 0f;
        ultInnerRing = Ring("Ult inner ring", ultBtnRoot, 76f, Gold, .03f);
        ultElementCrest = Crest("Ult Element Crest", ultBtnRoot, new Vector2(0f, 10f), 40f, ElementCrestGraphic.ShapeKind.Fire, GoldBright);
        ultChargeLabel = Label("Ult percent", ultBtnRoot, new Vector2(.5f, .5f), new Vector2(0f, -20f), new Vector2(78f, 24f), 17, White, TextAnchor.MiddleCenter, false, true);
        ultKeyLabel = BuildPsBadge(ultBtnRoot, new Vector2(36f, -36f), 32f, "○", PsCircle);

        // ⑤ 2属性オーブ切替（L1 / R1）：アクション弧の左側に並ぶ2つの元素紋章オーブ
        BattleLoadout.GetForScene(gameObject.scene.name, out var first, out var second);
        Element[] loadout = { first, second };
        for (int slot = 0; slot < 2; slot++)
        {
            Element elem = loadout[slot];
            Color tint = ElementUtil.GetColor(elem);
            Vector2 pos = new Vector2(slot == 0 ? -390f : -304f, 82f);
            var orb = Rect("Element Orb " + (slot + 1), root, new Vector2(1f, 0f), pos, new Vector2(74f, 74f));
            orbRoots[slot] = orb;
            orbDiscs[slot] = Ring("Orb Disc", orb, 72f, Dark, 1f);
            orbRings[slot] = Ring("Orb Ring", orb, 74f, tint, .07f);
            orbCrests[slot] = Crest("Orb Crest", orb, new Vector2(0f, 8f), 32f, ElementCrestGraphic.FromElement(elem), tint);
            orbNameLabels[slot] = Label("Orb Name", orb, new Vector2(.5f, .5f), new Vector2(0f, -15f), new Vector2(64f, 18f), 13, White, TextAnchor.MiddleCenter, false);
            BuildPsBadge(orb, new Vector2(0f, -42f), 26f, slot == 0 ? "L1" : "R1", Gold, 46f);
        }

        // 直近の反応記録ストリップ（2属性オーブの真上）
        var strip = Box("Reaction record", root, new Vector2(1f, 0f), new Vector2(-347f, 146f), new Vector2(218f, 36f), Dark);
        Box("Strip top gold", strip.transform, new Vector2(.5f, 1f), new Vector2(0f, -1f), new Vector2(218f, 1.5f), Gold);
        reactionStrip = strip.gameObject.AddComponent<CanvasGroup>();
        reactionStrip.alpha = 0f;
        reactionStrip.blocksRaycasts = false;
        openerCrest = Crest("Primer Icon", strip.transform, new Vector2(-88f, 0f), 20f, ElementCrestGraphic.ShapeKind.Fire, White);
        Crest("Arrow Icon", strip.transform, new Vector2(-64f, 0f), 16f, ElementCrestGraphic.ShapeKind.ArrowRight, GoldBright).rectTransform.sizeDelta = new Vector2(16f, 10f);
        finisherCrest = Crest("Finisher Icon", strip.transform, new Vector2(-40f, 0f), 20f, ElementCrestGraphic.ShapeKind.Wind, White);
        reactionName = Label("Reaction", strip.transform, new Vector2(.5f, .5f), new Vector2(36f, 0f), new Vector2(130f, 30f), 18, GoldBright, TextAnchor.MiddleLeft, false, true);
    }

    RectTransform BuildCircleActionButton(string name, Vector2 pos, float diameter, ElementCrestGraphic.ShapeKind iconKind,
        Color iconTint, string psGlyph, Color badgeColor, out BattleRingGraphic outerRing, out BattleRingGraphic disc, out ElementCrestGraphic icon)
    {
        var r = Rect(name, root, new Vector2(1f, 0f), pos, new Vector2(diameter, diameter));
        disc = Ring("Disc", r, diameter - 4f, new Color(.035f, .052f, .090f, .88f), 1f);
        outerRing = Ring("Outer Ring", r, diameter, new Color(.92f, .82f, .54f, .72f), .055f);
        Ring("Inner Filigree", r, diameter - 12f, new Color(1f, 1f, 1f, .16f), .02f);
        icon = Crest("Icon", r, new Vector2(0f, 2f), diameter * .48f, iconKind, iconTint);
        float offset = diameter * .34f;
        BuildPsBadge(r, new Vector2(offset, -offset), 30f, psGlyph, badgeColor);
        return r;
    }

    Text BuildPsBadge(Transform parent, Vector2 pos, float height, string glyph, Color ringColor, float customWidth = 0f)
    {
        float w = customWidth > 0f ? customWidth : height;
        var badge = Rect("PS Badge " + glyph, parent, new Vector2(.5f, .5f), pos, new Vector2(w, height));
        if (customWidth > 0f)
        {
            var bg = badge.gameObject.AddComponent<ElementCrestGraphic>();
            bg.shape = ElementCrestGraphic.ShapeKind.ChamferBox;
            bg.cut = 6f;
            bg.color = new Color(.04f, .06f, .11f, .96f);
            bg.raycastTarget = false;
            var rim = Rect("Rim", badge, new Vector2(.5f, .5f), Vector2.zero, new Vector2(w, height)).gameObject.AddComponent<ElementCrestGraphic>();
            rim.shape = ElementCrestGraphic.ShapeKind.ChamferOutline;
            rim.cut = 6f;
            rim.stroke = 1.6f;
            rim.color = ringColor;
            rim.raycastTarget = false;
        }
        else
        {
            Ring("Badge Disc", badge, height, new Color(.04f, .06f, .11f, .96f), 1f);
            Ring("Badge Rim", badge, height + 1f, ringColor, .11f);
        }
        var label = Label("Glyph", badge, new Vector2(.5f, .5f), Vector2.zero, new Vector2(w - 4f, height - 2f),
            customWidth > 0f ? 15 : 18, White, TextAnchor.MiddleCenter, false);
        label.font = UiLanguage.JapaneseFont;
        label.text = glyph;
        return label;
    }

    void BuildResultPanel()
    {
        clearPanel = Rect("Stage results", root, new Vector2(.74f, .5f), Vector2.zero, new Vector2(648f, 540f));
        clearGroup = clearPanel.gameObject.AddComponent<CanvasGroup>();
        clearGroup.alpha = 0f;
        clearGroup.blocksRaycasts = false;

        var face = Rect("Result backing", clearPanel, new Vector2(.5f, .5f), Vector2.zero, new Vector2(648f, 540f)).gameObject.AddComponent<ElementCrestGraphic>();
        face.shape = ElementCrestGraphic.ShapeKind.ChamferBox;
        face.cut = 16f;
        face.color = new Color(.045f, .055f, .085f, .95f);
        face.raycastTarget = false;

        var rim = Rect("Result rim", clearPanel, new Vector2(.5f, .5f), Vector2.zero, new Vector2(648f, 540f)).gameObject.AddComponent<ElementCrestGraphic>();
        rim.shape = ElementCrestGraphic.ShapeKind.ChamferOutline;
        rim.cut = 16f;
        rim.stroke = 2.2f;
        rim.color = Gold;
        rim.raycastTarget = false;

        Box("Gold rule", clearPanel, new Vector2(.5f, .5f), new Vector2(0f, 140f), new Vector2(548f, 2f), Gold);
        resultHeading = Label("Result heading", clearPanel, new Vector2(.5f, .5f), new Vector2(-62f, 196f), new Vector2(430f, 80f), 44, GoldBright, TextAnchor.MiddleLeft, true, true);

        // 右上：S / A / B / C ランクスタンプ
        rankStampRoot = Rect("Rank Stamp", clearPanel, new Vector2(.5f, .5f), new Vector2(218f, 196f), new Vector2(114f, 114f));
        Ring("Rank Disc", rankStampRoot, 108f, new Color(.07f, .085f, .13f, .95f), 1f);
        rankRing = Ring("Rank Ring", rankStampRoot, 114f, GoldBright, .08f);
        rankTitleLabel = Label("Rank Caption", rankStampRoot, new Vector2(.5f, .5f), new Vector2(0f, 34f), new Vector2(96f, 20f), 12, Silver, TextAnchor.MiddleCenter, false);
        rankTitleLabel.text = "RANK";
        rankLetterLabel = Label("Rank Letter", rankStampRoot, new Vector2(.5f, .5f), new Vector2(0f, -6f), new Vector2(96f, 76f), 58, GoldBright, TextAnchor.MiddleCenter, false, true);

        clearStats = Label("Stage stats", clearPanel, new Vector2(.5f, .5f), new Vector2(0f, -12f), new Vector2(548f, 272f), 20, White, TextAnchor.MiddleLeft, false);
        retryButton = ResultButton("Retry", new Vector2(-140f, -196f), "PLAY AGAIN  /  R", () => GameManager.Instance?.RestartBattle());
        ResultButton("Title", new Vector2(140f, -196f), "BACK TO TITLE", () => GameManager.Instance?.ReturnToTitle());
        clearPanel.gameObject.SetActive(false);
    }

    void Update()
    {
        if (root == null) return;
        if (player == null) player = FindFirstObjectByType<PlayerCombat>();
        var gm = GameManager.Instance;
        canvas.enabled = player != null && gm != null && !player.IsUltimateWindup;
        if (!canvas.enabled) return;

        if (gm.ResultVisible)
        {
            UpdateResultPanel(gm);
            return;
        }

        float dt = Time.unscaledDeltaTime;
        float blend = 1f - Mathf.Exp(-11f * dt);

        // HPバー（被弾時にDOTweenシェイク＋35%以下でクリムゾン警告脈動）
        if (lastPlayerHp >= 0f && player.Hp < lastPlayerHp - 0.5f && hpPanelRoot != null)
        {
            hpPanelRoot.DOKill(true);
            hpPanelRoot.anchoredPosition = new Vector2(44f, -48f);
            hpPanelRoot.DOShakeAnchorPos(.28f, new Vector2(14f, 5f), 26, 90f, false, true).SetUpdate(true);
        }
        lastPlayerHp = player.Hp;

        float hp = Mathf.Clamp01(player.Hp / Mathf.Max(1f, player.maxHp));
        displayedHp = Mathf.Lerp(displayedHp, hp, blend);
        trailingHp = Mathf.MoveTowards(trailingHp, hp, dt * .25f);
        SetBar(hpFill, displayedHp, 320f);
        SetBar(hpTrail, Mathf.Max(displayedHp, trailingHp), 320f);
        bool lowHp = !player.IsDead && hp <= .35f;
        float dangerPulse = lowHp ? (.5f + .5f * Mathf.Sin(Time.unscaledTime * 8f)) : 0f;
        hpFill.color = lowHp
            ? Color.Lerp(new Color(.96f, .20f, .18f), new Color(1f, .62f, .24f), dangerPulse)
            : (hp <= .6f ? new Color(.88f, .82f, .22f) : new Color(.38f, .95f, .24f));
        hpLabel.color = lowHp ? Color.Lerp(White, new Color(1f, .44f, .38f), dangerPulse) : White;
        hpLabel.text = lowHp
            ? $"⚠ {Mathf.CeilToInt(player.Hp)}/{Mathf.CeilToInt(player.maxHp)}"
            : "HP  " + Mathf.CeilToInt(player.Hp) + " / " + Mathf.CeilToInt(player.maxHp);

        // コインカウンター更新（取得時にDOTweenパンチ＋＋1ポップ）
        UpdateCoinCounter(gm, dt, blend);

        // ヒットコンボ数（DMC / ZZZ 風スタイリッシュランク昇格＋DOTweenパンチ＆微回転）
        float targetAlpha = gm.Combo > 1 && gm.ComboActive ? 1f : 0f;
        comboGroup.alpha = Mathf.MoveTowards(comboGroup.alpha, targetAlpha, dt * 5.5f);
        if (gm.Combo != previousCombo && gm.Combo > 1)
        {
            comboLabel.rectTransform.DOKill(true);
            comboLabel.rectTransform.localScale = Vector3.one;
            comboLabel.rectTransform.localRotation = Quaternion.identity;
            float punch = gm.Combo >= 50 ? .42f : gm.Combo >= 20 ? .34f : .26f;
            comboLabel.rectTransform.DOPunchScale(new Vector3(punch, punch * .65f, 0f), .22f, 6, .55f).SetUpdate(true);
            comboLabel.rectTransform.DOPunchRotation(new Vector3(0f, 0f, Random.Range(-6.5f, 6.5f)), .20f, 6, .5f).SetUpdate(true);
        }
        previousCombo = gm.Combo;

        Color rankCol = gm.Combo >= 80 ? new Color(1f, .32f, .24f)
            : gm.Combo >= 50 ? new Color(.82f, .44f, 1f)
            : gm.Combo >= 25 ? GoldBright
            : gm.Combo >= 10 ? new Color(.48f, .96f, 1f)
            : White;
        string rankTitle = gm.Combo >= 80 ? "SSS  GODLIKE!"
            : gm.Combo >= 50 ? "SS  STORM!"
            : gm.Combo >= 25 ? "S  SAVAGE!"
            : gm.Combo >= 10 ? "A  STYLISH"
            : "COMBO";
        if (comboRankLabel != null) { comboRankLabel.text = rankTitle; comboRankLabel.color = rankCol; }
        if (comboEdgeBar != null) comboEdgeBar.color = rankCol;
        comboLabel.color = Color.Lerp(White, rankCol, gm.Combo >= 10 ? .45f : 0f);
        comboLabel.text = gm.Combo + " <size=20>HIT</size>";

        // 上部ウェーブ / エンドレス進捗
        UpdateObjectiveBar(gm);

        // 原神風・円形アクションボタン群と2属性オーブ更新
        UpdateGenshinActionCluster(dt, blend);

        // 常時表示コンボ＆反応ガイド更新
        UpdateComboGuide();

        buffsLabel.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        if (player.InWindDomain)
        {
            buffsLabel.color = Celadon;
            buffsLabel.text = UiLanguage.Pick(
                $"✦ 風領域 強化中（ATK/速度+35%・移動+25%） {player.WindDomainRemaining:0.0}s",
                $"✦ WIND DOMAIN BUFF (ATK/SPD +35% · MOVE +25%) {player.WindDomainRemaining:0.0}s");
        }
        else if (player.HasWindDomain)
        {
            buffsLabel.color = GoldBright;
            buffsLabel.text = UiLanguage.Pick(
                $"↻ 風領域 展開中（エリア内で強化） {player.WindDomainRemaining:0.0}s",
                $"↻ WIND DOMAIN ACTIVE (Step inside to buff) {player.WindDomainRemaining:0.0}s");
        }
        else if (player.WindBuffRemaining > 0f)
        {
            buffsLabel.color = GoldBright;
            buffsLabel.text = UiLanguage.Pick(
                $"↻ 追い風加速  {player.WindBuffRemaining:0.0}s",
                $"↻ WIND MODE  {player.WindBuffRemaining:0.0}s");
        }
        else
        {
            buffsLabel.text = "";
        }
        if (buffsBg != null) buffsBg.gameObject.SetActive(!string.IsNullOrEmpty(buffsLabel.text));
        UpdateReactionStrip();
        UpdateTacticalGuide(dt);
        string bannerTxt = gm.BannerRemaining > 0f ? gm.BannerText : "";
        if (bannerTxt != lastBannerShown)
        {
            lastBannerShown = bannerTxt;
            if (!string.IsNullOrEmpty(bannerTxt))
            {
                banner.rectTransform.DOKill(true);
                banner.rectTransform.localScale = new Vector3(1.48f, .62f, 1f);
                banner.rectTransform.DOScale(Vector3.one, .30f).SetEase(DgEase.OutBack, 1.8f).SetUpdate(true);
            }
        }
        banner.text = bannerTxt;
    }

    void UpdateCoinCounter(GameManager gm, float dt, float blend)
    {
        if (coinRoot == null) return;
        if (gm.Coins != lastCoins)
        {
            if (lastCoins >= 0 && gm.Coins > lastCoins)
            {
                coinPopScale = 1.24f;
                coinGainAlpha = 1f;
                coinGainLabel.text = "+" + (gm.Coins - lastCoins);
                coinRoot.DOKill(true);
                coinRoot.localScale = Vector3.one;
                coinRoot.DOPunchScale(new Vector3(.16f, .16f, 0f), .22f, 6, .55f).SetUpdate(true);
            }
            lastCoins = gm.Coins;
            coinCountLabel.text = gm.Coins.ToString("N0");
        }
        coinPopScale = Mathf.Lerp(coinPopScale, 1f, blend);
        float popDiff = Mathf.Max(0f, coinPopScale - 1f);
        coinCountLabel.rectTransform.localScale = new Vector3(1f + popDiff * 1.15f, 1f + popDiff * .65f, 1f);

        if (coinGainAlpha > 0f)
        {
            coinGainAlpha = Mathf.MoveTowards(coinGainAlpha, 0f, dt * 1.9f);
            coinGainLabel.color = new Color(1f, .96f, .58f, Ease.OutQuad(coinGainAlpha));
            coinGainLabel.rectTransform.anchoredPosition = new Vector2(-116f, (1f - coinGainAlpha) * 14f);
        }
    }

    void UpdateObjectiveBar(GameManager gm)
    {
        var boss = Enemy.Boss;
        bool hasBoss = boss != null && !boss.IsDead;

        if (gm.IsEndless)
        {
            int phase = spawner != null ? spawner.EndlessPhase : 1;
            string timeStr = System.TimeSpan.FromSeconds(gm.ElapsedTime).ToString(@"mm\:ss");
            waveLabel.text = UiLanguage.Pick($"∞ フェーズ {phase}", $"∞ PHASE {phase}");
            waveLabel.color = Celadon;
            killsLabel.text = $"K.O. {gm.Kills}  ·  {timeStr}";
            float phaseProg = (gm.Kills % EnemySpawner.KillsPerEndlessPhase) / (float)EnemySpawner.KillsPerEndlessPhase;
            objectiveFill.color = Celadon;
            SetBar(objectiveFill, phaseProg, 326f);
        }
        else
        {
            int wave = spawner != null ? Mathf.Max(1, spawner.Wave) : 1;
            waveLabel.text = hasBoss ? UiLanguage.Pick("最終ボス", "FINAL BOSS") : UiLanguage.Pick($"ウェーブ {wave} / {EnemySpawner.WaveCount}", $"WAVE {wave} / {EnemySpawner.WaveCount}");
            waveLabel.color = GoldBright;
            killsLabel.text = $"K.O.  {gm.Kills} / {GameManager.KillGoal}";
            objectiveFill.color = Gold;
            SetBar(objectiveFill, gm.Kills / (float)GameManager.KillGoal, 326f);
        }

        bossPanel.gameObject.SetActive(hasBoss);
        if (hasBoss)
        {
            bossLabel.text = boss.IsBroken ? "BREAK!" : "STONE GUARDIAN";
            SetBar(bossFill, boss.Hp / Mathf.Max(1f, boss.maxHp), 505f);
        }
    }

    void UpdateGenshinActionCluster(float dt, float blend)
    {
        Color activeElemColor = ElementUtil.GetColor(player.CurrentElement);

        // □ 通常攻撃ボタンの押下ポップ（DOTween 弾性パンチ＋ジャスト回避後のカウンター脈動）
        bool counterReady = player.IsCounterReady;
        float counterPulse = counterReady ? (.55f + .45f * Mathf.Sin(Time.unscaledTime * 18f)) : 0f;
        if (player.LastLightAt > lastLightFlashAt + .01f)
        {
            lastLightFlashAt = player.LastLightAt;
            lightBtnRoot.DOKill(true);
            lightBtnRoot.localScale = Vector3.one;
            lightBtnRoot.DOPunchScale(Vector3.one * .18f, .18f, 6, .55f).SetUpdate(true);
        }
        float lightFlash = Mathf.Clamp01(1f - (Time.unscaledTime - player.LastLightAt) / .18f);
        lightRing.color = counterReady
            ? Color.Lerp(GoldBright, Color.white, counterPulse * .6f)
            : Color.Lerp(new Color(.92f, .82f, .54f, .72f), Color.white, lightFlash);

        // △ 属性強攻撃ボタン：現在の装備属性シンボルに連動＆DOTweenパンチ
        if (player.LastHeavyAt > lastHeavyFlashAt + .01f)
        {
            lastHeavyFlashAt = player.LastHeavyAt;
            heavyBtnRoot.DOKill(true);
            heavyBtnRoot.localScale = Vector3.one;
            heavyBtnRoot.DOPunchScale(Vector3.one * .24f, .22f, 6, .55f).SetUpdate(true);
        }
        float heavyFlash = Mathf.Clamp01(1f - (Time.unscaledTime - player.LastHeavyAt) / .24f);
        heavyElementCrest.SetElement(player.CurrentElement, Color.Lerp(activeElemColor, Color.white, heavyFlash * .4f + counterPulse * .4f));
        heavyRing.color = counterReady
            ? Color.Lerp(GoldBright, Color.white, counterPulse * .6f)
            : Color.Lerp(activeElemColor, Color.white, heavyFlash * .6f);

        // × 回避ボタン：回避中・クールタイム状態を反映
        bool dodgeReady = player.DodgeReadyNow;
        dodgeBtnRoot.localScale = Vector3.Lerp(dodgeBtnRoot.localScale, Vector3.one * (player.IsDodgingNow ? 1.14f : 1f), blend);
        dodgeRing.color = dodgeReady ? new Color(.58f, .86f, 1f, .82f) : new Color(.35f, .40f, .48f, .45f);
        dodgeDisc.color = dodgeReady ? new Color(.035f, .052f, .090f, .88f) : new Color(.02f, .03f, .05f, .60f);

        // ○ 必殺技（元素爆発）ボタン：100%到達の瞬間にDOTween大パンチ＆リング回転フラッシュ！
        float gauge = Mathf.Clamp01(player.Gauge / Mathf.Max(1f, player.maxGauge));
        bool ready = player.Gauge >= player.maxGauge;
        displayedCharge = ready ? 1f : Mathf.MoveTowards(displayedCharge, gauge, dt * (gauge < displayedCharge ? 5f : 2.2f));
        ultChargeRing.fill = displayedCharge;
        Color charged = new Color(1f, .76f, .24f);
        ultChargeRing.color = ready ? charged : activeElemColor;
        ultElementCrest.SetElement(player.CurrentElement, ready ? Color.Lerp(activeElemColor, Color.white, .35f) : Color.Lerp(activeElemColor, Silver, .35f));
        ultInnerRing.color = Color.Lerp(ultInnerRing.color, ready ? GoldBright : activeElemColor, blend);
        if (ready && !wasReady)
        {
            ultBtnRoot.DOKill(true);
            ultBtnRoot.localScale = Vector3.one;
            ultBtnRoot.DOPunchScale(Vector3.one * .34f, .38f, 8, .65f).SetUpdate(true);
            ultInnerRing.rectTransform.DOKill(true);
            ultInnerRing.rectTransform.DORotate(new Vector3(0f, 0f, -180f), .46f, RotateMode.FastBeyond360).SetEase(DgEase.OutBack).SetUpdate(true);
        }
        wasReady = ready;
        if (!DOTween.IsTweening(ultBtnRoot))
            ultBtnRoot.localScale = Vector3.Lerp(ultBtnRoot.localScale, Vector3.one * (ready ? 1f + Mathf.Sin(Time.unscaledTime * 5f) * .035f : 1f), blend);
        ultReadyGlow.color = new Color(charged.r, charged.g, charged.b, ready ? .45f + Mathf.Sin(Time.unscaledTime * 5.5f) * .18f : 0f);
        ultChargeLabel.text = ready ? "ULT!" : Mathf.FloorToInt(gauge * 100f) + "%";
        ultChargeLabel.color = ready ? GoldBright : White;
        ultKeyLabel.color = ready ? GoldBright : White;

        if (player.LastSwitchAt > lastSwitchFlashAt + .01f)
        {
            lastSwitchFlashAt = player.LastSwitchAt;
            var activeOrb = orbRoots[Mathf.Clamp(player.ActiveSlot, 0, 1)];
            if (activeOrb != null)
            {
                activeOrb.DOKill(true);
                activeOrb.DOPunchScale(Vector3.one * .24f, .22f, 6, .55f).SetUpdate(true);
            }
        }

        // L1 / R1 2属性オーブ切替（コンボ〆で特殊切替斬りが狙える瞬間は金色に脈動！）
        bool shiftReady = player.IsShiftSlashReady;
        float shiftPulse = shiftReady ? (.55f + .45f * Mathf.Sin(Time.unscaledTime * 16f)) : 0f;
        Element[] slots = { player.FirstElement, player.SecondElement };
        for (int i = 0; i < 2; i++)
        {
            bool active = i == player.ActiveSlot;
            bool shiftCue = shiftReady && !active;
            Color c = ElementUtil.GetColor(slots[i]);
            orbCrests[i].SetElement(slots[i], (active || shiftCue) ? Color.Lerp(c, Color.white, shiftCue ? shiftPulse * .4f : 0f) : Color.Lerp(c, Silver, .35f));
            Color targetRing = shiftCue ? Color.Lerp(GoldBright, Color.white, shiftPulse * .5f)
                : (active ? Color.Lerp(c, GoldBright, .35f) : new Color(c.r, c.g, c.b, .45f));
            orbRings[i].color = Color.Lerp(orbRings[i].color, targetRing, blend);
            orbDiscs[i].color = Color.Lerp(orbDiscs[i].color, active ? Color.Lerp(Dark, c, .32f) : (shiftCue ? Color.Lerp(Dark, Gold, .28f * shiftPulse) : Dark), blend);
            float targetScale = active ? 1.12f : (shiftCue ? 1.06f + shiftPulse * .10f : .94f);
            if (!DOTween.IsTweening(orbRoots[i]))
                orbRoots[i].localScale = Vector3.Lerp(orbRoots[i].localScale, Vector3.one * targetScale, blend);
            orbNameLabels[i].font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
            orbNameLabels[i].text = shiftCue ? UiLanguage.Pick("切替斬!", "SHIFT!") : UiLanguage.Translate(ElementUtil.GetLabel(slots[i]));
            orbNameLabels[i].color = shiftCue ? GoldBright : (active ? White : Silver);
        }
    }

    void UpdateComboGuide()
    {
        Font bodyFont = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        comboGuideHeader.font = UiLanguage.DisplayFont;
        comboGuideHeader.text = UiLanguage.Pick("✦ コンボ＆属性反応ガイド", "✦ COMBO & REACTION GUIDE");

        Element cur = player.CurrentElement;
        Element other = player.ActiveSlot == 0 ? player.SecondElement : player.FirstElement;
        bool sameBuild = player.FirstElement == player.SecondElement;
        string reactionTitle = ElementReactions.Name(cur, other);

        // 誰か1体でも刻印状態の敵がいれば反応行を強調する
        bool anyPrimed = false;
        for (int i = 0; i < Enemy.All.Count; i++)
        {
            if (Enemy.All[i] != null && Enemy.All[i].PrimedElement.HasValue) { anyPrimed = true; break; }
        }

        bool counterReady = player.IsCounterReady;
        string[] keys =
        {
            "□ → □ → □",
            "□ → □ → △",
            "□×3 → L1/R1",
            sameBuild ? "△ → △" : "△ → L1/R1",
            counterReady ? "□ / △" : "×回避 → □/△"
        };
        string[] descs =
        {
            UiLanguage.Pick("3段連撃（打上げ）", "3-Hit Launch Combo"),
            UiLanguage.Pick("属性フィニッシュ", "Elemental Finisher"),
            UiLanguage.Pick("特殊切替斬り！", "Shift Slash Attack!"),
            sameBuild
                ? UiLanguage.Pick($"{reactionTitle}（+35%）", $"{reactionTitle} (+35%)")
                : UiLanguage.Pick($"反応：{reactionTitle}", $"React: {reactionTitle}"),
            counterReady
                ? UiLanguage.Pick("★ カウンター反撃！", "★ COUNTER SLASH!")
                : UiLanguage.Pick("ジャスト回避反撃 / ○必殺", "Perfect Counter / ○ ULT")
        };

        int step = player.LightComboStep;
        bool shiftReady = player.IsShiftSlashReady;
        Color elemCol = ElementUtil.GetColor(cur);
        for (int i = 0; i < 5; i++)
        {
            guideKeys[i].font = bodyFont;
            guideDescs[i].font = bodyFont;
            guideKeys[i].text = keys[i];
            guideDescs[i].text = descs[i];

            bool highlight = (i == 0 && (step == 1 || step == 2))
                || (i == 1 && step == 2)
                || (i == 2 && shiftReady)
                || (i == 3 && anyPrimed)
                || (i == 4 && (counterReady || player.Gauge >= player.maxGauge));

            guideRowBgs[i].color = highlight
                ? ((i == 2 || i == 3) ? new Color(elemCol.r, elemCol.g, elemCol.b, .30f) : new Color(.98f, .84f, .38f, counterReady && i == 4 ? .42f : .22f))
                : Color.clear;
            guideKeys[i].color = highlight ? GoldBright : ((i == 2 || i == 3) ? Color.Lerp(elemCol, Color.white, .35f) : Gold);
            guideDescs[i].color = highlight ? White : Silver;
        }
    }

    void UpdateReactionStrip()
    {
        float age = Time.time - player.LastReactionAt;
        reactionStrip.alpha = Mathf.Clamp01((2.2f - age) / .35f);
        if (reactionStrip.alpha == 0f) return;
        Element opener = player.ReactionOpener, finisher = player.ReactionFinisher;
        if (shownReaction != player.LastReactionAt)
        {
            shownReaction = player.LastReactionAt;
            openerCrest.SetElement(opener, ElementUtil.GetColor(opener));
            finisherCrest.SetElement(finisher, ElementUtil.GetColor(finisher));
        }
        reactionName.font = UiLanguage.DisplayFont;
        reactionName.text = ElementReactions.Name(opener, finisher);
    }

    void UpdateTacticalGuide(float dt)
    {
        if (guideGroup == null) return;
        bool hasBoss = Enemy.Boss != null && !Enemy.Boss.IsDead;
        float remaining = guideUntil - Time.unscaledTime;
        float target = (!hasBoss && remaining > 0f && !string.IsNullOrEmpty(guideJa)) ? 1f : 0f;
        guideGroup.alpha = Mathf.MoveTowards(guideGroup.alpha, target, dt * 4.5f);
        if (guideGroup.alpha <= .01f) return;
        guideLabel.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        guideLabel.text = UiLanguage.Pick(guideJa, guideEn);
    }

    void UpdateResultPanel(GameManager gm)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            var child = root.GetChild(i);
            if (child != clearPanel) child.gameObject.SetActive(false);
        }
        if (!clearPanel.gameObject.activeSelf)
        {
            bool cleared = gm.State == GameManager.GameState.Cleared;
            clearPanel.anchorMin = clearPanel.anchorMax = new Vector2(cleared ? .74f : .5f, .5f);
            resultHeading.text = gm.IsEndless
                ? UiLanguage.Pick("エンドレス記録", "ENDLESS RESULT")
                : (cleared ? "STAGE CLEAR" : "GAME OVER");
            clearPanel.gameObject.SetActive(true);
            clearGroup.blocksRaycasts = true;
            UiSfx.Play(UiSfx.Kind.Open);
            UiEnterAnim.Get(clearPanel).PlayIn(0f, new Vector2(54f, 0f), .36f);
            if (rankStampRoot != null)
            {
                string rank = gm.FinalRank;
                Color rankCol = rank == "S" ? GoldBright : rank == "A" ? Celadon : rank == "B" ? new Color(.58f, .80f, 1f) : Silver;
                rankLetterLabel.text = rank;
                rankLetterLabel.color = rankCol;
                rankRing.color = rankCol;
                rankRing.SetVerticesDirty();
                rankStampRoot.DOKill(true);
                rankStampRoot.localScale = Vector3.one * 2.5f;
                rankStampRoot.DOScale(Vector3.one, .42f).SetDelay(.18f).SetEase(DgEase.OutBounce).SetUpdate(true);
                rankStampRoot.DOPunchRotation(new Vector3(0f, 0f, -14f), .38f, 6, .5f).SetDelay(.22f).SetUpdate(true);
            }
            if (EventSystem.current != null && !SettingsMenu.IsOpen)
            {
                EventSystem.current.sendNavigationEvents = true;
                retryButton.Select();
            }
        }
        clearGroup.alpha = Mathf.MoveTowards(clearGroup.alpha, 1f, Time.unscaledDeltaTime * 5f);
        clearStats.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        string timeText = System.TimeSpan.FromSeconds(gm.ClearTime).ToString(@"mm\:ss");
        string killsLine = gm.IsEndless
            ? UiLanguage.Pick($"撃破数　　　　　 {gm.Kills}（PHASE {(spawner != null ? spawner.EndlessPhase : 1)}）",
                              $"ENEMIES DEFEATED   {gm.Kills} (PHASE {(spawner != null ? spawner.EndlessPhase : 1)})")
            : UiLanguage.Pick($"撃破数　　　　　 {gm.Kills} / {GameManager.KillGoal}",
                              $"ENEMIES DEFEATED   {gm.Kills} / {GameManager.KillGoal}");
        int totalCoins = gm.Coins + gm.RankBonusCoins;
        clearStats.text =
            UiLanguage.Pick($"総合スコア　　　 {gm.FinalScore:N0} pts（ランク {gm.FinalRank}）",
                            $"TOTAL SCORE        {gm.FinalScore:N0} pts (RANK {gm.FinalRank})") + "\n\n" +
            UiLanguage.Pick($"クリア時間　　　 {timeText}", $"TIME               {timeText}") + "\n" +
            killsLine + "\n" +
            UiLanguage.Pick($"最大コンボ　　　 {gm.MaxCombo}　　ジャスト回避：{gm.PerfectDodges}回",
                            $"MAX COMBO          {gm.MaxCombo}     PERFECT DODGE: {gm.PerfectDodges}") + "\n\n" +
            UiLanguage.Pick($"獲得コイン　　　 {gm.Coins} ＋ ランク報酬 {gm.RankBonusCoins} ＝ 計 +{totalCoins}（魔剣強化へ貯蓄）",
                            $"COINS EARNED       {gm.Coins} + Rank Bonus {gm.RankBonusCoins} = +{totalCoins} (Banked)");
    }
}
