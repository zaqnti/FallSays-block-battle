using System;
using System.Collections.Generic;
using BallGame.Core;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 右侧参战名单栏（对应 Python 原版侧边栏）：固定“面板”标题栏 + 方块属性折叠行 + 存活方块折叠行，
/// 存活方块按阵营分组显示成白色卡片。只负责画，不处理滚动/折叠交互（点击折叠后续可加）。
/// </summary>
public static class SidebarDrawer
{
    public const float X = 800f;
    public const float Width = 260f;
    private const float HeaderHeight = 56f;
    private const float Margin = 12f;
    private const float ToggleHeight = 34f;

    public static void Draw(CanvasItem target, GameSession session, BattleWorld? world, BallState? selected)
    {
        // ① 背景与左边框
        target.DrawRect(new Rect2(X, 0, Width, 900), UiTheme.SidebarBackground);
        target.DrawRect(new Rect2(X, 0, 2, 900), UiTheme.SidebarBorder);

        // ② 固定标题栏
        target.DrawRect(new Rect2(X + 2, 0, Width - 2, HeaderHeight), UiTheme.SidebarHeaderBackground);
        target.DrawRect(new Rect2(X + 2, HeaderHeight - 2, Width - 2, 2), UiTheme.SidebarHeaderBorder);
        UiTheme.DrawText(target, "面板", 24, UiTheme.SidebarHeaderText, X + 18, HeaderHeight * 0.5f, centered: false);

        float contentX = X + Margin;
        float contentWidth = Width - Margin * 2;
        float y = HeaderHeight + 12;

        // ③ “方块属性：▼” 折叠行
        DrawToggleRow(target, contentX, y, contentWidth, "方块属性：");
        y += ToggleHeight;

        // ④ 方块详情 / 提示
        if (selected is not null)
        {
            y = DrawDetailCard(target, contentX, y, contentWidth, selected);
        }
        else
        {
            DrawHintBox(target, contentX, y, contentWidth, "战斗开始后点击方块查看");
            y += 34;
        }

        y += 12;

        // ⑤ “存活方块：▼” 折叠行
        DrawToggleRow(target, contentX, y, contentWidth, "存活方块：");
        y += ToggleHeight + 8;

        // ⑥ 按阵营分组的白色卡片
        if (world is null || world.Balls.Count == 0)
        {
            UiTheme.DrawText(target, "暂无参战方块", 17, UiTheme.EmptyText, contentX + contentWidth * 0.5f, y + 12, centered: true);
            return;
        }

        foreach ((string team, List<BallState> balls) in GroupByTeam(world))
        {
            if (y > 900 - 24)
            {
                break; // 侧边栏不滚动：超出部分先不画，避免画出窗口
            }

            y = DrawTeamCard(target, contentX, y, contentWidth, team, balls);
            y += 14;
        }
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

    private static float DrawDetailCard(CanvasItem target, float x, float y, float width, BallState ball)
    {
        var lines = new List<string>
        {
            "生命：" + (int)Math.Round(ball.Hp) + " / " + (int)Math.Round(ball.MaxHp),
            "攻击：" + FormatNumber(ball.Attack),
            "防御：" + FormatNumber(ball.Defense),
            "移速：" + FormatNumber(ball.CruisingSpeed),
            "尺寸：" + FormatNumber(ball.Size),
            "质量：" + FormatNumber(ball.Mass),
        };

        if (ball.Shield > 0)
        {
            lines.Add("护盾：" + FormatNumber(ball.Shield));
        }

        if (ball.SkillIds.Count > 0)
        {
            lines.Add("技能：" + string.Join(",", ball.SkillIds));
        }

        if (ball.EffectIds.Count > 0)
        {
            lines.Add("特殊效果：" + string.Join(",", ball.EffectIds));
        }

        float height = 12 + 20 + lines.Count * 21 + 10;
        UiTheme.DrawRoundedRect(target, new Rect2(x, y, width, height), UiTheme.CardBackground, UiTheme.CardBorder, 1, 8);
        target.DrawRect(new Rect2(x + 1, y + 1, 4, height - 2), UiTheme.TeamColor(ball.Team));
        UiTheme.DrawText(target, ball.Name, 18, UiTheme.CardFactionText, x + 14, y + 12 + 10, centered: false, shadow: false);

        float lineY = y + 12 + 28;
        foreach (string line in lines)
        {
            UiTheme.DrawText(target, line, 15, UiTheme.CardBlockText, x + 14, lineY + 8, centered: false);
            lineY += 21;
        }

        return y + height;
    }

    private static float DrawTeamCard(CanvasItem target, float x, float y, float width, string team, List<BallState> balls)
    {
        float height = 12 + 24 + balls.Count * 24 + 8;
        UiTheme.DrawRoundedRect(target, new Rect2(x, y, width, height), UiTheme.CardBackground, UiTheme.CardBorder, 1, 8);
        target.DrawRect(new Rect2(x + 1, y + 1, 4, height - 2), UiTheme.TeamColor(team));

        string teamText = team.Length == 0 ? "阵营：无" : "阵营：" + team;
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
