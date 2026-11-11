using System;
using System.Collections.Generic;
using System.Linq;
using BallGame.Core;
using BallGame.Domain;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 赌斗场（对应 Python 原版“赌斗场入场 → 押注 → 对赌 → 三场结算”流程）：
/// 每场按价格随机生成左右各 2 个方块，先押注（押左/押右），可选“开始对赌”提前开打，
/// 三场结束后统一结算（含初级保护：金币不会被扣成负数）。
/// 画面样式按 Python 原版还原：入场渐变页 + 白底战场 + 灰面板 + 浅色侧边栏。
/// </summary>
public partial class ArenaScreen : Control
{
    private const double FixedDt = 1.0 / 60.0;
    private const double DefaultBetSeconds = 10.0;
    private const double RoundMaxSeconds = 180.0;
    private const int RoundCount = 3;
    private static readonly int[] BetCoins = { 50, 60, 75 };

    /// <summary>
    /// 是否启用「金币不足不能押注」规则。初级场按用户决定禁用（金币不够也能押注，输了有初级保护兜底），
    /// 但判断代码保留，供以后的高一级场次打开。
    /// </summary>
    private const bool CoinBetLimitEnabled = false;

    public event Action? BackRequested;
    public event Action? DemoFinished;

    /// <summary>按 ESC 退出游戏（Python 原版在赌斗场对战/押注阶段按 ESC 会直接退出）。</summary>
    public event Action? QuitRequested;

    /// <summary>自动演示（验收用）：自动押注、加速战斗、自动推进三场。</summary>
    public bool AutoPlay { get; set; }

    private GameSession _session = null!;
    private BattleView _view = null!;
    private DrawOverlay _overlay = null!;

    private enum Phase
    {
        Entry,
        PreBattle,
        Battle,
        RoundResult,
        Finished,
    }

    private Phase _phase = Phase.Entry;

    /// <summary>入场页点过「初级场」之后为 true：此时平台中间显示「开始赌斗」大按钮，点它才生成第 1 场。</summary>
    private bool _entryReady;
    private BattleWorld? _world;
    private int _round = 1;
    private string? _selectedSide;
    private int _accumulated;
    private readonly List<string?> _roundWinners = new();
    private double _betTimeLeft = DefaultBetSeconds;
    private double _betLimit = DefaultBetSeconds;
    private double _roundTimer;
    private double _accum;
    private double _phaseElapsed;
    private bool _paused;
    private bool _protectionApplied;
    private string _settlementText = "";
    private BallState? _selected;
    private float _sidebarScroll;
    private float _sidebarContentHeight;
    private bool _sidebarDragging;
    private float _sidebarDragOffset;

    private Rect2 _entryRect;
    private Rect2 _entryBackRect;
    private Rect2 _startArenaRect;
    private Rect2 _backRect;
    private Rect2 _pauseRect;
    private Rect2 _restartRect;
    private Rect2 _betARect;
    private Rect2 _betBRect;
    private Rect2 _startFightRect;

    private enum HoverTarget
    {
        None,
        Entry,
        EntryBack,
        StartArena,
        Back,
        Pause,
        Restart,
        BetA,
        BetB,
        StartFight,
    }

    private HoverTarget _hover;

    public void Setup(GameSession session)
    {
        _session = session;
    }

    public override void _Ready()
    {
        Size = new Vector2((float)GameSession.WindowWidth, (float)GameSession.WindowHeight);
        MouseFilter = MouseFilterEnum.Stop;

        BuildRects();

        _view = new BattleView();
        AddChild(_view);
        _view.Position = Vector2.Zero;
        _view.TextureProvider = ResolveTexture;
        _view.Visible = false;

        _overlay = new DrawOverlay { DrawAction = DrawOverlayContent };
        AddChild(_overlay);
        _overlay.Position = Vector2.Zero;
        _overlay.Visible = false;

        _phase = Phase.Entry;
        QueueRedraw();
    }

    private void BuildRects()
    {
        _entryRect = new Rect2(530 - 80, 470 - 190, 160, 380);
        _entryBackRect = new Rect2(530 - 90, 790 - 24, 180, 48);
        _startArenaRect = new Rect2(400 - 110, 300 - 44, 220, 88);
        _backRect = new Rect2(16, 616, 96, 44);
        _pauseRect = new Rect2(124, 616, 96, 44);
        _restartRect = new Rect2(315, 616, 170, 44);
        _betARect = new Rect2(50, 780 - 32, 220, 64);
        _betBRect = new Rect2(800 - 50 - 220, 780 - 32, 220, 64);
        _startFightRect = new Rect2(400 - 130, 300 - 40, 260, 80);
    }

