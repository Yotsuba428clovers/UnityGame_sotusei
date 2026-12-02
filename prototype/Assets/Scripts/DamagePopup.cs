using UnityEngine;
using DG.Tweening;
using DgEase = DG.Tweening.Ease;

// DOTween による ZZZ / 原神 級の弾けるダメージ＆状態テキストポップアップ（ヒットストップ中も滑らか）
public class DamagePopup : MonoBehaviour
{
    public static Font CustomFont;
    static Font osFont;
    TextMesh tm;
    Sequence seq;

    public static void Spawn(Vector3 pos, float damage, Color color, bool weak)
    {
        SpawnInternal(pos, Mathf.RoundToInt(damage).ToString() + (weak ? "!" : ""), color,
            weak ? 66 : 46, 0.08f, weak ? 0.88f : 0.76f, weak ? 1.55f : 1.18f, weak ? 1.28f : 1.04f, false, weak);
    }

    // 結界ガード・刻印付与・結界破壊・スキル名などの強調ワールド文字ポップアップ
    public static void SpawnText(Vector3 pos, string label, Color color, bool large = false)
    {
        SpawnInternal(pos, label, color, large ? 58 : 42, large ? 0.085f : 0.072f,
            large ? 1.05f : 0.85f, large ? 1.72f : 1.32f, large ? 1.35f : 1.15f, true, large);
    }

    static void SpawnInternal(Vector3 pos, string text, Color color, int fontSize, float charSize,
        float duration, float height, float scale, bool preferUiFont, bool dramatic)
    {
        Font font = preferUiFont ? UiLanguage.DisplayFont : CustomFont;
        if (font == null) font = UiLanguage.JapaneseFont;
        if (font == null)
        {
            if (osFont == null) osFont = Font.CreateDynamicFontFromOSFont("Arial", 32);
            font = osFont;
        }

        var go = new GameObject("DamagePopup");
        Vector3 jitter = new Vector3(Random.Range(-0.36f, 0.36f), 0f, Random.Range(-0.36f, 0.36f));
        go.transform.position = pos + jitter;

        var tm = go.AddComponent<TextMesh>();
        tm.font = font;
        tm.text = text;
        tm.fontSize = fontSize;
        tm.characterSize = charSize;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = color;
        go.GetComponent<MeshRenderer>().material = font.material;

        var p = go.AddComponent<DamagePopup>();
        p.tm = tm;
        p.PlayDotween(go.transform.position, new Vector3(jitter.x * 1.45f, height, jitter.z * 1.45f), duration, scale, dramatic);
        EnemyCutInVisibility.Track(go);
    }

    void PlayDotween(Vector3 startPos, Vector3 travel, float duration, float peakScale, bool dramatic)
    {
        transform.localScale = new Vector3(peakScale * 1.42f, peakScale * 0.42f, 1f);
        if (Camera.main != null) transform.rotation = Camera.main.transform.rotation;

        seq = DOTween.Sequence().SetUpdate(true);
        // 1) 初速キレキレの弾性上昇（Ease.OutExpo）
        seq.Join(transform.DOMove(startPos + travel, duration).SetEase(DgEase.OutExpo));
        // 2) Squash & Stretch からの OutBack 弾けポップ
        seq.Join(transform.DOScale(Vector3.one * (peakScale * (dramatic ? 1.16f : 1.02f)), 0.16f).SetEase(DgEase.OutBack, 2.2f));
        seq.Insert(0.16f, transform.DOScale(Vector3.one * (peakScale * 0.92f), 0.18f).SetEase(DgEase.OutQuad));
        // 3) 後半で透明になりながらスッと退場
        float fadeStart = duration * 0.56f;
        float fadeLen = duration * 0.44f;
        seq.Insert(fadeStart, DOTween.To(() => tm.color.a, a =>
        {
            if (tm == null) return;
            Color c = tm.color;
            c.a = a;
            tm.color = c;
        }, 0f, fadeLen).SetEase(DgEase.InQuad));
        seq.Insert(fadeStart, transform.DOScale(Vector3.one * (peakScale * 0.72f), fadeLen).SetEase(DgEase.InQuad));
        seq.OnComplete(() => { if (this != null) Destroy(gameObject); });
    }

    void LateUpdate()
    {
        if (Camera.main != null) transform.rotation = Camera.main.transform.rotation;
    }

    void OnDestroy()
    {
        if (seq != null && seq.IsActive()) seq.Kill();
    }
}
