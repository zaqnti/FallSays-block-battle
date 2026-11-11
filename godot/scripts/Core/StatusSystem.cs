using System;
using System.Collections.Generic;

namespace BallGame.Core;

/// <summary>
/// 状态系统（对应 Python 版 主程序.py 里的状态函数与 step_physics 的状态计时段）：
///   · set_status / get_status / remove_status / has_status 的 C# 版本；
///   · 冰冻（frozen）、冰-减速（ice_slow）、烧伤（burn）的施加与计时；
///   · 解冻伤害、碎冰次数公式、烈焰升级、pending 账本补做。
///
/// polarity（正负面）约定与 Python 版一致：
///   bad   = 负面：冻住时照常生效（冰冻、冰-减速、烧伤）；
///   good  = 正面：冻住时暂停，解冻后接着走（充能加成）；
///   delay = 延迟：冻住时不做但记账，解冻那一刻补做一次。
/// </summary>
public static class StatusSystem
{
    public static bool HasStatus(BallState ball, string statusId) => ball.Statuses.ContainsKey(statusId);

    public static StatusInstance? GetStatus(BallState ball, string statusId)
        => ball.Statuses.TryGetValue(statusId, out StatusInstance? status) ? status : null;

    /// <summary>施加 / 刷新一个状态。同名状态会被覆盖（对应 Python 的 set_status）。</summary>
    public static StatusInstance SetStatus(
        BattleRules rules,
        BallState ball,
        string statusId,
        double seconds,
        IReadOnlyDictionary<string, double>? parameters = null)
    {
        var instance = new StatusInstance
        {
            Id = statusId,
            Name = rules.StatusDisplayNames.TryGetValue(statusId, out string? name) ? name : statusId,
            TimeLeft = seconds,
        };

        if (parameters is not null)
        {
            foreach (KeyValuePair<string, double> pair in parameters)
            {
                instance.Params[pair.Key] = pair.Value;
            }
        }

        ball.Statuses[statusId] = instance;
        SyncLegacyFlags(ball);
        return instance;
    }

    public static void RemoveStatus(BallState ball, string statusId)
    {
        ball.Statuses.Remove(statusId);
        SyncLegacyFlags(ball);
    }

    /// <summary>把状态表同步到 P2-1/P2-2 的布尔标记（伤害公式和速度回归读这些标记）。</summary>
    private static void SyncLegacyFlags(BallState ball)
    {
        ball.Frozen = ball.Statuses.ContainsKey("frozen");
        ball.IceSlowed = ball.Statuses.ContainsKey("ice_slow");
        ball.ChargeBoosted = ball.Statuses.ContainsKey("charge_boost");
    }

    /// <summary>这个状态的正负面（bad / good / delay）。</summary>
    public static string Polarity(BattleRules rules, string statusId) => rules.StatusPolarity(statusId);

    /// <summary>
    /// 冰住时这个状态要不要暂停：有 frozen 且该状态不是 bad。
    /// 对应 Python 的 frozen_blocks_effect。
    /// </summary>
    public static bool FrozenBlocksEffect(BattleRules rules, BallState ball, string statusId)
        => HasStatus(ball, "frozen") && Polarity(rules, statusId) != "bad";

    /// <summary>
    /// 冰住时这个技能还能不能施展：有 frozen 且技能带 polarity 且不是 bad。
    /// 对应 Python 的 frozen_blocks_skill。
    /// </summary>
    public static bool FrozenBlocksSkill(BattleRules rules, BallState ball, string skillId)
        => HasStatus(ball, "frozen") && ball.HasSkill(skillId) && rules.SkillPolarity(skillId) != "bad";

    /// <summary>冻住期间“延迟到解冻再补做”的状态（polarity = delay）。</summary>
    public static bool StatusIsDelayed(BattleRules rules, BallState ball, string statusId)
        => HasStatus(ball, "frozen") && Polarity(rules, statusId) == "delay";

    /// <summary>把要补做的效果记进账本（同一个 id 只记一次）。</summary>
    public static void QueuePendingEffect(BallState ball, string effectId)
    {
        if (!ball.PendingEffects.Contains(effectId))
        {
            ball.PendingEffects.Add(effectId);
        }
    }

    // ------------------------------------------------------------------
    // 每物理步的状态计时（对应 step_physics 开头逐方块的状态处理）
    // ------------------------------------------------------------------

