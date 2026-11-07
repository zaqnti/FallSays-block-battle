// ConfigData.cs —— 数据层：config.json 的 C# 侧数据容器。
//
// 数据来源：
//     godot/assets/data/config.json（Godot 版唯一的数值来源，可以直接改）。
//     原 Python 版 config.py 已于 2026-11-07 删除（tag python-version-final 可恢复），
//     本类负责解析这份 JSON，并在启动时把 技能配置.txt / 技能说明配置.txt 合并进来。
//
// 为什么用“JSON 数据文件 + 强类型读取”而不是把 500 多个常量手抄成 C# 代码：
//     1. 数值集中在一个可读文件里，改数值不需要改代码、也不需要重新编译；
//     2. JSON 可以进 git，C# 版不依赖 Python 就能启动；
//     3. 战斗、界面用到哪个常量，在 C# 里加一个读取方法即可，不用一次抄完；
//     4. 手改 C# 常量容易和数据文件不一致，统一从 JSON 读可以避免两套数值。
//
// 区块说明（JSON 最外层）：
//     constants —— 528 条普通常量（颜色、字号、位置、玩法数值……），按 config.json 里的顺序；
//     blocks    —— 方块图鉴，本类把它解析成强类型 BlockDef；
//     skills    —— 技能图鉴的“内置原始数据”，保持 JSON 结构，由 SkillBuilder / BattleRulesFactory 解释；
//     effects   —— 特殊效果图鉴，同上；
//     statuses  —— 状态图鉴，同上。
//
// 注意：技能配置.txt / 技能说明配置.txt 里的自定义技能和说明**不在**这份 JSON 里，
// 它们由 P1 切片 3b 的 C# 版 skill_loader 在启动时解析并合并，所以玩家照样能改配置文件。

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BallGame.Domain;

/// <summary>
/// 方块图鉴里的一个方块（对应 config.json 的 blocks[方块 id]）。
/// 字段顺序与 Python 版图鉴约定一致：speed → size → mass → hitbox_type → texture →
/// max_hp → hp → attack → defense → price → 技能 → 特殊效果 → tag。
/// </summary>
public sealed class BlockDef
{
    /// <summary>方块图鉴固定字段数量（导出脚本会先检查，这里再检查一次）。</summary>
    public const int FieldCount = 13;

    /// <summary>方块 id，例如 "block_1"。</summary>
    public string Id { get; }

    /// <summary>速度（像素/秒）。</summary>
    public double Speed { get; }

    /// <summary>尺寸（像素）：正方形 = 边长，圆形 = 半径。</summary>
    public double Size { get; }

    /// <summary>质量：越大越难被撞开。</summary>
    public double Mass { get; }

    /// <summary>碰撞箱类型："square"（正方形）或 "circle"（圆形）。</summary>
    public string HitboxType { get; }

    /// <summary>贴图路径（相对 textures 目录），例如 "units/block_1.png"。</summary>
    public string Texture { get; }

    /// <summary>最大生命值。</summary>
    public double MaxHp { get; }

    /// <summary>初始生命值（通常等于最大生命值）。</summary>
    public double Hp { get; }

    /// <summary>攻击力：每次碰撞让对方失去的生命值。</summary>
    public double Attack { get; }

    /// <summary>防御：每次受到“攻击”类伤害先按 1:1 减掉的点数。</summary>
    public double Defense { get; }

    /// <summary>价格：赌斗场按价格生成阵容时这个方块算多少钱。</summary>
    public double Price { get; }

    /// <summary>技能 id 原始字符串（英文逗号分隔，没有就是空串）。</summary>
    public string SkillIdsText { get; }

    /// <summary>特殊效果 id 原始字符串（英文逗号分隔，没有就是空串）。</summary>
    public string EffectIdsText { get; }

    /// <summary>方块自己的额外 tag（英文逗号分隔，没有就是空串）。</summary>
    public string Tag { get; }

