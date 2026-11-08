using System;
using System.Collections.Generic;
using BallGame.Core;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 战斗场景画布（对应 Python 原版战斗区绘制）：白底、黑墙、贴图方块、队伍边框、血条、护盾条、状态图标与数字、
/// 绳子贴图、地面火焰区、充能球三层光晕、电球三层光晕、选中描边。只负责“画”，不处理输入。
/// 绘制层级按原版约定：地面召唤物 → 方块 → 墙壁 → 血条 / 状态栏；战斗内容裁切在 800×600 内。
/// </summary>
public partial class BattleView : Node2D
{
    private const float WallThickness = 16f;
    private const float FieldWidth = 800f;
    private const float FieldHeight = 600f;

    private static readonly Color FrozenTint = new(0.45f, 0.7f, 1f, 0.45f);
    private static readonly Color IceSlowTint = new(0.6f, 0.8f, 1f, 0.22f);
    private static readonly Color FrozenTimeColor = Colors.White;
    private static readonly Color FreezeHitColor = Color.Color8(255, 220, 120);
    private static readonly Color ChargeNumColor = Color.Color8(55, 130, 255);
    private static readonly Color SelectedOutlineColor = Color.Color8(255, 215, 70);
    private static readonly Color RopeWire = Color.Color8(212, 175, 55);
    private static readonly Color RopeDark = Color.Color8(120, 45, 35);
    private static readonly Color RopeDefault = Color.Color8(170, 95, 45);

    /// <summary>要显示的战斗世界；为 null 时只画空战场。</summary>
    public BattleWorld? World { get; private set; }

    /// <summary>右侧详情当前查看的方块；用于在战场上画一圈黄色描边（原版 SIDEBAR_SELECTED_OUTLINE_*）。</summary>
    public BallState? Selected { get; set; }

    /// <summary>方块 id → 贴图相对路径（由 GameSession 注入，例如 block_1 → units/block_1.png）。</summary>
    public Func<string, string?>? TextureProvider { get; set; }

    public void Refresh()
    {
        QueueRedraw();
    }

    public void SetWorld(BattleWorld? world)
    {
        World = world;
        Selected = null;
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
        DrawRect(new Rect2(0, 0, FieldWidth, FieldHeight), UiTheme.BattleBackground);

        BattleWorld? world = World;
        if (world is null)
        {
            DrawWalls();
            return;
        }

        // ② 地面火焰区（在方块下面；裁切在战场内，避免漏到下方面板）
        DrawFireZones(world);

        // ③ 绳子（方块下面、火焰区上面；原版使用绳子贴图拉伸旋转）
        DrawRopes(world);

        // ④ 充能球 / 电球（方块下面，三层光晕）
        DrawChargeBalls(world);
        DrawElectricBalls(world);

        // ⑤ 方块本体（贴图、冰冻覆盖、队伍边框）
        foreach (BallState ball in world.Balls)
        {
            DrawBallBody(ball);
        }

        // ⑥ 墙壁（画在方块上面，和 Python 原版一致：墙压住越界部分）
        DrawWalls();

        // ⑦ 血条 / 护盾条 / 状态图标（原版画在墙壁之上，可以穿过下墙显示）
        foreach (BallState ball in world.Balls)
        {
            DrawBallBars(ball);
            DrawStatusIcons(ball);
        }

        // ⑧ 状态数字（冰冻剩余秒、被撞次数、充能次数）与选中描边
        foreach (BallState ball in world.Balls)
        {
            DrawStatusNumbers(ball);
        }

        if (Selected is not null && Selected.IsAlive)
        {
            DrawSelectionOutline(Selected);
        }
    }

    // ---------- 地面 / 绳子 / 召唤物 ----------

    private void DrawFireZones(BattleWorld world)
    {
        Texture2D? texture = UiTheme.LoadTexture("effects/fire_zone.png");
        foreach (FireZoneState zone in world.FireZones)
        {
            float radius = (float)zone.Radius;
            float cx = (float)zone.CenterX;
            float cy = (float)zone.CenterY;
            var dest = new Rect2(cx - radius, cy - radius, radius * 2f, radius * 2f);
            if (texture is not null)
            {
                DrawTextureClipped(texture, dest);
            }
            else
            {
                // 没有贴图时画橙色半透明圆；把半径收进战场内，避免画到面板上。
                float safeRadius = Math.Max(0f, Math.Min(radius, Math.Min(Math.Min(cx, FieldWidth - cx), Math.Min(cy, FieldHeight - cy))));
                if (safeRadius > 0.5f)
                {
                    DrawCircle(new Vector2(cx, cy), safeRadius, new Color(1f, 0.45f, 0.1f, 0.45f));
                }
            }
        }
    }