    /// <summary>
    /// 每个物理步按 Python 版顺序处理状态：冰冻 → 冰-减速 → 充能加成 → 烧伤。
    /// 注意：本方法只处理“计时与到点效果”，位置移动 / 速度回归在 BattleWorld 里。
    /// </summary>
    public static void Tick(BattleWorld world, BallState ball, double dt)
    {
        if (!ball.IsAlive)
        {
            return;
        }

        BattleRules rules = world.Rules;

        StatusInstance? frozen = GetStatus(ball, "frozen");
        if (frozen is not null)
        {
            TickFrozen(world, ball, frozen, dt);
        }
        else
        {
            TickIceSlow(world, ball, dt);
        }

        TickChargeBoost(world, ball, dt);
        TickBurn(world, ball, dt);
    }

    /// <summary>冰冻计时：到点 / 碎冰 → 解冻伤害 + 恢复速度 + 补做账本；否则速度按衰减率减弱。</summary>
    private static void TickFrozen(BattleWorld world, BallState ball, StatusInstance frozen, double dt)
    {
        BattleRules rules = world.Rules;
        FrozenRule frozenRule = rules.Frozen;

        if (!FrozenBlocksEffect(rules, ball, "frozen"))
        {
            frozen.TimeLeft -= dt;
        }

        frozen.SetParam("frozen_elapsed", frozen.GetParam("frozen_elapsed") + dt);
        double elapsed = frozen.GetParam("frozen_elapsed");
        int hitCount = (int)Math.Round(frozen.GetParam("freeze_hit_count"));

        bool longFrozen = elapsed >= frozenRule.ThawDamageUncapSeconds;
        int? breakHitCount = ThawBreakHitCount(frozenRule);
        bool shatter = longFrozen && breakHitCount.HasValue && hitCount >= breakHitCount.Value;

        if (frozen.TimeLeft > 0.0 && !shatter)
        {
            // 还没解冻：被撞飞的速度随时间衰减（每半秒减 freeze_knock_decay）。
            double decay = frozen.GetParam("knock_decay_rate") * dt;
            double currentSpeed = ball.Speed;
            if (currentSpeed <= decay)
            {
                ball.Vx = 0.0;
                ball.Vy = 0.0;
            }
            else if (decay > 0.0)
            {
                double scale = (currentSpeed - decay) / currentSpeed;
                ball.Vx *= scale;
                ball.Vy *= scale;
            }

            return;
        }

        // 解冻：移除状态 → 恢复速度 → 解冻伤害 → 补做账本。
        RemoveStatus(ball, "frozen");
        BattleRecorder.Event($"{ball.Name} 解冻");

        double originalSpeed = frozen.GetParam("orig_speed");
        double speedNow = ball.Speed;
        if (speedNow > 0.0 && originalSpeed > 0.0)
        {
            double scale = originalSpeed / speedNow;
            ball.Vx *= scale;
            ball.Vy *= scale;
        }
        else if (speedNow <= 0.0 && originalSpeed > 0.0)
        {
            double angle = world.Random.NextDouble() * Math.PI * 2.0;
            ball.Vx = originalSpeed * Math.Cos(angle);
            ball.Vy = originalSpeed * Math.Sin(angle);
        }

        double thawDamage = frozen.GetParam("thaw_damage");
        double extraRatio = ThawHitDamageRatio(frozenRule, elapsed, hitCount);
        double totalDamage = thawDamage + extraRatio * ball.MaxHp;
        DamageSystem.ApplyDamageToBall(
            world,
            ball,
            totalDamage,
            new DamageContext
            {
                Type = DamageType.Normal,
                Kind = DamageKind.Attack,
                Source = DamageSource.Other,
                Subtype = DamageSubtype.None,
            });

        bool pendingChargeHeal = FlushPendingEffects(world, ball);
        if (pendingChargeHeal && ball.Hp < ball.MaxHp && ball.IsNegative)
        {
            // 负极冻住期间收到的“充满回血”，解冻那一刻补做一次。
            ball.Hp = Math.Min(ball.MaxHp, ball.Hp + world.Rules.Pole.NegativeFullHeal);
        }

        while (ball.PendingFullCount > 0)
        {
            // 正极冻住期间记下的“充满效果”，解冻后补做：给整条电集团的正极回血。
            ball.PendingFullCount -= 1;
            ChargeSystem.HealPositiveGroup(world, ball);
        }

        if (ball.PendingSkills.Count > 0)
        {
            var pending = new List<PendingSkill>(ball.PendingSkills);
            ball.PendingSkills.Clear();
            foreach (PendingSkill entry in pending)
            {
                if (!ball.IsAlive)
                {
                    break;
                }

                if (!entry.Target.IsAlive || !world.Balls.Contains(entry.Target))
                {
                    continue;
                }

                SkillEngine.ApplySingleCollisionSkill(world, entry.SkillId, entry.Target, ball);
            }
        }
    }

