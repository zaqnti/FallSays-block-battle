using System;
using System.Collections.Generic;

namespace BallGame.Core;

/// <summary>
/// 伤害类型（对应 Python 版主程序.py 的 DAMAGE_TYPE_* 常量）。
/// 普通伤害和特殊伤害（火焰 / 冰冻 / 雷电）的区别在于：
/// 特殊效果可以只对某一种类型生效（例如“烈焰”只减火焰伤害）。
/// </summary>
public enum DamageType
{
    Normal,
    Fire,
    Ice,
    Lightning,
}

/// <summary>伤害区分：攻击 / 失去生命 / 生命减少。</summary>
public enum DamageKind
{
    Attack,
    LoseLife,
    ReduceLife,
}

/// <summary>伤害来源：方块 / 其他伤害。</summary>
public enum DamageSource
{
    Block,
    Other,
}

/// <summary>伤害子类型：目前只有“碰撞伤害”这一种。</summary>
public enum DamageSubtype
{
    None,
    Collision,
}

/// <summary>
/// 一个数值（攻击力 / 碰撞伤害……）身上的加成记录，对应 Python 版的 value_bonuses。
/// 计算公式：
///   最终数值 = (初始 × (倍率 + 额外倍率) × 标准乘区 × 特殊乘区) × 最终乘区 + 额外伤害
/// 其中标准乘区 = 1 + 标准加成，特殊乘区按区域逐项相乘。
/// 这样设计的好处是：不同来源的加成叠加顺序固定、不会因为先后顺序改变结果。
/// </summary>
public sealed class ValueBonus
{
    /// <summary>标准乘区加成：最终乘区变成 1 + 本值 + 调用方额外加成。</summary>
    public double StandardBonus { get; set; }

    /// <summary>特殊乘区：区域 id → 倍率，多个区域连乘。</summary>
    public Dictionary<string, double> SpecialZones { get; } = new(StringComparer.Ordinal);

    /// <summary>最终乘区（连乘）。</summary>
    public double FinalMultiplier { get; set; } = 1.0;

    /// <summary>额外伤害（最后相加，不参与减伤）。</summary>
    public double ExtraDamage { get; set; }

    /// <summary>额外倍率（加到基本倍率上，参与标准乘区计算）。</summary>
    public double ExtraBonus { get; set; }
}

/// <summary>
/// “充能闪避”技能规则（对应 config.py 的 dodge_charge 技能）。
/// 受到伤害时先掷概率；成功则消耗一层充能、这次伤害完全无效，
/// 并给一个直接相连的方块加护盾。
/// </summary>
public sealed class DodgeChargeRule
{
    /// <summary>闪避概率（0~1）。</summary>
    public double Chance { get; init; }

    /// <summary>最多闪避次数（0 = 一次也不能闪）。</summary>
    public int MaxTimes { get; init; }

    /// <summary>闪避成功后给相连方块加的护盾值。</summary>
    public double Shield { get; init; }
}

/// <summary>
/// 一条“伤害减免”规则（对应特殊效果图鉴里 template = damage_reduction 的效果，
/// 例如“烈焰” = 火焰伤害 ×0.8）。只对“攻击”类伤害生效。
/// </summary>
public sealed class DamageReductionRule
{
    /// <summary>特殊效果 id（用于日志与排查）。</summary>
    public string EffectId { get; init; } = "";

    /// <summary>对哪些伤害类型生效。</summary>
    public IReadOnlyList<DamageType> DamageTypes { get; init; } = Array.Empty<DamageType>();

    /// <summary>限定伤害子类型；null = 不限制。</summary>
    public IReadOnlyList<DamageSubtype>? DamageSubtypes { get; init; }

    /// <summary>伤害倍率（0.8 = 受到这类伤害降为 80%）。</summary>
    public double Multiplier { get; init; } = 1.0;
}

/// <summary>
/// 战斗规则参数：从 config.py / config.json 读出来的一批“数值规则”。
/// P2 只有一部分规则真正接入；后续切片会往这里继续加（状态、技能触发条件等）。
/// </summary>
public sealed class BattleRules
{
    /// <summary>从背后被撞时的伤害倍率（config.py 的 BACK_HIT_DAMAGE_FACTOR = 0.5）。</summary>
    public double BackHitFactor { get; init; } = 0.5;

