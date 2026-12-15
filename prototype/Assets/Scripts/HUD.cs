using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using DG.Tweening;
using DgEase = DG.Tweening.Ease;

// 戦闘中は次の目標と今使える操作を優先し、詳細な戦績はリザルトにまとめる。
public class HUD : MonoBehaviour
{
    public static HUD Instance { get; private set; }
    public Font font;
    [HideInInspector] public string portraitResource;

    PlayerCombat player;
    EnemySpawner spawner;
    Canvas canvas;
    RectTransform root;

    // 左下：主人公の顔、10分割のHPバー、勢い／風領域バー
    RectTransform hpPanelRoot;
    SegmentedHpBarGraphic hpSegmentedBar;
    BattleRingGraphic portraitOuterRing, portraitAuraRing;
    Text hpCurrentLabel, hpMaxLabel, buffsLabel;
    int shownHp = -1, shownMaxHp = -1;
    Image buffsBg, momentumFill;
    float lastPlayerHp = -1f;

    // 左下上段：スタイリッシュコンボランク
    CanvasGroup comboGroup;
    Text comboLabel, comboRankLabel;
    Image comboEdgeBar;
    int previousCombo;

    // 通常戦：現在のウェーブの残数と次の目標。エンドレス：現在スコアと自己ベスト。
    GameObject stageObjectiveRoot, trainingPillRoot;
    Text waveLabel, objectiveLabel, bossLabel, banner;
    string currentWaveBanner;
    (int wave, int kills, int score, bool english, bool boss) lastObjective = (-1, -1, -1, false, false);
    Image objectiveFill, bossFill;
    RectTransform bossPanel;
    CanvasGroup guideGroup;
    RectTransform guideBackground, guideStripe;
    Text guideLabel;
    string guideJa = "", guideEn = "", lastBannerShown = "";
    float guideUntil = float.NegativeInfinity;

    // 右上：コイン取得時と重要イベントのときだけ表示
    RectTransform coinRoot;
    Text coinCountLabel, coinGainLabel;
    int lastCoins;
    float coinGainAlpha;
    CanvasGroup eventGroup;
    Text eventLabel;
    float eventUntil = float.NegativeInfinity;

    // コンボの次の一手。入力できるタイミングだけ1行で案内する。
    GameObject comboGuideRoot;
    Text comboHint;

    // 下部中央：刻み目付き大型円形 ULT メーター（参考画像①の中央74%ゲージ）
    RectTransform ultBtnRoot;
    CanvasGroup ultCenterGroup;
    RadialTickRingGraphic ultTickRing;
    BattleRingGraphic ultChargeRing, ultReadyGlow, ultInnerRing;
    Graphic ultElementCrest;
    Text ultKeyLabel;

    // 右下：PSコントローラーのダイヤモンド配置（△上・□左・×下・○右）＋ L1・R1 円形属性オーブ
    RectTransform lightBtnRoot, heavyBtnRoot, dodgeBtnRoot, diamondUltRoot;
    CanvasGroup lightBtnGroup, heavyBtnGroup, dodgeBtnGroup, diamondUltGroup;
    BattleRingGraphic lightRing, heavyRing, dodgeRing, dodgeDisc, diamondUltRing, diamondUltChargeRing;
    // 1枚のアトラスを共有。左上から通常・強・回避・必殺の順。
    enum ActionGlyph { Light, Heavy, Dodge, Ultimate }
    Texture2D actionIcons;
    Graphic heavyElementCrest, dodgeIcon, diamondUltCrest;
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

    // Show one set of controls, following the last deliberate input. Don't let
    // pointer-lock movement or a drifting stick flip keyboard hints back and forth.
    readonly Text[] actionKeys = new Text[4], switchKeys = new Text[2];
    static readonly string[] keyboardKeys = { "F", "G", "Space", "Z" };
    static readonly string[] padKeys = { "□", "△", "×", "○" };
    GameObject spaceBadge;
    bool padPrompts;
    string lastGuideText, lastCallout;


    void UpdatePrompts(bool force = false)
    {
        var keys = Keyboard.current;
        var pad = Gamepad.current;
        bool usePad = pad != null && (force || padPrompts || keys == null);
        if (keys != null && keys.anyKey.wasPressedThisFrame) usePad = false;
        else if (pad != null && (pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame ||
                 pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
                 pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame ||
                 pad.leftStick.ReadValue().sqrMagnitude > .25f || pad.rightStick.ReadValue().sqrMagnitude > .25f))
            usePad = true;
        if (!force && usePad == padPrompts) return;

        padPrompts = usePad;
        lastGuideText = lastCallout = null;
        for (int i = 0; i < actionKeys.Length; i++)
        {
            actionKeys[i].text = (usePad ? padKeys : keyboardKeys)[i];
            actionKeys[i].font = usePad ? UiLanguage.JapaneseFont : latinFont;
        }
        actionKeys[(int)ActionGlyph.Dodge].transform.parent.gameObject.SetActive(usePad);
        spaceBadge.SetActive(!usePad);
        switchKeys[0].text = usePad ? "L1" : "Q";
        switchKeys[1].text = usePad ? "R1" : "E";
    }

