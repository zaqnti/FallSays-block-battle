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
            ["skilltext"] = MapSkillText(root.GetProperty("skilltext")),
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
