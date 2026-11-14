using System;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 赌斗场入场界面（对应 Python 原版“赌斗场入场 → 初级场”两级画面）：
///   ① 入场页：渐变背景 + “赌斗场入场”标题 + 竖排“初级场”大按钮 + 返回主界面；
///   ② 准备页：点过“初级场”之后显示，整屏白底卡片 + 居中的“开始赌斗”大按钮，点它才生成第 1 场阵容。
///
/// 界面外观（背景、标题、按钮、金币图标）全部放在 <c>scenes/ArenaEntry.tscn</c> 里，
/// 编辑器打开就能看到入场页；本脚本只做三件事：
///   ① 点“初级场” → 切到平台页；点“开始赌斗” → 发出 <see cref="StartRequested"/>；
///   ② 点“返回主界面”/按 ESC → 发出 <see cref="BackRequested"/>；
///   ③ 把当前金币数字填进右上角。
/// 真正的三场对战由 <see cref="ArenaScreen"/> 负责。
/// </summary>
public partial class ArenaEntry : Control
{
    /// <summary>点了“开始赌斗”：请上层创建赌斗场对战界面并开始第 1 场。</summary>
    public event Action? StartRequested;

    /// <summary>点“返回主界面”或按 ESC：请上层回到游戏主界面。</summary>
    public event Action? BackRequested;

    /// <summary>自动演示（验收用）：自动点“初级场”、再点“开始赌斗”。</summary>
    public bool AutoPlay { get; set; }

    private GameSession? _session;
    private Control _entryPage = null!;
    private Control _readyPage = null!;
    private Label? _coinLabel;
    private double _autoElapsed;
    private int _autoStep;

    public void Setup(GameSession session)
    {
        _session = session;
        RefreshCoins();
    }

    public override void _Ready()
    {
        _entryPage = GetNode<Control>("EntryPage");
        _readyPage = GetNode<Control>("ReadyPage");
        _coinLabel = GetNodeOrNull<Label>("CoinLabel");

        GetNode<Button>("EntryPage/EntryButton").Pressed += ShowReadyPage;
        GetNode<Button>("EntryPage/EntryBackButton").Pressed += () => BackRequested?.Invoke();
        GetNode<Button>("ReadyPage/StartButton").Pressed += () => StartRequested?.Invoke();
        GetNode<Button>("ReadyPage/ReadyBackButton").Pressed += () => BackRequested?.Invoke();

        RefreshCoins();
    }

    /// <summary>点“初级场”：从入场页切到准备页（不生成阵容，等“开始赌斗”）。</summary>
    private void ShowReadyPage()
    {
        _entryPage.Visible = false;
        _readyPage.Visible = true;
        // 准备页是整屏白底，金色金币数字在白底上几乎看不见，切页时换成深棕色（入场页仍是金色）。
        ApplyCoinColor(UiTheme.CoinTextDarkColor);
    }

    /// <summary>右上角金币数字的颜色：入场页用金色、白底准备页用深棕色，保证两种背景都看得清。</summary>
    private void ApplyCoinColor(Color color)
    {
        _coinLabel?.AddThemeColorOverride("font_color", color);
    }

    /// <summary>截图验收专用：直接显示平台页（等同于点过“初级场”，不影响正常流程）。</summary>
    public void DebugShowReadyPage()
    {
        ShowReadyPage();
    }

    /// <summary>右上角金币数字：图标和位置在场景里，数字运行时按存档填写。</summary>
    private void RefreshCoins()
    {
        if (_session is null)
        {
            return;
        }

        Label? coins = GetNodeOrNull<Label>("CoinLabel");
        if (coins is not null)
        {
            coins.Text = _session.Coins.ToString();
        }
    }

    public override void _Process(double delta)
    {
        if (!AutoPlay || _autoStep >= 2)
        {
            return;
        }

        // 自动演示也走一遍「点初级场 → 点开始赌斗」的流程（各停 0.4 秒，和旧行为一致）。
        _autoElapsed += delta;
        if (_autoElapsed <= 0.4)
        {
            return;
        }

        _autoElapsed = 0;
        if (_autoStep == 0)
        {
            _autoStep = 1;
            ShowReadyPage();
        }
        else
        {
            _autoStep = 2;
            StartRequested?.Invoke();
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        // 入场画面按 ESC：回到游戏主界面（不直接退出游戏）。
        if (@event is InputEventKey key && key.Pressed && key.Keycode == Key.Escape)
        {
            BackRequested?.Invoke();
        }
    }
}
