using System;
using System.Collections.Generic;
using BallGame.Core;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 战斗场景画布（对应 Python 原版战斗区绘制）：白底、黑墙、贴图方块、队伍边框、血条、护盾条、状态图标、
/// 绳子、地面火焰区、充能球、电球。只负责“画”，不处理输入。
/// </summary>
public partial class BattleView : Node2D
{
    private const float WallThickness = 16f;

    /// <summary>要显示的战斗世界；为 null 时只画空战场。</summary>
    public BattleWorld? World { get; private set; }

    /// <summary>方块 id → 贴图相对路径（由 GameSession 注入，例如 block_1 → units/block_1.png）。</summary>
    public Func<string, string?>? TextureProvider { get; set; }

    public void Refresh()
    {
        QueueRedraw();
    }

    public void SetWorld(BattleWorld? world)
    {
        World = world;
        QueueRedraw();
    }

    /// <summary>兼容旧接口（P3 首版使用），现在贴图路径由 TextureProvider 提供。</summary>
    public void SetTextureResolver(Func<string, string> resolver)
    {
        TextureProvider = id => resolver(id);
        QueueRedraw();
    }

    public override void _Draw()
    {
        // ① 白色战场地面
        DrawRect(new Rect2(0, 0, 800, 600), UiTheme.BattleBackground);

        BattleWorld? world = World;
        if (world is null)
        {
            DrawWalls();
            return;
        }

        // ② 地面火焰区（在方块下面）
        foreach (FireZoneState zone in world.FireZones)
        {
            Texture2D? texture = UiTheme.LoadTexture("effects/fire_zone.png");
            var rect = new Rect2(
                (float)(zone.CenterX - zone.Radius),
                (float)(zone.CenterY - zone.Radius),
                (float)(zone.Radius * 2),
                (float)(zone.Radius * 2));
            if (texture is not null)
            {
                DrawTextureRect(texture, rect, false);
            }
            else
            {
                DrawCircle(new Vector2((float)zone.CenterX, (float)zone.CenterY), (float)zone.Radius, new Color(1f, 0.45f, 0.1f, 0.45f));
            }
        }

        // ③ 绳子（方块下面、火焰区上面）
        foreach (RopeState rope in world.Ropes)
        {
            string ropeId = rope.Id ?? "";
            Color color = ropeId switch
            {
                "wire" => Color.Color8(212, 175, 55),
                "default_rope_1" => Color.Color8(120, 45, 35),
                _ => Color.Color8(170, 95, 45),
            };
            var from = new Vector2((float)rope.BallA.CenterX, (float)rope.BallA.CenterY);
            var to = new Vector2((float)rope.BallB.CenterX, (float)rope.BallB.CenterY);
            DrawLine(from, to, color, 3.0f, true);
        }

        // ④ 充能球 / 电球（方块下面）
        foreach (ChargeBallState ball in world.ChargeBalls)
        {
            Color color = ball.To.IsPositive ? Color.Color8(255, 215, 60) : Color.Color8(80, 210, 255);
            DrawCircle(new Vector2((float)ball.X, (float)ball.Y), 6f, color);
        }

        foreach (ElectricBallState ball in world.ElectricBalls)
        {
            DrawCircle(new Vector2((float)ball.X, (float)ball.Y), (float)ball.Radius, Color.Color8(120, 180, 255));
            DrawCircle(new Vector2((float)ball.X, (float)ball.Y), (float)ball.Radius * 0.5f, Colors.White);
        }

        // ⑤ 方块
        foreach (BallState ball in world.Balls)
        {
            DrawBall(ball);
        }

        // ⑥ 墙壁（画在方块上面，和 Python 原版一致：墙压住越界部分）
        DrawWalls();
    }

    private void DrawWalls()
    {
        Color wall = UiTheme.BattleWall;
        DrawRect(new Rect2(0, 0, 800, WallThickness), wall);
        DrawRect(new Rect2(0, 600 - WallThickness, 800, WallThickness), wall);
        DrawRect(new Rect2(0, 0, WallThickness, 600), wall);
        DrawRect(new Rect2(800 - WallThickness, 0, WallThickness, 600), wall);
    }

    private void DrawBall(BallState ball)
    {
        var rect = new Rect2((float)ball.X, (float)ball.Y, (float)ball.HitboxWidth, (float)ball.HitboxHeight);

        // 贴图（没有贴图时用深色方块兜底）
        string? texturePath = TextureProvider?.Invoke(ball.Id);
        Texture2D? texture = texturePath is not null ? UiTheme.LoadTexture(texturePath) : null;
        if (texture is not null)
        {
            DrawTextureRect(texture, rect, false);
        }
        else
        {
            DrawRect(rect, Color.Color8(48, 48, 54));
        }

        // 冰冻/冰减速的淡蓝色覆盖层
        if (ball.Frozen)
        {
            DrawRect(rect, new Color(0.45f, 0.7f, 1f, 0.45f));
        }
        else if (ball.IceSlowed)
        {
            DrawRect(rect, new Color(0.6f, 0.8f, 1f, 0.22f));
        }

        // 队伍色边框（粗细 4，不透明度 170）
        Color teamColor = UiTheme.TeamColor(ball.Team);
        teamColor.A = 170f / 255f;
        DrawRect(rect, teamColor, false, 4.0f);

        // 血条（方块正上方：空隙 6，高 16，绿色填充+黑边+黑字）
        float barWidth = (float)ball.HitboxWidth;
        float barX = (float)ball.X;
        float barY = (float)ball.Y - 6f - 16f;
        float ratio = ball.MaxHp <= 0 ? 0f : (float)Math.Clamp(ball.Hp / ball.MaxHp, 0.0, 1.0);
        DrawRect(new Rect2(barX, barY, barWidth, 16f), Colors.Black);
        DrawRect(new Rect2(barX + 1.5f, barY + 1.5f, Math.Max(0f, barWidth - 3f) * ratio, 13f), UiTheme.HpBarFill);
        UiTheme.DrawText(this, ((int)Math.Round(ball.Hp)).ToString(), 13, UiTheme.HpText, barX + barWidth * 0.5f, barY + 8f, centered: true);

        // 护盾条（血条上方：空隙 2，高 6，蓝色）
        if (ball.Shield > 0)
        {
            float shieldRatio = ball.MaxHp <= 0 ? 0f : (float)Math.Clamp(ball.Shield / ball.MaxHp, 0.0, 1.0);
            float shieldY = barY - 2f - 6f;
            DrawRect(new Rect2(barX, shieldY, barWidth, 6f), Colors.Black);
            DrawRect(new Rect2(barX + 1f, shieldY + 1f, Math.Max(0f, barWidth - 2f) * shieldRatio, 4f), UiTheme.ShieldBarFill);
        }

        // 状态小图标（画在方块底部内侧一排）
        var statuses = new List<string>();
        if (ball.Frozen)
        {
            statuses.Add("frozen");
        }

        if (ball.IceSlowed)
        {
            statuses.Add("ice_slow");
        }

        if (ball.Statuses.ContainsKey("burn"))
        {
            statuses.Add("burn");
        }

        if (ball.Statuses.ContainsKey("charge_boost"))
        {
            statuses.Add("charge_boost");
        }

        float iconSize = 16f;
        float iconX = (float)ball.X + 3f;
        float iconY = (float)ball.Y + (float)ball.HitboxHeight - iconSize - 3f;
        for (int i = 0; i < statuses.Count; i++)
        {
            UiTheme.DrawStatusIcon(this, statuses[i], new Rect2(iconX + i * (iconSize + 2f), iconY, iconSize, iconSize));
        }
    }
}
