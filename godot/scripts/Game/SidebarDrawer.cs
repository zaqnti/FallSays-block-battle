using System;
using System.Collections.Generic;
using BallGame.Core;
using BallGame.Domain;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 右侧参战名单栏（对应 Python 原版侧边栏）：固定“面板”标题栏 + 方块属性折叠行 + 存活方块折叠行，
/// 存活方块按阵营分组显示成白色卡片。支持滚轮滚动与滚动条（内容超出可视区时出现）。
/// </summary>
public static class SidebarDrawer
{
    public const float X = 800f;
    public const float Width = 260f;
    public const float HeaderHeight = 56f;
    public const float Margin = 12f;
    private const float ToggleHeight = 34f;

    /// <summary>内容区（标题栏以下）的起始 y 和可见高度，供滚轮限位使用。</summary>
    public const float ContentTop = HeaderHeight + 12f;
    public const float ContentViewHeight = 900f - ContentTop - Margin;

    // 滚动条（数值来自 config.py：SIDEBAR_SCROLLBAR_*）
    private const float ScrollStep = 44f;
    private const float ScrollbarWidth = 8f;
    private const float ScrollbarMargin = 6f;
    private const float ScrollbarMinThumb = 28f;
    private static readonly Color ScrollbarTrackColor = Color.Color8(214, 219, 225);
    private static readonly Color ScrollbarThumbColor = Color.Color8(150, 158, 166);

    /// <summary>
    /// 画右侧参战名单栏；返回内容总高度（界面层拿它来限制滚轮范围）。
    /// scrollY 是内容已经向上滚动的像素数。
    /// </summary>
    public static float Draw(CanvasItem target, GameSession session, BattleWorld? world, BallState? selected, float scrollY = 0f)
    {
        // ① 背景与左边框
        target.DrawRect(new Rect2(X, 0, Width, 900), UiTheme.SidebarBackground);
        target.DrawRect(new Rect2(X, 0, 2, 900), UiTheme.SidebarBorder);

        float contentX = X + Margin;
        float contentWidth = Width - Margin * 2;
        float y = ContentTop - scrollY;

        // ② “方块属性：▼” 折叠行
        DrawToggleRow(target, contentX, y, contentWidth, "方块属性：");
        y += ToggleHeight;

        // ③ 方块详情 / 提示
        if (selected is not null)
        {
            y = DrawDetailCard(target, contentX, y, contentWidth, selected, session);
        }
        else
        {
            DrawHintBox(target, contentX, y, contentWidth, "战斗开始后点击方块查看");
            y += 34;
        }

        y += 12;

        // ④ “存活方块：▼” 折叠行
        DrawToggleRow(target, contentX, y, contentWidth, "存活方块：");
        y += ToggleHeight + 8;

        // ⑤ 按阵营分组的白色卡片（内容超出时整体上移，由滚轮控制 scrollY）
        if (world is null || world.Balls.Count == 0)
        {
            UiTheme.DrawText(target, "暂无参战方块", 17, UiTheme.EmptyText, contentX + contentWidth * 0.5f, y + 12, centered: true);
            y += 36;
        }
        else
        {
            foreach ((string team, List<BallState> balls) in GroupByTeam(world))
            {
                y = DrawTeamCard(target, contentX, y, contentWidth, team, balls);
                y += 14;
            }
        }

        float contentHeight = Math.Max(0f, y + scrollY - ContentTop);

        // ⑥ 固定标题栏（最后画，盖住滚到上方的内容）
        target.DrawRect(new Rect2(X + 2, 0, Width - 2, HeaderHeight), UiTheme.SidebarHeaderBackground);
        target.DrawRect(new Rect2(X + 2, HeaderHeight - 2, Width - 2, 2), UiTheme.SidebarHeaderBorder);
        UiTheme.DrawText(target, "面板", 24, UiTheme.SidebarHeaderText, X + 18, HeaderHeight * 0.5f, centered: false);

        // ⑦ 滚动条：内容比可视区高时才出现
        DrawScrollbar(target, contentHeight, scrollY);
        return contentHeight;
    }

