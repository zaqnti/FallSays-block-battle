// ParameterTypes.cs —— 复杂参数的“类型模板”和“参数别名”解析（C# 版），
// 对应 Python 版根目录的 parameter_types.py。
//
// 迁移范围（P1 数据层切片 2）：
//     · 参数类型登记表 PARAMETER_TYPES（显示名 / 说明 / 字段模板 / 可选值 / 默认值 / 数字上下限）；
//     · 参数类型别名、目标引用固定值、伤害集合的“全集 → 可排除项”包含关系；
//     · 启动校验 validate_parameter（字段名校验、可选值校验、数字范围校验、默认值补齐、伤害集合校验）。
//
// 不在本文件搬的部分：resolve_target_selector / resolve_distance_to / resolve_number_source /
// resolve_damage_set / resolve_alias 等“运行时解析”函数。它们要读方块数据、当前目标、生命值、
// 当前攻击力（还要从主程序注册攻击力算法），属于 P2 战斗切片的依赖，按迁移协议留到 P2 再搬。
// 所以本文件只保证“数据和启动校验”与 Python 版逐条一致，由 tools/p1_verify.py 对拍验证。
//
// 技能配置里不直接写复杂逻辑，而是写一个参数别名，例如：
//     parameter: self_target, {
//         type: target_selector,
//         { mode: self }
//     }
// 然后在效果里写：
//     effect: { type: heal, { amount: 6, target: self_target } }
// 运行时由解析函数把 self_target 解析成具体的目标方块；英文变量不加引号，中文文字才加引号。
// 以后要加新的复杂参数类型，就在 TypeTable 里登记；配置文件只能使用这里登记过的类型、字段和可选值。

using System;
using System.Collections.Generic;
using System.Globalization;

namespace BallGame.Domain;

/// <summary>参数类型里的一个字段（对应 Python 版 PARAMETER_TYPES 里 fields 的子项）。</summary>
public sealed class ParameterFieldSpec
{
    /// <summary>字段种类："choice"（固定可选值）/ "number"（数字）/ "target_ref"（目标引用）。</summary>
    public string Kind { get; init; } = "choice";

    /// <summary>配置文件里允许写的字段名（第一个是正式名，其余是别名）。</summary>
    public string[] Aliases { get; init; } = Array.Empty<string>();

    /// <summary>固定可选值表：配置里写的文字 → 规范化后的英文值；非 choice 字段为 null。</summary>
    public Dictionary<string, string>? Choices { get; init; }

    /// <summary>配置没写这个字段时补上的默认值（与 Python 版一致：可能是字符串或数字）。</summary>
    public object? Default { get; init; }

    /// <summary>数字字段的最小值；null 表示不限。</summary>
    public double? Min { get; init; }

    /// <summary>数字字段的最大值；null 表示不限。</summary>
    public double? Max { get; init; }
}

/// <summary>一种复杂参数类型的登记信息（对应 Python 版 PARAMETER_TYPES 的一项）。</summary>
public sealed class ParameterTypeSpec
{
    /// <summary>中文显示名（报错时用）。</summary>
    public required string DisplayName { get; init; }

    /// <summary>中文说明（给编辑器和报错提示用）。</summary>
    public required string Description { get; init; }

    /// <summary>字段模板：字段正式名 → 字段规则。顺序与 Python 版一致（报错时按这个顺序补默认值）。</summary>
    public required Dictionary<string, ParameterFieldSpec> Fields { get; init; }

    /// <summary>额外校验函数（目前只有“伤害集合”用它校验“排除项必须属于全集”）。</summary>
    public Action<Dictionary<string, object?>, List<string>>? Validate { get; init; }
}

/// <summary>validate_parameter 的返回结果（对应 Python 版的 (正式类型 id, 规范化参数, 错误列表)）。</summary>
public sealed record ValidateParameterResult(
    string? CanonicalType,
    Dictionary<string, object?> Parameters,
    List<string> Errors);

