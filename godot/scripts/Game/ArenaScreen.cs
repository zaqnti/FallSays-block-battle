using System;
using System.Collections.Generic;
using System.Linq;
using BallGame.Core;
using BallGame.Domain;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 赌斗场对战界面（对应 Python 原版“押注 → 对赌 → 三场结算”流程）：
/// 每场按价格随机生成左右各 2 个方块，先押注（押左/押右），可选“开始对赌”提前开打，
/// 三场结束后统一结算（含初级保护：金币不会被扣成负数）。
/// 画面样式按 Python 原版还原：白底战场 + 灰面板 + 浅色侧边栏。
/// 注意：进入赌斗场前的「赌斗场入场 / 选初级场」画面是独立场景 <c>scenes/ArenaEntry.tscn</c>，
/// 本界面由 Main 在点了「开始赌斗」之后才创建，创建即开始第 1 场。
/// </summary>
public partial class ArenaScreen : Control
{
    private const double FixedDt = BattleDriver.FixedDt;
    private const double DefaultBetSeconds = 10.0;
    private const double RoundMaxSeconds = 180.0;
    private const int RoundCount = 3;
    private static readonly int[] BetCoins = { 50, 60, 75 };

    /// <summary>
    /// 是否启用「金币不足不能押注」规则。初级场按用户决定禁用（金币不够也能押注，输了有初级保护兜底），
    /// 但判断代码保留，供以后的高一级场次打开。
    /// </summary>
    private const bool CoinBetLimitEnabled = false;

    /// <summary>三场结算后点「返回」：回到赌斗场入场页（选初级场的那个场景）。</summary>
    public event Action? EntryRequested;
    public event Action? DemoFinished;

    /// <summary>确认中途退出，或结算后按 ESC：回到游戏主界面（不再直接关闭游戏）。</summary>
    public event Action? ExitRequested;

    /// <summary>自动演示（验收用）：自动押注、加速战斗、自动推进三场。</summary>
    public bool AutoPlay { get; set; }

    /// <summary>
    /// 全局随机种子（可空）：自动演示/截图时传入可复现；正常游玩不传，每局开始随机生成。
    /// 三场各自用「总种子 + 场次」派生的子种子，保证每场阵容不同、同一总种子又能整体复现。
    /// </summary>
    public int? Seed { get; set; }

    private int _runSeed;

    private GameSession _session = null!;
    private BattleView _view = null!;
    private DrawOverlay _overlay = null!;

    private enum Phase
    {
        PreBattle,
        Battle,
        RoundResult,
        Finished,
    }

    /// <summary>当前阶段。创建后立刻进入第 1 场的押注阶段（入场页已拆成独立场景）。</summary>
    private Phase _phase = Phase.PreBattle;

    private BattleWorld? _world;
    private int _round = 1;
    private string? _selectedSide;
    private int _accumulated;
    private readonly List<string?> _roundWinners = new();
    private readonly List<string?> _roundBets = new();
    private int _leftLossStreak;
    private int _rightLossStreak;
    private double _betTimeLeft = DefaultBetSeconds;
    private double _betLimit = DefaultBetSeconds;
    private double _roundTimer;
    private readonly BattleDriver _driver = new();
    private double _phaseElapsed;
    private bool _paused;
    private bool _protectionApplied;
    private string _settlementText = "";
    private BallState? _selected;
    private readonly FloatingNumberLayer _numbers = new();
    private readonly SidebarScroll _sidebar = new();

    private bool _exitDialogOpen;
    private bool _exitDialogWasPaused;

    private Rect2 _backRect;
    private Rect2 _pauseRect;
    private Rect2 _exitRect;
    private Rect2 _restartRect;
    private Rect2 _betARect;
    private Rect2 _betBRect;
    private Rect2 _startFightRect;
    private Rect2 _exitDialogRect;
    private Rect2 _exitCancelRect;
    private Rect2 _exitConfirmRect;

    private enum HoverTarget
    {
        None,
        Back,
        Pause,
        Exit,
        Restart,
        BetA,
        BetB,
        StartFight,
        ExitCancel,
        ExitConfirm,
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
        _view.StatusIconProvider = _session.StatusIconPath;
        _view.Visible = false;

