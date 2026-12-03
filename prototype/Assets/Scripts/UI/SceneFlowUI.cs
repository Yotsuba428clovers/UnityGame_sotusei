using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class SceneFlowUI : MonoBehaviour
{
    public bool titleScreen;
    public CanvasGroup content;
    public CanvasGroup curtain;
    public RectTransform emblem;
    public CanvasGroup crestFlash;
    public CanvasGroup help;
    public Button primaryButton;
    public Text status;
    public Font displayFont;

    bool transitioning;
    bool openingLobby;
    bool helpClosing;
    Vector2 origin;
    PlayerCombat battlePlayer;
    BattleLobby lobby;
    UiSlitWipe helpWipe;
    public bool LobbyOpen => lobby != null && lobby.gameObject.activeSelf;
    public bool LobbyInPreparation => LobbyOpen && lobby.CurrentPhase == BattleLobby.LobbyPhase.Preparation;
    public bool ShopOpen => lobby != null && lobby.ShopOpen;

    void Awake()
    {
        if (displayFont != null) UiLanguage.RegisterDisplayFont(displayFont);
    }

    void Start()
    {
        Time.timeScale = 1f;
        origin = content.GetComponent<RectTransform>().anchoredPosition;
        if (titleScreen)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SetupTitleButtons();
            // タイトルロゴ下の4属性極小紋章の色を最新の属性カラー（雷＝紫）に同期
            var miniLightning = content.transform.Find("Mini Element Lightning");
            if (miniLightning != null && miniLightning.TryGetComponent<ElementCrestGraphic>(out var lg))
                lg.SetElement(Element.Lightning, ElementUtil.GetColor(Element.Lightning));
            GameMusicPlayer.Play(GameMusicPlayer.Track.Title);
            TitleShowcaseStage.Instance?.SetLobbyMode(false, BattleLoadout.SelectedStage);
            UiSfx.Suppress(.55f);
            if (primaryButton != null)
            {
                primaryButton.Select();
                UiShine.Attach((RectTransform)primaryButton.transform, new Color(1f, .99f, .88f, .44f), 3.6f);
            }
        }
        else
        {
            if (EventSystem.current != null)
            {
                // 戦闘中のパッド決定ボタンは回避に使うためUIナビゲーションを送らない
                EventSystem.current.sendNavigationEvents = false;
                EventSystem.current.SetSelectedGameObject(null);
            }
            // 戦闘シーンのメニュー帰還ボタンを安全余白36pxで左上へ整列
            if (primaryButton != null)
            {
                var rt = primaryButton.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0f, 1f);
                    rt.anchoredPosition = new Vector2(36f, -24f);
                    rt.sizeDelta = new Vector2(154f, 40f);
                }
            }
        }

        StartCoroutine(Reveal());
        if (help != null)
        {
            var controls = help.transform.Find("Controls");
            if (controls != null)
            {
                var text = controls.GetComponent<Text>();
                text.rectTransform.anchoredPosition = new Vector2(0, -10);
                text.rectTransform.sizeDelta = new Vector2(780, 310);
                text.fontSize = 20;
            }
            var backdrop = help.transform.Find("Backdrop");
            if (backdrop != null && help.transform.Find("Dynamic Diagonal Ribbon") == null)
            {
                var rib = UiDiagonalRibbon.Create(help.transform, "CONTROLS", -275f, 10f, 16);
                rib.transform.SetSiblingIndex(backdrop.GetSiblingIndex() + 1);
            }
            helpWipe = UiSlitWipe.Attach((RectTransform)help.transform, (RectTransform)transform, new Color(1f, .96f, .86f, 1f));
        }
        LocalizedLabel.BindTree(transform);
    }

    void SetupTitleButtons()
    {
        var settings = GetComponent<SettingsMenu>();
        if (settings == null) settings = gameObject.AddComponent<SettingsMenu>();

        var howTr = content.transform.Find("How To Play");
        var setTr = content.transform.Find("Title Settings");
        var langTr = content.transform.Find("Title Language");

        // 旧シーン互換：Title Settingsが未配置の場合のみ複製生成する
        if (setTr == null && howTr != null)
        {
            var copy = Instantiate(howTr.gameObject, content.transform);
            copy.name = "Title Settings";
            var rect = copy.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(210, 48);
            rect.anchoredPosition = new Vector2(-370, -378);
            var label = copy.GetComponentInChildren<Text>();
            if (label != null) label.text = "SETTINGS";
            setTr = copy.transform;
        }

        Button howBtn = howTr != null ? howTr.GetComponent<Button>() : null;
        Button setBtn = setTr != null ? setTr.GetComponent<Button>() : null;
        Button langBtn = langTr != null ? langTr.GetComponent<Button>() : null;

        if (setBtn != null)
        {
            setBtn.onClick = new Button.ButtonClickedEvent();
            setBtn.onClick.AddListener(settings.Open);
        }
        if (langBtn != null)
        {
            langBtn.onClick = new Button.ButtonClickedEvent();
            langBtn.onClick.AddListener(ToggleLanguage);
        }

        // キーボード・ゲームパッドで全ボタンに確実に到達できるよう明示ナビゲーションを設定
        if (primaryButton != null && howBtn != null)
        {
            SetExplicitNav(primaryButton, up: null, down: howBtn, left: null, right: setBtn != null ? setBtn : howBtn);
            SetExplicitNav(howBtn, up: primaryButton, down: null, left: langBtn, right: setBtn);
            if (setBtn != null)
                SetExplicitNav(setBtn, up: primaryButton, down: null, left: howBtn, right: langBtn != null ? langBtn : howBtn);
            if (langBtn != null)
                SetExplicitNav(langBtn, up: primaryButton, down: null, left: setBtn != null ? setBtn : howBtn, right: howBtn);
        }
    }

    static void SetExplicitNav(Selectable target, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        if (target == null) return;
        var nav = new Navigation { mode = Navigation.Mode.Explicit };
        nav.selectOnUp = up;
        nav.selectOnDown = down;
        nav.selectOnLeft = left;
        nav.selectOnRight = right;
        target.navigation = nav;
    }

    public void ToggleLanguage()
    {
        if (transitioning || openingLobby || SettingsMenu.IsOpen) return;
        UiLanguage.SetEnglish(!UiLanguage.English);
    }

    IEnumerator Reveal()
    {
        curtain.blocksRaycasts = true;
        content.alpha = 1f;
        content.GetComponent<RectTransform>().anchoredPosition = origin;
        if (titleScreen) PlayTitleStaggerIn(.08f);
        for (float t = 0f; t < .42f; t += Time.unscaledDeltaTime)
        {
            curtain.alpha = 1f - Mathf.Clamp01(t / .36f);
            yield return null;
        }
        curtain.alpha = 0f;
        curtain.blocksRaycasts = false;
    }

    void PlayTitleStaggerIn(float baseDelay)
    {
        var items = new System.Collections.Generic.List<RectTransform>();
        foreach (var child in UiMotion.Children(content.transform, true))
        {
            string n = child.name;
            if (n.IndexOf("Shade", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Vignette", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Watermark", System.StringComparison.OrdinalIgnoreCase) >= 0)
                continue;
            items.Add(child);
        }
        UiMotion.StaggerIn(items, baseDelay, .036f, r => UiMotion.SideOffset(r, 48f), .36f, true);
    }

    void Update()
    {
        if (!titleScreen && primaryButton != null)
        {
            if (!battlePlayer) battlePlayer = FindFirstObjectByType<PlayerCombat>();
            bool show = !battlePlayer || !battlePlayer.IsUltimateWindup;
            if (primaryButton.gameObject.activeSelf != show) primaryButton.gameObject.SetActive(show);
        }
        if (titleScreen && !transitioning && !openingLobby && !LobbyOpen && !SettingsMenu.IsOpen && (help == null || !help.gameObject.activeSelf))
        {
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null && primaryButton != null)
            {
                var pad = Gamepad.current;
                if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.dpad.ReadValue().sqrMagnitude > .2f || pad.leftStick.ReadValue().sqrMagnitude > .3f))
                    primaryButton.Select();
            }
        }
        if (emblem != null && !openingLobby)
        {
            emblem.localEulerAngles = new Vector3(0f, 0f, -Time.unscaledTime * 8f);
            emblem.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 1.6f) * .03f);
        }
    }

    public void StartBattle()
    {
        if (!titleScreen || transitioning || openingLobby || SettingsMenu.IsOpen || LobbyOpen || (help && help.gameObject.activeSelf))
            return;
        StartCoroutine(OpenLobbyWithCrestPulse());
    }

    IEnumerator OpenLobbyWithCrestPulse()
    {
        openingLobby = true;
        content.interactable = false;

        // 紋章の短い発光と魔剣・カメラの遷移を同時に走らせ、軽快なテンポでロビーへ繋ぐ
        UiSfx.Play(UiSfx.Kind.Whoosh);
        TitleShowcaseStage.Instance?.TriggerTitleCrestPulse();
        TitleShowcaseStage.Instance?.SetLobbyMode(true, BattleLoadout.SelectedStage);

        if (lobby == null)
        {
            var panel = new GameObject("Deployment lobby", typeof(RectTransform));
            var rect = panel.GetComponent<RectTransform>();
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            lobby = panel.AddComponent<BattleLobby>();
            lobby.Build(this);
            curtain.transform.SetAsLastSibling();
        }

        const float pulseDuration = .24f;
        RectTransform contentRect = content.GetComponent<RectTransform>();
        for (float t = 0f; t < pulseDuration; t += Time.unscaledDeltaTime)
        {
            float p = Mathf.Clamp01(t / pulseDuration);
            float bell = Mathf.Sin(p * Mathf.PI);
            if (emblem != null)
            {
                emblem.localScale = Vector3.one * (1f + p * .32f);
                emblem.localEulerAngles += new Vector3(0f, 0f, -190f * Time.unscaledDeltaTime);
            }
            if (crestFlash != null) crestFlash.alpha = bell * .95f;
            content.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - .18f) / .82f));
            contentRect.anchoredPosition = origin + Vector2.left * (p * 26f);
            yield return null;
        }

        if (crestFlash != null) crestFlash.alpha = 0f;
        if (emblem != null) emblem.localScale = Vector3.one;
        contentRect.anchoredPosition = origin;
        content.alpha = 1f;
        content.interactable = true;
        content.gameObject.SetActive(false);

        openingLobby = false;
        lobby.Open();
    }

    public void CloseLobby()
    {
        if (transitioning || openingLobby || !LobbyOpen) return;
        UiSfx.Play(UiSfx.Kind.Back);
        lobby.gameObject.SetActive(false);
        TitleShowcaseStage.Instance?.SetLobbyMode(false, BattleLoadout.SelectedStage);
        content.gameObject.SetActive(true);
        content.alpha = 1f;
        content.interactable = true;
        UiSfx.Suppress(.3f);
        PlayTitleStaggerIn(.02f);
        if (primaryButton) primaryButton.Select();
    }

    public void Deploy(BattleStage stage, Element first, Element second, BattleMode mode = BattleMode.Standard)
    {
        if (!LobbyOpen || transitioning || SettingsMenu.IsOpen) return;
        string sceneName = BattleLoadout.SceneName(stage);
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            CloseLobby();
            if (status != null) status.text = "SCENE UNAVAILABLE — CHECK BUILD SETTINGS";
            return;
        }
        BattleLoadout.Select(stage, first, second, mode);
        TitleShowcaseStage.Instance?.TriggerTitleCrestPulse();
        var group = lobby.GetComponent<CanvasGroup>();
        if (group == null) group = lobby.gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        StartCoroutine(ChangeScene(sceneName));
    }

    public void ReturnToTitle()
    {
        if (!transitioning && !SettingsMenu.IsOpen)
            StartCoroutine(ChangeScene("TitleScene"));
    }

    public void OpenSettings()
    {
        if (transitioning || openingLobby) return;
        var settings = GetComponent<SettingsMenu>();
        if (settings == null) settings = gameObject.AddComponent<SettingsMenu>();
        settings.Open();
    }

    public void ToggleHelp()
    {
        if (transitioning || openingLobby || helpClosing || help == null || SettingsMenu.IsOpen) return;
        bool show = !help.gameObject.activeSelf;
        if (show)
        {
            help.transform.SetAsLastSibling();
            if (curtain != null) curtain.transform.SetAsLastSibling();
            help.gameObject.SetActive(true);
            if (!LobbyOpen && content != null) content.interactable = false;
            UiSfx.Play(UiSfx.Kind.Open);
            var close = help.GetComponentInChildren<Button>();
            if (close != null) close.Select();
            if (helpWipe != null) helpWipe.Open(.26f);
            else StartCoroutine(ShowHelp());
        }
        else
        {
            UiSfx.Play(UiSfx.Kind.Close);
            if (helpWipe != null)
            {
                helpClosing = true;
                helpWipe.Close(.18f, () =>
                {
                    helpClosing = false;
                    help.gameObject.SetActive(false);
                    if (!LobbyOpen && content != null)
                    {
                        content.interactable = true;
                        if (primaryButton != null) primaryButton.Select();
                    }
                });
            }
            else
            {
                help.gameObject.SetActive(false);
                if (!LobbyOpen && content != null)
                {
                    content.interactable = true;
                    if (primaryButton != null) primaryButton.Select();
                }
            }
        }
    }

    IEnumerator ShowHelp()
    {
        help.alpha = 0f;
        for (float t = 0f; t < .22f && help.gameObject.activeSelf; t += Time.unscaledDeltaTime)
        {
            help.alpha = Mathf.Clamp01(t / .22f);
            yield return null;
        }
        help.alpha = 1f;
    }

    IEnumerator ChangeScene(string scene)
    {
        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            if (status != null) status.text = "SCENE UNAVAILABLE — CHECK BUILD SETTINGS";
            yield break;
        }
        transitioning = true;
        content.interactable = false;
        if (status != null) status.text = "PREPARING THE ARENA…";
        SceneLoader.Load(scene);
        yield break;
    }
}
