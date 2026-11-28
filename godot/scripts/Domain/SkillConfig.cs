// SkillConfig.cs —— 技能配置的“字段字典 + 映射 + 校验”常量与函数。
//
// 对应 Python 版 skill_loader.py 里的：
//     CONDITION_TYPES / EFFECT_TYPES / SPECIAL_TYPES / PARAM_MAPS
//     TARGET_VALUES / POLE_VALUES / BALL_CONDITION_VALUES
//     DAMAGE_TYPE_VALUES / DAMAGE_KIND_VALUES / DAMAGE_SOURCE_VALUES
//     NUMERIC_EFFECT_PARAM_KEYS / NUMERIC_PARAMETER_TYPES
//     map_type() / map_params() / _check_quoted_values()
//
// 数据必须与 Python 版逐条一致（启动对拍会整张表对比），下面的中文注释只是给
// 玩家/维护者看的说明，判断逻辑一律以字典内容为准。
//
// 这一层只做“英文写法 → 内部中文类型/参数名”的映射和值校验；
// “技能能不能用、有没有写漏”由后面的 SkillBuilder 负责。

using System.Collections.Generic;
using System.Linq;

namespace BallGame.Domain;

/// <summary>技能配置文本里允许的英文写法 → 内部中文名字的映射表。</summary>
public static class SkillConfig
{
    // ---------- 触发条件：英文写法 → 内部中文类型 ----------
    public static readonly Dictionary<string, string> ConditionTypes = new()
    {
        ["wait"] = "等待", ["等待"] = "等待",
        ["collision"] = "碰撞", ["碰撞"] = "碰撞",
        ["wall"] = "撞墙", ["wall_hit"] = "撞墙", ["撞墙"] = "撞墙",
        ["same_team_collision"] = "同队碰撞", ["同队碰撞"] = "同队碰撞",
        ["hit"] = "被攻击", ["attacked"] = "被攻击",
        ["受击"] = "被攻击", ["被攻击"] = "被攻击",
        ["lose_life"] = "失去生命", ["life_loss"] = "失去生命",
        ["失去生命"] = "失去生命", ["失去生命(时)"] = "失去生命",
        ["life_reduce"] = "生命减少", ["reduce_life"] = "生命减少",
        ["life_reduced"] = "生命减少", ["生命减少"] = "生命减少",
        ["生命减少(时)"] = "生命减少",
        ["create"] = "创建", ["创建"] = "创建",
        ["charge_ball"] = "接球", ["接球"] = "接球",
        ["charge_full"] = "充满", ["充满"] = "充满",
        ["after_produce"] = "产球后", ["产球后"] = "产球后",
        ["faction_count"] = "阵营数量", ["阵营数量"] = "阵营数量",
        ["burn_ready"] = "烧伤达标", ["烧伤达标"] = "烧伤达标",
    };

    // ---------- 效果：英文写法 → 内部中文类型 ----------
    public static readonly Dictionary<string, string> EffectTypes = new()
    {
        ["freeze"] = "冰冻", ["冰冻"] = "冰冻",
        ["extend_freeze"] = "延长冰冻", ["延长冰冻"] = "延长冰冻",
        ["burn"] = "烧伤", ["烧伤"] = "烧伤",
        ["plant_fire"] = "种火", ["种火"] = "种火",
        ["flame_upgrade"] = "烈焰升级", ["烈焰升级"] = "烈焰升级",
        ["spawn_electrode"] = "生成电极", ["生成电极"] = "生成电极",
        ["produce_charge"] = "产生充能球", ["产生充能球"] = "产生充能球",
        ["dodge"] = "闪避", ["闪避"] = "闪避",
        ["grow"] = "长大", ["长大"] = "长大",
        ["faction_hp_bonus"] = "阵营增幅", ["阵营增幅"] = "阵营增幅",
        ["charge"] = "充能", ["充能"] = "充能",
        ["charge_boost"] = "充能加成", ["充能加成"] = "充能加成",
        ["electric_ball"] = "电球", ["电球"] = "电球",
        ["heal"] = "回复", ["回复"] = "回复",
        ["damage"] = "伤害", ["伤害"] = "伤害",
        ["apply_status"] = "施加状态", ["施加状态"] = "施加状态",
        ["apply_force"] = "施加力", ["施加力"] = "施加力",
    };

    // ---------- 特殊效果：英文写法 → 内部中文类型 ----------
    public static readonly Dictionary<string, string> SpecialTypes = new()
    {
        ["bind"] = "绑定", ["绑定"] = "绑定",
    };