    private string? ResolveTexture(string id)
    {
        if (_session.Data.Blocks.TryGetValue(id, out BlockDef? def) && !string.IsNullOrEmpty(def.Texture))
        {
            string path = def.Texture;
            return path.Contains('/') ? path : "units/" + path;
        }

        return null;
    }

    // ------------------------------------------------------------------
    // 流程
    // ------------------------------------------------------------------

    /// <summary>截图验收专用：直接进入第一场的押注阶段（不影响正常流程）。</summary>
    public void DebugStartPreBattle()
    {
        StartArena();
    }

    private void StartArena()
    {
        _entryReady = false;
        _round = 1;
        _accumulated = 0;
        _roundWinners.Clear();
        _protectionApplied = false;
        _settlementText = "";
        StartRound();
    }

    private void StartRound()
    {
        _world = BuildArenaWorld();
        _view.SetWorld(_world);
        _view.Visible = true;
        _overlay.Visible = true;
        _selectedSide = null;
        _selected = null;
        // 每场押注倒计时不同：旧版 config 是 8 / 10 / 11 秒。
        _betLimit = _session.ArenaBetSeconds(_round - 1);
        _betTimeLeft = _betLimit;
        _roundTimer = 0;
        _accum = 0;
        _phaseElapsed = 0;
        _paused = false;
        _phase = Phase.PreBattle;
        QueueRedraw();
    }

    private BattleWorld BuildArenaWorld()
    {
        BattleWorld world = _session.CreateWorld();
        var random = new System.Random();
        // 每场随机预算不同，按价格把预算花完（第 3 场可能买到靶子），两侧各自在 30% 区域内摆开。
        ArenaSideLayout left = _session.RollArenaSide(random, _round - 1, leftSide: true);
        ArenaSideLayout right = _session.RollArenaSide(random, _round - 1, leftSide: false);
        List<BallState> leftBalls = SpawnArenaSide(world, left, "A", "A方");
        List<BallState> rightBalls = SpawnArenaSide(world, right, "B", "B方");
        CreateArenaRopes(world, left, leftBalls);
        CreateArenaRopes(world, right, rightBalls);
        return world;
    }

    /// <summary>按随机阵容生成一侧方块，返回每个单位对应的方块（电极会生成一对，这里取第一个）。</summary>
    private List<BallState> SpawnArenaSide(BattleWorld world, ArenaSideLayout layout, string team, string namePrefix)
    {
        var balls = new List<BallState>();
        for (int i = 0; i < layout.Units.Count; i++)
        {
            ArenaUnit unit = layout.Units[i];
            string name = namePrefix + _session.BlockDisplayName(unit.BlockId) + (i + 1);
            balls.Add(_session.SpawnBlock(world, unit.BlockId, unit.X, unit.Y, name, team));
        }

        return balls;
    }

    /// <summary>按随机阵容给一侧连上绳子（两端用单位下标表示）。</summary>
    private static void CreateArenaRopes(BattleWorld world, ArenaSideLayout layout, List<BallState> balls)
    {
        foreach ((string ropeId, int unitA, int unitB) in layout.Ropes)
        {
            if (unitA < 0 || unitA >= balls.Count || unitB < 0 || unitB >= balls.Count || unitA == unitB)
            {
                continue;
            }

            world.CreateRope(ropeId, balls[unitA], balls[unitB]);
        }
    }

    private void StartFight()
    {
        if (_phase != Phase.PreBattle || _world is null)
        {
            return;
        }

        _world.StartBattle();
        _phase = Phase.Battle;
        _phaseElapsed = 0;
        _roundTimer = 0;
        _accum = 0;
        QueueRedraw();
    }

    private void EndRound()
    {
        if (_world is null)
        {
            return;
        }

        string? winner = DetermineWinner(_world);
        _roundWinners.Add(winner);
        if (_selectedSide is not null && winner is not null && winner == _selectedSide)
        {
            _accumulated += BetCoins[Math.Clamp(_round - 1, 0, BetCoins.Length - 1)];
        }
        else if (_selectedSide is not null && winner is not null && winner != _selectedSide)
        {
            _accumulated -= BetCoins[Math.Clamp(_round - 1, 0, BetCoins.Length - 1)];
        }

        _phase = Phase.RoundResult;
        _phaseElapsed = 0;
        QueueRedraw();
    }

