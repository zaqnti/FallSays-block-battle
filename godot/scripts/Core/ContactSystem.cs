using System;

namespace BallGame.Core;

/// <summary>
/// 接触类型：哪两种碰撞箱叠在一起了。
/// 第一版只拆“方块对”的接触；墙、火焰区、充能球等仍留在各自系统里，
/// 后续阶段（P2/P4）再按同一套事件结构接进来。
/// </summary>
public enum ContactKind
{
    /// <summary>这一步没有接触。</summary>
    None,

    /// <summary>正方形对正方形：按 x / y 重叠量较小的一轴判定。</summary>
    SquareSquare,

    /// <summary>至少一方是圆形：按圆心距判定。</summary>
    CircleCircle,
}

/// <summary>
/// “判断运动”的结论。接触层只负责发现接触；
/// 要不要推开/换速由 <see cref="IMotionPolicy"/> 决定。
/// 以后“只接触、不运动”的机制返回 <see cref="None"/> 即可。
/// </summary>
public enum MotionKind
{
    /// <summary>只触发事件，不改位置和速度（例如火焰区、充能球到达）。</summary>
    None,

    /// <summary>按现有公式：沿碰撞轴推开，再按质量弹性交换速度。</summary>
    SeparateAndBounce,
}

/// <summary>
/// 一次“刚发现接触”的完整信息。数值在接触发生、运动响应之前拍下，
/// 所以伤害公式仍能拿到“撞上之前”的速度方向（正面/背面判定要用）。
///
/// 这是 Core 内部强类型事件，不是 C# 通用事件总线：
/// 处理器顺序固定写在 <see cref="BattleWorld"/> 里，保证与旧代码逐帧一致。
/// </summary>
public readonly struct ContactEvent
{
    public BallState A { get; init; }

    public BallState B { get; init; }

    public ContactKind Kind { get; init; }

    /// <summary>正方形：沿碰撞轴的重叠长度；圆形：最小距离 - 当前距离。</summary>
    public double Overlap { get; init; }

    /// <summary>正方形碰撞：重叠更小的是 x 轴（true）还是 y 轴（false）。</summary>
    public bool AxisIsX { get; init; }

    /// <summary>正方形碰撞：A 是否在较小坐标一侧（决定各往哪边推）。</summary>
    public bool AMovesNegative { get; init; }

    /// <summary>圆形碰撞：圆心连线的单位方向（A → B）。</summary>
    public double NormalX { get; init; }

    public double NormalY { get; init; }

    /// <summary>运动响应前的速度（伤害判定要用）。</summary>
    public double PreVxA { get; init; }

    public double PreVyA { get; init; }

    public double PreVxB { get; init; }

    public double PreVyB { get; init; }

    public bool HasContact => Kind != ContactKind.None;
}

/// <summary>
/// “判断运动”接口：接触发生后，由它决定这次接触要不要发生运动、发生哪种运动。
/// 默认实现 <see cref="StandardCollisionPolicy"/> 必须与旧版推开/换速公式逐位一致。
/// </summary>
public interface IMotionPolicy
{
    /// <summary>只判断，不改状态。</summary>
    MotionKind Decide(in ContactEvent contact);

    /// <summary>执行决定好的运动响应。</summary>
    void Apply(BallState a, BallState b, in ContactEvent contact, MotionKind motion);
}

/// <summary>
/// 标准碰撞运动：碰撞 → 施加力（双方同时受力、等大反向）→ 速度因力而变化。
/// 速度更新写成分步形式（新速度 = 原速度 + 速度变化，速度变化 = 冲量 ÷ 质量），
/// 与旧版弹性公式数学恒等；整数输入且整除时逐位相同。力的标定见
/// <see cref="ContactSystem.ForceScale"/>。
/// </summary>
public sealed class StandardCollisionPolicy : IMotionPolicy
{
    public MotionKind Decide(in ContactEvent contact)
    {
        return contact.HasContact ? MotionKind.SeparateAndBounce : MotionKind.None;
    }

    public void Apply(BallState a, BallState b, in ContactEvent contact, MotionKind motion)
    {
        if (motion != MotionKind.SeparateAndBounce || !contact.HasContact)
        {
            return;
        }

        if (contact.Kind == ContactKind.SquareSquare)
        {
            ApplySquareSquare(a, b, contact);
        }
        else
        {
            ApplyCircleCircle(a, b, contact);
        }
    }

