using System;
using System.Collections.Generic;

namespace BallGame.Core;

/// <summary>一次效果结算的额外上下文（目前只有“种火”需要接触点坐标）。</summary>
public sealed class EffectContext
{
    public double? X { get; init; }

    public double? Y { get; init; }
}

/// <summary>
/// 通用技能引擎：执行“技能配置.txt / 技能图鉴”里由 触发条件 + 效果 组合出来的技能。
/// 内置技能（apply_freeze / apply_burn / plant_fire / extend_freeze / flame_upgrade 等）
/// 有专门的实现，不走这里；这里只跑通用技能（例如自定义的“回血”）。
///
/// 对应 Python 版 主程序.py:5269-5458 的 run_generic_trigger / run_generic_effect /
/// update_generic_wait，以及 apply_single_collision_skill / apply_collision_skill。
/// </summary>
public static class SkillEngine
{
    /// <summary>这个方块身上所有“通用技能”的定义（排除内置技能）。</summary>
    public static IEnumerable<SkillRule> GenericSkills(BattleWorld world, BallState ball)
    {
        foreach (string skillId in ball.SkillIds)
        {
            if (world.Rules.BuiltinSkillIds.Contains(skillId))
            {
                continue;
            }

            if (world.Rules.Skills.TryGetValue(skillId, out SkillRule? skill))
            {
                yield return skill;
            }
        }
    }

    // ------------------------------------------------------------------
    // 触发条件
    // ------------------------------------------------------------------

    /// <summary>
    /// 触发条件的“目标”筛选：非队友 / 队友 / 已冰冻；没写目标就一律通过。
    /// 对应 Python 的 _generic_trigger_matches。
    /// </summary>
    public static bool TriggerMatches(TriggerRule trigger, BallState ball, BallState? target)
    {
        if (trigger.Parameters.Count == 0 || target is null)
        {
            return true;
        }

        string? choice = SkillParams.Text(trigger.Parameters, "目标");
        if (choice is null)
        {
            return true;
        }

        switch (choice)
        {
            case "非队友":
                return !(ball.Team is not null && ball.Team == target.Team);
            case "队友":
                return ball.Team is not null && ball.Team == target.Team;
            case "已冰冻":
                return StatusSystem.HasStatus(target, "frozen");
            default:
                return true;
        }
    }

    /// <summary>
    /// 执行一个“触发条件”：翻遍方块身上的通用技能，类型匹配且条件满足的，
    /// 就把这个技能的所有效果执行一遍。对应 Python 的 run_generic_trigger。
    /// </summary>
    public static void RunGenericTrigger(
        BattleWorld world,
        BallState ball,
        string triggerType,
        BallState? target = null,
        EffectContext? context = null)
    {
        if (!ball.IsAlive)
        {
            return;
        }

        BattleRules rules = world.Rules;
        foreach (SkillRule skill in GenericSkills(world, ball))
        {
            foreach (TriggerRule trigger in skill.Triggers)
            {
                if (trigger.Type != triggerType)
                {
                    continue;
                }

                if (!TriggerMatches(trigger, ball, target))
                {
                    continue;
                }

                // “被动施展技能”也遵守冰冻规则：碰撞 / 撞墙 / 被攻击 / 失去生命 / 生命减少
                if ((triggerType is "碰撞" or "撞墙" or "被攻击" or "失去生命" or "生命减少") &&
                    StatusSystem.FrozenBlocksSkill(rules, ball, skill.Id))
                {
                    continue;
                }

                foreach (EffectRule effect in skill.Effects)
                {
                    RunGenericEffect(world, ball, skill.Id, effect, target, context);
                }
            }
        }
    }

