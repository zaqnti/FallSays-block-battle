using System;
using System.Collections.Generic;

namespace BallGame.Core;

/// <summary>
/// 战斗世界（P2-1：方块运动、撞墙反弹、方块互撞、速度回归）。
///
/// 规则来源：Python 版 主程序.py 的 step_physics(dt)（运动/撞墙/互撞/速度回归部分），
/// 按“功能与逻辑复述”原则重新用 C# 设计，不是逐行翻译。
/// 每步顺序固定：
///   1. 每个方块：按速度移动 → 撞墙反弹 → 首次贴墙时偏转正横/正竖方向；
///   2. 两两检查方块碰撞：重叠就推开 + 按质量弹性交换速度；
///   3. 战斗已开始时：把速度大小拉回巡航速度（方向不变）。
/// 伤害、状态、绳子、电极等子系统在后续切片接入，P2-1 不实现。
/// </summary>
public sealed class BattleWorld
{
    /// <summary>固定物理步长（1/60 秒），和 Python 版一致。</summary>
    public const double FixedDt = 1.0 / 60.0;

    /// <summary>速度回归强度（每秒），对应 config.py 的 SPEED_RETURN_RATE。</summary>
    public const double DefaultSpeedReturnRate = 3.0;

    /// <summary>墙壁厚度（像素），对应 Python 版的 墙壁厚度 = 16。</summary>
    public const double WallThickness = 16.0;

    /// <summary>战场宽（像素）。</summary>
    public const double BattleWidth = 800.0;

    /// <summary>战场高（像素）。</summary>
    public const double BattleHeight = 600.0;

    /// <summary>
    /// 方块可活动的范围：四面墙内侧围成的矩形，即 (16, 16, 768, 568)。
    /// 方块坐标 = 碰撞箱外接正方形左上角，所以左墙判定用 x，右墙判定用 x + 宽度。
    /// </summary>
    public static readonly RectF PlayArea = new(
        WallThickness,
        WallThickness,
        BattleWidth - WallThickness * 2.0,
        BattleHeight - WallThickness * 2.0);

    /// <summary>撞墙偏转的最小角度（度），对应 config.py 的 DIRECTION_OFFSET_MIN_DEG。</summary>
    public const double DirectionOffsetMinDeg = 0.5;

    /// <summary>撞墙偏转的最大角度（度），对应 config.py 的 DIRECTION_OFFSET_MAX_DEG。</summary>
    public const double DirectionOffsetMaxDeg = 2.0;

    /// <summary>活动范围，默认整个战场；测试可以传更小的区域。</summary>
    public RectF Area { get; init; } = PlayArea;

    /// <summary>速度回归强度；0 = 不回归。</summary>
    public double SpeedReturnRate { get; init; } = DefaultSpeedReturnRate;

    /// <summary>战斗是否已开始：只有开始后才做速度回归。</summary>
    public bool Started { get; set; }

    /// <summary>随机源：撞墙偏转正横/正竖方向时用。</summary>
    public IRandomSource Random { get; init; } = new SystemRandomSource();

    /// <summary>场上的方块列表（顺序就是创建顺序，P2-1 不删方块）。</summary>
    public List<BallState> Balls { get; } = new();

    // 碰撞状态：上一步这一对是否叠在一起（P2-1 只记录，供 P2-2 判断“刚撞上”用）。
    // 用 (方块, 方块) 元组做键：BallState 是引用类型，默认按引用比较，正合适。
    private readonly Dictionary<(BallState A, BallState B), bool> _colliding = new();

    // 贴墙状态：上一步这个方块是否贴着墙（用来判断“刚刚贴上墙”，只偏转一次）。
    private readonly Dictionary<BallState, bool> _wallTouching = new();

    /// <summary>推进一步物理（dt 一般传 FixedDt）。</summary>
    public void Step(double dt)
    {
        // 1. 逐方块：移动 + 撞墙。
        foreach (var ball in Balls)
        {
            UpdateMovementAndWalls(ball, dt);
        }

        // 2. 方块两两碰撞（i < j，每对只处理一次）。
        for (int i = 0; i < Balls.Count; i++)
        {
            for (int j = i + 1; j < Balls.Count; j++)
            {
                ResolvePairCollision(Balls[i], Balls[j]);
            }
        }

        // 3. 速度回归：只朝巡航速度拉回大小，方向不变。
        if (Started)
        {
            ApplySpeedReturn(dt);
        }
    }