    public static string TutorialKey(TutorialFocus action, int inactiveSlot)
    {
        bool pad = Instance && Instance.padPrompts;
        var keys = pad ? padKeys : keyboardKeys;
        switch (action)
        {
            case TutorialFocus.LightSquare: return keys[(int)ActionGlyph.Light];
            case TutorialFocus.HeavyTriangle: return keys[(int)ActionGlyph.Heavy];
            case TutorialFocus.DodgeCross: return keys[(int)ActionGlyph.Dodge];
            case TutorialFocus.UltCircle: return keys[(int)ActionGlyph.Ultimate];
            case TutorialFocus.SwitchL1R1: return pad ? (inactiveSlot == 0 ? "L1" : "R1") : (inactiveSlot == 0 ? "Q" : "E");
            default: return "";
        }
    }

    // 直近反応ストリップ
    CanvasGroup reactionStrip;
    Text reactionName;
    ElementCrestGraphic openerCrest, finisherCrest;
    float shownReaction = float.NegativeInfinity;

    // リザルト画面（S/A/B/C ランクスタンプ＋スコア内訳）
    RectTransform clearPanel, rankStampRoot;
    CanvasGroup clearGroup;
    Text clearStats, resultHeading, resultScore, resultRecord, resultTip, rankLetterLabel, rankTitleLabel;
    bool? resultEnglish;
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

