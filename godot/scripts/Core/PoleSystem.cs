using System;
using System.Collections.Generic;
using System.Linq;

namespace BallGame.Core;

/// <summary>
/// 电极系统（P2-4b）：电极方块生成正 / 负极、隐藏阵营、自动连导线、电集团电荷、
/// 同极数量上限、长大分裂、阵营数量增幅。
///
/// 规则来源：Python 版 主程序.py 的 spawn_pole_type_by_charge / create_rope 自动接线 /
/// can_auto_connect_poles / wire_group_* / try_positive_growth / spawn_from_positive /
/// update_pole_milestones，按“功能与逻辑复述”重新组织，不是逐行翻译。
/// </summary>
public static class PoleSystem
{
    /// <summary>
    /// 把电极方块替换成一对正负电极（Python 版：电极方块不在场上生成自身，
    /// 而是以中心为圆心、ELECTRODE_RADIUS 为半径随机选一条直径，两端各生成一个极）。
    /// </summary>
    /// <param name="factory">按图鉴 id 与左上角坐标造一个新方块的工厂（由调用方提供）。</param>
    public static (BallState Positive, BallState Negative) SpawnElectrodePair(
        BattleWorld world,
        BallState electrode,
        Func<string, double, double, BallState> factory,
        double? angleOverride = null,
        double? radiusOverride = null)
    {
        PoleRules rules = world.Rules.Pole;
        // 编辑器重建世界时传入上次记录的方向/半径，保证同一对电极不会因重建而换位；
        // Battle 里不传则仍然随机，保持原有战斗随机性。
        double angle = angleOverride ?? world.Random.NextDouble() * Math.PI * 2.0;
        double radius = radiusOverride is double customRadius
            ? Math.Max(1.0, customRadius)
            : rules.ElectrodeRadius;

        BallState positive = factory(rules.PositiveBlockId, 0.0, 0.0);
        BallState negative = factory(rules.NegativeBlockId, 0.0, 0.0);

        PlaceAtCenter(
            world,
            positive,
            electrode.CenterX + Math.Cos(angle) * radius,
            electrode.CenterY + Math.Sin(angle) * radius);
        PlaceAtCenter(
            world,
            negative,
            electrode.CenterX - Math.Cos(angle) * radius,
            electrode.CenterY - Math.Sin(angle) * radius);

        string parentName = electrode.Name;
        string factionId = $"{parentName}#{world.NextElectrodeFactionId()}";
        string factionName = parentName + rules.ElectrodeFactionSuffix;

        foreach (BallState pole in new[] { positive, negative })
        {
            pole.Name = parentName + (pole.IsPositive ? "正极" : "负极");
            pole.ElectrodeParentName = parentName;
            pole.ElectrodeFaction = factionId;
            pole.ElectrodeFactionName = factionName;
            // 一对电极默认进隐藏阵营：同阵营不互伤。
            pole.Team = electrode.Team ?? factionId;
            pole.Charge = pole.IsPositive ? rules.PositivePoleCharge : rules.NegativePoleCharge;
            pole.ChargeMax = pole.IsPositive ? rules.PositiveChargeMax : rules.NegativeChargeMax;
            pole.YellowChargeChance = rules.YellowStartChance;
        }

        positive.ElectrodePartner = negative;
        negative.ElectrodePartner = positive;

        world.Balls.Add(positive);
        world.Balls.Add(negative);

        // 一对电极之间立刻自动连一条导线（Python 版 spawn 时 create_rope("wire")）。
        if (positive.Team is not null)
        {
            world.CreateRope("wire", positive, negative);
        }

        return (positive, negative);
    }

    /// <summary>
    /// 编队用一个电极对时，两个极一起进 / 出阵营（对应 apply_team_to_electrode_pair）。
    /// 与 Python 的 set_ball_team 一致：整条导线链一起换阵营，避免链上留下跨阵营导线。
    /// </summary>
    public static void ApplyTeamToElectrodePair(BattleWorld world, BallState ball, string? team)
    {
        string? target = team ?? ball.ElectrodeFaction;
        bool changed = ball.Team != target;
        ball.Team = target;
        if (ball.ElectrodePartner is not null && world.Balls.Contains(ball.ElectrodePartner))
        {
            changed |= ball.ElectrodePartner.Team != target;
            ball.ElectrodePartner.Team = target;
        }

        // 导线链全链同步（等价 Python set_ball_team → sync_team_along_wires）。
        RopeSystem.SyncTeamAlongWires(world, ball);
        RopeSystem.UpdateConnectionDistances(world);
        if (changed)
        {
            BattleRecorder.Event($"{ball.Name} 的电极对阵营改为 {target ?? "无阵营"}");
        }
    }