    /// <summary>冻住的方块被撞时对方的额外伤害（config.py 的 freeze_hit_damage = 5）。</summary>
    public double FrozenFreezeHitDamage { get; init; } = 5.0;

    /// <summary>冻住的方块被撞开后自身速度的倍率（freeze_knock_ratio = 0.6）。</summary>
    public double FrozenKnockRatio { get; init; } = 0.6;

    /// <summary>充能加成时攻击力额外增加的数值（charge_boost.attack_bonus = 3.0）。</summary>
    public double ChargeBoostAttackBonus { get; init; } = 3.0;

    /// <summary>充能加成时巡航速度额外增加的数值（charge_boost.speed_bonus = 10.0）。</summary>
    public double ChargeBoostSpeedBonus { get; init; } = 10.0;

    /// <summary>冰-减速时攻击力标准乘区的加成（ice_slow.attack_reduce_ratio = 0.2 → -0.2）。</summary>
    public double IceSlowAttackBonus { get; init; } = -0.2;

    /// <summary>速度回归强度（对应 config.py 的 SPEED_RETURN_RATE = 3.0）。</summary>
    public double SpeedReturnRate { get; init; } = 3.0;

    // ---- P2-4a（绳索系统）接进来的规则 ----

    /// <summary>绳子类型 id → 绳子图鉴（对应 config.py 的 ROPE_DEFS）。</summary>
    public Dictionary<string, RopeDef> RopeDefs { get; } = new(StringComparer.Ordinal);

    /// <summary>绳子拉力总系数（config.py 的 ROPE_PULL_COEF = 2.8）。</summary>
    public double RopePullCoef { get; init; } = 2.8;

    /// <summary>僵持换向时最多偏转的比例（config.py 的 ROPE_DIRECTION_CHANGE_RATIO = 0.5 → 最多 45 度）。</summary>
    public double RopeDirectionChangeRatio { get; init; } = 0.5;

    /// <summary>僵持多久后换向（秒，config.py 的 ROPE_DIRECTION_CHANGE_INTERVAL = 1.2）。</summary>
    public double RopeDirectionChangeInterval { get; init; } = 1.2;

    /// <summary>
    /// 防僵持（无进展）：双方总生命连续多少秒没有任何变化，就认为战斗卡住了。
    /// 不按“有没有碰撞”判断——两条对称弹道互相追不上时完全没有碰撞，总生命也不会变。
    /// </summary>
    public double StallNoProgressSeconds { get; init; } = 15.0;

    /// <summary>
    /// 防僵持单次偏转的最大角度（度）。偏转很小、速度大小不变，看起来只是轨迹慢慢岔开，
    /// 不会像突然换方向那样生硬。
    /// </summary>
    public double StallNudgeDeg { get; init; } = 3.0;

    /// <summary>“同一水平线反复碰撞”判定：在窗口时间内同一对方块撞到多少次就轻推一次。</summary>
    public int StallSameLineContacts { get; init; } = 3;

    /// <summary>“同一水平线反复碰撞”判定的时间窗口（秒）。</summary>
    public double StallSameLineWindow { get; init; } = 6.0;

    /// <summary>“同一水平线”判定：碰撞前两个方块中心 Y 的差不超过多少像素（越小越严格；默认 20）。</summary>
    public double StallSameLineMaxDeltaY { get; init; } = 20.0;

    /// <summary>“原地转圈”判定：垂直绳子方向速度阈值（config.py 的 ROPE_STUCK_SPIN_TAN_SPEED = 20）。</summary>
    public double RopeStuckSpinTanSpeed { get; init; } = 20.0;

    /// <summary>“原地转圈”判定：整体重心速度阈值（config.py 的 ROPE_STUCK_SPIN_CM_SPEED = 20）。</summary>
    public double RopeStuckSpinCmSpeed { get; init; } = 20.0;

    /// <summary>“整体不动”判定：重心速度阈值（config.py 的 ROPE_STUCK_STOP_CM_SPEED = 10）。</summary>
    public double RopeStuckStopCmSpeed { get; init; } = 10.0;

    /// <summary>“整体不动”判定：两端平均速度阈值（config.py 的 ROPE_STUCK_STOP_AVG_SPEED = 20）。</summary>
    public double RopeStuckStopAvgSpeed { get; init; } = 20.0;

