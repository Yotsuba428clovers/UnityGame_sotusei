using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 出撃準備画面：左に戦場サムネイルと敵特徴、中央に魔剣を構えた主人公と背景余白、右に2属性紋章ビルドと反応予習、右下に出撃
public sealed class BattleLobby : MonoBehaviour
{
    static readonly Color SlateDark = new Color(.045f, .070f, .115f, .86f);
    static readonly Color SlateSoft = new Color(.065f, .100f, .155f, .78f);
    static readonly Color SlateQuiet = new Color(.075f, .110f, .165f, .72f);
    static readonly Color Gold = new Color(.90f, .76f, .44f, 1f);
    static readonly Color GoldBright = new Color(.98f, .88f, .56f, 1f);
    static readonly Color GoldDim = new Color(.66f, .56f, .34f, .55f);
    static readonly Color Celadon = new Color(.46f, .92f, .80f, 1f);
    static readonly Color Ivory = new Color(.96f, .95f, .90f, 1f);
    static readonly Color Silver = new Color(.78f, .84f, .88f, 1f);
    static readonly Color Muted = new Color(.58f, .67f, .73f, 1f);
    static readonly Color Obsidian = new Color(.04f, .06f, .10f, 1f);

    readonly List<Action> refreshCallbacks = new List<Action>();

    // 操作ボタン群
    readonly Button[] stageButtons = new Button[2];
    readonly Image[] stagePhotos = new Image[2];
    readonly ElementCrestGraphic[] stageBorders = new ElementCrestGraphic[2];
    readonly GameObject[] stageSelectedMarkers = new GameObject[2];

    readonly Button[] modeButtons = new Button[2];
    readonly ElementCrestGraphic[] modeBorders = new ElementCrestGraphic[2];

    readonly Button[] socketButtons = new Button[2];
    readonly ElementCrestGraphic[] socketFrames = new ElementCrestGraphic[2];
    readonly ElementCrestGraphic[] socketCrests = new ElementCrestGraphic[2];
    readonly BattleRingGraphic[] socketRings = new BattleRingGraphic[2];
    readonly Image[] socketActiveBadges = new Image[2];

    readonly Button[] elementButtons = new Button[4];
    readonly ElementCrestGraphic[] elementBorders = new ElementCrestGraphic[4];
    readonly ElementCrestGraphic[] elementIcons = new ElementCrestGraphic[4];

    Button recommendedButton;
    ElementCrestGraphic recommendedBorder;
    ElementCrestGraphic recStageIcon1, recStageIcon2;

    Button backButton;
    Button forgeButton;
    Button deployButton;
    RectTransform deploySeal;
    BladeForgeShop forgeShop;
    public bool ShopOpen => forgeShop != null && forgeShop.IsOpen;

    // 反応プレビュー群
    readonly GameObject[] reactionCards = new GameObject[4];
    readonly ElementCrestGraphic[] reactionFromIcons = new ElementCrestGraphic[4];
    readonly ElementCrestGraphic[] reactionToIcons = new ElementCrestGraphic[4];
    readonly Image[] reactionAccents = new Image[4];
    GameObject focusBonusCard;
    ElementCrestGraphic focusBonusCrest;
    ElementCrestGraphic focusBonusBorder;

    CanvasGroup lobbyGroup;
    BattleStage stage;
    BattleMode mode;
    Element first, second;
    int activeSlot;
    SceneFlowUI flow;
    Font latinFont;

    public void Build(SceneFlowUI owner)
    {
        flow = owner;
        latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        lobbyGroup = gameObject.AddComponent<CanvasGroup>();

        // 中央の主人公と空・遺構を開放したまま、左右の端のみ柔らかいグラデーションで文字視認性を確保
        EdgeVignette("Left Vignette", -520f, 560f, true, new Color(.02f, .035f, .07f, .76f));
        EdgeVignette("Right Vignette", 495f, 610f, false, new Color(.02f, .035f, .07f, .80f));

        BuildLeftBattlefieldColumn();
        BuildCenterCaption();
        BuildRightLoadoutColumn();
        BuildBottomActionRow();

        gameObject.SetActive(false);
    }

