using UnityEngine;
using DG.Tweening;
using DgEase = DG.Tweening.Ease;

// DOTween による ZZZ / 原神 級の弾ける属性別ダメージ＆状態テキストポップアップ（ヒットストップ中も滑らか）
[DefaultExecutionOrder(150)]
public class DamagePopup : MonoBehaviour
{
    public enum DamageKind
    {
        Light,      // 通常攻撃（装備属性の明るいティント）
        Elemental,  // 強攻撃・派生・シフト・カウンター（鮮烈な属性色）
        Reaction,   // 元素反応ダメージ（反応カラー＋強調バウンド）
        Ultimate,   // 必殺技（最大サイズ・高輝度属性色）
        DoT         // 炎上・風領域などの継続ダメージ（軽快な小型属性色）
    }

    public static Font CustomFont;
    static Font osFont;

    static readonly Vector2[] OutlineDirs =
    {
        new Vector2(-1f, -1f),
        new Vector2( 1f, -1f),
        new Vector2(-1f,  1f),
        new Vector2( 1f,  1f)
    };

    TextMesh tm;
    TextMesh[] outlines;
    Sequence seq;
    Vector2 sizeOverCap;

    // The per-enemy burst budget spans a frame; this budget spans visible numbers.
    // Never group, round again, or change damage. Only sample nearby visual duplicates.
    static readonly DamagePopup[] numbers = new DamagePopup[8];
    int numberSlot = -1;
    Vector3 landing;
    float born;
    bool emphasized;

    static int ReserveNumber(Camera cam, ref Vector3 start, ref Vector3 end, ref float scale,
        float em, bool priority)
    {
        var point = cam.WorldToViewportPoint(end);
        if (point.z <= cam.nearClipPlane) return -1;

        // TextMesh uses tenths of a world unit per characterSize per font pixel.
        // Keep the punch, but prevent a close target from filling the top HUD.
        float projected = cam.WorldToViewportPoint(end + cam.transform.up * em).y - point.y;
        if (projected > 0f) scale = Mathf.Min(scale, (priority ? .065f : .052f) / projected);
        if (point.y > .79f)
        {
            point.y = .79f;
            end = cam.ViewportToWorldPoint(point);
            var origin = cam.WorldToViewportPoint(start);
            if (origin.y > .75f)
            {
                origin.y = .75f;
                start = cam.ViewportToWorldPoint(origin);
            }
        }

        int free = -1, replace = -1;
        float oldest = float.MaxValue;
        for (int i = 0; i < numbers.Length; ++i)
        {
            var other = numbers[i];
            if (!other) { free = i; continue; }
            var there = cam.WorldToViewportPoint(other.landing);
            bool outranks = priority && !other.emphasized;
            bool freshHit = Time.unscaledTime - other.born > .32f && (priority || !other.emphasized);
            if (Mathf.Abs(there.x - point.x) < .075f && Mathf.Abs(there.y - point.y) < .063f)
                return outranks || freshHit ? i : -1;
            if ((outranks || freshHit) && other.born < oldest)
            {
                oldest = other.born;
                replace = i;
            }
        }
        return free >= 0 ? free : replace;
    }

    // 既存呼び出し互換（汎用カラー指定）
    public static void Spawn(Vector3 pos, float damage, Color color, bool weak)
    {
        SpawnInternal(pos, Mathf.RoundToInt(damage).ToString() + (weak ? "!" : ""), color,
            weak ? 66 : 46, 0.08f, weak ? 0.88f : 0.76f, weak ? 1.55f : 1.18f, weak ? 1.28f : 1.04f,
            false, weak, weak);
    }

