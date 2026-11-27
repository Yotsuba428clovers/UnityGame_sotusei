using UnityEngine;

// 厳選したEpic Toon FXのPrefabおよびWAV効果音をビルドに含めて高速参照するためのカタログ
public sealed class BattleVfxAudioCatalog : ScriptableObject
{
    static BattleVfxAudioCatalog cached;
    public static BattleVfxAudioCatalog Load()
    {
        if (cached == null) cached = Resources.Load<BattleVfxAudioCatalog>("BattleVfxAudioCatalog");
        return cached;
    }

    [Header("剣撃・通常コンボVFX")]
    public GameObject lightSlash;
    public GameObject lightFinisherSlash;
    public GameObject lightFinisherSpin;

    [Header("属性別VFX（0:炎 1:氷 2:雷 3:風）")]
    public GameObject[] elementSlash = new GameObject[4];
    public GameObject[] elementNova = new GameObject[4];
    public GameObject[] elementShiftWhirlwind = new GameObject[4];
    public GameObject[] elementReactionBurst = new GameObject[4];
    public GameObject[] elementHitMagic = new GameObject[4];
    public GameObject[] elementPillar = new GameObject[4];

    [Header("結界・環境・汎用VFX")]
    public GameObject wardShieldLoop;
    public GameObject wardBreakBurst;
    public GameObject coinSparkle;
    public GameObject arenaAmbientMotes;

    [Header("Epic Toon FX WAV効果音")]
    public AudioClip[] elementReactionSfx = new AudioClip[4];
    public AudioClip[] elementSwingSfx = new AudioClip[4];
    public AudioClip shiftSlashFlashSfx;
    public AudioClip shiftSlashMagicSfx;
    public AudioClip hitMetalSfx;
    public AudioClip hitMiniMagicSfx;
    public AudioClip wardGuardSfx;
    public AudioClip wardBreakSparkleSfx;
    public AudioClip wardBreakSharpSfx;
    public AudioClip coinSparkleSfx;
}
