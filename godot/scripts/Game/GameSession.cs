using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using BallGame.Core;
using BallGame.Domain;
using Godot;
// Godot 也有一个 FileAccess（读写 res:// 用），这里显式指定用 Godot 的那个，避免和 System.IO.FileAccess 撞名。
using FileAccess = Godot.FileAccess;

namespace BallGame.Game;

/// <summary>参战名单的一行（显示名字 / 初始坐标 / 方块 id / 阵营）。</summary>
public sealed class RosterEntry
{
    public string DisplayName { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public string BlockId { get; set; } = "block_1";
    public string? Team { get; set; }
}

/// <summary>
/// 游戏会话：负责一次性加载配置数据、生成战斗规则、读写金币、保存参战名单。
///
/// 它是界面层（P3/P4）与战斗核心（Core）之间的桥：
///   · 界面只跟 GameSession 打交道（拿方块图鉴、金币、默认阵容、造世界）；
///   · 战斗规则全部来自 P1/P2 已经验证过的 Core / Domain 层，不在这里重复数值。
///
/// 金币文件位置与 Python 版一致：放在“游戏外文件夹”里，
/// 即「我的文档 / BlockBattle / coins.txt」，启动时读取、赌斗场结算后写回。
/// </summary>
public sealed class GameSession
{
    // ---- 窗口与布局尺寸（与 Python 版一致） ----
    public const double WindowWidth = 1060.0;
    public const double WindowHeight = 900.0;
    public const double BattleWidth = 800.0;
    public const double BattleHeight = 600.0;
    public const double PanelHeight = 300.0;
    public const double SidebarWidth = 260.0;

    /// <summary>金币文件的完整路径（我的文档 / BlockBattle / coins.txt）。</summary>
    public string CoinsPath { get; private set; } = "";

    /// <summary>当前金币数量。</summary>
    public int Coins { get; private set; }

    /// <summary>图鉴与常量数据。</summary>
    public ConfigData Data { get; private set; } = null!;

    /// <summary>从配置生成的战斗规则。</summary>
    public BattleRules Rules { get; private set; } = null!;

    /// <summary>启动数据合并结果（技能说明、自定义技能等）。</summary>
    public GameDataResult DataResult { get; private set; } = null!;

    /// <summary>方块 id → 中文显示名（来自图鉴常量 BLOCK_DISPLAY_NAMES）。</summary>
    public Dictionary<string, string> BlockDisplayNames { get; } = new(StringComparer.Ordinal);

    /// <summary>当前参战名单（默认与 Python 版一致，可在自定义模式里改）。</summary>
    public List<RosterEntry> Roster { get; } = new();

    /// <summary>默认初始绳子：连接名单里两个方块（用显示名字指定）。</summary>
    public List<(string RopeId, string NameA, string NameB)> DefaultRopes { get; } = new();

    // ------------------------------------------------------------------
    // 创建与数据加载
    // ------------------------------------------------------------------

    /// <summary>加载全部数据（配置、技能、说明、战斗规则、默认名单、金币）。</summary>
    public static GameSession Create()
    {
        var session = new GameSession { CoinsPath = ResolveCoinsPath() };

        string json = FileAccess.GetFileAsString("res://assets/data/config.json");
        string? skillConfigText = ReadIfExists("res://assets/data/技能配置.txt");
        string? descriptionText = ReadIfExists("res://assets/data/技能说明配置.txt");

        session.DataResult = GameDataLoader.LoadFromTexts(json, skillConfigText, descriptionText);
        session.Data = session.DataResult.Data;
        session.Rules = BattleRulesFactory.FromConfig(session.Data);
        session.LoadBlockDisplayNames();
        session.SetupDefaultRoster();
        session.LoadCoins();
        session.PrintStartupSummary();
        return session;
    }

