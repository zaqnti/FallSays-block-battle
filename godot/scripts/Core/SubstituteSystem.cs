using System;
using System.Collections.Generic;

namespace BallGame.Core;

/// <summary>替身的复活条件（对应特殊效果配置里 revive_condition 字段）。</summary>
public enum SubstituteReviveCondition
{
    /// <summary>所有替身都存活才复活（冰与火之歌用它）。</summary>
    AllAlive,

    /// <summary>只要还有至少一个替身存活就复活。</summary>
    AtLeastOneAlive,
}

/// <summary>
/// 一条替身规则：从特殊效果图鉴里 template = "substitute" 的条目读出来。
/// 参数含义（config.json 的 effects.substitute）：
///   · stand_block_ids     —— 替身用哪些方块（会直接复用图鉴里已有的方块属性）；
///   · stand_name_suffixes —— 替身名字 = 本体名 + 这里的后缀，例如「冰与火之歌·冰」；
///   · summon_radius       —— 替身以本体中心为圆心、按这个半径随机方向摆开；
///   · revive_seconds      —— 多久之后判定复活；
///   · revive_condition    —— all_alive（替身全存活）/ at_least_one_alive（至少一个存活）；
///   · revive_hp_ratio     —— 复活时生命恢复到最大生命的几成（1.0 = 满血）；
///   · amplify_*           —— 召唤时给替身的增幅（攻击/防御/速度/生命上限按比例放大，
///                            护盾加固定值；默认 0 = 不增幅，只作用于本体自己的替身）。
/// </summary>
public sealed class SubstituteRule
{
    /// <summary>这条规则来自哪个特殊效果 id（例如 substitute）。</summary>
    public string EffectId { get; init; } = "";

    /// <summary>替身方块 id 列表（与 stand_name_suffixes 一一对应）。</summary>
    public IReadOnlyList<string> StandBlockIds { get; init; } = Array.Empty<string>();

    /// <summary>替身名字后缀列表；比替身少时多余的替身自动用「替身N」。</summary>
    public IReadOnlyList<string> StandNameSuffixes { get; init; } = Array.Empty<string>();

    /// <summary>替身召唤半径（像素）。</summary>
    public double SummonRadius { get; init; } = 110.0;

    /// <summary>几秒后判定复活（0 = 立刻判定）。</summary>
    public double ReviveSeconds { get; init; } = 30.0;

    /// <summary>复活条件。</summary>
    public SubstituteReviveCondition ReviveCondition { get; init; } = SubstituteReviveCondition.AllAlive;

    /// <summary>复活时恢复的生命比例（1.0 = 满血）。</summary>
    public double ReviveHpRatio { get; init; } = 1.0;

    // ---- 召唤时增幅（amplify）：只作用于本体自己召唤的替身，普通增益不共享。----

    /// <summary>召唤时替身攻击放大比例（0.5 = 攻击 ×1.5；0 = 不增幅）。</summary>
    public double AmplifyAttackRatio { get; init; }

    /// <summary>召唤时替身防御放大比例（0.5 = 防御 ×1.5；0 = 不增幅）。</summary>
    public double AmplifyDefenseRatio { get; init; }

    /// <summary>召唤时替身巡航速度放大比例（0.5 = 速度 ×1.5；0 = 不增幅）。</summary>
    public double AmplifySpeedRatio { get; init; }

    /// <summary>召唤时替身生命上限放大比例（0.5 = 生命上限 ×1.5，当前生命同步拉满）。</summary>
    public double AmplifyMaxHpRatio { get; init; }

    /// <summary>召唤时替身直接获得的护盾值（0 = 不加）。</summary>
    public double AmplifyShield { get; init; }
}

/// <summary>
/// 一次“本体退场、替身在场”的过程：
/// 本体死亡时创建，本体复活（替身退场）或替身全部死亡（本体真正死亡）时销毁。
/// </summary>
public sealed class SubstitutionState
{
    /// <summary>退场等待复活的本体（已从场上摘掉，但对象保留）。</summary>
    public BallState Owner { get; init; } = null!;

    /// <summary>这次用的替身规则。</summary>
    public SubstituteRule Rule { get; init; } = null!;

    /// <summary>召唤出来的替身（替身死了也留在列表里，靠 IsAlive 判断）。</summary>
    public List<BallState> Stands { get; } = new();