    /// <summary>画滚动条（轨道 + 滑块），对应 Python 原版的侧边栏滚动条。</summary>
    private static void DrawScrollbar(CanvasItem target, float contentHeight, float scrollY)
    {
        float maxScroll = contentHeight - ContentViewHeight;
        if (maxScroll <= 0.5f)
        {
            return;
        }

        Rect2 track = ScrollbarTrackRect();
        target.DrawRect(track, ScrollbarTrackColor);
        float thumbHeight = ScrollbarThumbHeight(contentHeight);
        float thumbY = ScrollbarThumbTop(contentHeight, scrollY);
        target.DrawRect(new Rect2(track.Position.X, thumbY, ScrollbarWidth, thumbHeight), ScrollbarThumbColor);
    }

    /// <summary>滚动条轨道矩形（内容超出可视区时才有意义）。</summary>
    public static Rect2 ScrollbarTrackRect()
    {
        return new Rect2(X + Width - ScrollbarMargin - ScrollbarWidth, ContentTop, ScrollbarWidth, ContentViewHeight);
    }

    /// <summary>滚动条滑块高度。</summary>
    public static float ScrollbarThumbHeight(float contentHeight)
    {
        return Math.Max(ScrollbarMinThumb, ContentViewHeight * ContentViewHeight / Math.Max(1f, contentHeight));
    }

    /// <summary>滚动条滑块顶部 y 坐标。</summary>
    public static float ScrollbarThumbTop(float contentHeight, float scrollY)
    {
        float maxScroll = Math.Max(0f, contentHeight - ContentViewHeight);
        float thumbHeight = ScrollbarThumbHeight(contentHeight);
        float t = maxScroll <= 0.5f ? 0f : Math.Clamp(scrollY / maxScroll, 0f, 1f);
        return ContentTop + (ContentViewHeight - thumbHeight) * t;
    }

    /// <summary>把滑块拖到某个顶部位置时对应的 scrollY（供拖拽滚动条用）。</summary>
    public static float ScrollFromThumbTop(float contentHeight, float thumbTop)
    {
        float maxScroll = Math.Max(0f, contentHeight - ContentViewHeight);
        if (maxScroll <= 0.5f)
        {
            return 0f;
        }

        float thumbHeight = ScrollbarThumbHeight(contentHeight);
        float travel = ContentViewHeight - thumbHeight;
        float t = travel <= 0.5f ? 0f : Math.Clamp((thumbTop - ContentTop) / travel, 0f, 1f);
        return t * maxScroll;
    }

    /// <summary>滚轮滚一格的目标值（供界面层调用）。</summary>
    public static float ScrollBy(float contentHeight, float scrollY, int direction)
    {
        float maxScroll = Math.Max(0f, contentHeight - ContentViewHeight);
        return Math.Clamp(scrollY + direction * ScrollStep, 0f, maxScroll);
    }

    private static void DrawToggleRow(CanvasItem target, float x, float y, float width, string text)
    {
        UiTheme.DrawRoundedRect(target, new Rect2(x, y, width, ToggleHeight), UiTheme.ToggleBackground, UiTheme.ToggleBorder, 1, 6);
        target.DrawRect(new Rect2(x + 1, y + 1, 4, ToggleHeight - 2), UiTheme.ToggleTriangle);
        UiTheme.DrawText(target, text, 17, UiTheme.ToggleText, x + 14, y + ToggleHeight * 0.5f, centered: false);

        // ▼ 三角
        float triangleX = x + width - 22;
        float triangleY = y + ToggleHeight * 0.5f - 3;
        target.DrawColoredPolygon(
            new[] { new Vector2(triangleX, triangleY), new Vector2(triangleX + 12, triangleY), new Vector2(triangleX + 6, triangleY + 8) },
            UiTheme.ToggleTriangle);
    }

    private static void DrawHintBox(CanvasItem target, float x, float y, float width, string text)
    {
        UiTheme.DrawRoundedRect(target, new Rect2(x, y, width, 30), UiTheme.DetailHintBackground, UiTheme.ToggleBorder, 1, 6);
        UiTheme.DrawText(target, text, 14, UiTheme.DetailHintColor, x + width * 0.5f, y + 15, centered: true);
    }

