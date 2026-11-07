using System;
using System.Collections.Generic;
using BallGame.Core;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 战斗画面（P3）：用 Node2D 自绘整个战斗区（800×600）。
///
/// 画的内容与 Python 版战斗区保持一致：
///   墙壁边框 → 地面火焰区 → 绳子 → 充能球 → 方块（贴图 + 血条 + 状态点）→ 电球。
/// 每一帧由 BattleScreen 调 QueueRedraw()，只负责“把数据画出来”，不改任何战斗数据。
/// </summary>
public partial class BattleView : Node2D
{
    private readonly Dictionary<string, Texture2D?> _textures = new(StringComparer.Ordinal);

    /// <summary>要绘制的战斗世界；为空时只画背景。</summary>
    public BattleWorld? World { get; set; }

    public override void _Ready()
    {
        Position = Vector2.Zero;
    }

    /// <summary>请求重画（由 BattleScreen 在每个物理步之后调用）。</summary>
    public void Refresh()
    {
        QueueRedraw();
    }

    public override void _Draw()
    {
        // ① 战斗区底色与墙壁边框（墙壁厚度 16，与 Core 的 PlayArea 一致）。
        DrawRect(new Rect2(0, 0, (float)GameSession.BattleWidth, (float)GameSession.BattleHeight), UiTheme.BattleBackground);
        var wallColor = new Color(0.22f, 0.24f, 0.31f);
        float wall = (float)BattleWorld.WallThickness;
        float width = (float)GameSession.BattleWidth;
        float height = (float)GameSession.BattleHeight;
        DrawRect(new Rect2(0, 0, width, wall), wallColor);
        DrawRect(new Rect2(0, height - wall, width, wall), wallColor);
        DrawRect(new Rect2(0, 0, wall, height), wallColor);
        DrawRect(new Rect2(width - wall, 0, wall, height), wallColor);

        BattleWorld? world = World;
        if (world is null)
        {
            return;
        }

        // ② 地面火焰区（先画，让方块盖在上面）。
        foreach (FireZoneState zone in world.FireZones)
        {
            Texture2D? fireTexture = LoadTexture("effects/fire_zone.png");
            float diameter = (float)(zone.Radius * 2.0);
            var rect = new Rect2((float)(zone.CenterX - zone.Radius), (float)(zone.CenterY - zone.Radius), diameter, diameter);
            if (fireTexture is not null)
            {
                DrawTextureRect(fireTexture, rect, false, new Color(1f, 1f, 1f, 0.82f));
            }
            else
            {
                DrawCircle(new Vector2((float)zone.CenterX, (float)zone.CenterY), (float)zone.Radius, new Color(1f, 0.45f, 0.15f, 0.35f));
            }
        }

        // ③ 绳子：用不同颜色区分导线 / 普通绳（没有贴图字段，与 Python 版视觉近似）。
        foreach (RopeState rope in world.Ropes)
        {
            Color color = rope.Id switch
            {
                "wire" => new Color(0.96f, 0.82f, 0.30f),
                "default_rope_1" => new Color(0.48f, 0.50f, 0.58f),
                _ => new Color(0.80f, 0.80f, 0.86f),
            };
            DrawLine(
                new Vector2((float)rope.BallA.CenterX, (float)rope.BallA.CenterY),
                new Vector2((float)rope.BallB.CenterX, (float)rope.BallB.CenterY),
                color,
                2.0f);
        }

        // ④ 飞行中的充能球：金黄色的终点是正极，青色的终点是负极。
        foreach (ChargeBallState ball in world.ChargeBalls)
        {
            bool toPositive = ball.To.IsPositive;
            var color = toPositive ? new Color(1.0f, 0.85f, 0.25f) : new Color(0.35f, 0.85f, 1.0f);
            DrawCircle(new Vector2((float)ball.X, (float)ball.Y), (float)world.Rules.Pole.ChargeBallRadius, color);
        }

        // ⑤ 方块：贴图 + 血条 + 状态点。
        foreach (BallState ball in world.Balls)
        {
            if (!ball.IsAlive)
            {
                continue;
            }

            var rect = new Rect2((float)ball.X, (float)ball.Y, (float)ball.HitboxWidth, (float)ball.HitboxHeight);
            Texture2D? texture = LoadTexture(BlockTexturePath(ball.Id));
            Color modulate = Colors.White;
            if (ball.Frozen)
            {
                modulate = new Color(0.55f, 0.78f, 1.0f, 0.95f);
            }
            else if (ball.IceSlowed)
            {
                modulate = new Color(0.75f, 0.90f, 1.0f, 0.97f);
            }

            if (texture is not null)
            {
                DrawTextureRect(texture, rect, false, modulate);
            }
            else
            {
                DrawRect(rect, UiTheme.TeamColor(ball.Team));
            }

            // 阵营色描边：让玩家一眼看出是 A 队还是 B 队。
            DrawRect(rect, UiTheme.TeamColor(ball.Team), false, 2.0f);

            // 血条（画在方块上方）。
            float barWidth = Math.Max(20.0f, (float)ball.HitboxWidth);
            float barY = (float)ball.Y - 8.0f;
            var barRect = new Rect2((float)ball.X, barY, barWidth, 5.0f);
            DrawRect(barRect, new Color(0.10f, 0.10f, 0.12f));
            double ratio = ball.MaxHp > 0 ? Math.Clamp(ball.Hp / ball.MaxHp, 0.0, 1.0) : 0.0;
            var fillRect = new Rect2((float)ball.X, barY, barWidth * (float)ratio, 5.0f);
            DrawRect(fillRect, ratio > 0.35 ? new Color(0.35f, 0.85f, 0.35f) : UiTheme.DangerColor);

            // 状态点（冰冻 / 烧伤 / 减速 / 充能加成 / 护盾），与 Python 版的 buff 图标含义一致。
            float dotX = (float)ball.X;
            float dotY = (float)ball.Y + (float)ball.HitboxHeight + 6.0f;
            if (ball.Frozen)
            {
                DrawCircle(new Vector2(dotX, dotY), 3.5f, new Color(0.45f, 0.85f, 1.0f));
                dotX += 10.0f;
            }

            if (ball.Statuses.ContainsKey("burn"))
            {
                DrawCircle(new Vector2(dotX, dotY), 3.5f, new Color(1.0f, 0.45f, 0.10f));
                dotX += 10.0f;
            }

            if (ball.IceSlowed)
            {
                DrawCircle(new Vector2(dotX, dotY), 3.5f, new Color(0.65f, 0.85f, 1.0f));
                dotX += 10.0f;
            }

            if (ball.ChargeBoosted)
            {
                DrawCircle(new Vector2(dotX, dotY), 3.5f, new Color(1.0f, 0.85f, 0.20f));
                dotX += 10.0f;
            }

            if (ball.Shield > 0)
            {
                DrawCircle(new Vector2(dotX, dotY), 3.5f, new Color(0.55f, 0.95f, 0.75f));
            }
        }

        // ⑥ 电球最后画（会在方块上方飞行）。
        foreach (ElectricBallState ball in world.ElectricBalls)
        {
            var center = new Vector2((float)ball.X, (float)ball.Y);
            DrawCircle(center, (float)ball.Radius + 3.0f, new Color(1.0f, 0.90f, 0.35f, 0.30f));
            DrawCircle(center, (float)ball.Radius, new Color(1.0f, 0.92f, 0.35f));
        }
    }

