using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 出撃準備画面から開く動的UI「魔剣強化（恒久強化ショップ）」オーバーレイ
// 戦闘で集めたコインを消費して、攻撃力・最大HP・属性反応・必殺効率・攻撃速度を恒久強化できる
public sealed class BladeForgeShop : MonoBehaviour
{
    public bool IsOpen { get; private set; }
    bool closing;
    Action onClosed;

    RectTransform stageRoot;
    UiSlitWipe slitWipe;
    Text headerTitle, headerSub, bankCoinText, footerHint;
    readonly List<Action> refreshCallbacks = new List<Action>();
    readonly List<Button> buyButtons = new List<Button>();
    readonly List<RectTransform> cardRects = new List<RectTransform>();
    Font latinFont;

    static readonly Color BackdropCol = new Color(.055f, .062f, .084f, .94f);
    static readonly Color CardFill = new Color(.095f, .108f, .142f, .92f);
    static readonly Color CardBorder = new Color(.88f, .86f, .80f, .42f);
    static readonly Color Gold = new Color(.92f, .79f, .48f, 1f);
    static readonly Color GoldBright = new Color(1f, .90f, .58f, 1f);
    static readonly Color Celadon = new Color(.46f, .92f, .80f, 1f);
    static readonly Color Ivory = new Color(.97f, .96f, .93f, 1f);
    static readonly Color Silver = new Color(.80f, .84f, .88f, 1f);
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

        // 全面フロスト暗幕
        var shade = new GameObject("Backdrop", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        shade.rectTransform.SetParent(stageRoot, false);
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        shade.rectTransform.offsetMin = new Vector2(-400f, -400f);
        shade.rectTransform.offsetMax = new Vector2(400f, 400f);
        shade.color = BackdropCol;

        UiDiagonalRibbon.Create(stageRoot, "FORGE", -295f, 10f, 22);

        // ヘッダーバー（◆ | 魔剣強化  +  所持コインバッジ  +  閉じる[×]）
        var header = Rect("Header", stageRoot, new Vector2(0f, 382f), new Vector2(1420f, 64f));
        var cap = Rect("Title Cap", header, new Vector2(-540f, 0f), new Vector2(300f, 52f));
        ChamferFill(cap, "Fill", Vector2.zero, new Vector2(300f, 52f), 8f, new Color(.06f, .07f, .10f, .92f));
        ChamferOutline(cap, "Rim", Vector2.zero, new Vector2(300f, 52f), 8f, 1.5f, Gold);
        AddIcon(cap, "Dia", new Vector2(-114f, 0f), new Vector2(20f, 20f), UiIconGraphic.Kind.Diamond, 1.6f, Gold);
        Box("Pipe", cap, new Vector2(-84f, 0f), new Vector2(1.5f, 24f), new Color(1f, 1f, 1f, .45f));
        headerTitle = MakeText("Title", cap, new Vector2(20f, 0f), new Vector2(190f, 38f), 24, Ivory, TextAnchor.MiddleLeft, true);

        headerSub = MakeText("Sub", header, new Vector2(-130f, -8f), new Vector2(460f, 28f), 15, Silver, TextAnchor.MiddleLeft, false);
        Box("Rule", header, new Vector2(60f, 2f), new Vector2(840f, 1.3f), new Color(.94f, .90f, .80f, .32f));

        // 所持コイン表示カプセル
        var bank = Rect("Coin Bank", header, new Vector2(490f, 2f), new Vector2(220f, 44f));
        ChamferFill(bank, "Bg", Vector2.zero, new Vector2(220f, 44f), 9f, new Color(.08f, .095f, .13f, .95f));
        ChamferOutline(bank, "Rim", Vector2.zero, new Vector2(220f, 44f), 9f, 1.7f, GoldBright);
        var coinIcon = Rect("Coin Icon", bank, new Vector2(-82f, 0f), new Vector2(26f, 26f)).gameObject.AddComponent<ElementCrestGraphic>();
        coinIcon.shape = ElementCrestGraphic.ShapeKind.CoinEmblem;
        coinIcon.color = GoldBright;
        coinIcon.raycastTarget = false;
        bankCoinText = MakeText("Bank Coins", bank, new Vector2(18f, 0f), new Vector2(150f, 34f), 23, GoldBright, TextAnchor.MiddleRight, true);

        // 閉じる [×] ボタン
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

        // 5つの恒久強化カード（中央に整然と積む）
        var listRoot = Rect("Upgrade Cards", stageRoot, new Vector2(0f, 6f), new Vector2(1260f, 620f));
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
            new Color(1f, .84f, .26f),
            new Color(.34f, .96f, .72f)
        };

