using System;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 游戏主界面（对应 Python 原版 draw_main_menu）：铺满窗口的渐变背景 + 大标题 + 两个大按钮 + 退出按钮，
/// 底部另有一个「创作者」文字入口。
///
/// 界面外观（背景、标题、按钮、金币图标）全部放在 <c>scenes/MainMenu.tscn</c> 里，
/// 这样在 Godot 编辑器里打开这个场景就能直接看到主界面；本脚本只做两件事：
///   ① 把当前金币数字填进右上角（数字是运行时才读出来的）；
///   ② 把按钮点击 / ESC 按键转成事件，交给 <see cref="Main"/> 决定去哪个界面。
/// </summary>
public partial class MainMenu : Control
{
    /// <summary>点了「自定义模式」。</summary>
    public event Action? CustomModePressed;

    /// <summary>点了「赌斗场」。</summary>
    public event Action? ArenaPressed;

    /// <summary>点了底部的「创作者」。</summary>
    public event Action? CreatorsPressed;

    /// <summary>点了「退出游戏」。</summary>
    public event Action? QuitPressed;

    private GameSession? _session;

    public void Setup(GameSession session)
    {
        _session = session;
        RefreshCoins();
    }

    public override void _Ready()
    {
        GetNode<Button>("CustomModeButton").Pressed += () => CustomModePressed?.Invoke();
        GetNode<Button>("ArenaButton").Pressed += () => ArenaPressed?.Invoke();
        GetNode<Button>("CreatorsButton").Pressed += () => CreatorsPressed?.Invoke();
        GetNode<Button>("QuitButton").Pressed += () => QuitPressed?.Invoke();
        RefreshCoins();
    }

    /// <summary>右上角金币数字：场景里只放了图标和位置，数字在运行时按存档填写。</summary>
    private void RefreshCoins()
    {
        if (_session is null)
        {
            return;
        }

        // Setup() 可能在 _Ready() 之前调用；此时子节点已经由场景实例化出来了，可以直接取。
        Label? coins = GetNodeOrNull<Label>("CoinLabel");
        if (coins is not null)
        {
            coins.Text = _session.Coins.ToString();
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && key.Keycode == Key.Escape)
        {
            QuitPressed?.Invoke();
        }
    }
}