    /// <summary>
    /// 执行通用技能的一个效果。支持：回复 / 伤害 / 冰冻 / 烧伤 / 种火 / 施加状态 / 施加力。
    /// 数字参数与「目标」参数都可以是技能配置.txt 的参数别名，由 SkillValueResolver 求值。
    /// 对应 Python 的 run_generic_effect。
    /// </summary>
    public static void RunGenericEffect(
        BattleWorld world,
        BallState ball,
        string skillId,
        EffectRule effect,
        BallState? target,
        EffectContext? context)
    {
        switch (effect.Type)
        {
            case "回复":
            {
                BallState? targetBall = ChoiceTarget(world, ball, effect, target, "自己");
                if (targetBall is null || !targetBall.IsAlive || targetBall.Hp <= 0.0)
                {
                    return;
                }

                double amount = Math.Max(0.0, SkillValueResolver.ResolveNumber(
                    world, ball, targetBall, effect.Parameters, "回复量", 5.0));
                if (amount <= 0.0)
                {
                    return;
                }

                targetBall.Hp = Math.Min(targetBall.MaxHp, targetBall.Hp + amount);
                return;
            }

            case "伤害":
            {
                BallState? targetBall = ChoiceTarget(world, ball, effect, target, "目标");
                if (targetBall is null || !targetBall.IsAlive)
                {
                    return;
                }

                double amount = Math.Max(0.0, SkillValueResolver.ResolveNumber(
                    world, ball, targetBall, effect.Parameters, "伤害", 5.0));
                DamageSystem.ApplyDamageToBall(
                    world,
                    targetBall,
                    amount,
                    new DamageContext
                    {
                        Type = ParseDamageType(SkillParams.Text(effect.Parameters, "伤害类型")),
                        Kind = ParseDamageKind(SkillParams.Text(effect.Parameters, "伤害区分")),
                        Source = ParseDamageSource(SkillParams.Text(effect.Parameters, "伤害来源")),
                        Subtype = DamageSubtype.None,
                        Attacker = ball,
                    });
                return;
            }

            case "冰冻":
            {
                BallState? targetBall = ChoiceTarget(world, ball, effect, target, "目标");
                if (targetBall is null || !targetBall.IsAlive)
                {
                    return;
                }

                StatusSystem.ApplyIceStatus(
                    world,
                    targetBall,
                    ball,
                    SkillValueResolver.ResolveNumber(world, ball, targetBall, effect.Parameters, "减速秒数", 5.0),
                    SkillValueResolver.ResolveNumber(world, ball, targetBall, effect.Parameters, "冰冻秒数", 3.0));
                return;
            }

            case "烧伤":
            {
                BallState? targetBall = ChoiceTarget(world, ball, effect, target, "目标");
                if (targetBall is null || !targetBall.IsAlive)
                {
                    return;
                }

                StatusSystem.ApplyBurn(
                    world,
                    targetBall,
                    SkillValueResolver.ResolveNumber(world, ball, targetBall, effect.Parameters, "目标等级", 2.0),
                    SkillValueResolver.ResolveNumber(world, ball, targetBall, effect.Parameters, "目标层数", 2.0));
                return;
            }

            case "种火":
            {
                // 地面火焰区的结算在 BattleWorld.Step 里（FireZoneSystem）。
                if (context?.X is double contextX && context.Y is double contextY)
                {
                    SpawnFireZone(world, ball, contextX, contextY);
                    return;
                }

                if (target is not null && target.IsAlive)
                {
                    SpawnFireZone(
                        world,
                        ball,
                        (ball.CenterX + target.CenterX) / 2.0,
                        (ball.CenterY + target.CenterY) / 2.0);
                    return;
                }

                SpawnFireZone(world, ball, ball.CenterX, ball.CenterY);
                return;
            }

            case "施加状态":
            {
                string? statusId = SkillParams.Text(effect.Parameters, "状态");
                if (statusId is null || !world.Rules.StatusPolarities.ContainsKey(statusId))
                {
                    return;
                }

                BallState? declared = SkillValueResolver.ResolveEffectTarget(
                    world, ball, target, effect.Parameters, "目标");
                BallState? targetBall = declared is not null && declared.IsAlive ? declared : ball;
                StatusSystem.SetStatus(
                    world.Rules,
                    targetBall,
                    statusId,
                    SkillValueResolver.ResolveNumber(world, ball, targetBall, effect.Parameters, "秒数", 3.0));
                return;
            }

            case "施加力":
            {
                // 对目标沿某个方向施加一个力：力 / 方向都可以是参数别名（变量），
                // 力 → 冲量 → 速度变化，真实改变运动状态（不是只写日志）。
                BallState? targetBall = ChoiceTarget(world, ball, effect, target, "目标");
                if (targetBall is null || !targetBall.IsAlive)
                {
                    return;
                }

                double force = SkillValueResolver.ResolveNumber(
                    world, ball, targetBall, effect.Parameters, "力", 100.0);
                double angle = SkillValueResolver.ResolveAngleDegrees(
                    world, ball, targetBall, effect.Parameters, "方向", 0.0);
                if (double.IsNaN(force) || double.IsNaN(angle))
                {
                    return;
                }

                double radians = angle * Math.PI / 180.0;
                double deltaV = force * ContactSystem.ForceScale / Math.Max(targetBall.Mass, 1e-9);
                targetBall.Vx += deltaV * Math.Cos(radians);
                targetBall.Vy += deltaV * Math.Sin(radians);
                // 力同时记一笔，和碰撞 / 撞墙 / 偏转的力口径一致（标定量）。
                targetBall.LastForceX += force * Math.Cos(radians);
                targetBall.LastForceY += force * Math.Sin(radians);
                return;
            }
        }
    }