    /// <summary>按技能 id 索引的充能闪避规则（内置为 dodge_charge；技能配置.txt 可覆盖参数）。</summary>
    public Dictionary<string, DodgeChargeRule> DodgeChargeSkills { get; } =
        new(StringComparer.Ordinal);

    /// <summary>按特殊效果 id 索引的伤害减免规则。</summary>
    public Dictionary<string, DamageReductionRule> DamageReductions { get; } =
        new(StringComparer.Ordinal);

    /// <summary>带 shield_blocks_all 的效果 id：护盾也挡“失去生命 / 生命减少”类伤害。</summary>
    public HashSet<string> ShieldBlocksAllEffects { get; } = new(StringComparer.Ordinal);

    // ---- P2-3（状态与通用技能引擎）接进来的规则 ----

    /// <summary>冰冻状态的数值规则。</summary>
    public FrozenRule Frozen { get; init; } = new();

    /// <summary>冰-减速状态的数值规则。</summary>
    public IceSlowRule IceSlow { get; init; } = new();

    /// <summary>烧伤状态的数值规则。</summary>
    public BurnRule Burn { get; init; } = new();

    /// <summary>状态 id → 正负面（bad / good / delay）。</summary>
    public Dictionary<string, string> StatusPolarities { get; } = new(StringComparer.Ordinal);

    /// <summary>状态 id → 中文显示名（buff 栏 / 日志用）。</summary>
    public Dictionary<string, string> StatusDisplayNames { get; } = new(StringComparer.Ordinal);

    /// <summary>技能 id → 正负面（没有写 polarity 的技能按 bad 处理）。</summary>
    public Dictionary<string, string> SkillPolarities { get; } = new(StringComparer.Ordinal);

    /// <summary>技能 id → 技能定义（含内置技能与技能配置.txt 里的通用技能）。</summary>
    public Dictionary<string, SkillRule> Skills { get; } = new(StringComparer.Ordinal);

    /// <summary>内置技能 id 集合：这些技能有专门实现，不参与通用引擎。</summary>
    public HashSet<string> BuiltinSkillIds { get; } = new(StringComparer.Ordinal);

    /// <summary>烈焰升级各级要求与效果。</summary>
    public List<FlameUpgradeLevel> FlameUpgradeLevels { get; } = new();

    /// <summary>特殊效果 id → 数字参数（例如 immune_burn 的 burn_tick_extra = 1.0）。</summary>
    public Dictionary<string, Dictionary<string, double>> EffectNumbers { get; } =
        new(StringComparer.Ordinal);

    /// <summary>方块 id → 合并后的 tag 列表（方块自身 + 全部技能 + 全部特殊效果，不含 ttag）。</summary>
    public Dictionary<string, List<string>> BlockTags { get; } = new(StringComparer.Ordinal);

    /// <summary>特殊效果 id → 该效果自带的 tag 列表（来自 config.json 的 effects[].tag）。</summary>
    public Dictionary<string, List<string>> EffectTags { get; } = new(StringComparer.Ordinal);

    /// <summary>电极 / 充能球 / 电球 / 长大分裂的规则参数（P2-4b / P2-4c）。</summary>
    public PoleRules Pole { get; set; } = PoleRules.CreateDefault();

    /// <summary>取特殊效果的数字参数（没有就回退 default）。</summary>
    public double GetEffectNumber(string effectId, string key, double fallback)
    {
        if (EffectNumbers.TryGetValue(effectId, out Dictionary<string, double>? numbers) &&
            numbers.TryGetValue(key, out double value))
        {
            return value;
        }

        return fallback;
    }

    /// <summary>取状态的正负面；没登记时按 bad（负面）处理。</summary>
    public string StatusPolarity(string statusId)
        => StatusPolarities.TryGetValue(statusId, out string? value) ? value : "bad";

    /// <summary>取技能的正负面；没登记时按 bad（负面）处理。</summary>
    public string SkillPolarity(string skillId)
        => SkillPolarities.TryGetValue(skillId, out string? value) ? value : "bad";