    /// <summary>
    /// 本体没有阵营时给替身用的隐藏阵营 id；本体有阵营时为 null（替身直接继承本体阵营）。
    /// 用它保证“替身单独打赢”算本体及其阵营胜利。
    /// </summary>
    public string? FactionId { get; init; }

    /// <summary>距离复活判定的剩余秒数。</summary>
    public double RemainingSeconds { get; set; }

    /// <summary>复活窗口是否已经判定过；判过之后只等替身全部死亡。</summary>
    public bool ReviveWindowClosed { get; set; }
}

/// <summary>
/// 替身系统（新机制）：方块死亡时“自身退场但不算死亡”，召唤替身上场；
/// 一段时间后按替身状态决定本体是否复活。
///
/// 规则要点：
///   · 本体退场后先不计死；替身全部死亡才判本体死亡（作战记录里补一条被消灭）；
///   · 可以反复触发：本体复活后再次被打死，会再次退场并召唤替身，次数不限；
///   · 召唤时按规则的 amplify_* 给替身增幅（默认 0 = 不增幅；其他方块的普通增益不共享）；
///   · 到判定时间时若复活条件满足 → 本体在替身中间位置满血复活、替身全部退场；
///   · 到判定时间时条件不满足 → 不复活，本体继续“退场不算死亡”，直到替身全部死亡；
///   · 本体原本没有阵营时，替身挂一个隐藏阵营，显示名 = 本体名，胜负文字显示本体。
///
/// 唯一入口：
///   · 退场判定：<see cref="BattleWorld.RemoveDeadBalls"/> 里调 <see cref="TryRetire"/>；
///   · 计时与复活：<see cref="BattleWorld.Step"/> 里调 <see cref="Update"/>。
/// 禁止在其它地方另写一套“摘方块 / 复活”逻辑。
/// </summary>
public static class SubstituteSystem
{
    /// <summary>特殊效果图鉴里替身模板的 template 值。</summary>
    public const string TemplateId = "substitute";

    /// <summary>召唤半径的默认值（config 里没写 summon_radius 时用）。</summary>
    public const double DefaultSummonRadius = 110.0;

    /// <summary>复活判定的默认秒数（config 里没写 revive_seconds 时用）。</summary>
    public const double DefaultReviveSeconds = 30.0;

    /// <summary>
    /// 本体被打死时尝试“退场换替身”。
    /// 返回 true = 这次死亡按替身退场处理（不算死亡）；false = 按普通死亡处理。
    /// 可以反复触发：本体复活后再次被打死，会再次退场召唤替身，次数不限。
    /// </summary>
    public static bool TryRetire(BattleWorld world, BallState owner)
    {
        if (owner.IsAlive) return false;
        if (!world.Balls.Contains(owner)) return false;

        // 没有替身特殊效果（配置里没登记 substitute 规则）→ 普通死亡。
        SubstituteRule? rule = world.Rules.SubstituteFor(owner);
        if (rule is null || rule.StandBlockIds.Count == 0) return false;

        // 没有方块工厂（极少数纯规则测试场景）→ 没法造替身，按普通死亡。
        if (world.BlockFactory is null) return false;

        // 本体退场：从场上摘掉（连同绳子 / 接触记录），但保留对象，复活时还要用。
        world.RemoveBallFromField(owner);

        // 本体没有阵营 → 给替身一个隐藏阵营，胜负文字显示本体名。
        string? factionId = null;
        if (owner.Team is null)
        {
            factionId = world.NextSubstituteFactionId();
            world.FactionDisplayNames[factionId] = owner.Name;
        }

        var state = new SubstitutionState
        {
            Owner = owner,
            Rule = rule,
            FactionId = factionId,
            RemainingSeconds = rule.ReviveSeconds,
        };

        // 替身站位：以本体中心为圆心，按随机起始角均匀分布在圆周上。
        // 两个替身各自独立行动、互不共享状态；它们的位置只在本体复活时取中点用。
        double startAngle = world.Random.NextDouble() * Math.PI * 2.0;
        for (int i = 0; i < rule.StandBlockIds.Count; i++)
        {
            string blockId = rule.StandBlockIds[i];
            BallState stand = world.BlockFactory(blockId, 0.0, 0.0);

            string suffix = i < rule.StandNameSuffixes.Count ? rule.StandNameSuffixes[i] : $"替身{i + 1}";
            stand.Name = owner.Name + suffix;
            stand.Team = owner.Team ?? factionId;
            stand.SubstituteParentName = owner.Name;
            stand.SubstituteFaction = factionId;

            // 召唤增幅：只加在本体自己召唤的替身上；本体或其他方块身上的增益不会带过来。
            ApplyAmplify(rule, stand);

            double angle = startAngle + i * (Math.PI * 2.0 / rule.StandBlockIds.Count);
            double centerX = owner.CenterX + Math.Cos(angle) * rule.SummonRadius;
            double centerY = owner.CenterY + Math.Sin(angle) * rule.SummonRadius;
            PoleSystem.PlaceAtCenter(world, stand, centerX, centerY);

            // 初速方向随机、大小 = 替身自己的巡航速度（和开局给初速的规则一致）。
            double moveAngle = world.Random.NextDouble() * Math.PI * 2.0;
            stand.Vx = stand.CruisingSpeed * Math.Cos(moveAngle);
            stand.Vy = stand.CruisingSpeed * Math.Sin(moveAngle);

            world.Balls.Add(stand);
            state.Stands.Add(stand);
        }

        world.Substitutions.Add(state);
        string amplifyText = AmplifyText(rule);
        string amplifySuffix = amplifyText.Length > 0 ? $"，替身增幅：{amplifyText}" : "";
        BattleRecorder.Event(
            $"{owner.Name} 触发【{world.Rules.EffectDisplayName(rule.EffectId)}】，自身退场并召唤替身：{JoinNames(state.Stands)}{amplifySuffix}");
        return true;
    }

