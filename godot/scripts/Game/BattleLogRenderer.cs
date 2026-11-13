using BallGame.Core;

namespace BallGame.Game;

/// <summary>
/// 把战斗事件渲染成作战记录文字的唯一地方。
/// 核心只发事件，这里决定“撞上”“火焰区熄灭”这类事件写成什么中文；以后要改措辞只改这一个文件。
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
    /// 文字必须与拆分前逐字一致（包括全角括号、空格和数字格式），数字统一走 BattleRecorder.Number。
    /// </summary>
    public static string Render(in BattleEvent battleEvent)
    {
        switch (battleEvent.Kind)
        {
            case BattleEventKind.ContactStarted:
                if (battleEvent.A is null || battleEvent.B is null)
                {
                    return "";
                }

                string contact = $"{battleEvent.A.Name} 撞上 {battleEvent.B.Name}";
                return battleEvent.SameTeam ? contact + "（同队，只弹开）" : contact;

            case BattleEventKind.FireZoneSpawned:
                if (battleEvent.Ball is null || battleEvent.Zone is null)
                {
                    return "";
                }

                return $"{battleEvent.Ball.Name} 点燃火焰区（半径 {Num(battleEvent.Zone.Radius)}，持续 {Num(battleEvent.Zone.TimeLeft)} 秒）";

            case BattleEventKind.FireZoneExpired:
                if (battleEvent.Zone is null)
                {
                    return "";
                }

                return $"火焰区熄灭（{Num(battleEvent.Zone.CenterX)}, {Num(battleEvent.Zone.CenterY)}）";

            case BattleEventKind.ElectricBallOverheat:
                return battleEvent.Ball is null ? "" : $"{battleEvent.Ball.Name} 电球过热，这次发射失败";

            case BattleEventKind.ElectricBallFired:
                if (battleEvent.Ball is null || battleEvent.ElectricBall is null)
                {
                    return "";
                }

                return battleEvent.ElectricBall.Target is null
                    ? $"{battleEvent.Ball.Name} 发射电球（没有目标，直线飞出）"
                    : $"{battleEvent.Ball.Name} 发射电球，锁定 {battleEvent.ElectricBall.Target.Name}";

            case BattleEventKind.ElectricBallWallHit:
                return "电球撞到墙，消失";

            case BattleEventKind.ElectricBallHit:
                return battleEvent.Ball is null ? "" : $"电球命中 {battleEvent.Ball.Name}";

            case BattleEventKind.ChargeBallLaunched:
                if (battleEvent.ChargeBall is null)
                {
                    return "";
                }

                return $"{battleEvent.ChargeBall.From.Name} 向 {battleEvent.ChargeBall.To.Name} 发射充能球";

            case BattleEventKind.ChargeBoostGained:
                if (battleEvent.Ball is null || battleEvent.World is null)
                {
                    return "";
                }

                return $"{battleEvent.Ball.Name} 获得充能加成（{Num(battleEvent.World.Rules.Pole.NegativeBoostSeconds)} 秒）";

            case BattleEventKind.ChargeCountChanged:
                if (battleEvent.Ball is null || battleEvent.World is null)
                {
                    return "";
                }

                int max = battleEvent.Ball.IsPositive
                    ? battleEvent.World.Rules.Pole.PositiveChargeMax
                    : battleEvent.World.Rules.Pole.NegativeChargeMax;
                return $"{battleEvent.Ball.Name} 充能 {battleEvent.Ball.ChargeCount}/{max}";

            case BattleEventKind.ChargeFullPositive:
                return battleEvent.Ball is null
                    ? ""
                    : $"{battleEvent.Ball.Name} 充能充满：给整条电集团的正极回血";

            case BattleEventKind.ChargeFullNegative:
                return battleEvent.Ball is null ? "" : $"{battleEvent.Ball.Name} 充能充满";

            case BattleEventKind.ChargeFullHeal:
                if (battleEvent.Ball is null || battleEvent.World is null)
                {
                    return "";
                }

                return $"{battleEvent.Ball.Name} 充满回复 {Num(battleEvent.World.Rules.Pole.NegativeFullHeal)} 生命（现在 {Num(battleEvent.Ball.Hp)}/{Num(battleEvent.Ball.MaxHp)}）";

            case BattleEventKind.PositiveFullHeal:
                if (battleEvent.Ball is null || battleEvent.World is null)
                {
                    return "";
                }

                return $"{battleEvent.Ball.Name} 正极充满回血 +{Num(battleEvent.World.Rules.Pole.PositiveFullHeal)}（现在 {Num(battleEvent.Ball.Hp)}/{Num(battleEvent.Ball.MaxHp)}）";

            default:
                return "";
        }
    }

    /// <summary>数字格式统一走作战记录，保证与旧文字逐字一致。</summary>
    private static string Num(double value) => BattleRecorder.Number(value);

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