    /// <summary>
    /// 自动给场上的电极方块连导线（对应 auto_connect_electrode_wires）：
    /// 先保证成对的极之间有导线；再按物理距离 ≤ ELECTRODE_AUTO_WIRE_RANGE 找其它电极方块，
    /// 通过 can_auto_connect_poles 规则判断能不能连。
    /// </summary>
    public static void AutoConnectElectrodeWires(BattleWorld world)
    {
        PoleRules rules = world.Rules.Pole;

        // ① 成对的极之间必须有导线。
        foreach (BallState ball in world.Balls.ToList())
        {
            if (!ball.IsPoleBlock || ball.ElectrodePartner is null || ball.Team is null)
            {
                continue;
            }

            if (!world.Balls.Contains(ball.ElectrodePartner) || !ball.ElectrodePartner.IsAlive)
            {
                continue;
            }

            // 一对电极必须同阵营；数据异常时宁可不连，也不能补出一条跨阵营导线。
            if (!string.Equals(ball.Team, ball.ElectrodePartner.Team, StringComparison.Ordinal))
            {
                continue;
            }

            if (!HasWire(world, ball, ball.ElectrodePartner))
            {
                world.CreateRope("wire", ball, ball.ElectrodePartner);
                BattleRecorder.Event($"电极成对自动连线：{ball.Name} ↔ {ball.ElectrodePartner.Name}");
            }
        }

        // ② 其它相邻的电极方块：物理距离够近 + 规则允许就连。
        var poles = new List<BallState>();
        foreach (BallState ball in world.Balls)
        {
            if (ball.IsAlive && ball.IsPoleBlock && ball.Team is not null)
            {
                poles.Add(ball);
            }
        }

        for (int i = 0; i < poles.Count; i++)
        {
            for (int j = i + 1; j < poles.Count; j++)
            {
                BallState a = poles[i];
                BallState b = poles[j];
                // 自动连线只发生在同阵营电极之间（与 Python 原版一致；两端的 Team 在第①步已过滤为非空）。
                if (!string.Equals(a.Team, b.Team, StringComparison.Ordinal))
                {
                    continue;
                }

                if (HasWire(world, a, b))
                {
                    continue;
                }

                double dx = a.CenterX - b.CenterX;
                double dy = a.CenterY - b.CenterY;
                if (Math.Sqrt(dx * dx + dy * dy) > rules.AutoWireRange)
                {
                    continue;
                }

                if (CanAutoConnectPoles(world, a, b))
                {
                    world.CreateRope("wire", a, b);
                    BattleRecorder.Event($"电极自动连线：{a.Name} ↔ {b.Name}");
                }
            }
        }
    }

    /// <summary>
    /// 自动连线规则（对应 can_auto_connect_poles）：
    ///   ① 已经直接相连 → 不能连；
    ///   ② 同一电集团里 → 只有隔了超过 ELECTRODE_SHORTCUT_MIN_DISTANCE 格才允许“抄近路”；
    ///   ③ 未连接时按电集团电荷截流：集团电荷太高只能收负电荷、太低只能收正电荷；
    ///   ④ 正极最多直接连 NEGATIVE 个负极；
    ///   ⑤ 正-正直接相连一律不允许；负-负要求两边“两格内负电荷总数”都不超限。
    /// </summary>
    public static bool CanAutoConnectPoles(BattleWorld world, BallState a, BallState b)
    {
        PoleRules rules = world.Rules.Pole;
        if (!a.IsPoleBlock || !b.IsPoleBlock)
        {
            return false;
        }

        // 自动连线的首要前提是两个电极同阵营（Python 原版在调用处过滤；这里再兜一层，
        // 避免以后新增调用点又忘了过滤，接出跨阵营导线）。
        if (a.Team is not null && b.Team is not null &&
            !string.Equals(a.Team, b.Team, StringComparison.Ordinal))
        {
            return false;
        }

        int? wireDistance = RopeSystem.ConnectionDistance(a, b, onlyWire: true);
        if (wireDistance.HasValue)
        {
            // 同一个电集团：只允许在离得够远时抄近路直接连一根。
            return wireDistance.Value > rules.ShortcutMinDistance;
        }

        double chargeA = WireGroupCharge(world, a);
        double chargeB = WireGroupCharge(world, b);

        // ③ 电集团电荷截流：正电荷太高的集团只能再接负极，负电荷太低的只能再接正极。
        if (chargeA >= rules.GroupChargeHigh && !b.IsNegative)
        {
            return false;
        }

        if (chargeA <= rules.GroupChargeLow && !b.IsPositive)
        {
            return false;
        }

        if (chargeB >= rules.GroupChargeHigh && !a.IsNegative)
        {
            return false;
        }

        if (chargeB <= rules.GroupChargeLow && !a.IsPositive)
        {
            return false;
        }

        bool samePolarity = a.IsPositive == b.IsPositive;
        if (samePolarity)
        {
            if (a.IsPositive)
            {
                // ⑤ 正-正直接相连一律不允许（抄近路除外，上面已返回）。
                return false;
            }

            return NegativeChargeWithinTwo(world, a) <= rules.NegativeNegChargeLimit &&
                   NegativeChargeWithinTwo(world, b) <= rules.NegativeNegChargeLimit;
        }

        // ④ 正极已经连了太多负极时不再连。
        BallState positive = a.IsPositive ? a : b;
        if (DirectNegativeCount(world, positive) >= rules.PositiveMaxDirectNegatives)
        {
            return false;
        }

        return true;
    }