        for (int i = 0; i < stats.Length; i++)
        {
            float cy = 236f - i * 116f;
            BuildUpgradeRow(listRoot, stats[i], icons[i], iconCols[i], cy);
        }

        // 上下ナビゲーション接続
        for (int i = 0; i < buyButtons.Count; i++)
        {
            var nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = buyButtons[(i + buyButtons.Count - 1) % buyButtons.Count];
            nav.selectOnDown = buyButtons[(i + 1) % buyButtons.Count];
            nav.selectOnRight = closeBtn;
            buyButtons[i].navigation = nav;
        }

        // フッター
        var footer = Rect("Footer", stageRoot, new Vector2(0f, -404f), new Vector2(1420f, 40f));
        Box("Footer Rule", footer, new Vector2(0f, 18f), new Vector2(1420f, 1f), new Color(.94f, .92f, .86f, .20f));
        footerHint = MakeText("Footer Hint", footer, new Vector2(0f, -2f), new Vector2(1380f, 28f), 14, Silver, TextAnchor.MiddleCenter, false);

        slitWipe = UiSlitWipe.Attach(stageRoot, rootRect, new Color(1f, .96f, .84f, 1f));
        Refresh();
    }

    void BuildUpgradeRow(Transform parent, PermanentUpgrades.Stat stat, ElementCrestGraphic.ShapeKind iconKind, Color iconTint, float y)
    {
        var card = Rect("Forge Card " + stat, parent, new Vector2(0f, y), new Vector2(1240f, 102f));
        cardRects.Add(card);
        ChamferFill(card, "Bg", Vector2.zero, new Vector2(1240f, 102f), 11f, CardFill);
        var cardRim = ChamferOutline(card, "Rim", Vector2.zero, new Vector2(1240f, 102f), 11f, 1.4f, CardBorder);
        Box("Spine", card, new Vector2(-616f, 0f), new Vector2(4f, 76f), iconTint);

        // 左アイコン
        var badge = Rect("Icon Ring", card, new Vector2(-562f, 0f), new Vector2(58f, 58f));
        var ring = badge.gameObject.AddComponent<BattleRingGraphic>();
        ring.thickness = .08f;
        ring.color = new Color(iconTint.r, iconTint.g, iconTint.b, .68f);
        ring.raycastTarget = false;
        var crest = Rect("Crest", badge, Vector2.zero, new Vector2(34f, 34f)).gameObject.AddComponent<ElementCrestGraphic>();
        crest.shape = iconKind;
        crest.color = iconTint;
        crest.raycastTarget = false;

        // 名称＆説明
        var titleLbl = MakeText("Name", card, new Vector2(-330f, 18f), new Vector2(370f, 34f), 22, Ivory, TextAnchor.MiddleLeft, true);
        var descLbl = MakeText("Desc", card, new Vector2(-300f, -18f), new Vector2(430f, 26f), 14, Silver, TextAnchor.MiddleLeft, false);

        // レベルピップ（5段階 ◆◆◆◇◇）＆ 現在→次のボーナス値
        var pips = new ElementCrestGraphic[PermanentUpgrades.MaxLevel];
        for (int p = 0; p < PermanentUpgrades.MaxLevel; p++)
        {
            var pip = Rect("Pip " + p, card, new Vector2(-28f + p * 26f, 18f), new Vector2(16f, 16f)).gameObject.AddComponent<ElementCrestGraphic>();
            pip.shape = ElementCrestGraphic.ShapeKind.DiamondPip;
            pip.raycastTarget = false;
            pips[p] = pip;
        }
        var statLbl = MakeText("Effect", card, new Vector2(88f, -18f), new Vector2(336f, 28f), 16, Celadon, TextAnchor.MiddleLeft, true);

        // 右端：強化ボタン（コスト表示付き）
        var btnRect = Rect("Buy Button", card, new Vector2(462f, 0f), new Vector2(262f, 56f));
        var btnFace = ChamferFill(btnRect, "Face", Vector2.zero, new Vector2(262f, 56f), 10f, Gold);
        btnFace.raycastTarget = true;
        var btnRim = ChamferOutline(btnRect, "Rim", Vector2.zero, new Vector2(262f, 56f), 10f, 1.8f, GoldBright);
        var btnCoin = Rect("Btn Coin", btnRect, new Vector2(-94f, 0f), new Vector2(22f, 22f)).gameObject.AddComponent<ElementCrestGraphic>();
        btnCoin.shape = ElementCrestGraphic.ShapeKind.CoinEmblem;
        btnCoin.raycastTarget = false;
        var btnLbl = MakeText("Btn Label", btnRect, new Vector2(14f, 0f), new Vector2(210f, 38f), 19, InkDark, TextAnchor.MiddleCenter, true);

        var btn = btnRect.gameObject.AddComponent<Button>();
        btn.targetGraphic = btnFace;
        btn.transition = Selectable.Transition.None;
        var motion = btnRect.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = btnFace;
        motion.normal = Gold;
        motion.highlighted = GoldBright;
        motion.hoverScale = 1.04f;
        motion.playSounds = false;
        var shine = UiShine.Attach(card, new Color(1f, .96f, .80f, .32f));

        btn.onClick.AddListener(() =>
        {
            if (PermanentUpgrades.TryBuy(stat))
            {
                UiSfx.Play(UiSfx.Kind.Equip);
                motion.Pop(1.3f);
                shine.Play();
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
            int cost = PermanentUpgrades.GetCost(stat);

            titleLbl.font = UiLanguage.DisplayFont;
            titleLbl.text = PermanentUpgrades.Name(stat);
            descLbl.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
            descLbl.text = PermanentUpgrades.Description(stat);

            for (int p = 0; p < pips.Length; p++)
                pips[p].color = p < lv ? GoldBright : new Color(.32f, .36f, .44f, .65f);

            statLbl.font = UiLanguage.DisplayFont;
            statLbl.text = maxed
                ? UiLanguage.Pick($"Lv.{lv} MAX（{PermanentUpgrades.EffectSummary(stat, lv)}）", $"Lv.{lv} MAX ({PermanentUpgrades.EffectSummary(stat, lv)})")
                : $"Lv.{lv}  {PermanentUpgrades.EffectSummary(stat, lv)}  →  {PermanentUpgrades.EffectSummary(stat, lv + 1)}";

            btnCoin.gameObject.SetActive(!maxed);
            btnLbl.font = UiLanguage.DisplayFont;
            if (maxed)
            {
                motion.normal = new Color(.14f, .24f, .22f, .90f);
                motion.highlighted = new Color(.18f, .30f, .28f, .95f);
                btnRim.color = Celadon;
                btnLbl.color = Celadon;
                btnLbl.text = UiLanguage.Pick("★ 強化完了", "★ MAXED");
            }
            else if (canBuy)
            {
                motion.normal = Gold;
                motion.highlighted = GoldBright;
                btnRim.color = new Color(1f, .96f, .82f, .95f);
                btnCoin.color = InkDark;
                btnLbl.color = InkDark;
                btnLbl.text = UiLanguage.Pick($"強化する  {cost}", $"UPGRADE  {cost}");
            }
            else
            {
                motion.normal = new Color(.14f, .16f, .21f, .86f);
                motion.highlighted = new Color(.18f, .20f, .26f, .92f);
                btnRim.color = new Color(.48f, .52f, .58f, .45f);
                btnCoin.color = Gold;
                btnLbl.color = Silver;
                btnLbl.text = UiLanguage.Pick($"コイン不足  {cost}", $"NEED  {cost}");
            }
            btnFace.color = motion.normal;
            btnRim.SetVerticesDirty();
            cardRim.color = maxed ? new Color(.46f, .92f, .80f, .58f) : (canBuy ? new Color(.92f, .79f, .48f, .62f) : CardBorder);
            cardRim.SetVerticesDirty();
        });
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
            UiMotion.StaggerIn(cardRects, 0f, .035f, _ => new Vector2(46f, 0f), .26f, false);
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
        headerSub.text = UiLanguage.Pick("獲得コインで基礎能力を恒久強化（全ステージ・エンドレス共通）",
                                         "Spend collected coins for permanent upgrades across all runs");
        bankCoinText.font = UiLanguage.DisplayFont;
        bankCoinText.text = PermanentUpgrades.BankCoins.ToString("N0");
        footerHint.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
        footerHint.text = UiLanguage.Pick("↑ ↓：項目選択　　Enter / ×：強化購入　　Esc / ○：出撃準備へ戻る",
                                          "↑ ↓: Select   Enter / Cross: Upgrade   Esc / Circle: Return to Lobby");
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
