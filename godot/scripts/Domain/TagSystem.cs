// TagSystem.cs —— tag（标签）系统的 C# 版，对应 Python 版根目录的 tag_system.py。
//
// 迁移期间 Python 版是行为基准（oracle）：这里的拆分 / 校验 / 合并规则必须与它逐条一致，
// 由对拍脚本 tools/p1_verify.py 用同一批用例验证：Python 算一遍、C# 算一遍、结果逐条比对。
//
// tag 是给“效果 / 技能 / 特殊效果 / 方块”打的英文小写标记，本身不产生任何战斗效果，
// 只回答“这个东西带不带某个标记”。技能、方块、效果都调用 MergeTags 合并 tag，
// 不要各自再写一套合并逻辑（以后改规则只改这里）。
//
// 触发条件另用独立的 ttag 字段（不是 tag）：ttag 会进入技能自己的 tag 汇总，
// 但不会进入方块的 tag 汇总；所以本文件把“取 tag”和“取 ttag”分成两个入口。
//
// 写法约定：
//     · 只能用小写英文字母、数字、下划线，必须以小写字母开头，最长 32 个字符；
//     · 多个 tag 用英文逗号分隔（也认中文逗号），列表写法同样可以；
//     · 英文小写 id 裸写；不要用中文、大写字母或空格，否则启动时报中文错误。

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BallGame.Domain;

/// <summary>
/// tag 系统的公共零件：拆分、校验、合并。规则与 Python 版 tag_system.py 完全一致。
/// </summary>
public static class TagSystem
{
    /// <summary>单个 tag 的最大长度（字符）。</summary>
    public const int TagMaxLength = 32;

    /// <summary>触发条件专用的字段名（不能写成 tag）。</summary>
    public const string TriggerTagField = "ttag";

    // 合法 tag 的格式：以小写英文字母开头，后面只能是小写英文字母 / 数字 / 下划线。
    // 故意与 Python 版用同一条正则，保证边界行为（例如结尾换行）一致。
    private static readonly Regex TagPattern = new(@"^[a-z][a-z0-9_]*$", RegexOptions.Compiled);

    /// <summary>
    /// 把一份 tag 配置拆成 tag 列表（对应 Python 版 split_tag_names）。
    ///
    /// 参数 raw 可以是：null、字符串（"fire,burn" 或 "fire，burn"）、
    /// 列表/元组/集合，或者它们的嵌套混合。
    /// 返回：去掉前后空格的 tag 列表；空项会被丢掉。
    /// </summary>
    public static List<string> SplitTagNames(object? raw)
    {
        var result = new List<string>();
        if (raw is null)
        {
            return result;
        }

        if (raw is string text)
        {
            // 中文逗号也当成英文逗号，省得用户切换输入法时写错
            foreach (string part in text.Replace("，", ",").Split(','))
            {
                string trimmed = part.Trim();
                if (trimmed.Length > 0)
                {
                    result.Add(trimmed);
                }
            }

            return result;
        }

        // Python 版只把 list / tuple / set 当“容器”递归展开；C# 用 IEnumerable 表达同样意思。
        // 注意：字典（技能/效果配置块）不是 IEnumerable<object?>，会走下面的兜底分支，与 Python 版一致。
        if (raw is IEnumerable<object?> items)
        {
            foreach (object? item in items)
            {
                result.AddRange(SplitTagNames(item));
            }

            return result;
        }

        // 既不是字符串也不是容器：和 Python 版 str(raw).strip() 的行为一致（例如 123 → "123"、True → "True"）。
        string fallback = (raw.ToString() ?? string.Empty).Trim();
        if (fallback.Length > 0)
        {
            result.Add(fallback);
        }

        return result;
    }

    /// <summary>
    /// 这个 tag 是否符合写法约定（对应 Python 版 is_valid_tag）。
    /// 与 Python 版一样：传入的不是字符串时直接算不合法（返回 false）。
    /// </summary>
    public static bool IsValidTag(object? value)
    {
        return value is string tag
            && tag.Length > 0
            && tag.Length <= TagMaxLength
            && TagPattern.IsMatch(tag);
    }

    /// <summary>
    /// 按出现顺序合并多份 tag，并去掉重复项（先出现的排前面，对应 Python 版 merge_tags）。
    ///
    /// 这是“自动继承”的统一入口：技能 tag、方块 tag 都调用它合并，
    /// 避免同一份逻辑写成两三种版本、以后改规则时漏改。
    /// </summary>
    public static List<string> MergeTags(params object?[] sources)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>();
        if (sources is null)
        {
            return result;
        }

        foreach (object? source in sources)
        {
            foreach (string tag in SplitTagNames(source))
            {
                if (seen.Add(tag))
                {
                    result.Add(tag);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// 取一个技能/效果/特殊效果配置块里的 tag；不是字典或没写时返回空列表
    /// （对应 Python 版 section_tags）。
    /// </summary>
    public static List<string> SectionTags(object? section)
    {
        if (section is not IDictionary<string, object?> dict)
        {
            return new List<string>();
        }

        return dict.TryGetValue("tag", out object? value) ? MergeTags(value) : MergeTags();
    }

    /// <summary>
    /// 取一个触发条件配置块里的 ttag；不是字典或没写时返回空列表
    /// （对应 Python 版 section_trigger_tags）。
    /// </summary>
    public static List<string> SectionTriggerTags(object? section)
    {
        if (section is not IDictionary<string, object?> dict)
        {
            return new List<string>();
        }

        return dict.TryGetValue(TriggerTagField, out object? value) ? MergeTags(value) : MergeTags();
    }

    /// <summary>
    /// 检查一份 tag 配置的写法，返回中文错误列表（空列表 = 没问题，对应 Python 版 validate_tags）。
    ///
    /// 参数 raw   —— 原始配置（字符串 / 列表 / null 都行）；
    ///      label —— 出错时写在最前面的说明，例如 "技能“回血”的效果"。
    /// </summary>
    public static List<string> ValidateTags(object? raw, string label)
    {
        var errors = new List<string>();
        foreach (string tag in SplitTagNames(raw))
        {
            if (!IsValidTag(tag))
            {
                errors.Add(
                    $"{label}的 tag“{tag}”不合法：只能用小写英文字母、数字和下划线，" +
                    $"必须以小写字母开头，最长 {TagMaxLength} 个字符。");
            }
        }

        return errors;
    }
}
