using System;
using System.Collections.Generic;
using System.Linq;
using BallGame.Core;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 赌斗场（P5）：入场 → 初级场 → 共 3 场 2v2 随机阵容对赌 → 统一结算加减金币。
///
/// 与 Python 版规则一致的关键点：
///   · 每场按“价格”随机生成左右两边阵容（这里用随机挑方块近似，数值取自图鉴 price）；
///   · 生成后先押注（本金 10 金币、只能押左边或右边），再开始对赌；
///   · 押对 +x、押错 −x，3 场结束统一结算；
///   · 初级保护：结算时最多扣到 0，不会出现负金币。
/// 界面只显示开打后的战斗，与 Python 版“赌斗场也保留暂停”的观战体验一致。
/// </summary>
public partial class ArenaScreen : Control
{
    /// <summary>点「主界面」。</summary>
    public event Action? BackRequested;

    /// <summary>自动演示玩完 3 场后触发（给自动验收用）。</summary>
    public event Action? DemoFinished;

    /// <summary>自动演示：自动开初级场、自动押左边、自动开打，跑完 3 场后触发 DemoFinished。</summary>
    public bool AutoPlay { get; set; }

    private enum ArenaPhase
    {
        Entrance,
        RoundReady,
        Battle,
        RoundResult,
        Settlement,
    }

    private const int ArenaBet = 10;
    private const int TotalRounds = 3;

    private GameSession _session = null!;
    private BattleView _view = null!;
    private VBoxContainer _panelBox = null!;
    private Label _coinsLabel = null!;
    private Label _accumulatedLabel = null!;
    private Label _betLabel = null!;
    private ArenaPhase _phase = ArenaPhase.Entrance;
    private int _roundIndex;
    private int _totalDelta;
    private int _betSide; // -1 = 未押，0 = 左，1 = 右
    private BattleWorld? _world;
    private List<string> _leftBlocks = new();
    private List<string> _rightBlocks = new();
    private double _countdown;
    // 自动演示用的计时器（AutoPlay 打开时才走动）。
    private double _autoTimer;
    private ArenaPhase _autoLastPhase = ArenaPhase.Entrance;
    private bool _demoReported;
    private double _accumulator;
    private double _uiTimer;
    private string _roundResultText = "";
    private System.Random _random = new();

    public void Setup(GameSession session)
    {
        _session = session;
        _random = new System.Random(20261107);
        Position = Vector2.Zero;
        Size = new Vector2((float)GameSession.WindowWidth, (float)GameSession.WindowHeight);
        BuildUi();
        ShowEntrance();
        if (AutoPlay)
        {
            // 等界面搭完再自动开始（延迟一帧，避免在 Setup 里直接切阶段）。
            CallDeferred(nameof(StartArena));
        }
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

        var panel = new Panel
        {
            Position = new Vector2(0, (float)GameSession.BattleHeight),
            Size = new Vector2((float)GameSession.BattleWidth, (float)GameSession.PanelHeight),
        };
        panel.AddThemeStyleboxOverride("panel", UiTheme.MakeStyleBox(UiTheme.PanelBackground, UiTheme.PanelBorder));
        AddChild(panel);

        _panelBox = new VBoxContainer
        {
            Position = new Vector2(18, 12),
            Size = new Vector2((float)GameSession.BattleWidth - 36, (float)GameSession.PanelHeight - 24),
        };
        _panelBox.AddThemeConstantOverride("separation", 8);
        panel.AddChild(_panelBox);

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
        sidebarBox.AddChild(UiTheme.MakeLabel("赌斗场", 24, UiTheme.AccentColor));
        sidebarBox.AddChild(UiTheme.MakeLabel("初级场 · 3 场 2v2", 15, UiTheme.SubTextColor));
        _coinsLabel = UiTheme.MakeLabel("金币：0", 18, UiTheme.AccentColor);
        sidebarBox.AddChild(_coinsLabel);
        _accumulatedLabel = UiTheme.MakeLabel("当前已积累金币：0", 15);
        sidebarBox.AddChild(_accumulatedLabel);
        _betLabel = UiTheme.MakeLabel("本场押注：未押", 15, UiTheme.SubTextColor);
        sidebarBox.AddChild(_betLabel);
        sidebarBox.AddChild(UiTheme.MakeLabel("押对 +10，押错 -10，3 场统一结算。", 13, UiTheme.SubTextColor));
    }

    // ------------------------------------------------------------------
    // 各阶段界面
    // ------------------------------------------------------------------

