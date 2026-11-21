using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BallGame.Core;
using BallGame.Domain;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 对战界面（对应 Python 原版普通界面）：上方 800×600 战斗区 + 左下 800×300 灰色操作面板 + 右侧 260 参战名单栏。
/// 画面样式按 Python 原版还原：白底黑墙、绿色血条、彩色按钮、开始/结局文字。
/// 界面文字与目录名不再从 config.json 读取（config.json 只放游戏数据）。
/// </summary>
public partial class BattleScreen : Control
{
    private const double FixedDt = BattleDriver.FixedDt;
    private const double VictoryDelay = 3.0;

    // 作战记录按钮/提示的界面文案（原先在 config.json 的 BATTLE_RECORD_* 常量里，按“界面设置不进 config”约定改放代码）。
    private const string RecordButtonText = "记录本次作战";
    private const string RecordMarkButtonText = "标记当前时刻";
    private const string RecordMarkHintText = "已经完成标记";
    private const string RecordFailText = "记录创建失败";
    private const string RecordDirectoryName = "作战记录";
    private const double RecordHintSeconds = 2.0;

    // 伤害/回血飘字参数（对应 Python 原版 config.py 的 DAMAGE_* / HEAL_*）：
    // 字号 = clamp(方块宽 × 0.3, 20, 50) → 再按「数值 ÷ 50」缩放 → 再夹回 20~50。
    private const double FloatFontSizeFactor = 0.3;
    private const double FloatFontSizeMin = 20.0;
    private const double FloatFontSizeMax = 50.0;
    private const double FloatFontSizeBase = 50.0;
    private const double FloatOffsetMin = 25.0;
    private const double FloatOffsetMax = 60.0;
    private const double FloatOffsetOpacity = 50.0 / 255.0;

    public event Action? BackRequested;
    public event Action? CreateRequested;

    private GameSession _session = null!;
    private BattleWorld? _world;
    private BattleView _view = null!;
    private DrawOverlay _overlay = null!;

    private bool _autoStart;
    private BattleWorld? _initialWorld;
    private bool _started;
    private bool _paused;
    private bool _recording;
    private string _recordHintText = "";
    private int _recordHintVersion;
    private double _timer;
    private readonly BattleDriver _driver = new();
    private double _victoryElapsed;
    private bool _victoryLogged;
    private BallState? _selected;
    private readonly List<FloatingNumber> _floats = new();
    private readonly SidebarScroll _sidebar = new();

    private Rect2 _pauseRect;
    private Rect2 _homeRect;
    private Rect2 _recordRect;
    private Rect2 _resetRect;
    private Rect2 _startRect;
    private Rect2 _createBlockRect;

    private enum HoverTarget
    {
        None,
        Pause,
        Home,
        Record,
        Reset,
        Start,
        CreateBlock,
    }

    private HoverTarget _hover;

    private sealed class FloatingNumber
    {
        public string Text = "";
        public Vector2 Position;
        public Color Color;
        public int FontSize = 30;
        public double Age;
        public BallState? Ball;
        public float OffsetX;
        public float OffsetY;
    }

    public void Setup(GameSession session, bool autoStart = true, BattleWorld? world = null)
    {
        _session = session;
        _autoStart = autoStart;
        _initialWorld = world;
    }

    public override void _Ready()
    {
        Size = new Vector2((float)GameSession.WindowWidth, (float)GameSession.WindowHeight);
        MouseFilter = MouseFilterEnum.Stop;

        BuildRects();

        _view = new BattleView();
        AddChild(_view);
        _view.TextureProvider = ResolveTexture;
        _view.StatusIconProvider = _session.StatusIconPath;
        _view.Position = Vector2.Zero;

        _overlay = new DrawOverlay { DrawAction = DrawOverlayContent };
        AddChild(_overlay);
        _overlay.Position = Vector2.Zero;

        _world = _initialWorld ?? _session.CreateBattleFromRoster(_autoStart);
        _view.SetWorld(_world);
        if (_autoStart && _world.Victory is null)
        {
            _world.StartBattle();
            _started = true;
            StartRecorder();
        }

        QueueRedraw();
    }