    /// <summary>冰-减速计时：到点移除状态，并把速度大小恢复到减速前（方向不变）。</summary>
    private static void TickIceSlow(BattleWorld world, BallState ball, double dt)
    {
        StatusInstance? iceSlow = GetStatus(ball, "ice_slow");
        if (iceSlow is null)
        {
            return;
        }

        if (!FrozenBlocksEffect(world.Rules, ball, "ice_slow"))
        {
            iceSlow.TimeLeft -= dt;
        }

        if (iceSlow.TimeLeft > 0.0)
        {
            return;
        }

        RemoveStatus(ball, "ice_slow");
        BattleRecorder.Event($"{ball.Name} 冰-减速结束");
        double originalSpeed = iceSlow.GetParam("orig_speed");
        double speedNow = ball.Speed;
        if (originalSpeed > 0.0 && speedNow > 0.0)
        {
            double scale = originalSpeed / speedNow;
            ball.Vx *= scale;
            ball.Vy *= scale;
        }
    }

    /// <summary>充能加成计时：冻住期间暂停（good），解冻后继续走表。</summary>
    private static void TickChargeBoost(BattleWorld world, BallState ball, double dt)
    {
        StatusInstance? boost = GetStatus(ball, "charge_boost");
        if (boost is null)
        {
            return;
        }

        if (FrozenBlocksEffect(world.Rules, ball, "charge_boost"))
        {
            return;
        }

        boost.TimeLeft -= dt;
        if (boost.TimeLeft <= 0.0)
        {
            RemoveStatus(ball, "charge_boost");
            BattleRecorder.Event($"{ball.Name} 充能加成结束");
        }
    }

    /// <summary>烧伤计时：到点结算一次烧伤伤害；冻住时按 polarity 决定暂停 / 记账。</summary>
    private static void TickBurn(BattleWorld world, BallState ball, double dt)
    {
        BattleRules rules = world.Rules;
        StatusInstance? burn = GetStatus(ball, "burn");
        if (burn is null)
        {
            return;
        }

        double interval = rules.Burn.TickInterval;
        if (ball.HasEffect("immune_burn"))
        {
            interval += rules.GetEffectNumber("immune_burn", "burn_tick_extra", 0.0);
        }

        double timer = burn.GetParam("tick_timer", interval) - dt;
        if (FrozenBlocksEffect(rules, ball, "burn"))
        {
            if (StatusIsDelayed(rules, ball, "burn") && timer <= 0.0)
            {
                QueuePendingEffect(ball, "burn_tick");
                timer = interval;
            }
        }
        else if (timer <= 0.0)
        {
            timer = interval;
            ApplyBurnTick(world, ball);
        }

        burn.SetParam("tick_timer", timer);
    }

    // ------------------------------------------------------------------
    // 施加冰冻 / 冰-减速 / 烧伤
    // ------------------------------------------------------------------

    /// <summary>进入冰冻状态：速度清零，并记下解冻所需信息（对应 Python 的 do_freeze）。</summary>
    public static void DoFreeze(BattleWorld world, BallState ball, double seconds, double previousSpeed)
    {
        BattleRules rules = world.Rules;
        ball.Vx = 0.0;
        ball.Vy = 0.0;

        double thawDamage = rules.Frozen.ThawDamageBase + rules.Frozen.ThawDamageRatio * ball.MaxHp;
        double knockDecayRate = rules.Frozen.FreezeKnockDecay / 0.5;

        SetStatus(rules, ball, "frozen", seconds, new Dictionary<string, double>
        {
            ["orig_speed"] = previousSpeed,
            ["thaw_damage"] = thawDamage,
            ["knock_decay_rate"] = knockDecayRate,
            ["freeze_hit_count"] = 0.0,
            ["frozen_elapsed"] = 0.0,
            ["uncap_logged"] = 0.0,
        });
        BattleRecorder.Event($"{ball.Name} 被冰冻（{BattleRecorder.Number(seconds)} 秒）");
    }

