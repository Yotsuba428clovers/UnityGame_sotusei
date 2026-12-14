using UnityEngine;

// テーマ「戦闘、しなやか、優雅さ」基準でマスタリングされたBGM（-18.0 / -15.5 / -14.0 LUFS）を
// 滑らかなクロスフェードとULT/ジャスト回避時の動的ダッキング付きで再生するマネージャ
public sealed class GameMusicPlayer : MonoBehaviour
{
    public enum Track { Title, BattleMeadow, BattleStorm }

    const string TitleResource = "Audio/BGM/bgm_title_glistening_ripples";
    const string MeadowResource = "Audio/BGM/bgm_battle_meadow_noble";
    const string StormResource = "Audio/BGM/bgm_battle_storm_rosemoon";

    // 全3曲が -18.0 / -15.5 / -14.0 LUFS 階層で精密マスタリング済みのため統一基準ボリュームで再生する
    const float BaseBgmVolume = 0.62f;
    const float CrossfadeDuration = 0.85f;

    static GameMusicPlayer instance;
    static AudioClip titleClip, meadowBattleClip, stormBattleClip;

    AudioSource activeSource;
    AudioSource fadingSource;
    Track currentTrack;
    bool initialized;

    float fadeElapsed = CrossfadeDuration;
    float duckScale = 1f;
    float duckTarget = 1f;
    float duckHoldRemaining;
    float duckReleaseDuration = 0.55f;

    public static void Play(Track track)
    {
        if (instance == null)
        {
            var go = new GameObject("Game Music Player");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GameMusicPlayer>();
        }
        instance.SwitchTo(track);
    }

    // ULTカットイン・ジャスト回避・カウンター反撃時にBGMを一瞬だけ滑らかに抑えて主役SEを際立たせる
    public static void Duck(float targetScale, float holdSeconds, float releaseSeconds = 0.55f)
    {
        if (instance == null) return;
        float clamped = Mathf.Clamp(targetScale, 0.25f, 1f);
        instance.duckTarget = Mathf.Min(instance.duckTarget, clamped);
        instance.duckHoldRemaining = Mathf.Max(instance.duckHoldRemaining, holdSeconds);
        instance.duckReleaseDuration = Mathf.Max(0.15f, releaseSeconds);
    }

    void Awake()
    {
        activeSource = CreateBgmSource();
        fadingSource = CreateBgmSource();
    }

    AudioSource CreateBgmSource()
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        s.ignoreListenerPause = false;
        return s;
    }

    void SwitchTo(Track track)
    {
        AudioClip clip = GetClip(track);
        if (clip == null) return;

        if (initialized && currentTrack == track && activeSource.clip == clip && activeSource.isPlaying)
            return;

        bool wasPlaying = initialized && activeSource.isPlaying && activeSource.clip != null;
        currentTrack = track;
        initialized = true;

        if (wasPlaying && activeSource.clip != clip)
        {
            // 旧トラックをフェードアウト側へ退避し、新トラックを滑らかにクロスフェード開始
            var swap = fadingSource;
            fadingSource = activeSource;
            activeSource = swap;

            activeSource.clip = clip;
            activeSource.time = 0f;
            activeSource.volume = 0f;
            activeSource.Play();
            fadeElapsed = 0f;
        }
        else
        {
            activeSource.clip = clip;
            activeSource.time = 0f;
            activeSource.Play();
            fadeElapsed = CrossfadeDuration;
            if (fadingSource.isPlaying) fadingSource.Stop();
        }
        ApplyVolumes();
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (fadeElapsed < CrossfadeDuration)
        {
            fadeElapsed = Mathf.Min(CrossfadeDuration, fadeElapsed + dt);
            if (fadeElapsed >= CrossfadeDuration && fadingSource.isPlaying)
                fadingSource.Stop();
        }

        if (duckHoldRemaining > 0f)
        {
            duckHoldRemaining -= dt;
            // ダッキング開始時は素早く沈み込む（約80ms）
            duckScale = Mathf.MoveTowards(duckScale, duckTarget, dt * 7.5f);
            if (duckHoldRemaining <= 0f) duckTarget = 1f;
        }
        else if (duckScale < 1f)
        {
            float recoverSpeed = (1f - 0.35f) / Mathf.Max(0.15f, duckReleaseDuration);
            duckScale = Mathf.MoveTowards(duckScale, 1f, dt * recoverSpeed);
        }

        ApplyVolumes();
    }

    void ApplyVolumes()
    {
        float master = Mathf.Clamp01(GameSettings.Bgm) * BaseBgmVolume * duckScale;
        float t = CrossfadeDuration > 0.001f ? Mathf.Clamp01(fadeElapsed / CrossfadeDuration) : 1f;
        // 等パワー（sin/cos）カーブでクロスフェード中の音量落ち込みを防ぐ
        float inGain = Mathf.Sin(t * Mathf.PI * 0.5f);
        float outGain = Mathf.Cos(t * Mathf.PI * 0.5f);

        if (activeSource != null) activeSource.volume = master * inGain;
        if (fadingSource != null) fadingSource.volume = fadingSource.isPlaying ? master * outGain : 0f;
    }

    static AudioClip GetClip(Track track)
    {
        switch (track)
        {
            case Track.Title:
                if (titleClip == null) titleClip = Resources.Load<AudioClip>(TitleResource);
                return titleClip;
            case Track.BattleStorm:
                if (stormBattleClip == null) stormBattleClip = Resources.Load<AudioClip>(StormResource);
                return stormBattleClip;
            default:
                if (meadowBattleClip == null) meadowBattleClip = Resources.Load<AudioClip>(MeadowResource);
                return meadowBattleClip;
        }
    }
}