    void BuildLeftBattlefieldColumn()
    {
        // 左上部：出撃準備タイトルと金線
        Pip(transform, "Header Pip", -750f, 404f, 12f, Gold);
        DisplayLabel(transform, "Lobby Heading", -502f, 404f, 468f, 42f, 32, Ivory,
            () => L("出撃準備", "BATTLE PREPARATION"));
        Box(transform, "Header Gold Rule", -546f, 376f, 416f, 2f, GoldDim);

        BodyLabel(transform, "Stage Section Heading", -514f, 350f, 480f, 26f, 17, Gold,
            () => L("戦場を選択", "SELECT BATTLEFIELD"));

        // 2つの戦場サムネイルカード（草原遺構 / 雷嵐の城塞）
        Sprite meadowSprite = LoadStageSprite("UI/StageThumb_Meadow");
        Sprite stormSprite = LoadStageSprite("UI/StageThumb_Storm");

        for (int i = 0; i < 2; i++)
        {
            BattleStage option = (BattleStage)i;
            float cy = 258f - i * 150f; // +258 と +108
            stageButtons[i] = BuildStageCard(option, -514f, cy, 484f, 136f, i == 0 ? meadowSprite : stormSprite, i);
        }

        // 選択中戦場の詳細コールアウト（均一な箱で囲まず、左の金柱ラインと薄いシェードで構成）
        var infoRoot = Rect(transform, "Selected Stage Callout", -514f, -88f, 484f, 206f);
        ChamferFill(infoRoot, "Info Shade", 0f, 0f, 484f, 206f, 10f, new Color(.04f, .065f, .11f, .70f));
        Box(infoRoot, "Info Left Gold Spine", -239f, 24f, 3f, 138f, Gold);
        Box(infoRoot, "Info Top Hairline", 0f, 102f, 484f, 1.5f, GoldDim);

        DisplayLabel(infoRoot, "Selected Stage Name", -104f, 74f, 244f, 32f, 22, GoldBright,
            () => "▸ " + StageName(stage));

        // 推奨属性アイコン表示
        BodyLabel(infoRoot, "Rec Tag", 64f, 74f, 88f, 28f, 15, Celadon,
            () => L("推奨属性", "REC."), TextAnchor.MiddleRight);
        recStageIcon1 = CrestIcon(infoRoot, "Rec Icon 1", 128f, 74f, 22f, Element.Fire);
        BodyLabel(infoRoot, "Rec Dot", 148f, 74f, 18f, 24f, 16, Gold, () => "×", TextAnchor.MiddleCenter);
        recStageIcon2 = CrestIcon(infoRoot, "Rec Icon 2", 168f, 74f, 22f, Element.Wind);
        BodyLabel(infoRoot, "Rec Text", 208f, 74f, 58f, 28f, 15, Ivory,
            () => ElementShortName(BattleLoadout.RecommendedPrimary(stage)) + "·" + ElementShortName(BattleLoadout.RecommendedSecondary(stage)),
            TextAnchor.MiddleLeft);

        // 敵の特徴（装備を選ぶ理由）
        BodyLabel(infoRoot, "Enemy Traits", 6f, 14f, 452f, 74f, 17, Ivory, StageDetails);

        // 副操作（Tier 2）：推奨属性を装備ボタン
        recommendedButton = BuildChamferButton(
            infoRoot, "Equip Recommended", 0f, -68f, 454f, 46f, 10f,
            new Color(.08f, .21f, .24f, .92f), new Color(.14f, .34f, .37f, .98f),
            Celadon, 1.8f, out recommendedBorder,
            ApplyRecommended);
        recommendedButton.GetComponent<MenuButtonMotion>().clickSound = UiSfx.Kind.Equip;
        DisplayLabel(recommendedButton.transform, "Rec Button Label", 0f, 0f, 424f, 40f, 19, Ivory,
            () =>
            {
                Element r1 = BattleLoadout.RecommendedPrimary(stage);
                Element r2 = BattleLoadout.RecommendedSecondary(stage);
                bool matched = first == r1 && second == r2;
                string pair = ElementName(r1) + " · " + ElementName(r2);
                return matched
                    ? L($"✓ 推奨属性を装備中（{pair}）", $"✓ Recommended Equipped ({pair})")
                    : L($"✦ 推奨属性を装備（{pair}）", $"✦ Equip Recommended ({pair})");
            }, TextAnchor.MiddleCenter);

        // 出撃モード切替（通常戦 4波＋ボス / ∞ エンドレス 周囲360°無限スポーン）
        BodyLabel(transform, "Mode Section Heading", -514f, -214f, 480f, 24f, 16, Gold,
            () => L("出撃モード", "BATTLE MODE"));
        for (int m = 0; m < 2; m++)
        {
            BattleMode option = (BattleMode)m;
            float mx = m == 0 ? -638f : -390f;
            modeButtons[m] = BuildChamferButton(
                transform, "Mode " + option, mx, -258f, 236f, 52f, 10f,
                SlateSoft, new Color(.14f, .22f, .32f, .95f),
                GoldDim, 1.8f, out modeBorders[m],
                () => { mode = option; Refresh(); });
            modeButtons[m].GetComponent<MenuButtonMotion>().clickSound = UiSfx.Kind.Tab;
            DisplayLabel(modeButtons[m].transform, "Mode Label", 0f, 7f, 214f, 26f, 18, Ivory,
                () => option == BattleMode.Endless
                    ? L("∞ エンドレス", "∞ ENDLESS")
                    : L("通常戦", "STANDARD"),
                TextAnchor.MiddleCenter);
            BodyLabel(modeButtons[m].transform, "Mode Sub", 0f, -15f, 214f, 20f, 12, Silver,
                () => option == BattleMode.Endless
                    ? L("周囲360°から無限出現", "360° Infinite Ambush")
                    : L("全4波＋ボス討伐", "4 Waves + Boss"),
                TextAnchor.MiddleCenter);
        }
    }

