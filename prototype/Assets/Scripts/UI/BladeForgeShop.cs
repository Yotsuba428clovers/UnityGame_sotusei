using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 出撃準備画面から開く動的UI「魔剣強化（恒久強化ショップ）」
// 左に「総合戦力＆実数値ビフォー／アフター＋体感メリット」、右に「直感的な5強化カード」を配置し、
// カーソルを合わせるだけで何がどれだけ強くなるかを即座に体感できる2カラム構成
public sealed class BladeForgeShop : MonoBehaviour
{
    public bool IsOpen { get; private set; }
    bool closing;
    Action onClosed;

    RectTransform stageRoot;
    RectTransform powerBannerRect;
    UiSlitWipe slitWipe;
    UiShine previewShine;
    Text headerTitle, headerSub, bankCoinText, footerHint;

    // 左カラム：リアルタイム戦力＆ステータス比較プレビュー
    PermanentUpgrades.Stat focusedStat = PermanentUpgrades.Stat.Attack;
    Text powerValueText, powerDeltaText, benefitTitleText, benefitBodyText;
    readonly Image[] statRowBgs = new Image[6];
    readonly Text[] statNameLabels = new Text[6];
    readonly Text[] statValueLabels = new Text[6];

    // 右カラム：5強化カード
    readonly List<Action> refreshCallbacks = new List<Action>();
    readonly List<Button> buyButtons = new List<Button>();
    readonly List<RectTransform> cardRects = new List<RectTransform>();
    Font latinFont;

    static readonly Color BackdropCol = new Color(.052f, .060f, .084f, .95f);
    static readonly Color PanelFill = new Color(.078f, .092f, .128f, .94f);
    static readonly Color CardFill = new Color(.095f, .110f, .148f, .92f);
    static readonly Color CardFillFocus = new Color(.145f, .165f, .215f, .97f);
    static readonly Color CardBorder = new Color(.84f, .86f, .90f, .34f);
    static readonly Color Gold = new Color(.92f, .79f, .48f, 1f);
    static readonly Color GoldBright = new Color(1f, .90f, .56f, 1f);
    static readonly Color Celadon = new Color(.44f, .94f, .78f, 1f);
    static readonly Color Ivory = new Color(.97f, .96f, .93f, 1f);
    static readonly Color Silver = new Color(.78f, .83f, .88f, 1f);
    static readonly Color InkDark = new Color(.06f, .08f, .11f, 1f);

