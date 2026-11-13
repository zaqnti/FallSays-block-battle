using System;
using System.Collections.Generic;

namespace BallGame.Core;

/// <summary>
/// 战斗事件的种类。核心（Core）只负责说明“发生了什么”，
/// 具体显示成什么文字、播什么音、飘什么数字，由界面层订阅后自己决定。
/// </summary>
public enum BattleEventKind
{
    /// <summary>两个方块本步第一次撞上（同一对方块连续贴着不会重复发）。</summary>
    ContactStarted,

    /// <summary>方块本步第一次贴上墙（角上可能同时贴两面）。</summary>
    WallContactStarted,

    /// <summary>方块刚走进一片火焰区（站在里面不重复发）。</summary>
    FireZoneEntered,

    /// <summary>电球命中了敌方方块。</summary>
    ElectricBallHit,

    /// <summary>电球撞到墙并消失。</summary>
    ElectricBallWallHit,

    /// <summary>火焰区被点燃（生成）。</summary>
    FireZoneSpawned,

    /// <summary>火焰区到时间熄灭。</summary>
    FireZoneExpired,

    /// <summary>电球发射成功。</summary>
    ElectricBallFired,

    /// <summary>电球因过热发射失败。</summary>
    ElectricBallOverheat,

    /// <summary>充能球从正极出发。</summary>
    ChargeBallLaunched,

    /// <summary>充能球到达终点（只用于给表现层订阅，不直接产生文字）。</summary>
    ChargeBallArrived,

    /// <summary>负极获得充能加成。</summary>
    ChargeBoostGained,

    /// <summary>充能层数变化（还没满）。</summary>
    ChargeCountChanged,

    /// <summary>正极充能充满。</summary>
    ChargeFullPositive,

    /// <summary>负极充能充满。</summary>
    ChargeFullNegative,

    /// <summary>负极充满后回复生命。</summary>
    ChargeFullHeal,

    /// <summary>正极充满后给整条电集团的正极回血（逐个方块发）。</summary>
    PositiveFullHeal,
}

