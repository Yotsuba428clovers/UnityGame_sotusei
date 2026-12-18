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
    public GameObject[] elementSwordWave = new GameObject[4];
    public GameObject[] elementSwordSpin = new GameObject[4];
    public GameObject[] elementSwordHitCrit = new GameObject[4];
    public GameObject[] elementNova = new GameObject[4];
    public GameObject[] elementShiftWhirlwind = new GameObject[4];
    public GameObject[] elementReactionBurst = new GameObject[4];
    public GameObject[] elementHitMagic = new GameObject[4];
    public GameObject[] elementPillar = new GameObject[4];
    public GameObject[] elementMagicCircle = new GameObject[4];

    [Header("Tripo 3D立体VFXメッシュ（URPフレネル発光Prefab）")]
    public GameObject tripoFirePillar;
    public GameObject tripoIceSpire;
    public GameObject tripoThunderLance;
    public GameObject tripoWindCyclone;
    public GameObject tripoArcaneSigil;

    [Header("結界・環境・汎用VFX")]
    public GameObject wardShieldLoop;
    public GameObject wardBreakBurst;
    public GameObject coinSparkle;
    public GameObject arenaAmbientMotes;

    [Header("Enemy defeat textures (Epic Toon FX)")]
    public Texture2D defeatSparkle;
    public Texture2D defeatFragment;
    public Texture2D defeatDust;
    public Texture2D defeatDroplet;

    [Header("属性別ULT専用（風領域・氷霧・紫雷）")]
    public GameObject windDomainField;
    public GameObject windDomainCircle;
    public GameObject frostUltExplosion;
    public GameObject lightningUltExplosion;

    [Header("属性別ゴースト（魂）エフェクト（0:炎 1:氷 2:雷(紫) 3:風）")]
    public GameObject[] elementSoulGhost = new GameObject[4];

    [Header("AAA複合レイヤー：StylizedSlash Pack2 (NamuFX・横斬り厳選)")]
    public GameObject namuLightSlash1;
    public GameObject namuLightSlash2;
    public GameObject namuLightFinisher;
    public GameObject[] namuElementSlash = new GameObject[4];
    public GameObject namuShiftAoe;
    public GameObject namuCounterInk;
    public GameObject namuLightningAoe;

    [Header("AAA複合レイヤー：Cartoon FX Remaster (CFXR)")]
    public GameObject[] cfxrSwordSpiral = new GameObject[4];
    public GameObject[] cfxrSwordCrossHit = new GameObject[4];
    public GameObject[] cfxrElementHitAir = new GameObject[4];
    public GameObject cfxrFlash;
    public GameObject cfxrGroundHit;
    public GameObject cfxrJustDodgeGlow;
    public GameObject cfxrFireUltBurst;
    public GameObject cfxrVioletFirework;
    public GameObject cfxrWindRunicAura;
    public GameObject cfxrWindTrails;
    public GameObject cfxrWindLeavesShield;
    public GameObject cfxrSwordThinSpiralPlain;
    public GameObject cfxrSparksRain;
    public GameObject cfxrFallingStars;

    [Header("AAA複合レイヤー：100BestEffectPack (URP厳選)")]
    public GameObject bestFireBurst;
    public GameObject bestFireUlt;
    public GameObject bestLightningBurst;
    public GameObject bestExplosionCore;
    public GameObject bestMagicBreak;
    public GameObject bestWindPortal;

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
