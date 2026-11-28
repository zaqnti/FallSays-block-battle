using System;
using System.Collections.Generic;
using System.Globalization;

namespace BallGame.Core;

/// <summary>
/// 参数别名的运行时求值器：把技能配置.txt 的 parameter 别名算成具体数字 / 角度 / 方块。
///
/// 启动校验（ParameterTypes.ValidateParameter）只保证“写法合法”；
/// 真正在战斗里把别名算成值时由本类负责，对应 Python 版的
/// resolve_target_selector / resolve_distance_to / resolve_number_source / resolve_alias。
///
/// 支持四种参数类型：
///   target_selector —— 选一个方块（自己 / 当前目标 / 最近 / 最远 / 血量最低 / 血量最高）；
///   distance_to     —— 自己到某个方块中心的直线距离（像素）；
///   number_source   —— 读方块身上的数字（生命 / 速度 / 攻击 / 防御 / 基础大小…）；
///   angle_source    —— 算一个方向角（度，0 = 正右、90 = 正下、-90 = 正上、180 = 正左）。
///
/// 查不到、算不出时返回调用方给的 fallback，绝不让战斗崩掉。
/// </summary>
public static class SkillValueResolver
{
    /// <summary>参数类型的正式 id（与 Domain/ParameterTypes.cs 的常量一致）。</summary>
    public const string TargetSelectorType = "target_selector";
    public const string DistanceToType = "distance_to";
    public const string NumberSourceType = "number_source";
    public const string AngleSourceType = "angle_source";

    /// <summary>目标引用的固定写法（与 Domain/ParameterTypes.cs 一致）。</summary>
    private const string TargetReferenceSelf = "self";
    private const string TargetReferenceTarget = "target";

    /// <summary>
    /// 读一个“数字参数”：可以是数字、数字字符串，也可以是一个数字类参数别名
    /// （number_source / distance_to）。
    /// </summary>
    public static double ResolveNumber(
        BattleWorld world,
        BallState owner,
        BallState? target,
        IReadOnlyDictionary<string, object?>? parameters,
        string key,
        double fallback)
    {
        if (parameters is null || !parameters.TryGetValue(key, out object? raw) || raw is null)
        {
            return fallback;
        }

        double? direct = ToNumber(raw);
        if (direct is not null)
        {
            return direct.Value;
        }

        if (raw is string text && TryGetAlias(world, text, out ParameterAliasRule? alias) && alias is not null)
        {
            double? resolved = EvaluateNumberAlias(world, owner, target, alias);
            return resolved ?? fallback;
        }

        return fallback;
    }

    /// <summary>
    /// 读一个“角度参数”：可以是数字（度）、数字字符串，也可以是一个 angle_source 参数别名。
    /// </summary>
    public static double ResolveAngleDegrees(
        BattleWorld world,
        BallState owner,
        BallState? target,
        IReadOnlyDictionary<string, object?>? parameters,
        string key,
        double fallback)
    {
        if (parameters is null || !parameters.TryGetValue(key, out object? raw) || raw is null)
        {
            return fallback;
        }

        double? direct = ToNumber(raw);
        if (direct is not null)
        {
            return direct.Value;
        }

        if (raw is string text)
        {
            if (TryGetAlias(world, text, out ParameterAliasRule? alias) && alias is not null && alias.Type == AngleSourceType)
            {
                string choiceAlias = ReadText(alias.Params, "angle", "move_dir");
                return AngleChoiceDegrees(world, owner, target, choiceAlias, alias.Params) ?? fallback;
            }

            // 也可以不写别名，直接把枚举值写进方向参数：
            //   angle: move_dir / move_dir_opposite / up / down / left / right
            return AngleChoiceDegrees(world, owner, target, text, EmptyParams) ?? fallback;
        }

        return fallback;
    }

    /// <summary>
    /// 把效果参数里的“目标”解析成一个具体方块。
    ///   null / 空 → 返回 defaultChoice 对应的方块；
    ///   自己 / 目标 → 施术者 / 传入的当前目标；
    ///   参数别名 / 复合参数 { type: target_selector, { ... } } → 按规则选目标。
    /// 选不到时返回 null，由调用方回退到施术者自己。
    /// </summary>
    public static BallState? ResolveEffectTarget(
        BattleWorld world,
        BallState owner,
        BallState? currentTarget,
        IReadOnlyDictionary<string, object?>? parameters,
        string defaultChoice)
    {
        if (parameters is null || !parameters.TryGetValue("目标", out object? raw) || raw is null)
        {
            return defaultChoice == "目标" && currentTarget is not null ? currentTarget : owner;
        }

        return ResolveTargetReference(world, owner, currentTarget, raw);
    }