    // 属性別カラー・階層演出付きダメージポップアップ
    public static void SpawnElemental(Vector3 pos, float damage, Element? element, DamageKind kind, Color? customColor = null)
    {
        int rounded = Mathf.Max(1, Mathf.RoundToInt(damage));
        Color col = customColor ?? (element.HasValue ? GetElementDamageColor(element.Value, kind) : Color.white);
        if (customColor.HasValue && kind == DamageKind.Reaction)
            col = Color.Lerp(customColor.Value, Color.white, 0.14f);

        string suffix = kind == DamageKind.Ultimate ? "!!" : kind == DamageKind.Reaction ? "!" : "";
        int fontSize;
        float charSize, duration, height, scale, yBoost;
        bool bold, flashWhite;

        switch (kind)
        {
            case DamageKind.Ultimate:
                fontSize = 72; charSize = 0.086f; duration = 1.02f; height = 1.85f; scale = 1.38f; yBoost = 0.35f;
                bold = true; flashWhite = true;
                break;
            case DamageKind.Reaction:
                fontSize = 64; charSize = 0.084f; duration = 0.96f; height = 1.72f; scale = 1.30f; yBoost = 0.52f;
                bold = true; flashWhite = true;
                break;
            case DamageKind.Elemental:
                fontSize = 54; charSize = 0.082f; duration = 0.84f; height = 1.42f; scale = 1.15f; yBoost = 0.14f;
                bold = true; flashWhite = false;
                break;
            case DamageKind.DoT:
                fontSize = 38; charSize = 0.072f; duration = 0.64f; height = 0.95f; scale = 0.92f; yBoost = -0.10f;
                bold = false; flashWhite = false;
                break;
            default: // Light
                fontSize = 44; charSize = 0.078f; duration = 0.72f; height = 1.12f; scale = 1.00f; yBoost = 0f;
                bold = false; flashWhite = false;
                break;
        }

        SpawnInternal(pos + Vector3.up * yBoost, rounded.ToString() + suffix, col,
            fontSize, charSize, duration, height, scale, false, bold, flashWhite);
    }

    public static Color GetElementDamageColor(Element element, DamageKind kind)
    {
        // ElementUtil.GetColor を唯一の基準として厳守（炎=紅蓮オレンジ, 氷=氷結シアン, 雷=紫雷バイオレット, 風=翠風エメラルド）
        Color baseCol = ElementUtil.GetColor(element);
        switch (kind)
        {
            case DamageKind.Light:
                return Color.Lerp(baseCol, Color.white, 0.34f);
            case DamageKind.Ultimate:
                return Color.Lerp(baseCol, Color.white, 0.16f);
            case DamageKind.Reaction:
                return Color.Lerp(baseCol, Color.white, 0.10f);
            case DamageKind.DoT:
                return Color.Lerp(baseCol, Color.white, 0.06f);
            default: // Elemental
                return Color.Lerp(baseCol, Color.white, 0.08f);
        }
    }

    static Color GetOutlineColor(Color mainColor)
    {
        return new Color(mainColor.r * 0.11f, mainColor.g * 0.09f, mainColor.b * 0.13f, 0.95f);
    }

    // 結界ガード・刻印付与・結界破壊・スキル名などの強調ワールド文字ポップアップ
    public static void SpawnText(Vector3 pos, string label, Color color, bool large = false)
    {
        SpawnInternal(pos, label, color, large ? 58 : 42, large ? 0.085f : 0.072f,
            large ? 1.05f : 0.85f, large ? 1.72f : 1.32f, large ? 1.35f : 1.15f,
            true, large, large);
    }

