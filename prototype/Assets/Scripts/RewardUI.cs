using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// 強化選択・ラン終了画面：レアリティ帯・固有ベクター紋章・斜めライン帯・スリット展開・バネ拡縮付き動的カードUI
public sealed class RewardUI : MonoBehaviour
{
    UpgradeManager upgrades;
    GameObject panel;
    UiSlitWipe slitWipe;
    UiDiagonalRibbon ribbon;
    Text heading, details, footer;
    readonly RectTransform[] cardRoots = new RectTransform[3];
    readonly ElementCrestGraphic[] cardFills = new ElementCrestGraphic[3];
    readonly ElementCrestGraphic[] cardRims = new ElementCrestGraphic[3];
    readonly Image[] cardRarityBars = new Image[3];
    readonly Text[] cardRarityLabels = new Text[3];
    readonly ElementCrestGraphic[] cardIcons = new ElementCrestGraphic[3];
    readonly Text[] cardTitles = new Text[3];
    readonly Text[] cardDescs = new Text[3];
    readonly UiShine[] cardShines = new UiShine[3];
    readonly Button[] buttons = new Button[3];
    int selected;
    int lastSelected = -1;
    bool wasOpen;
    Font displayFont, latinFont;

    static readonly Color Gold = new Color(.92f, .79f, .48f, 1f);
    static readonly Color CommonCol = new Color(.56f, .76f, .92f, 1f);
    static readonly Color RareCol = new Color(.44f, .92f, .78f, 1f);
    static readonly Color EpicCol = new Color(.96f, .72f, .34f, 1f);
    static readonly Color CardIdle = new Color(.08f, .095f, .135f, .93f);
    static readonly Color CardActive = new Color(.15f, .165f, .215f, .98f);
    static readonly Color RimIdle = new Color(.78f, .80f, .84f, .34f);

