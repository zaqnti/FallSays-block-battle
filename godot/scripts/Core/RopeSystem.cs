using System;
using System.Collections.Generic;
using System.Linq;

namespace BallGame.Core;

/// <summary>
/// 绳子系统：创建 / 移除绳子、维护“连接距离”、每帧施加绳子拉力。
///
/// 对应 Python 版 主程序.py:8841-9190 的 update_connection_distances /
/// create_rope / remove_rope / apply_rope_physics 等逻辑。
/// 分层约定同前几个切片：这里只放纯规则，不读 JSON、不依赖 Godot。
/// </summary>
public static class RopeSystem
{
    /// <summary>
    /// 创建一条绳子（对应 Python 的 create_rope）。
    ///
    /// 长度规则：初始长度 = 两端中心距；
    /// 如果当前距离已经超过“最大长度”（default_length * (1 + toughness)），
    /// 就把 default_length 放大到“刚好装得下当前距离”，最大长度也改成当前距离
    /// （否则绳子一创建就会被判定为拉断/硬拉，出生即出问题）。
    /// </summary>
    public static RopeState CreateRope(BattleWorld world, string ropeId, BallState a, BallState b)
    {
        if (!world.Rules.RopeDefs.TryGetValue(ropeId, out RopeDef? def))
        {
            throw new ArgumentException($"未知的绳子类型“{ropeId}”：绳子图鉴里没有定义。", nameof(ropeId));
        }

        double length = Distance(a, b);
        double defaultLength = def.DefaultLength;
        double maxLength = def.DefaultLength * (1.0 + def.Toughness);
        if (length > maxLength)
        {
            defaultLength = def.Toughness > 0.0 ? length / (1.0 + def.Toughness) : length;
            maxLength = length;
        }

        var rope = new RopeState
        {
            Id = ropeId,
            DisplayName = def.DisplayName,
            BallA = a,
            BallB = b,
            Length = length,
            DefaultLength = defaultLength,
            Toughness = def.Toughness,
            PullExponent = def.PullExponent,
            MaxLength = maxLength,
            WillBreak = def.WillBreak,
            Price = def.Price,
            StuckTime = 0.0,
        };
        world.Ropes.Add(rope);
        UpdateConnectionDistances(world);
        BattleRecorder.Event($"绳子连接：{a.Name} ↔ {b.Name}（{def.DisplayName}）");

        // 导线连上“有阵营”和“没阵营”的电极时，把整条导线链的阵营同步过去。
        if (ropeId == "wire" && a.Team is not null && b.Team is null)
        {
            SyncTeamAlongWires(world, a);
        }

        return rope;
    }

    /// <summary>移除一条绳子，并重算连接距离。</summary>
    public static void RemoveRope(BattleWorld world, RopeState rope)
    {
        world.Ropes.Remove(rope);
        UpdateConnectionDistances(world);
        BattleRecorder.Event($"绳子断开：{rope.BallA.Name} ↔ {rope.BallB.Name}（{rope.DisplayName}）");
    }

    /// <summary>移除所有连着某个方块的绳子。</summary>
    public static void RemoveRopesWithBall(BattleWorld world, BallState ball)
    {
        bool removed = false;
        for (int i = world.Ropes.Count - 1; i >= 0; i--)
        {
            RopeState rope = world.Ropes[i];
            if (ReferenceEquals(rope.BallA, ball) || ReferenceEquals(rope.BallB, ball))
            {
                world.Ropes.RemoveAt(i);
                BattleRecorder.Event($"绳子断开：{rope.BallA.Name} ↔ {rope.BallB.Name}（{rope.DisplayName}）");
                removed = true;
            }
        }

        if (removed)
        {
            UpdateConnectionDistances(world);
        }
    }