    /// <summary>正极直接连着的负极数量（导线距离 1）。</summary>
    public static int DirectNegativeCount(BattleWorld world, BallState positive)
    {
        int count = 0;
        foreach (KeyValuePair<BallState, int> pair in positive.WireDistances)
        {
            if (pair.Value == 1 &&
                pair.Key.IsNegative &&
                pair.Key.IsAlive &&
                world.Balls.Contains(pair.Key))
            {
                count += 1;
            }
        }

        return count;
    }

    /// <summary>两格导线范围内其它方块的负电荷总数（对应 negative_charge_within_two）。</summary>
    public static double NegativeChargeWithinTwo(BattleWorld world, BallState ball)
    {
        double total = 0.0;
        foreach (KeyValuePair<BallState, int> pair in ball.WireDistances)
        {
            if (pair.Value >= 1 && pair.Value <= 2 &&
                pair.Key.IsAlive &&
                world.Balls.Contains(pair.Key) &&
                pair.Key.Charge < 0.0)
            {
                total += pair.Key.Charge;
            }
        }

        return -total;
    }

    /// <summary>整条电集团（沿导线能走到的所有方块，含自己）。</summary>
    public static List<BallState> WireGroupMembers(BattleWorld world, BallState ball)
        => RopeSystem.WireConnectedGroup(world, ball);

    /// <summary>整条电集团的电荷代数和。</summary>
    public static double WireGroupCharge(BattleWorld world, BallState ball)
        => WireGroupMembers(world, ball).Where(member => member.IsAlive).Sum(member => member.Charge);

    /// <summary>同一阵营、同一图鉴 id 的存活方块（对应 faction_pole_members）。</summary>
    public static List<BallState> FactionPoleMembers(BattleWorld world, string? team, string blockId)
    {
        var members = new List<BallState>();
        if (team is null)
        {
            return members;
        }

        foreach (BallState ball in world.Balls)
        {
            if (ball.IsAlive && ball.Id == blockId && ball.Team is not null && ball.Team == team)
            {
                members.Add(ball);
            }
        }

        return members;
    }

    /// <summary>
    /// 阵营数量增幅（对应 update_pole_milestones）：同一阵营的存活正极数量首次达到阈值时，
    /// 该阵营所有正极生命上限 +75；负极首次达到 3 个时 +60。每个阵营、每种极只触发一次。
    /// </summary>
    public static void TryMilestones(BattleWorld world)
    {
        PoleRules rules = world.Rules.Pole;
        if (world.Balls.Count == 0)
        {
            return;
        }

        var teams = new HashSet<string>(StringComparer.Ordinal);
        foreach (BallState ball in world.Balls)
        {
            if (ball.IsAlive && ball.Team is not null)
            {
                teams.Add(ball.Team);
            }
        }

        foreach (string team in teams)
        {
            List<BallState> positives = FactionPoleMembers(world, team, rules.PositiveBlockId);
            if (positives.Count >= rules.FactionPositiveThreshold &&
                world.MilestoneApplied.Add("positive:" + team))
            {
                foreach (BallState ball in positives)
                {
                    ball.MaxHp += rules.FactionPositiveHpBonus;
                }

                BattleRecorder.Event($"阵营加成：{team} 队正极生命上限 +{BattleRecorder.Number(rules.FactionPositiveHpBonus)}");
            }

            List<BallState> negatives = FactionPoleMembers(world, team, rules.NegativeBlockId);
            if (negatives.Count >= rules.FactionNegativeThreshold &&
                world.MilestoneApplied.Add("negative:" + team))
            {
                foreach (BallState ball in negatives)
                {
                    ball.MaxHp += rules.FactionNegativeHpBonus;
                }

                BattleRecorder.Event($"阵营加成：{team} 队负极生命上限 +{BattleRecorder.Number(rules.FactionNegativeHpBonus)}");
            }
        }
    }

