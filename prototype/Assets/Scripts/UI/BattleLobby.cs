using System;
using System.Collections.Generic;
using DG.Tweening;
using DgEase = DG.Tweening.Ease;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// ラウンド2ブラッシュアップ版：オリジナル・モダンコンソール風ロビー＆シームレス編成画面
// ・ModeSelect：継ぎ目のない全面グラデーション、3モード別背景、フォーカス強調、PS操作フッター
// ・Preparation：文字はみ出し＆記号化け完全解消、重複戻るボタン撤去、高コントラスト視認性、PSバッジ統一
public sealed class BattleLobby : MonoBehaviour
{
    public enum LobbyPhase { ModeSelect, Preparation }

    static readonly Color GlassDark = new Color(.042f, .058f, .092f, .90f);
    static readonly Color GlassPanel = new Color(.048f, .068f, .110f, .90f);
    static readonly Color GlassCard = new Color(.065f, .092f, .145f, .90f);
    static readonly Color GlassHover = new Color(.105f, .150f, .220f, .96f);
    static readonly Color Hairline = new Color(1f, 1f, 1f, .16f);
    static readonly Color HairlineBright = new Color(1f, 1f, 1f, .46f);
    static readonly Color Cyan = new Color(.14f, .88f, .82f, 1f);
    static readonly Color Gold = new Color(.96f, .80f, .42f, 1f);
    static readonly Color Crimson = new Color(.96f, .36f, .38f, 1f);
    static readonly Color White = new Color(.98f, .99f, 1f, 1f);
    static readonly Color Silver = new Color(.82f, .88f, .93f, 1f);
    static readonly Color LabelBright = new Color(.72f, .80f, .88f, 1f);
    static readonly Color Ink = new Color(.035f, .050f, .078f, 1f);
    static readonly Color PsCircle = new Color(1f, .46f, .42f, 1f);
    static readonly Color PsCross = new Color(.44f, .74f, 1f, 1f);

    readonly List<Action> refreshCallbacks = new List<Action>();

    CanvasGroup lobbyGroup;
    RectTransform designRoot;

    // 共通トップバー＆モード画面用左下戻る
    ElementCrestGraphic topProfileCrest;
    GameObject bottomLeftTitleBtn;

    // Phase 1：モード選択（TUTORIAL / BATTLE / ENDLESS）
    RectTransform modeSelectRoot;
    CanvasGroup modeSelectGroup;
    readonly RectTransform[] modeCards = new RectTransform[3];
    readonly SlantedPanelGraphic[] modeRims = new SlantedPanelGraphic[3];
    readonly Color[] modeAccents = { Cyan, Gold, Crimson };
    readonly GameObject[] modeFocusPips = new GameObject[3];
    readonly Button[] modeButtons = new Button[3];
    Button modeForgeButton;
    SlantedPanelGraphic modeForgeRim;
    int focusedModeIdx = 1; // 0:TUTORIAL, 1:BATTLE, 2:ENDLESS, 3:BLADE FORGE
    GameObject modeForgeReadyTag;

    // Phase 2：シームレス編成・ステータス画面
    RectTransform prepRoot;
    CanvasGroup prepGroup;
    readonly Button[] stageButtons = new Button[2];
    readonly SlantedPanelGraphic[] stageBgs = new SlantedPanelGraphic[2];
    readonly SlantedPanelGraphic[] stageRims = new SlantedPanelGraphic[2];
    readonly Button[] socketButtons = new Button[2];
    readonly SlantedPanelGraphic[] socketFrames = new SlantedPanelGraphic[2];
    readonly ElementCrestGraphic[] socketCrests = new ElementCrestGraphic[2];
    readonly BattleRingGraphic[] socketRings = new BattleRingGraphic[2];
    readonly Image[] socketBadges = new Image[2];
    readonly Button[] elemButtons = new Button[4];
    readonly SlantedPanelGraphic[] elemBorders = new SlantedPanelGraphic[4];
    readonly SlantedPanelGraphic[] elemFaces = new SlantedPanelGraphic[4];
    readonly GameObject[] reactionRows = new GameObject[2];
    readonly ElementCrestGraphic[] reactFromIcons = new ElementCrestGraphic[2];
    readonly ElementCrestGraphic[] reactToIcons = new ElementCrestGraphic[2];
    readonly Image[] reactAccents = new Image[2];
    GameObject focusBonusRow;
    ElementCrestGraphic focusCrest;
    Button prepBackButton, prepRecButton, prepForgeButton, deployButton;
    GameObject prepForgeUpBadge;

    // 選択中項目を一目で視認できる発光フォーカス枠＋▶カーソル
    RectTransform prepFocusCursor;
    SlantedPanelGraphic prepFocusFrame;
    RectTransform prepFocusArrow;
    RectTransform modeFocusArrow;
    Button[][] prepGrid;
    int prepRow = 5; // 初期フォーカスは最下段 DEPLOY
    int prepCol = 0;
    float navRepeatAt;
    float inputReadyAt;

    BladeForgeShop forgeShop;
    public bool ShopOpen => forgeShop != null && forgeShop.IsOpen;
    public LobbyPhase CurrentPhase { get; private set; } = LobbyPhase.ModeSelect;

    BattleStage stage = BattleStage.Meadow;
    BattleMode mode = BattleMode.Standard;
    Element first = Element.Fire;
    Element second = Element.Wind;
    int activeSlot;
    bool padPrompts;
    SceneFlowUI flow;
    Font latinFont;

    public void Build(SceneFlowUI owner)
    {
        flow = owner;
        latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        lobbyGroup = gameObject.AddComponent<CanvasGroup>();

        designRoot = Rect(transform, "Design Root 1920x1080", 0f, 0f, 1920f, 1080f);
        SyncDesignScale();

        BuildTopHeaderBar();
        BuildBottomLeftBackGhost();
        BuildModeSelectPhase();
        BuildPreparationPhase();

        gameObject.SetActive(false);
    }

    void OnRectTransformDimensionsChange() => SyncDesignScale();

