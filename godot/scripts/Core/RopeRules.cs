namespace BallGame.Core;

/// <summary>
/// 绳子图鉴里的一种绳子（对应 config.py 的 ROPE_DEFS 一条）。
///
/// 绳子是方块之间的物理连接：会拉、会被拉断、还会在“僵持转圈”时
/// 自动偏转方向，把两个方块从死循环里推出来。
/// </summary>
public sealed class RopeDef
{
    /// <summary>绳子类型 id（如 default_rope_0 / wire）。</summary>
    public string Id { get; init; } = "";

    /// <summary>中文显示名（日志、界面用）。</summary>
    public string DisplayName { get; init; } = "";

    /// <summary>默认长度（像素）：超过这个长度才开始拉。</summary>
    public double DefaultLength { get; init; } = 150.0;

    /// <summary>韧性：越大拉得越狠（固定长度之外还能再拉长 default_length * toughness）。</summary>
    public double Toughness { get; init; } = 0.5;

    /// <summary>拉力指数：拉伸量越大，拉力增长越快。</summary>
    public double PullExponent { get; init; } = 1.7;

    /// <summary>拉到最大长度后是否直接断开（true = 会断，false = 硬拉着不让断）。</summary>
    public bool WillBreak { get; init; }

    /// <summary>赌斗场价格。</summary>
    public double Price { get; init; }
}

/// <summary>
/// 场上一条具体的绳子（运行时状态）。
///
/// 创建时按两端方块（BallA / BallB）的当前距离算出初始长度；
/// 每帧由 RopeSystem.ApplyRopePhysics 更新 Length 并施加拉力。
/// </summary>
public sealed class RopeState
{
    /// <summary>绳子类型 id（对应 RopeDef.Id）。</summary>
    public string Id { get; init; } = "";

    /// <summary>中文显示名。</summary>
    public string DisplayName { get; init; } = "";

    /// <summary>一端方块。</summary>
    public BallState BallA { get; init; } = null!;

    /// <summary>另一端方块。</summary>
    public BallState BallB { get; init; } = null!;

    /// <summary>当前两端中心距离（每帧更新）。</summary>
    public double Length { get; set; }

    /// <summary>默认长度（超过才开始拉）。</summary>
    public double DefaultLength { get; set; }

    /// <summary>韧性。</summary>
    public double Toughness { get; set; }

    /// <summary>拉力指数。</summary>
    public double PullExponent { get; set; }

    /// <summary>最大长度（超过后要么硬拉、要么断）。</summary>
    public double MaxLength { get; set; }

    /// <summary>拉到最大长度后是否直接断开。</summary>
    public bool WillBreak { get; set; }

    /// <summary>价格。</summary>
    public double Price { get; set; }

    /// <summary>僵持计时（秒）：原地转圈或两端几乎不动时累加，到阈值就偏转一次方向。</summary>
    public double StuckTime { get; set; }
}
