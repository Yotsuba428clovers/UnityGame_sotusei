using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 全シーン遷移（タイトル ⇄ 出撃準備 ⇄ 草原遺構 / 雷嵐の城塞 / エンドレス ⇄ リトライ）を統括する
// 動的ロード画面付きトランジション（スリット展開＋戦場アート背景＋斜めライン帯＋回転太陽紋章＋進捗ゲージ＋戦術Tips）
public sealed class SceneLoader : MonoBehaviour
{
    static SceneLoader instance;
    public static bool IsLoading => instance != null && instance.loading;

    bool loading;
    Canvas canvas;
    RectTransform stageRoot;
    CanvasGroup stageGroup;
    UiSlitWipe slitWipe;
    UiDiagonalRibbon ribbon;
    Image bgPhoto;
    RectTransform sealRect;
    Image progressFill;
    Text headerTitle, destLabel, percentLabel, tipLabel, loadoutLabel;
    GameObject loadoutStrip;
    ElementCrestGraphic crest1, crest2;
    Font latinFont;

    const float ProgressBarWidth = 1120f;
    static readonly Color Gold = new Color(.92f, .79f, .48f, 1f);
    static readonly Color GoldBright = new Color(1f, .90f, .58f, 1f);
    static readonly Color Ivory = new Color(.97f, .96f, .93f, 1f);
    static readonly Color Silver = new Color(.80f, .84f, .88f, 1f);

    static readonly (string ja, string en)[] Tips =
    {
        ("TIP：敵の赤い閃光予兆に合わせて回避 [× / Space] すると、ジャスト回避スロー＆カウンター反撃が発動！",
         "TIP: Dodge [Cross / Space] on an enemy's red glint for Witch-Time slow-mo and a Counter Slash!"),
        ("TIP：通常コンボ3段目や強攻撃の直後に属性切替 [L1・R1 / Q・E] を押すと、特殊切替斬りで一気に反応を起こせる！",
         "TIP: Press Element Switch [L1/R1 or Q/E] right after a finisher to unleash a 360° Shift Slash!"),
        ("TIP：強攻撃 [△ / G] を2回当てて属性反応を起こすと、結界兵の黄金シールドを砕いて大ダメージを与えられる。",
         "TIP: Land 2 elemental hits to trigger reactions and shatter enemy golden wards!"),
        ("TIP：戦闘で集めたコインは出撃準備の「魔剣強化」で消費でき、攻撃力やHPを恒久強化できる。",
         "TIP: Spend collected coins in the Lobby Blade Forge to permanently upgrade Attack, HP, and Reactions!"),
        ("TIP：同属性を2枠に装備すると、単属性特化ボーナスで「反応の直接追加ダメージ＋35%」が発動する。",
         "TIP: Equipping the same element in both slots activates Single-Element Focus (+35% reaction bonus damage)!")
    };

