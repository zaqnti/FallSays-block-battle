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

    /// <summary>拖动战场方块时幽灵的不透明度：虚化到六成，和“图鉴格子拖拽幽灵”同一个观感。</summary>
    private const float DraggedBallAlpha = 0.6f;

    public event Action? BackRequested;
    public event Action? HomeRequested;
    public event Action<BattleWorld>? StartBattleRequested;

    private GameSession _session = null!;
    private BattleWorld _world = null!;
    private BattleView _view = null!;
    // 图标/图鉴贴图与右侧名单栏的数据来自 config.json，场景编辑器里没法预先摆好，
    // 所以分两层运行期绘制：_dynamic 画图鉴与侧边栏，_overlay 画拖拽幽灵和绳子选中框。
    private DrawOverlay _dynamic = null!;
    private DrawOverlay _overlay = null!;
    private ColorRect? _ropeConnectBackground;

    // 面板上的按钮和文字都是 CustomMode.tscn 里的真实节点（编辑器里能直接看到、改）。
    private Button _backButton = null!;
    private Button _homeButton = null!;
    private Button _rosterButton = null!;
    private Button _ropeButton = null!;
    private Label _hintLabel = null!;
    private Label _startLabel = null!;
    private Label _emptyWarning = null!;

    private readonly List<string> _paletteBlockIds = new();
    private readonly List<Rect2> _paletteRects = new();
    private readonly Dictionary<BallState, RosterEntry> _ballEntries = new();
    private readonly Dictionary<string, BallState> _byName = new(StringComparer.Ordinal);

    private Rect2 _startRect;
    private RosterEditor? _rosterEditor;

    // 缓存上一帧的界面状态，避免每帧重复设置节点属性（只在状态变化时刷新）。
    private int _uiState = -1;
    private bool _lastCanStart = true;

    // 绳子编辑器状态：绳子模式下，面板换成“选绳子→依次点两个方块”的界面。
    private readonly List<string> _ropeIds = new();
    private readonly List<Rect2> _ropeTileRects = new();
    private bool _ropeMode;
    private string? _ropeTypeId;
    private BallState? _ropeFirstBall;
    private string _ropeMessage = "";
    private BallState? _ropeMessageBall;
    private int _ropeMessageVersion;

    private bool _draggingBlock;
    private bool _draggingBall;
    private string _dragBlockId = "";
    private BallState? _dragBall;
    private readonly SidebarScroll _sidebar = new();
    private Vector2 _dragOffset;

    public void Setup(GameSession session)
    {
        _session = session;
    }

    public override void _Ready()
    {
        Size = new Vector2((float)GameSession.WindowWidth, (float)GameSession.WindowHeight);
        MouseFilter = MouseFilterEnum.Stop;

        // 战场与面板按钮都来自场景文件 CustomMode.tscn；这里只接上数据与点击事件。
        _view = GetNode<BattleView>("BattleView");
        _view.TextureProvider = ResolveTexture;
        _view.StatusIconProvider = _session.StatusIconPath;

        _backButton = GetNode<Button>("BackButton");
        _homeButton = GetNode<Button>("HomeButton");
        _rosterButton = GetNode<Button>("RosterButton");
        _ropeButton = GetNode<Button>("RopeButton");
        _hintLabel = GetNode<Label>("HintLabel");
        _startLabel = GetNode<Label>("StartLabel");
        _emptyWarning = GetNode<Label>("EmptyWarning");
        _backButton.Pressed += OnBackPressed;
        _homeButton.Pressed += () => HomeRequested?.Invoke();
        _rosterButton.Pressed += OpenRosterEditor;
        _ropeButton.Pressed += OpenRopeMode;

        BuildPalette();
        BuildRopeTiles();
        BuildRects();
        RebuildWorld();

        _dynamic = new DrawOverlay { DrawAction = DrawDynamicContent };
        AddChild(_dynamic);
        _dynamic.Position = Vector2.Zero;

        _overlay = new DrawOverlay { DrawAction = DrawOverlayContent };
        AddChild(_overlay);
        _overlay.Position = Vector2.Zero;

        // 绳子“连接中”状态的浅绿面板底色：单独一层 ColorRect，插在面板底色之上、按钮之下，
        // 这样不会像运行时绘制那样把「返回 / 主界面 / 编辑名单 / 创建绳子」按钮盖住（Python 原版也是先铺底色再画按钮）。
        _ropeConnectBackground = new ColorRect
        {
            Color = Color.Color8(225, 240, 225),
            Position = new Vector2(0, 600),
            Size = new Vector2(800, 300),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
        };
        AddChild(_ropeConnectBackground);
        MoveChild(_ropeConnectBackground, Math.Min(2, GetChildCount() - 1));

        // 参战名单行编辑器：盖在下方灰色面板上，默认隐藏；点「编辑名单」打开。
        _rosterEditor = new RosterEditor();
        AddChild(_rosterEditor);
        _rosterEditor.Setup(_session, OnRosterChanged);
        _rosterEditor.Visible = false;

        RefreshSceneState();
    }

    /// <summary>名单被行编辑改过之后：按最新名单重建预览世界，并刷新画面。</summary>
    private void OnRosterChanged()
    {
        RebuildWorld();
        _view.Refresh();
        RefreshSceneState();
        QueueRedraw();
    }

    /// <summary>点面板「返回」：绳子模式下先退出/取消连接，普通模式回上一屏。</summary>
    private void OnBackPressed()
    {
        if (_ropeMode)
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

        BackRequested?.Invoke();
    }

    /// <summary>点「编辑名单」：打开盖在面板上的名单行编辑器。</summary>
    private void OpenRosterEditor()
    {
        _rosterEditor?.RefreshRows();
        if (_rosterEditor is not null)
        {
            _rosterEditor.Visible = true;
        }

        RefreshSceneState();
        QueueRedraw();
    }

    /// <summary>
    /// 按当前状态（绳子模式 / 名单面板是否打开 / 名单是否为空）同步场景节点的显示：
    /// 普通模式显示 4 个按钮和底部提示；绳子模式只留「返回」；名单面板打开时下方按钮被盖住、不能点。
    /// </summary>
    private void RefreshSceneState()
    {
        bool rosterVisible = _rosterEditor is not null && _rosterEditor.Visible;
        int state = (_ropeMode ? 1 : 0) | (rosterVisible ? 2 : 0);
        if (state != _uiState)
        {
            _uiState = state;
            bool normal = state == 0;
            _rosterButton.Visible = normal;
            _ropeButton.Visible = normal;
            _homeButton.Visible = !_ropeMode;   // 旧版绳子模式只画「返回」按钮
            _hintLabel.Visible = !_ropeMode;    // 绳子模式面板换成绳子界面，底部提示不画
            _backButton.Visible = true;

            // 名单行编辑面板盖住下方按钮：保持“看得见但点不到”，与代码绘制时一致。
            MouseFilterEnum filter = rosterVisible ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
            _backButton.MouseFilter = filter;
            _homeButton.MouseFilter = filter;
        }

        bool canStart = _session.Roster.Count > 0;
        if (canStart != _lastCanStart)
        {
            _lastCanStart = canStart;
            _startLabel.AddThemeColorOverride(
                "font_color",
                canStart ? UiTheme.StartTextColor : Color.Color8(150, 150, 150));
            _emptyWarning.Visible = !canStart;
        }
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

        // 和 Python 原版一致：槽位边长 90、间距 12、距面板左侧 8、
        // 顶部在「返回」按钮下面一行（600 + 上边距 16 + 按钮高 40 + 间距 12 = 668）。
        const float slot = 90f;
        const float gap = 12f;
        _ropeTileRects.Clear();
        for (int i = 0; i < _ropeIds.Count; i++)
        {
            _ropeTileRects.Add(new Rect2(8f + i * (slot + gap), 668f, slot, slot));
        }
    }

    private void BuildRects()
    {
        // 面板按钮已经是场景节点，只剩战场中央「开始游戏」的点击范围要按字宽算。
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
        _view.DraggedBall = null; // 重建世界时拖动状态一律清掉，避免留下一个不动的幽灵
        _ballEntries.Clear();
        _byName.Clear();

        foreach (RosterEntry entry in _session.Roster)
        {
            int before = _world.Balls.Count;
            BallState spawned = _session.SpawnBlock(
                _world, entry.BlockId, entry.X, entry.Y, entry.DisplayName, entry.Team, entry.ElectrodeAngle);
            for (int i = before; i < _world.Balls.Count; i++)
            {
                BallState ball = _world.Balls[i];
                _ballEntries[ball] = entry;
                if (!_byName.ContainsKey(entry.DisplayName))
                {
                    _byName[entry.DisplayName] = ball;
                }

                // 电极对第一次生成后把方向记到名单行，之后的重建/保存都沿用这个方向。
                if (ball.IsPoleBlock && ball.ElectrodePartner is not null)
                {
                    BallState positive = ball.IsPositive ? ball : ball.ElectrodePartner;
                    BallState negative = positive.ElectrodePartner!;
                    entry.ElectrodeAngle = Math.Atan2(
                        positive.CenterY - negative.CenterY,
                        positive.CenterX - negative.CenterX);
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

        // 拖动电极的任意一极时，整对正负极一起平移：保持原来的直径方向和半径，
        // 不重建世界，所以不会再随机换位置。
        if (ball.ElectrodePartner is BallState partner && _world.Balls.Contains(partner))
        {
            double dx = x - ball.X;
            double dy = y - ball.Y;
            double radius = Math.Sqrt(
                Math.Pow(ball.CenterX - partner.CenterX, 2) + Math.Pow(ball.CenterY - partner.CenterY, 2)) / 2.0;
            double halfW = radius + Math.Max(ball.HitboxWidth, partner.HitboxWidth) / 2.0;
            double halfH = radius + Math.Max(ball.HitboxHeight, partner.HitboxHeight) / 2.0;
            double centerX = Math.Clamp(
                (ball.CenterX + partner.CenterX) / 2.0 + dx,
                WallThickness + halfW,
                800 - WallThickness - halfW);
            double centerY = Math.Clamp(
                (ball.CenterY + partner.CenterY) / 2.0 + dy,
                WallThickness + halfH,
                600 - WallThickness - halfH);
            double offsetX = (ball.CenterX - partner.CenterX) / 2.0;
            double offsetY = (ball.CenterY - partner.CenterY) / 2.0;

            ball.X = centerX + offsetX - ball.HitboxWidth / 2.0;
            ball.Y = centerY + offsetY - ball.HitboxHeight / 2.0;
            partner.X = centerX - offsetX - partner.HitboxWidth / 2.0;
            partner.Y = centerY - offsetY - partner.HitboxHeight / 2.0;

            // 名单行记录的是“电极本体”的左上角；本体尺寸（50）和正负极（30）不同，
            // 必须用图鉴里的本体尺寸换算，否则下次重建整对会偏移 (50-30)/2 = 10 像素。
            double entrySize = _session.Data.Blocks.TryGetValue(entry.BlockId, out BlockDef? electrodeDef)
                ? electrodeDef.Size
                : ball.HitboxWidth;
            entry.X = centerX - entrySize / 2.0;
            entry.Y = centerY - entrySize / 2.0;
            BallState positive = ball.IsPositive ? ball : partner;
            BallState negative = positive.ElectrodePartner!;
            entry.ElectrodeAngle = Math.Atan2(
                positive.CenterY - negative.CenterY,
                positive.CenterX - negative.CenterX);
            return;
        }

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

        _dynamic.Refresh();
        _overlay.Refresh();
        RefreshSceneState();
    }

    /// <summary>运行期动态层：图鉴贴图、右侧名单栏、绳子面板（内容随数据变化，没法预先摆进场景）。</summary>
    private void DrawDynamicContent(DrawOverlay target)
    {
        if (_ropeConnectBackground is not null)
        {
            // 浅绿底色只在“连接中”（已选中一种绳子、还没连成功/还没退出）时出现，和原版一致。
            _ropeConnectBackground.Visible = _ropeMode && _ropeTypeId is not null;
        }

        if (_ropeMode)
        {
            DrawRopePanel(target);
        }
        else
        {
            DrawPalette(target);
        }

        _sidebar.Mouse = GetLocalMousePosition();
        _sidebar.ContentHeight = SidebarDrawer.Draw(target, _session, _world, null, _sidebar);
        _sidebar.Clamp();
    }

    /// <summary>
    /// 绳子模式的面板内容（对应 Python 原版 rope_editor_active 分支）：
    /// 选绳子阶段只画绳子贴图+名字，连接阶段把整块面板刷成浅绿并显示当前绳子名；
    /// 顶部那行“请点击/正在连接”提示归窗口层，和原版一样画在战斗区顶部中央。
    /// </summary>
    private void DrawRopePanel(DrawOverlay target)
    {
        if (_ropeTypeId is not null)
        {
            // 连接状态的浅绿面板底色由 _ropeConnectBackground 节点负责（在按钮下面一层），这里只画文字。

            DrawRopeBoldText(target, "已选择绳子：" + RopeDisplayName(_ropeTypeId), 18,
                Color.Color8(40, 70, 50), 400, 670, RopeAnchor.Top, Color.Color8(255, 255, 255), 2);

            // 顶部提示：还没点第 1 个方块 / 已点第 1 个、等待第 2 个。
            string hint = _ropeFirstBall is null
                ? "正在连接：请点击第 1 个方块"
                : "正在连接：请点击第 2 个方块（阵营要相同，无阵营方块不限）";
            DrawRopeBoldText(target, hint, 18, Color.Color8(40, 70, 50), 400, 32, RopeAnchor.Center,
                Color.Color8(255, 255, 255), 2);
            DrawRopeWarning(target);
            return;
        }

        // 选绳子阶段：不画白色/灰色底框，直接显示绳子贴图本身（原版做法）。
        for (int i = 0; i < _ropeIds.Count; i++)
        {
            string ropeId = _ropeIds[i];
            Rect2 slot = _ropeTileRects[i];
            Texture2D? texture = UiTheme.LoadTexture("ropes/" + ropeId + ".png");
            if (texture is not null)
            {
                float displayWidth = slot.Size.X;
                float displayHeight = Math.Max(4f,
                    texture.GetHeight() / (float)Math.Max(1, texture.GetWidth()) * displayWidth);
                var imageRect = new Rect2(
                    slot.Position.X + (slot.Size.X - displayWidth) * 0.5f,
                    slot.Position.Y + (slot.Size.Y - displayHeight) * 0.5f,
                    displayWidth,
                    displayHeight);
                target.DrawTextureRect(texture, imageRect, false);
            }

            // 名字：槽位正下方 2px、居中、加粗 16（原版 ROPE_TILE_NAME_*）。
            DrawRopeBoldText(target, _session.Rules.RopeDefs[ropeId].DisplayName, 16,
                Color.Color8(50, 80, 60), slot.Position.X + slot.Size.X * 0.5f, slot.End.Y + 2,
                RopeAnchor.Top, null, 0);
        }

        // 顶部提示：现在该点绳子格子；底部提示：选完绳子怎么连（原版画在窗口最底下）。
        DrawRopeBoldText(target, "请点击选择一种绳子", 18, Color.Color8(40, 70, 50), 400, 32,
            RopeAnchor.Center, Color.Color8(255, 255, 255), 2);
        DrawRopeBoldText(target, "点击一种绳子，再依次点击 2 个方块连接（阵营不同的连不了）", 18,
            Color.Color8(40, 70, 50), 400, 894, RopeAnchor.Bottom, null, 0);
    }

    /// <summary>文字锚点：Top=文字上沿对齐给定 y；Center=文字竖直居中；Bottom=文字下沿对齐给定 y。</summary>
    private enum RopeAnchor
    {
        Top,
        Center,
        Bottom,
    }

    /// <summary>
    /// 按锚点画一段加粗文字（横向以 centerX 居中）。Godot 的 DrawString 用“基线 y”，
    /// 这里用字体 ascent/descent 换算，保证和 Python 的 midtop / center / midbottom 对齐方式一致。
    /// </summary>
    private static void DrawRopeBoldText(DrawOverlay target, string text, int fontSize, Color color,
        float centerX, float anchorY, RopeAnchor anchor, Color? outlineColor, int outlineSize)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        Vector2 size = UiTheme.FontBold.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        float ascent = UiTheme.FontBold.GetAscent(fontSize);
        float descent = UiTheme.FontBold.GetDescent(fontSize);
        float baseline = anchor switch
        {
            RopeAnchor.Top => anchorY + ascent,
            RopeAnchor.Bottom => anchorY - descent,
            _ => anchorY + (ascent - descent) * 0.5f,
        };
        var position = new Vector2(centerX - size.X * 0.5f, baseline);
        if (outlineColor is not null && outlineSize > 0)
        {
            target.DrawStringOutline(UiTheme.FontBold, position, text, HorizontalAlignment.Left, -1, fontSize, outlineSize, outlineColor.Value);
        }

        target.DrawString(UiTheme.FontBold, position, text, HorizontalAlignment.Left, -1, fontSize, color);
    }

    /// <summary>
    /// 画红色警告：和原版一样悬浮在“刚点错的那个方块”上方一点；
    /// 方块太大/太靠边时把文字中心夹回窗口内（上方留出顶部提示的位置）。
    /// </summary>
    private void DrawRopeWarning(DrawOverlay target)
    {
        if (_ropeMessage.Length == 0)
        {
            return;
        }

        const int fontSize = 22;
        const int outlineSize = 2;
        Vector2 size = UiTheme.FontBold.GetStringSize(_ropeMessage, HorizontalAlignment.Left, -1, fontSize);
        float halfWidth = (size.X + outlineSize * 2f) * 0.5f;
        float halfHeight = (size.Y + outlineSize * 2f) * 0.5f;

        float centerX = 400;
        float centerY = 84;
        if (_ropeMessageBall is not null)
        {
            centerX = (float)(_ropeMessageBall.X + _ropeMessageBall.HitboxWidth / 2.0);
            centerY = (float)(_ropeMessageBall.Y + _ropeMessageBall.HitboxHeight / 2.0)
                      - (float)(_ropeMessageBall.HitboxHeight * 0.8);
        }

        const float edgeMargin = 6;
        const float warningTopY = 60;
        float minX = halfWidth + edgeMargin;
        float minY = Math.Max(halfHeight + edgeMargin, halfHeight + warningTopY);
        float maxX = Math.Max(minX, (float)GameSession.BattleWidth - minX);
        float maxY = Math.Max(minY, (float)GameSession.WindowHeight - minY);
        centerX = Math.Min(Math.Max(centerX, minX), maxX);
        centerY = Math.Min(Math.Max(centerY, minY), maxY);

        DrawRopeBoldText(target, _ropeMessage, fontSize, Color.Color8(220, 40, 40), centerX, centerY,
            RopeAnchor.Center, Color.Color8(255, 255, 255), outlineSize);
    }

    /// <summary>下方图鉴格子：贴图按真实尺寸居中画在槽位里，下面写中文显示名。</summary>
    private void DrawPalette(DrawOverlay target)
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
                target.DrawTextureRect(texture, textureRect, false);
            }
            else
            {
                target.DrawRect(textureRect, Color.Color8(60, 60, 66));
            }

            // 图鉴小字改为中文显示名（英文 id 会互相重叠、玩家也看不懂）。
            UiTheme.DrawTextBold(target, _session.BlockDisplayName(blockId), 16, Color.Color8(70, 70, 70), rect.Position.X + rect.Size.X * 0.5f, rect.Position.Y + rect.Size.Y + 12, centered: true);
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

    /// <summary>
    /// 覆盖层：只画随鼠标/数据变化的临时图形（拖拽幽灵、绳子选中框）。
    /// 「开始游戏」文字和空名单红字已经是场景里的 Label，由 RefreshSceneState() 控制颜色与显隐。
    /// </summary>
    private void DrawOverlayContent(DrawOverlay overlay)
    {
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

        // 拖动战场上的方块时的半透明幽灵（虚化）：本体已经在战场层跳过不画，
        // 这里按鼠标位置补画一张六成不透明的贴图，所以拖到墙上、拖进下方面板都看得见
        // （拖进面板再松开 = 回收，和原版一样）。
        if (_draggingBall && _dragBall is not null)
        {
            Vector2 ghostPos = GetLocalMousePosition() - _dragOffset;
            var ghostRect = new Rect2(ghostPos.X, ghostPos.Y,
                (float)_dragBall.HitboxWidth, (float)_dragBall.HitboxHeight);
            Texture2D? ballTexture = null;
            if (_ballEntries.TryGetValue(_dragBall, out RosterEntry? dragEntry))
            {
                ballTexture = UiTheme.LoadTexture(ResolveTexture(dragEntry.BlockId) ?? "");
            }

            if (ballTexture is not null)
            {
                overlay.DrawTextureRect(ballTexture, ghostRect, false, new Color(1f, 1f, 1f, DraggedBallAlpha));
            }
            else
            {
                overlay.DrawRect(ghostRect, new Color(0.3f, 0.3f, 0.35f, DraggedBallAlpha));
            }
        }

        // 绳子模式：已经选中第 1 个方块 → 原版用绿色描边框住它的碰撞箱（宽 3，不往外扩）。
        if (_ropeMode && _ropeFirstBall is not null)
        {
            var ring = new Rect2(
                (float)_ropeFirstBall.X, (float)_ropeFirstBall.Y,
                (float)_ropeFirstBall.HitboxWidth, (float)_ropeFirstBall.HitboxHeight);
            overlay.DrawRect(ring, Color.Color8(40, 160, 80), false, 3.0f);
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
            // 导线链一起换阵营（对应 Python set_ball_team：改一个方块，全链同步）。
            RopeSystem.SetTeam(_world, ball, team);
        }

        // 编队结果写回参战名单，否则下一次重建预览世界时会被旧数据覆盖。
        if (!_ballEntries.TryGetValue(ball, out RosterEntry? entry))
        {
            return false;
        }

        // 导线链同步可能改了链上其它方块：把世界里所有方块的阵营都写回对应名单行，
        // 否则重建预览时会回到旧阵营，又出现跨阵营导线。
        foreach ((BallState worldBall, RosterEntry worldEntry) in _ballEntries)
        {
            if (!string.Equals(worldBall.Team, worldEntry.Team, StringComparison.Ordinal))
            {
                worldEntry.Team = worldBall.Team;
            }
        }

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
        // 侧边栏滚轮滚动 + 按住滚动条拖动（三屏共用的逻辑在 SidebarScroll 里）。
        // 编辑器传 false：没在拖滚动条时的左键松开要继续传给 HandleRelease，
        // 否则图鉴/战场方块拖到一半松开鼠标会永远放不下去。
        if (_sidebar.HandleInput(@event, consumeReleaseAlways: false))
        {
            return;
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
                    _view.DraggedBall = ball; // 拖动时本体改画半透明幽灵（虚化），战场层不再画它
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

            RefreshSceneState();
            return;
        }

        if (_draggingBall && _dragBall is not null)
        {
            _draggingBall = false;
            _view.DraggedBall = null;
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
                // 不再重建整个世界：拖动时已经直接改好方块/名单坐标，重建只会让电极对重新随机。
                // 这里只同步连接距离与画面，绳子仍按两端当前中心绘制。
                RopeSystem.UpdateConnectionDistances(_world);
                _view.Refresh();
                QueueRedraw();
            }

            RefreshSceneState();
        }
    }

    /// <summary>进入绳子模式：面板换成“点一种绳子，再依次点两个方块”的界面（Python 原版绳子编辑器的简化还原）。</summary>
    public void OpenRopeMode()
    {
        _ropeMode = true;
        _ropeTypeId = null;
        _ropeFirstBall = null;
        _ropeMessage = "";
        _ropeMessageVersion++;
        if (_rosterEditor is not null)
        {
            _rosterEditor.Visible = false;
        }

        RefreshSceneState();
        QueueRedraw();
    }

    /// <summary>截图验收专用：直接进入绳子模式；connect=true 时选中第一种绳子，显示“连接中”状态。</summary>
    public void DebugShowRopeMode(bool connect)
    {
        OpenRopeMode();
        if (connect && _ropeIds.Count > 0)
        {
            _ropeTypeId = _ropeIds[0];
            _ropeFirstBall = null;
            _ropeMessage = "";
            _ropeMessageBall = null;
        }

        QueueRedraw();
    }

    /// <summary>截图验收专用：假装已经点了第 1 个方块，用来检查绿色选中框与“点第 2 个”提示。</summary>
    public bool DebugPickFirstRopeBall()
    {
        if (!_ropeMode || _ropeTypeId is null || _world is null)
        {
            return false;
        }

        foreach (BallState ball in _world.Balls)
        {
            if (ball.IsAlive)
            {
                _ropeFirstBall = ball;
                QueueRedraw();
                return true;
            }
        }

        return false;
    }

    private void CloseRopeMode()
    {
        _ropeMode = false;
        _ropeTypeId = null;
        _ropeFirstBall = null;
        _ropeMessage = "";
        _ropeMessageVersion++;
        RefreshSceneState();
        QueueRedraw();
    }

    /// <summary>
    /// 显示绳子模式的红字提示，2 秒后自动消失。
    /// 计时交给引擎的 SceneTreeTimer，不再在 _Process 里手写倒计时；
    /// 版本号防止旧计时器把新提示清掉。
    /// </summary>
    private void ShowRopeMessage(string message, BallState? ball = null)
    {
        _ropeMessage = message;
        _ropeMessageBall = ball;
        int version = ++_ropeMessageVersion;
        SceneTreeTimer timer = GetTree().CreateTimer(2.0, processAlways: true);
        timer.Timeout += () =>
        {
            if (!IsInstanceValid(this) || version != _ropeMessageVersion)
            {
                return;
            }

            _ropeMessage = "";
            _ropeMessageBall = null;
            QueueRedraw();
        };
    }

    /// <summary>绳子模式下的点击：选绳子、依次点两个方块（同阵营才能连，无阵营方块不限）。返回由面板按钮处理。</summary>
    private void HandleRopePress(Vector2 point)
    {
        if (_ropeTypeId is null)
        {
            for (int i = 0; i < _ropeTileRects.Count; i++)
            {
                if (_ropeTileRects[i].HasPoint(point))
                {
                    // 原版点绳子格只进入“连接中”状态，不弹提示；顶部阶段提示由 DrawRopePanel 统一画。
                    _ropeTypeId = _ropeIds[i];
                    _ropeFirstBall = null;
                    _ropeMessage = "";
                    _ropeMessageBall = null;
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
            ShowRopeMessage("不要重复添加绳子！", ball);
            _ropeFirstBall = null;
            QueueRedraw();
            return;
        }

        if (!RopeTeamsCompatible(TeamOf(_ropeFirstBall), TeamOf(ball)))
        {
            ShowRopeMessage("只能连接相同阵营的方块！", ball);
            _ropeFirstBall = null;
            QueueRedraw();
            return;
        }

        _session.DefaultRopes.Add((_ropeTypeId, firstName, secondName));
        GameLog.Write($"绳子：{firstName} ↔ {secondName}（{RopeDisplayName(_ropeTypeId)}）");
        RebuildWorld();

        // 原版连好一条后不弹成功提示，只记录日志，然后回到“选绳子”阶段方便继续连。
        _ropeMessage = "";
        _ropeMessageBall = null;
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
        OpenRosterEditor();
        return _rosterEditor!;
    }
}
