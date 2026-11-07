// GameDataLoader.cs —— P1 数据层：把“内置数据 + 玩家可编辑配置”拼成启动后的完整游戏数据。
//
// 对应 Python 版 config.py 在 import 阶段做的事（顺序也一致）：
//     1. 读 config.py 里的内置图鉴（C# 侧 = tools/export_config_data.py 导出的 config.json）；
//     2. 读 技能配置.txt：自定义技能覆盖/新增到技能图鉴，参数别名单独保存（P2 战斗解析要用）；
//     3. 读 技能说明配置.txt：把中文说明写进技能 / 特殊效果 / buff 的 description 字段；
//     4. 收集所有中文错误（配置写错时游戏启动应能看到原因，而不是闪退）。
//
// 为什么单独一个类：
//     ConfigData 只负责“读 JSON、校验 JSON”；SkillBuilder / SkillDescription 只负责“读文本配置”；
//     真正把三者按启动顺序拼起来的是本类。P1Verify 对拍台和 Main.cs 启动流程都调用它，
//     保证“对拍时验证的合并逻辑”和“游戏实际启动时用的合并逻辑”是同一份代码。
//
// 本类不依赖 Godot：游戏内由 Main.cs 用 FileAccess 读出文本后调用 LoadFromTexts，
// 对拍工具用 LoadFromFiles 直接读磁盘；两条路径最终都走同一个 Merge()。

using System;
using System.Collections.Generic;
using System.IO;

namespace BallGame.Domain;

/// <summary>启动加载结果：合并后的配置数据 + 参数别名 + 说明字典 + 全部中文错误。</summary>
public sealed class GameDataResult
{
    internal GameDataResult(
        ConfigData data,
        Dictionary<string, object?> parameterAliases,
        SkillDescriptionResult descriptions,
        List<string> errors,
        int customSkillCount)
    {
        Data = data;
        ParameterAliases = parameterAliases;
        Descriptions = descriptions;
        Errors = errors;
        CustomSkillCount = customSkillCount;
    }

    /// <summary>合并后的配置数据（内置 + 技能配置.txt 自定义技能 + 技能说明配置.txt 说明）。</summary>
    public ConfigData Data { get; }

    /// <summary>技能配置.txt 里定义的参数别名（P2 战斗解析会用到；P1 只做数据一致性检查）。</summary>
    public Dictionary<string, object?> ParameterAliases { get; }

    /// <summary>技能说明配置.txt 解析出的三个分组字典。</summary>
    public SkillDescriptionResult Descriptions { get; }

    /// <summary>启动合并阶段全部中文错误（技能配置解析 + 技能说明解析 + 说明 id 找不到等）。</summary>
    public List<string> Errors { get; }

    /// <summary>技能配置.txt 里自定义技能的数量（用于启动日志）。</summary>
    public int CustomSkillCount { get; }
}

/// <summary>启动数据加载器：内置 config.json + 技能配置.txt + 技能说明配置.txt。</summary>
public static class GameDataLoader
{
    /// <summary>
    /// 从磁盘文件加载（对拍工具 / 控制台环境用）。
    /// configPath 必须存在；skillConfigPath / descriptionPath 可以为空或不存在（按 Python 版约定给中文错误）。
    /// </summary>
    public static GameDataResult LoadFromFiles(
        string configPath, string? skillConfigPath, string? descriptionPath)
    {
        ConfigData data = ConfigData.LoadFromFile(configPath);
        SkillBuildResult skillResult = SkillBuilder.LoadSkillFile(skillConfigPath);
        SkillDescriptionResult descriptions = SkillDescription.LoadDescriptionFile(descriptionPath);
        return Merge(data, skillResult, descriptions);
    }

    /// <summary>
    /// 从内存文本加载（Godot 游戏内用 FileAccess 读出文本后调用，避开 res:// 与磁盘路径差异）。
    /// skillConfigText 为 null 表示没有技能配置文件；descriptionText 为 null 表示说明文件缺失。
    /// </summary>
    public static GameDataResult LoadFromTexts(
        string configJson, string? skillConfigText, string? descriptionText)
    {
        ConfigData data = ConfigData.Load(configJson);
        SkillBuildResult skillResult = string.IsNullOrEmpty(skillConfigText)
            ? SkillBuildResult.Empty()
            : SkillBuilder.ParseSkills(skillConfigText);
        SkillDescriptionResult descriptions = descriptionText is null
            ? SkillDescription.MissingFile("技能说明配置.txt")
            : SkillDescription.Parse(descriptionText);
        return Merge(data, skillResult, descriptions);
    }

    /// <summary>
    /// 按 Python config.py 的启动顺序合并：
    /// 先并入自定义技能，再把说明写进合并后的图鉴（所以自定义技能也能被说明配置覆盖）。
    /// </summary>
    private static GameDataResult Merge(
        ConfigData data, SkillBuildResult skillResult, SkillDescriptionResult descriptions)
    {
        var errors = new List<string>(skillResult.Errors);
        errors.AddRange(data.ApplyCustomSkills(skillResult.Skills));
        errors.AddRange(data.ApplyDescriptions(descriptions));
        return new GameDataResult(
            data,
            skillResult.Parameters,
            descriptions,
            errors,
            skillResult.Skills.Count);
    }
}