/// <summary>
/// 复杂参数的登记表 + 启动校验。数据与校验规则必须与 Python 版 parameter_types.py 逐条一致。
/// </summary>
public static class ParameterTypes
{
    // ---------- 五种参数类型的正式 id ----------
    public const string TargetSelector = "target_selector";
    public const string DistanceTo = "distance_to";
    public const string NumberSource = "number_source";
    public const string AngleSource = "angle_source";
    public const string DamageSet = "damage_set";

    /// <summary>参数类型别名：配置文件里写中文类型名也可以。</summary>
    public static readonly Dictionary<string, string> Aliases = new()
    {
        ["target_selector"] = TargetSelector,
        ["选择目标"] = TargetSelector,
        ["distance_to"] = DistanceTo,
        ["target_distance"] = DistanceTo,
        ["到目标的距离"] = DistanceTo,
        ["距离"] = DistanceTo,
        ["number_source"] = NumberSource,
        ["value_source"] = NumberSource,
        ["数值来源"] = NumberSource,
        ["数值"] = NumberSource,
        ["angle_source"] = AngleSource,
        ["方向来源"] = AngleSource,
        ["角度来源"] = AngleSource,
        ["角度"] = AngleSource,
        ["damage_set"] = DamageSet,
        ["伤害集合"] = DamageSet,
        ["伤害补集"] = DamageSet,
        ["全集减子集"] = DamageSet,
    };

    // distance_to / number_source 的 target 字段除了填别的参数别名，还可以直接填这两个固定值：
    //   self   = 自己（施放技能的这个方块）
    //   target = 当前目标（触发条件带过来的那个方块）
    public const string TargetReferenceSelf = "self";
    public const string TargetReferenceTarget = "target";

    /// <summary>target 字段允许写的固定值（含中文别名）→ 规范化后的固定值。</summary>
    public static readonly Dictionary<string, string> TargetReferenceValues = new()
    {
        ["self"] = TargetReferenceSelf,
        ["自己"] = TargetReferenceSelf,
        ["自身"] = TargetReferenceSelf,
        ["target"] = TargetReferenceTarget,
        ["目标"] = TargetReferenceTarget,
        ["当前目标"] = TargetReferenceTarget,
    };

    // ---------- 伤害集合（全集减排除项） ----------
    // 全集 / 排除项都用游戏里的中文正式值，和主程序 DAMAGE_KIND_* / DAMAGE_TYPE_* / DAMAGE_SUBTYPE_* 保持一致。
    public const string DamageUniverseAttack = "攻击";
    public const string DamageUniverseLoseLife = "失去生命";
    public const string DamageUniverseReduceLife = "生命减少";

    public const string DamageExcludeNormal = "普通";
    public const string DamageExcludeFire = "火焰";
    public const string DamageExcludeIce = "冰冻";
    public const string DamageExcludeLightning = "雷电";
    public const string DamageExcludeCollision = "碰撞";

    /// <summary>
    /// 包含关系：全集 → 这个全集里能写的排除项（排除项必须是全集的子集）。
    /// 普通 / 火焰 / 冰冻 / 雷电 是“攻击”类伤害的类型，只能从“攻击”里排除；
    /// 碰撞 是“由碰撞造成”的子类型，攻击 / 失去生命 / 生命减少 的伤害都可能是碰撞造成的，
    /// 所以三个全集都能排除它。
    /// </summary>
    public static readonly Dictionary<string, string[]> DamageSetContains = new()
    {
        [DamageUniverseAttack] = new[]
        {
            DamageExcludeNormal, DamageExcludeFire, DamageExcludeIce,
            DamageExcludeLightning, DamageExcludeCollision,
        },
        [DamageUniverseLoseLife] = new[] { DamageExcludeCollision },
        [DamageUniverseReduceLife] = new[] { DamageExcludeCollision },
    };

    /// <summary>参数类型登记表：正式类型 id → 登记信息。顺序与 Python 版一致，方便对照维护。</summary>
    public static readonly Dictionary<string, ParameterTypeSpec> Types = BuildTypes();

    // ======================================================================
    // 对外查询与校验
    // ======================================================================

    /// <summary>
    /// 把配置里的类型名（英文或中文别名）转成登记表里的正式类型 id；不是字符串时返回 null
    /// （对应 Python 版 resolve_parameter_type）。
    /// </summary>
    public static string? ResolveParameterTypeName(object? typeId)
    {
        if (typeId is not string text)
        {
            return null;
        }

        return Aliases.TryGetValue(text, out string? canonical) ? canonical : text;
    }

