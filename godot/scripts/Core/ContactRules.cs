using System;
using System.Collections.Generic;
using System.Linq;

namespace BallGame.Core;

/// <summary>
/// 一次“刚撞上”结算的上下文：碰撞前速度、双方伤害结果等中间数据在规则之间传递。
/// 由 <see cref="ContactRuleRegistry.Handle"/> 创建，规则只读/写这里的数据，不另存状态。
/// </summary>
public sealed class ContactContext
{
    public ContactContext(double aVx0, double aVy0, double bVx0, double bVy0)
    {
        AVx0 = aVx0;
        AVy0 = aVy0;
        BVx0 = bVx0;
        BVy0 = bVy0;
    }

    /// <summary>A 方碰撞前的水平速度（伤害朝向、冰冻撞飞要用）。</summary>
    public double AVx0 { get; }

    /// <summary>A 方碰撞前的竖直速度。</summary>
    public double AVy0 { get; }

    /// <summary>B 方碰撞前的水平速度。</summary>
    public double BVx0 { get; }

    /// <summary>B 方碰撞前的竖直速度。</summary>
    public double BVy0 { get; }

    /// <summary>A 方这次挨撞的伤害结果（由碰撞伤害规则写入，后续技能规则读取闪避标记）。</summary>
    public DamageResult? AResult { get; set; }

    /// <summary>B 方这次挨撞的伤害结果。</summary>
    public DamageResult? BResult { get; set; }
}

/// <summary>
/// “刚撞上”结算中的一个处理器。程序启动时由 <see cref="ContactRuleRegistry"/> 按
/// <see cref="Priority"/> 自动排序，运行中不再改顺序；以后要调整先后只改优先级，不动主流程。
/// </summary>
public interface IContactRule
{
    /// <summary>执行优先级：数值小的先执行（建议留 10 的间隔，方便以后插入）。</summary>
    int Priority { get; }

    /// <summary>稳定 id：同优先级时按 id 的字母序决定先后，保证任何机器上顺序一致。</summary>
    string Id { get; }

    /// <summary>
    /// 执行本规则。返回 false 表示终止后续规则（例如同队只弹开、不再结算伤害）。
    /// </summary>
    bool Execute(BattleWorld world, BallState a, BallState b, ContactContext context);
}

/// <summary>特殊规则：与技能配置无关的硬规则（防僵持、记录、冰冻撞飞、碰撞伤害等）。</summary>
public interface IContactSpecialRule : IContactRule
{
}

/// <summary>碰撞技能：由方块的技能配置驱动（自烧、同队互烧、延长冰冻、内置碰撞技能等）。</summary>
public interface IContactSkillRule : IContactRule
{
}

/// <summary>
/// 方块“刚撞上”时的规则登记表。所有处理器在静态构造时按“优先级 + id”排好一次，
/// 之后每对接触按同一顺序执行，行为与拆分前的 HandleNewContact 逐步等价。
/// </summary>
public static class ContactRuleRegistry
{
    /// <summary>排好序的处理器（只读，供验收/调试查看顺序）。</summary>
    public static IReadOnlyList<IContactRule> Rules { get; } = BuildRules();

    /// <summary>
    /// 结算一对“刚撞上”的方块：建立上下文后按固定顺序执行处理器，
    /// 任何处理器返回 false 就停止后续（同队只弹开就是这样实现的）。
    /// </summary>
    public static void Handle(
        BattleWorld world,
        BallState a,
        BallState b,
        double aVx0,
        double aVy0,
        double bVx0,
        double bVy0)
    {
        var context = new ContactContext(aVx0, aVy0, bVx0, bVy0);
        foreach (IContactRule rule in Rules)
        {
            if (!rule.Execute(world, a, b, context))
            {
                return;
            }
        }
    }