    /// <summary>
    /// 不读配置文件时的默认规则（数值与 config.py 的出厂值一致），
    /// 测试和“还没接配置”的场景用它。
    /// </summary>
    public static BattleRules CreateDefault()
    {
        var rules = new BattleRules();
        rules.DodgeChargeSkills["dodge_charge"] = new DodgeChargeRule
        {
            Chance = 0.6,
            MaxTimes = 5,
            Shield = 40,
        };
        rules.DamageReductions["flame_resist"] = new DamageReductionRule
        {
            EffectId = "flame_resist",
            DamageTypes = new[] { DamageType.Fire },
            Multiplier = 0.8,
        };

        // ---- P2-3：状态与技能引擎的出厂默认值（与 config.py 一致）----
        rules.StatusPolarities["ice_slow"] = "bad";
        rules.StatusPolarities["frozen"] = "bad";
        rules.StatusPolarities["burn"] = "bad";
        rules.StatusPolarities["charge_boost"] = "good";
        rules.StatusDisplayNames["ice_slow"] = "冰-减速";
        rules.StatusDisplayNames["frozen"] = "冰冻";
        rules.StatusDisplayNames["burn"] = "烧伤";
        rules.StatusDisplayNames["charge_boost"] = "充能加成";

        rules.EffectNumbers["immune_burn"] = new Dictionary<string, double>
        {
            ["burn_tick_extra"] = 1.0,
        };

        foreach (string id in new[]
                 {
                     "apply_freeze", "extend_freeze", "apply_burn", "plant_fire",
                     "flame_upgrade", "spawn_electrode", "produce_charge", "dodge_charge",
                     "grow_positive", "faction_hp_bonus_positive", "charge_positive",
                     "charge_boost", "shoot_electric_ball", "charge_negative",
                     "faction_hp_bonus_negative",
                 })
        {
            rules.BuiltinSkillIds.Add(id);
        }

        rules.SkillPolarities["apply_freeze"] = "bad";
        rules.SkillPolarities["extend_freeze"] = "bad";
        rules.SkillPolarities["apply_burn"] = "bad";
        rules.SkillPolarities["plant_fire"] = "bad";
        rules.SkillPolarities["dodge_charge"] = "bad";

        rules.Skills["apply_freeze"] = MakeDefaultSkill(
            "apply_freeze", true, "碰撞",
            ("冰冻", new Dictionary<string, object?> { ["减速秒数"] = 5.0, ["冰冻秒数"] = 3.0 }));
        rules.Skills["extend_freeze"] = MakeDefaultSkill(
            "extend_freeze", true, "碰撞",
            ("延长冰冻", new Dictionary<string, object?> { ["延长秒数"] = 0.5 }));
        rules.Skills["apply_burn"] = MakeDefaultSkill(
            "apply_burn", true, "碰撞",
            ("烧伤", new Dictionary<string, object?>
            {
                ["目标等级"] = 2.0, ["目标层数"] = 2.0, ["自己等级"] = 0.0, ["自己层数"] = 2.0,
            }));
        rules.Skills["plant_fire"] = MakeDefaultSkill(
            "plant_fire", true, "碰撞",
            ("种火", new Dictionary<string, object?>
            {
                ["进入等级"] = 1.0, ["进入层数"] = 0.0, ["大小比例"] = 0.8,
                ["持续时间"] = 4.8, ["撞墙半径倍数"] = 2.5, ["撞墙持续时间倍数"] = 1.5,
            }));
        rules.Skills["flame_upgrade"] = MakeDefaultSkill("flame_upgrade", true, "烧伤达标");

        rules.FlameUpgradeLevels.Add(new FlameUpgradeLevel
        {
            NeedsLevel = 15.0, NeedsStacks = 5.0, SpeedBonus = 50.0, HpCost = 30.0,
        });
        rules.FlameUpgradeLevels.Add(new FlameUpgradeLevel
        {
            NeedsLevel = 20.0, NeedsStacks = 10.0, MaxHpBonus = 60.0, HpBonus = 60.0, AttackBonus = 7.5,
        });
        rules.FlameUpgradeLevels.Add(new FlameUpgradeLevel
        {
            NeedsLevel = 60.0, NeedsStacks = 20.0, CollisionDamageReduce = 5.0, BurnHealHp = 10.0,
        });

        // ---- P2-4a：绳子图鉴的出厂默认值（与 config.py 的 ROPE_DEFS 一致）----
        rules.RopeDefs["default_rope_0"] = new RopeDef
        {
            Id = "default_rope_0", DisplayName = "普通绳", DefaultLength = 150.0,
            Toughness = 0.5, PullExponent = 1.7, WillBreak = false, Price = 6.0,
        };
        rules.RopeDefs["default_rope_1"] = new RopeDef
        {
            Id = "default_rope_1", DisplayName = "易断绳", DefaultLength = 150.0,
            Toughness = 0.5, PullExponent = 1.1, WillBreak = true, Price = 7.0,
        };
        rules.RopeDefs["wire"] = new RopeDef
        {
            Id = "wire", DisplayName = "导线", DefaultLength = 200.0,
            Toughness = 0.4, PullExponent = 1.5, WillBreak = false, Price = 6.0,
        };
        return rules;
    }