    static void SpawnInternal(Vector3 pos, string text, Color color, int fontSize, float charSize,
        float duration, float height, float scale, bool preferUiFont, bool dramatic, bool flashWhite)
    {
        Font font = preferUiFont ? UiLanguage.DisplayFont : CustomFont;
        if (font == null) font = UiLanguage.JapaneseFont;
        if (font == null)
        {
            if (osFont == null) osFont = Font.CreateDynamicFontFromOSFont("Arial", 32);
            font = osFont;
        }

        Vector3 jitter = new Vector3(Random.Range(-0.42f, 0.42f), Random.Range(-0.08f, 0.16f), Random.Range(-0.42f, 0.42f));
        Vector3 start = pos + jitter;
        Vector3 end = start + new Vector3(jitter.x * 1.45f, height, jitter.z * 1.45f);
        int slot = -1;
        // Preserve the random stream and all authored skill / ward messages.
        var cam = Camera.main;
        if (!preferUiFont && cam)
        {
            slot = ReserveNumber(cam, ref start, ref end, ref scale, charSize * fontSize * .1f, flashWhite);
            if (slot < 0) return;
            if (numbers[slot]) Destroy(numbers[slot].gameObject);
        }

        var go = new GameObject("DamagePopup");
        go.transform.position = start;

        FontStyle style = dramatic ? FontStyle.Bold : FontStyle.Normal;

        // 1) 背面：4方向アウトラインを先に生成（sortingOrder = 0, +Z背面）
        var mainGo = new GameObject("MainText");
        mainGo.transform.SetParent(go.transform, false);
        mainGo.transform.localPosition = new Vector3(0f, 0f, -0.025f);
        Color outlineCol = GetOutlineColor(color);
        float outOffset = charSize * fontSize * 0.0065f;
        var outlines = new TextMesh[OutlineDirs.Length];
        for (int i = 0; i < OutlineDirs.Length; i++)
        {
            var oGo = new GameObject("Outline");
            oGo.transform.SetParent(mainGo.transform, false);
            oGo.transform.localPosition = new Vector3(OutlineDirs[i].x * outOffset, OutlineDirs[i].y * outOffset, 0.05f);
            var otm = oGo.AddComponent<TextMesh>();
            otm.font = font;
            otm.fontStyle = style;
            otm.text = text;
            otm.fontSize = fontSize;
            otm.characterSize = charSize;
            otm.anchor = TextAnchor.MiddleCenter;
            otm.color = outlineCol;
            var omr = oGo.GetComponent<MeshRenderer>();
            omr.material = font.material;
            omr.sortingOrder = 0;
            omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            omr.receiveShadows = false;
            outlines[i] = otm;
        }

        // 2) 前面：鮮やかな属性カラー本体を最後に生成（sortingOrder = 2, -Z前面で確実に縁取りの上へ描画）
        var tm = mainGo.AddComponent<TextMesh>();
        tm.font = font;
        tm.fontStyle = style;
        tm.text = text;
        tm.fontSize = fontSize;
        tm.characterSize = charSize;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = flashWhite ? Color.Lerp(color, Color.white, 0.55f) : color;
        var mainMr = mainGo.GetComponent<MeshRenderer>();
        mainMr.material = font.material;
        mainMr.sortingOrder = 2;
        mainMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mainMr.receiveShadows = false;

        var p = go.AddComponent<DamagePopup>();
        p.tm = tm;
        p.outlines = outlines;
        // Include the outline in the cap. Bounds may not have populated yet on
        // a newly requested dynamic font, so use a conservative em fallback.
        float em = fontSize * charSize * .1f;
        Vector3 glyphSize = mainMr.localBounds.size;
        float width = glyphSize.x > .001f ? glyphSize.x : em * text.Length * (preferUiFont ? .88f : .60f);
        float maxH = preferUiFont ? .046f : flashWhite ? .065f : .052f;
        p.sizeOverCap = new Vector2((width + 2f * outOffset) / (preferUiFont ? .255f : .16f),
                                  (Mathf.Max(em, glyphSize.y) + 2f * outOffset) / maxH);
        if (slot >= 0)
        {
            numbers[slot] = p;
            p.numberSlot = slot;
            p.landing = end;
            p.born = Time.unscaledTime;
            p.emphasized = flashWhite; // weak point, reaction or ultimate
        }
        p.PlayDotween(start, end - start, duration, scale, dramatic, color, outlineCol, flashWhite);
        EnemyCutInVisibility.Track(go);
    }