    private string? DetermineWinner(BattleWorld world)
    {
        if (world.Victory is not null)
        {
            VictoryResult victory = world.Victory;
            if (victory.IsDraw)
            {
                return null;
            }

            if (victory.Team is not null)
            {
                return victory.Team;
            }

            return victory.Ball?.Team;
        }

        // 超时：按两边“剩余生命比例”判定（Σhp / Σmax_hp），与 Python 原版一致；
        // 差 ≤1e-9 算平局。不能直接用总生命值比较：两边方块数量/体型不同会误判。
        double leftMax = world.Balls.Where(ball => ball.Team == "A").Sum(ball => Math.Max(0.0, ball.MaxHp));
        double rightMax = world.Balls.Where(ball => ball.Team == "B").Sum(ball => Math.Max(0.0, ball.MaxHp));
        double leftRatio = leftMax > 0
            ? world.Balls.Where(ball => ball.Team == "A").Sum(ball => Math.Max(0.0, ball.Hp)) / leftMax
            : 0.0;
        double rightRatio = rightMax > 0
            ? world.Balls.Where(ball => ball.Team == "B").Sum(ball => Math.Max(0.0, ball.Hp)) / rightMax
            : 0.0;
        if (Math.Abs(leftRatio - rightRatio) <= 1e-9)
        {
            return null;
        }

        return leftRatio > rightRatio ? "A" : "B";
    }

    private void AdvanceRound()
    {
        if (_round >= RoundCount)
        {
            FinishArena();
            return;
        }

        _round++;
        StartRound();
    }

    private void FinishArena()
    {
        _phase = Phase.Finished;
        int coinsBefore = _session.Coins;
        int delta = _accumulated;
        int protectedCoins = coinsBefore + delta;
        bool noDeduct = false;
        bool clampedToZero = false;

        // 初级保护（唯一实现点，与 Python 原版一致）：
        // 1) 余额本来 ≤0：整笔不扣；2) 余额 >0 但扣成负数：只扣到 0。
        if (protectedCoins < 0)
        {
            _protectionApplied = true;
            if (coinsBefore <= 0)
            {
                protectedCoins = coinsBefore;
                noDeduct = true;
            }
            else
            {
                protectedCoins = 0;
                clampedToZero = true;
            }
        }

        bool saved = _session.AddCoins(protectedCoins - coinsBefore);
        int balance = _session.Coins;

        if (noDeduct)
        {
            _settlementText = $"初级保护：金币不足，本次不扣除（应扣 {-delta}，现在 {balance} 金币）";
        }
        else if (clampedToZero)
        {
            _settlementText = $"初级保护：金币扣到 0（原本 {coinsBefore}，应扣 {-delta}）";
        }
        else if (delta > 0)
        {
            _settlementText = $"结算：+{delta} 金币，现在 {balance} 金币";
        }
        else if (delta < 0)
        {
            _settlementText = $"结算：-{-delta} 金币，现在 {balance} 金币";
        }
        else
        {
            _settlementText = "结算：0 金币";
        }

        if (!saved)
        {
            _settlementText += "（金币文件保存失败）";
        }

        GameLog.Write($"[赌斗场] 三场结算：累计 {delta:+0;-0;0} 金币，金币 {coinsBefore} → {balance}" + (_protectionApplied ? "（初级保护生效）" : ""));
        _phaseElapsed = 0;
        QueueRedraw();

        if (AutoPlay)
        {
            GD.Print($"[ARENA] 自动演示完成：3 场累计 {delta:+0;-0;0} 金币，当前金币 {balance}");
            DemoFinished?.Invoke();
        }
    }

    /// <summary>结算后“返回”：回到赌斗场入场页（不直接退回主界面）。</summary>
    private void ReturnToEntry()
    {
        _phase = Phase.Entry;
        _entryReady = false;
        _world = null;
        _view.Visible = false;
        _overlay.Visible = false;
        _selected = null;
        _selectedSide = null;
        _paused = false;
        _phaseElapsed = 0;
        _hover = HoverTarget.None;
        QueueRedraw();
    }

    // ------------------------------------------------------------------
    // 每帧逻辑
    // ------------------------------------------------------------------

