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
