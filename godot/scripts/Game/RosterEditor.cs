using System;
using System.Collections.Generic;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 自定义模式里的“参战名单”逐行编辑器（对应 Python 版编辑器 + 早期 Godot 版的名单表格）。
///
/// 每一行就是 <see cref="RosterEntry"/>：名字、方块种类、队伍（A/B/C/D/无）、X、Y、删除。
/// 它只负责改 <see cref="GameSession.Roster"/>，改完通过回调通知 EditorScreen 重建预览世界，
/// 不直接碰战斗核心，也不自己造方块。
/// </summary>
public partial class RosterEditor : Panel
{
    /// <summary>名单最多 8 行（与早期 Godot 版默认名单上限一致）。</summary>
    private const int MaxRows = 8;

    private GameSession _session = null!;
    private Action? _changed;
    private GridContainer _grid = null!;
    private Label _hint = null!;
    private readonly List<string> _blockIds = new();

    /// <summary>由 EditorScreen 调用：绑定数据、名单变化回调，并搭出表格 UI。</summary>
    public void Setup(GameSession session, Action changed)
    {
        _session = session;
        _changed = changed;
        Position = new Vector2(0, 600);
        Size = new Vector2(800, 300);
        BuildUi();
        RebuildRows();
    }

    private void BuildUi()
    {
        AddThemeStyleboxOverride("panel", UiTheme.GetStyleBox(UiTheme.PanelBackground, Color.Color8(110, 115, 120), 2, 0));
        MouseFilter = MouseFilterEnum.Stop;

        var box = new VBoxContainer { Position = new Vector2(14, 10), Size = new Vector2(772, 280) };
        box.AddThemeConstantOverride("separation", 6);
        AddChild(box);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 12);
        box.AddChild(header);
        header.AddChild(MakeLabel("参战名单：每行可改名字 / 方块 / 队伍 / 坐标；改完点「返回图鉴」或直接点战场中央的「开始游戏」", 15, Color.Color8(50, 55, 65)));

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 168),
        };
        box.AddChild(scroll);

        _grid = new GridContainer { Columns = 6 };
        _grid.AddThemeConstantOverride("h_separation", 6);
        _grid.AddThemeConstantOverride("v_separation", 4);
        scroll.AddChild(_grid);

        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 10);
        box.AddChild(footer);

        Button addButton = MakeButton("添加方块", 15);
        addButton.CustomMinimumSize = new Vector2(120, 34);
        addButton.Pressed += AddRow;
        footer.AddChild(addButton);

        _hint = MakeLabel("", 13, Color.Color8(75, 80, 88));
        footer.AddChild(_hint);

        Button closeButton = MakeButton("返回图鉴", 15);
        closeButton.CustomMinimumSize = new Vector2(110, 34);
        closeButton.Pressed += () =>
        {
            Visible = false;
            _changed?.Invoke();
        };
        footer.AddChild(closeButton);
    }

    /// <summary>按当前名单重建所有行（只在增删行、打开面板时调用；改内容不重建，避免输入框丢焦点）。</summary>
    private void RebuildRows()
    {
        foreach (Node child in _grid.GetChildren())
        {
            child.QueueFree();
        }

        if (_blockIds.Count == 0)
        {
            foreach (string id in _session.Data.Blocks.Keys)
            {
                _blockIds.Add(id);
            }
        }

        string[] teams = { "A", "B", "C", "D", "无" };

        // 表头，让玩家知道每列是什么。
        _grid.AddChild(MakeHeader("名字", 120));
        _grid.AddChild(MakeHeader("方块", 120));
        _grid.AddChild(MakeHeader("队伍", 70));
        _grid.AddChild(MakeHeader("X", 74));
        _grid.AddChild(MakeHeader("Y", 74));
        _grid.AddChild(MakeHeader("操作", 64));

        for (int index = 0; index < _session.Roster.Count; index++)
        {
            RosterEntry entry = _session.Roster[index];

            var nameEdit = new LineEdit
            {
                Text = entry.DisplayName,
                CustomMinimumSize = new Vector2(120, 30),
                TooltipText = "改完按回车或点别处生效",
            };
            nameEdit.AddThemeFontOverride("font", UiTheme.Font);
            nameEdit.AddThemeFontSizeOverride("font_size", 14);
            nameEdit.AddThemeColorOverride("font_color", Color.Color8(30, 30, 40));
            nameEdit.AddThemeStyleboxOverride("normal", UiTheme.GetStyleBox(Colors.White, Color.Color8(150, 155, 162), 1, 3));
            nameEdit.AddThemeStyleboxOverride("focus", UiTheme.GetStyleBox(Colors.White, Color.Color8(70, 120, 200), 2, 3));
            nameEdit.FocusExited += () => CommitName(entry, nameEdit);
            nameEdit.TextSubmitted += _ => CommitName(entry, nameEdit);
            _grid.AddChild(nameEdit);

            var blockOption = new OptionButton { CustomMinimumSize = new Vector2(120, 30) };
            blockOption.AddThemeFontOverride("font", UiTheme.Font);
            blockOption.AddThemeFontSizeOverride("font_size", 14);
            int selectedIndex = 0;
            for (int i = 0; i < _blockIds.Count; i++)
            {
                blockOption.AddItem(_session.BlockDisplayName(_blockIds[i]), i);
                if (_blockIds[i] == entry.BlockId)
                {
                    selectedIndex = i;
                }
            }

            blockOption.Select(selectedIndex);
            blockOption.ItemSelected += selected =>
            {
                entry.BlockId = _blockIds[(int)selected];
                _changed?.Invoke();
            };
            _grid.AddChild(blockOption);

            var teamOption = new OptionButton { CustomMinimumSize = new Vector2(70, 30) };
            teamOption.AddThemeFontOverride("font", UiTheme.Font);
            teamOption.AddThemeFontSizeOverride("font_size", 14);
            int teamIndex = 0;
            for (int i = 0; i < teams.Length; i++)
            {
                teamOption.AddItem(teams[i], i);
                if ((entry.Team ?? "无") == teams[i])
                {
                    teamIndex = i;
                }
            }

            teamOption.Select(teamIndex);
            teamOption.ItemSelected += selected =>
            {
                entry.Team = teams[(int)selected] == "无" ? null : teams[(int)selected];
                _changed?.Invoke();
            };
            _grid.AddChild(teamOption);

            _grid.AddChild(MakeSpinBox(entry.X, 780, value =>
            {
                entry.X = value;
                _changed?.Invoke();
            }));
            _grid.AddChild(MakeSpinBox(entry.Y, 580, value =>
            {
                entry.Y = value;
                _changed?.Invoke();
            }));

            var deleteButton = MakeButton("删除", 13);
            deleteButton.CustomMinimumSize = new Vector2(60, 30);
            deleteButton.Pressed += () => DeleteRow(entry);
            _grid.AddChild(deleteButton);
        }

        _hint.Text = $"共 {_session.Roster.Count} / {MaxRows} 行（坐标原点在战场左上角，单位像素）";
        _changed?.Invoke();
    }

    private void CommitName(RosterEntry entry, LineEdit nameEdit)
    {
        string oldName = entry.DisplayName;
        string newName = UniqueName(nameEdit.Text, entry);
        nameEdit.Text = newName;
        if (newName == oldName)
        {
            return;
        }

        entry.DisplayName = newName;
        // 默认绳子是按“显示名字”记录的，改名字时同步改掉，否则预览里绳子会消失。
        for (int i = 0; i < _session.DefaultRopes.Count; i++)
        {
            (string ropeId, string nameA, string nameB) = _session.DefaultRopes[i];
            string updatedA = nameA == oldName ? newName : nameA;
            string updatedB = nameB == oldName ? newName : nameB;
            if (updatedA != nameA || updatedB != nameB)
            {
                _session.DefaultRopes[i] = (ropeId, updatedA, updatedB);
            }
        }

        _changed?.Invoke();
    }

    private string UniqueName(string rawName, RosterEntry? self)
    {
        string baseName = string.IsNullOrWhiteSpace(rawName) ? "方块" : rawName.Trim();
        string candidate = baseName;
        int suffix = 2;
        bool conflict = true;
        while (conflict)
        {
            conflict = false;
            foreach (RosterEntry other in _session.Roster)
            {
                if (!ReferenceEquals(other, self) && other.DisplayName == candidate)
                {
                    conflict = true;
                    break;
                }
            }

            if (conflict)
            {
                candidate = baseName + suffix;
                suffix++;
            }
        }

        return candidate;
    }

    private void AddRow()
    {
        if (_session.Roster.Count >= MaxRows)
        {
            return;
        }

        int index = _session.Roster.Count;
        string displayName = UniqueName($"新方块{index + 1}", null);
        _session.Roster.Add(new RosterEntry
        {
            DisplayName = displayName,
            X = 100 + 150 * (index % 4),
            Y = 200 + 120 * (index / 4),
            BlockId = "block_1",
            Team = index % 2 == 0 ? "A" : "B",
        });
        RebuildRows();
    }

    private void DeleteRow(RosterEntry entry)
    {
        // 至少留一行，避免出现空名单（空名单无法开战）。
        if (_session.Roster.Count <= 1)
        {
            return;
        }

        _session.Roster.Remove(entry);
        _session.DefaultRopes.RemoveAll(rope => rope.NameA == entry.DisplayName || rope.NameB == entry.DisplayName);
        RebuildRows();
    }

    /// <summary>重新按当前名单刷新表格（从图鉴拖入/拖出后调用）。</summary>
    public void RefreshRows()
    {
        RebuildRows();
    }

    // ------------------------------------------------------------------
    // 无头自测用入口（给 tools\验收.py 的 --editor-demo 用，不影响正常玩法）
    // ------------------------------------------------------------------

    public void DebugAddRow()
    {
        AddRow();
    }

    public void DebugSetTeam(int index, string? team)
    {
        if (index >= 0 && index < _session.Roster.Count)
        {
            _session.Roster[index].Team = team;
            _changed?.Invoke();
        }
    }

    public void DebugSetBlock(int index, string blockId)
    {
        if (index >= 0 && index < _session.Roster.Count && _session.Data.Blocks.ContainsKey(blockId))
        {
            _session.Roster[index].BlockId = blockId;
            _changed?.Invoke();
        }
    }

    public void DebugDeleteRow(int index)
    {
        if (index >= 0 && index < _session.Roster.Count)
        {
            DeleteRow(_session.Roster[index]);
        }
    }

    // ------------------------------------------------------------------
    // 小工具：统一字体样式的 Label / Button / SpinBox
    // ------------------------------------------------------------------

    private static Label MakeLabel(string text, int fontSize, Color color)
    {
        var label = new Label { Text = text };
        label.AddThemeFontOverride("font", UiTheme.Font);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private static Label MakeHeader(string text, float width)
    {
        Label label = MakeLabel(text, 13, Color.Color8(80, 85, 95));
        label.CustomMinimumSize = new Vector2(width, 20);
        return label;
    }

    private static Button MakeButton(string text, int fontSize)
    {
        var button = new Button { Text = text };
        button.AddThemeFontOverride("font", UiTheme.Font);
        button.AddThemeFontSizeOverride("font_size", fontSize);
        button.AddThemeColorOverride("font_color", Color.Color8(35, 40, 50));
        button.AddThemeColorOverride("font_hover_color", Color.Color8(20, 25, 35));
        button.AddThemeStyleboxOverride("normal", UiTheme.GetStyleBox(Color.Color8(230, 233, 238), Color.Color8(150, 155, 162), 1, 4));
        button.AddThemeStyleboxOverride("hover", UiTheme.GetStyleBox(Color.Color8(240, 243, 248), Color.Color8(120, 130, 150), 1, 4));
        button.AddThemeStyleboxOverride("pressed", UiTheme.GetStyleBox(Color.Color8(210, 216, 224), Color.Color8(110, 120, 140), 1, 4));
        return button;
    }

    private static SpinBox MakeSpinBox(double value, double maxValue, Action<double> onChanged)
    {
        var spin = new SpinBox
        {
            MinValue = 0,
            MaxValue = maxValue,
            Step = 10,
            Value = value,
            CustomMinimumSize = new Vector2(74, 30),
            AllowGreater = false,
            AllowLesser = false,
        };
        spin.AddThemeFontOverride("font", UiTheme.Font);
        spin.AddThemeFontSizeOverride("font_size", 14);
        LineEdit lineEdit = spin.GetLineEdit();
        lineEdit.AddThemeFontOverride("font", UiTheme.Font);
        lineEdit.AddThemeFontSizeOverride("font_size", 14);
        lineEdit.AddThemeColorOverride("font_color", Color.Color8(30, 30, 40));
        lineEdit.AddThemeStyleboxOverride("normal", UiTheme.GetStyleBox(Colors.White, Color.Color8(150, 155, 162), 1, 3));
        spin.ValueChanged += newValue => onChanged(newValue);
        return spin;
    }
}
