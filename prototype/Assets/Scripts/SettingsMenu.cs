using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 動的UI化されたポーズメニュー（横カルーセル）＋カテゴリタブ式設定画面
// 画面展開時のスリットワイプ、斜め装飾リボン、スライドするタブ強調バー、ピル選択、段差入場アニメーションを備える
[DefaultExecutionOrder(-100)]
public class SettingsMenu : MonoBehaviour
{
    enum ViewMode { Closed, Carousel, Settings }

    static SettingsMenu instance;
    static int closedFrame = -1;
    public static bool IsOpen => instance != null && instance.viewMode != ViewMode.Closed;
    public static bool BlocksGameplay => IsOpen || Time.frameCount == closedFrame;

    ViewMode viewMode = ViewMode.Closed;
    bool openedFromCarousel;
    bool closing;
    bool previousNavigation, previousAudioPause;
    float previousTimeScale;
    GameObject previousSelection;

    // キャンバス・共通演出
    GameObject popup;
    RectTransform stageRoot;
    UiSlitWipe slitWipe;
    UiDiagonalRibbon ribbon;
    Text headerTitleText, headerSubText, footerHintText;
    Button headerBackBtn, headerCloseBtn;

    // カルーセルポーズメニュー
    RectTransform carouselRoot;
    readonly List<CarouselItem> carouselItems = new List<CarouselItem>();
    readonly List<Image> carouselDots = new List<Image>();
    Text carouselCaptionText;
    int carouselIndex;
    float carouselVisualPos;
    float stickCooldown;

    // タブ式設定画面（十字ボタン ↑↓←→ 完全対応＋発光フォーカスカーソル）
    RectTransform settingsRoot;
    RectTransform tabSlideIndicator;
    ElementCrestGraphic tabFocusOutline;
    RectTransform tabFocusArrow;
    RectTransform rowFocusCursor;
    ElementCrestGraphic rowFocusOutline;
    RectTransform rowFocusArrow;
    readonly List<TabEntry> tabs = new List<TabEntry>();
    int activeTab;
    bool focusOnTabs = true;
    int activeRowIndex;
    float tabIndicatorY;
    float settingsNavRepeatAt;

    // 動的言語・状態更新コールバック
    readonly List<Action> refreshCallbacks = new List<Action>();

    // 設定値キャッシュ
    readonly List<Vector2Int> resolutions = new List<Vector2Int>();
    int resolutionIndex;
    bool fullscreen;
    CameraFollow follow;
    Font latinFont;

    // パレット（動画のモノトーン・スレート基調＋本作品のゴールド＆アイボリーアクセント）
    static readonly Color BackdropCol = new Color(.060f, .066f, .084f, .94f);
    static readonly Color CardFill = new Color(.100f, .110f, .136f, .88f);
    static readonly Color CardFillActive = new Color(.165f, .180f, .218f, .97f);
    static readonly Color CardBorder = new Color(.88f, .88f, .90f, .40f);
    static readonly Color CardBorderActive = new Color(.98f, .95f, .84f, .95f);
    static readonly Color PillIdle = new Color(.082f, .092f, .118f, .94f);
    static readonly Color PillSelected = new Color(.95f, .94f, .89f, 1f);
    static readonly Color Gold = new Color(.90f, .78f, .48f, 1f);
    static readonly Color Ivory = new Color(.97f, .96f, .93f, 1f);
    static readonly Color Silver = new Color(.80f, .83f, .87f, 1f);
    static readonly Color Muted = new Color(.62f, .66f, .72f, 1f);
    static readonly Color InkDark = new Color(.07f, .08f, .11f, 1f);

    sealed class CarouselItem
    {
        public RectTransform root;
        public CanvasGroup group;
        public ElementCrestGraphic fill;
        public ElementCrestGraphic border;
        public UiIconGraphic icon;
        public Text title;
        public Text subtitle;
        public Func<string> getTitle;
        public Func<string> getSubtitle;
        public Action onActivate;
    }

    sealed class SettingRowEntry
    {
        public RectTransform cardRect;
        public ElementCrestGraphic bg;
        public ElementCrestGraphic rim;
        public Action<int> onAdjust; // ←(-1) / →(+1)
        public Func<bool> leftReturnsToTabs;
        public Action onConfirm;
    }

    sealed class TabEntry
    {
        public Button button;
        public RectTransform buttonRect;
        public RectTransform pageRoot;
        public ElementCrestGraphic border;
        public UiIconGraphic icon;
        public Text label;
        public Selectable firstControl;
        public readonly List<SettingRowEntry> rows = new List<SettingRowEntry>();
    }

    void Start()
    {
        instance = this;
        closedFrame = -1;
        latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        Rumble.Enabled = GameSettings.Vibration;
        GameSettings.ApplyGraphics();

        foreach (var res in Screen.resolutions)
        {
            var size = new Vector2Int(res.width, res.height);
            if (!resolutions.Contains(size)) resolutions.Add(size);
        }
        if (resolutions.Count == 0)
        {
            resolutions.Add(new Vector2Int(1280, 720));
            resolutions.Add(new Vector2Int(1920, 1080));
        }
        var saved = new Vector2Int(GameSettings.GetInt("Width", Screen.currentResolution.width),
                                   GameSettings.GetInt("Height", Screen.currentResolution.height));
        if (!resolutions.Contains(saved) && saved.x > 0 && saved.y > 0) resolutions.Add(saved);
        resolutionIndex = Mathf.Max(0, resolutions.IndexOf(saved));
        fullscreen = GameSettings.GetInt("Fullscreen", Screen.fullScreen ? 1 : 0) != 0;

        Build();
    }

    void OnEnable() => UiLanguage.Changed += RefreshAll;
    void OnDisable()
    {
        UiLanguage.Changed -= RefreshAll;
        CloseImmediate();
    }
    void OnDestroy() { if (instance == this) instance = null; }

    static string L(string ja, string en) => UiLanguage.Pick(ja, en);