    Button BuildStageCard(BattleStage option, float x, float y, float w, float h, Sprite photo, int index)
    {
        var root = Rect(transform, "Stage Card " + option, x, y, w, h);
        var hit = ChamferFill(root, "Card Base", 0f, 0f, w, h, 12f, SlateDark);
        hit.raycastTarget = true;

        // 実景観サムネイル
        var maskGo = new GameObject("Photo Mask", typeof(RectTransform), typeof(RectMask2D));
        var maskRect = maskGo.GetComponent<RectTransform>();
        maskRect.SetParent(root, false);
        maskRect.sizeDelta = new Vector2(w - 8f, h - 8f);

        var photoImg = new GameObject("Thumbnail", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        photoImg.rectTransform.SetParent(maskRect, false);
        photoImg.rectTransform.sizeDelta = new Vector2(w - 8f, h - 8f);
        photoImg.raycastTarget = false;
        if (photo != null)
        {
            photoImg.sprite = photo;
            photoImg.preserveAspect = false;
        }
        else
        {
            photoImg.color = option == BattleStage.Storm
                ? new Color(.16f, .18f, .38f, 1f) : new Color(.22f, .44f, .38f, 1f);
        }
        stagePhotos[index] = photoImg;

        // サムネイル下部の文字読みやすさ用シェード
        Box(maskRect, "Bottom Shade", 0f, -38f, w - 8f, 54f, new Color(.02f, .04f, .08f, .78f));
        Box(maskRect, "Top Tag Pill", -178f, 44f, 102f, 26f, new Color(.03f, .05f, .09f, .82f));
        BodyLabel(maskRect, "Difficulty Tag", -178f, 44f, 94f, 24f, 14,
            option == BattleStage.Storm ? new Color(1f, .76f, .42f) : Celadon,
            () => option == BattleStage.Storm ? L("上級戦場", "HARD") : L("標準戦場", "STANDARD"),
            TextAnchor.MiddleCenter);

        DisplayLabel(maskRect, "Stage Title", -58f, -38f, 326f, 36f, 24, Ivory, () => StageName(option));

        // 右下に推奨2属性の小紋章
        Element recA = BattleLoadout.RecommendedPrimary(option);
        Element recB = BattleLoadout.RecommendedSecondary(option);
        Box(maskRect, "Mini Rec Backing", 174f, -38f, 98f, 30f, new Color(.03f, .05f, .09f, .80f));
        CrestIcon(maskRect, "Mini Rec 1", 150f, -38f, 19f, recA).color = ElementUtil.GetColor(recA);
        BodyLabel(maskRect, "Mini Cross", 174f, -38f, 16f, 22f, 13, Silver, () => "·", TextAnchor.MiddleCenter);
        CrestIcon(maskRect, "Mini Rec 2", 198f, -38f, 19f, recB).color = ElementUtil.GetColor(recB);

        var border = ChamferOutline(root, "Border", 0f, 0f, w, h, 12f, 2.4f, Gold);
        stageBorders[index] = border;

        var marker = Rect(root, "Selected Spire", -w * .5f + 5f, 0f, 10f, 54f).gameObject;
        Pip(marker.transform, "Diamond", 0f, 0f, 14f, GoldBright);
        stageSelectedMarkers[index] = marker;

        var focus = BuildFocusBrackets(root, w + 8f, h + 8f);
        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = hit;
        button.transition = Selectable.Transition.None;
        var motion = root.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = hit;
        motion.normal = SlateDark;
        motion.highlighted = new Color(.10f, .16f, .24f, .95f);
        motion.focusFrame = focus;
        motion.hoverScale = 1.018f;
        motion.clickSound = UiSfx.Kind.Tab;
        button.onClick.AddListener(() =>
        {
            stage = option;
            TitleShowcaseStage.Instance?.SetStageAtmosphere(stage);
            Refresh();
        });
        return button;
    }

    void BuildCenterCaption()
    {
        // 中央はキャラクターの全身シルエットと背景の空・遺構を遮らない余白として開放する
    }

    void BuildRightLoadoutColumn()
    {
        Pip(transform, "Build Pip", 224f, 404f, 12f, Gold);
        DisplayLabel(transform, "Build Heading", 498f, 404f, 520f, 38f, 26, Ivory,
            () => L("魔剣の紋章ビルド", "BLADE CREST LOADOUT"));
        BodyLabel(transform, "Build Subtitle", 488f, 372f, 544f, 24f, 15, Silver,
            () => L("装着枠を選び、4属性から魔剣に宿す（同属性の2枠装備も可）",
                    "Choose a crest socket, then imbue from 4 elements (duplicates allowed)"));

        // 二つの紋章ソケットを繋ぐ魔剣の金装飾ブリッジ
        Box(transform, "Sword Spine Bridge", 488f, 298f, 120f, 3f, Gold);
        Pip(transform, "Bridge Gem", 488f, 298f, 14f, GoldBright);

        for (int s = 0; s < 2; s++)
        {
            int slotIndex = s;
            float sx = s == 0 ? 344f : 632f;
            socketButtons[s] = BuildWeaponSocket(slotIndex, sx, 298f, 252f, 112f);
        }

        // 4属性パレット（炎・氷・雷・風：それぞれ固有の色とシンボル形状）
        for (int i = 0; i < 4; i++)
        {
            Element elem = (Element)i;
            float ex = 279f + i * 139.3f; // 279, 418.3, 557.6, 697
            elementButtons[i] = BuildElementGemButton(elem, i, ex, 180f, 128f, 84f);
        }

        // 反応プレビュー見出し（左右のラベル矩形が重ならないよう余白を確保）
        Box(transform, "Reaction Top Rule", 488f, 122f, 544f, 1.5f, GoldDim);
        DisplayLabel(transform, "Reaction Heading", 340f, 102f, 248f, 28f, 20, GoldBright,
            () => L("発動できる属性反応", "ELEMENTAL REACTIONS"));
        BodyLabel(transform, "Reaction Rule Hint", 622f, 102f, 276f, 26f, 14, Celadon,
            () => L("4秒以内に2撃・当てる順で変化", "2 hits within 4s · Order matters"),
            TextAnchor.MiddleRight);

        // 4枚の反応プレビューカード（異属性時は上2枚が順撃/逆撃、下2枚が同属性連撃）
        float[] cardY = { 46f, -34f, -114f, -184f };
        float[] cardH = { 72f, 72f, 62f, 62f };
        for (int i = 0; i < 4; i++)
            BuildReactionCard(i, 488f, cardY[i], 544f, cardH[i]);

        // 同属性2枠装備時の「反応の直接追加ダメージ＋35%」特化カード
        BuildFocusBonusCard(488f, -60f, 544f, 106f);
    }

    Button BuildWeaponSocket(int slotIndex, float x, float y, float w, float h)
    {
        var root = Rect(transform, "Crest Socket " + (slotIndex + 1), x, y, w, h);
        var face = ChamferFill(root, "Socket Face", 0f, 0f, w, h, 14f, SlateDark);
        face.raycastTarget = true;

        // 左側：二重紋章メダリオンと属性シンボル
        var outerSeal = new GameObject("Medallion Seal", typeof(RectTransform), typeof(ElementCrestGraphic)).GetComponent<ElementCrestGraphic>();
        outerSeal.rectTransform.SetParent(root, false);
        outerSeal.rectTransform.anchoredPosition = new Vector2(-72f, -2f);
        outerSeal.rectTransform.sizeDelta = new Vector2(82f, 82f);
        outerSeal.shape = ElementCrestGraphic.ShapeKind.MedallionSeal;
        outerSeal.stroke = 1.6f;
        outerSeal.color = GoldDim;
        outerSeal.raycastTarget = false;

        var ring = new GameObject("Socket Ring", typeof(RectTransform), typeof(BattleRingGraphic)).GetComponent<BattleRingGraphic>();
        ring.rectTransform.SetParent(root, false);
        ring.rectTransform.anchoredPosition = new Vector2(-72f, -2f);
        ring.rectTransform.sizeDelta = new Vector2(68f, 68f);
        ring.thickness = .09f;
        ring.raycastTarget = false;
        socketRings[slotIndex] = ring;

        socketCrests[slotIndex] = CrestIcon(root, "Equipped Crest", -72f, -2f, 42f, Element.Fire);

        // 右側：選択中バッジ＋属性名＋キー表記
        var badge = Box(root, "Active Slot Pill", 38f, 31f, 134f, 24f, Gold);
        socketActiveBadges[slotIndex] = badge;
        BodyLabel(root, "Slot State Label", 38f, 31f, 128f, 22f, 14, Obsidian,
            () => activeSlot == slotIndex
                ? L("▼ 変更中の枠", "▼ EDITING")
                : (slotIndex == 0 ? L("第1紋章枠", "CREST 1") : L("第2紋章枠", "CREST 2")),
            TextAnchor.MiddleCenter);

        // バッジ非選択時の文字色を切り替えられるよう参照更新
        var stateText = root.Find("Slot State Label").GetComponent<Text>();
        refreshCallbacks.Add(() => stateText.color = activeSlot == slotIndex ? Obsidian : Silver);

        DisplayLabel(root, "Equipped Element Name", 40f, -2f, 136f, 34f, 25, Ivory,
            () => ElementName(slotIndex == 0 ? first : second));
        BodyLabel(root, "Combat Key Label", 40f, -33f, 136f, 22f, 14, Muted,
            () => slotIndex == 0 ? L("属性切替：L1（Q）", "Switch: L1 (Q)") : L("属性切替：R1（E）", "Switch: R1 (E)"));

        socketFrames[slotIndex] = ChamferOutline(root, "Socket Outline", 0f, 0f, w, h, 14f, 2.6f, Gold);
        var focus = BuildFocusBrackets(root, w + 8f, h + 8f);

        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.transition = Selectable.Transition.None;
        var motion = root.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = face;
        motion.normal = SlateDark;
        motion.highlighted = new Color(.11f, .17f, .26f, .96f);
        motion.focusFrame = focus;
        motion.clickSound = UiSfx.Kind.Tab;
        motion.onSelected = () =>
        {
            if (activeSlot != slotIndex)
            {
                activeSlot = slotIndex;
                Refresh();
            }
        };
        button.onClick.AddListener(() =>
        {
            activeSlot = slotIndex;
            Refresh();
            // キーボード・パッド決定時はそのまま属性パレットへフォーカスを送ると素早く組める
            Element current = slotIndex == 0 ? first : second;
            if (Pointer.current == null || !Pointer.current.press.wasReleasedThisFrame)
                elementButtons[(int)current].Select();
        });
        return button;
    }

    Button BuildElementGemButton(Element element, int index, float x, float y, float w, float h)
    {
        var root = Rect(transform, "Element Option " + element, x, y, w, h);
        var face = ChamferFill(root, "Gem Face", 0f, 0f, w, h, 10f, SlateSoft);
        face.raycastTarget = true;

        Color elemColor = ElementUtil.GetColor(element);
        elementIcons[index] = CrestIcon(root, "Symbol", -34f, 8f, 34f, element);
        elementIcons[index].color = elemColor;

        DisplayLabel(root, "Name", 18f, 8f, 74f, 34f, 21, Ivory, () => ElementShortName(element), TextAnchor.MiddleCenter);

        var statusText = BodyLabel(root, "Equipped Badge", 0f, -25f, w - 12f, 22f, 13, Silver,
            () =>
            {
                bool in1 = first == element;
                bool in2 = second == element;
                if (in1 && in2) return L("★ 第1・第2 装備中", "★ SLOT 1 & 2");
                if (in1) return L("● 第1枠に装備", "● IN SLOT 1");
                if (in2) return L("● 第2枠に装備", "● IN SLOT 2");
                return L("装着する", "IMBUE");
            }, TextAnchor.MiddleCenter);
        refreshCallbacks.Add(() =>
        {
            bool equipped = first == element || second == element;
            statusText.color = equipped ? Color.Lerp(elemColor, Color.white, .35f) : Muted;
        });

        elementBorders[index] = ChamferOutline(root, "Gem Outline", 0f, 0f, w, h, 10f, 2.2f, elemColor);
        var focus = BuildFocusBrackets(root, w + 8f, h + 8f);

        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.transition = Selectable.Transition.None;
        var motion = root.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = face;
        motion.normal = SlateSoft;
        motion.highlighted = Color.Lerp(SlateSoft, elemColor, .28f);
        motion.focusFrame = focus;
        motion.clickSound = UiSfx.Kind.Equip;
        button.onClick.AddListener(() => EquipElementInActiveSlot(element));
        return button;
    }

    void BuildReactionCard(int index, float x, float y, float w, float h)
    {
        bool crossOrder = index < 2;
        var root = Rect(transform, "Reaction Card " + index, x, y, w, h);
        reactionCards[index] = root.gameObject;

        ChamferFill(root, "Card Backing", 0f, 0f, w, h, 8f,
            crossOrder ? new Color(.055f, .090f, .145f, .88f) : new Color(.045f, .072f, .118f, .76f));
        ChamferOutline(root, "Card Rim", 0f, 0f, w, h, 8f, 1.3f,
            crossOrder ? new Color(.88f, .75f, .44f, .45f) : new Color(.45f, .56f, .64f, .28f));

        reactionAccents[index] = Box(root, "Order Accent Bar", -w * .5f + 3f, 0f, 4f, h - 12f, Gold);

        float topY = crossOrder ? 15f : 13f;
        float botY = crossOrder ? -17f : -14f;

        // 攻撃順タグ（1→2 / 2→1 / 同属性）
        Box(root, "Order Tag Bg", -222f, topY, 68f, 22f, new Color(.09f, .14f, .22f, .95f));
        BodyLabel(root, "Order Tag", -222f, topY, 64f, 20f, 13, crossOrder ? GoldBright : Muted,
            () =>
            {
                if (first == second) return L("連撃", "CHAIN");
                if (index == 0) return L("順 1→2", "1 → 2");
                if (index == 1) return L("逆 2→1", "2 → 1");
                return index == 2 ? L("同 1→1", "1 → 1") : L("同 2→2", "2 → 2");
            }, TextAnchor.MiddleCenter);

        // [アイコン] 属性 → [アイコン] 属性   反応名
        reactionFromIcons[index] = CrestIcon(root, "From Icon", -166f, topY, crossOrder ? 22f : 19f, Element.Fire);
        BodyLabel(root, "From Name", -132f, topY, 46f, 26f, crossOrder ? 17 : 15, Ivory,
            () => { ReactionPair(index, out var from, out _); return ElementShortName(from); }, TextAnchor.MiddleLeft);

        var arrow = new GameObject("Arrow", typeof(RectTransform), typeof(ElementCrestGraphic)).GetComponent<ElementCrestGraphic>();
        arrow.rectTransform.SetParent(root, false);
        arrow.rectTransform.anchoredPosition = new Vector2(-94f, topY);
        arrow.rectTransform.sizeDelta = new Vector2(22f, 13f);
        arrow.shape = ElementCrestGraphic.ShapeKind.ArrowRight;
        arrow.color = GoldBright;
        arrow.raycastTarget = false;

        reactionToIcons[index] = CrestIcon(root, "To Icon", -66f, topY, crossOrder ? 22f : 19f, Element.Wind);
        BodyLabel(root, "To Name", -32f, topY, 46f, 26f, crossOrder ? 17 : 15, Ivory,
            () => { ReactionPair(index, out _, out var to); return ElementShortName(to); }, TextAnchor.MiddleLeft);

        DisplayLabel(root, "Reaction Title", 136f, topY, 256f, 30f, crossOrder ? 22 : 19,
            crossOrder ? GoldBright : Ivory,
            () => { ReactionPair(index, out var from, out var to); return ElementReactions.Name(from, to); });

        BodyLabel(root, "Reaction Description", 6f, botY, w - 34f, 28f, crossOrder ? 16 : 15, Silver,
            () => { ReactionPair(index, out var from, out var to); return ElementReactions.Description(from, to); });
    }

    void BuildFocusBonusCard(float x, float y, float w, float h)
    {
        var root = Rect(transform, "Focused Build Bonus", x, y, w, h);
        focusBonusCard = root.gameObject;

        ChamferFill(root, "Focus Bg", 0f, 0f, w, h, 12f, new Color(.07f, .14f, .19f, .92f));
        focusBonusBorder = ChamferOutline(root, "Focus Rim", 0f, 0f, w, h, 12f, 2.2f, GoldBright);

        var ring = new GameObject("Focus Ring", typeof(RectTransform), typeof(BattleRingGraphic)).GetComponent<BattleRingGraphic>();
        ring.rectTransform.SetParent(root, false);
        ring.rectTransform.anchoredPosition = new Vector2(-212f, 0f);
        ring.rectTransform.sizeDelta = new Vector2(68f, 68f);
        ring.thickness = .08f;
        ring.color = GoldDim;
        ring.raycastTarget = false;

        focusBonusCrest = CrestIcon(root, "Focus Crest", -212f, 0f, 44f, Element.Fire);

        int bonusPct = Mathf.RoundToInt((BattleLoadout.FocusedReactionMultiplier - 1f) * 100f);
        DisplayLabel(root, "Focus Heading", 32f, 20f, 412f, 32f, 22, GoldBright,
            () => L("単属性特化ボーナス", "SINGLE-ELEMENT FOCUS"));
        DisplayLabel(root, "Focus Multiplier", 32f, -16f, 412f, 34f, 21, Celadon,
            () => L($"反応の直接追加ダメージ＋{bonusPct}%", $"Reaction Direct Bonus Damage +{bonusPct}%"));
    }

    void BuildBottomActionRow()
    {
        // 補助操作（Tier 3）：左下「戻る」
        ElementCrestGraphic unusedBackBorder;
        backButton = BuildChamferButton(
            transform, "Back To Title", -660f, -384f, 192f, 52f, 10f,
            SlateQuiet, new Color(.13f, .19f, .27f, .92f),
            new Color(.55f, .64f, .70f, .55f), 1.4f, out unusedBackBorder,
            () => flow.CloseLobby());
        backButton.GetComponent<MenuButtonMotion>().clickSound = UiSfx.Kind.Back;
        BodyLabel(backButton.transform, "Back Label", 0f, 0f, 172f, 42f, 18, Silver,
            () => L("← 戻る", "← Back"), TextAnchor.MiddleCenter);

        // 恒久強化ショップ：「✦ 魔剣強化」＋ 所持コインバッジ（左下余白に整然と配置）
        ElementCrestGraphic unusedForgeBorder;
        forgeButton = BuildChamferButton(
            transform, "Open Blade Forge", -406f, -384f, 286f, 52f, 10f,
            new Color(.11f, .15f, .22f, .92f), new Color(.22f, .24f, .18f, .98f),
            Gold, 1.8f, out unusedForgeBorder,
            OpenForgeShop);
        forgeButton.GetComponent<MenuButtonMotion>().clickSound = UiSfx.Kind.Tab;
        var forgeCoinIcon = Rect(forgeButton.transform, "Forge Coin Icon", 62f, 0f, 20f, 20f).gameObject.AddComponent<ElementCrestGraphic>();
        forgeCoinIcon.shape = ElementCrestGraphic.ShapeKind.CoinEmblem;
        forgeCoinIcon.color = GoldBright;
        forgeCoinIcon.raycastTarget = false;
        DisplayLabel(forgeButton.transform, "Forge Label", -48f, 0f, 168f, 38f, 18, Ivory,
            () => L("✦ 魔剣強化", "✦ BLADE FORGE"), TextAnchor.MiddleLeft);
        DisplayLabel(forgeButton.transform, "Forge Coins", 104f, 0f, 64f, 34f, 17, GoldBright,
            () => PermanentUpgrades.BankCoins.ToString("N0"), TextAnchor.MiddleRight);

        // 購入可能な恒久強化があるときは右上に「強化可!」バッジを表示
        var forgeBadge = Rect(forgeButton.transform, "Forge Ready Badge", 112f, 24f, 84f, 22f);
        ChamferFill(forgeBadge, "Badge Bg", 0f, 0f, 84f, 22f, 5f, Celadon);
        DisplayLabel(forgeBadge, "Badge Label", 0f, 0f, 78f, 20f, 12, Obsidian,
            () => L("強化可!", "READY!"), TextAnchor.MiddleCenter);
        refreshCallbacks.Add(() => forgeBadge.gameObject.SetActive(PermanentUpgrades.HasAnyAffordable()));

        // 主操作（Tier 1）：右下「出撃」大型黄金紋章ボタン
        ElementCrestGraphic deployOuter;
        deployButton = BuildChamferButton(
            transform, "Deploy Sortie", 576f, -376f, 368f, 84f, 16f,
            Gold, GoldBright,
            new Color(1f, .96f, .78f, .95f), 2.6f, out deployOuter,
            () => flow.Deploy(stage, first, second, mode));
        UiShine.Attach((RectTransform)deployButton.transform, new Color(1f, .99f, .88f, .44f), 3.4f);

        // 出撃ボタン内側の二重飾り枠と回転太陽紋章
        ChamferOutline(deployButton.transform, "Inner Filigree", 0f, 0f, 354f, 70f, 12f, 1.3f, new Color(.22f, .15f, .04f, .45f));
        var seal = new GameObject("Sortie Seal", typeof(RectTransform), typeof(ElementCrestGraphic)).GetComponent<ElementCrestGraphic>();
        seal.rectTransform.SetParent(deployButton.transform, false);
        seal.rectTransform.anchoredPosition = new Vector2(-132f, 0f);
        seal.rectTransform.sizeDelta = new Vector2(46f, 46f);
        seal.shape = ElementCrestGraphic.ShapeKind.MedallionSeal;
        seal.stroke = 2f;
        seal.color = Obsidian;
        seal.raycastTarget = false;
        deploySeal = seal.rectTransform;

        DisplayLabel(deployButton.transform, "Deploy Main Label", 6f, 8f, 224f, 44f, 34, Obsidian,
            () => L("出 撃", "DEPLOY"), TextAnchor.MiddleCenter);
        BodyLabel(deployButton.transform, "Deploy Sub Label", 6f, -22f, 256f, 22f, 14, new Color(.14f, .10f, .04f, .88f),
            () => StageName(stage) + (mode == BattleMode.Endless ? L(" · ∞エンドレス", " · ∞Endless") : "") + " · " + ElementShortName(first) + "×" + ElementShortName(second),
            TextAnchor.MiddleCenter);
        DisplayLabel(deployButton.transform, "Deploy Chevron", 148f, 0f, 32f, 40f, 24, Obsidian,
            () => "▶", TextAnchor.MiddleCenter);
    }

    public void Open()
    {
        stage = BattleLoadout.SelectedStage;
        mode = BattleLoadout.SelectedMode;
        first = BattleLoadout.Primary;
        second = BattleLoadout.Secondary;
        activeSlot = 0;

        gameObject.SetActive(true);
        if (lobbyGroup != null)
        {
            lobbyGroup.interactable = true;
            lobbyGroup.blocksRaycasts = true;
        }
        TitleShowcaseStage.Instance?.SetLobbyMode(true, stage);
        TitleShowcaseStage.Instance?.ApplyLoadoutVisuals(first, second, false);
        Refresh();
        UiSfx.Suppress(.32f);
        stageButtons[(int)stage].Select();
        PlayLobbyStaggerIn();
        StartCoroutine(FadeInLobby());
    }

    void PlayLobbyStaggerIn()
    {
        var items = new List<RectTransform>();
        foreach (var child in UiMotion.Children(transform, true))
        {
            if (child.name.IndexOf("Vignette", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            items.Add(child);
        }
        UiMotion.StaggerIn(items, .02f, .022f, r => UiMotion.SideOffset(r, 56f), .32f, true);
    }

    void AnimateReactionRefresh()
    {
        var list = new List<RectTransform>();
        for (int i = 0; i < reactionCards.Length; i++)
            if (reactionCards[i] != null && reactionCards[i].activeSelf)
                list.Add((RectTransform)reactionCards[i].transform);
        if (focusBonusCard != null && focusBonusCard.activeSelf)
            list.Add((RectTransform)focusBonusCard.transform);
        UiMotion.StaggerIn(list, 0f, .03f, _ => new Vector2(28f, 0f), .22f, false);
    }

    IEnumerator FadeInLobby()
    {
        if (lobbyGroup == null) yield break;
        lobbyGroup.alpha = 0f;
        for (float t = 0f; t < .18f; t += Time.unscaledDeltaTime)
        {
            lobbyGroup.alpha = Mathf.Clamp01(t / .18f);
            yield return null;
        }
        lobbyGroup.alpha = 1f;
    }

    void OpenForgeShop()
    {
        if (ShopOpen) return;
        if (forgeShop == null)
        {
            forgeShop = BladeForgeShop.Create(transform, () =>
            {
                Refresh();
                if (forgeButton != null) forgeButton.Select();
            });
        }
        forgeShop.Open();
    }

    void Update()
    {
        if (SettingsMenu.IsOpen || ShopOpen) return;

        if (deploySeal != null)
            deploySeal.localEulerAngles = new Vector3(0f, 0f, -Time.unscaledTime * 14f);

        // キーボード Q/E または ゲームパッド L1/R1 でも装着する第1枠・第2枠を即座に切り替え可能にする
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        bool slot1Shortcut = (kb != null && kb.qKey.wasPressedThisFrame) || (pad != null && pad.leftShoulder.wasPressedThisFrame);
        bool slot2Shortcut = (kb != null && kb.eKey.wasPressedThisFrame) || (pad != null && pad.rightShoulder.wasPressedThisFrame);
        if (slot1Shortcut && activeSlot != 0)
        {
            activeSlot = 0;
            UiSfx.Play(UiSfx.Kind.Tab);
            socketButtons[0].GetComponent<MenuButtonMotion>()?.Pop(1f);
            Refresh();
        }
        else if (slot2Shortcut && activeSlot != 1)
        {
            activeSlot = 1;
            UiSfx.Play(UiSfx.Kind.Tab);
            socketButtons[1].GetComponent<MenuButtonMotion>()?.Pop(1f);
            Refresh();
        }
    }

    void EquipElementInActiveSlot(Element element)
    {
        if (activeSlot == 0) first = element;
        else second = element;
        TitleShowcaseStage.Instance?.ApplyLoadoutVisuals(first, second, true, element);
        socketButtons[activeSlot].GetComponent<MenuButtonMotion>()?.Pop(1.2f);
        Refresh();
        AnimateReactionRefresh();
    }

    void ApplyRecommended()
    {
        first = BattleLoadout.RecommendedPrimary(stage);
        second = BattleLoadout.RecommendedSecondary(stage);
        TitleShowcaseStage.Instance?.ApplyLoadoutVisuals(first, second, true, first);
        socketButtons[0].GetComponent<MenuButtonMotion>()?.Pop(1.1f);
        socketButtons[1].GetComponent<MenuButtonMotion>()?.Pop(1.1f);
        Refresh();
        AnimateReactionRefresh();
    }

    void OnEnable() => UiLanguage.Changed += Refresh;
    void OnDisable() => UiLanguage.Changed -= Refresh;

    void Refresh()
    {
        // 戦場カードの選択状態更新
        for (int i = 0; i < 2; i++)
        {
            bool selected = i == (int)stage;
            stageBorders[i].color = selected ? GoldBright : new Color(.45f, .54f, .62f, .38f);
            stageBorders[i].stroke = selected ? 2.8f : 1.4f;
            stageBorders[i].SetVerticesDirty();
            stageSelectedMarkers[i].SetActive(selected);
            if (stagePhotos[i] != null && stagePhotos[i].sprite != null)
                stagePhotos[i].color = selected ? Color.white : new Color(.64f, .68f, .74f, 1f);
        }

        // 出撃モード（通常戦 / エンドレス）の選択状態更新
        for (int m = 0; m < 2; m++)
        {
            bool selected = m == (int)mode;
            Color accent = m == 1 ? Celadon : GoldBright;
            var motion = modeButtons[m].GetComponent<MenuButtonMotion>();
            motion.normal = selected ? Color.Lerp(SlateSoft, accent, .26f) : SlateSoft;
            motion.highlighted = Color.Lerp(motion.normal, Color.white, .20f);
            modeBorders[m].color = selected ? accent : new Color(.45f, .54f, .62f, .38f);
            modeBorders[m].stroke = selected ? 2.6f : 1.3f;
            modeBorders[m].SetVerticesDirty();
        }

        // 推奨属性アイコン更新
        Element r1 = BattleLoadout.RecommendedPrimary(stage);
        Element r2 = BattleLoadout.RecommendedSecondary(stage);
        recStageIcon1.SetElement(r1, ElementUtil.GetColor(r1));
        recStageIcon2.SetElement(r2, ElementUtil.GetColor(r2));
        bool recMatched = first == r1 && second == r2;
        if (recommendedBorder != null)
        {
            recommendedBorder.color = recMatched ? GoldBright : Celadon;
            recommendedBorder.SetVerticesDirty();
        }

        // 2つの武器紋章ソケット更新（選択中の枠＝金枠＋バッジ、装備属性＝紋章色）
        for (int s = 0; s < 2; s++)
        {
            Element eq = s == 0 ? first : second;
            Color eqCol = ElementUtil.GetColor(eq);
            bool editing = activeSlot == s;

            socketCrests[s].SetElement(eq, eqCol);
            socketRings[s].color = editing ? Color.Lerp(eqCol, GoldBright, .35f) : new Color(eqCol.r, eqCol.g, eqCol.b, .72f);
            socketRings[s].SetVerticesDirty();

            socketFrames[s].color = editing ? GoldBright : new Color(eqCol.r, eqCol.g, eqCol.b, .48f);
            socketFrames[s].stroke = editing ? 2.8f : 1.5f;
            socketFrames[s].SetVerticesDirty();

            socketActiveBadges[s].color = editing ? GoldBright : new Color(.12f, .18f, .26f, .92f);
        }

        // 4属性パレット更新（選択中枠に装備中＝鮮やかな属性枠、もう片方に装備中＝控えめな属性枠）
        Element activeEquipped = activeSlot == 0 ? first : second;
        for (int i = 0; i < 4; i++)
        {
            Element el = (Element)i;
            Color col = ElementUtil.GetColor(el);
            bool inActive = activeEquipped == el;
            bool inOther = (activeSlot == 0 ? second : first) == el;

            var motion = elementButtons[i].GetComponent<MenuButtonMotion>();
            motion.normal = inActive ? Color.Lerp(SlateSoft, col, .30f) :
                            inOther ? Color.Lerp(SlateSoft, col, .14f) : SlateSoft;
            motion.highlighted = Color.Lerp(motion.normal, Color.white, .22f);

            elementBorders[i].color = inActive ? Color.Lerp(col, Color.white, .25f) :
                                      inOther ? new Color(col.r, col.g, col.b, .65f) :
                                      new Color(.42f, .52f, .60f, .35f);
            elementBorders[i].stroke = inActive ? 2.6f : (inOther ? 1.8f : 1.2f);
            elementBorders[i].SetVerticesDirty();
        }

        // 反応プレビュー更新
        bool sameElement = first == second;
        for (int i = 0; i < 4; i++)
        {
            bool visible = i == 0 || !sameElement;
            reactionCards[i].SetActive(visible);
            if (visible)
            {
                ReactionPair(i, out var from, out var to);
                Color cFrom = ElementUtil.GetColor(from);
                Color cTo = ElementUtil.GetColor(to);
                reactionFromIcons[i].SetElement(from, cFrom);
                reactionToIcons[i].SetElement(to, cTo);
                reactionAccents[i].color = Color.Lerp(cFrom, cTo, .5f);
            }
        }
        focusBonusCard.SetActive(sameElement);
        if (sameElement)
        {
            Color fc = ElementUtil.GetColor(first);
            focusBonusCrest.SetElement(first, fc);
            focusBonusBorder.color = Color.Lerp(fc, GoldBright, .45f);
            focusBonusBorder.SetVerticesDirty();
        }

        // キーボード・ゲームパッドの明示的ナビゲーションを最新状態に合わせて更新
        WireExplicitNavigation();

        foreach (var cb in refreshCallbacks) cb();
    }

    void WireExplicitNavigation()
    {
        Element activeEq = activeSlot == 0 ? first : second;
        Button currentStageBtn = stageButtons[(int)stage];
        Button currentSocketBtn = socketButtons[activeSlot];
        Button activeElemBtn = elementButtons[(int)activeEq];

        SetNav(stageButtons[0], up: backButton, down: stageButtons[1], left: null, right: socketButtons[0]);
        SetNav(stageButtons[1], up: stageButtons[0], down: recommendedButton, left: null, right: socketButtons[0]);
        SetNav(recommendedButton, up: stageButtons[1], down: modeButtons[(int)mode], left: null, right: elementButtons[0]);
        SetNav(modeButtons[0], up: recommendedButton, down: backButton, left: null, right: modeButtons[1]);
        SetNav(modeButtons[1], up: recommendedButton, down: forgeButton, left: modeButtons[0], right: elementButtons[0]);
        SetNav(backButton, up: modeButtons[0], down: stageButtons[0], left: deployButton, right: forgeButton);
        SetNav(forgeButton, up: modeButtons[1], down: stageButtons[0], left: backButton, right: deployButton);

        SetNav(socketButtons[0], up: deployButton, down: elementButtons[(int)first], left: currentStageBtn, right: socketButtons[1]);
        SetNav(socketButtons[1], up: deployButton, down: elementButtons[(int)second], left: socketButtons[0], right: null);

        for (int i = 0; i < 4; i++)
        {
            Button left = i == 0 ? recommendedButton : elementButtons[i - 1];
            Button right = i < 3 ? elementButtons[i + 1] : null;
            SetNav(elementButtons[i], up: currentSocketBtn, down: deployButton, left: left, right: right);
        }

        SetNav(deployButton, up: activeElemBtn, down: socketButtons[0], left: forgeButton, right: null);
    }

    static void SetNav(Selectable target, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        if (target == null) return;
        target.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = up,
            selectOnDown = down,
            selectOnLeft = left,
            selectOnRight = right
        };
    }

    static string L(string japanese, string english) => UiLanguage.Pick(japanese, english);

    static string StageName(BattleStage option) => option == BattleStage.Storm
        ? L("雷嵐の城塞", "Storm Court")
        : L("草原遺構", "Meadow Ruins");

    static string ElementName(Element element) => UiLanguage.Translate(ElementUtil.GetLabel(element));

    static string ElementShortName(Element element)
    {
        if (!UiLanguage.English) return ElementName(element);
        switch (element)
        {
            case Element.Fire: return "Fire";
            case Element.Ice: return "Ice";
            case Element.Lightning: return "Thunder";
            default: return "Wind";
        }
    }

    void ReactionPair(int index, out Element from, out Element to)
    {
        switch (index)
        {
            case 0: from = first; to = second; break;
            case 1: from = second; to = first; break;
            case 2: from = first; to = first; break;
            default: from = second; to = second; break;
        }
    }

    string StageDetails()
    {
        if (mode == BattleMode.Endless)
            return L("∞ エンドレス：プレイヤーの周囲360°から敵が途切れず出現。\n撃破を重ねるほど結界兵や乱入ボスが増え、限界に挑める。",
                     "∞ ENDLESS: Enemies ambush continuously from 360° around you.\nHigher phases unleash warded elites and invading bosses.");
        return stage == BattleStage.Storm
            ? L("左右の通路から高速兵が挟撃。\n後半は結界を2回破る強敵が出現。氷牢と霜伝いが有効。",
                "Fast troops flank both narrow lanes.\nLate waves spawn elites whose wards require 2 reactions to break.")
            : L("Wave 1は通常兵で連撃と属性反応を体験。\nWave 2から出現する結界兵を強攻撃2回の反応で砕こう。",
                "Wave 1 features unwarded foes to master combos & reactions.\nFrom Wave 2, shatter warded enemies with 2 Strong hits.");
    }

    static Sprite LoadStageSprite(string resourcePath)
    {
        Sprite s = Resources.Load<Sprite>(resourcePath);
        if (s != null) return s;
        Texture2D tex = Resources.Load<Texture2D>(resourcePath);
        if (tex != null)
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100f);
        return null;
    }

    // UI生成ヘルパー群
    static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition = new Vector2(x, y);
        return r;
    }

