using System;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 游戏主界面（对应 Python 原版 draw_main_menu）：铺满窗口的渐变背景 + 大标题 + 两个大按钮 + 退出按钮。
/// 视觉与位置全部按 Python 版 config.py 的“游戏主界面设置”一节还原。
/// </summary>
public partial class MainMenu : Control
{
    public event Action? CustomModePressed;
    public event Action? ArenaPressed;
    public event Action? QuitPressed;

    private GameSession _session = null!;
    private Rect2 _customRect;
    private Rect2 _arenaRect;
    private Rect2 _quitRect;
    private Rect2 _hoverRect = new(-10000, -10000, 0, 0);

    public void Setup(GameSession session)
    {
        _session = session;
    }

    public override void _Ready()
    {
        Size = new Vector2((float)GameSession.WindowWidth, (float)GameSession.WindowHeight);
        MouseFilter = MouseFilterEnum.Stop;
        BuildLayout();
        QueueRedraw();
    }

    private void BuildLayout()
    {
        const float windowWidth = 1060f;
        const float customWidth = 340f;
        const float arenaWidth = 200f;
        const float gap = 30f;
        const float height = 86f;
        const float centerY = 500f;

        float totalWidth = customWidth + gap + arenaWidth;
        float left = (windowWidth - totalWidth) * 0.5f;
        _customRect = new Rect2(left, centerY - height * 0.5f, customWidth, height);
        _arenaRect = new Rect2(left + customWidth + gap, centerY - height * 0.5f, arenaWidth, height);
        _quitRect = new Rect2((windowWidth - 180f) * 0.5f, 668f - 48f * 0.5f, 180f, 48f);
    }

    public override void _Process(double delta)
    {
        Vector2 mouse = GetLocalMousePosition();
        Rect2 hovered = new(-10000, -10000, 0, 0);
        if (_customRect.HasPoint(mouse))
        {
            hovered = _customRect;
        }
        else if (_arenaRect.HasPoint(mouse))
        {
            hovered = _arenaRect;
        }
        else if (_quitRect.HasPoint(mouse))
        {
            hovered = _quitRect;
        }

        if (hovered != _hoverRect)
        {
            _hoverRect = hovered;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        // ① 渐变背景
        DrawTextureRect(
            UiTheme.GradientTexture(UiTheme.MenuGradientTop, UiTheme.MenuGradientBottom),
            new Rect2(0, 0, (float)GameSession.WindowWidth, (float)GameSession.WindowHeight),
            false);

        // ② 大标题 + 副标题（带阴影）
        UiTheme.DrawText(this, "方块战斗", 92, Colors.White, 530, 250, centered: true, shadow: true);
        UiTheme.DrawText(this, "自动对战模拟器", 26, Color.Color8(205, 220, 240), 530, 332, centered: true);

        // ③ 两个大按钮（并排）
        UiTheme.DrawButton(this, _customRect, "自定义模式", UiTheme.CustomModeButton, _hoverRect == _customRect);
        UiTheme.DrawButton(this, _arenaRect, "赌斗场", UiTheme.ArenaModeButton, _hoverRect == _arenaRect);

        // ④ 提示与退出按钮
        UiTheme.DrawText(this, "自定义模式自由摆阵，赌斗场按价格随机组队对战", 20, Color.Color8(215, 228, 245), 530, 582, centered: true);
        UiTheme.DrawButton(this, _quitRect, "退出游戏", UiTheme.GrayButton, _hoverRect == _quitRect);
        UiTheme.DrawText(this, "按 ESC 键也可以退出游戏", 18, Color.Color8(170, 186, 208), 530, 870, centered: true);

        // 右上角金币（数字在图标左边，右对齐）
        string coinsText = _session.Coins.ToString();
        Vector2 coinsSize = UiTheme.Font.GetStringSize(coinsText, HorizontalAlignment.Left, -1, 30);
        Texture2D? coin = UiTheme.LoadTexture("ui/coin.png");
        float iconSize = 40f;
        float iconX = 1060f - 20f - iconSize;
        float iconY = 16f;
        if (coin is not null)
        {
            DrawTextureRect(coin, new Rect2(iconX, iconY, iconSize, iconSize), false);
        }
        else
        {
            DrawCircle(new Vector2(iconX + iconSize * 0.5f, iconY + iconSize * 0.5f), iconSize * 0.45f, Color.Color8(255, 210, 80));
        }

        UiTheme.DrawText(this, coinsText, 30, UiTheme.CoinTextColor, iconX - 12f - coinsSize.X, iconY + iconSize * 0.5f, centered: false);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton mouseButton ||
            mouseButton.ButtonIndex != MouseButton.Left ||
            !mouseButton.Pressed)
        {
            return;
        }

        Vector2 position = mouseButton.Position;
        if (_customRect.HasPoint(position))
        {
            CustomModePressed?.Invoke();
        }
        else if (_arenaRect.HasPoint(position))
        {
            ArenaPressed?.Invoke();
        }
        else if (_quitRect.HasPoint(position))
        {
            QuitPressed?.Invoke();
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && key.Keycode == Key.Escape)
        {
            QuitPressed?.Invoke();
        }
    }
}