    public static bool Load(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return false;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning($"SceneLoader: Scene '{sceneName}' is not in Build Settings.");
            return false;
        }
        EnsureInstance();
        if (instance.loading) return true;
        instance.StartCoroutine(instance.LoadRoutine(sceneName));
        return true;
    }

    static void EnsureInstance()
    {
        if (instance != null) return;
        var go = new GameObject("Scene Loader");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SceneLoader>();
        instance.Build();
    }

    void Build()
    {
        latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var rootGo = new GameObject("Loading Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        rootGo.transform.SetParent(transform, false);
        canvas = rootGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250;
        var scaler = rootGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var canvasRect = rootGo.GetComponent<RectTransform>();
        stageRoot = new GameObject("Loading Stage", typeof(RectTransform)).GetComponent<RectTransform>();
        stageRoot.SetParent(rootGo.transform, false);
        stageRoot.anchorMin = Vector2.zero;
        stageRoot.anchorMax = Vector2.one;
        stageRoot.offsetMin = stageRoot.offsetMax = Vector2.zero;
        stageGroup = stageRoot.gameObject.AddComponent<CanvasGroup>();
        stageGroup.alpha = 0f;

        // ベース暗幕＋戦場サムネイル背景
        var baseBg = FullImage("Base Fill", stageRoot, new Color(.035f, .042f, .062f, 1f));
        baseBg.raycastTarget = true;

        bgPhoto = FullImage("Stage Art", stageRoot, new Color(.55f, .60f, .68f, .34f));
        bgPhoto.preserveAspect = false;

        FullImage("Tint Veil", stageRoot, new Color(.045f, .052f, .076f, .76f));

        // 動画テイストの斜めライン帯＋背景光粒
        ribbon = UiDiagonalRibbon.Create(stageRoot, "LOADING", -170f, 9f, 24);

        // 左上カプセル（◆ | NOW LOADING）
        var header = Rect("Header", stageRoot, new Vector2(-535f, 368f), new Vector2(320f, 52f));
        Chamfer(header, "Fill", Vector2.zero, new Vector2(320f, 52f), 8f, new Color(.06f, .07f, .10f, .92f), false);
        Chamfer(header, "Rim", Vector2.zero, new Vector2(320f, 52f), 8f, new Color(.94f, .90f, .82f, .65f), true, 1.5f);
        var dia = Rect("Dia", header, new Vector2(-124f, 0f), new Vector2(20f, 20f)).gameObject.AddComponent<UiIconGraphic>();
        dia.kind = UiIconGraphic.Kind.Diamond;
        dia.thickness = 1.6f;
        dia.color = Gold;
        dia.raycastTarget = false;
        Box("Pipe", header, new Vector2(-94f, 0f), new Vector2(1.5f, 24f), new Color(1f, 1f, 1f, .45f));
        headerTitle = MakeText("Header Title", header, new Vector2(22f, 0f), new Vector2(210f, 38f), 22, Ivory, TextAnchor.MiddleLeft, true);

        // 上部ライン＋スラッシュ装飾
        Box("Top Rule", stageRoot, new Vector2(140f, 368f), new Vector2(960f, 1.3f), new Color(.94f, .92f, .86f, .34f));
        var slash = Rect("Top Slashes", stageRoot, new Vector2(656f, 368f), new Vector2(30f, 18f)).gameObject.AddComponent<UiIconGraphic>();
        slash.kind = UiIconGraphic.Kind.Slashes;
        slash.thickness = 1.6f;
        slash.color = Gold;
        slash.raycastTarget = false;

        // 左中央：遷移先の戦場名＆装備2属性プレビュー
        destLabel = MakeText("Destination", stageRoot, new Vector2(-210f, 118f), new Vector2(920f, 84f), 54, Ivory, TextAnchor.MiddleLeft, true);
        Box("Dest Gold Rule", stageRoot, new Vector2(-430f, 64f), new Vector2(480f, 2f), Gold);

        loadoutStrip = Rect("Loadout Strip", stageRoot, new Vector2(-380f, 12f), new Vector2(580f, 64f)).gameObject;
        Chamfer(loadoutStrip.transform, "Bg", Vector2.zero, new Vector2(580f, 64f), 10f, new Color(.07f, .09f, .13f, .86f), false);
        Chamfer(loadoutStrip.transform, "Rim", Vector2.zero, new Vector2(580f, 64f), 10f, new Color(.90f, .78f, .48f, .52f), true, 1.4f);
        crest1 = Rect("Crest 1", loadoutStrip.transform, new Vector2(-248f, 0f), new Vector2(32f, 32f)).gameObject.AddComponent<ElementCrestGraphic>();
        crest1.raycastTarget = false;
        crest2 = Rect("Crest 2", loadoutStrip.transform, new Vector2(-194f, 0f), new Vector2(32f, 32f)).gameObject.AddComponent<ElementCrestGraphic>();
        crest2.raycastTarget = false;
        loadoutLabel = MakeText("Loadout Text", loadoutStrip.transform, new Vector2(62f, 0f), new Vector2(412f, 44f), 20, GoldBright, TextAnchor.MiddleLeft, true);

        // 右中央：回転する古代太陽紋章＋進捗パーセント
        var sealHolder = Rect("Seal Holder", stageRoot, new Vector2(500f, 62f), new Vector2(196f, 196f));
        var seal = Rect("Solar Seal", sealHolder, Vector2.zero, new Vector2(188f, 188f)).gameObject.AddComponent<ElementCrestGraphic>();
        seal.shape = ElementCrestGraphic.ShapeKind.MedallionSeal;
        seal.stroke = 2.4f;
        seal.color = Gold;
        seal.raycastTarget = false;
        sealRect = seal.rectTransform;

        var ring = Rect("Inner Ring", sealHolder, Vector2.zero, new Vector2(118f, 118f)).gameObject.AddComponent<BattleRingGraphic>();
        ring.thickness = .05f;
        ring.color = new Color(1f, .96f, .86f, .55f);
        ring.raycastTarget = false;

        percentLabel = MakeText("Percent", sealHolder, Vector2.zero, new Vector2(120f, 46f), 28, Ivory, TextAnchor.MiddleCenter, true);

        // 下部：進捗バー＋戦術Tips
        var tipCard = Rect("Tip Card", stageRoot, new Vector2(0f, -312f), new Vector2(1160f, 66f));
        Chamfer(tipCard, "Bg", Vector2.zero, new Vector2(1160f, 66f), 10f, new Color(.06f, .075f, .11f, .88f), false);
        Chamfer(tipCard, "Rim", Vector2.zero, new Vector2(1160f, 66f), 10f, new Color(.90f, .78f, .48f, .38f), true, 1.3f);
        Box("Tip Spine", tipCard, new Vector2(-576f, 0f), new Vector2(4f, 46f), Gold);
        tipLabel = MakeText("Tip Text", tipCard, new Vector2(10f, 0f), new Vector2(1110f, 52f), 18, Ivory, TextAnchor.MiddleLeft, false);

        var track = Box("Progress Track", stageRoot, new Vector2(0f, -372f), new Vector2(ProgressBarWidth, 6f), new Color(.22f, .25f, .32f, .90f));
        progressFill = Box("Progress Fill", track.transform, new Vector2(-ProgressBarWidth * .5f, 0f), new Vector2(0f, 6f), GoldBright);
        progressFill.rectTransform.pivot = new Vector2(0f, .5f);
        progressFill.rectTransform.anchoredPosition = new Vector2(-ProgressBarWidth * .5f, 0f);

        slitWipe = UiSlitWipe.Attach(stageRoot, canvasRect, new Color(1f, .96f, .84f, 1f));
        canvas.gameObject.SetActive(false);
    }

    IEnumerator LoadRoutine(string sceneName)
    {
        loading = true;
        Time.timeScale = 1f;
        AudioListener.pause = false;

        ConfigureVisualsForTarget(sceneName);
        canvas.gameObject.SetActive(true);
        stageGroup.blocksRaycasts = true;
        SetProgress(0f);

        // 1) スリット展開でロード画面へ突入
        UiSfx.Play(UiSfx.Kind.Whoosh);
        bool opened = false;
        slitWipe.Open(.24f, () => opened = true);
        while (!opened)
        {
            SpinSeal();
            yield return null;
        }

        // 2) 非同期シーンロード（最低表示時間 0.68s で気持ちよく見せる）
        var op = SceneManager.LoadSceneAsync(sceneName);
        op.allowSceneActivation = false;

        float elapsed = 0f;
        float shown = 0f;
        const float minShow = .68f;

        while (true)
        {
            elapsed += Time.unscaledDeltaTime;
            SpinSeal();

            float raw = Mathf.Clamp01(op.progress / .9f);
            float timeCap = Mathf.Clamp01(elapsed / minShow);
            float target = Mathf.Min(raw, timeCap);
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 2.2f);
            SetProgress(shown);

            if (raw >= 1f && elapsed >= minShow && shown >= .99f)
                break;
            yield return null;
        }

        SetProgress(1f);
        op.allowSceneActivation = true;
        while (!op.isDone)
        {
            SpinSeal();
            yield return null;
        }

        // 新シーンの Start() 初期化が落ち着くまで2フレーム待機
        yield return null;
        yield return null;

        // 3) スリット収束で新シーンを開演
        bool closed = false;
        slitWipe.Close(.22f, () => closed = true);
        while (!closed)
        {
            SpinSeal();
            yield return null;
        }

        stageGroup.blocksRaycasts = false;
        canvas.gameObject.SetActive(false);
        loading = false;
    }

    void ConfigureVisualsForTarget(string sceneName)
    {
        bool isTitle = sceneName.IndexOf("Title", System.StringComparison.OrdinalIgnoreCase) >= 0;
        bool isStorm = BattleLoadout.StageForScene(sceneName) == BattleStage.Storm;

        string spritePath = isStorm ? "UI/StageThumb_Storm" : "UI/StageThumb_Meadow";
        Sprite sprite = Resources.Load<Sprite>(spritePath);
        if (sprite == null)
        {
            var tex = Resources.Load<Texture2D>(spritePath);
            if (tex != null) sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100f);
        }
        bgPhoto.sprite = sprite;
        bgPhoto.color = sprite != null ? new Color(.65f, .70f, .78f, .36f) : Color.clear;

        headerTitle.font = UiLanguage.DisplayFont;
        destLabel.font = UiLanguage.DisplayFont;
        percentLabel.font = UiLanguage.DisplayFont;
        loadoutLabel.font = UiLanguage.DisplayFont;
        tipLabel.font = UiLanguage.English ? latinFont : UiLanguage.JapaneseFont;

        headerTitle.text = isTitle
            ? UiLanguage.Pick("タイトルへ帰還", "RETURNING")
            : UiLanguage.Pick("戦場へ出撃中", "NOW LOADING");
        ribbon.SetMode(isTitle ? "LOADING" : "SORTIE", -170f, 9f);

        if (isTitle)
        {
            destLabel.text = UiLanguage.Pick("エレメントシフト", "ELEMENT SHIFT");
            loadoutStrip.SetActive(false);
        }
        else
        {
            string stageName = BattleLobby.StageTitle(BattleLoadout.StageForScene(sceneName));
            string modeSuffix = BattleLoadout.IsEndless ? UiLanguage.Pick("  ·  ∞ エンドレス", "  ·  ∞ ENDLESS") : "";
            destLabel.text = stageName + modeSuffix;

            BattleLoadout.GetForScene(sceneName, out var first, out var second);
            crest1.SetElement(first, ElementUtil.GetColor(first));
            crest2.SetElement(second, ElementUtil.GetColor(second));
            string reaction = ElementReactions.Name(first, second);
            string e1 = UiLanguage.Translate(ElementUtil.GetLabel(first));
            string e2 = UiLanguage.Translate(ElementUtil.GetLabel(second));
            loadoutLabel.text = UiLanguage.Pick($"装備紋章：{e1} × {e2}　〔{reaction}〕",
                                                $"Crests: {e1} × {e2}  [{reaction}]");
            loadoutStrip.SetActive(true);
        }

        if (!isTitle && !BattleLoadout.IsTutorial)
        {
            if (BattleLoadout.IsEndless)
            {
                int best = SaveManager.Load().BestScoreFor(BattleLoadout.StageForScene(sceneName), BattleMode.Endless);
                tipLabel.text = best > 0
                    ? UiLanguage.Pick($"目標　コンボをつなぎ、この戦場の自己ベスト {best:N0} 点を超えよう",
                        $"GOAL   Chain combos to beat your best here: {best:N0} pts")
                    : UiLanguage.Pick($"目標　生き延びてスコアを伸ばそう。{EnemySpawner.KillsPerEndlessPhase}体撃破ごとに敵が強くなる",
                        $"GOAL   Survive and score. Enemies get stronger every {EnemySpawner.KillsPerEndlessPhase} kills.");
            }
            else
                tipLabel.text = UiLanguage.Pick(
                    $"目標　{EnemySpawner.EnemiesPerWave}体 × {EnemySpawner.WaveCount}ウェーブ（計{GameManager.KillGoal}体）を突破して、ボスを倒せ",
                    $"GOAL   Defeat {EnemySpawner.WaveCount} waves of {EnemySpawner.EnemiesPerWave} ({GameManager.KillGoal} enemies), then beat the boss.");
        }
        else
        {
            var tip = Tips[Random.Range(0, Tips.Length)];
            tipLabel.text = UiLanguage.Pick(tip.ja, tip.en);
        }
    }

    void SpinSeal()
    {
        if (sealRect != null)
            sealRect.localEulerAngles = new Vector3(0f, 0f, -Time.unscaledTime * 52f);
    }

    void SetProgress(float value)
    {
        float p = Mathf.Clamp01(value);
        progressFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, ProgressBarWidth * p);
        percentLabel.text = Mathf.RoundToInt(p * 100f) + "%";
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

    static Image FullImage(string name, Transform parent, Color color)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.rectTransform.SetParent(parent, false);
        img.rectTransform.anchorMin = Vector2.zero;
        img.rectTransform.anchorMax = Vector2.one;
        img.rectTransform.offsetMin = new Vector2(-300f, -300f);
        img.rectTransform.offsetMax = new Vector2(300f, 300f);
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static Image Box(string name, Transform parent, Vector2 pos, Vector2 size, Color color)
    {
        var img = Rect(name, parent, pos, size).gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static void Chamfer(Transform parent, string name, Vector2 pos, Vector2 size, float cut, Color color, bool outline, float stroke = 1.5f)
    {
        var g = Rect(name, parent, pos, size).gameObject.AddComponent<ElementCrestGraphic>();
        g.shape = outline ? ElementCrestGraphic.ShapeKind.ChamferOutline : ElementCrestGraphic.ShapeKind.ChamferBox;
        g.cut = cut;
        g.stroke = stroke;
        g.color = color;
        g.raycastTarget = false;
    }

    Text MakeText(string name, Transform parent, Vector2 pos, Vector2 size, int fontSize, Color color, TextAnchor align, bool display)
    {
        var t = Rect(name, parent, pos, size).gameObject.AddComponent<Text>();
        t.font = display ? UiLanguage.DisplayFont : latinFont;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = align;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = Mathf.Min(13, fontSize);
        t.resizeTextMaxSize = fontSize;
        t.raycastTarget = false;
        return t;
    }
}