    void Build()
    {
        popup = new GameObject("Settings Popup", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        popup.transform.SetParent(transform, false);
        var canvas = popup.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 100;
        var scaler = popup.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var popupRect = popup.GetComponent<RectTransform>();
        popupRect.anchorMin = Vector2.zero;
        popupRect.anchorMax = Vector2.one;
        popupRect.offsetMin = popupRect.offsetMax = Vector2.zero;

        // 全体ステージ（スリットワイプ対象）
        stageRoot = new GameObject("Dynamic Stage", typeof(RectTransform)).GetComponent<RectTransform>();
        stageRoot.SetParent(popup.transform, false);
        stageRoot.anchorMin = Vector2.zero;
        stageRoot.anchorMax = Vector2.one;
        stageRoot.offsetMin = stageRoot.offsetMax = Vector2.zero;

        // 半透明スレート背景（画面比率が変わっても端が絶対に切れないよう全面ストレッチ）
        var shade = new GameObject("Settings Backdrop", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        shade.rectTransform.SetParent(stageRoot, false);
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        shade.rectTransform.offsetMin = new Vector2(-400f, -400f);
        shade.rectTransform.offsetMax = new Vector2(400f, 400f);
        shade.color = BackdropCol;

        // 動画象徴の斜めライン帯＋背景光粒
        ribbon = UiDiagonalRibbon.Create(stageRoot, "SETTINGS", -270f, 11f, 24);

        BuildHeader(stageRoot);
        BuildFooter(stageRoot);
        BuildCarouselView(stageRoot);
        BuildSettingsView(stageRoot);

        slitWipe = UiSlitWipe.Attach(stageRoot, popupRect, new Color(1f, .96f, .86f, 1f));
        RefreshAll();
        popup.SetActive(false);
    }

    void BuildHeader(Transform parent)
    {
        var header = Rect("Header Bar", parent, new Vector2(0f, 382f), new Vector2(1420f, 64f));

        // 左上タイトルカプセル（◆ | 設定）
        var cap = Rect("Title Capsule", header, new Vector2(-540f, 0f), new Vector2(300f, 52f));
        ChamferFill(cap, "Cap Fill", Vector2.zero, new Vector2(300f, 52f), 8f, new Color(.06f, .07f, .10f, .86f));
        ChamferOutline(cap, "Cap Rim", Vector2.zero, new Vector2(300f, 52f), 8f, 1.5f, new Color(.92f, .90f, .86f, .62f));
        AddIcon(cap, "Header Diamond", new Vector2(-114f, 0f), new Vector2(20f, 20f), UiIconGraphic.Kind.Diamond, 1.6f, Gold);
        Box("Header Pipe", cap, new Vector2(-84f, 0f), new Vector2(1.5f, 24f), new Color(.9f, .9f, .9f, .45f));
        headerTitleText = AddText("Header Title", cap, new Vector2(20f, 0f), new Vector2(180f, 40f), 24, Ivory, TextAnchor.MiddleLeft, true);

        // サブ案内文
        headerSubText = AddText("Header Sub", header, new Vector2(-150f, -10f), new Vector2(420f, 28f), 14, Silver, TextAnchor.MiddleLeft, false);

        // 中央水平ライン
        Box("Header Rule", header, new Vector2(96f, 2f), new Vector2(920f, 1.3f), new Color(.92f, .90f, .86f, .34f));

        // 右側スラッシュ装飾
        AddIcon(header, "Header Slashes", new Vector2(562f, 2f), new Vector2(28f, 18f), UiIconGraphic.Kind.Slashes, 1.6f, new Color(.92f, .90f, .86f, .62f));

        // 戻るボタン（カルーセルから設定に入ったとき表示）
        headerBackBtn = BuildHeaderIconButton(header, "Back To Menu", new Vector2(616f, 2f), UiIconGraphic.Kind.BackArrow, () =>
        {
            if (openedFromCarousel && viewMode == ViewMode.Settings) SwitchToCarousel();
            else Close();
        });

        // 閉じるボタン [×]
        headerCloseBtn = BuildHeaderIconButton(header, "Close Menu", new Vector2(672f, 2f), UiIconGraphic.Kind.Close, Close);
    }

    Button BuildHeaderIconButton(Transform parent, string name, Vector2 pos, UiIconGraphic.Kind iconKind, Action onClick)
    {
        var r = Rect(name, parent, pos, new Vector2(44f, 40f));
        var bg = ChamferFill(r, "Bg", Vector2.zero, new Vector2(44f, 40f), 7f, new Color(.08f, .09f, .12f, .9f));
        bg.raycastTarget = true;
        ChamferOutline(r, "Rim", Vector2.zero, new Vector2(44f, 40f), 7f, 1.4f, new Color(.92f, .90f, .86f, .6f));
        AddIcon(r, "Icon", Vector2.zero, new Vector2(20f, 20f), iconKind, 1.9f, Ivory);

        var btn = r.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.None;
        var motion = r.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = bg;
        motion.normal = new Color(.08f, .09f, .12f, .9f);
        motion.highlighted = new Color(.22f, .24f, .30f, .98f);
        motion.hoverScale = 1.08f;
        motion.clickSound = UiSfx.Kind.Back;
        btn.onClick.AddListener(() => onClick());
        return btn;
    }

    void BuildFooter(Transform parent)
    {
        var footer = Rect("Footer Bar", parent, new Vector2(0f, -404f), new Vector2(1420f, 40f));
        Box("Footer Rule", footer, new Vector2(0f, 18f), new Vector2(1420f, 1f), new Color(.92f, .90f, .86f, .18f));
        footerHintText = AddText("Footer Hint", footer, new Vector2(0f, -2f), new Vector2(1380f, 28f), 14, Silver, TextAnchor.MiddleCenter, false);
    }

    // -------------------------------------------------------------------------
    // View 1: 動画風の横スライド・カルーセルポーズメニュー
    // -------------------------------------------------------------------------
    void BuildCarouselView(Transform parent)
    {
        carouselRoot = Rect("Pause Carousel View", parent, Vector2.zero, new Vector2(1600f, 900f));
        var cardDeck = Rect("Card Deck", carouselRoot, Vector2.zero, new Vector2(1600f, 500f));

        // 存在する実ゲーム機能だけでカードを構築（不要な飾り項目は入れない）
        AddCarouselCard(cardDeck, UiIconGraphic.Kind.Play,
            () => L("再開", "RESUME"),
            () => L("戦闘に戻る", "Return to battle"),
            Close);

        AddCarouselCard(cardDeck, UiIconGraphic.Kind.Gear,
            () => L("設定", "SETTINGS"),
            () => L("音量・画面・操作・言語", "Audio, display & controls"),
            () => SwitchToSettings(0));

        AddCarouselCard(cardDeck, UiIconGraphic.Kind.Gamepad,
            () => L("操作方法", "CONTROLS"),
            () => L("キー＆パッド操作・感度", "Bindings & sensitivity"),
            () => SwitchToSettings(2));

        AddCarouselCard(cardDeck, UiIconGraphic.Kind.Retry,
            () => L("リトライ", "RESTART"),
            () => L("最初からやり直す", "Restart this battle"),
            RestartCurrentBattle);

        AddCarouselCard(cardDeck, UiIconGraphic.Kind.Home,
            () => L("タイトルへ", "TITLE"),
            () => L("タイトル画面に戻る", "Return to title screen"),
            ReturnToTitleScreen);

        // 下部のページネーションドット列
        var dotRow = Rect("Carousel Dots", carouselRoot, new Vector2(0f, -242f), new Vector2(400f, 22f));
        for (int i = 0; i < carouselItems.Count; i++)
        {
            float dx = (i - (carouselItems.Count - 1) * .5f) * 26f;
            var dot = Box("Dot " + i, dotRow, new Vector2(dx, 0f), new Vector2(9f, 9f), new Color(1f, 1f, 1f, .35f));
            dot.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
            carouselDots.Add(dot);
        }

        carouselCaptionText = AddText("Carousel Caption", carouselRoot, new Vector2(0f, -278f), new Vector2(500f, 30f), 17, Ivory, TextAnchor.MiddleCenter, false);
        carouselRoot.gameObject.SetActive(false);
    }

    void AddCarouselCard(Transform parent, UiIconGraphic.Kind iconKind, Func<string> getTitle, Func<string> getSub, Action onActivate)
    {
        int index = carouselItems.Count;
        var root = Rect("Menu Card " + index, parent, Vector2.zero, new Vector2(238f, 316f));
        var group = root.gameObject.AddComponent<CanvasGroup>();

        var fill = ChamferFill(root, "Card Fill", Vector2.zero, new Vector2(238f, 316f), 14f, CardFill);
        fill.raycastTarget = true;
        var border = ChamferOutline(root, "Card Rim", Vector2.zero, new Vector2(238f, 316f), 14f, 1.8f, CardBorder);

        // 上下アクセント細線と右下スラッシュ装飾（動画カードのディテール）
        Box("Top Accent", root, new Vector2(0f, 146f), new Vector2(184f, 1.5f), new Color(1f, 1f, 1f, .22f));
        AddIcon(root, "Card Slashes", new Vector2(88f, -138f), new Vector2(24f, 12f), UiIconGraphic.Kind.Slashes, 1.2f, new Color(1f, 1f, 1f, .38f));

        var icon = AddIcon(root, "Card Icon", new Vector2(0f, 44f), new Vector2(84f, 84f), iconKind, 2.5f, Ivory);
        var title = AddText("Card Title", root, new Vector2(0f, -54f), new Vector2(210f, 42f), 26, Ivory, TextAnchor.MiddleCenter, true);
        var sub = AddText("Card Sub", root, new Vector2(0f, -92f), new Vector2(204f, 30f), 13, Silver, TextAnchor.MiddleCenter, false);

        var btn = root.gameObject.AddComponent<Button>();
        btn.targetGraphic = fill;
        btn.transition = Selectable.Transition.None;
        var shine = UiShine.Attach(root, new Color(1f, .98f, .90f, .28f));

        btn.onClick.AddListener(() =>
        {
            if (carouselIndex == index)
            {
                UiSfx.Play(UiSfx.Kind.Confirm);
                shine.Play();
                onActivate();
            }
            else
            {
                carouselIndex = index;
                UiSfx.Play(UiSfx.Kind.Move);
                shine.Play();
            }
        });

        var item = new CarouselItem
        {
            root = root,
            group = group,
            fill = fill,
            border = border,
            icon = icon,
            title = title,
            subtitle = sub,
            getTitle = getTitle,
            getSubtitle = getSub,
            onActivate = onActivate
        };
        carouselItems.Add(item);
        refreshCallbacks.Add(() =>
        {
            item.title.font = UiLanguage.DisplayFont;
            item.title.text = item.getTitle();
            item.subtitle.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
            item.subtitle.text = item.getSubtitle();
        });
    }

    // -------------------------------------------------------------------------
    // View 2: 動画風の左タブ＋右カード式・動的設定画面
    // -------------------------------------------------------------------------
    void BuildSettingsView(Transform parent)
    {
        settingsRoot = Rect("Settings Tab View", parent, new Vector2(0f, -8f), new Vector2(1420f, 700f));

        // 左側：カテゴリタブ列
        var rail = Rect("Tab Rail", settingsRoot, new Vector2(-555f, 18f), new Vector2(270f, 600f));

        // スライドするアクティブタブのハイライト背景＋ゴールド軸線＋フォーカス強調枠＆▶カーソル
        tabSlideIndicator = Rect("Active Tab Slide Bar", rail, new Vector2(0f, 220f), new Vector2(262f, 66f));
        ChamferFill(tabSlideIndicator, "Slide Fill", Vector2.zero, new Vector2(262f, 66f), 8f, new Color(.94f, .92f, .86f, .96f));
        Box("Slide Gold Spine", tabSlideIndicator, new Vector2(-128f, 0f), new Vector2(5f, 52f), Gold);
        tabFocusOutline = ChamferOutline(tabSlideIndicator, "Tab Focus Rim", Vector2.zero, new Vector2(274f, 76f), 10f, 3.4f, new Color(.16f, .92f, .86f, 1f));
        tabFocusArrow = Rect("Tab Focus Arrow", tabSlideIndicator, new Vector2(-150f, 0f), new Vector2(28f, 28f));
        var tArr = AddText("Glyph", tabFocusArrow, Vector2.zero, new Vector2(28f, 28f), 22, Gold, TextAnchor.MiddleCenter, true);
        tArr.text = "▶";

        // 右側：設定項目ページ親
        var contentHost = Rect("Settings Content Host", settingsRoot, new Vector2(160f, 18f), new Vector2(1060f, 600f));

        // 4つの実機能カテゴリタブを構築
        var audioPage = CreateTab(rail, contentHost, 0, UiIconGraphic.Kind.Speaker, () => L("音量", "AUDIO"));
        var graphicsPage = CreateTab(rail, contentHost, 1, UiIconGraphic.Kind.Monitor, () => L("画面", "GRAPHICS"));
        var controlsPage = CreateTab(rail, contentHost, 2, UiIconGraphic.Kind.Gamepad, () => L("操作", "CONTROLS"));
        var systemPage = CreateTab(rail, contentHost, 3, UiIconGraphic.Kind.Globe, () => L("システム", "SYSTEM"));

        BuildAudioPage(audioPage, tabs[0]);
        BuildGraphicsPage(graphicsPage, tabs[1]);
        BuildControlsPage(controlsPage, tabs[2]);
        BuildSystemPage(systemPage, tabs[3]);

        // 右列の設定カード用・発光フォーカス枠＋左端▶カーソル
        rowFocusCursor = Rect("Row Focus Cursor", contentHost, Vector2.zero, new Vector2(1032f, 102f));
        rowFocusOutline = ChamferOutline(rowFocusCursor, "Row Rim", Vector2.zero, new Vector2(1032f, 102f), 11f, 3.6f, new Color(.16f, .92f, .86f, 1f));
        rowFocusArrow = Rect("Row Arrow", rowFocusCursor, new Vector2(-534f, 0f), new Vector2(30f, 30f));
        var rArr = AddText("Glyph", rowFocusArrow, Vector2.zero, new Vector2(30f, 30f), 24, Gold, TextAnchor.MiddleCenter, true);
        rArr.text = "▶";
        rowFocusCursor.gameObject.SetActive(false);

        // Unity自動ナビゲーションを無効化し、十字ボタンによる明確な2列フォーカス制御へ統一
        for (int i = 0; i < tabs.Count; i++)
            tabs[i].button.navigation = new Navigation { mode = Navigation.Mode.None };

        SelectTab(0, animate: false);
        settingsRoot.gameObject.SetActive(false);
    }

    RectTransform CreateTab(Transform rail, Transform contentHost, int index, UiIconGraphic.Kind iconKind, Func<string> getLabel)
    {
        float y = 220f - index * 82f;
        var r = Rect("Tab " + index, rail, new Vector2(0f, y), new Vector2(262f, 66f));
        var bg = ChamferFill(r, "Tab Bg", Vector2.zero, new Vector2(262f, 66f), 8f, new Color(.08f, .09f, .12f, .72f));
        bg.raycastTarget = true;
        var border = ChamferOutline(r, "Tab Rim", Vector2.zero, new Vector2(262f, 66f), 8f, 1.3f, CardBorder);
        var icon = AddIcon(r, "Tab Icon", new Vector2(-92f, 0f), new Vector2(26f, 26f), iconKind, 1.9f, Ivory);
        var lbl = AddText("Tab Label", r, new Vector2(24f, 0f), new Vector2(180f, 38f), 21, Ivory, TextAnchor.MiddleLeft, true);

        var btn = r.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.None;
        var motion = r.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = bg;
        motion.normal = new Color(.08f, .09f, .12f, .72f);
        motion.highlighted = new Color(.16f, .18f, .24f, .88f);
        motion.hoverScale = 1.02f;
        motion.playSounds = false;
        motion.onSelected = () => { if (activeTab != index) SelectTab(index, animate: true); };
        btn.onClick.AddListener(() => { focusOnTabs = true; SelectTab(index, animate: true); });

        var page = Rect("Page " + index, contentHost, Vector2.zero, new Vector2(1060f, 600f));
        var entry = new TabEntry
        {
            button = btn,
            buttonRect = r,
            pageRoot = page,
            border = border,
            icon = icon,
            label = lbl
        };
        tabs.Add(entry);
        refreshCallbacks.Add(() =>
        {
            entry.label.font = UiLanguage.DisplayFont;
            entry.label.text = getLabel();
        });
        return page;
    }

    void BuildAudioPage(Transform page, TabEntry tab)
    {
        var s1 = AddSliderCard(tab, page, 212f, () => L("BGM", "BGM"),
            () => L("タイトル画面・戦闘中の音楽の音量", "Music volume in menus and battle"),
            0f, 1f, GameSettings.Bgm, v => GameSettings.SetFloat("Bgm", v), true);
        AddSliderCard(tab, page, 102f, () => L("効果音", "SOUND EFFECTS"),
            () => L("斬撃・元素反応・UI操作音の音量", "Combat, reactions, and UI sound effects"),
            0f, 1f, GameSettings.Effects, v => GameSettings.SetFloat("Effects", v), true);
        AddSliderCard(tab, page, -8f, () => L("ボイス", "VOICE"),
            () => L("キャラクターボイスの音量", "Character voice volume"),
            0f, 1f, GameSettings.Voice, v => GameSettings.SetFloat("Voice", v), true);

        AddInfoNote(page, -126f, () => L("音量は変更すると即座に反映され、次回起動時も保持されます。",
                                          "Audio changes apply immediately and are saved automatically."));
        tab.firstControl = s1;
    }

    void BuildGraphicsPage(Transform page, TabEntry tab)
    {
        var first = AddPillGroupCard(tab, page, 212f,
            () => L("画面のモード", "DISPLAY MODE"),
            () => L("フルスクリーンとウィンドウ表示を切り替え", "Switch between fullscreen and windowed"),
            new Func<string>[] { () => L("フルスクリーン", "Fullscreen"), () => L("ウィンドウ", "Windowed") },
            () => fullscreen ? 0 : 1,
            idx => { fullscreen = idx == 0; ApplyDisplay(); });

        AddStepperCard(tab, page, 102f,
            () => L("解像度", "RESOLUTION"),
            () => L("表示解像度を選択（左右で切替）", "Select display resolution"),
            () => resolutions[resolutionIndex].x + " × " + resolutions[resolutionIndex].y,
            dir =>
            {
                resolutionIndex = (resolutionIndex + dir + resolutions.Count) % resolutions.Count;
                ApplyDisplay();
                RefreshAll();
            });

        // Unity QualitySettings の実際のレベル数だけピルを生成
        int qCount = QualitySettings.names.Length;
        var qLabels = new Func<string>[qCount];
        for (int i = 0; i < qCount; i++)
        {
            int idx = i;
            qLabels[i] = () => UiLanguage.Translate(QualitySettings.names[idx]);
        }
        AddPillGroupCard(tab, page, -8f,
            () => L("画質", "QUALITY"),
            () => L("描画品質のプリセットを選択", "Rendering quality preset"),
            qLabels,
            () => QualitySettings.GetQualityLevel(),
            idx =>
            {
                GameSettings.SetInt("Quality", idx);
                QualitySettings.SetQualityLevel(idx, true);
            });

        AddPillGroupCard(tab, page, -118f,
            () => L("カメラ視点", "CAMERA VIEW"),
            () => L("三人称（推奨）と一人称を切り替え", "Switch between third-person and first-person"),
            new Func<string>[] { () => L("三人称", "Third Person"), () => L("一人称", "First Person") },
            () => (follow != null ? follow.firstPerson : GameSettings.FirstPerson(true)) ? 1 : 0,
            idx =>
            {
                bool fp = idx == 1;
                GameSettings.SetInt("FirstPerson", fp ? 1 : 0);
                if (follow != null) follow.SetFirstPerson(fp);
            });

        AddInfoNote(page, -220f, () => L("設定を変更すると即座に適用され、次回のプレイ時も記憶されます。",
                                          "Changes apply immediately and persist across sessions."));
        tab.firstControl = first;
    }

    void BuildControlsPage(Transform page, TabEntry tab)
    {
        var sens = AddSliderCard(tab, page, 212f,
            () => L("カメラ感度", "LOOK SENSITIVITY"),
            () => L("マウス・右スティックでの視点移動速度", "Camera turn speed for mouse and right stick"),
            40f, 300f, GameSettings.Sensitivity,
            v => { GameSettings.SetFloat("Sensitivity", v); if (follow != null) follow.sensitivity = v; }, false);

        AddPillGroupCard(tab, page, 102f,
            () => L("コントローラー振動", "VIBRATION"),
            () => L("斬撃ヒット・反応・結界破壊時の振動", "Gamepad rumble on hits and reactions"),
            new Func<string>[] { () => L("オン", "ON"), () => L("オフ", "OFF") },
            () => Rumble.Enabled ? 0 : 1,
            idx =>
            {
                Rumble.Enabled = idx == 0;
                GameSettings.SetInt("Vibration", Rumble.Enabled ? 1 : 0);
            });

        // 動画の操作タブのようなキー＆パッド対応表カード
        var card = Rect("Key Reference Card", page, new Vector2(0f, -104f), new Vector2(1020f, 268f));
        ChamferFill(card, "Bg", Vector2.zero, new Vector2(1020f, 268f), 10f, CardFill);
        ChamferOutline(card, "Rim", Vector2.zero, new Vector2(1020f, 268f), 10f, 1.3f, CardBorder);
        Box("Ref Spine", card, new Vector2(-506f, 0f), new Vector2(3f, 232f), Gold);

        var title = AddText("Ref Title", card, new Vector2(-280f, 104f), new Vector2(400f, 30f), 18, Gold, TextAnchor.MiddleLeft, true);
        refreshCallbacks.Add(() => { title.font = UiLanguage.DisplayFont; title.text = L("操作一覧（PS配置 / キーボード）", "CONTROLS (GAMEPAD / KEYBOARD)"); });

        (Func<string> action, string keys)[] bindings =
        {
            (() => L("移動", "Move"), "Left Stick  /  WASD"),
            (() => L("視点操作", "Camera"), "Right Stick  /  Mouse"),
            (() => L("通常攻撃（3連撃）", "Light Combo"), "□  /  F"),
            (() => L("属性強攻撃（付着）", "Element Strong"), "△  /  G"),
            (() => L("回避・ジャスト回避", "Dodge"), "×  /  Space"),
            (() => L("必殺技（ULT）", "Ultimate"), "○  /  Z"),
            (() => L("属性切替 / 特殊切替斬り", "Switch / Shift Slash"), "L1 · R1  /  Q · E"),
            (() => L("ポーズ・設定", "Menu / Settings"), "OPTIONS  /  Esc")
        };

        for (int i = 0; i < bindings.Length; i++)
        {
            int col = i % 2;
            int row = i / 2;
            float rx = col == 0 ? -245f : 255f;
            float ry = 54f - row * 50f;

            var rowBg = Box("Bind Row " + i, card, new Vector2(rx, ry), new Vector2(468f, 38f), new Color(.05f, .06f, .09f, .62f));
            var actLbl = AddText("Action", rowBg.transform, new Vector2(-104f, 0f), new Vector2(236f, 32f), 15, Ivory, TextAnchor.MiddleLeft, false);
            var keyChip = ChamferFill(rowBg.transform, "Key Chip", new Vector2(126f, 0f), new Vector2(198f, 28f), 6f, new Color(.14f, .16f, .21f, .92f));
            ChamferOutline(keyChip.transform, "Key Rim", Vector2.zero, new Vector2(198f, 28f), 6f, 1f, new Color(.92f, .88f, .76f, .38f));
            var keyLbl = AddText("Keys", keyChip.transform, Vector2.zero, new Vector2(190f, 24f), 14, Gold, TextAnchor.MiddleCenter, false);
            keyLbl.font = UiLanguage.JapaneseFont;
            keyLbl.text = bindings[i].keys;

            var getAction = bindings[i].action;
            refreshCallbacks.Add(() =>
            {
                actLbl.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
                actLbl.text = getAction();
            });
        }

        tab.firstControl = sens;
    }

    void BuildSystemPage(Transform page, TabEntry tab)
    {
        var lang = AddPillGroupCard(tab, page, 212f,
            () => L("表示言語", "LANGUAGE"),
            () => L("すべての画面テキストを即座に切り替え", "Switch all UI text immediately"),
            new Func<string>[] { () => "日本語", () => "English" },
            () => UiLanguage.English ? 1 : 0,
            idx => UiLanguage.SetEnglish(idx == 1));

        bool inBattle = GameManager.Instance != null;
        if (inBattle)
        {
            AddActionCard(tab, page, 102f,
                () => L("バトルをやり直す", "RESTART BATTLE"),
                () => L("現在の戦場・装備のまま最初から再挑戦する", "Restart the current stage with the same loadout"),
                () => L("リトライ", "RESTART"),
                RestartCurrentBattle);

            AddActionCard(tab, page, -8f,
                () => L("タイトル画面へ戻る", "RETURN TO TITLE"),
                () => L("戦闘を終了してタイトル画面に戻る", "Leave battle and return to title screen"),
                () => L("タイトルへ", "TITLE"),
                ReturnToTitleScreen);
        }

        AddActionCard(tab, page, inBattle ? -118f : 102f,
            () => L("設定を閉じて戻る", "CLOSE SETTINGS"),
            () => L("変更を保存してゲームに戻る", "Save changes and resume"),
            () => L("閉じる / 戻る", "RESUME"),
            Close);

        tab.firstControl = lang;
    }

    // -------------------------------------------------------------------------
    // 設定カードビルダー群（スライダー / ピル選択 / ステッパー / アクション）
    // -------------------------------------------------------------------------
    RectTransform CreateSettingCard(Transform parent, float y, float height, Func<string> getTitle, Func<string> getSub,
        out ElementCrestGraphic bg, out ElementCrestGraphic rim)
    {
        var card = Rect("Setting Card", parent, new Vector2(0f, y), new Vector2(1020f, height));
        bg = ChamferFill(card, "Bg", Vector2.zero, new Vector2(1020f, height), 10f, CardFill);
        bg.raycastTarget = true;
        rim = ChamferOutline(card, "Rim", Vector2.zero, new Vector2(1020f, height), 10f, 1.3f, CardBorder);

        var title = AddText("Title", card, new Vector2(-315f, 14f), new Vector2(340f, 32f), 20, Ivory, TextAnchor.MiddleLeft, true);
        var sub = AddText("Sub", card, new Vector2(-315f, -18f), new Vector2(340f, 26f), 13, Muted, TextAnchor.MiddleLeft, false);
        refreshCallbacks.Add(() =>
        {
            title.font = UiLanguage.DisplayFont;
            title.text = getTitle();
            sub.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
            sub.text = getSub();
        });
        return card;
    }

    void RegisterRow(TabEntry tab, RectTransform card, ElementCrestGraphic bg, ElementCrestGraphic rim,
        Action<int> onAdjust, Func<bool> leftReturnsToTabs, Action onConfirm)
    {
        int rowIndex = tab.rows.Count;
        tab.rows.Add(new SettingRowEntry
        {
            cardRect = card,
            bg = bg,
            rim = rim,
            onAdjust = onAdjust,
            leftReturnsToTabs = leftReturnsToTabs,
            onConfirm = onConfirm
        });
        var trig = card.gameObject.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => { focusOnTabs = false; activeRowIndex = rowIndex; });
        trig.triggers.Add(enter);
    }

    Slider AddSliderCard(TabEntry tab, Transform parent, float y, Func<string> getTitle, Func<string> getSub,
        float min, float max, float initial, Action<float> onChange, bool percentage)
    {
        var card = CreateSettingCard(parent, y, 92f, getTitle, getSub, out var bg, out var rim);

        var sliderRect = Rect("Slider", card, new Vector2(128f, 0f), new Vector2(460f, 38f));
        sliderRect.gameObject.AddComponent<Image>().color = Color.clear;
        var slider = sliderRect.gameObject.AddComponent<Slider>();
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.minValue = min;
        slider.maxValue = max;

        Box("Track", sliderRect, Vector2.zero, new Vector2(460f, 4f), new Color(.30f, .34f, .42f, .85f));
        var fillArea = Rect("Fill Area", sliderRect, Vector2.zero, new Vector2(442f, 4f));
        var fill = Box("Fill", fillArea, Vector2.zero, Vector2.zero, Gold);
        slider.fillRect = fill.rectTransform;

        var handleArea = Rect("Handle Area", sliderRect, Vector2.zero, new Vector2(442f, 20f));
        var handle = Rect("Handle", handleArea, Vector2.zero, new Vector2(20f, 0f));
        var handleImg = handle.gameObject.AddComponent<ElementCrestGraphic>();
        handleImg.shape = ElementCrestGraphic.ShapeKind.DiamondPip;
        handleImg.color = Ivory;
        slider.handleRect = handle;
        slider.targetGraphic = handleImg;

        var valLbl = AddText("Value", card, new Vector2(430f, 0f), new Vector2(104f, 36f), 22, Gold, TextAnchor.MiddleRight, true);
        slider.SetValueWithoutNotify(initial);
        valLbl.font = UiLanguage.DisplayFont;
        valLbl.text = percentage ? Mathf.RoundToInt(initial * 100f) + "%" : Mathf.RoundToInt(initial).ToString();

        slider.onValueChanged.AddListener(v =>
        {
            valLbl.text = percentage ? Mathf.RoundToInt(v * 100f) + "%" : Mathf.RoundToInt(v).ToString();
            onChange(v);
        });

        float step = (max - min) * 0.05f;
        RegisterRow(tab, card, bg, rim,
            dir =>
            {
                slider.value = Mathf.Clamp(slider.value + dir * step, min, max);
                UiSfx.Play(UiSfx.Kind.Move);
            },
            () => false,
            null);
        return slider;
    }

    Button AddPillGroupCard(TabEntry tab, Transform parent, float y, Func<string> getTitle, Func<string> getSub,
        Func<string>[] optionLabels, Func<int> getSelected, Action<int> onSelect)
    {
        var card = CreateSettingCard(parent, y, 92f, getTitle, getSub, out var cardBg, out var cardRim);
        int count = optionLabels.Length;
        float totalW = 550f;
        float gap = 12f;
        float pillW = Mathf.Min(178f, (totalW - gap * (count - 1)) / Mathf.Max(1, count));
        float startX = -104f + pillW * .5f;
        Button firstBtn = null;

        for (int i = 0; i < count; i++)
        {
            int idx = i;
            float px = startX + i * (pillW + gap);
            var r = Rect("Pill " + i, card, new Vector2(px, 0f), new Vector2(pillW, 44f));
            var bg = ChamferFill(r, "Pill Bg", Vector2.zero, new Vector2(pillW, 44f), 10f, PillIdle);
            bg.raycastTarget = true;
            var rim = ChamferOutline(r, "Pill Rim", Vector2.zero, new Vector2(pillW, 44f), 10f, 1.4f, CardBorder);
            var lbl = AddText("Pill Label", r, Vector2.zero, new Vector2(pillW - 14f, 34f), 16, Ivory, TextAnchor.MiddleCenter, false);

            var btn = r.gameObject.AddComponent<Button>();
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            var motion = r.gameObject.AddComponent<MenuButtonMotion>();
            motion.targetGraphic = bg;
            motion.normal = PillIdle;
            motion.highlighted = new Color(.22f, .24f, .30f, .96f);
            motion.hoverScale = 1.04f;
            motion.clickSound = UiSfx.Kind.Tab;

            btn.onClick.AddListener(() =>
            {
                onSelect(idx);
                RefreshAll();
            });

            refreshCallbacks.Add(() =>
            {
                bool active = getSelected() == idx;
                motion.normal = active ? PillSelected : PillIdle;
                motion.highlighted = active ? Color.white : new Color(.22f, .24f, .30f, .96f);
                bg.color = motion.normal;
                rim.color = active ? Gold : CardBorder;
                rim.stroke = active ? 2f : 1.3f;
                rim.SetVerticesDirty();
                lbl.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
                lbl.color = active ? InkDark : Ivory;
                lbl.text = optionLabels[idx]();
            });

            if (firstBtn == null) firstBtn = btn;
        }

        RegisterRow(tab, card, cardBg, cardRim,
            dir =>
            {
                int cur = Mathf.Clamp(getSelected(), 0, count - 1);
                int next = Mathf.Clamp(cur + dir, 0, count - 1);
                if (next != cur)
                {
                    onSelect(next);
                    UiSfx.Play(UiSfx.Kind.Tab);
                    RefreshAll();
                }
            },
            () => getSelected() <= 0,
            () =>
            {
                int next = (getSelected() + 1) % count;
                onSelect(next);
                UiSfx.Play(UiSfx.Kind.Tab);
                RefreshAll();
            });
        return firstBtn;
    }

    void AddStepperCard(TabEntry tab, Transform parent, float y, Func<string> getTitle, Func<string> getSub,
        Func<string> getValue, Action<int> onStep)
    {
        var card = CreateSettingCard(parent, y, 92f, getTitle, getSub, out var bg, out var rim);
        BuildMiniPillButton(card, "Prev", new Vector2(-56f, 0f), 64f, "◀", () => onStep(-1));

        var valBox = Rect("Step Value Box", card, new Vector2(142f, 0f), new Vector2(304f, 44f));
        ChamferFill(valBox, "Bg", Vector2.zero, new Vector2(304f, 44f), 10f, new Color(.06f, .07f, .10f, .9f));
        ChamferOutline(valBox, "Rim", Vector2.zero, new Vector2(304f, 44f), 10f, 1.3f, new Color(.90f, .86f, .76f, .52f));
        var valLbl = AddText("Value Text", valBox, Vector2.zero, new Vector2(280f, 34f), 19, Ivory, TextAnchor.MiddleCenter, true);

        BuildMiniPillButton(card, "Next", new Vector2(340f, 0f), 64f, "▶", () => onStep(1));

        refreshCallbacks.Add(() =>
        {
            valLbl.font = UiLanguage.DisplayFont;
            valLbl.text = getValue();
        });

        RegisterRow(tab, card, bg, rim,
            dir => { onStep(dir); UiSfx.Play(UiSfx.Kind.Tab); },
            () => false,
            () => { onStep(1); UiSfx.Play(UiSfx.Kind.Tab); });
    }

    void AddActionCard(TabEntry tab, Transform parent, float y, Func<string> getTitle, Func<string> getSub,
        Func<string> getBtnLabel, Action onClick)
    {
        var card = CreateSettingCard(parent, y, 92f, getTitle, getSub, out var cardBg, out var cardRim);
        var r = Rect("Action Button", card, new Vector2(290f, 0f), new Vector2(280f, 48f));
        var bg = ChamferFill(r, "Bg", Vector2.zero, new Vector2(280f, 48f), 10f, new Color(.14f, .17f, .23f, .95f));
        bg.raycastTarget = true;
        ChamferOutline(r, "Rim", Vector2.zero, new Vector2(280f, 48f), 10f, 1.6f, Gold);
        var lbl = AddText("Btn Label", r, Vector2.zero, new Vector2(250f, 36f), 18, Ivory, TextAnchor.MiddleCenter, true);

        var btn = r.gameObject.AddComponent<Button>();
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.None;
        var motion = r.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = bg;
        motion.normal = new Color(.14f, .17f, .23f, .95f);
        motion.highlighted = new Color(.24f, .28f, .36f, 1f);
        motion.hoverScale = 1.04f;
        btn.onClick.AddListener(() => onClick());

        refreshCallbacks.Add(() =>
        {
            lbl.font = UiLanguage.DisplayFont;
            lbl.text = getBtnLabel();
        });

        RegisterRow(tab, card, cardBg, cardRim, null, () => true, () => { UiSfx.Play(UiSfx.Kind.Confirm); onClick(); });
    }

    void BuildMiniPillButton(Transform parent, string name, Vector2 pos, float w, string glyph, Action onClick)
    {
        var r = Rect(name, parent, pos, new Vector2(w, 44f));
        var bg = ChamferFill(r, "Bg", Vector2.zero, new Vector2(w, 44f), 10f, PillIdle);
        bg.raycastTarget = true;
        ChamferOutline(r, "Rim", Vector2.zero, new Vector2(w, 44f), 10f, 1.4f, CardBorder);
        var lbl = AddText("Glyph", r, Vector2.zero, new Vector2(w - 6f, 32f), 16, Ivory, TextAnchor.MiddleCenter, false);
        lbl.font = UiLanguage.JapaneseFont;
        lbl.text = glyph;

        var btn = r.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.None;
        var motion = r.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = bg;
        motion.normal = PillIdle;
        motion.highlighted = new Color(.22f, .24f, .30f, .96f);
        motion.hoverScale = 1.06f;
        motion.clickSound = UiSfx.Kind.Tab;
        btn.onClick.AddListener(() => onClick());
    }

    void AddInfoNote(Transform parent, float y, Func<string> getText)
    {
        var note = AddText("Info Note", parent, new Vector2(0f, y), new Vector2(1000f, 30f), 14, Silver, TextAnchor.MiddleLeft, false);
        refreshCallbacks.Add(() =>
        {
            note.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
            note.text = getText();
        });
    }

    // -------------------------------------------------------------------------
    // 画面モード切替・タブ切替・入力処理
    // -------------------------------------------------------------------------
    void SelectTab(int index, bool animate)
    {
        activeTab = Mathf.Clamp(index, 0, tabs.Count - 1);
        for (int i = 0; i < tabs.Count; i++)
        {
            bool active = i == activeTab;
            var t = tabs[i];
            t.pageRoot.gameObject.SetActive(active);
            t.label.color = active ? InkDark : Ivory;
            t.icon.color = active ? InkDark : Ivory;
            t.border.color = active ? Color.clear : CardBorder;
            t.border.SetVerticesDirty();
            var bg = t.button.targetGraphic;
            if (bg != null) bg.color = active ? Color.clear : new Color(.08f, .09f, .12f, .72f);
            var motion = t.button.GetComponent<MenuButtonMotion>();
            if (motion != null)
            {
                motion.normal = active ? Color.clear : new Color(.08f, .09f, .12f, .72f);
                motion.highlighted = active ? Color.clear : new Color(.16f, .18f, .24f, .88f);
            }
        }

        if (!animate && tabSlideIndicator != null && tabs.Count > 0)
        {
            tabIndicatorY = tabs[activeTab].buttonRect.anchoredPosition.y;
            tabSlideIndicator.anchoredPosition = new Vector2(0f, tabIndicatorY);
        }

        if (animate)
        {
            UiSfx.Play(UiSfx.Kind.Tab);
            var items = UiMotion.Children(tabs[activeTab].pageRoot, true);
            UiMotion.StaggerIn(items, 0f, .035f, _ => new Vector2(46f, 0f), .24f, true);
        }
    }

    void SwitchToCarousel()
    {
        viewMode = ViewMode.Carousel;
        settingsRoot.gameObject.SetActive(false);
        carouselRoot.gameObject.SetActive(true);
        headerBackBtn.gameObject.SetActive(false);
        ribbon.SetMode("MENU", -245f, 11f);
        UpdateHeaderAndFooter();
        UiSfx.Play(UiSfx.Kind.Back);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    void SwitchToSettings(int tabIndex)
    {
        viewMode = ViewMode.Settings;
        carouselRoot.gameObject.SetActive(false);
        settingsRoot.gameObject.SetActive(true);
        headerBackBtn.gameObject.SetActive(openedFromCarousel);
        ribbon.SetMode("SETTINGS", -290f, 10f);
        focusOnTabs = true;
        activeRowIndex = 0;
        SelectTab(tabIndex, animate: true);
        UpdateHeaderAndFooter();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    void UpdateHeaderAndFooter()
    {
        headerTitleText.font = UiLanguage.DisplayFont;
        headerSubText.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        footerHintText.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;

        if (viewMode == ViewMode.Carousel)
        {
            headerTitleText.text = L("メニュー", "MENU");
            headerSubText.text = L("ゲームは止まっています", "Game is paused");
            footerHintText.text = L("← → / A D：カード選択　　Enter / ×：決定　　Esc / ○：閉じる",
                                    "← → / A D: Select   Enter / Cross: Confirm   Esc / Circle: Resume");
        }
        else
        {
            headerTitleText.text = L("設定", "SETTINGS");
            headerSubText.text = L("変えるとすぐ効いて、次も覚えています", "Changes apply immediately and are saved");
            footerHintText.text = L("十字キー ↑↓：項目選択　　← →：値変更 / 列移動　　× / Enter：決定　　○ / Esc：戻る",
                                    "D-PAD ↑↓: Select   ← →: Adjust / Switch Column   × / Enter: Confirm   ○ / Esc: Back");
        }
    }

    void RefreshAll()
    {
        UpdateHeaderAndFooter();
        foreach (var cb in refreshCallbacks) cb();
    }

    void ApplyDisplay()
    {
        var size = resolutions[resolutionIndex];
        GameSettings.SetInt("Width", size.x);
        GameSettings.SetInt("Height", size.y);
        GameSettings.SetInt("Fullscreen", fullscreen ? 1 : 0);
        Screen.SetResolution(size.x, size.y, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }

    void RestartCurrentBattle()
    {
        CloseImmediate();
        if (GameManager.Instance != null) GameManager.Instance.RestartBattle();
    }

    void ReturnToTitleScreen()
    {
        CloseImmediate();
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneLoader.Load("TitleScene");
    }

    void Update()
    {
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        bool escPressed = kb != null && kb.escapeKey.wasPressedThisFrame;
        bool startPressed = pad != null && pad.startButton.wasPressedThisFrame;
        bool eastPressed = pad != null && pad.buttonEast.wasPressedThisFrame;
        bool toggle = escPressed || startPressed;

        var flow = GetComponent<SceneFlowUI>();
        if (viewMode == ViewMode.Closed)
        {
            if (flow != null && flow.ShopOpen) return;
            // ロビー編成画面（Preparation）時は BattleLobby 側でモード選択へ戻すため横取りしない
            if (flow != null && flow.LobbyOpen && !flow.LobbyInPreparation && (escPressed || eastPressed))
            {
                flow.CloseLobby();
                return;
            }
            if (flow != null && flow.help != null && flow.help.gameObject.activeSelf && (escPressed || eastPressed))
            {
                flow.ToggleHelp();
                return;
            }
            if (toggle)
            {
                if (GameManager.Instance != null) OpenPauseMenu();
                else Open();
            }
            return;
        }

        if (closing) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);

        if (viewMode == ViewMode.Carousel)
        {
            UpdateCarouselInput(kb, pad, dt);
            UpdateCarouselVisuals(dt);
            if (toggle || eastPressed) Close();
        }
        else if (viewMode == ViewMode.Settings)
        {
            UpdateSettingsInput(kb, pad, escPressed, startPressed, eastPressed);
            UpdateSettingsVisuals(dt);
        }
    }

    // 設定画面の純粋な十字ボタン（↑↓←→）操作：L1/R1不要で左カテゴリ列⇔右設定項目列を直感操作
    void UpdateSettingsInput(Keyboard kb, Gamepad pad, bool escPressed, bool startPressed, bool eastPressed)
    {
        if (startPressed)
        {
            Close();
            return;
        }

        ReadSettingsDir(kb, pad, out int dx, out int dy);
        bool confirm = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) ||
                       (pad != null && pad.buttonSouth.wasPressedThisFrame);

        var curTab = tabs[activeTab];
        int rowCount = curTab.rows.Count;

        if (focusOnTabs)
        {
            if (dy != 0)
            {
                SelectTab((activeTab - dy + tabs.Count) % tabs.Count, true);
                activeRowIndex = 0;
            }
            else if ((dx > 0 || confirm) && rowCount > 0)
            {
                focusOnTabs = false;
                activeRowIndex = Mathf.Clamp(activeRowIndex, 0, rowCount - 1);
                UiSfx.Play(UiSfx.Kind.Move);
            }
            else if (escPressed || eastPressed)
            {
                if (openedFromCarousel) SwitchToCarousel();
                else Close();
            }
        }
        else
        {
            activeRowIndex = Mathf.Clamp(activeRowIndex, 0, Mathf.Max(0, rowCount - 1));
            var row = rowCount > 0 ? curTab.rows[activeRowIndex] : null;

            if (dy != 0 && rowCount > 0)
            {
                activeRowIndex = (activeRowIndex - dy + rowCount) % rowCount;
                UiSfx.Play(UiSfx.Kind.Move);
            }
            else if (dx != 0 && row != null)
            {
                if (dx < 0 && row.leftReturnsToTabs != null && row.leftReturnsToTabs())
                {
                    focusOnTabs = true;
                    UiSfx.Play(UiSfx.Kind.Back);
                }
                else if (row.onAdjust != null)
                {
                    row.onAdjust(dx);
                }
                else if (dx < 0)
                {
                    focusOnTabs = true;
                    UiSfx.Play(UiSfx.Kind.Back);
                }
            }
            else if (confirm && row != null)
            {
                row.onConfirm?.Invoke();
            }
            else if (eastPressed)
            {
                // ○ボタン：まず左カテゴリ列へ戻る（カテゴリ列でもう一度○で閉じる）
                focusOnTabs = true;
                UiSfx.Play(UiSfx.Kind.Back);
            }
            else if (escPressed)
            {
                if (openedFromCarousel) SwitchToCarousel();
                else Close();
            }
        }
    }

    void ReadSettingsDir(Keyboard kb, Gamepad pad, out int dx, out int dy)
    {
        dx = 0; dy = 0;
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
            settingsNavRepeatAt = Time.unscaledTime + .26f;
            return;
        }

        if (Time.unscaledTime < settingsNavRepeatAt) return;
        if (pad != null)
        {
            Vector2 dpad = pad.dpad.ReadValue();
            Vector2 stick = pad.leftStick.ReadValue();
            Vector2 v = dpad.sqrMagnitude > .25f ? dpad : stick;
            if (Mathf.Abs(v.y) >= Mathf.Abs(v.x) && Mathf.Abs(v.y) > .55f) dy = v.y > 0f ? 1 : -1;
            else if (Mathf.Abs(v.x) > .55f) dx = v.x > 0f ? 1 : -1;
        }
        if (kb != null && dx == 0 && dy == 0)
        {
            if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) dx = 1;
            else if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) dx = -1;
            else if (kb.upArrowKey.isPressed || kb.wKey.isPressed) dy = 1;
            else if (kb.downArrowKey.isPressed || kb.sKey.isPressed) dy = -1;
        }
        if (dx != 0 || dy != 0)
            settingsNavRepeatAt = Time.unscaledTime + .12f;
    }

    void UpdateCarouselInput(Keyboard kb, Gamepad pad, float dt)
    {
        if (stickCooldown > 0f) stickCooldown -= dt;
        int move = 0;
        if (kb != null)
        {
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) move = -1;
            else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) move = 1;
        }
        if (pad != null && move == 0)
        {
            if (pad.dpad.left.wasPressedThisFrame) move = -1;
            else if (pad.dpad.right.wasPressedThisFrame) move = 1;
            else if (stickCooldown <= 0f)
            {
                float sx = pad.leftStick.x.ReadValue();
                if (sx < -.55f) { move = -1; stickCooldown = .22f; }
                else if (sx > .55f) { move = 1; stickCooldown = .22f; }
            }
        }
        if (Mouse.current != null && move == 0)
        {
            float scroll = Mouse.current.scroll.y.ReadValue();
            if (scroll > 10f) move = -1;
            else if (scroll < -10f) move = 1;
        }

        if (move != 0)
        {
            carouselIndex = Mathf.Clamp(carouselIndex + move, 0, carouselItems.Count - 1);
            UiSfx.Play(UiSfx.Kind.Move);
        }

        bool confirm = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) ||
                       (pad != null && pad.buttonSouth.wasPressedThisFrame);
        if (confirm && carouselIndex >= 0 && carouselIndex < carouselItems.Count)
        {
            UiSfx.Play(UiSfx.Kind.Confirm);
            carouselItems[carouselIndex].onActivate();
        }
    }

    void UpdateCarouselVisuals(float dt)
    {
        float blend = 1f - Mathf.Exp(-12f * dt);
        carouselVisualPos = Mathf.Lerp(carouselVisualPos, carouselIndex, blend);

        for (int i = 0; i < carouselItems.Count; i++)
        {
            var item = carouselItems[i];
            float delta = i - carouselVisualPos;
            float abs = Mathf.Abs(delta);
            bool centered = i == carouselIndex;

            float x = delta * 278f;
            float y = -Mathf.Min(abs, 2f) * 10f + (centered ? 8f : 0f);
            float scale = centered ? 1.13f : Mathf.Lerp(.94f, .82f, Mathf.Clamp01(abs - 1f));
            float alpha = centered ? 1f : Mathf.Lerp(.76f, .44f, Mathf.Clamp01(abs - 1f));

            item.root.anchoredPosition = new Vector2(x, y);
            item.root.localScale = Vector3.one * Mathf.Lerp(item.root.localScale.x, scale, blend);
            item.group.alpha = Mathf.Lerp(item.group.alpha, alpha, blend);

            Color targetFill = centered ? CardFillActive : CardFill;
            Color targetRim = centered ? CardBorderActive : CardBorder;
            item.fill.color = Color.Lerp(item.fill.color, targetFill, blend);
            item.border.color = Color.Lerp(item.border.color, targetRim, blend);
            item.icon.color = Color.Lerp(item.icon.color, centered ? Color.white : Silver, blend);
            if (centered) item.root.SetAsLastSibling();
        }

        for (int i = 0; i < carouselDots.Count; i++)
        {
            bool active = i == carouselIndex;
            float target = active ? 1.35f : .85f;
            carouselDots[i].rectTransform.localScale = Vector3.Lerp(carouselDots[i].rectTransform.localScale, Vector3.one * target, blend);
            carouselDots[i].color = Color.Lerp(carouselDots[i].color, active ? Gold : new Color(1f, 1f, 1f, .32f), blend);
        }

        if (carouselCaptionText != null && carouselIndex >= 0 && carouselIndex < carouselItems.Count)
        {
            carouselCaptionText.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
            carouselCaptionText.text = carouselItems[carouselIndex].getTitle() + "  —  " + carouselItems[carouselIndex].getSubtitle();
        }
    }

    void UpdateSettingsVisuals(float dt)
    {
        float t = Time.unscaledTime;
        float pulse = .5f + .5f * Mathf.Sin(t * 7.5f);
        Color glowCol = Color.Lerp(new Color(.16f, .92f, .86f, 1f), new Color(1f, .94f, .62f, 1f), pulse);

        if (tabSlideIndicator != null && activeTab >= 0 && activeTab < tabs.Count)
        {
            float targetY = tabs[activeTab].buttonRect.anchoredPosition.y;
            tabIndicatorY = Mathf.Lerp(tabIndicatorY, targetY, 1f - Mathf.Exp(-16f * dt));
            tabSlideIndicator.anchoredPosition = new Vector2(0f, tabIndicatorY);
        }

        // 左カテゴリ列のフォーカス枠＆▶カーソル表示
        if (tabFocusOutline != null)
        {
            tabFocusOutline.gameObject.SetActive(focusOnTabs);
            if (focusOnTabs) { tabFocusOutline.color = glowCol; tabFocusOutline.SetVerticesDirty(); }
        }
        if (tabFocusArrow != null)
        {
            tabFocusArrow.gameObject.SetActive(focusOnTabs);
            if (focusOnTabs) tabFocusArrow.anchoredPosition = new Vector2(-152f + Mathf.Sin(t * 8f) * 4.5f, 0f);
        }

        // 右設定項目列のフォーカス枠＆▶カーソル＋選択中カードの背景ハイライト
        var curTab = tabs[activeTab];
        bool showRowFocus = !focusOnTabs && curTab.rows.Count > 0;
        if (rowFocusCursor != null)
        {
            rowFocusCursor.gameObject.SetActive(showRowFocus);
            if (showRowFocus)
            {
                activeRowIndex = Mathf.Clamp(activeRowIndex, 0, curTab.rows.Count - 1);
                var row = curTab.rows[activeRowIndex];
                rowFocusCursor.anchoredPosition = Vector2.Lerp(rowFocusCursor.anchoredPosition, row.cardRect.anchoredPosition, 1f - Mathf.Exp(-18f * dt));
                rowFocusCursor.SetAsLastSibling();
                if (rowFocusOutline != null) { rowFocusOutline.color = glowCol; rowFocusOutline.SetVerticesDirty(); }
                if (rowFocusArrow != null) rowFocusArrow.anchoredPosition = new Vector2(-534f + Mathf.Sin(t * 8f) * 4.5f, 0f);
            }
        }
        for (int i = 0; i < curTab.rows.Count; i++)
        {
            var r = curTab.rows[i];
            bool focused = showRowFocus && i == activeRowIndex;
            if (r.bg != null) r.bg.color = Color.Lerp(r.bg.color, focused ? CardFillActive : CardFill, 1f - Mathf.Exp(-14f * dt));
        }
    }

    // タイトル画面の「設定」ボタン等から直接タブ式設定を開く
    public void Open()
    {
        BeginOpen(ViewMode.Settings, fromCarousel: false);
    }

    // 戦闘中の Esc / OPTIONS から横カルーセルのポーズメニューを開く
    public void OpenPauseMenu()
    {
        BeginOpen(ViewMode.Carousel, fromCarousel: true);
    }

    void BeginOpen(ViewMode targetView, bool fromCarousel)
    {
        if (viewMode != ViewMode.Closed || popup == null) return;
        closing = false;
        openedFromCarousel = fromCarousel;
        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        viewMode = targetView;

        Time.timeScale = 0f;
        AudioListener.pause = true;
        popup.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (EventSystem.current != null)
        {
            previousNavigation = EventSystem.current.sendNavigationEvents;
            previousSelection = EventSystem.current.currentSelectedGameObject;
            // SettingsMenu独自の十字ボタン操作と二重反応しないよう自動ナビゲーションを停止
            EventSystem.current.sendNavigationEvents = false;
            EventSystem.current.SetSelectedGameObject(null);
        }

        UiSfx.Suppress(.25f);
        UiSfx.Play(UiSfx.Kind.Open);

        if (targetView == ViewMode.Carousel)
        {
            carouselIndex = 0;
            carouselVisualPos = -.6f; // 開いた瞬間にスッと中央へ滑る演出
            settingsRoot.gameObject.SetActive(false);
            carouselRoot.gameObject.SetActive(true);
            headerBackBtn.gameObject.SetActive(false);
            ribbon.SetMode("MENU", -245f, 11f);
            UpdateCarouselVisuals(.016f);
        }
        else
        {
            carouselRoot.gameObject.SetActive(false);
            settingsRoot.gameObject.SetActive(true);
            headerBackBtn.gameObject.SetActive(false);
            ribbon.SetMode("SETTINGS", -290f, 10f);
            focusOnTabs = true;
            activeRowIndex = 0;
            SelectTab(activeTab, animate: false);
        }

        RefreshAll();
        slitWipe.Open(.28f, () =>
        {
            if (viewMode == ViewMode.Settings)
            {
                var items = UiMotion.Children(tabs[activeTab].pageRoot, true);
                UiMotion.StaggerIn(items, 0f, .035f, _ => new Vector2(44f, 0f), .24f, true);
            }
        });
    }

    public void Close()
    {
        if (viewMode == ViewMode.Closed || closing) return;
        closing = true;
        UiSfx.Play(UiSfx.Kind.Close);
        PlayerPrefs.Save();
        slitWipe.Close(.18f, FinishClose);
    }

    void CloseImmediate()
    {
        if (viewMode == ViewMode.Closed) return;
        closing = false;
        if (slitWipe != null) slitWipe.Snap(false);
        PlayerPrefs.Save();
        FinishClose();
    }

    void FinishClose()
    {
        viewMode = ViewMode.Closed;
        closing = false;
        closedFrame = Time.frameCount;
        Time.timeScale = previousTimeScale;
        AudioListener.pause = previousAudioPause;
        if (popup != null) popup.SetActive(false);
        if (EventSystem.current != null)
        {
            EventSystem.current.sendNavigationEvents = previousNavigation;
            EventSystem.current.SetSelectedGameObject(previousSelection);
        }
    }

    // -------------------------------------------------------------------------
    // UI 生成ヘルパー
    // -------------------------------------------------------------------------
    static RectTransform Rect(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var r = go.GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(.5f, .5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        return r;
    }

    static Image Box(string name, Transform parent, Vector2 pos, Vector2 size, Color color)
    {
        var img = Rect(name, parent, pos, size).gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static ElementCrestGraphic ChamferFill(Transform parent, string name, Vector2 pos, Vector2 size, float cut, Color color)
    {
        var g = Rect(name, parent, pos, size).gameObject.AddComponent<ElementCrestGraphic>();
        g.shape = ElementCrestGraphic.ShapeKind.ChamferBox;
        g.cut = cut;
        g.color = color;
        g.raycastTarget = false;
        return g;
    }

    static ElementCrestGraphic ChamferOutline(Transform parent, string name, Vector2 pos, Vector2 size, float cut, float stroke, Color color)
    {
        var g = Rect(name, parent, pos, size).gameObject.AddComponent<ElementCrestGraphic>();
        g.shape = ElementCrestGraphic.ShapeKind.ChamferOutline;
        g.cut = cut;
        g.stroke = stroke;
        g.color = color;
        g.raycastTarget = false;
        return g;
    }

    static UiIconGraphic AddIcon(Transform parent, string name, Vector2 pos, Vector2 size, UiIconGraphic.Kind kind, float thickness, Color color)
    {
        var g = Rect(name, parent, pos, size).gameObject.AddComponent<UiIconGraphic>();
        g.kind = kind;
        g.thickness = thickness;
        g.color = color;
        g.raycastTarget = false;
        return g;
    }

    Text AddText(string name, Transform parent, Vector2 pos, Vector2 size, int fontSize, Color color, TextAnchor align, bool display)
    {
        var t = Rect(name, parent, pos, size).gameObject.AddComponent<Text>();
        t.font = display ? UiLanguage.DisplayFont : (UiLanguage.English ? latinFont : UiLanguage.JapaneseFont);
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = align;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = Mathf.Min(12, fontSize);
        t.resizeTextMaxSize = fontSize;
        t.raycastTarget = false;
        return t;
    }
}