    /// <summary>
    /// 把 target_ref 字段的值解析成一个方块：
    ///   字符串 self / target 或参数别名；复合参数（字典）则直接当 target_selector 规则用。
    /// </summary>
    public static BallState? ResolveTargetReference(
        BattleWorld world,
        BallState owner,
        BallState? currentTarget,
        object? raw)
    {
        if (raw is IDictionary<string, object?> inlineDefinition)
        {
            return ResolveTargetSelector(world, owner, currentTarget, InlineParams(inlineDefinition));
        }

        string? text = raw as string;
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (text == TargetReferenceSelf || text == "自己")
        {
            return owner;
        }

        if (text == TargetReferenceTarget || text == "目标")
        {
            return currentTarget;
        }

        if (TryGetAlias(world, text, out ParameterAliasRule? alias)
            && alias is not null
            && alias.Type == TargetSelectorType)
        {
            return ResolveTargetSelector(world, owner, currentTarget, alias.Params);
        }

        return null;
    }

    /// <summary>按 mode / team / max_distance 从场上活着方块里选一个；选不到返回 null。</summary>
    public static BallState? ResolveTargetSelector(
        BattleWorld world,
        BallState owner,
        BallState? currentTarget,
        IReadOnlyDictionary<string, object?> parameters)
    {
        string mode = ReadText(parameters, "mode", "self");
        if (mode == "self")
        {
            return owner;
        }

        if (mode == "target")
        {
            return currentTarget;
        }

        string team = ReadText(parameters, "team", "any");
        double maxDistance = ReadNumber(parameters, "max_distance", 0.0);

        BallState? best = null;
        double bestScore = 0.0;
        foreach (BallState candidate in world.Balls)
        {
            if (!candidate.IsAlive || ReferenceEquals(candidate, owner) || !TeamMatches(owner, candidate, team))
            {
                continue;
            }

            double distance = DistanceBetween(owner, candidate);
            if (maxDistance > 0.0 && distance > maxDistance)
            {
                continue;
            }

            // 分数越大越优先：最近 = 距离取负；最远 = 距离；血量最低 = 血量取负；血量最高 = 血量。
            double score = mode switch
            {
                "farthest" => distance,
                "lowest_hp" => -candidate.Hp,
                "highest_hp" => candidate.Hp,
                _ => -distance,
            };
            if (best is null || score > bestScore)
            {
                best = candidate;
                bestScore = score;
            }
        }

        return best;
    }

    // ------------------------------------------------------------------
    // 内部实现
    // ------------------------------------------------------------------

    private static bool TryGetAlias(BattleWorld world, string name, out ParameterAliasRule? alias)
    {
        alias = null;
        if (!world.Rules.ParameterAliases.TryGetValue(name, out ParameterAliasRule? found))
        {
            return false;
        }

        alias = found;
        return true;
    }

    private static double? EvaluateNumberAlias(
        BattleWorld world,
        BallState owner,
        BallState? target,
        ParameterAliasRule alias)
    {
        return alias.Type switch
        {
            NumberSourceType => NumberSourceValue(world, owner, target, alias.Params),
            DistanceToType => DistanceToValue(world, owner, target, alias.Params),
            _ => null,
        };
    }

    /// <summary>
    /// 把 angle_source 的枚举值算成角度（度）：
    ///   move_dir / move_dir_opposite / toward（指向 target）/ up / down / left / right。
    /// 未知枚举返回 null。
    /// </summary>
    private static double? AngleChoiceDegrees(
        BattleWorld world,
        BallState owner,
        BallState? target,
        string choice,
        IReadOnlyDictionary<string, object?> parameters)
    {
        switch (choice)
        {
            case "move_dir":
                return MoveDirectionDegrees(owner);
            case "move_dir_opposite":
                return NormalizeDegrees(MoveDirectionDegrees(owner) + 180.0);
            case "toward":
            {
                BallState? subject = ResolveTargetReference(
                    world, owner, target, parameters.GetValueOrDefault("target"));
                if (subject is null || ReferenceEquals(subject, owner))
                {
                    return MoveDirectionDegrees(owner);
                }

                return Math.Atan2(subject.CenterY - owner.CenterY, subject.CenterX - owner.CenterX)
                       * 180.0 / Math.PI;
            }

            case "up":
                return -90.0;
            case "down":
                return 90.0;
            case "left":
                return 180.0;
            case "right":
                return 0.0;
            default:
                return null;
        }
    }