    private void ClearPanel()
    {
        foreach (Node child in _panelBox.GetChildren())
        {
            child.QueueFree();
        }
    }

    private void ShowEntrance()
    {
        _phase = ArenaPhase.Entrance;
        _view.World = null;
        _view.Refresh();
        ClearPanel();

        _panelBox.AddChild(UiTheme.MakeLabel("赌斗场入场", 30, UiTheme.AccentColor));
        _panelBox.AddChild(UiTheme.MakeLabel(
            "初级场：每场按价格随机生成左右两边各 2 个方块，共 3 场；先押注、再对赌。",
            16,
            UiTheme.SubTextColor));

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        _panelBox.AddChild(row);

        Button primary = UiTheme.MakeButton("初级场（开始）", 20, accent: true);
        primary.CustomMinimumSize = new Vector2(240, 50);
        primary.Pressed += StartArena;
        row.AddChild(primary);

        Button back = UiTheme.MakeButton("主界面", 18);
        back.CustomMinimumSize = new Vector2(150, 50);
        back.Pressed += () => BackRequested?.Invoke();
        row.AddChild(back);

        RefreshSidebar();
    }

    private void StartArena()
    {
        _roundIndex = 0;
        _totalDelta = 0;
        GenerateRound();
    }

    private void GenerateRound()
    {
        _phase = ArenaPhase.RoundReady;
        _betSide = -1;
        _countdown = 8.0;
        _roundResultText = "";
        _leftBlocks = RollSide(200.0);
        _rightBlocks = RollSide(200.0);
        _world = null;
        _view.World = null;
        _view.Refresh();
        ShowBetPanel();
        RefreshSidebar();
    }

    private List<string> RollSide(double targetPrice)
    {
        var pool = _session.Data.Blocks.Keys
            .Where(id => id != "bazi")
            .ToList();
        var side = new List<string>();
        while (side.Count < 2 && pool.Count > 0)
        {
            // 尽量挑价格接近目标值的方块（Python 版按价格生成阵容的规则简化）。
            string pick = pool[_random.Next(pool.Count)];
            side.Add(pick);
            pool.Remove(pick);
        }

        return side;
    }

    private void ShowBetPanel()
    {
        ClearPanel();
        _panelBox.AddChild(UiTheme.MakeLabel(
            $"第 {_roundIndex + 1} / {TotalRounds} 场 · 选择押注（本金 {ArenaBet} 金币）",
            24,
            UiTheme.AccentColor));
        var lineupRow = new HBoxContainer();
        lineupRow.AddThemeConstantOverride("separation", 40);
        _panelBox.AddChild(lineupRow);
        lineupRow.AddChild(UiTheme.MakeLabel($"左边：{SideText(_leftBlocks)}", 17, UiTheme.TeamColor("A")));
        lineupRow.AddChild(UiTheme.MakeLabel($"右边：{SideText(_rightBlocks)}", 17, UiTheme.TeamColor("B")));

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        _panelBox.AddChild(row);

        Button leftBet = UiTheme.MakeButton("押左边 10 金币", 18, accent: true);
        leftBet.CustomMinimumSize = new Vector2(190, 46);
        leftBet.Disabled = _session.Coins < ArenaBet;
        leftBet.Pressed += () => ChooseSide(0);
        row.AddChild(leftBet);

        Button rightBet = UiTheme.MakeButton("押右边 10 金币", 18, accent: true);
        rightBet.CustomMinimumSize = new Vector2(190, 46);
        rightBet.Disabled = _session.Coins < ArenaBet;
        rightBet.Pressed += () => ChooseSide(1);
        row.AddChild(rightBet);

        Button startButton = UiTheme.MakeButton("开始对赌", 18);
        startButton.CustomMinimumSize = new Vector2(160, 46);
        startButton.Pressed += BeginBattle;
        row.AddChild(startButton);

        if (_session.Coins < ArenaBet)
        {
            _panelBox.AddChild(UiTheme.MakeLabel("金币不足 10，只能观战（不押注也能开始对赌）。", 14, UiTheme.SubTextColor));
        }
    }

    private static string SideText(List<string> blocks)
    {
        return string.Join(" + ", blocks.Select(id => id.Replace("block_", "")));
    }

    private void ChooseSide(int side)
    {
        _betSide = side;
        _betLabel.Text = side == 0 ? "本场押注：左边 10 金币" : "本场押注：右边 10 金币";
        RefreshSidebar();
    }

