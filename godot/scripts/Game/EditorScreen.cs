using System;
using System.Collections.Generic;
using BallGame.Core;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 自定义模式（P4）：编辑参战名单、初始位置与阵营，然后开始战斗。
///
/// 布局与战斗界面一致（左上预览、左下编辑面板、右侧侧边栏），
/// 编辑的是 GameSession.Roster，改完点「开始战斗」按新名单生成战斗世界。
/// </summary>
public partial class EditorScreen : Control
{
    /// <summary>点「开始战斗」时把生成好的世界交给 Main 切到战斗界面。</summary>
    public event Action<BattleWorld>? StartBattleRequested;

    /// <summary>点「主界面」。</summary>
    public event Action? BackRequested;

    private GameSession _session = null!;
    private BattleView _view = null!;
    private GridContainer _grid = null!;
    private BattleWorld? _preview;

    public void Setup(GameSession session)
    {
        _session = session;
        Position = Vector2.Zero;
        Size = new Vector2((float)GameSession.WindowWidth, (float)GameSession.WindowHeight);
        BuildUi();
        RebuildRows();
        RebuildPreview();
    }

    private void BuildUi()
    {
        var background = new ColorRect
        {
            Color = UiTheme.WindowBackground,
            Position = Vector2.Zero,
            Size = Size,
        };
        AddChild(background);

        _view = new BattleView { Position = Vector2.Zero };
        _view.SetTextureResolver(BlockTexturePath);
        AddChild(_view);

        // 左下编辑面板（800×300）。
        var panel = new Panel
        {
            Position = new Vector2(0, (float)GameSession.BattleHeight),
            Size = new Vector2((float)GameSession.BattleWidth, (float)GameSession.PanelHeight),
        };
        panel.AddThemeStyleboxOverride("panel", UiTheme.MakeStyleBox(UiTheme.PanelBackground, UiTheme.PanelBorder));
        AddChild(panel);

        var panelBox = new VBoxContainer
        {
            Position = new Vector2(16, 10),
            Size = new Vector2((float)GameSession.BattleWidth - 32, (float)GameSession.PanelHeight - 20),
        };
        panelBox.AddThemeConstantOverride("separation", 6);
        panel.AddChild(panelBox);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 12);
        panelBox.AddChild(header);
        header.AddChild(UiTheme.MakeLabel("自定义模式 · 参战名单", 22, UiTheme.AccentColor));
        header.AddChild(UiTheme.MakeLabel("（改方块 / 阵营 / 坐标后点「开始战斗」）", 14, UiTheme.SubTextColor));

