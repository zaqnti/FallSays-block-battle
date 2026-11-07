// SkillParser.cs —— 技能配置文本的语法解析器。
//
// 对应 Python 版 skill_loader.py 里的 Parser 类（parse_document / parse_fields /
// parse_section / parse_object / parse_value / parse_tag_values ……）。
//
// 它把 token 序列读成“原始结构”：
//     skill: <技能名> { 字段: 值 …… }
//     parameter: <别名> { type: 参数类型, { 参数名: 值 …… } }
// 这里只保证语法正确，不做“类型名认不认识”“参数名对不对”的字段校验——
// 那些由后面的切片（SkillConfig / SkillBuilder）负责。
//
// 文档里的值用 C# 的普通类型表示：
//     null / bool / long（整数）/ double（小数）/ string（裸写英文）
//     QuotedString（带引号文字）/ List<object?>（列表）/ Dictionary<string, object?>（对象）

using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BallGame.Domain;

/// <summary>解析一份技能配置文本后得到的原始结构。</summary>
public sealed class SkillParseResult
{
    public SkillParseResult(
        Dictionary<string, object?> skills,
        Dictionary<string, object?> parameters)
    {
        Skills = skills;
        Parameters = parameters;
    }

    /// <summary>技能名 → 字段表（还没做字段校验和类型映射）。</summary>
    public Dictionary<string, object?> Skills { get; }

    /// <summary>参数别名 → {type, params, line}。</summary>
    public Dictionary<string, object?> Parameters { get; }
}

/// <summary>把 SkillTokenizer 切出来的 token 读成技能/参数别名的原始结构。</summary>
public sealed class SkillParser
{
    private readonly List<SkillToken> tokens;
    private int index;

    public SkillParser(List<SkillToken> tokens)
    {
        this.tokens = tokens;
    }

    /// <summary>解析整份文档，返回 {技能名: 字段表} 和 {参数别名: 定义}。</summary>
    public SkillParseResult ParseDocument()
    {
        var skills = new Dictionary<string, object?>();
        var parameters = new Dictionary<string, object?>();
        while (Peek().Kind != "EOF")
        {
            if (Accept(",") is not null)
            {
                continue;
            }

            SkillToken token = Peek();
            if (token.Kind != "IDENT"
                || token.Value is not string keyword
                || (keyword != "skill" && keyword != "parameter"))
            {
                throw new ParseError(token.Line, "这里应该写 skill: 或 parameter:");
            }

            Next();
            Expect(":", $"{keyword} 后面应该写冒号");

            SkillToken nameToken = Peek();
            if (nameToken.Kind is not ("STRING" or "IDENT"))
            {
                throw new ParseError(nameToken.Line, $"{keyword} 后面应该写名字");
            }

            Next();
            string name;
            if (nameToken.Kind == "STRING")
            {
                name = (string)nameToken.Value!;
                if (IsAscii(name))
                {
                    throw new ParseError(nameToken.Line, "英文技能名/参数别名是变量，不要加引号");
                }
            }
            else
            {
                name = (string)nameToken.Value!;
            }

            Accept(",");
            if (keyword == "skill")
            {
                Expect("{", "技能名后面应该写 {");
                Dictionary<string, object?> fields = ParseFields();
                Expect("}", "技能内容缺少结束的 }");
                Accept(",");
                if (skills.ContainsKey(name))
                {
                    throw new ParseError(nameToken.Line, $"技能“{name}”重复了");
                }

                skills[name] = fields;
            }
            else
            {
                Dictionary<string, object?> section = ParseSection();
                Accept(",");
                if (parameters.ContainsKey(name))
                {
                    throw new ParseError(nameToken.Line, $"参数别名“{name}”重复了");
                }

                parameters[name] = section;
            }
        }

        return new SkillParseResult(skills, parameters);
    }

    // ======================================================================
    // 读 token 的小工具
    // ======================================================================

    private SkillToken Peek() => tokens[index];

    private SkillToken Next()
    {
        SkillToken token = tokens[index];
        if (token.Kind != "EOF")
        {
            index++;
        }

        return token;
    }

    private SkillToken? Accept(string kind)
    {
        if (Peek().Kind == kind)
        {
            return Next();
        }

        return null;
    }

    private SkillToken Expect(string kind, string message)
    {
        SkillToken token = Peek();
        if (token.Kind != kind)
        {
            throw new ParseError(token.Line, message);
        }

        return Next();
    }

    /// <summary>读第 offset 个 token 的种类；越界时当作 EOF（和 Python 版“最后一个一定是 EOF”等价）。</summary>
    private string KindAt(int offset)
    {
        int position = index + offset;
        return position >= 0 && position < tokens.Count ? tokens[position].Kind : "EOF";
    }

    private static bool IsAscii(string text) => text.All(character => character <= 127);

    // ======================================================================
    // 技能内容与字段
    // ======================================================================

