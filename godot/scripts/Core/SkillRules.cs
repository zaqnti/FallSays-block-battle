using System;
using System.Collections.Generic;

namespace BallGame.Core;

/// <summary>
/// 一个状态实例（对应 Python 版 ball["statuses"][status_id] 里那个 dict）。
/// time_left = 剩余秒数；params = 这个状态自己的运行时参数
/// （例如冰冻的 orig_speed / thaw_damage / freeze_hit_count，
/// 烧伤的 level / stacks / tick_timer，冰-减速的 orig_speed / attack_bonus）。
/// </summary>
public sealed class StatusInstance
{
    public string Id { get; init; } = "";

    public string Name { get; init; } = "";

    public double TimeLeft { get; set; }

    public Dictionary<string, double> Params { get; } = new(StringComparer.Ordinal);

    public double GetParam(string key, double fallback = 0.0)
        => Params.TryGetValue(key, out double value) ? value : fallback;

    public void SetParam(string key, double value) => Params[key] = value;
}

/// <summary>
/// 一个技能的定义（对应 Python 版 config.SKILL_DEFS[skill_id]）。
/// 内置技能和“技能配置.txt”里的通用技能都用同一份结构：
///   Triggers = 触发条件列表（类型 + 参数，参数键是中文，例如 目标 / 时间 / 概率）；
///   Effects  = 效果列表（类型 + 参数，参数键是中文，例如 回复量 / 伤害 / 减速秒数）。
/// 具体怎么解释这些参数由 SkillEngine / StatusSystem 负责，数据本身只描述配置。
/// </summary>
public sealed class SkillRule
{
    public string Id { get; init; } = "";

    /// <summary>是否是内置技能（内置技能有专门的实现，不走通用引擎）。</summary>
    public bool IsBuiltin { get; init; }

    /// <summary>技能本身的额外 tag（技能配置顶层写 tag: "sustain"；可选）。</summary>
    public List<string> Tags { get; } = new();

    /// <summary>技能的特殊效果条目自带的 tag（技能配置 special 里写 tag；可选）。</summary>
    public List<string> SpecialEffectTags { get; } = new();

    public List<TriggerRule> Triggers { get; } = new();

    public List<EffectRule> Effects { get; } = new();
}

/// <summary>一条触发条件（类型 + 参数）。</summary>
public sealed class TriggerRule
{
    public string Type { get; init; } = "";

    /// <summary>触发条件的 tag（配置里写 ttag；只用于检索，不进入方块 tag 汇总）。</summary>
    public List<string> TriggerTags { get; } = new();

    public Dictionary<string, object?> Parameters { get; } = new(StringComparer.Ordinal);
}

/// <summary>一条效果（类型 + 参数）。</summary>
public sealed class EffectRule
{
    public string Type { get; init; } = "";

    /// <summary>效果自带的 tag（配置里写 tag: "fire,burn"；可选）。</summary>
    public List<string> Tags { get; } = new();

    public Dictionary<string, object?> Parameters { get; } = new(StringComparer.Ordinal);
}

/// <summary>
/// 技能配置.txt 里 parameter 定义的一个参数别名（启动校验、规范化之后的结果）。
///   Type   = 参数类型（target_selector / distance_to / number_source / angle_source）；
///   Params = 规范化参数（英文 id 字段 + 内部写法值）。
/// 运行时由 SkillValueResolver 把别名算成具体数字 / 角度 / 方块。
/// </summary>
public sealed class ParameterAliasRule
{
    public string Type { get; init; } = "";

    public Dictionary<string, object?> Params { get; } = new(StringComparer.Ordinal);
}

/// <summary>
/// 烈焰升级的某一级要求与效果（对应 config.py 的 FLAME_UPGRADE 列表）。
/// 第 1 级：速度提升 + 立即失去生命；第 2 级：生命上限 / 当前生命 / 攻击力提升；
/// 第 3 级：碰撞伤害减免 + 烧伤回血。
/// </summary>
public sealed class FlameUpgradeLevel
{
    public double NeedsLevel { get; init; }

    public double NeedsStacks { get; init; }

    public double SpeedBonus { get; init; }

    public double HpCost { get; init; }

    public double MaxHpBonus { get; init; }

    public double HpBonus { get; init; }

    public double AttackBonus { get; init; }

    public double CollisionDamageReduce { get; init; }

    public double BurnHealHp { get; init; }

    /// <summary>升级后贴图高亮区域的半径比例（以中心到最远角落的距离为 1.0）。</summary>
    public double GlowRadius { get; init; }

    /// <summary>升级后贴图向中心高亮色混合的强度（0~1）。</summary>
    public double GlowStrength { get; init; }
}