    /// <summary>技能 id 列表（由 SkillIdsText 按与 Python 版相同的规则拆分）。</summary>
    public IReadOnlyList<string> SkillIds { get; }

    /// <summary>特殊效果 id 列表（由 EffectIdsText 拆分）。</summary>
    public IReadOnlyList<string> EffectIds { get; }

    internal BlockDef(string id, JsonObject raw)
    {
        Id = id;
        if (raw.Count != FieldCount)
        {
            throw new FormatException(
                $"配置数据错误：方块“{id}”应有 {FieldCount} 个字段，实际有 {raw.Count} 个。");
        }

        Speed = ReadNumber(raw, "speed", id);
        Size = ReadNumber(raw, "size", id);
        Mass = ReadNumber(raw, "mass", id);
        HitboxType = ReadString(raw, "hitbox_type", id);
        Texture = ReadString(raw, "texture", id);
        MaxHp = ReadNumber(raw, "max_hp", id);
        Hp = ReadNumber(raw, "hp", id);
        Attack = ReadNumber(raw, "attack", id);
        Defense = ReadNumber(raw, "defense", id);
        Price = ReadNumber(raw, "price", id);
        SkillIdsText = ReadString(raw, "技能", id);
        EffectIdsText = ReadString(raw, "特殊效果", id);
        Tag = ReadString(raw, "tag", id);

        // 技能/特殊效果 id 的拆分格式和 tag 一样（英文逗号分隔，认中文逗号），
        // 直接复用 tag 系统的拆分函数，避免两套写法以后不一致。
        SkillIds = TagSystem.SplitTagNames(SkillIdsText);
        EffectIds = TagSystem.SplitTagNames(EffectIdsText);
    }

    private static double ReadNumber(JsonObject raw, string key, string blockId)
    {
        if (!raw.TryGetPropertyValue(key, out JsonNode? node) || node is null)
        {
            throw new FormatException($"配置数据错误：方块“{blockId}”缺少字段“{key}”。");
        }

        if (node is not JsonValue value || !value.TryGetValue(out double number))
        {
            throw new FormatException($"配置数据错误：方块“{blockId}”的字段“{key}”不是数字。");
        }

        return number;
    }

    private static string ReadString(JsonObject raw, string key, string blockId)
    {
        if (!raw.TryGetPropertyValue(key, out JsonNode? node) || node is null)
        {
            throw new FormatException($"配置数据错误：方块“{blockId}”缺少字段“{key}”。");
        }

        if (node is not JsonValue value || !value.TryGetValue(out string? text) || text is null)
        {
            throw new FormatException($"配置数据错误：方块“{blockId}”的字段“{key}”不是字符串。");
        }

        return text;
    }
}

/// <summary>
/// 游戏配置数据（config.json 的 C# 侧只读视图）。加载一次，全局共用；
/// 数据在运行期间不允许修改（要调节数值请直接改 godot/assets/data/config.json）。
/// </summary>
public sealed class ConfigData
{
    /// <summary>Godot 工程里的默认数据文件位置（从游戏内读取，见 Main.cs）。</summary>
    public const string DefaultResourcePath = "res://assets/data/config.json";

    private readonly Dictionary<string, JsonNode?> _constants;
    private readonly Dictionary<string, JsonObject> _skills;
    private readonly Dictionary<string, JsonObject> _effects;
    private readonly Dictionary<string, JsonObject> _statuses;

    private ConfigData(
        Dictionary<string, BlockDef> blocks,
        Dictionary<string, JsonObject> skills,
        Dictionary<string, JsonObject> effects,
        Dictionary<string, JsonObject> statuses,
        Dictionary<string, JsonNode?> constants)
    {
        Blocks = blocks;
        _skills = skills;
        _effects = effects;
        _statuses = statuses;
        _constants = constants;
    }

    /// <summary>方块图鉴：方块 id → 方块定义。</summary>
    public IReadOnlyDictionary<string, BlockDef> Blocks { get; }