    /// <summary>
    /// 列出某个参数类型里“填别的目标参数别名”的那些字段名（给启动校验用，对应 Python 版 target_reference_fields）。
    /// </summary>
    public static List<string> TargetReferenceFields(object? typeId)
    {
        var result = new List<string>();
        if (typeId is not string text || !Types.TryGetValue(text, out ParameterTypeSpec? spec))
        {
            return result;
        }

        foreach (KeyValuePair<string, ParameterFieldSpec> field in spec.Fields)
        {
            if (field.Value.Kind == "target_ref")
            {
                result.Add(field.Key);
            }
        }

        return result;
    }

    /// <summary>
    /// 校验一个参数别名定义，返回（正式类型 id, 规范化参数, 错误列表），对应 Python 版 validate_parameter。
    ///
    /// 参数里的字段名和可选值都必须是 Types 里登记过的；没有写的字段用模板里的默认值补上。
    /// </summary>
    public static ValidateParameterResult ValidateParameter(object? typeId, object? parameters)
    {
        var errors = new List<string>();
        string? canonicalType = ResolveParameterTypeName(typeId);
        if (canonicalType is null || !Types.TryGetValue(canonicalType, out ParameterTypeSpec? spec))
        {
            return new ValidateParameterResult(
                null,
                new Dictionary<string, object?>(),
                new List<string> { $"参数类型“{Describe(typeId)}”没有在主程序登记。" });
        }

        if (parameters is not IDictionary<string, object?> rawParameters)
        {
            return new ValidateParameterResult(
                canonicalType,
                new Dictionary<string, object?>(),
                new List<string> { "参数必须写成 { ... }。" });
        }

        var canonical = new Dictionary<string, object?>();
        foreach (KeyValuePair<string, object?> pair in rawParameters)
        {
            string rawKey = pair.Key;
            object? rawValue = pair.Value;

            string? fieldName = null;
            ParameterFieldSpec? fieldSpec = null;
            foreach (KeyValuePair<string, ParameterFieldSpec> field in spec.Fields)
            {
                if (rawKey == field.Key || Array.IndexOf(field.Value.Aliases, rawKey) >= 0)
                {
                    fieldName = field.Key;
                    fieldSpec = field.Value;
                    break;
                }
            }

            if (fieldName is null || fieldSpec is null)
            {
                errors.Add($"参数类型“{spec.DisplayName}”不认识字段“{rawKey}”。");
                continue;
            }

            if (canonical.ContainsKey(fieldName))
            {
                errors.Add($"参数类型“{spec.DisplayName}”的字段“{fieldName}”写重复了。");
                continue;
            }

            switch (fieldSpec.Kind)
            {
                case "number":
                    // 与 Python 版一致：布尔值不算数字（Python 里 bool 虽是 int 子类，但这里明确排除）。
                    if (rawValue is bool || rawValue is not (int or long or double or float or decimal))
                    {
                        errors.Add($"参数类型“{spec.DisplayName}”的字段“{fieldName}”必须填数字。");
                        continue;
                    }

                    double number = Convert.ToDouble(rawValue, CultureInfo.InvariantCulture);
                    if (fieldSpec.Min.HasValue && number < fieldSpec.Min.Value)
                    {
                        errors.Add($"参数类型“{spec.DisplayName}”的字段“{fieldName}”不能小于 {FormatNumber(fieldSpec.Min.Value)}。");
                        continue;
                    }

                    if (fieldSpec.Max.HasValue && number > fieldSpec.Max.Value)
                    {
                        errors.Add($"参数类型“{spec.DisplayName}”的字段“{fieldName}”不能大于 {FormatNumber(fieldSpec.Max.Value)}。");
                        continue;
                    }

                    canonical[fieldName] = rawValue;
                    continue;

                case "target_ref":
                {
                    // 复合参数写法：用花括号把整个目标定义包起来，内容和 parameter 别名定义同构：
                    //   target: { type: target_selector, { mode: nearest, team: enemy } }
                    if (rawValue is IDictionary<string, object?> inlineDefinition)
                    {
                        object? inlineType = inlineDefinition.TryGetValue("type", out object? typeValue)
                            ? typeValue
                            : inlineDefinition.TryGetValue("类型", out object? typeValueChinese)
                                ? typeValueChinese
                                : null;
                        object? inlineParams = inlineDefinition.TryGetValue("params", out object? paramsValue)
                            ? paramsValue
                            : inlineDefinition.TryGetValue("参数", out object? paramsValueChinese)
                                ? paramsValueChinese
                                : null;
                        ValidateParameterResult inner = ValidateParameter(inlineType, inlineParams);
                        if (inner.Errors.Count > 0)
                        {
                            foreach (string message in inner.Errors)
                            {
                                errors.Add($"参数类型“{spec.DisplayName}”的字段“{fieldName}”：{message}");
                            }

                            continue;
                        }

                        if (inner.CanonicalType != TargetSelector)
                        {
                            errors.Add($"参数类型“{spec.DisplayName}”的字段“{fieldName}”的复合参数必须是 target_selector 类型。");
                            continue;
                        }

                        canonical[fieldName] = new Dictionary<string, object?>
                        {
                            ["type"] = inner.CanonicalType,
                            ["params"] = inner.Parameters,
                        };
                        continue;
                    }

                    // 直接写目标引用：可以写 self / target（自己 / 当前目标），也可以写另一个参数别名。
                    // 别名是否存在、是不是 target_selector 类型，要等整份文件都读完再查，
                    // 所以这里先原样存下来，由 skill_loader 做第二遍校验。
                    if (rawValue is not string targetText || targetText.Trim().Length == 0)
                    {
                        errors.Add($"参数类型“{spec.DisplayName}”的字段“{fieldName}”必须填目标参数别名、self/target，"
                                   + "或用花括号写复合参数 { type: target_selector, { ... } }。");
                        continue;
                    }

                    canonical[fieldName] = TargetReferenceValues.TryGetValue(targetText, out string? reference)
                        ? reference
                        : targetText;
                    continue;
                }

                default:
                {
                    if (rawValue is not string choiceText)
                    {
                        errors.Add($"参数类型“{spec.DisplayName}”的字段“{fieldName}”必须是可选文字。");
                        continue;
                    }

                    if (fieldSpec.Choices is null || !fieldSpec.Choices.TryGetValue(choiceText, out string? choice))
                    {
                        errors.Add(
                            $"参数类型“{spec.DisplayName}”的字段“{fieldName}”不能填“{choiceText}”；" +
                            $"可选值：{string.Join("、", fieldSpec.Choices!.Keys)}。");
                        continue;
                    }

                    canonical[fieldName] = choice;
                    continue;
                }
            }
        }

        // 没写的字段补默认值（顺序与 Python 版一致）
        foreach (KeyValuePair<string, ParameterFieldSpec> field in spec.Fields)
        {
            canonical.TryAdd(field.Key, field.Value.Default);
        }

        spec.Validate?.Invoke(canonical, errors);
        return new ValidateParameterResult(canonicalType, canonical, errors);
    }