    public void Initialize(UpgradeManager source)
    {
        upgrades = source;
        var hud = GetComponent<HUD>();
        displayFont = hud != null && hud.font != null ? hud.font : UiLanguage.DisplayFont;
        latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        if (EventSystem.current == null)
        {
            var events = new GameObject("Run EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
        }

        var canvas = new GameObject("Run choices", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.transform.SetParent(transform, false);
        var c = canvas.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 60;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvas.transform, false);
        var rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        panel.GetComponent<Image>().color = new Color(.045f, .052f, .072f, .92f);

        ribbon = UiDiagonalRibbon.Create(panel.transform, "UPGRADE", -295f, 10f, 20);

        heading = Label(panel.transform, new Vector2(0f, 295f), new Vector2(1350f, 80f), 42, Gold, true);
        details = Label(panel.transform, new Vector2(0f, 218f), new Vector2(1350f, 56f), 20, new Color(.84f, .87f, .92f, 1f), false);
        footer = Label(panel.transform, new Vector2(0f, -330f), new Vector2(1350f, 68f), 18, new Color(.78f, .81f, .86f, 1f), false);

        for (int i = 0; i < 3; i++)
        {
            int index = i;
            var go = new GameObject("Choice " + i, typeof(RectTransform), typeof(Button));
            go.transform.SetParent(panel.transform, false);
            var r = go.GetComponent<RectTransform>();
            r.sizeDelta = new Vector2(420f, 344f);
            r.anchoredPosition = new Vector2((i - 1) * 462f, -18f);
            cardRoots[i] = r;

            var fill = go.AddComponent<ElementCrestGraphic>();
            fill.shape = ElementCrestGraphic.ShapeKind.ChamferBox;
            fill.cut = 14f;
            fill.color = CardIdle;
            fill.raycastTarget = true;
            cardFills[i] = fill;

            // 上部レアリティ帯
            var barGo = new GameObject("Rarity Bar", typeof(RectTransform), typeof(Image));
            barGo.transform.SetParent(r, false);
            var barRt = barGo.GetComponent<RectTransform>();
            barRt.sizeDelta = new Vector2(392f, 32f);
            barRt.anchoredPosition = new Vector2(0f, 144f);
            var barImg = barGo.GetComponent<Image>();
            barImg.color = new Color(.2f, .3f, .45f, .85f);
            barImg.raycastTarget = false;
            cardRarityBars[i] = barImg;

            cardRarityLabels[i] = Label(barGo.transform, Vector2.zero, new Vector2(360f, 26f), 15, Color.white, true);

            // 中央アイコンリング＋ベクター紋章
            var iconGo = new GameObject("Card Icon", typeof(RectTransform), typeof(ElementCrestGraphic));
            iconGo.transform.SetParent(r, false);
            var iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.sizeDelta = new Vector2(68f, 68f);
            iconRt.anchoredPosition = new Vector2(0f, 66f);
            var icon = iconGo.GetComponent<ElementCrestGraphic>();
            icon.shape = ElementCrestGraphic.ShapeKind.SwordSlashIcon;
            icon.color = Gold;
            icon.raycastTarget = false;
            cardIcons[i] = icon;

            cardTitles[i] = Label(r, new Vector2(0f, -16f), new Vector2(376f, 46f), 26, Color.white, true);
            cardDescs[i] = Label(r, new Vector2(0f, -94f), new Vector2(368f, 112f), 18, new Color(.84f, .88f, .92f, 1f), false);

            var rimGo = new GameObject("Rim", typeof(RectTransform), typeof(ElementCrestGraphic));
            rimGo.transform.SetParent(r, false);
            var rimRect = rimGo.GetComponent<RectTransform>();
            rimRect.sizeDelta = new Vector2(420f, 344f);
            var rim = rimGo.GetComponent<ElementCrestGraphic>();
            rim.shape = ElementCrestGraphic.ShapeKind.ChamferOutline;
            rim.cut = 14f;
            rim.stroke = 2f;
            rim.color = RimIdle;
            rim.raycastTarget = false;
            cardRims[i] = rim;

            cardShines[i] = UiShine.Attach(r, new Color(1f, .96f, .82f, .34f));

            buttons[i] = go.GetComponent<Button>();
            buttons[i].targetGraphic = fill;
            buttons[i].transition = Selectable.Transition.None;
            buttons[i].onClick.AddListener(() => Activate(index));
        }

        slitWipe = UiSlitWipe.Attach(rect, canvas.GetComponent<RectTransform>(), new Color(1f, .96f, .86f, 1f));
        panel.SetActive(false);
    }

    Text Label(Transform parent, Vector2 position, Vector2 size, int fontSize, Color tint, bool display)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<RectTransform>();
        r.sizeDelta = size;
        r.anchoredPosition = position;
        var t = go.GetComponent<Text>();
        t.font = display ? displayFont : UiLanguage.JapaneseFont;
        t.fontSize = fontSize;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = tint;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = Mathf.Min(13, fontSize);
        t.resizeTextMaxSize = fontSize;
        t.raycastTarget = false;
        LocalizedLabel.Bind(t);
        return t;
    }

    static ElementCrestGraphic.ShapeKind IconForUpgrade(UpgradeEffect effect)
    {
        switch (effect)
        {
            case UpgradeEffect.FireBlade:
            case UpgradeEffect.Explosion: return ElementCrestGraphic.ShapeKind.Fire;
            case UpgradeEffect.FreezeBlade:
            case UpgradeEffect.IceShatter: return ElementCrestGraphic.ShapeKind.Ice;
            case UpgradeEffect.ChainLightning:
            case UpgradeEffect.DodgeLightning: return ElementCrestGraphic.ShapeKind.Lightning;
            case UpgradeEffect.WindBlade:
            case UpgradeEffect.AttackSpeed: return ElementCrestGraphic.ShapeKind.Wind;
            case UpgradeEffect.DodgeHeal:
            case UpgradeEffect.Counter: return ElementCrestGraphic.ShapeKind.DodgeDashIcon;
            case UpgradeEffect.MaxHealth:
            case UpgradeEffect.GaugeGain: return ElementCrestGraphic.ShapeKind.MedallionSeal;
            default: return ElementCrestGraphic.ShapeKind.SwordSlashIcon;
        }
    }

