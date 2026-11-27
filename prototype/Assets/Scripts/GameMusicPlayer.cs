using UnityEngine;

// タイトル（天空ファンタジー）と戦闘（疾走アクションRPG）のループBGMを生成・再生する
public sealed class GameMusicPlayer : MonoBehaviour
{
    public enum Track { Title, BattleMeadow, BattleStorm }

    static GameMusicPlayer instance;
    static AudioClip titleClip, meadowBattleClip, stormBattleClip;

    AudioSource source;
    Track currentTrack;
    bool initialized;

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

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
        source.volume = .34f;
        gameObject.AddComponent<AudioVolumeChannel>().Configure(source, AudioVolumeChannel.Bus.Bgm);
    }

    void SwitchTo(Track track)
    {
        if (initialized && currentTrack == track && source.isPlaying) return;
        currentTrack = track;
        initialized = true;
        AudioClip clip = GetClip(track);
        if (source.clip != clip)
        {
            source.clip = clip;
            source.time = 0f;
        }
        if (!source.isPlaying) source.Play();
    }

    static AudioClip GetClip(Track track)
    {
        switch (track)
        {
            case Track.Title:
                if (titleClip == null) titleClip = SynthesizeTitleTheme();
                return titleClip;
            case Track.BattleStorm:
                if (stormBattleClip == null) stormBattleClip = SynthesizeBattleTheme(true);
                return stormBattleClip;
            default:
                if (meadowBattleClip == null) meadowBattleClip = SynthesizeBattleTheme(false);
                return meadowBattleClip;
        }
    }

    // タイトル・出撃準備用：天空の草原遺構をイメージした澄んだハープ＆ストリングス・ファンタジーBGM（96 BPM・8小節ループ）
    static AudioClip SynthesizeTitleTheme()
    {
        const int rate = 22050;
        const float bpm = 96f;
        const float beat = 60f / bpm;
        const int bars = 8;
        float totalSec = bars * 4f * beat;
        int samplesLen = Mathf.CeilToInt(totalSec * rate);
        var data = new float[samplesLen];

        // Dメジャー／Bマイナーの幻想的なコード進行（各1小節：Bm7 -> Gmaj7 -> Dmaj7 -> Aadd9 × 2）
        int[][] chords =
        {
            new[] { 47, 54, 57, 62 }, // Bm7
            new[] { 43, 50, 54, 59 }, // Gmaj7
            new[] { 50, 57, 61, 66 }, // Dmaj7
            new[] { 45, 52, 57, 61 }, // A
            new[] { 47, 54, 59, 62 }, // Bm
            new[] { 43, 50, 55, 59 }, // G
            new[] { 45, 52, 57, 61 }, // A
            new[] { 50, 57, 62, 66 }  // D
        };
        // 澄んだベル・フルート風の主旋律（16分/8分タイミングのMIDIノート）
        int[] melody =
        {
            74, 0, 73, 71, 69, 0, 66, 0,   // Bar 1
            71, 0, 74, 78, 76, 0, 74, 0,   // Bar 2
            78, 0, 81, 78, 74, 0, 73, 0,   // Bar 3
            71, 0, 69, 71, 73, 0, 0,  0,   // Bar 4
            74, 0, 78, 81, 83, 0, 81, 78,  // Bar 5
            79, 0, 78, 74, 71, 0, 74, 0,   // Bar 6
            76, 0, 74, 73, 71, 0, 69, 73,  // Bar 7
            74, 0, 0,  0,  78, 0, 0,  0    // Bar 8
        };

        float eighth = beat * .5f;
        for (int i = 0; i < samplesLen; i++)
        {
            float t = i / (float)rate;
            int bar = Mathf.Min(bars - 1, Mathf.FloorToInt(t / (4f * beat)));
            int[] ch = chords[bar];
            float barLocal = t - bar * 4f * beat;

            // 1. 柔らかな天空ストリングスパッド
            float pad = 0f;
            for (int c = 0; c < ch.Length; c++)
            {
                float freq = MidiToHz(ch[c]);
                pad += Mathf.Sin(2f * Mathf.PI * freq * t) * .085f;
                pad += Mathf.Sin(2f * Mathf.PI * (freq * 1.003f) * t) * .045f;
            }
            float padEnv = .78f + .22f * Mathf.Sin(barLocal * Mathf.PI / (4f * beat));

            // 2. ハープの16分アルペジオ
            float sixteenth = beat * .25f;
            int arpStep = Mathf.FloorToInt(t / sixteenth);
            float arpAge = t - arpStep * sixteenth;
            int arpMidi = ch[arpStep % ch.Length] + ((arpStep / ch.Length) % 2) * 12;
            float arpFreq = MidiToHz(arpMidi);
            float arpEnv = Mathf.Exp(-arpAge * 7.5f) * Mathf.Min(1f, arpAge * 160f);
            float harp = (Mathf.Sin(2f * Mathf.PI * arpFreq * t) + .35f * Mathf.Sin(4f * Mathf.PI * arpFreq * t)) * arpEnv * .13f;

            // 3. 澄んだベル・リード旋律
            int mIdx = Mathf.Min(melody.Length - 1, Mathf.FloorToInt(t / eighth));
            float lead = 0f;
            int mNote = melody[mIdx];
            if (mNote > 0)
            {
                float mAge = t - mIdx * eighth;
                float mFreq = MidiToHz(mNote);
                float mEnv = Mathf.Min(1f, mAge * 45f) * Mathf.Exp(-mAge * 2.8f);
                lead = (Mathf.Sin(2f * Mathf.PI * mFreq * t) * .7f + Mathf.Sin(4f * Mathf.PI * mFreq * t) * .25f) * mEnv * .17f;
            }

            // 4. 深いルートベース
            float bassFreq = MidiToHz(ch[0] - 12);
            float bass = Mathf.Sin(2f * Mathf.PI * bassFreq * t) * .16f;

            // ループ端のプチノイズ防止フェード
            float edge = Mathf.Min(1f, Mathf.Min(t * 25f, (totalSec - t) * 25f));
            data[i] = Mathf.Clamp((pad * padEnv + harp + lead + bass) * edge, -.9f, .9f);
        }

        var clip = AudioClip.Create("BGM_Title_SkyRuins", samplesLen, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 戦闘用：疾走感＆高揚感あふれるファンタジー無双アクションBGM（148〜154 BPM・8小節ループ）
    static AudioClip SynthesizeBattleTheme(bool storm)
    {
        const int rate = 22050;
        float bpm = storm ? 154f : 146f;
        float beat = 60f / bpm;
        const int bars = 8;
        float totalSec = bars * 4f * beat;
        int samplesLen = Mathf.CeilToInt(totalSec * rate);
        var data = new float[samplesLen];
        var rng = new System.Random(storm ? 991 : 447);

        // Eマイナー英雄進行（Em -> C -> D -> Bm / Em -> C -> G -> B7）
        int[] roots = storm
            ? new[] { 40, 43, 38, 39, 40, 36, 38, 35 }
            : new[] { 40, 36, 38, 35, 40, 36, 43, 38 };
        int[][] triads =
        {
            new[] { 52, 55, 59, 64 },
            new[] { 48, 52, 55, 60 },
            new[] { 50, 54, 57, 62 },
            new[] { 47, 50, 54, 59 },
            new[] { 52, 55, 59, 64 },
            new[] { 48, 52, 55, 60 },
            new[] { 55, 59, 62, 67 },
            new[] { 50, 54, 57, 63 }
        };

        // 疾走するヒロイック・リード（8分音符×64ステップ）
        int[] leadSeq = storm
            ? new[] {
                76, 0, 79, 76, 83, 0, 81, 79,
                76, 79, 81, 0, 83, 0, 86, 0,
                84, 0, 83, 81, 79, 0, 76, 74,
                75, 0, 78, 83, 87, 0, 83, 0,
                88, 0, 86, 83, 81, 0, 79, 76,
                72, 76, 79, 84, 83, 0, 81, 0,
                79, 0, 81, 83, 86, 0, 84, 83,
                83, 0, 79, 76, 75, 0, 71, 0 }
            : new[] {
                76, 0, 76, 79, 81, 0, 79, 76,
                72, 0, 76, 79, 83, 0, 81, 0,
                74, 0, 78, 81, 86, 0, 83, 81,
                79, 0, 78, 74, 71, 0, 74, 0,
                76, 0, 79, 83, 88, 0, 86, 83,
                84, 0, 83, 79, 76, 0, 79, 0,
                79, 0, 83, 86, 88, 0, 86, 83,
                81, 0, 78, 81, 83, 0, 79, 0 };

        float eighth = beat * .5f;
        float sixteenth = beat * .25f;

        for (int i = 0; i < samplesLen; i++)
        {
            float t = i / (float)rate;
            int bar = Mathf.Min(bars - 1, Mathf.FloorToInt(t / (4f * beat)));
            int step16 = Mathf.FloorToInt(t / sixteenth);
            int step8 = Mathf.FloorToInt(t / eighth);
            float age16 = t - step16 * sixteenth;
            float age8 = t - step8 * eighth;
            float ageBeat = t - Mathf.Floor(t / beat) * beat;

            // 1. パンチのあるキック（4つ打ち）
            float kickFreq = Mathf.Lerp(135f, 44f, Mathf.Clamp01(ageBeat * 14f));
            float kick = Mathf.Sin(2f * Mathf.PI * kickFreq * ageBeat) * Mathf.Exp(-ageBeat * 22f) * .30f;

            // 2. スネア＆疾走ハイハット
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            int beatInBar = Mathf.FloorToInt(t / beat) % 4;
            float snare = (beatInBar == 1 || beatInBar == 3)
                ? noise * Mathf.Exp(-ageBeat * 26f) * .16f : 0f;
            float hat = (step16 % 2 == 1)
                ? noise * Mathf.Exp(-age16 * 58f) * .055f : 0f;

            // 3. オクターブ駆けるロックベース（16分グルーヴ）
            int bMidi = roots[bar] + ((step16 % 2 == 1) ? 12 : 0);
            float bFreq = MidiToHz(bMidi);
            float bPhase = (t * bFreq) % 1f;
            float sawBass = (bPhase * 2f - 1f) * .5f + Mathf.Sin(2f * Mathf.PI * bFreq * t) * .5f;
            float bass = sawBass * Mathf.Exp(-age16 * 9f) * .19f;

            // 4. キラキラ走るシンセアルペジオ
            int[] ch = triads[bar];
            float arpFreq = MidiToHz(ch[step16 % ch.Length] + 12);
            float arp = (Mathf.Sin(2f * Mathf.PI * arpFreq * t) * .65f + Mathf.Sign(Mathf.Sin(2f * Mathf.PI * arpFreq * t)) * .15f)
                * Mathf.Exp(-age16 * 12f) * .10f;

            // 5. 英雄メロディ・シンセリード
            float lead = 0f;
            int mNote = leadSeq[step8 % leadSeq.Length];
            if (mNote > 0)
            {
                float lf = MidiToHz(mNote);
                float vib = 1f + Mathf.Sin(t * 32f) * .004f;
                float s1 = Mathf.Sin(2f * Mathf.PI * lf * vib * t);
                float s2 = Mathf.Sin(4f * Mathf.PI * lf * vib * t) * .45f;
                float s3 = Mathf.Sin(6f * Mathf.PI * lf * vib * t) * .20f;
                float env = Mathf.Min(1f, age8 * 65f) * Mathf.Exp(-age8 * 3.6f);
                lead = (s1 + s2 + s3) * env * .16f;
            }

            float edge = Mathf.Min(1f, Mathf.Min(t * 30f, (totalSec - t) * 30f));
            data[i] = Mathf.Clamp((kick + snare + hat + bass + arp + lead) * edge, -.92f, .92f);
        }

        var clip = AudioClip.Create(storm ? "BGM_Battle_Storm" : "BGM_Battle_Meadow", samplesLen, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static float MidiToHz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);
}
