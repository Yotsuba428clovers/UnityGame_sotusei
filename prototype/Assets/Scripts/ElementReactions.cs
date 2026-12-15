using System.Collections.Generic;
using UnityEngine;

// Row is the element already on the target, column is the element that hits next.
public static class ElementReactions
{
    public const float Window = 4f;
    enum Shape { Single, Ring, Fan, Chain }
    enum Effect { Blast, Steam, Arc, Scorch, Shatter, Freeze, ColdArc, ColdDraw,
        Repel, IcePrison, Chain, Haste, Lift, ColdFront, Storm, Cyclone }

    sealed class Recipe
    {
        public readonly string ja, en, detailJa, detailEn;
        public readonly Shape shape;
        public readonly Effect effect;
        public readonly float damage, range;
        public readonly int limit;
        public Recipe(string ja, string en, string detailJa, string detailEn, Shape shape,
            Effect effect, float damage, float range = 0, int limit = 1)
        {
            this.ja = ja; this.en = en; this.detailJa = detailJa; this.detailEn = detailEn;
            this.shape = shape; this.effect = effect; this.damage = damage; this.range = range; this.limit = limit;
        }
    }

    static readonly Recipe[,] recipes = {
        {
            new Recipe("爆芯","Flashpoint","刻印を爆発させ、周囲に大ダメージ。","Detonate the mark for heavy area damage.",Shape.Ring,Effect.Blast,44,3.6f,6),
            new Recipe("蒸気幕","Steam Veil","蒸気で周囲の攻撃を中断する。","Interrupt nearby enemies in a burst of steam.",Shape.Ring,Effect.Steam,18,3.5f,6),
            new Recipe("雷管","Arc Fuse","強い火花が近くの敵へ二度飛ぶ。","A powerful spark jumps twice to nearby enemies.",Shape.Chain,Effect.Arc,46,3.2f,3),
            new Recipe("火走り","Flame Wake","前方へ火の粉を飛ばし、継続ダメージ。","Scatter burning embers in a forward fan.",Shape.Fan,Effect.Scorch,14,6.5f,7)
        }, {
            new Recipe("熱砕","Thermal Fracture","単体に特大ダメージ。ボスのブレイク値も削る。","Shatter one target for massive damage and boss break.",Shape.Single,Effect.Shatter,82),
            new Recipe("永久凍土","Deep Freeze","対象を長時間凍結する。","Hold the target in a prolonged freeze.",Shape.Single,Effect.Freeze,32),
            new Recipe("霜伝い","Frost Circuit","冷気を帯びた雷が連鎖し、移動を遅くする。","Chain cold lightning and slow each target.",Shape.Chain,Effect.ColdArc,24,3.8f,4),
            new Recipe("氷渦","Glacial Draw","周囲を引き寄せ、鈍足にする。","Pull nearby enemies inward and slow them.",Shape.Ring,Effect.ColdDraw,20,4.2f,6)
        }, {
            new Recipe("電爆","Plasma Burst","衝撃で周囲の敵を押し返す。","Repel nearby enemies with a plasma shockwave.",Shape.Ring,Effect.Repel,28,4.2f,7),
            new Recipe("氷牢","Static Prison","対象と近くの二体を順に凍結。","Freeze the target and up to two nearby foes in sequence.",Shape.Chain,Effect.IcePrison,18,2.7f,3),
            new Recipe("連環雷","Chain Surge","最大六体を貫く連鎖雷撃。","Send lightning through up to six targets.",Shape.Chain,Effect.Chain,32,4.5f,6),
            new Recipe("迅雷歩","Storm Tempo","雷を解放し、3秒間通常攻撃が速くなる。","Discharge the mark and speed up light attacks for 3s.",Shape.Single,Effect.Haste,35)
        }, {
            new Recipe("火柱","Fire Updraft","周囲の敵を火の上昇気流で打ち上げる。","Launch nearby enemies in a fiery updraft.",Shape.Ring,Effect.Lift,28,3.7f,6),
            new Recipe("寒波","Cold Front","前方の扇状範囲を凍結する。","Freeze enemies in a broad forward fan.",Shape.Fan,Effect.ColdFront,22,5.8f,7),
            new Recipe("嵐眼","Storm Eye","周囲へ同時に放電し、攻撃を止める。","Discharge in all directions, interrupting nearby foes.",Shape.Ring,Effect.Storm,24,4.8f,5),
            new Recipe("双旋風","Twin Cyclone","広い範囲の敵を浮かせて中心に集める。","Lift a wide group and draw them into the center.",Shape.Ring,Effect.Cyclone,20,5.5f,8)
        }
    };

