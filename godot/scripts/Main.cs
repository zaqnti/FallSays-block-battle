using System;
using Godot;
using BallGame.Core;
using BallGame.Domain;

/// <summary>
/// 游戏主场景的根脚本。
///
/// P0 阶段：只打印一行日志，证明「Godot 能加载 C# 程序集 → 能启动场景 → 能执行 C# 代码」。
/// P1 阶段：启动时按 Python 版 config.py 的顺序拼出完整游戏数据：
///   ① 读 res://assets/data/config.json（内置图鉴与常量）；
///   ② 读 res://assets/data/技能配置.txt（自定义技能、参数别名）；
///   ③ 读 res://assets/data/技能说明配置.txt（技能 / 特殊效果 / buff 的中文说明并合并）；
///   ④ 把数量与配置错误打印到控制台，证明「Python 版启动时能拿到的数据，Godot 版也拿到了」。
/// 后续 P2 开始，这个主场景会逐步换成真正的战斗 / 面板 / 侧边栏结构。
/// </summary>
public partial class Main : Node2D
{
    private const string ConfigResourcePath = "res://assets/data/config.json";
    private const string SkillConfigResourcePath = "res://assets/data/技能配置.txt";
    private const string SkillDescriptionResourcePath = "res://assets/data/技能说明配置.txt";

    public override void _Ready()
    {
        GD.Print("[P0] 主场景已启动");
        LoadGameData();
    }

    /// <summary>
    /// 加载并合并启动数据。Godot 的 res:// 路径不能直接用 System.IO 读，要用 FileAccess；
    /// 数据格式有问题时 Domain 层会给出中文错误，这里统一打到 Godot 错误面板，避免静默失败。
    /// </summary>
    private static void LoadGameData()
    {
        try
        {
            if (!FileAccess.FileExists(ConfigResourcePath))
            {
                throw new System.IO.FileNotFoundException(
                    $"找不到配置数据文件：{ConfigResourcePath}");
            }

            string json = FileAccess.GetFileAsString(ConfigResourcePath);
            string? skillConfigText = ReadTextIfExists(SkillConfigResourcePath);
            string? descriptionText = ReadTextIfExists(SkillDescriptionResourcePath);

            GameDataResult result = GameDataLoader.LoadFromTexts(json, skillConfigText, descriptionText);
            ConfigData config = result.Data;
            GD.Print(
                $"[P1] 数据加载成功：方块 {config.Blocks.Count} 个 / 常量 {config.Constants.Count} 条 / " +
                $"技能 {config.Skills.Count} 个（含自定义 {result.CustomSkillCount} 个）/ " +
                $"特殊效果 {config.Effects.Count} 个 / 状态 {config.Statuses.Count} 个");
            GD.Print(
                $"[P1] 技能说明合并：技能 {result.Descriptions.SkillDescriptions.Count} 条 / " +
                $"特殊效果 {result.Descriptions.EffectDescriptions.Count} 条 / " +
                $"buff {result.Descriptions.BuffDescriptions.Count} 条 / " +
                $"参数别名 {result.ParameterAliases.Count} 个 / 配置错误 {result.Errors.Count} 条");

            // P2-2 起：把图鉴数据翻译成战斗规则，证明“配置 → 规则”这条链路是通的。
            // P2-3 开始真正创建战斗世界（BattleWorld）时直接复用这份规则。
            BattleRules rules = BattleRulesFactory.FromConfig(config);
            GD.Print(
                $"[P2] 伤害规则：闪避技能 {rules.DodgeChargeSkills.Count} 个 / " +
                $"减伤效果 {rules.DamageReductions.Count} 个 / " +
                $"护盾类效果 {rules.ShieldBlocksAllEffects.Count} 个 / " +
                $"背面撞击 ×{rules.BackHitFactor}");
            GD.Print(
                $"[P2] 状态与技能规则：状态 {rules.StatusPolarities.Count} 个 / " +
                $"技能 {rules.Skills.Count} 个（内置 {rules.BuiltinSkillIds.Count} 个）/ " +
                $"烈焰升级 {rules.FlameUpgradeLevels.Count} 级 / " +
                $"冰冻解冻伤害 {rules.Frozen.ThawDamageBase}+{rules.Frozen.ThawDamageRatio}×最大生命");
            GD.Print(
                $"[P2] 绳子规则：绳子 {rules.RopeDefs.Count} 种 / 拉力系数 {rules.RopePullCoef} / " +
                $"僵持换向间隔 {rules.RopeDirectionChangeInterval} 秒");
            GD.Print(
                $"[P2] 电极与充能规则：电极半径 {rules.Pole.ElectrodeRadius} / " +
                $"充能球间隔 {rules.Pole.ChargeBallInterval} 秒 / " +
                $"电球伤害 {rules.Pole.ElectricBallDamage} / " +
                $"正极上限 集团 {rules.Pole.PositiveGroupLimit} 个 / " +
                $"负极上限 集团 {rules.Pole.NegativeGroupLimit} 个");

            // 配置写错时不中断启动，但要逐条打出来（Python 版会把错误显示在界面上）。
            foreach (string error in result.Errors)
            {
                GD.PushWarning("[P1] 配置错误：" + error);
            }
        }
        catch (Exception error)
        {
            GD.PushError("[P1] 数据加载失败：" + error.Message);
        }
    }

    /// <summary>文件存在就整份读成字符串；不存在返回 null（交回 Domain 层按“缺文件”处理）。</summary>
    private static string? ReadTextIfExists(string resourcePath)
    {
        return FileAccess.FileExists(resourcePath) ? FileAccess.GetFileAsString(resourcePath) : null;
    }
}