    /// <summary>按方块 id 取图鉴里的贴图路径（如 units/block_1.png）。</summary>
    private string BlockTexturePath(string blockId)
    {
        // 贴图路径来自 config.json 的方块字段；这里通过图鉴数据查，
        // 不在代码里写死一份映射，改图鉴后画面自动跟着变。
        BattleWorld? world = World;
        // World 不直接持有配置数据，所以贴图路径在 GameSession 里登记过：
        // 这里用“方块 id → 贴图”由 BattleView 初始化时注入，见 SetTextureResolver。
        if (_textureResolver is not null)
        {
            return _textureResolver(blockId);
        }

        return "units/block_1.png";
    }

    private Func<string, string>? _textureResolver;

    /// <summary>注入“方块 id → 贴图相对路径”的解析函数（由 GameSession 提供）。</summary>
    public void SetTextureResolver(Func<string, string> resolver)
    {
        _textureResolver = resolver;
    }

    private Texture2D? LoadTexture(string relativePath)
    {
        if (_textures.TryGetValue(relativePath, out Texture2D? cached))
        {
            return cached;
        }

        string fullPath = "res://assets/textures/" + relativePath;
        Texture2D? texture = ResourceLoader.Exists(fullPath) ? GD.Load<Texture2D>(fullPath) : null;
        _textures[relativePath] = texture;
        return texture;
    }
}
