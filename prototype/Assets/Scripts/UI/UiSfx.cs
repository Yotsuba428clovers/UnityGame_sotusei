using UnityEngine;

// クリスタル＆シルク基調でマスタリングされたAAA品質UI効果音（ElevenLabs AI生成＋精密正規化）を再生する
// ポーズ中（AudioListener.pause）でも鳴るよう ignoreListenerPause を有効にし、効果音音量設定に追従する
public sealed class UiSfx : MonoBehaviour
{
    public enum Kind { Move, Confirm, Back, Open, Close, Tab, Equip, Whoosh }

    static readonly string[] ResourcePaths =
    {
        "Audio/SE/se_ui_move",
        "Audio/SE/se_ui_confirm",
        "Audio/SE/se_ui_back",
        "Audio/SE/se_ui_open",
        "Audio/SE/se_ui_close",
        "Audio/SE/se_ui_tab",
        "Audio/SE/se_ui_equip",
        "Audio/SE/se_ui_whoosh"
    };

    static UiSfx instance;
    static AudioClip[] clips;
    static float suppressUntil;
    AudioSource source;
    float lastMoveAt;

    public static void Suppress(float seconds) { suppressUntil = Time.unscaledTime + seconds; }

    public static void Play(Kind kind, float volume = 1f)
    {
        if (Time.unscaledTime < suppressUntil && (kind == Kind.Move || kind == Kind.Tab)) return;
        if (instance == null)
        {
            var go = new GameObject("UI Sfx");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<UiSfx>();
        }
        instance.PlayInternal(kind, volume);
    }

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.ignoreListenerPause = true;
        source.spatialBlend = 0f;
        if (clips == null) LoadClips();
    }

    static void LoadClips()
    {
        clips = new AudioClip[ResourcePaths.Length];
        for (int i = 0; i < ResourcePaths.Length; i++)
            clips[i] = Resources.Load<AudioClip>(ResourcePaths[i]);
    }

    void PlayInternal(Kind kind, float volume)
    {
        if (kind == Kind.Move)
        {
            if (Time.unscaledTime - lastMoveAt < .038f) return;
            lastMoveAt = Time.unscaledTime;
        }
        float master = Mathf.Clamp01(GameSettings.Effects);
        if (master <= 0f) return;

        AudioClip clip = clips != null && (int)kind < clips.Length ? clips[(int)kind] : null;
        if (clip == null) return;

        // Round 2 SE Critic の P1 指摘（Move/Tab/Back を戦闘ポーズ時でも明瞭に抜けるよう +2.5 dB 補正）を反映
        float baseVol;
        switch (kind)
        {
            case Kind.Move:    baseVol = 0.80f; break;
            case Kind.Tab:     baseVol = 0.82f; break;
            case Kind.Back:    baseVol = 0.78f; break;
            case Kind.Confirm: baseVol = 0.72f; break;
            case Kind.Equip:   baseVol = 0.76f; break;
            case Kind.Open:    baseVol = 0.70f; break;
            case Kind.Close:   baseVol = 0.68f; break;
            case Kind.Whoosh:  baseVol = 0.70f; break;
            default:           baseVol = 0.70f; break;
        }

        if (kind == Kind.Move) source.pitch = Random.Range(0.975f, 1.03f);
        else if (kind == Kind.Tab) source.pitch = Random.Range(0.985f, 1.015f);
        else source.pitch = 1f;

        source.PlayOneShot(clip, Mathf.Clamp01(baseVol * volume * master));
    }
}
