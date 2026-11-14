using System.Collections.Generic;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 配置/数据加载失败时的中文错误界面（按 Python 原版 show_config_error_screen 还原）：
/// 浅灰底 + 白色内容框，标题「配置有错误，游戏没有开始」、错误条数、逐条编号的错误列表，
/// 列表可用滚轮 / 方向键 / PageUp PageDown / Home End 滚动；没有退出按钮，ESC 或关窗口退出。
/// </summary>
public partial class ConfigErrorScreen : Control
{
    private const float Margin = 40f;
    private const int TitleFontSize = 32;
    private const int CountFontSize = 18;
    private const int BodyFontSize = 18;
    private const int HintFontSize = 16;
    private const float BodyLineHeight = 24f;
    private const float ParagraphGap = 12f;
    private const float ViewTop = 104f;
    private const float ViewBottomPadding = 64f;
    private const float BodyPadding = 10f;

    private readonly string _message;
    private readonly List<string> _errors = new();
    private readonly List<(string Text, float Top)> _lines = new();
    private float _totalHeight;
    private float _scroll;
    private float _maxScroll;

    public ConfigErrorScreen(string message)
    {
        _message = message;
    }

    public override void _Ready()
    {
        Size = new Vector2((float)GameSession.WindowWidth, (float)GameSession.WindowHeight);
        MouseFilter = MouseFilterEnum.Stop;
        ParseErrors();
        BuildLines();
        QueueRedraw();
    }

    /// <summary>
    /// 从异常文本里拆出具体错误：数据加载的错误消息格式是「标题行 + 若干 - 条目」；
    /// 找不到 - 条目时整段消息算 1 条（比如 JSON 解析失败只有一行原因）。
    /// </summary>
    private void ParseErrors()
    {
        foreach (string rawLine in _message.Replace("\r\n", "\n").Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.StartsWith("- ", System.StringComparison.Ordinal))
            {
                string error = line.Substring(2).Trim();
                if (error.Length > 0)
                {
                    _errors.Add(error);
                }
            }
        }