    /// <summary>
    /// 移动一个方块并处理撞墙反弹。
    /// 撞墙规则：撞到哪面墙就把那一侧坐标钉在墙内侧，速度取反；
    /// 只要碰到任意一面墙就算“贴墙”。第一次贴上墙时调用偏转（防止正横/正竖来回）。
    /// </summary>
    private void UpdateMovementAndWalls(BallState ball, double dt)
    {
        ball.X += ball.Vx * dt;
        ball.Y += ball.Vy * dt;

        // 碰撞箱边界（正方形和圆形都按“外接正方形”算，圆形中心在正方形中心）。
        double left = ball.X;
        double right = ball.X + ball.HitboxWidth;
        double top = ball.Y;
        double bottom = ball.Y + ball.HitboxHeight;

        bool touching = false;

        // 左墙：撞上就钉在 x = 活动范围.left，vx 取反。
        if (left <= Area.Left)
        {
            ball.X = Area.Left;
            ball.Vx = -ball.Vx;
            touching = true;
        }
        // 右墙：撞上就钉在 x = 活动范围.right - 宽度，vx 取反。
        else if (right >= Area.Right)
        {
            ball.X = Area.Right - ball.HitboxWidth;
            ball.Vx = -ball.Vx;
            touching = true;
        }

        // 上墙：撞上就钉在 y = 活动范围.top，vy 取反。
        if (top <= Area.Top)
        {
            ball.Y = Area.Top;
            ball.Vy = -ball.Vy;
            touching = true;
        }
        // 下墙：撞上就钉在 y = 活动范围.bottom - 高度，vy 取反。
        else if (bottom >= Area.Bottom)
        {
            ball.Y = Area.Bottom - ball.HitboxHeight;
            ball.Vy = -ball.Vy;
            touching = true;
        }

        // 只有“刚刚贴上墙”那一步才偏转，避免贴墙期间被反复偏转。
        bool wasTouching = _wallTouching.TryGetValue(ball, out bool previous) && previous;
        if (touching && !wasTouching)
        {
            NudgeAxisAlignedDirection(ball);
        }
        _wallTouching[ball] = touching;
    }

    /// <summary>
    /// 正横/正竖方向防卡死：速度方向正好水平或垂直时，随机偏 0.5~2 度。
    /// 速度大小不变，只改方向。
    /// </summary>
    private void NudgeAxisAlignedDirection(BallState ball)
    {
        double speed = ball.Speed;
        if (speed <= 0.001)
        {
            return; // 完全静止时没有方向可偏
        }

        // 用很小的容差判断“正横/正竖”：
        // 水平 = vy 约为 0；垂直 = vx 约为 0；斜向则不动。
        bool isHorizontal = Math.Abs(ball.Vy) <= 0.000001;
        bool isVertical = Math.Abs(ball.Vx) <= 0.000001;
        if (!isHorizontal && !isVertical)
        {
            return;
        }

        double angle = Math.Atan2(ball.Vy, ball.Vx);
        double offsetDeg = DirectionOffsetMinDeg + (DirectionOffsetMaxDeg - DirectionOffsetMinDeg) * Random.NextDouble();
        if (Random.NextDouble() < 0.5)
        {
            offsetDeg = -offsetDeg;
        }
        angle += offsetDeg * Math.PI / 180.0;

        // 用偏转后的角度重新生成速度，速度大小保持不变。
        ball.Vx = speed * Math.Cos(angle);
        ball.Vy = speed * Math.Sin(angle);
    }

    /// <summary>
    /// 检查并处理两个方块的碰撞。
    /// 正方形对正方形：按 x/y 重叠量较小的一轴推开，再按质量弹性交换该轴速度。
    /// 任一方是圆形：按圆心距离推开，再按法线方向弹性交换速度。
    /// </summary>
    private void ResolvePairCollision(BallState a, BallState b)
    {
        var pairKey = (a, b);

        // 已经死掉的方块不参与碰撞计算（P2-1 暂不会死，留着接口）。
        if (!a.IsAlive || !b.IsAlive)
        {
            _colliding[pairKey] = false;
            return;
        }

        bool collidingNow;
        if (!a.IsCircle && !b.IsCircle)
        {
            collidingNow = ResolveSquareSquare(a, b);
        }
        else
        {
            collidingNow = ResolveCircleCircle(a, b);
        }

        // P2-2 会在这里接入“刚撞上时结算伤害/技能”；P2-1 只记录碰撞状态。
        _colliding[pairKey] = collidingNow;
    }

    /// <summary>正方形对正方形的碰撞：返回这一步是否叠在一起。</summary>
    private static bool ResolveSquareSquare(BallState a, BallState b)
    {
        double aLeft = a.X;
        double aRight = a.X + a.HitboxWidth;
        double aTop = a.Y;
        double aBottom = a.Y + a.HitboxHeight;
        double bLeft = b.X;
        double bRight = b.X + b.HitboxWidth;
        double bTop = b.Y;
        double bBottom = b.Y + b.HitboxHeight;

        // 两个正方形在 x / y 方向的重叠长度；任一方向不重叠就不算碰撞。
        double overlapX = Math.Min(aRight, bRight) - Math.Max(aLeft, bLeft);
        double overlapY = Math.Min(aBottom, bBottom) - Math.Max(aTop, bTop);
        if (overlapX <= 0 || overlapY <= 0)
        {
            return false;
        }

        double massA = a.Mass;
        double massB = b.Mass;

        if (overlapX < overlapY)
        {
            // 横向重叠更小：沿 x 轴各推开一半，再按质量弹性交换 vx。
            if (a.X < b.X)
            {
                a.X -= overlapX / 2.0;
                b.X += overlapX / 2.0;
            }
            else
            {
                a.X += overlapX / 2.0;
                b.X -= overlapX / 2.0;
            }

            double va = a.Vx;
            double vb = b.Vx;
            a.Vx = ((massA - massB) * va + 2.0 * massB * vb) / (massA + massB);
            b.Vx = ((massB - massA) * vb + 2.0 * massA * va) / (massA + massB);
        }
        else
        {
            // 纵向重叠更小（或相等）：沿 y 轴各推开一半，再按质量弹性交换 vy。
            if (a.Y < b.Y)
            {
                a.Y -= overlapY / 2.0;
                b.Y += overlapY / 2.0;
            }
            else
            {
                a.Y += overlapY / 2.0;
                b.Y -= overlapY / 2.0;
            }

            double va = a.Vy;
            double vb = b.Vy;
            a.Vy = ((massA - massB) * va + 2.0 * massB * vb) / (massA + massB);
            b.Vy = ((massB - massA) * vb + 2.0 * massA * va) / (massA + massB);
        }

        return true;
    }