    /// <summary>造一条只填一个触发条件 / 一个效果的默认技能定义（给 CreateDefault 用）。</summary>
    private static SkillRule MakeDefaultSkill(
        string id,
        bool isBuiltin,
        string triggerType,
        params (string EffectType, Dictionary<string, object?> Parameters)[] effects)
    {
        var skill = new SkillRule { Id = id, IsBuiltin = isBuiltin };
        skill.Triggers.Add(new TriggerRule { Type = triggerType });
        foreach ((string effectType, Dictionary<string, object?> parameters) in effects)
        {
            var effect = new EffectRule { Type = effectType };
            foreach (KeyValuePair<string, object?> pair in parameters)
            {
                effect.Parameters[pair.Key] = pair.Value;
            }

            skill.Effects.Add(effect);
        }

        return skill;
    }
}

/// <summary>一次伤害结算用到的描述信息（对应 Python 版 apply_damage_to_ball 的具名参数）。</summary>
public sealed class DamageContext
{
    public DamageType Type { get; init; } = DamageType.Normal;

    public DamageKind Kind { get; init; } = DamageKind.Attack;

    public DamageSource Source { get; init; } = DamageSource.Block;

    public DamageSubtype Subtype { get; init; } = DamageSubtype.None;

    /// <summary>造成伤害的方块（没有就是 null；伤害来源 = 其他伤害时通常为 null）。</summary>
    public BallState? Attacker { get; init; }

    /// <summary>额外伤害：不参与防御 / 减伤，最后直接加；会被夹在 [-总伤害, 总伤害]。</summary>
    public double ExtraDamage { get; init; }
}

/// <summary>伤害结算结果：这次实际扣了多少血、是否被闪避、护盾吸收了多少。</summary>
public sealed class DamageResult
{
    /// <summary>结算后剩余伤害值（被挡掉的部分为 0）。</summary>
    public double Remaining { get; init; }

    /// <summary>是否被充能闪避完全挡下。</summary>
    public bool Dodged { get; init; }

    /// <summary>实际损失的生命值（死亡时可能大于剩余生命）。</summary>
    public double HpLost { get; init; }

    /// <summary>被护盾吸收的伤害值。</summary>
    public double AbsorbedByShield { get; init; }

    /// <summary>结算前的生命值（后续做触发条件时要用）。</summary>
    public double HpBefore { get; init; }
}

/// <summary>
/// 数值计算（攻击力、碰撞伤害的乘区叠加），对应 Python 版 settle_value / settle_ball_value。
/// </summary>
public static class ValueMath
{
    /// <summary>“攻击力”这个数值的 id。</summary>
    public const string ValueAttack = "attack";

    /// <summary>“碰撞伤害”这个数值的 id。</summary>
    public const string ValueCollisionDamage = "collision_damage";

    /// <summary>
    /// 通用数值结算。参数含义见 ValueBonus 的注释。
    /// </summary>
    public static double SettleValue(
        double initial,
        double multiplier = 1.0,
        double standardZone = 1.0,
        IReadOnlyDictionary<string, double>? specialZones = null,
        double finalMultiplier = 1.0,
        double extraDamage = 0.0,
        double extraBonus = 0.0)
    {
        double coefficient = multiplier + extraBonus;
        double value = initial * coefficient * standardZone;
        if (specialZones is not null)
        {
            foreach (double zone in specialZones.Values)
            {
                value *= zone;
            }
        }

        return value * finalMultiplier + extraDamage;
    }

