using System;

namespace BallGame.Core;

/// <summary>
/// 贴到了哪几面墙。角上可能同时贴两面（比如左下角 = Left | Bottom）。
/// 用 flags 是为了让检测层一次说清楚“碰到了什么”，运动层再自己决定怎么钉位置。
/// </summary>
[Flags]
public enum WallSide
{
    /// <summary>没有贴墙。</summary>
    None = 0,

    /// <summary>左墙。</summary>
    Left = 1,

    /// <summary>右墙。</summary>
    Right = 2,

    /// <summary>上墙。</summary>
    Top = 4,

    /// <summary>下墙。</summary>
    Bottom = 8,
}

/// <summary>
/// 一条“方块刚贴上墙”的接触数据。只描述接触，不改任何状态；
/// 钉位置/反弹由 <see cref="IWallMotionPolicy"/> 决定，偏转/种火/技能触发由
/// <see cref="WallContactRuleRegistry"/> 里的规则决定。
/// </summary>
public readonly struct WallContactEvent
{
    /// <summary>贴墙的方块。</summary>
    public BallState Ball { get; init; }

    /// <summary>贴到了哪几面墙。</summary>
    public WallSide Sides { get; init; }

    /// <summary>墙内侧的可活动范围（运动策略要用它的边界把位置钉回去）。</summary>
    public RectF Area { get; init; }

    /// <summary>接触点 x（撞左右墙时就是墙面，否则是圆心 x）。</summary>
    public double ContactX { get; init; }

    /// <summary>接触点 y（撞上下墙时就是墙面，否则是圆心 y）。</summary>
    public double ContactY { get; init; }

    /// <summary>这次是否真的贴到了墙。</summary>
    public bool HasContact => Sides != WallSide.None;
}

/// <summary>
/// 墙的“判断运动”策略：接触检测发现贴墙后，由它决定怎么移动/反弹。
/// 默认实现与旧版逐位一致；以后要做“只接触、不反弹”的墙，换策略即可。
/// </summary>
public interface IWallMotionPolicy
{
    /// <summary>按接触数据修改方块的位置和速度。</summary>
    void Apply(BallState ball, in WallContactEvent contact);
}

/// <summary>
/// 默认的墙运动策略：撞到哪面墙，就把那一侧坐标钉在墙内侧，并把对应速度取反。
/// 顺序与旧版一致：先左右、再上下；角上两面墙同时处理。
/// </summary>
public sealed class StandardWallBouncePolicy : IWallMotionPolicy
{
    /// <summary>钉位置 + 速度取反（按墙的轴向处理）；同时记录墙施加的力。</summary>
    public void Apply(BallState ball, in WallContactEvent contact)
    {
        WallSide sides = contact.Sides;
        RectF area = contact.Area;
        double mass = ball.Mass;

        if ((sides & WallSide.Left) != 0)
        {
            ball.X = area.Left;
            double vx = ball.Vx;
            ball.Vx = -vx;
            // 墙施加的力：速度变化 = −2·vx → 冲量 = −2·m·vx → 力 = 冲量 ÷ ForceScale。
            // 撞左墙时 vx < 0，力为正（+x，把方块往场内侧推）；墙视为无限质量、固定不动。
            ball.LastForceX = -2.0 * mass * vx / ContactSystem.ForceScale;
        }
        else if ((sides & WallSide.Right) != 0)
        {
            ball.X = area.Right - ball.HitboxWidth;
            double vx = ball.Vx;
            ball.Vx = -vx;
            ball.LastForceX = -2.0 * mass * vx / ContactSystem.ForceScale;
        }

        if ((sides & WallSide.Top) != 0)
        {
            ball.Y = area.Top;
            double vy = ball.Vy;
            ball.Vy = -vy;
            ball.LastForceY = -2.0 * mass * vy / ContactSystem.ForceScale;
        }
        else if ((sides & WallSide.Bottom) != 0)
        {
            ball.Y = area.Bottom - ball.HitboxHeight;
            double vy = ball.Vy;
            ball.Vy = -vy;
            ball.LastForceY = -2.0 * mass * vy / ContactSystem.ForceScale;
        }
    }
}