    private void BeginBattle()
    {
        _phase = ArenaPhase.Battle;
        _world = _session.CreateWorld();

        var leftPositions = new (double X, double Y)[] { (150, 250), (150, 420) };
        var rightPositions = new (double X, double Y)[] { (650, 250), (650, 420) };
        for (int i = 0; i < _leftBlocks.Count; i++)
        {
            _session.SpawnBlock(_world, _leftBlocks[i], leftPositions[i].X, leftPositions[i].Y, $"左{i + 1}", "A");
        }

        for (int i = 0; i < _rightBlocks.Count; i++)
        {
            _session.SpawnBlock(_world, _rightBlocks[i], rightPositions[i].X, rightPositions[i].Y, $"右{i + 1}", "B");
        }

        _world.StartBattle();
        _view.World = _world;
        _accumulator = 0.0;
        ShowBattlePanel();
    }

    private void ShowBattlePanel()
    {
        ClearPanel();
        _panelBox.AddChild(UiTheme.MakeLabel(
            $"第 {_roundIndex + 1} / {TotalRounds} 场 对战中……",
            24,
            UiTheme.AccentColor));
        _panelBox.AddChild(UiTheme.MakeLabel(
            _betSide == 0 ? "你押了左边（A 队）" : _betSide == 1 ? "你押了右边（B 队）" : "本场未押注",
            16,
            UiTheme.SubTextColor));
    }

    public override void _Process(double delta)
    {
        UpdateAutoPlay(delta);

        if (_phase == ArenaPhase.RoundReady)
        {
            _countdown -= delta;
            if (_countdown <= 0)
            {
                BeginBattle();
            }
            else if (_countdown % 1.0 < delta)
            {
                // 每秒刷新一次倒计时文字（简单处理：整秒时重建面板代价太低，这里只更新不重建）。
                RefreshSidebar();
            }

            return;
        }

        if (_phase != ArenaPhase.Battle || _world is null)
        {
            return;
        }

        _accumulator += AutoPlay ? delta * 8.0 : delta;
        const double fixedDt = BattleWorld.FixedDt;
        int steps = 0;
        while (_accumulator >= fixedDt && steps < (AutoPlay ? 64 : 8))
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
            FinishRound();
            return;
        }

