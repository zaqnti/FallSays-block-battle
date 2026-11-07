using System;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 游戏主界面（P4）：铺满窗口的标题 + 两个主按钮「自定义模式」「赌斗场」，
/// 右上角显示金币数量。与 Python 版主界面一致。
/// </summary>
public partial class MainMenu : Control
{
    /// <summary>点「自定义模式」：进入阵容编辑 / 对战界面。</summary>
    public event Action? CustomModePressed;

    /// <summary>点「赌斗场」：进入赌斗场入场。</summary>
    public event Action? ArenaPressed;

    /// <summary>点「退出」：关闭游戏。</summary>
    public event Action? QuitPressed;

    public void Setup(GameSession session)
    {
        Position = Vector2.Zero;
        Size = new Vector2((float)GameSession.WindowWidth, (float)GameSession.WindowHeight);
        BuildUi(session);
    }

    private void BuildUi(GameSession session)
    {
        var background = new ColorRect
        {
            Color = UiTheme.WindowBackground,
            Position = Vector2.Zero,
            Size = Size,
        };
        AddChild(background);

        // 左上角标题区（与 Python 版主界面的视觉层级一致：大标题 + 小说明）。
        var titleBox = new VBoxContainer
        {
            Position = new Vector2(90, 120),
            Size = new Vector2((float)GameSession.WindowWidth - 180, 180),
        };
        titleBox.AddThemeConstantOverride("separation", 10);
        background.AddChild(titleBox);

        Label title = UiTheme.MakeLabel("方块战斗", 76, UiTheme.AccentColor);
        title.HorizontalAlignment = HorizontalAlignment.Left;
        titleBox.AddChild(title);

        Label subtitle = UiTheme.MakeLabel("自动对战模拟器 · 方块自动互撞，玩家只观战", 22, UiTheme.SubTextColor);
        titleBox.AddChild(subtitle);

        // 两个主按钮（Python 版主界面只有这两个入口）。
        var buttonBox = new VBoxContainer
        {
            Position = new Vector2(90, 360),
            Size = new Vector2(360, 200),
        };
        buttonBox.AddThemeConstantOverride("separation", 18);
        background.AddChild(buttonBox);

        Button customButton = UiTheme.MakeButton("自定义模式", 28, accent: true);
        customButton.CustomMinimumSize = new Vector2(360, 64);
        customButton.Pressed += () => CustomModePressed?.Invoke();
        buttonBox.AddChild(customButton);

        Button arenaButton = UiTheme.MakeButton("赌斗场", 28);
        arenaButton.CustomMinimumSize = new Vector2(360, 64);
        arenaButton.Pressed += () => ArenaPressed?.Invoke();
        buttonBox.AddChild(arenaButton);

        Button quitButton = UiTheme.MakeButton("退出游戏", 20);
        quitButton.CustomMinimumSize = new Vector2(360, 52);
        quitButton.Pressed += () => QuitPressed?.Invoke();
        buttonBox.AddChild(quitButton);

        // 右上角金币：图标 + 数字。
        var coinBox = new HBoxContainer
        {
            Position = new Vector2((float)GameSession.WindowWidth - 250, 24),
            Size = new Vector2(210, 46),
        };
        coinBox.AddThemeConstantOverride("separation", 8);
        background.AddChild(coinBox);

        var coinIcon = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://assets/textures/ui/coin.png"),
            CustomMinimumSize = new Vector2(40, 40),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        coinBox.AddChild(coinIcon);
        Label coinLabel = UiTheme.MakeLabel($"金币：{session.Coins}", 26, UiTheme.AccentColor);
        coinLabel.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        coinBox.AddChild(coinLabel);

        Label hint = UiTheme.MakeLabel(
            "默认阵容可直接点「自定义模式」观战；也可以在赌斗场用金币押注。",
            16,
            UiTheme.SubTextColor);
        hint.Position = new Vector2(90, 620);
        background.AddChild(hint);
    }
}
