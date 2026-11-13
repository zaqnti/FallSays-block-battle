using BallGame.Core;

namespace BallGame.Game;

/// <summary>
/// 把战斗事件渲染成作战记录文字的唯一地方。
/// 核心只发事件，这里决定“撞上”这类事件写成什么中文；以后要改措辞只改这一个文件。
/// 渲染在事件发生的同一帧同步完成，所以记录顺序与战斗结算顺序完全一致。
/// </summary>
public sealed class BattleLogRenderer : IBattleEventSink
{
    private static BattleLogRenderer? _instance;

    /// <summary>程序启动时订阅一次；重复调用不会重复订阅。</summary>
    public static BattleLogRenderer Install()
    {
        if (_instance is null)
        {
            _instance = new BattleLogRenderer();
            BattleEventBus.Subscribe(_instance);
        }

        return _instance;
    }

    /// <summary>
    /// 把一条事件渲染成作战记录里的一行文字；不认识的种类返回空串。
    /// 文字必须与拆分前逐字一致（包括全角括号和空格）。
    /// </summary>
    public static string Render(in BattleEvent battleEvent)
    {
        if (battleEvent.Kind == BattleEventKind.ContactStarted &&
            battleEvent.A is not null &&
            battleEvent.B is not null)
        {
            string text = $"{battleEvent.A.Name} 撞上 {battleEvent.B.Name}";
            return battleEvent.SameTeam ? text + "（同队，只弹开）" : text;
        }

        return "";
    }

    /// <inheritdoc />
    public void OnBattleEvent(in BattleEvent battleEvent)
    {
        string text = Render(in battleEvent);
        if (text.Length > 0)
        {
            BattleRecorder.Event(text);
        }
    }
}
