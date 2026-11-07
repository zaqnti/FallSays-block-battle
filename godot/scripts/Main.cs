using Godot;

/// <summary>
/// P0 骨架的占位脚本：只在游戏启动时打印一行日志。
/// 它的唯一作用，是证明「Godot 能加载 C# 程序集 → 能启动场景 → 能执行 C# 代码」这条链路是通的。
/// 后续 P1 开始后，这个空场景会被真正的游戏主场景替换。
/// </summary>
public partial class Main : Node2D
{
    public override void _Ready()
    {
        GD.Print("[P0] 主场景已启动");
    }
}