    /// <summary>
    /// 效果的目标选择：没写目标 → 施术者自己；写“目标” → 传入的 target；
    /// 写参数别名 / 复合参数 target_selector → 按规则选一个方块；选不到回退施术者自己。
    /// 对应 Python 的 _generic_choice_target。
    /// </summary>
    private static BallState? ChoiceTarget(
        BattleWorld world,
        BallState ball,
        EffectRule effect,
        BallState? target,
        string defaultChoice)
    {
        return SkillValueResolver.ResolveEffectTarget(
            world, ball, target, effect.Parameters, defaultChoice);
    }

    // ------------------------------------------------------------------
    // “等待”触发条件
    // ------------------------------------------------------------------

    /// <summary>
    /// 每个物理步推进“等待”计时；到点的技能把它的所有效果执行一次，然后计时减去间隔。
    /// 对应 Python 的 update_generic_wait。
    /// </summary>
    public static void UpdateGenericWait(BattleWorld world, BallState ball, double dt)
    {
        if (!ball.IsAlive)
        {
            return;
        }

        BattleRules rules = world.Rules;
        foreach (SkillRule skill in GenericSkills(world, ball))
        {
            for (int index = 0; index < skill.Triggers.Count; index++)
            {
                TriggerRule trigger = skill.Triggers[index];
                if (trigger.Type != "等待")
                {
                    continue;
                }

                double interval = SkillParams.Number(trigger.Parameters, "时间", 3.0);
                if (interval <= 0.0)
                {
                    continue;
                }

                string key = skill.Id + "#" + index;
                double timer = (ball.SkillTimers.TryGetValue(key, out double stored) ? stored : 0.0) + dt;
                if (timer >= interval)
                {
                    timer -= interval;
                    foreach (EffectRule effect in skill.Effects)
                    {
                        RunGenericEffect(world, ball, skill.Id, effect, null, null);
                    }
                }

                ball.SkillTimers[key] = timer;
            }
        }
    }

    // ------------------------------------------------------------------
    // 碰撞技能（内置的 apply_freeze / apply_burn / plant_fire 三件套）
    // ------------------------------------------------------------------

    /// <summary>这个方块有没有“撞到别人时施展”的内置技能。</summary>
    public static bool HasCollisionSkill(BattleWorld world, BallState ball)
        => HasBuiltinSkill(world, ball, "apply_freeze") ||
           HasBuiltinSkill(world, ball, "apply_burn") ||
           HasBuiltinSkill(world, ball, "plant_fire");

    private static bool HasBuiltinSkill(BattleWorld world, BallState ball, string skillId)
        => SkillParams.GetSkill(world.Rules, ball, skillId) is not null;

