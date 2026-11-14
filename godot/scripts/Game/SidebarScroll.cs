using System;
using System.Collections.Generic;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 右侧参战名单栏的交互状态：滚动量、两个折叠行的展开状态、已展开说明的条目、
/// 以及上一帧画出来的各个可点击矩形。绘制在 SidebarDrawer 里，输入处理在这里。
///
/// 对应 Python 原版的 sidebar_scroll / sidebar_detail_expanded / sidebar_roster_expanded /
/// expanded_detail_keys 几个全局状态。点击语义、拖动语义见 SidebarDrawer 顶部注释。
/// </summary>
public sealed class SidebarScroll
{
    private enum DragMode
    {
        None,
        Thumb,
        Content,
    }

    private DragMode _drag = DragMode.None;
    private float _dragStartMouseY;
    private float _dragStartValue;

    /// <summary>当前滚动量（像素）。</summary>
    public float Value { get; set; }

    /// <summary>内容总高度（SidebarDrawer.Draw 每帧写入）。</summary>
    public float ContentHeight { get; set; }

    /// <summary>“方块属性：”详情卡是否展开（原版默认展开）。</summary>
    public bool DetailExpanded { get; set; } = true;

    /// <summary>“存活方块：”名单是否展开（原版默认展开）。</summary>
    public bool RosterExpanded { get; set; } = true;

    /// <summary>已展开说明框的条目，key 形如 "skill:技能id" / "effect:效果id" / "buff:状态id"。</summary>
    public HashSet<string> ExpandedDetails { get; } = new();

    /// <summary>鼠标在窗口里的位置（绘制折叠行悬停、滚动条悬停用）。</summary>
    public Vector2 Mouse { get; set; }

    // 以下是上一帧绘制的可点击区域（屏幕坐标）。
    public Rect2 ToggleRect;
    public Rect2 RosterHeaderRect;
    public Rect2 DetailCardRect;
    public Rect2 ThumbRect;
    public Rect2 TrackRect;

    /// <summary>详情卡里每个可点开条目的名字行矩形。</summary>
    public List<(string Key, Rect2 Rect)> DetailHits { get; } = new();

    /// <summary>是否正拖着滚动条滑块（绘制时用来保持悬停色）。</summary>
    public bool IsDraggingThumb => _drag == DragMode.Thumb;

    /// <summary>重置游戏/换世界：滚动归零、两个折叠行回默认展开、收起全部说明框。</summary>
    public void ResetAll()
    {
        Value = 0f;
        DetailExpanded = true;
        RosterExpanded = true;
        ExpandedDetails.Clear();
        EndDrag();
    }

    /// <summary>点选战场上的方块：滚动归零、详情展开、收起其它说明框（原版选球行为）。</summary>
    public void SelectBall()
    {
        Value = 0f;
        DetailExpanded = true;
        ExpandedDetails.Clear();
        EndDrag();
    }

    /// <summary>只把滚动量归零（不改变展开状态）。</summary>
    public void ResetScroll()
    {
        Value = 0f;
        EndDrag();
    }

    /// <summary>内容比可视区高多少。内容不超高时为 0。</summary>
    public float MaxScroll()
    {
        return Math.Max(0f, ContentHeight - SidebarDrawer.ViewHeight);
    }

    /// <summary>把滚动量夹在合法范围内（内容高度变化后调用）。</summary>
    public void Clamp()
    {
        float max = MaxScroll();
        Value = max <= 0f ? 0f : Math.Clamp(Value, 0f, max);
    }

    /// <summary>
    /// 处理侧栏输入（滚轮 / 折叠行点击 / 名字点击展开说明 / 滚动条与内容拖动）。
    /// 返回 true 表示事件已被侧栏吃掉，界面层不要再处理。
    /// <paramref name="consumeReleaseAlways"/> 为 false 时（编辑器模式下），
    /// 左键松开若没有在拖动就放行，让编辑器继续处理方块拖拽的松手。
    /// </summary>
    public bool HandleInput(InputEvent @event, bool consumeReleaseAlways = true)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                Mouse = motion.Position;
                if (_drag != DragMode.None)
                {
                    ApplyDrag(motion.Position.Y);
                    return true;
                }

                return motion.Position.X >= SidebarDrawer.X;

