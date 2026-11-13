namespace BallGame.Core;

/// <summary>
/// 一颗电球本步的接触结果：要么撞墙，要么命中方块，要么都没有。
/// 只描述“碰到什么”，不删除电球、不扣血、不写记录。
/// </summary>
public readonly struct ElectricContact
{
    /// <summary>发生接触的电球。</summary>
    public ElectricBallState Bullet { get; init; }

    /// <summary>命中的方块；撞墙时为 null。</summary>
    public BallState? Hit { get; init; }

    /// <summary>是否撞到墙（电球出界）。</summary>
    public bool HitWall { get; init; }

    /// <summary>本步是否有接触。</summary>
    public bool HasContact => HitWall || Hit is not null;
}

/// <summary>
/// 电球接触检测：电球移动之后调用，只读地判断“先撞墙还是先命中”。
/// 顺序沿用旧版：先判四面墙，出界就只算撞墙；否则按 <see cref="BattleWorld.Balls"/> 正序
/// 找第一个命中的敌方方块。
/// </summary>
public static class ElectricContactSystem
{
    /// <summary>检测一颗电球这一步的接触结果（只读，不改电球/方块状态）。</summary>
    public static ElectricContact Detect(BattleWorld world, ElectricBallState bullet)
    {
        // 墙优先：同一颗电球一步内既出界又压到方块时，按撞墙处理。
        if (bullet.X < world.Area.Left || bullet.X > world.Area.Right ||
            bullet.Y < world.Area.Top || bullet.Y > world.Area.Bottom)
        {
            return new ElectricContact
            {
                Bullet = bullet,
                HitWall = true,
            };
        }

        // 命中取 Balls 正序第一个，与旧版一致。
        BallState? hit = null;
        foreach (BallState ball in world.Balls)
        {
            if (!ball.IsAlive || !ElectricBallSystem.IsEnemy(ball, bullet.Team))
            {
                continue;
            }

            double dx = ball.CenterX - bullet.X;
            double dy = ball.CenterY - bullet.Y;
            double distance = System.Math.Sqrt(dx * dx + dy * dy);
            if (distance <= bullet.Radius + ball.Radius)
            {
                hit = ball;
                break;
            }
        }

        return new ElectricContact
        {
            Bullet = bullet,
            Hit = hit,
        };
    }
}

/// <summary>
/// 电球接触之后要执行的规则。与方块/墙/火焰区一样按优先级排队；
/// 删除电球、扣血、写记录都由处理器做，主循环只负责检测和发事件。
/// </summary>
public interface IElectricContactRule
{
    /// <summary>执行顺序，越小越先。</summary>
    int Priority { get; }

    /// <summary>稳定 id，用于排序和验收断言。</summary>
    string Id { get; }

    /// <summary>执行规则；返回 false 表示中止后续规则。</summary>
    bool Execute(BattleWorld world, in ElectricContact contact);
}

/// <summary>
/// 电球接触规则登记表：启动时按优先级 + id 排一次，之后按固定顺序执行。
/// </summary>
public static class ElectricContactRuleRegistry
{
    /// <summary>已排好序的电球接触规则（只读，供验收检查顺序）。</summary>
    public static readonly IElectricContactRule[] Rules = BuildRules();

    /// <summary>按登记表顺序处理一次电球接触。</summary>
    public static void Handle(BattleWorld world, in ElectricContact contact)
    {
        foreach (IElectricContactRule rule in Rules)
        {
            if (!rule.Execute(world, in contact))
            {
                return;
            }
        }
    }

    private static IElectricContactRule[] BuildRules()
    {
        var rules = new IElectricContactRule[]
        {
            new ElectricWallHitRule(),
            new ElectricHitRule(),
        };

        System.Array.Sort(rules, (left, right) =>
        {
            int byPriority = left.Priority.CompareTo(right.Priority);
            return byPriority != 0 ? byPriority : string.CompareOrdinal(left.Id, right.Id);
        });
        return rules;
    }

    /// <summary>P10：电球出界撞墙，删除电球并记录（不产生伤害）。</summary>
    private sealed class ElectricWallHitRule : IElectricContactRule
    {
        public int Priority => 10;

        public string Id => "electric_wall_hit";

        public bool Execute(BattleWorld world, in ElectricContact contact)
        {
            world.ElectricBalls.Remove(contact.Bullet);
            BattleRecorder.Event("电球撞到墙，消失");
            return true;
        }
    }

    /// <summary>P20：电球命中第一个敌方方块，删除电球、记录后结算雷电伤害。</summary>
    private sealed class ElectricHitRule : IElectricContactRule
    {
        public int Priority => 20;

        public string Id => "electric_hit";

        public bool Execute(BattleWorld world, in ElectricContact contact)
        {
            BallState? hit = contact.Hit;
            if (hit is null)
            {
                return true;
            }

            world.ElectricBalls.Remove(contact.Bullet);
            BattleRecorder.Event($"电球命中 {hit.Name}");
            DamageSystem.ApplyDamageToBall(
                world,
                hit,
                world.Rules.Pole.ElectricBallDamage,
                new DamageContext
                {
                    Type = DamageType.Lightning,
                    Kind = DamageKind.Attack,
                    Source = DamageSource.Block,
                    Subtype = DamageSubtype.None,
                    Attacker = null,
                });
            return true;
        }
    }
}
