using System;
using System.Collections.Generic;
using System.Linq;

namespace BallGame.Core;

/// <summary>一颗正在飞行的充能球。</summary>
public sealed class ChargeBallState
{
    /// <summary>发射它的方块（正极）。</summary>
    public required BallState From { get; init; }

    /// <summary>终点方块（正极或负极）。</summary>
    public required BallState To { get; init; }

    /// <summary>沿导线的完整路径（含起点与终点），中间节点是“穿过”的方块。</summary>
    public required List<BallState> Path { get; init; }

    /// <summary>当前走到了路径的第几段（Path[Hop] → Path[Hop+1]）。</summary>
    public int Hop { get; set; }

    /// <summary>当前这一段内的进度（0 = 段起点，1 = 段终点）。用当前两端中心插值，球始终贴绳。</summary>
    public double SegmentProgress { get; set; }

    /// <summary>球的当前中心坐标。</summary>
    public double X { get; set; }

    /// <summary>球的当前中心坐标。</summary>
    public double Y { get; set; }
}

/// <summary>排队等待出发的黄球（延迟 0.6 秒；发球者冻住时暂停、死亡时作废）。</summary>
public sealed class PendingYellowBallState
{
    public required BallState From { get; init; }

    public required BallState To { get; init; }

    public required List<BallState> Path { get; init; }

    /// <summary>还要等多少秒出发。</summary>
    public double DelayLeft { get; set; }
}