    // 雑魚撃破は目標に、属性反応は属性オーブの上に表示済み。通知は一枠を再利用する。
    public static void PushFeed(string tag, string message, Color accent)
    {
        var self = Instance;
        if (self == null || self.eventLabel == null || BattleLoadout.IsTutorial ||
            tag == "ELIMINATED" || tag == "REACTION") return;
        self.eventLabel.font = UiLanguage.English ? self.latinFont : UiLanguage.JapaneseFont;
        self.eventLabel.text = tag switch
        {
            "WARD BREAK" => UiLanguage.Pick("結界破壊", "WARD BREAK"),
            "BOSS K.O." => UiLanguage.Pick("ボス撃破", "BOSS DEFEATED"),
            _ => message
        };
        self.eventLabel.color = Color.Lerp(accent, OwWhite, .35f);
        self.eventUntil = Time.unscaledTime + 1.45f;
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

    Graphic ActionIcon(string name, Transform parent, Vector2 pos, float size, ActionGlyph glyph, Color tint)
    {
        if (actionIcons == null)
        {
            // 画像が未導入の環境でも操作とチュートリアルを使えるようにする。
            var shape = glyph switch
            {
                ActionGlyph.Light => ElementCrestGraphic.ShapeKind.SwordSlashIcon,
                ActionGlyph.Heavy => ElementCrestGraphic.ShapeKind.Fire,
                ActionGlyph.Dodge => ElementCrestGraphic.ShapeKind.DodgeDashIcon,
                _ => ElementCrestGraphic.ShapeKind.MedallionSeal
            };
            return Crest(name, parent, pos, size, shape, tint);
        }

        var rt = Rect(name, parent, new Vector2(.5f, .5f), pos, Vector2.one * size);
        var icon = rt.gameObject.AddComponent<RawImage>();
        icon.texture = actionIcons;
        icon.color = tint;
        icon.raycastTarget = false;
        // 生成した1254px四方の原画上で、各シルエットの余白を揃える。UVの原点は左下。
        const float unit = 1f / 1254f;
        icon.uvRect = glyph switch
        {
            ActionGlyph.Light => new UnityEngine.Rect(80f * unit, 707f * unit, 434f * unit, 434f * unit),
            ActionGlyph.Heavy => new UnityEngine.Rect(687f * unit, 660f * unit, 506f * unit, 506f * unit),
            ActionGlyph.Dodge => new UnityEngine.Rect(77f * unit, 61f * unit, 496f * unit, 496f * unit),
            _ => new UnityEngine.Rect(696f * unit, 70f * unit, 488f * unit, 488f * unit)
        };
        return icon;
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
        actionIcons = Resources.Load<Texture2D>("UI/ActionIcons");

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
        UpdatePrompts(true);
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

    // ① 進行状況と次の目標。戦闘時間はリザルトにのみ表示。
    void BuildTopSlantedHeader()
    {
        var header = Rect("Stage objective", root, new Vector2(.5f, 1f), new Vector2(0f, -44f), new Vector2(468f, 54f));
        stageObjectiveRoot = header.gameObject;

        Slant("Objective backing", header, Vector2.zero, new Vector2(472f, 42f), 12f, 12f, OwDark);
        var leftBlock = Slant("Wave Slant", header, new Vector2(-135f, 0f), new Vector2(202f, 42f), 12f, 12f, OwCyan);
        leftBlock.useHorizontalGradient = true;
        leftBlock.rightColor = new Color(.06f, .54f, .90f, .96f);
        waveLabel = Label("Wave count", header, new Vector2(.5f, .5f), new Vector2(-135f, 0f), new Vector2(180f, 34f), 21, OwWhite, TextAnchor.MiddleCenter, false, true);
        waveLabel.fontStyle = FontStyle.BoldAndItalic;
        objectiveLabel = Label("Current goal", header, new Vector2(.5f, .5f), new Vector2(100f, 0f), new Vector2(242f, 34f), 21, OwWhite, TextAnchor.MiddleCenter, false);
        objectiveLabel.fontStyle = FontStyle.Bold;
        objectiveFill = Bar("Stage progress", header, new Vector2(.5f, .5f), new Vector2(0f, -25f), new Vector2(456f, 4f), OwCyan);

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
        var guideBox = Rect("Tactical guide", root, new Vector2(.5f, 1f), new Vector2(0f, -103f), new Vector2(600f, 32f));
        guideBackground = Slant("Guide bg", guideBox, Vector2.zero, new Vector2(600f, 32f), 10f, 10f, new Color(.04f, .07f, .12f, .86f)).rectTransform;
        guideStripe = Slant("Guide left", guideBox, new Vector2(-294f, 0f), new Vector2(7f, 32f), 10f, 10f, OwCyan).rectTransform;
        guideGroup = guideBox.gameObject.AddComponent<CanvasGroup>();
        guideGroup.alpha = 0f;
        guideGroup.blocksRaycasts = false;
        guideLabel = Label("Guide text", guideBox, new Vector2(.5f, .5f), Vector2.zero, new Vector2(564f, 34f), 19, new Color(.94f, .98f, 1f), TextAnchor.MiddleCenter, false);

        banner = Label("Battle banner", root, new Vector2(.5f, .5f), new Vector2(0f, 155f), new Vector2(1280f, 92f), 60, OwWhite, TextAnchor.MiddleCenter, true, true);
        banner.fontStyle = FontStyle.BoldAndItalic;
    }

    // Current and maximum HP above the segmented health bar.
    void BuildBottomLeftHealthUnit()
    {
        hpPanelRoot = Rect("Health", root, new Vector2(0f, 0f), new Vector2(42f, 52f), new Vector2(430f, 108f));
        hpPanelRoot.pivot = new Vector2(0f, 0f);

        // 戦闘モデルの顔を事前に撮影したもの。視点設定に依存せず、描画用カメラも不要。
        var port = Rect("Portrait", hpPanelRoot, new Vector2(0f, .5f), new Vector2(54f, 0f), new Vector2(94f, 94f));
        portraitAuraRing = Ring("Portrait Aura", port, 104f, new Color(.14f, .80f, .98f, .42f), .10f);
        var disc = Ring("Portrait Disc", port, 90f, new Color(.05f, .08f, .14f, .95f), 1f);
        var portrait = string.IsNullOrEmpty(portraitResource) ? null : Resources.Load<Texture2D>(portraitResource);
        if (portrait != null)
        {
            disc.gameObject.AddComponent<Mask>();
            var face = Rect("Hero Face", disc.transform, new Vector2(.5f, .5f), Vector2.zero, disc.rectTransform.sizeDelta);
            var image = face.gameObject.AddComponent<RawImage>();
            image.texture = portrait;
            image.raycastTarget = false;
        }
        else
        {
            Label("Health fallback", port, new Vector2(.5f, .5f), Vector2.zero, new Vector2(70f, 36f), 23,
                OwWhite, TextAnchor.MiddleCenter, false, true).text = "HP";
        }
        portraitOuterRing = Ring("Portrait Rim", port, 94f, OwCyan, .065f);

        hpCurrentLabel = Label("HP Current", hpPanelRoot, new Vector2(0f, .5f), new Vector2(158f, 28f),
            new Vector2(94f, 40f), 36, OwWhite, TextAnchor.MiddleRight, false, true);
        hpCurrentLabel.fontStyle = FontStyle.BoldAndItalic;
        hpMaxLabel = Label("HP Max", hpPanelRoot, new Vector2(0f, .5f), new Vector2(265f, 22f),
            new Vector2(100f, 26f), 18, new Color(.90f, .94f, .98f, 1f), TextAnchor.MiddleLeft, false, true);
        hpMaxLabel.fontStyle = FontStyle.Italic;

        // 明るい床でも空きスロットと残りHPを見分けられるよう、細い紺色の台を敷く。
        var barPos = new Vector2(256f, -9f);
        var rail = Slant("HP rail", hpPanelRoot, Vector2.zero, new Vector2(298f, 31f), -9f, -9f, OwDark).rectTransform;
        rail.anchorMin = rail.anchorMax = new Vector2(0f, .5f);
        rail.anchoredPosition = barPos;
        var segGo = Rect("Segmented HP", hpPanelRoot, new Vector2(0f, .5f), barPos, new Vector2(288f, 24f));
        hpSegmentedBar = segGo.gameObject.AddComponent<SegmentedHpBarGraphic>();
        hpSegmentedBar.segments = 10;
        hpSegmentedBar.gap = 4.2f;
        hpSegmentedBar.slant = 7.5f;
        hpSegmentedBar.raycastTarget = false;
        hpSegmentedBar.emptyColor = new Color(.18f, .21f, .28f, .95f);
        hpSegmentedBar.trailColor = new Color(.41f, .49f, .60f, .90f);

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

        // 蓄積量は円弧だけで示し、満タン時には色に加えて文字も切り替える。
        ultElementCrest = ActionIcon("Ult Nova Crest", ultBtnRoot, new Vector2(0f, 9f), actionIcons != null ? 36f : 32f, ActionGlyph.Ultimate, OwGold);
        ultKeyLabel = Label("Ult status", ultBtnRoot, new Vector2(.5f, .5f), new Vector2(0f, -15f), new Vector2(60f, 24f), 16, OwWhite, TextAnchor.MiddleCenter, false);
        ultKeyLabel.fontStyle = FontStyle.Bold;
    }

    // ④ 右下：PSコントローラーのダイヤモンド配置（△上・□左・×下・○右）＋ L1・R1 2属性オーブ（四辺42px安全余白）
    void BuildBottomRightSkillDeck()
    {
        // PSダイヤモンド中心 (-184, 166)、半径 76px で4ボタンを美しく菱形配置（下端・右端42px以上の安全余白確保）
        // △ 強攻撃：装備中の属性色で表示。代替の属性紋章には識別用の菱形枠を付ける。
        heavyBtnRoot = BuildPsCircleButton("Action Heavy", new Vector2(-184f, 242f), 80f,
            ActionGlyph.Heavy, OwWhite, "△", PsTriangle,
            out heavyRing, out _, out heavyElementCrest, out heavyBtnGroup);
        if (heavyElementCrest is ElementCrestGraphic)
        {
            var heavyDiamondFrame = Rect("Heavy Core Frame", heavyBtnRoot, new Vector2(.5f, .5f), new Vector2(0f, 2f), new Vector2(46f, 46f));
            heavyDiamondFrame.localEulerAngles = new Vector3(0f, 0f, 45f);
            var hRim = heavyDiamondFrame.gameObject.AddComponent<ElementCrestGraphic>();
            hRim.shape = ElementCrestGraphic.ShapeKind.ChamferOutline;
            hRim.cut = 4f; hRim.stroke = 2f; hRim.color = new Color(1f, 1f, 1f, .55f); hRim.raycastTarget = false;
        }

        // 左：□ 通常攻撃（剣アイコン）
        lightBtnRoot = BuildPsCircleButton("Action Light", new Vector2(-262f, 166f), 84f,
            ActionGlyph.Light, OwWhite, "□", PsSquare,
            out lightRing, out _, out _, out lightBtnGroup);

        // × 回避：再使用までアイコンと外周を暗くする。
        dodgeBtnRoot = BuildPsCircleButton("Action Dodge", new Vector2(-184f, 90f), 74f,
            ActionGlyph.Dodge, OwSilver, "×", PsCross,
            out dodgeRing, out dodgeDisc, out dodgeIcon, out dodgeBtnGroup);

        // ○ 必殺：中央ゲージと同じ紋章を使う。
        diamondUltRoot = BuildPsCircleButton("Action Ult Link", new Vector2(-106f, 166f), 78f,
            ActionGlyph.Ultimate, OwGold, "○", PsCircle,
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
            // Anchor both captions independently of the orb punch/idle scale.
            var tag = Rect("Element key " + (slot + 1), root, new Vector2(1f, 0f), pos + Vector2.down * 58f, new Vector2(84f, 44f));
            Slant("Key backing", tag, Vector2.zero, tag.sizeDelta, 4f, 4f, OwDark);
            switchKeys[slot] = Label("Glyph", tag, new Vector2(.5f, .5f), new Vector2(0, 10f), new Vector2(66f, 24f), 18, OwGold, TextAnchor.MiddleCenter, false);
            switchKeys[slot].fontStyle = FontStyle.Bold;
            orbNameLabels[slot] = Label("Orb Name", tag, new Vector2(.5f, .5f), new Vector2(0, -10f), new Vector2(76f, 22f), 16, OwWhite, TextAnchor.MiddleCenter, false);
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
        spotlightCalloutText = Label("CallText", spotlightCalloutRoot, new Vector2(.5f, .5f), Vector2.zero, new Vector2(182f, 28f), 18, OwWhite, TextAnchor.MiddleCenter, false);
        spotlightCalloutText.fontStyle = FontStyle.Bold;
        spotlightRoot.gameObject.SetActive(false);
    }

    RectTransform BuildPsCircleButton(string name, Vector2 pos, float diameter, ActionGlyph glyph,
        Color iconTint, string psGlyph, Color badgeColor, out BattleRingGraphic outerRing, out BattleRingGraphic disc,
        out Graphic icon, out CanvasGroup group)
    {
        var r = Rect(name, root, new Vector2(1f, 0f), pos, new Vector2(diameter, diameter));
        group = r.gameObject.AddComponent<CanvasGroup>();
        disc = Ring("Disc", r, diameter - 4f, new Color(.04f, .06f, .105f, .90f), 1f);
        outerRing = Ring("Outer Ring", r, diameter, Color.Lerp(badgeColor, OwWhite, .25f), .06f);
        Ring("Inner Rim", r, diameter - 12f, new Color(1f, 1f, 1f, .16f), .022f);
        icon = ActionIcon("Icon", r, new Vector2(0f, 2f), diameter * (actionIcons != null ? .60f : .46f), glyph, iconTint);

        float offset = diameter * .35f;
        var badge = Rect("PS Badge " + psGlyph, r, new Vector2(.5f, .5f), new Vector2(offset, -offset), new Vector2(29f, 29f));
        Ring("Badge Disc", badge, 32f, new Color(.04f, .06f, .11f, .96f), 1f);
        Ring("Badge Rim", badge, 34f, badgeColor, .12f);
        var txt = Label("Glyph", badge, new Vector2(.5f, .5f), Vector2.zero, new Vector2(30f, 30f), 20, OwWhite, TextAnchor.MiddleCenter, false);
        actionKeys[(int)glyph] = txt;
        txt.fontStyle = FontStyle.Bold;
        if (glyph == ActionGlyph.Dodge)
        {
            // The keyboard's only long key needs a wider backing, not tiny type.
            var tag = Rect("Space Key", r, new Vector2(.5f, .5f), new Vector2(0f, -36f), new Vector2(74f, 27f));
            Slant("Backing", tag, Vector2.zero, tag.sizeDelta, 4f, 4f, OwDark);
            Slant("Rim", tag, Vector2.zero, tag.sizeDelta, 4f, 4f, PsCross, true, 1.5f);
            var key = Label("Glyph", tag, new Vector2(.5f, .5f), Vector2.zero, tag.sizeDelta, 18, OwWhite, TextAnchor.MiddleCenter, false);
            key.text = keyboardKeys[(int)glyph];
            key.fontStyle = FontStyle.Bold;
            spaceBadge = tag.gameObject;
        }
        txt.font = UiLanguage.JapaneseFont;
        txt.text = psGlyph;
        return r;
    }

    // ⑤ 取得直後のコインと、重要な戦闘通知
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
        coinRoot.gameObject.SetActive(false);

        var feedback = Rect("KillFeed", root, new Vector2(1f, 1f), new Vector2(-136f, -92f), new Vector2(212f, 34f));
        eventGroup = feedback.gameObject.AddComponent<CanvasGroup>();
        eventGroup.alpha = 0f;
        eventGroup.blocksRaycasts = false;
        Slant("Event backing", feedback, Vector2.zero, feedback.sizeDelta, 8f, 8f, OwDark);
        eventLabel = Label("Event", feedback, new Vector2(.5f, .5f), Vector2.zero, new Vector2(190f, 30f), 17, OwWhite, TextAnchor.MiddleCenter, false);
        eventLabel.fontStyle = FontStyle.Bold;
    }

    void BuildSlimComboGuide()
    {
        var panel = Rect("Combo Guide", root, new Vector2(0f, 0f), new Vector2(178f, 306f), new Vector2(268f, 38f));
        Slant("Hint backing", panel, Vector2.zero, panel.sizeDelta, 10f, 10f, OwDark);
        comboHint = Label("Next action", panel, new Vector2(.5f, .5f), Vector2.zero, new Vector2(248f, 32f), 17, OwGold, TextAnchor.MiddleCenter, false);
        comboHint.fontStyle = FontStyle.Bold;
        comboHint.font = UiLanguage.JapaneseFont; // パッドの □ / △ も表示可能なフォント
        comboGuideRoot = panel.gameObject;
        comboGuideRoot.SetActive(false);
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

        resultScore = Label("Final score", clearPanel, new Vector2(.5f, .5f), new Vector2(0f, 86f), new Vector2(548f, 64f), 44, OwWhite, TextAnchor.MiddleCenter, false, true);
        resultScore.fontStyle = FontStyle.BoldAndItalic;
        resultRecord = Label("Personal best", clearPanel, new Vector2(.5f, .5f), new Vector2(0f, 32f), new Vector2(548f, 38f), 22, OwGold, TextAnchor.MiddleCenter, false);
        resultRecord.fontStyle = FontStyle.Bold;
        clearStats = Label("Stage stats", clearPanel, new Vector2(.5f, .5f), new Vector2(0f, -45f), new Vector2(548f, 100f), 19, OwSilver, TextAnchor.MiddleCenter, false);
        clearStats.lineSpacing = 1.2f;
        resultTip = Label("Next run tip", clearPanel, new Vector2(.5f, .5f), new Vector2(0f, -127f), new Vector2(548f, 32f), 18, OwEmerald, TextAnchor.MiddleCenter, false);
        resultTip.fontStyle = FontStyle.Bold;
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

        UpdatePrompts();
        float dt = Time.unscaledDeltaTime;
        float blend = 1f - Mathf.Exp(-12f * dt);

        // 左下 HP ユニット更新（10分割斜め白セグメント＋被弾シェイク）
        UpdateHealthUnit(gm, dt, blend);
        UpdateCoinCounter(gm, dt);
        UpdateComboCounter(gm, dt);
        UpdateObjectiveBar(gm);
        UpdateUltAndSkillDeck(dt, blend);
        UpdateComboGuide(gm);
        eventGroup.alpha = Mathf.Clamp01((eventUntil - Time.unscaledTime) / .3f);
        UpdateReactionStrip();
        UpdateTacticalGuide(dt);

        string bannerTxt = gm.BannerRemaining > 0f ? gm.BannerText : "";
        // 通常のウェーブ番号だけは上部に集約し、ボスやクリア演出は残す。
        if (!gm.IsEndless && !BattleLoadout.IsTutorial && bannerTxt == currentWaveBanner) bannerTxt = "";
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
            hpPanelRoot.anchoredPosition = new Vector2(42f, 52f);
            hpPanelRoot.DOShakeAnchorPos(.28f, new Vector2(14f, 5f), 26, 90f, false, true).SetUpdate(true);
        }
        lastPlayerHp = player.Hp;

        float hp = Mathf.Clamp01(player.Hp / Mathf.Max(1f, player.maxHp));
        // 被弾は即時反映。失った分だけを別色で最大0.65秒残す。
        displayedHp = hp < displayedHp ? hp : Mathf.Lerp(displayedHp, hp, blend);
        trailingHp = Mathf.MoveTowards(trailingHp, hp, dt * 1.55f);

        bool lowHp = !player.IsDead && hp <= .35f;
        float dangerPulse = lowHp ? (.5f + .5f * Mathf.Sin(Time.unscaledTime * 8.5f)) : 0f;
        Color segCol = lowHp
            ? Color.Lerp(OwRed, new Color(1f, .55f, .35f), dangerPulse)
            : OwWhite;
        hpSegmentedBar.SetValues(displayedHp, trailingHp, segCol);
        hpCurrentLabel.color = lowHp ? Color.Lerp(OwWhite, OwRed, dangerPulse) : OwWhite;
        int current = Mathf.CeilToInt(player.Hp);
        int maximum = Mathf.CeilToInt(player.maxHp);
        if (current != shownHp)
        {
            shownHp = current;
            hpCurrentLabel.text = current.ToString();
        }
        if (maximum != shownMaxHp)
        {
            shownMaxHp = maximum;
            hpMaxLabel.text = "/ " + maximum;
        }

        // 残り35%以下ではポートレートの縁もHPバーと同じ色で脈動させる。
        Color elemCol = ElementUtil.GetColor(player.CurrentElement);
        portraitOuterRing.color = lowHp ? segCol : player.InWindDomain ? OwEmerald : elemCol;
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

    void UpdateCoinCounter(GameManager gm, float dt)
    {
        bool showCoins = !BattleLoadout.IsTutorial && Time.unscaledTime - gm.LastCoinAt < 1.7f;
        if (coinRoot.gameObject.activeSelf != showCoins) coinRoot.gameObject.SetActive(showCoins);
        if (!showCoins) return;
        if (gm.Coins != lastCoins)
        {
            if (lastCoins >= 0 && gm.Coins > lastCoins)
            {
                coinGainAlpha = 1f;
                coinGainLabel.text = "+" + (gm.Coins - lastCoins);
                coinRoot.DOKill(true);
                coinRoot.localScale = Vector3.one;
                coinRoot.DOPunchScale(new Vector3(.15f, .15f, 0f), .22f, 6, .55f).SetUpdate(true);
            }
            lastCoins = gm.Coins;
            coinCountLabel.text = gm.Coins.ToString("N0");
        }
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
        bool showObjective = !isTut && gm.State == GameManager.GameState.Playing;
        if (stageObjectiveRoot.activeSelf != showObjective) stageObjectiveRoot.SetActive(showObjective);
        if (trainingPillRoot != null && trainingPillRoot.activeSelf != isTut) trainingPillRoot.SetActive(isTut);
        if (!showObjective)
        {
            bossPanel.gameObject.SetActive(false);
            return;
        }

        // タイマーや毎フレームの書式化を避け、表示に関わる値の変化だけ拾う。
        int wave = spawner == null ? 1 : Mathf.Max(1, gm.IsEndless ? spawner.EndlessPhase : spawner.Wave);
        int score = gm.IsEndless ? gm.LiveScore : 0;
        // 最終ウェーブ終了からボス出現までは撃破数が変わらない。
        var objective = (wave, gm.Kills, score, UiLanguage.English, hasBoss);
        if (lastObjective != objective)
        {
            lastObjective = objective;
            objectiveLabel.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
            if (gm.IsEndless)
            {
                int best = gm.PreviousBestScore;
                bool ahead = best > 0 && score > best;
                waveLabel.text = $"SCORE  {score:N0}";
                string target = best == 0 ? UiLanguage.Pick("初記録に挑戦", "SET A BEST")
                    : ahead ? UiLanguage.Pick("自己ベスト超え", "AHEAD OF BEST")
                    : UiLanguage.Pick($"ベスト {best:N0}", $"BEST {best:N0}");
                objectiveLabel.text = $"PHASE {wave}   /   {target}";
                objectiveLabel.color = ahead ? OwGold : OwWhite;
                SetBar(objectiveFill, (gm.Kills % EnemySpawner.KillsPerEndlessPhase) / (float)EnemySpawner.KillsPerEndlessPhase, 456f);
            }
            else
            {
                UpdateWaveObjective(wave, gm.Kills, hasBoss);
            }
        }

        bossPanel.gameObject.SetActive(hasBoss);
        if (hasBoss)
        {
            bossLabel.text = boss.IsBroken ? "BREAK! — CHANCE!" : "STONE GUARDIAN";
            SetBar(bossFill, boss.Hp / Mathf.Max(1f, boss.maxHp), 466f);
        }
    }

    void UpdateWaveObjective(int wave, int kills, bool hasBoss)
    {
        objectiveFill.transform.parent.gameObject.SetActive(!hasBoss);
        if (hasBoss)
        {
            waveLabel.text = "FINAL BOSS";
            objectiveLabel.text = UiLanguage.Pick("ボスを倒せ", "DEFEAT THE BOSS");
            objectiveLabel.color = OwGold;
            return;
        }

        // 撃破数だけで次のウェーブを先取りせず、実際の出現まで突破を示す。
        const int size = EnemySpawner.EnemiesPerWave;
        int remaining = Mathf.Clamp(wave * size - kills, 0, size);
        bool cleared = remaining == 0;
        currentWaveBanner = $"WAVE {wave} / {EnemySpawner.WaveCount}";
        waveLabel.text = cleared ? $"WAVE {wave} CLEAR" : currentWaveBanner;
        if (!cleared)
            objectiveLabel.text = UiLanguage.Pick($"敵を倒せ　残り{remaining}体",
                remaining == 1 ? "1 ENEMY LEFT" : $"{remaining} ENEMIES LEFT");
        else
            objectiveLabel.text = wave < EnemySpawner.WaveCount
                ? UiLanguage.Pick($"次は WAVE {wave + 1}", $"NEXT: WAVE {wave + 1}")
                : UiLanguage.Pick("次はボス戦", "NEXT: FINAL BOSS");

        objectiveLabel.color = cleared ? OwEmerald : OwWhite;
        objectiveFill.color = cleared ? OwEmerald : OwCyan;
        SetBar(objectiveFill, (size - remaining) / (float)size, 456f);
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
        ultKeyLabel.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        ultKeyLabel.text = ready ? UiLanguage.Pick("発動可", "READY") : UiLanguage.Pick("必殺", "ULT");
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
        Color heavyTint = Color.Lerp(activeElemColor, OwWhite, .28f);
        if (heavyElementCrest is ElementCrestGraphic fallback)
            fallback.SetElement(player.CurrentElement, heavyTint);
        else
            heavyElementCrest.color = heavyTint;

        bool dodgeReady = player.DodgeReadyNow;
        dodgeBtnRoot.localScale = Vector3.Lerp(dodgeBtnRoot.localScale, Vector3.one * (player.IsDodgingNow ? 1.12f : 1f), blend);
        dodgeDisc.color = dodgeReady ? new Color(.04f, .06f, .105f, .90f) : new Color(.14f, .17f, .22f, .62f);
        dodgeRing.color = dodgeReady ? PsCross : new Color(.4f, .45f, .52f, .4f);
        dodgeIcon.color = dodgeReady ? OwSilver : new Color(.60f, .66f, .74f, .55f);

        // PSダイヤモンド右端の ○ 必殺トリガー：100%未満は半透過ロック状態で直感的に判別可能、100%で黄金発光解放
        diamondUltChargeRing.fill = displayedCharge;
        diamondUltChargeRing.color = ready ? OwAmber : new Color(PsCircle.r, PsCircle.g, PsCircle.b, .72f);
        diamondUltRing.color = ready ? OwGold : new Color(PsCircle.r, PsCircle.g, PsCircle.b, .42f);
        // ロック中の減光は親のCanvasGroupで一度だけ行い、形は残す。
        diamondUltCrest.color = ready ? OwGold : OwSilver;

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
        for (int i = 0; i < 2; i++)
        {
            bool active = i == player.ActiveSlot;
            bool shiftCue = shiftReady && !active;
            Element element = i == 0 ? player.FirstElement : player.SecondElement;
            Color c = ElementUtil.GetColor(element);
            orbCrests[i].SetElement(element, (active || shiftCue) ? Color.Lerp(c, OwWhite, shiftCue ? shiftPulse * .5f : .28f) : new Color(c.r, c.g, c.b, .65f));
            orbRings[i].color = shiftCue ? Color.Lerp(OwGold, OwWhite, shiftPulse * .5f) : (active ? Color.Lerp(c, OwWhite, .55f) : new Color(c.r, c.g, c.b, .35f));
            orbDiscs[i].color = active ? Color.Lerp(new Color(.04f, .06f, .10f, .94f), c, .34f) : (shiftCue ? Color.Lerp(new Color(.04f, .06f, .10f, .92f), OwAmber, .28f * shiftPulse) : new Color(.035f, .05f, .085f, .72f));
            float targetScale = active ? 1.14f : (shiftCue ? 1.04f + shiftPulse * .08f : .88f);
            if (!DOTween.IsTweening(orbRoots[i]))
                orbRoots[i].localScale = Vector3.Lerp(orbRoots[i].localScale, Vector3.one * targetScale, blend);
            orbNameLabels[i].font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
            orbNameLabels[i].text = UiLanguage.Translate(ElementUtil.GetLabel(element));
            orbNameLabels[i].color = shiftCue ? OwGold : (active ? OwWhite : OwSilver);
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
        spotlightRoot.anchorMin = spotlightRoot.anchorMax = target.anchorMin;
        spotlightRoot.anchoredPosition = target.anchoredPosition;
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
        if (lastCallout != tutorialCallout)
        {
            lastCallout = tutorialCallout;
            spotlightCalloutText.font = UiLanguage.JapaneseFont;
            spotlightCalloutText.text = TutorialKey(tutorialFocus, inactiveOrbIdx) + "   " + tutorialCallout;
        }
    }

    static void SetGroupAlpha(CanvasGroup cg, float target, float blend)
    {
        if (cg != null) cg.alpha = Mathf.Lerp(cg.alpha, target, blend);
    }

    void UpdateComboGuide(GameManager gm)
    {
        string hint = null;
        if (!BattleLoadout.IsTutorial && !player.IsDead && gm.State == GameManager.GameState.Playing)
        {
            if (player.IsCounterReady)
                hint = padPrompts ? UiLanguage.Pick("反撃  □ / △", "COUNTER  □ / △") : UiLanguage.Pick("反撃  F / G", "COUNTER  F / G");
            else if (player.IsShiftSlashReady)
                hint = padPrompts ? UiLanguage.Pick("切替斬り  L1 / R1", "SHIFT SLASH  L1 / R1") : UiLanguage.Pick("切替斬り  Q / E", "SHIFT SLASH  Q / E");
            else if (player.LightComboStep == 2)
                hint = padPrompts ? UiLanguage.Pick("属性フィニッシュ  △", "FINISHER  △") : UiLanguage.Pick("属性フィニッシュ  G", "FINISHER  G");
        }
        if (comboGuideRoot.activeSelf != (hint != null)) comboGuideRoot.SetActive(hint != null);
        if (hint != null) comboHint.text = hint;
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
        if (Enemy.Boss != null && !Enemy.Boss.IsDead)
        {
            // 同じ位置にボスHPが出るので、フェードを待たず案内を終了する。
            guideGroup.alpha = 0f;
            guideUntil = float.NegativeInfinity;
            return;
        }
        float remaining = guideUntil - Time.unscaledTime;
        float target = (remaining > 0f && !string.IsNullOrEmpty(guideJa)) ? 1f : 0f;
        guideGroup.alpha = Mathf.MoveTowards(guideGroup.alpha, target, dt * 4.5f);
        if (guideGroup.alpha <= .01f) return;
        string text = UiLanguage.Pick(guideJa, guideEn);
        if (lastGuideText == text) return;
        lastGuideText = text;
        guideLabel.font = UiLanguage.English && !padPrompts ? latinFont : UiLanguage.JapaneseFont;
        guideLabel.text = text.Replace("[△/G]", "[△]");
        if (!padPrompts)
            guideLabel.text = guideLabel.text.Replace("[□]", "[F]").Replace("[△]", "[G]");
        // 雷嵐の城塞など、説明が折り返すときだけ背景を広げる。
        float height = Mathf.Max(32f, Mathf.Ceil(guideLabel.preferredHeight) + 8f);
        guideBackground.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        guideStripe.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
    }

    void UpdateResultPanel(GameManager gm)
    {
        if (!clearPanel.gameObject.activeSelf)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (child != clearPanel) child.gameObject.SetActive(false);
            }
            bool cleared = gm.State == GameManager.GameState.Cleared;
            clearPanel.anchorMin = clearPanel.anchorMax = new Vector2(cleared ? .74f : .5f, .5f);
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
        if (resultEnglish == UiLanguage.English) return;
        resultEnglish = UiLanguage.English;

        resultHeading.text = gm.IsEndless
            ? UiLanguage.Pick("エンドレス記録", "ENDLESS RESULT")
            : (gm.State == GameManager.GameState.Cleared ? "STAGE CLEAR" : "GAME OVER");
        resultScore.text = $"{gm.FinalScore:N0} pts";
        resultTip.font = resultRecord.font = clearStats.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        resultTip.text = gm.NextRunTip();
        resultRecord.color = gm.IsNewBestScore ? OwGold : OwCyan;
        int best = gm.PreviousBestScore;
        if (BattleLoadout.IsTutorial)
            resultRecord.text = "";
        else if (best == 0)
            resultRecord.text = gm.IsNewBestScore ? UiLanguage.Pick("初記録！", "FIRST RECORD!") : UiLanguage.Pick("次はスコア獲得を目指そう", "SCORE YOUR FIRST POINTS");
        else if (gm.IsNewBestScore)
            resultRecord.text = UiLanguage.Pick($"自己ベスト更新！  +{gm.FinalScore - best:N0} 点", $"NEW BEST!   +{gm.FinalScore - best:N0} pts");
        else
            resultRecord.text = UiLanguage.Pick($"自己ベスト {best:N0}   /   更新まであと {best - gm.FinalScore + 1:N0} 点",
                $"BEST {best:N0}   /   {best - gm.FinalScore + 1:N0} pts TO BEAT IT");

        string timeText = System.TimeSpan.FromSeconds(gm.ClearTime).ToString(gm.ClearTime >= 3600f ? @"h\:mm\:ss" : @"mm\:ss");
        string progress = gm.IsEndless
            ? $"PHASE {(spawner != null ? spawner.EndlessPhase : 1)}"
            : gm.State == GameManager.GameState.Cleared ? UiLanguage.Pick("ボス撃破", "BOSS DEFEATED")
            : gm.Kills >= GameManager.KillGoal ? UiLanguage.Pick("ボス到達", "BOSS REACHED")
            : $"WAVE {(spawner != null ? spawner.Wave : 1)} / {EnemySpawner.WaveCount}";
        int totalCoins = gm.Coins + gm.RankBonusCoins;
        clearStats.text = UiLanguage.Pick(
            $"{progress}　　撃破 {gm.Kills}体　　{timeText}\n最大コンボ {gm.MaxCombo}　　ジャスト回避 {gm.PerfectDodges}回\n獲得コイン +{totalCoins}",
            $"{progress}      {gm.Kills} KILLS      {timeText}\nMAX COMBO  {gm.MaxCombo}      PERFECT DODGES  {gm.PerfectDodges}\n+{totalCoins} COINS");
    }
}