    /// <summary>校验“全集”是否包含“排除项”；不包含就报中文错误（对应 Python 版 validate_damage_set）。</summary>
    private static void ValidateDamageSet(Dictionary<string, object?> canonical, List<string> errors)
    {
        string universe = canonical.TryGetValue("universe", out object? universeValue)
            ? universeValue as string ?? string.Empty
            : string.Empty;
        string exclude = canonical.TryGetValue("exclude", out object? excludeValue)
            ? excludeValue as string ?? string.Empty
            : string.Empty;
        if (exclude.Length == 0)
        {
            return;
        }

        string[] allowed = DamageSetContains.TryGetValue(universe, out string[]? allowedItems)
            ? allowedItems
            : Array.Empty<string>();
        if (Array.IndexOf(allowed, exclude) < 0)
        {
            string choices = allowed.Length == 0 ? "（没有可写的排除项）" : string.Join("、", allowed);
            errors.Add(
                $"参数类型“伤害集合”的排除项“{exclude}”不在全集“{universe}”里；" +
                $"这个全集只能写：{choices}。");
        }
    }

    // ======================================================================
    // 登记表内容（与 Python 版 PARAMETER_TYPES 一一对应）
    // ======================================================================

    private static Dictionary<string, ParameterTypeSpec> BuildTypes()
    {
        return new Dictionary<string, ParameterTypeSpec>
        {
            [TargetSelector] = new ParameterTypeSpec
            {
                DisplayName = "选择目标",
                Description = "按规则选择一个方块；可用于回复、伤害、冰冻、烧伤等效果的目标。",
                Fields = new Dictionary<string, ParameterFieldSpec>
                {
                    ["mode"] = new ParameterFieldSpec
                    {
                        Aliases = new[] { "mode", "target", "目标", "模式" },
                        Choices = new Dictionary<string, string>
                        {
                            ["self"] = "self", ["自身"] = "self",
                            ["target"] = "target", ["当前目标"] = "target",
                            ["nearest"] = "nearest", ["最近的方块"] = "nearest", ["最近"] = "nearest",
                            ["farthest"] = "farthest", ["最远的方块"] = "farthest", ["最远"] = "farthest",
                            ["lowest_hp"] = "lowest_hp", ["血量最低"] = "lowest_hp",
                            ["highest_hp"] = "highest_hp", ["血量最高"] = "highest_hp",
                        },
                        Default = "self",
                    },
                    ["team"] = new ParameterFieldSpec
                    {
                        Aliases = new[] { "team", "队伍", "阵营" },
                        Choices = new Dictionary<string, string>
                        {
                            ["any"] = "any", ["任意"] = "any",
                            ["enemy"] = "enemy", ["敌方"] = "enemy",
                            ["ally"] = "ally", ["友方"] = "ally",
                        },
                        Default = "any",
                    },
                    ["max_distance"] = new ParameterFieldSpec
                    {
                        Aliases = new[] { "max_distance", "最大距离", "距离" },
                        Kind = "number",
                        Default = 0,
                        Min = 0,
                    },
                },
            },
            [DistanceTo] = new ParameterTypeSpec
            {
                DisplayName = "到目标的距离",
                Description = "算出自己到某个目标方块的距离（像素，按两个方块中心算）；target 填目标参数别名。",
                Fields = new Dictionary<string, ParameterFieldSpec>
                {
                    ["target"] = new ParameterFieldSpec
                    {
                        Aliases = new[] { "target", "目标", "对象" },
                        Kind = "target_ref",
                        Default = TargetReferenceTarget,
                    },
                },
            },
            [NumberSource] = new ParameterTypeSpec
            {
                DisplayName = "数值来源",
                Description = "取某个方块身上的一个数字：初始/当前最大生命值、当前生命值、当前速度、"
                              + "初始/当前攻击力、当前防御、基础大小（撞 0 速度普通方块时施加的力）。",
                Fields = new Dictionary<string, ParameterFieldSpec>
                {
                    ["value"] = new ParameterFieldSpec
                    {
                        Aliases = new[] { "value", "值", "数值", "取值", "属性" },
                        Choices = new Dictionary<string, string>
                        {
                            ["initial_max_hp"] = "initial_max_hp",
                            ["初始最大生命值"] = "initial_max_hp",
                            ["current_max_hp"] = "current_max_hp",
                            ["当前最大生命值"] = "current_max_hp",
                            ["current_hp"] = "current_hp",
                            ["当前生命值"] = "current_hp",
                            ["当前生命"] = "current_hp",
                            ["current_speed"] = "current_speed",
                            ["当前速度"] = "current_speed",
                            ["attack"] = "attack", ["攻击力"] = "attack",
                            ["初始攻击力"] = "attack", ["攻击"] = "attack",
                            ["current_attack"] = "current_attack",
                            ["当前攻击力"] = "current_attack",
                            ["current_defense"] = "current_defense",
                            ["当前防御"] = "current_defense",
                            ["basis_force"] = "basis_force",
                            ["基础大小"] = "basis_force",
                            ["基础力"] = "basis_force",
                        },
                        Default = "current_max_hp",
                    },
                    ["target"] = new ParameterFieldSpec
                    {
                        Aliases = new[] { "target", "目标", "对象" },
                        Kind = "target_ref",
                        Default = TargetReferenceSelf,
                    },
                },
            },
            [AngleSource] = new ParameterTypeSpec
            {
                DisplayName = "角度来源",
                Description = "算出一个方向（角度，单位度，0 = 正右、90 = 正下）：移动方向 / 反移动方向 / "
                              + "指向某个目标 / 正上正下正左正右。",
                Fields = new Dictionary<string, ParameterFieldSpec>
                {
                    ["angle"] = new ParameterFieldSpec
                    {
                        Aliases = new[] { "angle", "角度", "方向" },
                        Choices = new Dictionary<string, string>
                        {
                            ["move_dir"] = "move_dir", ["移动方向"] = "move_dir",
                            ["move_dir_opposite"] = "move_dir_opposite",
                            ["反移动方向"] = "move_dir_opposite",
                            ["toward"] = "toward", ["指向"] = "toward", ["指向目标"] = "toward",
                            ["up"] = "up", ["正上"] = "up",
                            ["down"] = "down", ["正下"] = "down",
                            ["left"] = "left", ["正左"] = "left",
                            ["right"] = "right", ["正右"] = "right",
                        },
                        Default = "move_dir",
                    },
                    ["target"] = new ParameterFieldSpec
                    {
                        Aliases = new[] { "target", "目标", "对象" },
                        Kind = "target_ref",
                        Default = TargetReferenceTarget,
                    },
                },
            },
            [DamageSet] = new ParameterTypeSpec
            {
                DisplayName = "伤害集合（全集减子集）",
                Description = "选出一类伤害：全集减掉排除项。排除项必须是全集里的子集"
                              + "（例：全集攻击、排除火焰 = 普通/冰冻/雷电/碰撞）。",
                Fields = new Dictionary<string, ParameterFieldSpec>
                {
                    ["universe"] = new ParameterFieldSpec
                    {
                        Aliases = new[] { "universe", "全集", "全集yy", "yy" },
                        Choices = new Dictionary<string, string>
                        {
                            ["attack"] = DamageUniverseAttack,
                            ["攻击"] = DamageUniverseAttack,
                            ["lose_life"] = DamageUniverseLoseLife,
                            ["失去生命"] = DamageUniverseLoseLife,
                            ["life_reduce"] = DamageUniverseReduceLife,
                            ["生命减少"] = DamageUniverseReduceLife,
                        },
                        Default = DamageUniverseAttack,
                    },
                    ["exclude"] = new ParameterFieldSpec
                    {
                        Aliases = new[] { "exclude", "排除", "排除项", "子集", "xx", "非" },
                        Choices = new Dictionary<string, string>
                        {
                            ["none"] = "", ["无"] = "", ["不排除"] = "",
                            ["normal"] = DamageExcludeNormal,
                            ["普通"] = DamageExcludeNormal,
                            ["普通伤害"] = DamageExcludeNormal,
                            ["fire"] = DamageExcludeFire,
                            ["火焰"] = DamageExcludeFire,
                            ["火焰伤害"] = DamageExcludeFire,
                            ["ice"] = DamageExcludeIce,
                            ["冰冻"] = DamageExcludeIce,
                            ["冰冻伤害"] = DamageExcludeIce,
                            ["lightning"] = DamageExcludeLightning,
                            ["雷电"] = DamageExcludeLightning,
                            ["雷电伤害"] = DamageExcludeLightning,
                            ["collision"] = DamageExcludeCollision,
                            ["碰撞"] = DamageExcludeCollision,
                            ["碰撞伤害"] = DamageExcludeCollision,
                        },
                        Default = "",
                    },
                },
                Validate = ValidateDamageSet,
            },
        };
    }

    /// <summary>和 Python 版 str(value) 的显示结果保持一致（用于“参数类型“…”没有登记”的报错）。</summary>
    private static string Describe(object? value) => value is null ? "None" : value.ToString() ?? string.Empty;

    /// <summary>数字转文字：和 Python 版 str(0) / str(0.5) 的结果一致。</summary>
    private static string FormatNumber(double value) => value.ToString("G", CultureInfo.InvariantCulture);
}
