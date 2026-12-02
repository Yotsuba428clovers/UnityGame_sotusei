using UnityEngine;

// 戦闘で集めたコインを消費して魔剣・基礎能力を恒久強化するローグライト成長システム
public static class PermanentUpgrades
{
    public enum Stat { Attack, MaxHp, Reaction, Gauge, Speed }

    public const int MaxLevel = 5;
    public const float BaseMaxHp = 220f;
    public const float BaseLightDamage = 25f;
    public const float BaseHeavyDamage = 65f;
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

    public static bool HasAnyAffordable()
    {
        for (int i = 0; i < 5; i++)
            if (CanBuy((Stat)i)) return true;
        return false;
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

    public static float AttackMultiplierFor(int lv) => 1f + lv * .12f;
    public static float BonusMaxHpFor(int lv) => lv * 30f;
    public static float ReactionMultiplierFor(int lv) => 1f + lv * .15f;
    public static float GaugeMultiplierFor(int lv) => 1f + lv * .15f;
    public static float SpeedMultiplierFor(int lv) => 1f + lv * .06f;

    public static float AttackMultiplier => AttackMultiplierFor(GetLevel(Stat.Attack));
    public static float BonusMaxHp => BonusMaxHpFor(GetLevel(Stat.MaxHp));
    public static float ReactionMultiplier => ReactionMultiplierFor(GetLevel(Stat.Reaction));
    public static float GaugeMultiplier => GaugeMultiplierFor(GetLevel(Stat.Gauge));
    public static float SpeedMultiplier => SpeedMultiplierFor(GetLevel(Stat.Speed));

    public static int PowerRating(Stat? previewPlusOne = null)
    {
        int a = GetLevel(Stat.Attack) + (previewPlusOne == Stat.Attack ? 1 : 0);
        int h = GetLevel(Stat.MaxHp) + (previewPlusOne == Stat.MaxHp ? 1 : 0);
        int r = GetLevel(Stat.Reaction) + (previewPlusOne == Stat.Reaction ? 1 : 0);
        int g = GetLevel(Stat.Gauge) + (previewPlusOne == Stat.Gauge ? 1 : 0);
        int s = GetLevel(Stat.Speed) + (previewPlusOne == Stat.Speed ? 1 : 0);
        a = Mathf.Min(a, MaxLevel); h = Mathf.Min(h, MaxLevel); r = Mathf.Min(r, MaxLevel);
        g = Mathf.Min(g, MaxLevel); s = Mathf.Min(s, MaxLevel);
        return 1000 + a * 160 + h * 130 + r * 150 + g * 120 + s * 140;
    }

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

    public static string ConcreteJump(Stat stat, int lv)
    {
        int next = Mathf.Min(MaxLevel, lv + 1);
        bool max = lv >= MaxLevel;
        switch (stat)
        {
            case Stat.Attack:
                int l0 = Mathf.RoundToInt(BaseLightDamage * AttackMultiplierFor(lv));
                int h0 = Mathf.RoundToInt(BaseHeavyDamage * AttackMultiplierFor(lv));
                if (max) return UiLanguage.Pick($"通常 {l0} / 強 {h0}（最大）", $"Light {l0} / Heavy {h0} (MAX)");
                int l1 = Mathf.RoundToInt(BaseLightDamage * AttackMultiplierFor(next));
                int h1 = Mathf.RoundToInt(BaseHeavyDamage * AttackMultiplierFor(next));
                return UiLanguage.Pick($"通常 {l0}→{l1}　強 {h0}→{h1}", $"Light {l0}→{l1}  Heavy {h0}→{h1}");
            case Stat.MaxHp:
                int hp0 = Mathf.RoundToInt(BaseMaxHp + BonusMaxHpFor(lv));
                if (max) return UiLanguage.Pick($"最大HP {hp0}（最大）", $"Max HP {hp0} (MAX)");
                int hp1 = Mathf.RoundToInt(BaseMaxHp + BonusMaxHpFor(next));
                return UiLanguage.Pick($"最大HP {hp0} → {hp1}（+30）", $"Max HP {hp0} → {hp1} (+30)");
            case Stat.Reaction:
                int r0 = Mathf.RoundToInt(ReactionMultiplierFor(lv) * 100f);
                if (max) return UiLanguage.Pick($"反応威力 {r0}%（最大）", $"Reaction {r0}% (MAX)");
                int r1 = Mathf.RoundToInt(ReactionMultiplierFor(next) * 100f);
                return UiLanguage.Pick($"反応威力 {r0}% → {r1}%（+15%）", $"Reaction {r0}% → {r1}% (+15%)");
            case Stat.Gauge:
                int g0 = Mathf.RoundToInt(GaugeMultiplierFor(lv) * 100f);
                if (max) return UiLanguage.Pick($"ゲージ獲得 {g0}%（最大）", $"ULT Gain {g0}% (MAX)");
                int g1 = Mathf.RoundToInt(GaugeMultiplierFor(next) * 100f);
                return UiLanguage.Pick($"ゲージ獲得 {g0}% → {g1}%（+15%）", $"ULT Gain {g0}% → {g1}% (+15%)");
            default:
                float s0 = SpeedMultiplierFor(lv);
                if (max) return UiLanguage.Pick($"コンボ速度 ×{s0:F2}（最大）", $"Combo Speed ×{s0:F2} (MAX)");
                float s1 = SpeedMultiplierFor(next);
                return UiLanguage.Pick($"コンボ速度 ×{s0:F2} → ×{s1:F2}", $"Combo Speed ×{s0:F2} → ×{s1:F2}");
        }
    }

    public static string CombatBenefit(Stat stat)
    {
        switch (stat)
        {
            case Stat.Attack:
                return UiLanguage.Pick("【体感メリット】通常・強攻撃・特殊切替斬り・カウンター反撃の実ダメージが直結して伸び、雑魚兵をより少ない手数で一掃できます。",
                                       "[COMBAT IMPACT] Directly boosts Light, Heavy, Shift Slash, and Counter damage—clearing waves faster and melting bosses.");
            case Stat.MaxHp:
                return UiLanguage.Pick("【体感メリット】基礎HP 220 を底上げ。強敵の連撃やボスの叩きつけを受けても耐え切れる回数が増え、高ウェーブ攻略が安定します。",
                                       "[COMBAT IMPACT] Raises your tight 220 base HP so you survive boss slams and heavy ambushes in late waves & Endless.");
            case Stat.Reaction:
                return UiLanguage.Pick("【体感メリット】火走り・永久凍土・霜伝いなど全16種の属性反応の爆発ダメージが大幅強化。結界破壊後の追い打ちが一撃必殺級に。",
                                       "[COMBAT IMPACT] Amplifies all 16 Elemental Reactions—turning Shift Slash and Ward Shatters into massive crowd-clearing nukes.");
            case Stat.Gauge:
                return UiLanguage.Pick("【体感メリット】必殺技（ULT）の回転率が大幅アップ！ピンチの切り返しやボスへの大技を1戦あたり何度も叩き込めます。",
                                       "[COMBAT IMPACT] Charges your Ultimate much faster, letting you unleash invincible burst finishers multiple times per stage.");
            default:
                return UiLanguage.Pick("【体感メリット】通常コンボの振りが目に見えて軽快になり、3段〆→特殊切替斬りへの繋ぎやすさと回避キャンセルの反応が向上します。",
                                       "[COMBAT IMPACT] Noticeably snappier sword swings, faster 3-hit finishers into Shift Slash, and tighter dodge windows.");
        }
    }
}