    private static float DrawDetailCard(CanvasItem target, float x, float y, float width, BallState ball, GameSession session)
    {
        var lines = new List<string>
        {
            "生命：" + (int)Math.Round(ball.Hp) + " / " + (int)Math.Round(ball.MaxHp),
        };

        BlockDef? def = session.Data.Blocks.TryGetValue(ball.Id, out BlockDef? blockDef) ? blockDef : null;
        if (def is not null && ball.MaxHp > def.MaxHp + 0.001)
        {
            lines.Add("（最大生命 +" + FormatNumber(ball.MaxHp - def.MaxHp) + "）");
        }

        // 冰冻中攻击按 0 显示，和原版侧边栏、伤害结算保持一致。
        lines.Add(ball.Frozen ? "攻击：0（冰冻中）" : "攻击：" + FormatNumber(ball.Attack));

        lines.Add("移速：" + FormatNumber(ball.Speed));
        if (ball.SpeedBonusLeft > 0.001)
        {
            lines.Add("（巡航 " + FormatNumber(ball.CruisingSpeed) + "，+" + FormatNumber(ball.SpeedBonusLeft) + "）");
        }

        lines.Add("尺寸：" + FormatNumber(ball.Size) + (Math.Abs(ball.Size - ball.InitialSize) > 0.001 ? "（初始 " + FormatNumber(ball.InitialSize) + "）" : ""));
        lines.Add("质量：" + FormatNumber(ball.Mass));
        if (def is not null)
        {
            lines.Add("价格：" + FormatNumber(def.Price));
        }

        if (ball.Shield > 0)
        {
            lines.Add("护盾：" + FormatNumber(ball.Shield));
        }

        if (ball.Defense > 0)
        {
            lines.Add("防御：" + FormatNumber(ball.Defense));
        }

        // 技能 / 特殊效果：中文名下面跟一行说明，玩家不用再翻图鉴。
        foreach (string skillId in ball.SkillIds)
        {
            lines.Add("技能：" + session.SkillName(skillId));
            AddWrappedLine(lines, "    ", session.SkillDescription(skillId), width);
        }

        foreach (string effectId in ball.EffectIds)
        {
            lines.Add("特殊效果：" + session.EffectName(effectId));
            AddWrappedLine(lines, "    ", session.EffectDescription(effectId), width);
        }

        // 状态（buff）：烧伤显示等级/层数，其它状态显示剩余秒数；后面再跟一行说明。
        foreach (StatusInstance status in ball.Statuses.Values)
        {
            string suffix = status.Id == "burn"
                ? "（等级 " + FormatNumber(status.GetParam("level")) + "，层数 " + FormatNumber(status.GetParam("stacks")) + "）"
                : "（剩余 " + FormatNumber(status.TimeLeft) + " 秒）";
            lines.Add("状态：" + status.Name + suffix);
            AddWrappedLine(lines, "    ", session.StatusDescription(status.Id), width);
        }

        // 标签：用 TAG_DISPLAY_NAMES 翻成中文；太长时按卡片宽度折行（每行去掉前缀后缩进对齐）。
        if (ball.Tags.Count > 0)
        {
            AddWrappedLine(lines, "标签：", session.TagText(ball.Tags), width);
        }

        float height = 12 + 20 + lines.Count * 21 + 10;
        UiTheme.DrawRoundedRect(target, new Rect2(x, y, width, height), UiTheme.CardBackground, UiTheme.CardBorder, 1, 8);
        target.DrawRect(new Rect2(x + 1, y + 1, 4, height - 2), UiTheme.TeamColor(ball.Team));
        UiTheme.DrawText(target, ball.Name, 18, UiTheme.CardFactionText, x + 14, y + 12 + 10, centered: false, shadow: false);

        float lineY = y + 12 + 28;
        foreach (string line in lines)
        {
            // 说明行以 4 个空格缩进开头，用略浅的字色，和数值行区分开。
            bool wrapped = line.StartsWith("    ", StringComparison.Ordinal);
            UiTheme.DrawText(target, line, 15, wrapped ? UiTheme.DetailHintColor : UiTheme.CardBlockText, x + 14, lineY + 8, centered: false);
            lineY += 21;
        }

        return y + height;
    }

