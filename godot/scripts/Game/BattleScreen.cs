using System;
using BallGame.Core;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 战斗界面（P3/P4）：左上战斗区 800×600、左下操作面板 800×300、右侧全高侧边栏 260。
///
/// 布局与 Python 版一致；按钮提供开始战斗 / 暂停 / 重开 / 返回主界面。
/// 界面只读取 BattleWorld 的数据，不直接改战斗数值（改数值必须走 Core 层）。
/// </summary>
public partial class BattleScreen : Control
{
    /// <summary>点“主界面”时触发，由 Main 负责切换画面。</summary>
    public event Action? BackRequested;

    private GameSession _session = null!;
    private BattleWorld? _world;
    private BattleView _view = null!;
    private Label _statusLabel = null!;
    private Label _coinsLabel = null!;
    private Label _hintLabel = null!;
    private VBoxContainer _rosterBox = null!;
    private Button _startButton = null!;
    private Button _pauseButton = null!;
    private double _accumulator;
    private double _uiTimer;
    private bool _paused;
    private bool _finished;
    private bool _autoStart;

    /// <summary>主界面 / 赌斗场进入战斗时调用：自动开始或等待玩家点“开始战斗”。</summary>
    public void Setup(GameSession session, bool autoStart = true, BattleWorld? world = null)
    {
        _session = session;
        _autoStart = autoStart;
        Position = Vector2.Zero;
        Size = new Vector2((float)GameSession.WindowWidth, (float)GameSession.WindowHeight);
        BuildUi();
        SetWorld(world ?? session.CreateBattleFromRoster(startImmediately: autoStart));
    }

    /// <summary>换一个战斗世界（自定义模式 / 赌斗场 / 重开都用它）。</summary>
    public void SetWorld(BattleWorld world)
    {
        _world = world;
        _paused = false;
        _finished = false;
        _accumulator = 0.0;
        _view.World = world;
        _startButton.Disabled = world.Started;
        RefreshUi(force: true);
    }

