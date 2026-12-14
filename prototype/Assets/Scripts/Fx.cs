using System.Collections.Generic;
using UnityEngine;

// 属性ごとのエフェクトPrefab(Epic Toon FXなどを割り当てる)
[System.Serializable]
public class ElementFx
{
    public string name;
    [Tooltip("通常攻撃の斬撃")] public GameObject slash;
    [Tooltip("強攻撃・コンボ最後の一撃(空なら斬撃を使用)")] public GameObject heavy;
    [Tooltip("必殺技(足元から発生。空なら強攻撃を使用)")] public GameObject special;
    [Tooltip("属性切り替えの瞬間")] public GameObject switchFx;
    [Tooltip("敵に当たった時")] public GameObject hit;
}

public static class Fx
{
    static System.Reflection.FieldInfo cfxrShakeField;
    static System.Reflection.FieldInfo cfxrShakeEnabledField;
    static System.Reflection.FieldInfo cfxrClearField;
    static bool cfxrReflectionChecked;

    // Cartoon FX Remaster の自動カメラシェイクと突然の Destroy（ClearBehavior）を無効化し、統一フェードアウトへ委ねる
    static void PrepareThirdPartyComponents(GameObject go)
    {
        // A previous cast can still be alive when slow-motion portraits start.
        EnemyCutInVisibility.Track(go);
        var comps = go.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < comps.Length; i++)
        {
            var c = comps[i];
            if (c == null) continue;
            var type = c.GetType();
            // URP keeps UniversalAdditionalLightData on the same object.
            // Disable its light rather than removing a required component;
            // our transient owner destroys the complete effect after fading.
            if (c is EpicToonFX.ETFXLightFade lightFade &&
                lightFade.onLifeEnd == EpicToonFX.ETFXLightFade.OnLifeEnd.Destroy)
            {
                lightFade.onLifeEnd = EpicToonFX.ETFXLightFade.OnLifeEnd.Disable;
                continue;
            }
            if (type.Name != "CFXR_Effect") continue;
            if (!cfxrReflectionChecked)
            {
                cfxrReflectionChecked = true;
                cfxrShakeField = type.GetField("cameraShake");
                if (cfxrShakeField != null)
                    cfxrShakeEnabledField = cfxrShakeField.FieldType.GetField("enabled");
                cfxrClearField = type.GetField("clearBehavior");
            }
            if (cfxrShakeField != null && cfxrShakeEnabledField != null)
            {
                object shakeObj = cfxrShakeField.GetValue(c);
                if (shakeObj != null)
                {
                    cfxrShakeEnabledField.SetValue(shakeObj, false);
                    cfxrShakeField.SetValue(c, shakeObj);
                }
            }
            // CFXR_Effect.ClearBehavior.None (0) にして突然の Destroy を防ぐ
            if (cfxrClearField != null && cfxrClearField.FieldType.IsEnum)
                cfxrClearField.SetValue(c, System.Enum.ToObject(cfxrClearField.FieldType, 0));
        }
    }

    // すべてのエフェクトに統一の滑らかフェードアウトを付けて再生する
    public static GameObject Play(GameObject prefab, Vector3 pos, Quaternion rot, float scale = 1f, float maxVisibleDuration = -1f)
    {
        if (prefab == null) return null;
        var go = Object.Instantiate(prefab, pos, rot);
        go.transform.localScale *= scale;
        PrepareThirdPartyComponents(go);

        float naturalLife = 0f;
        bool hasNonLoop = false;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            var m = ps.main;
            if (!m.loop)
            {
                hasNonLoop = true;
                naturalLife = Mathf.Max(naturalLife, m.duration + m.startLifetime.constantMax);
            }
        }

        float totalLife = maxVisibleDuration > 0f
            ? maxVisibleDuration
            : (hasNonLoop ? Mathf.Clamp(naturalLife, 0.75f, 2.6f) : 1.4f);
        float fadeDur = Mathf.Clamp(totalLife * 0.42f, 0.30f, 0.65f);
        float fadeStart = Mathf.Max(0.18f, totalLife - fadeDur);

        go.AddComponent<FxSmoothFadeOut>().ScheduleFade(fadeStart, fadeDur);
        return go;
    }

    // 白・汎用ベースの高品位プレハブを属性カラーへ正確に色合わせして再生
    public static GameObject PlayTinted(GameObject prefab, Vector3 pos, Quaternion rot, float scale, Color tint, float strength = 0.90f, float maxVisibleDuration = -1f)
    {
        var go = Play(prefab, pos, rot, scale, maxVisibleDuration);
        if (go == null) return null;
        ApplyTint(go, tint, strength);
        return go;
    }

    // 風領域など持続するフィールドへループVFXをぶら下げる（終了時は TriggerFadeOut で滑らかに消去）
    public static GameObject PlayAttached(GameObject prefab, Transform parent, Vector3 localPos, float scale = 1f, Color? tint = null, float tintStrength = 0.85f, float alphaMul = 1f)
    {
        if (prefab == null || parent == null) return null;
        var go = Object.Instantiate(prefab, parent);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale *= scale;
        PrepareThirdPartyComponents(go);
        if (tint.HasValue) ApplyTint(go, tint.Value, tintStrength, alphaMul);
        else if (alphaMul < 0.99f) ApplyAlphaScale(go, alphaMul);
        go.AddComponent<FxSmoothFadeOut>();
        return go;
    }

    public static void TriggerFadeOut(GameObject go, float fadeDuration = 0.9f)
    {
        if (go == null) return;
        var fader = go.GetComponent<FxSmoothFadeOut>();
        if (fader == null) fader = go.AddComponent<FxSmoothFadeOut>();
        fader.BeginImmediateFade(fadeDuration);
    }

    public static void ApplyTint(GameObject go, Color tint, float strength = 0.90f, float alphaMul = 1f)
    {
        if (go == null) return;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            var sc = main.startColor;
            if (sc.mode == ParticleSystemGradientMode.Color)
            {
                Color orig = sc.color;
                Color c = Color.Lerp(orig, new Color(tint.r, tint.g, tint.b, orig.a), strength);
                c.a *= alphaMul;
                main.startColor = c;
            }
            else if (sc.mode == ParticleSystemGradientMode.TwoColors)
            {
                Color c1 = Color.Lerp(sc.colorMin, new Color(tint.r, tint.g, tint.b, sc.colorMin.a), strength);
                Color c2 = Color.Lerp(sc.colorMax, new Color(Mathf.Min(1f, tint.r + .22f), Mathf.Min(1f, tint.g + .22f), Mathf.Min(1f, tint.b + .22f), sc.colorMax.a), strength);
                c1.a *= alphaMul; c2.a *= alphaMul;
                main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);
            }
            else if (sc.mode == ParticleSystemGradientMode.Gradient && sc.gradient != null)
            {
                var g = new Gradient();
                var keys = sc.gradient.colorKeys;
                for (int i = 0; i < keys.Length; i++)
                    keys[i].color = Color.Lerp(keys[i].color, tint, strength);
                var aKeys = sc.gradient.alphaKeys;
                for (int i = 0; i < aKeys.Length; i++)
                    aKeys[i].alpha *= alphaMul;
                g.SetKeys(keys, aKeys);
                main.startColor = new ParticleSystem.MinMaxGradient(g);
            }
        }

        // シェーダー側マテリアル色も合わせて確実に色味を統一
        var fader = go.GetComponent<FxSmoothFadeOut>();
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            var mats = r.materials; // インスタンス化
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null) continue;
                fader?.RegisterOwnedMaterial(m);
                changed |= TintMaterialProp(m, "_BaseColor", tint, strength, alphaMul);
                changed |= TintMaterialProp(m, "_Color", tint, strength, alphaMul);
                changed |= TintMaterialProp(m, "_TintColor", tint, strength, alphaMul);
            }
            if (changed) r.materials = mats;
        }
    }

    static void ApplyAlphaScale(GameObject go, float alphaMul)
    {
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            var sc = main.startColor;
            if (sc.mode == ParticleSystemGradientMode.Color)
            {
                Color c = sc.color; c.a *= alphaMul; main.startColor = c;
            }
        }
    }

    static bool TintMaterialProp(Material m, string prop, Color tint, float strength, float alphaMul)
    {
        if (!m.HasProperty(prop)) return false;
        Color orig = m.GetColor(prop);
        Color c = Color.Lerp(orig, new Color(tint.r, tint.g, tint.b, orig.a), strength * 0.75f);
        c.a *= alphaMul;
        m.SetColor(prop, c);
        return true;
    }
}