    public override void _Process(double delta)
    {
        switch (_phase)
        {
            case Phase.Entry:
                if (AutoPlay)
                {
                    _phaseElapsed += delta;
                    if (!_entryReady && _phaseElapsed > 0.4)
                    {
                        // 自动演示也走一遍「点初级场 → 点开始赌斗」的流程。
                        _entryReady = true;
                        _phaseElapsed = 0;
                    }
                    else if (_entryReady && _phaseElapsed > 0.4)
                    {
                        _phaseElapsed = 0;
                        StartArena();
                    }
                }

                break;

            case Phase.PreBattle:
                _phaseElapsed += delta;
                if (!AutoPlay)
                {
                    if (!_paused)
                    {
                        _betTimeLeft = Math.Max(0, _betTimeLeft - delta);
                    }
                }
                else
                {
                    _betTimeLeft = Math.Max(0, _betTimeLeft - delta * 30.0);
                    if (_selectedSide is null && _phaseElapsed > 0.5)
                    {
                        _selectedSide = "A";
                    }

                    if (_phaseElapsed > 1.2)
                    {
                        StartFight();
                    }
                }

                if (_phase == Phase.PreBattle && _betTimeLeft <= 0)
                {
                    StartFight();
                }

                break;

            case Phase.Battle:
                if (_world is not null && !_paused)
                {
                    double speed = AutoPlay ? 8.0 : 1.0;
                    int maxSteps = AutoPlay ? 64 : 16;
                    _accum += delta * speed;
                    int steps = 0;
                    while (_accum >= FixedDt && steps < maxSteps)
                    {
                        _world.Step(FixedDt);
                        _accum -= FixedDt;
                        _roundTimer += FixedDt;
                        steps++;
                        if (_world.Victory is not null || _roundTimer >= RoundMaxSeconds)
                        {
                            break;
                        }
                    }

                    _phaseElapsed += delta;
                    if (_world.Victory is not null || _roundTimer >= RoundMaxSeconds)
                    {
                        EndRound();
                    }
                }

                break;

            case Phase.RoundResult:
                _phaseElapsed += delta;
                if (_phaseElapsed >= (AutoPlay ? 0.6 : 2.5))
                {
                    AdvanceRound();
                }

                break;

            case Phase.Finished:
                _phaseElapsed += delta;
                break;
        }

        UpdateHover();
        _view.Refresh();
        _overlay.Refresh();
        QueueRedraw();
    }

    private void UpdateHover()
    {
        Vector2 mouse = GetLocalMousePosition();
        HoverTarget hover = HoverTarget.None;
        switch (_phase)
        {
            case Phase.Entry:
                if (!_entryReady)
                {
                    if (_entryRect.HasPoint(mouse))
                    {
                        hover = HoverTarget.Entry;
                    }
                }
                else if (_startArenaRect.HasPoint(mouse))
                {
                    hover = HoverTarget.StartArena;
                }

                if (_entryBackRect.HasPoint(mouse))
                {
                    hover = HoverTarget.EntryBack;
                }

                break;
            case Phase.Finished:
                if (_backRect.HasPoint(mouse))
                {
                    hover = HoverTarget.Back;
                }
                else if (_restartRect.HasPoint(mouse))
                {
                    hover = HoverTarget.Restart;
                }

                break;
            default:
                if (_pauseRect.HasPoint(mouse) && _phase == Phase.Battle)
                {
                    hover = HoverTarget.Pause;
                }
                else if (_phase == Phase.PreBattle && _betARect.HasPoint(mouse) && _selectedSide is null)
                {
                    hover = HoverTarget.BetA;
                }
                else if (_phase == Phase.PreBattle && _betBRect.HasPoint(mouse) && _selectedSide is null)
                {
                    hover = HoverTarget.BetB;
                }
                else if (_phase == Phase.PreBattle && _selectedSide is not null && _startFightRect.HasPoint(mouse))
                {
                    hover = HoverTarget.StartFight;
                }

                break;
        }

        _hover = hover;
    }