    static Image Box(Transform parent, string name, float x, float y, float w, float h, Color tint)
    {
        var img = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
        img.color = tint;
        img.raycastTarget = false;
        return img;
    }

    void EdgeVignette(string name, float x, float width, bool fadeLeftToRight, Color tint)
    {
        var g = Rect(transform, name, x, 0f, width, 960f).gameObject.AddComponent<ElementCrestGraphic>();
        g.shape = fadeLeftToRight
            ? ElementCrestGraphic.ShapeKind.HorizontalGradientLeft
            : ElementCrestGraphic.ShapeKind.HorizontalGradientRight;
        g.color = tint;
        g.raycastTarget = false;
    }

    static ElementCrestGraphic ChamferFill(Transform parent, string name, float x, float y, float w, float h, float cut, Color tint)
    {
        var g = Rect(parent, name, x, y, w, h).gameObject.AddComponent<ElementCrestGraphic>();
        g.shape = ElementCrestGraphic.ShapeKind.ChamferBox;
        g.cut = cut;
        g.color = tint;
        g.raycastTarget = false;
        return g;
    }

    static ElementCrestGraphic ChamferOutline(Transform parent, string name, float x, float y, float w, float h, float cut, float stroke, Color tint)
    {
        var g = Rect(parent, name, x, y, w, h).gameObject.AddComponent<ElementCrestGraphic>();
        g.shape = ElementCrestGraphic.ShapeKind.ChamferOutline;
        g.cut = cut;
        g.stroke = stroke;
        g.color = tint;
        g.raycastTarget = false;
        return g;
    }