    /// <summary>
    /// 把“前缀 + 长文本”按卡片宽度折成多行塞进 lines；
    /// 第一行带前缀，之后的续行缩进 4 个汉字的宽度，读起来像原版侧边栏的自动换行。
    /// </summary>
    private static void AddWrappedLine(List<string> lines, string prefix, string text, float cardWidth)
    {
        const int fontSize = 15;
        float limit = Math.Max(60f, cardWidth - 26f);
        string rest = text;
        bool first = true;
        while (rest.Length > 0)
        {
            string head = first ? prefix : "    ";
            string candidate = head + rest;
            if (UiTheme.MeasureText(candidate, fontSize, 0f, 0f, centered: false).Size.X <= limit || rest.Length == 1)
            {
                lines.Add(candidate);
                return;
            }

            // 从后往前找能放下的最短前缀，按字符切（tag 名都是中文短词，按字符切不会切坏英文 id）。
            int take = rest.Length - 1;
            while (take > 1 && UiTheme.MeasureText(head + rest[..take], fontSize, 0f, 0f, centered: false).Size.X > limit)
            {
                take--;
            }

            lines.Add(head + rest[..take]);
            rest = rest[take..];
            first = false;
        }
    }

    private static float DrawTeamCard(CanvasItem target, float x, float y, float width, string team, List<BallState> balls)
    {
        float height = 12 + 24 + balls.Count * 24 + 8;
        UiTheme.DrawRoundedRect(target, new Rect2(x, y, width, height), UiTheme.CardBackground, UiTheme.CardBorder, 1, 8);
        target.DrawRect(new Rect2(x + 1, y + 1, 4, height - 2), UiTheme.TeamColor(team));

        // 无阵营方块沿用 Python 原版的标题「无阵营单位：」。
        string teamText = team.Length == 0 ? "无阵营单位：" : "阵营：" + team;
        UiTheme.DrawText(target, teamText, 18, UiTheme.CardFactionText, x + 16, y + 10 + 10, centered: false);
        target.DrawCircle(new Vector2(x + 20, y + 34), 4.0f, UiTheme.TeamColor(team));

        float rowY = y + 40;
        foreach (BallState ball in balls)
        {
            target.DrawCircle(new Vector2(x + 30, rowY + 10), 2.5f, UiTheme.TeamColor(team));
            UiTheme.DrawText(target, ball.Name, 17, UiTheme.CardBlockText, x + 40, rowY + 10, centered: false);
            rowY += 24;
        }

        return y + height;
    }

    private static IEnumerable<(string Team, List<BallState> Balls)> GroupByTeam(BattleWorld world)
    {
        var order = new List<string> { "A", "B", "C", "D" };
        var groups = new Dictionary<string, List<BallState>>(StringComparer.Ordinal);
        foreach (BallState ball in world.Balls)
        {
            if (!ball.IsAlive)
            {
                continue;
            }

            string team = ball.Team ?? "";
            if (!groups.TryGetValue(team, out List<BallState>? list))
            {
                list = new List<BallState>();
                groups[team] = list;
            }

            list.Add(ball);
        }

        foreach (string team in order)
        {
            if (groups.TryGetValue(team, out List<BallState>? list) && list.Count > 0)
            {
                yield return (team, list);
            }
        }

        foreach ((string team, List<BallState> list) in groups)
        {
            if (!order.Contains(team) && team.Length > 0)
            {
                yield return (team, list);
            }
        }

        if (groups.TryGetValue("", out List<BallState>? noTeam) && noTeam.Count > 0)
        {
            yield return ("", noTeam);
        }
    }

    private static string FormatNumber(double value)
    {
        return Math.Abs(value - Math.Round(value)) < 0.001 ? ((int)Math.Round(value)).ToString() : value.ToString("0.##");
    }
}
