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

    /// <summary>
    /// 电极方块生成时使用的直径方向（弧度）。第一次生成后记录，拖动/重建时沿用，
    /// 避免每次重建都随机换一条直径导致正负极“跳位置”。
    /// 非电极方块为 null。
    /// </summary>
    public double? ElectrodeAngle { get; set; }

    /// <summary>
    /// 正负极到电极中心的距离（像素）。默认等于 ELECTRODE_RADIUS；
    /// 编辑器中单独拖动某一极后，按两极实际距离记录，重建时才能让另一极保持不动。
    /// 非电极方块为 null。
    /// </summary>
    public double? ElectrodeRadius { get; set; }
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

    /// <summary>
    /// 金币文件存在但内容异常（读不懂或为负数）时为 true：按 0 显示，但保存时不再覆盖原文件，
    /// 避免把玩家手动放进去的文件悄悄改坏（与 Python 版口径一致）。
    /// </summary>
    private bool _coinsReadOnly;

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

        // 技能/特殊效果/说明配置有错时按“致命错误”处理：交给启动层显示中文错误界面，
        // 不能只在控制台警告后静默降级（和 Python 版 show_config_error_screen 一致）。
        if (session.DataResult.Errors.Count > 0)
        {
            var builder = new System.Text.StringBuilder();
            builder.AppendLine("技能 / 特殊效果配置有问题：");
            foreach (string error in session.DataResult.Errors)
            {
                builder.AppendLine("- " + error);
            }

            throw new InvalidOperationException(builder.ToString().TrimEnd());
        }

        session.Rules = BattleRulesFactory.FromConfig(session.Data, session.DataResult.ParameterAliases);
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

    /// <summary>
    /// 名单里改某个方块的阵营时，沿“导线”把同一导线链上的名单行一起改掉
    /// （对应 Python 的 sync_team_along_wires：只有 wire 会传递阵营，普通绳子不传递）。
    /// 电极方块在名单里只有父级一行，导线端点名字是“父级名 + 正极/负极”，
    /// 所以这里找不到同名行时会去掉“正极/负极”后缀再匹配一次。
    /// </summary>
    public void SyncRosterWireTeam(string ballName, string? team)
    {
        if (string.IsNullOrEmpty(ballName))
        {
            return;
        }

        var visited = new HashSet<string>(StringComparer.Ordinal) { ballName };
        var queue = new Queue<string>();
        queue.Enqueue(ballName);

        // 电极方块在名单里是父级名，导线两端是“父级名 + 正极/负极”：
        // 把两个极的名字也作为起点，才能沿着导线走到链上的其它名单行。
        foreach (string suffix in new[] { "正极", "负极" })
        {
            string poleName = ballName + suffix;
            if (visited.Add(poleName))
            {
                queue.Enqueue(poleName);
            }
        }

        var affected = new List<RosterEntry>();

        while (queue.Count > 0)
        {
            string current = queue.Dequeue();
            RosterEntry? entry = FindRosterEntryByWireName(current);
            if (entry is not null && !affected.Contains(entry))
            {
                affected.Add(entry);
            }

            foreach ((string ropeId, string nameA, string nameB) in DefaultRopes)
            {
                if (!string.Equals(ropeId, "wire", StringComparison.Ordinal))
                {
                    continue;
                }

                string? other = null;
                if (string.Equals(nameA, current, StringComparison.Ordinal))
                {
                    other = nameB;
                }
                else if (string.Equals(nameB, current, StringComparison.Ordinal))
                {
                    other = nameA;
                }

                if (other is not null && visited.Add(other))
                {
                    queue.Enqueue(other);
                }
            }
        }

        foreach (RosterEntry entry in affected)
        {
            entry.Team = team;
        }
    }

    /// <summary>按“导线端点名字”找名单行：先找同名行，再按电极正/负极去掉后缀找父级行。</summary>
    private RosterEntry? FindRosterEntryByWireName(string ballName)
    {
        foreach (RosterEntry entry in Roster)
        {
            if (string.Equals(entry.DisplayName, ballName, StringComparison.Ordinal))
            {
                return entry;
            }
        }

        foreach (string suffix in new[] { "正极", "负极" })
        {
            if (ballName.EndsWith(suffix, StringComparison.Ordinal))
            {
                string parentName = ballName[..^suffix.Length];
                foreach (RosterEntry entry in Roster)
                {
                    if (string.Equals(entry.DisplayName, parentName, StringComparison.Ordinal))
                    {
                        return entry;
                    }
                }
            }
        }

        return null;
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
                if (int.TryParse(text, out int value) && value >= 0)
                {
                    Coins = value;
                    return;
                }

                // 文件在、但内容读不懂或是负数：按 0 显示，并且本次运行不覆盖它。
                _coinsReadOnly = true;
                Coins = 0;
                GD.PushWarning("[P5] 金币文件内容异常，本次按 0 显示且不覆盖：" + CoinsPath);
                return;
            }
        }
        catch (Exception error)
        {
            // 读取异常同样保护原文件，避免启动时被默认值覆盖。
            _coinsReadOnly = true;
            Coins = 0;
            GD.PushWarning("[P5] 读取金币文件失败，本次按 0 显示且不覆盖：" + error.Message);
            return;
        }

        // 文件不存在：新玩家默认 100 金币（与 help.md 一致），第一次保存时创建文件。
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
        // 原文件内容异常时按只读处理，不覆盖玩家文件（与 Python 版口径一致）。
        if (_coinsReadOnly)
        {
            GD.PushWarning("[P5] 金币文件内容异常，本次不覆盖原文件：" + CoinsPath);
            return false;
        }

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
            InitialMaxHp = def.MaxHp,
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
    public BallState SpawnBlock(
        BattleWorld world,
        string blockId,
        double x,
        double y,
        string? displayName = null,
        string? team = null,
        double? electrodeAngle = null,
        double? electrodeRadius = null)
    {
        if (blockId == Rules.Pole.PositiveBlockId.Replace("block_positive", "block_electrode"))
        {
            // 电极方块：先生成电极本体，再替换成一对正负极（Python 版同规则）。
            BallState electrode = CreateBall(blockId, x, y, displayName, team);
            world.Balls.Add(electrode);
            (BallState positive, BallState negative) = PoleSystem.SpawnElectrodePair(
                world,
                electrode,
                (id, px, py) => CreateBall(id, px, py),
                electrodeAngle,
                electrodeRadius);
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

    /// <summary>
    /// 造一个空的战斗世界（带规则与方块工厂），界面层再往里放方块。
    /// 传 seed 可复现同一场战斗；不传则当场生成一个种子并记在 world.Seed 上（作战记录会写出来）。
    /// </summary>
    public BattleWorld CreateWorld(int? seed = null)
    {
        int actualSeed = seed ?? Random.Shared.Next();
        var world = new BattleWorld
        {
            Rules = Rules,
            Seed = actualSeed,
            Random = new SystemRandomSource(actualSeed),
            BlockFactory = (id, x, y) => CreateBall(id, x, y),
        };
        world.FactionDisplayNames["A"] = "A队";
        world.FactionDisplayNames["B"] = "B队";
        world.FactionDisplayNames["C"] = "C队";
        world.FactionDisplayNames["D"] = "D队";
        return world;
    }

    /// <summary>按当前参战名单造一场默认对局（含默认绳子与初始速度）；seed 规则同 CreateWorld。</summary>
    public BattleWorld CreateBattleFromRoster(bool startImmediately = true, int? seed = null)
    {
        BattleWorld world = CreateWorld(seed);
        var byName = new Dictionary<string, BallState>(StringComparer.Ordinal);
        foreach (RosterEntry entry in Roster)
        {
            BallState ball = SpawnBlock(
                world, entry.BlockId, entry.X, entry.Y, entry.DisplayName, entry.Team,
                entry.ElectrodeAngle, entry.ElectrodeRadius);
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

    /// <summary>
    /// 状态 id → buff 栏图标贴图相对路径（config.json statuses[].icon，如 "status/burn.png"）。
    /// 返回 null 表示这个状态没有登记图标：按 Python 原版规则不画进 buff 栏、也不占格子。
    /// </summary>
    public string? StatusIconPath(string statusId)
    {
        if (!Data.Statuses.TryGetValue(statusId, out JsonObject? raw)
            || !raw.TryGetPropertyValue("icon", out JsonNode? node)
            || node is not JsonValue value
            || !value.TryGetValue(out string? icon)
            || string.IsNullOrWhiteSpace(icon))
        {
            return null;
        }

        return icon;
    }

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

    /// <summary>
    /// 按“价格预算”随机生成赌斗场一侧的阵容（对应 Python 的 generate_arena_side）：
    /// 每场从 ARENA_PRICE_RANGES 随机一个预算，尽量把预算花到 [预算-误差, 预算]；
    /// 第 3 场预算到 620 时才可能买得起靶子（bazi，600 金币，彩蛋）；
    /// 每边最多 ARENA_MAX_BLOCKS_PER_SIDE 块、最多 ARENA_MAX_ROPES_PER_SIDE 条绳子。
    /// </summary>
    public ArenaSideLayout RollArenaSide(System.Random random, int round, bool leftSide)
    {
        (double minBudget, double maxBudget) = ReadArenaPriceRange(round);
        double budget = minBudget + random.NextDouble() * Math.Max(0.0, maxBudget - minBudget);
        double priceError = ReadConstantNumber("ARENA_PRICE_ERROR", 12.0);
        int maxBlocks = Math.Max(1, (int)Math.Round(ReadConstantNumber("ARENA_MAX_BLOCKS_PER_SIDE", 14.0)));
        int tries = Math.Max(1, (int)Math.Round(ReadConstantNumber("ARENA_GENERATE_TRIES", 6.0)));
        List<string> pool = ReadArenaPool();

        // 多试几次，取“总价最贴近预算”的一次；凑到误差范围内就可以提前收手。
        List<string>? bestPicked = null;
        double bestDistance = double.MaxValue;
        for (int attempt = 0; attempt < tries; attempt++)
        {
            var picked = new List<string>();
            double total = 0;
            while (picked.Count < maxBlocks)
            {
                double remaining = budget - total;
                List<string> affordable = pool
                    .Where(id => BlockPrice(id) <= remaining + priceError + 1e-9)
                    .ToList();
                if (affordable.Count == 0)
                {
                    break;
                }

                string pickId = PickArenaBlock(random, affordable, remaining);
                picked.Add(pickId);
                total += BlockPrice(pickId);
                if (total >= budget - priceError)
                {
                    break;
                }
            }

            double distance = Math.Abs(total - budget);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestPicked = picked;
            }

            if (total >= budget - priceError && total <= budget + priceError + 1e-9)
            {
                break;
            }
        }

        if (bestPicked is null || bestPicked.Count == 0)
        {
            bestPicked = new List<string> { pool.OrderBy(BlockPrice).First() };
        }

        var layout = new ArenaSideLayout();
        double regionRatio = ReadConstantNumber("ARENA_SIDE_REGION_RATIO", 0.30);
        double padding = ReadConstantNumber("ARENA_SIDE_PADDING", 8.0);
        double regionWidth = BattleWidth * regionRatio;
        double regionMinX = leftSide ? padding : BattleWidth - regionWidth + padding;
        double regionMaxX = leftSide ? regionWidth - padding : BattleWidth - padding;
        foreach (string blockId in bestPicked)
        {
            double hitbox = BlockHitbox(blockId);
            (double x, double y) = FindArenaPosition(random, layout.Units, hitbox, regionMinX, regionMaxX);
            layout.Units.Add(new ArenaUnit
            {
                BlockId = blockId,
                X = x,
                Y = y,
                Hitbox = hitbox,
            });
        }

        AddArenaRopes(random, layout);
        return layout;
    }

    /// <summary>从候选里挑一个方块：有预算时多数挑“最贴近剩余预算”的，偶尔随机，避免阵容总是最便宜那几个。</summary>
    private string PickArenaBlock(System.Random random, List<string> affordable, double remaining)
    {
        if (remaining > 0 && random.NextDouble() < 0.65)
        {
            return affordable.OrderBy(id => Math.Abs(remaining - BlockPrice(id))).First();
        }

        return affordable[random.Next(affordable.Count)];
    }

    /// <summary>把一侧的方块摆进指定区域：先随机找不重叠的位置，找不到就退回网格排列。</summary>
    private (double X, double Y) FindArenaPosition(System.Random random, List<ArenaUnit> placed, double hitbox, double regionMinX, double regionMaxX)
    {
        const double wall = 16.0; // 与 BattleWorld 的墙厚一致，用来夹住战场边缘。
        double loX = Math.Max(regionMinX, wall);
        double hiX = Math.Max(loX, regionMaxX - hitbox);
        double loY = wall;
        double hiY = Math.Max(loY, BattleHeight - wall - hitbox);
        for (int attempt = 0; attempt < 80; attempt++)
        {
            double x = loX + random.NextDouble() * Math.Max(0.0, hiX - loX);
            double y = loY + random.NextDouble() * Math.Max(0.0, hiY - loY);
            if (!OverlapsAny(placed, x, y, hitbox))
            {
                return (x, y);
            }
        }

        int index = placed.Count;
        int columns = Math.Max(1, (int)((hiX - loX) / Math.Max(hitbox + 6.0, 1.0)) + 1);
        double gridX = loX + (index % columns) * (hitbox + 6.0);
        double gridY = loY + (index / columns) * (hitbox + 6.0);
        return (Math.Min(gridX, hiX), Math.Min(gridY, hiY));
    }

    /// <summary>检查新方块是否和已放方块重叠（额外留 6 像素空隙，保证能挤进去）。</summary>
    private static bool OverlapsAny(List<ArenaUnit> placed, double x, double y, double hitbox)
    {
        const double margin = 6.0;
        foreach (ArenaUnit unit in placed)
        {
            if (x < unit.X + unit.Hitbox + margin
                && unit.X < x + hitbox + margin
                && y < unit.Y + unit.Hitbox + margin
                && unit.Y < y + hitbox + margin)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>随机给一侧加绳子：每条按 ARENA_ROPE_CHANCE 概率出现，最多 ARENA_MAX_ROPES_PER_SIDE 条。</summary>
    private void AddArenaRopes(System.Random random, ArenaSideLayout layout)
    {
        int maxRopes = Math.Max(0, (int)Math.Round(ReadConstantNumber("ARENA_MAX_ROPES_PER_SIDE", 3.0)));
        double chance = ReadConstantNumber("ARENA_ROPE_CHANCE", 0.10);
        List<string> ropeIds = ReadArenaRopeIds();
        int guard = 0;
        while (layout.Ropes.Count < maxRopes && layout.Units.Count >= 2 && guard++ < 128)
        {
            if (random.NextDouble() >= chance)
            {
                continue;
            }

            int a = random.Next(layout.Units.Count);
            int b = random.Next(layout.Units.Count);
            if (a == b)
            {
                continue;
            }

            bool duplicate = layout.Ropes.Any(rope =>
                (rope.UnitA == a && rope.UnitB == b) || (rope.UnitA == b && rope.UnitB == a));
            if (duplicate)
            {
                continue;
            }

            string ropeId = ropeIds.Count == 0 ? "default_rope_0" : ropeIds[random.Next(ropeIds.Count)];
            layout.Ropes.Add((ropeId, a, b));
        }
    }

    /// <summary>第 round 场（0 起）的押注倒计时秒数：旧版 config 是 8 / 10 / 11 秒。</summary>
    public double ArenaBetSeconds(int round)
    {
        if (Data.Constants.TryGetValue("ARENA_BET_SECONDS", out JsonNode? node)
            && node is JsonArray array
            && array.Count > 0)
        {
            int index = Math.Clamp(round, 0, array.Count - 1);
            if (array[index] is JsonValue value && value.TryGetValue(out double seconds) && seconds > 0)
            {
                return seconds;
            }
        }

        return 10.0;
    }

    private double BlockPrice(string blockId)
    {
        return Data.Blocks.TryGetValue(blockId, out BlockDef? def) ? def.Price : 0.0;
    }

    /// <summary>方块碰撞箱外接正方形边长：方形取 Size，圆形取 2 倍半径。</summary>
    private double BlockHitbox(string blockId)
    {
        if (!Data.Blocks.TryGetValue(blockId, out BlockDef? def))
        {
            return 50.0;
        }

        return string.Equals(def.HitboxType, "circle", StringComparison.OrdinalIgnoreCase)
            ? def.Size * 2.0
            : def.Size;
    }

    private double ReadConstantNumber(string name, double fallback)
    {
        if (Data.Constants.TryGetValue(name, out JsonNode? node)
            && node is JsonValue value
            && value.TryGetValue(out double number))
        {
            return number;
        }

        return fallback;
    }

    private (double Min, double Max) ReadArenaPriceRange(int round)
    {
        if (Data.Constants.TryGetValue("ARENA_PRICE_RANGES", out JsonNode? node)
            && node is JsonArray ranges
            && ranges.Count > 0)
        {
            int index = Math.Clamp(round, 0, ranges.Count - 1);
            if (ranges[index] is JsonArray pair
                && pair.Count >= 2
                && pair[0] is JsonValue minNode && minNode.TryGetValue(out double min)
                && pair[1] is JsonValue maxNode && maxNode.TryGetValue(out double max))
            {
                return (min, max);
            }
        }

        return (140.0, 300.0);
    }

    private List<string> ReadArenaPool()
    {
        var pool = new List<string>();
        if (Data.Constants.TryGetValue("ARENA_BLOCK_POOL", out JsonNode? node) && node is JsonArray array)
        {
            foreach (JsonNode? item in array)
            {
                if (item is JsonValue value
                    && value.TryGetValue(out string? id)
                    && !string.IsNullOrEmpty(id)
                    && Data.Blocks.ContainsKey(id)
                    && !pool.Contains(id))
                {
                    pool.Add(id);
                }
            }
        }

        if (pool.Count == 0)
        {
            pool.AddRange(Data.Blocks.Keys);
        }

        return pool;
    }

    private List<string> ReadArenaRopeIds()
    {
        var ids = new List<string>();
        if (Data.Constants.TryGetValue("ARENA_RANDOM_ROPE_IDS", out JsonNode? node) && node is JsonArray array)
        {
            foreach (JsonNode? item in array)
            {
                if (item is JsonValue value
                    && value.TryGetValue(out string? id)
                    && !string.IsNullOrEmpty(id)
                    && Rules.RopeDefs.ContainsKey(id))
                {
                    ids.Add(id);
                }
            }
        }

        return ids;
    }

    /// <summary>
    /// 赌斗场随机阵容自测（无头验收用）：固定种子生成三场左右两侧阵容，
    /// 检查每边方块数与总价预算、方块站位在各自区域内、同侧不重叠、绳子数量与端点、靶子只可能出现在第 3 场。
    /// </summary>
    public bool SelfTestArenaLayouts(out string detail)
    {
        var random = new System.Random(20261108);
        double priceError = ReadConstantNumber("ARENA_PRICE_ERROR", 12.0);
        int maxBlocks = Math.Max(1, (int)Math.Round(ReadConstantNumber("ARENA_MAX_BLOCKS_PER_SIDE", 14.0)));
        int maxRopes = Math.Max(0, (int)Math.Round(ReadConstantNumber("ARENA_MAX_ROPES_PER_SIDE", 3.0)));
        double regionRatio = ReadConstantNumber("ARENA_SIDE_REGION_RATIO", 0.30);
        for (int round = 0; round < 3; round++)
        {
            (double minBudget, double maxBudget) = ReadArenaPriceRange(round);
            for (int side = 0; side < 2; side++)
            {
                bool leftSide = side == 0;
                ArenaSideLayout layout = RollArenaSide(random, round, leftSide);
                string label = $"第 {round + 1} 场 {(leftSide ? "A" : "B")} 侧";
                if (layout.Units.Count < 1 || layout.Units.Count > maxBlocks)
                {
                    detail = $"{label}方块数 {layout.Units.Count} 超出 1..{maxBlocks}";
                    return false;
                }

                double total = 0;
                double regionMin = leftSide ? 0.0 : BattleWidth * (1.0 - regionRatio);
                double regionMax = leftSide ? BattleWidth * regionRatio : BattleWidth;
                foreach (ArenaUnit unit in layout.Units)
                {
                    if (!Data.Blocks.TryGetValue(unit.BlockId, out BlockDef? def))
                    {
                        detail = $"{label}含未知方块 {unit.BlockId}";
                        return false;
                    }

                    total += def.Price;
                    if (round < 2 && unit.BlockId == "bazi")
                    {
                        detail = $"{label}在预算较低的场次买到了靶子";
                        return false;
                    }

                    if (unit.X < regionMin - 0.5
                        || unit.X + unit.Hitbox > regionMax + 0.5
                        || unit.Y < 15.5
                        || unit.Y + unit.Hitbox > BattleHeight - 15.5)
                    {
                        detail = $"{label}方块 {unit.BlockId} 站到了区域外（{unit.X:0.#}, {unit.Y:0.#}）";
                        return false;
                    }
                }

                if (total < minBudget - priceError - 0.01 || total > maxBudget + priceError + 0.01)
                {
                    detail = $"{label}总价 {total:0.#} 不在预算 {minBudget:0.#}~{maxBudget:0.#}±{priceError:0.#} 内";
                    return false;
                }

                for (int i = 0; i < layout.Units.Count; i++)
                {
                    for (int j = i + 1; j < layout.Units.Count; j++)
                    {
                        ArenaUnit a = layout.Units[i];
                        ArenaUnit b = layout.Units[j];
                        bool overlap = a.X < b.X + b.Hitbox - 0.5
                                       && b.X < a.X + a.Hitbox - 0.5
                                       && a.Y < b.Y + b.Hitbox - 0.5
                                       && b.Y < a.Y + a.Hitbox - 0.5;
                        if (overlap)
                        {
                            detail = $"{label}方块 {i + 1} 与 {j + 1} 重叠";
                            return false;
                        }
                    }
                }

                if (layout.Ropes.Count > maxRopes)
                {
                    detail = $"{label}绳子 {layout.Ropes.Count} 条超过 {maxRopes}";
                    return false;
                }

                foreach ((string ropeId, int unitA, int unitB) in layout.Ropes)
                {
                    if (unitA == unitB
                        || unitA < 0 || unitB < 0
                        || unitA >= layout.Units.Count || unitB >= layout.Units.Count)
                    {
                        detail = $"{label}有非法绳子端点";
                        return false;
                    }

                    if (!Rules.RopeDefs.ContainsKey(ropeId))
                    {
                        detail = $"{label}绳子 id {ropeId} 不存在";
                        return false;
                    }
                }
            }
        }

        detail = "三场两侧阵容均符合价格预算与站位规则";
        return true;
    }
}

/// <summary>赌斗场随机阵容里的一个单位：图鉴 id、初始坐标、碰撞箱边长（用于摆放避让）。</summary>
public sealed class ArenaUnit
{
    public string BlockId { get; init; } = "block_1";
    public double X { get; init; }
    public double Y { get; init; }
    public double Hitbox { get; init; } = 50.0;
}

/// <summary>赌斗场一侧的随机阵容：方块单位 + 同侧绳子（绳子端点用单位下标表示）。</summary>
public sealed class ArenaSideLayout
{
    public List<ArenaUnit> Units { get; } = new();
    public List<(string RopeId, int UnitA, int UnitB)> Ropes { get; } = new();
}
