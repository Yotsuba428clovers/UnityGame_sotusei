using UnityEngine;

// ゲーム全体（移動・回避・ノックバック・ポップアップ・コイン・カメラ・UI）で共有するイージング曲線ライブラリ
public static class Ease
{
    public static float InQuad(float t) { t = Mathf.Clamp01(t); return t * t; }
    public static float OutQuad(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }
    public static float InOutQuad(float t) { t = Mathf.Clamp01(t); return t < .5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * .5f; }

    public static float InCubic(float t) { t = Mathf.Clamp01(t); return t * t * t; }
    public static float OutCubic(float t) { t = Mathf.Clamp01(t); return 1f - Mathf.Pow(1f - t, 3f); }
    public static float InOutCubic(float t) { t = Mathf.Clamp01(t); return t < .5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * .5f; }

    public static float OutQuint(float t) { t = Mathf.Clamp01(t); return 1f - Mathf.Pow(1f - t, 5f); }
    public static float OutExpo(float t) { t = Mathf.Clamp01(t); return t >= 1f ? 1f : 1f - Mathf.Pow(2f, -10f * t); }

    public static float OutBack(float t, float overshoot = 1.70158f)
    {
        t = Mathf.Clamp01(t);
        float c3 = overshoot + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + overshoot * Mathf.Pow(t - 1f, 2f);
    }

    public static float OutElastic(float t)
    {
        t = Mathf.Clamp01(t);
        if (t <= 0f) return 0f;
        if (t >= 1f) return 1f;
        const float c4 = (2f * Mathf.PI) / 3f;
        return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - .75f) * c4) + 1f;
    }

    public static float InOutSine(float t)
    {
        t = Mathf.Clamp01(t);
        return -(Mathf.Cos(Mathf.PI * t) - 1f) * .5f;
    }
}