    /// <summary>
    /// 把某个方块身上的加成记录并入数值结算（对应 Python 版 settle_ball_value）。
    /// standardZoneBonus 是“本次调用额外给的标准乘区加成”（例如冰-减速的 -0.2）。
    /// </summary>
    public static double SettleBallValue(
        BallState ball,
        string valueId,
        double initial,
        double multiplier = 1.0,
        double standardZoneBonus = 0.0,
        double finalMultiplier = 1.0,
        double extraDamage = 0.0)
    {
        ValueBonus record = ball.GetValueBonus(valueId);
        return SettleValue(
            initial,
            multiplier,
            1.0 + record.StandardBonus + standardZoneBonus,
            record.SpecialZones,
            finalMultiplier * record.FinalMultiplier,
            extraDamage + record.ExtraDamage,
            record.ExtraBonus);
    }

    /// <summary>
    /// 当前攻击力：图鉴攻击力 + 状态影响。
    /// 冰-减速时攻击力降低（标准乘区 -0.2）；充能加成 +3；被冻住时攻击力为 0。
    /// </summary>
    public static double CurrentAttackValue(BallState ball, BattleRules rules)
    {
        double initial = ball.Attack;
        if (ball.Frozen)
        {
            initial = 0.0;
        }

        if (ball.ChargeBoosted)
        {
            initial += rules.ChargeBoostAttackBonus;
        }

        double slowBonus = ball.IceSlowed ? rules.IceSlowAttackBonus : 0.0;
        return SettleBallValue(ball, ValueAttack, initial, standardZoneBonus: slowBonus);
    }
}

/// <summary>
/// 伤害结算（对应 Python 版 apply_damage_to_ball / collide_damage / try_charge_dodge 等函数）。
/// 结算顺序固定：充能闪避 → 护盾 → 防御 → 【免疫】减伤 → 扣血。
/// 唯一入口是 ApplyDamageToBall，其它地方不要自己改 BallState.Hp。
/// </summary>
public static class DamageSystem
{
    /// <summary>
    /// 碰撞伤害公式：先算攻击力，再看是不是背后被撞（×0.5），最后加上额外伤害。
    /// 额外伤害由碰撞方计算：extra_damage - 被打方的 collision_damage_reduce。
    /// vx0 / vy0 是撞击方碰撞前的速度（判断朝向要用）。
    /// </summary>
    public static double CollideDamage(
        BattleWorld world,
        BallState attacker,
        BallState hitBall,
        double vx0,
        double vy0,
        double extraDamage = 0.0)
    {
        double finalMultiplier = 1.0;
        if (!(Math.Abs(vx0) < 0.1 && Math.Abs(vy0) < 0.1))
        {
            string attackerDirection = Math.Abs(vx0) >= Math.Abs(vy0)
                ? (vx0 > 0 ? "right" : "left")
                : (vy0 > 0 ? "down" : "up");

            double dx = hitBall.CenterX - attacker.CenterX;
            double dy = hitBall.CenterY - attacker.CenterY;
            string hitDirection = Math.Abs(dx) >= Math.Abs(dy)
                ? (dx > 0 ? "right" : "left")
                : (dy > 0 ? "down" : "up");

            if (hitDirection == OppositeDirection(attackerDirection))
            {
                finalMultiplier *= world.Rules.BackHitFactor;
            }
        }

        double extra = CollisionExtraDamage(hitBall, extraDamage);
        double attackValue = ValueMath.CurrentAttackValue(attacker, world.Rules);
        double damage = ValueMath.SettleBallValue(
            attacker,
            ValueMath.ValueCollisionDamage,
            attackValue,
            finalMultiplier: finalMultiplier,
            extraDamage: extra);
        return Math.Max(0.0, damage);
    }

    /// <summary>碰撞额外伤害 = 传入的额外伤害 - 被打方的 collision_damage_reduce。</summary>
    public static double CollisionExtraDamage(BallState hitBall, double extraDamage)
    {
        return extraDamage - hitBall.CollisionDamageReduce;
    }

    /// <summary>
    /// 碰撞伤害的类型取决于攻击方技能：
    /// 带烧伤 → 火焰伤害；带冰冻 → 冰冻伤害；否则普通伤害。
    /// </summary>
    public static DamageType CollisionDamageType(BallState attacker)
    {
        if (attacker.HasSkill("apply_burn"))
        {
            return DamageType.Fire;
        }

        if (attacker.HasSkill("apply_freeze") || attacker.HasSkill("extend_freeze"))
        {
            return DamageType.Ice;
        }

        return DamageType.Normal;
    }