    /// <summary>
    /// 长大一次（对应 try_positive_growth）：尺寸 +2；长满 5 次后恢复初始尺寸并分裂出克隆体。
    /// 只在“正极定时产出一轮、且这一轮真的生成了至少一颗充能球”后触发；连锁产出不算。
    /// </summary>
    public static void TryPositiveGrowth(BattleWorld world, BallState mother)
    {
        PoleRules rules = world.Rules.Pole;
        if (world.Random.NextDouble() > rules.GrowthChance)
        {
            return;
        }

        ApplyBallSize(world, mother, mother.Size + rules.GrowthAmount);
        mother.GrowCount += 1;
        BattleRecorder.Event($"{mother.Name} 长大（第 {mother.GrowCount} 次，尺寸 {BattleRecorder.Number(mother.Size)}）");
        if (mother.GrowCount < rules.GrowthTimes)
        {
            return;
        }

        ApplyBallSize(world, mother, mother.InitialSize);
        mother.GrowCount = 0;
        BattleRecorder.Event($"{mother.Name} 长满，恢复初始尺寸并分裂");
        TrySpawnFromPositive(world, mother);
    }

    /// <summary>以中心为基准改尺寸（对应 apply_ball_size），位置夹回活动范围。</summary>
    public static void ApplyBallSize(BattleWorld world, BallState ball, double size)
    {
        double centerX = ball.CenterX;
        double centerY = ball.CenterY;
        ball.Size = size;
        ball.HitboxWidth = ball.IsCircle ? size * 2.0 : size;
        ball.HitboxHeight = ball.HitboxWidth;
        ball.X = centerX - ball.HitboxWidth / 2.0;
        ball.Y = centerY - ball.HitboxHeight / 2.0;
        ClampInside(world, ball);
    }

    /// <summary>
    /// 分裂出一颗克隆极方块（对应 spawn_from_positive）：
    /// 先按电集团电荷抽要正极还是负极，再看同极集团 / 阵营数量上限；
    /// 克隆体继承阵营，并带上 300 冲刺速度随机方向出发。
    /// </summary>
    public static BallState? TrySpawnFromPositive(BattleWorld world, BallState mother)
    {
        PoleRules rules = world.Rules.Pole;
        if (world.BlockFactory is null)
        {
            return null;
        }

        double groupCharge = WireGroupCharge(world, mother);
        double negativeRatio = (groupCharge - rules.SpawnChargeMin) /
                               (rules.SpawnChargeMax - rules.SpawnChargeMin);
        negativeRatio = Math.Clamp(negativeRatio, 0.0, 1.0);
        bool preferNegative = world.Random.NextDouble() < negativeRatio;

        string first = preferNegative ? rules.NegativeBlockId : rules.PositiveBlockId;
        string second = preferNegative ? rules.PositiveBlockId : rules.NegativeBlockId;
        string? blockId = CanSpawnPole(world, mother, first)
            ? first
            : CanSpawnPole(world, mother, second)
                ? second
                : null;
        if (blockId is null)
        {
            return null;
        }

        BallState? clone = world.BlockFactory(blockId, 0.0, 0.0);
        if (clone is null)
        {
            return null;
        }

        // 母体还没有阵营：新建一个隐藏阵营，把母体也并进去。
        if (mother.Team is null)
        {
            string factionId = $"电极阵营#{world.NextElectrodeFactionId()}";
            string factionName = (mother.ElectrodeParentName ?? mother.Name) + rules.ElectrodeFactionSuffix;
            mother.Team = factionId;
            mother.ElectrodeFaction = factionId;
            mother.ElectrodeFactionName = factionName;
        }

        clone.Name =
            $"{mother.ElectrodeParentName ?? mother.Name}{(clone.IsPositive ? "正极" : "负极")}" +
            $"{world.NextPoleIndex()}";
        clone.Team = mother.Team;
        clone.ElectrodeParentName = mother.ElectrodeParentName;
        clone.ElectrodeFaction = mother.ElectrodeFaction;
        clone.ElectrodeFactionName = mother.ElectrodeFactionName;
        clone.Charge = clone.IsPositive ? rules.PositivePoleCharge : rules.NegativePoleCharge;
        clone.ChargeMax = clone.IsPositive ? rules.PositiveChargeMax : rules.NegativeChargeMax;
        clone.YellowChargeChance = rules.YellowStartChance;

        // 出生时带上阵营增幅（如果这个阵营已经触发过增幅）。
        string milestoneKey = clone.IsPositive ? "positive:" : "negative:";
        if (clone.Team is not null && world.MilestoneApplied.Contains(milestoneKey + clone.Team))
        {
            double bonus = clone.IsPositive ? rules.FactionPositiveHpBonus : rules.FactionNegativeHpBonus;
            clone.MaxHp += bonus;
            clone.Hp += bonus;
        }

        clone.SpeedBonusLeft = rules.GrowthChildSpeedBonus;
        double angle = world.Random.NextDouble() * Math.PI * 2.0;
        double speed = clone.CruisingSpeed + clone.SpeedBonusLeft;
        clone.Vx = speed * Math.Cos(angle);
        clone.Vy = speed * Math.Sin(angle);

        PlaceAtFreeSpot(world, clone);
        world.Balls.Add(clone);
        BattleRecorder.Event($"{mother.Name} 分裂出 {clone.Name}");
        return clone;
    }

