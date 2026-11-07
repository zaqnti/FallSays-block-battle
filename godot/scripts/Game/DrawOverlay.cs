using System;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 战斗画面最上层的叠加绘制节点：开始文字、结局文字、伤害/回血飘字、编辑器拖拽幽灵等。
/// 由各屏注入绘制委托，避免创建大量 Label 节点。
/// </summary>
public partial class DrawOverlay : Node2D
{
    public Action<DrawOverlay>? DrawAction { get; set; }

    public override void _Draw()
    {
        DrawAction?.Invoke(this);
    }

    public void Refresh()
    {
        QueueRedraw();
    }
}