    /// <summary>读技能名后面的 { 字段: 值 …… }，直到遇到 }（不消耗它）。</summary>
    private Dictionary<string, object?> ParseFields()
    {
        var fields = new Dictionary<string, object?>();
        while (Peek().Kind != "}")
        {
            if (Peek().Kind == "EOF")
            {
                throw new ParseError(Peek().Line, "技能内容缺少结束的 }");
            }

            if (Accept(",") is not null)
            {
                continue;
            }

            string key = ParseKey();
            Expect(":", $"字段“{key}”后面应该写冒号");
            if (key is "condition" or "effect" or "special" or "触发条件" or "效果" or "特殊效果")
            {
                List<object?> values = ParseSectionValue();
                string canonical = key switch
                {
                    "condition" => "触发条件",
                    "effect" => "效果",
                    "special" => "特殊效果",
                    _ => key,
                };
                AddListField(fields, canonical, values);
            }
            else if (key is "tag" or "标签")
            {
                // 技能自己的“额外 tag”；效果里的 tag 由 SkillBuilder 自动汇总。
                List<string> values = ParseTagValues();
                AddListField(fields, "tag", values.Cast<object?>().ToList());
            }
            else
            {
                fields[key] = ParseValue();
            }

            Accept(",");
        }

        return fields;
    }

    /// <summary>把 values 追加到 fields[key] 的列表里（对应 Python 的 setdefault(...).extend(...)）。</summary>
    private static void AddListField(
        Dictionary<string, object?> fields,
        string key,
        List<object?> values)
    {
        if (fields.TryGetValue(key, out object? existing) && existing is List<object?> list)
        {
            list.AddRange(values);
            return;
        }

        fields[key] = new List<object?>(values);
    }

    /// <summary>读字段名；英文字段名不允许加引号，中文必须加引号。</summary>
    private string ParseKey()
    {
        SkillToken token = Peek();
        if (token.Kind is not ("IDENT" or "STRING"))
        {
            throw new ParseError(token.Line, "这里应该写字段名");
        }

        Next();
        if (token.Kind == "STRING")
        {
            string text = (string)token.Value!;
            if (IsAscii(text))
            {
                throw new ParseError(token.Line, "英文字段名是变量，不要加引号");
            }

            return text;
        }

        return (string)token.Value!;
    }

    /// <summary>
    /// 读 tag: 后面的值，支持下面几种写法（逗号可写可不写）：
    ///     tag: fire
    ///     tag: fire, burn
    ///     tag: "fire,burn"
    ///     tag: [fire, burn]
    /// 这里只负责拆成字符串列表，格式校验在 SkillBuilder 里统一做。
    /// </summary>
    private List<string> ParseTagValues()
    {
        if (Peek().Kind == "[")
        {
            return TagSystem.SplitTagNames(ParseValue());
        }

        var values = new List<string>();
        while (true)
        {
            SkillToken token = Peek();
            if (token.Kind is not ("IDENT" or "STRING" or "NUMBER"))
            {
                break;
            }

            // 读到“字段名:”就停，别把下一个字段（例如 effect:）当成 tag 吃掉。
            if (values.Count > 0 && token.Kind == "IDENT" && KindAt(1) == ":")
            {
                break;
            }

            if (token.Kind == "STRING")
            {
                values.AddRange(TagSystem.SplitTagNames(Next().Value));
            }
            else
            {
                values.Add(ToTagText(Next().Value));
            }

            // 下一个 token：逗号 / 下一个 tag / 字段名 / 结束符，分别处理。
            SkillToken nextToken = Peek();
            if (nextToken.Kind == ",")
            {
                string following = KindAt(1);
                if (following is "}" or "]" or "EOF" or ",")
                {
                    break;
                }

                if (following == "IDENT" && KindAt(2) == ":")
                {
                    break;
                }

                Next(); // 吃掉逗号，继续读下一个 tag
                continue;
            }

            if (nextToken.Kind is "IDENT" or "STRING" or "NUMBER")
            {
                if (nextToken.Kind == "IDENT" && KindAt(1) == ":")
                {
                    break;
                }

                continue; // 逗号省略了，继续读
            }

            break;
        }

        return values;
    }

    /// <summary>把 tag 位置上的 token 值转成字符串（对应 Python 的 str(value)）。</summary>
    private static string ToTagText(object? value)
    {
        return value switch
        {
            null => "None",
            bool flag => flag ? "True" : "False",
            long integer => integer.ToString(System.Globalization.CultureInfo.InvariantCulture),
            double number => number.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty,
        };
    }

    // ======================================================================
    // 触发条件 / 效果 / 特殊效果（统称 section）
    // ======================================================================

    /// <summary>读 section 的值：可以是一个 {…}，也可以是 [{…}, {…}] 列表。</summary>
    private List<object?> ParseSectionValue()
    {
        if (Peek().Kind == "[")
        {
            Next();
            var values = new List<object?>();
            while (Peek().Kind != "]")
            {
                if (Peek().Kind == "EOF")
                {
                    throw new ParseError(Peek().Line, "列表缺少结束的 ]");
                }

                values.Add(ParseSection());
                Accept(",");
            }

            Next();
            return values;
        }

        return [ParseSection()];
    }

