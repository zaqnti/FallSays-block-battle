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

    private bool _draggingBlock;
    private bool _draggingBall;
    private string _dragBlockId = "";
    private BallState? _dragBall;
    private float _sidebarScroll;
    private float _sidebarContentHeight;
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
        BuildRects();
        RebuildWorld();
        QueueRedraw();
    }

    private void BuildPalette()
    {
        string[] preferred =
        {
            "block_1", "block_guard", "bazi", "block_ice",
            "block_fire", "block_electrode", "block_positive", "block_negative",
        };
        foreach (string id in preferred)
        {
            if (_session.Data.Blocks.ContainsKey(id))
            {
                _paletteBlockIds.Add(id);
            }
        }

        _paletteRects.Clear();
        for (int i = 0; i < _paletteBlockIds.Count; i++)
        {
            _paletteRects.Add(new Rect2(TileLeft + i * (TileSize + TileGap), TileTop, TileSize, TileSize));
        }
    }

    private void BuildRects()
    {
        _backRect = new Rect2(16, 616, 96, 40);
        _homeRect = new Rect2(124, 616, 96, 44);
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
        double x = Math.Clamp(dropPoint.X - 25, WallThickness, 800 - WallThickness - 50);
        double y = Math.Clamp(dropPoint.Y - 25, WallThickness, 600 - WallThickness - 50);
        string displayName = MakeDisplayName(blockId);
        string team = dropPoint.X < 400 ? "A" : "B";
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

        _overlay.Refresh();
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawPanel();
        DrawPalette();
        _sidebarContentHeight = SidebarDrawer.Draw(this, _session, _world, null, _sidebarScroll);
        _sidebarScroll = Math.Clamp(_sidebarScroll, 0f, Math.Max(0f, _sidebarContentHeight - SidebarDrawer.ContentViewHeight));
    }

    private void DrawPanel()
    {
        DrawRect(new Rect2(0, 600, 800, 300), UiTheme.PanelBackground);
        UiTheme.DrawButton(this, _backRect, "返回", UiTheme.EditorBackButton, _backRect.HasPoint(GetLocalMousePosition()));
        UiTheme.DrawButton(this, _homeRect, "主界面", UiTheme.HomeButton, _homeRect.HasPoint(GetLocalMousePosition()));
        UiTheme.DrawTextBold(this, "把图鉴方块拖进战场 = 加入阵容；把战场方块拖到面板 = 回收", 18, Color.Color8(60, 60, 90), 400, 880, centered: true);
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

            float displaySize = GetDisplaySize(blockId);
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

            // 方块 id 小字：Python 原版是 16 号加粗，画在槽位正下方。
            UiTheme.DrawTextBold(this, blockId, 16, Color.Color8(70, 70, 70), rect.Position.X + rect.Size.X * 0.5f, rect.Position.Y + rect.Size.Y + 12, centered: true);
        }
    }

    /// <summary>图鉴里画多大：取方块真实尺寸，但不能超过槽位（对应 Python 的 min(size, slot_px)）。</summary>
    private float GetDisplaySize(string blockId)
    {
        float size = TileSize;
        if (_session.Data.Blocks.TryGetValue(blockId, out BlockDef? def))
        {
            size = Math.Min((float)def.Size, TileSize);
        }

        return Math.Max(16.0f, size);
    }

    private void DrawOverlayContent(DrawOverlay overlay)
    {
        // 开始游戏文字
        UiTheme.DrawText(overlay, "开始游戏", 60, UiTheme.StartTextColor, 400, 300, centered: true);

        // 从图鉴拖拽时的半透明幽灵（按方块真实尺寸，和原版一致）
        if (_draggingBlock)
        {
            Texture2D? texture = UiTheme.LoadTexture(ResolveTexture(_dragBlockId) ?? "");
            Vector2 mouse = GetLocalMousePosition();
            float displaySize = GetDisplaySize(_dragBlockId);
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
            StartBattleRequested?.Invoke(_session.CreateBattleFromRoster(false));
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
}
