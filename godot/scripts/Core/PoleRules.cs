namespace BallGame.Core;

/// <summary>
/// 电极 / 充能 / 电球 / 长大分裂这一整套机制的规则参数（P2-4b / P2-4c）。
///
/// 为什么单独一个类：
///   这些机制共用很多“出厂数值”（正极电荷 +2、负极 -1、充能球速度 300……），
///   如果散落在各个系统里会很难核对。这里集中放一份，Domain 层的
///   BattleRulesFactory 从 config.json 读取并覆盖这些默认值。
///
/// 对应 Python 版：config.py 的「电极方块设置」一节 + SKILL_DEFS 里
///   spawn_electrode / produce_charge / charge_positive / charge_negative /
///   charge_boost / shoot_electric_ball / grow_positive / faction_hp_bonus_* 的参数。
/// </summary>
public sealed class PoleRules
{
    // ---- 电极方块生成 ----

    /// <summary>正 / 负极到电极中心的生成半径（config.py 的 ELECTRODE_RADIUS = 100）。</summary>
    public double ElectrodeRadius { get; init; } = 100.0;

    /// <summary>隐藏阵营显示名后缀（config.py 的 ELECTRODE_FACTION_SUFFIX = "电极阵营"）。</summary>
    public string ElectrodeFactionSuffix { get; init; } = "电极阵营";

    /// <summary>正极方块的图鉴 id。</summary>
    public string PositiveBlockId { get; init; } = "block_positive";

    /// <summary>负极方块的图鉴 id。</summary>
    public string NegativeBlockId { get; init; } = "block_negative";

    // ---- 电极方块自身的充能 ----

    /// <summary>正极的电荷（吸收一个正电荷后的增量，= +2）。</summary>
    public double PositivePoleCharge { get; init; } = 2.0;

    /// <summary>负极的电荷（= -1）。</summary>
    public double NegativePoleCharge { get; init; } = -1.0;

    /// <summary>正极充满需要的充能次数。</summary>
    public int PositiveChargeMax { get; init; } = 5;

    /// <summary>负极充满需要的充能次数。</summary>
    public int NegativeChargeMax { get; init; } = 5;

    /// <summary>正极充满时给同电集团每个正极回的血（POSITIVE_FULL_HEAL = 20）。</summary>
    public double PositiveFullHeal { get; init; } = 20.0;

    /// <summary>负极充满时给自己回的血（CHARGE_HEAL = 30）。</summary>
    public double NegativeFullHeal { get; init; } = 30.0;

    /// <summary>正极的“同极集团上限”（一个电集团里最多几个正极）。</summary>
    public int PositiveGroupLimit { get; init; } = 6;

    /// <summary>正极的“阵营上限”（同一阵营最多几个正极）。</summary>
    public int PositiveFactionLimit { get; init; } = 6;

    /// <summary>负极的“同极集团上限”。</summary>
    public int NegativeGroupLimit { get; init; } = 3;

    /// <summary>负极的“阵营上限”。</summary>
    public int NegativeFactionLimit { get; init; } = 3;

    // ---- 自动导线规则 ----

    /// <summary>自动连线的最大物理距离（像素，ELECTRODE_AUTO_WIRE_RANGE = 200）。</summary>
    public double AutoWireRange { get; init; } = 200.0;

    /// <summary>同一电集团里还能“抄近路”直接连正-正的最小集团距离（SHORTCUT_MIN_DISTANCE = 2）。</summary>
    public double ShortcutMinDistance { get; init; } = 2.0;

    /// <summary>电集团电荷 ≥ 这个值后只能再收负电荷（GROUP_CHARGE_HIGH = 4）。</summary>
    public double GroupChargeHigh { get; init; } = 4.0;

    /// <summary>电集团电荷 ≤ 这个值后只能再收正电荷（GROUP_CHARGE_LOW = -2）。</summary>
    public double GroupChargeLow { get; init; } = -2.0;

    /// <summary>正极最多直接连几个负极（POSITIVE_MAX_DIRECT_NEGATIVES = 2）。</summary>
    public int PositiveMaxDirectNegatives { get; init; } = 2;

    /// <summary>负极-负极直接相连时，两边“两格内负电荷总数”都不得超过这个值（NEGATIVE_NEG_CHARGE_LIMIT = 2）。</summary>
    public double NegativeNegChargeLimit { get; init; } = 2.0;

    // ---- 充能球 ----

    /// <summary>正极每多少秒产出一轮充能球（CHARGE_BALL_INTERVAL = 2.4）。</summary>
    public double ChargeBallInterval { get; init; } = 2.4;

    /// <summary>充能球飞行速度（像素/秒，CHARGE_BALL_SPEED = 300）。</summary>
    public double ChargeBallSpeed { get; init; } = 300.0;

    /// <summary>充能球半径（像素，CHARGE_BALL_RADIUS = 6）。</summary>
    public double ChargeBallRadius { get; init; } = 6.0;

    /// <summary>正极收到球后再次触发一轮产球的概率（POSITIVE_TRIGGER_CHANCE = 0.5）。</summary>
    public double PositiveTriggerChance { get; init; } = 0.5;

    /// <summary>黄球最远能送给几格导线外的正极（POSITIVE_YELLOW_BALL_MAX_DISTANCE = 3）。</summary>
    public double YellowMaxDistance { get; init; } = 3.0;

