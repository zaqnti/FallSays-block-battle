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

    private static readonly Color IceTintColor = new(150f / 255f, 210f / 255f, 1f, 1f);
    private const float IceSlowTintRatio = 0.35f;
    private const float FrozenTintRatio = 0.7f;
    private static readonly Color FrozenTimeColor = Colors.White;
    private static readonly Color FreezeHitColor = Color.Color8(255, 220, 120);
    private static readonly Color ChargeNumColor = Color.Color8(55, 130, 255);
    private static readonly Color BurnNumColor = Color.Color8(255, 235, 150);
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

    /// <summary>冰冻 / 冰减速 / 烈焰升级的贴图变体缓存（原版是开局前做一次染色贴图，这里首次用时生成后缓存）。</summary>
    private readonly Dictionary<(string BlockId, string Variant), Texture2D?> _variantTextures = new();

    /// <summary>逐像素处理用的基础贴图副本缓存（同一方块只取一次）。</summary>
    private readonly Dictionary<string, Image?> _variantImageCache = new();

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

        // 贴图（没有贴图时用深色方块兜底）：状态 / 烈焰升级优先换“染色/变体”贴图，
        // 和原版一样是整张贴图换掉，而不是在上面盖一层半透明色。
        Texture2D? texture = GetBallTexture(ball);
        if (texture is not null)
        {
            DrawTextureRect(texture, rect, false);
        }
        else
        {
            DrawRect(rect, Color.Color8(48, 48, 54));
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

    /// <summary>按方块当前状态选择要画的贴图：烈焰升级 &gt; 冰冻 &gt; 冰减速 &gt; 普通。</summary>
    private Texture2D? GetBallTexture(BallState ball)
    {
        if (ball.HasSkill("flame_upgrade") && ball.FlameUpgradeLevel > 0 && World is not null)
        {
            int index = Math.Min(ball.FlameUpgradeLevel - 1, World.Rules.FlameUpgradeLevels.Count - 1);
            if (index >= 0)
            {
                FlameUpgradeLevel level = World.Rules.FlameUpgradeLevels[index];
                Texture2D? flame = GetFlameTexture(ball.Id, index, level.GlowRadius, level.GlowStrength);
                if (flame is not null)
                {
                    return flame;
                }
            }
        }

        if (ball.Frozen)
        {
            return GetTintedTexture(ball.Id, "frozen", FrozenTintRatio);
        }

        if (ball.IceSlowed)
        {
            return GetTintedTexture(ball.Id, "chilled", IceSlowTintRatio);
        }

        return GetBaseTexture(ball.Id);
    }

    private Texture2D? GetBaseTexture(string blockId)
    {
        var key = (blockId, "base");
        if (_variantTextures.TryGetValue(key, out Texture2D? cached))
        {
            return cached;
        }

        string? path = TextureProvider?.Invoke(blockId);
        Texture2D? texture = path is not null ? UiTheme.LoadTexture(path) : null;
        _variantTextures[key] = texture;
        return texture;
    }

    /// <summary>把基础贴图整体往冰蓝色混（对应原版 make_ice_tint：原色×(1-ratio)+冰蓝×ratio，透明度不变）。</summary>
    private Texture2D? GetTintedTexture(string blockId, string variant, float ratio)
    {
        var key = (blockId, variant);
        if (_variantTextures.TryGetValue(key, out Texture2D? cached))
        {
            return cached;
        }

        Image? image = GetEditableImage(blockId);
        if (image is null)
        {
            _variantTextures[key] = null;
            return null;
        }

        float keep = 1f - ratio;
        for (int y = 0; y < image.GetHeight(); y++)
        {
            for (int x = 0; x < image.GetWidth(); x++)
            {
                Color color = image.GetPixel(x, y);
                if (color.A <= 0.001f)
                {
                    continue;
                }

                color.R = color.R * keep + IceTintColor.R * ratio;
                color.G = color.G * keep + IceTintColor.G * ratio;
                color.B = color.B * keep + IceTintColor.B * ratio;
                image.SetPixel(x, y, color);
            }
        }

        var texture = ImageTexture.CreateFromImage(image);
        _variantTextures[key] = texture;
        return texture;
    }

    /// <summary>生成“烈焰升级后变亮”的贴图变体（对应原版 make_flame_glow_texture：中心高亮色向外扩散一圈）。</summary>
    private Texture2D? GetFlameTexture(string blockId, int levelIndex, double glowRadius, double glowStrength)
    {
        string variant = "flame" + levelIndex;
        var key = (blockId, variant);
        if (_variantTextures.TryGetValue(key, out Texture2D? cached))
        {
            return cached;
        }

        Image? image = GetEditableImage(blockId);
        if (image is null || glowRadius <= 0.0 || glowStrength <= 0.0)
        {
            _variantTextures[key] = image is null ? null : GetBaseTexture(blockId);
            return _variantTextures[key];
        }

        int width = image.GetWidth();
        int height = image.GetHeight();
        float sampleLeft = Math.Max(0, width * 0.4f);
        float sampleRight = Math.Min(width, width * 0.6f + 1f);
        float sampleTop = Math.Max(0, height * 0.4f);
        float sampleBottom = Math.Min(height, height * 0.6f + 1f);
        float rSum = 0f;
        float gSum = 0f;
        float bSum = 0f;
        int count = 0;
        for (int y = (int)sampleTop; y < (int)sampleBottom; y++)
        {
            for (int x = (int)sampleLeft; x < (int)sampleRight; x++)
            {
                Color color = image.GetPixel(x, y);
                rSum += color.R;
                gSum += color.G;
                bSum += color.B;
                count++;
            }
        }

        Color highlight = count > 0
            ? new Color(rSum / count, gSum / count, bSum / count)
            : Colors.White;
        float centerX = (width - 1) * 0.5f;
        float centerY = (height - 1) * 0.5f;
        float maxDistance = Mathf.Sqrt(width * 0.5f * width * 0.5f + height * 0.5f * height * 0.5f);
        float radius = (float)glowRadius;
        float strength = (float)glowStrength;
        float falloffWidth = Math.Max(0.0001f, radius * 0.25f);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Color color = image.GetPixel(x, y);
                if (color.A <= 0.001f)
                {
                    continue;
                }

                float dx = x - centerX;
                float dy = y - centerY;
                float distance = Mathf.Sqrt(dx * dx + dy * dy) / maxDistance;
                if (distance > radius)
                {
                    continue;
                }

                float edge = distance > radius - falloffWidth ? (radius - distance) / falloffWidth : 1f;
                float blend = Mathf.Clamp(strength * edge, 0f, 1f);
                color.R += (highlight.R - color.R) * blend;
                color.G += (highlight.G - color.G) * blend;
                color.B += (highlight.B - color.B) * blend;
                image.SetPixel(x, y, color);
            }
        }

        var texture = ImageTexture.CreateFromImage(image);
        _variantTextures[key] = texture;
        return texture;
    }

    /// <summary>取一张可逐像素读写的基础贴图副本（带缓存，供染色 / 烈焰变体使用）。</summary>
    private Image? GetEditableImage(string blockId)
    {
        if (_variantImageCache.TryGetValue(blockId, out Image? cached))
        {
            return cached;
        }

        string? path = TextureProvider?.Invoke(blockId);
        Texture2D? texture = path is not null ? UiTheme.LoadTexture(path) : null;
        Image? image = texture?.GetImage();
        if (image is not null)
        {
            image = (Image)image.Duplicate();
            if (image.IsCompressed())
            {
                image.Decompress();
            }

            image.Convert(Image.Format.Rgba8);
        }

        _variantImageCache[blockId] = image;
        return image;
    }

    private void DrawBallBars(BallState ball)
    {
        float barWidth = (float)ball.HitboxWidth;
        float barX = (float)ball.X;
        float barY = (float)ball.Y - 6f - 16f;

        // 方块太靠上、头顶没地方放血条时，血条改画到方块下方（原版规则：bar_y < 0 才翻下去；
        // 血条画在墙壁之上，所以压到上墙是允许的）。
        bool flipped = barY < 0f;
        if (flipped)
        {
            barY = (float)ball.Y + (float)ball.HitboxHeight + 6f;
        }

        float ratio = ball.MaxHp <= 0 ? 0f : (float)Math.Clamp(ball.Hp / ball.MaxHp, 0.0, 1.0);
        DrawRect(new Rect2(barX, barY, barWidth, 16f), Colors.Black);
        DrawRect(new Rect2(barX + 1.5f, barY + 1.5f, Math.Max(0f, barWidth - 3f) * ratio, 13f), UiTheme.HpBarFill);
        UiTheme.DrawText(this, ((int)Math.Round(ball.Hp)).ToString(), 13, UiTheme.HpText, barX + barWidth * 0.5f, barY + 8f, centered: true);

        // 护盾条画在血条外侧：血条在上方就画在血条上方；血条翻到下方就画在血条下面。
        if (ball.Shield > 0)
        {
            float shieldRatio = ball.MaxHp <= 0 ? 0f : (float)Math.Clamp(ball.Shield / ball.MaxHp, 0.0, 1.0);
            float shieldY = flipped ? barY + 16f + 2f : barY - 2f - 6f;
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

        // 烧伤图标左下角画“等级”、右下角画“层数”（原版 BURN_NUM_* 颜色）。
        int burnIndex = statuses.IndexOf("burn");
        if (burnIndex >= 0 && ball.Statuses.TryGetValue("burn", out StatusInstance? burn))
        {
            float burnX = iconX + burnIndex * (iconSize + 2f);
            string levelText = ((int)Math.Round(burn.GetParam("level"))).ToString();
            string stacksText = ((int)Math.Round(burn.GetParam("stacks"))).ToString();
            UiTheme.DrawTextBold(this, levelText, 9, BurnNumColor, burnX + 1f, iconY + iconSize - 7f);
            float stacksWidth = UiTheme.FontBold.GetStringSize(stacksText, HorizontalAlignment.Left, -1, 9).X;
            UiTheme.DrawTextBold(this, stacksText, 9, BurnNumColor, burnX + iconSize - stacksWidth - 1f, iconY + iconSize - 7f);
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