        // 名单表格（可滚动，最多 8 行）。
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 150),
        };
        panelBox.AddChild(scroll);

        _grid = new GridContainer { Columns = 7 };
        _grid.AddThemeConstantOverride("h_separation", 8);
        _grid.AddThemeConstantOverride("v_separation", 4);
        scroll.AddChild(_grid);

        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 10);
        panelBox.AddChild(footer);

        Button addButton = UiTheme.MakeButton("添加方块", 16);
        addButton.CustomMinimumSize = new Vector2(120, 40);
        addButton.Pressed += AddRow;
        footer.AddChild(addButton);

        Button startButton = UiTheme.MakeButton("开始战斗", 18, accent: true);
        startButton.CustomMinimumSize = new Vector2(150, 40);
        startButton.Pressed += StartBattle;
        footer.AddChild(startButton);

        Button backButton = UiTheme.MakeButton("主界面", 16);
        backButton.CustomMinimumSize = new Vector2(110, 40);
        backButton.Pressed += () => BackRequested?.Invoke();
        footer.AddChild(backButton);

        // 右侧侧边栏：图鉴列表（只显示名字与价格，方便选方块）。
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
        sidebarBox.AddThemeConstantOverride("separation", 4);
        sidebar.AddChild(sidebarBox);
        sidebarBox.AddChild(UiTheme.MakeLabel("方块图鉴", 22, UiTheme.AccentColor));
        foreach ((string id, Domain.BlockDef def) in _session.Data.Blocks)
        {
            string text = $"{_session.BlockDisplayName(id)}  价格 {def.Price:0}";
            sidebarBox.AddChild(UiTheme.MakeLabel(text, 14, UiTheme.SubTextColor));
        }
    }

    /// <summary>按当前参战名单重建编辑行与预览。</summary>
    private void RebuildRows()
    {
        foreach (Node child in _grid.GetChildren())
        {
            child.QueueFree();
        }

        string[] blockIds = new List<string>(_session.Data.Blocks.Keys).ToArray();
        string[] teams = { "A", "B", "C", "D", "无" };

        for (int index = 0; index < _session.Roster.Count; index++)
        {
            int rowIndex = index;
            RosterEntry entry = _session.Roster[index];

            var nameEdit = new LineEdit { Text = entry.DisplayName, CustomMinimumSize = new Vector2(110, 30) };
            nameEdit.AddThemeFontOverride("font", UiTheme.Font);
            nameEdit.AddThemeFontSizeOverride("font_size", 14);
            nameEdit.TextChanged += text =>
            {
                entry.DisplayName = string.IsNullOrWhiteSpace(text) ? $"方块{rowIndex + 1}" : text;
                RebuildPreview();
            };
            _grid.AddChild(nameEdit);

            var blockOption = new OptionButton { CustomMinimumSize = new Vector2(130, 30) };
            blockOption.AddThemeFontOverride("font", UiTheme.Font);
            blockOption.AddThemeFontSizeOverride("font_size", 14);
            for (int i = 0; i < blockIds.Length; i++)
            {
                blockOption.AddItem(_session.BlockDisplayName(blockIds[i]), i);
                if (blockIds[i] == entry.BlockId)
                {
                    blockOption.Select(i);
                }
            }

            blockOption.ItemSelected += selected =>
            {
                entry.BlockId = blockIds[selected];
                RebuildPreview();
            };
            _grid.AddChild(blockOption);

            var teamOption = new OptionButton { CustomMinimumSize = new Vector2(70, 30) };
            teamOption.AddThemeFontOverride("font", UiTheme.Font);
            teamOption.AddThemeFontSizeOverride("font_size", 14);
            for (int i = 0; i < teams.Length; i++)
            {
                teamOption.AddItem(teams[i], i);
                if ((entry.Team ?? "无") == teams[i])
                {
                    teamOption.Select(i);
                }
            }

            teamOption.ItemSelected += selected =>
            {
                entry.Team = teams[selected] == "无" ? null : teams[selected];
                RebuildPreview();
            };
            _grid.AddChild(teamOption);

            _grid.AddChild(MakeSpinBox(entry.X, rowIndex, value => entry.X = value));
            _grid.AddChild(MakeSpinBox(entry.Y, rowIndex, value => entry.Y = value));

            var deleteButton = UiTheme.MakeButton("删除", 13);
            deleteButton.CustomMinimumSize = new Vector2(70, 30);
            deleteButton.Pressed += () =>
            {
                if (_session.Roster.Count > 1)
                {
                    _session.Roster.RemoveAt(rowIndex);
                    RebuildRows();
                    RebuildPreview();
                }
            };
            _grid.AddChild(deleteButton);

            _grid.AddChild(UiTheme.MakeLabel(entry.Team is null ? "散方块" : $"{entry.Team} 队", 13, UiTheme.TeamColor(entry.Team)));
        }
    }

    private SpinBox MakeSpinBox(double value, int rowIndex, Action<double> onChanged)
    {
        var spin = new SpinBox
        {
            MinValue = 0,
            MaxValue = 780,
            Step = 10,
            Value = value,
            CustomMinimumSize = new Vector2(80, 30),
            AllowGreater = false,
            AllowLesser = false,
        };
        spin.ValueChanged += newValue =>
        {
            onChanged(newValue);
            RebuildPreview();
        };
        return spin;
    }

    private void AddRow()
    {
        if (_session.Roster.Count >= 8)
        {
            return;
        }

        int index = _session.Roster.Count;
        _session.Roster.Add(new RosterEntry
        {
            DisplayName = $"新方块{index + 1}",
            X = 100 + 150 * (index % 4),
            Y = 200 + 120 * (index / 4),
            BlockId = "block_1",
            Team = index % 2 == 0 ? "A" : "B",
        });
        RebuildRows();
        RebuildPreview();
    }

    /// <summary>按当前名单造一个“未开始”的战斗世界用于预览。</summary>
    private void RebuildPreview()
    {
        try
        {
            _preview = _session.CreateBattleFromRoster(startImmediately: false);
            _view.World = _preview;
            _view.Refresh();
        }
        catch (Exception error)
        {
            GD.PushWarning("[P4] 预览生成失败：" + error.Message);
        }
    }

    private void StartBattle()
    {
        try
        {
            BattleWorld world = _session.CreateBattleFromRoster(startImmediately: false);
            StartBattleRequested?.Invoke(world);
        }
        catch (Exception error)
        {
            GD.PushError("[P4] 按名单生成战斗失败：" + error.Message);
        }
    }

    private string BlockTexturePath(string blockId)
    {
        return _session.Data.Blocks.TryGetValue(blockId, out Domain.BlockDef? def)
            ? def.Texture
            : "units/block_1.png";
    }
}