    /// <summary>
    /// 圆形参与时的碰撞（圆形对圆形、圆形对正方形都按圆处理：用圆心距判断）。
    /// 返回这一步是否叠在一起。
    /// </summary>
    private static bool ResolveCircleCircle(BallState a, BallState b)
    {
        double radiusA = a.HitboxWidth / 2.0;
        double radiusB = b.HitboxWidth / 2.0;
        double dx = b.CenterX - a.CenterX;
        double dy = b.CenterY - a.CenterY;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        double minDistance = radiusA + radiusB;

        // 距离够远（没碰上）或两个圆心完全重合（没法算方向）都跳过。
        if (distance >= minDistance || distance <= 0.000001)
        {
            return false;
        }

        // 沿圆心连线方向各推开一半，直到刚好不重叠。
        double push = (minDistance - distance) / 2.0;
        double nx = dx / distance;
        double ny = dy / distance;
        a.X -= nx * push;
        a.Y -= ny * push;
        b.X += nx * push;
        b.Y += ny * push;

        // 速度在法线方向上的分量按质量弹性交换，切线分量不变。
        double massA = a.Mass;
        double massB = b.Mass;
        double aNormal = a.Vx * nx + a.Vy * ny;
        double bNormal = b.Vx * nx + b.Vy * ny;
        double aNormalNew = ((massA - massB) * aNormal + 2.0 * massB * bNormal) / (massA + massB);
        double bNormalNew = ((massB - massA) * bNormal + 2.0 * massA * aNormal) / (massA + massB);

        a.Vx += (aNormalNew - aNormal) * nx;
        a.Vy += (aNormalNew - aNormal) * ny;
        b.Vx += (bNormalNew - bNormal) * nx;
        b.Vy += (bNormalNew - bNormal) * ny;

        return true;
    }

    /// <summary>
    /// 速度回归：把每个方块的速度大小拉向“巡航速度”（图鉴 speed + 冲刺速度 + 充能加成），
    /// 方向保持不变。被冰冻/冰-减速的方块跳过（速度由状态机制管理）。
    /// </summary>
    private void ApplySpeedReturn(double dt)
    {
        foreach (var ball in Balls)
        {
            // 冲刺速度先衰减（即使被冻住也照样走表，对应 Python 版顺序）。
            if (ball.SpeedBonusLeft > 0.0)
            {
                ball.SpeedBonusLeft = Math.Max(0.0, ball.SpeedBonusLeft - DecaySpeedBonus(ball) * dt);
            }

            // 状态在管速度时不回归。
            if (ball.Frozen || ball.IceSlowed)
            {
                continue;
            }

            double currentSpeed = ball.Speed;
            if (currentSpeed <= 0.001)
            {
                continue; // 静止（比如开局前）没什么可回归的
            }

            double cruisingSpeed = ball.CruisingSpeed + ball.SpeedBonusLeft;
            // 充能加成的数值来自 config.STATUS_DEFS["charge_boost"]，P2-1 先留字段，
            // 加成数值随状态系统在 P2-3 接入。
            if (ball.ChargeBoosted)
            {
                cruisingSpeed += ChargeBoostSpeedBonus;
            }

            double adjustRatio = Math.Min(1.0, SpeedReturnRate * dt);
            double newSpeed = currentSpeed + (cruisingSpeed - currentSpeed) * adjustRatio;
            double scale = newSpeed / currentSpeed;

            // 方向不变：vx、vy 按同一比例缩放。
            ball.Vx *= scale;
            ball.Vy *= scale;
        }
    }

    /// <summary>充能加成时巡航速度额外增加的数值（P2-3 从 config 接入，先给默认值）。</summary>
    public double ChargeBoostSpeedBonus { get; init; } = 10.0;

    /// <summary>冲刺速度每秒衰减量：优先读方块的 grow_positive 技能参数，P2-1 先用默认值。</summary>
    private static double DecaySpeedBonus(BallState ball) => 100.0;
}
