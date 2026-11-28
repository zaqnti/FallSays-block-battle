// SkillBuilder.cs —— 把“技能配置文本的原始结构”检查并构建成“可用的技能数据”。
//
// 对应 Python 版 skill_loader.py 里的：
//     build_skill()       单个技能：字段检查、类型/参数映射、tag/ttag 规则、生成技能结构
//     parse_skills()      整份文本：参数别名校验、逐个技能构建、跨引用检查（目标/数字参数别名）
//     load_skill_file()   读文件：文件不存在就返回空结果（只用内置技能）
//
// 这一层依赖 SkillTokenizer / SkillParser（切词 + 语法）、SkillConfig（字段字典/映射）、
// TagSystem（tag 校验）、ParameterTypes（参数类型校验）。错误文字只要求玩家能看懂，
// 不要求和 Python 版逐字一致（决策 D-20261107-03）；对拍时只比“报错条数 + 行号”。
//
// 返回的结构和 Python 版一致（全部是中文键）：
//     技能 = {display_name, description, 触发条件: [...], 效果: [...], 可选 polarity/tag/特殊效果}
//     参数别名 = {type: 正式类型 id, params: 规范化参数}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace BallGame.Domain;

/// <summary>parse_skills / load_skill_file 的结果：技能表、参数别名表、中文错误列表。</summary>
public sealed class SkillBuildResult
{
    public SkillBuildResult(
        Dictionary<string, object?> skills,
        Dictionary<string, object?> parameters,
        List<string> errors)
    {
        Skills = skills;
        Parameters = parameters;
        Errors = errors;
    }

    /// <summary>技能名 → 构建好的技能结构（有错误的技能不会放进来）。</summary>
    public Dictionary<string, object?> Skills { get; }

    /// <summary>参数别名 → {type, params}（有错误的别名不会放进来）。</summary>
    public Dictionary<string, object?> Parameters { get; }

    /// <summary>中文错误列表；空列表表示没有错误。</summary>
    public List<string> Errors { get; }

    /// <summary>空结果：文件不存在或整份文本无法解析时用。</summary>
    public static SkillBuildResult Empty()
    {
        return new SkillBuildResult(
            new Dictionary<string, object?>(),
            new Dictionary<string, object?>(),
            new List<string>());
    }
}

