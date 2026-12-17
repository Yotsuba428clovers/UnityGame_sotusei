using UnityEngine;
using UnityEngine.UI;

// ブレイク／結界破壊時に左上HPバーの直下へ鋭く差し込まれるコンパクトな「3D主人公の目元カットイン」
// 戦闘視界を一切塞がず、実際の3Dモデル頭部ボーンを専用アップカメラ＋RenderTextureでライブ描画する
public sealed class BreakEyeCutIn : MonoBehaviour
{
    static BreakEyeCutIn instance;

    Canvas canvas;
    RectTransform stripRoot;
    CanvasGroup stripGroup;
    RawImage eyeImage;
    Image topRail, bottomRail, leftFlare, accentFlash;
    Text tagText;
    readonly RectTransform[] speedLines = new RectTransform[5];
    readonly float[] lineSpeeds = new float[5];

    RenderTexture eyeRT;
    Camera eyeCam;
    Light eyeKeyLight;

    PlayerCombat cachedPlayer;
    Transform headBone;
    bool active;
    float elapsed;
    float duration = .72f;
    float lastTriggerAt = -10f;
    Color accentColor = new Color(1f, .24f, .28f, 1f);

    public static void Trigger(Element element, bool isBossBreak)
    {
        if (instance != null && !isBossBreak && Time.unscaledTime - instance.lastTriggerAt < 1.6f)
            return;
        Prepare();
        instance.Play(element, isBossBreak);
    }

    // Allocate the strip and its render target during battle setup, not on
    // the frame that also resolves a crowd of hits and the first ward break.
    internal static void Prepare()
    {
        if (instance != null) return;
        var go = new GameObject("Break Eye CutIn");
        instance = go.AddComponent<BreakEyeCutIn>();
        instance.Build();
    }