    public static BladeForgeShop Create(Transform parent, Action onClosedCallback)
    {
        var go = new GameObject("Blade Forge Shop", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(parent, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 95;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;

        var shop = go.AddComponent<BladeForgeShop>();
        shop.onClosed = onClosedCallback;
        shop.Build();
        go.SetActive(false);
        return shop;
    }

    void OnEnable() => UiLanguage.Changed += Refresh;
    void OnDisable() => UiLanguage.Changed -= Refresh;

    void Build()
    {
        latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var rootRect = (RectTransform)transform;

        stageRoot = new GameObject("Forge Stage", typeof(RectTransform)).GetComponent<RectTransform>();
        stageRoot.SetParent(transform, false);
        stageRoot.anchorMin = Vector2.zero;
        stageRoot.anchorMax = Vector2.one;
        stageRoot.offsetMin = stageRoot.offsetMax = Vector2.zero;

        var shade = new GameObject("Backdrop", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        shade.rectTransform.SetParent(stageRoot, false);
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        shade.rectTransform.offsetMin = new Vector2(-400f, -400f);
        shade.rectTransform.offsetMax = new Vector2(400f, 400f);
        shade.color = BackdropCol;

        UiDiagonalRibbon.Create(stageRoot, "FORGE", -312f, 9f, 20);

        BuildHeader();
        BuildLeftPreviewColumn();
        BuildRightUpgradeCards();
        BuildFooter();

        slitWipe = UiSlitWipe.Attach(stageRoot, rootRect, new Color(1f, .96f, .84f, 1f));
        Refresh();
    }

    void BuildHeader()
    {
        var header = Rect("Header", stageRoot, new Vector2(0f, 384f), new Vector2(1420f, 64f));
        var cap = Rect("Title Cap", header, new Vector2(-540f, 0f), new Vector2(300f, 52f));
        ChamferFill(cap, "Fill", Vector2.zero, new Vector2(300f, 52f), 8f, new Color(.06f, .07f, .10f, .94f));
        ChamferOutline(cap, "Rim", Vector2.zero, new Vector2(300f, 52f), 8f, 1.6f, Gold);
        AddIcon(cap, "Dia", new Vector2(-114f, 0f), new Vector2(20f, 20f), UiIconGraphic.Kind.Diamond, 1.6f, Gold);
        Box("Pipe", cap, new Vector2(-84f, 0f), new Vector2(1.5f, 24f), new Color(1f, 1f, 1f, .45f));
        headerTitle = MakeText("Title", cap, new Vector2(20f, 0f), new Vector2(190f, 38f), 24, Ivory, TextAnchor.MiddleLeft, true);

        headerSub = MakeText("Sub", header, new Vector2(-115f, -6f), new Vector2(510f, 28f), 15, Silver, TextAnchor.MiddleLeft, false);
        Box("Rule", header, new Vector2(55f, 2f), new Vector2(820f, 1.3f), new Color(.94f, .90f, .80f, .32f));

        // 所持コインカプセル
        var bank = Rect("Coin Bank", header, new Vector2(490f, 2f), new Vector2(226f, 46f));
        ChamferFill(bank, "Bg", Vector2.zero, new Vector2(226f, 46f), 9f, new Color(.08f, .095f, .13f, .96f));
        ChamferOutline(bank, "Rim", Vector2.zero, new Vector2(226f, 46f), 9f, 1.8f, GoldBright);
        var coinIcon = Rect("Coin Icon", bank, new Vector2(-84f, 0f), new Vector2(26f, 26f)).gameObject.AddComponent<ElementCrestGraphic>();
        coinIcon.shape = ElementCrestGraphic.ShapeKind.CoinEmblem;
        coinIcon.color = GoldBright;
        coinIcon.raycastTarget = false;
        bankCoinText = MakeText("Bank Coins", bank, new Vector2(18f, 0f), new Vector2(156f, 36f), 24, GoldBright, TextAnchor.MiddleRight, true);

        // 閉じる [×]
        var closeRect = Rect("Close Forge", header, new Vector2(672f, 2f), new Vector2(44f, 40f));
        var closeBg = ChamferFill(closeRect, "Bg", Vector2.zero, new Vector2(44f, 40f), 7f, new Color(.08f, .09f, .12f, .92f));
        closeBg.raycastTarget = true;
        ChamferOutline(closeRect, "Rim", Vector2.zero, new Vector2(44f, 40f), 7f, 1.4f, new Color(.94f, .92f, .86f, .6f));
        AddIcon(closeRect, "X", Vector2.zero, new Vector2(20f, 20f), UiIconGraphic.Kind.Close, 1.9f, Ivory);
        var closeBtn = closeRect.gameObject.AddComponent<Button>();
        closeBtn.targetGraphic = closeBg;
        closeBtn.transition = Selectable.Transition.None;
        var closeMotion = closeRect.gameObject.AddComponent<MenuButtonMotion>();
        closeMotion.targetGraphic = closeBg;
        closeMotion.normal = new Color(.08f, .09f, .12f, .92f);
        closeMotion.highlighted = new Color(.22f, .24f, .30f, .98f);
        closeMotion.clickSound = UiSfx.Kind.Back;
        closeBtn.onClick.AddListener(Close);
    }

    // 左カラム：総合戦力＋実ステータス6行（現在値→強化後ライブプレビュー）＋体感メリット
    void BuildLeftPreviewColumn()
    {
        var panel = Rect("Blade Status Preview", stageRoot, new Vector2(-468f, -2f), new Vector2(476f, 648f));
        ChamferFill(panel, "Bg", Vector2.zero, new Vector2(476f, 648f), 14f, PanelFill);
        ChamferOutline(panel, "Rim", Vector2.zero, new Vector2(476f, 648f), 14f, 1.7f, new Color(.92f, .79f, .48f, .58f));
        Box("Top Gold Spine", panel, new Vector2(0f, 321f), new Vector2(420f, 3f), GoldBright);
        previewShine = UiShine.Attach(panel, new Color(1f, .96f, .78f, .30f));

        // 総合魔剣戦力（POWER）バナー
        powerBannerRect = Rect("Power Banner", panel, new Vector2(0f, 252f), new Vector2(436f, 94f));
        ChamferFill(powerBannerRect, "Bg", Vector2.zero, new Vector2(436f, 94f), 10f, new Color(.05f, .065f, .10f, .92f));
        ChamferOutline(powerBannerRect, "Rim", Vector2.zero, new Vector2(436f, 94f), 10f, 1.4f, Gold);
        var pCap = MakeText("Power Cap", powerBannerRect, new Vector2(-110f, 24f), new Vector2(180f, 24f), 14, Silver, TextAnchor.MiddleLeft, false);
        refreshCallbacks.Add(() => { pCap.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont; pCap.text = UiLanguage.Pick("✦ 魔剣 総合戦力", "✦ BLADE POWER"); });
        powerValueText = MakeText("Power Val", powerBannerRect, new Vector2(-78f, -14f), new Vector2(246f, 44f), 36, GoldBright, TextAnchor.MiddleLeft, true);
        powerDeltaText = MakeText("Power Delta", powerBannerRect, new Vector2(124f, -14f), new Vector2(168f, 36f), 22, Celadon, TextAnchor.MiddleRight, true);

        // 実戦ステータス6項目（ホバー中の強化に対応する行が金色発光＆Before→After表示）
        var stHeader = MakeText("Stats Heading", panel, new Vector2(0f, 180f), new Vector2(430f, 26f), 15, Gold, TextAnchor.MiddleLeft, true);
        refreshCallbacks.Add(() => { stHeader.font = UiLanguage.DisplayFont; stHeader.text = UiLanguage.Pick("出撃時の実戦ステータス（選択で強化後を比較）", "LIVE COMBAT STATS (HOVER TO COMPARE)"); });

        for (int i = 0; i < 6; i++)
        {
            float ry = 138f - i * 48f;
            statRowBgs[i] = Box("Stat Row " + i, panel, new Vector2(0f, ry), new Vector2(436f, 40f), new Color(.055f, .070f, .105f, .76f));
            statNameLabels[i] = MakeText("Stat Name " + i, statRowBgs[i].transform, new Vector2(-116f, 0f), new Vector2(186f, 32f), 16, Silver, TextAnchor.MiddleLeft, false);
            statValueLabels[i] = MakeText("Stat Val " + i, statRowBgs[i].transform, new Vector2(88f, 0f), new Vector2(236f, 32f), 17, Ivory, TextAnchor.MiddleRight, true);
        }

        // 下部：選択中強化の「体感メリット」解説ボックス
        var benefitBox = Rect("Benefit Box", panel, new Vector2(0f, -218f), new Vector2(436f, 168f));
        ChamferFill(benefitBox, "Bg", Vector2.zero, new Vector2(436f, 168f), 10f, new Color(.06f, .10f, .135f, .90f));
        ChamferOutline(benefitBox, "Rim", Vector2.zero, new Vector2(436f, 168f), 10f, 1.4f, Celadon);
        Box("Benefit Spine", benefitBox, new Vector2(-214f, 0f), new Vector2(4f, 134f), Celadon);
        benefitTitleText = MakeText("Benefit Title", benefitBox, new Vector2(8f, 52f), new Vector2(398f, 30f), 18, GoldBright, TextAnchor.MiddleLeft, true);
        benefitBodyText = MakeText("Benefit Body", benefitBox, new Vector2(8f, -18f), new Vector2(398f, 108f), 16, Ivory, TextAnchor.UpperLeft, false);
        benefitBodyText.lineSpacing = 1.2f;
    }

    // 右カラム：5つの直感強化カード（実数値ジャンプ＋強化可能バッジ＋購入ボタン）
    void BuildRightUpgradeCards()
    {
        var listRoot = Rect("Upgrade Cards", stageRoot, new Vector2(246f, -2f), new Vector2(914f, 648f));
        PermanentUpgrades.Stat[] stats =
        {
            PermanentUpgrades.Stat.Attack,
            PermanentUpgrades.Stat.MaxHp,
            PermanentUpgrades.Stat.Reaction,
            PermanentUpgrades.Stat.Gauge,
            PermanentUpgrades.Stat.Speed
        };
        ElementCrestGraphic.ShapeKind[] icons =
        {
            ElementCrestGraphic.ShapeKind.SwordSlashIcon,
            ElementCrestGraphic.ShapeKind.MedallionSeal,
            ElementCrestGraphic.ShapeKind.Fire,
            ElementCrestGraphic.ShapeKind.Lightning,
            ElementCrestGraphic.ShapeKind.Wind
        };
        Color[] iconCols =
        {
            GoldBright,
            Celadon,
            new Color(1f, .44f, .22f),
            ElementUtil.GetColor(Element.Lightning),
            ElementUtil.GetColor(Element.Wind)
        };

        for (int i = 0; i < stats.Length; i++)
        {
            float cy = 256f - i * 128f;
            BuildUpgradeRow(listRoot, stats[i], icons[i], iconCols[i], cy);
        }

        for (int i = 0; i < buyButtons.Count; i++)
        {
            var nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = buyButtons[(i + buyButtons.Count - 1) % buyButtons.Count];
            nav.selectOnDown = buyButtons[(i + 1) % buyButtons.Count];
            buyButtons[i].navigation = nav;
        }
    }

    void BuildUpgradeRow(Transform parent, PermanentUpgrades.Stat stat, ElementCrestGraphic.ShapeKind iconKind, Color iconTint, float y)
    {
        var card = Rect("Forge Card " + stat, parent, new Vector2(0f, y), new Vector2(904f, 114f));
        cardRects.Add(card);
        var cardBg = ChamferFill(card, "Bg", Vector2.zero, new Vector2(904f, 114f), 11f, CardFill);
        cardBg.raycastTarget = true;
        var cardRim = ChamferOutline(card, "Rim", Vector2.zero, new Vector2(904f, 114f), 11f, 1.5f, CardBorder);
        Box("Spine", card, new Vector2(-448f, 0f), new Vector2(5f, 84f), iconTint);

        // 左アイコン
        var badge = Rect("Icon Ring", card, new Vector2(-396f, 0f), new Vector2(62f, 62f));
        var ring = badge.gameObject.AddComponent<BattleRingGraphic>();
        ring.thickness = .08f;
        ring.color = new Color(iconTint.r, iconTint.g, iconTint.b, .72f);
        ring.raycastTarget = false;
        var crest = Rect("Crest", badge, Vector2.zero, new Vector2(36f, 36f)).gameObject.AddComponent<ElementCrestGraphic>();
        crest.shape = iconKind;
        crest.color = iconTint;
        crest.raycastTarget = false;

        // 名称＋強化可能バッジ
        var titleLbl = MakeText("Name", card, new Vector2(-180f, 24f), new Vector2(340f, 34f), 22, Ivory, TextAnchor.MiddleLeft, true);

        var readyPill = Rect("Ready Pill", card, new Vector2(54f, 24f), new Vector2(114f, 26f));
        var readyBg = ChamferFill(readyPill, "Bg", Vector2.zero, new Vector2(114f, 26f), 6f, Celadon);
        var readyLbl = MakeText("Ready Text", readyPill, Vector2.zero, new Vector2(104f, 22f), 13, InkDark, TextAnchor.MiddleCenter, true);

        // 具体的数値ジャンプ表示（通常 25→28 / 強 65→73 など）
        var jumpLbl = MakeText("Concrete Jump", card, new Vector2(-115f, -12f), new Vector2(470f, 30f), 18, Celadon, TextAnchor.MiddleLeft, true);

        // 5段階レベルピップ＋Lvテキスト
        var lvLbl = MakeText("Lv Label", card, new Vector2(-316f, -40f), new Vector2(72f, 22f), 13, Silver, TextAnchor.MiddleLeft, true);
        var pips = new ElementCrestGraphic[PermanentUpgrades.MaxLevel];
        for (int p = 0; p < PermanentUpgrades.MaxLevel; p++)
        {
            var pip = Rect("Pip " + p, card, new Vector2(-258f + p * 24f, -40f), new Vector2(15f, 15f)).gameObject.AddComponent<ElementCrestGraphic>();
            pip.shape = ElementCrestGraphic.ShapeKind.DiamondPip;
            pip.raycastTarget = false;
            pips[p] = pip;
        }

        // 右端：強化実行ボタン
        var btnRect = Rect("Buy Button", card, new Vector2(296f, 0f), new Vector2(266f, 62f));
        var btnFace = ChamferFill(btnRect, "Face", Vector2.zero, new Vector2(266f, 62f), 10f, Gold);
        btnFace.raycastTarget = true;
        var btnRim = ChamferOutline(btnRect, "Rim", Vector2.zero, new Vector2(266f, 62f), 10f, 2.0f, GoldBright);
        var btnCoin = Rect("Btn Coin", btnRect, new Vector2(-94f, 0f), new Vector2(24f, 24f)).gameObject.AddComponent<ElementCrestGraphic>();
        btnCoin.shape = ElementCrestGraphic.ShapeKind.CoinEmblem;
        btnCoin.raycastTarget = false;
        var btnLbl = MakeText("Btn Label", btnRect, new Vector2(16f, 0f), new Vector2(216f, 40f), 20, InkDark, TextAnchor.MiddleCenter, true);

        var btn = btnRect.gameObject.AddComponent<Button>();
        btn.targetGraphic = btnFace;
        btn.transition = Selectable.Transition.None;
        var motion = btnRect.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = btnFace;
        motion.normal = Gold;
        motion.highlighted = GoldBright;
        motion.hoverScale = 1.045f;
        motion.playSounds = false;
        motion.onSelected = () => SetFocusedStat(stat);
        var shine = UiShine.Attach(card, new Color(1f, .96f, .80f, .34f));

        // カード全体へのホバーでも左プレビューをリアルタイム切替
        var hoverTrigger = card.gameObject.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => SetFocusedStat(stat));
        hoverTrigger.triggers.Add(enter);

        btn.onClick.AddListener(() =>
        {
            SetFocusedStat(stat);
            if (PermanentUpgrades.TryBuy(stat))
            {
                UiSfx.Play(UiSfx.Kind.Equip);
                motion.Pop(1.35f);
                shine.Play();
                previewShine?.Play();
                if (powerBannerRect != null) UiEnterAnim.Get(powerBannerRect).PlayIn(0f, Vector2.zero, .26f, UiEnterAnim.Mode.Pop);
                TitleShowcaseStage.Instance?.TriggerTitleCrestPulse();
                Refresh();
            }
            else
            {
                UiSfx.Play(UiSfx.Kind.Back, .7f);
            }
        });
        buyButtons.Add(btn);

        refreshCallbacks.Add(() =>
        {
            int lv = PermanentUpgrades.GetLevel(stat);
            bool maxed = lv >= PermanentUpgrades.MaxLevel;
            bool canBuy = PermanentUpgrades.CanBuy(stat);
            bool isFocused = focusedStat == stat;
            int cost = PermanentUpgrades.GetCost(stat);
            int shortage = Mathf.Max(0, cost - PermanentUpgrades.BankCoins);

            titleLbl.font = UiLanguage.DisplayFont;
            titleLbl.text = PermanentUpgrades.Name(stat);

            jumpLbl.font = UiLanguage.DisplayFont;
            jumpLbl.text = PermanentUpgrades.ConcreteJump(stat, lv);
            jumpLbl.color = maxed ? GoldBright : Celadon;

            lvLbl.font = UiLanguage.DisplayFont;
            lvLbl.text = $"Lv.{lv} / {PermanentUpgrades.MaxLevel}";
            for (int p = 0; p < pips.Length; p++)
                pips[p].color = p < lv ? GoldBright : (p == lv && !maxed && isFocused ? Celadon : new Color(.32f, .36f, .44f, .65f));

            readyPill.gameObject.SetActive(!maxed && canBuy);
            if (!maxed && canBuy)
            {
                readyBg.color = Celadon;
                readyLbl.font = UiLanguage.DisplayFont;
                readyLbl.text = UiLanguage.Pick("強化可能!", "READY!");
            }

            btnCoin.gameObject.SetActive(!maxed);
            btnLbl.font = UiLanguage.DisplayFont;
            if (maxed)
            {
                motion.normal = new Color(.14f, .24f, .22f, .92f);
                motion.highlighted = new Color(.18f, .32f, .28f, .98f);
                btnRim.color = Celadon;
                btnLbl.color = Celadon;
                btnLbl.text = UiLanguage.Pick("★ 強化完了", "★ MAXED");
            }
            else if (canBuy)
            {
                motion.normal = Gold;
                motion.highlighted = GoldBright;
                btnRim.color = new Color(1f, .97f, .84f, .98f);
                btnCoin.color = InkDark;
                btnLbl.color = InkDark;
                btnLbl.text = UiLanguage.Pick($"強化する  {cost}", $"FORGE  {cost}");
            }
            else
            {
                motion.normal = new Color(.14f, .16f, .21f, .88f);
                motion.highlighted = new Color(.19f, .21f, .28f, .94f);
                btnRim.color = new Color(.48f, .52f, .58f, .45f);
                btnCoin.color = Gold;
                btnLbl.color = Silver;
                btnLbl.text = UiLanguage.Pick($"あと {shortage} 不足", $"NEED +{shortage}");
            }
            btnFace.color = motion.normal;
            btnRim.SetVerticesDirty();

            cardBg.color = isFocused ? CardFillFocus : CardFill;
            cardRim.color = isFocused ? GoldBright : (canBuy ? new Color(.92f, .79f, .48f, .58f) : CardBorder);
            cardRim.stroke = isFocused ? 2.4f : 1.4f;
            cardRim.SetVerticesDirty();
        });
    }

    void BuildFooter()
    {
        var footer = Rect("Footer", stageRoot, new Vector2(0f, -404f), new Vector2(1420f, 40f));
        Box("Footer Rule", footer, new Vector2(0f, 18f), new Vector2(1420f, 1f), new Color(.94f, .92f, .86f, .20f));
        footerHint = MakeText("Footer Hint", footer, new Vector2(0f, -2f), new Vector2(1380f, 28f), 14, Silver, TextAnchor.MiddleCenter, false);
    }

    void SetFocusedStat(PermanentUpgrades.Stat stat)
    {
        if (focusedStat == stat) return;
        focusedStat = stat;
        Refresh();
    }

    void RefreshLeftPreview()
    {
        bool canPreviewNext = PermanentUpgrades.GetLevel(focusedStat) < PermanentUpgrades.MaxLevel;
        int nowPower = PermanentUpgrades.PowerRating();
        int nextPower = canPreviewNext ? PermanentUpgrades.PowerRating(focusedStat) : nowPower;
        int diffPower = nextPower - nowPower;

        powerValueText.font = UiLanguage.DisplayFont;
        powerValueText.text = nowPower.ToString("N0");
        powerDeltaText.font = UiLanguage.DisplayFont;
        powerDeltaText.text = diffPower > 0 ? $"→ {nextPower:N0} (+{diffPower})" : "MAX";
        powerDeltaText.color = diffPower > 0 ? Celadon : GoldBright;

        int atkLv = PermanentUpgrades.GetLevel(PermanentUpgrades.Stat.Attack);
        int hpLv = PermanentUpgrades.GetLevel(PermanentUpgrades.Stat.MaxHp);
        int reactLv = PermanentUpgrades.GetLevel(PermanentUpgrades.Stat.Reaction);
        int gaugeLv = PermanentUpgrades.GetLevel(PermanentUpgrades.Stat.Gauge);
        int spdLv = PermanentUpgrades.GetLevel(PermanentUpgrades.Stat.Speed);

        int l0 = Mathf.RoundToInt(PermanentUpgrades.BaseLightDamage * PermanentUpgrades.AttackMultiplierFor(atkLv));
        int l1 = Mathf.RoundToInt(PermanentUpgrades.BaseLightDamage * PermanentUpgrades.AttackMultiplierFor(Mathf.Min(PermanentUpgrades.MaxLevel, atkLv + 1)));
        int h0 = Mathf.RoundToInt(PermanentUpgrades.BaseHeavyDamage * PermanentUpgrades.AttackMultiplierFor(atkLv));
        int h1 = Mathf.RoundToInt(PermanentUpgrades.BaseHeavyDamage * PermanentUpgrades.AttackMultiplierFor(Mathf.Min(PermanentUpgrades.MaxLevel, atkLv + 1)));
        int hp0 = Mathf.RoundToInt(PermanentUpgrades.BaseMaxHp + PermanentUpgrades.BonusMaxHpFor(hpLv));
        int hp1 = Mathf.RoundToInt(PermanentUpgrades.BaseMaxHp + PermanentUpgrades.BonusMaxHpFor(Mathf.Min(PermanentUpgrades.MaxLevel, hpLv + 1)));
        int r0 = Mathf.RoundToInt(PermanentUpgrades.ReactionMultiplierFor(reactLv) * 100f);
        int r1 = Mathf.RoundToInt(PermanentUpgrades.ReactionMultiplierFor(Mathf.Min(PermanentUpgrades.MaxLevel, reactLv + 1)) * 100f);
        int g0 = Mathf.RoundToInt(PermanentUpgrades.GaugeMultiplierFor(gaugeLv) * 100f);
        int g1 = Mathf.RoundToInt(PermanentUpgrades.GaugeMultiplierFor(Mathf.Min(PermanentUpgrades.MaxLevel, gaugeLv + 1)) * 100f);
        float s0 = PermanentUpgrades.SpeedMultiplierFor(spdLv);
        float s1 = PermanentUpgrades.SpeedMultiplierFor(Mathf.Min(PermanentUpgrades.MaxLevel, spdLv + 1));

        SetStatRow(0, UiLanguage.Pick("通常攻撃力", "Light ATK"), focusedStat == PermanentUpgrades.Stat.Attack && canPreviewNext,
            l0.ToString(), $"{l0} → {l1} (+{l1 - l0})");
        SetStatRow(1, UiLanguage.Pick("強攻撃 / 切替斬り", "Heavy / Shift"), focusedStat == PermanentUpgrades.Stat.Attack && canPreviewNext,
            h0.ToString(), $"{h0} → {h1} (+{h1 - h0})");
        SetStatRow(2, UiLanguage.Pick("最大 HP", "Max HP"), focusedStat == PermanentUpgrades.Stat.MaxHp && canPreviewNext,
            hp0.ToString(), $"{hp0} → {hp1} (+{hp1 - hp0})");
        SetStatRow(3, UiLanguage.Pick("属性反応ダメージ", "Reaction DMG"), focusedStat == PermanentUpgrades.Stat.Reaction && canPreviewNext,
            $"{r0}%", $"{r0}% → {r1}%");
        SetStatRow(4, UiLanguage.Pick("必殺ゲージ効率", "ULT Charge"), focusedStat == PermanentUpgrades.Stat.Gauge && canPreviewNext,
            $"{g0}%", $"{g0}% → {g1}%");
        SetStatRow(5, UiLanguage.Pick("コンボ攻撃速度", "Attack Speed"), focusedStat == PermanentUpgrades.Stat.Speed && canPreviewNext,
            $"×{s0:F2}", $"×{s0:F2} → ×{s1:F2}");

        benefitTitleText.font = UiLanguage.DisplayFont;
        benefitTitleText.text = "▸ " + PermanentUpgrades.Name(focusedStat);
        benefitBodyText.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        benefitBodyText.text = PermanentUpgrades.CombatBenefit(focusedStat);
    }

    void SetStatRow(int i, string label, bool highlighted, string currentText, string previewText)
    {
        statNameLabels[i].font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        statNameLabels[i].text = label;
        statNameLabels[i].color = highlighted ? GoldBright : Silver;
        statValueLabels[i].font = UiLanguage.DisplayFont;
        statValueLabels[i].text = highlighted ? previewText : currentText;
        statValueLabels[i].color = highlighted ? Celadon : Ivory;
        statRowBgs[i].color = highlighted ? new Color(.14f, .24f, .24f, .92f) : new Color(.055f, .070f, .105f, .76f);
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        closing = false;
        gameObject.SetActive(true);
        Refresh();
        UiSfx.Suppress(.25f);
        UiSfx.Play(UiSfx.Kind.Open);

        slitWipe.Open(.26f, () =>
        {
            UiMotion.StaggerIn(cardRects, 0f, .032f, _ => new Vector2(44f, 0f), .24f, false);
            if (EventSystem.current != null && buyButtons.Count > 0)
                buyButtons[0].Select();
        });
    }

    public void Close()
    {
        if (!IsOpen || closing) return;
        closing = true;
        UiSfx.Play(UiSfx.Kind.Close);
        slitWipe.Close(.18f, () =>
        {
            IsOpen = false;
            closing = false;
            gameObject.SetActive(false);
            onClosed?.Invoke();
        });
    }

    void Update()
    {
        if (!IsOpen || closing || SettingsMenu.IsOpen) return;
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
            Close();
    }

    public void Refresh()
    {
        headerTitle.font = UiLanguage.DisplayFont;
        headerTitle.text = UiLanguage.Pick("魔剣強化", "BLADE FORGE");
        headerSub.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        headerSub.text = UiLanguage.Pick("左で実数値の上昇を比較しながら、コインで恒久強化（全モード共通）",
                                         "Compare real combat stat gains on the left and forge permanent upgrades");
        bankCoinText.font = UiLanguage.DisplayFont;
        bankCoinText.text = PermanentUpgrades.BankCoins.ToString("N0");
        footerHint.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        footerHint.text = UiLanguage.Pick("↑ ↓ / ホバー：強化前後を比較　　Enter / ×：コインで強化　　Esc / ○：出撃準備へ戻る",
                                          "↑ ↓ / Hover: Compare stats   Enter / Cross: Forge   Esc / Circle: Return to Lobby");
        RefreshLeftPreview();
        foreach (var cb in refreshCallbacks) cb();
    }

    static RectTransform Rect(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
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

    Text MakeText(string name, Transform parent, Vector2 pos, Vector2 size, int fontSize, Color color, TextAnchor align, bool display)
    {
        var t = Rect(name, parent, pos, size).gameObject.AddComponent<Text>();
        t.font = display ? UiLanguage.DisplayFont : latinFont;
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