    /// <summary>截图验收专用：设置侧边栏的滚动位置，用来检查滚动条与标题栏固定效果。</summary>
    public void DebugSetSidebarScroll(float scroll)
    {
        _sidebar.Value = Math.Max(0f, scroll);
    }

    /// <summary>截图验收用：按名字选中一个方块，让侧边栏显示它的详情（包括标签行）。</summary>
    public void DebugSelectBall(string name)
    {
        if (_world is null)
        {
            return;
        }

        foreach (BallState ball in _world.Balls)
        {
            if (ball.Name == name)
            {
                _selected = ball;
                _sidebar.SelectBall();
                QueueRedraw();
                return;
            }
        }
    }

    /// <summary>
    /// 截图验收专用：模拟点一下详情卡里第一个可展开的条目（技能/特殊效果/buff 名字），
    /// 用来截图验证“点名字弹出说明框”是否正常。必须在界面画过至少一帧之后调用。
    /// </summary>
    public bool DebugClickFirstSidebarDetail()
    {
        if (_sidebar.DetailHits.Count == 0)
        {
            return false;
        }

        Rect2 hit = _sidebar.DetailHits[0].Rect;
        var click = new InputEventMouseButton
        {
            Position = hit.GetCenter(),
            ButtonIndex = MouseButton.Left,
            Pressed = true,
        };
        bool consumed = _sidebar.HandleInput(click);
        QueueRedraw();
        return consumed;
    }

    /// <summary>切换要显示的战斗（自定义模式点“开始战斗”后调用）。</summary>
    public void SetWorld(BattleWorld world)
    {
        _world = world;
        _started = false;
        _paused = false;
        _recording = false;
        _recordHintText = "";
        _recordHintVersion++;
        _timer = 0;
        _driver.Reset();
        _victoryElapsed = 0;
        _victoryLogged = false;
        _selected = null;
        _floats.Clear();
        _sidebar.ResetAll();
        if (IsInstanceValid(_view))
        {
            _view.SetWorld(world);
            _overlay?.Refresh();
        }

        QueueRedraw();
    }

    private void BuildRects()
    {
        _pauseRect = new Rect2(16, 616, 96, 44);
        _homeRect = new Rect2(124, 616, 96, 44);
        _recordRect = new Rect2(315, 616, 170, 44);
        _resetRect = new Rect2(688, 840, 96, 44);
        _createBlockRect = new Rect2(16, 840, 120, 44);

        // 原版「开始游戏」文字是加粗的（ptext bold=True），判定区也按加粗后的大小量。
        Vector2 startSize = UiTheme.FontBold.GetStringSize("开始游戏", HorizontalAlignment.Left, -1, 60);
        _startRect = new Rect2(400 - startSize.X * 0.5f - 10, 300 - startSize.Y * 0.5f - 10, startSize.X + 20, startSize.Y + 20);
    }

    private string? ResolveTexture(string blockId)
    {
        if (_session.Data.Blocks.TryGetValue(blockId, out BlockDef? def) && !string.IsNullOrEmpty(def.Texture))
        {
            string path = def.Texture;
            if (!path.Contains('/'))
            {
                path = "units/" + path;
            }

            return path;
        }

        return null;
    }