    /// <summary>把贴图按目标矩形画出，但只画落在 800×600 战场内的部分（对应原版战斗内容裁切）。</summary>
    private void DrawTextureClipped(Texture2D texture, Rect2 dest)
    {
        if (dest.Size.X <= 0.5f || dest.Size.Y <= 0.5f)
        {
            return;
        }

        Rect2 clipped = dest.Intersection(new Rect2(0, 0, FieldWidth, FieldHeight));
        if (clipped.Size.X <= 0.5f || clipped.Size.Y <= 0.5f)
        {
            return;
        }

        float texWidth = texture.GetWidth();
        float texHeight = texture.GetHeight();
        var src = new Rect2(
            (clipped.Position.X - dest.Position.X) / dest.Size.X * texWidth,
            (clipped.Position.Y - dest.Position.Y) / dest.Size.Y * texHeight,
            clipped.Size.X / dest.Size.X * texWidth,
            clipped.Size.Y / dest.Size.Y * texHeight);
        DrawTextureRectRegion(texture, clipped, src);
    }

    private void DrawRopes(BattleWorld world)
    {
        foreach (RopeState rope in world.Ropes)
        {
            var from = new Vector2((float)rope.BallA.CenterX, (float)rope.BallA.CenterY);
            var to = new Vector2((float)rope.BallB.CenterX, (float)rope.BallB.CenterY);
            Vector2 middle = (from + to) * 0.5f;
            float length = from.DistanceTo(to);
            if (length <= 0.5f)
            {
                continue;
            }

            string ropeId = rope.Id ?? "";
            Texture2D? texture = ropeId.Length > 0 ? UiTheme.LoadTexture("ropes/" + ropeId + ".png") : null;
            if (texture is null)
            {
                Color color = ropeId switch
                {
                    "wire" => RopeWire,
                    "default_rope_1" => RopeDark,
                    _ => RopeDefault,
                };
                DrawLine(from, to, color, 3.0f, true);
                continue;
            }

            float texWidth = texture.GetWidth();
            float texHeight = texture.GetHeight();
            if (texWidth <= 0.5f || texHeight <= 0.5f)
            {
                continue;
            }

            // 原版做法：把绳子贴图沿两端中心连线拉伸并旋转。
            float angle = Mathf.Atan2(to.Y - from.Y, to.X - from.X);
            DrawSetTransform(middle, angle, new Vector2(length / texWidth, 1f));
            DrawTexture(texture, new Vector2(-texWidth * 0.5f, -texHeight * 0.5f));
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }

    private void DrawChargeBalls(BattleWorld world)
    {
        foreach (ChargeBallState ball in world.ChargeBalls)
        {
            bool positive = ball.To.IsPositive;
            Color glow = positive ? Color.Color8(255, 248, 190) : Color.Color8(185, 225, 255);
            Color body = positive ? Color.Color8(255, 225, 60) : Color.Color8(70, 150, 255);
            Color core = positive ? Colors.White : Color.Color8(230, 245, 255);
            var center = new Vector2((float)ball.X, (float)ball.Y);

            // 三层光晕：外层低透明度，中层主体，内层高光核心。
            glow.A = 0.35f;
            DrawCircle(center, 6f * 2.2f, glow);
            DrawCircle(center, 6f, body);
            DrawCircle(center, 6f * 0.45f, core);
        }
    }

    private void DrawElectricBalls(BattleWorld world)
    {
        foreach (ElectricBallState ball in world.ElectricBalls)
        {
            var center = new Vector2((float)ball.X, (float)ball.Y);
            float radius = (float)ball.Radius;
            Color glow = Color.Color8(140, 190, 255);
            glow.A = 0.30f;
            DrawCircle(center, radius * 2.2f, glow);
            DrawCircle(center, radius, Color.Color8(45, 105, 255));
            DrawCircle(center, radius * 0.5f, Color.Color8(240, 252, 255));
        }
    }

    // ---------- 方块 / 墙壁 ----------

    private void DrawWalls()
    {
        Color wall = UiTheme.BattleWall;
        DrawRect(new Rect2(0, 0, FieldWidth, WallThickness), wall);
        DrawRect(new Rect2(0, FieldHeight - WallThickness, FieldWidth, WallThickness), wall);
        DrawRect(new Rect2(0, 0, WallThickness, FieldHeight), wall);
        DrawRect(new Rect2(FieldWidth - WallThickness, 0, WallThickness, FieldHeight), wall);
    }

    private void DrawBallBody(BallState ball)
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
            DrawRect(rect, FrozenTint);
        }
        else if (ball.IceSlowed)
        {
            DrawRect(rect, IceSlowTint);
        }