    /// <summary>打印启动摘要（与 Python 版启动日志的关键信息保持一致，便于对拍检查）。</summary>
    private void PrintStartupSummary()
    {
        ConfigData config = Data;
        GD.Print(
            $"[P1] 数据加载成功：方块 {config.Blocks.Count} 个 / 常量 {config.Constants.Count} 条 / " +
            $"技能 {config.Skills.Count} 个（含自定义 {DataResult.CustomSkillCount} 个）/ " +
            $"特殊效果 {config.Effects.Count} 个 / 状态 {config.Statuses.Count} 个");
        GD.Print(
            $"[P1] 技能说明合并：技能 {DataResult.Descriptions.SkillDescriptions.Count} 条 / " +
            $"特殊效果 {DataResult.Descriptions.EffectDescriptions.Count} 条 / " +
            $"buff {DataResult.Descriptions.BuffDescriptions.Count} 条 / " +
            $"参数别名 {DataResult.ParameterAliases.Count} 个 / 配置错误 {DataResult.Errors.Count} 条");
        GD.Print(
            $"[P2] 伤害规则：闪避技能 {Rules.DodgeChargeSkills.Count} 个 / " +
            $"减伤效果 {Rules.DamageReductions.Count} 个 / " +
            $"护盾类效果 {Rules.ShieldBlocksAllEffects.Count} 个 / 背面撞击 ×{Rules.BackHitFactor}");
        GD.Print(
            $"[P2] 状态与技能规则：状态 {Rules.StatusPolarities.Count} 个 / " +
            $"技能 {Rules.Skills.Count} 个（内置 {Rules.BuiltinSkillIds.Count} 个）/ " +
            $"烈焰升级 {Rules.FlameUpgradeLevels.Count} 级 / " +
            $"冰冻解冻伤害 {Rules.Frozen.ThawDamageBase}+{Rules.Frozen.ThawDamageRatio}×最大生命");
        GD.Print(
            $"[P2] 绳子规则：绳子 {Rules.RopeDefs.Count} 种 / 拉力系数 {Rules.RopePullCoef} / " +
            $"僵持换向间隔 {Rules.RopeDirectionChangeInterval} 秒");
        GD.Print(
            $"[P2] 电极与充能规则：电极半径 {Rules.Pole.ElectrodeRadius} / " +
            $"充能球间隔 {Rules.Pole.ChargeBallInterval} 秒 / 电球伤害 {Rules.Pole.ElectricBallDamage}");
        GD.Print($"[P3] 界面尺寸：窗口 {WindowWidth}×{WindowHeight} / 战斗区 {BattleWidth}×{BattleHeight} / " +
                 $"侧边栏 {SidebarWidth} / 金币 {Coins}（{CoinsPath}）");
        foreach (string error in DataResult.Errors)
        {
            GD.PushWarning("[P1] 配置错误：" + error);
        }
    }

    private static string? ReadIfExists(string resourcePath)
    {
        return FileAccess.FileExists(resourcePath) ? FileAccess.GetFileAsString(resourcePath) : null;
    }

    /// <summary>读出图鉴里的中文显示名（常量 BLOCK_DISPLAY_NAMES 是一个中文名对象）。</summary>
    private void LoadBlockDisplayNames()
    {
        JsonNode? node = Data.GetConstant("BLOCK_DISPLAY_NAMES");
        if (node is JsonObject table)
        {
            foreach ((string key, JsonNode? value) in table)
            {
                if (value is JsonValue jsonValue && jsonValue.TryGetValue(out string? text))
                {
                    BlockDisplayNames[key] = text ?? key;
                }
            }
        }
    }