    private void BuildUi()
    {
        var background = new ColorRect
        {
            Color = UiTheme.WindowBackground,
            Position = Vector2.Zero,
            Size = new Vector2((float)GameSession.WindowWidth, (float)GameSession.WindowHeight),
        };
        AddChild(background);

        _view = new BattleView
        {
            Position = Vector2.Zero,
            World = null,
        };
        _view.SetTextureResolver(BlockTexturePath);
        AddChild(_view);

        // ---- 左下操作面板（800×300） ----
        var panel = new Panel
        {
            Position = new Vector2(0, (float)GameSession.BattleHeight),
            Size = new Vector2((float)GameSession.BattleWidth, (float)GameSession.PanelHeight),
        };
        panel.AddThemeStyleboxOverride("panel", UiTheme.MakeStyleBox(UiTheme.PanelBackground, UiTheme.PanelBorder));
        AddChild(panel);

        var panelBox = new VBoxContainer
        {
            Position = new Vector2(18, 14),
            Size = new Vector2((float)GameSession.BattleWidth - 36, (float)GameSession.PanelHeight - 28),
        };
        panelBox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(panelBox);

        var buttonRow = new HBoxContainer();
        buttonRow.AddThemeConstantOverride("separation", 12);
        panelBox.AddChild(buttonRow);

        _startButton = UiTheme.MakeButton("开始战斗", 18, accent: true);
        _startButton.CustomMinimumSize = new Vector2(150, 46);
        _startButton.Pressed += StartBattle;
        buttonRow.AddChild(_startButton);

        _pauseButton = UiTheme.MakeButton("暂停", 18);
        _pauseButton.CustomMinimumSize = new Vector2(120, 46);
        _pauseButton.Pressed += TogglePause;
        buttonRow.AddChild(_pauseButton);

        Button restartButton = UiTheme.MakeButton("重开", 18);
        restartButton.CustomMinimumSize = new Vector2(120, 46);
        restartButton.Pressed += Restart;
        buttonRow.AddChild(restartButton);

        Button backButton = UiTheme.MakeButton("主界面", 18);
        backButton.CustomMinimumSize = new Vector2(130, 46);
        backButton.Pressed += () => BackRequested?.Invoke();
        buttonRow.AddChild(backButton);

        _statusLabel = UiTheme.MakeLabel("等待开始", 26);
        panelBox.AddChild(_statusLabel);

        _hintLabel = UiTheme.MakeLabel("默认阵容：A 队 2 个方块 vs B 队 2 个方块（自动对战，玩家只观战）", 16, UiTheme.SubTextColor);
        _hintLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        panelBox.AddChild(_hintLabel);

        // ---- 右侧全高侧边栏（260×900） ----
        var sidebar = new Panel
        {
            Position = new Vector2((float)GameSession.BattleWidth, 0),
            Size = new Vector2((float)GameSession.SidebarWidth, (float)GameSession.WindowHeight),
        };
        sidebar.AddThemeStyleboxOverride("panel", UiTheme.MakeStyleBox(UiTheme.PanelBackground, UiTheme.PanelBorder));
        AddChild(sidebar);

        var sidebarBox = new VBoxContainer
        {
            Position = new Vector2(12, 12),
            Size = new Vector2((float)GameSession.SidebarWidth - 24, (float)GameSession.WindowHeight - 24),
        };
        sidebarBox.AddThemeConstantOverride("separation", 8);
        sidebar.AddChild(sidebarBox);

        sidebarBox.AddChild(UiTheme.MakeLabel("参战名单", 24, UiTheme.AccentColor));
        _coinsLabel = UiTheme.MakeLabel("金币：0", 18, UiTheme.AccentColor);
        sidebarBox.AddChild(_coinsLabel);

        var separator = new ColorRect
        {
            Color = UiTheme.PanelBorder,
            CustomMinimumSize = new Vector2(0, 2),
        };
        sidebarBox.AddChild(separator);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        sidebarBox.AddChild(scroll);

        _rosterBox = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _rosterBox.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_rosterBox);
    }

    public override void _Process(double delta)
    {
        if (_world is null)
        {
            return;
        }

        if (!_finished && !_paused)
        {
            _accumulator += delta;
            const double fixedDt = BattleWorld.FixedDt;
            int steps = 0;
            while (_accumulator >= fixedDt && steps < 8)
            {
                _world.Step(fixedDt);
                _accumulator -= fixedDt;
                steps++;
            }

            if (steps > 0)
            {
                _view.Refresh();
            }

            if (_world.Victory is not null)
            {
                _finished = true;
                GameLog.WriteBattleEnd(_world.Victory);
                RefreshUi(force: true);
            }
        }

        _uiTimer += delta;
        if (_uiTimer >= 0.2)
        {
            _uiTimer = 0.0;
            RefreshUi(force: false);
        }
    }

    private void StartBattle()
    {
        if (_world is null || _world.Started)
        {
            return;
        }

        _world.StartBattle();
        _startButton.Disabled = true;
        RefreshUi(force: true);
    }

    private void TogglePause()
    {
        if (_finished)
        {
            return;
        }

        _paused = !_paused;
        RefreshUi(force: true);
    }

    private void Restart()
    {
        _world = _session.CreateBattleFromRoster(startImmediately: _autoStart);
        _view.World = _world;
        _finished = false;
        _paused = false;
        _accumulator = 0.0;
        _startButton.Disabled = _world.Started;
        RefreshUi(force: true);
    }

    private string BlockTexturePath(string blockId)
    {
        return _session.Data.Blocks.TryGetValue(blockId, out Domain.BlockDef? def)
            ? def.Texture
            : "units/block_1.png";
    }

    /// <summary>刷新状态文字、金币与侧边栏参战名单。</summary>
    private void RefreshUi(bool force)
    {
        if (_world is null || _view is null)
        {
            return;
        }

        _coinsLabel.Text = $"金币：{_session.Coins}";
        _pauseButton.Text = _paused ? "继续" : "暂停";

        if (_world.Victory is not null)
        {
            VictoryResult victory = _world.Victory;
            _statusLabel.Text = victory.IsDraw ? "结局：平局（同归于尽）" : $"结局：{victory.DisplayName} 胜利！";
            _statusLabel.AddThemeColorOverride("font_color", UiTheme.AccentColor);
        }
        else if (!_world.Started)
        {
            _statusLabel.Text = "等待开始";
            _statusLabel.AddThemeColorOverride("font_color", UiTheme.TextColor);
        }
        else if (_paused)
        {
            _statusLabel.Text = "已暂停";
            _statusLabel.AddThemeColorOverride("font_color", UiTheme.SubTextColor);
        }
        else
        {
            _statusLabel.Text = "对战中……";
            _statusLabel.AddThemeColorOverride("font_color", UiTheme.TextColor);
        }

        // 侧边栏名单：名字 / 阵营色 / 生命。每帧全量重建很便宜（最多 8 个方块）。
        foreach (Node child in _rosterBox.GetChildren())
        {
            child.QueueFree();
        }

        foreach (BallState ball in _world.Balls)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            var colorBar = new ColorRect
            {
                Color = UiTheme.TeamColor(ball.Team),
                CustomMinimumSize = new Vector2(6, 22),
            };
            row.AddChild(colorBar);

            string hpText = ball.IsAlive ? $"生命 {ball.Hp:0}/{ball.MaxHp:0}" : "已淘汰";
            Label nameLabel = UiTheme.MakeLabel(ball.Name, 15, UiTheme.TeamColor(ball.Team));
            nameLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(nameLabel);
            row.AddChild(UiTheme.MakeLabel(hpText, 13, UiTheme.SubTextColor));
            _rosterBox.AddChild(row);
        }

        if (force)
        {
            _view.Refresh();
        }
    }
}
