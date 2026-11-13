using System;
using System.Collections.Generic;

namespace BallGame.Core;

/// <summary>
/// 伤害子链（碰撞体系 P2）。一次伤害固定按下面的顺序结算，任何一个阶段都不能乱序：
/// ① 归一（非攻击类伤害强制普通类型/无子类型）
/// ② 充能闪避（成功则整次伤害无效，不扣护盾、不扣血）
/// ③ 护盾吸收（只挡攻击类，除非特殊效果带 shield_blocks_all）
/// ④ 拆成本体伤害 / 额外伤害（防御和减伤只作用于本体部分）
/// ⑤ 防御（只减攻击类，1 点防御减 1 点伤害）
/// ⑥ 免疫 / 减伤乘区（只乘本体部分）
/// ⑦ 扣血（生命值可以降到 0 以下；什么时候移出战场由 BattleWorld 统一处理）
/// ⑧ 写作战记录 + 通知“被攻击 / 失去生命 / 生命减少”三类触发条件
///
/// 对外唯一入口仍是 <see cref="DamageSystem.ApplyDamageToBall"/>（P2Verify 与各处调用点都靠它），
/// 本类只是把它的实现拆成显式阶段，方便以后在阶段之间挂事件订阅者；数值与顺序必须与拆分前逐位一致。
/// </summary>
public static class DamagePipeline
{
    /// <summary>结算一次伤害，返回与旧的 ApplyDamageToBall 完全相同的结果对象。</summary>
    public static DamageResult Resolve(
        BattleWorld world,
        BallState target,
        double damage,
        DamageContext context)
    {
        if (damage <= 0.0)
        {
            return new DamageResult();
        }

        var work = new DamageWork
        {
            World = world,
            Target = target,
            Context = context,
            Damage = damage,
            Type = context.Type,
            Subtype = context.Subtype,
            Kind = context.Kind,
        };

        // ① 只有“攻击”类伤害区分类型和子类型；失去生命 / 生命减少一律按普通伤害处理。
        NormalizeKinds(ref work);

        // ② 充能闪避：成功时这次伤害完全无效（不消耗护盾，也不掉血）。
        if (TryDodge(ref work))
        {
            return new DamageResult { Remaining = 0.0, Dodged = true };
        }

        work.HpBefore = target.Hp;

        // ③ 护盾：只挡“攻击”类伤害（除非特殊效果写了 shield_blocks_all）。
        ApplyShield(ref work);

        // ④ 把“额外伤害”和“本体伤害”拆开：防御 / 减伤只作用于本体部分。
        SplitBaseAndExtra(ref work);

        // ⑤ 防御：只减“攻击”类伤害，1 点防御减 1 点伤害。
        ApplyDefense(ref work);

        // ⑥ 免疫（伤害减免）：只乘本体部分，额外伤害不参与减伤。
        ApplyImmunityMultiplier(ref work);

        // ⑦ 扣血：生命值可以降到 0 以下；什么时候从战场移除由 BattleWorld 统一处理。
        CommitHp(ref work);

        // ⑧ 作战记录 + 掉血触发（三个条件各自触发一次；同一次掉血可能同时满足多个）。
        RecordAndNotify(ref work);

        return new DamageResult
        {
            Remaining = work.Remaining,
            Dodged = false,
            HpLost = work.HpLost,
            AbsorbedByShield = work.Absorbed,
            HpBefore = work.HpBefore,
        };
    }

    /// <summary>一次结算过程中在各阶段之间传递的中间值（只有本类可见，避免外部误用）。</summary>
    private struct DamageWork
    {
        public BattleWorld World;
        public BallState Target;
        public DamageContext Context;
        public double Damage;
        public DamageType Type;
        public DamageSubtype Subtype;
        public DamageKind Kind;
        public double HpBefore;
        public double Remaining;
        public double BaseLeft;
        public double ExtraLeft;
        public double Absorbed;
        public double HpLost;
    }

    private static void NormalizeKinds(ref DamageWork work)
    {
        if (work.Kind != DamageKind.Attack)
        {
            work.Type = DamageType.Normal;
            work.Subtype = DamageSubtype.None;
        }
    }

    private static bool TryDodge(ref DamageWork work)
    {
        if (!DamageSystem.TryChargeDodge(work.World, work.Target, work.Damage))
        {
            return false;
        }

        BattleRecorder.Event($"{work.Target.Name} 闪避了这次攻击");
        return true;
    }

    private static void ApplyShield(ref DamageWork work)
    {
        double remaining = work.Damage;
        double absorbed = 0.0;
        if (work.Target.Shield > 0.0 && DamageSystem.ShieldBlocksDamage(work.World, work.Target, work.Kind))
        {
            absorbed = Math.Min(work.Target.Shield, work.Damage);
            work.Target.Shield -= absorbed;
            remaining = work.Damage - absorbed;
            if (absorbed > 0.0)
            {
                BattleRecorder.Event($"{work.Target.Name} 的护盾抵挡了 {BattleRecorder.Number(absorbed)} 点伤害（剩余 {BattleRecorder.Number(work.Target.Shield)} 点护盾）");
            }
        }

        work.Absorbed = absorbed;
        work.Remaining = remaining;
    }