    public override void _GuiInput(InputEvent @event)
    {
        // 侧边栏滚轮滚动
        if (@event is InputEventMouseButton wheel && wheel.Pressed && wheel.Position.X >= SidebarDrawer.X)
        {
            if (wheel.ButtonIndex == MouseButton.WheelUp)
            {
                _sidebarScroll = SidebarDrawer.ScrollBy(_sidebarContentHeight, _sidebarScroll, -1);
                return;
            }

            if (wheel.ButtonIndex == MouseButton.WheelDown)
            {
                _sidebarScroll = SidebarDrawer.ScrollBy(_sidebarContentHeight, _sidebarScroll, 1);
                return;
            }
        }

        // 侧边栏滚动条：按住滑块拖动
        if (@event is InputEventMouseMotion dragMotion && _sidebarDragging)
        {
            _sidebarScroll = SidebarDrawer.ScrollFromThumbTop(_sidebarContentHeight, dragMotion.Position.Y - _sidebarDragOffset);
            return;
        }

        if (@event is InputEventMouseButton sidebarButton && sidebarButton.ButtonIndex == MouseButton.Left)
        {
            if (!sidebarButton.Pressed)
            {
                _sidebarDragging = false;
                return;
            }

            float maxScroll = _sidebarContentHeight - SidebarDrawer.ContentViewHeight;
            if (maxScroll > 0.5f && SidebarDrawer.ScrollbarTrackRect().HasPoint(sidebarButton.Position))
            {
                float thumbTop = SidebarDrawer.ScrollbarThumbTop(_sidebarContentHeight, _sidebarScroll);
                float thumbHeight = SidebarDrawer.ScrollbarThumbHeight(_sidebarContentHeight);
                bool onThumb = sidebarButton.Position.Y >= thumbTop && sidebarButton.Position.Y <= thumbTop + thumbHeight;
                _sidebarDragging = true;
                _sidebarDragOffset = onThumb ? sidebarButton.Position.Y - thumbTop : thumbHeight * 0.5f;
                if (!onThumb)
                {
                    _sidebarScroll = SidebarDrawer.ScrollFromThumbTop(_sidebarContentHeight, sidebarButton.Position.Y - _sidebarDragOffset);
                }

                return;
            }
        }

        if (@event is not InputEventMouseButton mouseButton || mouseButton.ButtonIndex != MouseButton.Left || !mouseButton.Pressed)
        {
            return;
        }

        Vector2 point = mouseButton.Position;
        switch (_phase)
        {
            case Phase.Entry:
                if (!_entryReady)
                {
                    if (_entryRect.HasPoint(point))
                    {
                        // 先进入赌斗场平台，中间显示「开始赌斗」大按钮（与 Python 原版一致）。
                        _entryReady = true;
                        QueueRedraw();
                    }
                    else if (_entryBackRect.HasPoint(point))
                    {
                        BackRequested?.Invoke();
                    }
                }
                else if (_startArenaRect.HasPoint(point))
                {
                    StartArena();
                }
                else if (_entryBackRect.HasPoint(point))
                {
                    BackRequested?.Invoke();
                }

                return;

            case Phase.Finished:
                if (_backRect.HasPoint(point))
                {
                    // 结算后“返回”回赌斗场入场页，不直接退回主界面（与 Python 原版一致）。
                    ReturnToEntry();
                }
                else if (_restartRect.HasPoint(point))
                {
                    StartArena();
                }

                return;
        }

        if (_phase == Phase.PreBattle)
        {
            if (_selectedSide is null && _betARect.HasPoint(point))
            {
                ChooseSide("A");
            }
            else if (_selectedSide is null && _betBRect.HasPoint(point))
            {
                ChooseSide("B");
            }
            else if (_selectedSide is not null && _startFightRect.HasPoint(point))
            {
                StartFight();
            }
            else if (point.Y < 600)
            {
                // 押注阶段点方块：只查看属性，不拖动（与 Python 原版一致；点空地不清空）。
                BallState? picked = PickBall(point);
                if (picked is not null && !ReferenceEquals(picked, _selected))
                {
                    _selected = picked;
                    _sidebarScroll = 0f;
                }
            }
        }
        else if (_phase == Phase.Battle)
        {
            // “返回”在战斗阶段是禁用的：不能绕过三场统一结算（BUG-03）。
            if (_pauseRect.HasPoint(point))
            {
                _paused = !_paused;
            }
            else if (point.Y < 600)
            {
                // 战斗阶段点方块选中查看；点空地不清空（与 Python 原版一致）。
                BallState? picked = PickBall(point);
                if (picked is not null && !ReferenceEquals(picked, _selected))
                {
                    _selected = picked;
                    _sidebarScroll = 0f;
                }
            }
        }
    }

    private void ChooseSide(string side)
    {
        int bet = BetCoins[Math.Clamp(_round - 1, 0, BetCoins.Length - 1)];
        // 初级场禁用余额限制（CoinBetLimitEnabled = false），保留判断供以后场次启用。
        if (CoinBetLimitEnabled && _session.Coins < bet)
        {
            return;
        }

        _selectedSide = side;
        GD.Print($"[赌斗场] 第 {_round} 场押{(side == "A" ? "左" : "右")}边，押注 {bet} 金币");
    }

    private BallState? PickBall(Vector2 point)
    {
        if (_world is null)
        {
            return null;
        }

        for (int i = _world.Balls.Count - 1; i >= 0; i--)
        {
            BallState ball = _world.Balls[i];
            var rect = new Rect2((float)ball.X, (float)ball.Y, (float)ball.HitboxWidth, (float)ball.HitboxHeight);
            if (ball.IsAlive && rect.HasPoint(point))
            {
                return ball;
            }
        }

        return null;
    }