    /// <summary>技能图鉴（内置原始数据）：技能 id → 原始配置块。</summary>
    public IReadOnlyDictionary<string, JsonObject> Skills => _skills;

    /// <summary>特殊效果图鉴（内置原始数据）：效果 id → 原始配置块。</summary>
    public IReadOnlyDictionary<string, JsonObject> Effects => _effects;

    /// <summary>状态图鉴：状态 id → 原始配置块。</summary>
    public IReadOnlyDictionary<string, JsonObject> Statuses => _statuses;

    /// <summary>普通常量：名字 → 原始 JSON 值（数字 / 字符串 / 布尔 / 列表 / 对象 / null）。</summary>
    public IReadOnlyDictionary<string, JsonNode?> Constants => _constants;

    private Dictionary<string, string>? _tagDisplayNames;

    /// <summary>tag 代码名 → 中文显示名（来自 constants.TAG_DISPLAY_NAMES，界面显示 tag 用）。</summary>
    public IReadOnlyDictionary<string, string> TagDisplayNames => _tagDisplayNames ??= ParseTagDisplayNames();

    /// <summary>把 tag 代码名翻成中文；没登记就原样返回（方便在界面上至少看到代码名）。</summary>
    public string TagDisplayName(string tag)
        => TagDisplayNames.TryGetValue(tag, out string? name) ? name : tag;