    /// <summary>
    /// 重算所有方块的连接距离（对应 Python 的 update_connection_distances）：
    ///   · ConnectionDistances —— 沿所有绳子算的最短跳数（1 = 直接连接）；
    ///   · WireDistances —— 只沿 wire 导线算的最短跳数（电集团内部用）。
    /// </summary>
    public static void UpdateConnectionDistances(BattleWorld world)
    {
        var adjacencyAll = new Dictionary<BallState, List<BallState>>();
        var adjacencyWire = new Dictionary<BallState, List<BallState>>();
        foreach (BallState ball in world.Balls)
        {
            adjacencyAll[ball] = new List<BallState>();
            adjacencyWire[ball] = new List<BallState>();
        }

        foreach (RopeState rope in world.Ropes)
        {
            if (!adjacencyAll.TryGetValue(rope.BallA, out List<BallState>? listA) ||
                !adjacencyAll.TryGetValue(rope.BallB, out List<BallState>? listB))
            {
                continue; // 某一端已经不在场上了，这条绳子作废
            }

            listA.Add(rope.BallB);
            listB.Add(rope.BallA);
            if (rope.Id == "wire")
            {
                adjacencyWire[rope.BallA].Add(rope.BallB);
                adjacencyWire[rope.BallB].Add(rope.BallA);
            }
        }

        foreach (BallState ball in world.Balls)
        {
            ball.ConnectionDistances.Clear();
            FillDistances(ball.ConnectionDistances, ball, adjacencyAll);
            ball.WireDistances.Clear();
            FillDistances(ball.WireDistances, ball, adjacencyWire);
        }
    }

    /// <summary>从 start 出发做 BFS，把“到每个可达方块的绳子根数”写进 target。</summary>
    private static void FillDistances(
        Dictionary<BallState, int> target,
        BallState start,
        Dictionary<BallState, List<BallState>> adjacency)
    {
        var visited = new HashSet<BallState> { start };
        var queue = new Queue<(BallState Ball, int Distance)>();
        queue.Enqueue((start, 0));
        while (queue.Count > 0)
        {
            (BallState ball, int distance) = queue.Dequeue();
            if (distance > 0)
            {
                target[ball] = distance;
            }

            if (!adjacency.TryGetValue(ball, out List<BallState>? neighbors))
            {
                continue;
            }

            foreach (BallState neighbor in neighbors)
            {
                if (visited.Add(neighbor))
                {
                    queue.Enqueue((neighbor, distance + 1));
                }
            }
        }
    }

    /// <summary>查两个方块之间的连接距离：1 = 直接连接；null = 没有路径。</summary>
    public static int? ConnectionDistance(BallState ball, BallState other, bool onlyWire = false)
    {
        Dictionary<BallState, int> table = onlyWire ? ball.WireDistances : ball.ConnectionDistances;
        return table.TryGetValue(other, out int distance) ? distance : null;
    }

    /// <summary>
    /// 有效质量（对应 Python 的 effective_mass）：
    /// 取“自己 + 其它直接连接（距离 1）的邻居（不含当前绳子的另一端）”的质量平均值。
    /// 这样 A 的质量能通过中间方块 B 间接影响 C。
    /// </summary>
    public static double EffectiveMass(BattleWorld world, BallState ball, BallState otherBall)
    {
        var masses = new List<double> { ball.Mass };
        foreach (KeyValuePair<BallState, int> pair in ball.ConnectionDistances)
        {
            if (pair.Value != 1)
            {
                continue;
            }

            if (!ReferenceEquals(pair.Key, otherBall) && world.Balls.Contains(pair.Key))
            {
                masses.Add(pair.Key.Mass);
            }
        }

        double sum = 0.0;
        foreach (double mass in masses)
        {
            sum += mass;
        }

        return sum / masses.Count;
    }

