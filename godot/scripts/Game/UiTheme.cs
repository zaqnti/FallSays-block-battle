using System;
using System.Collections.Generic;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 界面主题：把 Python 原版 config.py 里的颜色、字号、按钮样式搬过来。
///
/// 设计目标：Godot 版的观感（配色、按钮位置、圆角、字号）尽量和 Python 原版一致，
/// 不再使用自定义的深色主题。所有数值都能在 Python 版 config.py 里找到同名注释。
/// </summary>
public static class UiTheme
{
    // ---------- 基础配色（对应 config.py） ----------
    public static readonly Color PanelBackground = Color.Color8(200, 200, 200);
    public static readonly Color BattleBackground = Colors.White;
    public static readonly Color BattleWall = Colors.Black;

    public static readonly Color SidebarBackground = Color.Color8(242, 245, 249);
    public static readonly Color SidebarBorder = Color.Color8(150, 155, 162);
    public static readonly Color SidebarHeaderBackground = Color.Color8(224, 230, 238);
    public static readonly Color SidebarHeaderText = Color.Color8(40, 44, 50);
    public static readonly Color SidebarHeaderBorder = Color.Color8(170, 176, 184);

    public static readonly Color ToggleBackground = Color.Color8(236, 240, 245);
    public static readonly Color ToggleHover = Color.Color8(225, 232, 241);
    public static readonly Color ToggleText = Color.Color8(55, 60, 66);
    public static readonly Color ToggleBorder = Color.Color8(200, 206, 214);
    public static readonly Color ToggleTriangle = Color.Color8(80, 88, 98);

    public static readonly Color DetailHintColor = Color.Color8(135, 140, 146);
    public static readonly Color DetailHintBackground = Color.Color8(236, 240, 245);
    public static readonly Color CardBackground = Colors.White;
    public static readonly Color CardBorder = Color.Color8(205, 210, 216);
    public static readonly Color CardFactionText = Color.Color8(55, 60, 66);
    public static readonly Color CardBlockText = Color.Color8(70, 76, 84);
    public static readonly Color EmptyText = Color.Color8(150, 155, 162);

    public static readonly Color StartTextColor = Color.Color8(120, 120, 120);
    public static readonly Color StartTextHoverColor = Color.Color8(40, 40, 40);
    public static readonly Color VictoryTextColor = Color.Color8(220, 50, 50);
    public static readonly Color DrawTextColor = Color.Color8(120, 120, 120);

    public static readonly Color HpBarFill = Color.Color8(0, 200, 0);
    public static readonly Color HpBarBorder = Colors.Black;
    public static readonly Color HpText = Colors.Black;
    public static readonly Color ShieldBarFill = Color.Color8(60, 150, 255);
    public static readonly Color ShieldBarBorder = Colors.Black;

    public static readonly Color DamageTextColor = Color.Color8(230, 40, 40);
    public static readonly Color HealTextColor = Color.Color8(40, 200, 70);

    public static readonly Color TimerText = Color.Color8(40, 60, 40);
    public static readonly Color TimerBackground = Color.Color8(235, 235, 235);

    public static readonly Color CoinTextColor = Color.Color8(255, 228, 150);
    public static readonly Color CoinTextDarkColor = Color.Color8(95, 65, 20);
    public static readonly Color BetLineColor = Color.Color8(220, 45, 45);
    public static readonly Color AccumulatedNeutral = Color.Color8(70, 70, 70);
    public static readonly Color AccumulatedPositive = Color.Color8(30, 140, 60);
    public static readonly Color AccumulatedNegative = Color.Color8(200, 50, 50);
    public static readonly Color SettlementProtect = Color.Color8(200, 40, 40);

    // 主界面渐变色（上→下）
    public static readonly Color MenuGradientTop = Color.Color8(34, 46, 68);
    public static readonly Color MenuGradientBottom = Color.Color8(92, 118, 156);

    /// <summary>队伍颜色（和 config.py 的 TEAM_COLORS 一致）。</summary>
    public static Color TeamColor(string? team)
    {
        return team switch
        {
            "A" => Color.Color8(230, 60, 60),
            "B" => Color.Color8(60, 60, 230),
            "C" => Color.Color8(60, 200, 60),
            "D" => Color.Color8(230, 200, 40),
            _ => Color.Color8(150, 155, 162),
        };
    }