            case InputEventMouseButton button:
                Mouse = button.Position;
                if (button.ButtonIndex == MouseButton.WheelUp || button.ButtonIndex == MouseButton.WheelDown)
                {
                    if (button.Pressed && button.Position.X >= SidebarDrawer.X)
                    {
                        float max = MaxScroll();
                        if (max > 0f)
                        {
                            float direction = button.ButtonIndex == MouseButton.WheelUp ? -1f : 1f;
                            Value = Math.Clamp(Value + direction * SidebarDrawer.ScrollStep, 0f, max);
                        }

                        return true;
                    }

                    return button.Position.X >= SidebarDrawer.X;
                }

                if (button.ButtonIndex != MouseButton.Left)
                {
                    return button.Position.X >= SidebarDrawer.X;
                }

                if (button.Pressed)
                {
                    HandleLeftPress(button.Position);
                    return button.Position.X >= SidebarDrawer.X;
                }

                // 左键松开：拖动中只结束拖动（不把松手交给下面的方块拖拽逻辑）。
                if (_drag != DragMode.None)
                {
                    EndDrag();
                    return true;
                }

                return consumeReleaseAlways && button.Position.X >= SidebarDrawer.X;

            default:
                return false;
        }
    }

    /// <summary>左键按下：按原版顺序判断点到了哪个区域。</summary>
    private void HandleLeftPress(Vector2 point)
    {
        if (point.X < SidebarDrawer.X)
        {
            return;
        }

        // ① 固定“方块属性：”折叠行：切换详情卡，并把滚动归零。
        if (ToggleRect.HasPoint(point))
        {
            DetailExpanded = !DetailExpanded;
            Value = 0f;
            EndDrag();
            return;
        }

        var viewRect = new Rect2(SidebarDrawer.ViewX, SidebarDrawer.ViewY - Value, SidebarDrawer.ViewWidth, SidebarDrawer.ViewHeight);

        // ② “存活方块：”折叠行（在滚动内容里，必须真的在可视区内才响应）。
        if (RosterHeaderRect.HasPoint(point) && viewRect.HasPoint(point))
        {
            RosterExpanded = !RosterExpanded;
            EndDrag();
            return;
        }

        // ③ 详情卡里的技能/特殊效果/buff 名字：展开或收起说明框。
        if (viewRect.HasPoint(point))
        {
            foreach ((string key, Rect2 rect) in DetailHits)
            {
                if (rect.HasPoint(point))
                {
                    if (!ExpandedDetails.Add(key))
                    {
                        ExpandedDetails.Remove(key);
                    }

                    EndDrag();
                    return;
                }
            }
        }

        float max = MaxScroll();
        if (max <= 0.5f)
        {
            return;
        }

        // ④ 滚动条滑块：开始拖。
        if (ThumbRect.HasPoint(point))
        {
            StartDrag(DragMode.Thumb, point.Y);
            return;
        }

        // ⑤ 滚动条轨道空白：让滑块中心跳到点击位置，然后接着拖。
        if (TrackRect.HasPoint(point))
        {
            float travel = Math.Max(1f, TrackRect.Size.Y - ThumbRect.Size.Y);
            float thumbCenterOffset = point.Y - TrackRect.Position.Y - ThumbRect.Size.Y * 0.5f;
            Value = Math.Clamp(thumbCenterOffset / travel * max, 0f, max);
            StartDrag(DragMode.Thumb, point.Y);
            return;
        }

        // ⑥ 内容区其它位置：按住拖动内容（和原版一样，往下拖内容往回滚）。
        if (viewRect.HasPoint(point))
        {
            StartDrag(DragMode.Content, point.Y);
        }
    }

    private void StartDrag(DragMode mode, float mouseY)
    {
        _drag = mode;
        _dragStartMouseY = mouseY;
        _dragStartValue = Value;
    }

    private void ApplyDrag(float mouseY)
    {
        float max = MaxScroll();
        if (_drag == DragMode.Thumb)
        {
            float travel = Math.Max(1f, TrackRect.Size.Y - ThumbRect.Size.Y);
            Value = Math.Clamp(_dragStartValue + (mouseY - _dragStartMouseY) * max / travel, 0f, max);
        }
        else
        {
            Value = Math.Clamp(_dragStartValue - (mouseY - _dragStartMouseY), 0f, max);
        }
    }

    private void EndDrag()
    {
        _drag = DragMode.None;
    }
}
