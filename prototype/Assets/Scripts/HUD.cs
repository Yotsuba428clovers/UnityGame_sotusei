using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using DG.Tweening;
using DgEase = DG.Tweening.Ease;

// 戦闘HUD（参考画像①準拠：Overwatch風斜めスラント幾何学・10分割白セグメントHPバー・下部中央刻み目ULTメーター・右上キル＆反応フィード）
public class HUD : MonoBehaviour
{
    public static HUD Instance { get; private set; }
    public Font font;

    PlayerCombat player;
    EnemySpawner spawner;
    Canvas canvas;
    RectTransform root;

    // 左下：キャラクター属性ポートレート・数値・10分割斜め白セグメントHPバー・勢い/風領域バー
    RectTransform hpPanelRoot;
    SegmentedHpBarGraphic hpSegmentedBar;
    BattleRingGraphic portraitOuterRing, portraitAuraRing;
    ElementCrestGraphic portraitCrest;
    Text hpCurrentLabel, hpMaxLabel, buffsLabel;
    Image buffsBg, momentumFill;
    float lastPlayerHp = -1f;

    // 左下上段：スタイリッシュコンボランク
    CanvasGroup comboGroup;
    Text comboLabel, comboRankLabel;
    Image comboEdgeBar;
    int previousCombo;

    // 上部中央：斜めシアン×クリムゾン進捗ピル（WAVE / タイマー / KILLS）＆ボスHP
    GameObject stageObjectiveRoot, trainingPillRoot;
    Text timerLabel, waveLabel, killsLabel, bossLabel, banner;
    Image objectiveFill, bossFill;
    RectTransform bossPanel;
    CanvasGroup guideGroup;
    Text guideLabel;
    string guideJa = "", guideEn = "", lastBannerShown = "";
    float guideUntil = float.NegativeInfinity;

    // 右上：コインカウンター＆Overwatch風キル・属性反応フィード（最大3行）
    RectTransform coinRoot;
    Text coinCountLabel, coinGainLabel;
    int lastCoins = -1;
    float coinPopScale = 1f, coinGainAlpha;
    readonly List<FeedItem> feedItems = new List<FeedItem>(4);
    RectTransform feedRoot;

    // 左中段：スリム操作ガイド
    GameObject comboGuideRoot;
    Text comboGuideHeader;
    readonly Text[] guideKeys = new Text[5];
    readonly Text[] guideDescs = new Text[5];
    readonly Image[] guideRowBgs = new Image[5];

    // 下部中央：刻み目付き大型円形 ULT メーター（参考画像①の中央74%ゲージ）
    RectTransform ultBtnRoot;
    CanvasGroup ultCenterGroup;
    RadialTickRingGraphic ultTickRing;
    BattleRingGraphic ultChargeRing, ultReadyGlow, ultInnerRing;
    ElementCrestGraphic ultElementCrest;
    Text ultChargeLabel, ultKeyLabel;

    // 右下：PSコントローラーのダイヤモンド配置（△上・□左・×下・○右）＋ L1・R1 円形属性オーブ
    RectTransform lightBtnRoot, heavyBtnRoot, dodgeBtnRoot, diamondUltRoot;
    CanvasGroup lightBtnGroup, heavyBtnGroup, dodgeBtnGroup, diamondUltGroup;
    BattleRingGraphic lightRing, heavyRing, dodgeRing, dodgeDisc, diamondUltRing, diamondUltChargeRing;
    ElementCrestGraphic heavyElementCrest, diamondUltCrest;
    readonly RectTransform[] orbRoots = new RectTransform[2];
    readonly CanvasGroup[] orbGroups = new CanvasGroup[2];
    readonly BattleRingGraphic[] orbDiscs = new BattleRingGraphic[2];
    readonly BattleRingGraphic[] orbRings = new BattleRingGraphic[2];
    readonly ElementCrestGraphic[] orbCrests = new ElementCrestGraphic[2];
    readonly Text[] orbNameLabels = new Text[2];

    // チュートリアル用ボタン強調オーバーレイ（パルス発光リング＋跳ねる誘導バッジ）
    public enum TutorialFocus { None, LightSquare, HeavyTriangle, DodgeCross, UltCircle, SwitchL1R1 }
    TutorialFocus tutorialFocus = TutorialFocus.None;
    string tutorialCallout = "";
    int tutorialStepNumber;
    int tutorialTotalSteps = 5;
    RectTransform spotlightRoot, spotlightCalloutRoot;
    BattleRingGraphic spotlightRingOuter, spotlightRingInner;
    Text spotlightCalloutText;

    // PSコントローラー準拠のボタンカラー
    static readonly Color PsTriangle = new Color(.30f, .92f, .68f, 1f);
    static readonly Color PsSquare = new Color(.94f, .52f, .78f, 1f);
    static readonly Color PsCross = new Color(.44f, .74f, 1f, 1f);
    static readonly Color PsCircle = new Color(1f, .46f, .42f, 1f);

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
    float lastLightFlashAt, lastHeavyFlashAt, lastSwitchFlashAt;
    bool wasReady;
    Font latinFont;

    // 参考画像①のクリーン＆ハイコントラスト配色（シアン×クリムゾン×アンバーゴールド×ピュアホワイト）
    static readonly Color OwCyan = new Color(.14f, .80f, .98f, 1f);
    static readonly Color OwRed = new Color(.94f, .19f, .31f, 1f);
    static readonly Color OwAmber = new Color(1f, .76f, .18f, 1f);
    static readonly Color OwGold = new Color(1f, .88f, .44f, 1f);
    static readonly Color OwWhite = new Color(.98f, .98f, .99f, 1f);
    static readonly Color OwSilver = new Color(.80f, .86f, .92f, 1f);
    static readonly Color OwDark = new Color(.06f, .085f, .135f, .88f);
    static readonly Color OwGlass = new Color(.05f, .075f, .12f, .76f);
    static readonly Color OwTileWhite = new Color(.95f, .97f, 1f, .92f);
    static readonly Color OwTileDark = new Color(.10f, .13f, .19f, .86f);
    static readonly Color OwEmerald = new Color(.36f, .96f, .74f, 1f);