    public static string Name(Element opener, Element finisher)
    {
        var r = recipes[(int)opener,(int)finisher];
        return UiLanguage.Pick(r.ja,r.en);
    }
    public static string Description(Element opener, Element finisher)
    {
        var r = recipes[(int)opener,(int)finisher];
        return UiLanguage.Pick(r.detailJa,r.detailEn);
    }

    // Secondary damage uses TakeHit, never the primer entry point. Consequently
    // splash and arcs cannot recurse, spend another ward pip or create a new mark.
    static readonly List<Enemy> targets = new List<Enemy>(8);
    static int fxFrame, fxCount;
    public static void Resolve(Enemy contact, Element opener, Element finisher, PlayerCombat caster, bool wardBroken = false)
    {
        var r = recipes[(int)opener,(int)finisher];
        Vector3 origin = contact.transform.position, start = origin;
        Vector3 forward = caster != null ? caster.transform.forward : Vector3.forward;
        targets.Clear();
        targets.Add(contact);
        while (targets.Count < r.limit)
        {
            Enemy nearest = null;
            float best = r.range * r.range;
            foreach (var other in Enemy.All)
            {
                if (!other || other.IsDead || targets.Contains(other)) continue;
                Vector3 point = other.AttackTargetFrom(start);
                Vector3 offset = Vector3.ProjectOnPlane(point - start, Vector3.up);
                float distance = offset.sqrMagnitude;
                if (distance > best || (r.shape == Shape.Fan && Vector3.Dot(forward, offset.normalized) < .30f)) continue;
                if (!ArenaGeometry.ClearPath(start, point)) continue;
                nearest = other;
                best = distance;
            }
            if (!nearest) break;
            targets.Add(nearest);
            if (r.shape == Shape.Chain) start = nearest.transform.position;
        }

        if (fxFrame != Time.frameCount) { fxFrame = Time.frameCount; fxCount = 0; }
        bool show = fxCount++ < 3;
        Color color = Color.Lerp(ElementUtil.GetColor(opener), ElementUtil.GetColor(finisher), .65f);
        float reactionDamage = r.damage * PermanentUpgrades.ReactionMultiplier;
        bool focused = caster && opener == finisher && caster.FirstElement == opener && caster.SecondElement == opener;
        if (focused)
            reactionDamage *= BattleLoadout.FocusedReactionMultiplier;
        GameManager.Instance?.RecordReaction();
        if (show)
        {
            float size = r.shape == Shape.Chain || r.shape == Shape.Single ? 1.4f : r.range;
            if (r.effect != Effect.Cyclone || CombatPresentation.StartCyclonePulse(origin, false))
                CombatPulse.Create(origin, color, size, .32f, false, forward, r.shape == Shape.Fan ? 145f : 360f);
            CombatPresentation.ReactionImpact(origin, opener, finisher, focused, wardBroken);
            SpawnReactionSculpture(origin, forward, r.effect, focused);
        }
        if (r.effect == Effect.Haste && caster) caster.GainTailwind(3f);
        Vector3 previous = origin;
        int secondarySculptures = 0;
        foreach (var enemy in targets)
        {
            Vector3 pos = enemy.transform.position;
            if (show && enemy != contact && (r.shape == Shape.Chain || r.effect == Effect.Storm))
            {
                CombatPresentation.LightningArc(previous + Vector3.up, pos + Vector3.up, color);
                if (secondarySculptures < 2)
                {
                    CustomCombatVfx.SpawnThunderLance(pos, .68f, .62f, 16f,
                        r.effect == Effect.ColdArc ? Color.Lerp(ElementUtil.GetColor(Element.Lightning), ElementUtil.GetColor(Element.Ice), .42f) : (Color?)null);
                    secondarySculptures++;
                }
            }
            if (r.shape == Shape.Chain) previous = pos;
            if (enemy.IsDead) continue;
            Vector3 push = Vector3.ProjectOnPlane(pos - origin, Vector3.up).normalized;
            if (push.sqrMagnitude < .01f) push = forward;
            float impulse = r.effect == Effect.Repel ? 3.8f : r.effect == Effect.Blast ? 1.2f : 0f;
            enemy.TakeHit(reactionDamage, null, push * impulse, finisher, DamagePopup.DamageKind.Reaction, color);
            if (enemy.IsDead) continue;
            switch (r.effect)
            {
                case Effect.Steam: enemy.Interrupt(1.5f); break;
                case Effect.Scorch: enemy.Scorch(); break;
                case Effect.Shatter: enemy.DamageBreak(45f); break;
                case Effect.Freeze: enemy.Freeze(3.3f); break;
                case Effect.ColdArc: enemy.Chill(3f); break;
                case Effect.ColdDraw: enemy.PullToward(origin,3f); enemy.Chill(2.5f); break;
                case Effect.IcePrison: enemy.Freeze(1.6f); break;
                case Effect.Lift: enemy.Launch(1.45f); break;
                case Effect.ColdFront: enemy.Freeze(1.9f); break;
                case Effect.Storm: enemy.Interrupt(.85f); break;
                case Effect.Cyclone: enemy.Launch(.85f); enemy.PullToward(origin,3.8f); break;
            }
        }
        targets.Clear();
    }