        _overlay = new DrawOverlay { DrawAction = DrawOverlayContent };
        AddChild(_overlay);
        _overlay.Position = Vector2.Zero;
        _overlay.Visible = false;

        _phase = Phase.PreBattle;
        StartArena();
        QueueRedraw();
    }

    private void BuildRects()
    {
        _backRect = new Rect2(16, 616, 96, 44);
        _pauseRect = new Rect2(124, 616, 96, 44);
        _exitRect = new Rect2(228, 616, 84, 44);
        _restartRect = new Rect2(315, 616, 170, 44);
        _betARect = new Rect2(50, 780 - 32, 220, 64);
        _betBRect = new Rect2(800 - 50 - 220, 780 - 32, 220, 64);
        _startFightRect = new Rect2(400 - 130, 300 - 40, 260, 80);

        // 退出确认框：在 800 宽的主界面区域居中（战场 + 面板），不压住右侧名单栏的视觉重心。
        _exitDialogRect = new Rect2(160, 310, 480, 280);
        _exitCancelRect = new Rect2(230, 470, 140, 50);
        _exitConfirmRect = new Rect2(430, 470, 140, 50);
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

    private void StartArena()
    {
        _round = 1;
        _accumulated = 0;
        _roundWinners.Clear();
        _roundBets.Clear();
        _leftLossStreak = 0;
        _rightLossStreak = 0;
        _protectionApplied = false;
        _settlementText = "";
        _exitDialogOpen = false;
        _exitDialogWasPaused = false;
        _runSeed = Seed ?? Random.Shared.Next();
        GameLog.Write($"[赌斗场] 开始：随机种子 {_runSeed}");
        StartRound();
    }

    private void StartRound()
    {
        _world = BuildArenaWorld();
        _world.CollectHpChangeEvents = true;
        _numbers.Clear();
        _view.SetWorld(_world);
        _view.Visible = true;
        _overlay.Visible = true;
        _selectedSide = null;
        _selected = null;
        _sidebar.ResetAll();
        // 每场押注倒计时不同：旧版 config 是 8 / 10 / 11 秒。
        _betLimit = _session.ArenaBetSeconds(_round - 1);
        _betTimeLeft = _betLimit;
        _roundTimer = 0;
        _driver.Reset();
        _phaseElapsed = 0;
        _paused = false;
        _phase = Phase.PreBattle;
        QueueRedraw();
    }

    private BattleWorld BuildArenaWorld()
    {
        // 每场用「总种子 + 场次」派生子种子：同一总种子能复现三场阵容，场与场之间又各不相同。
        int roundSeed = unchecked(_runSeed + (_round - 1) * 1009);
        BattleWorld world = _session.CreateWorld(roundSeed);
        var random = new System.Random(roundSeed);
        int roundIndex = _round - 1;

        // 先按价格预算各挑一套普通阵容；靶子不占价格，是否额外生成由彩蛋规则单独决定。
        List<string> leftPicked = _session.PickArenaLineup(random, roundIndex, out _, out _);
        List<string> rightPicked = _session.PickArenaLineup(random, roundIndex, out _, out _);

        // 连败按“每场实际胜方”统计：A 输 = B 胜，B 输 = A 胜；平局会打断连败。
        int leftLosses = _roundWinners.Count(winner => winner == "B");
        int rightLosses = _roundWinners.Count(winner => winner == "A");
        var targets = _session.RollArenaTargets(
            random,
            roundIndex,
            leftPicked,
            rightPicked,
            leftLosses,
            rightLosses,
            _leftLossStreak,
            _rightLossStreak);

        // 连败彩蛋命中后清零，需要重新连输 3 场才会再次累计概率。
        if (targets.LeftStreak)
        {
            _leftLossStreak = 0;
        }

        if (targets.RightStreak)
        {
            _rightLossStreak = 0;
        }

        ArenaSideLayout left = _session.BuildArenaLayout(random, true, leftPicked, targets.Left ? 1 : 0);
        ArenaSideLayout right = _session.BuildArenaLayout(random, false, rightPicked, targets.Right ? 1 : 0);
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

            // 先按两端实际中心距筛一遍：随机阵容不保证两个方块在绳子最大长度以内，
            // 而 RopeSystem.CreateRope 会把超长绳的 maxLength 拉到当前距离（零余量），
            // 一开战两端稍微分开就会“刚连上就断”。这里留出安全余量，太远就干脆不连。
            if (world.Rules.RopeDefs.TryGetValue(ropeId, out RopeDef? def))
            {
                double dx = balls[unitA].CenterX - balls[unitB].CenterX;
                double dy = balls[unitA].CenterY - balls[unitB].CenterY;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                double maxLength = def.DefaultLength * (1.0 + def.Toughness);
                // 易断绳需要更大余量，否则贴着上限建出来第一步就会断。
                double margin = def.WillBreak ? Math.Max(24.0, def.DefaultLength * 0.15) : 8.0;
                if (distance + margin > maxLength)
                {
                    continue;
                }
            }

            world.CreateRope(ropeId, balls[unitA], balls[unitB]);
        }
    }