    public override void _Process(double delta)
    {
        if (_world is not null)
        {
            // 分出胜负后不立刻定格：继续模拟 VictoryDelay 秒，赛场保持运动，倒计时结束才冻结出字。
            bool frozen = _world.Victory is not null && _victoryElapsed >= VictoryDelay;
            if (_started && !_paused && !frozen)
            {
                _driver.Advance(delta, 1.0, 8, () =>
                {
                    SnapshotAndStep();
                    _timer += FixedDt;
                    frozen = _world.Victory is not null && _victoryElapsed >= VictoryDelay;
                    return !frozen;
                });
            }

            if (_world.Victory is not null && !_paused)
            {
                _victoryElapsed += delta;
            }

            // 倒计时结束、正式定格时写一次“战斗结束”日志（正常对局也要留档，与机制约定一致）。
            if (_world.Victory is not null && !_victoryLogged && _victoryElapsed >= VictoryDelay)
            {
                _victoryLogged = true;
                GameLog.WriteBattleEnd(_world.Victory);
                int alive = 0;
                foreach (BallState ball in _world.Balls)
                {
                    if (ball.IsAlive)
                    {
                        alive++;
                    }
                }

                GameLog.Write($"比赛用时：{UiTheme.FormatTimer(_timer)}，场上还剩 {alive} 个方块");
            }

            UpdateFloats(delta);
        }

        // 暂停 / 胜负定格时，替身召唤动画也一起冻结（纯视觉，跟着战斗节奏走）。
        _view.AnimationPaused = _paused || (_world is not null && _world.Victory is not null && _victoryElapsed >= VictoryDelay);
        UpdateHover();
        _view.Selected = _selected;
        _view.Refresh();
        _overlay.Refresh();
        QueueRedraw();
    }

    private void SnapshotAndStep()
    {
        BattleWorld world = _world!;
        var before = new Dictionary<BallState, double>();
        foreach (BallState ball in world.Balls)
        {
            if (ball.IsAlive)
            {
                before[ball] = ball.Hp;
            }
        }

        world.Step(FixedDt);
        BattleRecorder.Tick(FixedDt);

        foreach ((BallState ball, double hpBefore) in before)
        {
            double delta = ball.Hp - hpBefore;
            if (delta <= -0.05)
            {
                AddFloat("-" + FormatFloatValue(-delta), ball, UiTheme.DamageTextColor, -delta);
            }
            else if (delta >= 0.05)
            {
                AddFloat("+" + FormatFloatValue(delta), ball, UiTheme.HealTextColor, delta);
            }
        }

        if (_selected is not null && !_selected.IsAlive)
        {
            _selected = null;
        }
    }

