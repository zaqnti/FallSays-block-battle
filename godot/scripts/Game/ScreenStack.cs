using Godot;

namespace BallGame.Game;

/// <summary>
/// 界面栈：主界面 / 自定义模式 / 战斗 / 赌斗场之间切换的唯一入口。
///
/// 规则：
///   · 同一时间只有一个界面在场景树里（旧界面一律 RemoveChild + QueueFree）；
///   · 从战斗/编辑器回主界面时，不销毁旧界面，而是“冻结收起”（保留整局进度），
///     点「自定义模式」再原样恢复；
///   · 收起时必须同时 Visible=false + ProcessMode=Disabled。只隐藏不移出场景树，
///     隐藏界面仍会抢 ESC 等输入（原先就踩过这个坑）。
///
/// 原先这套生命周期散在 Main.cs 的 ShowScreen / ShowMainMenu / ShowCustomMode /
/// DiscardPausedScreen 四个方法里，现在集中在这里。
/// </summary>
public sealed class ScreenStack
{
    private readonly Node _host;
    private Control? _screen;
    private Control? _paused;

    public ScreenStack(Node host)
    {
        _host = host;
    }

    /// <summary>当前正在显示的界面（可能是 null）。</summary>
    public Control? Current => _screen;

    /// <summary>
    /// 切到一个新界面，并销毁当前界面。
    /// discardPaused=true 时顺手丢掉上次冻结的旧进度（进入新玩法时用，避免恢复出过期对局）。
    /// </summary>
    public void Show(Control screen, bool discardPaused = false)
    {
        if (discardPaused)
        {
            DiscardPaused();
        }

        FreeCurrent();
        _screen = screen;
        _host.AddChild(screen);
    }

    /// <summary>把当前界面冻结收起来（回主界面时用）；进度保留，之后可用 ResumePaused 恢复。</summary>
    public void FreezeCurrent()
    {
        if (_screen is null)
        {
            return;
        }

        // 只保留最近一份冻结界面，避免旧对局越积越多。
        DiscardPaused();
        _paused = _screen;
        _paused.Visible = false;
        _paused.ProcessMode = Node.ProcessModeEnum.Disabled;
        _host.RemoveChild(_paused);
        _screen = null;
    }

    /// <summary>恢复之前冻结的界面；没有可恢复的就返回 false（调用方自己新开编辑器）。</summary>
    public bool ResumePaused()
    {
        if (_paused is null || !GodotObject.IsInstanceValid(_paused))
        {
            _paused = null;
            return false;
        }

        FreeCurrent();
        Control resume = _paused;
        _paused = null;
        resume.Visible = true;
        resume.ProcessMode = Node.ProcessModeEnum.Inherit;
        _host.AddChild(resume);
        _screen = resume;
        return true;
    }

    /// <summary>丢掉冻结的界面（进入赌斗场/编辑器等新玩法时用）。</summary>
    public void DiscardPaused()
    {
        if (_paused is null)
        {
            return;
        }

        _host.RemoveChild(_paused);
        _paused.QueueFree();
        _paused = null;
    }

    private void FreeCurrent()
    {
        if (_screen is null)
        {
            return;
        }

        _host.RemoveChild(_screen);
        _screen.QueueFree();
        _screen = null;
    }
}
