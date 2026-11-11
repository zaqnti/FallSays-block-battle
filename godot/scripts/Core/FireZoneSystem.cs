using System;
using System.Collections.Generic;

namespace BallGame.Core;

/// <summary>
/// 一片地面火焰区（对应 Python 版 fire_zone_list 里的一个 dict）。
/// 火焰区属于创建者所在的阵营：同阵营的方块走进来不会被点燃（有【烧伤免疫】的也不会），
/// 其它方块第一次走进去时按 进入等级 / 进入层数 叠一层烧伤。
/// </summary>
public sealed class FireZoneState
{
    /// <summary>创建者所在阵营（None 表示没有阵营）。</summary>
    public string? Team { get; init; }

    /// <summary>圆心 x。</summary>
    public double CenterX { get; init; }

    /// <summary>圆心 y。</summary>
    public double CenterY { get; init; }

    /// <summary>半径。</summary>
    public double Radius { get; init; }

    /// <summary>剩余存在时间（秒）。</summary>
    public double TimeLeft { get; set; }

    /// <summary>走进去时叠的烧伤等级。</summary>
    public double EnterBurnLevel { get; init; }

    /// <summary>走进去时叠的烧伤层数。</summary>
    public double EnterBurnStacks { get; init; }

    /// <summary>上一步已经站在火焰区里的方块（用来判断“刚走进来”）。</summary>
    public HashSet<BallState> Inside { get; } = new();
}

/// <summary>
/// 地面火焰区系统（P2-4c）：
///   · 火焰区由“种火”技能生成（碰撞 / 撞墙 两种触发，撞墙的更大、持续更久）；
///   · 同阵营且圆心距 ≤ 2 的两片火焰区会合并（刷新持续时间，不新增）；
///   · 每步先倒计时、到点熄灭；再对“刚走进来”的敌方方块叠烧伤（已站在里面不重复叠）。
///
/// 规则来源：Python 版 主程序.py 的 spawn_fire_zone 与 step_physics 的火焰区结算段，
/// 按功能逻辑重写；贴图 / 动画 / 伤害数字不在这里实现（属于界面切片）。
/// </summary>
public static class FireZoneSystem
{
    /// <summary>生成一片火焰区；同一阵营且圆心距 ≤ 2 的已存在火焰区会合并刷新。</summary>
    public static FireZoneState? Spawn(
        BattleWorld world,
        BallState creator,
        double centerX,
        double centerY,
        bool fromWall)
    {
        SkillRule? skill = SkillParams.GetSkill(world.Rules, creator, "plant_fire");
        if (skill is null)
        {
            return null;
        }

        double sizeRatio = SkillParams.EffectNumber(skill, "种火", "大小比例", 0.8);
        double wallRadiusMultiplier = SkillParams.EffectNumber(skill, "种火", "撞墙半径倍数", 2.5);
        double duration = SkillParams.EffectNumber(skill, "种火", "持续时间", 4.8);
        double wallDurationMultiplier = SkillParams.EffectNumber(skill, "种火", "撞墙持续时间倍数", 1.5);

        double diameter = creator.HitboxWidth * sizeRatio;
        if (fromWall)
        {
            diameter *= wallRadiusMultiplier;
            duration *= wallDurationMultiplier;
        }

        double radius = diameter / 2.0;
        double enterLevel = SkillParams.EffectNumber(skill, "种火", "进入等级", 1.0);
        double enterStacks = SkillParams.EffectNumber(skill, "种火", "进入层数", 0.0);

        // 合并：同阵营、圆心距 ≤ 2.0 的火焰区只刷新时间，不新增。
        foreach (FireZoneState existing in world.FireZones)
        {
            if (existing.Team != creator.Team)
            {
                continue;
            }

            double dx = existing.CenterX - centerX;
            double dy = existing.CenterY - centerY;
            if (Math.Sqrt(dx * dx + dy * dy) <= 2.0)
            {
                existing.TimeLeft = Math.Max(existing.TimeLeft, duration);
                return existing;
            }
        }

        var zone = new FireZoneState
        {
            Team = creator.Team,
            CenterX = centerX,
            CenterY = centerY,
            Radius = radius,
            TimeLeft = duration,
            EnterBurnLevel = enterLevel,
            EnterBurnStacks = enterStacks,
        };
        world.FireZones.Add(zone);
        BattleRecorder.Event($"{creator.Name} 点燃火焰区（半径 {BattleRecorder.Number(radius)}，持续 {BattleRecorder.Number(duration)} 秒）");
        return zone;
    }

    /// <summary>每步推进火焰区：倒计时熄灭 + 对新走进来的敌方方块叠烧伤。</summary>
    public static void Update(BattleWorld world, double dt)
    {
        for (int i = world.FireZones.Count - 1; i >= 0; i--)
        {
            FireZoneState zone = world.FireZones[i];
            zone.TimeLeft -= dt;
            if (zone.TimeLeft <= 0.0)
            {
                world.FireZones.RemoveAt(i);
                BattleRecorder.Event($"火焰区熄灭（{BattleRecorder.Number(zone.CenterX)}, {BattleRecorder.Number(zone.CenterY)}）");
                continue;
            }

            var currentInside = new HashSet<BallState>();
            foreach (BallState ball in world.Balls)
            {
                if (!ball.IsAlive)
                {
                    continue;
                }

                double dx = ball.CenterX - zone.CenterX;
                double dy = ball.CenterY - zone.CenterY;
                if (Math.Sqrt(dx * dx + dy * dy) > zone.Radius + ball.Radius)
                {
                    continue;
                }

                currentInside.Add(ball);

                // 同阵营且没有【烧伤免疫】的方块不会被自己家的火焰点燃。
                if (ball.Team is not null && ball.Team == zone.Team && !ball.HasEffect("immune_burn"))
                {
                    continue;
                }

                // 已经站在里面不重复叠；刚走进来才叠一次。
                if (zone.Inside.Contains(ball))
                {
                    continue;
                }

                StatusSystem.ApplyBurn(world, ball, zone.EnterBurnLevel, zone.EnterBurnStacks);
            }

            zone.Inside.Clear();
            foreach (BallState ball in currentInside)
            {
                zone.Inside.Add(ball);
            }
        }
    }
}