    void Build()
    {
        // 横長目元ストリップ専用の鮮明な RenderTexture
        eyeRT = new RenderTexture(640, 160, 16, RenderTextureFormat.ARGB32);
        eyeRT.name = "BreakEyeCutIn_RT";
        eyeRT.antiAliasing = 2;
        eyeRT.Create();

        var camGo = new GameObject("Break Eye Camera");
        camGo.transform.SetParent(transform, false);
        eyeCam = camGo.AddComponent<Camera>();
        eyeCam.targetTexture = eyeRT;
        eyeCam.clearFlags = CameraClearFlags.SolidColor;
        eyeCam.backgroundColor = new Color(.14f, .05f, .08f, 1f);
        eyeCam.fieldOfView = 15.5f;
        eyeCam.nearClipPlane = .05f;
        eyeCam.farClipPlane = 8f;
        eyeCam.depth = -20f;
        eyeCam.allowHDR = false;
        eyeCam.enabled = false;

        var lightGo = new GameObject("Break Eye KeyLight");
        lightGo.transform.SetParent(camGo.transform, false);
        eyeKeyLight = lightGo.AddComponent<Light>();
        eyeKeyLight.type = LightType.Point;
        eyeKeyLight.range = 3.2f;
        eyeKeyLight.intensity = 1.9f;
        eyeKeyLight.color = new Color(1f, .97f, .92f);
        eyeKeyLight.enabled = false;

        var canvasGo = new GameObject("Break Eye Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 48;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        // 左上 HP バー直下（y=-128）にスッと差し込まれるコンパクト目元ストリップ（視界を邪魔しない）
        stripRoot = new GameObject("Eye Slash Strip", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        stripRoot.SetParent(canvasGo.transform, false);
        stripRoot.anchorMin = stripRoot.anchorMax = new Vector2(0f, 1f);
        stripRoot.pivot = new Vector2(0f, .5f);
        stripRoot.anchoredPosition = new Vector2(28f, -138f);
        stripRoot.sizeDelta = new Vector2(408f, 92f);
        stripGroup = stripRoot.GetComponent<CanvasGroup>();
        stripGroup.blocksRaycasts = false;
        stripGroup.interactable = false;

        // 外枠シャドウ＆ベースマスク
        var maskGo = new GameObject("Strip Mask", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        var maskRt = maskGo.GetComponent<RectTransform>();
        maskRt.SetParent(stripRoot, false);
        maskRt.anchorMin = Vector2.zero;
        maskRt.anchorMax = Vector2.one;
        maskRt.offsetMin = maskRt.offsetMax = Vector2.zero;
        var maskBg = maskGo.GetComponent<Image>();
        maskBg.color = new Color(.06f, .05f, .09f, .96f);
        maskBg.raycastTarget = false;

        // ライブ3D目元ポートレート（少し右寄りズームで両目〜前髪を鮮烈に捉える）
        var rawGo = new GameObject("Live Eye Portrait", typeof(RectTransform), typeof(RawImage));
        var rawRt = rawGo.GetComponent<RectTransform>();
        rawRt.SetParent(maskRt, false);
        rawRt.anchorMin = rawRt.anchorMax = new Vector2(.5f, .5f);
        rawRt.anchoredPosition = new Vector2(28f, -2f);
        rawRt.sizeDelta = new Vector2(440f, 110f);
        eyeImage = rawGo.GetComponent<RawImage>();
        eyeImage.texture = eyeRT;
        eyeImage.raycastTarget = false;

        // 参考動画2枚目上段の左端の紅蓮／属性発光フレアグラデーション
        var flareGo = new GameObject("Left Elemental Flare", typeof(RectTransform), typeof(ElementCrestGraphic));
        var flareRt = flareGo.GetComponent<RectTransform>();
        flareRt.SetParent(maskRt, false);
        flareRt.anchorMin = new Vector2(0f, 0f);
        flareRt.anchorMax = new Vector2(0f, 1f);
        flareRt.pivot = new Vector2(0f, .5f);
        flareRt.anchoredPosition = Vector2.zero;
        flareRt.sizeDelta = new Vector2(180f, 0f);
        var flareG = flareGo.GetComponent<ElementCrestGraphic>();
        flareG.shape = ElementCrestGraphic.ShapeKind.HorizontalGradientLeft;
        flareG.color = new Color(.95f, .18f, .24f, .86f);
        flareG.raycastTarget = false;

        leftFlare = new GameObject("Left Edge Glow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        leftFlare.rectTransform.SetParent(maskRt, false);
        leftFlare.rectTransform.anchorMin = new Vector2(0f, 0f);
        leftFlare.rectTransform.anchorMax = new Vector2(0f, 1f);
        leftFlare.rectTransform.pivot = new Vector2(0f, .5f);
        leftFlare.rectTransform.anchoredPosition = Vector2.zero;
        leftFlare.rectTransform.sizeDelta = new Vector2(8f, 0f);
        leftFlare.color = Color.white;
        leftFlare.raycastTarget = false;

        // 高速スピード線
        for (int i = 0; i < speedLines.Length; i++)
        {
            var ln = new GameObject("SpeedLine " + i, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            ln.rectTransform.SetParent(maskRt, false);
            ln.raycastTarget = false;
            speedLines[i] = ln.rectTransform;
        }

        // 右下隅のシャープな BREAK!! タグ
        var tagBg = new GameObject("Tag Bg", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        tagBg.rectTransform.SetParent(maskRt, false);
        tagBg.rectTransform.anchorMin = tagBg.rectTransform.anchorMax = new Vector2(1f, 0f);
        tagBg.rectTransform.pivot = new Vector2(1f, 0f);
        tagBg.rectTransform.anchoredPosition = Vector2.zero;
        tagBg.rectTransform.sizeDelta = new Vector2(158f, 28f);
        tagBg.color = new Color(.04f, .05f, .09f, .84f);
        tagBg.raycastTarget = false;

        var tagGo = new GameObject("Tag Text", typeof(RectTransform), typeof(Text));
        var tagRt = tagGo.GetComponent<RectTransform>();
        tagRt.SetParent(tagBg.transform, false);
        tagRt.anchorMin = Vector2.zero;
        tagRt.anchorMax = Vector2.one;
        tagRt.offsetMin = new Vector2(6f, 0f);
        tagRt.offsetMax = new Vector2(-8f, 0f);
        tagText = tagGo.GetComponent<Text>();
        tagText.font = UiLanguage.DisplayFont;
        tagText.fontSize = 18;
        tagText.color = new Color(1f, .92f, .48f);
        tagText.alignment = TextAnchor.MiddleRight;
        tagText.raycastTarget = false;

        // 登場瞬間の一閃フラッシュ
        accentFlash = new GameObject("Entry Flash", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        accentFlash.rectTransform.SetParent(maskRt, false);
        accentFlash.rectTransform.anchorMin = Vector2.zero;
        accentFlash.rectTransform.anchorMax = Vector2.one;
        accentFlash.rectTransform.offsetMin = accentFlash.rectTransform.offsetMax = Vector2.zero;
        accentFlash.color = Color.clear;
        accentFlash.raycastTarget = false;

        topRail = CreateRail(stripRoot, "Top Rail", 46f, 3f);
        bottomRail = CreateRail(stripRoot, "Bottom Rail", -46f, 3f);

        canvas.enabled = false;
    }

    static Image CreateRail(Transform parent, string name, float y, float h)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.rectTransform.SetParent(parent, false);
        img.rectTransform.anchorMin = new Vector2(0f, .5f);
        img.rectTransform.anchorMax = new Vector2(1f, .5f);
        img.rectTransform.anchoredPosition = new Vector2(0f, y);
        img.rectTransform.sizeDelta = new Vector2(0f, h);
        img.raycastTarget = false;
        return img;
    }

    void SetVisible(bool visible)
    {
        if (canvas.enabled != visible) canvas.enabled = visible;
        if (eyeCam.enabled != visible) eyeCam.enabled = visible;
        if (eyeKeyLight.enabled != visible) eyeKeyLight.enabled = visible;
    }

    void Play(Element element, bool isBossBreak)
    {
        // Do not advance the gameplay random stream at battle load.
        if (lineSpeeds[0] == 0f)
        {
            for (int i = 0; i < speedLines.Length; i++)
            {
                var line = speedLines[i];
                float y = Mathf.Lerp(-34f, 34f, i / (float)(speedLines.Length - 1));
                line.anchoredPosition = new Vector2(Random.Range(-180f, 180f), y);
                line.sizeDelta = new Vector2(Random.Range(60f, 150f), Random.Range(1.2f, 2.6f));
                line.GetComponent<Image>().color = new Color(1f, .96f, .86f, Random.Range(.28f, .58f));
                lineSpeeds[i] = Random.Range(950f, 1650f);
            }
        }

        if (cachedPlayer == null)
        {
            cachedPlayer = FindFirstObjectByType<PlayerCombat>();
            if (cachedPlayer != null)
            {
                var anim = cachedPlayer.GetComponentInChildren<Animator>();
                if (anim != null && anim.isHuman) headBone = anim.GetBoneTransform(HumanBodyBones.Head);
            }
        }
        if (cachedPlayer == null) return;

        lastTriggerAt = Time.unscaledTime;
        active = true;
        elapsed = 0f;
        duration = isBossBreak ? .85f : .68f;

        Color elemCol = ElementUtil.GetColor(element);
        accentColor = isBossBreak ? Color.Lerp(new Color(1f, .28f, .24f), new Color(1f, .86f, .34f), .45f)
                                  : Color.Lerp(elemCol, new Color(1f, .32f, .26f), .35f);
        topRail.color = Color.Lerp(accentColor, Color.white, .45f);
        bottomRail.color = accentColor;
        leftFlare.color = Color.Lerp(accentColor, Color.white, .55f);
        eyeCam.backgroundColor = Color.Lerp(new Color(.12f, .05f, .08f, 1f), accentColor, .28f);

        var flareGraphic = stripRoot.GetComponentInChildren<ElementCrestGraphic>();
        if (flareGraphic != null) flareGraphic.color = new Color(accentColor.r, accentColor.g, accentColor.b, .84f);

        tagText.font = UiLanguage.DisplayFont;
        tagText.color = Color.Lerp(accentColor, Color.white, .55f);
        tagText.text = isBossBreak ? UiLanguage.Pick("BREAK!!", "BREAK!!") : UiLanguage.Pick("結界粉砕!!", "WARD BREAK!!");

        SetVisible(!SettingsMenu.IsOpen && !cachedPlayer.IsUltimateWindup);
        UpdateEyeCamera(0f);
    }

    void UpdateEyeCamera(float norm)
    {
        if (cachedPlayer == null || eyeCam == null) return;
        Vector3 headPos = headBone != null ? headBone.position : cachedPlayer.transform.position + Vector3.up * 1.46f;
        Vector3 eyeFocus = headPos + Vector3.up * .055f;
        Vector3 fwd = cachedPlayer.transform.forward;
        Vector3 right = cachedPlayer.transform.right;

        // 目元へ鋭く寄ったクローズアップ（再生中にわずかにズームイン）
        float dist = Mathf.Lerp(.74f, .64f, Ease.OutCubic(norm));
        float side = Mathf.Lerp(.11f, .06f, Ease.OutQuad(norm));
        Vector3 camPos = eyeFocus + fwd * dist + right * side + Vector3.up * .01f;
        eyeCam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(eyeFocus - camPos, Vector3.up));
    }

    void LateUpdate()
    {
        if (!active) return;
        if (SettingsMenu.IsOpen || (cachedPlayer != null && cachedPlayer.IsUltimateWindup))
        {
            SetVisible(false);
            return;
        }
        SetVisible(true);

        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        elapsed += dt;
        float norm = Mathf.Clamp01(elapsed / duration);

        UpdateEyeCamera(norm);

        // 左端から鋭く差し込み (0..0.15) → 鮮烈ホールド (0.15..0.78) → 左へ引き抜く (0.78..1.0)
        float x;
        float sy;
        float alpha;
        if (norm < .15f)
        {
            float p = Ease.OutQuint(norm / .15f);
            x = Mathf.Lerp(-360f, 28f, p);
            sy = Mathf.Lerp(.35f, 1f, p);
            alpha = Mathf.Clamp01(p * 1.8f);
        }
        else if (norm < .78f)
        {
            float p = (norm - .15f) / .63f;
            x = Mathf.Lerp(28f, 36f, p);
            sy = 1f;
            alpha = 1f;
        }
        else
        {
            float p = Ease.InCubic((norm - .78f) / .22f);
            x = Mathf.Lerp(36f, -380f, p);
            sy = Mathf.Lerp(1f, .18f, p);
            alpha = 1f - p;
        }

        stripRoot.anchoredPosition = new Vector2(x, -138f);
        stripRoot.localScale = new Vector3(1f, Mathf.Max(.02f, sy), 1f);
        stripGroup.alpha = alpha;

        accentFlash.color = new Color(1f, .96f, .88f, Mathf.Clamp01(1f - norm / .18f) * .68f);

        for (int i = 0; i < speedLines.Length; i++)
        {
            var p = speedLines[i].anchoredPosition;
            p.x += lineSpeeds[i] * dt;
            if (p.x > 260f) p.x = -260f;
            speedLines[i].anchoredPosition = p;
        }

        if (elapsed >= duration)
        {
            active = false;
            SetVisible(false);
        }
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (eyeRT != null) { eyeRT.Release(); Destroy(eyeRT); }
    }
}