    /// <summary>
    /// 冰冻撞击：目标没有冰-减速就施加冰-减速（速度 × (1-slow_ratio)）；
    /// 已有冰-减速则改成冰冻。免疫冰冻（immune_freeze）直接无效。
    /// 对应 Python 的 apply_ice_status。
    /// </summary>
    public static void ApplyIceStatus(
        BattleWorld world,
        BallState hitBall,
        BallState iceBlock,
        double? iceSlowSeconds = null,
        double? freezeSeconds = null)
    {
        BattleRules rules = world.Rules;

        if (hitBall.HasEffect("immune_freeze"))
        {
            return;
        }

        SkillRule? skill = SkillParams.GetSkill(rules, iceBlock, "apply_freeze");
        if (iceSlowSeconds is null || freezeSeconds is null)
        {
            if (skill is null)
            {
                return;
            }

            iceSlowSeconds = SkillParams.EffectNumber(skill, "冰冻", "减速秒数", 5.0);
            freezeSeconds = SkillParams.EffectNumber(skill, "冰冻", "冰冻秒数", 3.0);
        }

        if (HasStatus(hitBall, "frozen"))
        {
            return;
        }

        StatusInstance? existing = GetStatus(hitBall, "ice_slow");
        if (existing is not null)
        {
            double previousSpeed = existing.GetParam("orig_speed");
            RemoveStatus(hitBall, "ice_slow");
            DoFreeze(world, hitBall, freezeSeconds.Value, previousSpeed);
            BattleRecorder.Event($"{hitBall.Name} 的冰-减速升级为冰冻");
            return;
        }

        double slowRatio = rules.IceSlow.SlowRatio;
        double currentSpeed = hitBall.Speed;
        hitBall.Vx *= 1.0 - slowRatio;
        hitBall.Vy *= 1.0 - slowRatio;
        SetStatus(rules, hitBall, "ice_slow", iceSlowSeconds.Value, new Dictionary<string, double>
        {
            ["orig_speed"] = currentSpeed,
            ["attack_bonus"] = -rules.IceSlow.AttackReduceRatio,
        });
        BattleRecorder.Event($"{hitBall.Name} 被冰-减速（持续 {BattleRecorder.Number(iceSlowSeconds.Value)} 秒）");
    }

    /// <summary>
    /// 叠加烧伤等级 / 层数（对应 Python 的 apply_burn）。
    /// 已有烧伤时累加；没有时新建并设置第一次结算的倒计时。
    /// </summary>
    public static void ApplyBurn(BattleWorld world, BallState ball, double level, double stacks)
    {
        BattleRules rules = world.Rules;
        level = Math.Clamp(Math.Round(level), 0.0, rules.Burn.MaxLevel);
        stacks = Math.Clamp(Math.Round(stacks), 0.0, rules.Burn.MaxStacks);
        if (level <= 0.0 && stacks <= 0.0)
        {
            return;
        }

        StatusInstance? burn = GetStatus(ball, "burn");
        if (burn is not null)
        {
            if (level > 0.0)
            {
                burn.SetParam("level", Math.Min(burn.GetParam("level") + level, rules.Burn.MaxLevel));
            }
            else if (burn.GetParam("level") <= 0.0)
            {
                burn.SetParam("level", 1.0);
            }

            if (stacks > 0.0)
            {
                burn.SetParam("stacks", Math.Min(burn.GetParam("stacks") + stacks, rules.Burn.MaxStacks));
            }
        }
        else
        {
            if (level <= 0.0)
            {
                level = 1.0;
            }

            if (stacks <= 0.0)
            {
                stacks = 1.0;
            }

            double firstTick = rules.Burn.TickInterval;
            if (ball.HasEffect("immune_burn"))
            {
                firstTick += rules.GetEffectNumber("immune_burn", "burn_tick_extra", 0.0);
            }

            SetStatus(rules, ball, "burn", 1e9, new Dictionary<string, double>
            {
                ["level"] = level,
                ["stacks"] = stacks,
                ["tick_timer"] = firstTick,
            });
        }

        StatusInstance? burnNow = GetStatus(ball, "burn");
        if (burnNow is not null)
        {
            BattleRecorder.Event($"{ball.Name} 烧伤：等级 {BattleRecorder.Number(burnNow.GetParam("level"))}，层数 {BattleRecorder.Number(burnNow.GetParam("stacks"))}");
        }

        TryFlameUpgrade(world, ball);
    }

