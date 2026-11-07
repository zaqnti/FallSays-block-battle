using Godot;
using BallGame.Domain;

/// <summary>
/// 游戏主场景的根脚本。
///
/// P0 阶段：只打印一行日志，证明「Godot 能加载 C# 程序集 → 能启动场景 → 能执行 C# 代码」。
/// P1 切片 3a：启动时读取 res://assets/data/config.json，用 ConfigData 解析成 C# 数据对象，
///   并把加载到的数量打印到控制台——证明「config.py 里的数值已经能在 Godot 里读到」。
/// 后续 P2 开始，这个主场景会逐步换成真正的战斗 / 面板 / 侧边栏结构。
/// </summary>
public partial class Main : Node2D
{
    public override void _Ready()
    {
        GD.Print("[P0] 主场景已启动");
        LoadConfigData();
    }

    /// <summary>
    /// 读取并解析配置数据。Godot 的 res:// 路径不能直接用 System.IO 读，要用 FileAccess；
    /// 数据格式有问题时 ConfigData.Load 会给出中文错误，这里统一打到 Godot 错误面板，避免静默失败。
    /// </summary>
    private static void LoadConfigData()
    {
        try
        {
            if (!FileAccess.FileExists(ConfigData.DefaultResourcePath))
            {
                throw new System.IO.FileNotFoundException(
                    $"找不到配置数据文件：{ConfigData.DefaultResourcePath}");
            }

            string json = FileAccess.GetFileAsString(ConfigData.DefaultResourcePath);
            ConfigData config = ConfigData.Load(json);
            GD.Print(
                $"[P1] 配置数据加载成功：方块 {config.Blocks.Count} 个 / " +
                $"常量 {config.Constants.Count} 条 / 技能 {config.Skills.Count} 个 / " +
                $"特殊效果 {config.Effects.Count} 个 / 状态 {config.Statuses.Count} 个");
        }
        catch (System.Exception error)
        {
            GD.PushError("[P1] 配置数据加载失败：" + error.Message);
        }
    }
}