    // ---------- 每个内部类型允许的参数：英文/中文 → 内部中文参数名 ----------
    public static readonly Dictionary<string, Dictionary<string, string>> ParamMaps = new()
    {
        ["等待"] = new()
        {
            ["time"] = "时间", ["interval"] = "时间", ["时间"] = "时间",
        },
        ["碰撞"] = new() { ["target"] = "目标", ["目标"] = "目标" },
        ["撞墙"] = new(),
        ["同队碰撞"] = new() { ["target"] = "目标", ["目标"] = "目标" },
        ["受击"] = new()
        {
            ["chance"] = "概率", ["max_times"] = "最多次数", ["概率"] = "概率", ["最多次数"] = "最多次数",
        },
        ["创建"] = new(),
        ["接球"] = new() { ["condition"] = "条件", ["条件"] = "条件" },
        ["充满"] = new(),
        ["产球后"] = new() { ["chance"] = "概率", ["概率"] = "概率" },
        ["阵营数量"] = new()
        {
            ["count"] = "数量", ["pole"] = "极", ["数量"] = "数量", ["极"] = "极",
        },
        ["烧伤达标"] = new(),

        ["冰冻"] = new()
        {
            ["slow_seconds"] = "减速秒数", ["freeze_seconds"] = "冰冻秒数",
            ["减速秒数"] = "减速秒数", ["冰冻秒数"] = "冰冻秒数",
        },
        ["延长冰冻"] = new() { ["extend_seconds"] = "延长秒数", ["延长秒数"] = "延长秒数" },
        ["烧伤"] = new()
        {
            ["level"] = "目标等级", ["stacks"] = "目标层数",
            ["self_level"] = "自己等级", ["self_stacks"] = "自己层数",
            ["目标等级"] = "目标等级", ["目标层数"] = "目标层数",
            ["自己等级"] = "自己等级", ["自己层数"] = "自己层数",
        },
        ["种火"] = new()
        {
            ["enter_level"] = "进入等级", ["enter_stacks"] = "进入层数",
            ["texture"] = "贴图", ["size_ratio"] = "大小比例", ["duration"] = "持续时间",
            ["wall_radius_multiplier"] = "撞墙半径倍数",
            ["wall_duration_multiplier"] = "撞墙持续时间倍数",
            ["进入等级"] = "进入等级", ["进入层数"] = "进入层数", ["贴图"] = "贴图",
            ["大小比例"] = "大小比例", ["持续时间"] = "持续时间",
            ["撞墙半径倍数"] = "撞墙半径倍数", ["撞墙持续时间倍数"] = "撞墙持续时间倍数",
        },
        ["烈焰升级"] = new(),
        ["生成电极"] = new()
        {
            ["radius"] = "半径", ["faction_suffix"] = "阵营后缀",
            ["positive_block"] = "正极方块", ["negative_block"] = "负极方块",
            ["半径"] = "半径", ["阵营后缀"] = "阵营后缀",
            ["正极方块"] = "正极方块", ["负极方块"] = "负极方块",
        },
        ["产生充能球"] = new()
        {
            ["trigger_chance"] = "连锁概率", ["indirect_chance"] = "额外蓝球概率",
            ["yellow_max_distance"] = "黄球最远距离",
            ["连锁概率"] = "连锁概率", ["额外蓝球概率"] = "额外蓝球概率",
            ["黄球最远距离"] = "黄球最远距离",
        },
        ["闪避"] = new()
        {
            ["chance"] = "概率", ["max_times"] = "最多次数", ["shield"] = "护盾",
            ["概率"] = "概率", ["最多次数"] = "最多次数", ["护盾"] = "护盾",
        },
        ["长大"] = new()
        {
            ["chance"] = "概率", ["amount"] = "每次尺寸", ["times"] = "次数",
            ["child_speed_bonus"] = "分裂冲刺速度", ["child_speed_decay"] = "冲刺衰减",
            ["概率"] = "概率", ["每次尺寸"] = "每次尺寸", ["次数"] = "次数",
            ["分裂冲刺速度"] = "分裂冲刺速度", ["冲刺衰减"] = "冲刺衰减",
        },
        ["阵营增幅"] = new()
        {
            ["milestone_count"] = "触发数量", ["hp_bonus"] = "生命上限",
            ["触发数量"] = "触发数量", ["生命上限"] = "生命上限",
        },
        ["充能"] = new()
        {
            ["max_charge"] = "次数上限", ["pole_charge"] = "电荷",
            ["full_heal"] = "充满回血", ["block_id"] = "方块id",
            ["spawn_group_limit"] = "集团上限", ["spawn_faction_limit"] = "阵营上限",
            ["max_direct_negatives"] = "最多直接负极",
            ["negative_neg_limit"] = "负电荷上限",
            ["次数上限"] = "次数上限", ["电荷"] = "电荷", ["充满回血"] = "充满回血",
            ["方块id"] = "方块id", ["集团上限"] = "集团上限", ["阵营上限"] = "阵营上限",
            ["最多直接负极"] = "最多直接负极", ["负电荷上限"] = "负电荷上限",
        },
        ["充能加成"] = new() { ["duration"] = "持续时间", ["持续时间"] = "持续时间" },
        ["电球"] = new()
        {
            ["damage"] = "伤害", ["speed"] = "速度", ["homing_seconds"] = "追踪秒数",
            ["radius"] = "半径", ["heat_seconds"] = "连发惩罚秒数",
            ["heat_fail_chance"] = "连发失败概率",
            ["damage_type"] = "伤害类型", ["damage_kind"] = "伤害区分",
            ["damage_source"] = "伤害来源",
            ["伤害"] = "伤害", ["速度"] = "速度", ["追踪秒数"] = "追踪秒数",
            ["半径"] = "半径", ["连发惩罚秒数"] = "连发惩罚秒数",
            ["连发失败概率"] = "连发失败概率",
            ["伤害类型"] = "伤害类型", ["伤害区分"] = "伤害区分",
            ["伤害来源"] = "伤害来源",
        },
        ["回复"] = new()
        {
            ["amount"] = "回复量", ["target"] = "目标", ["回复量"] = "回复量", ["目标"] = "目标",
        },
        ["伤害"] = new()
        {
            ["amount"] = "伤害", ["target"] = "目标",
            ["damage_type"] = "伤害类型", ["damage_kind"] = "伤害区分",
            ["damage_source"] = "伤害来源",
            ["伤害"] = "伤害", ["目标"] = "目标",
            ["伤害类型"] = "伤害类型", ["伤害区分"] = "伤害区分",
            ["伤害来源"] = "伤害来源",
        },
        ["施加状态"] = new()
        {
            ["status"] = "状态", ["seconds"] = "秒数", ["状态"] = "状态", ["秒数"] = "秒数",
        },
        // 施加力：对目标沿某个方向施加一个力，力 / 方向都可以填变量别名。
        ["施加力"] = new()
        {
            ["amount"] = "力", ["force"] = "力", ["力"] = "力", ["大小"] = "力",
            ["angle"] = "方向", ["direction"] = "方向", ["方向"] = "方向", ["角度"] = "方向",
            ["target"] = "目标", ["目标"] = "目标",
        },
        ["绑定"] = new() { ["bind"] = "绑定", ["block"] = "绑定", ["绑定"] = "绑定" },
    };