    /// <summary>
    /// 伤害唯一入口：所有掉血都必须走这里。返回结算结果（是否被闪避、扣了多少）。
    /// 实现对应 Python 版 apply_damage_to_ball 的“闪避 → 护盾 → 防御 → 减伤 → 扣血”顺序。
    /// </summary>
    public static DamageResult ApplyDamageToBall(
        BattleWorld world,
        BallState target,
        double damage,
        DamageContext context)
    {
        if (damage <= 0.0)
        {
            return new DamageResult();
        }

        DamageType type = context.Type;
        DamageSubtype subtype = context.Subtype;
        DamageKind kind = context.Kind;

        // 只有“攻击”类伤害区分类型和子类型；失去生命 / 生命减少一律按普通伤害处理。
        if (kind != DamageKind.Attack)
        {
            type = DamageType.Normal;
            subtype = DamageSubtype.None;
        }

        // ① 充能闪避：成功时这次伤害完全无效（不扣护盾、不扣血）。
        if (TryChargeDodge(world, target, damage))
        {
            BattleRecorder.Event($"{target.Name} 闪避了这次攻击");
            return new DamageResult { Remaining = 0.0, Dodged = true };
        }

        double hpBefore = target.Hp;

        // ② 护盾：只挡“攻击”类伤害（除非特殊效果写了 shield_blocks_all）。
        double remaining = damage;
        double absorbed = 0.0;
        if (target.Shield > 0.0 && ShieldBlocksDamage(world, target, kind))
        {
            absorbed = Math.Min(target.Shield, damage);
            target.Shield -= absorbed;
            remaining = damage - absorbed;
            if (absorbed > 0.0)
            {
                BattleRecorder.Event($"{target.Name} 的护盾抵挡了 {BattleRecorder.Number(absorbed)} 点伤害（剩余 {BattleRecorder.Number(target.Shield)} 点护盾）");
            }
        }

        // ③ 把“额外伤害”和“本体伤害”拆开：防御 / 减伤只作用于本体部分。
        double extraPart = Math.Clamp(context.ExtraDamage, -damage, damage);
        double basePart = damage - extraPart;
        double absorbedFromBase = Math.Min(absorbed, basePart);
        double baseLeft = basePart - absorbedFromBase;
        double extraLeft = extraPart - Math.Max(0.0, absorbed - absorbedFromBase);
        remaining = baseLeft + extraLeft;

        // ④ 防御：只减“攻击”类伤害，1 点防御减 1 点伤害。
        if (kind == DamageKind.Attack && remaining > 0.0)
        {
            double defense = Math.Max(0.0, target.Defense);
            double baseAfter = Math.Max(0.0, baseLeft - defense);
            double totalAfter = Math.Max(0.0, remaining - defense);
            double extraAfter = totalAfter - baseAfter;
            baseLeft = baseAfter;
            extraLeft = extraAfter;
            remaining = totalAfter;
        }

        // ⑤ 免疫（伤害减免）：只乘本体部分，额外伤害不参与减伤。
        if (kind == DamageKind.Attack && remaining > 0.0)
        {
            double multiplier = 1.0;
            bool any = false;
            foreach (DamageReductionRule rule in GetDamageReductions(world, target, type, subtype))
            {
                multiplier *= rule.Multiplier;
                any = true;
            }

            if (any)
            {
                remaining = Math.Max(0.0, baseLeft * multiplier) + extraLeft;
                if (remaining < 0.0)
                {
                    remaining = 0.0;
                }
            }
        }

        // ⑥ 扣血：生命值可以降到 0 以下；什么时候从战场移除由 BattleWorld 统一处理。
        if (remaining > 0.0)
        {
            target.Hp -= remaining;
        }

        double hpLost = Math.Max(0.0, hpBefore - target.Hp);

        // 作战记录：所有掉血都从这里走，所以这里记一条“生命 -x（现在 …），原因：…”。
        // 记录只在有战斗时才会真正写入（BattleRecorder 内部判断），没开战斗时开销为 0。
        BattleRecorder.HpChanged(target, hpBefore, RecordReason(context, target));

        // ⑦ 掉血触发：通知身上带“被攻击 / 失去生命 / 生命减少”触发条件的通用技能。
        // 三个条件各自触发一次；同一次掉血可能同时满足多个（例：方块攻击既算被攻击、也算生命减少）。
        bool attacked = context.Source == DamageSource.Block && kind == DamageKind.Attack;
        bool loseLife = kind == DamageKind.LoseLife && hpLost > 0.0;
        bool lifeReduced = hpLost > 0.0;
        world.NotifyDamageTriggers(target, attacked, loseLife, lifeReduced, context.Attacker);

        return new DamageResult
        {
            Remaining = remaining,
            Dodged = false,
            HpLost = hpLost,
            AbsorbedByShield = absorbed,
            HpBefore = hpBefore,
        };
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

    /// <summary>
    /// 充能闪避判定。成功会消耗一层充能、增加闪避次数，并给相连方块加护盾。
    /// </summary>
    public static bool TryChargeDodge(BattleWorld world, BallState ball, double damage)
    {
        if (damage <= 0.0 || !ball.HasSkill("dodge_charge"))
        {
            return false;
        }

        if (!world.Rules.DodgeChargeSkills.TryGetValue("dodge_charge", out DodgeChargeRule? rule))
        {
            return false;
        }

        if (ball.ChargeDodgeTimes >= rule.MaxTimes || ball.ChargeCount < 1)
        {
            return false;
        }

        if (world.Random.NextDouble() >= rule.Chance)
        {
            return false;
        }

        ball.ChargeCount -= 1;
        ball.ChargeDodgeTimes += 1;
        GrantChargeShield(world, ball);
        return true;
    }

    /// <summary>
    /// 闪避成功后，给一个“直接相连”的方块加护盾（没有直接相连的方块就不给）。
    /// P2 还没有绳索/电极连接系统，所以连接距离由 BattleWorld.ConnectionDistanceProvider 提供：
    /// 返回 1 表示直接相连；没有接这个回调时视为完全不连。
    /// </summary>
    public static BallState? GrantChargeShield(BattleWorld world, BallState ball)
    {
        if (!ball.HasSkill("dodge_charge"))
        {
            return null;
        }

        if (!world.Rules.DodgeChargeSkills.TryGetValue("dodge_charge", out DodgeChargeRule? rule))
        {
            return null;
        }

        if (rule.Shield <= 0.0)
        {
            return null;
        }

        var candidates = new List<BallState>();
        foreach (BallState other in world.Balls)
        {
            if (ReferenceEquals(other, ball))
            {
                continue;
            }

            // P2-4a 起优先用绳子系统算出的连接距离（距离 1 = 直接相连）；
            // 保留 ConnectionDistanceProvider 作为旧测试 / 还没接绳索场景的兜底。
            int? ropeDistance = RopeSystem.ConnectionDistance(ball, other);
            int distance = ropeDistance ?? world.ConnectionDistanceProvider?.Invoke(ball, other) ?? -1;
            if (distance == 1)
            {
                candidates.Add(other);
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        int index = (int)(world.Random.NextDouble() * candidates.Count);
        if (index >= candidates.Count)
        {
            index = candidates.Count - 1;
        }

        if (index < 0)
        {
            index = 0;
        }

        BallState shieldTarget = candidates[index];
        shieldTarget.Shield += rule.Shield;
        BattleRecorder.Event($"{shieldTarget.Name} 获得护盾 {BattleRecorder.Number(rule.Shield)} 点（现在 {BattleRecorder.Number(shieldTarget.Shield)} 点）");
        return shieldTarget;
    }

    /// <summary>
    /// 护盾能不能挡这种伤害：攻击类能挡；其它类型只有特殊效果带 shield_blocks_all 才能挡。
    /// </summary>
    public static bool ShieldBlocksDamage(BattleWorld world, BallState ball, DamageKind kind)
    {
        if (kind == DamageKind.Attack)
        {
            return true;
        }

        foreach (string effectId in ball.EffectIds)
        {
            if (world.Rules.ShieldBlocksAllEffects.Contains(effectId))
            {
                return true;
            }
        }

        return false;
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

    private static string OppositeDirection(string direction)
    {
        return direction switch
        {
            "right" => "left",
            "left" => "right",
            "down" => "up",
            _ => "down",
        };
    }
}
