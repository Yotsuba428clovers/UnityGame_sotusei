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

        // 属性別斬撃（0:炎 1:氷 2:雷 3:風）
        catalog.elementSlash = new[]
        {
            LoadGo("Combat/Sword/Slash/SwordSlashThick/SwordSlashThickRed.prefab"),
            LoadGo("Combat/Sword/Slash/SwordSlashThick/SwordSlashThickBlue.prefab"),
            LoadGo("Combat/Sword/Slash/SwordSlashThin/SwordSlashThinYellow.prefab"),
            LoadGo("Combat/Sword/Slash/SwordSlashThick/SwordSlashThickGreen.prefab")
        };

        // 属性別ノヴァ衝撃波
        catalog.elementNova = new[]
        {
            LoadGo("Combat/Nova/Fire/NovaFireRed.prefab"),
            LoadGo("Combat/Nova/Frost/NovaFrost.prefab"),
            LoadGo("Combat/Nova/Lightning/NovaLightningYellow.prefab"),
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

        // 属性反応の大型爆発バースト
        catalog.elementReactionBurst = new[]
        {
            LoadGo("Combat/Explosions/MagicNovaExplosion/MagicNovaExplosionFire.prefab"),
            LoadGo("Combat/Explosions/FrostExplosion/FrostExplosion.prefab"),
            LoadGo("Combat/Explosions/LightningExplosion/LightningExplosionYellow.prefab"),
            LoadGo("Combat/Explosions/MagicNovaExplosion/MagicNovaExplosionGreen.prefab")
        };

        // 属性ヒット魔法スパーク
        catalog.elementHitMagic = new[]
        {
            LoadGo("Combat/Sword/Hit/SwordHitMagic/SwordHitMagicRed.prefab"),
            LoadGo("Combat/Sword/Hit/SwordHitMagic/SwordHitMagicBlue.prefab"),
            LoadGo("Combat/Sword/Hit/SwordHitMagic/SwordHitMagicYellow.prefab"),
            LoadGo("Combat/Sword/Hit/SwordHitMagic/SwordHitMagicGreen.prefab")
        };

        // ピラー系・打ち上げ演出
        catalog.elementPillar = new[]
        {
            LoadGo("Combat/Explosions/FireballSharpExplosion/ExplosionFireballSharpFire.prefab"),
            LoadGo("Combat/Magic/PillarBlast/MagicPillarBlastBlue.prefab"),
            LoadGo("Combat/Magic/PillarBlast/MagicPillarBlastYellow.prefab"),
            LoadGo("Combat/Magic/PillarBlast/MagicPillarBlastGreen.prefab")
        };

        // 結界3D黄金バリア・結界破壊・コイン・戦場環境光粒
        catalog.wardShieldLoop = LoadGo("Combat/Shield/ShieldSoftYellow.prefab");
        catalog.wardBreakBurst = LoadGo("Combat/Explosions/SparkleExplosion/SparkleExplosionYellow.prefab");
        catalog.coinSparkle = LoadGo("Combat/Explosions/SparkleExplosion/SparkleExplosionYellow.prefab");
        catalog.arenaAmbientMotes = LoadGo("Environment/Dust/DustMotesLively.prefab");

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
        return $"Built BattleVfxAudioCatalog ({assigned}/15 key assets verified).";
    }

    static GameObject LoadGo(string relPath) => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + relPath);
    static AudioClip LoadClip(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>(SoundRoot + file);
}