/// <summary>
/// 一条战斗事件（纯数据）。事件里拿的是方块对象本身，不是拼好的文字；
/// 需要文字的一方（如作战记录渲染器）再自己取名字、组句子。
/// </summary>
public readonly struct BattleEvent
{
    /// <summary>事件种类。</summary>
    public BattleEventKind Kind { get; init; }

    /// <summary>事件里的 A 方（接触事件为主动/先被遍历到的一方）。</summary>
    public BallState? A { get; init; }

    /// <summary>事件里的 B 方。</summary>
    public BallState? B { get; init; }

    /// <summary>本次接触是否发生在同一阵营之间。</summary>
    public bool SameTeam { get; init; }

    /// <summary>事件里的方块（墙接触等单个方块的事件用）。</summary>
    public BallState? Ball { get; init; }

    /// <summary>贴到了哪几面墙（墙接触事件用；其它事件为 None）。</summary>
    public WallSide Wall { get; init; }

    /// <summary>接触点 x（墙接触事件用）。</summary>
    public double ContactX { get; init; }

    /// <summary>接触点 y（墙接触事件用）。</summary>
    public double ContactY { get; init; }

    /// <summary>刚走进去的火焰区（火焰区进入事件用）。</summary>
    public FireZoneState? Zone { get; init; }

    /// <summary>发生接触的电球（电球命中/撞墙事件用）。</summary>
    public ElectricBallState? ElectricBall { get; init; }

    /// <summary>充能球（充能球事件用）。</summary>
    public ChargeBallState? ChargeBall { get; init; }

    /// <summary>
    /// 发生事件的世界（充能类事件渲染要读规则里的数值/上限）。
    /// 只是引用，不产生新对象；不参与仿真判定。
    /// </summary>
    public BattleWorld? World { get; init; }

    /// <summary>构造一条“刚撞上”事件。</summary>
    public static BattleEvent ContactStarted(BallState a, BallState b, bool sameTeam)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.ContactStarted,
            A = a,
            B = b,
            SameTeam = sameTeam,
        };
    }

    /// <summary>构造一条“方块刚贴上墙”事件。</summary>
    public static BattleEvent WallContactStarted(BallState ball, WallSide wall, double contactX, double contactY)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.WallContactStarted,
            Ball = ball,
            Wall = wall,
            ContactX = contactX,
            ContactY = contactY,
        };
    }

    /// <summary>构造一条“方块刚走进火焰区”事件。</summary>
    public static BattleEvent FireZoneEntered(BallState ball, FireZoneState zone)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.FireZoneEntered,
            Ball = ball,
            Zone = zone,
        };
    }

    /// <summary>构造一条“电球命中方块”事件。</summary>
    public static BattleEvent ElectricBallHit(BallState hit, ElectricBallState bullet)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.ElectricBallHit,
            Ball = hit,
            ElectricBall = bullet,
        };
    }

    /// <summary>构造一条“电球撞墙”事件。</summary>
    public static BattleEvent ElectricBallWallHit(ElectricBallState bullet)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.ElectricBallWallHit,
            ElectricBall = bullet,
        };
    }

    /// <summary>构造一条“火焰区生成”事件。</summary>
    public static BattleEvent FireZoneSpawned(BallState creator, FireZoneState zone)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.FireZoneSpawned,
            Ball = creator,
            Zone = zone,
        };
    }

    /// <summary>构造一条“火焰区熄灭”事件。</summary>
    public static BattleEvent FireZoneExpired(FireZoneState zone)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.FireZoneExpired,
            Zone = zone,
        };
    }

    /// <summary>构造一条“电球发射成功”事件。</summary>
    public static BattleEvent ElectricBallFired(BallState shooter, ElectricBallState bullet)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.ElectricBallFired,
            Ball = shooter,
            ElectricBall = bullet,
        };
    }

    /// <summary>构造一条“电球过热失败”事件。</summary>
    public static BattleEvent ElectricBallOverheat(BallState shooter)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.ElectricBallOverheat,
            Ball = shooter,
        };
    }

    /// <summary>构造一条“充能球出发”事件。</summary>
    public static BattleEvent ChargeBallLaunched(ChargeBallState ball)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.ChargeBallLaunched,
            ChargeBall = ball,
        };
    }

    /// <summary>构造一条“充能球到达终点”事件。</summary>
    public static BattleEvent ChargeBallArrived(ChargeBallState ball)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.ChargeBallArrived,
            ChargeBall = ball,
        };
    }

    /// <summary>构造一条“负极获得充能加成”事件。</summary>
    public static BattleEvent ChargeBoostGained(BallState ball, BattleWorld world)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.ChargeBoostGained,
            Ball = ball,
            World = world,
        };
    }

    /// <summary>构造一条“充能层数变化”事件。</summary>
    public static BattleEvent ChargeCountChanged(BallState ball, BattleWorld world)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.ChargeCountChanged,
            Ball = ball,
            World = world,
        };
    }

    /// <summary>构造一条“正极充能充满”事件。</summary>
    public static BattleEvent ChargeFullPositive(BallState ball)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.ChargeFullPositive,
            Ball = ball,
        };
    }

    /// <summary>构造一条“负极充能充满”事件。</summary>
    public static BattleEvent ChargeFullNegative(BallState ball)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.ChargeFullNegative,
            Ball = ball,
        };
    }

    /// <summary>构造一条“负极充满回血”事件。</summary>
    public static BattleEvent ChargeFullHeal(BallState ball, BattleWorld world)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.ChargeFullHeal,
            Ball = ball,
            World = world,
        };
    }

    /// <summary>构造一条“正极充满回血（逐个成员）”事件。</summary>
    public static BattleEvent PositiveFullHeal(BallState ball, BattleWorld world)
    {
        return new BattleEvent
        {
            Kind = BattleEventKind.PositiveFullHeal,
            Ball = ball,
            World = world,
        };
    }
}

/// <summary>
/// 战斗事件的接收者。核心在事件发生的当步同步调用它，因此记录/表现的顺序与战斗逻辑一致。
/// </summary>
public interface IBattleEventSink
{
    /// <summary>收到一条战斗事件。</summary>
    void OnBattleEvent(in BattleEvent battleEvent);
}

/// <summary>
/// 战斗事件总线：核心系统只管发事件，不关心谁在听。
/// 界面层在程序启动时订阅一次即可；没有订阅者时事件会被直接丢掉（不影响战斗）。
/// </summary>
public static class BattleEventBus
{
    private static readonly List<IBattleEventSink> Sinks = new();

    /// <summary>当前订阅者数量（只读，供验收检查）。</summary>
    public static int SinkCount => Sinks.Count;

    /// <summary>订阅事件；重复订阅同一个对象只算一次。</summary>
    public static void Subscribe(IBattleEventSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        if (!Sinks.Contains(sink))
        {
            Sinks.Add(sink);
        }
    }

    /// <summary>取消订阅。</summary>
    public static void Unsubscribe(IBattleEventSink sink)
    {
        Sinks.Remove(sink);
    }

    /// <summary>
    /// 发出一条事件。先复制订阅者列表，允许接收者在回调里订阅/退订而不会改坏遍历。
    /// </summary>
    public static void Emit(in BattleEvent battleEvent)
    {
        if (Sinks.Count == 0)
        {
            return;
        }

        IBattleEventSink[] snapshot = Sinks.ToArray();
        foreach (IBattleEventSink sink in snapshot)
        {
            sink.OnBattleEvent(in battleEvent);
        }
    }
}