    // ---------- 参数值里的固定写法 → 内部中文值 ----------
    public static readonly Dictionary<string, string> TargetValues = new()
    {
        ["self"] = "自己", ["自己"] = "自己",
        ["target"] = "目标", ["目标"] = "目标",
        ["enemy"] = "非队友", ["非队友"] = "非队友",
        ["ally"] = "队友", ["队友"] = "队友",
        ["frozen"] = "已冰冻", ["已冰冻"] = "已冰冻",
    };

    public static readonly Dictionary<string, string> PoleValues = new()
    {
        ["positive"] = "正极", ["negative"] = "负极", ["正极"] = "正极", ["负极"] = "负极",
    };

    public static readonly Dictionary<string, string> BallConditionValues = new()
    {
        ["after_boost"] = "加成中", ["receive"] = "收到球后",
        ["加成中"] = "加成中", ["收到球后"] = "收到球后",
    };

    // 伤害效果的可选参数：不写就用默认值（普通伤害 / 攻击 / 方块）。
    public static readonly Dictionary<string, string> DamageTypeValues = new()
    {
        ["normal"] = "普通", ["普通"] = "普通", ["普通伤害"] = "普通",
        ["fire"] = "火焰", ["火焰"] = "火焰", ["火焰伤害"] = "火焰",
        ["ice"] = "冰冻", ["freeze"] = "冰冻", ["冰冻"] = "冰冻", ["冰冻伤害"] = "冰冻",
        ["lightning"] = "雷电", ["electric"] = "雷电", ["雷电"] = "雷电", ["雷电伤害"] = "雷电",
    };

    public static readonly Dictionary<string, string> DamageKindValues = new()
    {
        ["attack"] = "攻击", ["攻击"] = "攻击",
        ["lose_life"] = "失去生命", ["life_loss"] = "失去生命",
        ["失去生命"] = "失去生命",
        ["life_reduce"] = "生命减少", ["reduce_life"] = "生命减少",
        ["life_reduced"] = "生命减少", ["生命减少"] = "生命减少",
    };