    /// <summary>
    /// 数字文本（原版规则）：先把数值四舍五入到 2 位小数去掉浮点尾巴；是整数就显示整数，
    /// 是小数就显示实际小数位（例如 -20、-20.3）。
    /// </summary>
    private static string FormatFloatValue(double value)
    {
        double rounded = Math.Round(value, 2);
        return rounded.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>飘字不透明度（对应原版 DAMAGE_/HEAL_ 的 255 → 显示 1 秒 → 每秒减 510，总计 1.5 秒）。</summary>
    private static float FloatAlpha(double age)
        => age <= 1.0 ? 1f : Math.Max(0f, 1f - (float)(age - 1.0) * 2f);

    /// <summary>
    /// 新增一个伤害/回血飘字（原版 add_damage_number 的做法）：
    /// 字号按「方块宽 × 0.3 → 数值 ÷ 50 缩放 → 夹 20~50」算；
    /// 同一个方块上还有“很显眼”的旧数字（不透明度 ≥ 50/255）时，
    /// 新数字随机向左 / 向右 / 向下偏移 25~60 像素，避免完全盖住旧数字。
    /// </summary>
    private void AddFloat(string text, BallState ball, Color color, double amount)
    {
        double baseSize = Math.Clamp(ball.HitboxWidth * FloatFontSizeFactor, FloatFontSizeMin, FloatFontSizeMax);
        double scaled = baseSize * (amount / FloatFontSizeBase);
        int fontSize = (int)Math.Round(Math.Clamp(scaled, FloatFontSizeMin, FloatFontSizeMax));

        bool hasVisible = false;
        foreach (FloatingNumber existing in _floats)
        {
            if (ReferenceEquals(existing.Ball, ball) && FloatAlpha(existing.Age) >= (float)FloatOffsetOpacity)
            {
                hasVisible = true;
                break;
            }
        }

        float offsetX = 0f;
        float offsetY = 0f;
        if (hasVisible)
        {
            // 随机挑方向：左、右、下（和原版 random.choice([(-1,0),(1,0),(0,1)]) 一致）。
            int direction = Random.Shared.Next(3);
            float distance = (float)(FloatOffsetMin + Random.Shared.NextDouble() * (FloatOffsetMax - FloatOffsetMin));
            if (direction == 0)
            {
                offsetX = -distance;
            }
            else if (direction == 1)
            {
                offsetX = distance;
            }
            else
            {
                offsetY = distance;
            }
        }

        _floats.Add(new FloatingNumber
        {
            Text = text,
            Position = new Vector2((float)ball.CenterX + offsetX, (float)ball.CenterY + offsetY),
            Color = color,
            FontSize = fontSize,
            Ball = ball,
            OffsetX = offsetX,
            OffsetY = offsetY,
        });
    }

    private void UpdateFloats(double delta)
    {
        for (int i = _floats.Count - 1; i >= 0; i--)
        {
            FloatingNumber number = _floats[i];
            number.Age += delta;
            // 飘字贴着方块中心走：方块还活着时每帧跟着它移动，死亡后停在最后位置继续上升淡出。
            if (number.Ball is not null && number.Ball.IsAlive)
            {
                number.Position = new Vector2(
                    (float)number.Ball.CenterX + number.OffsetX,
                    (float)number.Ball.CenterY + number.OffsetY);
            }

            if (FloatAlpha(number.Age) <= 0f)
            {
                _floats.RemoveAt(i);
            }
        }
    }

    /// <summary>结局文字是否已经出现（赛场完全定格）。</summary>
    private bool EndingShown => _world is not null && _world.Victory is not null && _victoryElapsed >= VictoryDelay;

    /// <summary>
    /// 暂停按钮现在能不能点（Python 原版规则）：已点「开始游戏」、且结局文字还没出现时才可点；
    /// 开局前、彻底打完后按钮都是灰色不可点，点了没反应。
    /// </summary>
    private bool PauseButtonEnabled => _started && !EndingShown;

    private void UpdateHover()
    {
        Vector2 mouse = GetLocalMousePosition();
        HoverTarget hover = HoverTarget.None;
        if (_world?.Victory is null && !_started && _startRect.HasPoint(mouse))
        {
            hover = HoverTarget.Start;
        }
        else if (PauseButtonEnabled && _pauseRect.HasPoint(mouse))
        {
            hover = HoverTarget.Pause;
        }
        else if (_homeRect.HasPoint(mouse))
        {
            hover = HoverTarget.Home;
        }
        else if (_started && _recordRect.HasPoint(mouse))
        {
            hover = HoverTarget.Record;
        }
        else if (_resetRect.HasPoint(mouse))
        {
            hover = HoverTarget.Reset;
        }
        else if (!_started && _world?.Victory is null && _createBlockRect.HasPoint(mouse))
        {
            hover = HoverTarget.CreateBlock;
        }

        _hover = hover;
    }

    public override void _GuiInput(InputEvent @event)
    {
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
        if (_hover == HoverTarget.Start)
        {
            StartBattle();
        }
        else if (PauseButtonEnabled && _pauseRect.HasPoint(point))
        {
            _paused = !_paused;
        }
        else if (_homeRect.HasPoint(point))
        {
            BackRequested?.Invoke();
        }
        else if (_started && _recordRect.HasPoint(point))
        {
            HandleRecordClick();
        }
        else if (_resetRect.HasPoint(point))
        {
            ResetBattle();
        }
        else if (!_started && _world?.Victory is null && _createBlockRect.HasPoint(point))
        {
            // 「创建方块」= 打开编辑器；编辑器面板里再选「创建方块」或「创建绳子」。
            CreateRequested?.Invoke();
        }
        else if (point.Y < 600 && _world is not null)
        {
            // Python 原版：点空地不清空选中，方便观战时一直盯着同一个方块看。
            BallState? picked = PickBall(point);
            if (picked is not null && !ReferenceEquals(picked, _selected))
            {
                _selected = picked;
                _sidebar.SelectBall();
            }
        }
    }

    private void HandleRecordClick()
    {
        if (!BattleRecorder.HasBattle)
        {
            return;
        }

        if (_recording)
        {
            MarkRecording();
        }
        else
        {
            StartRecordingFlow();
        }
    }

    /// <summary>按下「记录本次作战」：建 .md 文件，把比赛开始以来缓存的事件补写进去。</summary>
    private void StartRecordingFlow()
    {
        string directory = Path.Combine(GameSession.DataDirectory, RecordDirectoryName);
        (bool success, string message) = BattleRecorder.StartRecording(directory);
        if (success)
        {
            _recording = true;
            // 按用户决定：创建成功后不在底部提示文件名，路径只写进运行日志。
            ClearRecordHint();
            GameLog.Write("[记录] 已创建作战记录：" + message);
        }
        else
        {
            ShowRecordHint(RecordFailText + "：" + message);
            GameLog.Write("[记录] 创建失败：" + message);
        }
    }

    /// <summary>已开始记录后再按：插入一次“第 N 次标记”。</summary>
    private void MarkRecording()
    {
        int count = BattleRecorder.Mark();
        if (count <= 0)
        {
            return;
        }

        ShowRecordHint(RecordMarkHintText + "（第 " + count + " 次）");
        GameLog.Write("[记录] 第 " + count + " 次标记，当前时间 " + UiTheme.FormatTimer(_timer));
    }

    /// <summary>
    /// 显示底部记录提示，过 RecordHintSeconds 秒自动消失。
    /// 计时交给引擎的 SceneTreeTimer，不再在 _Process 里手写倒计时；
    /// 版本号防止旧计时器把新提示清掉。
    /// </summary>
    private void ShowRecordHint(string text)
    {
        _recordHintText = text;
        int version = ++_recordHintVersion;
        SceneTreeTimer timer = GetTree().CreateTimer(RecordHintSeconds, processAlways: true);
        timer.Timeout += () =>
        {
            if (!IsInstanceValid(this) || version != _recordHintVersion)
            {
                return;
            }

            _recordHintText = "";
            QueueRedraw();
        };
    }

    /// <summary>立刻清掉记录提示，并让还没触发的旧计时器失效。</summary>
    private void ClearRecordHint()
    {
        _recordHintText = "";
        _recordHintVersion++;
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
            if (ball.IsAlive && new Rect2((float)ball.X, (float)ball.Y, (float)ball.HitboxWidth, (float)ball.HitboxHeight).HasPoint(point))
            {
                return ball;
            }
        }

        return null;
    }

