// SkillDescription.cs —— P1 数据层：技能说明配置（技能说明配置.txt）的 C# 解析器。
//
// 对应 Python 版 skill_loader.py 的 load_description_file()：
//     读取“英文id = 中文描述”的行，按 [技能] / [特殊效果] / [buff] 三个分组收集；
//     返回三个字典 + 中文错误列表，由启动流程合并进技能图鉴 / 特殊效果图鉴 / 状态图鉴。
//
// 文件格式（和 技能说明配置.txt 顶部注释一致）：
//     [技能] / [特殊效果] / [buff] 是分组行；
//     分组行下面每行写“英文id = 中文描述”，等号只认第一个（也认全角＝）；
//     空行与 # 开头的整行注释跳过。
//
// 注意：这里只负责“读文件 + 拆行 + 查格式”，不负责把说明写进图鉴——
// 那一步是 ConfigData.ApplyDescriptions()，由 GameDataLoader 在启动时按顺序调用。

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace BallGame.Domain;

/// <summary>技能说明配置的解析结果：三个分组字典 + 中文错误列表。</summary>
public sealed class SkillDescriptionResult
{
    /// <summary>技能 id → 中文描述（来自 [技能] 分组）。</summary>
    public Dictionary<string, string> SkillDescriptions { get; } = new(StringComparer.Ordinal);

    /// <summary>特殊效果 id → 中文描述（来自 [特殊效果] 分组）。</summary>
    public Dictionary<string, string> EffectDescriptions { get; } = new(StringComparer.Ordinal);

    /// <summary>buff（状态）id → 中文描述（来自 [buff] 分组）。</summary>
    public Dictionary<string, string> BuffDescriptions { get; } = new(StringComparer.Ordinal);

    /// <summary>中文错误列表；每条都已经带上“技能说明配置.txt 第 N 行：”前缀（能找到行号时）。</summary>
    public List<string> Errors { get; } = new();

    /// <summary>空结果（文件不存在时只用内置说明）。</summary>
    public static SkillDescriptionResult Empty() => new();
}

/// <summary>技能说明配置的读取与解析（对应 Python 版 skill_loader.load_description_file）。</summary>
public static class SkillDescription
{
    /// <summary>配置文件名，只用于错误提示。</summary>
    private const string FileDisplayName = "技能说明配置.txt";

    /// <summary>id 规则：小写英文字母开头，后面可以跟小写字母、数字、下划线。</summary>
    private static readonly Regex IdPattern = new(@"^[a-z][a-z0-9_]*$", RegexOptions.Compiled);

    /// <summary>读取技能说明配置文件。
    /// 文件路径为空 / 文件不存在时返回带中文错误的空结果（Python 版同样返回错误而不是崩溃）。
    /// </summary>
    public static SkillDescriptionResult LoadDescriptionFile(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return MissingFile(path);
        }

        string text;
        try
        {
            // File.ReadAllText 的 Encoding.UTF8 会自动去掉 BOM，等价 Python 的 utf-8-sig。
            text = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception error)
        {
            var failed = new SkillDescriptionResult();
            failed.Errors.Add($"读取技能说明配置文件失败：{error.Message}");
            return failed;
        }

        return Parse(text);
    }

    /// <summary>构造“找不到文件”的空结果（游戏内由 GameDataLoader 在文件缺失时调用）。</summary>
    public static SkillDescriptionResult MissingFile(string? path)
    {
        var missing = new SkillDescriptionResult();
        missing.Errors.Add($"{FileDisplayName}：找不到技能说明配置文件（{path}）。");
        return missing;
    }

    /// <summary>解析技能说明配置文本（对拍台直接传文本用；游戏内走 LoadDescriptionFile）。</summary>
    public static SkillDescriptionResult Parse(string text)
    {
        var result = new SkillDescriptionResult();

        // 统一换行后按行切；行号从 1 开始，和 Python enumerate(raw_lines, 1) 一致。
        string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        string? section = null; // "skill" / "effect" / "buff"；不在分组里时为 null

        for (int index = 0; index < lines.Length; index++)
        {
            int lineNumber = index + 1;
            string line = lines[index].Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            // 分组行：[技能] / [特殊效果] / [buff]；不认识的分组报错并清空当前分组。
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                string sectionName = line[1..^1].Trim();
                section = sectionName switch
                {
                    "技能" => "skill",
                    "特殊效果" => "effect",
                    "buff" => "buff",
                    _ => null,
                };
                if (section is null)
                {
                    result.Errors.Add(
                        $"{FileDisplayName} 第 {lineNumber} 行：不认识的分组“{sectionName}”（只能写 [技能] / [特殊效果] / [buff]）。");
                }

                continue;
            }

            // 等号：优先半角 =，没有时认全角＝；等号只取第一个。
            string? separator = line.Contains('=') ? "=" : (line.Contains('＝') ? "＝" : null);
            if (separator is null)
            {
                result.Errors.Add(
                    $"{FileDisplayName} 第 {lineNumber} 行：缺少等号，应写成“英文id = 中文描述”。");
                continue;
            }

            int separatorIndex = line.IndexOf(separator, StringComparison.Ordinal);
            string key = line[..separatorIndex].Trim();
            string description = line[(separatorIndex + separator.Length)..].Trim();

            if (!IdPattern.IsMatch(key))
            {
                result.Errors.Add(
                    $"{FileDisplayName} 第 {lineNumber} 行：id“{key}”不合法（只能用小写英文字母、数字、下划线）。");
                continue;
            }

            if (description.Length == 0)
            {
                result.Errors.Add(
                    $"{FileDisplayName} 第 {lineNumber} 行：id“{key}”的描述是空的。");
                continue;
            }

            Dictionary<string, string>? target = section switch
            {
                "skill" => result.SkillDescriptions,
                "effect" => result.EffectDescriptions,
                "buff" => result.BuffDescriptions,
                _ => null,
            };
            if (target is null)
            {
                result.Errors.Add(
                    $"{FileDisplayName} 第 {lineNumber} 行：这一行不在 [技能] / [特殊效果] / [buff] 分组里。");
                continue;
            }

            if (target.ContainsKey(key))
            {
                result.Errors.Add(
                    $"{FileDisplayName} 第 {lineNumber} 行：id“{key}”重复写了（同一个分组里只能写一次）。");
                continue;
            }

            target[key] = description;
        }

        return result;
    }
}