    static Color ColorForRarity(UpgradeRarity rarity)
    {
        switch (rarity)
        {
            case UpgradeRarity.Epic: return EpicCol;
            case UpgradeRarity.Rare: return RareCol;
            default: return CommonCol;
        }
    }

    void Activate(int index)
    {
        if (SettingsMenu.BlocksGameplay) return;
        UiSfx.Play(UiSfx.Kind.Confirm);
        if (upgrades.IsChoosing) upgrades.Choose(index);
        else if (GameManager.Instance.State != GameManager.GameState.Playing)
        {
            if (index == 0) GameManager.Instance.RestartBattle();
            else if (index == 1) { Time.timeScale = 1f; SceneLoader.Load("TitleScene"); }
        }
    }

    void Update()
    {
        if (upgrades == null) return;
        var gm = GameManager.Instance;
        bool result = gm != null && (gm.State == GameManager.GameState.GameOver || gm.ResultVisible);
        bool open = upgrades.IsChoosing || result;
        panel.SetActive(open);
        if (!open) { wasOpen = false; lastSelected = -1; return; }

        int count = upgrades.IsChoosing ? upgrades.Choices.Count : 2;
        if (!wasOpen)
        {
            selected = 0;
            lastSelected = -1;
            wasOpen = true;
            ribbon.SetMode(upgrades.IsChoosing ? "UPGRADE" : "RESULT", -295f, 10f);
            UiSfx.Play(UiSfx.Kind.Open);
            slitWipe.Open(.26f);
        }

        if (SettingsMenu.BlocksGameplay) return;

        var pad = Gamepad.current;
        var key = Keyboard.current;
        if ((key != null && key.rightArrowKey.wasPressedThisFrame) || (pad != null && pad.dpad.right.wasPressedThisFrame))
            selected = (selected + 1) % count;
        if ((key != null && key.leftArrowKey.wasPressedThisFrame) || (pad != null && pad.dpad.left.wasPressedThisFrame))
            selected = (selected + count - 1) % count;

        if (selected != lastSelected)
        {
            if (lastSelected >= 0) UiSfx.Play(UiSfx.Kind.Move);
            if (selected >= 0 && selected < cardShines.Length) cardShines[selected]?.Play();
            lastSelected = selected;
        }

        heading.text = upgrades.IsChoosing
            ? UiLanguage.Pick("強化を1つ選択", "Choose an upgrade")
            : (gm.State == GameManager.GameState.Cleared
                ? UiLanguage.Pick($"ステージクリア  ·  RANK {gm.FinalRank}", $"RUN CLEAR  ·  RANK {gm.FinalRank}")
                : UiLanguage.Pick($"ラン終了  ·  RANK {gm.FinalRank}", $"RUN FAILED  ·  RANK {gm.FinalRank}"));

        details.text = upgrades.IsChoosing
            ? UiLanguage.Pick("獲得した強化は今回のラン中ずっと効果を発揮します", "Upgrades stack and remain active for this entire run")
            : UiLanguage.Pick($"スコア {gm.FinalScore:N0}   撃破 {gm.Kills}   最大コンボ {gm.MaxCombo}   回避 {gm.PerfectDodges}   獲得コイン +{gm.Coins + gm.RankBonusCoins}",
                              $"SCORE {gm.FinalScore:N0}   KILLS {gm.Kills}   MAX COMBO {gm.MaxCombo}   DODGES {gm.PerfectDodges}   COINS +{gm.Coins + gm.RankBonusCoins}");

        if (upgrades.IsChoosing)
            footer.text = UiLanguage.Pick("← → / 十字キーで選択　Enter / ×で決定　1・2・3キーでも選択可能",
                                          "Arrow keys / D-pad: select   Enter / Cross: confirm   1 / 2 / 3: quick select");
        else
        {
            var records = SaveManager.Load();
            string bestRankStr = string.IsNullOrEmpty(records.bestRank) ? "-" : records.bestRank;
            footer.text = UiLanguage.English
                ? $"Best: Rank {bestRankStr} / {records.bestScore:N0} pts / {records.bestKills} kills   Banked Coins: {records.bankCoins:N0}"
                : $"自己ベスト：ランク {bestRankStr} / {records.bestScore:N0} pts / {records.bestKills}撃破　　所持コイン：{records.bankCoins:N0}（魔剣強化で使用可能）";
        }

        float blend = 1f - Mathf.Exp(-12f * Mathf.Min(Time.unscaledDeltaTime, .05f));
        for (int i = 0; i < 3; i++)
        {
            buttons[i].gameObject.SetActive(i < count);
            if (i >= count) continue;

            bool active = i == selected;
            float tx = (i - (count - 1) * .5f) * 462f;
            float ty = active ? 2f : -22f;
            cardRoots[i].anchoredPosition = Vector2.Lerp(cardRoots[i].anchoredPosition, new Vector2(tx, ty), blend);
            cardRoots[i].localScale = Vector3.Lerp(cardRoots[i].localScale, Vector3.one * (active ? 1.06f : .95f), blend);

            Color accent = Gold;
            if (upgrades.IsChoosing)
            {
                var u = upgrades.Choices[i];
                accent = ColorForRarity(u.rarity);
                cardRarityBars[i].color = new Color(accent.r, accent.g, accent.b, active ? .38f : .20f);
                cardRarityLabels[i].color = accent;
                cardRarityLabels[i].text = $"[{i + 1}]  {u.rarity.ToString().ToUpper()}";
                cardIcons[i].shape = IconForUpgrade(u.effect);
                cardIcons[i].color = accent;
                cardIcons[i].SetVerticesDirty();
                cardTitles[i].text = UiLanguage.UpgradeName(u);
                cardDescs[i].text = UiLanguage.UpgradeDescription(u);
            }
            else
            {
                accent = i == 0 ? Gold : RareCol;
                cardRarityBars[i].color = new Color(accent.r, accent.g, accent.b, active ? .36f : .18f);
                cardRarityLabels[i].color = accent;
                cardRarityLabels[i].text = i == 0 ? "RETRY" : "LOBBY / FORGE";
                cardIcons[i].shape = i == 0 ? ElementCrestGraphic.ShapeKind.SwordSlashIcon : ElementCrestGraphic.ShapeKind.CoinEmblem;
                cardIcons[i].color = accent;
                cardIcons[i].SetVerticesDirty();
                cardTitles[i].text = i == 0 ? UiLanguage.Pick("再挑戦", "Play Again") : UiLanguage.Pick("タイトル / 魔剣強化へ", "Title / Blade Forge");
                cardDescs[i].text = i == 0
                    ? UiLanguage.Pick("同じ戦場・装備ですぐにもう一度挑戦する", "Jump right back into the same stage")
                    : UiLanguage.Pick("獲得したコインで魔剣強化や装備変更を行う", "Return to spend banked coins in the Blade Forge");
            }

            cardFills[i].color = Color.Lerp(cardFills[i].color, active ? Color.Lerp(CardActive, accent, .14f) : CardIdle, blend);
            cardRims[i].color = Color.Lerp(cardRims[i].color, active ? accent : RimIdle, blend);
            cardRims[i].stroke = active ? 2.8f : 1.4f;
            cardRims[i].SetVerticesDirty();
            cardDescs[i].font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        }

        if (key != null && upgrades.IsChoosing)
        {
            if (key.digit1Key.wasPressedThisFrame) { Activate(0); return; }
            if (key.digit2Key.wasPressedThisFrame) { Activate(1); return; }
            if (key.digit3Key.wasPressedThisFrame) { Activate(2); return; }
        }
        if ((key != null && key.enterKey.wasPressedThisFrame) || (pad != null && pad.buttonSouth.wasPressedThisFrame))
            Activate(selected);
    }
}
