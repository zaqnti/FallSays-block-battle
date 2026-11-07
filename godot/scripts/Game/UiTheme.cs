using Godot;

namespace BallGame.Game;

/// <summary>
/// 界面统一风格（P3/P4）：颜色、中文字体、按钮 / 标签工厂。
///
/// Godot 自带的默认字体不含中文字形，直接写中文会显示成方块；
/// 所以这里统一用 SystemFont，按顺序尝试 Windows 自带的微软雅黑 / 黑体。
/// 所有界面都用代码搭建（不依赖 .tscn 场景文件），方便把布局写在一处。
/// </summary>
public static class UiTheme
{
    /// <summary>窗口背景色（主界面整窗铺底色）。</summary>
    public static readonly Color WindowBackground = new(0.07f, 0.08f, 0.11f);

    /// <summary>战斗区背景色。</summary>
    public static readonly Color BattleBackground = new(0.10f, 0.11f, 0.15f);

    /// <summary>面板 / 侧边栏背景色。</summary>
    public static readonly Color PanelBackground = new(0.13f, 0.15f, 0.20f);

    /// <summary>面板边框色。</summary>
    public static readonly Color PanelBorder = new(0.28f, 0.31f, 0.40f);

    /// <summary>主文字颜色。</summary>
    public static readonly Color TextColor = new(0.93f, 0.94f, 0.97f);

    /// <summary>次要文字颜色。</summary>
    public static readonly Color SubTextColor = new(0.63f, 0.67f, 0.75f);

    /// <summary>强调色（主按钮 / 金币）。</summary>
    public static readonly Color AccentColor = new(0.96f, 0.76f, 0.26f);

    /// <summary>危险色（失败 / 生命低）。</summary>
    public static readonly Color DangerColor = new(0.92f, 0.30f, 0.30f);

    /// <summary>A/B/C/D 四队的颜色，对应 Python 版 TEAM_COLORS。</summary>
    private static readonly Color[] TeamColors =
    {
        new(0.90f, 0.27f, 0.27f),
        new(0.28f, 0.42f, 0.92f),
        new(0.28f, 0.76f, 0.32f),
        new(0.92f, 0.76f, 0.20f),
    };

    private static SystemFont? _font;

    /// <summary>中文字体：优先微软雅黑，其次黑体；找不到时退回 Godot 默认字体。</summary>
    public static SystemFont Font => _font ??= new SystemFont
    {
        FontNames = new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei" },
    };

    /// <summary>按阵营 id 取颜色；没阵营时用浅灰（和 Python 版“散方块”一致）。</summary>
    public static Color TeamColor(string? team)
    {
        if (string.IsNullOrEmpty(team))
        {
            return new Color(0.78f, 0.78f, 0.82f);
        }

        int index = team[0] - 'A';
        return index >= 0 && index < TeamColors.Length
            ? TeamColors[index]
            : new Color(0.78f, 0.55f, 0.85f);
    }

    /// <summary>创建带中文字体与字号的标签。</summary>
    public static Label MakeLabel(string text, int fontSize, Color? color = null)
    {
        var label = new Label
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
        };
        label.AddThemeFontOverride("font", Font);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color ?? TextColor);
        return label;
    }

    /// <summary>创建带风格的按钮（accent = 金色主按钮）。</summary>
    public static Button MakeButton(string text, int fontSize = 18, bool accent = false)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(0, 44),
        };
        button.AddThemeFontOverride("font", Font);
        button.AddThemeFontSizeOverride("font_size", fontSize);
        button.AddThemeColorOverride("font_color", accent ? new Color(0.12f, 0.10f, 0.05f) : TextColor);
        button.AddThemeColorOverride("font_hover_color", accent ? new Color(0.08f, 0.07f, 0.03f) : Colors.White);
        button.AddThemeColorOverride("font_pressed_color", accent ? new Color(0.20f, 0.16f, 0.06f) : SubTextColor);

        StyleBoxFlat normal = MakeStyleBox(
            accent ? AccentColor : PanelBackground,
            accent ? AccentColor : PanelBorder);
        StyleBoxFlat hover = MakeStyleBox(
            accent ? new Color(1.0f, 0.84f, 0.40f) : new Color(0.20f, 0.23f, 0.30f),
            accent ? new Color(1.0f, 0.84f, 0.40f) : PanelBorder);
        StyleBoxFlat pressed = MakeStyleBox(
            accent ? new Color(0.85f, 0.66f, 0.18f) : new Color(0.16f, 0.18f, 0.24f),
            accent ? new Color(0.85f, 0.66f, 0.18f) : PanelBorder);
        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", pressed);
        button.AddThemeStyleboxOverride("focus", hover);
        return button;
    }

    /// <summary>创建带圆角的背景面板。</summary>
    public static PanelContainer MakePanel(Color background)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", MakeStyleBox(background, PanelBorder));
        return panel;
    }

    /// <summary>统一风格的 StyleBoxFlat（圆角 + 边框 + 内边距）。</summary>
    public static StyleBoxFlat MakeStyleBox(Color background, Color border)
    {
        var style = new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
        };
        style.SetBorderWidthAll(2);
        style.SetContentMarginAll(10);
        return style;
    }
}
