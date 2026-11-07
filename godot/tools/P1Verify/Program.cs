// Program.cs —— P1 数据层对拍工具（C# 侧）。
//
// 它读取 Python 侧生成的用例文件（只有输入，没有期望结果），用 C# 版数据/校验代码算一遍，
// 把结果写成 JSON。真正的“对比”由仓库根目录 tools/p1_verify.py 完成：
// 同一个用例，Python 版算一遍、C# 版算一遍，结果逐条比对。
//
// 用法：P1Verify.exe <cases.json> <out.json>

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using BallGame.Domain;

namespace P1Verify;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length is < 2 or > 3)
        {
            Console.Error.WriteLine("用法: P1Verify <cases.json> <out.json> [config.json]");
            return 2;
        }

        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(args[0]));
        JsonElement root = document.RootElement;

        var results = new Dictionary<string, object?>
        {
            ["tag_max_length"] = TagSystem.TagMaxLength,
            ["trigger_tag_field"] = TagSystem.TriggerTagField,
            ["split"] = Map(root, "split", element => TagSystem.SplitTagNames(Plain(element.GetProperty("input")))),
            ["valid"] = Map(root, "valid", element => TagSystem.IsValidTag(Plain(element.GetProperty("input")))),
            ["merge"] = Map(root, "merge", element => TagSystem.MergeTags(ToObjectArray(Plain(element.GetProperty("sources"))))),
            ["section_tags"] = Map(root, "section_tags", element => TagSystem.SectionTags(Plain(element.GetProperty("input")))),
            ["section_trigger_tags"] = Map(root, "section_trigger_tags", element => TagSystem.SectionTriggerTags(Plain(element.GetProperty("input")))),
            ["validate"] = Map(root, "validate", element => TagSystem.ValidateTags(
                Plain(element.GetProperty("raw")),
                element.GetProperty("label").GetString() ?? string.Empty)),
            ["parameter"] = MapParameter(root.GetProperty("parameter")),
            ["skillconfig"] = MapSkillConfig(root.GetProperty("skillconfig")),
            ["skilltext"] = MapSkillText(root.GetProperty("skilltext")),
            ["skillbuild"] = MapSkillBuild(root.GetProperty("skillbuild")),
            ["description"] = MapDescription(root.GetProperty("description")),
            ["startup"] = MapStartup(root.GetProperty("startup")),
        };

        // 第三个参数可选：传了 config.json 就额外跑一遍“配置数据加载”对拍（P1 切片 3a）。
        if (args.Length == 3)
        {
            results["config"] = BuildConfigDump(args[2]);
        }

        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        File.WriteAllText(args[1], JsonSerializer.Serialize(results, options));
        return 0;
    }

    /// <summary>对 cases 里的某一组用例逐条调用 compute，收集结果。</summary>
    private static List<object?> Map(JsonElement root, string section, Func<JsonElement, object?> compute)
    {
        var output = new List<object?>();
        foreach (JsonElement element in root.GetProperty(section).EnumerateArray())
        {
            output.Add(compute(element));
        }

        return output;
    }

    // ======================================================================
    // 参数类型（parameter_types.py）的对拍输出
    // ======================================================================

    /// <summary>输出参数类型登记表、别名、伤害集合包含关系和校验用例的结果。</summary>
    private static Dictionary<string, object?> MapParameter(JsonElement parameterCases)
    {
        var damageSetContains = new Dictionary<string, object?>();
        foreach (KeyValuePair<string, string[]> pair in ParameterTypes.DamageSetContains)
        {
            damageSetContains[pair.Key] = pair.Value.ToList();
        }

        return new Dictionary<string, object?>
        {
            ["aliases"] = new Dictionary<string, string>(ParameterTypes.Aliases),
            ["target_ref_values"] = new Dictionary<string, string>(ParameterTypes.TargetReferenceValues),
            ["damage_set_contains"] = damageSetContains,
            ["types"] = BuildTypesDump(),
            ["resolve_cases"] = Map(parameterCases, "resolve_cases",
                element => ParameterTypes.ResolveParameterTypeName(Plain(element.GetProperty("input")))),
            ["target_reference_fields"] = Map(parameterCases, "target_reference_fields",
                element => ParameterTypes.TargetReferenceFields(Plain(element.GetProperty("input")))),
            ["validate_cases"] = Map(parameterCases, "validate_cases", ValidateParameterCase),
        };
    }

    /// <summary>把 C# 侧登记表按 Python 版 dump 的形状输出，供 Python 脚本逐字段比对。</summary>
    private static Dictionary<string, object?> BuildTypesDump()
    {
        var output = new Dictionary<string, object?>();
        foreach (KeyValuePair<string, ParameterTypeSpec> type in ParameterTypes.Types)
        {
            var fields = new Dictionary<string, object?>();
            foreach (KeyValuePair<string, ParameterFieldSpec> field in type.Value.Fields)
            {
                fields[field.Key] = new Dictionary<string, object?>
                {
                    ["kind"] = field.Value.Kind,
                    ["aliases"] = field.Value.Aliases.ToList(),
                    ["choices"] = field.Value.Choices is null
                        ? null
                        : new Dictionary<string, string>(field.Value.Choices),
                    ["default"] = field.Value.Default,
                    ["min"] = field.Value.Min,
                    ["max"] = field.Value.Max,
                };
            }

            output[type.Key] = new Dictionary<string, object?>
            {
                ["display_name"] = type.Value.DisplayName,
                ["description"] = type.Value.Description,
                ["fields"] = fields,
                ["has_validate"] = type.Value.Validate is not null,
            };
        }

        return output;
    }

    /// <summary>跑一条“参数别名定义”校验用例，输出 (正式类型, 规范化参数, 错误列表)。</summary>
    private static object? ValidateParameterCase(JsonElement element)
    {
        object? typeId = Plain(element.GetProperty("type_id"));
        object? parameters = element.TryGetProperty("params", out JsonElement paramsElement)
            ? Plain(paramsElement)
            : null;
        ValidateParameterResult result = ParameterTypes.ValidateParameter(typeId, parameters);
        return new Dictionary<string, object?>
        {
            ["type"] = result.CanonicalType,
            ["params"] = result.Parameters,
            ["errors"] = result.Errors,
        };
    }

    // ======================================================================
    // 配置数据（config.py → config.json）的对拍输出
    // ======================================================================

    /// <summary>加载 config.json，把 C# 侧解析出来的数据按对拍形状输出。</summary>
    private static Dictionary<string, object?> BuildConfigDump(string configPath)
    {
        ConfigData config = ConfigData.LoadFromFile(configPath);

        var blocks = new Dictionary<string, object?>();
        foreach (KeyValuePair<string, BlockDef> pair in config.Blocks)
        {
            BlockDef block = pair.Value;
            blocks[pair.Key] = new Dictionary<string, object?>
            {
                ["speed"] = block.Speed,
                ["size"] = block.Size,
                ["mass"] = block.Mass,
                ["hitbox_type"] = block.HitboxType,
                ["texture"] = block.Texture,
                ["max_hp"] = block.MaxHp,
                ["hp"] = block.Hp,
                ["attack"] = block.Attack,
                ["defense"] = block.Defense,
                ["price"] = block.Price,
                ["技能"] = block.SkillIdsText,
                ["特殊效果"] = block.EffectIdsText,
                ["tag"] = block.Tag,
                ["skill_ids"] = block.SkillIds.ToList(),
                ["effect_ids"] = block.EffectIds.ToList(),
            };
        }

        return new Dictionary<string, object?>
        {
            ["block_count"] = config.Blocks.Count,
            ["constant_count"] = config.Constants.Count,
            ["blocks"] = blocks,
            ["skills"] = ToPlainMap(config.Skills),
            ["effects"] = ToPlainMap(config.Effects),
            ["statuses"] = ToPlainMap(config.Statuses),
            ["constants"] = ToPlainMap(config.Constants),
        };
    }

    /// <summary>把“id → JSON 对象”的图鉴转换成普通 C# 字典，便于序列化对比。</summary>
    private static Dictionary<string, object?> ToPlainMap(
        IReadOnlyDictionary<string, JsonObject> definitions)
    {
        var output = new Dictionary<string, object?>();
        foreach (KeyValuePair<string, JsonObject> pair in definitions)
        {
            output[pair.Key] = ToPlainNode(pair.Value);
        }

        return output;
    }

    /// <summary>把“名字 → 原始 JSON 值”的常量表转换成普通 C# 字典。</summary>
    private static Dictionary<string, object?> ToPlainMap(
        IReadOnlyDictionary<string, JsonNode?> values)
    {
        var output = new Dictionary<string, object?>();
        foreach (KeyValuePair<string, JsonNode?> pair in values)
        {
            output[pair.Key] = ToPlainNode(pair.Value);
        }

        return output;
    }

    /// <summary>JSON 节点 → 普通 C# 值（数字统一当 double，Python 侧按数值相等比较）。</summary>
    private static object? ToPlainNode(JsonNode? node)
    {
        switch (node)
        {
            case null:
                return null;
            case JsonObject obj:
                var dict = new Dictionary<string, object?>();
                foreach (KeyValuePair<string, JsonNode?> pair in obj)
                {
                    dict[pair.Key] = ToPlainNode(pair.Value);
                }

                return dict;
            case JsonArray array:
                var list = new List<object?>();
                foreach (JsonNode? item in array)
                {
                    list.Add(ToPlainNode(item));
                }

                return list;
            case JsonValue value:
                switch (value.GetValueKind())
                {
                    case JsonValueKind.True:
                        return true;
                    case JsonValueKind.False:
                        return false;
                    case JsonValueKind.String:
                        return value.GetValue<string>();
                    case JsonValueKind.Number:
                        return value.GetValue<double>();
                    default:
                        return null;
                }

            default:
                return null;
        }
    }

    // ======================================================================
    // 技能配置字段字典（skill_loader.py 的映射表 + map_type / map_params / 引号检查）
    // ======================================================================

    /// <summary>输出映射表，以及 map_type / map_params / 引号检查用例的结果。</summary>
    private static Dictionary<string, object?> MapSkillConfig(JsonElement cases)
    {
        var mapTypeCases = new List<object?>();
        foreach (JsonElement element in cases.GetProperty("map_type_cases").EnumerateArray())
        {
            string mappingName = element.GetProperty("mapping").GetString() ?? string.Empty;
            string label = element.GetProperty("label").GetString() ?? string.Empty;
            int line = element.GetProperty("line").GetInt32();
            object? value = Plain(element.GetProperty("value"));
            try
            {
                string result = SkillConfig.MapType(
                    value, SkillConfig.MappingByName(mappingName), label, line);
                mapTypeCases.Add(new Dictionary<string, object?>
                {
                    ["ok"] = true,
                    ["result"] = result,
                });
            }
            catch (ParseError error)
            {
                mapTypeCases.Add(new Dictionary<string, object?>
                {
                    ["ok"] = false,
                    ["error_line"] = (long)error.Line,
                });
            }
        }

        var mapParamsCases = new List<object?>();
        foreach (JsonElement element in cases.GetProperty("map_params_cases").EnumerateArray())
        {
            string type = element.GetProperty("type").GetString() ?? string.Empty;
            string label = element.GetProperty("label").GetString() ?? string.Empty;
            int line = element.GetProperty("line").GetInt32();
            Dictionary<string, object?> parameters =
                Plain(element.GetProperty("params")) as Dictionary<string, object?>
                ?? new Dictionary<string, object?>();
            try
            {
                Dictionary<string, object?> result =
                    SkillConfig.MapParams(type, parameters, label, line);
                mapParamsCases.Add(new Dictionary<string, object?>
                {
                    ["ok"] = true,
                    ["params"] = result,
                });
            }
            catch (ParseError error)
            {
                mapParamsCases.Add(new Dictionary<string, object?>
                {
                    ["ok"] = false,
                    ["error_line"] = (long)error.Line,
                });
            }
        }

        var checkQuotedCases = new List<object?>();
        foreach (JsonElement element in cases.GetProperty("check_quoted_cases").EnumerateArray())
        {
            string label = element.GetProperty("label").GetString() ?? string.Empty;
            int line = element.GetProperty("line").GetInt32();
            object? value = DecodeSkillValue(element.GetProperty("value"));
            var errors = new List<string>();
            SkillConfig.CheckQuotedValues(value, label, line, errors);
            checkQuotedCases.Add(new Dictionary<string, object?>
            {
                ["error_count"] = errors.Count,
            });
        }

        return new Dictionary<string, object?>
        {
            ["mappings"] = BuildSkillConfigMappings(),
            ["map_type_cases"] = mapTypeCases,
            ["map_params_cases"] = mapParamsCases,
            ["check_quoted_cases"] = checkQuotedCases,
        };
    }

    /// <summary>把 C# 侧的全部映射表按对拍形状输出，供 Python 脚本逐表逐条比对。</summary>
    private static Dictionary<string, object?> BuildSkillConfigMappings()
    {
        var paramMaps = new Dictionary<string, object?>();
        foreach (KeyValuePair<string, Dictionary<string, string>> pair in SkillConfig.ParamMaps)
        {
            paramMaps[pair.Key] = new Dictionary<string, string>(pair.Value);
        }

        return new Dictionary<string, object?>
        {
            ["condition_types"] = new Dictionary<string, string>(SkillConfig.ConditionTypes),
            ["effect_types"] = new Dictionary<string, string>(SkillConfig.EffectTypes),
            ["special_types"] = new Dictionary<string, string>(SkillConfig.SpecialTypes),
            ["param_maps"] = paramMaps,
            ["target_values"] = new Dictionary<string, string>(SkillConfig.TargetValues),
            ["pole_values"] = new Dictionary<string, string>(SkillConfig.PoleValues),
            ["ball_condition_values"] = new Dictionary<string, string>(SkillConfig.BallConditionValues),
            ["damage_type_values"] = new Dictionary<string, string>(SkillConfig.DamageTypeValues),
            ["damage_kind_values"] = new Dictionary<string, string>(SkillConfig.DamageKindValues),
            ["damage_source_values"] = new Dictionary<string, string>(SkillConfig.DamageSourceValues),
            ["numeric_effect_param_keys"] = SkillConfig.NumericEffectParamKeys
                .OrderBy(key => key, System.StringComparer.Ordinal)
                .ToList(),
            ["numeric_parameter_types"] = SkillConfig.NumericParameterTypes.ToList(),
        };
    }

    /// <summary>
    /// 把“用例里的值”还原成 C# 值：{"__quoted__": "文字"} 表示带引号的 QuotedString，
    /// 其余对象/列表递归还原（和 Python 侧用例编码一一对应）。
    /// </summary>
    private static object? DecodeSkillValue(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (element.TryGetProperty("__quoted__", out JsonElement quotedElement))
                {
                    return new QuotedString(quotedElement.GetString() ?? string.Empty);
                }

                var dictionary = new Dictionary<string, object?>();
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    dictionary[property.Name] = DecodeSkillValue(property.Value);
                }

                return dictionary;
            case JsonValueKind.Array:
                var list = new List<object?>();
                foreach (JsonElement item in element.EnumerateArray())
                {
                    list.Add(DecodeSkillValue(item));
                }

                return list;
            default:
                return Plain(element);
        }
    }

    // ======================================================================
    // 技能构建（skill_loader.py 的 build_skill / parse_skills / load_skill_file）的对拍输出
    // ======================================================================

    /// <summary>按对拍形状输出技能构建结果；错误只对拍“条数 + 行号”，不对拍文字。</summary>
    private static Dictionary<string, object?> MapSkillBuild(JsonElement skillBuildCases)
    {
        var buildCases = new List<object?>();
        foreach (JsonElement element in skillBuildCases.GetProperty("build_skill_cases").EnumerateArray())
        {
            string name = element.GetProperty("name").GetString() ?? string.Empty;
            var fields = DecodeSkillValue(element.GetProperty("fields")) as Dictionary<string, object?>
                ?? new Dictionary<string, object?>();
            var errors = new List<string>();
            Dictionary<string, object?> skill = SkillBuilder.BuildSkill(name, fields, errors);
            buildCases.Add(new Dictionary<string, object?>
            {
                ["skill"] = ToPlainValue(skill),
                ["error_count"] = (long)errors.Count,
                ["error_lines"] = ErrorLines(errors),
            });
        }

        var parseCases = new List<object?>();
        foreach (JsonElement element in skillBuildCases.GetProperty("parse_skills_cases").EnumerateArray())
        {
            string text = element.GetProperty("text").GetString() ?? string.Empty;
            SkillBuildResult result = SkillBuilder.ParseSkills(text);
            parseCases.Add(new Dictionary<string, object?>
            {
                ["skills"] = ToPlainValue(result.Skills),
                ["parameters"] = ToPlainValue(result.Parameters),
                ["error_count"] = (long)result.Errors.Count,
                ["error_lines"] = ErrorLines(result.Errors),
            });
        }

        var loadCases = new List<object?>();
        foreach (JsonElement element in skillBuildCases.GetProperty("load_skill_file_cases").EnumerateArray())
        {
            string path = element.GetProperty("path").GetString() ?? string.Empty;
            SkillBuildResult result = SkillBuilder.LoadSkillFile(path);
            loadCases.Add(new Dictionary<string, object?>
            {
                ["skills"] = ToPlainValue(result.Skills),
                ["parameters"] = ToPlainValue(result.Parameters),
                ["error_count"] = (long)result.Errors.Count,
                ["error_lines"] = ErrorLines(result.Errors),
            });
        }

        return new Dictionary<string, object?>
        {
            ["build_skill_cases"] = buildCases,
            ["parse_skills_cases"] = parseCases,
            ["load_skill_file_cases"] = loadCases,
        };
    }

    /// <summary>从中文错误文字里取出“第 N 行”的 N；没有行号就给 null（D-20261107-03）。</summary>
    private static List<object?> ErrorLines(List<string> errors)
    {
        var lines = new List<object?>();
        foreach (string message in errors)
        {
            Match match = Regex.Match(message, @"第\s*(\d+)\s*行");
            lines.Add(match.Success ? long.Parse(match.Groups[1].Value) : null);
        }

        return lines;
    }

    // ======================================================================
    // 技能说明配置（skill_loader.py 的 load_description_file）的对拍输出
    // ======================================================================

    /// <summary>把“技能说明配置文本”用例喂给 C# 解析器，按对拍形状输出三个分组字典与错误。</summary>
    private static Dictionary<string, object?> MapDescription(JsonElement descriptionCases)
    {
        var parseCases = new List<object?>();
        foreach (JsonElement element in descriptionCases.GetProperty("parse_cases").EnumerateArray())
        {
            string text = element.GetProperty("text").GetString() ?? string.Empty;
            parseCases.Add(DescribeResult(SkillDescription.Parse(text)));
        }

        var loadCases = new List<object?>();
        foreach (JsonElement element in descriptionCases.GetProperty("load_cases").EnumerateArray())
        {
            string path = element.GetProperty("path").GetString() ?? string.Empty;
            loadCases.Add(DescribeResult(SkillDescription.LoadDescriptionFile(path)));
        }

        return new Dictionary<string, object?>
        {
            ["parse_cases"] = parseCases,
            ["load_cases"] = loadCases,
        };
    }

    /// <summary>三个分组说明字典 + 错误条数 + 错误行号（错误文字不逐字对拍，见 D-20261107-03）。</summary>
    private static Dictionary<string, object?> DescribeResult(SkillDescriptionResult result)
    {
        return new Dictionary<string, object?>
        {
            ["skill_descriptions"] = result.SkillDescriptions,
            ["effect_descriptions"] = result.EffectDescriptions,
            ["buff_descriptions"] = result.BuffDescriptions,
            ["error_count"] = (long)result.Errors.Count,
            ["error_lines"] = ErrorLines(result.Errors),
        };
    }

    // ======================================================================
    // 启动合并（GameDataLoader：config.json + 技能配置.txt + 技能说明配置.txt）的对拍输出
    // ======================================================================

    /// <summary>
    /// 按 Python config.py 启动合并后的结果输出：技能 / 特殊效果 / 状态三节、参数别名、错误。
    /// 用例里给三个路径（config 必填，skills / descriptions 可以为 null 表示文件缺失）。
    /// </summary>
    private static List<object?> MapStartup(JsonElement startupCases)
    {
        var output = new List<object?>();
        foreach (JsonElement element in startupCases.EnumerateArray())
        {
            string configPath = element.GetProperty("config").GetString() ?? string.Empty;
            string? skillPath = ReadOptionalPath(element, "skills");
            string? descriptionPath = ReadOptionalPath(element, "descriptions");
            try
            {
                GameDataResult result = GameDataLoader.LoadFromFiles(configPath, skillPath, descriptionPath);
                output.Add(new Dictionary<string, object?>
                {
                    ["skills"] = ToPlainMap(result.Data.Skills),
                    ["effects"] = ToPlainMap(result.Data.Effects),
                    ["statuses"] = ToPlainMap(result.Data.Statuses),
                    ["parameter_aliases"] = ToPlainValue(result.ParameterAliases),
                    ["error_count"] = (long)result.Errors.Count,
                    ["error_lines"] = ErrorLines(result.Errors),
                });
            }
            catch (Exception error)
            {
                output.Add(new Dictionary<string, object?>
                {
                    ["fatal"] = error.Message,
                });
            }
        }

        return output;
    }

    /// <summary>读可选用例字段：没写或写了 null 时返回 null（表示“文件缺失”）。</summary>
    private static string? ReadOptionalPath(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return value.GetString();
    }

    // ======================================================================
    // 技能配置文本（skill_loader.py 的词法器/解析器）的对拍输出
    // ======================================================================

    /// <summary>把每条技能文本用例喂给 C# 词法器/解析器，按对拍形状输出结果。</summary>
    private static Dictionary<string, object?> MapSkillText(JsonElement skillTextCases)
    {
        var tokenCases = new List<object?>();
        foreach (JsonElement element in skillTextCases.GetProperty("token_cases").EnumerateArray())
        {
            string text = element.GetProperty("text").GetString() ?? string.Empty;
            try
            {
                List<SkillToken> tokens = SkillTokenizer.Tokenize(text);
                var dump = new List<object?>();
                foreach (SkillToken token in tokens)
                {
                    dump.Add(new List<object?> { token.Kind, token.Value, (long)token.Line });
                }

                tokenCases.Add(new Dictionary<string, object?>
                {
                    ["ok"] = true,
                    ["tokens"] = dump,
                });
            }
            catch (ParseError error)
            {
                // 报错文字不要求和 Python 逐字一致，只对拍“哪一行报错”。
                tokenCases.Add(new Dictionary<string, object?>
                {
                    ["ok"] = false,
                    ["error_line"] = (long)error.Line,
                    ["error_message"] = error.Message,
                });
            }
        }

        var documentCases = new List<object?>();
        foreach (JsonElement element in skillTextCases.GetProperty("document_cases").EnumerateArray())
        {
            string text = element.GetProperty("text").GetString() ?? string.Empty;
            try
            {
                SkillParseResult result = new SkillParser(SkillTokenizer.Tokenize(text)).ParseDocument();
                documentCases.Add(new Dictionary<string, object?>
                {
                    ["ok"] = true,
                    ["skills"] = ToPlainValue(result.Skills),
                    ["parameters"] = ToPlainValue(result.Parameters),
                });
            }
            catch (ParseError error)
            {
                documentCases.Add(new Dictionary<string, object?>
                {
                    ["ok"] = false,
                    ["error_line"] = (long)error.Line,
                    ["error_message"] = error.Message,
                });
            }
        }

        return new Dictionary<string, object?>
        {
            ["token_cases"] = tokenCases,
            ["document_cases"] = documentCases,
        };
    }

    /// <summary>把技能文本解析出的原始值转成 JSON 友好的普通值（QuotedString → 去掉引号的字符串）。</summary>
    private static object? ToPlainValue(object? value)
    {
        return value switch
        {
            null => null,
            QuotedString quoted => quoted.Value,
            Dictionary<string, object?> dictionary => dictionary.ToDictionary(
                pair => pair.Key,
                pair => ToPlainValue(pair.Value)),
            List<object?> list => list.Select(ToPlainValue).ToList(),
            _ => value,
        };
    }

    /// <summary>把 JSON 数组转成调用 params 方法用的 object?[]。</summary>
    private static object?[] ToObjectArray(object? value)
    {
        return value is List<object?> list ? list.ToArray() : Array.Empty<object?>();
    }

    /// <summary>
    /// 把 JSON 值转成“普通 C# 值”，喂给数据层函数：
    /// null / 字符串 / 布尔 / 数字 / 列表 / 字典，与 Python 侧 json.load 的结果形状对应。
    /// </summary>
    private static object? Plain(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Null:
                return null;
            case JsonValueKind.True:
                return true;
            case JsonValueKind.False:
                return false;
            case JsonValueKind.String:
                return element.GetString();
            case JsonValueKind.Number:
                if (element.TryGetInt32(out int integer))
                {
                    return integer;
                }

                return element.GetDouble();
            case JsonValueKind.Array:
                var list = new List<object?>();
                foreach (JsonElement item in element.EnumerateArray())
                {
                    list.Add(Plain(item));
                }

                return list;
            case JsonValueKind.Object:
                var dict = new Dictionary<string, object?>();
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    dict[property.Name] = Plain(property.Value);
                }

                return dict;
            default:
                return element.GetRawText();
        }
    }
}