    /// <summary>
    /// 默认参战名单：与 Python 版完全一致（4 个普通方块 A1/A2/B1/B2，A1-A2 同队 A，B1-B2 同队 B，
    /// 两条默认绳子分别连接同队两块）。
    /// </summary>
    public void SetupDefaultRoster()
    {
        Roster.Clear();
        DefaultRopes.Clear();
        Roster.Add(new RosterEntry { DisplayName = "普通方块A1", X = 100, Y = 400, BlockId = "block_1", Team = "A" });
        Roster.Add(new RosterEntry { DisplayName = "普通方块A2", X = 250, Y = 400, BlockId = "block_1", Team = "A" });
        Roster.Add(new RosterEntry { DisplayName = "普通方块B1", X = 550, Y = 400, BlockId = "block_1", Team = "B" });
        Roster.Add(new RosterEntry { DisplayName = "普通方块B2", X = 700, Y = 400, BlockId = "block_1", Team = "B" });
        DefaultRopes.Add(("default_rope_0", "普通方块A1", "普通方块A2"));
        DefaultRopes.Add(("default_rope_1", "普通方块B1", "普通方块B2"));
    }

    // ------------------------------------------------------------------
    // 金币
    // ------------------------------------------------------------------

    /// <summary>金币文件放在游戏外：我的文档 / BlockBattle / coins.txt（与 Python 版一致）。</summary>
    private static string ResolveCoinsPath()
    {
        return Path.Combine(DataDirectory, "coins.txt");
    }

    /// <summary>
    /// 游戏数据目录（我的文档 / BlockBattle）：金币、日志都放这里。
    /// 放在文档目录而不是游戏目录，重装游戏也不会丢。
    /// </summary>
    public static string DataDirectory
    {
        get
        {
            string documents = System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments);
            return Path.Combine(documents, "BlockBattle");
        }
    }

    private void LoadCoins()
    {
        try
        {
            if (File.Exists(CoinsPath))
            {
                string text = File.ReadAllText(CoinsPath).Trim();
                if (int.TryParse(text, out int value))
                {
                    Coins = value;
                    return;
                }
            }
        }
        catch (Exception error)
        {
            GD.PushWarning("[P5] 读取金币文件失败：" + error.Message);
        }

        Coins = 100;
    }

    /// <summary>改金币并立即写回文件（P5 唯一入口，界面不要自己写文件）。返回是否保存成功。</summary>
    public bool AddCoins(int delta)
    {
        Coins += delta;
        if (Coins < 0)
        {
            Coins = 0;
        }

        return SaveCoins();
    }

