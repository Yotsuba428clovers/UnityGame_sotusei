using UnityEngine;

// 戦闘で集めたコインを消費して魔剣・基礎能力を恒久強化するローグライト成長システム
public static class PermanentUpgrades
{
    public enum Stat { Attack, MaxHp, Reaction, Gauge, Speed }

    public const int MaxLevel = 5;
    static readonly int[] Costs = { 20, 45, 80, 125, 180 };

    public static int BankCoins => SaveManager.Load().bankCoins;

    public static int GetLevel(Stat stat)
    {
        var d = SaveManager.Load();
        switch (stat)
        {
            case Stat.Attack: return Mathf.Clamp(d.atkLv, 0, MaxLevel);
            case Stat.MaxHp: return Mathf.Clamp(d.hpLv, 0, MaxLevel);
            case Stat.Reaction: return Mathf.Clamp(d.reactLv, 0, MaxLevel);
            case Stat.Gauge: return Mathf.Clamp(d.gaugeLv, 0, MaxLevel);
            default: return Mathf.Clamp(d.speedLv, 0, MaxLevel);
        }
    }

    public static int GetCost(Stat stat)
    {
        int lv = GetLevel(stat);
        return lv >= MaxLevel ? 0 : Costs[lv];
    }

    public static bool CanBuy(Stat stat)
    {
        int lv = GetLevel(stat);
        return lv < MaxLevel && BankCoins >= Costs[lv];
    }

    public static bool TryBuy(Stat stat)
    {
        var d = SaveManager.Load();
        int lv = GetLevel(stat);
        if (lv >= MaxLevel) return false;
        int cost = Costs[lv];
        if (d.bankCoins < cost) return false;

        d.bankCoins -= cost;
        switch (stat)
        {
            case Stat.Attack: d.atkLv = lv + 1; break;
            case Stat.MaxHp: d.hpLv = lv + 1; break;
            case Stat.Reaction: d.reactLv = lv + 1; break;
            case Stat.Gauge: d.gaugeLv = lv + 1; break;
            case Stat.Speed: d.speedLv = lv + 1; break;
        }
        SaveManager.Save(d);
        return true;
    }

    public static float AttackMultiplier => 1f + GetLevel(Stat.Attack) * .12f;
    public static float BonusMaxHp => GetLevel(Stat.MaxHp) * 60f;
    public static float ReactionMultiplier => 1f + GetLevel(Stat.Reaction) * .15f;
    public static float GaugeMultiplier => 1f + GetLevel(Stat.Gauge) * .15f;
    public static float SpeedMultiplier => 1f + GetLevel(Stat.Speed) * .06f;

    public static string Name(Stat stat)
    {
        switch (stat)
        {
            case Stat.Attack: return UiLanguage.Pick("魔剣鍛造（攻撃力）", "Blade Forging (ATK)");
            case Stat.MaxHp: return UiLanguage.Pick("守護の紋（最大HP）", "Aegis Crest (Max HP)");
            case Stat.Reaction: return UiLanguage.Pick("共鳴増幅（属性反応）", "Elemental Resonance");
            case Stat.Gauge: return UiLanguage.Pick("霊力循環（必殺効率）", "Aether Flow (ULT Gain)");
            default: return UiLanguage.Pick("疾風歩（攻撃速度）", "Zephyr Step (Atk Speed)");
        }
    }

    public static string Description(Stat stat)
    {
        switch (stat)
        {
            case Stat.Attack: return UiLanguage.Pick("通常・強攻撃・特殊斬りの基礎威力を底上げ", "Boosts base Light, Heavy, Shift & Counter damage");
            case Stat.MaxHp: return UiLanguage.Pick("出撃時の最大HPを増加させ、連戦の安定性を高める", "Increases starting Max HP for longer runs");
            case Stat.Reaction: return UiLanguage.Pick("すべての属性反応による追加ダメージを強化", "Boosts bonus damage of all Elemental Reactions");
            case Stat.Gauge: return UiLanguage.Pick("ヒット時の必殺ゲージ獲得量を増加させる", "Increases Ultimate Gauge gained per hit");
            default: return UiLanguage.Pick("通常コンボの振り速度を常時引き上げる", "Permanently boosts combo attack speed");
        }
    }

    public static string EffectSummary(Stat stat, int level)
    {
        switch (stat)
        {
            case Stat.Attack: return $"+{level * 12}%";
            case Stat.MaxHp: return $"+{level * 60} HP";
            case Stat.Reaction: return $"+{level * 15}%";
            case Stat.Gauge: return $"+{level * 15}%";
            default: return $"+{level * 6}%";
        }
    }
}