    // 16種すべての元素反応に応じたTripo 3D立体属性造形（原神・リリンク・スタレ着想）
    static void SpawnReactionSculpture(Vector3 origin, Vector3 forward, Effect effect, bool focused)
    {
        float sc = focused ? 1.15f : .96f;
        Vector3 right = Vector3.Cross(Vector3.up, forward.sqrMagnitude > .001f ? forward.normalized : Vector3.forward).normalized;
        switch (effect)
        {
            case Effect.Blast:
            case Effect.Scorch:
                CustomCombatVfx.SpawnFirePillar(origin, sc * 1.05f, .92f);
                break;
            case Effect.Lift: // 火柱：中央＋左右の紅蓮3連火柱
                CustomCombatVfx.SpawnFirePillar(origin, sc * 1.08f, .95f);
                CustomCombatVfx.SpawnFirePillar(origin + right * 1.85f, sc * .74f, .82f);
                CustomCombatVfx.SpawnFirePillar(origin - right * 1.85f, sc * .74f, .82f);
                break;
            case Effect.Shatter: // 熱砕：氷晶柱＋紅蓮・氷結クリスタル粉砕
                CustomCombatVfx.SpawnIceSpire(origin, sc * 1.05f, .82f, true);
                CustomCombatVfx.SpawnShatterShards(origin, ElementUtil.GetColor(Element.Ice), 14, 4.6f);
                break;
            case Effect.Freeze:
            case Effect.IcePrison:
                CustomCombatVfx.SpawnIceSpire(origin, sc * 1.02f, .96f, true);
                break;
            case Effect.ColdFront: // 寒波：前方扇状に氷晶スパイク展開
                CustomCombatVfx.SpawnIceSpire(origin + forward * 1.4f, sc * .90f, .90f, true);
                CustomCombatVfx.SpawnIceSpire(origin + forward * 2.6f + right * 1.35f, sc * .72f, .82f, false);
                CustomCombatVfx.SpawnIceSpire(origin + forward * 2.6f - right * 1.35f, sc * .72f, .82f, false);
                break;
            case Effect.Arc:
            case Effect.Chain:
            case Effect.Storm:
            case Effect.Repel:
                CustomCombatVfx.SpawnThunderLance(origin, sc * 1.02f, .76f, 13f);
                break;
            case Effect.ColdArc: // 霜伝い：氷彩を帯びた紫雷の槍
                CustomCombatVfx.SpawnThunderLance(origin, sc * .98f, .76f, 14f,
                    Color.Lerp(ElementUtil.GetColor(Element.Lightning), ElementUtil.GetColor(Element.Ice), .40f));
                break;
            case Effect.Cyclone: // 双旋風：3層エメラルド大竜巻
                CustomCombatVfx.SpawnWindCyclone(origin, sc * 1.22f, 1.02f, 3);
                break;
            case Effect.ColdDraw: // 氷渦：氷シアン×翠風の2層渦
                CustomCombatVfx.SpawnWindCyclone(origin, sc * 1.10f, .94f, 2,
                    Color.Lerp(ElementUtil.GetColor(Element.Wind), ElementUtil.GetColor(Element.Ice), .42f));
                break;
            case Effect.Haste:
                CustomCombatVfx.SpawnWindCyclone(origin, sc * .95f, .82f, 2);
                break;
            case Effect.Steam: // 蒸気幕：柔らかな白シアン渦
                CustomCombatVfx.SpawnWindCyclone(origin, sc * 1.04f, .86f, 2,
                    Color.Lerp(ElementUtil.GetColor(Element.Ice), Color.white, .46f));
                break;
        }
    }
}