    /// <summary>黄球排队多久后出发（CHARGE_BALL_YELLOW_DELAY = 0.6 秒）。</summary>
    public double YellowDelay { get; init; } = 0.6;

    /// <summary>每一轮额外送一颗蓝球的概率（INDIRECT_BALL_CHANCE = 0.25）。</summary>
    public double IndirectChance { get; init; } = 0.25;

    /// <summary>间接球两端的最短冷却（INDIRECT_BALL_COOLDOWN_SECONDS = 1.0 秒）。</summary>
    public double IndirectCooldown { get; init; } = 1.0;

    /// <summary>间接球穿过正极 / 负极时抽到充能的概率（0.05 / 0.15）。</summary>
    public double PassChargePositive { get; init; } = 0.05;

    /// <summary>间接球穿过负极时抽到充能的概率。</summary>
    public double PassChargeNegative { get; init; } = 0.15;

    /// <summary>正极收黄球概率的初始值（POSITIVE_YELLOW_CHARGE_CHANCE_START = 1.0）。</summary>
    public double YellowStartChance { get; init; } = 1.0;

    /// <summary>正极每次成功收黄球后概率下降的幅度（STEP = 0.05）。</summary>
    public double YellowStep { get; init; } = 0.05;

    /// <summary>正极收黄球失败后概率回升的幅度（FAIL_BONUS = 0.025）。</summary>
    public double YellowFailBonus { get; init; } = 0.025;

    /// <summary>正极多久没成功收球后开始恢复概率（RECOVER_DELAY = 6 秒）。</summary>
    public double YellowRecoverDelay { get; init; } = 6.0;

    /// <summary>正极概率每秒恢复多少（RECOVER_SPEED = 0.05）。</summary>
    public double YellowRecoverSpeed { get; init; } = 0.05;

    /// <summary>负极收到球后“充能加成”状态持续多久（NEGATIVE_BOOST_SECONDS = 1.2 秒）。</summary>
    public double NegativeBoostSeconds { get; init; } = 1.2;

    // ---- 电球 ----

    /// <summary>电球飞行速度（ELECTRIC_BALL_SPEED = 150）。</summary>
    public double ElectricBallSpeed { get; init; } = 150.0;

    /// <summary>电球命中伤害（ELECTRIC_BALL_DAMAGE = 25）。</summary>
    public double ElectricBallDamage { get; init; } = 25.0;

    /// <summary>电球追踪目标的持续秒数（ELECTRIC_BALL_HOMING_SECONDS = 3.0）。</summary>
    public double ElectricBallHomingSeconds { get; init; } = 3.0;

    /// <summary>电球半径（ELECTRIC_BALL_RADIUS = 7）。</summary>
    public double ElectricBallRadius { get; init; } = 7.0;

    /// <summary>每颗电球给负极叠的“发热”秒数（ELECTRIC_BALL_HEAT_SECONDS = 0.5）。</summary>
    public double ElectricBallHeatSeconds { get; init; } = 0.5;

    /// <summary>每层发热让下一次发射失败的概率（ELECTRIC_BALL_HEAT_FAIL_CHANCE = 0.4）。</summary>
    public double ElectricBallHeatFailChance { get; init; } = 0.4;

    // ---- 长大 / 分裂 ----

    /// <summary>每轮产出后触发“长大”的概率（grow_positive 参数“概率”= 0.5）。</summary>
    public double GrowthChance { get; init; } = 0.5;

    /// <summary>长大一次尺寸增加多少（“每次尺寸”= 2）。</summary>
    public double GrowthAmount { get; init; } = 2.0;

    /// <summary>长大多少次后分裂（“次数”= 5）。</summary>
    public int GrowthTimes { get; init; } = 5;

    /// <summary>分裂出的克隆体带的冲刺速度（POSITIVE_CHILD_SPEED_BONUS = 300）。</summary>
    public double GrowthChildSpeedBonus { get; init; } = 300.0;

    /// <summary>冲刺速度每秒衰减量（POSITIVE_CHILD_SPEED_DECAY = 100）。</summary>
    public double GrowthChildSpeedDecay { get; init; } = 100.0;

    /// <summary>按电集团电荷抽正负极时的最小值（SPAWN_CHARGE_MIN = -2）。</summary>
    public double SpawnChargeMin { get; init; } = -2.0;

    /// <summary>按电集团电荷抽正负极时的最大值（SPAWN_CHARGE_MAX = 4）。</summary>
    public double SpawnChargeMax { get; init; } = 4.0;

    // ---- 阵营数量增幅 ----

    /// <summary>同一阵营的存活正极数量达到多少触发增幅（= 6）。</summary>
    public int FactionPositiveThreshold { get; init; } = 6;

    /// <summary>正极阵营增幅给的生命上限（= 75）。</summary>
    public double FactionPositiveHpBonus { get; init; } = 75.0;

    /// <summary>同一阵营的存活负极数量达到多少触发增幅（= 3）。</summary>
    public int FactionNegativeThreshold { get; init; } = 3;

    /// <summary>负极阵营增幅给的生命上限（= 60）。</summary>
    public double FactionNegativeHpBonus { get; init; } = 60.0;

    /// <summary>不读配置时的默认值（与 config.py 出厂值一致）。</summary>
    public static PoleRules CreateDefault() => new();
}