    /// <summary>
    /// 召唤时给替身加增幅：比例字段按“基础值 × (1 + 比例)”放大，护盾直接加固定值。
    /// 只改这一只替身自己的数值，不改图鉴数据，也不会回流给本体。
    /// </summary>
    private static void ApplyAmplify(SubstituteRule rule, BallState stand)
    {
        if (rule.AmplifyAttackRatio != 0.0)
        {
            stand.Attack = Math.Max(0.0, stand.Attack * (1.0 + rule.AmplifyAttackRatio));
        }

        if (rule.AmplifyDefenseRatio != 0.0)
        {
            stand.Defense = Math.Max(0.0, stand.Defense * (1.0 + rule.AmplifyDefenseRatio));
        }

        if (rule.AmplifySpeedRatio != 0.0)
        {
            stand.CruisingSpeed = Math.Max(0.0, stand.CruisingSpeed * (1.0 + rule.AmplifySpeedRatio));
        }

        if (rule.AmplifyMaxHpRatio != 0.0)
        {
            stand.MaxHp = Math.Max(1.0, Math.Round(stand.MaxHp * (1.0 + rule.AmplifyMaxHpRatio)));
            stand.Hp = stand.MaxHp; // 刚召唤出来是满血，生命上限放大后当前生命同步拉满。
        }

        if (rule.AmplifyShield > 0.0)
        {
            stand.Shield += rule.AmplifyShield;
        }
    }

    /// <summary>把增幅参数拼成作战记录文字；全为 0 时返回空串（日志里就不写增幅）。</summary>
    private static string AmplifyText(SubstituteRule rule)
    {
        var parts = new List<string>();
        if (rule.AmplifyAttackRatio != 0.0)
        {
            parts.Add($"攻击 +{rule.AmplifyAttackRatio * 100.0:0.#}%");
        }

        if (rule.AmplifyDefenseRatio != 0.0)
        {
            parts.Add($"防御 +{rule.AmplifyDefenseRatio * 100.0:0.#}%");
        }

        if (rule.AmplifySpeedRatio != 0.0)
        {
            parts.Add($"速度 +{rule.AmplifySpeedRatio * 100.0:0.#}%");
        }

        if (rule.AmplifyMaxHpRatio != 0.0)
        {
            parts.Add($"生命上限 +{rule.AmplifyMaxHpRatio * 100.0:0.#}%");
        }

        if (rule.AmplifyShield > 0.0)
        {
            parts.Add($"护盾 +{BattleRecorder.Number(rule.AmplifyShield)}");
        }

        return string.Join("、", parts);
    }

