namespace BallGame.Core;

/// <summary>
/// 战斗中的一个方块（P2-1 运动与碰撞阶段先只放需要的字段）。
///
/// 坐标约定和 Python 版一致：x / y 是碰撞箱外接正方形的左上角，
/// (0, 0) 是战斗场景左上角，y 越大越靠下。圆形方块的“外接正方形”
/// 边长 = 尺寸 × 2，圆心 = (x + 宽度/2, y + 高度/2)。
/// </summary>
public sealed class BallState
{
    public BallState(string id, double x, double y, double size, double mass, double cruisingSpeed, bool isCircle = false)
    {
        Id = id;
        X = x;
        Y = y;
        Size = size;
        Mass = mass;
        CruisingSpeed = cruisingSpeed;
        IsCircle = isCircle;
        HitboxWidth = isCircle ? size * 2.0 : size;
        HitboxHeight = HitboxWidth;
    }

    /// <summary>图鉴 id（如 block_1），P2-1 先用它区分方块类型。</summary>
    public string Id { get; set; }

    /// <summary>显示名字（如“普通方块A1”）。</summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// 阵营：null = 还没分队；"A"/"B"/"C"/"D" = 队伍标识。
    /// 同队方块相撞不扣伤害（伤害规则在 P2-2 实现，P2-1 只做物理）。
    /// </summary>
    public string? Team { get; set; }

    /// <summary>碰撞箱外接正方形左上角 x。</summary>
    public double X { get; set; }

    /// <summary>碰撞箱外接正方形左上角 y。</summary>
    public double Y { get; set; }

    /// <summary>水平速度（像素/秒）。</summary>
    public double Vx { get; set; }

    /// <summary>垂直速度（像素/秒）。</summary>
    public double Vy { get; set; }

    /// <summary>图鉴里的速度（像素/秒）：速度回归的目标值。</summary>
    public double CruisingSpeed { get; set; }

    /// <summary>额外冲刺速度（像素/秒）：新分裂出的正极方块会带着它，随时间衰减到 0。</summary>
    public double SpeedBonusLeft { get; set; }

    public double Hp { get; set; } = 1;

    public double MaxHp { get; set; } = 1;

    public double Attack { get; set; }

    public double Defense { get; set; }

    /// <summary>质量：越大越难被撞开。碰撞弹性公式和速度回归都要用。</summary>
    public double Mass { get; set; } = 1;

    /// <summary>碰撞箱类型：true = 圆形，false = 正方形。</summary>
    public bool IsCircle { get; set; }

    /// <summary>碰撞箱宽度（正方形 = 边长，圆形 = 直径）。</summary>
    public double HitboxWidth { get; set; }

    /// <summary>碰撞箱高度（正方形 = 边长，圆形 = 直径）。</summary>
    public double HitboxHeight { get; set; }

    /// <summary>尺寸：正方形 = 边长，圆形 = 半径。</summary>
    public double Size { get; set; }

    // ---- 以下状态 P2-1 先只作为标记；真正的状态计时与效果在 P2-3 实现。----

    /// <summary>是否处于冰冻状态（速度不回归、不能移动的机制在 P2-3 接入）。</summary>
    public bool Frozen { get; set; }

    /// <summary>是否处于冰-减速状态。</summary>
    public bool IceSlowed { get; set; }

    /// <summary>是否处于充能加成状态（巡航速度 +N）。</summary>
    public bool ChargeBoosted { get; set; }

    /// <summary>生命是否大于 0（死亡方块会在 P2-2 从列表里移除）。</summary>
    public bool IsAlive => Hp > 0;

    /// <summary>碰撞箱中心 x。</summary>
    public double CenterX => X + HitboxWidth / 2.0;

    /// <summary>碰撞箱中心 y。</summary>
    public double CenterY => Y + HitboxHeight / 2.0;

    /// <summary>圆形半径（正方形方块不要用这个字段）。</summary>
    public double Radius => HitboxWidth / 2.0;

    /// <summary>速度大小（像素/秒）。</summary>
    public double Speed => System.Math.Sqrt(Vx * Vx + Vy * Vy);
}