    /// <summary>
    /// 烧伤结算一次：按等级造成火焰伤害、层数 -1、层数烧完移除状态。
    /// 有 immune_burn 只掉层数、不掉血。对应 Python 的 apply_burn_tick。
    /// </summary>
    public static void ApplyBurnTick(BattleWorld world, BallState ball)
    {
        BattleRules rules = world.Rules;
        StatusInstance? burn = GetStatus(ball, "burn");
        if (burn is null)
        {
            return;
        }

        if (!ball.HasEffect("immune_burn"))
        {
            double damage = burn.GetParam("level") * rules.Burn.Coef;
            DamageSystem.ApplyDamageToBall(
                world,
                ball,
                damage,
                new DamageContext
                {
                    Type = DamageType.Fire,
                    Kind = DamageKind.Attack,
                    Source = DamageSource.Other,
                    Subtype = DamageSubtype.None,
                });
        }

        burn.SetParam("stacks", burn.GetParam("stacks") - 1.0);

        if (ball.BurnHealHp > 0.0)
        {
            if (HasStatus(ball, "frozen"))
            {
                ball.PendingHealHp += ball.BurnHealHp;
                BattleRecorder.Event($"{ball.Name} 烧伤回血 {BattleRecorder.Number(ball.BurnHealHp)} 被冻结暂存，解冻后补做");
            }
            else
            {
                ball.Hp = Math.Min(ball.MaxHp, ball.Hp + ball.BurnHealHp);
                BattleRecorder.Event($"{ball.Name} 因烧伤回复 {BattleRecorder.Number(ball.BurnHealHp)} 生命（现在 {BattleRecorder.Number(ball.Hp)}/{BattleRecorder.Number(ball.MaxHp)}）");
            }
        }

        if (burn.GetParam("stacks") <= 0.0)
        {
            RemoveStatus(ball, "burn");
            BattleRecorder.Event($"{ball.Name} 的烧伤熄灭");
        }
    }

    /// <summary>
    /// 烈焰升级：烧伤等级与层数同时达标时消耗全部烧伤并强化自身。
    /// 冰住时把这次升级记进账本，解冻后再补做。对应 Python 的 try_flame_upgrade。
    /// </summary>
    public static void TryFlameUpgrade(BattleWorld world, BallState ball)
    {
        if (!ball.HasSkill("flame_upgrade"))
        {
            return;
        }

        if (HasStatus(ball, "frozen"))
        {
            QueuePendingEffect(ball, "flame_upgrade");
            return;
        }

        int index = ball.FlameUpgradeLevel;
        if (index >= world.Rules.FlameUpgradeLevels.Count)
        {
            return;
        }

        StatusInstance? burn = GetStatus(ball, "burn");
        if (burn is null)
        {
            return;
        }

        FlameUpgradeLevel level = world.Rules.FlameUpgradeLevels[index];
        if (burn.GetParam("level") < level.NeedsLevel || burn.GetParam("stacks") < level.NeedsStacks)
        {
            return;
        }

        RemoveStatus(ball, "burn");
        ball.FlameUpgradeLevel = index + 1;
        BattleRecorder.Event($"{ball.Name} 烈焰升级到第 {index + 1} 级");

        if (index == 0)
        {
            // 第 1 次：航行速度提升，立即失去一份生命，并把当前速度拉到新巡航速度。
            ball.CruisingSpeed += level.SpeedBonus;
            DamageSystem.ApplyDamageToBall(
                world,
                ball,
                level.HpCost,
                new DamageContext
                {
                    Type = DamageType.Normal,
                    Kind = DamageKind.LoseLife,
                    Source = DamageSource.Block,
                    Subtype = DamageSubtype.None,
                });

            double currentSpeed = ball.Speed;
            if (currentSpeed > 0.001)
            {
                double scale = ball.CruisingSpeed / currentSpeed;
                ball.Vx *= scale;
                ball.Vy *= scale;
            }
            else
            {
                double angle = world.Random.NextDouble() * Math.PI * 2.0;
                ball.Vx = ball.CruisingSpeed * Math.Cos(angle);
                ball.Vy = ball.CruisingSpeed * Math.Sin(angle);
            }
        }
        else if (index == 1)
        {
            // 第 2 次：生命上限 / 当前生命 / 基础攻击力提升。
            ball.MaxHp += level.MaxHpBonus;
            ball.Hp = Math.Min(ball.MaxHp, ball.Hp + level.HpBonus);
            ball.Attack += level.AttackBonus;
        }
        else
        {
            // 第 3 次：碰撞伤害减免 + 烧伤回血。
            ball.CollisionDamageReduce += level.CollisionDamageReduce;
            ball.BurnHealHp += level.BurnHealHp;
        }
    }