        if (_errors.Count == 0)
        {
            foreach (string rawLine in _message.Replace("\r\n", "\n").Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length > 0 && !line.EndsWith("：", System.StringComparison.Ordinal))
                {
                    _errors.Add(line);
                }
            }
        }

        if (_errors.Count == 0)
        {
            _errors.Add("未知错误（没有错误信息）");
        }
    }

    /// <summary>把「编号. 错误内容」按内容框宽度折成一行行，并记下每行的纵向位置（用于滚动裁剪）。</summary>
    private void BuildLines()
    {
        _lines.Clear();
        float bodyWidth = (float)GameSession.WindowWidth - Margin * 2 - 24;
        float top = 0;
        for (int i = 0; i < _errors.Count; i++)
        {
            if (i > 0)
            {
                top += ParagraphGap;
            }

            string text = $"{i + 1}. {_errors[i]}";
            foreach (string line in WrapText(text, bodyWidth))
            {
                _lines.Add((line, top));
                top += BodyLineHeight;
            }
        }

        _totalHeight = top;
        float viewHeight = (float)GameSession.WindowHeight - ViewTop - ViewBottomPadding;
        _maxScroll = System.Math.Max(0f, _totalHeight - (viewHeight - BodyPadding * 2));
    }

    /// <summary>按像素宽度逐字折行（中文为主；遇到空格尽量在空格处断，长英文/路径直接按字符断）。</summary>
    private static IEnumerable<string> WrapText(string text, float maxWidth)
    {
        var line = new System.Text.StringBuilder();
        float lineWidth = 0;
        foreach (char ch in text)
        {
            if (ch == '\n')
            {
                yield return line.ToString();
                line.Clear();
                lineWidth = 0;
                continue;
            }

            float charWidth = UiTheme.Font.GetStringSize(ch.ToString(), HorizontalAlignment.Left, -1, BodyFontSize).X;
            if (lineWidth + charWidth > maxWidth && line.Length > 0)
            {
                yield return line.ToString();
                line.Clear();
                lineWidth = 0;
            }

            line.Append(ch);
            lineWidth += charWidth;
        }

        if (line.Length > 0)
        {
            yield return line.ToString();
        }
    }

    private void ScrollBy(float delta)
    {
        float next = Mathf.Clamp(_scroll + delta, 0, _maxScroll);
        if (Mathf.Abs(next - _scroll) > 0.01f)
        {
            _scroll = next;
            QueueRedraw();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouse
            && mouse.Pressed
            && (mouse.ButtonIndex == MouseButton.WheelUp || mouse.ButtonIndex == MouseButton.WheelDown))
        {
            ScrollBy(mouse.ButtonIndex == MouseButton.WheelUp ? -60 : 60);
            return;
        }

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            switch (key.Keycode)
            {
                case Key.Escape:
                    GetTree().Quit();
                    break;
                case Key.Down:
                case Key.S:
                    ScrollBy(40);
                    break;
                case Key.Up:
                case Key.W:
                    ScrollBy(-40);
                    break;
                case Key.Pagedown:
                    ScrollBy((float)GameSession.WindowHeight - ViewTop - ViewBottomPadding);
                    break;
                case Key.Pageup:
                    ScrollBy(-((float)GameSession.WindowHeight - ViewTop - ViewBottomPadding));
                    break;
                case Key.Home:
                    ScrollBy(-_maxScroll);
                    break;
                case Key.End:
                    ScrollBy(_maxScroll);
                    break;
            }
        }
    }

    public override void _Draw()
    {
        float windowWidth = (float)GameSession.WindowWidth;
        float windowHeight = (float)GameSession.WindowHeight;
        float viewHeight = windowHeight - ViewTop - ViewBottomPadding;
        float contentWidth = windowWidth - Margin * 2 - 24;

        // 整窗浅灰底 + 白内容框（和原版一致的 2px 灰边）。
        DrawRect(new Rect2(0, 0, windowWidth, windowHeight), Color.Color8(246, 246, 246));
        var box = new Rect2(Margin, ViewTop, contentWidth + 20, viewHeight);
        DrawRect(box, Colors.White);
        DrawRect(box, Color.Color8(200, 200, 200), false, 2.0f);

        DrawTitle(text: "配置有错误，游戏没有开始", fontSize: TitleFontSize, color: Color.Color8(170, 30, 30), top: 28);
        DrawTitle(text: $"共 {_errors.Count} 条错误", fontSize: CountFontSize, color: Color.Color8(90, 90, 90), top: 72);

        // 错误列表：按滚动量逐行画，落在内容框外的行直接跳过（相当于原版的内容裁剪）。
        float ascent = UiTheme.Font.GetAscent(BodyFontSize);
        float descent = UiTheme.Font.GetDescent(BodyFontSize);
        foreach ((string text, float top) in _lines)
        {
            float y = ViewTop + BodyPadding - _scroll + top;
            if (y + BodyLineHeight <= ViewTop || y >= ViewTop + viewHeight)
            {
                continue;
            }

            if (y >= ViewTop && y + BodyLineHeight <= ViewTop + viewHeight)
            {
                float baseline = y + (BodyLineHeight - (ascent + descent)) * 0.5f + ascent;
                DrawString(UiTheme.Font, new Vector2(Margin + BodyPadding, baseline), text,
                    HorizontalAlignment.Left, -1, BodyFontSize, Color.Color8(35, 35, 35));
            }
        }

        DrawScrollbar(windowWidth, viewHeight);
        float hintAscent = UiTheme.Font.GetAscent(HintFontSize);
        DrawString(UiTheme.Font, new Vector2(Margin, windowHeight - 36 + hintAscent),
            "滚轮 / 方向键 / PageUp PageDown 滚动    ESC 或关闭窗口退出",
            HorizontalAlignment.Left, -1, HintFontSize, Color.Color8(100, 100, 100));
    }

    /// <summary>按头顶对齐画一行标题（top 是文字上沿，和 Python pos 的语义一致）。</summary>
    private void DrawTitle(string text, int fontSize, Color color, float top)
    {
        float ascent = UiTheme.Font.GetAscent(fontSize);
        DrawString(UiTheme.Font, new Vector2(Margin, top + ascent), text,
            HorizontalAlignment.Left, -1, fontSize, color);
    }

    private void DrawScrollbar(float windowWidth, float viewHeight)
    {
        if (_maxScroll <= 0.5f)
        {
            return;
        }

        var track = new Rect2(windowWidth - Margin - 4, ViewTop + 10, 6, viewHeight - 20);
        DrawRect(track, Color.Color8(225, 225, 225));
        float visibleHeight = viewHeight - BodyPadding * 2;
        float thumbHeight = Mathf.Max(30f, track.Size.Y * visibleHeight / Mathf.Max(1f, _totalHeight));
        thumbHeight = Mathf.Min(thumbHeight, track.Size.Y);
        float travel = track.Size.Y - thumbHeight;
        float thumbTop = track.Position.Y + travel * (_scroll / _maxScroll);
        DrawRect(new Rect2(track.Position.X, thumbTop, track.Size.X, thumbHeight), Color.Color8(150, 150, 150));
    }
}
