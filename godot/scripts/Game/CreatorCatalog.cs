using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using Godot;
using FileAccess = Godot.FileAccess;

namespace BallGame.Game;

/// <summary>创作者名单里的一条记录。</summary>
public sealed class CreatorEntry
{
    /// <summary>显示在名单里的名字。</summary>
    public string Name { get; init; } = "";

    /// <summary>点击名字后弹出的详细说明；为空表示这个人没有详细说明，点击不弹窗。</summary>
    public string Description { get; init; } = "";

    /// <summary>有没有详细说明（空白字符也算没有）。</summary>
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
}

/// <summary>创作者页的一个板块（例如「游戏设计」）。</summary>
public sealed class CreatorSection
{
    /// <summary>板块标题，显示在名单最上面。</summary>
    public string Title { get; init; } = "";

    /// <summary>这个板块里的创作者，按 JSON 里的顺序从上到下显示。</summary>
    public List<CreatorEntry> Creators { get; } = new();
}

/// <summary>
/// 读取创作者名单 <c>res://assets/data/creators.json</c>。
///
/// 数据格式：
/// <code>
/// {
///   "sections": [
///     {
///       "title": "游戏设计",
///       "creators": [
///         { "name": "某某", "description": "详细说明（可以留空）" }
///       ]
///     }
///   ]
/// }
/// </code>
///
/// 名单是给玩家看的，不是战斗数据：读不到 / 格式不对时只打印警告并显示空板块，
/// 不影响游戏启动和战斗。板块顺序完全按 JSON 数组顺序，不在代码里写死四个名字。
/// </summary>
public static class CreatorCatalog
{
    /// <summary>创作者名单文件（会随导出包一起打包）。</summary>
    public const string DataPath = "res://assets/data/creators.json";

    /// <summary>默认四个板块：仅在文件缺失 / 解析失败 / 没有板块时兜底显示标题。</summary>
    private static readonly string[] FallbackTitles = { "游戏设计", "游戏代码", "创意提供", "赞助" };

    /// <summary>读取整份名单；任何读取问题都返回四个空板块，保证页面永远能打开。</summary>
    public static List<CreatorSection> Load()
    {
        List<CreatorSection> fallback = BuildFallback();
        if (!FileAccess.FileExists(DataPath))
        {
            GD.PushWarning($"[CREATORS] 找不到创作者名单文件：{DataPath}，显示空板块");
            return fallback;
        }

        string text = FileAccess.GetFileAsString(DataPath);
        if (string.IsNullOrWhiteSpace(text))
        {
            GD.PushWarning($"[CREATORS] 创作者名单文件是空的：{DataPath}，显示空板块");
            return fallback;
        }

        try
        {
            JsonNode? root = JsonNode.Parse(text);
            if (root is not JsonObject rootObject || rootObject["sections"] is not JsonArray sectionArray)
            {
                GD.PushWarning($"[CREATORS] 创作者名单缺少 sections 数组：{DataPath}，显示空板块");
                return fallback;
            }

            var sections = new List<CreatorSection>();
            foreach (JsonNode? sectionNode in sectionArray)
            {
                if (sectionNode is not JsonObject sectionObject)
                {
                    continue;
                }

                string title = ReadString(sectionObject, "title");
                if (string.IsNullOrWhiteSpace(title))
                {
                    title = sections.Count < FallbackTitles.Length
                        ? FallbackTitles[sections.Count]
                        : "未命名板块";
                }

                var section = new CreatorSection { Title = title };
                if (sectionObject["creators"] is JsonArray creatorArray)
                {
                    foreach (JsonNode? creatorNode in creatorArray)
                    {
                        if (creatorNode is not JsonObject creatorObject)
                        {
                            continue;
                        }

                        string name = ReadString(creatorObject, "name");
                        if (string.IsNullOrWhiteSpace(name))
                        {
                            // 空名字没有可点的文字，直接跳过，避免页面上出现一行空白。
                            continue;
                        }

                        section.Creators.Add(new CreatorEntry
                        {
                            Name = name,
                            Description = ReadString(creatorObject, "description"),
                        });
                    }
                }

                sections.Add(section);
            }

            return sections.Count > 0 ? sections : fallback;
        }
        catch (Exception error)
        {
            GD.PushWarning($"[CREATORS] 创作者名单解析失败：{DataPath}，{error.Message}");
            return fallback;
        }
    }

    /// <summary>四个空板块，用于文件缺失或格式错误时的兜底画面。</summary>
    private static List<CreatorSection> BuildFallback()
    {
        var sections = new List<CreatorSection>();
        foreach (string title in FallbackTitles)
        {
            sections.Add(new CreatorSection { Title = title });
        }

        return sections;
    }

    /// <summary>安全读取一个字符串字段：类型不对 / 不存在都当空串，并去掉首尾空白。</summary>
    private static string ReadString(JsonObject source, string key)
    {
        return source[key] is JsonValue value && value.TryGetValue(out string? text)
            ? (text ?? "").Trim()
            : "";
    }
}