    private static readonly Dictionary<string, object?> EmptyParams = new();

    /// <summary>读方块身上的一个数字（number_source）。</summary>
    private static double? NumberSourceValue(
        BattleWorld world,
        BallState owner,
        BallState? target,
        IReadOnlyDictionary<string, object?> parameters)
    {
        string value = ReadText(parameters, "value", "current_max_hp");
        BallState subject = ResolveTargetReference(world, owner, target, parameters.GetValueOrDefault("target"))
                            ?? owner;
        return value switch
        {
            "initial_max_hp" => subject.InitialMaxHp,
            "current_max_hp" => subject.MaxHp,
            "current_hp" => subject.Hp,
            "current_speed" => subject.Speed,
            "attack" => subject.Attack,
            "current_attack" => ValueMath.CurrentAttackValue(subject, world.Rules),
            "current_defense" => subject.Defense,
            // 基础大小 = 该方块当前状态撞一个 0 速度普通方块（质量 100）时会受到的力：
            //   我方受力 = 质量 × 速度 ÷ (质量 + 100)。
            // 普通方块（质量 100、巡航速度 200）→ 100；和碰撞标定锚点一致。
            "basis_force" => subject.Speed * subject.Mass / (subject.Mass + 100.0),
            _ => null,
        };
    }

    /// <summary>自己中心到目标中心的直线距离（distance_to）；选不到目标按 0。</summary>
    private static double? DistanceToValue(
        BattleWorld world,
        BallState owner,
        BallState? target,
        IReadOnlyDictionary<string, object?> parameters)
    {
        BallState? subject = ResolveTargetReference(world, owner, target, parameters.GetValueOrDefault("target"));
        return subject is null ? 0.0 : DistanceBetween(owner, subject);
    }

    private static bool TeamMatches(BallState owner, BallState candidate, string team)
    {
        if (team == "any")
        {
            return true;
        }

        if (team == "ally")
        {
            return owner.Team is not null && candidate.Team == owner.Team;
        }

        if (team == "enemy")
        {
            return owner.Team is null ? !ReferenceEquals(candidate, owner) : candidate.Team != owner.Team;
        }

        return true;
    }

    private static double DistanceBetween(BallState left, BallState right)
    {
        double dx = left.CenterX - right.CenterX;
        double dy = left.CenterY - right.CenterY;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private static double MoveDirectionDegrees(BallState ball)
    {
        if (Math.Sqrt(ball.Vx * ball.Vx + ball.Vy * ball.Vy) <= 0.001)
        {
            return 0.0;
        }

        return Math.Atan2(ball.Vy, ball.Vx) * 180.0 / Math.PI;
    }

    private static double NormalizeDegrees(double degrees)
    {
        while (degrees > 180.0)
        {
            degrees -= 360.0;
        }

        while (degrees <= -180.0)
        {
            degrees += 360.0;
        }

        return degrees;
    }

    private static double? ToNumber(object raw)
    {
        switch (raw)
        {
            case double number:
                return number;
            case long integer:
                return integer;
            case int integer2:
                return integer2;
            case string text:
                return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
                    ? parsed
                    : null;
            default:
                return null;
        }
    }

    private static string ReadText(IReadOnlyDictionary<string, object?> parameters, string key, string fallback)
    {
        if (!parameters.TryGetValue(key, out object? raw) || raw is null)
        {
            return fallback;
        }

        return raw as string ?? raw.ToString() ?? fallback;
    }

    private static double ReadNumber(IReadOnlyDictionary<string, object?> parameters, string key, double fallback)
    {
        if (!parameters.TryGetValue(key, out object? raw) || raw is null)
        {
            return fallback;
        }

        return ToNumber(raw) ?? fallback;
    }

    /// <summary>复合参数 { type: ..., params: ... } 里取 params；兼容中文键「参数」。</summary>
    private static Dictionary<string, object?> InlineParams(IDictionary<string, object?> definition)
    {
        if (definition.TryGetValue("params", out object? raw) && raw is IDictionary<string, object?> paramsDict)
        {
            return new Dictionary<string, object?>(paramsDict);
        }

        if (definition.TryGetValue("参数", out object? rawChinese) && rawChinese is IDictionary<string, object?> chineseParams)
        {
            return new Dictionary<string, object?>(chineseParams);
        }

        return new Dictionary<string, object?>();
    }
}