    void PlayDotween(Vector3 startPos, Vector3 travel, float duration, float peakScale,
        bool dramatic, Color targetColor, Color outlineBase, bool flashWhite)
    {
        transform.localScale = new Vector3(peakScale * 1.44f, peakScale * 0.40f, 1f);
        if (Camera.main != null) transform.rotation = Camera.main.transform.rotation;

        seq = DOTween.Sequence().SetUpdate(true);
        // 1) 初速キレキレの弾性上昇（Ease.OutExpo）
        seq.Join(transform.DOMove(startPos + travel, duration).SetEase(DgEase.OutExpo));
        // 2) Squash & Stretch からの OutBack 弾けポップ
        seq.Join(transform.DOScale(Vector3.one * (peakScale * (dramatic ? 1.20f : 1.04f)), 0.15f).SetEase(DgEase.OutBack, 2.3f));
        seq.Insert(0.15f, transform.DOScale(Vector3.one * (peakScale * 0.93f), 0.18f).SetEase(DgEase.OutQuad));
        // 2.5) 強撃・反応・必殺技は白熱フラッシュから瞬時に属性色へ沈み込むZZZ風ヒット感
        if (flashWhite)
        {
            seq.Insert(0f, DOTween.To(() => 0f, t =>
            {
                if (tm == null) return;
                Color c = Color.Lerp(Color.Lerp(targetColor, Color.white, 0.65f), targetColor, t);
                c.a = tm.color.a;
                tm.color = c;
            }, 1f, 0.14f).SetEase(DgEase.OutQuad));
        }
        // 3) 後半で本体・アウトライン共に滑らかに透明フェード退場
        float fadeStart = duration * 0.56f;
        float fadeLen = duration * 0.44f;
        seq.Insert(fadeStart, DOTween.To(() => 1f, a =>
        {
            if (tm != null)
            {
                Color c = tm.color;
                c.a = a;
                tm.color = c;
            }
            if (outlines != null)
            {
                Color oc = outlineBase;
                oc.a = outlineBase.a * a;
                for (int i = 0; i < outlines.Length; i++)
                    if (outlines[i] != null) outlines[i].color = oc;
            }
        }, 0f, fadeLen).SetEase(DgEase.InQuad));
        seq.Insert(fadeStart, transform.DOScale(Vector3.one * (peakScale * 0.72f), fadeLen).SetEase(DgEase.InQuad));
        seq.OnComplete(() => { if (this != null) Destroy(gameObject); });
    }

    // Run after CameraFollow. A blink can move a once-distant label right
    // against the lens. Fit only its glyphs; the parent still runs the original
    // DOTween animation, so moving away recovers the exact unmodified punch.
    void LateUpdate()
    {
        var cam = Camera.main;
        if (!cam || !tm) return;
        var cameraTransform = cam.transform;
        transform.rotation = cameraTransform.rotation;
        Vector3 offset = transform.position - cameraTransform.position;
        Vector3 pulse = transform.lossyScale;
        float depth = Vector3.Dot(offset, cameraTransform.forward) - .025f * Mathf.Abs(pulse.z);
        float fit = 0f;
        if (depth > cam.nearClipPlane)
        {
            float units = .5f * Mathf.Abs(cam.projectionMatrix.m11) / (cam.orthographic ? 1f : depth);
            float relative = units * Mathf.Max(Mathf.Abs(pulse.y) * sizeOverCap.y,
                Mathf.Abs(pulse.x) * sizeOverCap.x / Mathf.Max(.01f, cam.aspect));
            // Continuous knee, no delayed response on a camera cut.
            float blend = Mathf.Clamp01((relative - .85f) / .30f);
            fit = 1f / (relative < 1.15f ? 1f + .15f * blend * blend : relative);
            fit *= Mathf.SmoothStep(0f, 1f, (depth - cam.nearClipPlane) / .12f);
        }
        Transform glyphs = tm.transform;
        glyphs.localScale = Vector3.one * fit;
        glyphs.localPosition = Vector3.back * (.025f * fit);
    }

    void OnDestroy()
    {
        if (numberSlot >= 0 && numbers[numberSlot] == this) numbers[numberSlot] = null;
        if (seq != null && seq.IsActive()) seq.Kill();
    }
}