        // 队伍色边框：只有 A/B/C/D 四个正常队伍画；隐藏电极阵营不画（原版规则）。
        if (ball.Team is "A" or "B" or "C" or "D")
        {
            Color teamColor = UiTheme.TeamColor(ball.Team);
            teamColor.A = 170f / 255f;
            if (ball.IsCircle)
            {
                DrawArc(new Vector2((float)ball.CenterX, (float)ball.CenterY), (float)ball.HitboxWidth * 0.5f, 0f, Mathf.Tau, 48, teamColor, 4.0f, true);
            }
            else
            {
                DrawRect(rect, teamColor, false, 4.0f);
            }
        }
    }

    private void DrawBallBars(BallState ball)
    {
        float barWidth = (float)ball.HitboxWidth;
        float barX = (float)ball.X;
        float barY = (float)ball.Y - 6f - 16f;

        // 方块贴着上墙时，血条改画到方块下方（原版规则：血条不能藏进墙里）
        if (barY < WallThickness)
        {
            barY = (float)ball.Y + (float)ball.HitboxHeight + 6f;
        }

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
    }

    private void DrawStatusIcons(BallState ball)
    {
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

        const float iconSize = 16f;
        float iconX = (float)ball.X + 3f;
        float iconY = (float)ball.Y + (float)ball.HitboxHeight - iconSize - 3f;
        for (int i = 0; i < statuses.Count; i++)
        {
            UiTheme.DrawStatusIcon(this, statuses[i], new Rect2(iconX + i * (iconSize + 2f), iconY, iconSize, iconSize));
        }
    }

    // ---------- 状态数字 / 选中描边 ----------

    private void DrawStatusNumbers(BallState ball)
    {
        if (ball.Statuses.TryGetValue("frozen", out StatusInstance? frozen))
        {
            // 左上角：冰冻剩余秒（两位小数，白色粗体）
            UiTheme.DrawTextBold(this, frozen.TimeLeft.ToString("0.00"), 12, FrozenTimeColor, (float)ball.X + 1f, (float)ball.Y - 2f);

            // 右上角：冻结期间被撞次数（黄色粗体）
            string hits = ((int)Math.Round(frozen.GetParam("freeze_hit_count"))).ToString();
            float textWidth = UiTheme.FontBold.GetStringSize(hits, HorizontalAlignment.Left, -1, 12).X;
            UiTheme.DrawTextBold(this, hits, 12, FreezeHitColor, (float)(ball.X + ball.HitboxWidth) - textWidth - 1f, (float)ball.Y - 2f);
        }

        // 方块中心：充能次数（只有 >0 才显示），字号随方块宽度自适应并自动缩小以放下
        if (ball.ChargeCount > 0)
        {
            string text = ball.ChargeCount.ToString();
            float maxWidth = (float)ball.HitboxWidth * 0.85f;
            int fontSize = (int)Math.Clamp(ball.HitboxWidth * 0.75, 8.0, 64.0);
            while (fontSize > 8)
            {
                float width = UiTheme.FontBold.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X;
                if (width <= maxWidth)
                {
                    break;
                }

                fontSize--;
            }

            UiTheme.DrawTextBold(
                this,
                text,
                fontSize,
                ChargeNumColor,
                (float)ball.CenterX,
                (float)ball.CenterY - fontSize * 0.5f,
                centered: true);
        }
    }

    private void DrawSelectionOutline(BallState ball)
    {
        if (ball.IsCircle)
        {
            DrawArc(
                new Vector2((float)ball.CenterX, (float)ball.CenterY),
                (float)ball.HitboxWidth * 0.5f,
                0f,
                Mathf.Tau,
                64,
                SelectedOutlineColor,
                3.0f,
                true);
        }
        else
        {
            DrawRect(new Rect2((float)ball.X, (float)ball.Y, (float)ball.HitboxWidth, (float)ball.HitboxHeight), SelectedOutlineColor, false, 3.0f);
        }
    }
}