/// <summary>
/// 充能球系统（P2-4b）：
///   · 正极每 2.4 秒产出一轮：沿直连导线给负极发蓝球、给附近正极排一颗延迟黄球、
///     按 25% 概率再挑一颗“间接蓝球”；
///   · 黄球到达正极时按概率充能（成功概率会下降 / 失败回升 / 闲置恢复）；
///   · 负极收到球 → 充能 + 充能加成状态；充能加成期间再收到球 → 发射电球；
///   · 充满时正极给整条电集团的正极回血、负极给自己回血（冻住则记账，解冻补做）。
///
/// 规则来源：Python 版 主程序.py 的 produce_charge_balls / spawn_charge_ball /
/// charge_ball_hit_once / try_positive_yellow_charge / on_charge_ball_arrive /
/// update_charge_system / update_charge_ball，按功能逻辑重写。
/// </summary>
public static class ChargeSystem
{
    /// <summary>每步推进充能系统（顺序：概率恢复 → 冷却递减 → 排队黄球 → 正极产出 → 飞行球）。</summary>
    public static void Update(BattleWorld world, double dt)
    {
        PoleRules rules = world.Rules.Pole;

        // ① 正极收黄球的成功概率恢复：久了没成功就慢慢涨回去（冻结不暂停）。
        foreach (BallState ball in world.Balls)
        {
            if (!ball.IsAlive || !ball.IsPositive || !ball.HasSkill("produce_charge"))
            {
                continue;
            }

            if (ball.YellowChargeChance < 1.0)
            {
                ball.YellowChargeIdle += dt;
                if (ball.YellowChargeIdle > rules.YellowRecoverDelay)
                {
                    ball.YellowChargeChance =
                        Math.Min(1.0, ball.YellowChargeChance + rules.YellowRecoverSpeed * dt);
                }
            }
        }

        // ② 间接球两端的冷却递减。
        foreach (BallState ball in world.Balls)
        {
            if (!ball.IsAlive)
            {
                continue;
            }

            ball.ChargeRecvCooldown = Math.Max(0.0, ball.ChargeRecvCooldown - dt);
            ball.ChargeTargetCooldown = Math.Max(0.0, ball.ChargeTargetCooldown - dt);
        }

        // ③ 排队中的黄球：发球者死了作废、冻住暂停，否则倒计时出发。
        for (int i = world.PendingYellowBalls.Count - 1; i >= 0; i--)
        {
            PendingYellowBallState pending = world.PendingYellowBalls[i];
            if (!pending.From.IsAlive || !world.Balls.Contains(pending.From) ||
                !pending.To.IsAlive || !world.Balls.Contains(pending.To))
            {
                world.PendingYellowBalls.RemoveAt(i);
                continue;
            }

            if (pending.From.Frozen)
            {
                continue;
            }

            pending.DelayLeft -= dt;
            if (pending.DelayLeft > 0.0)
            {
                continue;
            }

            world.PendingYellowBalls.RemoveAt(i);
            LaunchChargeBall(world, pending.From, pending.To, pending.Path);
        }

        // ④ 正极的定时产出：每满 2.4 秒产一轮。
        foreach (BallState ball in world.Balls.ToList())
        {
            if (!ball.IsAlive || !ball.IsPositive || !ball.HasSkill("produce_charge") ||
                !world.Balls.Contains(ball))
            {
                continue;
            }

            ball.ChargeTimer += dt;
            while (ball.ChargeTimer >= rules.ChargeBallInterval)
            {
                ball.ChargeTimer -= rules.ChargeBallInterval;
                int produced = ProduceRound(world, ball, exclude: null);

                // “长大”只由定时产出触发，连锁产出不算；而且这一轮必须真的生成了球，
                // 没有可发球的负极/正极时不能凭空长大、分裂。
                if (produced > 0 && ball.HasSkill("grow_positive"))
                {
                    PoleSystem.TryPositiveGrowth(world, ball);
                }
            }
        }

        // ⑤ 飞行中的充能球：沿路径逐段推进；任一端点死亡或该段导线被删 → 作废。
        for (int i = world.ChargeBalls.Count - 1; i >= 0; i--)
        {
            ChargeBallState ball = world.ChargeBalls[i];
            if (!ball.From.IsAlive || !ball.To.IsAlive ||
                !world.Balls.Contains(ball.From) || !world.Balls.Contains(ball.To))
            {
                world.ChargeBalls.RemoveAt(i);
                continue;
            }

            if (!AdvanceChargeBall(world, ball, dt))
            {
                world.ChargeBalls.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// 正极产出一轮（对应 produce_charge_balls）：
    ///   蓝球：每条另一端是场上负极的导线各发一颗（点对点、立刻出发）；
    ///   黄球：给导线距离 ≤ 3 的其它正极排一颗（延迟 0.6 秒）；
    ///   额外蓝球：25% 概率再从导线距离 ≥ 2 的负极里挑一颗（多段路径）。
    /// 返回这一轮实际生成/排队的球数；0 表示没有目标，不能触发“长大”。
    /// </summary>
    public static int ProduceRound(BattleWorld world, BallState positive, BallState? exclude)
    {
        PoleRules rules = world.Rules.Pole;
        int produced = 0;

        // 蓝球：直接相连（导线距离 1）的负极。
        foreach (KeyValuePair<BallState, int> pair in positive.WireDistances.ToList())
        {
            if (pair.Value != 1 || !pair.Key.IsNegative || !pair.Key.IsAlive ||
                !world.Balls.Contains(pair.Key))
            {
                continue;
            }

            LaunchChargeBall(world, positive, pair.Key, new List<BallState> { positive, pair.Key });
            produced += 1;
        }

        // 黄球：附近的正极（导线距离 ≤ 3），沿最短导线路径飞，延迟 0.6 秒出发。
        var yellowCandidates = new List<BallState>();
        foreach (BallState ball in world.Balls)
        {
            if (!ball.IsAlive || !ball.IsPositive || ball == positive || ball == exclude ||
                !world.Balls.Contains(ball))
            {
                continue;
            }

            if (positive.WireDistances.TryGetValue(ball, out int distance) &&
                distance >= 1 && distance <= rules.YellowMaxDistance)
            {
                yellowCandidates.Add(ball);
            }
        }

        if (yellowCandidates.Count > 0)
        {
            BallState target = yellowCandidates[PickIndex(world, yellowCandidates.Count)];
            List<BallState>? path = FindWirePath(world, positive, target);
            if (path is not null)
            {
                world.PendingYellowBalls.Add(new PendingYellowBallState
                {
                    From = positive,
                    To = target,
                    Path = path,
                    DelayLeft = rules.YellowDelay,
                });
                produced += 1;
            }
        }

        // 额外蓝球：25% 概率，从导线距离 ≥ 2 的负极里挑（跳过两端还在冷却的）。
        if (world.Random.NextDouble() >= rules.IndirectChance)
        {
            return produced;
        }

        var indirectCandidates = new List<(BallState Target, List<BallState> Path)>();
        foreach (KeyValuePair<BallState, int> pair in positive.WireDistances.ToList())
        {
            BallState target = pair.Key;
            if (pair.Value < 2 || !target.IsNegative || !target.IsAlive ||
                !world.Balls.Contains(target) || target == exclude ||
                target.ChargeRecvCooldown > 0.0 || target.ChargeTargetCooldown > 0.0)
            {
                continue;
            }

            List<BallState>? path = FindWirePath(world, positive, target);
            if (path is not null)
            {
                indirectCandidates.Add((target, path));
            }
        }

        if (indirectCandidates.Count == 0)
        {
            return produced;
        }

        (BallState indirectTarget, List<BallState> indirectPath) =
            indirectCandidates[PickIndex(world, indirectCandidates.Count)];
        LaunchChargeBall(world, positive, indirectTarget, indirectPath);
        indirectTarget.ChargeTargetCooldown = rules.IndirectCooldown;
        positive.ChargeRecvCooldown = rules.IndirectCooldown;
        return produced + 1;
    }

    /// <summary>发射一颗充能球：起点在发球者中心，沿路径飞行。</summary>
    public static ChargeBallState LaunchChargeBall(
        BattleWorld world,
        BallState from,
        BallState to,
        List<BallState> path)
    {
        var ball = new ChargeBallState
        {
            From = from,
            To = to,
            Path = path,
            Hop = 0,
            SegmentProgress = 0.0,
            X = from.CenterX,
            Y = from.CenterY,
        };
        world.ChargeBalls.Add(ball);
        BattleEventBus.Emit(BattleEvent.ChargeBallLaunched(ball));
        return ball;
    }

    /// <summary>推进一颗飞行中的充能球；返回 false 表示这颗球应当作废。</summary>
    private static bool AdvanceChargeBall(BattleWorld world, ChargeBallState ball, double dt)
    {
        PoleRules rules = world.Rules.Pole;
        double remaining = rules.ChargeBallSpeed * dt;

        while (remaining > 0.0)
        {
            if (ball.Hop >= ball.Path.Count - 1)
            {
                Arrive(world, ball);
                return false;
            }

            BallState current = ball.Path[ball.Hop];
            BallState next = ball.Path[ball.Hop + 1];
            if (!PoleSystem.HasWire(world, current, next))
            {
                // 这一段导线已经被删掉了：球作废。
                return false;
            }

            // 每一段都按“当前两端中心”重新取线：目标被撞走时球仍贴着这条绳，
            // 不会从球当前位置斜着追目标而离开绳子。
            double fromX = current.CenterX;
            double fromY = current.CenterY;
            double toX = next.CenterX;
            double toY = next.CenterY;
            double dx = toX - fromX;
            double dy = toY - fromY;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance <= 1e-9)
            {
                // 两端中心重合：这段没有长度，直接进下一段。
                ball.Hop += 1;
                ball.SegmentProgress = 0.0;
                if (ball.Hop >= ball.Path.Count - 1)
                {
                    ball.X = toX;
                    ball.Y = toY;
                    Arrive(world, ball);
                    return false;
                }

                continue;
            }

            double travel = remaining / distance;
            if (ball.SegmentProgress + travel >= 1.0)
            {
                // 本步走完这段：把多余的路程留给下一段。
                remaining -= distance * (1.0 - ball.SegmentProgress);
                ball.Hop += 1;
                ball.SegmentProgress = 0.0;
                ball.X = toX;
                ball.Y = toY;

                if (ball.Hop >= ball.Path.Count - 1)
                {
                    Arrive(world, ball);
                    return false;
                }
            }
            else
            {
                ball.SegmentProgress += travel;
                ball.X = fromX + dx * ball.SegmentProgress;
                ball.Y = fromY + dy * ball.SegmentProgress;
                remaining = 0.0;
            }
        }

        return true;
    }

    /// <summary>充能球到达终点（对应 on_charge_ball_arrive）。</summary>
    public static void Arrive(BattleWorld world, ChargeBallState ball)
    {
        PoleRules rules = world.Rules.Pole;
        BallState to = ball.To;
        if (!to.IsAlive || !world.Balls.Contains(to))
        {
            return;
        }

        BattleEventBus.Emit(BattleEvent.ChargeBallArrived(ball));

        if (to.IsNegative)
        {
            ChargeBallHitOnce(world, to);

            // 负极收到球 → 充能加成状态；如果本来就在加成中 → 发射电球。
            bool alreadyBoosted = to.ChargeBoosted;
            StatusSystem.SetStatus(world.Rules, to, "charge_boost", rules.NegativeBoostSeconds, null);
            BattleEventBus.Emit(BattleEvent.ChargeBoostGained(to, world));
            if (alreadyBoosted)
            {
                ElectricBallSystem.Fire(world, to);
            }

            return;
        }

        if (to.IsPositive && TryPositiveYellowCharge(world, to))
        {
            ChargeBallHitOnce(world, to);

            // 正极有概率再产出一轮（连锁产出：蓝球照发、黄球目标跳过发球方块）。
            if (world.Random.NextDouble() < rules.PositiveTriggerChance)
            {
                ProduceRound(world, to, exclude: ball.From);
            }
        }
    }

    /// <summary>
    /// 正极收黄球的概率判定（对应 try_positive_yellow_charge）：
    /// 成功 → 概率 -0.05、闲置清零；失败 → 概率 +0.025、闲置不清零。
    /// </summary>
    public static bool TryPositiveYellowCharge(BattleWorld world, BallState positive)
    {
        PoleRules rules = world.Rules.Pole;
        double chance = positive.YellowChargeChance;
        if (world.Random.NextDouble() >= chance)
        {
            positive.YellowChargeChance = Math.Min(1.0, chance + rules.YellowFailBonus);
            return false;
        }

        positive.YellowChargeChance = Math.Max(0.0, chance - rules.YellowStep);
        positive.YellowChargeIdle = 0.0;
        return true;
    }

    /// <summary>充能一次（对应 charge_ball_hit_once）：层数 +1，满了归零并触发充满效果。</summary>
    public static void ChargeBallHitOnce(BattleWorld world, BallState ball)
    {
        PoleRules rules = world.Rules.Pole;
        ball.ChargeCount += 1;
        int max = ball.IsPositive ? rules.PositiveChargeMax : rules.NegativeChargeMax;
        if (ball.ChargeCount < max)
        {
            BattleEventBus.Emit(BattleEvent.ChargeCountChanged(ball, world));
            return;
        }

        ball.ChargeCount = 0;

        if (ball.IsPositive)
        {
            BattleEventBus.Emit(BattleEvent.ChargeFullPositive(ball));
            if (ball.Frozen)
            {
                // 冻住时先记账，解冻后补做（对应 pending_full_count）。
                ball.PendingFullCount += 1;
                return;
            }

            HealPositiveGroup(world, ball);
            return;
        }

        BattleEventBus.Emit(BattleEvent.ChargeFullNegative(ball));
        if (ball.Frozen)
        {
            if (!ball.PendingEffects.Contains("charge_heal"))
            {
                ball.PendingEffects.Add("charge_heal");
            }

            return;
        }

        ball.Hp = Math.Min(ball.MaxHp, ball.Hp + rules.NegativeFullHeal);
        BattleEventBus.Emit(BattleEvent.ChargeFullHeal(ball, world));
    }

    /// <summary>正极充满：整条电集团里的正极各回 POSITIVE_FULL_HEAL 点血。</summary>
    public static void HealPositiveGroup(BattleWorld world, BallState positive)
    {
        PoleRules rules = world.Rules.Pole;
        foreach (BallState member in PoleSystem.WireGroupMembers(world, positive))
        {
            if (!member.IsAlive || !member.IsPositive || !world.Balls.Contains(member))
            {
                continue;
            }

            member.Hp = Math.Min(member.MaxHp, member.Hp + rules.PositiveFullHeal);
            BattleEventBus.Emit(BattleEvent.PositiveFullHeal(member, world));
        }
    }

    /// <summary>在 [0, count) 里随机取一个下标（随机源只提供 0~1 小数，这里换算）。</summary>
    private static int PickIndex(BattleWorld world, int count)
        => Math.Min(count - 1, (int)(world.Random.NextDouble() * count));

    /// <summary>在只沿导线（wire）的图上找 from → to 的最短路径；找不到返回 null。</summary>
    /// 返回的列表含起点与终点，相邻两项之间必须有一根导线。
    /// </summary>
    public static List<BallState>? FindWirePath(BattleWorld world, BallState from, BallState to)
    {
        if (from == to)
        {
            return new List<BallState> { from };
        }

        var adjacency = new Dictionary<BallState, List<BallState>>();
        foreach (RopeState rope in world.Ropes)
        {
            if (rope.Id != "wire" || !rope.BallA.IsAlive || !rope.BallB.IsAlive)
            {
                continue;
            }

            if (!adjacency.TryGetValue(rope.BallA, out List<BallState>? listA))
            {
                listA = new List<BallState>();
                adjacency[rope.BallA] = listA;
            }

            listA.Add(rope.BallB);

            if (!adjacency.TryGetValue(rope.BallB, out List<BallState>? listB))
            {
                listB = new List<BallState>();
                adjacency[rope.BallB] = listB;
            }

            listB.Add(rope.BallA);
        }

        var previous = new Dictionary<BallState, BallState>();
        var queue = new Queue<BallState>();
        var visited = new HashSet<BallState> { from };
        queue.Enqueue(from);

        while (queue.Count > 0)
        {
            BallState current = queue.Dequeue();
            if (current == to)
            {
                var path = new List<BallState> { to };
                BallState cursor = to;
                while (cursor != from && previous.TryGetValue(cursor, out BallState? parent))
                {
                    cursor = parent;
                    path.Add(cursor);
                }

                path.Reverse();
                return path;
            }

            if (!adjacency.TryGetValue(current, out List<BallState>? neighbors))
            {
                continue;
            }

            foreach (BallState neighbor in neighbors)
            {
                if (visited.Add(neighbor))
                {
                    previous[neighbor] = current;
                    queue.Enqueue(neighbor);
                }
            }
        }

        return null;
    }
}