    private void StartBattle()
    {
        if (_world is null || _started || _world.Victory is not null)
        {
            return;
        }

        _world.StartBattle();
        _started = true;
        _paused = false;
        _victoryElapsed = 0;
        _victoryLogged = false;
        _timer = 0;
        _driver.Reset();
        StartRecorder();
    }

    /// <summary>开打时让作战记录开始攒事件（按钮没按也先攒在内存里，按下时才建文件补写）。</summary>
    private void StartRecorder()
    {
        if (_world is null)
        {
            return;
        }

        BattleRecorder.Begin(_session.BuildRecordRoster(_world), _world.Seed);
    }

    private void ResetBattle()
    {
        BattleRecorder.End("整局重置");
        _world = _session.CreateBattleFromRoster(false);
        SetWorld(_world);
    }

    public override void _Draw()
    {
        DrawPanel();
        _sidebar.Mouse = GetLocalMousePosition();
        _sidebar.ContentHeight = SidebarDrawer.Draw(this, _session, _world, _selected, _sidebar);
        _sidebar.Clamp();
    }

    private void DrawPanel()
    {
        // 面板灰色底
        DrawRect(new Rect2(0, 600, 800, 300), UiTheme.PanelBackground);

        // 暂停 / 主界面（开局前和打完后暂停按钮灰色不可点，与 Python 原版一致）
        UiTheme.DrawButton(this, _pauseRect, _paused ? "继续" : "暂停", UiTheme.PauseButton, _hover == HoverTarget.Pause, enabled: PauseButtonEnabled, active: _paused);
        UiTheme.DrawButton(this, _homeRect, "主界面", UiTheme.HomeButton, _hover == HoverTarget.Home);

        // 记录本次作战（战斗开始后出现；已记录时变成“标记当前时刻”）
        if (_started)
        {
            string recordText = _recording ? RecordMarkButtonText : RecordButtonText;
            UiTheme.DrawButton(this, _recordRect, recordText, UiTheme.RecordButton, _hover == HoverTarget.Record, active: _recording);
        }

        // 计时器
        string timerText = UiTheme.FormatTimer(_timer);
        Vector2 timerSize = UiTheme.Font.GetStringSize(timerText, HorizontalAlignment.Left, -1, 30);
        float boxWidth = timerSize.X + 20;
        var timerBox = new Rect2(800 - 16 - boxWidth, 616, boxWidth, 44);
        DrawRect(timerBox, UiTheme.TimerBackground);
        UiTheme.DrawTextInRect(this, timerText, 30, UiTheme.TimerText, timerBox);

        bool canCreate = !_started && _world?.Victory is null;
        UiTheme.DrawButton(this, _createBlockRect, "创建方块", UiTheme.CreateBlockButton, _hover == HoverTarget.CreateBlock, enabled: canCreate);
        UiTheme.DrawButton(this, _resetRect, "重置", UiTheme.ResetButton, _hover == HoverTarget.Reset);
    }