/// <summary>技能构建：字段规则检查 + 类型映射 + 跨引用校验。</summary>
public static class SkillBuilder
{
    /// <summary>
    /// 构建单个技能：fields 是 SkillParser 读出来的原始字段表。
    /// 有错误时也照样返回“尽量完整”的技能结构，由调用方决定要不要采用。
    /// </summary>
    public static Dictionary<string, object?> BuildSkill(
        string name,
        Dictionary<string, object?> fields,
        List<string> errors)
    {
        // Python: display_name = fields.get("display_name", name)
        object? displayName = fields.TryGetValue("display_name", out object? displayNameValue)
            ? displayNameValue
            : name;
        object? description = fields.TryGetValue("description", out object? descriptionValue)
            ? descriptionValue
            : string.Empty;
        object? polarity = fields.TryGetValue("polarity", out object? polarityValue)
            ? polarityValue
            : null;

        // display_name / description 必须是“带引号的文字”，且不能是空白。
        if (displayName is not QuotedString displayNameText || displayNameText.Value.Trim().Length == 0)
        {
            errors.Add($"技能“{name}”：display_name 是文字，必须加引号");
        }

        if (description is not QuotedString descriptionText || descriptionText.Value.Trim().Length == 0)
        {
            errors.Add($"技能“{name}”：description 是文字，必须加引号");
        }

        // polarity 可以省略；写了就必须是 bad/good/delay 这样的英文变量（不能加引号、不能是数字）。
        if (polarity is not null)
        {
            if (polarity is QuotedString polarityText && polarityText.IsAscii)
            {
                errors.Add($"技能“{name}”：polarity 是英文变量，不要加引号");
            }
            else if (polarity is not string)
            {
                errors.Add($"技能“{name}”：polarity 必须是 bad/good/delay");
            }
        }

        // 技能自己的“额外 tag”：只校验写法；效果里的 tag 由下面的循环汇总。
        object? skillTags = fields.TryGetValue("tag", out object? skillTagsValue)
            ? skillTagsValue
            : new List<object?>();
        errors.AddRange(TagSystem.ValidateTags(skillTags, $"技能“{name}”"));

        // ttag 只能写在触发条件里，不能写在技能顶层。
        if (fields.ContainsKey(TagSystem.TriggerTagField))
        {
            errors.Add($"技能“{name}”：ttag 只能写在触发条件里，不能写在技能顶层。");
        }

        var triggers = new List<object?>();
        List<object?> triggerSections = AsList(fields.TryGetValue("触发条件", out object? triggerValue)
            ? triggerValue
            : null);
        for (int index = 0; index < triggerSections.Count; index++)
        {
            int number = index + 1;
            if (triggerSections[index] is not Dictionary<string, object?> section)
            {
                continue;
            }

            int line = GetLine(section);

            // 触发条件用独立的 ttag（不是 tag）：tag 会进入方块 tag 汇总，ttag 不会。
            if (section.ContainsKey("tag"))
            {
                errors.Add($"技能“{name}”的第 {number} 个触发条件请用 ttag，不要用 tag"
                    + "（tag 会进入方块 tag 汇总，ttag 不会）。");
            }

            object? triggerTags = section.TryGetValue(TagSystem.TriggerTagField, out object? triggerTagValue)
                ? triggerTagValue
                : new List<object?>();
            errors.AddRange(TagSystem.ValidateTags(
                triggerTags, $"技能“{name}”的第 {number} 个触发条件的 ttag"));
            SkillConfig.CheckQuotedValues(
                section.TryGetValue("params", out object? triggerParams) ? triggerParams : new Dictionary<string, object?>(),
                $"技能“{name}”的触发条件参数", line, errors);

            try
            {
                string canonical = SkillConfig.MapType(
                    section.GetValueOrDefault("type"), SkillConfig.ConditionTypes, "触发条件", line);
                var trigger = new Dictionary<string, object?>
                {
                    ["类型"] = canonical,
                    ["参数"] = SkillConfig.MapParams(canonical, AsDict(triggerParams), "触发条件", line),
                };
                List<object?> tags = AsList(triggerTags);
                if (tags.Count > 0)
                {
                    trigger[TagSystem.TriggerTagField] = tags;
                }

                triggers.Add(trigger);
            }
            catch (ParseError error)
            {
                errors.Add($"技能“{name}”：{error}");
            }
        }

        var effects = new List<object?>();
        List<object?> effectSections = AsList(fields.TryGetValue("效果", out object? effectValue)
            ? effectValue
            : null);
        for (int index = 0; index < effectSections.Count; index++)
        {
            int number = index + 1;
            if (effectSections[index] is not Dictionary<string, object?> section)
            {
                continue;
            }

            int line = GetLine(section);

            // 效果用 tag，不要用 ttag（ttag 只给触发条件用）。
            if (section.ContainsKey(TagSystem.TriggerTagField))
            {
                errors.Add($"技能“{name}”的第 {number} 个效果请用 tag，不要用 ttag"
                    + "（ttag 只给触发条件用）。");
            }

            object? effectTags = section.TryGetValue("tag", out object? effectTagValue)
                ? effectTagValue
                : new List<object?>();
            errors.AddRange(TagSystem.ValidateTags(
                effectTags, $"技能“{name}”的第 {number} 个效果"));
            SkillConfig.CheckQuotedValues(
                section.TryGetValue("params", out object? effectParams) ? effectParams : new Dictionary<string, object?>(),
                $"技能“{name}”的效果参数", line, errors);

            try
            {
                string canonical = SkillConfig.MapType(
                    section.GetValueOrDefault("type"), SkillConfig.EffectTypes, "效果", line);
                var effect = new Dictionary<string, object?>
                {
                    ["类型"] = canonical,
                    ["参数"] = SkillConfig.MapParams(canonical, AsDict(effectParams), "效果", line),
                };
                List<object?> tags = AsList(effectTags);
                if (tags.Count > 0)
                {
                    effect["tag"] = tags;
                }

                effects.Add(effect);
            }
            catch (ParseError error)
            {
                errors.Add($"技能“{name}”：{error}");
            }
        }

        var specials = new List<object?>();
        List<object?> specialSections = AsList(fields.TryGetValue("特殊效果", out object? specialValue)
            ? specialValue
            : null);
        for (int index = 0; index < specialSections.Count; index++)
        {
            int number = index + 1;
            if (specialSections[index] is not Dictionary<string, object?> section)
            {
                continue;
            }

            int line = GetLine(section);

            if (section.ContainsKey(TagSystem.TriggerTagField))
            {
                errors.Add($"技能“{name}”的第 {number} 个特殊效果请用 tag，不要用 ttag"
                    + "（ttag 只给触发条件用）。");
            }

            object? specialTags = section.TryGetValue("tag", out object? specialTagValue)
                ? specialTagValue
                : new List<object?>();
            errors.AddRange(TagSystem.ValidateTags(
                specialTags, $"技能“{name}”的第 {number} 个特殊效果"));
            SkillConfig.CheckQuotedValues(
                section.TryGetValue("params", out object? specialParams) ? specialParams : new Dictionary<string, object?>(),
                $"技能“{name}”的特殊效果参数", line, errors);

            try
            {
                string canonical = SkillConfig.MapType(
                    section.GetValueOrDefault("type"), SkillConfig.SpecialTypes, "特殊效果", line);
                var special = new Dictionary<string, object?>
                {
                    ["类型"] = canonical,
                    ["参数"] = SkillConfig.MapParams(canonical, AsDict(specialParams), "特殊效果", line),
                };
                List<object?> tags = AsList(specialTags);
                if (tags.Count > 0)
                {
                    special["tag"] = tags;
                }

                specials.Add(special);
            }
            catch (ParseError error)
            {
                errors.Add($"技能“{name}”：{error}");
            }
        }

        if (triggers.Count == 0)
        {
            errors.Add($"技能“{name}”：至少写一个 condition");
        }

        if (effects.Count == 0)
        {
            errors.Add($"技能“{name}”：至少写一个 effect");
        }

        var skill = new Dictionary<string, object?>
        {
            ["display_name"] = displayName,
            ["description"] = description,
            ["触发条件"] = triggers,
            ["效果"] = effects,
        };
        if (polarity is not null)
        {
            skill["polarity"] = polarity;
        }

        List<object?> tagsOfSkill = AsList(skillTags);
        if (tagsOfSkill.Count > 0)
        {
            skill["tag"] = tagsOfSkill;
        }

        if (specials.Count > 0)
        {
            skill["特殊效果"] = specials;
        }

        return skill;
    }