    /// <summary>
    /// 解冻时补做账本里的效果（烧伤 tick / 烈焰升级）。返回是否补做“充满回血”。
    /// 对应 Python 的 flush_pending_effects。
    /// </summary>
    public static bool FlushPendingEffects(BattleWorld world, BallState ball)
    {
        var effects = new List<string>(ball.PendingEffects);
        ball.PendingEffects.Clear();

        bool pendingChargeHeal = effects.Contains("charge_heal");

        if (ball.PendingHealHp > 0.0 && ball.Hp < ball.MaxHp)
        {
            ball.Hp = Math.Min(ball.MaxHp, ball.Hp + ball.PendingHealHp);
        }

        ball.PendingHealHp = 0.0;

        foreach (string effect in effects)
        {
            if (effect == "burn_tick")
            {
                ApplyBurnTick(world, ball);
            }
        }

        if (effects.Contains("flame_upgrade"))
        {
            TryFlameUpgrade(world, ball);
        }

        return pendingChargeHeal;
    }

    // ------------------------------------------------------------------
    // 解冻伤害公式（对应 Python 的 thaw_* 系列函数）
    // ------------------------------------------------------------------

    /// <summary>每被冰块撞一次的理论叠加比例（先乘超过上限的倍率，再乘冰冻倍率）。</summary>
    public static double ThawPerHitRatio(FrozenRule rule)
        => Math.Max(0.0, rule.ThawDamageHitRatio) * Math.Max(0.0, rule.ThawDamageHitRatioMultiplier);

    /// <summary>常规上限内最多能叠多少次（之后每次按“超过上限”的倍率算）。</summary>
    public static int ThawFullHitCount(FrozenRule rule)
    {
        double per = ThawPerHitRatio(rule);
        double cap = Math.Max(0.0, rule.ThawDamageHitRatioCap);
        if (per <= 0.0 || cap <= 0.0)
        {
            return 0;
        }

        return Math.Max(1, (int)Math.Floor(cap / per + 1e-9) + 1);
    }

    /// <summary>
    /// 被冰块撞了 hits 次后的叠加比例：常规段线性叠加，超过上限后按 over_cap 倍率；
    /// 冻住时间超过 uncap_seconds 后用“立即解冻”的阈值封顶，否则用常规上限封顶。
    /// </summary>
    public static double ThawHitDamageRatio(FrozenRule rule, double elapsed, int hits)
    {
        double per = ThawPerHitRatio(rule);
        if (per <= 0.0 || hits <= 0)
        {
            return 0.0;
        }

        int full = ThawFullHitCount(rule);
        double ratio = hits <= full
            ? per * hits
            : per * full + per * rule.ThawDamageHitRatioOverCapMultiplier * (hits - full);

        double cap = elapsed >= rule.ThawDamageUncapSeconds
            ? rule.ThawDamageHitRatioBreak
            : rule.ThawDamageHitRatioCap;
        return Math.Min(ratio, cap);
    }

    /// <summary>叠加比例达到多少时立即解冻（None = 按时间解冻，不在挨撞次数上提前碎冰）。</summary>
    public static int? ThawBreakHitCount(FrozenRule rule)
    {
        double per = ThawPerHitRatio(rule);
        if (per <= 0.0)
        {
            return null;
        }

        double threshold = rule.ThawDamageHitRatioBreak;
        double cap = rule.ThawDamageHitRatioCap;
        if (threshold <= 0.0)
        {
            return 0;
        }

        if (threshold <= cap)
        {
            return Math.Max(1, (int)Math.Ceiling(threshold / per - 1e-9));
        }

        int full = ThawFullHitCount(rule);
        double fullRatio = per * full;
        if (fullRatio >= threshold)
        {
            return full;
        }

        double reduced = per * rule.ThawDamageHitRatioOverCapMultiplier;
        if (reduced <= 0.0)
        {
            return null;
        }

        return full + Math.Max(0, (int)Math.Ceiling((threshold - fullRatio) / reduced - 1e-9));
    }
}
