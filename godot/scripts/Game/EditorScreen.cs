using System;
using System.Collections.Generic;
using System.Linq;
using BallGame.Core;
using BallGame.Domain;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 自定义模式（对应 Python 原版编辑器）：上方战斗区可拖拽摆阵，下方灰色面板是 8 个图鉴格子，
/// 把图鉴格子拖进战场 = 加入阵容；把战场方块拖到面板 = 回收。点战场中央“开始游戏”进入对战。
/// </summary>
public partial class EditorScreen : Control
{
    private const float WallThickness = 16f;
    private const float TileSize = 88f;
    private const float TileGap = 12f;
    private const float TileLeft = 8f;
    private const float TileTop = 668f;

    public event Action? BackRequested;
    public event Action? HomeRequested;
    public event Action<BattleWorld>? StartBattleRequested;

    private GameSession _session = null!;
    private BattleWorld _world = null!;
    private BattleView _view = null!;
    private DrawOverlay _overlay = null!;

    private readonly List<string> _paletteBlockIds = new();
    private readonly List<Rect2> _paletteRects = new();
    private readonly Dictionary<BallState, RosterEntry> _ballEntries = new();
    private readonly Dictionary<string, BallState> _byName = new(StringComparer.Ordinal);

    private Rect2 _backRect;
    private Rect2 _homeRect;
    private Rect2 _startRect;
    private Rect2 _rosterRect;
    private Rect2 _ropeOpenRect;
    private RosterEditor? _rosterEditor;

    // 绳子编辑器状态：绳子模式下，面板换成“选绳子→依次点两个方块”的界面。
    private readonly List<string> _ropeIds = new();
    private readonly List<Rect2> _ropeTileRects = new();
    private bool _ropeMode;
    private string? _ropeTypeId;
    private BallState? _ropeFirstBall;
    private string _ropeMessage = "";
    private double _ropeMessageTimer;

    private bool _draggingBlock;
    private bool _draggingBall;
    private string _dragBlockId = "";
    private BallState? _dragBall;
    private float _sidebarScroll;
    private float _sidebarContentHeight;
    private bool _sidebarDragging;
    private float _sidebarDragOffset;
    private Vector2 _dragOffset;

    public void Setup(GameSession session)
    {
        _session = session;
    }

    public override void _Ready()
    {
        Size = new Vector2((float)GameSession.WindowWidth, (float)GameSession.WindowHeight);
        MouseFilter = MouseFilterEnum.Stop;

        _view = new BattleView();
        AddChild(_view);
        _view.TextureProvider = ResolveTexture;

        _overlay = new DrawOverlay { DrawAction = DrawOverlayContent };
        AddChild(_overlay);
        _overlay.Position = Vector2.Zero;

        BuildPalette();
        BuildRopeTiles();
        BuildRects();
        RebuildWorld();

        // 参战名单行编辑器：盖在下方灰色面板上，默认隐藏；点「编辑名单」打开。
        _rosterEditor = new RosterEditor();
        AddChild(_rosterEditor);
        _rosterEditor.Setup(_session, OnRosterChanged);
        _rosterEditor.Visible = false;

        QueueRedraw();
    }

    /// <summary>名单被行编辑改过之后：按最新名单重建预览世界，并刷新画面。</summary>
    private void OnRosterChanged()
    {
        RebuildWorld();
        _view.Refresh();
        QueueRedraw();
    }

    private void BuildPalette()
    {
        // 先按 Python 原版的习惯顺序排，再把图鉴里其余方块追加在后面（ED-03：不再硬编码死 8 个 id）。
        string[] preferred =
        {
            "block_1", "block_guard", "bazi", "block_ice",
            "block_fire", "block_electrode", "block_positive", "block_negative",
        };
        foreach (string id in preferred)
        {
            if (_session.Data.Blocks.ContainsKey(id) && !_paletteBlockIds.Contains(id))
            {
                _paletteBlockIds.Add(id);
            }
        }

        foreach (string id in _session.Data.Blocks.Keys)
        {
            if (!_paletteBlockIds.Contains(id))
            {
                _paletteBlockIds.Add(id);
            }
        }

        BuildPaletteRects();
    }