    /// <summary>解析整份技能文本，返回技能表、参数别名表和错误列表。</summary>
    public static SkillBuildResult ParseSkills(string text)
    {
        SkillParseResult raw;
        try
        {
            raw = new SkillParser(SkillTokenizer.Tokenize(text)).ParseDocument();
        }
        catch (ParseError error)
        {
            // 整份文本连语法都读不通：直接返回这一条错误（带行号）。
            return new SkillBuildResult(
                new Dictionary<string, object?>(),
                new Dictionary<string, object?>(),
                new List<string> { error.ToString() });
        }

        var errors = new List<string>();
        var parameters = new Dictionary<string, object?>();
        foreach (KeyValuePair<string, object?> pair in raw.Parameters)
        {
            if (pair.Value is not Dictionary<string, object?> section)
            {
                continue;
            }

            string name = pair.Key;
            int line = GetLine(section);
            object? typeValue = section.GetValueOrDefault("type");
            object? paramsValue = section.TryGetValue("params", out object? rawParams)
                ? rawParams
                : new Dictionary<string, object?>();

            SkillConfig.CheckQuotedValues(paramsValue, $"参数别名“{name}”", line, errors);
            ValidateParameterResult result = ParameterTypes.ValidateParameter(typeValue, paramsValue);
            if (result.Errors.Count > 0)
            {
                foreach (string message in result.Errors)
                {
                    errors.Add($"参数别名“{name}”（第 {line} 行）：{message}");
                }
            }
            else
            {
                parameters[name] = new Dictionary<string, object?>
                {
                    ["type"] = result.CanonicalType,
                    ["params"] = result.Parameters,
                };
            }
        }

        var skills = new Dictionary<string, object?>();
        foreach (KeyValuePair<string, object?> pair in raw.Skills)
        {
            if (pair.Value is not Dictionary<string, object?> fields)
            {
                continue;
            }

            var skillErrors = new List<string>();
            Dictionary<string, object?> skill = BuildSkill(pair.Key, fields, skillErrors);
            if (skillErrors.Count > 0)
            {
                errors.AddRange(skillErrors);
            }
            else
            {
                skills[pair.Key] = skill;
            }
        }

        // 参数别名里的 target（到目标的距离 / 数值来源）可以再引用别的参数别名；
        // 等所有参数都读完再统一检查：别名必须存在，且必须是 target_selector 类型。
        foreach (KeyValuePair<string, object?> pair in parameters)
        {
            if (pair.Value is not Dictionary<string, object?> spec)
            {
                continue;
            }

            object? typeValue = spec.GetValueOrDefault("type");
            Dictionary<string, object?> specParams = AsDict(spec.GetValueOrDefault("params"));
            foreach (string fieldName in ParameterTypes.TargetReferenceFields(typeValue))
            {
                object? value = specParams.TryGetValue(fieldName, out object? fieldValue)
                    ? fieldValue
                    : null;
                // 复合参数（花括号写完整描述，例如 { type: target_selector, { ... } }）
                // 已在 ValidateParameter 里递归校验过类型，这里不再按别名字符串检查。
                if (value is Dictionary<string, object?>)
                {
                    continue;
                }

                string? aliasText = TextOf(value);
                if (aliasText == ParameterTypes.TargetReferenceSelf
                    || aliasText == ParameterTypes.TargetReferenceTarget)
                {
                    continue;
                }

                if (aliasText is null || !parameters.ContainsKey(aliasText))
                {
                    errors.Add($"参数别名“{pair.Key}”的字段“{fieldName}”引用了不存在的参数别名“{value}”。");
                    continue;
                }

                if (GetParameterType(parameters, aliasText) != ParameterTypes.TargetSelector)
                {
                    errors.Add($"参数别名“{pair.Key}”的字段“{fieldName}”必须是 target_selector（选择目标）"
                        + $"类型的参数别名，不能是“{aliasText}”。");
                }
            }
        }

        // 效果里的“目标”可以写固定值（自己/目标/...），也可以写 parameter 别名；
        // 写错别名要在启动阶段拦住，不能等到战斗里才悄悄变成默认自己。
        // 数字参数（回复量/伤害/秒数……）也一样：别名必须是数字类型，否则启动报错。
        foreach (KeyValuePair<string, object?> pair in skills)
        {
            if (pair.Value is not Dictionary<string, object?> skill)
            {
                continue;
            }

            List<object?> effects = AsList(skill.GetValueOrDefault("效果"));
            foreach (object? effectValue in effects)
            {
                if (effectValue is not Dictionary<string, object?> effect)
                {
                    continue;
                }

                Dictionary<string, object?> effectParams = AsDict(effect.GetValueOrDefault("参数"));
                object? targetValue = effectParams.GetValueOrDefault("目标");
                // 复合参数 target_selector 已在 ValidateParameter 里校验过，跳过别名字符串检查。
                if (targetValue is not Dictionary<string, object?>)
                {
                    string? target = TextOf(targetValue);
                    if (target is not null && !SkillConfig.TargetValues.ContainsKey(target))
                    {
                        if (!parameters.ContainsKey(target))
                        {
                            errors.Add($"技能“{pair.Key}”的效果目标“{target}”既不是自己/目标/非队友/队友/已冰冻，"
                                + "也不是 parameter 别名。");
                        }
                        else if (GetParameterType(parameters, target) != ParameterTypes.TargetSelector)
                        {
                            errors.Add($"技能“{pair.Key}”的效果目标别名“{target}”不是 target_selector 类型。");
                        }
                    }
                }

                foreach (KeyValuePair<string, object?> parameter in effectParams)
                {
                    if (!SkillConfig.NumericEffectParamKeys.Contains(parameter.Key))
                    {
                        continue;
                    }

                    // 复合参数（花括号写完整描述）已在 ValidateParameter 里校验。
                    if (parameter.Value is Dictionary<string, object?>)
                    {
                        continue;
                    }

                    string? parameterText = TextOf(parameter.Value);
                    if (parameterText is not null && parameters.ContainsKey(parameterText))
                    {
                        string? aliasType = GetParameterType(parameters, parameterText);
                        if (aliasType is null || !SkillConfig.NumericParameterTypes.Contains(aliasType))
                        {
                            errors.Add($"技能“{pair.Key}”：效果参数“{parameter.Key}”写的参数别名“{parameterText}”"
                                + "不是数字类型（到目标的距离 / 数值来源）。");
                        }
                    }
                    else if (parameterText is not null)
                    {
                        errors.Add($"技能“{pair.Key}”：效果参数“{parameter.Key}”必须写数字或数字参数别名，"
                            + $"不能写“{parameterText}”。");
                    }
                }
            }
        }

        return new SkillBuildResult(skills, parameters, errors);
    }

