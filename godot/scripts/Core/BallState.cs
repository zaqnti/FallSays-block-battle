using System;
using System.Collections.Generic;
using System.Linq;

namespace BallGame.Core;

/// <summary>
/// 战斗中的一个方块（P2-1 运动与碰撞阶段先只放需要的字段；
/// P2-2 补充伤害 / 护盾 / 技能相关的字段）。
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
        InitialSize = size;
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

    /// <summary>
    /// 最近一次碰撞 / 撞墙受到的力（标定量：冲量 ÷ ContactSystem.ForceScale）的 x 分量。
    /// 双方同时受力、等大反向；每个物理步开始时清零，只反映本步最近一次接触。
    /// </summary>
    public double LastForceX { get; set; }

    /// <summary>最近一次碰撞 / 撞墙受到的力（标定量）的 y 分量。</summary>
    public double LastForceY { get; set; }

    /// <summary>最近一次受到的力的大小（标定量）；技能/描述读取用。</summary>
    public double LastForceMagnitude => Math.Sqrt(LastForceX * LastForceX + LastForceY * LastForceY);

    /// <summary>图鉴里的速度（像素/秒）：速度回归的目标值。</summary>
    public double CruisingSpeed { get; set; }

    /// <summary>
    /// 是否有巡航速度（图鉴 speed &gt; 0）。
    /// 没有巡航速度的单位被撞飞后，当前速度按 BattleRules.NoCruiseSpeedDecay 线性衰减到 0；
    /// 有巡航速度的单位仍按 SpeedReturnRate 回归到巡航速度。
    /// </summary>
    public bool HasCruisingSpeed => CruisingSpeed > 0.0;

    /// <summary>额外冲刺速度（像素/秒）：新分裂出的正极方块会带着它，随时间衰减到 0。</summary>
    public double SpeedBonusLeft { get; set; }

    public double Hp { get; set; } = 1;

    public double MaxHp { get; set; } = 1;

    /// <summary>
    /// 创建时的最大生命值（图鉴 max_hp）：number_source 的 initial_max_hp 读这个值。
    /// MaxHp 会被烈焰升级 / 阵营增幅等加成改动，这里永远保留创建时的数值。
    /// </summary>
    public double InitialMaxHp { get; set; } = 1;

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

    /// <summary>创建时的初始尺寸：长大分裂重置尺寸时回到这个值。</summary>
    public double InitialSize { get; set; }

    // ---- 以下状态 P2-1 先只作为标记；真正的状态计时与效果在 P2-3 实现。----

    /// <summary>是否处于冰冻状态（速度不回归、不能移动的机制在 P2-3 接入）。</summary>
    public bool Frozen { get; set; }

    /// <summary>是否处于冰-减速状态。</summary>
    public bool IceSlowed { get; set; }

    /// <summary>是否处于充能加成状态（巡航速度 +N）。</summary>
    public bool ChargeBoosted { get; set; }

    // ---- 以下字段 P2-2（伤害与数值乘区）接入。----

    /// <summary>技能 id 列表（对应 Python 版方块的 skill_ids）。</summary>
    public List<string> SkillIds { get; } = new();

    /// <summary>特殊效果 id 列表（对应 Python 版方块的 effect_ids）。</summary>
    public List<string> EffectIds { get; } = new();

    /// <summary>合并后的 tag 列表（方块自身 + 技能 + 特殊效果；创建时由 GameSession 按 BattleRules.BlockTags 填入）。</summary>
    public List<string> Tags { get; } = new();

    /// <summary>护盾值：先于防御扣，只挡“攻击”类伤害（除非效果带 shield_blocks_all）。</summary>
    public double Shield { get; set; }

    /// <summary>充能层数：充能闪避每成功一次消耗一层。</summary>
    public int ChargeCount { get; set; }

    /// <summary>已经闪避成功的次数（达到技能上限后不能再闪）。</summary>
    public int ChargeDodgeTimes { get; set; }

    /// <summary>碰撞伤害减免：从碰撞额外伤害里 1:1 扣掉（对应 Python 的 collision_damage_reduce）。</summary>
    public double CollisionDamageReduce { get; set; }

    /// <summary>数值加成记录：数值 id（attack / collision_damage…）→ 加成。</summary>
    public Dictionary<string, ValueBonus> ValueBonuses { get; } = new(System.StringComparer.Ordinal);

    // ---- 以下字段 P2-3（状态与通用技能引擎）接入。----

    /// <summary>当前状态：状态 id → 状态实例（含剩余秒数与运行时参数）。</summary>
    public Dictionary<string, StatusInstance> Statuses { get; } = new(System.StringComparer.Ordinal);

    /// <summary>通用技能的“等待”计时器：键 = 技能 id # 触发条件下标。</summary>
    public Dictionary<string, double> SkillTimers { get; } = new(System.StringComparer.Ordinal);

    /// <summary>冰冻期间记下的“解冻时补做一次”账本（burn_tick / flame_upgrade / charge_heal）。</summary>
    public List<string> PendingEffects { get; } = new();

    /// <summary>冰冻期间没施展出来的碰撞技能（解冻时补做）。</summary>
    public List<PendingSkill> PendingSkills { get; } = new();

    /// <summary>冻住期间攒下的回血（解冻后一次性补上）。</summary>
    public double PendingHealHp { get; set; }

    /// <summary>冻住期间攒下的“充满次数”（P2-4 充能系统接入后使用）。</summary>
    public int PendingFullCount { get; set; }

    /// <summary>烈焰升级已完成的次数（0 = 还没升级过）。</summary>
    public int FlameUpgradeLevel { get; set; }

    /// <summary>烧伤层数每次 -1 时回复的生命（第 3 次烈焰升级获得）。</summary>
    public double BurnHealHp { get; set; }

    // ---- 以下字段 P2-4a（绳索系统）接入。----

    /// <summary>
    /// 沿“所有绳子”算的连接距离：对方方块 → 中间隔了几条绳子（1 = 直接连接）。
    /// 每次绳子增删后由 RopeSystem.UpdateConnectionDistances 重算。
    /// </summary>
    public Dictionary<BallState, int> ConnectionDistances { get; } = new();

    /// <summary>只沿导线（wire）算的连接距离：电集团内部判断用。</summary>
    public Dictionary<BallState, int> WireDistances { get; } = new();

    // ---- 以下字段 P2-4b（电极 / 充能球）与 P2-4c（电球 / 长大）接入。----

    /// <summary>电荷：正极 +2、负极 -1，其它方块 0。电集团电荷取团内代数和。</summary>
    public double Charge { get; set; }

    /// <summary>充满需要的充能次数（正极 / 负极从技能参数读）。</summary>
    public int ChargeMax { get; set; } = 5;

    /// <summary>产球倒计时：正极每满一轮（2.4 秒）产一次充能球。</summary>
    public double ChargeTimer { get; set; }

    /// <summary>收到球后的冷却（秒）：为 0 才能被间接蓝球选中。</summary>
    public double ChargeRecvCooldown { get; set; }

    /// <summary>作为终点发过球后的冷却（秒）：为 0 才能被间接蓝球选中。</summary>
    public double ChargeTargetCooldown { get; set; }

    /// <summary>正极收黄球的成功概率（每次成功下降、失败回升、闲置后恢复）。</summary>
    public double YellowChargeChance { get; set; } = 1.0;

    /// <summary>距离上次成功收黄球过了多少秒（决定概率恢复）。</summary>
    public double YellowChargeIdle { get; set; }

    /// <summary>已经长大了几次（达到次数后分裂）。</summary>
    public int GrowCount { get; set; }

    /// <summary>电球“发热”列表：每颗电球记 0.5 秒，叠得越多发射越容易失败。</summary>
    public List<double> ElectricHeat { get; } = new();

    /// <summary>来自哪个电极方块（隐藏阵营胜利文字要显示电极原名）。</summary>
    public string? ElectrodeParentName { get; set; }

    /// <summary>隐藏阵营的唯一 id（一对正负极共用）。</summary>
    public string? ElectrodeFaction { get; set; }

    /// <summary>隐藏阵营的显示名（电极原名 + “电极阵营”）。</summary>
    public string? ElectrodeFactionName { get; set; }

    /// <summary>成对的另一个极（正极 ↔ 负极），初始自动连导线用。</summary>
    public BallState? ElectrodePartner { get; set; }

    // ---- 以下字段新机制「替身」接入（可以反复触发，不记“已经用过”）。----

    /// <summary>替身挂的是哪个本体（日志 / 胜负文字用）；本体自己为 null。</summary>
    public string? SubstituteParentName { get; set; }

    /// <summary>本体没有阵营时，替身用的隐藏阵营 id（本体有阵营时为 null）。</summary>
    public string? SubstituteFaction { get; set; }

    /// <summary>是否是正极方块。</summary>
    public bool IsPositive => Id == "block_positive";

    /// <summary>是否是负极方块。</summary>
    public bool IsNegative => Id == "block_negative";

    /// <summary>是否是正极或负极方块。</summary>
    public bool IsPoleBlock => IsPositive || IsNegative;

    /// <summary>是否有某个技能。</summary>
    public bool HasSkill(string skillId) => SkillIds.Contains(skillId);

    /// <summary>是否有某个特殊效果。</summary>
    public bool HasEffect(string effectId) => EffectIds.Contains(effectId);

    /// <summary>取某个数值的加成记录；不存在就建一条空的（全 0 / 全 1）。</summary>
    public ValueBonus GetValueBonus(string valueId)
    {
        if (!ValueBonuses.TryGetValue(valueId, out ValueBonus? record))
        {
            record = new ValueBonus();
            ValueBonuses[valueId] = record;
        }

        return record;
    }

    /// <summary>加标准乘区加成（对应 Python 的 add_standard_bonus）。</summary>
    public void AddStandardBonus(string valueId, double amount)
    {
        GetValueBonus(valueId).StandardBonus += amount;
    }

    /// <summary>乘一个特殊乘区（对应 Python 的 add_special_zone：同区域连乘）。</summary>
    public void AddSpecialZone(string valueId, string zoneId, double multiplier)
    {
        ValueBonus record = GetValueBonus(valueId);
        record.SpecialZones[zoneId] = (record.SpecialZones.TryGetValue(zoneId, out double old) ? old : 1.0) * multiplier;
    }

    /// <summary>乘最终乘区（对应 Python 的 add_final_multiplier）。</summary>
    public void AddFinalMultiplier(string valueId, double multiplier)
    {
        GetValueBonus(valueId).FinalMultiplier *= multiplier;
    }

    /// <summary>加额外伤害（最后相加，不参与减伤）。</summary>
    public void AddExtraDamage(string valueId, double amount)
    {
        GetValueBonus(valueId).ExtraDamage += amount;
    }

    /// <summary>加额外倍率（参与基本倍率计算）。</summary>
    public void AddExtraBonus(string valueId, double amount)
    {
        GetValueBonus(valueId).ExtraBonus += amount;
    }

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
