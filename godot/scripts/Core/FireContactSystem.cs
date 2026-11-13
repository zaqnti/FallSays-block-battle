using System.Collections.Generic;

namespace BallGame.Core;

/// <summary>
/// 一条“方块刚走进火焰区”的接触数据。只描述进入，不改任何状态。
/// 是否叠烧伤、叠多少，由 <see cref="FireZoneContactRuleRegistry"/> 里的规则决定。
/// </summary>
public readonly struct FireZoneContactEvent
{
    /// <summary>刚走进火焰区的方块。</summary>
    public BallState Ball { get; init; }

    /// <summary>走进的火焰区。</summary>
    public FireZoneState Zone { get; init; }
}

/// <summary>
/// 火焰区接触检测：只读地算出“这一步有哪些活着的方块站在区内”。
/// 圆的判定沿用旧版：圆心距 ≤ 火焰区半径 + 方块半径。
/// 结果顺序就是 <see cref="BattleWorld.Balls"/> 的顺序，不要改成按集合遍历。
/// </summary>
public static class FireContactSystem
{
    /// <summary>检测当前站在指定火焰区内的方块（按 Balls 正序，只含活着的）。</summary>
    public static List<BallState> DetectInside(BattleWorld world, FireZoneState zone)
    {
        var inside = new List<BallState>();
        foreach (BallState ball in world.Balls)
        {
            if (!ball.IsAlive)
            {
                continue;
            }

            double dx = ball.CenterX - zone.CenterX;
            double dy = ball.CenterY - zone.CenterY;
            if (System.Math.Sqrt(dx * dx + dy * dy) <= zone.Radius + ball.Radius)
            {
                inside.Add(ball);
            }
        }

        return inside;
    }
}

/// <summary>
/// 火焰区接触之后要执行的规则。与方块接触/墙接触一样按优先级排队；
/// 本轮只有“刚进入叠烧伤”一条，以后可加“进入提示/免疫”等处理器而不改主循环。
/// </summary>
public interface IFireZoneContactRule
{
    /// <summary>执行顺序，越小越先。</summary>
    int Priority { get; }

    /// <summary>稳定 id，用于排序和验收断言。</summary>
    string Id { get; }

    /// <summary>执行规则；返回 false 表示中止后续规则。</summary>
    bool Execute(BattleWorld world, in FireZoneContactEvent contact);
}

/// <summary>
/// 火焰区进入规则登记表：启动时按优先级 + id 排一次，之后按固定顺序执行。
/// </summary>
public static class FireZoneContactRuleRegistry
{
    /// <summary>已排好序的火焰区进入规则（只读，供验收检查顺序）。</summary>
    public static readonly IFireZoneContactRule[] Rules = BuildRules();

    /// <summary>按登记表顺序处理一次“刚走进火焰区”。</summary>
    public static void Handle(BattleWorld world, in FireZoneContactEvent contact)
    {
        foreach (IFireZoneContactRule rule in Rules)
        {
            if (!rule.Execute(world, in contact))
            {
                return;
            }
        }
    }

    private static IFireZoneContactRule[] BuildRules()
    {
        var rules = new IFireZoneContactRule[]
        {
            new ApplyEnterBurnRule(),
        };

        System.Array.Sort(rules, (left, right) =>
        {
            int byPriority = left.Priority.CompareTo(right.Priority);
            return byPriority != 0 ? byPriority : string.CompareOrdinal(left.Id, right.Id);
        });
        return rules;
    }

    /// <summary>P10：走进别人家的火焰区时叠一层烧伤；自己家且无【烧伤免疫】不叠。</summary>
    private sealed class ApplyEnterBurnRule : IFireZoneContactRule
    {
        public int Priority => 10;

        public string Id => "apply_enter_burn";

        public bool Execute(BattleWorld world, in FireZoneContactEvent contact)
        {
            BallState ball = contact.Ball;
            FireZoneState zone = contact.Zone;

            // 同阵营且没有【烧伤免疫】的方块不会被自己家的火焰点燃。
            if (ball.Team is not null && ball.Team == zone.Team && !ball.HasEffect("immune_burn"))
            {
                return true;
            }

            StatusSystem.ApplyBurn(world, ball, zone.EnterBurnLevel, zone.EnterBurnStacks);
            return true;
        }
    }
}