    /// <summary>
    /// 施术者撞到目标后，按施术者拥有的碰撞技能逐个施展。
    /// 冰住时按每个技能自己的 polarity 判断：bad 照常、good/delay 跳过（delay 记账，解冻补做）。
    /// 对应 Python 的 apply_collision_skill。
    /// </summary>
    public static void ApplyCollisionSkill(BattleWorld world, BallState target, BallState caster)
    {
        foreach (string skillId in new[] { "apply_freeze", "apply_burn", "plant_fire" })
        {
            if (!HasBuiltinSkill(world, caster, skillId))
            {
                continue;
            }

            if (StatusSystem.FrozenBlocksSkill(world.Rules, caster, skillId))
            {
                if (world.Rules.SkillPolarity(skillId) == "delay" && !ReferenceEquals(target, caster))
                {
                    bool already = false;
                    foreach (PendingSkill entry in caster.PendingSkills)
                    {
                        if (entry.SkillId == skillId && ReferenceEquals(entry.Target, target))
                        {
                            already = true;
                            break;
                        }
                    }

                    if (!already)
                    {
                        caster.PendingSkills.Add(new PendingSkill { SkillId = skillId, Target = target });
                    }
                }

                continue;
            }

            ApplySingleCollisionSkill(world, skillId, target, caster);
        }
    }

    /// <summary>执行一个碰撞技能的具体效果（不判断技能是否存在、也不判断冰冻）。</summary>
    public static void ApplySingleCollisionSkill(
        BattleWorld world,
        string skillId,
        BallState target,
        BallState caster)
    {
        switch (skillId)
        {
            case "apply_freeze":
                StatusSystem.ApplyIceStatus(world, target, caster);
                return;

            case "apply_burn":
            {
                SkillRule? burnSkill = SkillParams.GetSkill(world.Rules, caster, "apply_burn");
                if (burnSkill is null)
                {
                    return;
                }

                StatusSystem.ApplyBurn(
                    world,
                    target,
                    SkillParams.EffectNumber(burnSkill, "烧伤", "目标等级", 2.0),
                    SkillParams.EffectNumber(burnSkill, "烧伤", "目标层数", 2.0));
                return;
            }

            case "plant_fire":
            {
                SpawnFireZone(
                    world,
                    caster,
                    (caster.CenterX + target.CenterX) / 2.0,
                    (caster.CenterY + target.CenterY) / 2.0);
                return;
            }
        }
    }

    /// <summary>
    /// 请求种下一片火焰区：BattleWorld 上如果绑定了自定义回调就交给回调（测试可以接管），
    /// 否则直接用默认的火焰区系统。
    /// </summary>
    private static void SpawnFireZone(BattleWorld world, BallState creator, double x, double y)
    {
        if (world.FireZoneSpawner is not null)
        {
            world.FireZoneSpawner(creator, x, y, false);
            return;
        }

        FireZoneSystem.Spawn(world, creator, x, y, fromWall: false);
    }

    // ------------------------------------------------------------------
    // 伤害类型 / 区分 / 来源的文字解析
    // ------------------------------------------------------------------

    public static DamageType ParseDamageType(string? text)
    {
        return text switch
        {
            "火焰" or "火焰伤害" or "fire" => DamageType.Fire,
            "冰冻" or "冰冻伤害" or "ice" or "freeze" => DamageType.Ice,
            "雷电" or "雷电伤害" or "lightning" or "electric" => DamageType.Lightning,
            _ => DamageType.Normal,
        };
    }

    public static DamageKind ParseDamageKind(string? text)
    {
        return text switch
        {
            "失去生命" or "lose_life" or "life_loss" => DamageKind.LoseLife,
            "生命减少" or "life_reduce" or "reduce_life" or "life_reduced" => DamageKind.ReduceLife,
            _ => DamageKind.Attack,
        };
    }

    public static DamageSource ParseDamageSource(string? text)
    {
        return text switch
        {
            "其他伤害" or "other" => DamageSource.Other,
            _ => DamageSource.Block,
        };
    }
}