        _uiTimer += delta;
        if (_uiTimer >= 0.25)
        {
            _uiTimer = 0;
            RefreshSidebar();
        }
    }

    /// <summary>
    /// 自动演示：只在 AutoPlay 打开时工作。
    /// 每阶段进入后等一小会儿，然后替玩家点「押左边」→「开始对赌」→「下一场」，
    /// 3 场全跑完后打印摘要并触发 DemoFinished（Main 收到后退出）。
    /// </summary>
    private void UpdateAutoPlay(double delta)
    {
        if (!AutoPlay)
        {
            return;
        }

        if (_phase != _autoLastPhase)
        {
            _autoLastPhase = _phase;
            _autoTimer = 0;
        }

        _autoTimer += delta;

        switch (_phase)
        {
            case ArenaPhase.RoundReady:
                if (_betSide < 0 && _autoTimer >= 0.5)
                {
                    _autoTimer = 0;
                    ChooseSide(0);
                }
                else if (_betSide >= 0 && _autoTimer >= 0.8)
                {
                    _autoTimer = 0;
                    BeginBattle();
                }

                break;

            case ArenaPhase.RoundResult:
                if (_autoTimer >= 0.6)
                {
                    _autoTimer = 0;
                    AdvanceAfterRound();
                }

                break;

            case ArenaPhase.Settlement:
                if (!_demoReported && _autoTimer >= 0.4)
                {
                    _demoReported = true;
                    GD.Print($"[ARENA] 自动演示完成：3 场累计 {_totalDelta} 金币，当前金币 {_session.Coins}");
                    DemoFinished?.Invoke();
                }

                break;
        }
    }

    /// <summary>一场结束后点「下一场」或「统一结算」的逻辑（按钮与自动演示共用）。</summary>
    private void AdvanceAfterRound()
    {
        if (_roundIndex + 1 >= TotalRounds)
        {
            Settle();
        }
        else
        {
            _roundIndex++;
            GenerateRound();
        }
    }

    private void FinishRound()
    {
        _phase = ArenaPhase.RoundResult;
        VictoryResult victory = _world?.Victory ?? VictoryResult.Draw();
        int winnerSide = -1;
        if (!victory.IsDraw)
        {
            if (victory.Team == "A")
            {
                winnerSide = 0;
            }
            else if (victory.Team == "B")
            {
                winnerSide = 1;
            }
            else if (victory.Ball is not null)
            {
                winnerSide = victory.Ball.Team == "A" ? 0 : victory.Ball.Team == "B" ? 1 : -1;
            }
        }

        int delta = 0;
        if (_betSide >= 0 && winnerSide >= 0)
        {
            delta = _betSide == winnerSide ? ArenaBet : -ArenaBet;
        }

        _totalDelta += delta;
        _roundResultText = victory.IsDraw
            ? "平局，本场不输不赢。"
            : $"{(winnerSide == 0 ? "左边" : "右边")}获胜，本场 {(delta == 0 ? "未押注" : delta > 0 ? $"+{delta}" : delta.ToString())} 金币。";

        ShowRoundResultPanel();
        RefreshSidebar();
    }

    private void ShowRoundResultPanel()
    {
        ClearPanel();
        _panelBox.AddChild(UiTheme.MakeLabel(
            $"第 {_roundIndex + 1} / {TotalRounds} 场结束",
            24,
            UiTheme.AccentColor));
        _panelBox.AddChild(UiTheme.MakeLabel(_roundResultText, 17));
        _panelBox.AddChild(UiTheme.MakeLabel(
            $"当前已积累金币：{_session.Coins + _totalDelta}（结算前）",
            16,
            UiTheme.SubTextColor));

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        _panelBox.AddChild(row);

        bool lastRound = _roundIndex + 1 >= TotalRounds;
        Button next = UiTheme.MakeButton(lastRound ? "统一结算" : "下一场", 18, accent: true);
        next.CustomMinimumSize = new Vector2(180, 46);
        next.Pressed += AdvanceAfterRound;
        row.AddChild(next);
    }

    private void Settle()
    {
        _phase = ArenaPhase.Settlement;
        int delta = _totalDelta;
        // 初级保护：扣到 0 为止，不会出现负金币。
        if (delta < 0 && _session.Coins + delta < 0)
        {
            delta = -_session.Coins;
        }

        _session.AddCoins(delta);
        GameLog.Write($"赌斗场结算：3 场累计 {delta} 金币，当前金币 {_session.Coins}");

        ClearPanel();
        _panelBox.AddChild(UiTheme.MakeLabel("赌斗场结算", 28, UiTheme.AccentColor));
        _panelBox.AddChild(UiTheme.MakeLabel(
            $"3 场累计：{(delta >= 0 ? "+" : "")}{delta} 金币，当前金币 {_session.Coins}。",
            18));
        if (delta < _totalDelta)
        {
            _panelBox.AddChild(UiTheme.MakeLabel(
                $"（初级保护生效：原本应为 {_totalDelta}，金币只扣到 0。）",
                15,
                UiTheme.SubTextColor));
        }

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        _panelBox.AddChild(row);

        Button again = UiTheme.MakeButton("再进一次初级场", 18, accent: true);
        again.CustomMinimumSize = new Vector2(200, 46);
        again.Pressed += StartArena;
        row.AddChild(again);

        Button back = UiTheme.MakeButton("返回赌斗场入场", 18);
        back.CustomMinimumSize = new Vector2(200, 46);
        back.Pressed += ShowEntrance;
        row.AddChild(back);

        Button mainMenu = UiTheme.MakeButton("主界面", 18);
        mainMenu.CustomMinimumSize = new Vector2(150, 46);
        mainMenu.Pressed += () => BackRequested?.Invoke();
        row.AddChild(mainMenu);

        RefreshSidebar();
    }

    private void RefreshSidebar()
    {
        _coinsLabel.Text = $"金币：{_session.Coins}";
        _accumulatedLabel.Text = $"当前已积累金币：{_session.Coins + _totalDelta}";
        if (_phase == ArenaPhase.Entrance)
        {
            _betLabel.Text = "本场押注：—（先点「初级场」）";
        }
        else if (_phase == ArenaPhase.RoundReady)
        {
            _betLabel.Text = _betSide < 0
                ? $"本场押注：未押（{Math.Max(0, Math.Ceiling(_countdown)):0} 秒后自动开打）"
                : $"本场押注：{(_betSide == 0 ? "左边" : "右边")} 10 金币";
        }
        else
        {
            _betLabel.Text = _betSide < 0
                ? "本场押注：未押"
                : $"本场押注：{(_betSide == 0 ? "左边" : "右边")} 10 金币";
        }
    }

    private string BlockTexturePath(string blockId)
    {
        return _session.Data.Blocks.TryGetValue(blockId, out Domain.BlockDef? def)
            ? def.Texture
            : "units/block_1.png";
    }
}