    /// <summary>队伍显示名：正常队 →「A队」；隐藏电极阵营 → 电极原名。</summary>
    public static string TeamDisplayName(GameSession session, string? team)
    {
        if (string.IsNullOrEmpty(team))
        {
            return "无阵营";
        }

        if (team.StartsWith("电极", StringComparison.Ordinal) || team.Contains("电极阵营", StringComparison.Ordinal))
        {
            // 隐藏阵营 id 形如「电极A#3」，显示时取 # 前面的部分。
            int index = team.IndexOf('#');
            return index > 0 ? team[..index] : team;
        }

        return team + "队";
    }

    // ---------- 字体 ----------
    private static SystemFont? _font;

    /// <summary>中文字体（微软雅黑优先，找不到再退回黑体）。</summary>
    public static SystemFont Font => _font ??= new SystemFont
    {
        FontNames = new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "SimSun" },
    };

    private static SystemFont? _boldFont;

    /// <summary>加粗中文字体（原版图鉴 id、提示文字用的是加粗体）。</summary>
    public static SystemFont FontBold => _boldFont ??= new SystemFont
    {
        FontNames = new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "SimSun" },
        FontWeight = 700,
    };

    /// <summary>阴影偏移口径（对应原版 ptext 的 SHADOW_UNIT = 1/18）：阴影像素 = 比例 × 字号 ÷ 18。</summary>
    private const float ShadowUnit = 1f / 18f;

    // ---------- 贴图缓存 ----------
    private static readonly Dictionary<string, Texture2D?> Textures = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, GradientTexture2D> Gradients = new(StringComparer.Ordinal);

    // ---------- 原生控件主题（名单编辑器用） ----------
    private static Theme? _rosterTheme;

    /// <summary>
    /// 名单编辑器（RosterEditor）专用的 Godot Theme：字体、按钮/输入框样式、字体颜色集中在这里。
    /// 原先每个控件都要手写一遍 AddThemeFontOverride/AddThemeStyleboxOverride，
    /// 现在把 Theme 挂到面板根节点上，子控件自动继承。
    /// </summary>
    public static Theme RosterTheme => _rosterTheme ??= BuildRosterTheme();

    private static Theme BuildRosterTheme()
    {
        var theme = new Theme
        {
            DefaultFont = Font,
            DefaultFontSize = 14,
        };

        // 面板底色（名单编辑器整块灰色面板）
        theme.SetStylebox("panel", "Panel", GetStyleBox(PanelBackground, Color.Color8(110, 115, 120), 2, 0));

        // 普通按钮（OptionButton 继承 Button 的样式项）
        theme.SetStylebox("normal", "Button", GetStyleBox(Color.Color8(230, 233, 238), Color.Color8(150, 155, 162), 1, 4));
        theme.SetStylebox("hover", "Button", GetStyleBox(Color.Color8(240, 243, 248), Color.Color8(120, 130, 150), 1, 4));
        theme.SetStylebox("pressed", "Button", GetStyleBox(Color.Color8(210, 216, 224), Color.Color8(110, 120, 140), 1, 4));
        theme.SetColor("font_color", "Button", Color.Color8(35, 40, 50));
        theme.SetColor("font_hover_color", "Button", Color.Color8(20, 25, 35));
        theme.SetFontSize("font_size", "Button", 15);

        // 文本输入框（SpinBox 内部的输入框也走这一套）
        theme.SetStylebox("normal", "LineEdit", GetStyleBox(Colors.White, Color.Color8(150, 155, 162), 1, 3));
        theme.SetStylebox("focus", "LineEdit", GetStyleBox(Colors.White, Color.Color8(70, 120, 200), 2, 3));
        theme.SetColor("font_color", "LineEdit", Color.Color8(30, 30, 40));
        theme.SetFontSize("font_size", "LineEdit", 14);

        // 普通文字
        theme.SetColor("font_color", "Label", Color.Color8(50, 55, 65));
        theme.SetFontSize("font_size", "Label", 15);

        return theme;
    }

    public static Texture2D? LoadTexture(string relativePath)
    {
        if (Textures.TryGetValue(relativePath, out Texture2D? cached))
        {
            return cached;
        }

        Texture2D? texture = null;
        try
        {
            texture = GD.Load<Texture2D>("res://assets/textures/" + relativePath);
        }
        catch (Exception error)
        {
            GD.PushWarning("[UI] 贴图加载失败：" + relativePath + "（" + error.Message + "）");
        }

        Textures[relativePath] = texture;
        return texture;
    }

    /// <summary>生成上→下渐变背景（主界面 / 赌斗场入场共用）。</summary>
    public static GradientTexture2D GradientTexture(Color top, Color bottom, int width = 1060, int height = 900)
    {
        string key = $"{top.ToHtml()}-{bottom.ToHtml()}-{width}x{height}";
        if (Gradients.TryGetValue(key, out GradientTexture2D? cached))
        {
            return cached;
        }

        // 用引擎自带的渐变纹理生成，不再逐像素写 Image（1060×900 要写 95 万次）。
        var gradient = new Gradient();
        gradient.SetColor(0, top);
        gradient.SetColor(1, bottom);
        var texture = new GradientTexture2D
        {
            Gradient = gradient,
            Width = width,
            Height = height,
            FillFrom = new Vector2(0f, 0f),
            FillTo = new Vector2(0f, 1f),
        };

        Gradients[key] = texture;
        return texture;
    }

    // ---------- 文字绘制 ----------

    /// <summary>在 (x, y) 处画一段文字；centered=true 时以 (x, y) 为中心。</summary>
    public static void DrawText(
        CanvasItem target,
        string text,
        int fontSize,
        Color color,
        float x,
        float y,
        bool centered = false,
        bool shadow = false)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        Vector2 size = Font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        float px = centered ? x - size.X * 0.5f : x;
        float py = y + fontSize * 0.35f;
        if (shadow)
        {
            float offset = Math.Max(1f, fontSize * 0.03f);
            target.DrawString(Font, new Vector2(px + offset, py + offset), text, HorizontalAlignment.Left, -1, fontSize, new Color(0f, 0f, 0f, 0.45f));
        }

        target.DrawString(Font, new Vector2(px, py), text, HorizontalAlignment.Left, -1, fontSize, color);
    }

    /// <summary>
    /// 用加粗字体画一段文字（原版图鉴 id、底部提示用加粗）。
    /// outlineColor 不为 null 时会先画一圈描边（原版烧伤数字、充能数字带深色描边）。
    /// </summary>
    public static void DrawTextBold(
        CanvasItem target,
        string text,
        int fontSize,
        Color color,
        float x,
        float y,
        bool centered = false,
        Color? outlineColor = null,
        int outlineSize = 0)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        Vector2 size = FontBold.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        float px = centered ? x - size.X * 0.5f : x;
        var position = new Vector2(px, y + fontSize * 0.35f);
        if (outlineColor is not null && outlineSize > 0)
        {
            target.DrawStringOutline(FontBold, position, text, HorizontalAlignment.Left, -1, fontSize, outlineSize, outlineColor.Value);
        }

        target.DrawString(FontBold, position, text, HorizontalAlignment.Left, -1, fontSize, color);
    }

    /// <summary>画一段文字并返回它占的矩形（用于按钮文字/判定区）。</summary>
    public static Rect2 MeasureText(string text, int fontSize, float x, float y, bool centered)
    {
        Vector2 size = Font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        float px = centered ? x - size.X * 0.5f : x;
        return new Rect2(px, y - size.Y * 0.5f, size.X, size.Y);
    }

    /// <summary>把文字画在一个矩形里（水平、垂直居中）。</summary>
    public static void DrawTextInRect(CanvasItem target, string text, int fontSize, Color color, Rect2 rect, bool shadow = false)
    {
        Vector2 size = Font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        float px = rect.Position.X + (rect.Size.X - size.X) * 0.5f;
        // 用字体的 ascent/descent 精确算基线：文字实际墨迹高度 = ascent + descent，
        // 这样字号大小不同、按钮高矮不同时都能真正落在按钮正中间（不再靠经验偏移）。
        float ascent = Font.GetAscent(fontSize);
        float descent = Font.GetDescent(fontSize);
        float py = rect.Position.Y + (rect.Size.Y - (ascent + descent)) * 0.5f + ascent;
        if (shadow)
        {
            target.DrawString(Font, new Vector2(px + 2, py + 2), text, HorizontalAlignment.Left, -1, fontSize, new Color(0f, 0f, 0f, 0.4f));
        }

        target.DrawString(Font, new Vector2(px, py), text, HorizontalAlignment.Left, -1, fontSize, color);
    }

    /// <summary>
    /// 按文字“墨迹中心”定位画一段文字（对应原版 ptext 的 center 定位口径）：文字正中心 = (centerX, centerY)。
    /// 垂直方向用字体 ascent/descent 反算基线，所以不同字号、加粗/不加粗都能真正落在中心，
    /// 不会像只加字号偏移那样往上/往下飘（原版伤害数字、充能次数、血条数字、开始/胜利文字都用这个口径）。
    /// shadow=true 时先画一层黑色阴影（原版 ptext 阴影：偏移 = 1.2 × 字号 ÷ 18，胜利文字用）。
    /// outlineColor 不为 null 时先画一圈描边（充能次数等带深色描边的数字用）。
    /// </summary>
    public static void DrawTextCentered(
        CanvasItem target,
        string text,
        int fontSize,
        Color color,
        float centerX,
        float centerY,
        bool bold = false,
        bool shadow = false,
        Color? outlineColor = null,
        int outlineSize = 0)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        Font font = bold ? FontBold : Font;
        Vector2 size = font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        float ascent = font.GetAscent(fontSize);
        float descent = font.GetDescent(fontSize);
        float baseline = centerY + (ascent - descent) * 0.5f;
        var position = new Vector2(centerX - size.X * 0.5f, baseline);

        if (shadow)
        {
            float offset = Math.Max(1f, fontSize * ShadowUnit * 1.2f);
            target.DrawString(font, position + new Vector2(offset, offset), text, HorizontalAlignment.Left, -1, fontSize, Colors.Black);
        }

        if (outlineColor is not null && outlineSize > 0)
        {
            target.DrawStringOutline(font, position, text, HorizontalAlignment.Left, -1, fontSize, outlineSize, outlineColor.Value);
        }

        target.DrawString(font, position, text, HorizontalAlignment.Left, -1, fontSize, color);
    }

    // ---------- 圆角矩形 ----------
    private static readonly Dictionary<string, StyleBoxFlat> StyleBoxes = new(StringComparer.Ordinal);

    public static StyleBoxFlat GetStyleBox(Color fill, Color? border, int borderWidth, int radius)
    {
        string key = $"{fill.ToHtml()}-{(border?.ToHtml() ?? "none")}-{borderWidth}-{radius}";
        if (StyleBoxes.TryGetValue(key, out StyleBoxFlat? cached))
        {
            return cached;
        }

        var style = new StyleBoxFlat { BgColor = fill };
        if (border is not null && borderWidth > 0)
        {
            style.BorderColor = border.Value;
            style.SetBorderWidthAll(borderWidth);
        }

        style.SetCornerRadiusAll(radius);
        StyleBoxes[key] = style;
        return style;
    }

    public static void DrawRoundedRect(CanvasItem target, Rect2 rect, Color fill, Color? border = null, int borderWidth = 0, int radius = 8)
    {
        target.DrawStyleBox(GetStyleBox(fill, border, borderWidth, radius), rect);
    }

    // ---------- 按钮样式 ----------

    /// <summary>
    /// 代码绘制界面的按钮外观参数（颜色/字号/边框/圆角都由 Python 原版 config.py 提供）。
    /// 已场景化的界面（主界面 / 赌斗场入场 / 自定义模式）不用这里的样式：按钮是 .tscn 里的 Button 节点，
    /// 样式内联在场景文件中，改外观请直接改场景。
    /// </summary>
    public readonly struct ButtonStyle
    {
        public ButtonStyle(
            Color normal,
            Color hover,
            Color border,
            Color text,
            int fontSize,
            int borderWidth = 1,
            int radius = 8,
            Color? disabled = null,
            Color? disabledText = null,
            Color? active = null,
            Color? activeHover = null)
        {
            Normal = normal;
            Hover = hover;
            Border = border;
            Text = text;
            FontSize = fontSize;
            BorderWidth = borderWidth;
            Radius = radius;
            Disabled = disabled ?? Color.Color8(185, 185, 185);
            DisabledText = disabledText ?? Color.Color8(100, 100, 100);
            Active = active ?? normal;
            ActiveHover = activeHover ?? hover;
        }

        public Color Normal { get; }
        public Color Hover { get; }
        public Color Border { get; }
        public Color Text { get; }
        public int FontSize { get; }
        public int BorderWidth { get; }
        public int Radius { get; }
        public Color Disabled { get; }
        public Color DisabledText { get; }
        public Color Active { get; }
        public Color ActiveHover { get; }
    }

    public static readonly ButtonStyle PauseButton = new(
        Color.Color8(170, 220, 170), Color.Color8(140, 200, 140), Color.Color8(80, 80, 80), Color.Color8(40, 40, 40), 24,
        radius: 0, active: Color.Color8(230, 190, 120), activeHover: Color.Color8(215, 170, 100));

    public static readonly ButtonStyle HomeButton = new(
        Color.Color8(120, 160, 210), Color.Color8(100, 140, 195), Color.Color8(40, 55, 80), Color.Color8(20, 28, 42), 20, radius: 0);

    public static readonly ButtonStyle ResetButton = new(
        Color.Color8(240, 170, 170), Color.Color8(225, 140, 140), Color.Color8(90, 50, 50), Color.Color8(50, 20, 20), 24, radius: 0);

    public static readonly ButtonStyle RecordButton = new(
        Color.Color8(250, 215, 150), Color.Color8(240, 195, 120), Color.Color8(90, 75, 40), Color.Color8(55, 40, 10), 22,
        radius: 0, active: Color.Color8(170, 225, 190), activeHover: Color.Color8(140, 200, 165));

    public static readonly ButtonStyle CreateRopeButton = new(
        Color.Color8(170, 230, 180), Color.Color8(130, 205, 145), Color.Color8(50, 80, 60), Color.Color8(20, 40, 25), 22, radius: 0);

    public static readonly ButtonStyle CreateBlockButton = new(
        Color.Color8(175, 200, 245), Color.Color8(140, 170, 225), Color.Color8(70, 70, 90), Color.Color8(30, 30, 45), 22, radius: 0);

    public static readonly ButtonStyle GrayButton = new(
        Color.Color8(70, 82, 100), Color.Color8(98, 114, 138), Color.Color8(150, 165, 185), Color.Color8(232, 240, 250), 22, borderWidth: 2, radius: 10);

    public static readonly ButtonStyle BetAButton = new(
        Color.Color8(235, 120, 120), Color.Color8(250, 150, 150), Color.Color8(110, 45, 45), Color.Color8(60, 20, 20), 26,
        radius: 12, disabled: Color.Color8(175, 175, 175), disabledText: Color.Color8(100, 100, 100));

    public static readonly ButtonStyle BetBButton = new(
        Color.Color8(120, 150, 235), Color.Color8(150, 180, 250), Color.Color8(40, 55, 110), Color.Color8(20, 30, 65), 26,
        radius: 12, disabled: Color.Color8(175, 175, 175), disabledText: Color.Color8(100, 100, 100));

    public static readonly ButtonStyle StartFightButton = new(
        Color.Color8(245, 200, 95), Color.Color8(255, 220, 130), Color.Color8(110, 75, 20), Color.Color8(45, 30, 5), 34,
        borderWidth: 3, radius: 16);

    public static readonly ButtonStyle ArenaBackButton = new(
        Color.Color8(200, 150, 235), Color.Color8(218, 175, 248), Color.Color8(80, 80, 80), Color.Color8(40, 40, 40), 24, radius: 0,
        disabled: Color.Color8(185, 185, 185), disabledText: Color.Color8(120, 120, 120));

    /// <summary>画一个按钮（带悬停/禁用/激活三种状态）。</summary>
    public static void DrawButton(
        CanvasItem target,
        Rect2 rect,
        string text,
        ButtonStyle style,
        bool hovered,
        bool enabled = true,
        bool active = false)
    {
        Color fill;
        Color textColor;
        Color border = style.Border;
        if (!enabled)
        {
            fill = style.Disabled;
            textColor = style.DisabledText;
        }
        else if (active)
        {
            fill = hovered ? style.ActiveHover : style.Active;
            textColor = style.Text;
        }
        else
        {
            fill = hovered ? style.Hover : style.Normal;
            textColor = style.Text;
        }

        DrawRoundedRect(target, rect, fill, border, style.BorderWidth, style.Radius);
        DrawTextInRect(target, text, style.FontSize, textColor, rect);
    }

    // ---------- 其他小工具 ----------

    /// <summary>把秒数格式化成 Python 版的「分:秒.百分秒」，如 00:03.42。</summary>
    public static string FormatTimer(double seconds)
    {
        if (seconds < 0)
        {
            seconds = 0;
        }

        int minutes = (int)(seconds / 60.0);
        double rest = seconds - minutes * 60.0;
        int whole = (int)rest;
        int hundredths = (int)((rest - whole) * 100.0);
        if (hundredths >= 100)
        {
            hundredths = 99;
        }

        return $"{minutes:00}:{whole:00}.{hundredths:00}";
    }

    /// <summary>累计金币的颜色：0 灰、正绿、负红（Python 原版规则）。</summary>
    public static Color AccumulatedColor(int amount)
    {
        if (amount > 0)
        {
            return AccumulatedPositive;
        }

        if (amount < 0)
        {
            return AccumulatedNegative;
        }

        return AccumulatedNeutral;
    }
}