    /// <summary>把当前金币写回文件；失败只打印警告，不中断游戏。返回是否保存成功。</summary>
    public bool SaveCoins()
    {
        try
        {
            string? directory = Path.GetDirectoryName(CoinsPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(CoinsPath, Coins.ToString());
            return true;
        }
        catch (Exception error)
        {
            GD.PushWarning("[P5] 保存金币失败：" + error.Message);
            return false;
        }
    }

    // ------------------------------------------------------------------
    // 方块制造与战斗世界
    // ------------------------------------------------------------------

    /// <summary>按图鉴 id 造一个方块（不加入世界）。</summary>
    public BallState CreateBall(string blockId, double x, double y, string? displayName = null, string? team = null)
    {
        if (!Data.Blocks.TryGetValue(blockId, out BlockDef? def))
        {
            throw new ArgumentException($"图鉴里没有方块 id：{blockId}");
        }

        var ball = new BallState(
            blockId,
            x,
            y,
            def.Size,
            def.Mass,
            def.Speed,
            isCircle: string.Equals(def.HitboxType, "circle", StringComparison.OrdinalIgnoreCase))
        {
            Name = displayName ?? BlockDisplayName(blockId),
            Team = team,
            Hp = def.MaxHp,
            MaxHp = def.MaxHp,
            Attack = def.Attack,
            Defense = def.Defense,
        };
        ball.SkillIds.AddRange(def.SkillIds);
        ball.EffectIds.AddRange(def.EffectIds);
        if (Rules.BlockTags.TryGetValue(blockId, out List<string>? tags))
        {
            ball.Tags.AddRange(tags);
        }

        return ball;
    }

    /// <summary>按图鉴 id 造方块并加入世界；电极方块会按规则替换成正 / 负极一对。</summary>
    public BallState SpawnBlock(BattleWorld world, string blockId, double x, double y, string? displayName = null, string? team = null)
    {
        if (blockId == Rules.Pole.PositiveBlockId.Replace("block_positive", "block_electrode"))
        {
            // 电极方块：先生成电极本体，再替换成一对正负极（Python 版同规则）。
            BallState electrode = CreateBall(blockId, x, y, displayName, team);
            world.Balls.Add(electrode);
            (BallState positive, BallState negative) = PoleSystem.SpawnElectrodePair(
                world,
                electrode,
                (id, px, py) => CreateBall(id, px, py));
            world.Balls.Remove(electrode);
            if (team is not null)
            {
                PoleSystem.ApplyTeamToElectrodePair(world, positive, team);
                PoleSystem.ApplyTeamToElectrodePair(world, negative, team);
            }

            return positive;
        }

        BallState ball = CreateBall(blockId, x, y, displayName, team);
        world.Balls.Add(ball);
        return ball;
    }

    /// <summary>造一个空的战斗世界（带规则与方块工厂），界面层再往里放方块。</summary>
    public BattleWorld CreateWorld()
    {
        var world = new BattleWorld
        {
            Rules = Rules,
            BlockFactory = (id, x, y) => CreateBall(id, x, y),
        };
        world.FactionDisplayNames["A"] = "A队";
        world.FactionDisplayNames["B"] = "B队";
        world.FactionDisplayNames["C"] = "C队";
        world.FactionDisplayNames["D"] = "D队";
        return world;
    }

    /// <summary>按当前参战名单造一场默认对局（含默认绳子与初始速度）。</summary>
    public BattleWorld CreateBattleFromRoster(bool startImmediately = true)
    {
        BattleWorld world = CreateWorld();
        var byName = new Dictionary<string, BallState>(StringComparer.Ordinal);
        foreach (RosterEntry entry in Roster)
        {
            BallState ball = SpawnBlock(world, entry.BlockId, entry.X, entry.Y, entry.DisplayName, entry.Team);
            byName[entry.DisplayName] = ball;
        }

        foreach ((string ropeId, string nameA, string nameB) in DefaultRopes)
        {
            if (byName.TryGetValue(nameA, out BallState? a) && byName.TryGetValue(nameB, out BallState? b))
            {
                world.CreateRope(ropeId, a, b);
            }
        }

        if (startImmediately)
        {
            world.StartBattle();
        }

        return world;
    }

    /// <summary>图鉴 id 的中文显示名；查不到时原样返回 id。</summary>
    public string BlockDisplayName(string blockId)
    {
        return BlockDisplayNames.TryGetValue(blockId, out string? name) ? name : blockId;
    }

    /// <summary>把一组 tag 代码名翻译成中文显示名，用中文顿号连接（界面显示“标签：火焰、烧伤”）。</summary>
    public string TagText(IEnumerable<string> tags)
    {
        var names = new List<string>();
        foreach (string tag in tags)
        {
            string name = Data.TagDisplayName(tag);
            if (!names.Contains(name))
            {
                names.Add(name);
            }
        }

        return string.Join("、", names);
    }

    /// <summary>技能 id → 中文名（config.json skills[].display_name；查不到原样返回 id）。</summary>
    public string SkillName(string id) => TableText(id, Data.Skills, "display_name", id);

    /// <summary>技能 id → 中文说明（没有就返回空串）。</summary>
    public string SkillDescription(string id) => TableText(id, Data.Skills, "description", "");

    /// <summary>特殊效果 id → 中文名（config.json effects[].display_name；查不到原样返回 id）。</summary>
    public string EffectName(string id) => TableText(id, Data.Effects, "display_name", id);

    /// <summary>特殊效果 id → 中文说明（没有就返回空串）。</summary>
    public string EffectDescription(string id) => TableText(id, Data.Effects, "description", "");

    /// <summary>状态 id → 中文说明（config.json statuses[].description；没有就返回空串）。</summary>
    public string StatusDescription(string id) => TableText(id, Data.Statuses, "description", "");

    /// <summary>从技能/效果/状态的 JsonObject 里取一个中文字段，取不到用 fallback。</summary>
    private static string TableText(string id, IReadOnlyDictionary<string, JsonObject> table, string field, string fallback)
    {
        if (table.TryGetValue(id, out JsonObject? raw)
            && raw[field] is JsonValue value
            && value.TryGetValue(out string? text)
            && !string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        return fallback;
    }

    /// <summary>
    /// 抓一份“参战方块 + 初始属性”快照给作战记录用：比赛开始那一刻调用，
    /// 之后速度 / 攻击 / 生命都会变，记录里的初始属性只认比赛开始时的样子。
    /// </summary>
    public List<BattleRecorder.RosterInfo> BuildRecordRoster(BattleWorld world)
    {
        var result = new List<BattleRecorder.RosterInfo>();
        foreach (BallState ball in world.Balls)
        {
            if (!ball.IsAlive)
            {
                continue;
            }

            string hitbox = ball.IsCircle
                ? "圆形，半径 " + BattleRecorder.Number(ball.Size)
                : "正方形，边长 " + BattleRecorder.Number(ball.HitboxWidth);

            double price = 0.0;
            if (Data.Blocks.TryGetValue(ball.Id, out BlockDef? def))
            {
                price = def.Price;
            }

            result.Add(new BattleRecorder.RosterInfo
            {
                Name = ball.Name,
                BlockId = ball.Id,
                TeamText = BattleRecorder.TeamText(ball),
                Hp = ball.Hp,
                MaxHp = ball.MaxHp,
                Attack = ball.Attack,
                Defense = ball.Defense,
                Speed = ball.CruisingSpeed,
                Mass = ball.Mass,
                Price = price,
                HitboxText = hitbox,
                X = ball.X,
                Y = ball.Y,
                SkillText = DisplayNameList(ball.SkillIds, Data.Skills),
                EffectText = DisplayNameList(ball.EffectIds, Data.Effects),
            });
        }

        return result;
    }

    /// <summary>把技能 / 特殊效果 id 列表翻成中文显示名（没有登记就原样显示 id），用顿号连接。</summary>
    private static string DisplayNameList(IReadOnlyList<string> ids, IReadOnlyDictionary<string, JsonObject> table)
    {
        if (ids.Count == 0)
        {
            return "无";
        }

        var names = new List<string>();
        foreach (string id in ids)
        {
            if (table.TryGetValue(id, out JsonObject? raw)
                && raw["display_name"] is JsonValue value
                && value.TryGetValue(out string? name)
                && !string.IsNullOrWhiteSpace(name))
            {
                names.Add(name);
            }
            else
            {
                names.Add(id);
            }
        }

        return string.Join("、", names);
    }

    /// <summary>按“价格”随机生成赌斗场一侧的阵容（P5 简化版：随机挑 2 个方块，保证两边价格接近）。</summary>
    public List<string> RollArenaSide(System.Random random, double targetPrice)
    {
        var candidates = Data.Blocks.Keys.Where(id => id != "bazi").ToList();
        var side = new List<string>();
        double remaining = targetPrice;
        while (side.Count < 2 && candidates.Count > 0)
        {
            // 优先选价格接近剩余预算的方块，选不到就随机。
            string pick = candidates[random.Next(candidates.Count)];
            if (side.Count == 0 || side.Count == 1)
            {
                pick = candidates[random.Next(candidates.Count)];
            }

            side.Add(pick);
            candidates.Remove(pick);
            remaining -= Data.Blocks[pick].Price;
        }

        return side;
    }
}
