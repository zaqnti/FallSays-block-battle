using System;
using System.Collections.Generic;

namespace BallGame.Core;

/// <summary>一颗飞行中的电球。</summary>
public sealed class ElectricBallState
{
    /// <summary>发射时发射者所在的阵营（隐藏电极阵营也算一个阵营）。</summary>
    public string? Team { get; init; }

    /// <summary>中心坐标。</summary>
    public double X { get; set; }

    /// <summary>中心坐标。</summary>
    public double Y { get; set; }

    /// <summary>单位方向向量。</summary>
    public double DirX { get; set; }

    /// <summary>单位方向向量。</summary>
    public double DirY { get; set; }

    /// <summary>追踪目标（飞行中可能被消灭）。</summary>
    public BallState? Target { get; set; }

    /// <summary>剩余追踪时间（秒）。</summary>
    public double HomingLeft { get; set; }

    /// <summary>碰撞半径。</summary>
    public double Radius { get; init; }
}

/// <summary>
/// 电球系统（P2-4c）：
///   负极方块在“充能加成期间再次收到球”时发射电球；
///   连发惩罚：electric_heat 每成功发射一次 +0.5 秒，发射失败概率 = min(1, 条数 × 0.4)；
///   电球追踪最近的敌人 3 秒、之后直线飞行，命中任意敌方方块造成 25 点雷电伤害后消失，
///   边缘碰到四面任意一堵墙立即消失（穿过自己人不消失）。
///
/// 规则来源：Python 版 主程序.py 的 fire_electric_ball / update_electric_balls /
/// electric_ball_fail_chance / is_enemy_block，按功能逻辑重写。
/// </summary>
public static class ElectricBallSystem
{
    /// <summary>发射一颗电球；返回 null 表示本次因连发惩罚而失败（不发射也不加惩罚）。</summary>
    public static ElectricBallState? Fire(BattleWorld world, BallState negative)
    {
        PoleRules rules = world.Rules.Pole;

        double failChance = Math.Min(1.0, negative.ElectricHeat.Count * rules.ElectricBallHeatFailChance);
        if (world.Random.NextDouble() < failChance)
        {
            BattleRecorder.Event($"{negative.Name} 电球过热，这次发射失败");
            return null;
        }

        negative.ElectricHeat.Add(rules.ElectricBallHeatSeconds);

        BallState? target = FindNearestEnemy(world, negative);
        double dirX = 1.0;
        double dirY = 0.0;
        if (target is not null)
        {
            double dx = target.CenterX - negative.CenterX;
            double dy = target.CenterY - negative.CenterY;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance > 0.001)
            {
                dirX = dx / distance;
                dirY = dy / distance;
            }
        }

        var ball = new ElectricBallState
        {
            Team = negative.Team,
            X = negative.CenterX,
            Y = negative.CenterY,
            DirX = dirX,
            DirY = dirY,
            Target = target,
            HomingLeft = rules.ElectricBallHomingSeconds,
            Radius = rules.ElectricBallRadius,
        };
        world.ElectricBalls.Add(ball);
        BattleRecorder.Event(target is null
            ? $"{negative.Name} 发射电球（没有目标，直线飞出）"
            : $"{negative.Name} 发射电球，锁定 {target.Name}");
        return ball;
    }

    /// <summary>每步推进电球：冷却衰减、追踪转向、移动、撞墙消失、命中敌方扣血。</summary>
    public static void Update(BattleWorld world, double dt)
    {
        PoleRules rules = world.Rules.Pole;

        // 连发惩罚的冷却：每条电球热量计时都在衰减，到 0 就删掉。
        foreach (BallState ball in world.Balls)
        {
            if (ball.ElectricHeat.Count == 0)
            {
                continue;
            }

            for (int i = ball.ElectricHeat.Count - 1; i >= 0; i--)
            {
                ball.ElectricHeat[i] -= dt;
                if (ball.ElectricHeat[i] <= 0.0)
                {
                    ball.ElectricHeat.RemoveAt(i);
                }
            }
        }

        for (int i = world.ElectricBalls.Count - 1; i >= 0; i--)
        {
            ElectricBallState bullet = world.ElectricBalls[i];

            // 追踪：只在 homing_left > 0 且目标还在场上时生效，否则保持原方向直线飞。
            if (bullet.HomingLeft > 0.0 && bullet.Target is not null)
            {
                bullet.HomingLeft -= dt;
                if (bullet.Target.IsAlive && world.Balls.Contains(bullet.Target))
                {
                    double dx = bullet.Target.CenterX - bullet.X;
                    double dy = bullet.Target.CenterY - bullet.Y;
                    double distance = Math.Sqrt(dx * dx + dy * dy);
                    if (distance > 0.001)
                    {
                        bullet.DirX = dx / distance;
                        bullet.DirY = dy / distance;
                    }
                }
            }

            bullet.X += bullet.DirX * rules.ElectricBallSpeed * dt;
            bullet.Y += bullet.DirY * rules.ElectricBallSpeed * dt;

            // 边缘碰到四面任意一堵墙 → 立刻消失。
            if (bullet.X < world.Area.Left || bullet.X > world.Area.Right ||
                bullet.Y < world.Area.Top || bullet.Y > world.Area.Bottom)
            {
                world.ElectricBalls.RemoveAt(i);
                BattleRecorder.Event("电球撞到墙，消失");
                continue;
            }

            // 命中判定：两圆心距 ≤ 电球半径 + 方块碰撞箱半径。
            BallState? hit = null;
            foreach (BallState ball in world.Balls)
            {
                if (!ball.IsAlive || !IsEnemy(ball, bullet.Team))
                {
                    continue;
                }

                double dx = ball.CenterX - bullet.X;
                double dy = ball.CenterY - bullet.Y;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                if (distance <= bullet.Radius + ball.Radius)
                {
                    hit = ball;
                    break;
                }
            }

            if (hit is null)
            {
                continue;
            }

            world.ElectricBalls.RemoveAt(i);
            BattleRecorder.Event($"电球命中 {hit.Name}");
            DamageSystem.ApplyDamageToBall(
                world,
                hit,
                rules.ElectricBallDamage,
                new DamageContext
                {
                    Type = DamageType.Lightning,
                    Kind = DamageKind.Attack,
                    Source = DamageSource.Block,
                    Subtype = DamageSubtype.None,
                    Attacker = null,
                });
        }
    }

    /// <summary>
    /// 判断方块是不是电球的敌人：双方阵营都非空且相同 → 自己人（电球穿过）；
    /// 其余（包括无阵营方块）都算敌人。
    /// </summary>
    public static bool IsEnemy(BallState ball, string? projectileTeam)
    {
        if (ball.Team is not null && projectileTeam is not null && ball.Team == projectileTeam)
        {
            return false;
        }

        return true;
    }

    /// <summary>找距离负极最近的敌人（没有返回 null）。</summary>
    private static BallState? FindNearestEnemy(BattleWorld world, BallState negative)
    {
        BallState? best = null;
        double bestDistance = double.MaxValue;
        foreach (BallState ball in world.Balls)
        {
            if (!ball.IsAlive || !IsEnemy(ball, negative.Team))
            {
                continue;
            }

            double dx = ball.CenterX - negative.CenterX;
            double dy = ball.CenterY - negative.CenterY;
            double distance = dx * dx + dy * dy;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = ball;
            }
        }

        return best;
    }
}