    static ElementCrestGraphic Pip(Transform parent, string name, float x, float y, float size, Color tint)
    {
        var g = Rect(parent, name, x, y, size, size).gameObject.AddComponent<ElementCrestGraphic>();
        g.shape = ElementCrestGraphic.ShapeKind.DiamondPip;
        g.color = tint;
        g.raycastTarget = false;
        return g;
    }

    static ElementCrestGraphic CrestIcon(Transform parent, string name, float x, float y, float size, Element element)
    {
        var g = Rect(parent, name, x, y, size, size).gameObject.AddComponent<ElementCrestGraphic>();
        g.SetElement(element, ElementUtil.GetColor(element));
        g.raycastTarget = false;
        return g;
    }

    Button BuildChamferButton(Transform parent, string name, float x, float y, float w, float h, float cut,
        Color normal, Color highlighted, Color borderTint, float stroke, out ElementCrestGraphic border, Action onClick)
    {
        var root = Rect(parent, name, x, y, w, h);
        var face = ChamferFill(root, "Face", 0f, 0f, w, h, cut, normal);
        face.raycastTarget = true;
        border = ChamferOutline(root, "Border", 0f, 0f, w, h, cut, stroke, borderTint);
        var focus = BuildFocusBrackets(root, w + 8f, h + 8f);

        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.transition = Selectable.Transition.None;
        var motion = root.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = face;
        motion.normal = normal;
        motion.highlighted = highlighted;
        motion.focusFrame = focus;
        button.onClick.AddListener(() => onClick());
        return button;
    }