    private Dictionary<string, string> ParseTagDisplayNames()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!_constants.TryGetValue("TAG_DISPLAY_NAMES", out JsonNode? node) || node is not JsonObject raw)
        {
            throw new FormatException("配置常量“TAG_DISPLAY_NAMES”不存在或不是对象（应有 tag 代码名到中文名的对照表）。");
        }

        foreach (KeyValuePair<string, JsonNode?> pair in raw)
        {
            if (pair.Value is JsonValue value && value.TryGetValue(out string? name) && name is not null)
            {
                result[pair.Key] = name;
            }
            else
            {
                throw new FormatException($"配置常量“TAG_DISPLAY_NAMES”里的 tag“{pair.Key}”不是字符串。");
            }
        }

        return result;
    }

    /// <summary>
    /// 从一段 JSON 文本加载配置数据（对应 tools/export_config_data.py 的产物）。
    /// 数据格式不对时抛出带中文说明的 FormatException，方便在启动日志里直接看到原因。
    /// </summary>
    public static ConfigData Load(string json)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException error)
        {
            throw new FormatException("配置数据不是合法的 JSON：" + error.Message, error);
        }

        if (root is not JsonObject rootObject)
        {
            throw new FormatException("配置数据的最外层必须是一个 JSON 对象。");
        }

        Dictionary<string, BlockDef> blocks = ParseBlocks(rootObject);
        Dictionary<string, JsonObject> skills = ParseDefinitionSection(rootObject, "skills", "技能图鉴");
        Dictionary<string, JsonObject> effects = ParseDefinitionSection(rootObject, "effects", "特殊效果图鉴");
        Dictionary<string, JsonObject> statuses = ParseDefinitionSection(rootObject, "statuses", "状态图鉴");
        Dictionary<string, JsonNode?> constants = ParseConstants(rootObject);

        return new ConfigData(blocks, skills, effects, statuses, constants);
    }

    /// <summary>从磁盘文件加载（C# 对拍工具用；游戏内用 Main.cs 的 Godot 读取方式）。</summary>
    public static ConfigData LoadFromFile(string path)
    {
        string json;
        try
        {
            json = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (IOException error)
        {
            throw new FormatException($"读取配置数据文件失败：{path}（{error.Message}）", error);
        }

        return Load(json);
    }

    /// <summary>取一个普通常量的原始值；名字不存在时抛中文异常。</summary>
    public JsonNode? GetConstant(string name)
    {
        if (_constants.TryGetValue(name, out JsonNode? node))
        {
            return node;
        }

        throw new KeyNotFoundException($"配置常量“{name}”不存在（检查 godot/assets/data/config.json 里有没有这个名字）。");
    }

    /// <summary>取一个普通常量并按数字读取（整数 60 和 60.0 都算数字）。</summary>
    public double GetDouble(string name)
    {
        JsonNode? node = GetConstant(name);
        if (node is not JsonValue value || !value.TryGetValue(out double number))
        {
            throw new FormatException($"配置常量“{name}”不是数字。");
        }

        return number;
    }

    /// <summary>取一个普通常量并当成整数（值必须是整数，例如 60，不能是 60.5）。</summary>
    public int GetInt(string name)
    {
        double number = GetDouble(name);
        if (number != Math.Floor(number) || number < int.MinValue || number > int.MaxValue)
        {
            throw new FormatException($"配置常量“{name}”不是整数：{number}。");
        }

        return (int)number;
    }

    /// <summary>取一个普通常量并当成字符串。</summary>
    public string GetString(string name)
    {
        JsonNode? node = GetConstant(name);
        if (node is not JsonValue value || !value.TryGetValue(out string? text) || text is null)
        {
            throw new FormatException($"配置常量“{name}”不是字符串。");
        }

        return text;
    }

    /// <summary>取一个普通常量并当成布尔值。</summary>
    public bool GetBool(string name)
    {
        JsonNode? node = GetConstant(name);
        if (node is not JsonValue value || !value.TryGetValue(out bool flag))
        {
            throw new FormatException($"配置常量“{name}”不是布尔值（true / false）。");
        }

        return flag;
    }

    // ======================================================================
    // 启动时合并（技能配置.txt 的自定义技能、技能说明配置.txt 的说明，都并进图鉴）
    // ======================================================================

    /// <summary>
    /// 把 技能配置.txt 解析出的自定义技能合并进技能图鉴：
    /// 同名技能覆盖内置技能，新名字新增技能（对应 Python：SKILL_DEFS[名字] = 自定义技能）。
    /// 返回中文错误列表（正常情况下为空）。
    /// </summary>
    public List<string> ApplyCustomSkills(IReadOnlyDictionary<string, object?> customSkills)
    {
        var errors = new List<string>();
        foreach (KeyValuePair<string, object?> pair in customSkills)
        {
            JsonNode? node;
            try
            {
                node = JsonSerializer.SerializeToNode(ToPlainData(pair.Value));
            }
            catch (Exception error)
            {
                errors.Add($"技能配置.txt：技能“{pair.Key}”的数据无法转换（{error.Message}）。");
                continue;
            }

            if (node is not JsonObject skillObject)
            {
                errors.Add($"技能配置.txt：技能“{pair.Key}”的数据不是对象。");
                continue;
            }

            _skills[pair.Key] = skillObject;
        }

        return errors;
    }

    /// <summary>
    /// 技能配置解析出来的值里，带引号的文字还是 QuotedString 对象；
    /// 合进图鉴前先统一转成普通字符串（对应 Python build_skill 已经取出的纯文本），
    /// 否则序列化后会变成 {"Value": 文字, "IsAscii": …} 这样的对象。
    /// </summary>
    private static object? ToPlainData(object? value)
    {
        return value switch
        {
            null => null,
            QuotedString quoted => quoted.Value,
            Dictionary<string, object?> dictionary => dictionary.ToDictionary(
                pair => pair.Key,
                pair => ToPlainData(pair.Value)),
            List<object?> list => list.Select(ToPlainData).ToList(),
            _ => value,
        };
    }

    /// <summary>
    /// 把 技能说明配置.txt 的中文说明写进技能图鉴 / 特殊效果图鉴 / 状态图鉴的 description 字段。
    /// id 在对应图鉴里不存在时记一条中文错误（启动合并阶段会把这些错误统一收集）。
    /// </summary>
    public List<string> ApplyDescriptions(SkillDescriptionResult descriptions)
    {
        var errors = new List<string>(descriptions.Errors);

        foreach (KeyValuePair<string, string> pair in descriptions.SkillDescriptions)
        {
            if (_skills.TryGetValue(pair.Key, out JsonObject? skill))
            {
                skill["description"] = pair.Value;
            }
            else
            {
                errors.Add($"技能说明配置.txt：技能 id“{pair.Key}”在技能图鉴里不存在。");
            }
        }

        foreach (KeyValuePair<string, string> pair in descriptions.EffectDescriptions)
        {
            if (_effects.TryGetValue(pair.Key, out JsonObject? effect))
            {
                effect["description"] = pair.Value;
            }
            else
            {
                errors.Add($"技能说明配置.txt：特殊效果 id“{pair.Key}”在特殊效果图鉴里不存在。");
            }
        }

        foreach (KeyValuePair<string, string> pair in descriptions.BuffDescriptions)
        {
            if (_statuses.TryGetValue(pair.Key, out JsonObject? status))
            {
                status["description"] = pair.Value;
            }
            else
            {
                errors.Add($"技能说明配置.txt：buff id“{pair.Key}”在状态图鉴里不存在。");
            }
        }

        return errors;
    }

    // ======================================================================
    // 解析细节
    // ======================================================================

    /// <summary>解析方块图鉴：必须是“方块 id → 13 个固定字段”的对象。</summary>
    private static Dictionary<string, BlockDef> ParseBlocks(JsonObject root)
    {
        if (!root.TryGetPropertyValue("blocks", out JsonNode? node) || node is not JsonObject blocksObject)
        {
            throw new FormatException("配置数据缺少“blocks”小节，或者它不是一个 JSON 对象。");
        }

        var blocks = new Dictionary<string, BlockDef>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, JsonNode?> pair in blocksObject)
        {
            if (pair.Value is not JsonObject rawBlock)
            {
                throw new FormatException($"配置数据错误：方块“{pair.Key}”的定义不是 JSON 对象。");
            }

            if (blocks.ContainsKey(pair.Key))
            {
                throw new FormatException($"配置数据错误：方块 id“{pair.Key}”重复出现。");
            }

            blocks[pair.Key] = new BlockDef(pair.Key, rawBlock);
        }

        if (blocks.Count == 0)
        {
            throw new FormatException("配置数据里的方块图鉴是空的。");
        }

        return blocks;
    }

    /// <summary>解析技能 / 特殊效果 / 状态图鉴：暂时保留原始 JSON 结构（P2/P3 再逐步强类型化）。</summary>
    private static Dictionary<string, JsonObject> ParseDefinitionSection(
        JsonObject root, string jsonName, string displayName)
    {
        if (!root.TryGetPropertyValue(jsonName, out JsonNode? node) || node is not JsonObject section)
        {
            throw new FormatException($"配置数据缺少“{jsonName}”小节，或者它不是一个 JSON 对象。");
        }

        var result = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, JsonNode?> pair in section)
        {
            if (pair.Value is not JsonObject definition)
            {
                throw new FormatException($"配置数据错误：{displayName}“{pair.Key}”的定义不是 JSON 对象。");
            }

            result[pair.Key] = definition;
        }

        return result;
    }

    /// <summary>解析普通常量表：名字 → 原始 JSON 值。</summary>
    private static Dictionary<string, JsonNode?> ParseConstants(JsonObject root)
    {
        if (!root.TryGetPropertyValue("constants", out JsonNode? node) || node is not JsonObject constantsObject)
        {
            throw new FormatException("配置数据缺少“constants”小节，或者它不是一个 JSON 对象。");
        }

        var constants = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, JsonNode?> pair in constantsObject)
        {
            constants[pair.Key] = pair.Value;
        }

        if (constants.Count == 0)
        {
            throw new FormatException("配置数据里的普通常量是空的。");
        }

        return constants;
    }
}