    /// <summary>把特殊规则与碰撞技能合并，按优先级、再按 id 排序；只在程序启动时跑一次。</summary>
    private static IContactRule[] BuildRules()
    {
        var rules = new List<IContactRule>();
        rules.AddRange(SpecialRules());
        rules.AddRange(SkillRules());
        return rules
            .OrderBy(rule => rule.Priority)
            .ThenBy(rule => rule.Id, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>特殊规则登记处（顺序只是声明顺序，真正顺序看 Priority 与 id）。</summary>
    private static IEnumerable<IContactRule> SpecialRules()
    {
        yield return new StallSameLineRule();       // 10
        yield return new RecordContactRule();       // 20
        yield return new FrozenKnockbackRule();     // 40
        yield return new CollisionDamageRule();     // 70
    }

    /// <summary>碰撞技能登记处（顺序只是声明顺序，真正顺序看 Priority 与 id）。</summary>
    private static IEnumerable<IContactRule> SkillRules()
    {
        yield return new SelfBurnRule();                 // 30
        yield return new SameTeamMutualBurnRule();       // 50（同队到此结束）
        yield return new ExtendFreezeRule();             // 80
        yield return new BuiltInCollisionSkillRule();    // 90
        yield return new GenericCollisionTriggerRule();  // 100
    }

    /// <summary>P10 特殊规则：同线反复弹的防僵持轻推（必须在记录之前）。</summary>
    private sealed class StallSameLineRule : IContactSpecialRule
    {
        public int Priority => 10;

        public string Id => "stall_same_line";

        public bool Execute(BattleWorld world, BallState a, BallState b, ContactContext context)
        {
            world.UpdateSameLineStall(a, b, context.AVx0, context.AVy0, context.BVx0, context.BVy0);
            return true;
        }
    }

    /// <summary>
    /// P20 特殊规则：发出“刚撞上”事件。核心不拼记录文字，
    /// 由订阅了事件总线的渲染层（Game/BattleLogRenderer）负责写成作战记录。
    /// </summary>
    private sealed class RecordContactRule : IContactSpecialRule
    {
        public int Priority => 20;

        public string Id => "record_contact";

        public bool Execute(BattleWorld world, BallState a, BallState b, ContactContext context)
        {
            bool sameTeam = a.Team is not null && a.Team == b.Team;
            BattleEventBus.Emit(BattleEvent.ContactStarted(a, b, sameTeam));
            return true;
        }
    }

    /// <summary>P30 碰撞技能：火方块撞到任何方块时，自己也跟着烧起来（自烧，撞墙不算）。</summary>
    private sealed class SelfBurnRule : IContactSkillRule
    {
        public int Priority => 30;

        public string Id => "self_burn";

        public bool Execute(BattleWorld world, BallState a, BallState b, ContactContext context)
        {
            ApplySelfBurn(world, a);
            ApplySelfBurn(world, b);
            return true;
        }

        private static void ApplySelfBurn(BattleWorld world, BallState ball)
        {
            SkillRule? burnSkill = SkillParams.GetSkill(world.Rules, ball, "apply_burn");
            if (burnSkill is null || StatusSystem.FrozenBlocksSkill(world.Rules, ball, "apply_burn"))
            {
                return;
            }

            StatusSystem.ApplyBurn(
                world,
                ball,
                SkillParams.EffectNumber(burnSkill, "烧伤", "自己等级", 0.0),
                SkillParams.EffectNumber(burnSkill, "烧伤", "自己层数", 2.0));
        }
    }

    /// <summary>P40 特殊规则：冰冻被撞的反弹/被撞飞（同队、不同队都生效）。</summary>
    private sealed class FrozenKnockbackRule : IContactSpecialRule
    {
        public int Priority => 40;

        public string Id => "frozen_knockback";

        public bool Execute(BattleWorld world, BallState a, BallState b, ContactContext context)
        {
            if (a.Frozen && !b.Frozen)
            {
                double aOldVx = a.Vx;
                double aOldVy = a.Vy;
                double bOldVx = b.Vx;
                double bOldVy = b.Vy;
                b.Vx = -context.BVx0;
                b.Vy = -context.BVy0;
                a.Vx = context.BVx0 * world.Rules.FrozenKnockRatio;
                a.Vy = context.BVy0 * world.Rules.FrozenKnockRatio;
                RecordKnockForce(a, aOldVx, aOldVy);
                RecordKnockForce(b, bOldVx, bOldVy);
            }
            else if (b.Frozen && !a.Frozen)
            {
                double aOldVx = a.Vx;
                double aOldVy = a.Vy;
                double bOldVx = b.Vx;
                double bOldVy = b.Vy;
                a.Vx = -context.AVx0;
                a.Vy = -context.AVy0;
                b.Vx = context.AVx0 * world.Rules.FrozenKnockRatio;
                b.Vy = context.AVy0 * world.Rules.FrozenKnockRatio;
                RecordKnockForce(a, aOldVx, aOldVy);
                RecordKnockForce(b, bOldVx, bOldVy);
            }

            return true;
        }

        /// <summary>
        /// 把冰冻撞飞造成的速度变化记成一笔力（口径同碰撞 / 撞墙 / 偏转：Δv × 质量 ÷ 200）。
        /// 冰冻撞飞是直接覆盖速度，这里补记力，避免力读数与实际运动变化对不上。
        /// </summary>
        private static void RecordKnockForce(BallState ball, double oldVx, double oldVy)
        {
            ball.LastForceX += (ball.Vx - oldVx) * ball.Mass / ContactSystem.ForceScale;
            ball.LastForceY += (ball.Vy - oldVy) * ball.Mass / ContactSystem.ForceScale;
        }
    }

    /// <summary>
    /// P50 碰撞技能：同队火方块互相撞——不掉血，但双方互相叠烧伤；然后终止本对结算
    /// （返回 false，等价于旧版同队分支的 return）。
    /// </summary>
    private sealed class SameTeamMutualBurnRule : IContactSkillRule
    {
        public int Priority => 50;

        public string Id => "same_team_mutual_burn";

        public bool Execute(BattleWorld world, BallState a, BallState b, ContactContext context)
        {
            bool sameTeam = a.Team is not null && a.Team == b.Team;
            if (!sameTeam)
            {
                return true;
            }

            SkillRule? burnA = SkillParams.GetSkill(world.Rules, a, "apply_burn");
            SkillRule? burnB = SkillParams.GetSkill(world.Rules, b, "apply_burn");
            if (burnA is not null && burnB is not null)
            {
                if (!StatusSystem.FrozenBlocksSkill(world.Rules, a, "apply_burn"))
                {
                    StatusSystem.ApplyBurn(
                        world,
                        b,
                        SkillParams.EffectNumber(burnA, "烧伤", "目标等级", 2.0),
                        SkillParams.EffectNumber(burnA, "烧伤", "目标层数", 2.0));
                }

                if (!StatusSystem.FrozenBlocksSkill(world.Rules, b, "apply_burn"))
                {
                    StatusSystem.ApplyBurn(
                        world,
                        a,
                        SkillParams.EffectNumber(burnB, "烧伤", "目标等级", 2.0),
                        SkillParams.EffectNumber(burnB, "烧伤", "目标层数", 2.0));
                }
            }

            return false;
        }
    }

    /// <summary>P70 特殊规则：双方各结算一次碰撞伤害（先 a 后 b，顺序决定同归于尽的结果）。</summary>
    private sealed class CollisionDamageRule : IContactSpecialRule
    {
        public int Priority => 70;

        public string Id => "collision_damage";

        public bool Execute(BattleWorld world, BallState a, BallState b, ContactContext context)
        {
            context.AResult = world.ApplyCollisionDamage(
                target: a,
                attacker: b,
                attackerVx0: context.BVx0,
                attackerVy0: context.BVy0);
            context.BResult = world.ApplyCollisionDamage(
                target: b,
                attacker: a,
                attackerVx0: context.AVx0,
                attackerVy0: context.AVy0);
            return true;
        }
    }

    /// <summary>P80 碰撞技能：延长冰冻（对方闪避了这一撞就不延长）。</summary>
    private sealed class ExtendFreezeRule : IContactSkillRule
    {
        public int Priority => 80;

        public string Id => "extend_freeze";

        public bool Execute(BattleWorld world, BallState a, BallState b, ContactContext context)
        {
            SkillRule? extendA = SkillParams.GetSkill(world.Rules, a, "extend_freeze");
            SkillRule? extendB = SkillParams.GetSkill(world.Rules, b, "extend_freeze");
            DamageResult? aResult = context.AResult;
            DamageResult? bResult = context.BResult;

            if (extendA is not null &&
                StatusSystem.HasStatus(b, "frozen") &&
                bResult is not null && !bResult.Dodged &&
                !StatusSystem.FrozenBlocksSkill(world.Rules, a, "extend_freeze"))
            {
                StatusInstance? bFrozen = StatusSystem.GetStatus(b, "frozen");
                if (bFrozen is not null)
                {
                    bFrozen.TimeLeft += SkillParams.EffectNumber(extendA, "延长冰冻", "延长秒数", 0.5);
                    bFrozen.SetParam("freeze_hit_count", bFrozen.GetParam("freeze_hit_count") + 1.0);
                }
            }
            else if (extendB is not null &&
                     StatusSystem.HasStatus(a, "frozen") &&
                     aResult is not null && !aResult.Dodged &&
                     !StatusSystem.FrozenBlocksSkill(world.Rules, b, "extend_freeze"))
            {
                StatusInstance? aFrozen = StatusSystem.GetStatus(a, "frozen");
                if (aFrozen is not null)
                {
                    aFrozen.TimeLeft += SkillParams.EffectNumber(extendB, "延长冰冻", "延长秒数", 0.5);
                    aFrozen.SetParam("freeze_hit_count", aFrozen.GetParam("freeze_hit_count") + 1.0);
                }
            }

            return true;
        }
    }

    /// <summary>P90 碰撞技能：内置碰撞技能（apply_freeze / apply_burn / plant_fire），闪避方不挨技能。</summary>
    private sealed class BuiltInCollisionSkillRule : IContactSkillRule
    {
        public int Priority => 90;

        public string Id => "builtin_collision_skill";

        public bool Execute(BattleWorld world, BallState a, BallState b, ContactContext context)
        {
            bool aDodged = context.AResult?.Dodged ?? false;
            bool bDodged = context.BResult?.Dodged ?? false;

            if (SkillEngine.HasCollisionSkill(world, a) && !bDodged)
            {
                SkillEngine.ApplyCollisionSkill(world, target: b, caster: a);
            }

            if (SkillEngine.HasCollisionSkill(world, b) && !aDodged)
            {
                SkillEngine.ApplyCollisionSkill(world, target: a, caster: b);
            }

            return true;
        }
    }

    /// <summary>P100 碰撞技能：通用技能的“碰撞”触发条件，闪避方不挨对方技能。</summary>
    private sealed class GenericCollisionTriggerRule : IContactSkillRule
    {
        public int Priority => 100;

        public string Id => "generic_collision_trigger";

        public bool Execute(BattleWorld world, BallState a, BallState b, ContactContext context)
        {
            bool aDodged = context.AResult?.Dodged ?? false;
            bool bDodged = context.BResult?.Dodged ?? false;

            if (!bDodged)
            {
                SkillEngine.RunGenericTrigger(world, a, "碰撞", b);
            }

            if (!aDodged)
            {
                SkillEngine.RunGenericTrigger(world, b, "碰撞", a);
            }

            return true;
        }
    }
}