// すべての再生中パーティクルとマテリアルを「突然ブツッと消さず」滑らかに透明フェードアウトさせて破棄するコンポーネント
public sealed class FxSmoothFadeOut : MonoBehaviour
{
    static ParticleSystem.Particle[] particleBuffer = new ParticleSystem.Particle[256];

    ParticleSystem[] systems;
    Light[] lights;
    float[] lightIntensities;
    readonly List<Material> ownedMats = new List<Material>();
    readonly List<Material> fadeMats = new List<Material>();
    readonly List<Color> baseColors = new List<Color>();
    readonly List<string> colorProps = new List<string>();

    bool scheduled;
    bool fading;
    float fadeDelay;
    float fadeDuration = 0.4f;
    float elapsed;
    float fadeElapsed;
    float prevAlpha = 1f;
    Renderer transientRenderer;

    public void RegisterOwnedMaterial(Material m)
    {
        if (m != null && !ownedMats.Contains(m)) ownedMats.Add(m);
    }

    public void ScheduleFade(float delaySeconds, float durationSeconds)
    {
        transientRenderer = GetComponentInChildren<Renderer>(true);
        scheduled = true;
        fadeDelay = Mathf.Max(0.08f, delaySeconds);
        fadeDuration = Mathf.Max(0.22f, durationSeconds);
    }