    /// <summary>读取技能配置文件；文件不存在时返回空结果（只用 config.py 里的内置技能）。</summary>
    public static SkillBuildResult LoadSkillFile(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return SkillBuildResult.Empty();
        }

        try
        {
            // File.ReadAllText 默认按 UTF-8 读取并自动识别/去掉 BOM，和 Python 的 utf-8-sig 一致。
            return ParseSkills(File.ReadAllText(path, Encoding.UTF8));
        }
        catch (Exception error)
        {
            return new SkillBuildResult(
                new Dictionary<string, object?>(),
                new Dictionary<string, object?>(),
                new List<string> { $"读取技能配置文件失败：{error.Message}" });
        }
    }

    // ---------- 下面是把“原始结构”里的 object? 安全取成具体类型的小工具 ----------

    /// <summary>转成字典；不是字典就返回空字典（对应 Python 里 dict 的用法）。</summary>
    private static Dictionary<string, object?> AsDict(object? value)
    {
        return value as Dictionary<string, object?> ?? new Dictionary<string, object?>();
    }

    /// <summary>转成列表；不是列表就返回空列表。</summary>
    private static List<object?> AsList(object? value)
    {
        return value as List<object?> ?? new List<object?>();
    }

    /// <summary>取段落（触发条件/效果/特殊效果）的行号，默认 0。</summary>
    private static int GetLine(Dictionary<string, object?> section)
    {
        return section.TryGetValue("line", out object? value) ? ToInt(value) : 0;
    }

    /// <summary>把数字取成 int（解析器给的是 long）。</summary>
    private static int ToInt(object? value)
    {
        return value switch
        {
            long number => (int)number,
            int number => number,
            double number => (int)number,
            _ => 0,
        };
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

    /// <summary>取参数别名表里某个别名的正式类型 id；没有就返回 null。</summary>
    private static string? GetParameterType(Dictionary<string, object?> parameters, string name)
    {
        return parameters.TryGetValue(name, out object? spec)
            && spec is Dictionary<string, object?> specDictionary
            ? TextOf(specDictionary.GetValueOrDefault("type"))
            : null;
    }
}