    private void DrawOverlayContent(DrawOverlay overlay)
    {
        // 记录按钮的提示文字（“已经完成标记（第 N 次）”“作战记录已创建：…”等），显示几秒后自动消失。
        if (_recordHintText.Length > 0)
        {
            UiTheme.DrawText(overlay, _recordHintText, 18, Color.Color8(60, 60, 90), 400, 676, centered: true);
        }

        // 伤害/回血飘字：原版带小数、字号随数值变化、加粗、文字中心对齐（不是左上角）。
        foreach (FloatingNumber number in _floats)
        {
            float alpha = FloatAlpha(number.Age);
            var color = new Color(number.Color.R, number.Color.G, number.Color.B, alpha);
            float y = number.Position.Y - (float)(number.Age * 48.0);
            UiTheme.DrawTextCentered(overlay, number.Text, number.FontSize, color, number.Position.X, y, bold: true);
        }

        if (_world is null)
        {
            return;
        }

        // 开始文字（未开始时显示在战场中央；原版加粗、无阴影、按文字中心定位）
        if (!_started && _world.Victory is null)
        {
            Color color = _hover == HoverTarget.Start ? UiTheme.StartTextHoverColor : UiTheme.StartTextColor;
            UiTheme.DrawTextCentered(overlay, "开始游戏", 60, color, 400, 300, bold: true);
            return;
        }

        // 结局文字：分出胜负后先让赛场继续动 3 秒，倒计时结束才定格出字。
        if (_world.Victory is not null && _victoryElapsed >= VictoryDelay)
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

            // 原版胜利文字：整窗中心（战斗区居中的横坐标 400，窗口高 900 的一半 450）、字号 60、带阴影。
            UiTheme.DrawTextCentered(overlay, text, 60, color, 400, 450, shadow: true);
            if (_victoryElapsed >= VictoryDelay)
            {
                UiTheme.DrawText(overlay, "点「重置」或「主界面」继续", 18, Color.Color8(90, 90, 90), 400, 510, centered: true);
            }
        }
    }
}