    /// <summary>读一个 { type: …, tag: …, { 参数 } } 结构。</summary>
    private Dictionary<string, object?> ParseSection()
    {
        int startLine = Peek().Line;
        Expect("{", "触发条件/效果后面应该写 {");
        object? sectionType = null;
        var parameters = new Dictionary<string, object?>();
        var tags = new List<string>();
        var triggerTags = new List<string>();
        while (Peek().Kind != "}")
        {
            if (Peek().Kind == "EOF")
            {
                throw new ParseError(Peek().Line, "触发条件/效果缺少结束的 }");
            }

            if (Accept(",") is not null)
            {
                continue;
            }

            // 直接写 { … } 的部分都算参数（Python 版用 parse_object()）。 
            if (Peek().Kind == "{")
            {
                MergeInto(parameters, ParseObject());
                continue;
            }

            string key = ParseKey();
            Expect(":", $"字段“{key}”后面应该写冒号");
            if (key is "type" or "类型")
            {
                sectionType = ParseValue();
            }
            else if (key is "params" or "参数")
            {
                MergeInto(parameters, ParseObject());
            }
            else if (key is "tag" or "标签")
            {
                tags.AddRange(ParseTagValues());
            }
            else if (key == TagSystem.TriggerTagField)
            {
                // 触发条件专用的 ttag：只进技能汇总，不进方块汇总。
                triggerTags.AddRange(ParseTagValues());
            }
            else
            {
                parameters[key] = ParseValue();
            }

            Accept(",");
        }

        Next();
        if (sectionType is not (string or QuotedString))
        {
            throw new ParseError(startLine, "触发条件/效果缺少 type");
        }

        if (sectionType is QuotedString quoted && quoted.IsAscii)
        {
            throw new ParseError(startLine, "英文类型名是变量，不要加引号");
        }

        var section = new Dictionary<string, object?>
        {
            ["type"] = sectionType,
            ["params"] = parameters,
            ["line"] = (long)startLine,
        };
        if (tags.Count > 0)
        {
            section["tag"] = tags.Cast<object?>().ToList();
        }

        if (triggerTags.Count > 0)
        {
            section[TagSystem.TriggerTagField] = triggerTags.Cast<object?>().ToList();
        }

        return section;
    }

    /// <summary>读一个 { 参数名: 值 …… } 对象（可以单独出现在 section 里，也可以写在 params: 后面）。</summary>
    private Dictionary<string, object?> ParseObject()
    {
        Expect("{", "参数后面应该写 {");
        var result = new Dictionary<string, object?>();
        int count = tokens.Count;
        while (Peek().Kind != "}")
        {
            if (Peek().Kind == "EOF")
            {
                throw new ParseError(Peek().Line, "参数缺少结束的 }");
            }

            if (Accept(",") is not null)
            {
                continue;
            }

            string key = ParseKey();
            Expect(":", $"参数“{key}”后面应该写冒号");
            object? value = ParseValue();

            // bind 可以一次写多个方块名：bind: "火焰方块", "冰块"
            bool nextOk = index + 2 < count
                && KindAt(1) is "STRING" or "NUMBER" or "IDENT"
                && KindAt(2) != ":";
            if (key is "bind" or "绑定" && Peek().Kind == "," && nextOk)
            {
                var values = new List<object?> { value };
                while (Peek().Kind == ","
                       && index + 2 < count
                       && KindAt(1) is "STRING" or "NUMBER" or "IDENT"
                       && KindAt(2) != ":")
                {
                    Next();
                    values.Add(ParseValue());
                }

                result[key] = values;
            }
            else
            {
                result[key] = value;
            }

            Accept(",");
        }

        Next();
        return result;
    }

    /// <summary>读一个值：字符串 / 数字 / 布尔 / null / 列表 / 对象。</summary>
    private object? ParseValue()
    {
        SkillToken token = Peek();
        if (token.Kind == "STRING")
        {
            Next();
            return new QuotedString((string)token.Value!);
        }

        if (token.Kind == "NUMBER")
        {
            Next();
            return token.Value;
        }

        if (token.Kind == "IDENT")
        {
            Next();
            return (string)token.Value! switch
            {
                "true" => true,
                "false" => false,
                "null" => null,
                string text => text,
            };
        }

        if (token.Kind == "{")
        {
            return ParseObject();
        }

        if (token.Kind == "[")
        {
            Next();
            var values = new List<object?>();
            while (Peek().Kind != "]")
            {
                if (Peek().Kind == "EOF")
                {
                    throw new ParseError(Peek().Line, "列表缺少结束的 ]");
                }

                values.Add(ParseValue());
                Accept(",");
            }

            Next();
            return values;
        }

        throw new ParseError(token.Line, "这里应该写一个值");
    }

    /// <summary>把 source 里的键值合并进 target（对应 Python 的 dict.update）。</summary>
    private static void MergeInto(
        Dictionary<string, object?> target,
        Dictionary<string, object?> source)
    {
        foreach (KeyValuePair<string, object?> pair in source)
        {
            target[pair.Key] = pair.Value;
        }
    }
}
