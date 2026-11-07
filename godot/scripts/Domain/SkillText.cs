// SkillText.cs —— 技能配置文本的词法器。
//
// 对应 Python 版 skill_loader.py 里的 Token / QuotedString / ParseError / tokenize。
// 它只负责“把 技能配置.txt 的文本切成一个个 token”，不理解技能含义；
// 语法结构由 SkillParser.cs 负责，字段含义由后面的切片负责。
//
// Python 版把“带引号的字符串”做成了 str 的子类 QuotedString，用来区分
// “英文变量（裸写）”和“文字内容（引号）”。C# 没有这种子类技巧，这里用一个
// 独立的 QuotedString 类来包一层，后面做字段校验时用 `is QuotedString` 判断。

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace BallGame.Domain;

/// <summary>技能配置文本里的一个词法单元（token）。</summary>
public sealed class SkillToken
{
    public SkillToken(string kind, object? value, int line)
    {
        Kind = kind;
        Value = value;
        Line = line;
    }

    /// <summary>token 种类："{" "}" "[" "]" ":" "," 或 STRING / NUMBER / IDENT / EOF。</summary>
    public string Kind { get; }

    /// <summary>token 的值：符号 token 的 value 等于它的种类字符；字符串/数字是解析后的值。</summary>
    public object? Value { get; }

    /// <summary>这个 token 在原文里的行号（从 1 开始）。</summary>
    public int Line { get; }

    public override string ToString() => $"SkillToken({Kind}, {Value}, line={Line})";
}

/// <summary>
/// 带引号的字符串：用来区分“英文变量（裸写）”和“文字内容（引号）”。
/// 对应 Python 版的 QuotedString；例如 display_name 必须是它，否则启动报错。
/// </summary>
public sealed class QuotedString
{
    public QuotedString(string value)
    {
        Value = value;
    }

    /// <summary>去掉引号后的文字内容。</summary>
    public string Value { get; }

    /// <summary>是否全是 ASCII 字符（对应 Python 的 str.isascii()）。</summary>
    public bool IsAscii => Value.All(character => character <= 127);

    public override string ToString() => Value;
}

/// <summary>技能配置文本的解析错误：带行号 + 中文说明，对应 Python 版的 ParseError。</summary>
public sealed class ParseError : Exception
{
    public ParseError(int line, string message) : base(message)
    {
        Line = line;
    }

    /// <summary>出错的行号（从 1 开始）。</summary>
    public int Line { get; }

    public override string ToString() => $"第 {Line} 行：{Message}";
}

/// <summary>把技能配置文本切成 token；支持 # 和 // 注释、单/双引号字符串、中英文。</summary>
public static class SkillTokenizer
{
    /// <summary>全角标点 → 半角标点；Python 版用 str.maketrans 做同样的事。</summary>
    private static readonly Dictionary<char, char> Fullwidth = new()
    {
        ['，'] = ',', ['：'] = ':', ['｛'] = '{', ['｝'] = '}', ['［'] = '[', ['］'] = ']',
        ['“'] = '"', ['”'] = '"', ['‘'] = '\'', ['’'] = '\'',
    };

    /// <summary>把全角标点替换成半角，方便后面统一处理。</summary>
    public static string TranslateFullwidth(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (char character in text)
        {
            builder.Append(Fullwidth.TryGetValue(character, out char mapped) ? mapped : character);
        }

        return builder.ToString();
    }

    /// <summary>把整段文本切成 token，最后一定补一个 EOF。</summary>
    public static List<SkillToken> Tokenize(string text)
    {
        text = TranslateFullwidth(text);
        var tokens = new List<SkillToken>();
        int index = 0;
        int line = 1;
        int length = text.Length;

        while (index < length)
        {
            char current = text[index];

            // 空格、制表符、回车直接跳过；换行要记行号。
            if (current is ' ' or '\t' or '\r')
            {
                index++;
                continue;
            }

            if (current == '\n')
            {
                line++;
                index++;
                continue;
            }

            // # 注释：一直吃到行尾。
            if (current == '#')
            {
                while (index < length && text[index] != '\n')
                {
                    index++;
                }

                continue;
            }

            // // 注释：同样吃到行尾。
            if (current == '/' && index + 1 < length && text[index + 1] == '/')
            {
                while (index < length && text[index] != '\n')
                {
                    index++;
                }

                continue;
            }

            // 结构符号本身就是一个 token，value 也记成这个符号。
            if ("{}[]:,".Contains(current))
            {
                tokens.Add(new SkillToken(current.ToString(), current.ToString(), line));
                index++;
                continue;
            }

            // 单/双引号字符串：允许反斜杠转义；字符串不能跨行。
            if (current is '"' or '\'')
            {
                char quote = current;
                int startLine = line;
                index++;
                var chars = new StringBuilder();
                while (index < length && text[index] != quote)
                {
                    if (text[index] == '\n')
                    {
                        throw new ParseError(startLine, "字符串没有在同一行结束");
                    }

                    if (text[index] == '\\' && index + 1 < length)
                    {
                        index++;
                        chars.Append(text[index]);
                    }
                    else
                    {
                        chars.Append(text[index]);
                    }

                    index++;
                }

                if (index >= length)
                {
                    throw new ParseError(startLine, "字符串缺少结束引号");
                }

                index++;
                tokens.Add(new SkillToken("STRING", chars.ToString(), startLine));
                continue;
            }

            // 数字：整数或小数；负号只在后面紧跟数字时才算数字的一部分。
            if (char.IsDigit(current) || (current == '-' && index + 1 < length && char.IsDigit(text[index + 1])))
            {
                int start = index;
                index++;
                while (index < length && (char.IsDigit(text[index]) || text[index] == '.'))
                {
                    index++;
                }

                string raw = text[start..index];
                object value;
                if (raw.Contains('.'))
                {
                    if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
                    {
                        throw new ParseError(line, $"数字写错了：{raw}");
                    }

                    value = number;
                }
                else
                {
                    if (!long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long number))
                    {
                        throw new ParseError(line, $"数字写错了：{raw}");
                    }

                    value = number;
                }

                tokens.Add(new SkillToken("NUMBER", value, line));
                continue;
            }

            // 英文标识符 / 下划线开头的名字；中文必须先加引号，所以裸写中文直接报错。
            if (char.IsLetter(current) || current == '_' || IsCjk(current))
            {
                int start = index;
                index++;
                while (index < length
                       && (char.IsLetterOrDigit(text[index]) || text[index] == '_' || IsCjk(text[index])))
                {
                    index++;
                }

                string raw = text[start..index];
                foreach (char character in raw)
                {
                    if (character > 127)
                    {
                        throw new ParseError(line, $"中文必须加引号：{raw}");
                    }
                }

                tokens.Add(new SkillToken("IDENT", raw, line));
                continue;
            }

            throw new ParseError(line, $"不认识的字符：'{current}'");
        }

        tokens.Add(new SkillToken("EOF", "", line));
        return tokens;
    }

    /// <summary>是否是汉字范围（CJK 统一表意文字）。</summary>
    private static bool IsCjk(char character) => character >= '\u4e00' && character <= '\u9fff';
}