    // 入力フォーカス（ホバー・キーボード・パッド選択時）を明確に識別させる白い四隅レティクル枠
    static GameObject BuildFocusBrackets(Transform parent, float w, float h)
    {
        var root = Rect(parent, "Focus Reticle", 0f, 0f, w, h);
        Color focusCol = new Color(1f, .99f, .92f, .95f);
        const float len = 15f;
        const float th = 2.4f;
        float hx = w * .5f;
        float hy = h * .5f;

        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                Box(root, "Corner H", sx * (hx - len * .5f), sy * hy, len, th, focusCol);
                Box(root, "Corner V", sx * hx, sy * (hy - len * .5f), th, len, focusCol);
            }
        }
        root.gameObject.SetActive(false);
        return root.gameObject;
    }

    Text DisplayLabel(Transform parent, string name, float x, float y, float w, float h, int size, Color tint,
        Func<string> value, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var text = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
        text.alignment = alignment;
        text.color = tint;
        text.fontSize = size;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Min(14, size);
        text.resizeTextMaxSize = size;
        text.raycastTarget = false;
        var shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, .72f);
        shadow.effectDistance = new Vector2(1.2f, -1.2f);
        refreshCallbacks.Add(() =>
        {
            text.font = UiLanguage.DisplayFont;
            text.text = value();
        });
        return text;
    }

    Text BodyLabel(Transform parent, string name, float x, float y, float w, float h, int size, Color tint,
        Func<string> value, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var text = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
        text.alignment = alignment;
        text.color = tint;
        text.fontSize = size;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Min(13, size);
        text.resizeTextMaxSize = size;
        text.lineSpacing = 1.12f;
        text.raycastTarget = false;
        var shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, .78f);
        shadow.effectDistance = new Vector2(1f, -1f);
        refreshCallbacks.Add(() =>
        {
            text.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;
            text.text = value();
        });
        return text;
    }
}