    /// <summary>
    /// 按图鉴数量排一格一行：默认 88 像素，方块多了就整体缩小，保证都能塞进 800 宽的面板
    /// （对应 Python 原版按可用宽度自动分格）。
    /// </summary>
    private void BuildPaletteRects()
    {
        _paletteRects.Clear();
        int count = _paletteBlockIds.Count;
        if (count == 0)
        {
            return;
        }

        const float sideMargin = 8f;
        float available = 800f - sideMargin * 2f;
        float slot = Math.Min(TileSize, (available - (count - 1) * TileGap) / count);
        slot = Math.Max(40f, slot);
        float totalWidth = count * slot + (count - 1) * TileGap;
        float startX = (800f - totalWidth) * 0.5f;
        float top = TileTop + (TileSize - slot) * 0.5f;
        for (int i = 0; i < count; i++)
        {
            _paletteRects.Add(new Rect2(startX + i * (slot + TileGap), top, slot, slot));
        }
    }

    /// <summary>绳子模式的面板格子：每种绳子一格（默认绳子0 / 默认绳子1 / 导线）。</summary>
    private void BuildRopeTiles()
    {
        _ropeIds.Clear();
        foreach (string ropeId in _session.Rules.RopeDefs.Keys)
        {
            _ropeIds.Add(ropeId);
        }

        _ropeTileRects.Clear();
        for (int i = 0; i < _ropeIds.Count; i++)
        {
            _ropeTileRects.Add(new Rect2(8 + i * 100, 668, 88, 88));
        }
    }