    /// <summary>
    /// 每帧施加绳子物理（对应 Python 的 apply_rope_physics）：
    ///   1) 两端有一端不在场上 → 移除绳子；
    ///   2) 都冻住 → 只更新长度，不拉不转；
    ///   3) 超过最大长度：会断的断，不会断的按权重硬拉回来；
    ///   4) 超过默认长度：按 拉伸量^指数 × 韧性 × 系数 × dt 拉；
    ///   5) 消掉“向外拉扯”的速度分量，并检测僵持（原地转圈/整体不动）；
    ///   6) 僵持够久 → 双方各自随机偏转一个角度，打破死循环。
    /// </summary>
    public static void ApplyRopePhysics(BattleWorld world, double dt)
    {
        // 复制一份再遍历：移除绳子会改动 world.Ropes。
        foreach (RopeState rope in world.Ropes.ToArray())
        {
            BallState a = rope.BallA;
            BallState b = rope.BallB;
            if (!world.Balls.Contains(a) || !world.Balls.Contains(b))
            {
                RemoveRope(world, rope);
                continue;
            }

            double dx = b.CenterX - a.CenterX;
            double dy = b.CenterY - a.CenterY;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            rope.Length = dist;

            if (a.Frozen && b.Frozen)
            {
                rope.StuckTime = 0.0;
                continue;
            }

            if (dist < 0.001)
            {
                continue;
            }

            double ux = dx / dist;
            double uy = dy / dist;

            double ma = EffectiveMass(world, a, b);
            double mb = EffectiveMass(world, b, a);
            double totalMass = ma + mb;
            if (totalMass <= 0.0)
            {
                totalMass = 1.0;
            }

            double aWeight = mb / totalMass;
            double bWeight = ma / totalMass;
            if (a.Frozen)
            {
                aWeight = 0.0;
                bWeight = 1.0;
            }

            if (b.Frozen)
            {
                aWeight = 1.0;
                bWeight = 0.0;
            }

            if (dist > rope.MaxLength)
            {
                if (rope.WillBreak)
                {
                    RemoveRope(world, rope);
                    continue;
                }

                double over = dist - rope.MaxLength;
                MoveCenter(a, ux * over * aWeight, uy * over * aWeight);
                MoveCenter(b, -ux * over * bWeight, -uy * over * bWeight);
            }
            else if (dist > rope.DefaultLength)
            {
                double stretch = dist - rope.DefaultLength;
                double pull = Math.Pow(stretch, rope.PullExponent) * rope.Toughness *
                              world.Rules.RopePullCoef * dt;
                MoveCenter(a, ux * pull * aWeight, uy * pull * aWeight);
                MoveCenter(b, -ux * pull * bWeight, -uy * pull * bWeight);
            }

            // 速度修正与僵持检测：只有“拉直了”且两端都没冻住时才需要。
            if (dist >= rope.DefaultLength - 1.0 && !(a.Frozen || b.Frozen))
            {
                ApplyVelocityCorrection(world, rope, a, b, ux, uy, ma, mb, totalMass, dt);
            }
            else
            {
                rope.StuckTime = 0.0;
            }
        }
    }

    /// <summary>
    /// 消掉两端“向外拉扯”的速度分量，并累计僵持时间；
    /// 僵持到阈值时让两端各自随机偏转一次，避免一直原地打转。
    /// </summary>
    private static void ApplyVelocityCorrection(
        BattleWorld world,
        RopeState rope,
        BallState a,
        BallState b,
        double ux,
        double uy,
        double ma,
        double mb,
        double totalMass,
        double dt)
    {
        double relVx = b.Vx - a.Vx;
        double relVy = b.Vy - a.Vy;
        double outwardSpeed = relVx * ux + relVy * uy;

        // 垂直绳子方向的速度：用来判断是不是在转圈。
        double tx = -uy;
        double ty = ux;
        double tanSpeed = relVx * tx + relVy * ty;

        // 共同重心速度：判断两个方块整体有没有在移动。
        double cmVx = (ma * a.Vx + mb * b.Vx) / totalMass;
        double cmVy = (ma * a.Vy + mb * b.Vy) / totalMass;
        double cmSpeed = Math.Sqrt(cmVx * cmVx + cmVy * cmVy);

        // 1) 消掉向外拉扯（只消这一部分，对方向的影响最小）。
        double deltaRelX = 0.0;
        double deltaRelY = 0.0;
        if (outwardSpeed > 0.0)
        {
            deltaRelX -= outwardSpeed * ux;
            deltaRelY -= outwardSpeed * uy;
        }

        if (deltaRelX != 0.0 || deltaRelY != 0.0)
        {
            a.Vx -= (mb / totalMass) * deltaRelX;
            a.Vy -= (mb / totalMass) * deltaRelY;
            b.Vx += (ma / totalMass) * deltaRelX;
            b.Vy += (ma / totalMass) * deltaRelY;
        }

        // 2) 记录僵持时间：只有原地转圈或整体几乎不动才算僵持。
        double avgSpeed = (a.Speed + b.Speed) / 2.0;
        bool spinningInPlace = Math.Abs(tanSpeed) > world.Rules.RopeStuckSpinTanSpeed &&
                               cmSpeed < world.Rules.RopeStuckSpinCmSpeed;
        bool stopped = cmSpeed < world.Rules.RopeStuckStopCmSpeed &&
                       avgSpeed < world.Rules.RopeStuckStopAvgSpeed;
        if (spinningInPlace || stopped)
        {
            rope.StuckTime += dt;
        }
        else
        {
            rope.StuckTime = 0.0;
        }

        // 3) 僵持够久：在原方向附近随机偏转（不是完全随机方向）。
        if (rope.StuckTime >= world.Rules.RopeDirectionChangeInterval)
        {
            rope.StuckTime = 0.0;
            double ratio = world.Rules.RopeDirectionChangeRatio;
            double maxOffsetDeg = 90.0 * ratio;
            NudgeRopeEnd(world, a, maxOffsetDeg, ratio);
            NudgeRopeEnd(world, b, maxOffsetDeg, ratio);
        }
    }