    /// <summary>同极集团 / 阵营数量是否还没到上限（对应 spawn_from_positive 里的数量检查）。</summary>
    public static bool CanSpawnPole(BattleWorld world, BallState mother, string blockId)
    {
        PoleRules rules = world.Rules.Pole;
        bool positive = blockId == rules.PositiveBlockId;
        int groupLimit = positive ? rules.PositiveGroupLimit : rules.NegativeGroupLimit;
        int factionLimit = positive ? rules.PositiveFactionLimit : rules.NegativeFactionLimit;

        int inGroup = WireGroupMembers(world, mother).Count(member => member.IsAlive && member.Id == blockId);
        if (inGroup >= groupLimit)
        {
            return false;
        }

        if (mother.Team is not null &&
            FactionPoleMembers(world, mother.Team, blockId).Count >= factionLimit)
        {
            return false;
        }

        return true;
    }

    /// <summary>两个方块之间是否已有导线。</summary>
    public static bool HasWire(BattleWorld world, BallState a, BallState b)
    {
        foreach (RopeState rope in world.Ropes)
        {
            if (rope.Id != "wire")
            {
                continue;
            }

            if ((rope.BallA == a && rope.BallB == b) || (rope.BallA == b && rope.BallB == a))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>把一个方块的左上角移到“中心在 (centerX, centerY)”，并夹回活动范围。</summary>
    public static void PlaceAtCenter(BattleWorld world, BallState ball, double centerX, double centerY)
    {
        ball.X = centerX - ball.HitboxWidth / 2.0;
        ball.Y = centerY - ball.HitboxHeight / 2.0;
        ClampInside(world, ball);
    }

    /// <summary>随机找一块不重叠的空地把克隆体放下来。</summary>
    public static void PlaceAtFreeSpot(BattleWorld world, BallState ball)
    {
        RectF area = world.Area;
        for (int attempt = 0; attempt < 50; attempt++)
        {
            double x = area.Left + world.Random.NextDouble() * Math.Max(1.0, area.Width - ball.HitboxWidth);
            double y = area.Top + world.Random.NextDouble() * Math.Max(1.0, area.Height - ball.HitboxHeight);
            ball.X = x;
            ball.Y = y;
            ClampInside(world, ball);

            bool overlap = false;
            foreach (BallState other in world.Balls)
            {
                if (other == ball || !other.IsAlive)
                {
                    continue;
                }

                double dx = other.CenterX - ball.CenterX;
                double dy = other.CenterY - ball.CenterY;
                double minDistance = other.Radius + ball.Radius;
                if (Math.Sqrt(dx * dx + dy * dy) < minDistance)
                {
                    overlap = true;
                    break;
                }
            }

            if (!overlap)
            {
                return;
            }
        }
    }

    /// <summary>把方块夹回活动范围（坐标 = 左上角）。</summary>
    public static void ClampInside(BattleWorld world, BallState ball)
    {
        RectF area = world.Area;
        ball.X = Math.Clamp(ball.X, area.Left, Math.Max(area.Left, area.Right - ball.HitboxWidth));
        ball.Y = Math.Clamp(ball.Y, area.Top, Math.Max(area.Top, area.Bottom - ball.HitboxHeight));
    }
}