    public void BeginImmediateFade(float durationSeconds)
    {
        if (fading) return;
        scheduled = false;
        fadeDuration = Mathf.Max(0.20f, durationSeconds);
        StartFade();
    }

    void StartFade()
    {
        fading = true;
        fadeElapsed = 0f;
        prevAlpha = 1f;
        systems = GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] != null)
                systems[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        lights = GetComponentsInChildren<Light>(true);
        lightIntensities = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++)
            lightIntensities[i] = lights[i] != null ? lights[i].intensity : 0f;

        // レンダラーマテリアルも取得してアルファフェード対象に登録
        var renderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            var r = renderers[i];
            if (r == null) continue;
            var mats = r.materials;
            for (int j = 0; j < mats.Length; j++)
            {
                var m = mats[j];
                if (m == null) continue;
                RegisterOwnedMaterial(m);
                string prop = m.HasProperty("_BaseColor") ? "_BaseColor"
                    : m.HasProperty("_TintColor") ? "_TintColor"
                    : m.HasProperty("_Color") ? "_Color" : null;
                if (prop != null)
                {
                    fadeMats.Add(m);
                    colorProps.Add(prop);
                    baseColors.Add(m.GetColor(prop));
                }
            }
        }
    }

    void Update()
    {
        // Hidden one-shots should expire during the next slow-motion portrait,
        // not reappear over a different element. Pausing still freezes the effect.
        bool hidden = transientRenderer && transientRenderer.forceRenderingOff;
        float dt = hidden && Time.timeScale > 0f ? Time.unscaledDeltaTime : Time.deltaTime;
        if (!fading)
        {
            if (!scheduled) return;
            elapsed += dt;
            if (elapsed >= fadeDelay) StartFade();
            return;
        }

        fadeElapsed += dt;
        float t = Mathf.Clamp01(fadeElapsed / fadeDuration);
        float alpha = 1f - Ease.InQuad(t);
        float stepRatio = prevAlpha > 0.001f ? Mathf.Clamp01(alpha / prevAlpha) : 0f;
        prevAlpha = alpha;

        // 1) 生存中の全パーティクルのアルファを滑らかに減衰（シェーダー非依存で確実にフェードアウト！）
        if (systems != null)
        {
            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null || ps.particleCount == 0) continue;
                int count = ps.particleCount;
                if (particleBuffer.Length < count) particleBuffer = new ParticleSystem.Particle[Mathf.NextPowerOfTwo(count)];
                int n = ps.GetParticles(particleBuffer, count);
                for (int p = 0; p < n; p++)
                {
                    Color32 c = particleBuffer[p].startColor;
                    c.a = (byte)Mathf.Clamp(Mathf.RoundToInt(c.a * stepRatio), 0, 255);
                    particleBuffer[p].startColor = c;
                }
                ps.SetParticles(particleBuffer, n);
            }
        }

        // 2) マテリアル色アルファ・ライト強度も滑らかに0へ
        for (int i = 0; i < fadeMats.Count; i++)
        {
            var m = fadeMats[i];
            if (m == null) continue;
            Color c = baseColors[i];
            c.a *= alpha;
            m.SetColor(colorProps[i], c);
        }
        if (lights != null)
        {
            for (int i = 0; i < lights.Length; i++)
                if (lights[i] != null) lights[i].intensity = lightIntensities[i] * alpha;
        }

        if (t >= 1f) Destroy(gameObject);
    }

    void OnDestroy()
    {
        for (int i = 0; i < ownedMats.Count; i++)
            if (ownedMats[i] != null) Destroy(ownedMats[i]);
    }
}
