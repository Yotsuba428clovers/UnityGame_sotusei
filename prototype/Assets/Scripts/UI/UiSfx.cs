using UnityEngine;

// メニュー操作用の短く心地よいUI効果音（カーソル移動・決定・戻る・展開・閉じる・タブ・装備）を生成して再生する
// ポーズ中（AudioListener.pause）でも鳴るよう ignoreListenerPause を有効にし、効果音音量設定に追従する
public sealed class UiSfx : MonoBehaviour
{
    public enum Kind { Move, Confirm, Back, Open, Close, Tab, Equip, Whoosh }

    static UiSfx instance;
    static AudioClip[] clips;
    static float suppressUntil;
    AudioSource source;
    float lastMoveAt;

    const int Rate = 44100;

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
        if (clips == null) Build();
    }

    void PlayInternal(Kind kind, float volume)
    {
        if (kind == Kind.Move)
        {
            if (Time.unscaledTime - lastMoveAt < .035f) return;
            lastMoveAt = Time.unscaledTime;
        }
        float master = Mathf.Clamp01(GameSettings.Effects);
        if (master <= 0f) return;
        float baseVol;
        switch (kind)
        {
            case Kind.Move: baseVol = .32f; break;
            case Kind.Tab: baseVol = .4f; break;
            case Kind.Confirm: baseVol = .5f; break;
            case Kind.Equip: baseVol = .5f; break;
            case Kind.Back: baseVol = .4f; break;
            default: baseVol = .42f; break;
        }
        source.pitch = kind == Kind.Move ? Random.Range(.97f, 1.04f) : 1f;
        source.PlayOneShot(clips[(int)kind], baseVol * volume * master);
    }

    static void Build()
    {
        clips = new AudioClip[8];
        clips[(int)Kind.Move] = Make("UI_Move", .07f, (t, d) =>
            Tone(t, 1760f, 0f) * Env(t, .002f, .05f) * .55f + Tone(t, 3520f, 0f) * Env(t, .001f, .02f) * .2f);
        clips[(int)Kind.Tab] = Make("UI_Tab", .11f, (t, d) =>
            Tone(t, 1175f, 0f) * Env(t, .002f, .07f) * .5f + Tone(t, 2350f, 0f) * Env(t, .002f, .04f) * .22f + Noise() * Env(t, .001f, .012f) * .12f);
        clips[(int)Kind.Confirm] = Make("UI_Confirm", .34f, (t, d) =>
        {
            float a = Bell(t, 1318.5f) * Env(t, .003f, .22f);
            float b = t > .06f ? Bell(t - .06f, 1975.5f) * Env(t - .06f, .003f, .26f) : 0f;
            return (a * .5f + b * .55f) * .8f + Noise() * Env(t, .001f, .01f) * .1f;
        });
        clips[(int)Kind.Equip] = Make("UI_Equip", .46f, (t, d) =>
        {
            float s = 0f;
            float[] notes = { 1046.5f, 1318.5f, 1568f, 2093f };
            for (int i = 0; i < notes.Length; i++)
            {
                float st = i * .045f;
                if (t > st) s += Bell(t - st, notes[i]) * Env(t - st, .002f, .2f) * (.42f - i * .04f);
            }
            return s + Noise() * Env(t, .001f, .03f) * .06f;
        });
        clips[(int)Kind.Back] = Make("UI_Back", .2f, (t, d) =>
        {
            float a = Tone(t, 880f, 0f) * Env(t, .002f, .08f);
            float b = t > .05f ? Tone(t - .05f, 587f, 0f) * Env(t - .05f, .002f, .11f) : 0f;
            return (a * .45f + b * .5f) * .85f;
        });
        clips[(int)Kind.Open] = Make("UI_Open", .5f, (t, d) =>
        {
            float sweep = Mathf.Lerp(300f, 2400f, t / d);
            float whoosh = FilteredNoise(sweep) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .32f)) * .5f;
            float shimmer = t > .12f ? Bell(t - .12f, 2637f) * Env(t - .12f, .004f, .3f) * .28f + Bell(t - .16f, 3951f) * Env(Mathf.Max(0f, t - .16f), .004f, .28f) * .16f : 0f;
            return whoosh + shimmer;
        });
        clips[(int)Kind.Close] = Make("UI_Close", .3f, (t, d) =>
        {
            float sweep = Mathf.Lerp(2200f, 260f, t / d);
            return FilteredNoise(sweep) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / d)) * .45f + Tone(t, 660f, 0f) * Env(t, .002f, .08f) * .18f;
        });
        clips[(int)Kind.Whoosh] = Make("UI_Whoosh", .42f, (t, d) =>
        {
            float sweep = Mathf.Lerp(500f, 3000f, t / d);
            return FilteredNoise(sweep) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / d)) * .5f;
        });
    }

    delegate float Synth(float t, float duration);
    static float lowpass;

    static AudioClip Make(string name, float duration, Synth synth)
    {
        int count = Mathf.CeilToInt(duration * Rate);
        var data = new float[count];
        lowpass = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)Rate;
            float edge = Mathf.Clamp01((count - i) / (Rate * .006f));
            data[i] = Mathf.Clamp(synth(t, duration) * edge, -1f, 1f);
        }
        var clip = AudioClip.Create(name, count, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static float Tone(float t, float freq, float phase) => Mathf.Sin(2f * Mathf.PI * freq * t + phase);
    static float Bell(float t, float freq) => Tone(t, freq, 0f) * .7f + Tone(t, freq * 2.76f, 0f) * .2f * Mathf.Exp(-t * 18f) + Tone(t, freq * 5.4f, 0f) * .1f * Mathf.Exp(-t * 30f);
    static float Env(float t, float attack, float decay)
    {
        if (t < 0f) return 0f;
        if (t < attack) return t / attack;
        return Mathf.Exp(-(t - attack) / Mathf.Max(.001f, decay) * 2.2f);
    }
    static float Noise() => Random.value * 2f - 1f;
    static float FilteredNoise(float cutoff)
    {
        float k = Mathf.Clamp01(2f * Mathf.PI * cutoff / Rate);
        lowpass += (Noise() - lowpass) * k;
        return lowpass * 1.6f;
    }
}