    // ------------------------------------------------------------------
    // 绘制
    // ------------------------------------------------------------------

    public override void _Draw()
    {
        if (_phase == Phase.Entry)
        {
            DrawEntry();
            return;
        }

        DrawPanel();
        _sidebarContentHeight = SidebarDrawer.Draw(this, _session, _world, _selected, _sidebarScroll);
        _sidebarScroll = Math.Clamp(_sidebarScroll, 0f, Math.Max(0f, _sidebarContentHeight - SidebarDrawer.ContentViewHeight));
    }

    private void DrawEntry()
    {
        DrawTextureRect(
            UiTheme.GradientTexture(UiTheme.MenuGradientTop, UiTheme.MenuGradientBottom),
            new Rect2(0, 0, 1060, 900),
            false);

        if (!_entryReady)
        {
            UiTheme.DrawText(this, "赌斗场入场", 64, Colors.White, 530, 160, centered: true, shadow: true);
            UiTheme.DrawText(this, "初级场：三场随机阵容自动对战", 24, Color.Color8(210, 222, 240), 530, 232, centered: true);

            // 竖排“初级场”大按钮
            bool hovered = _hover == HoverTarget.Entry;
            UiTheme.DrawRoundedRect(
                this,
                _entryRect,
                hovered ? UiTheme.EntryPrimaryButton.Hover : UiTheme.EntryPrimaryButton.Normal,
                UiTheme.EntryPrimaryButton.Border,
                UiTheme.EntryPrimaryButton.BorderWidth,
                UiTheme.EntryPrimaryButton.Radius);
            float centerX = _entryRect.Position.X + _entryRect.Size.X * 0.5f;
            float centerY = _entryRect.Position.Y + _entryRect.Size.Y * 0.5f;
            string[] chars = { "初", "级", "场" };
            for (int i = 0; i < chars.Length; i++)
            {
                UiTheme.DrawText(this, chars[i], 46, Color.Color8(255, 246, 236), centerX, centerY + (i - 1) * 92, centered: true);
            }

            UiTheme.DrawText(this, "点击初级场，开始三场赌斗", 20, Color.Color8(205, 218, 236), 530, 704, centered: true);
        }
        else
        {
            // Python 原版：点「初级场」后先进入赌斗场平台，点中间的「开始赌斗」才生成第 1 场阵容。
            DrawRect(new Rect2(0, 0, 800, 600), UiTheme.BattleBackground);
            UiTheme.DrawText(this, "初级场", 56, Color.Color8(60, 60, 72), 400, 120, centered: true);
            UiTheme.DrawText(this, "三场随机阵容自动对战", 22, Color.Color8(120, 120, 132), 400, 180, centered: true);
            UiTheme.DrawButton(this, _startArenaRect, "开始赌斗", UiTheme.EntryPrimaryButton, _hover == HoverTarget.StartArena);
            UiTheme.DrawText(this, "点击「开始赌斗」生成第 1 场的随机阵容", 20, Color.Color8(140, 140, 152), 400, 420, centered: true);
        }

        UiTheme.DrawButton(this, _entryBackRect, "返回主界面", UiTheme.GrayButton, _hover == HoverTarget.EntryBack);

        DrawCoins();
    }

    private void DrawCoins()
    {
        string coinsText = _session.Coins.ToString();
        Vector2 coinsSize = UiTheme.Font.GetStringSize(coinsText, HorizontalAlignment.Left, -1, 30);
        Texture2D? coin = UiTheme.LoadTexture("ui/coin.png");
        float iconSize = 40f;
        float iconX = 1060f - 20f - iconSize;
        if (coin is not null)
        {
            DrawTextureRect(coin, new Rect2(iconX, 16, iconSize, iconSize), false);
        }

        UiTheme.DrawText(this, coinsText, 30, UiTheme.CoinTextColor, iconX - 12f - coinsSize.X, 36, centered: false);
    }

