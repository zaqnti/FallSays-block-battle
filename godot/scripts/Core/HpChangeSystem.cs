using System;

namespace BallGame.Core;

/// <summary>生命值变化类型：伤害 / 回血 / 复活。界面只按正负号决定红字、绿字，类型用于区分来源。</summary>
public enum HpChangeKind
{
    Damage,
    Heal,
    Revive,
}

/// <summary>
/// 一次实际生命值变化事件（<see cref="Delta"/> 不为 0）。给界面层生成飘字用：
/// 同一步里 10 次伤害就是 10 条事件、10 个数字；先掉血后回血也不会互相抵消。
/// 出生 / 召唤 / 只改生命上限都不算“效果造成的变化”，不记录。
/// </summary>
public sealed class HpChangeEvent
{
    /// <summary>生命值发生变化的方块。</summary>
    public required BallState Target { get; init; }

    /// <summary>有符号变化量：负数 = 掉血，正数 = 回血 / 复活。</summary>
    public required double Delta { get; init; }

    /// <summary>变化前的生命值。</summary>
    public required double HpBefore { get; init; }

    /// <summary>变化类型（伤害 / 回血 / 复活）。</summary>
    public HpChangeKind Kind { get; init; } = HpChangeKind.Heal;
}

/// <summary>
/// 生命值变化唯一入口：所有“效果造成的回血 / 复活”都必须走这里，由
/// <see cref="BattleWorld.HpChangeEvents"/> 记录本步事件，界面据此逐个生成飘字。
/// 掉血仍走 <see cref="DamageRules.ApplyDamageToBall"/>，它结算后也调用这里记录事件。
/// 出生 / 召唤时直接把生命设满不算效果变化，不要调用这里（否则一上场就冒数字）。
/// </summary>
public static class HpChangeSystem
{
    /// <summary>回血（不超过生命上限）。返回实际增加的生命值，界面按这个值显示绿字。</summary>
    public static double Heal(BattleWorld world, BallState ball, double amount)
    {
        if (amount <= 0.0)
        {
            return 0.0;
        }

        double before = ball.Hp;
        ball.Hp = Math.Min(ball.MaxHp, ball.Hp + amount);
        double delta = ball.Hp - before;
        if (delta > 0.0)
        {
            Record(world, ball, delta, before, HpChangeKind.Heal);
        }

        return delta;
    }

    /// <summary>复活：把生命直接设为指定值，记录一次正向事件（替身复活走这里）。</summary>
    public static void Revive(BattleWorld world, BallState ball, double hp)
    {
        double before = ball.Hp;
        ball.Hp = hp;
        double delta = hp - before;
        if (delta > 0.0)
        {
            Record(world, ball, delta, before, HpChangeKind.Revive);
        }
    }

    /// <summary>
    /// 伤害事件：由 <see cref="DamageRules.ApplyDamageToBall"/> 结算后调用。
    /// 飘字只显示实际生命变化：伤害大于剩余生命时最多显示结算前的生命值。
    /// </summary>
    public static void RecordDamage(BattleWorld world, BallState target, double hpLost, double hpBefore)
    {
        double shown = Math.Min(hpLost, Math.Max(0.0, hpBefore));
        if (shown > 0.0)
        {
            Record(world, target, -shown, hpBefore, HpChangeKind.Damage);
        }
    }

    /// <summary>写事件：只有界面层打开 <see cref="BattleWorld.CollectHpChangeEvents"/> 时才记，纯逻辑测试不受影响。</summary>
    private static void Record(BattleWorld world, BallState ball, double delta, double before, HpChangeKind kind)
    {
        if (!world.CollectHpChangeEvents)
        {
            return;
        }

        world.HpChangeEvents.Add(new HpChangeEvent
        {
            Target = ball,
            Delta = delta,
            HpBefore = before,
            Kind = kind,
        });
    }
}