    private void BuildRects()
    {
        _backRect = new Rect2(16, 616, 96, 40);
        _homeRect = new Rect2(124, 616, 96, 44);
        _rosterRect = new Rect2(240, 616, 110, 44);
        _ropeOpenRect = new Rect2(358, 616, 110, 44);
        Vector2 startSize = UiTheme.Font.GetStringSize("开始游戏", HorizontalAlignment.Left, -1, 60);
        _startRect = new Rect2(400 - startSize.X * 0.5f - 10, 300 - startSize.Y * 0.5f - 10, startSize.X + 20, startSize.Y + 20);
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

    /// <summary>按当前参战名单重建预览世界，并记录“方块 → 名单行”映射，供拖拽用。</summary>
    private void RebuildWorld()
    {
        _world = _session.CreateWorld();
        _ballEntries.Clear();
        _byName.Clear();

        foreach (RosterEntry entry in _session.Roster)
        {
            int before = _world.Balls.Count;
            BallState spawned = _session.SpawnBlock(_world, entry.BlockId, entry.X, entry.Y, entry.DisplayName, entry.Team);
            for (int i = before; i < _world.Balls.Count; i++)
            {
                BallState ball = _world.Balls[i];
                _ballEntries[ball] = entry;
                if (!_byName.ContainsKey(entry.DisplayName))
                {
                    _byName[entry.DisplayName] = ball;
                }
            }
        }

        foreach ((string ropeId, string nameA, string nameB) in _session.DefaultRopes)
        {
            if (_byName.TryGetValue(nameA, out BallState? a) && _byName.TryGetValue(nameB, out BallState? b))
            {
                _world.CreateRope(ropeId, a, b);
            }
        }

        _view.SetWorld(_world);
    }

    private void AddBlock(string blockId, Vector2 dropPoint)
    {
        // 夹取和居中都按方块真实碰撞箱算（圆：直径 2×尺寸；方：边长），
        // 否则靶子这种大尺寸方块会被 50 像素写死的边界卡到墙外（ED-06）。
        double hitbox = 50;
        if (_session.Data.Blocks.TryGetValue(blockId, out BlockDef? def))
        {
            hitbox = def.HitboxType.Equals("circle", StringComparison.OrdinalIgnoreCase) ? def.Size * 2 : def.Size;
        }

        double x = Math.Clamp(dropPoint.X - hitbox / 2, WallThickness, 800 - WallThickness - hitbox);
        double y = Math.Clamp(dropPoint.Y - hitbox / 2, WallThickness, 600 - WallThickness - hitbox);
        string displayName = MakeDisplayName(blockId);
        // 拖进战场只决定位置，不自动分 A/B 队：新方块默认「无阵营」（Python 旧版行为），
        // 要分队请点「编辑名单」逐行改。
        string? team = null;
        _session.Roster.Add(new RosterEntry { DisplayName = displayName, X = x, Y = y, BlockId = blockId, Team = team });
        RebuildWorld();
    }

    private string MakeDisplayName(string blockId)
    {
        string baseName = _session.BlockDisplayName(blockId);
        int index = 1;
        while (_session.Roster.Any(entry => entry.DisplayName == baseName + index))
        {
            index++;
        }

        return baseName + index;
    }

    private void RemoveEntry(RosterEntry entry)
    {
        _session.Roster.Remove(entry);
        _session.DefaultRopes.RemoveAll(rope => rope.NameA == entry.DisplayName || rope.NameB == entry.DisplayName);
        RebuildWorld();
    }

    private void MoveEntry(BallState ball, Vector2 position)
    {
        if (!_ballEntries.TryGetValue(ball, out RosterEntry? entry))
        {
            return;
        }

        double x = Math.Clamp(position.X - _dragOffset.X, WallThickness, 800 - WallThickness - ball.HitboxWidth);
        double y = Math.Clamp(position.Y - _dragOffset.Y, WallThickness, 600 - WallThickness - ball.HitboxHeight);
        entry.X = x;
        entry.Y = y;
        ball.X = x;
        ball.Y = y;
    }

    public override void _Process(double delta)
    {
        if (_draggingBall && _dragBall is not null)
        {
            MoveEntry(_dragBall, GetLocalMousePosition());
            _view.Refresh();
        }

        if (_ropeMessageTimer > 0)
        {
            _ropeMessageTimer = Math.Max(0, _ropeMessageTimer - delta);
        }

        _overlay.Refresh();
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawPanel();
        if (!_ropeMode)
        {
            DrawPalette();
        }

        _sidebarContentHeight = SidebarDrawer.Draw(this, _session, _world, null, _sidebarScroll);
        _sidebarScroll = Math.Clamp(_sidebarScroll, 0f, Math.Max(0f, _sidebarContentHeight - SidebarDrawer.ContentViewHeight));
    }

    private void DrawPanel()
    {
        DrawRect(new Rect2(0, 600, 800, 300), UiTheme.PanelBackground);
        if (_ropeMode)
        {
            DrawRopePanel();
            return;
        }

        UiTheme.DrawButton(this, _backRect, "返回", UiTheme.EditorBackButton, _backRect.HasPoint(GetLocalMousePosition()));
        UiTheme.DrawButton(this, _homeRect, "主界面", UiTheme.HomeButton, _homeRect.HasPoint(GetLocalMousePosition()));
        if (_rosterEditor is not null && !_rosterEditor.Visible)
        {
            UiTheme.DrawButton(this, _rosterRect, "编辑名单", UiTheme.EditorListButton, _rosterRect.HasPoint(GetLocalMousePosition()));
            UiTheme.DrawButton(this, _ropeOpenRect, "创建绳子", UiTheme.EditorRopeButton, _ropeOpenRect.HasPoint(GetLocalMousePosition()));
        }

        UiTheme.DrawTextBold(this, "拖图鉴进战场=加入；拖战场方块回面板=回收；点「编辑名单」逐行改名字/方块/队伍/坐标", 16, Color.Color8(60, 60, 90), 400, 880, centered: true);
    }

    /// <summary>绳子模式的面板：返回按钮、可选绳子格子、当前阶段提示、以及几秒后消失的红字提示。</summary>
    private void DrawRopePanel()
    {
        Vector2 mouse = GetLocalMousePosition();
        UiTheme.DrawButton(this, _backRect, "返回", UiTheme.EditorBackButton, _backRect.HasPoint(mouse));
        UiTheme.DrawTextBold(this, "点击一种绳子，再依次点击 2 个方块连接（阵营不同的连不了）", 16, Color.Color8(60, 60, 90), 400, 636, centered: true);

        for (int i = 0; i < _ropeIds.Count; i++)
        {
            string ropeId = _ropeIds[i];
            Rect2 rect = _ropeTileRects[i];
            bool selected = _ropeTypeId == ropeId;
            bool hovered = rect.HasPoint(mouse);
            Color fill = selected
                ? Color.Color8(255, 214, 120)
                : (hovered ? Color.Color8(240, 236, 220) : Color.Color8(252, 250, 242));
            Color border = selected ? Color.Color8(210, 140, 20) : Color.Color8(150, 150, 150);
            UiTheme.DrawRoundedRect(this, rect, fill, border, 2);

            // 绳子小预览：一条横线示意“绳子”。
            DrawLine(
                new Vector2(rect.Position.X + 12, rect.Position.Y + rect.Size.Y * 0.38f),
                new Vector2(rect.Position.X + rect.Size.X - 12, rect.Position.Y + rect.Size.Y * 0.38f),
                Color.Color8(160, 110, 60),
                3.0f);

            UiTheme.DrawTextInRect(this, _session.Rules.RopeDefs[ropeId].DisplayName, 14, Color.Color8(60, 60, 60), new Rect2(rect.Position.X, rect.Position.Y + 52, rect.Size.X, 30));
        }

        string hint;
        if (_ropeTypeId is null)
        {
            hint = "请点击选择一种绳子";
        }
        else if (_ropeFirstBall is null)
        {
            hint = "正在连接：请点击第 1 个方块";
        }
        else
        {
            hint = "正在连接：请点击第 2 个方块（阵营要相同，无阵营方块不限）";
        }

        UiTheme.DrawTextBold(this, hint, 18, Color.Color8(60, 60, 100), 400, 800, centered: true);
        if (_ropeMessageTimer > 0 && _ropeMessage.Length > 0)
        {
            UiTheme.DrawTextBold(this, _ropeMessage, 18, Color.Color8(200, 40, 40), 400, 850, centered: true);
        }
    }

    private void DrawPalette()
    {
        for (int i = 0; i < _paletteBlockIds.Count; i++)
        {
            string blockId = _paletteBlockIds[i];
            Rect2 rect = _paletteRects[i];

            // 和 Python 原版一致：槽位只用来对齐，格子背景完全透明，
            // 方块贴图按它自己的真实尺寸画在槽位正中，不再撑满整个槽位。
            if (_draggingBlock && blockId == _dragBlockId)
            {
                continue; // 正在拖走的格子先不画
            }

            float displaySize = GetDisplaySize(blockId, rect.Size.X);
            var textureRect = new Rect2(
                rect.Position.X + (rect.Size.X - displaySize) * 0.5f,
                rect.Position.Y + (rect.Size.Y - displaySize) * 0.5f,
                displaySize,
                displaySize);
            Texture2D? texture = UiTheme.LoadTexture(ResolveTexture(blockId) ?? "");
            if (texture is not null)
            {
                DrawTextureRect(texture, textureRect, false);
            }
            else
            {
                DrawRect(textureRect, Color.Color8(60, 60, 66));
            }

            // 图鉴小字改为中文显示名（英文 id 会互相重叠、玩家也看不懂）。
            UiTheme.DrawTextBold(this, _session.BlockDisplayName(blockId), 16, Color.Color8(70, 70, 70), rect.Position.X + rect.Size.X * 0.5f, rect.Position.Y + rect.Size.Y + 12, centered: true);
        }
    }

    /// <summary>图鉴里画多大：取方块真实尺寸，但不能超过槽位（对应 Python 的 min(size, slot_px)）。</summary>
    private float GetDisplaySize(string blockId, float slotSize)
    {
        float size = slotSize;
        if (_session.Data.Blocks.TryGetValue(blockId, out BlockDef? def))
        {
            size = Math.Min((float)def.Size, slotSize);
        }

        return Math.Max(16.0f, size);
    }

    private void DrawOverlayContent(DrawOverlay overlay)
    {
        // 开始游戏文字：名单为空时变灰，并提示先拖方块（避免开出一场没有方块的比赛）。
        bool canStart = _session.Roster.Count > 0;
        UiTheme.DrawText(overlay, "开始游戏", 60, canStart ? UiTheme.StartTextColor : Color.Color8(150, 150, 150), 400, 300, centered: true);
        if (!canStart)
        {
            UiTheme.DrawText(overlay, "参战名单是空的：先从下方图鉴拖一个方块进战场", 20, Color.Color8(200, 60, 60), 400, 362, centered: true);
        }

        // 从图鉴拖拽时的半透明幽灵（按方块真实尺寸，和原版一致）
        if (_draggingBlock)
        {
            Texture2D? texture = UiTheme.LoadTexture(ResolveTexture(_dragBlockId) ?? "");
            Vector2 mouse = GetLocalMousePosition();
            float slot = TileSize;
            int paletteIndex = _paletteBlockIds.IndexOf(_dragBlockId);
            if (paletteIndex >= 0 && paletteIndex < _paletteRects.Count)
            {
                slot = _paletteRects[paletteIndex].Size.X;
            }

            float displaySize = GetDisplaySize(_dragBlockId, slot);
            var rect = new Rect2(mouse.X - displaySize * 0.5f, mouse.Y - displaySize * 0.5f, displaySize, displaySize);
            if (texture is not null)
            {
                overlay.DrawTextureRect(texture, rect, false, new Color(1f, 1f, 1f, 0.65f));
            }
            else
            {
                overlay.DrawRect(rect, new Color(0.3f, 0.3f, 0.35f, 0.65f));
            }
        }

        // 绳子模式：已经选中第 1 个方块 → 给它画黄色选中框，提示接下来点第 2 个。
        if (_ropeMode && _ropeFirstBall is not null)
        {
            var ring = new Rect2(
                (float)_ropeFirstBall.X - 3, (float)_ropeFirstBall.Y - 3,
                (float)_ropeFirstBall.HitboxWidth + 6, (float)_ropeFirstBall.HitboxHeight + 6);
            Color yellow = Color.Color8(255, 200, 0);
            overlay.DrawLine(ring.Position, new Vector2(ring.End.X, ring.Position.Y), yellow, 3.0f);
            overlay.DrawLine(new Vector2(ring.End.X, ring.Position.Y), ring.End, yellow, 3.0f);
            overlay.DrawLine(ring.End, new Vector2(ring.Position.X, ring.End.Y), yellow, 3.0f);
            overlay.DrawLine(new Vector2(ring.Position.X, ring.End.Y), ring.Position, yellow, 3.0f);
        }
    }

    /// <summary>名单为空时不允许开始对战（原版会开出一场没有方块的比赛）。</summary>
    private void TryStartBattle()
    {
        if (_session.Roster.Count == 0)
        {
            QueueRedraw();
            return;
        }

        StartBattleRequested?.Invoke(_session.CreateBattleFromRoster(false));
    }

    /// <summary>自测用：调用一次开始按钮逻辑，返回是否真的发出了开始请求（用于验证空名单拦截）。</summary>
    public bool DebugTryStartBattle()
    {
        bool fired = false;
        Action<BattleWorld> handler = _ => fired = true;
        StartBattleRequested += handler;
        TryStartBattle();
        StartBattleRequested -= handler;
        return fired;
    }

    /// <summary>
    /// 编队快捷键（对应 Python 原版编辑器）：鼠标放到某个方块上，
    /// 按 A/B/C/D → 把它编入对应队伍；按 Q → 让它离开队伍。
    /// 电极正/负极方块成对处理（一起进 / 一起出），并把结果写回参战名单。
    /// </summary>
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        // 绳子模式和名单行编辑面板打开时，编队快捷键不生效。
        if (_ropeMode || (_rosterEditor is not null && _rosterEditor.Visible) || _draggingBlock || _draggingBall)
        {
            return;
        }

        string? team = key.Keycode switch
        {
            Key.A => "A",
            Key.B => "B",
            Key.C => "C",
            Key.D => "D",
            _ => null,
        };

        if (team is null && key.Keycode != Key.Q)
        {
            return;
        }

        BallState? ball = FindBallAt(GetLocalMousePosition());
        if (ball is null)
        {
            return;
        }

        if (TryAssignTeam(ball, team))
        {
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>把某个方块编入队伍（null = 离队）；电极对一起处理，并把结果写回参战名单。</summary>
    private bool TryAssignTeam(BallState ball, string? team)
    {
        string ballName = ball.Name;
        if (ball.ElectrodePartner is not null)
        {
            // 一对方块必须一起加入同一个队伍 / 一起离队（与 Python 原版一致）。
            PoleSystem.ApplyTeamToElectrodePair(_world, ball, team);
        }
        else
        {
            ball.Team = team;
        }

        // 编队结果写回参战名单，否则下一次重建预览世界时会被旧数据覆盖。
        if (!_ballEntries.TryGetValue(ball, out RosterEntry? entry))
        {
            return false;
        }

        entry.Team = team;
        RebuildWorld();
        QueueRedraw();
        GameLog.Write(team is null ? $"编队：{ballName} 离开队伍" : $"编队：{ballName} 加入 {team} 队");
        return true;
    }

    /// <summary>自测用：给预览世界里第一个方块编队 / 离队，返回是否成功（验证快捷键逻辑）。</summary>
    public bool DebugAssignFirstBallTeam(string? team)
    {
        if (_world.Balls.Count == 0)
        {
            return false;
        }

        return TryAssignTeam(_world.Balls[0], team);
    }

    /// <summary>找鼠标下的战场方块（编辑器的战场在 y&lt;600 区域）。</summary>
    private BallState? FindBallAt(Vector2 point)
    {
        if (point.Y >= 600)
        {
            return null;
        }

        for (int i = _world.Balls.Count - 1; i >= 0; i--)
        {
            BallState ball = _world.Balls[i];
            var rect = new Rect2((float)ball.X, (float)ball.Y, (float)ball.HitboxWidth, (float)ball.HitboxHeight);
            if (rect.HasPoint(point))
            {
                return ball;
            }
        }

        return null;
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

        // 侧边栏滚动条：按住滑块拖动（列表过长时 help.md 承诺可拖动右侧细滚动条）
        if (@event is InputEventMouseMotion dragMotion && _sidebarDragging)
        {
            _sidebarScroll = SidebarDrawer.ScrollFromThumbTop(_sidebarContentHeight, dragMotion.Position.Y - _sidebarDragOffset);
            return;
        }

        if (@event is InputEventMouseButton sidebarButton && sidebarButton.ButtonIndex == MouseButton.Left)
        {
            if (!sidebarButton.Pressed)
            {
                // 只有“正在拖滚动条”时，这里的松开事件才算被它用掉；
                // 否则必须继续往下走，让 HandleRelease 收到松开事件，
                // 否则图鉴/战场方块拖到一半松开鼠标永远放不下去。
                if (_sidebarDragging)
                {
                    _sidebarDragging = false;
                    return;
                }
            }
            else
            {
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
        }

        if (@event is InputEventMouseButton mouseButton && mouseButton.ButtonIndex == MouseButton.Left)
        {
            Vector2 point = mouseButton.Position;
            if (mouseButton.Pressed)
            {
                HandlePress(point);
            }
            else
            {
                HandleRelease(point);
            }

            return;
        }

        if (@event is InputEventMouseMotion && _draggingBall && _dragBall is not null)
        {
            MoveEntry(_dragBall, GetLocalMousePosition());
        }
    }

    private void HandlePress(Vector2 point)
    {
        // 绳子模式优先：面板已经换成“选绳子/连方块”，拖拽暂不生效。
        if (_ropeMode)
        {
            HandleRopePress(point);
            return;
        }

        // 名单行编辑面板打开时，画布上的拖拽全部停用；只保留「开始游戏」。
        if (_rosterEditor is not null && _rosterEditor.Visible)
        {
            if (_startRect.HasPoint(point))
            {
                TryStartBattle();
            }

            return;
        }

        if (_ropeOpenRect.HasPoint(point))
        {
            OpenRopeMode();
            return;
        }

        if (_rosterRect.HasPoint(point))
        {
            _rosterEditor?.RefreshRows();
            if (_rosterEditor is not null)
            {
                _rosterEditor.Visible = true;
            }

            QueueRedraw();
            return;
        }

        if (_backRect.HasPoint(point))
        {
            BackRequested?.Invoke();
            return;
        }

        if (_homeRect.HasPoint(point))
        {
            HomeRequested?.Invoke();
            return;
        }

        if (_startRect.HasPoint(point))
        {
            TryStartBattle();
            return;
        }

        // 图鉴格子 → 开始拖新方块
        for (int i = 0; i < _paletteRects.Count; i++)
        {
            if (_paletteRects[i].HasPoint(point))
            {
                _draggingBlock = true;
                _dragBlockId = _paletteBlockIds[i];
                return;
            }
        }

        // 战场里的方块 → 开始拖已有方块
        if (point.Y < 600)
        {
            for (int i = _world.Balls.Count - 1; i >= 0; i--)
            {
                BallState ball = _world.Balls[i];
                var rect = new Rect2((float)ball.X, (float)ball.Y, (float)ball.HitboxWidth, (float)ball.HitboxHeight);
                if (rect.HasPoint(point))
                {
                    _draggingBall = true;
                    _dragBall = ball;
                    _dragOffset = point - new Vector2((float)ball.X, (float)ball.Y);
                    return;
                }
            }
        }
    }

    private void HandleRelease(Vector2 point)
    {
        if (_ropeMode)
        {
            return;
        }

        if (_draggingBlock)
        {
            _draggingBlock = false;
            if (point.Y < 600)
            {
                AddBlock(_dragBlockId, point);
            }

            return;
        }

        if (_draggingBall && _dragBall is not null)
        {
            _draggingBall = false;
            BallState ball = _dragBall;
            _dragBall = null;
            if (point.Y >= 600)
            {
                if (_ballEntries.TryGetValue(ball, out RosterEntry? entry))
                {
                    RemoveEntry(entry);
                }
            }
            else
            {
                // 拖完重建一次，让描边/绳子等状态同步
                RebuildWorld();
            }
        }
    }

    /// <summary>进入绳子模式：面板换成“点一种绳子，再依次点两个方块”的界面（Python 原版绳子编辑器的简化还原）。</summary>
    public void OpenRopeMode()
    {
        _ropeMode = true;
        _ropeTypeId = null;
        _ropeFirstBall = null;
        _ropeMessage = "";
        _ropeMessageTimer = 0;
        if (_rosterEditor is not null)
        {
            _rosterEditor.Visible = false;
        }

        QueueRedraw();
    }

    private void CloseRopeMode()
    {
        _ropeMode = false;
        _ropeTypeId = null;
        _ropeFirstBall = null;
        _ropeMessage = "";
        _ropeMessageTimer = 0;
        QueueRedraw();
    }

    private void ShowRopeMessage(string message)
    {
        _ropeMessage = message;
        _ropeMessageTimer = 2.0;
    }

    /// <summary>绳子模式下的点击：返回、选绳子、依次点两个方块（同阵营才能连，无阵营方块不限）。</summary>
    private void HandleRopePress(Vector2 point)
    {
        if (_backRect.HasPoint(point))
        {
            if (_ropeTypeId is not null)
            {
                // 正在连接时按“返回”= 取消这次连接，回到选绳子界面。
                _ropeTypeId = null;
                _ropeFirstBall = null;
                QueueRedraw();
            }
            else
            {
                CloseRopeMode();
            }

            return;
        }

        if (_ropeTypeId is null)
        {
            for (int i = 0; i < _ropeTileRects.Count; i++)
            {
                if (_ropeTileRects[i].HasPoint(point))
                {
                    _ropeTypeId = _ropeIds[i];
                    _ropeFirstBall = null;
                    ShowRopeMessage("已选中绳子「" + RopeDisplayName(_ropeTypeId) + "」，请点击第 1 个方块");
                    QueueRedraw();
                    return;
                }
            }

            if (_startRect.HasPoint(point))
            {
                TryStartBattle();
            }

            return;
        }

        if (_startRect.HasPoint(point))
        {
            TryStartBattle();
            return;
        }

        BallState? ball = PickBall(point);
        if (ball is null)
        {
            return;
        }

        if (_ropeFirstBall is null)
        {
            // 第 1 个方块只负责记录；下一步提示由 DrawRopePanel 的阶段提示统一显示，
            // 不再额外弹红字，避免同一个提示出现两遍（用户反馈的“提示词重复”）。
            _ropeFirstBall = ball;
            QueueRedraw();
            return;
        }

        if (ReferenceEquals(ball, _ropeFirstBall))
        {
            return; // 同一个方块不能自己连自己
        }

        string firstName = BallName(_ropeFirstBall);
        string secondName = BallName(ball);
        if (RopeExists(_ropeTypeId, firstName, secondName))
        {
            ShowRopeMessage("不要重复添加绳子！");
            _ropeFirstBall = null;
            QueueRedraw();
            return;
        }

        if (!RopeTeamsCompatible(TeamOf(_ropeFirstBall), TeamOf(ball)))
        {
            ShowRopeMessage("只能连接相同阵营的方块！");
            _ropeFirstBall = null;
            QueueRedraw();
            return;
        }

        _session.DefaultRopes.Add((_ropeTypeId, firstName, secondName));
        RebuildWorld();
        ShowRopeMessage("绳子连接成功：" + firstName + " ↔ " + secondName + "（绳子「" + RopeDisplayName(_ropeTypeId) + "」）");

        // 和 Python 原版一致：连好一条后回到“选绳子”阶段，方便继续连更多。
        _ropeTypeId = null;
        _ropeFirstBall = null;
        QueueRedraw();
    }

    private BallState? PickBall(Vector2 point)
    {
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

    private string RopeDisplayName(string ropeId)
    {
        return _session.Rules.RopeDefs.TryGetValue(ropeId, out RopeDef? def) ? def.DisplayName : ropeId;
    }

    private string BallName(BallState ball)
    {
        return _ballEntries.TryGetValue(ball, out RosterEntry? entry) ? entry.DisplayName : "";
    }

    private string? TeamOf(BallState ball)
    {
        return _ballEntries.TryGetValue(ball, out RosterEntry? entry) ? entry.Team : null;
    }

    /// <summary>阵营规则：任意一边没有阵营（如靶子）= 可以和任何方块连；否则必须阵营相同。</summary>
    private static bool RopeTeamsCompatible(string? teamA, string? teamB)
    {
        if (teamA is null || teamB is null)
        {
            return true;
        }

        return teamA == teamB;
    }

    /// <summary>两个方块之间是否已经有同一种绳子（双向检查）。</summary>
    private bool RopeExists(string ropeId, string nameA, string nameB)
    {
        foreach ((string id, string a, string b) in _session.DefaultRopes)
        {
            if (id != ropeId)
            {
                continue;
            }

            if ((a == nameA && b == nameB) || (a == nameB && b == nameA))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>无头自测（--editor-demo）：检查绳子规则（同阵营可连、不同阵营不可连、无阵营不限、重复绳拦截、能真的加进去）。</summary>
    public bool DebugRopeRulesOk()
    {
        bool same = RopeTeamsCompatible("A", "A");
        bool diff = !RopeTeamsCompatible("A", "B");
        bool none = RopeTeamsCompatible(null, "A") && RopeTeamsCompatible("B", null);
        bool dup = RopeExists("default_rope_0", "普通方块A1", "普通方块A2");

        int before = _session.DefaultRopes.Count;
        bool added = false;
        if (_byName.ContainsKey("普通方块A1") && _byName.ContainsKey("普通方块A2")
            && !RopeExists("default_rope_1", "普通方块A1", "普通方块A2"))
        {
            _session.DefaultRopes.Add(("default_rope_1", "普通方块A1", "普通方块A2"));
            RebuildWorld();
            added = _session.DefaultRopes.Count == before + 1;
            _session.DefaultRopes.RemoveAt(_session.DefaultRopes.Count - 1);
            RebuildWorld();
        }

        return same && diff && none && dup && added;
    }

    /// <summary>无头自测（--editor-demo）：绳子模式能打开、三种绳子格子都排进了面板。</summary>
    public bool DebugOpenRopeModeCheck()
    {
        OpenRopeMode();
        bool ok = _ropeMode
                  && _ropeIds.Count == 3
                  && _ropeTileRects.Count == 3
                  && _ropeTileRects.All(rect => rect.Position.X >= 0 && rect.End.X <= 800 && rect.End.Y <= 900);
        CloseRopeMode();
        return ok;
    }

    /// <summary>无头自测（--editor-demo）：打开名单行编辑面板并返回它，供 Main 做增删改检查。</summary>
    public RosterEditor DebugOpenRoster()
    {
        _rosterEditor?.RefreshRows();
        if (_rosterEditor is not null)
        {
            _rosterEditor.Visible = true;
        }

        QueueRedraw();
        return _rosterEditor!;
    }
}