    private void DrawPanel()
    {
        DrawRect(new Rect2(0, 600, 800, 300), UiTheme.PanelBackground);

        int bet = BetCoins[Math.Clamp(_round - 1, 0, BetCoins.Length - 1)];

        // 顶部红线：押注倒计时
        if (_phase == Phase.PreBattle)
        {
            float ratio = (float)Math.Clamp(_betTimeLeft / Math.Max(0.001, _betLimit), 0.0, 1.0);
            DrawRect(new Rect2(0, 600, 800 * ratio, 8), UiTheme.BetLineColor);
            DrawRect(new Rect2(0, 600, 800, 8), new Color(220, 45, 45, 0.25f));
            DrawRect(new Rect2(0, 600, 800 * ratio, 8), UiTheme.BetLineColor);
        }

        // 返回 / 暂停 / 重开
        bool finished = _phase == Phase.Finished;
        UiTheme.DrawButton(this, _backRect, "返回", UiTheme.ArenaBackButton, _hover == HoverTarget.Back, enabled: finished);
        // 暂停只在真正开打后可用：押注阶段红线必须继续走（与 Python 原版一致，BUG-02）。
        UiTheme.DrawButton(this, _pauseRect, _paused ? "继续" : "暂停", UiTheme.PauseButton, _hover == HoverTarget.Pause, enabled: _phase == Phase.Battle, active: _paused);
        if (finished)
        {
            UiTheme.DrawButton(this, _restartRect, "再来一次", UiTheme.RecordButton, _hover == HoverTarget.Restart);
        }

        // 计时器
        string timerText = UiTheme.FormatTimer(_roundTimer);
        Vector2 timerSize = UiTheme.Font.GetStringSize(timerText, HorizontalAlignment.Left, -1, 30);
        float boxWidth = timerSize.X + 20;
        var timerBox = new Rect2(800 - 16 - boxWidth, 616, boxWidth, 44);
        DrawRect(timerBox, UiTheme.TimerBackground);
        UiTheme.DrawTextInRect(this, timerText, 30, UiTheme.TimerText, timerBox);

        // 场次文字
        if (_phase == Phase.PreBattle)
        {
            UiTheme.DrawText(this, $"第{_round}/{RoundCount}场", 30, Color.Color8(70, 55, 95), 400, 648, centered: true);
        }
        else if (_phase == Phase.Battle)
        {
            UiTheme.DrawText(this, $"第{_round}/{RoundCount}场", 30, Color.Color8(70, 55, 95), 400, 704, centered: true);
        }

        // 押注阶段：筹码与两家按钮
        if (_phase == Phase.PreBattle)
        {
            // 初级场金币不足也能押注（CoinBetLimitEnabled = false）；这个开关保留给以后场次。
            bool canBet = !CoinBetLimitEnabled || _session.Coins >= bet;
            string betText = bet.ToString();
            Vector2 betSize = UiTheme.Font.GetStringSize(betText, HorizontalAlignment.Left, -1, 38);
            float betX = 400 - (betSize.X + 8 + 34) * 0.5f;
            UiTheme.DrawText(this, betText, 38, UiTheme.CoinTextDarkColor, betX, 780 + 13, centered: false);
            Texture2D? coin = UiTheme.LoadTexture("ui/coin.png");
            if (coin is not null)
            {
                DrawTextureRect(coin, new Rect2(betX + betSize.X + 8, 780 - 17, 34, 34), false);
            }

            UiTheme.DrawText(this, "A队", 20, Color.Color8(235, 120, 120), _betARect.Position.X + _betARect.Size.X * 0.5f, 724, centered: true);
            UiTheme.DrawText(this, "B队", 20, Color.Color8(120, 150, 235), _betBRect.Position.X + _betBRect.Size.X * 0.5f, 724, centered: true);
            bool betADisabled = _selectedSide is not null && _selectedSide != "A";
            bool betBDisabled = _selectedSide is not null && _selectedSide != "B";
            UiTheme.DrawButton(this, _betARect, "就你了", UiTheme.BetAButton, _hover == HoverTarget.BetA, enabled: canBet && !betADisabled && _selectedSide is null);
            UiTheme.DrawButton(this, _betBRect, "就你了", UiTheme.BetBButton, _hover == HoverTarget.BetB, enabled: canBet && !betBDisabled && _selectedSide is null);

            // “开始对赌”按钮不在这里画：父节点 _Draw 会被子节点 BattleView 的白底盖住，
            // 改由最上层的 DrawOverlay 绘制（BUG-01），见 DrawOverlayContent。
        }

        // 本轮结果
        if (_phase == Phase.RoundResult && _roundWinners.Count > 0)
        {
            string? winner = _roundWinners[^1];
            string resultText = winner switch
            {
                null => "本场平局，押注不扣不加",
                "A" => "本场 A 队胜" + (_selectedSide == "A" ? "，押对 +" : "，押错 -") + bet,
                _ => "本场 B 队胜" + (_selectedSide == "B" ? "，押对 +" : "，押错 -") + bet,
            };
            if (_selectedSide is null)
            {
                resultText = "本场未押注，不计金币";
            }

            UiTheme.DrawText(this, resultText, 22, Color.Color8(60, 60, 60), 400, 762, centered: true);

            // 下一场提示：三场打完后不再提示“准备中”，改为“正在结算”。
            string nextHint = _round >= RoundCount ? "本次赌斗结束，正在结算…" : "下一场准备中…";
            UiTheme.DrawText(this, nextHint, 20, Color.Color8(110, 100, 125), 400, 800, centered: true);
        }

        // 三场结算
        if (_phase == Phase.Finished)
        {
            // 统计要按“每场实际胜方”算（A/B/平局各几场），不能用最后一场押哪边去套全部三场（BUG-07）。
            int winsA = _roundWinners.Count(winner => winner == "A");
            int winsB = _roundWinners.Count(winner => winner == "B");
            int draws = _roundWinners.Count(winner => winner is null);
            string summary;
            if (winsA == winsB)
            {
                summary = "赌斗结果：平局";
            }
            else if (winsA > winsB)
            {
                summary = $"赌斗结果：A方 {winsA} 胜 {winsB} 负 {draws} 平";
            }
            else
            {
                summary = $"赌斗结果：B方 {winsB} 胜 {winsA} 负 {draws} 平";
            }

            UiTheme.DrawText(this, summary, 24, Color.Color8(60, 60, 60), 400, 704, centered: true);

            // 结算明细（+X / -X / 0，初级保护两种口径，保存失败后缀）——由 FinishArena 生成，界面只负责显示。
            if (_settlementText.Length > 0)
            {
                Color settlementColor = _settlementText.StartsWith("初级保护", StringComparison.Ordinal)
                    ? UiTheme.SettlementProtect
                    : UiTheme.AccumulatedColor(_accumulated == 0 ? 0 : Math.Sign(_accumulated));
                UiTheme.DrawText(this, _settlementText, 20, settlementColor, 400, 820, centered: true);
            }
        }

        // 三场累计金币（每场差值累加，结算前实时显示；原「当前已积累金币」与「本场累计金币」重复，按用户决定只留这一行）。
        var accumulatedColor = UiTheme.AccumulatedColor(_accumulated);
        string accumulatedText = _accumulated == 0 ? "本场累计金币：0" : $"本场累计金币：{_accumulated:+0;-0;0}";
        UiTheme.DrawText(this, accumulatedText, 22, accumulatedColor, 400, 850, centered: true);
    }

