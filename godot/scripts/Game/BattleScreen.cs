using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using BallGame.Core;
using BallGame.Domain;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 对战界面（对应 Python 原版普通界面）：上方 800×600 战斗区 + 左下 800×300 灰色操作面板 + 右侧 260 参战名单栏。
/// 画面样式按 Python 原版还原：白底黑墙、绿色血条、彩色按钮、开始/结局文字。
/// </summary>
public partial class BattleScreen : Control
{
    private const double FixedDt = 1.0 / 60.0;
    private const double VictoryDelay = 3.0;

    public event Action? BackRequested;
    public event Action? CreateRequested;
    public event Action? RopeRequested;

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
    private double _recordHintTimer;
    private double _timer;
    private double _accum;
    private double _victoryElapsed;
    private bool _victoryLogged;
    private BallState? _selected;
    private readonly List<FloatingNumber> _floats = new();
    private float _sidebarScroll;
    private float _sidebarContentHeight;
    private bool _sidebarDragging;
    private float _sidebarDragOffset;

    private Rect2 _pauseRect;
    private Rect2 _homeRect;
    private Rect2 _recordRect;
    private Rect2 _resetRect;
    private Rect2 _startRect;
    private Rect2 _createRopeRect;
    private Rect2 _createBlockRect;

    private enum HoverTarget
    {
        None,
        Pause,
        Home,
        Record,
        Reset,
        Start,
        CreateRope,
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
        _sidebarScroll = Math.Max(0f, scroll);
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
                QueueRedraw();
                return;
            }
        }
    }

    /// <summary>切换要显示的战斗（自定义模式点“开始战斗”后调用）。</summary>
    public void SetWorld(BattleWorld world)
    {
        _world = world;
        _started = false;
        _paused = false;
        _recording = false;
        _recordHintText = "";
        _recordHintTimer = 0;
        _timer = 0;
        _accum = 0;
        _victoryElapsed = 0;
        _victoryLogged = false;
        _selected = null;
        _floats.Clear();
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
        _createRopeRect = new Rect2(16, 780, 120, 44);
        _createBlockRect = new Rect2(16, 840, 120, 44);

        Vector2 startSize = UiTheme.Font.GetStringSize("开始游戏", HorizontalAlignment.Left, -1, 60);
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
        if (_recordHintTimer > 0)
        {
            _recordHintTimer -= delta;
        }

        if (_world is not null)
        {
            // 分出胜负后不立刻定格：继续模拟 VictoryDelay 秒，赛场保持运动，倒计时结束才冻结出字。
            bool frozen = _world.Victory is not null && _victoryElapsed >= VictoryDelay;
            if (_started && !_paused && !frozen)
            {
                _accum += delta;
                int steps = 0;
                while (_accum >= FixedDt && steps < 8 && !frozen)
                {
                    SnapshotAndStep();
                    _accum -= FixedDt;
                    _timer += FixedDt;
                    steps++;
                    frozen = _world.Victory is not null && _victoryElapsed >= VictoryDelay;
                }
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
                AddFloat("-" + (int)Math.Round(-delta), ball, UiTheme.DamageTextColor, (int)Math.Clamp(ball.HitboxWidth * 0.3, 20, 50));
            }
            else if (delta >= 0.05)
            {
                AddFloat("+" + (int)Math.Round(delta), ball, UiTheme.HealTextColor, (int)Math.Clamp(ball.HitboxWidth * 0.3, 20, 50));
            }
        }

        if (_selected is not null && !_selected.IsAlive)
        {
            _selected = null;
        }
    }

    private void AddFloat(string text, BallState ball, Color color, int fontSize)
    {
        // 同一个方块短时间连出多个数字时，左右错开一点，避免完全叠在一起（原版 DAMAGE_OFFSET_* 的做法）。
        int nearby = 0;
        foreach (FloatingNumber existing in _floats)
        {
            if (ReferenceEquals(existing.Ball, ball) && existing.Age < 0.6)
            {
                nearby++;
            }
        }

        int step = (nearby + 1) / 2;
        float offsetX = nearby == 0 ? 0f : (nearby % 2 == 1 ? 18f : -18f) * step;
        _floats.Add(new FloatingNumber
        {
            Text = text,
            Position = new Vector2((float)ball.CenterX + offsetX, (float)ball.Y - 10),
            Color = color,
            FontSize = fontSize,
            Ball = ball,
            OffsetX = offsetX,
        });
    }

    private void UpdateFloats(double delta)
    {
        for (int i = _floats.Count - 1; i >= 0; i--)
        {
            FloatingNumber number = _floats[i];
            number.Age += delta;
            // 飘字贴着方块走：方块还活着时每帧跟着它移动，死亡后停在最后位置继续上升淡出。
            if (number.Ball is not null && number.Ball.IsAlive)
            {
                number.Position = new Vector2((float)number.Ball.CenterX + number.OffsetX, (float)number.Ball.Y - 10);
            }

            if (number.Age > 1.5)
            {
                _floats.RemoveAt(i);
            }
        }
    }

    private void UpdateHover()
    {
        Vector2 mouse = GetLocalMousePosition();
        HoverTarget hover = HoverTarget.None;
        if (_world?.Victory is null && !_started && _startRect.HasPoint(mouse))
        {
            hover = HoverTarget.Start;
        }
        else if (_pauseRect.HasPoint(mouse))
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
        else if (!_started && _world?.Victory is null && _createRopeRect.HasPoint(mouse))
        {
            hover = HoverTarget.CreateRope;
        }
        else if (!_started && _world?.Victory is null && _createBlockRect.HasPoint(mouse))
        {
            hover = HoverTarget.CreateBlock;
        }

        _hover = hover;
    }

    public override void _GuiInput(InputEvent @event)
    {
        // 侧边栏滚轮滚动（Python 原版侧边栏支持滚轮）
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

        // 侧边栏滚动条：按住滑块拖动（help.md 承诺“拖右侧细滚动条”）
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
        if (_hover == HoverTarget.Start)
        {
            StartBattle();
        }
        else if (_pauseRect.HasPoint(point))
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
        else if (!_started && _world?.Victory is null && _createRopeRect.HasPoint(point))
        {
            // 「创建绳子」= 打开编辑器的绳子模式；「创建方块」= 打开普通的方块编辑界面。
            RopeRequested?.Invoke();
        }
        else if (!_started && _world?.Victory is null && _createBlockRect.HasPoint(point))
        {
            CreateRequested?.Invoke();
        }
        else if (point.Y < 600 && _started && _world is not null)
        {
            // Python 原版：点空地不清空选中，方便观战时一直盯着同一个方块看。
            BallState? picked = PickBall(point);
            if (picked is not null && !ReferenceEquals(picked, _selected))
            {
                _selected = picked;
                _sidebarScroll = 0f;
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
        string directory = Path.Combine(GameSession.DataDirectory, RecordText("BATTLE_RECORD_DIR_NAME", "作战记录"));
        (bool success, string message) = BattleRecorder.StartRecording(directory);
        if (success)
        {
            _recording = true;
            _recordHintText = "作战记录已创建：" + Path.GetFileName(message);
            GameLog.Write("[记录] 已创建作战记录：" + message);
        }
        else
        {
            _recordHintText = RecordText("BATTLE_RECORD_FAIL_TEXT", "记录创建失败") + "：" + message;
            GameLog.Write("[记录] 创建失败：" + message);
        }

        _recordHintTimer = RecordNumber("BATTLE_RECORD_HINT_SECONDS", 2.0);
    }

    /// <summary>已开始记录后再按：插入一次“第 N 次标记”。</summary>
    private void MarkRecording()
    {
        int count = BattleRecorder.Mark();
        if (count <= 0)
        {
            return;
        }

        _recordHintText = RecordText("BATTLE_RECORD_MARK_HINT_TEXT", "已经完成标记") + "（第 " + count + " 次）";
        _recordHintTimer = RecordNumber("BATTLE_RECORD_HINT_SECONDS", 2.0);
        GameLog.Write("[记录] 第 " + count + " 次标记，当前时间 " + UiTheme.FormatTimer(_timer));
    }

    /// <summary>读 config.json 里的中文常量（找不到就用 fallback，避免界面出现空白按钮）。</summary>
    private string RecordText(string name, string fallback)
    {
        if (_session.Data.Constants.TryGetValue(name, out JsonNode? node)
            && node is JsonValue value
            && value.TryGetValue(out string? text)
            && !string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        return fallback;
    }

    private double RecordNumber(string name, double fallback)
    {
        if (_session.Data.Constants.TryGetValue(name, out JsonNode? node)
            && node is JsonValue value
            && value.TryGetValue(out double number))
        {
            return number;
        }

        return fallback;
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
        _accum = 0;
        StartRecorder();
    }

    /// <summary>开打时让作战记录开始攒事件（按钮没按也先攒在内存里，按下时才建文件补写）。</summary>
    private void StartRecorder()
    {
        if (_world is null)
        {
            return;
        }

        BattleRecorder.Begin(_session.BuildRecordRoster(_world));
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
        _sidebarContentHeight = SidebarDrawer.Draw(this, _session, _world, _selected, _sidebarScroll);
        _sidebarScroll = Math.Clamp(_sidebarScroll, 0f, Math.Max(0f, _sidebarContentHeight - SidebarDrawer.ContentViewHeight));
    }

    private void DrawPanel()
    {
        // 面板灰色底
        DrawRect(new Rect2(0, 600, 800, 300), UiTheme.PanelBackground);

        // 暂停 / 主界面
        UiTheme.DrawButton(this, _pauseRect, _paused ? "继续" : "暂停", UiTheme.PauseButton, _hover == HoverTarget.Pause, active: _paused);
        UiTheme.DrawButton(this, _homeRect, "主界面", UiTheme.HomeButton, _hover == HoverTarget.Home);

        // 记录本次作战（战斗开始后出现；已记录时变成“标记当前时刻”）
        if (_started)
        {
            string recordText = _recording
                ? RecordText("BATTLE_RECORD_MARK_BUTTON_TEXT", "标记当前时刻")
                : RecordText("BATTLE_RECORD_BUTTON_TEXT", "记录本次作战");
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
        UiTheme.DrawButton(this, _createRopeRect, "创建绳子", UiTheme.CreateRopeButton, _hover == HoverTarget.CreateRope, enabled: canCreate);
        UiTheme.DrawButton(this, _createBlockRect, "创建方块", UiTheme.CreateBlockButton, _hover == HoverTarget.CreateBlock, enabled: canCreate);
        UiTheme.DrawButton(this, _resetRect, "重置", UiTheme.ResetButton, _hover == HoverTarget.Reset);

        // 底部提示（Python 原版在开始前显示操作提示）
        if (canCreate)
        {
            UiTheme.DrawText(this, "把图鉴方块拖进战场 = 加入阵容；把战场方块拖到面板 = 回收", 18, Color.Color8(60, 60, 90), 400, 726, centered: true);
        }
    }

    private void DrawOverlayContent(DrawOverlay overlay)
    {
        // 记录按钮的提示文字（“已经完成标记（第 N 次）”“作战记录已创建：…”等），显示几秒后自动消失。
        if (_recordHintTimer > 0 && !string.IsNullOrEmpty(_recordHintText))
        {
            UiTheme.DrawText(overlay, _recordHintText, 18, Color.Color8(60, 60, 90), 400, 676, centered: true);
        }

        // 伤害/回血飘字
        foreach (FloatingNumber number in _floats)
        {
            float alpha = number.Age <= 1.0 ? 1f : Math.Max(0f, 1f - (float)(number.Age - 1.0) * 2f);
            var color = new Color(number.Color.R, number.Color.G, number.Color.B, alpha);
            float y = number.Position.Y - (float)(number.Age * 48.0);
            UiTheme.DrawText(overlay, number.Text, number.FontSize, color, number.Position.X, y, centered: true);
        }

        if (_world is null)
        {
            return;
        }

        // 开始文字（未开始时显示在战场中央）
        if (!_started && _world.Victory is null)
        {
            Color color = _hover == HoverTarget.Start ? UiTheme.StartTextHoverColor : UiTheme.StartTextColor;
            UiTheme.DrawText(overlay, "开始游戏", 60, color, 400, 300, centered: true);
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

            UiTheme.DrawText(overlay, text, 60, color, 400, 300, centered: true, shadow: true);
            if (_victoryElapsed >= VictoryDelay)
            {
                UiTheme.DrawText(overlay, "点「重置」或「主界面」继续", 18, Color.Color8(90, 90, 90), 400, 360, centered: true);
            }
        }
    }
}
