using System.Text;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 配置/数据加载失败时的中文错误界面（对应 Python 原版的 show_config_error_screen）。
/// 双击启动时如果 config.json、技能配置等写错，这里直接显示原因和文件位置，
/// 玩家不会只看到窗口一闪就退出（旧 Godot 版是 PushError 后直接 Quit，看起来像闪退）。
/// </summary>
public partial class ConfigErrorScreen : Control
{
    private readonly string _message;
    private Rect2 _quitRect;
    private Rect2 _hoverRect = new(-10000, -10000, 0, 0);

    public ConfigErrorScreen(string message)
    {
        _message = message;
    }

    public override void _Ready()
    {
        Size = new Vector2((float)GameSession.WindowWidth, (float)GameSession.WindowHeight);
        MouseFilter = MouseFilterEnum.Stop;
        _quitRect = new Rect2((float)(GameSession.WindowWidth * 0.5 - 100), 720, 200, 56);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        Vector2 mouse = GetLocalMousePosition();
        Rect2 hovered = _quitRect.HasPoint(mouse) ? _quitRect : new Rect2(-10000, -10000, 0, 0);
        if (hovered != _hoverRect)
        {
            _hoverRect = hovered;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, (float)GameSession.WindowWidth, (float)GameSession.WindowHeight), Color.Color8(30, 38, 54));
        UiTheme.DrawText(this, "游戏数据加载失败", 56, Colors.White, 530, 130, centered: true, shadow: true);
        UiTheme.DrawText(this, "下面这些配置有问题，改好后再重新启动游戏：", 24, Color.Color8(225, 232, 242), 530, 220, centered: true);

        // 错误详情可能很长（含文件名与行号），按固定字数自动换行显示。
        string[] lines = WrapText(_message, 46).Split('\n');
        float y = 292;
        for (int i = 0; i < lines.Length && y <= 650; i++)
        {
            UiTheme.DrawText(this, lines[i], 20, Color.Color8(255, 199, 190), 530, y, centered: true);
            y += 32;
        }

        UiTheme.DrawText(this, "配置文件位置：godot/assets/data/（config.json、技能配置.txt、技能说明配置.txt）", 18,
            Color.Color8(190, 204, 222), 530, 676, centered: true);
        UiTheme.DrawButton(this, _quitRect, "退出游戏", UiTheme.GrayButton, _hoverRect == _quitRect);
        UiTheme.DrawText(this, "按 ESC 键也可以退出游戏", 18, Color.Color8(170, 186, 208), 530, 850, centered: true);
    }

    /// <summary>按字符数硬换行（中文一行约 46 个字符，足够放下报错原文）。</summary>
    private static string WrapText(string text, int lineChars)
    {
        var builder = new StringBuilder(text.Length + text.Length / lineChars + 8);
        int count = 0;
        foreach (char ch in text)
        {
            if (ch == '\n')
            {
                builder.Append('\n');
                count = 0;
                continue;
            }

            if (count >= lineChars)
            {
                builder.Append('\n');
                count = 0;
            }

            builder.Append(ch);
            count++;
        }

        return builder.ToString();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouseButton
            && mouseButton.ButtonIndex == MouseButton.Left
            && mouseButton.Pressed
            && _quitRect.HasPoint(mouseButton.Position))
        {
            GetTree().Quit();
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && key.Keycode == Key.Escape)
        {
            GetTree().Quit();
        }
    }
}