    private void DrawOverlayContent(DrawOverlay overlay)
    {
        if (_world is null)
        {
            return;
        }

        // 本场分出胜负后，在战场中央显示“xx 胜利了！”/“平局”大字（原版普通对局和赌斗场都显示）；
        // 赌斗场在 RoundResult / Finished 阶段继续留着上一场的画面和文字。
        if (_world.Victory is not null && _phase is Phase.RoundResult or Phase.Finished)
        {
            VictoryResult victory = _world.Victory;
            string text;
            Color color;
            if (victory.IsDraw)
            {
                text = "平局";
                color = UiTheme.DrawTextColor;
            }
            else if (victory.Team is not null)
            {
                text = UiTheme.TeamDisplayName(_session, victory.Team) + " 胜利！";
                color = UiTheme.VictoryTextColor;
            }
            else
            {
                text = (victory.Ball?.Name ?? "方块") + " 胜利！";
                color = UiTheme.VictoryTextColor;
            }

            UiTheme.DrawText(overlay, text, 60, color, 400, 300, centered: true, shadow: true);
        }

        if (_phase != Phase.PreBattle || _selectedSide is null)
        {
            return;
        }

        // 选边之后才显示“开始对赌”按钮。这个按钮必须画在最上层的 DrawOverlay 上，
        // 否则会被子节点 BattleView 的白色战场整块盖住（BUG-01）。
        bool hovered = _hover == HoverTarget.StartFight;
        UiTheme.DrawRoundedRect(
            overlay,
            _startFightRect,
            hovered ? UiTheme.StartFightButton.Hover : UiTheme.StartFightButton.Normal,
            UiTheme.StartFightButton.Border,
            UiTheme.StartFightButton.BorderWidth,
            UiTheme.StartFightButton.Radius);
        UiTheme.DrawTextInRect(overlay, "开始对赌", UiTheme.StartFightButton.FontSize, UiTheme.StartFightButton.Text, _startFightRect);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Keycode != Key.Escape)
        {
            return;
        }

        if (_phase == Phase.Entry)
        {
            // 入场画面按 ESC：回到游戏主界面（不直接退出游戏）。
            BackRequested?.Invoke();
            return;
        }

        // 对战 / 押注 / 结算画面按 ESC：和原版一样直接退出游戏（不结算）。
        QuitRequested?.Invoke();
    }
}