/// <summary>冰冻状态的数值规则（对应 config.py 的 STATUS_DEFS["frozen"]）。</summary>
public sealed class FrozenRule
{
    public double ThawDamageBase { get; init; } = 20.0;
    public double ThawDamageRatio { get; init; } = 0.008;
    public double FreezeHitDamage { get; init; } = 5.0;
    public double FreezeKnockRatio { get; init; } = 0.6;
    public double FreezeKnockDecay { get; init; } = 5.0;
    public double ThawDamageHitRatio { get; init; } = 0.0045;
    public double ThawDamageHitRatioMultiplier { get; init; } = 0.9;
    public double ThawDamageHitRatioCap { get; init; } = 0.20;
    public double ThawDamageHitRatioOverCapMultiplier { get; init; } = 0.5;
    public double ThawDamageUncapSeconds { get; init; } = 45.0;
    public double ThawDamageHitRatioBreak { get; init; } = 1.0;
}

/// <summary>冰-减速状态的数值规则（对应 config.py 的 STATUS_DEFS["ice_slow"]）。</summary>
public sealed class IceSlowRule
{
    public double SlowRatio { get; init; } = 0.3;
    public double AttackReduceRatio { get; init; } = 0.2;
}

/// <summary>烧伤状态的数值规则（对应 config.py 的 STATUS_DEFS["burn"]）。</summary>
public sealed class BurnRule
{
    public double TickInterval { get; init; } = 1.2;
    public double Coef { get; init; } = 2.5;
    public double MaxLevel { get; init; } = 999.0;
    public double MaxStacks { get; init; } = 999.0;
}

/// <summary>
/// “解冻后补做”的一条碰撞技能（对应 Python 版 ball["pending_skills"] 里的 (技能 id, 目标)）。
/// 冰冻期间 polarity = delay 的技能不做，只记一笔；解冻时补做这一次。
/// </summary>
public sealed class PendingSkill
{
    public string SkillId { get; init; } = "";

    public BallState Target { get; init; } = null!;
}

/// <summary>
/// 读技能 / 状态参数的小工具：参数键都是配置里的中文键
/// （例如触发条件的 时间 / 概率 / 最多次数，效果的 回复量 / 伤害 / 减速秒数）。
/// 这些读取逻辑集中在这里，StatusSystem 和 SkillEngine 都调用它，避免各写一套。
/// </summary>
public static class SkillParams
{
    /// <summary>取数字参数；参数缺省或类型不对时回退 fallback。</summary>
    public static double Number(IReadOnlyDictionary<string, object?>? parameters, string key, double fallback)
    {
        if (parameters is null || !parameters.TryGetValue(key, out object? raw) || raw is null)
        {
            return fallback;
        }

        switch (raw)
        {
            case double number:
                return number;
            case long integer:
                return integer;
            case int integer2:
                return integer2;
            case string text:
                return double.TryParse(text, out double parsed) ? parsed : fallback;
            default:
                return fallback;
        }
    }

    /// <summary>取字符串参数；没有就返回 null。</summary>
    public static string? Text(IReadOnlyDictionary<string, object?>? parameters, string key)
    {
        if (parameters is null || !parameters.TryGetValue(key, out object? raw) || raw is null)
        {
            return null;
        }

        return raw as string ?? raw.ToString();
    }

    /// <summary>
    /// 从“某个技能的某个效果”读数字参数：先在指定效果类型里找，找不到再在所有效果里找，
    /// 最后在触发条件参数里找（Python 版 get_skill 就是把触发条件 / 效果参数拍平）。
    /// </summary>
    public static double EffectNumber(SkillRule? skill, string effectType, string key, double fallback)
    {
        if (skill is null)
        {
            return fallback;
        }

        foreach (EffectRule effect in skill.Effects)
        {
            if (effect.Type == effectType && effect.Parameters.TryGetValue(key, out object? raw))
            {
                return Number(effect.Parameters, key, fallback);
            }
        }

        foreach (EffectRule effect in skill.Effects)
        {
            if (effect.Parameters.TryGetValue(key, out object? raw))
            {
                return Number(effect.Parameters, key, fallback);
            }
        }

        foreach (TriggerRule trigger in skill.Triggers)
        {
            if (trigger.Parameters.TryGetValue(key, out object? raw))
            {
                return Number(trigger.Parameters, key, fallback);
            }
        }

        return fallback;
    }

    /// <summary>取方块身上的某个技能定义；没有这个技能返回 null。</summary>
    public static SkillRule? GetSkill(BattleRules rules, BallState ball, string skillId)
    {
        if (!ball.HasSkill(skillId))
        {
            return null;
        }

        return rules.Skills.TryGetValue(skillId, out SkillRule? skill) ? skill : null;
    }
}
