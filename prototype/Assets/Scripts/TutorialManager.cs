using System.Collections;
using DG.Tweening;
using DgEase = DG.Tweening.Ease;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// ステップ式インタラクティブチュートリアル（全5ステップ＋ボタン強調誘導＋完了画面）
// STEP 1: 通常攻撃（□ 3ヒット）
// STEP 2: 属性強攻撃（△ で元素付着）
// STEP 3: 属性切替＆属性反応（L1/R1 → △ で反応発動）
// STEP 4: 回避アクション（× 回避 or ジャスト回避）
// STEP 5: 必殺技・アルティメット（○ ゲージMAXから発動）
public sealed class TutorialManager : MonoBehaviour
{
    public static TutorialManager Instance { get; private set; }
    public int CurrentStep { get; private set; } = 1; // 1..5, 6=完了

    const int TotalSteps = 5;

    PlayerCombat player;
    PlayerController controller;
    EnemySpawner spawner;
    GameManager gm;

    Canvas uiCanvas;
    RectTransform cardRoot;
    CanvasGroup cardGroup;
    Text stepBadgeText, titleText, descText, progressText, keyPrimaryText, keyPcText, psGlyphText;
    BattleRingGraphic psGlyphRim;
    Image progressFill;
    readonly Image[] stepDots = new Image[TotalSteps];
    readonly BattleRingGraphic[] hitPips = new BattleRingGraphic[3];
    GameObject completeOverlay;

    float stepStartTime;
    int stepStartLightHits;
    int stepStartHeavyHits;
    int stepStartReactions;
    int stepStartPerfectDodges;
    int dodgeCount;
    bool wasDodging;
    bool switchedInStep3;
    bool stepAdvancing;
    bool tutorialCompleted;

    static readonly Color BgDark = new Color(.04f, .062f, .105f, .90f);
    static readonly Color Cyan = new Color(.14f, .86f, .98f, 1f);
    static readonly Color Emerald = new Color(.22f, .92f, .72f, 1f);
    static readonly Color Gold = new Color(1f, .84f, .36f, 1f);
    static readonly Color White = new Color(.98f, .98f, .99f, 1f);
    static readonly Color Silver = new Color(.80f, .86f, .92f, 1f);