    private static void SplitBaseAndExtra(ref DamageWork work)
    {
        // 额外伤害会被夹在 [-总伤害, 总伤害]，保证本体部分不会为负。
        double extraPart = Math.Clamp(work.Context.ExtraDamage, -work.Damage, work.Damage);
        double basePart = work.Damage - extraPart;
        double absorbedFromBase = Math.Min(work.Absorbed, basePart);
        double baseLeft = basePart - absorbedFromBase;
        double extraLeft = extraPart - Math.Max(0.0, work.Absorbed - absorbedFromBase);

        work.BaseLeft = baseLeft;
        work.ExtraLeft = extraLeft;
        work.Remaining = baseLeft + extraLeft;
    }

    private static void ApplyDefense(ref DamageWork work)
    {
        if (work.Kind != DamageKind.Attack || work.Remaining <= 0.0)
        {
            return;
        }

        double defense = Math.Max(0.0, work.Target.Defense);
        double baseAfter = Math.Max(0.0, work.BaseLeft - defense);
        double totalAfter = Math.Max(0.0, work.Remaining - defense);
        double extraAfter = totalAfter - baseAfter;

        work.BaseLeft = baseAfter;
        work.ExtraLeft = extraAfter;
        work.Remaining = totalAfter;
    }

    private static void ApplyImmunityMultiplier(ref DamageWork work)
    {
        if (work.Kind != DamageKind.Attack || work.Remaining <= 0.0)
        {
            return;
        }

        double multiplier = 1.0;
        bool any = false;
        foreach (DamageReductionRule rule in GetDamageReductions(work.World, work.Target, work.Type, work.Subtype))
        {
            multiplier *= rule.Multiplier;
            any = true;
        }

        if (!any)
        {
            return;
        }

        work.Remaining = Math.Max(0.0, work.BaseLeft * multiplier) + work.ExtraLeft;
        if (work.Remaining < 0.0)
        {
            work.Remaining = 0.0;
        }
    }

    private static void CommitHp(ref DamageWork work)
    {
        if (work.Remaining > 0.0)
        {
            work.Target.Hp -= work.Remaining;
        }

        work.HpLost = Math.Max(0.0, work.HpBefore - work.Target.Hp);
    }

    private static void RecordAndNotify(ref DamageWork work)
    {
        // 作战记录：所有掉血都从这里走，所以这里记一条“生命 -x（现在 …），原因：…”。
        // 记录只在有战斗时才会真正写入（BattleRecorder 内部判断），没开战斗时开销为 0。
        BattleRecorder.HpChanged(work.Target, work.HpBefore, RecordReason(work.Context, work.Target));

        // 掉血触发：通知身上带“被攻击 / 失去生命 / 生命减少”触发条件的通用技能。
        // 三个条件各自触发一次；同一次掉血可能同时满足多个（例：方块攻击既算被攻击、也算生命减少）。
        bool attacked = work.Context.Source == DamageSource.Block && work.Kind == DamageKind.Attack;
        bool loseLife = work.Kind == DamageKind.LoseLife && work.HpLost > 0.0;
        bool lifeReduced = work.HpLost > 0.0;
        work.World.NotifyDamageTriggers(work.Target, attacked, loseLife, lifeReduced, work.Context.Attacker);
    }

    /// <summary>
    /// 给作战记录拼一条中文“掉血原因”（例：“被 普通方块B1 的碰撞伤害击中” / “烧伤”）。
    /// 只用于记录文字，不参与任何战斗数值判定。
    /// </summary>
    private static string RecordReason(DamageContext context, BallState target)
    {
        string typeText = context.Type switch
        {
            DamageType.Fire => "火焰伤害",
            DamageType.Ice => "冰冻伤害",
            DamageType.Lightning => "雷电伤害",
            _ => "普通伤害",
        };

        string kindText = context.Kind switch
        {
            DamageKind.LoseLife => "失去生命",
            DamageKind.ReduceLife => "生命减少",
            _ => typeText,
        };

        if (context.Kind == DamageKind.Attack && context.Subtype == DamageSubtype.Collision)
        {
            kindText += "（碰撞）";
        }

        if (context.Attacker is not null && !ReferenceEquals(context.Attacker, target))
        {
            return $"被 {context.Attacker.Name} 的{kindText}击中";
        }

        if (context.Source == DamageSource.Other)
        {
            return $"受{kindText}影响";
        }

        return kindText;
    }

    /// <summary>收集这个方块身上命中“伤害类型 + 子类型”的减伤规则。</summary>
    private static IEnumerable<DamageReductionRule> GetDamageReductions(
        BattleWorld world,
        BallState ball,
        DamageType type,
        DamageSubtype subtype)
    {
        foreach (string effectId in ball.EffectIds)
        {
            if (!world.Rules.DamageReductions.TryGetValue(effectId, out DamageReductionRule? rule))
            {
                continue;
            }

            bool typeMatches = false;
            foreach (DamageType ruleType in rule.DamageTypes)
            {
                if (ruleType == type)
                {
                    typeMatches = true;
                    break;
                }
            }

            if (!typeMatches)
            {
                continue;
            }

            if (rule.DamageSubtypes is not null)
            {
                bool subtypeMatches = false;
                foreach (DamageSubtype ruleSubtype in rule.DamageSubtypes)
                {
                    if (ruleSubtype == subtype)
                    {
                        subtypeMatches = true;
                        break;
                    }
                }

                if (!subtypeMatches)
                {
                    continue;
                }
            }

            yield return rule;
        }
    }
}
