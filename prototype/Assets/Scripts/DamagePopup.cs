using UnityEngine;

// ダメージ数字および状態・結界テキストポップアップ
public class DamagePopup : MonoBehaviour
{
    public static Font CustomFont;   // 指定があればこのフォントを使う
    static Font osFont;
    TextMesh tm;
    float t;
    float life = 0.8f;
    float riseSpeed = 1.5f;
    float startScale = 1f;

    public static void Spawn(Vector3 pos, float damage, Color color, bool weak)
    {
        SpawnInternal(pos, Mathf.RoundToInt(damage).ToString() + (weak ? "!" : ""), color,
            weak ? 64 : 44, 0.08f, 0.8f, 1.5f, false);
    }

    // 結界ガード・刻印付与・結界破壊などの分かりやすいワールド文字ポップアップ
    public static void SpawnText(Vector3 pos, string label, Color color, bool large = false)
    {
        SpawnInternal(pos, label, color, large ? 58 : 42, large ? 0.085f : 0.072f,
            large ? 1.05f : 0.85f, large ? 1.85f : 1.45f, true);
    }

    static void SpawnInternal(Vector3 pos, string text, Color color, int fontSize, float charSize,
        float duration, float rise, bool preferUiFont)
    {
        Font font = preferUiFont ? UiLanguage.DisplayFont : CustomFont;
        if (font == null) font = UiLanguage.JapaneseFont;
        if (font == null)
        {
            if (osFont == null) osFont = Font.CreateDynamicFontFromOSFont("Arial", 32);
            font = osFont;
        }

        var go = new GameObject("DamagePopup");
        go.transform.position = pos + new Vector3(Random.Range(-0.35f, 0.35f), 0f, Random.Range(-0.35f, 0.35f));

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
        p.life = duration;
        p.riseSpeed = rise;
        p.startScale = preferUiFont ? 1.32f : 1f;
        go.transform.localScale = Vector3.one * p.startScale;
        EnemyCutInVisibility.Track(go);
    }

    void LateUpdate()
    {
        t += Time.unscaledDeltaTime;
        transform.position += Vector3.up * riseSpeed * Time.unscaledDeltaTime;
        if (startScale > 1f)
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one, Time.unscaledDeltaTime * 14f);
        if (Camera.main != null) transform.rotation = Camera.main.transform.rotation;

        Color c = tm.color;
        c.a = Mathf.Clamp01(1f - (t / life - 0.55f) / 0.45f);
        tm.color = c;
        if (t >= life) Destroy(gameObject);
    }
}