    void Awake() { Instance = this; }
    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        HUD.SetTutorialSpotlight(HUD.TutorialFocus.None, "");
        if (uiCanvas != null) Destroy(uiCanvas.gameObject);
    }

    IEnumerator Start()
    {
        yield return null; // HUD・Player・Spawner の初期化完了を待つ
        player = FindFirstObjectByType<PlayerCombat>();
        controller = FindFirstObjectByType<PlayerController>();
        spawner = FindFirstObjectByType<EnemySpawner>();
        gm = GameManager.Instance;

        BuildTutorialUi();
        BeginStep(1);
    }

    void BuildTutorialUi()
    {
        var go = new GameObject("Tutorial UI Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        uiCanvas = go.GetComponent<Canvas>();
        uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        uiCanvas.sortingOrder = 140;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = .5f;

        Font jpFont = UiLanguage.JapaneseFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Font dispFont = UiLanguage.DisplayFont ?? jpFont;

        // 左安全余白 36px で左上メニューボタンと垂直揃え（16px ギャップ）
        cardRoot = MakeRect("Mission Card", go.transform, new Vector2(0f, 1f), new Vector2(36f, -80f), new Vector2(452f, 240f));
        cardRoot.pivot = new Vector2(0f, 1f);
        cardGroup = cardRoot.gameObject.AddComponent<CanvasGroup>();

        var bg = MakeSlant("Card Bg", cardRoot, Vector2.zero, new Vector2(452f, 240f), 0f, -18f, BgDark);
        bg.raycastTarget = false;
        var rim = MakeSlant("Card Rim", cardRoot, Vector2.zero, new Vector2(452f, 240f), 0f, -18f, new Color(1f, 1f, 1f, .16f));
        rim.outlineOnly = true; rim.stroke = 1.3f; rim.raycastTarget = false;
        var leftBar = MakeBox("Left Spine", cardRoot, new Vector2(0f, .5f), new Vector2(3f, 0f), new Vector2(5f, 240f), Cyan);
        leftBar.raycastTarget = false;

        // 5ステップ進捗バー
        for (int i = 0; i < TotalSteps; i++)
        {
            stepDots[i] = MakeBox("Step Dot " + i, cardRoot, new Vector2(0f, 1f), new Vector2(24f + i * 79f, -18f), new Vector2(68f, 6f), new Color(1f, 1f, 1f, .18f));
            stepDots[i].rectTransform.pivot = new Vector2(0f, .5f);
        }

        stepBadgeText = MakeText("Step Badge", cardRoot, new Vector2(0f, 1f), new Vector2(24f, -40f), new Vector2(220f, 22f), 14, Cyan, dispFont, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
        progressText = MakeText("Progress", cardRoot, new Vector2(1f, 1f), new Vector2(-34f, -40f), new Vector2(120f, 22f), 16, Gold, dispFont, TextAnchor.MiddleRight, FontStyle.BoldAndItalic);

        // ヒット手応え用ミニピップ（最大3個）
        for (int p = 0; p < 3; p++)
        {
            var prt = MakeRect("Hit Pip " + p, cardRoot, new Vector2(1f, 1f), new Vector2(-84f + p * 22f, -64f), new Vector2(14f, 14f));
            var ring = prt.gameObject.AddComponent<BattleRingGraphic>();
            ring.thickness = 1f;
            ring.color = new Color(1f, 1f, 1f, .22f);
            ring.raycastTarget = false;
            hitPips[p] = ring;
        }

        titleText = MakeText("Title", cardRoot, new Vector2(0f, 1f), new Vector2(24f, -72f), new Vector2(316f, 34f), 24, White, jpFont, TextAnchor.MiddleLeft, FontStyle.Bold);
        descText = MakeText("Desc", cardRoot, new Vector2(0f, 1f), new Vector2(24f, -120f), new Vector2(394f, 58f), 16, Silver, jpFont, TextAnchor.UpperLeft, FontStyle.Normal);
        descText.horizontalOverflow = HorizontalWrapMode.Wrap;

        // 進捗バー
        var track = MakeBox("Prog Track", cardRoot, new Vector2(0f, 0f), new Vector2(24f, 62f), new Vector2(384f, 6f), new Color(1f, 1f, 1f, .14f));
        track.rectTransform.pivot = new Vector2(0f, .5f);
        progressFill = MakeBox("Prog Fill", track.transform, new Vector2(0f, .5f), Vector2.zero, new Vector2(0f, 6f), Emerald);
        progressFill.rectTransform.pivot = new Vector2(0f, .5f);

        // 下段のPSボタン強調キーガイド帯（左にPSボタンバッジ＋主操作、右に控えめなPC補助）
        var keyBar = MakeBox("Key Band", cardRoot, new Vector2(0f, 0f), new Vector2(24f, 26f), new Vector2(384f, 36f), new Color(.06f, .11f, .19f, .94f));
        keyBar.rectTransform.pivot = new Vector2(0f, .5f);
        var psCircle = MakeRect("PS Key Badge", keyBar.transform, new Vector2(0f, .5f), new Vector2(24f, 0f), new Vector2(28f, 28f));
        var psDisc = psCircle.gameObject.AddComponent<BattleRingGraphic>();
        psDisc.thickness = 1f; psDisc.color = new Color(.03f, .05f, .09f, .98f); psDisc.raycastTarget = false;
        psGlyphRim = MakeRect("PS Key Rim", psCircle, new Vector2(.5f, .5f), Vector2.zero, new Vector2(30f, 30f)).gameObject.AddComponent<BattleRingGraphic>();
        psGlyphRim.thickness = .14f; psGlyphRim.color = new Color(.94f, .52f, .78f, 1f); psGlyphRim.raycastTarget = false;
        psGlyphText = MakeText("PS Glyph", psCircle, new Vector2(.5f, .5f), Vector2.zero, new Vector2(26f, 26f), 15, White, jpFont, TextAnchor.MiddleCenter, FontStyle.Bold);

        keyPrimaryText = MakeText("Key Primary", keyBar.transform, new Vector2(0f, .5f), new Vector2(48f, 0f), new Vector2(190f, 28f), 15, White, jpFont, TextAnchor.MiddleLeft, FontStyle.Bold);
        keyPcText = MakeText("Key PC", keyBar.transform, new Vector2(1f, .5f), new Vector2(-12f, 0f), new Vector2(144f, 24f), 12, new Color(.58f, .67f, .76f, 1f), jpFont, TextAnchor.MiddleRight, FontStyle.Normal);

        // 完了オーバーレイ（初期非表示）
        BuildCompleteOverlay(go.transform, dispFont, jpFont);
    }

    void BuildCompleteOverlay(Transform parent, Font dispFont, Font jpFont)
    {
        var ov = MakeRect("Tutorial Complete Overlay", parent, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1920f, 1080f));
        completeOverlay = ov.gameObject;
        var dim = ov.gameObject.AddComponent<Image>();
        dim.color = new Color(.02f, .035f, .065f, .72f);

        var panel = MakeRect("Complete Card", ov, new Vector2(.5f, .5f), Vector2.zero, new Vector2(680f, 360f));
        MakeSlant("Bg", panel, Vector2.zero, new Vector2(680f, 360f), -22f, -22f, new Color(.05f, .08f, .14f, .96f));
        var rim = MakeSlant("Rim", panel, Vector2.zero, new Vector2(680f, 360f), -22f, -22f, Emerald);
        rim.outlineOnly = true; rim.stroke = 2.5f; rim.raycastTarget = false;

        var tag = MakeText("Tag", panel, new Vector2(.5f, 1f), new Vector2(0f, -46f), new Vector2(460f, 26f), 16, Emerald, dispFont, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
        tag.text = "ALL 5 STEPS MASTERED";

        var heading = MakeText("Heading", panel, new Vector2(.5f, 1f), new Vector2(0f, -104f), new Vector2(600f, 56f), 42, White, dispFont, TextAnchor.MiddleCenter, FontStyle.Bold);
        heading.text = UiLanguage.Pick("チュートリアル完了！", "TUTORIAL COMPLETE!");

        var sub = MakeText("Summary", panel, new Vector2(.5f, .5f), new Vector2(0f, -6f), new Vector2(560f, 70f), 18, Silver, jpFont, TextAnchor.MiddleCenter, FontStyle.Normal);
        sub.horizontalOverflow = HorizontalWrapMode.Wrap;
        sub.text = UiLanguage.Pick(
            "基本連撃・属性強攻撃・属性反応・回避・必殺技をすべて習得しました。\nそのまま実戦バトルへ出撃できます！",
            "You mastered combos, elemental reactions, dodging, and Ultimate skills.\nReady to deploy into real combat!");

        // 実戦バトルへ出撃ボタン
        BuildOverlayButton(panel, "Start Battle", -144f, -112f, 260f, 58f, Emerald, new Color(.03f, .05f, .08f, 1f),
            UiLanguage.Pick("▶ 実戦バトルへ出撃", "▶ DEPLOY TO BATTLE"), dispFont, () =>
            {
                BattleLoadout.Select(BattleStage.Meadow, BattleLoadout.Primary, BattleLoadout.Secondary, BattleMode.Standard);
                SceneLoader.Load("battleScene");
            });

        // ロビーへ戻るボタン
        BuildOverlayButton(panel, "Back Lobby", 144f, -112f, 240f, 58f, new Color(.14f, .19f, .28f, .95f), White,
            UiLanguage.Pick("ロビーへ戻る", "RETURN TO LOBBY"), dispFont, () =>
            {
                SceneLoader.Load("TitleScene");
            });

        completeOverlay.SetActive(false);
    }

    void BuildOverlayButton(Transform parent, string name, float x, float y, float w, float h, Color bgCol, Color txtCol, string label, Font font, System.Action onClick)
    {
        var rt = MakeRect(name, parent, new Vector2(.5f, .5f), new Vector2(x, y), new Vector2(w, h));
        var bg = MakeSlant("Bg", rt, Vector2.zero, new Vector2(w, h), -12f, -12f, bgCol);
        bg.raycastTarget = true;
        var t = MakeText("Label", rt, new Vector2(.5f, .5f), Vector2.zero, new Vector2(w - 20f, h - 8f), 19, txtCol, font, TextAnchor.MiddleCenter, FontStyle.Bold);
        t.text = label;
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => { UiSfx.Play(UiSfx.Kind.Confirm); onClick?.Invoke(); });
    }

    public void BeginStep(int step)
    {
        CurrentStep = step;
        stepAdvancing = false;
        stepStartTime = Time.unscaledTime;
        if (player != null)
        {
            stepStartLightHits = player.TutorialLightHits;
            stepStartHeavyHits = player.TutorialHeavyHits;
        }
        if (gm != null)
        {
            stepStartReactions = gm.ReactionsTriggered;
            stepStartPerfectDodges = gm.PerfectDodges;
        }
        dodgeCount = 0;
        wasDodging = false;
        switchedInStep3 = false;

        // カード登場アニメーション（左36px揃え）
        if (cardRoot != null)
        {
            cardRoot.DOKill(true);
            cardRoot.anchoredPosition = new Vector2(-32f, -80f);
            cardRoot.DOAnchorPosX(36f, .28f).SetEase(DgEase.OutCubic).SetUpdate(true);
        }

        for (int i = 0; i < TotalSteps; i++)
        {
            if (stepDots[i] == null) continue;
            stepDots[i].color = (i + 1 < step) ? Emerald : (i + 1 == step) ? Cyan : new Color(1f, 1f, 1f, .18f);
        }

        if (step == 1)
        {
            EnsureTrainingEnemies(2, true, 320f, 3.8f);
            SetCard("STEP 01 / 05",
                UiLanguage.Pick("基本攻撃（3段連撃）", "LIGHT COMBO ATTACK"),
                UiLanguage.Pick("通常攻撃を連続で当ててコンボを繋げよう。\nまずは敵に3回ヒットさせよう！", "Strike enemies with Light Attack 3 times to practice your combo!"),
                "□", new Color(.94f, .52f, .78f, 1f),
                UiLanguage.Pick("連打で3段コンボ", "3-Hit Combo"),
                UiLanguage.Pick("PC: 左クリック / J", "PC: LMB / J"),
                0, 3);
            HUD.SetTutorialSpotlight(HUD.TutorialFocus.LightSquare, UiLanguage.Pick("□ を連打！", "PRESS □!"), 1, TotalSteps);
        }
        else if (step == 2)
        {
            EnsureTrainingEnemies(2, true, 380f, 3.6f);
            SetCard("STEP 02 / 05",
                UiLanguage.Pick("属性強攻撃（元素付着）", "ELEMENTAL HEAVY ATTACK"),
                UiLanguage.Pick("強攻撃を当てると魔剣の属性を敵へ付与できる。\n△ ボタンで1回ヒットさせよう！", "Heavy Attack imbues enemies with your blade element. Land 1 Heavy hit!"),
                "△", new Color(.30f, .92f, .68f, 1f),
                UiLanguage.Pick("属性強攻撃", "Elemental Heavy"),
                UiLanguage.Pick("PC: 右クリック / K", "PC: RMB / K"),
                0, 1);
            HUD.SetTutorialSpotlight(HUD.TutorialFocus.HeavyTriangle, UiLanguage.Pick("△ で属性攻撃！", "PRESS △!"), 2, TotalSteps);
        }
        else if (step == 3)
        {
            EnsureTrainingEnemies(2, true, 440f, 3.6f);
            if (player != null && Enemy.All.Count > 0 && Enemy.All[0] != null && !Enemy.All[0].PrimedElement.HasValue)
                Enemy.All[0].ApplyElementHit(player.CurrentElement, 1f, Vector3.zero, player, false);
            SetCard("STEP 03 / 05",
                UiLanguage.Pick("属性切替 ＆ 属性反応", "ELEMENT SHIFT & REACTION"),
                UiLanguage.Pick("L1 / R1 で別属性へ切り替え、△ を当てて\n強力な「属性反応」を発動しよう！", "Switch elements with L1 / R1, then strike with △ for an Element Reaction!"),
                "R1", Gold,
                UiLanguage.Pick("切替 → △ で反応", "Switch → △ React"),
                UiLanguage.Pick("PC: Q / E → 右クリック", "PC: Q / E → RMB"),
                0, 2);
            HUD.SetTutorialSpotlight(HUD.TutorialFocus.SwitchL1R1, UiLanguage.Pick("まず属性切替！", "SWITCH FIRST!"), 3, TotalSteps);
        }
        else if (step == 4)
        {
            EnsureTrainingEnemies(2, false, 360f, 1.8f);
            SetCard("STEP 04 / 05",
                UiLanguage.Pick("回避アクション", "DODGE & EVASION"),
                UiLanguage.Pick("× ボタンで素早くステップ回避しよう。\n攻撃直前の回避で反撃チャンスが発生！", "Press × to dodge! Dodging right before impact triggers a counter window."),
                "×", new Color(.44f, .74f, 1f, 1f),
                UiLanguage.Pick("ステップ回避", "Step Dodge"),
                UiLanguage.Pick("PC: Space / Shift", "PC: Space / Shift"),
                0, 2);
            HUD.SetTutorialSpotlight(HUD.TutorialFocus.DodgeCross, UiLanguage.Pick("× で回避！", "DODGE ×!"), 4, TotalSteps);
        }
        else if (step == 5)
        {
            if (player != null) player.FillGaugeForTutorial();
            SpawnUltTargetCluster();
            SetCard("STEP 05 / 05",
                UiLanguage.Pick("必殺技・アルティメット", "ULTIMATE SKILL"),
                UiLanguage.Pick("ゲージがMAXになった！\n○ ボタンでアルティメットを発動して敵を一掃しよう！", "ULT Gauge is FULL! Press ○ to unleash your Ultimate Skill!"),
                "○", new Color(1f, .46f, .42f, 1f),
                UiLanguage.Pick("必殺技を発動！", "Unleash ULT!"),
                UiLanguage.Pick("PC: R / F", "PC: R / F"),
                0, 1);
            HUD.SetTutorialSpotlight(HUD.TutorialFocus.UltCircle, UiLanguage.Pick("○ で必殺技発動！", "UNLEASH ○!"), 5, TotalSteps);
        }
    }

    void Update()
    {
        if (tutorialCompleted || stepAdvancing || player == null || gm == null || SettingsMenu.BlocksGameplay) return;

        // 練習相手が全滅してしまったら即補充（Step 5 は除く）
        if (CurrentStep >= 1 && CurrentStep <= 4 && AliveEnemies() == 0)
            EnsureTrainingEnemies(2, CurrentStep != 4, 340f, CurrentStep == 4 ? 1.8f : 3.5f);

        switch (CurrentStep)
        {
            case 1:
            {
                int cur = Mathf.Min(3, player.TutorialLightHits - stepStartLightHits);
                UpdateProgress(cur, 3);
                if (cur >= 3) StartCoroutine(AdvanceAfterCelebrate(2));
                break;
            }
            case 2:
            {
                int cur = Mathf.Min(1, player.TutorialHeavyHits - stepStartHeavyHits);
                UpdateProgress(cur, 1);
                if (cur >= 1) StartCoroutine(AdvanceAfterCelebrate(3));
                break;
            }
            case 3:
            {
                if (!switchedInStep3 && player.LastSwitchAt > stepStartTime)
                {
                    switchedInStep3 = true;
                    HUD.SetTutorialSpotlight(HUD.TutorialFocus.HeavyTriangle, UiLanguage.Pick("△ で属性反応！", "TRIGGER △!"), 3, TotalSteps);
                    UiSfx.Play(UiSfx.Kind.Tab);
                }
                int reacts = gm.ReactionsTriggered - stepStartReactions;
                int prog = reacts > 0 ? 2 : (switchedInStep3 ? 1 : 0);
                UpdateProgress(prog, 2);
                if (reacts > 0) StartCoroutine(AdvanceAfterCelebrate(4));
                break;
            }
            case 4:
            {
                bool dodging = controller != null && controller.IsDodging;
                if (dodging && !wasDodging) dodgeCount++;
                wasDodging = dodging;
                bool justDodged = gm.PerfectDodges > stepStartPerfectDodges;
                int cur = justDodged ? 2 : Mathf.Min(2, dodgeCount);
                UpdateProgress(cur, 2);
                if (cur >= 2) StartCoroutine(AdvanceAfterCelebrate(5));
                break;
            }
            case 5:
            {
                if (player.Gauge < player.maxGauge && player.LastSpecialAt <= stepStartTime)
                    player.FillGaugeForTutorial();
                if (player.LastSpecialAt > stepStartTime)
                {
                    UpdateProgress(1, 1);
                    StartCoroutine(CompleteTutorialRoutine());
                }
                break;
            }
        }
    }

    IEnumerator AdvanceAfterCelebrate(int nextStep)
    {
        stepAdvancing = true;
        UiSfx.Play(UiSfx.Kind.Confirm);
        gm?.ShowBanner(UiLanguage.Pick($"STEP {CurrentStep} CLEAR!", $"STEP {CurrentStep} CLEAR!"), 1.0f);
        if (cardRoot != null)
            cardRoot.DOPunchScale(Vector3.one * .06f, .24f, 6, .5f).SetUpdate(true);
        yield return new WaitForSecondsRealtime(1.05f);
        BeginStep(nextStep);
    }

    IEnumerator CompleteTutorialRoutine()
    {
        stepAdvancing = true;
        tutorialCompleted = true;
        HUD.SetTutorialSpotlight(HUD.TutorialFocus.None, "");
        yield return new WaitForSecondsRealtime(1.7f);
        UiSfx.Play(UiSfx.Kind.Confirm);
        if (cardRoot != null) cardRoot.gameObject.SetActive(false);
        if (completeOverlay != null) completeOverlay.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void EnsureTrainingEnemies(int desired, bool useSlime, float hp, float attackCd)
    {
        if (spawner == null) return;
        int alive = AliveEnemies();
        for (int i = alive; i < desired; i++)
        {
            float side = (i % 2 == 0 ? -1.4f : 1.4f);
            spawner.SpawnTutorialEnemy(new Vector3(side, 0f, 5.0f + i * .8f), useSlime, hp, 0, attackCd);
        }
    }

    void SpawnUltTargetCluster()
    {
        if (spawner == null) return;
        Vector3[] offsets =
        {
            new Vector3(0f, 0f, 4.8f),
            new Vector3(-1.8f, 0f, 5.4f),
            new Vector3(1.8f, 0f, 5.4f),
            new Vector3(-1.0f, 0f, 6.8f),
            new Vector3(1.0f, 0f, 6.8f),
        };
        for (int i = 0; i < offsets.Length; i++)
            spawner.SpawnTutorialEnemy(offsets[i], true, 180f, 0, 4.5f);
    }

    static int AliveEnemies()
    {
        int n = 0;
        for (int i = 0; i < Enemy.All.Count; i++)
            if (Enemy.All[i] != null && !Enemy.All[i].IsDead) n++;
        return n;
    }

    void SetCard(string badge, string title, string desc, string psGlyph, Color psColor, string keyPrimary, string keyPc, int cur, int max)
    {
        if (stepBadgeText != null) stepBadgeText.text = badge;
        if (titleText != null) titleText.text = title;
        if (descText != null) descText.text = desc;
        if (psGlyphText != null) psGlyphText.text = psGlyph;
        if (psGlyphRim != null) { psGlyphRim.color = psColor; psGlyphRim.SetVerticesDirty(); }
        if (keyPrimaryText != null) keyPrimaryText.text = keyPrimary;
        if (keyPcText != null) keyPcText.text = keyPc;
        UpdateProgress(cur, max);
    }

    void UpdateProgress(int cur, int max)
    {
        if (progressText != null) progressText.text = $"{cur} / {max}";
        if (progressFill != null)
            progressFill.rectTransform.sizeDelta = new Vector2(384f * Mathf.Clamp01(cur / (float)Mathf.Max(1, max)), 6f);
        for (int i = 0; i < hitPips.Length; i++)
        {
            if (hitPips[i] == null) continue;
            bool show = i < max;
            hitPips[i].gameObject.SetActive(show);
            if (show) hitPips[i].color = i < cur ? Emerald : new Color(1f, 1f, 1f, .24f);
        }
    }

    static RectTransform MakeRect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static Image MakeBox(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color col)
    {
        var img = MakeRect(name, parent, anchor, pos, size).gameObject.AddComponent<Image>();
        img.color = col;
        img.raycastTarget = false;
        return img;
    }

    static SlantedPanelGraphic MakeSlant(string name, Transform parent, Vector2 pos, Vector2 size, float lSkew, float rSkew, Color col)
    {
        var g = MakeRect(name, parent, new Vector2(.5f, .5f), pos, size).gameObject.AddComponent<SlantedPanelGraphic>();
        g.leftSkew = lSkew; g.rightSkew = rSkew; g.color = col;
        return g;
    }

    static Text MakeText(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, Color col, Font font, TextAnchor align, FontStyle style)
    {
        var rt = MakeRect(name, parent, anchor, pos, size);
        rt.pivot = anchor;
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.color = col;
        t.alignment = align;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        var sh = rt.gameObject.AddComponent<Shadow>();
        sh.effectDistance = new Vector2(1.4f, -1.4f);
        sh.effectColor = new Color(0f, 0f, 0f, .82f);
        return t;
    }
}