    /// <summary>把本步的生命值变化事件转成飘字：掉血红字、回血/复活绿字，逐条显示。</summary>
    private void CollectArenaHpChangeFloats()
    {
        if (_world is null)
        {
            return;
        }

        foreach (HpChangeEvent change in _world.HpChangeEvents)
        {
            if (change.Delta < 0.0)
            {
                double shown = -change.Delta;
                _numbers.Add(
                    "-" + FloatingNumberLayer.FormatValue(shown),
                    change.Target,
                    UiTheme.DamageTextColor,
                    shown);
            }
            else if (change.Delta > 0.0)
            {
                _numbers.Add(
                    "+" + FloatingNumberLayer.FormatValue(change.Delta),
                    change.Target,
                    UiTheme.HealTextColor,
                    change.Delta);
            }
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
        _driver.Reset();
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
        _roundBets.Add(_selectedSide);

        // 连败计数：赢/输会重置或累加；平局两边都清零（平局不算“输了”）。
        if (winner == "A")
        {
            _leftLossStreak = 0;
            _rightLossStreak++;
        }
        else if (winner == "B")
        {
            _rightLossStreak = 0;
            _leftLossStreak++;
        }
        else
        {
            _leftLossStreak = 0;
            _rightLossStreak = 0;
        }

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

    private void FinishArena(bool exitedEarly = false)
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

        if (exitedEarly)
        {
            GameLog.Write($"[赌斗场] 中途退出：已参与场次全部按押错结算，累计 {delta:+0;-0;0} 金币，金币 {coinsBefore} → {balance}" + (_protectionApplied ? "（初级保护生效）" : ""));
        }
        else
        {
            GameLog.Write($"[赌斗场] 三场结算：累计 {delta:+0;-0;0} 金币，金币 {coinsBefore} → {balance}" + (_protectionApplied ? "（初级保护生效）" : ""));
        }

        _phaseElapsed = 0;
        QueueRedraw();

        if (AutoPlay && !exitedEarly)
        {
            GD.Print($"[ARENA] 自动演示完成：3 场累计 {delta:+0;-0;0} 金币，当前金币 {balance}");
            DemoFinished?.Invoke();
        }
    }

    /// <summary>当前场次的押注筹码（与面板显示、EndRound 结算使用同一口径）。</summary>
    private int CurrentBet => BetCoins[Math.Clamp(_round - 1, 0, BetCoins.Length - 1)];

    /// <summary>打开退出确认框：暂停当前阶段（押注倒计时、战斗、场间等待都冻结）。</summary>
    private void OpenExitDialog()
    {
        if (_exitDialogOpen || _phase == Phase.Finished)
        {
            return;
        }

        _exitDialogOpen = true;
        _exitDialogWasPaused = _paused;
        _paused = true;
        _hover = HoverTarget.None;
        QueueRedraw();
    }

    /// <summary>关闭退出确认框；取消时恢复打开前的暂停状态。</summary>
    private void CloseExitDialog(bool restorePause)
    {
        _exitDialogOpen = false;
        if (restorePause)
        {
            _paused = _exitDialogWasPaused;
        }

        UpdateHover();
        QueueRedraw();
    }

    /// <summary>
    /// 确认退出：把已经参与过的场次全部改判为押错（之前赢的也翻成输），
    /// 押注阶段当前场即使未选边也按押错扣；战斗阶段只有已选边才扣；仍走 FinishArena 的初级保护。
    /// </summary>
    private void ExitArena()
    {
        if (!_exitDialogOpen)
        {
            return;
        }

        // 退出确认后不再恢复暂停，直接结算并离开。
        CloseExitDialog(restorePause: false);

        int penalty = 0;
        for (int i = 0; i < _roundBets.Count; i++)
        {
            if (_roundBets[i] is not null)
            {
                penalty += BetCoins[Math.Clamp(i, 0, BetCoins.Length - 1)];
            }
        }

        // 当前场：押注阶段即使还没选边，用户也拍板“这一场判定押错”；
        // 战斗阶段只有已经选过边才扣（未选边本来就没下注）。
        if (_phase == Phase.PreBattle)
        {
            penalty += CurrentBet;
        }
        else if (_phase == Phase.Battle && _selectedSide is not null)
        {
            penalty += CurrentBet;
        }

        // 旧累计值作废：退出时所有已参与场次都按失败重算，不能保留之前赢的奖金。
        _accumulated = -penalty;
        FinishArena(exitedEarly: true);
        ExitRequested?.Invoke();
    }

    // ------------------------------------------------------------------
    // 每帧逻辑
    // ------------------------------------------------------------------

    public override void _Process(double delta)
    {
        // 退出确认框打开时冻结所有阶段计时（押注红线、战斗、场间等待），只刷新画面。
        if (_exitDialogOpen)
        {
            _view.AnimationPaused = true;
            UpdateHover();
            _view.Refresh();
            _overlay.Refresh();
            QueueRedraw();
            return;
        }

        switch (_phase)
        {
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
                    _driver.Advance(delta, speed, maxSteps, () =>
                    {
                        _world.Step(FixedDt);
                        // 赌斗场以前只 Step，没有 HP 快照/飘字层；现在按生命值变化事件补飘字。
                        CollectArenaHpChangeFloats();
                        _roundTimer += FixedDt;
                        return _world.Victory is null && _roundTimer < RoundMaxSeconds;
                    });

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

        // 暂停时替身召唤动画也一起冻结（纯视觉，跟着战斗节奏走）。
        _view.AnimationPaused = _paused;
        if (!_paused)
        {
            _numbers.Update(delta);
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

        // 模态框打开时，只允许悬停「取消」「退出」，背后的按钮全部失效。
        if (_exitDialogOpen)
        {
            if (_exitCancelRect.HasPoint(mouse))
            {
                hover = HoverTarget.ExitCancel;
            }
            else if (_exitConfirmRect.HasPoint(mouse))
            {
                hover = HoverTarget.ExitConfirm;
            }

            _hover = hover;
            return;
        }

        switch (_phase)
        {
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
                if (_phase != Phase.Finished && _exitRect.HasPoint(mouse))
                {
                    hover = HoverTarget.Exit;
                }
                else if (_pauseRect.HasPoint(mouse) && _phase == Phase.Battle)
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
        // 退出确认框是模态的：点击只处理框内两个按钮，点框外/侧边栏都不响应。
        if (_exitDialogOpen)
        {
            if (@event is not InputEventMouseButton dialogButton
                || dialogButton.ButtonIndex != MouseButton.Left
                || !dialogButton.Pressed)
            {
                return;
            }

            Vector2 dialogPoint = dialogButton.Position;
            if (_exitCancelRect.HasPoint(dialogPoint))
            {
                CloseExitDialog(restorePause: true);
            }
            else if (_exitConfirmRect.HasPoint(dialogPoint))
            {
                ExitArena();
            }

            return;
        }

        // 侧边栏滚轮滚动 + 按住滚动条拖动（三屏共用的逻辑在 SidebarScroll 里）
        if (_sidebar.HandleInput(@event))
        {
            return;
        }

        if (@event is not InputEventMouseButton mouseButton || mouseButton.ButtonIndex != MouseButton.Left || !mouseButton.Pressed)
        {
            return;
        }

        Vector2 point = mouseButton.Position;
        switch (_phase)
        {
            case Phase.Finished:
                if (_backRect.HasPoint(point))
                {
                    // 结算后“返回”回赌斗场入场页（选初级场的场景），不直接退回主界面（与 Python 原版一致）。
                    EntryRequested?.Invoke();
                }
                else if (_restartRect.HasPoint(point))
                {
                    StartArena();
                }

                return;
        }

        // 中途退出：任意未结束阶段都可以点，先暂停再弹确认框。
        if (_exitRect.HasPoint(point))
        {
            OpenExitDialog();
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
                    _sidebar.SelectBall();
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
                    _sidebar.SelectBall();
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
        DrawPanel();
        _sidebar.Mouse = GetLocalMousePosition();
        _sidebar.ContentHeight = SidebarDrawer.Draw(this, _session, _world, _selected, _sidebar);
        _sidebar.Clamp();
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

        // 返回 / 暂停 / 重开 / 中途退出
        bool finished = _phase == Phase.Finished;
        UiTheme.DrawButton(this, _backRect, "返回", UiTheme.ArenaBackButton, _hover == HoverTarget.Back, enabled: finished);
        // 暂停只在真正开打后可用：押注阶段红线必须继续走（与 Python 原版一致，BUG-02）。
        UiTheme.DrawButton(this, _pauseRect, _paused ? "继续" : "暂停", UiTheme.PauseButton, _hover == HoverTarget.Pause, enabled: _phase == Phase.Battle, active: _paused);
        if (!finished)
        {
            // 中途退出按钮：结算阶段不再显示（此时只能“返回”或“再来一次”）。
            UiTheme.DrawButton(this, _exitRect, "退出", UiTheme.ResetButton, _hover == HoverTarget.Exit, enabled: !_exitDialogOpen);
        }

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

        // 本场押注方：押注/战斗/场间结果阶段固定显示，避免玩家忘记自己押了哪边。
        if (!finished)
        {
            string betSideText = _selectedSide switch
            {
                "A" => "本场押注：A队",
                "B" => "本场押注：B队",
                _ => "本场押注：未选择",
            };
            Color betSideColor = _selectedSide is null ? Color.Color8(120, 110, 130) : UiTheme.TeamColor(_selectedSide);
            UiTheme.DrawText(this, betSideText, 20, betSideColor, 400, 682, centered: true);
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

        // 三场结算：只显示玩家自己的输赢场数（不展示 A/B 方谁赢、也不显示平局数量）。
        if (_phase == Phase.Finished)
        {
            int playerWins = 0;
            int playerLosses = 0;
            for (int i = 0; i < _roundWinners.Count && i < _roundBets.Count; i++)
            {
                if (_roundBets[i] is null || _roundWinners[i] is null)
                {
                    continue;
                }

                if (_roundBets[i] == _roundWinners[i])
                {
                    playerWins++;
                }
                else
                {
                    playerLosses++;
                }
            }

            string summary = $"你的战绩：{playerWins} 胜 {playerLosses} 负";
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

        _numbers.Draw(overlay);

        // 退出确认框是模态的：画完飘字后立刻画遮罩和对话框，并挡住后面的胜利大字/开始按钮。
        if (_exitDialogOpen)
        {
            DrawExitDialog(overlay);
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

    /// <summary>画退出确认框：全屏遮罩 + 居中对话框 + 取消/退出两个按钮。</summary>
    private void DrawExitDialog(DrawOverlay overlay)
    {
        overlay.DrawRect(new Rect2(0, 0, (float)GameSession.WindowWidth, (float)GameSession.WindowHeight), new Color(0, 0, 0, 0.45f));
        UiTheme.DrawRoundedRect(overlay, _exitDialogRect, Colors.White, Color.Color8(150, 90, 90), 2, 16);
        UiTheme.DrawText(overlay, "退出会失去你的押金", 26, Color.Color8(180, 40, 40), 400, 382, centered: true);
        UiTheme.DrawText(overlay, "已参与的场次会全部按押错结算", 18, Color.Color8(90, 80, 95), 400, 420, centered: true);
        UiTheme.DrawButton(overlay, _exitCancelRect, "取消", UiTheme.GrayButton, _hover == HoverTarget.ExitCancel);
        UiTheme.DrawButton(overlay, _exitConfirmRect, "退出", UiTheme.ResetButton, _hover == HoverTarget.ExitConfirm);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Keycode != Key.Escape)
        {
            return;
        }

        // 对话框打开时 ESC = 取消；结算后 ESC 直接回主界面；其余阶段 ESC 弹押金确认框。
        if (_exitDialogOpen)
        {
            CloseExitDialog(restorePause: true);
            return;
        }

        if (_phase == Phase.Finished)
        {
            ExitRequested?.Invoke();
            return;
        }

        OpenExitDialog();
    }
}