    /// <summary>
    /// 每步推进替身计时（由 <see cref="BattleWorld.Step"/> 在清理死亡方块之后、判胜负之前调用）。
    /// </summary>
    public static void Update(BattleWorld world, double dt)
    {
        if (world.Substitutions.Count == 0) return;

        // 复制一份再遍历：判定过程中会从 world.Substitutions 里删掉已结束的过程。
        var states = new List<SubstitutionState>(world.Substitutions);
        foreach (SubstitutionState state in states)
        {
            if (!world.Substitutions.Contains(state)) continue;

            int aliveStands = 0;
            foreach (BallState stand in state.Stands)
            {
                if (stand.IsAlive) aliveStands += 1;
            }

            // 替身全部死亡 → 本体真正死亡（本体已不在场上，只需清状态）。
            if (aliveStands == 0)
            {
                KillOwner(world, state);
                continue;
            }

            // 复活窗口已经判过（不满足条件）→ 只等替身全死。
            if (state.ReviveWindowClosed) continue;

            state.RemainingSeconds -= dt;
            if (state.RemainingSeconds > 1e-9) continue;

            state.ReviveWindowClosed = true;
            bool canRevive = state.Rule.ReviveCondition == SubstituteReviveCondition.AllAlive
                ? aliveStands == state.Stands.Count
                : aliveStands >= 1;
            if (canRevive)
            {
                Revive(world, state);
            }
            else
            {
                BattleRecorder.Event(
                    $"{state.Owner.Name} 的替身没有全部存活，无法复活（还剩 {aliveStands} 个替身）");
            }
        }
    }

    /// <summary>替身全部死亡：本体真正死亡，清掉隐藏阵营显示名。</summary>
    private static void KillOwner(BattleWorld world, SubstitutionState state)
    {
        world.Substitutions.Remove(state);
        if (state.FactionId is not null)
        {
            world.FactionDisplayNames.Remove(state.FactionId);
        }

        BattleRecorder.Event($"{state.Owner.Name} 被消灭（替身全部死亡）");
    }

    /// <summary>复活：本体在替身中心的中点位置按比例回血复活，替身全部退场。</summary>
    private static void Revive(BattleWorld world, SubstitutionState state)
    {
        // 复活位置 = 所有替身中心点的中点。
        double centerX = 0.0;
        double centerY = 0.0;
        foreach (BallState stand in state.Stands)
        {
            centerX += stand.CenterX;
            centerY += stand.CenterY;
        }

        centerX /= state.Stands.Count;
        centerY /= state.Stands.Count;

        // 替身退场（只对还活着的替身记文字；已死替身早就被清理过）。
        foreach (BallState stand in state.Stands)
        {
            if (!stand.IsAlive) continue;
            world.RemoveBallFromField(stand);
            BattleRecorder.Event($"{stand.Name} 替身退场");
        }

        BallState owner = state.Owner;
        double hp = Math.Max(1.0, Math.Round(owner.MaxHp * state.Rule.ReviveHpRatio));
        HpChangeSystem.Revive(world, owner, hp);

        // 复活按“重新上场”处理：清掉退场前残留的临时状态，避免带着冰冻 / 护盾复活。
        owner.Shield = 0.0;
        owner.Frozen = false;
        owner.IceSlowed = false;
        owner.ChargeBoosted = false;
        owner.PendingEffects.Clear();
        owner.PendingSkills.Clear();
        owner.PendingHealHp = 0.0;
        owner.PendingFullCount = 0;
        owner.Statuses.Clear();
        owner.ElectricHeat.Clear();

        double angle = world.Random.NextDouble() * Math.PI * 2.0;
        owner.Vx = owner.CruisingSpeed * Math.Cos(angle);
        owner.Vy = owner.CruisingSpeed * Math.Sin(angle);
        PoleSystem.PlaceAtCenter(world, owner, centerX, centerY);
        world.Balls.Add(owner);

        world.Substitutions.Remove(state);
        if (state.FactionId is not null)
        {
            world.FactionDisplayNames.Remove(state.FactionId);
        }

        BattleRecorder.Event(
            $"{owner.Name} 在替身中间位置复活（生命 {BattleRecorder.Number(owner.Hp)}/{BattleRecorder.Number(owner.MaxHp)}），替身退场");
    }

    /// <summary>把替身名字拼成「A、B」这样的列表文字。</summary>
    private static string JoinNames(List<BallState> balls)
    {
        var names = new List<string>(balls.Count);
        foreach (BallState ball in balls)
        {
            names.Add(ball.Name);
        }

        return string.Join("、", names);
    }
}
