using Godot;

namespace BallGame.Game;

/// <summary>
/// 右侧参战名单栏的滚动状态与输入处理（滚轮 + 按住滚动条滑块拖动）。
/// 对战、赌斗场、编辑器三个界面原先各抄了一份相同逻辑，现在统一放在这里；
/// 界面只持有该类的一个实例，并把内容总高度交给它做限位。
/// </summary>
public sealed class SidebarScroll
{
    /// <summary>内容已向上滚动的像素数（0 = 顶部）。</summary>
    public float Value { get; set; }

    /// <summary>最近一次画侧边栏时得到的内容总高度（由 SidebarDrawer.Draw 返回）。</summary>
    public float ContentHeight { get; set; }

    private bool _dragging;
    private float _dragOffset;

    /// <summary>重置到顶部并结束拖动（换世界、重开一局时用）。</summary>
    public void Reset()
    {
        Value = 0f;
        _dragging = false;
        _dragOffset = 0f;
    }

    /// <summary>
    /// 画完侧边栏后调用：内容高度变化时把滚动位置夹回 [0, 最大滚动量]，
    /// 避免内容变短后画面停在空白处（原实现三处都各写了一遍，现在只在这里写）。
    /// </summary>
    public void Clamp()
    {
        Value = Mathf.Clamp(Value, 0f, MaxScroll());
    }

    private float MaxScroll()
    {
        return Mathf.Max(0f, ContentHeight - SidebarDrawer.ContentViewHeight);
    }

    /// <summary>
    /// 处理一条输入事件；返回 true 表示事件属于侧边栏、已经消费，界面不要再当按钮或点选处理。
    /// consumeReleaseAlways：左键松开时是否无条件吞掉。对战/赌斗场为 true（与原行为一致）；
    /// 编辑器传 false，让“没有拖滚动条时的松开”继续传给 HandleRelease，
    /// 否则图鉴/战场方块拖到一半松开鼠标会永远放不下去。
    /// </summary>
    public bool HandleInput(InputEvent @event, bool consumeReleaseAlways = true)
    {
        // 滚轮：鼠标在侧边栏区域时滚动内容，上下各一格 44px。
        if (@event is InputEventMouseButton wheel && wheel.Pressed && wheel.Position.X >= SidebarDrawer.X)
        {
            if (wheel.ButtonIndex == MouseButton.WheelUp)
            {
                Value = SidebarDrawer.ScrollBy(ContentHeight, Value, -1);
                return true;
            }

            if (wheel.ButtonIndex == MouseButton.WheelDown)
            {
                Value = SidebarDrawer.ScrollBy(ContentHeight, Value, 1);
                return true;
            }
        }

        // 拖动滚动条：按住后鼠标移动，滑块顶部跟着鼠标走。
        if (@event is InputEventMouseMotion dragMotion && _dragging)
        {
            Value = SidebarDrawer.ScrollFromThumbTop(ContentHeight, dragMotion.Position.Y - _dragOffset);
            return true;
        }

        if (@event is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left)
        {
            if (!button.Pressed)
            {
                if (_dragging)
                {
                    _dragging = false;
                    return true;
                }

                // 没在拖动时：对战/赌斗场仍然吞掉松开事件（原行为）；编辑器放行给拖拽逻辑。
                return consumeReleaseAlways;
            }

            // 按下：点在滚动条轨道上才开始拖；点滑块保持抓取位置，点空白处让滑块中心跳过去。
            if (MaxScroll() > 0.5f && SidebarDrawer.ScrollbarTrackRect().HasPoint(button.Position))
            {
                float thumbTop = SidebarDrawer.ScrollbarThumbTop(ContentHeight, Value);
                float thumbHeight = SidebarDrawer.ScrollbarThumbHeight(ContentHeight);
                bool onThumb = button.Position.Y >= thumbTop && button.Position.Y <= thumbTop + thumbHeight;
                _dragging = true;
                _dragOffset = onThumb ? button.Position.Y - thumbTop : thumbHeight * 0.5f;
                if (!onThumb)
                {
                    Value = SidebarDrawer.ScrollFromThumbTop(ContentHeight, button.Position.Y - _dragOffset);
                }

                return true;
            }
        }

        return false;
    }
}
