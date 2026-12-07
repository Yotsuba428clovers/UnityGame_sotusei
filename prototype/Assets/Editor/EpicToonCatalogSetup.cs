using System.IO;
using UnityEditor;
using UnityEngine;

// Epic Toon FXから厳選したVFX・効果音をResources/BattleVfxAudioCatalog.assetへ登録するビルダー
public static class EpicToonCatalogSetup
{
    const string AssetPath = "Assets/Resources/BattleVfxAudioCatalog.asset";
    const string PrefabRoot = "Assets/AssetStore/Epic Toon FX/Prefabs/";
    const string SoundRoot = "Assets/AssetStore/Epic Toon FX/Sound/";

    [MenuItem("Tools/Build Epic Toon VFX & Audio Catalog")]
    public static string BuildCatalog()
    {
        if (!Directory.Exists("Assets/Resources"))
            Directory.CreateDirectory("Assets/Resources");

        var catalog = AssetDatabase.LoadAssetAtPath<BattleVfxAudioCatalog>(AssetPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<BattleVfxAudioCatalog>();
            AssetDatabase.CreateAsset(catalog, AssetPath);
        }

        // 通常攻撃コンボ斬撃
        catalog.lightSlash = LoadGo("Combat/Sword/Slash/SwordSlashThin/SwordSlashThinWhite.prefab");
        catalog.lightFinisherSlash = LoadGo("Combat/Sword/Slash/SwordSlashThick/SwordSlashThickWhite.prefab");
        catalog.lightFinisherSpin = LoadGo("Combat/Sword/Spin/SwordSpinWhite.prefab");

        // 属性別斬撃（0:炎 1:氷 2:雷(紫) 3:風）
        catalog.elementSlash = new[]
        {
            LoadGo("Combat/Sword/Slash/SwordSlashThick/SwordSlashThickRed.prefab"),
            LoadGo("Combat/Sword/Slash/SwordSlashThick/SwordSlashThickBlue.prefab"),
            LoadGo("Combat/Sword/Slash/SwordSlashThick/SwordSlashThickParple.prefab"),
            LoadGo("Combat/Sword/Slash/SwordSlashThick/SwordSlashThickGreen.prefab")
        };

        // 属性別剣波・回転斬り・クリティカルヒット・魔法陣（すべて4属性色完全対応）
        catalog.elementSwordWave = new[]
        {
            LoadGo("Combat/Sword/Wave/SwordWaveRed.prefab"),
            LoadGo("Combat/Sword/Wave/SwordWaveBlue.prefab"),
            LoadGo("Combat/Sword/Wave/SwordWaveParple.prefab"),
            LoadGo("Combat/Sword/Wave/SwordWaveGreen.prefab")
        };
        catalog.elementSwordSpin = new[]
        {
            LoadGo("Combat/Sword/Spin/SwordSpinRed.prefab"),
            LoadGo("Combat/Sword/Spin/SwordSpinBlue.prefab"),
            LoadGo("Combat/Sword/Spin/SwordSpinParple.prefab"),
            LoadGo("Combat/Sword/Spin/SwordSpinGreen.prefab")
        };
        catalog.elementSwordHitCrit = new[]
        {
            LoadGo("Combat/Sword/Hit/SwordHitCritical/SwordHitRedCritical.prefab"),
            LoadGo("Combat/Sword/Hit/SwordHitCritical/SwordHitBlueCritical.prefab"),
            LoadGo("Combat/Sword/Hit/SwordHit/SwordHitParple.prefab"),
            LoadGo("Combat/Sword/Hit/SwordHitCritical/SwordHitGreenCritical.prefab")
        };
        // 属性別魔法陣はTripo 3D立体魔法陣(VfxArcaneSigil)へ統一（URPで四角板化するCFXR Runicを廃止）
        catalog.elementMagicCircle = new GameObject[4];

        // Tripo 3D立体VFXメッシュ（カスタムフレネル発光Prefab）
        const string TripoVfxRoot = "Assets/TripoVfx/Prefabs/";
        catalog.tripoFirePillar = LoadPath(TripoVfxRoot + "VfxFirePillar.prefab");
        catalog.tripoIceSpire = LoadPath(TripoVfxRoot + "VfxIceSpire.prefab");
        catalog.tripoThunderLance = LoadPath(TripoVfxRoot + "VfxThunderLance.prefab");
        catalog.tripoWindCyclone = LoadPath(TripoVfxRoot + "VfxWindCyclone.prefab");
        catalog.tripoArcaneSigil = LoadPath(TripoVfxRoot + "VfxArcaneSigil.prefab");

        // 属性別ノヴァ衝撃波（煙玉・黄変のない純属性カラーのみ厳選）
        catalog.elementNova = new[]
        {
            LoadGo("Combat/Explosions/SoulExplosion/SoulExplosionOrange.prefab"),
            LoadGo("Combat/Nova/Frost/NovaFrost.prefab"),
            LoadGo("Combat/Nova/Lightning/NovaLightningPurple.prefab"),
            LoadGo("Combat/Nova/Standard/NovaGreen.prefab")
        };

        // 特殊属性切替攻撃（シフトスラッシュ）用の360°回転属性斬撃
        catalog.elementShiftWhirlwind = new[]
        {
            LoadGo("Combat/Sword/Whirlwind/SwordWhirlwindRed.prefab"),
            LoadGo("Combat/Sword/Whirlwind/SwordWhirlwindBlue.prefab"),
            LoadGo("Combat/Sword/Whirlwind/SwordWhirlwindParple.prefab"),
            LoadGo("Combat/Sword/Whirlwind/SwordWhirlwindGreen.prefab")
        };

        // 属性反応バースト（爆破を廃止し、属性ごとのクリーンなゴースト＆ノヴァ系へ統一）
        catalog.elementReactionBurst = new[]
        {
            LoadGo("Combat/Explosions/SoulExplosion/SoulExplosionOrange.prefab"),
            LoadGo("Combat/Nova/Frost/NovaFrost.prefab"),
            LoadGo("Combat/Explosions/SoulExplosion/SoulExplosionPurple.prefab"),
            LoadGo("Combat/Explosions/SoulExplosion/SoulExplosionGreen.prefab")
        };

        // 属性別ゴースト（魂）エフェクト（0:炎 1:氷 2:雷(紫) 3:風）
        catalog.elementSoulGhost = new[]
        {
            LoadGo("Combat/Death/Souls/SoulFireDeath.prefab"),
            LoadGo("Combat/Death/Souls/SoulFrostDeath.prefab"),
            LoadGo("Combat/Death/Souls/SoulMysticDeath.prefab"),
            LoadGo("Combat/Explosions/SoulExplosion/SoulExplosionGreen.prefab")
        };

        // 属性ヒット魔法スパーク
        catalog.elementHitMagic = new[]
        {
            LoadGo("Combat/Sword/Hit/SwordHitMagic/SwordHitMagicRed.prefab"),
            LoadGo("Combat/Sword/Hit/SwordHitMagic/SwordHitMagicBlue.prefab"),
            LoadGo("Combat/Sword/Hit/SwordHit/SwordHitParple.prefab"),
            LoadGo("Combat/Sword/Hit/SwordHitMagic/SwordHitMagicGreen.prefab")
        };

        // ピラー系・打ち上げ演出
        catalog.elementPillar = new[]
        {
            LoadGo("Combat/Explosions/FireballSharpExplosion/ExplosionFireballSharpFire.prefab"),
            LoadGo("Combat/Magic/PillarBlast/MagicPillarBlastBlue.prefab"),
            LoadGo("Combat/Explosions/SoulExplosion/SoulExplosionPurple.prefab"),
            LoadGo("Combat/Magic/PillarBlast/MagicPillarBlastGreen.prefab")
        };

        // 結界3D黄金バリア・結界破壊・コイン・戦場環境光粒
        catalog.wardShieldLoop = LoadGo("Combat/Shield/ShieldSoftYellow.prefab");
        catalog.wardBreakBurst = LoadGo("Combat/Explosions/SparkleExplosion/SparkleExplosionYellow.prefab");
        catalog.coinSparkle = LoadGo("Combat/Explosions/SparkleExplosion/SparkleExplosionYellow.prefab");
        catalog.arenaAmbientMotes = LoadGo("Environment/Dust/DustMotesLively.prefab");

        // 属性別ULT専用（URPで四角板化する旧MagicField/MagicCircleを廃止し、Tripo 3D＋CFXRルーンへ統一）
        catalog.windDomainField = null;
        catalog.windDomainCircle = null;
        catalog.frostUltExplosion = LoadGo("Combat/Explosions/FrostExplosion/FrostExplosion.prefab");
        catalog.lightningUltExplosion = LoadGo("Combat/Explosions/SoulExplosion/SoulExplosionPurple.prefab");

        // AAA複合レイヤー①：StylizedSlash Pack2 (NamuFX・色一致＆水平斬りのみ厳選、黒インク・ランダム縦回転AoEは廃止)
        const string NamuRoot = "Assets/NamuFX/Simple Stylized Slash vol2/Prefabs/";
        catalog.namuLightSlash1 = LoadPath(NamuRoot + "Slash_A.prefab");
        catalog.namuLightSlash2 = LoadPath(NamuRoot + "Slash_A.prefab");
        catalog.namuLightFinisher = null; // 縦斬り上げはCFXR PLAINを剣軌道角で制御
        catalog.namuElementSlash = new[]
        {
            null,                                      // 炎：CFXR FIRE 360 + SwordSlashThickRed で純紅蓮に統一
            LoadPath(NamuRoot + "Slash_Water.prefab"), // 氷：水氷飛沫の横斬り
            null,                                      // 雷：SwordSlashThickParple + CFXR紫染め で純紫に統一
            null                                       // 風：SwordSlashThickGreen + CFXR葉/風 で純エメラルドに統一
        };
        catalog.namuShiftAoe = null;
        catalog.namuCounterInk = null;
        catalog.namuLightningAoe = null;

        // AAA複合レイヤー②：Cartoon FX Remaster (CFXR・爆破＆白飛びFlashを廃止し、剣軌跡・ヒット火花・風ルーンのみ厳選)
        const string CfxrRoot = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/";
        catalog.cfxrSwordSpiral = new[]
        {
            LoadPath(CfxrRoot + "Sword Trails/Fire/CFXR4 Sword Trail FIRE (360 Spiral).prefab"),
            LoadPath(CfxrRoot + "Sword Trails/Ice/CFXR4 Sword Trail ICE (360 Spiral).prefab"),
            LoadPath(CfxrRoot + "Sword Trails/Plain/CFXR4 Sword Trail PLAIN (360 Spiral).prefab"),
            LoadPath(CfxrRoot + "Sword Trails/Plain/CFXR4 Sword Trail PLAIN (360 Spiral).prefab")
        };
        catalog.cfxrSwordCrossHit = new[]
        {
            LoadPath(CfxrRoot + "Sword Trails/Fire/CFXR4 Sword Hit FIRE (Cross).prefab"),
            LoadPath(CfxrRoot + "Sword Trails/Ice/CFXR4 Sword Hit ICE (Cross).prefab"),
            LoadPath(CfxrRoot + "Electric/CFXR3 Hit Electric C (Air).prefab"),
            LoadPath(CfxrRoot + "Nature/CFXR3 Hit Leaves A (Lit).prefab")
        };
        catalog.cfxrElementHitAir = new[]
        {
            LoadPath(CfxrRoot + "Fire/CFXR3 Hit Fire B (Air).prefab"),
            LoadPath(CfxrRoot + "Ice/CFXR3 Hit Ice B (Air).prefab"),
            LoadPath(CfxrRoot + "Electric/CFXR Electrified 3.prefab"),
            LoadPath(CfxrRoot + "Nature/CFXR3 Hit Leaves A (Lit).prefab")
        };
        catalog.cfxrFlash = null;
        catalog.cfxrGroundHit = null;
        catalog.cfxrJustDodgeGlow = LoadPath(CfxrRoot + "Impacts/CFXR Impact Glowing HDR (Blue).prefab");
        catalog.cfxrFireUltBurst = null;
        catalog.cfxrVioletFirework = null;
        catalog.cfxrWindRunicAura = null; // URPで四角板化するため廃止しTripo 3D翠風魔法陣へ統一
        catalog.cfxrWindTrails = LoadPath(CfxrRoot + "Nature/CFXR4 Wind Trails.prefab");
        catalog.cfxrWindLeavesShield = LoadPath(CfxrRoot + "Nature/CFXR3 Shield Leaves A (Lit).prefab");
        catalog.cfxrSwordThinSpiralPlain = LoadPath(CfxrRoot + "Sword Trails/Plain/CFXR4 Sword Trail PLAIN (360 Thin Spiral).prefab");
        catalog.cfxrSparksRain = LoadPath(CfxrRoot + "Electric/CFXR2 Sparks Rain.prefab");
        catalog.cfxrFallingStars = LoadPath(CfxrRoot + "Magic Misc/CFXR4 Falling Stars.prefab");

        // AAA複合レイヤー③：爆破系は全廃止（視界クリア＆ゴースト重視）
        catalog.bestFireBurst = null;
        catalog.bestFireUlt = null;
        catalog.bestLightningBurst = null;
        catalog.bestExplosionCore = null;
        catalog.bestMagicBreak = null;
        catalog.bestWindPortal = null;

        // Epic Toon FX WAV効果音
        catalog.elementReactionSfx = new[]
        {
            LoadClip("etfx_explosion_fireball.wav"),
            LoadClip("etfx_explosion_frost.wav"),
            LoadClip("etfx_explosion_lightning.wav"),
            LoadClip("etfx_explosion_storm.wav")
        };
        catalog.elementSwingSfx = new[]
        {
            LoadClip("etfx_shoot_fireball.wav"),
            LoadClip("etfx_shoot_frost.wav"),
            LoadClip("etfx_shoot_lightning.wav"),
            LoadClip("etfx_shoot_storm.wav")
        };
        catalog.shiftSlashFlashSfx = LoadClip("etfx_shoot_flash.wav");
        catalog.shiftSlashMagicSfx = LoadClip("etfx_explosion_magic2.wav");
        catalog.hitMetalSfx = LoadClip("etfx_impact_metal03.wav");
        catalog.hitMiniMagicSfx = LoadClip("etfx_explosion_minimagic.wav");
        catalog.wardGuardSfx = LoadClip("etfx_impact_metal01.wav");
        catalog.wardBreakSparkleSfx = LoadClip("etfx_explosion_sparkle3.wav");
        catalog.wardBreakSharpSfx = LoadClip("etfx_explosion_sharp.wav");
        catalog.coinSparkleSfx = LoadClip("etfx_explosion_sparkle2.wav");

        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        int assigned = 0;
        if (catalog.lightSlash) assigned++;
        if (catalog.wardShieldLoop) assigned++;
        if (catalog.shiftSlashFlashSfx) assigned++;
        foreach (var g in catalog.elementReactionBurst) if (g) assigned++;
        foreach (var g in catalog.elementShiftWhirlwind) if (g) assigned++;
        foreach (var c in catalog.elementReactionSfx) if (c) assigned++;
        int ghostAssigned = 0;
        foreach (var g in catalog.elementSoulGhost) if (g) ghostAssigned++;
        return $"Built BattleVfxAudioCatalog ({assigned}/15 base + {ghostAssigned}/4 element soul ghosts verified).";
    }

    static GameObject LoadGo(string relPath) => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + relPath);
    static GameObject LoadPath(string fullPath) => AssetDatabase.LoadAssetAtPath<GameObject>(fullPath);
    static AudioClip LoadClip(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>(SoundRoot + file);
}