    void SyncDesignScale()
    {
        if (designRoot == null) return;
        var parentRt = transform as RectTransform;
        if (parentRt == null) return;
        Rect r = parentRt.rect;
        if (r.width > 1f && r.height > 1f)
            designRoot.localScale = Vector3.one * Mathf.Min(r.width / 1920f, r.height / 1080f);
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // 1. 共通トップバー（安全余白 44px）
    // ─────────────────────────────────────────────────────────────────────────────
    void BuildTopHeaderBar()
    {
        var brandPill = Rect(designRoot, "TopLeft Brand", -710f, 474f, 412f, 52f);
        Slant(brandPill, "Bg", 0f, 0f, 412f, 52f, 0f, -14f, GlassDark).raycastTarget = false;
        Slant(brandPill, "Rim", 0f, 0f, 412f, 52f, 0f, -14f, Hairline, true, 1.2f).raycastTarget = false;
        Box(brandPill, "Accent", -204f, 0f, 4f, 52f, Cyan);

        topProfileCrest = CrestIcon(brandPill, "Brand Crest", -174f, 0f, 26f, Element.Fire);
        var title = SharpText(brandPill, "Brand Title", -44f, 0f, 210f, 34f, 21, White,
            () => "ELEMENT SHIFT", TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
        AddShadow(title.gameObject);

        Box(brandPill, "Sep", 72f, 0f, 1.5f, 22f, HairlineBright);
        SharpText(brandPill, "Lv Tag", 136f, 0f, 112f, 26f, 15, Cyan,
            () => $"RANK LV.{1 + TotalUpgradeLevels()}", TextAnchor.MiddleCenter, FontStyle.Bold);

        // 右上ステータス帯
        var resBar = Rect(designRoot, "TopRight Status", 614f, 474f, 604f, 52f);
        Slant(resBar, "Bg", 0f, 0f, 604f, 52f, -14f, 0f, GlassDark).raycastTarget = false;
        Slant(resBar, "Rim", 0f, 0f, 604f, 52f, -14f, 0f, Hairline, true, 1.2f).raycastTarget = false;

        var coinIcon = Rect(resBar, "Coin Icon", -254f, 0f, 22f, 22f).gameObject.AddComponent<ElementCrestGraphic>();
        coinIcon.shape = ElementCrestGraphic.ShapeKind.CoinEmblem;
        coinIcon.color = Gold;
        coinIcon.raycastTarget = false;
        SharpText(resBar, "Coin Val", -176f, 0f, 118f, 30f, 22, White,
            () => PermanentUpgrades.BankCoins.ToString("N0"), TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);

        Box(resBar, "Sep1", -104f, 0f, 1.2f, 22f, Hairline);

        // 明度を引き上げた PWR ラベル
        SharpText(resBar, "Pwr Label", -68f, 0f, 54f, 22f, 13, LabelBright, () => "PWR", TextAnchor.MiddleRight, FontStyle.Bold);
        SharpText(resBar, "Pwr Val", 14f, 0f, 98f, 30f, 22, Gold,
            () => PermanentUpgrades.PowerRating().ToString("N0"), TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);

        Box(resBar, "Sep2", 78f, 0f, 1.2f, 22f, Hairline);

        BuildHeaderIconButton(resBar, "Lang Btn", 122f, 62f, () => UiLanguage.English ? "EN" : "JP", () => flow.ToggleLanguage());
        BuildHeaderIconButton(resBar, "Help Btn", 190f, 54f, () => "?", () => flow.ToggleHelp());
        BuildHeaderIconButton(resBar, "Set Btn", 256f, 64f, () => "≡", () => flow.OpenSettings());
    }

    void BuildHeaderIconButton(Transform parent, string name, float x, float w, Func<string> glyph, Action onClick)
    {
        var rt = Rect(parent, name, x, 0f, w, 38f);
        var bg = Slant(rt, "Bg", 0f, 0f, w, 38f, -8f, -8f, new Color(1f, 1f, 1f, .08f));
        bg.raycastTarget = true;
        SharpText(rt, "Glyph", 0f, 0f, w - 8f, 30f, 17, White, glyph, TextAnchor.MiddleCenter, FontStyle.Bold);
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.None;
        var motion = rt.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = bg;
        motion.normal = new Color(1f, 1f, 1f, .08f);
        motion.highlighted = new Color(.14f, .88f, .82f, .38f);
        motion.hoverScale = 1.04f;
        motion.clickSound = UiSfx.Kind.Tab;
        btn.onClick.AddListener(() => onClick?.Invoke());
    }

    void BuildBottomLeftBackGhost()
    {
        // ModeSelect画面のみ表示（編成画面での二重表示を完全に解消）
        var rt = Rect(designRoot, "Back Title Ghost", -822f, -474f, 192f, 44f);
        bottomLeftTitleBtn = rt.gameObject;
        var bg = Slant(rt, "Bg", 0f, 0f, 192f, 44f, 0f, -12f, new Color(.05f, .075f, .12f, .86f));
        bg.raycastTarget = true;
        Slant(rt, "Rim", 0f, 0f, 192f, 44f, 0f, -12f, new Color(1f, 1f, 1f, .24f), true, 1.3f).raycastTarget = false;

        BuildMiniPsBadge(rt, -64f, 0f, 24f, "○", PsCircle);
        BodyLabel(rt, "Label", 14f, 0f, 128f, 32f, 15, White,
            () => L("タイトルへ戻る", "TITLE"), TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;

        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.None;
        var motion = rt.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = bg;
        motion.normal = new Color(.05f, .075f, .12f, .86f);
        motion.highlighted = GlassHover;
        motion.clickSound = UiSfx.Kind.Back;
        btn.onClick.AddListener(() => flow.CloseLobby());
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // 2. Phase 1：モード選択（01 TUTORIAL / 02 BATTLE / 03 ENDLESS）
    // ─────────────────────────────────────────────────────────────────────────────
    void BuildModeSelectPhase()
    {
        modeSelectRoot = Rect(designRoot, "Phase ModeSelect", 488f, -14f, 780f, 800f);
        modeSelectGroup = modeSelectRoot.gameObject.AddComponent<CanvasGroup>();

        // 視認性の高いダークバック付きセクションヘッダー
        var hdrPill = Rect(modeSelectRoot, "Section Pill", -196f, 356f, 348f, 34f);
        Slant(hdrPill, "HdrBg", 0f, 0f, 348f, 34f, 0f, -12f, new Color(.04f, .06f, .10f, .78f)).raycastTarget = false;
        Box(hdrPill, "HdrSpine", -172f, 0f, 4f, 34f, Cyan);
        var hdr = SharpText(hdrPill, "Section Heading", 8f, 0f, 316f, 28f, 15, White,
            () => "SELECT OPERATION MODE", TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
        AddShadow(hdr.gameObject);

        Sprite meadowThumb = LoadStageSprite("UI/StageThumb_Meadow");
        Sprite stormThumb = LoadStageSprite("UI/StageThumb_Storm");

        // 順番厳守：01 TUTORIAL → 02 BATTLE → 03 ENDLESS（3枚すべて異なる背景ビジュアル）
        modeCards[0] = BuildModeCard(0, 224f, "01", "TUTORIAL",
            () => L("基本攻撃・属性反応・回避・必殺技をステップ形式で習得", "Master combos, reactions, dodging & ULT step-by-step"),
            () => L("5 STEPS ▶", "5 STEPS ▶"), Cyan, null, StartTutorialImmediately);

        modeCards[1] = BuildModeCard(1, 48f, "02", "BATTLE",
            () => L($"{EnemySpawner.EnemiesPerWave}体ずつ{EnemySpawner.WaveCount}ウェーブ。最後にボスを倒せ",
                $"Clear {EnemySpawner.WaveCount} waves of {EnemySpawner.EnemiesPerWave}, then defeat the boss"),
            () => L("編成へ進む ▶", "LOADOUT ▶"), Gold, meadowThumb, () => EnterPreparation(BattleMode.Standard));

        modeCards[2] = BuildModeCard(2, -128f, "03", "ENDLESS",
            () => L("生き延びてコンボをつなぎ、ハイスコアを狙え", "Stay alive and chain combos to beat your high score"),
            () => L("編成へ進む ▶", "LOADOUT ▶"), Crimson, stormThumb, () => EnterPreparation(BattleMode.Endless));

        // 3カード下：BLADE FORGE バー
        var forgeRt = Rect(modeSelectRoot, "Mode Forge Bar", 0f, -286f, 740f, 76f);
        var forgeBg = Slant(forgeRt, "Bg", 0f, 0f, 740f, 76f, 14f, 0f, GlassPanel);
        forgeBg.raycastTarget = true;
        modeForgeRim = Slant(forgeRt, "Rim", 0f, 0f, 740f, 76f, 14f, 0f, Hairline, true, 1.4f);
        modeForgeRim.raycastTarget = false;
        Box(forgeRt, "Left Bar", -360f, 0f, 4f, 52f, Gold);

        var fIcon = Rect(forgeRt, "Forge Coin", -324f, 0f, 26f, 26f).gameObject.AddComponent<ElementCrestGraphic>();
        fIcon.shape = ElementCrestGraphic.ShapeKind.CoinEmblem;
        fIcon.color = Gold;
        fIcon.raycastTarget = false;

        SharpText(forgeRt, "Forge Title", -124f, 12f, 340f, 28f, 21, White,
            () => L("BLADE FORGE  /  魔剣強化", "BLADE FORGE"), TextAnchor.MiddleLeft, FontStyle.Bold);
        BodyLabel(forgeRt, "Forge Sub", -104f, -15f, 380f, 22f, 14, Silver,
            () => L($"コインで基礎能力・攻撃力を恒久強化（合計 Lv.{TotalUpgradeLevels()}）",
                    $"Permanently upgrade stats with coins (Total Lv.{TotalUpgradeLevels()})"), TextAnchor.MiddleLeft);

        var readyRt = Rect(forgeRt, "Forge Ready Pill", 224f, 0f, 162f, 34f);
        Slant(readyRt, "Pill Bg", 0f, 0f, 162f, 34f, -8f, -8f, Cyan).raycastTarget = false;
        SharpText(readyRt, "Pill Text", 0f, 0f, 148f, 26f, 14, Ink,
            () => L("✦ 強化可能", "✦ UPGRADE READY"), TextAnchor.MiddleCenter, FontStyle.Bold);
        modeForgeReadyTag = readyRt.gameObject;

        SharpText(forgeRt, "Forge Arrow", 336f, 0f, 30f, 32f, 22, Gold, () => "→", TextAnchor.MiddleCenter, FontStyle.Bold);

        var fBtn = forgeRt.gameObject.AddComponent<Button>();
        fBtn.targetGraphic = forgeBg;
        fBtn.transition = Selectable.Transition.None;
        var fMotion = forgeRt.gameObject.AddComponent<MenuButtonMotion>();
        fMotion.targetGraphic = forgeBg;
        fMotion.normal = GlassPanel;
        fMotion.highlighted = GlassHover;
        fMotion.hoverScale = 1.015f;
        fMotion.clickSound = UiSfx.Kind.Open;
        fBtn.onClick.AddListener(OpenForgeShop);
        modeForgeButton = fBtn;
        var fTrig = forgeRt.gameObject.AddComponent<EventTrigger>();
        AddHover(fTrig, () => SetFocusedMode(3, selectUi: true), null);

        // Unity自動ナビゲーションを無効化し、BattleLobby側の十字ボタン2D制御へ一本化（二重移動防止）
        for (int i = 0; i < 3; i++) SetNavNone(modeButtons[i]);
        SetNavNone(modeForgeButton);

        // ModeSelect用の発光 ▶ カーソル（選択中カードの左端に寄り添う）
        modeFocusArrow = Rect(modeSelectRoot, "Mode Focus Arrow", -398f, 48f, 34f, 34f);
        var mArrowTxt = SharpText(modeFocusArrow, "Glyph", 0f, 0f, 34f, 34f, 26, Gold, () => "▶", TextAnchor.MiddleCenter, FontStyle.Bold);
        AddShadow(mArrowTxt.gameObject);

        // 右下PS操作ガイドフッター（PS5基準：十字キー選択 / × 決定 / ○ 戻る）
        var footer = Rect(modeSelectRoot, "PS Control Footer", 126f, -366f, 488f, 34f);
        Slant(footer, "Bg", 0f, 0f, 488f, 34f, -10f, 0f, new Color(.04f, .06f, .10f, .84f)).raycastTarget = false;
        Slant(footer, "Rim", 0f, 0f, 488f, 34f, -10f, 0f, Hairline, true, 1f).raycastTarget = false;
        BodyLabel(footer, "Hint", 4f, 0f, 464f, 26f, 16, White,
            () => padPrompts
                ? L("十字キー ↑↓：選択     ×：決定     ○：戻る", "D-PAD: SELECT     ×: CONFIRM     ○: BACK")
                : L("↑↓：選択     Enter：決定     Esc：戻る", "↑↓: SELECT     Enter: CONFIRM     Esc: BACK"),
            TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
    }

    RectTransform BuildModeCard(int idx, float cy, string indexNum, string engTitle, Func<string> subtitle,
        Func<string> pillText, Color accent, Sprite thumb, Action onClick)
    {
        const float w = 740f;
        const float h = 156f;
        var root = Rect(modeSelectRoot, "Mode Card " + engTitle, 0f, cy, w, h);

        var maskGo = new GameObject("Card Mask", typeof(RectTransform), typeof(SlantedPanelGraphic), typeof(Mask));
        var maskRt = maskGo.GetComponent<RectTransform>();
        maskRt.SetParent(root, false);
        maskRt.sizeDelta = new Vector2(w, h);
        var maskGfx = maskGo.GetComponent<SlantedPanelGraphic>();
        maskGfx.leftSkew = 18f;
        maskGfx.rightSkew = 0f;
        maskGfx.color = GlassPanel;
        maskGfx.raycastTarget = true;
        maskGo.GetComponent<Mask>().showMaskGraphic = true;

        if (thumb != null)
        {
            // カード全面にサムネイルを敷き、水平グラデーションで継ぎ目ゼロに溶け込ませる
            var photo = new GameObject("Thumb", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            photo.rectTransform.SetParent(maskRt, false);
            photo.rectTransform.anchoredPosition = new Vector2(40f, 0f);
            photo.rectTransform.sizeDelta = new Vector2(w + 80f, h + 30f);
            photo.sprite = thumb;
            photo.color = new Color(1f, 1f, 1f, .42f);
            photo.raycastTarget = false;
        }
        else
        {
            // 01 TUTORIAL 専用：戦場写真と被らない幾何学トレーニンググリッド背景
            var gridBg = Slant(maskRt, "Training Wash", 0f, 0f, w, h, 0f, 0f, new Color(.04f, .09f, .14f, .96f));
            gridBg.useHorizontalGradient = true;
            gridBg.rightColor = new Color(.06f, .34f, .36f, .78f);
            gridBg.raycastTarget = false;

            for (int g = 0; g < 6; g++)
            {
                var stripe = Slant(maskRt, "Grid " + g, 120f + g * 54f, 0f, 16f, h, 28f, 28f, new Color(.22f, .95f, .88f, .10f));
                stripe.raycastTarget = false;
            }
            var trCrest = Rect(maskRt, "Training Crest", 240f, 0f, 120f, 120f).gameObject.AddComponent<ElementCrestGraphic>();
            trCrest.shape = ElementCrestGraphic.ShapeKind.SwordSlashIcon;
            trCrest.color = new Color(.22f, .95f, .88f, .14f);
            trCrest.raycastTarget = false;
        }

        // 左端完全濃色 → 右端シームレス透過の滑らかグラデーション（縦の継ぎ目ゼロ！）
        var fade = Slant(maskRt, "Glass Fade", 0f, 0f, w, h, 0f, 0f, new Color(.042f, .058f, .096f, .98f));
        fade.useHorizontalGradient = true;
        fade.rightColor = new Color(accent.r * .22f, accent.g * .22f, accent.b * .22f, .44f);
        fade.raycastTarget = false;

        // 左端アクセントエッジ
        var leftBar = Slant(maskRt, "Accent Edge", -w * .5f + 13f, 0f, 24f, h, 18f, 18f, accent);
        leftBar.raycastTarget = false;

        // 外枠リム（フォーカス時に太く明るく点灯）
        var rim = Slant(root, "Rim", 0f, 0f, w, h, 18f, 0f, Hairline, true, 1.5f);
        rim.raycastTarget = false;
        modeRims[idx] = rim;

        // 番号タグとシャープなサンセリフ斜体タイトル（干渉ゼロの明確な縦余白 10px）
        var numTag = Rect(root, "Num Pill", -298f, 44f, 52f, 22f);
        Slant(numTag, "NumBg", 0f, 0f, 52f, 22f, -6f, -6f, new Color(accent.r, accent.g, accent.b, .22f)).raycastTarget = false;
        SharpText(numTag, "NumTxt", 0f, 0f, 46f, 20f, 13, accent, () => indexNum, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);

        // 選択中アクティブドット（番号タグの右）
        var pip = Rect(root, "Focus Pip", -232f, 44f, 64f, 20f);
        SharpText(pip, "PipTxt", 0f, 0f, 64f, 20f, 11, accent, () => "● ACTIVE", TextAnchor.MiddleLeft, FontStyle.Bold);
        modeFocusPips[idx] = pip.gameObject;

        var titleTxt = SharpText(root, "Title", -104f, 2f, 456f, 48f, 38, White, () => engTitle, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
        AddShadow(titleTxt.gameObject);

        BodyLabel(root, "Subtitle", -8f, -44f, 648f, 30f, 19, White, subtitle, TextAnchor.MiddleLeft);

        // 視認性を強化した右側アクションピル（高さ 40px、文字 15px Bold）
        var pill = Rect(root, "Action Pill", 252f, 0f, 162f, 40f);
        Slant(pill, "PillBg", 0f, 0f, 162f, 40f, -9f, -9f, new Color(.04f, .062f, .105f, .88f)).raycastTarget = false;
        Slant(pill, "PillRim", 0f, 0f, 162f, 40f, -9f, -9f, accent, true, 1.6f).raycastTarget = false;
        SharpText(pill, "PillTxt", 0f, 0f, 148f, 28f, 15, White, pillText, TextAnchor.MiddleCenter, FontStyle.Bold);

        var btn = root.gameObject.AddComponent<Button>();
        btn.targetGraphic = maskGfx;
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() =>
        {
            if (Time.unscaledTime < inputReadyAt) return;
            UiSfx.Play(UiSfx.Kind.Confirm);
            onClick?.Invoke();
        });
        modeButtons[idx] = btn;

        var trig = root.gameObject.AddComponent<EventTrigger>();
        AddHover(trig, () => SetFocusedMode(idx, selectUi: true), null);
        var onSel = new EventTrigger.Entry { eventID = EventTriggerType.Select };
        onSel.callback.AddListener(_ => SetFocusedMode(idx, selectUi: false));
        trig.triggers.Add(onSel);

        return root;
    }

    void SetFocusedMode(int idx, bool selectUi = true)
    {
        focusedModeIdx = Mathf.Clamp(idx, 0, 3);
        Button targetBtn = focusedModeIdx < 3 ? modeButtons[focusedModeIdx] : modeForgeButton;
        if (selectUi && targetBtn != null && EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject != targetBtn.gameObject)
        {
            targetBtn.Select();
        }
        for (int i = 0; i < 3; i++)
        {
            bool active = i == focusedModeIdx;
            if (modeCards[i] != null)
                modeCards[i].DOAnchorPosX(active ? -18f : 0f, .18f).SetEase(DgEase.OutCubic).SetUpdate(true);
            if (modeRims[i] != null)
            {
                modeRims[i].color = active ? modeAccents[i] : Hairline;
                modeRims[i].stroke = active ? 2.8f : 1.4f;
                modeRims[i].SetVerticesDirty();
            }
            if (modeFocusPips[i] != null)
                modeFocusPips[i].SetActive(active);
        }
        if (modeForgeRim != null)
        {
            bool forgeActive = focusedModeIdx == 3;
            modeForgeRim.color = forgeActive ? Gold : Hairline;
            modeForgeRim.stroke = forgeActive ? 2.8f : 1.4f;
            modeForgeRim.SetVerticesDirty();
            if (modeForgeButton != null)
                ((RectTransform)modeForgeButton.transform).DOAnchorPosX(forgeActive ? -14f : 0f, .18f).SetEase(DgEase.OutCubic).SetUpdate(true);
        }
        if (modeFocusArrow != null)
        {
            float targetY = focusedModeIdx < 3 && modeCards[focusedModeIdx] != null
                ? modeCards[focusedModeIdx].anchoredPosition.y : -286f;
            modeFocusArrow.DOKill();
            modeFocusArrow.DOAnchorPosY(targetY, .16f).SetEase(DgEase.OutCubic).SetUpdate(true);
        }
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // 3. Phase 2：シームレス編成・ステータス画面
    // ─────────────────────────────────────────────────────────────────────────────
    void BuildPreparationPhase()
    {
        prepRoot = Rect(designRoot, "Phase Preparation", 454f, -20f, 844f, 832f);
        prepGroup = prepRoot.gameObject.AddComponent<CanvasGroup>();

        // 繊細なシアン／白ハイライト枠付きオブシディアンガラス
        Slant(prepRoot, "Prep Glass", 0f, 0f, 844f, 832f, 20f, 0f, new Color(.044f, .062f, .102f, .90f)).raycastTarget = false;
        Slant(prepRoot, "Prep Rim", 0f, 0f, 844f, 832f, 20f, 0f, new Color(.35f, .90f, .86f, .36f), true, 1.5f).raycastTarget = false;

        // ── A. ヘッダー（モード名 ＋ 唯一の「× モード選択」戻りボタン）
        SharpText(prepRoot, "Prep Mode Tag", -178f, 380f, 410f, 36f, 26, White,
            () => mode == BattleMode.Endless ? "ENDLESS  //  LOADOUT" : "BATTLE  //  LOADOUT",
            TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);

        var backModeRt = Rect(prepRoot, "Back Mode Btn", 296f, 380f, 180f, 38f);
        var backModeBg = Slant(backModeRt, "Bg", 0f, 0f, 180f, 38f, -8f, -8f, new Color(1f, 1f, 1f, .09f));
        backModeBg.raycastTarget = true;
        Slant(backModeRt, "Rim", 0f, 0f, 180f, 38f, -8f, -8f, HairlineBright, true, 1.3f).raycastTarget = false;
        BuildMiniPsBadge(backModeRt, -60f, 0f, 22f, "○", PsCircle);
        BodyLabel(backModeRt, "Label", 14f, 0f, 120f, 26f, 14, White, () => L("モード選択", "MODES"), TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
        prepBackButton = backModeRt.gameObject.AddComponent<Button>();
        prepBackButton.targetGraphic = backModeBg;
        prepBackButton.transition = Selectable.Transition.None;
        prepBackButton.onClick.AddListener(ReturnToModeSelect);

        Box(prepRoot, "Hdr Rule", 6f, 352f, 768f, 1.2f, Hairline);

        // ── B. 戦場選択（2カード横並び・全面グラデーションで文字読みやすさ100%）
        SharpText(prepRoot, "Stage Hdr", -216f, 330f, 340f, 22f, 13, Cyan,
            () => L("01  ARENA  /  戦場選択", "01  ARENA SELECT"), TextAnchor.MiddleLeft, FontStyle.Bold);

        Sprite meadowThumb = LoadStageSprite("UI/StageThumb_Meadow");
        Sprite stormThumb = LoadStageSprite("UI/StageThumb_Storm");
        BuildStageChip(0, -186f, 268f, 372f, 92f, meadowThumb);
        BuildStageChip(1, 198f, 268f, 372f, 92f, stormThumb);

        // ── C. 2属性ビルド（ソケット2枠 + 4属性パレット + 推奨 + 反応プレビュー）
        SharpText(prepRoot, "Build Hdr", -216f, 198f, 340f, 22f, 13, Cyan,
            () => L("02  ELEMENTS  /  2属性編成", "02  ELEMENTAL LOADOUT"), TextAnchor.MiddleLeft, FontStyle.Bold);

        var recRt = Rect(prepRoot, "Auto Rec Btn", 282f, 198f, 204f, 30f);
        var recBg = Slant(recRt, "Bg", 0f, 0f, 204f, 30f, -8f, -8f, new Color(.08f, .24f, .26f, .94f));
        recBg.raycastTarget = true;
        Slant(recRt, "Rim", 0f, 0f, 204f, 30f, -8f, -8f, Cyan, true, 1.3f).raycastTarget = false;
        SharpText(recRt, "Txt", 0f, 0f, 190f, 22f, 12, White,
            () => L("✦ 推奨属性を自動装備", "✦ AUTO RECOMMENDED"), TextAnchor.MiddleCenter, FontStyle.Bold);
        prepRecButton = recRt.gameObject.AddComponent<Button>();
        prepRecButton.targetGraphic = recBg;
        prepRecButton.transition = Selectable.Transition.None;
        prepRecButton.onClick.AddListener(ApplyRecommended);

        BuildPrepSocket(0, -186f, 126f, 372f, 96f);
        BuildPrepSocket(1, 198f, 126f, 372f, 96f);

        // 4属性パレット（2段クリーンレイアウト：はみ出し＆記号化け完全解消！）
        for (int i = 0; i < 4; i++)
        {
            float ex = -278f + i * 189f;
            BuildPrepElementGem((Element)i, i, ex, 34f, 178f, 66f);
        }

        // 属性反応プレビュー（2行）
        for (int r = 0; r < 2; r++)
            BuildPrepReactionRow(r, 6f, -38f - r * 54f, 758f, 48f);

        // 同属性特化ボーナス行
        var foc = Rect(prepRoot, "Focus Bonus Row", 6f, -64f, 758f, 84f);
        focusBonusRow = foc.gameObject;
        Slant(foc, "Bg", 0f, 0f, 758f, 84f, -10f, -10f, new Color(.06f, .16f, .20f, .92f)).raycastTarget = false;
        Slant(foc, "Rim", 0f, 0f, 758f, 84f, -10f, -10f, Gold, true, 1.5f).raycastTarget = false;
        focusCrest = CrestIcon(foc, "Crest", -326f, 0f, 40f, Element.Fire);
        int bonusPct = Mathf.RoundToInt((BattleLoadout.FocusedReactionMultiplier - 1f) * 100f);
        SharpText(foc, "Title", -96f, 14f, 390f, 26f, 19, Gold,
            () => L("単属性特化ボーナス発動中", "SINGLE-ELEMENT FOCUS ACTIVE"), TextAnchor.MiddleLeft, FontStyle.Bold);
        BodyLabel(foc, "Desc", -66f, -16f, 450f, 24f, 15, Cyan,
            () => L($"同属性の2枠装備により属性反応の直接追加ダメージ＋{bonusPct}%", $"Duplicate element grants +{bonusPct}% direct reaction damage"), TextAnchor.MiddleLeft);

        // ── D. キャラクターステータス＆クイック強化行
        Box(prepRoot, "Stat Rule", 6f, -132f, 768f, 1.2f, Hairline);
        SharpText(prepRoot, "Stat Hdr", -216f, -154f, 340f, 22f, 13, Cyan,
            () => L("03  STATUS  /  現在ステータス", "03  CHARACTER STATUS"), TextAnchor.MiddleLeft, FontStyle.Bold);

        string[] statLabels = { "MAX HP", "ATK", "REACTION", "ULT GAIN", "SPEED" };
        Func<string>[] statValues =
        {
            () => Mathf.RoundToInt(PermanentUpgrades.BaseMaxHp + PermanentUpgrades.BonusMaxHp).ToString(),
            () => $"×{PermanentUpgrades.AttackMultiplier:F2}",
            () => $"×{PermanentUpgrades.ReactionMultiplier:F2}",
            () => $"×{PermanentUpgrades.GaugeMultiplier:F2}",
            () => $"×{PermanentUpgrades.SpeedMultiplier:F2}",
        };
        for (int i = 0; i < 5; i++)
        {
            int capIdx = i;
            float sx = -302f + i * 116f;
            var box = Rect(prepRoot, "Stat " + statLabels[capIdx], sx, -214f, 108f, 76f);
            Slant(box, "Bg", 0f, 0f, 108f, 76f, -6f, -6f, new Color(.04f, .06f, .10f, .88f)).raycastTarget = false;
            Slant(box, "Rim", 0f, 0f, 108f, 76f, -6f, -6f, Hairline, true, 1f).raycastTarget = false;
            SharpText(box, "Lbl", 0f, 20f, 96f, 18f, 11, LabelBright, () => statLabels[capIdx], TextAnchor.MiddleCenter, FontStyle.Bold);
            SharpText(box, "Val", 0f, -10f, 98f, 32f, 22, White, () => statValues[capIdx](), TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
        }

        // 右隣：魔剣強化ボタン（枠内にスッキリ収めた UP! タグ付き・浮遊丸点なし）
        var qForge = Rect(prepRoot, "Prep Forge Btn", 294f, -214f, 186f, 76f);
        var qForgeBg = Slant(qForge, "Bg", 0f, 0f, 186f, 76f, -8f, -8f, new Color(.12f, .14f, .20f, .94f));
        qForgeBg.raycastTarget = true;
        Slant(qForge, "Rim", 0f, 0f, 186f, 76f, -8f, -8f, Gold, true, 1.5f).raycastTarget = false;
        SharpText(qForge, "Main", 0f, 12f, 166f, 26f, 16, Gold, () => L("✦ 魔剣強化", "✦ FORGE +"), TextAnchor.MiddleCenter, FontStyle.Bold);
        BodyLabel(qForge, "Sub", 0f, -16f, 166f, 22f, 13, Silver,
            () => L($"コイン {PermanentUpgrades.BankCoins:N0}", $"Coins {PermanentUpgrades.BankCoins:N0}"), TextAnchor.MiddleCenter);

        var upTag = Rect(qForge, "Up Tag", 56f, 26f, 44f, 18f);
        Slant(upTag, "UpBg", 0f, 0f, 44f, 18f, -4f, -4f, Cyan).raycastTarget = false;
        SharpText(upTag, "UpTxt", 0f, 0f, 40f, 16f, 10, Ink, () => "UP!", TextAnchor.MiddleCenter, FontStyle.Bold);
        prepForgeUpBadge = upTag.gameObject;

        prepForgeButton = qForge.gameObject.AddComponent<Button>();
        prepForgeButton.targetGraphic = qForgeBg;
        prepForgeButton.transition = Selectable.Transition.None;
        var qMotion = qForge.gameObject.AddComponent<MenuButtonMotion>();
        qMotion.targetGraphic = qForgeBg;
        qMotion.normal = new Color(.12f, .14f, .20f, .94f);
        qMotion.highlighted = new Color(.22f, .20f, .14f, .98f);
        qMotion.clickSound = UiSfx.Kind.Open;
        prepForgeButton.onClick.AddListener(OpenForgeShop);

        // ── E. 出撃プライマリCTAボタン（PS5基準：× 決定バッジ＋高コントラストネイビーサブ表記）
        var depRt = Rect(prepRoot, "Prep Deploy Button", 6f, -338f, 760f, 84f);
        var depBg = Slant(depRt, "Bg", 0f, 0f, 760f, 84f, -16f, -16f, Cyan);
        depBg.useHorizontalGradient = true;
        depBg.rightColor = Gold;
        depBg.raycastTarget = true;
        UiShine.Attach(depRt, new Color(1f, 1f, 1f, .40f), 3.0f);

        BuildMiniPsBadge(depRt, -318f, 0f, 34f, "×", PsCross);
        BodyLabel(prepRoot, "Deploy Sub", 6f, -274f, 744f, 30f, 21, Gold,
            DeploymentGoal, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
        SharpText(depRt, "Deploy Main", 0f, 0f, 560f, 46f, 31, Ink,
            () => L("出撃する", "DEPLOY TO BATTLE"), TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
        SharpText(depRt, "Deploy Arrow", 324f, 0f, 44f, 42f, 28, Ink, () => "▶", TextAnchor.MiddleCenter, FontStyle.Bold);

        deployButton = depRt.gameObject.AddComponent<Button>();
        deployButton.targetGraphic = depBg;
        deployButton.transition = Selectable.Transition.None;
        var dMotion = depRt.gameObject.AddComponent<MenuButtonMotion>();
        dMotion.targetGraphic = depBg;
        dMotion.normal = Cyan;
        dMotion.highlighted = Color.Lerp(Cyan, Color.white, .22f);
        dMotion.hoverScale = 1.018f;
        dMotion.clickSound = UiSfx.Kind.Confirm;
        deployButton.onClick.AddListener(() =>
        {
            if (Time.unscaledTime < inputReadyAt) return;
            flow.Deploy(stage, first, second, mode);
        });

        WirePrepNavigation();
        BuildPrepFocusCursor();
        prepRoot.gameObject.SetActive(false);
    }

    void BuildPrepFocusCursor()
    {
        // Loadout上の選択中項目を一目で視認できる発光フォーカス枠＋左端▶カーソル
        prepFocusCursor = Rect(prepRoot, "Prep Focus Cursor", 6f, -338f, 772f, 96f);
        prepFocusFrame = Slant(prepFocusCursor, "Frame", 0f, 0f, 772f, 96f, -14f, -14f, White, true, 3.8f);
        prepFocusFrame.raycastTarget = false;

        // 内側の淡いハイライト発光
        var glow = Slant(prepFocusCursor, "Inner Glow", 0f, 0f, 764f, 88f, -14f, -14f, new Color(.22f, .96f, .92f, .10f));
        glow.raycastTarget = false;

        prepFocusArrow = Rect(prepFocusCursor, "Arrow", -404f, 0f, 30f, 30f);
        var arrTxt = SharpText(prepFocusArrow, "Glyph", 0f, 0f, 30f, 30f, 24, Gold, () => "▶", TextAnchor.MiddleCenter, FontStyle.Bold);
        AddShadow(arrTxt.gameObject);
    }

    void WirePrepNavigation()
    {
        // 2D十字キーグリッド（上から下へ自然な6行構成）
        prepGrid = new[]
        {
            new[] { prepBackButton },
            new[] { stageButtons[0], stageButtons[1] },
            new[] { socketButtons[0], socketButtons[1], prepRecButton },
            new[] { elemButtons[0], elemButtons[1], elemButtons[2], elemButtons[3] },
            new[] { prepForgeButton },
            new[] { deployButton },
        };

        for (int r = 0; r < prepGrid.Length; r++)
        {
            for (int c = 0; c < prepGrid[r].Length; c++)
            {
                var btn = prepGrid[r][c];
                if (btn == null) continue;
                SetNavNone(btn);
                int row = r, col = c;
                var trig = btn.gameObject.GetComponent<EventTrigger>() ?? btn.gameObject.AddComponent<EventTrigger>();
                AddHover(trig, () => SetPrepFocus(row, col, playSfx: false), null);
            }
        }
    }

    void SetPrepFocus(int row, int col, bool playSfx = false, bool snap = false)
    {
        if (prepGrid == null || prepGrid.Length == 0) return;
        prepRow = Mathf.Clamp(row, 0, prepGrid.Length - 1);
        prepCol = Mathf.Clamp(col, 0, prepGrid[prepRow].Length - 1);

        var btn = prepGrid[prepRow][prepCol];
        if (btn == null) return;
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != btn.gameObject)
            btn.Select();
        if (playSfx) UiSfx.Play(UiSfx.Kind.Move);

        // スロット行へ移動したら編集中スロットも直感的に連動させない（×で決定する明快操作を維持）
        if (prepFocusCursor != null)
        {
            var targetRt = (RectTransform)btn.transform;
            Vector2 pos = targetRt.anchoredPosition;
            Vector2 size = targetRt.sizeDelta + new Vector2(14f, 14f);
            prepFocusCursor.SetAsLastSibling();
            if (snap)
            {
                prepFocusCursor.DOKill();
                prepFocusCursor.anchoredPosition = pos;
                prepFocusCursor.sizeDelta = size;
            }
            else
            {
                prepFocusCursor.DOKill();
                prepFocusCursor.DOAnchorPos(pos, .13f).SetEase(DgEase.OutCubic).SetUpdate(true);
                prepFocusCursor.DOSizeDelta(size, .13f).SetEase(DgEase.OutCubic).SetUpdate(true);
            }
            if (prepFocusFrame != null)
            {
                prepFocusFrame.rectTransform.sizeDelta = size;
                prepFocusFrame.SetVerticesDirty();
            }
            var innerGlow = prepFocusCursor.Find("Inner Glow") as RectTransform;
            if (innerGlow != null) innerGlow.sizeDelta = size - new Vector2(8f, 8f);
            if (prepFocusArrow != null)
                prepFocusArrow.anchoredPosition = new Vector2(-size.x * .5f - 18f, 0f);
        }
    }

    static void SetNavNone(Selectable s)
    {
        if (s == null) return;
        s.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    void BuildStageChip(int idx, float x, float y, float w, float h, Sprite thumb)
    {
        BattleStage opt = (BattleStage)idx;
        var rt = Rect(prepRoot, "Stage " + opt, x, y, w, h);

        var maskGo = new GameObject("Mask", typeof(RectTransform), typeof(SlantedPanelGraphic), typeof(Mask));
        var maskRt = maskGo.GetComponent<RectTransform>();
        maskRt.SetParent(rt, false);
        maskRt.sizeDelta = new Vector2(w, h);
        var bg = maskGo.GetComponent<SlantedPanelGraphic>();
        bg.leftSkew = -10f; bg.rightSkew = -10f; bg.color = GlassCard; bg.raycastTarget = true;
        maskGo.GetComponent<Mask>().showMaskGraphic = true;
        stageBgs[idx] = bg;

        if (thumb != null)
        {
            var photo = new GameObject("Photo", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            photo.rectTransform.SetParent(maskRt, false);
            photo.rectTransform.anchoredPosition = new Vector2(46f, 0f);
            photo.rectTransform.sizeDelta = new Vector2(w + 24f, h + 16f);
            photo.sprite = thumb;
            photo.color = new Color(1f, 1f, 1f, .46f);
            photo.raycastTarget = false;
        }

        // 左96%濃色→右32%のシームレスグラデーションで文字コントラストを100%確保
        var shade = Slant(maskRt, "Shade", 0f, 0f, w, h, 0f, 0f, new Color(.04f, .06f, .10f, .96f));
        shade.useHorizontalGradient = true;
        shade.rightColor = new Color(.04f, .06f, .10f, .28f);
        shade.raycastTarget = false;

        var rim = Slant(rt, "Rim", 0f, 0f, w, h, -10f, -10f, Hairline, true, 1.6f);
        rim.raycastTarget = false;
        stageRims[idx] = rim;

        var tMain = SharpText(rt, "Title", -44f, 14f, 256f, 26f, 18, White, () => StageTitle(opt), TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
        AddShadow(tMain.gameObject);
        BodyLabel(rt, "Sub", -18f, -14f, 308f, 22f, 14, Silver, () => StageSummary(opt), TextAnchor.MiddleLeft);

        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.None;
        stageButtons[idx] = btn;
        btn.onClick.AddListener(() =>
        {
            stage = opt;
            UiSfx.Play(UiSfx.Kind.Tab);
            TitleShowcaseStage.Instance?.SetStageAtmosphere(stage);
            Refresh();
        });
    }

    void BuildPrepSocket(int slotIndex, float x, float y, float w, float h)
    {
        var rt = Rect(prepRoot, "Prep Socket " + slotIndex, x, y, w, h);
        var bg = Slant(rt, "Bg", 0f, 0f, w, h, -10f, -10f, GlassCard);
        bg.raycastTarget = true;

        var ring = Rect(rt, "Ring", -124f, 0f, 62f, 62f).gameObject.AddComponent<BattleRingGraphic>();
        ring.thickness = .09f; ring.raycastTarget = false;
        socketRings[slotIndex] = ring;
        socketCrests[slotIndex] = CrestIcon(rt, "Crest", -124f, 0f, 36f, Element.Fire);

        // 選択中の入力機器に合わせて、装備スロットの切替キーを表示する。
        socketBadges[slotIndex] = Box(rt, "Badge", 14f, 24f, 184f, 22f, Cyan);
        var st = BodyLabel(rt, "Slot State", 14f, 24f, 178f, 20f, 12, Ink,
            () =>
            {
                string id = $"SLOT {slotIndex + 1} [{SlotKey(slotIndex)}]";
                return activeSlot == slotIndex ? id + L("  ● 編集中", "  ● EDIT") : id;
            }, TextAnchor.MiddleCenter);
        st.fontStyle = FontStyle.Bold;
        refreshCallbacks.Add(() => st.color = activeSlot == slotIndex ? Ink : Silver);

        // 記号化けのないクリーン表記（日本語大＋英字サブ）
        BodyLabel(rt, "ElemJa", -14f, -12f, 96f, 34f, 26, White,
            () => ElementJa(slotIndex == 0 ? first : second), TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
        SharpText(rt, "ElemEn", 84f, -12f, 118f, 24f, 14, LabelBright,
            () => ElementEn(slotIndex == 0 ? first : second), TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);

        var rim = Slant(rt, "Rim", 0f, 0f, w, h, -10f, -10f, Cyan, true, 2f);
        rim.raycastTarget = false;
        socketFrames[slotIndex] = rim;

        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.None;
        socketButtons[slotIndex] = btn;
        btn.onClick.AddListener(() => { activeSlot = slotIndex; UiSfx.Play(UiSfx.Kind.Tab); Refresh(); });
    }

    void BuildPrepElementGem(Element elem, int idx, float x, float y, float w, float h)
    {
        var rt = Rect(prepRoot, "Gem " + elem, x, y, w, h);
        Color c = ElementUtil.GetColor(elem);
        var face = Slant(rt, "Face", 0f, 0f, w, h, -8f, -8f, new Color(.05f, .075f, .12f, .90f));
        face.raycastTarget = true;
        elemFaces[idx] = face;

        var rim = Slant(rt, "Rim", 0f, 0f, w, h, -8f, -8f, c, true, 1.8f);
        rim.raycastTarget = false;
        elemBorders[idx] = rim;

        CrestIcon(rt, "Icon", -54f, 0f, 32f, elem).color = c;
        // 2段クリーンレイアウト：上段に日本語属性名（or 英語）、下段に英字＆装備スロット表記（枠内余裕あり！）
        BodyLabel(rt, "Name", 18f, 11f, 102f, 26f, 19, White,
            () => UiLanguage.English ? ElementEn(elem) : ElementJa(elem), TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
        SharpText(rt, "Sub", 18f, -14f, 106f, 18f, 11, LabelBright,
            () =>
            {
                bool s1 = first == elem, s2 = second == elem;
                if (s1 && s2) return "● SLOT 1 & 2";
                if (s1) return "● SLOT 1";
                if (s2) return "● SLOT 2";
                return ElementEn(elem);
            }, TextAnchor.MiddleLeft, FontStyle.Bold);

        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = face;
        btn.transition = Selectable.Transition.None;
        elemButtons[idx] = btn;
        btn.onClick.AddListener(() => EquipElementInActiveSlot(elem));
    }

    void BuildPrepReactionRow(int idx, float x, float y, float w, float h)
    {
        var rt = Rect(prepRoot, "React Row " + idx, x, y, w, h);
        reactionRows[idx] = rt.gameObject;
        Slant(rt, "Bg", 0f, 0f, w, h, -8f, -8f, new Color(.04f, .062f, .105f, .88f)).raycastTarget = false;
        reactAccents[idx] = Box(rt, "Bar", -w * .5f + 10f, 0f, 4f, h - 10f, Gold);

        SharpText(rt, "Ord", -326f, 0f, 56f, 22f, 12, Gold,
            () => idx == 0 ? "1 → 2" : "2 → 1", TextAnchor.MiddleCenter, FontStyle.Bold);
        reactFromIcons[idx] = CrestIcon(rt, "From", -278f, 0f, 22f, Element.Fire);
        SharpText(rt, "Arr", -250f, 0f, 20f, 22f, 15, Gold, () => "→", TextAnchor.MiddleCenter, FontStyle.Bold);
        reactToIcons[idx] = CrestIcon(rt, "To", -222f, 0f, 22f, Element.Wind);

        BodyLabel(rt, "Title", -104f, 0f, 178f, 26f, 18, Gold,
            () => { ReactionPair(idx, out var f, out var t); return ElementReactions.Name(f, t); }, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
        BodyLabel(rt, "Desc", 174f, 0f, 368f, 24f, 14, Silver,
            () => { ReactionPair(idx, out var f, out var t); return ElementReactions.Description(f, t); }, TextAnchor.MiddleLeft);
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // 4. 開閉・シームレス画面遷移
    // ─────────────────────────────────────────────────────────────────────────────
    public void Open()
    {
        padPrompts = Gamepad.current != null;
        stage = BattleLoadout.SelectedStage;
        mode = BattleLoadout.SelectedMode == BattleMode.Tutorial ? BattleMode.Standard : BattleLoadout.SelectedMode;
        first = BattleLoadout.Primary;
        second = BattleLoadout.Secondary;
        activeSlot = 0;

        gameObject.SetActive(true);
        SyncDesignScale();
        if (lobbyGroup != null)
        {
            lobbyGroup.interactable = true;
            lobbyGroup.blocksRaycasts = true;
            lobbyGroup.DOKill();
            lobbyGroup.alpha = 0f;
            lobbyGroup.DOFade(1f, .22f).SetEase(DgEase.OutCubic).SetUpdate(true);
        }

        CurrentPhase = LobbyPhase.ModeSelect;
        modeSelectRoot.gameObject.SetActive(true);
        modeSelectGroup.alpha = 1f;
        modeSelectRoot.anchoredPosition = new Vector2(488f, -14f);
        prepRoot.gameObject.SetActive(false);
        if (bottomLeftTitleBtn != null) bottomLeftTitleBtn.SetActive(true);

        TitleShowcaseStage.Instance?.SetLobbyMode(true, stage);
        TitleShowcaseStage.Instance?.SetPrepMode(false);
        TitleShowcaseStage.Instance?.ApplyLoadoutVisuals(first, second, false);
        Refresh();
        inputReadyAt = Time.unscaledTime + .20f;
        SetFocusedMode(mode == BattleMode.Endless ? 2 : 1, selectUi: true);
        UiSfx.Suppress(.28f);

        for (int i = 0; i < 3; i++)
        {
            if (modeCards[i] == null) continue;
            modeCards[i].DOKill();
            float targetX = i == focusedModeIdx ? -18f : 0f;
            modeCards[i].anchoredPosition = new Vector2(96f, modeCards[i].anchoredPosition.y);
            modeCards[i].DOAnchorPosX(targetX, .28f).SetDelay(.04f + i * .055f).SetEase(DgEase.OutCubic).SetUpdate(true);
        }
    }

    void StartTutorialImmediately()
    {
        flow.Deploy(BattleStage.Meadow, Element.Fire, Element.Wind, BattleMode.Tutorial);
    }

    public void EnterPreparation(BattleMode chosenMode)
    {
        mode = chosenMode;
        CurrentPhase = LobbyPhase.Preparation;
        inputReadyAt = Time.unscaledTime + .20f;
        if (bottomLeftTitleBtn != null) bottomLeftTitleBtn.SetActive(false);
        TitleShowcaseStage.Instance?.SetPrepMode(true);
        TitleShowcaseStage.Instance?.SetStageAtmosphere(stage);
        Refresh();

        modeSelectGroup.DOKill();
        modeSelectRoot.DOKill();
        modeSelectGroup.DOFade(0f, .18f).SetUpdate(true);
        modeSelectRoot.DOAnchorPosX(568f, .18f).SetEase(DgEase.InCubic).SetUpdate(true)
            .OnComplete(() => { if (CurrentPhase == LobbyPhase.Preparation) modeSelectRoot.gameObject.SetActive(false); });

        prepRoot.gameObject.SetActive(true);
        prepGroup.DOKill();
        prepRoot.DOKill();
        prepGroup.alpha = 0f;
        prepRoot.anchoredPosition = new Vector2(548f, -20f);
        prepGroup.DOFade(1f, .24f).SetDelay(.06f).SetEase(DgEase.OutCubic).SetUpdate(true);
        prepRoot.DOAnchorPosX(454f, .26f).SetDelay(.06f).SetEase(DgEase.OutCubic).SetUpdate(true);

        // 初期フォーカスは 01 ARENA（またはすぐ出撃したい場合は下へ）— 直感的に操作できるよう最下段 DEPLOY へ発光カーソルをスナップ
        SetPrepFocus(5, 0, playSfx: false, snap: true);
    }

    public void ReturnToModeSelect()
    {
        if (CurrentPhase == LobbyPhase.ModeSelect) return;
        CurrentPhase = LobbyPhase.ModeSelect;
        inputReadyAt = Time.unscaledTime + .18f;
        UiSfx.Play(UiSfx.Kind.Back);
        if (bottomLeftTitleBtn != null) bottomLeftTitleBtn.SetActive(true);
        TitleShowcaseStage.Instance?.SetPrepMode(false);
        Refresh();

        prepGroup.DOKill();
        prepRoot.DOKill();
        prepGroup.DOFade(0f, .16f).SetUpdate(true);
        prepRoot.DOAnchorPosX(540f, .16f).SetEase(DgEase.InCubic).SetUpdate(true)
            .OnComplete(() => { if (CurrentPhase == LobbyPhase.ModeSelect) prepRoot.gameObject.SetActive(false); });

        modeSelectRoot.gameObject.SetActive(true);
        modeSelectGroup.DOKill();
        modeSelectRoot.DOKill();
        modeSelectGroup.alpha = 0f;
        modeSelectRoot.anchoredPosition = new Vector2(560f, -14f);
        modeSelectGroup.DOFade(1f, .22f).SetDelay(.05f).SetEase(DgEase.OutCubic).SetUpdate(true);
        modeSelectRoot.DOAnchorPosX(488f, .24f).SetDelay(.05f).SetEase(DgEase.OutCubic).SetUpdate(true);
        SetFocusedMode(focusedModeIdx, selectUi: true);
    }

    void OpenForgeShop()
    {
        if (ShopOpen) return;
        if (forgeShop == null)
        {
            forgeShop = BladeForgeShop.Create(transform, () =>
            {
                Refresh();
                if (CurrentPhase == LobbyPhase.Preparation && deployButton != null) deployButton.Select();
            });
        }
        forgeShop.Open();
    }

    void EquipElementInActiveSlot(Element element)
    {
        if (activeSlot == 0) first = element;
        else second = element;
        UiSfx.Play(UiSfx.Kind.Equip);
        TitleShowcaseStage.Instance?.ApplyLoadoutVisuals(first, second, true, element);
        Refresh();
    }

    void ApplyRecommended()
    {
        first = BattleLoadout.RecommendedPrimary(stage);
        second = BattleLoadout.RecommendedSecondary(stage);
        UiSfx.Play(UiSfx.Kind.Equip);
        TitleShowcaseStage.Instance?.ApplyLoadoutVisuals(first, second, true, first);
        Refresh();
    }

    void Update()
    {
        if (SettingsMenu.IsOpen || ShopOpen) return;

        // 選択中フォーカス枠＆▶カーソルのパルス視認演出
        float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 7.5f);
        if (modeFocusArrow != null && CurrentPhase == LobbyPhase.ModeSelect)
            modeFocusArrow.anchoredPosition = new Vector2(-396f + Mathf.Sin(Time.unscaledTime * 8f) * 5f, modeFocusArrow.anchoredPosition.y);
        if (prepFocusFrame != null && CurrentPhase == LobbyPhase.Preparation)
        {
            prepFocusFrame.color = Color.Lerp(Cyan, White, pulse * .75f);
            prepFocusFrame.SetVerticesDirty();
            if (prepFocusArrow != null)
            {
                float baseX = -prepFocusCursor.sizeDelta.x * .5f - 18f;
                prepFocusArrow.anchoredPosition = new Vector2(baseX + Mathf.Sin(Time.unscaledTime * 8f) * 5f, 0f);
            }
        }

        if (Time.unscaledTime < inputReadyAt) return;
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        bool usePad = padPrompts && pad != null;
        if (kb != null && kb.anyKey.wasPressedThisFrame) usePad = false;
        else if (pad != null && (pad.dpad.ReadValue().sqrMagnitude > .25f || pad.leftStick.ReadValue().sqrMagnitude > .25f ||
            pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
            pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame)) usePad = true;
        if (padPrompts != usePad)
        {
            padPrompts = usePad;
            Refresh();
        }

        // 十字ボタン（D-Pad）／左スティック／キーボード矢印・WASD を統一読み取り（単発即応＋長押しリピート）
        ReadDirectionalInput(kb, pad, out int dx, out int dy);

        // PS5 / InputSystemUIInputModule 標準統一：
        // 十字キー ↑↓←→ ＝ 選択移動 / ×（buttonSouth）＝ 決定 / ○（buttonEast）＝ 戻る
        if (CurrentPhase == LobbyPhase.ModeSelect)
        {
            if (dy != 0)
            {
                UiSfx.Play(UiSfx.Kind.Move);
                SetFocusedMode((focusedModeIdx - dy + 4) % 4, selectUi: true);
            }

            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
            {
                if ((pad != null && pad.buttonSouth.wasPressedThisFrame) || (kb != null && kb.enterKey.wasPressedThisFrame))
                {
                    SetFocusedMode(focusedModeIdx, selectUi: true);
                    Button b = focusedModeIdx < 3 ? modeButtons[focusedModeIdx] : modeForgeButton;
                    b?.onClick.Invoke();
                    return;
                }
            }
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
            {
                flow.CloseLobby();
            }
            return;
        }

        if (CurrentPhase == LobbyPhase.Preparation)
        {
            if (dy != 0)
            {
                int nextRow = (prepRow - dy + prepGrid.Length) % prepGrid.Length;
                // 列比率を保った自然な上下移動（例：4属性の右側→戦場右やスロット右へ自然に着地）
                float ratio = prepGrid[prepRow].Length > 1 ? prepCol / (float)(prepGrid[prepRow].Length - 1) : 0f;
                int nextCol = prepGrid[nextRow].Length > 1
                    ? Mathf.RoundToInt(ratio * (prepGrid[nextRow].Length - 1)) : 0;
                SetPrepFocus(nextRow, nextCol, playSfx: true);
            }
            else if (dx != 0)
            {
                int rowLen = prepGrid[prepRow].Length;
                if (rowLen > 1)
                    SetPrepFocus(prepRow, (prepCol + dx + rowLen) % rowLen, playSfx: true);
            }

            // 未選択時でも × / Enter で現在のフォーカス項目を確実に決定
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
            {
                if ((pad != null && pad.buttonSouth.wasPressedThisFrame) || (kb != null && kb.enterKey.wasPressedThisFrame))
                {
                    SetPrepFocus(prepRow, prepCol, playSfx: false);
                    prepGrid[prepRow][prepCol]?.onClick.Invoke();
                    return;
                }
            }

            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
            {
                ReturnToModeSelect();
                return;
            }
            bool s1 = (kb != null && kb.qKey.wasPressedThisFrame) || (pad != null && pad.leftShoulder.wasPressedThisFrame);
            bool s2 = (kb != null && kb.eKey.wasPressedThisFrame) || (pad != null && pad.rightShoulder.wasPressedThisFrame);
            if (s1 && activeSlot != 0) { activeSlot = 0; UiSfx.Play(UiSfx.Kind.Tab); Refresh(); }
            else if (s2 && activeSlot != 1) { activeSlot = 1; UiSfx.Play(UiSfx.Kind.Tab); Refresh(); }
        }
    }

    void ReadDirectionalInput(Keyboard kb, Gamepad pad, out int dx, out int dy)
    {
        dx = 0; dy = 0;
        // 1. 押した瞬間（十字ボタン・矢印キー・WASD）はクールダウン無視で即座に反応
        if (pad != null)
        {
            if (pad.dpad.up.wasPressedThisFrame) dy = 1;
            else if (pad.dpad.down.wasPressedThisFrame) dy = -1;
            if (pad.dpad.right.wasPressedThisFrame) dx = 1;
            else if (pad.dpad.left.wasPressedThisFrame) dx = -1;
        }
        if (kb != null)
        {
            if (dy == 0)
            {
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) dy = 1;
                else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) dy = -1;
            }
            if (dx == 0)
            {
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) dx = 1;
                else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) dx = -1;
            }
        }
        if (dx != 0 || dy != 0)
        {
            navRepeatAt = Time.unscaledTime + .28f;
            return;
        }

        // 2. 長押しリピート（十字ボタン長押し / 左スティック倒し続け）
        if (Time.unscaledTime < navRepeatAt) return;
        if (pad != null)
        {
            Vector2 dpad = pad.dpad.ReadValue();
            Vector2 stick = pad.leftStick.ReadValue();
            Vector2 v = dpad.sqrMagnitude > .25f ? dpad : stick;
            if (Mathf.Abs(v.y) >= Mathf.Abs(v.x) && Mathf.Abs(v.y) > .55f) dy = v.y > 0f ? 1 : -1;
            else if (Mathf.Abs(v.x) > .55f) dx = v.x > 0f ? 1 : -1;
        }
        if (dx != 0 || dy != 0)
            navRepeatAt = Time.unscaledTime + .17f;
    }

    void OnEnable() => UiLanguage.Changed += Refresh;
    void OnDisable() => UiLanguage.Changed -= Refresh;

    void Refresh()
    {
        if (topProfileCrest != null) topProfileCrest.SetElement(first, ElementUtil.GetColor(first));

        bool affordable = PermanentUpgrades.HasAnyAffordable();
        if (modeForgeReadyTag != null) modeForgeReadyTag.SetActive(affordable);
        if (prepForgeUpBadge != null) prepForgeUpBadge.SetActive(affordable);

        for (int i = 0; i < 2; i++)
        {
            bool sel = i == (int)stage;
            if (stageBgs[i] != null) stageBgs[i].color = sel ? new Color(.08f, .16f, .24f, .96f) : GlassCard;
            if (stageRims[i] != null)
            {
                stageRims[i].color = sel ? Cyan : Hairline;
                stageRims[i].stroke = sel ? 2.4f : 1.2f;
                stageRims[i].SetVerticesDirty();
            }
        }

        for (int s = 0; s < 2; s++)
        {
            Element eq = s == 0 ? first : second;
            Color col = ElementUtil.GetColor(eq);
            bool edit = activeSlot == s;
            if (socketCrests[s] != null) socketCrests[s].SetElement(eq, col);
            if (socketRings[s] != null) { socketRings[s].color = edit ? Cyan : new Color(col.r, col.g, col.b, .72f); socketRings[s].SetVerticesDirty(); }
            if (socketFrames[s] != null) { socketFrames[s].color = edit ? Cyan : new Color(col.r, col.g, col.b, .42f); socketFrames[s].stroke = edit ? 2.4f : 1.3f; socketFrames[s].SetVerticesDirty(); }
            if (socketBadges[s] != null) socketBadges[s].color = edit ? Cyan : new Color(.12f, .17f, .25f, .92f);
        }

        Element activeEq = activeSlot == 0 ? first : second;
        for (int i = 0; i < 4; i++)
        {
            Element el = (Element)i;
            Color col = ElementUtil.GetColor(el);
            bool inActive = activeEq == el;
            bool inOther = (activeSlot == 0 ? second : first) == el;
            if (elemFaces[i] != null)
                elemFaces[i].color = inActive ? Color.Lerp(GlassCard, col, .30f) : inOther ? Color.Lerp(GlassCard, col, .14f) : new Color(.05f, .075f, .12f, .88f);
            if (elemBorders[i] != null)
            {
                elemBorders[i].color = inActive ? Color.Lerp(col, White, .32f) : inOther ? new Color(col.r, col.g, col.b, .65f) : Hairline;
                elemBorders[i].stroke = inActive ? 2.5f : (inOther ? 1.6f : 1.1f);
                elemBorders[i].SetVerticesDirty();
            }
        }

        bool same = first == second;
        for (int r = 0; r < 2; r++)
        {
            if (reactionRows[r] != null) reactionRows[r].SetActive(!same);
            if (!same)
            {
                ReactionPair(r, out var f, out var t);
                Color cf = ElementUtil.GetColor(f), ct = ElementUtil.GetColor(t);
                if (reactFromIcons[r] != null) reactFromIcons[r].SetElement(f, cf);
                if (reactToIcons[r] != null) reactToIcons[r].SetElement(t, ct);
                if (reactAccents[r] != null) reactAccents[r].color = Color.Lerp(cf, ct, .5f);
            }
        }
        if (focusBonusRow != null) focusBonusRow.SetActive(same);
        if (same && focusCrest != null) focusCrest.SetElement(first, ElementUtil.GetColor(first));

        foreach (var cb in refreshCallbacks) cb();
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // ヘルパー
    // ─────────────────────────────────────────────────────────────────────────────
    int TotalUpgradeLevels()
    {
        int total = 0;
        for (int i = 0; i < 5; i++) total += PermanentUpgrades.GetLevel((PermanentUpgrades.Stat)i);
        return total;
    }

    void ReactionPair(int idx, out Element from, out Element to)
    {
        if (idx == 0) { from = first; to = second; }
        else { from = second; to = first; }
    }

    static string L(string ja, string en) => UiLanguage.Pick(ja, en);
    internal static string StageTitle(BattleStage s) => s == BattleStage.Storm ? L("雷嵐の城塞", "STORM COURT") : L("草原遺構", "MEADOW RUINS");
    string SlotKey(int i) => padPrompts ? (i == 0 ? "L1" : "R1") : (i == 0 ? "Q" : "E");
    static string ElementJa(Element e) => e switch { Element.Fire => "炎", Element.Ice => "氷", Element.Lightning => "雷", _ => "風" };
    static string ElementEn(Element e) => e switch { Element.Fire => "FIRE", Element.Ice => "ICE", Element.Lightning => "THUNDER", _ => "WIND" };

    string StageSummary(BattleStage arena)
    {
        bool storm = arena == BattleStage.Storm;
        string difficulty = storm ? L("上級", "Hard") : L("標準", "Standard");
        int best = SaveManager.Load().BestScoreFor(arena, mode);
        if (best > 0) return difficulty + L($"  /  自己ベスト {best:N0}点", $"  /  BEST {best:N0} pts");
        if (!storm) return difficulty + L("  /  初めての方におすすめ", "  /  Start here");
        return mode == BattleMode.Endless ? difficulty : difficulty + L("  /  最初から結界兵が出現", "  /  Wards from wave 1");
    }

    string DeploymentGoal()
    {
        string goal = mode == BattleMode.Endless
            ? L("生き延びてハイスコアを狙え", "Survive and beat your best")
            : L($"{EnemySpawner.EnemiesPerWave}体ずつ{EnemySpawner.WaveCount}ウェーブを突破し、ボスを倒せ",
                $"Clear {EnemySpawner.WaveCount} waves of {EnemySpawner.EnemiesPerWave}, then defeat the boss");
        return $"{StageTitle(stage)}   /   {goal}";
    }

    static Sprite LoadStageSprite(string resourcePath)
    {
        var tex = Resources.Load<Texture2D>(resourcePath);
        if (tex == null) return null;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100f);
    }

    static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    static Image Box(Transform parent, string name, float x, float y, float w, float h, Color c)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.rectTransform.SetParent(parent, false);
        img.rectTransform.anchoredPosition = new Vector2(x, y);
        img.rectTransform.sizeDelta = new Vector2(w, h);
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    static SlantedPanelGraphic Slant(Transform parent, string name, float x, float y, float w, float h, float lSkew, float rSkew, Color c, bool outline = false, float stroke = 1.6f)
    {
        var g = new GameObject(name, typeof(RectTransform), typeof(SlantedPanelGraphic)).GetComponent<SlantedPanelGraphic>();
        g.rectTransform.SetParent(parent, false);
        g.rectTransform.anchoredPosition = new Vector2(x, y);
        g.rectTransform.sizeDelta = new Vector2(w, h);
        g.leftSkew = lSkew; g.rightSkew = rSkew;
        g.color = c; g.outlineOnly = outline; g.stroke = stroke;
        return g;
    }

    static ElementCrestGraphic CrestIcon(Transform parent, string name, float x, float y, float size, Element element)
    {
        var g = new GameObject(name, typeof(RectTransform), typeof(ElementCrestGraphic)).GetComponent<ElementCrestGraphic>();
        g.rectTransform.SetParent(parent, false);
        g.rectTransform.anchoredPosition = new Vector2(x, y);
        g.rectTransform.sizeDelta = new Vector2(size, size);
        g.SetElement(element, ElementUtil.GetColor(element));
        g.raycastTarget = false;
        return g;
    }

    void BuildMiniPsBadge(Transform parent, float x, float y, float size, string glyph, Color rimColor)
    {
        var rt = Rect(parent, "PS " + glyph, x, y, size, size);
        var disc = rt.gameObject.AddComponent<BattleRingGraphic>();
        disc.thickness = 1f; disc.color = new Color(.04f, .06f, .10f, .96f); disc.raycastTarget = false;
        var rim = Rect(rt, "Rim", 0f, 0f, size + 2f, size + 2f).gameObject.AddComponent<BattleRingGraphic>();
        rim.thickness = .14f; rim.color = rimColor; rim.raycastTarget = false;
        var txt = new GameObject("Glyph", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        txt.rectTransform.SetParent(rt, false);
        txt.rectTransform.sizeDelta = new Vector2(size, size);
        txt.color = White;
        txt.alignment = TextAnchor.MiddleCenter;
        refreshCallbacks.Add(() =>
        {
            txt.font = padPrompts ? (UiLanguage.JapaneseFont ?? latinFont) : latinFont;
            txt.fontSize = padPrompts ? Mathf.RoundToInt(size * .58f) : (size > 30f ? 11 : 10);
            txt.text = padPrompts ? glyph : (glyph == "×" ? "Enter" : "Esc");
        });
        txt.raycastTarget = false;
    }

    // シャープなサンセリフ系（英字・数値・見出し統一用）
    Text SharpText(Transform parent, string name, float x, float y, float w, float h, int size, Color col,
        Func<string> value, TextAnchor align, FontStyle style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
        var t = go.GetComponent<Text>();
        t.font = latinFont;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = col;
        t.alignment = align;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        refreshCallbacks.Add(() =>
        {
            string s = value();
            t.font = HasNonAscii(s) ? (UiLanguage.JapaneseFont ?? latinFont) : latinFont;
            t.text = s;
        });
        return t;
    }

    Text BodyLabel(Transform parent, string name, float x, float y, float w, float h, int size, Color col,
        Func<string> value, TextAnchor align = TextAnchor.MiddleLeft)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
        var t = go.GetComponent<Text>();
        t.font = UiLanguage.JapaneseFont ?? latinFont;
        t.fontSize = size;
        t.color = col;
        t.alignment = align;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        refreshCallbacks.Add(() =>
        {
            t.font = UiLanguage.English ? latinFont : (UiLanguage.JapaneseFont ?? latinFont);
            t.text = value();
        });
        return t;
    }

    static bool HasNonAscii(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        for (int i = 0; i < s.Length; i++) if (s[i] > 127) return true;
        return false;
    }

    static void AddShadow(GameObject go)
    {
        var sh = go.AddComponent<Shadow>();
        sh.effectDistance = new Vector2(1.8f, -1.8f);
        sh.effectColor = new Color(0f, 0f, 0f, .75f);
    }

    static void AddHover(EventTrigger trigger, Action onEnter, Action onExit)
    {
        if (onEnter != null)
        {
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => onEnter.Invoke());
            trigger.triggers.Add(enter);
        }
        if (onExit != null)
        {
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => onExit.Invoke());
            trigger.triggers.Add(exit);
        }
    }
}