    /// <summary>给绳子一端做一次“打破僵持”的方向偏转（对应 Python 的随机偏转部分）。</summary>
    private static void NudgeRopeEnd(BattleWorld world, BallState ball, double maxOffsetDeg, double ratio)
    {
        double ballSpeed = ball.Speed;
        if (ballSpeed > 0.001)
        {
            double angle = Math.Atan2(ball.Vy, ball.Vx);
            angle += (Math.PI / 180.0) * Uniform(world, -maxOffsetDeg, maxOffsetDeg);
            ball.Vx = ballSpeed * Math.Cos(angle);
            ball.Vy = ballSpeed * Math.Sin(angle);
        }
        else
        {
            double angle = Uniform(world, 0.0, Math.PI * 2.0);
            ball.Vx = ball.CruisingSpeed * ratio * Math.Cos(angle);
            ball.Vy = ball.CruisingSpeed * ratio * Math.Sin(angle);
        }
    }

    /// <summary>返回 [min, max) 之间的均匀随机数（用世界统一的随机源，测试可固定）。</summary>
    private static double Uniform(BattleWorld world, double min, double max)
    {
        return min + (max - min) * world.Random.NextDouble();
    }

    /// <summary>把方块的中心点平移 (dx, dy)（坐标存的是左上角，平移量相同）。</summary>
    private static void MoveCenter(BallState ball, double dx, double dy)
    {
        ball.X += dx;
        ball.Y += dy;
    }

    /// <summary>两端中心距。</summary>
    private static double Distance(BallState a, BallState b)
    {
        double dx = b.CenterX - a.CenterX;
        double dy = b.CenterY - a.CenterY;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>沿导线链（wire 绳子）找到和 start 连在一起的所有方块（含 start 自己）。</summary>
    public static List<BallState> WireConnectedGroup(BattleWorld world, BallState start)
    {
        var group = new List<BallState> { start };
        var visited = new HashSet<BallState> { start };
        var queue = new Queue<BallState>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            BallState current = queue.Dequeue();
            foreach (RopeState rope in world.Ropes)
            {
                if (rope.Id != "wire")
                {
                    continue;
                }

                BallState? other = null;
                if (ReferenceEquals(rope.BallA, current))
                {
                    other = rope.BallB;
                }
                else if (ReferenceEquals(rope.BallB, current))
                {
                    other = rope.BallA;
                }

                if (other is not null && world.Balls.Contains(other) && visited.Add(other))
                {
                    group.Add(other);
                    queue.Enqueue(other);
                }
            }
        }

        return group;
    }

    /// <summary>把某个方块的阵营同步到整条导线链（对应 Python 的 sync_team_along_wires）。</summary>
    public static void SyncTeamAlongWires(BattleWorld world, BallState source)
    {
        foreach (BallState ball in WireConnectedGroup(world, source).ToArray())
        {
            if (!ReferenceEquals(ball, source) && ball.Team != source.Team)
            {
                ball.Team = source.Team;
            }
        }
    }

    /// <summary>
    /// 改阵营（对应 Python 的 set_ball_team）：先改自己，再把整条导线链同步成同一阵营。
    /// 电极方块的隐藏阵营（P2-4b）后续接入，这里先把队伍同步做对。
    /// </summary>
    public static void SetTeam(BattleWorld world, BallState ball, string? team)
    {
        ball.Team = team;
        SyncTeamAlongWires(world, ball);
    }
}