/// <summary>
/// 墙接触检测：只看“移动后的位置有没有越过墙内侧”，不改任何状态、不消耗随机数。
/// 这里是墙这一路接触的唯一检测入口，<see cref="BattleWorld"/> 负责在移动后调用。
/// </summary>
public static class WallContactSystem
{
    /// <summary>检测方块当前是否贴墙；返回的接触点供种火/技能触发使用。</summary>
    public static WallContactEvent Detect(BallState ball, RectF area)
    {
        double left = ball.X;
        double right = ball.X + ball.HitboxWidth;
        double top = ball.Y;
        double bottom = ball.Y + ball.HitboxHeight;

        WallSide sides = WallSide.None;

        // 左右先判、上下后判，与旧版顺序一致（角上会同时记两面）。
        if (left <= area.Left)
        {
            sides |= WallSide.Left;
        }
        else if (right >= area.Right)
        {
            sides |= WallSide.Right;
        }

        if (top <= area.Top)
        {
            sides |= WallSide.Top;
        }
        else if (bottom >= area.Bottom)
        {
            sides |= WallSide.Bottom;
        }

        // 接触点：撞到哪面墙就取哪面墙的边，否则取圆心。
        // 注意这里在运动策略之前算，但左右/上下的“取墙面”结果与旧版先钉位置再算完全相同。
        double contactX = ball.CenterX;
        if ((sides & WallSide.Left) != 0)
        {
            contactX = area.Left;
        }
        else if ((sides & WallSide.Right) != 0)
        {
            contactX = area.Right;
        }

        double contactY = ball.CenterY;
        if ((sides & WallSide.Top) != 0)
        {
            contactY = area.Top;
        }
        else if ((sides & WallSide.Bottom) != 0)
        {
            contactY = area.Bottom;
        }

        return new WallContactEvent
        {
            Ball = ball,
            Sides = sides,
            Area = area,
            ContactX = contactX,
            ContactY = contactY,
        };
    }
}

/// <summary>
/// 墙接触之后要执行的规则。与方块-方块接触一样：只按优先级排队，
/// 不把“偏转 / 种火 / 撞墙技能”写死在移动函数里。
/// </summary>
public interface IWallContactRule
{
    /// <summary>执行顺序，越小越先。</summary>
    int Priority { get; }

    /// <summary>稳定 id，用于排序和验收断言。</summary>
    string Id { get; }

    /// <summary>执行规则；返回 false 表示中止后续规则。</summary>
    bool Execute(BattleWorld world, in WallContactEvent contact);
}

/// <summary>
/// 墙接触规则登记表：启动时按优先级 + id 排一次，之后按固定顺序执行。
/// 以后要调顺序只改 Priority，不动 <see cref="BattleWorld"/> 的移动代码。
/// </summary>
public static class WallContactRuleRegistry
{
    /// <summary>已排好序的墙接触规则（只读，供验收检查顺序）。</summary>
    public static readonly IWallContactRule[] Rules = BuildRules();

    /// <summary>按登记表顺序处理一次“刚贴上墙”。</summary>
    public static void Handle(BattleWorld world, in WallContactEvent contact)
    {
        foreach (IWallContactRule rule in Rules)
        {
            if (!rule.Execute(world, in contact))
            {
                return;
            }
        }
    }

    private static IWallContactRule[] BuildRules()
    {
        var rules = new IWallContactRule[]
        {
            new NudgeAxisRule(),
            new PlantFireRule(),
            new WallTriggerRule(),
        };

        Array.Sort(rules, (left, right) =>
        {
            int byPriority = left.Priority.CompareTo(right.Priority);
            return byPriority != 0 ? byPriority : string.CompareOrdinal(left.Id, right.Id);
        });
        return rules;
    }

    /// <summary>P10：正横/正竖速度随机偏 0.5~2°，防止贴墙后水平/垂直来回卡死。</summary>
    private sealed class NudgeAxisRule : IWallContactRule
    {
        public int Priority => 10;

        public string Id => "nudge_axis";

        public bool Execute(BattleWorld world, in WallContactEvent contact)
        {
            world.NudgeAxisAlignedDirection(contact.Ball);
            return true;
        }
    }

    /// <summary>P20：带 plant_fire 技能的方块撞墙时，在接触点种一团更大的火。</summary>
    private sealed class PlantFireRule : IWallContactRule
    {
        public int Priority => 20;

        public string Id => "plant_fire";

        public bool Execute(BattleWorld world, in WallContactEvent contact)
        {
            BallState ball = contact.Ball;
            if (!ball.HasSkill("plant_fire") ||
                StatusSystem.FrozenBlocksSkill(world.Rules, ball, "plant_fire"))
            {
                return true;
            }

            if (world.FireZoneSpawner is not null)
            {
                world.FireZoneSpawner(ball, contact.ContactX, contact.ContactY, true);
            }
            else
            {
                FireZoneSystem.Spawn(world, ball, contact.ContactX, contact.ContactY, fromWall: true);
            }

            return true;
        }
    }

    /// <summary>P30：通用技能的“撞墙”触发条件，携带接触点。</summary>
    private sealed class WallTriggerRule : IWallContactRule
    {
        public int Priority => 30;

        public string Id => "wall_trigger";

        public bool Execute(BattleWorld world, in WallContactEvent contact)
        {
            SkillEngine.RunGenericTrigger(
                world,
                contact.Ball,
                "撞墙",
                null,
                new EffectContext { X = contact.ContactX, Y = contact.ContactY });
            return true;
        }
    }
}