    public static readonly Dictionary<string, string> DamageSourceValues = new()
    {
        ["block"] = "方块", ["方块"] = "方块",
        ["other"] = "其他伤害", ["其他"] = "其他伤害", ["其他伤害"] = "其他伤害",
    };

    // 效果里这些参数必须写数字（或“数字类”的参数别名）：
    // 写了文字/目标类别名却当数字用，会在启动时报错，不会到战斗里悄悄退回默认值。
    public static readonly HashSet<string> NumericEffectParamKeys = new()
    {
        "回复量", "伤害", "减速秒数", "冰冻秒数", "目标等级", "目标层数", "秒数", "力",
    };

    // 能直接当数字用的参数类型（到目标的距离 / 数值来源）。
    public static readonly List<string> NumericParameterTypes = new()
    {
        ParameterTypes.DistanceTo,
        ParameterTypes.NumberSource,
    };

    private static readonly Dictionary<string, string> EmptyMapping = new();

    /// <summary>按名字取“类型映射表”，供对拍工具和启动校验共用。</summary>
    public static IReadOnlyDictionary<string, string> MappingByName(string name)
    {
        return name switch
        {
            "condition" => ConditionTypes,
            "effect" => EffectTypes,
            "special" => SpecialTypes,
            _ => throw new System.ArgumentException($"未知的类型映射表：{name}"),
        };
    }

    /// <summary>把英文/中文写法换成内部类型名；认不出来时抛 ParseError（带行号）。</summary>
    public static string MapType(
        object? value,
        IReadOnlyDictionary<string, string> mapping,
        string label,
        int line)
    {
        string? text = TextOf(value);
        if (text is null)
        {
            throw new ParseError(line, $"{label}类型必须是字符串");
        }

        if (!mapping.TryGetValue(text, out string? canonical))
        {
            throw new ParseError(line, $"{label}类型“{text}”不认识");
        }

        return canonical;
    }

    /// <summary>把参数名/参数值换成内部中文名（例如 time → 时间、self → 自己）。</summary>
    public static Dictionary<string, object?> MapParams(
        string canonicalType,
        Dictionary<string, object?> parameters,
        string label,
        int line)
    {
        IReadOnlyDictionary<string, string> mapping =
            ParamMaps.TryGetValue(canonicalType, out Dictionary<string, string>? found)
                ? found
                : EmptyMapping;

        var result = new Dictionary<string, object?>();
        foreach (KeyValuePair<string, object?> pair in parameters)
        {
            if (!mapping.TryGetValue(pair.Key, out string? canonicalKey))
            {
                throw new ParseError(line, $"{label}“{canonicalType}”的参数“{pair.Key}”不认识");
            }

            object? value = pair.Value;
            string? text = TextOf(value);
            if (text is not null)
            {
                value = canonicalKey switch
                {
                    "目标" => Lookup(TargetValues, text),
                    "极" => Lookup(PoleValues, text),
                    "条件" => Lookup(BallConditionValues, text),
                    "伤害类型" => Lookup(DamageTypeValues, text),
                    "伤害区分" => Lookup(DamageKindValues, text),
                    "伤害来源" => Lookup(DamageSourceValues, text),
                    _ => value,
                };
            }

            result[canonicalKey] = value;
        }

        return result;
    }

    /// <summary>
    /// 英文变量/枚举值不允许加引号；中文加引号才是字符串。
    /// 错误文字进“启动错误列表”，玩家能在游戏里看到。
    /// </summary>
    public static void CheckQuotedValues(object? value, string label, int line, List<string> errors)
    {
        if (value is QuotedString quoted)
        {
            if (quoted.IsAscii)
            {
                errors.Add($"{label}（第 {line} 行）：英文变量/枚举值不要加引号“{quoted.Value}”。");
            }

            return;
        }

        if (value is List<object?> list)
        {
            foreach (object? item in list)
            {
                CheckQuotedValues(item, label, line, errors);
            }
        }
        else if (value is Dictionary<string, object?> dictionary)
        {
            foreach (object? item in dictionary.Values)
            {
                CheckQuotedValues(item, label, line, errors);
            }
        }
    }

    /// <summary>取字符串值：裸写字符串和 QuotedString 都算；其他类型返回 null。</summary>
    private static string? TextOf(object? value)
    {
        return value switch
        {
            string text => text,
            QuotedString quoted => quoted.Value,
            _ => null,
        };
    }

    /// <summary>查固定值表；查不到就原样返回（对应 Python 的 dict.get(value, value)）。</summary>
    private static object Lookup(IReadOnlyDictionary<string, string> mapping, string text)
    {
        return mapping.TryGetValue(text, out string? canonical) ? canonical : text;
    }
}