    sealed class FeedItem
    {
        public RectTransform root;
        public CanvasGroup group;
        public float createdAt;
    }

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
        if (lightBtnRoot != null) lightBtnRoot.DOKill();
        if (heavyBtnRoot != null) heavyBtnRoot.DOKill();
    }

    public static void ShowTacticalGuide(string japanese, string english, float seconds)
    {
        var self = Instance;
        if (self == null) return;
        self.guideJa = japanese;
        self.guideEn = english;
        self.guideUntil = Time.unscaledTime + seconds;
    }

    // チュートリアル進行状況と「押してほしいボタン」の強調対象を設定
    public static void SetTutorialSpotlight(TutorialFocus focus, string callout, int stepNumber = 0, int totalSteps = 5)
    {
        var self = Instance;
        if (self == null) return;
        self.tutorialFocus = focus;
        self.tutorialCallout = callout ?? "";
        if (stepNumber > 0) self.tutorialStepNumber = stepNumber;
        if (totalSteps > 0) self.tutorialTotalSteps = totalSteps;
    }

    // 右上 Overwatch 風キル＆属性反応フィードへ1行追加
    public static void PushFeed(string tag, string message, Color accent)
    {
        var self = Instance;
        if (self == null || self.feedRoot == null) return;
        self.AddFeedEntry(tag, message, accent);
    }

    void AddFeedEntry(string tag, string message, Color accent)
    {
        while (feedItems.Count >= 3)
        {
            var old = feedItems[0];
            feedItems.RemoveAt(0);
            if (old.root != null) Destroy(old.root.gameObject);
        }

        var row = Rect("FeedRow", feedRoot, new Vector2(1f, 1f), new Vector2(80f, 0f), new Vector2(310f, 30f));
        row.pivot = new Vector2(1f, 1f);
        var cg = row.gameObject.AddComponent<CanvasGroup>();
        cg.alpha = 0f;

        var bg = Slant("Bg", row, Vector2.zero, new Vector2(310f, 30f), -8f, -8f, new Color(.06f, .09f, .15f, .84f));
        var accentBar = Slant("Accent", row, new Vector2(-148f, 0f), new Vector2(8f, 30f), -8f, -8f, accent);
        accentBar.raycastTarget = false;
        bg.raycastTarget = false;

        var tagTxt = Label("Tag", row, new Vector2(0f, .5f), new Vector2(74f, 0f), new Vector2(102f, 26f), 13, accent, TextAnchor.MiddleLeft, false, true);
        tagTxt.fontStyle = FontStyle.BoldAndItalic;
        tagTxt.text = tag;

        var msgTxt = Label("Msg", row, new Vector2(1f, .5f), new Vector2(-102f, 0f), new Vector2(186f, 26f), 14, OwWhite, TextAnchor.MiddleRight, false);
        msgTxt.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        msgTxt.text = message;

        var entry = new FeedItem { root = row, group = cg, createdAt = Time.unscaledTime };
        feedItems.Add(entry);
        LayoutFeedRows();

        row.DOAnchorPosX(0f, .22f).SetEase(DgEase.OutExpo).SetUpdate(true);
        cg.DOFade(1f, .16f).SetUpdate(true);
    }

    void LayoutFeedRows()
    {
        for (int i = 0; i < feedItems.Count; i++)
        {
            if (feedItems[i].root == null) continue;
            float targetY = -i * 35f;
            feedItems[i].root.DOAnchorPosY(targetY, .18f).SetEase(DgEase.OutQuad).SetUpdate(true);
        }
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

    SlantedPanelGraphic Slant(string name, Transform parent, Vector2 pos, Vector2 size, float leftSkew, float rightSkew, Color color,
        bool outline = false, float stroke = 2f)
    {
        var r = Rect(name, parent, new Vector2(.5f, .5f), pos, size);
        var g = r.gameObject.AddComponent<SlantedPanelGraphic>();
        g.leftSkew = leftSkew;
        g.rightSkew = rightSkew;
        g.color = color;
        g.outlineOnly = outline;
        g.stroke = stroke;
        g.raycastTarget = false;
        return g;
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
        shadow.effectColor = new Color(0f, 0f, 0f, .80f);
        shadow.effectDistance = new Vector2(1.4f, -1.4f);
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
        var track = Box(name, parent, anchor, pos, size, new Color(.08f, .10f, .15f, .86f));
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
        var face = r.gameObject.AddComponent<SlantedPanelGraphic>();
        face.leftSkew = -12f; face.rightSkew = -12f;
        face.color = new Color(.12f, .16f, .24f, .96f);
        face.raycastTarget = true;

        Slant("Rim", r, Vector2.zero, new Vector2(248f, 54f), -12f, -12f, OwCyan, true, 2f);

        var button = r.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.transition = Selectable.Transition.None;
        var motion = r.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = face;
        motion.normal = new Color(.12f, .16f, .24f, .96f);
        motion.highlighted = new Color(.16f, .44f, .62f, 1f);
        motion.hoverScale = 1.05f;
        button.onClick.AddListener(action);
        var txt = Label("Label", r, new Vector2(.5f, .5f), Vector2.zero,
            new Vector2(220f, 48f), 21, OwWhite, TextAnchor.MiddleCenter, true, true);
        txt.fontStyle = FontStyle.BoldAndItalic;
        txt.text = label;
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

        BuildTopSlantedHeader();
        BuildBottomLeftHealthUnit();
        BuildBottomCenterUltMeter();
        BuildBottomRightSkillDeck();
        BuildTopRightCoinAndFeed();
        BuildSlimComboGuide();
        BuildResultPanel();
        PlayBattleHudIntro();
    }

    void PlayBattleHudIntro()
    {
        var items = new List<RectTransform>();
        for (int i = 0; i < root.childCount; i++)
        {
            var child = root.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeSelf) continue;
            string n = child.name;
            if (n == "Combo" || n == "Reaction record" || n == "Tactical guide" ||
                n == "Boss health" || n == "Stage results" || n == "Battle banner" || n == "Wind buff" || n == "KillFeed")
                continue;
            items.Add(child);
        }
        UiMotion.StaggerIn(items, .05f, .028f, r => UiMotion.AnchorOffset(r, 56f), .34f, false);
    }

    // ① 上部中央：アクションRPG準拠のクリーンな進捗バー（WAVE ｜ タイマー ｜ KILLS）※KO表記撤去
    void BuildTopSlantedHeader()
    {
        var header = Rect("Stage objective", root, new Vector2(.5f, 1f), new Vector2(0f, -44f), new Vector2(468f, 54f));
        stageObjectiveRoot = header.gameObject;

        // 左：シアン斜めブロック（WAVE / PHASE）
        var leftBlock = Slant("Wave Slant", header, new Vector2(-128f, 0f), new Vector2(180f, 36f), 12f, -10f, OwCyan);
        leftBlock.useHorizontalGradient = true;
        leftBlock.rightColor = new Color(.06f, .54f, .90f, .96f);
        waveLabel = Label("Wave count", header, new Vector2(.5f, .5f), new Vector2(-130f, 0f), new Vector2(158f, 32f), 18, OwWhite, TextAnchor.MiddleCenter, false, true);
        waveLabel.fontStyle = FontStyle.BoldAndItalic;

        // 右：クリムゾン斜めブロック（撃破進捗 KILLS）
        var rightBlock = Slant("Kill Slant", header, new Vector2(128f, 0f), new Vector2(180f, 36f), -10f, 12f, OwRed);
        rightBlock.useHorizontalGradient = true;
        rightBlock.rightColor = new Color(.74f, .10f, .24f, .96f);
        killsLabel = Label("Kills count", header, new Vector2(.5f, .5f), new Vector2(130f, 0f), new Vector2(158f, 32f), 17, OwWhite, TextAnchor.MiddleCenter, false, true);
        killsLabel.fontStyle = FontStyle.BoldAndItalic;

        // 中央：暗い斜めタイマーコア（00:00）
        Slant("Center Core", header, Vector2.zero, new Vector2(96f, 40f), -10f, -10f, new Color(.04f, .06f, .11f, .96f));
        Slant("Center Rim", header, Vector2.zero, new Vector2(96f, 40f), -10f, -10f, new Color(1f, 1f, 1f, .42f), true, 1.5f);
        timerLabel = Label("Timer", header, new Vector2(.5f, .5f), Vector2.zero, new Vector2(84f, 30f), 17, OwWhite, TextAnchor.MiddleCenter, false, true);
        timerLabel.fontStyle = FontStyle.BoldAndItalic;
        timerLabel.text = "00:00";

        // 細い進捗バー
        objectiveFill = Bar("Stage progress", header, new Vector2(.5f, .5f), new Vector2(0f, -24f), new Vector2(360f, 4f), OwCyan);

        // チュートリアル専用の超ミニマル上部ピル（重複STEPや不要なKOを一切出さない）
        var trPill = Rect("Training Pill", root, new Vector2(.5f, 1f), new Vector2(0f, -36f), new Vector2(228f, 30f));
        Slant("TrBg", trPill, Vector2.zero, new Vector2(228f, 30f), -10f, -10f, new Color(.04f, .07f, .12f, .86f));
        Slant("TrRim", trPill, Vector2.zero, new Vector2(228f, 30f), -10f, -10f, OwEmerald, true, 1.4f);
        var trTxt = Label("TrTxt", trPill, new Vector2(.5f, .5f), Vector2.zero, new Vector2(204f, 24f), 13, OwEmerald, TextAnchor.MiddleCenter, false, true);
        trTxt.fontStyle = FontStyle.BoldAndItalic;
        trTxt.text = "TRAINING MODE";
        trainingPillRoot = trPill.gameObject;
        trainingPillRoot.SetActive(false);

        // ボスHPバー
        bossPanel = Rect("Boss health", root, new Vector2(.5f, 1f), new Vector2(0f, -108f), new Vector2(540f, 44f));
        Slant("Boss bg", bossPanel, Vector2.zero, new Vector2(540f, 44f), 14f, 14f, OwDark);
        Slant("Boss rim", bossPanel, Vector2.zero, new Vector2(540f, 44f), 14f, 14f, OwRed, true, 1.8f);
        bossLabel = Label("Boss name", bossPanel, new Vector2(.5f, .5f), new Vector2(0f, 8f), new Vector2(480f, 24f), 18, OwWhite, TextAnchor.MiddleCenter, true, true);
        bossLabel.fontStyle = FontStyle.BoldAndItalic;
        bossFill = Bar("Boss HP", bossPanel, new Vector2(.5f, .5f), new Vector2(0f, -11f), new Vector2(466f, 7f), OwRed);
        bossPanel.gameObject.SetActive(false);

        // 戦術ガイド帯（視界を遮らないスリム幅 600px）
        var guideBox = Rect("Tactical guide", root, new Vector2(.5f, 1f), new Vector2(0f, -96f), new Vector2(600f, 32f));
        Slant("Guide bg", guideBox, Vector2.zero, new Vector2(600f, 32f), 10f, 10f, new Color(.04f, .07f, .12f, .86f));
        Slant("Guide left", guideBox, new Vector2(-294f, 0f), new Vector2(7f, 32f), 10f, 10f, OwCyan);
        guideGroup = guideBox.gameObject.AddComponent<CanvasGroup>();
        guideGroup.alpha = 0f;
        guideGroup.blocksRaycasts = false;
        guideLabel = Label("Guide text", guideBox, new Vector2(.5f, .5f), Vector2.zero, new Vector2(560f, 26f), 15, new Color(.94f, .98f, 1f), TextAnchor.MiddleCenter, false);

        banner = Label("Battle banner", root, new Vector2(.5f, .5f), new Vector2(0f, 155f), new Vector2(1280f, 92f), 60, OwWhite, TextAnchor.MiddleCenter, true, true);
        banner.fontStyle = FontStyle.BoldAndItalic;
    }

    // ② 左下：ポートレート紋章＋数値＋10分割白セグメントHPバー＋勢いゲージ＋コンボランク
    void BuildBottomLeftHealthUnit()
    {
        hpPanelRoot = Rect("Health", root, new Vector2(0f, 0f), new Vector2(42f, 52f), new Vector2(430f, 108f));
        hpPanelRoot.pivot = new Vector2(0f, 0f);

        // 左端の円形ヒロイン紋章（炎アイコン重複を避け、剣×メダリオン専用クレスト＋属性オーラ枠）
        var port = Rect("Portrait", hpPanelRoot, new Vector2(0f, .5f), new Vector2(54f, 0f), new Vector2(94f, 94f));
        portraitAuraRing = Ring("Portrait Aura", port, 104f, new Color(.14f, .80f, .98f, .42f), .10f);
        Ring("Portrait Disc", port, 90f, new Color(.05f, .08f, .14f, .95f), 1f);
        portraitOuterRing = Ring("Portrait Rim", port, 94f, OwCyan, .065f);
        Crest("Portrait Seal", port, Vector2.zero, 62f, ElementCrestGraphic.ShapeKind.MedallionSeal, new Color(1f, 1f, 1f, .24f));
        portraitCrest = Crest("Portrait Crest", port, Vector2.zero, 40f, ElementCrestGraphic.ShapeKind.SwordSlashIcon, OwWhite);

        // HP数値（明るい床でも埋もれない強シャドウ付き）
        hpCurrentLabel = Label("HP Current", hpPanelRoot, new Vector2(0f, .5f), new Vector2(174f, 24f), new Vector2(126f, 44f), 36, OwWhite, TextAnchor.MiddleLeft, true, true);
        hpCurrentLabel.fontStyle = FontStyle.BoldAndItalic;
        hpMaxLabel = Label("HP Max", hpPanelRoot, new Vector2(0f, .5f), new Vector2(246f, 18f), new Vector2(96f, 26f), 18, new Color(.90f, .94f, .98f, 1f), TextAnchor.MiddleLeft, true, true);
        hpMaxLabel.fontStyle = FontStyle.Italic;

        // 10分割斜めカット・純白セグメントHPバー（参考画像①の中核パーツ！）
        var segGo = Rect("Segmented HP", hpPanelRoot, new Vector2(0f, .5f), new Vector2(256f, -9f), new Vector2(288f, 19f));
        hpSegmentedBar = segGo.gameObject.AddComponent<SegmentedHpBarGraphic>();
        hpSegmentedBar.segments = 10;
        hpSegmentedBar.gap = 4.2f;
        hpSegmentedBar.slant = 7.5f;
        hpSegmentedBar.raycastTarget = false;

        // 下段の細いシアン／エメラルド勢いバー（風領域やコンボの熱量バー）
        momentumFill = Bar("Momentum Bar", hpPanelRoot, new Vector2(0f, .5f), new Vector2(248f, -28f), new Vector2(272f, 5f), OwCyan);

        // 風領域強化バッジ（HPユニットの上）
        buffsBg = Box("Wind buff", root, new Vector2(0f, 0f), new Vector2(44f, 174f), new Vector2(430f, 30f), new Color(.04f, .10f, .12f, .82f));
        buffsBg.rectTransform.pivot = new Vector2(0f, .5f);
        buffsBg.gameObject.SetActive(false);
        buffsLabel = Label("Wind buff text", buffsBg.transform, new Vector2(0f, .5f), new Vector2(12f, 0f), new Vector2(408f, 26f), 15, OwEmerald, TextAnchor.MiddleLeft, false);
        buffsLabel.rectTransform.pivot = new Vector2(0f, .5f);

        // スタイリッシュコンボカウンター（左下HPの上・邪魔にならないコンパクト幅）
        var combo = Rect("Combo", root, new Vector2(0f, 0f), new Vector2(44f, 232f), new Vector2(226f, 88f));
        combo.pivot = new Vector2(0f, .5f);
        comboGroup = combo.gameObject.AddComponent<CanvasGroup>();
        comboGroup.alpha = 0f;
        Slant("Combo panel", combo, Vector2.zero, new Vector2(226f, 88f), -12f, -12f, OwGlass);
        comboEdgeBar = Box("Combo edge", combo, new Vector2(0f, .5f), new Vector2(8f, 0f), new Vector2(5f, 82f), OwCyan);
        comboRankLabel = Label("Combo rank", combo, new Vector2(.5f, 1f), new Vector2(10f, -16f), new Vector2(194f, 22f), 15, OwAmber, TextAnchor.MiddleLeft, false, true);
        comboRankLabel.fontStyle = FontStyle.BoldAndItalic;
        comboLabel = Label("Hit count", combo, new Vector2(.5f, .5f), new Vector2(10f, -8f), new Vector2(194f, 60f), 46, OwWhite, TextAnchor.MiddleLeft, true, true);
        comboLabel.fontStyle = FontStyle.BoldAndItalic;
    }

    // ③ 下部中央：36目盛り大型円形 ULT チャージメーター（ゲージ表示専用・○バッジ重複撤去＆下端42px安全余白）
    void BuildBottomCenterUltMeter()
    {
        ultBtnRoot = Rect("Action Ultimate", root, new Vector2(.5f, 0f), new Vector2(0f, 98f), new Vector2(114f, 114f));
        ultCenterGroup = ultBtnRoot.gameObject.AddComponent<CanvasGroup>();
        ultReadyGlow = Ring("Ready aura", ultBtnRoot, 130f, new Color(1f, .76f, .18f, 0f), .10f);
        Ring("Ult backing disc", ultBtnRoot, 104f, new Color(.045f, .072f, .125f, .88f), 1f);

        var tickGo = Rect("Ult ticks", ultBtnRoot, new Vector2(.5f, .5f), Vector2.zero, Vector2.one * 112f);
        ultTickRing = tickGo.gameObject.AddComponent<RadialTickRingGraphic>();
        ultTickRing.tickCount = 36;
        ultTickRing.tickLengthRatio = .14f;
        ultTickRing.tickWidth = 2.4f;
        ultTickRing.raycastTarget = false;

        Ring("Ult track", ultBtnRoot, 90f, new Color(1f, 1f, 1f, .14f), .11f);
        ultChargeRing = Ring("Ult charge fill", ultBtnRoot, 90f, OwAmber, .11f);
        ultChargeRing.fill = 0f;
        ultInnerRing = Ring("Ult inner ring", ultBtnRoot, 70f, new Color(1f, 1f, 1f, .38f), .035f);

        // 必殺専用メダリオン紋章（炎アイコン重複を解消）
        ultElementCrest = Crest("Ult Nova Crest", ultBtnRoot, new Vector2(0f, 22f), 22f, ElementCrestGraphic.ShapeKind.MedallionSeal, OwGold);
        ultChargeLabel = Label("Ult percent", ultBtnRoot, new Vector2(.5f, .5f), new Vector2(0f, -4f), new Vector2(78f, 34f), 25, OwWhite, TextAnchor.MiddleCenter, false, true);
        ultChargeLabel.fontStyle = FontStyle.BoldAndItalic;

        // 役割を明示する極小キャプション（○ボタンバッジは右下PSダイヤモンドへ1本化！）
        ultKeyLabel = Label("Ult Sub", ultBtnRoot, new Vector2(.5f, .5f), new Vector2(0f, -26f), new Vector2(74f, 16f), 10, OwSilver, TextAnchor.MiddleCenter, false, true);
        ultKeyLabel.text = "ULTIMATE";
    }

    // ④ 右下：PSコントローラーのダイヤモンド配置（△上・□左・×下・○右）＋ L1・R1 2属性オーブ（四辺42px安全余白）
    void BuildBottomRightSkillDeck()
    {
        // PSダイヤモンド中心 (-184, 166)、半径 76px で4ボタンを美しく菱形配置（下端・右端42px以上の安全余白確保）
        // 上：△ 属性強攻撃（固有の衝撃ダイヤ枠＋現在属性カラーで他ボタンと明確に差別化）
        heavyBtnRoot = BuildPsCircleButton("Action Heavy", new Vector2(-184f, 242f), 80f,
            ElementCrestGraphic.ShapeKind.Fire, OwWhite, "△", PsTriangle,
            out heavyRing, out _, out heavyElementCrest, out heavyBtnGroup);
        var heavyDiamondFrame = Rect("Heavy Core Frame", heavyBtnRoot, new Vector2(.5f, .5f), new Vector2(0f, 2f), new Vector2(46f, 46f));
        heavyDiamondFrame.localEulerAngles = new Vector3(0f, 0f, 45f);
        var hRim = heavyDiamondFrame.gameObject.AddComponent<ElementCrestGraphic>();
        hRim.shape = ElementCrestGraphic.ShapeKind.ChamferOutline;
        hRim.cut = 4f; hRim.stroke = 2f; hRim.color = new Color(1f, 1f, 1f, .55f); hRim.raycastTarget = false;

        // 左：□ 通常攻撃（剣アイコン）
        lightBtnRoot = BuildPsCircleButton("Action Light", new Vector2(-262f, 166f), 84f,
            ElementCrestGraphic.ShapeKind.SwordSlashIcon, OwWhite, "□", PsSquare,
            out lightRing, out _, out _, out lightBtnGroup);

        // 下：× 回避 / ダッシュ（>> アイコン）
        dodgeBtnRoot = BuildPsCircleButton("Action Dodge", new Vector2(-184f, 90f), 74f,
            ElementCrestGraphic.ShapeKind.DodgeDashIcon, OwSilver, "×", PsCross,
            out dodgeRing, out dodgeDisc, out _, out dodgeBtnGroup);

        // 右：○ 必殺技トリガー（固有の超新星メダリオン紋章＋未満タン時は暗転し、100%で発光解放！）
        diamondUltRoot = BuildPsCircleButton("Action Ult Link", new Vector2(-106f, 166f), 78f,
            ElementCrestGraphic.ShapeKind.MedallionSeal, OwGold, "○", PsCircle,
            out diamondUltRing, out _, out diamondUltCrest, out diamondUltGroup);
        diamondUltChargeRing = Ring("Diamond Ult Fill", diamondUltRoot, 74f, OwAmber, .095f);
        diamondUltChargeRing.fill = 0f;

        // 左隣：L1 / R1 2属性オーブ（装備中＝1.14x強調 / 待機中＝暗転縮小で一目で判別可能）
        BattleLoadout.GetForScene(gameObject.scene.name, out var first, out var second);
        Element[] loadout = { first, second };
        for (int slot = 0; slot < 2; slot++)
        {
            Element elem = loadout[slot];
            Color tint = ElementUtil.GetColor(elem);
            Vector2 pos = new Vector2(slot == 0 ? -462f : -374f, 118f);
            var orb = Rect("Element Orb " + (slot + 1), root, new Vector2(1f, 0f), pos, new Vector2(72f, 72f));
            orbRoots[slot] = orb;
            orbGroups[slot] = orb.gameObject.AddComponent<CanvasGroup>();
            orbDiscs[slot] = Ring("Orb Disc", orb, 70f, new Color(.04f, .06f, .10f, .92f), 1f);
            orbRings[slot] = Ring("Orb Ring", orb, 72f, tint, .08f);
            orbCrests[slot] = Crest("Orb Crest", orb, new Vector2(0f, 4f), 32f, ElementCrestGraphic.FromElement(elem), tint);
            orbNameLabels[slot] = Label("Orb Name", orb, new Vector2(.5f, .5f), new Vector2(0f, -66f), new Vector2(76f, 18f), 12, OwWhite, TextAnchor.MiddleCenter, true);
            BuildPsShoulderBadge(orb, new Vector2(0f, -44f), 46f, 22f, slot == 0 ? "L1" : "R1", OwGold);
        }

        // 直近の反応記録ストリップ（L1/R1オーブの真上）
        var strip = Rect("Reaction record", root, new Vector2(1f, 0f), new Vector2(-418f, 186f), new Vector2(220f, 34f));
        Slant("Strip bg", strip, Vector2.zero, new Vector2(220f, 34f), -10f, -10f, OwDark);
        Slant("Strip top", strip, new Vector2(0f, 16f), new Vector2(220f, 2f), -10f, -10f, OwCyan);
        reactionStrip = strip.gameObject.AddComponent<CanvasGroup>();
        reactionStrip.alpha = 0f;
        reactionStrip.blocksRaycasts = false;
        openerCrest = Crest("Primer Icon", strip, new Vector2(-84f, 0f), 19f, ElementCrestGraphic.ShapeKind.Fire, OwWhite);
        Crest("Arrow Icon", strip, new Vector2(-60f, 0f), 15f, ElementCrestGraphic.ShapeKind.ArrowRight, OwAmber).rectTransform.sizeDelta = new Vector2(15f, 10f);
        finisherCrest = Crest("Finisher Icon", strip, new Vector2(-36f, 0f), 19f, ElementCrestGraphic.ShapeKind.Wind, OwWhite);
        reactionName = Label("Reaction", strip, new Vector2(.5f, .5f), new Vector2(38f, 0f), new Vector2(132f, 28f), 17, OwGold, TextAnchor.MiddleLeft, false, true);

        // チュートリアル用ボタン強調リング＆高コントラスト密着誘導バッジ
        spotlightRoot = Rect("Tutorial Button Spotlight", root, new Vector2(.5f, .5f), Vector2.zero, new Vector2(128f, 128f));
        spotlightRingOuter = Ring("Spotlight Outer", spotlightRoot, 124f, OwGold, .07f);
        spotlightRingInner = Ring("Spotlight Inner", spotlightRoot, 104f, OwCyan, .06f);

        // 濃紺背景＋シアン2.2px枠＋純白Bold文字で圧倒的なコントラストを確保し、対象ボタン直上に密着配置
        spotlightCalloutRoot = Rect("Spotlight Callout", spotlightRoot, new Vector2(.5f, .5f), new Vector2(0f, 82f), new Vector2(196f, 38f));
        Slant("CallBg", spotlightCalloutRoot, Vector2.zero, new Vector2(196f, 38f), -10f, -10f, new Color(.035f, .075f, .135f, .96f)).raycastTarget = false;
        Slant("CallRim", spotlightCalloutRoot, Vector2.zero, new Vector2(196f, 38f), -10f, -10f, OwCyan, true, 2.2f).raycastTarget = false;
        Slant("CallTail", spotlightCalloutRoot, new Vector2(0f, -24f), new Vector2(18f, 11f), 9f, 9f, OwCyan).raycastTarget = false;
        spotlightCalloutText = Label("CallText", spotlightCalloutRoot, new Vector2(.5f, .5f), Vector2.zero, new Vector2(182f, 28f), 17, OwWhite, TextAnchor.MiddleCenter, true, true);
        spotlightCalloutText.fontStyle = FontStyle.Bold;
        spotlightRoot.gameObject.SetActive(false);
    }

    RectTransform BuildPsCircleButton(string name, Vector2 pos, float diameter, ElementCrestGraphic.ShapeKind iconKind,
        Color iconTint, string psGlyph, Color badgeColor, out BattleRingGraphic outerRing, out BattleRingGraphic disc,
        out ElementCrestGraphic icon, out CanvasGroup group)
    {
        var r = Rect(name, root, new Vector2(1f, 0f), pos, new Vector2(diameter, diameter));
        group = r.gameObject.AddComponent<CanvasGroup>();
        disc = Ring("Disc", r, diameter - 4f, new Color(.04f, .06f, .105f, .90f), 1f);
        outerRing = Ring("Outer Ring", r, diameter, Color.Lerp(badgeColor, OwWhite, .25f), .06f);
        Ring("Inner Rim", r, diameter - 12f, new Color(1f, 1f, 1f, .16f), .022f);
        icon = Crest("Icon", r, new Vector2(0f, 2f), diameter * .46f, iconKind, iconTint);

        float offset = diameter * .35f;
        var badge = Rect("PS Badge " + psGlyph, r, new Vector2(.5f, .5f), new Vector2(offset, -offset), new Vector2(29f, 29f));
        Ring("Badge Disc", badge, 28f, new Color(.04f, .06f, .11f, .96f), 1f);
        Ring("Badge Rim", badge, 30f, badgeColor, .12f);
        var txt = Label("Glyph", badge, new Vector2(.5f, .5f), Vector2.zero, new Vector2(26f, 26f), 16, OwWhite, TextAnchor.MiddleCenter, false);
        txt.font = UiLanguage.JapaneseFont;
        txt.text = psGlyph;
        return r;
    }

    void BuildPsShoulderBadge(Transform parent, Vector2 pos, float width, float height, string glyph, Color rimColor)
    {
        var r = Rect("Shoulder " + glyph, parent, new Vector2(.5f, .5f), pos, new Vector2(width, height));
        Slant("Bg", r, Vector2.zero, new Vector2(width, height), -6f, -6f, new Color(.04f, .06f, .11f, .95f));
        Slant("Rim", r, Vector2.zero, new Vector2(width, height), -6f, -6f, rimColor, true, 1.4f);
        var txt = Label("Glyph", r, new Vector2(.5f, .5f), Vector2.zero, new Vector2(width - 4f, height - 2f), 13, OwWhite, TextAnchor.MiddleCenter, false, true);
        txt.text = glyph;
    }

    // ⑤ 右上：斜めコインバー＋Overwatch風キル＆属性反応フィード
    void BuildTopRightCoinAndFeed()
    {
        coinRoot = Rect("Coin Counter", root, new Vector2(1f, 1f), new Vector2(-116f, -42f), new Vector2(174f, 38f));
        Slant("Coin Bg", coinRoot, Vector2.zero, new Vector2(174f, 38f), 10f, 10f, OwDark);
        Slant("Coin Rim", coinRoot, Vector2.zero, new Vector2(174f, 38f), 10f, 10f, OwAmber, true, 1.6f);
        Crest("Coin Icon", coinRoot, new Vector2(-58f, 0f), 22f, ElementCrestGraphic.ShapeKind.CoinEmblem, OwGold);
        coinCountLabel = Label("Coin Count", coinRoot, new Vector2(.5f, .5f), new Vector2(16f, 0f), new Vector2(108f, 30f), 22, OwGold, TextAnchor.MiddleRight, false, true);
        coinCountLabel.fontStyle = FontStyle.BoldAndItalic;
        coinCountLabel.text = "0";
        coinGainLabel = Label("Coin Gain Pop", coinRoot, new Vector2(.5f, .5f), new Vector2(-114f, 0f), new Vector2(60f, 26f), 18, new Color(1f, .96f, .58f, 0f), TextAnchor.MiddleRight, false, true);
        coinGainLabel.text = "+1";

        feedRoot = Rect("KillFeed", root, new Vector2(1f, 1f), new Vector2(-28f, -86f), new Vector2(320f, 120f));
        feedRoot.pivot = new Vector2(1f, 1f);
    }

    // ⑥ 左中段：高コントラスト＆スリムな操作ガイド（左安全余白 36px 統一）
    void BuildSlimComboGuide()
    {
        var panel = Rect("Combo Guide", root, new Vector2(0f, .5f), new Vector2(36f, 52f), new Vector2(264f, 184f));
        comboGuideRoot = panel.gameObject;
        panel.pivot = new Vector2(0f, .5f);
        Slant("Guide Bg", panel, Vector2.zero, new Vector2(264f, 184f), 8f, -8f, new Color(.035f, .055f, .095f, .88f));
        Box("Guide Spine", panel, new Vector2(0f, .5f), new Vector2(6f, 0f), new Vector2(3f, 166f), OwCyan);

        comboGuideHeader = Label("Combo Header", panel, new Vector2(.5f, 1f), new Vector2(8f, -15f), new Vector2(236f, 20f), 13, OwCyan, TextAnchor.MiddleLeft, false, true);
        comboGuideHeader.fontStyle = FontStyle.BoldAndItalic;

        float[] rowY = { 44f, 15f, -14f, -43f, -72f };
        for (int i = 0; i < 5; i++)
        {
            guideRowBgs[i] = Box("Row Highlight " + i, panel, new Vector2(.5f, .5f), new Vector2(4f, rowY[i]), new Vector2(244f, 25f), Color.clear);
            guideKeys[i] = Label("Row Key " + i, panel, new Vector2(.5f, .5f), new Vector2(-58f, rowY[i]), new Vector2(114f, 24f), 13, OwWhite, TextAnchor.MiddleLeft, true);
            guideKeys[i].fontStyle = FontStyle.Bold;
            guideDescs[i] = Label("Row Desc " + i, panel, new Vector2(.5f, .5f), new Vector2(64f, rowY[i]), new Vector2(132f, 24f), 13, OwWhite, TextAnchor.MiddleLeft, true);
        }
    }

    void BuildResultPanel()
    {
        clearPanel = Rect("Stage results", root, new Vector2(.74f, .5f), Vector2.zero, new Vector2(648f, 540f));
        clearGroup = clearPanel.gameObject.AddComponent<CanvasGroup>();
        clearGroup.alpha = 0f;
        clearGroup.blocksRaycasts = false;

        Slant("Result backing", clearPanel, Vector2.zero, new Vector2(648f, 540f), 18f, 18f, new Color(.045f, .065f, .11f, .95f));
        Slant("Result rim", clearPanel, Vector2.zero, new Vector2(648f, 540f), 18f, 18f, OwCyan, true, 2.2f);
        Box("Top rule", clearPanel, new Vector2(.5f, .5f), new Vector2(0f, 140f), new Vector2(548f, 2f), OwCyan);
        resultHeading = Label("Result heading", clearPanel, new Vector2(.5f, .5f), new Vector2(-62f, 196f), new Vector2(430f, 80f), 44, OwWhite, TextAnchor.MiddleLeft, true, true);
        resultHeading.fontStyle = FontStyle.BoldAndItalic;

        rankStampRoot = Rect("Rank Stamp", clearPanel, new Vector2(.5f, .5f), new Vector2(218f, 196f), new Vector2(114f, 114f));
        Ring("Rank Disc", rankStampRoot, 108f, new Color(.06f, .09f, .15f, .96f), 1f);
        rankRing = Ring("Rank Ring", rankStampRoot, 114f, OwGold, .08f);
        rankTitleLabel = Label("Rank Caption", rankStampRoot, new Vector2(.5f, .5f), new Vector2(0f, 34f), new Vector2(96f, 20f), 12, OwSilver, TextAnchor.MiddleCenter, false);
        rankTitleLabel.text = "RANK";
        rankLetterLabel = Label("Rank Letter", rankStampRoot, new Vector2(.5f, .5f), new Vector2(0f, -6f), new Vector2(96f, 76f), 58, OwGold, TextAnchor.MiddleCenter, false, true);
        rankLetterLabel.fontStyle = FontStyle.BoldAndItalic;

        clearStats = Label("Stage stats", clearPanel, new Vector2(.5f, .5f), new Vector2(0f, -12f), new Vector2(548f, 272f), 20, OwWhite, TextAnchor.MiddleLeft, false);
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
        float blend = 1f - Mathf.Exp(-12f * dt);

        // 左下 HP ユニット更新（10分割斜め白セグメント＋被弾シェイク）
        UpdateHealthUnit(gm, dt, blend);
        UpdateCoinCounter(gm, dt, blend);
        UpdateComboCounter(gm, dt);
        UpdateObjectiveBar(gm);
        UpdateUltAndSkillDeck(dt, blend);
        UpdateComboGuide();
        UpdateFeedCleanup();
        UpdateReactionStrip();
        UpdateTacticalGuide(dt);

        string bannerTxt = gm.BannerRemaining > 0f ? gm.BannerText : "";
        if (bannerTxt != lastBannerShown)
        {
            lastBannerShown = bannerTxt;
            if (!string.IsNullOrEmpty(bannerTxt))
            {
                banner.rectTransform.DOKill(true);
                banner.rectTransform.localScale = new Vector3(1.45f, .64f, 1f);
                banner.rectTransform.DOScale(Vector3.one, .28f).SetEase(DgEase.OutBack, 1.8f).SetUpdate(true);
            }
        }
        banner.text = bannerTxt;
    }

    void UpdateHealthUnit(GameManager gm, float dt, float blend)
    {
        if (lastPlayerHp >= 0f && player.Hp < lastPlayerHp - 0.5f && hpPanelRoot != null)
        {
            hpPanelRoot.DOKill(true);
            hpPanelRoot.anchoredPosition = new Vector2(38f, 58f);
            hpPanelRoot.DOShakeAnchorPos(.28f, new Vector2(14f, 5f), 26, 90f, false, true).SetUpdate(true);
        }
        lastPlayerHp = player.Hp;

        float hp = Mathf.Clamp01(player.Hp / Mathf.Max(1f, player.maxHp));
        displayedHp = Mathf.Lerp(displayedHp, hp, blend);
        trailingHp = Mathf.MoveTowards(trailingHp, hp, dt * .26f);

        bool lowHp = !player.IsDead && hp <= .35f;
        float dangerPulse = lowHp ? (.5f + .5f * Mathf.Sin(Time.unscaledTime * 8.5f)) : 0f;
        Color segCol = lowHp
            ? Color.Lerp(OwRed, new Color(1f, .55f, .35f), dangerPulse)
            : OwWhite;
        hpSegmentedBar.SetValues(displayedHp, trailingHp, segCol);

        hpCurrentLabel.color = lowHp ? Color.Lerp(OwWhite, OwRed, dangerPulse) : OwWhite;
        hpCurrentLabel.text = Mathf.CeilToInt(player.Hp).ToString();
        hpMaxLabel.text = "/ " + Mathf.CeilToInt(player.maxHp);

        // ポートレート枠を装備属性色＋オンファイア脈動で演出（炎アイコンは重複させず剣紋章を維持）
        Color elemCol = ElementUtil.GetColor(player.CurrentElement);
        portraitCrest.color = Color.Lerp(OwWhite, elemCol, .30f);
        portraitOuterRing.color = player.InWindDomain ? OwEmerald : elemCol;
        float auraHeat = player.InWindDomain ? 1f : Mathf.Clamp01(gm.Combo / 25f);
        float auraPulse = .35f + .35f * Mathf.Sin(Time.unscaledTime * 6f);
        Color auraCol = player.InWindDomain ? OwEmerald : Color.Lerp(OwCyan, elemCol, .5f);
        portraitAuraRing.color = new Color(auraCol.r, auraCol.g, auraCol.b, (.25f + auraHeat * .55f) * auraPulse);

        // 下段の細い勢い/風領域バー
        float mom = player.InWindDomain ? Mathf.Clamp01(player.WindDomainRemaining / 10f) : Mathf.Clamp01(gm.Combo / 40f);
        momentumFill.color = player.InWindDomain ? OwEmerald : OwCyan;
        SetBar(momentumFill, mom, 272f);

        // 風領域／追い風バッジ
        buffsLabel.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        if (player.InWindDomain)
        {
            buffsLabel.color = OwEmerald;
            buffsLabel.text = UiLanguage.Pick(
                $"✦ 風領域 強化中（ATK/速度+35%・移動+25%） {player.WindDomainRemaining:0.0}s",
                $"✦ WIND DOMAIN BUFF (ATK/SPD +35% · MOVE +25%) {player.WindDomainRemaining:0.0}s");
        }
        else if (player.HasWindDomain)
        {
            buffsLabel.color = OwGold;
            buffsLabel.text = UiLanguage.Pick(
                $"↻ 風領域 展開中（エリア内で強化） {player.WindDomainRemaining:0.0}s",
                $"↻ WIND DOMAIN ACTIVE (Step inside) {player.WindDomainRemaining:0.0}s");
        }
        else if (player.WindBuffRemaining > 0f)
        {
            buffsLabel.color = OwGold;
            buffsLabel.text = UiLanguage.Pick($"↻ 追い風加速 {player.WindBuffRemaining:0.0}s", $"↻ TAILWIND {player.WindBuffRemaining:0.0}s");
        }
        else buffsLabel.text = "";
        if (buffsBg != null) buffsBg.gameObject.SetActive(!string.IsNullOrEmpty(buffsLabel.text));
    }

    void UpdateComboCounter(GameManager gm, float dt)
    {
        float targetAlpha = gm.Combo > 1 && gm.ComboActive ? 1f : 0f;
        comboGroup.alpha = Mathf.MoveTowards(comboGroup.alpha, targetAlpha, dt * 5.5f);
        if (gm.Combo != previousCombo && gm.Combo > 1)
        {
            comboLabel.rectTransform.DOKill(true);
            comboLabel.rectTransform.localScale = Vector3.one;
            comboLabel.rectTransform.localRotation = Quaternion.identity;
            float punch = gm.Combo >= 50 ? .40f : gm.Combo >= 20 ? .32f : .24f;
            comboLabel.rectTransform.DOPunchScale(new Vector3(punch, punch * .6f, 0f), .22f, 6, .55f).SetUpdate(true);
            comboLabel.rectTransform.DOPunchRotation(new Vector3(0f, 0f, Random.Range(-6f, 6f)), .18f, 6, .5f).SetUpdate(true);
        }
        previousCombo = gm.Combo;

        Color rankCol = gm.Combo >= 80 ? OwRed
            : gm.Combo >= 50 ? new Color(.80f, .44f, 1f)
            : gm.Combo >= 25 ? OwAmber
            : gm.Combo >= 10 ? OwCyan
            : OwWhite;
        string rankTitle = gm.Combo >= 80 ? "SSS  GODLIKE!"
            : gm.Combo >= 50 ? "SS  STORM!"
            : gm.Combo >= 25 ? "S  SAVAGE!"
            : gm.Combo >= 10 ? "A  STYLISH"
            : "COMBO";
        comboRankLabel.text = rankTitle;
        comboRankLabel.color = rankCol;
        comboEdgeBar.color = rankCol;
        comboLabel.color = Color.Lerp(OwWhite, rankCol, gm.Combo >= 10 ? .40f : 0f);
        comboLabel.text = gm.Combo + " <size=18>HIT</size>";
    }

    void UpdateFeedCleanup()
    {
        float now = Time.unscaledTime;
        bool removed = false;
        for (int i = feedItems.Count - 1; i >= 0; i--)
        {
            var item = feedItems[i];
            float age = now - item.createdAt;
            if (age > 2.4f)
            {
                if (item.root != null) Destroy(item.root.gameObject);
                feedItems.RemoveAt(i);
                removed = true;
            }
            else if (age > 1.9f && item.group != null)
            {
                item.group.alpha = Mathf.Clamp01(1f - (age - 1.9f) / .5f);
            }
        }
        if (removed) LayoutFeedRows();
    }

    void UpdateCoinCounter(GameManager gm, float dt, float blend)
    {
        if (coinRoot == null) return;
        if (gm.Coins != lastCoins)
        {
            if (lastCoins >= 0 && gm.Coins > lastCoins)
            {
                coinPopScale = 1.22f;
                coinGainAlpha = 1f;
                coinGainLabel.text = "+" + (gm.Coins - lastCoins);
                coinRoot.DOKill(true);
                coinRoot.localScale = Vector3.one;
                coinRoot.DOPunchScale(new Vector3(.15f, .15f, 0f), .22f, 6, .55f).SetUpdate(true);
            }
            lastCoins = gm.Coins;
            coinCountLabel.text = gm.Coins.ToString("N0");
        }
        coinPopScale = Mathf.Lerp(coinPopScale, 1f, blend);
        if (coinGainAlpha > 0f)
        {
            coinGainAlpha = Mathf.MoveTowards(coinGainAlpha, 0f, dt * 1.9f);
            coinGainLabel.color = new Color(1f, .96f, .58f, Ease.OutQuad(coinGainAlpha));
            coinGainLabel.rectTransform.anchoredPosition = new Vector2(-108f, (1f - coinGainAlpha) * 14f);
        }
    }

    void UpdateObjectiveBar(GameManager gm)
    {
        var boss = Enemy.Boss;
        bool hasBoss = boss != null && !boss.IsDead;
        bool isTut = BattleLoadout.IsTutorial;
        if (stageObjectiveRoot != null && stageObjectiveRoot.activeSelf == isTut) stageObjectiveRoot.SetActive(!isTut);
        if (trainingPillRoot != null && trainingPillRoot.activeSelf != isTut) trainingPillRoot.SetActive(isTut);
        if (coinRoot != null && coinRoot.gameObject.activeSelf == isTut) coinRoot.gameObject.SetActive(!isTut);
        if (comboGuideRoot != null && comboGuideRoot.activeSelf == isTut) comboGuideRoot.SetActive(!isTut);

        if (isTut)
        {
            bossPanel.gameObject.SetActive(false);
            return;
        }

        string timeStr = System.TimeSpan.FromSeconds(gm.ElapsedTime).ToString(@"mm\:ss");
        timerLabel.text = timeStr;

        if (gm.IsEndless)
        {
            int phase = spawner != null ? spawner.EndlessPhase : 1;
            waveLabel.text = $"∞ PHASE {phase}";
            killsLabel.text = $"{gm.Kills} KILLS";
            float phaseProg = (gm.Kills % EnemySpawner.KillsPerEndlessPhase) / (float)EnemySpawner.KillsPerEndlessPhase;
            objectiveFill.color = OwCyan;
            SetBar(objectiveFill, phaseProg, 360f);
        }
        else
        {
            int wave = spawner != null ? Mathf.Max(1, spawner.Wave) : 1;
            waveLabel.text = hasBoss ? "FINAL BOSS" : $"WAVE {wave} / {EnemySpawner.WaveCount}";
            killsLabel.text = $"{gm.Kills} / {GameManager.KillGoal}";
            objectiveFill.color = hasBoss ? OwRed : OwCyan;
            SetBar(objectiveFill, gm.Kills / (float)GameManager.KillGoal, 360f);
        }

        bossPanel.gameObject.SetActive(hasBoss);
        if (hasBoss)
        {
            bossLabel.text = boss.IsBroken ? "BREAK! — CHANCE!" : "STONE GUARDIAN";
            SetBar(bossFill, boss.Hp / Mathf.Max(1f, boss.maxHp), 466f);
        }
    }

    void UpdateUltAndSkillDeck(float dt, float blend)
    {
        Color activeElemColor = ElementUtil.GetColor(player.CurrentElement);
        bool counterReady = player.IsCounterReady;
        float counterPulse = counterReady ? (.55f + .45f * Mathf.Sin(Time.unscaledTime * 18f)) : 0f;

        // 下部中央 ULT メーター（参考画像①の 74% 円形ゲージ）
        float gauge = Mathf.Clamp01(player.Gauge / Mathf.Max(1f, player.maxGauge));
        bool ready = player.Gauge >= player.maxGauge;
        displayedCharge = ready ? 1f : Mathf.MoveTowards(displayedCharge, gauge, dt * (gauge < displayedCharge ? 5f : 2.2f));
        Color ultCol = ready ? OwAmber : Color.Lerp(OwAmber, activeElemColor, .35f);
        ultChargeRing.fill = displayedCharge;
        ultChargeRing.color = ultCol;
        ultTickRing.SetFill(displayedCharge, ready ? OwGold : new Color(1f, .86f, .44f, .88f));
        ultElementCrest.color = ready ? OwGold : Color.Lerp(activeElemColor, OwWhite, .45f);
        ultInnerRing.color = Color.Lerp(ultInnerRing.color, ready ? OwGold : new Color(1f, 1f, 1f, .42f), blend);

        if (ready && !wasReady)
        {
            ultBtnRoot.DOKill(true);
            ultBtnRoot.localScale = Vector3.one;
            ultBtnRoot.DOPunchScale(Vector3.one * .32f, .38f, 8, .65f).SetUpdate(true);
            ultInnerRing.rectTransform.DOKill(true);
            ultInnerRing.rectTransform.DORotate(new Vector3(0f, 0f, -180f), .46f, RotateMode.FastBeyond360).SetEase(DgEase.OutBack).SetUpdate(true);
        }
        wasReady = ready;
        if (!DOTween.IsTweening(ultBtnRoot))
            ultBtnRoot.localScale = Vector3.Lerp(ultBtnRoot.localScale, Vector3.one * (ready ? 1f + Mathf.Sin(Time.unscaledTime * 5.5f) * .035f : 1f), blend);
        ultReadyGlow.color = new Color(OwAmber.r, OwAmber.g, OwAmber.b, ready ? .48f + Mathf.Sin(Time.unscaledTime * 5.5f) * .18f : 0f);
        ultChargeLabel.text = ready ? "ULT!" : Mathf.FloorToInt(gauge * 100f) + "%";
        ultChargeLabel.color = ready ? OwGold : OwWhite;
        ultKeyLabel.color = ready ? OwGold : OwWhite;

        // 右下 PSダイヤモンド配置（△属性強 / □通常 / ×回避 / ○必殺リンク）＋ L1・R1 2属性オーブ
        if (player.LastLightAt > lastLightFlashAt + .01f)
        {
            lastLightFlashAt = player.LastLightAt;
            lightBtnRoot.DOKill(true); lightBtnRoot.localScale = Vector3.one;
            lightBtnRoot.DOPunchScale(Vector3.one * .18f, .18f, 6, .55f).SetUpdate(true);
        }
        lightRing.color = counterReady ? Color.Lerp(OwGold, OwWhite, counterPulse * .7f) : Color.Lerp(PsSquare, OwWhite, .28f);

        if (player.LastHeavyAt > lastHeavyFlashAt + .01f)
        {
            lastHeavyFlashAt = player.LastHeavyAt;
            heavyBtnRoot.DOKill(true); heavyBtnRoot.localScale = Vector3.one;
            heavyBtnRoot.DOPunchScale(Vector3.one * .22f, .20f, 6, .55f).SetUpdate(true);
        }
        heavyRing.color = counterReady ? OwGold : Color.Lerp(activeElemColor, PsTriangle, .35f);
        heavyElementCrest.SetElement(player.CurrentElement, Color.Lerp(activeElemColor, OwWhite, .28f));

        bool dodgeReady = player.DodgeReadyNow;
        dodgeBtnRoot.localScale = Vector3.Lerp(dodgeBtnRoot.localScale, Vector3.one * (player.IsDodgingNow ? 1.12f : 1f), blend);
        dodgeDisc.color = dodgeReady ? new Color(.04f, .06f, .105f, .90f) : new Color(.14f, .17f, .22f, .62f);
        dodgeRing.color = dodgeReady ? PsCross : new Color(.4f, .45f, .52f, .4f);

        // PSダイヤモンド右端の ○ 必殺トリガー：100%未満は半透過ロック状態で直感的に判別可能、100%で黄金発光解放
        diamondUltChargeRing.fill = displayedCharge;
        diamondUltChargeRing.color = ready ? OwAmber : new Color(PsCircle.r, PsCircle.g, PsCircle.b, .72f);
        diamondUltRing.color = ready ? OwGold : new Color(PsCircle.r, PsCircle.g, PsCircle.b, .42f);
        diamondUltCrest.color = ready ? OwGold : new Color(.72f, .76f, .82f, .52f);

        // 左隣 L1 / R1 円形2属性オーブ（装備中 1.14x 強調 / 待機中 0.88x 暗転で瞬時に判別）
        if (player.LastSwitchAt > lastSwitchFlashAt + .01f)
        {
            lastSwitchFlashAt = player.LastSwitchAt;
            var activeOrb = orbRoots[Mathf.Clamp(player.ActiveSlot, 0, 1)];
            if (activeOrb != null)
            {
                activeOrb.DOKill(true);
                activeOrb.DOPunchScale(Vector3.one * .22f, .22f, 6, .55f).SetUpdate(true);
            }
        }
        bool shiftReady = player.IsShiftSlashReady;
        float shiftPulse = shiftReady ? (.55f + .45f * Mathf.Sin(Time.unscaledTime * 16f)) : 0f;
        Element[] slots = { player.FirstElement, player.SecondElement };
        for (int i = 0; i < 2; i++)
        {
            bool active = i == player.ActiveSlot;
            bool shiftCue = shiftReady && !active;
            Color c = ElementUtil.GetColor(slots[i]);
            orbCrests[i].SetElement(slots[i], (active || shiftCue) ? Color.Lerp(c, OwWhite, shiftCue ? shiftPulse * .5f : .28f) : new Color(c.r, c.g, c.b, .65f));
            orbRings[i].color = shiftCue ? Color.Lerp(OwGold, OwWhite, shiftPulse * .5f) : (active ? Color.Lerp(c, OwWhite, .55f) : new Color(c.r, c.g, c.b, .35f));
            orbDiscs[i].color = active ? Color.Lerp(new Color(.04f, .06f, .10f, .94f), c, .34f) : (shiftCue ? Color.Lerp(new Color(.04f, .06f, .10f, .92f), OwAmber, .28f * shiftPulse) : new Color(.035f, .05f, .085f, .72f));
            float targetScale = active ? 1.14f : (shiftCue ? 1.04f + shiftPulse * .08f : .88f);
            if (!DOTween.IsTweening(orbRoots[i]))
                orbRoots[i].localScale = Vector3.Lerp(orbRoots[i].localScale, Vector3.one * targetScale, blend);
            orbNameLabels[i].font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
            orbNameLabels[i].text = shiftCue ? UiLanguage.Pick("切替斬!", "SHIFT!") : UiLanguage.Translate(ElementUtil.GetLabel(slots[i]));
            orbNameLabels[i].color = shiftCue ? OwGold : (active ? OwWhite : new Color(.68f, .74f, .82f, .82f));
        }

        UpdateTutorialSpotlight(blend, ready);
    }

    // チュートリアル中、押してほしいボタンに発光パルスリング＋高コントラスト密着誘導バッジを重ね、非対象を減光する
    void UpdateTutorialSpotlight(float blend, bool ultReady)
    {
        if (spotlightRoot == null) return;
        bool active = tutorialFocus != TutorialFocus.None;
        if (spotlightRoot.gameObject.activeSelf != active)
            spotlightRoot.gameObject.SetActive(active);

        int inactiveOrbIdx = player != null ? (1 - Mathf.Clamp(player.ActiveSlot, 0, 1)) : 1;

        float dim = active ? .34f : 1f;
        SetGroupAlpha(lightBtnGroup, !active || tutorialFocus == TutorialFocus.LightSquare ? 1f : dim, blend);
        SetGroupAlpha(heavyBtnGroup, !active || tutorialFocus == TutorialFocus.HeavyTriangle ? 1f : dim, blend);
        SetGroupAlpha(dodgeBtnGroup, !active || tutorialFocus == TutorialFocus.DodgeCross ? 1f : dim, blend);
        // 通常戦闘でもULT100%未満の○ボタンは明度45%で未解放を直感表示
        float normalUltAlpha = ultReady ? 1f : .46f;
        SetGroupAlpha(diamondUltGroup, !active ? normalUltAlpha : (tutorialFocus == TutorialFocus.UltCircle ? 1f : .28f), blend);
        SetGroupAlpha(ultCenterGroup, !active || tutorialFocus == TutorialFocus.UltCircle ? 1f : .52f, blend);
        SetGroupAlpha(orbGroups[0], !active ? (player != null && player.ActiveSlot == 0 ? 1f : .66f) : (tutorialFocus == TutorialFocus.SwitchL1R1 && inactiveOrbIdx == 0 ? 1f : dim), blend);
        SetGroupAlpha(orbGroups[1], !active ? (player != null && player.ActiveSlot == 1 ? 1f : .66f) : (tutorialFocus == TutorialFocus.SwitchL1R1 && inactiveOrbIdx == 1 ? 1f : dim), blend);

        if (!active) return;

        RectTransform target = tutorialFocus switch
        {
            TutorialFocus.LightSquare => lightBtnRoot,
            TutorialFocus.HeavyTriangle => heavyBtnRoot,
            TutorialFocus.DodgeCross => dodgeBtnRoot,
            TutorialFocus.UltCircle => diamondUltRoot,
            TutorialFocus.SwitchL1R1 => orbRoots[inactiveOrbIdx],
            _ => null
        };
        if (target == null) return;

        // 対象ボタンの中心へスポットライトを追従し、誘導バッジを発光リング直上（20pxギャップ）へピタリと密着
        spotlightRoot.position = target.position;
        float t = Time.unscaledTime;
        float pulse = .5f + .5f * Mathf.Sin(t * 7.2f);
        float baseDia = Mathf.Max(target.rect.width, target.rect.height);
        float outerScale = (baseDia / 92f) * (1.06f + pulse * .20f);
        float innerScale = (baseDia / 92f) * (1.00f + (1f - pulse) * .10f);
        spotlightRingOuter.rectTransform.localScale = Vector3.one * outerScale;
        spotlightRingInner.rectTransform.localScale = Vector3.one * innerScale;
        spotlightRingOuter.color = new Color(OwGold.r, OwGold.g, OwGold.b, .48f + pulse * .48f);
        spotlightRingInner.color = new Color(OwCyan.r, OwCyan.g, OwCyan.b, .58f + (1f - pulse) * .40f);

        float bob = Mathf.Sin(t * 8.5f) * 5f;
        spotlightCalloutRoot.anchoredPosition = new Vector2(0f, baseDia * .5f + 44f + bob);
        spotlightCalloutText.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        spotlightCalloutText.text = string.IsNullOrEmpty(tutorialCallout)
            ? UiLanguage.Pick("ここを押す！", "PRESS HERE!")
            : tutorialCallout;
    }

    static void SetGroupAlpha(CanvasGroup cg, float target, float blend)
    {
        if (cg != null) cg.alpha = Mathf.Lerp(cg.alpha, target, blend);
    }

    void UpdateComboGuide()
    {
        Font bodyFont = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        comboGuideHeader.font = UiLanguage.DisplayFont;
        comboGuideHeader.text = UiLanguage.Pick("COMBO & REACTION", "COMBO & REACTION");

        Element cur = player.CurrentElement;
        Element other = player.ActiveSlot == 0 ? player.SecondElement : player.FirstElement;
        bool sameBuild = player.FirstElement == player.SecondElement;
        string reactionTitle = ElementReactions.Name(cur, other);

        bool anyPrimed = false;
        for (int i = 0; i < Enemy.All.Count; i++)
            if (Enemy.All[i] != null && Enemy.All[i].PrimedElement.HasValue) { anyPrimed = true; break; }

        bool counterReady = player.IsCounterReady;
        string[] keys = { "□ → □ → □", "□ → □ → △", "□×3 → L1/R1", sameBuild ? "△ → △" : "△ → L1/R1", counterReady ? "□ / △" : "×回避 → □/△" };
        string[] descs =
        {
            UiLanguage.Pick("3段連撃（打上げ）", "3-Hit Launch"),
            UiLanguage.Pick("属性フィニッシュ", "Element Finisher"),
            UiLanguage.Pick("特殊切替斬り！", "Shift Slash!"),
            sameBuild ? $"{reactionTitle} (+35%)" : UiLanguage.Pick($"反応：{reactionTitle}", $"React: {reactionTitle}"),
            counterReady ? UiLanguage.Pick("★ カウンター反撃！", "★ COUNTER!") : UiLanguage.Pick("回避反撃 / ○必殺", "Counter / ○ ULT")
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
            guideRowBgs[i].color = highlight ? new Color(elemCol.r, elemCol.g, elemCol.b, .34f) : Color.clear;
            Color psKeyCol = i == 0 ? PsSquare : i == 1 ? PsTriangle : i == 2 ? OwGold : i == 3 ? OwCyan : PsCross;
            guideKeys[i].color = highlight ? OwWhite : Color.Lerp(psKeyCol, OwWhite, .42f);
            guideDescs[i].color = highlight ? OwGold : OwWhite;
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
                Color rankCol = rank == "S" ? OwGold : rank == "A" ? OwCyan : rank == "B" ? OwEmerald : OwSilver;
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