    private static void ApplySquareSquare(BallState a, BallState b, in ContactEvent contact)
    {
        double overlap = contact.Overlap;
        double massA = a.Mass;
        double massB = b.Mass;

        if (contact.AxisIsX)
        {
            // 横向重叠更小：沿 x 轴各推开一半，再按质量弹性交换 vx。
            if (contact.AMovesNegative)
            {
                a.X -= overlap / 2.0;
                b.X += overlap / 2.0;
            }
            else
            {
                a.X += overlap / 2.0;
                b.X -= overlap / 2.0;
            }

            double va = a.Vx;
            double vb = b.Vx;
            double massSum = massA + massB;

            // 碰撞 → 施加力（第三定律：双方同时受力、等大反向）。
            // A 的速度变化 = 冲量 ÷ 质量 = 2·mB·(vB−vA)/(mA+mB)，
            // 与旧弹性公式数学恒等：va + Δv = ((mA−mB)·va + 2·mB·vb)/(mA+mB)。
            // 整数输入且整除时两次计算逐位相同；非整除最多差一个浮点位。
            double deltaVa = 2.0 * massB * (vb - va) / massSum;
            double deltaVb = 2.0 * massA * (va - vb) / massSum;

            // 运动状态因为这个力而变化。
            a.Vx = va + deltaVa;
            b.Vx = vb + deltaVb;

            // 记录双方受到的力（标定量 = 冲量 ÷ ForceScale；正 = 向 +x 推，双方等大反向）。
            a.LastForceX = deltaVa * massA / ContactSystem.ForceScale;
            b.LastForceX = deltaVb * massB / ContactSystem.ForceScale;
        }
        else
        {
            // 纵向重叠更小（或相等）：沿 y 轴各推开一半，再按质量弹性交换 vy。
            if (contact.AMovesNegative)
            {
                a.Y -= overlap / 2.0;
                b.Y += overlap / 2.0;
            }
            else
            {
                a.Y += overlap / 2.0;
                b.Y -= overlap / 2.0;
            }

            double va = a.Vy;
            double vb = b.Vy;
            double massSum = massA + massB;

            // 同上（y 轴）：碰撞 → 施加力 → 速度因力而变化。
            double deltaVa = 2.0 * massB * (vb - va) / massSum;
            double deltaVb = 2.0 * massA * (va - vb) / massSum;
            a.Vy = va + deltaVa;
            b.Vy = vb + deltaVb;
            a.LastForceY = deltaVa * massA / ContactSystem.ForceScale;
            b.LastForceY = deltaVb * massB / ContactSystem.ForceScale;
        }
    }

    private static void ApplyCircleCircle(BallState a, BallState b, in ContactEvent contact)
    {
        // 沿圆心连线方向各推开一半，直到刚好不重叠。
        double push = contact.Overlap / 2.0;
        double nx = contact.NormalX;
        double ny = contact.NormalY;
        a.X -= nx * push;
        a.Y -= ny * push;
        b.X += nx * push;
        b.Y += ny * push;

        // 速度在法线方向上的分量按质量弹性交换，切线分量不变。
        double massA = a.Mass;
        double massB = b.Mass;
        double aNormal = a.Vx * nx + a.Vy * ny;
        double bNormal = b.Vx * nx + b.Vy * ny;
        double massSum = massA + massB;

        // 碰撞 → 施加力：法向速度变化 = 冲量 ÷ 质量，与旧弹性公式数学恒等。
        double deltaANormal = 2.0 * massB * (bNormal - aNormal) / massSum;
        double deltaBNormal = 2.0 * massA * (aNormal - bNormal) / massSum;

        // 运动状态因为这个力而变化（力沿圆心连线方向）。
        a.Vx += deltaANormal * nx;
        a.Vy += deltaANormal * ny;
        b.Vx += deltaBNormal * nx;
        b.Vy += deltaBNormal * ny;

        // 记录双方受到的力（标定量；双方等大反向、方向沿法线）。
        double forceA = deltaANormal * massA / ContactSystem.ForceScale;
        double forceB = deltaBNormal * massB / ContactSystem.ForceScale;
        a.LastForceX = forceA * nx;
        a.LastForceY = forceA * ny;
        b.LastForceX = forceB * nx;
        b.LastForceY = forceB * ny;
    }
}

/// <summary>
/// 接触检测：只读位置/尺寸，不改任何状态。判定条件与旧版完全一致。
/// </summary>
public static class ContactSystem
{
    /// <summary>
    /// 力的标定常数：力（标定量）= 冲量 ÷ ForceScale。
    /// 取普通方块的巡航速度 200，使「质量 100、速度 200 的普通方块撞上静止的
    /// 普通方块时，双方受到的力的大小 = 100」。力只是碰撞的读数，不参与速度计算。
    /// </summary>
    public const double ForceScale = 200.0;

    public static ContactEvent Detect(BallState a, BallState b)
    {
        var contact = new ContactEvent
        {
            A = a,
            B = b,
            PreVxA = a.Vx,
            PreVyA = a.Vy,
            PreVxB = b.Vx,
            PreVyB = b.Vy,
        };

        return (!a.IsCircle && !b.IsCircle)
            ? DetectSquareSquare(a, b, contact)
            : DetectCircleCircle(a, b, contact);
    }

    private static ContactEvent DetectSquareSquare(BallState a, BallState b, ContactEvent contact)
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
            return contact;
        }

        bool axisIsX = overlapX < overlapY;
        return contact with
        {
            Kind = ContactKind.SquareSquare,
            AxisIsX = axisIsX,
            Overlap = axisIsX ? overlapX : overlapY,
            AMovesNegative = axisIsX ? a.X < b.X : a.Y < b.Y,
        };
    }

    private static ContactEvent DetectCircleCircle(BallState a, BallState b, ContactEvent contact)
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
            return contact;
        }

        return contact with
        {
            Kind = ContactKind.CircleCircle,
            Overlap = minDistance - distance,
            NormalX = dx / distance,
            NormalY = dy / distance,
        };
    }
}
