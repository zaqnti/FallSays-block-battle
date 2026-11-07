using System;
using System.Collections.Generic;

namespace BallGame.Core;

/// <summary>
/// 战斗世界（P2-1：方块运动、撞墙反弹、方块互撞、速度回归；
/// P2-2：接入碰撞伤害与数值乘区）。
///
/// 规则来源：Python 版 主程序.py 的 step_physics(dt)，按“功能与逻辑复述”原则
/// 重新用 C# 设计，不是逐行翻译。每步顺序固定：
///   1. 每个方块：按速度移动 → 撞墙反弹 → 首次贴墙时偏转正横/正竖方向；
///   2. 两两检查方块碰撞：重叠就推开 + 按质量弹性交换速度；本轮刚撞上的一对
///      再结算伤害（同队不扣血）、冰冻被撞的反弹、死亡清理；
///   3. 战斗已开始时：把速度大小拉回巡航速度（方向不变）。
/// 状态计时、技能触发、绳子、电极等子系统在后续切片接入。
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

    /// <summary>战斗是否已开始：只有开始后才做速度回归。</summary>
    public bool Started { get; set; }

    /// <summary>随机源：撞墙偏转、充能闪避、护盾目标选择时用。</summary>
    public IRandomSource Random { get; init; } = new SystemRandomSource();

    /// <summary>战斗规则参数（伤害倍率、闪避、减伤等）；默认值与 config.py 出厂值一致。</summary>
    public BattleRules Rules { get; init; } = BattleRules.CreateDefault();

    /// <summary>
    /// “两个方块之间隔了几条绳子”的查询回调（P2-4 绳索系统接入后由它提供）。
    /// 返回 1 表示直接相连；null = 还没有连接系统，充能闪避不会给任何方块加护盾。
    /// </summary>
    public System.Func<BallState, BallState, int>? ConnectionDistanceProvider { get; init; }

    /// <summary>场上的方块列表（顺序就是创建顺序；生命 ≤0 的方块会在每一步末尾移除）。</summary>
    public List<BallState> Balls { get; } = new();

    /// <summary>场上的绳子列表（P2-4a 接入；创建 / 移除请走 RopeSystem，保证连接距离同步更新）。</summary>
    public List<RopeState> Ropes { get; } = new();

    /// <summary>
    /// “种下地面火焰区”的回调（P2-4 火焰区系统接入后由它实现）。
    /// 参数：施术者、圆心 x、圆心 y、是否撞墙种下（撞墙的火焰区更大更久）。
    /// </summary>
    public Action<BallState, double, double, bool>? FireZoneSpawner { get; set; }

    /// <summary>掉血触发的嵌套层数：防止“受伤→打回去→再受伤”无限循环（最多 3 层）。</summary>
    private int _damageTriggerDepth;

    private const int MaxDamageTriggerDepth = 3;

    // 碰撞状态：上一步这一对是否叠在一起（P2-1 只记录，供 P2-2 判断“刚撞上”用）。
    // 用 (方块, 方块) 元组做键：BallState 是引用类型，默认按引用比较，正合适。
    private readonly Dictionary<(BallState A, BallState B), bool> _colliding = new();

    // 贴墙状态：上一步这个方块是否贴着墙（用来判断“刚刚贴上墙”，只偏转一次）。
    private readonly Dictionary<BallState, bool> _wallTouching = new();

    /// <summary>
    /// 伤害结算完后的掉血触发入口（由 DamageSystem 调用）：
    /// 通知身上带“被攻击 / 失去生命 / 生命减少”通用技能的方块。
    /// 连锁最多 3 层，超过就只结算伤害、不再触发技能。
    /// </summary>
    public void NotifyDamageTriggers(
        BallState ball,
        bool attacked,
        bool loseLife,
        bool lifeReduced,
        BallState? attacker)
    {
        if (_damageTriggerDepth >= MaxDamageTriggerDepth)
        {
            return;
        }

        _damageTriggerDepth += 1;
        try
        {
            if (attacked)
            {
                SkillEngine.RunGenericTrigger(this, ball, "被攻击", attacker);
            }

            if (loseLife)
            {
                SkillEngine.RunGenericTrigger(this, ball, "失去生命", attacker);
            }

            if (lifeReduced)
            {
                SkillEngine.RunGenericTrigger(this, ball, "生命减少", attacker);
            }
        }
        finally
        {
            _damageTriggerDepth -= 1;
        }
    }

    /// <summary>推进一步物理（dt 一般传 FixedDt）。</summary>
    public void Step(double dt)
    {
        // 1. 逐方块：状态计时（等待技能 / 冰冻 / 冰-减速 / 充能加成 / 烧伤）→ 移动 + 撞墙。
        foreach (var ball in Balls)
        {
            SkillEngine.UpdateGenericWait(this, ball, dt);
            StatusSystem.Tick(this, ball, dt);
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

        // 4. 绳子物理：拉近、断裂、僵持换向。
        RopeSystem.ApplyRopePhysics(this, dt);

        // 5. 清理死亡方块（生命 ≤ 0）：先移除方块，再清掉它的碰撞/贴墙记录。
        RemoveDeadBalls();
    }

    /// <summary>
    /// 在场内创建一条绳子（外部调用入口）。
    /// 内部走 RopeSystem，保证创建后连接距离表同步更新。
    /// </summary>
    public RopeState CreateRope(string ropeId, BallState a, BallState b)
        => RopeSystem.CreateRope(this, ropeId, a, b);

    /// <summary>把生命 ≤ 0 的方块移出战场，并清掉它们相关的状态记录。</summary>
    private void RemoveDeadBalls()
    {
        if (!Balls.Exists(ball => !ball.IsAlive))
        {
            return;
        }

        Balls.RemoveAll(ball => !ball.IsAlive);

        // 绳子：连着死亡方块的绳子一起移除（对应 Python 的 remove_ropes_with_ball），
        // 再重算连接距离，避免存活方块还挂着“已经不在场上”的连接。
        bool ropeRemoved = false;
        for (int i = Ropes.Count - 1; i >= 0; i--)
        {
            if (!Ropes[i].BallA.IsAlive || !Ropes[i].BallB.IsAlive)
            {
                Ropes.RemoveAt(i);
                ropeRemoved = true;
            }
        }

        if (ropeRemoved)
        {
            RopeSystem.UpdateConnectionDistances(this);
        }

        // 只清掉涉及死亡方块的记录：活着的方块之间“上一步是否叠着”的信息要保留，
        // 否则同一对活方块下一帧会被误判成“刚撞上”而重复扣血。
        var stalePairs = new List<(BallState A, BallState B)>();
        foreach ((BallState A, BallState B) pair in _colliding.Keys)
        {
            if (!pair.A.IsAlive || !pair.B.IsAlive)
            {
                stalePairs.Add(pair);
            }
        }

        foreach ((BallState A, BallState B) pair in stalePairs)
        {
            _colliding.Remove(pair);
        }

        var staleWalls = new List<BallState>();
        foreach (BallState ball in _wallTouching.Keys)
        {
            if (!ball.IsAlive)
            {
                staleWalls.Add(ball);
            }
        }

        foreach (BallState ball in staleWalls)
        {
            _wallTouching.Remove(ball);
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
        bool hitLeft = false;
        bool hitRight = false;
        bool hitTop = false;
        bool hitBottom = false;

        // 左墙：撞上就钉在 x = 活动范围.left，vx 取反。
        if (left <= Area.Left)
        {
            ball.X = Area.Left;
            ball.Vx = -ball.Vx;
            touching = true;
            hitLeft = true;
        }
        // 右墙：撞上就钉在 x = 活动范围.right - 宽度，vx 取反。
        else if (right >= Area.Right)
        {
            ball.X = Area.Right - ball.HitboxWidth;
            ball.Vx = -ball.Vx;
            touching = true;
            hitRight = true;
        }

        // 上墙：撞上就钉在 y = 活动范围.top，vy 取反。
        if (top <= Area.Top)
        {
            ball.Y = Area.Top;
            ball.Vy = -ball.Vy;
            touching = true;
            hitTop = true;
        }
        // 下墙：撞上就钉在 y = 活动范围.bottom - 高度，vy 取反。
        else if (bottom >= Area.Bottom)
        {
            ball.Y = Area.Bottom - ball.HitboxHeight;
            ball.Vy = -ball.Vy;
            touching = true;
            hitBottom = true;
        }

        // 只有“刚刚贴上墙”那一步才偏转 / 种火 / 触发“撞墙”技能，避免贴墙期间反复触发。
        bool wasTouching = _wallTouching.TryGetValue(ball, out bool previous) && previous;
        if (touching && !wasTouching)
        {
            NudgeAxisAlignedDirection(ball);

            // 接触点：撞到哪面墙就把圆心钉到墙边（对应 Python 版种火的圆心算法）。
            double contactX = ball.CenterX;
            double contactY = ball.CenterY;
            if (hitLeft)
            {
                contactX = Area.Left;
            }
            else if (hitRight)
            {
                contactX = Area.Right;
            }

            if (hitTop)
            {
                contactY = Area.Top;
            }
            else if (hitBottom)
            {
                contactY = Area.Bottom;
            }

            // 种火技能：撞墙时在接触点种下一团更大的火焰区（P2-4 接火焰区系统）。
            if (FireZoneSpawner is not null &&
                ball.HasSkill("plant_fire") &&
                !StatusSystem.FrozenBlocksSkill(Rules, ball, "plant_fire"))
            {
                FireZoneSpawner(ball, contactX, contactY, true);
            }

            // 通用技能的“撞墙”触发条件。
            SkillEngine.RunGenericTrigger(
                this,
                ball,
                "撞墙",
                null,
                new EffectContext { X = contactX, Y = contactY });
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
    /// 本轮“刚撞上”（上一步没叠着）时，再结算碰撞伤害与冰冻被撞反弹。
    /// </summary>
    private void ResolvePairCollision(BallState a, BallState b)
    {
        var pairKey = (a, b);

        // 已经死掉的方块不参与碰撞计算（等本步末尾统一移除）。
        if (!a.IsAlive || !b.IsAlive)
        {
            _colliding[pairKey] = false;
            return;
        }

        // 碰撞前的速度：伤害公式要按“撞上之前”的朝向判断正面 / 背面，
        // 所以必须在推开、弹性换速之前记下来。
        double aVx0 = a.Vx;
        double aVy0 = a.Vy;
        double bVx0 = b.Vx;
        double bVy0 = b.Vy;

        bool collidingNow = (!a.IsCircle && !b.IsCircle)
            ? ResolveSquareSquare(a, b)
            : ResolveCircleCircle(a, b);

        bool wasColliding = _colliding.TryGetValue(pairKey, out bool previous) && previous;
        if (collidingNow && !wasColliding)
        {
            HandleNewContact(a, b, aVx0, aVy0, bVx0, bVy0);
        }

        _colliding[pairKey] = collidingNow;
    }

    /// <summary>
    /// 一对方块“刚撞上”时的结算（对应 Python 版 step_physics 的 contact 分支），顺序固定：
    ///   ① 双方“自己是火做的”先给自己叠烧伤；
    ///   ② 冻住的方块被撞：速度反弹 / 被撞飞；
    ///   ③ 同队：只互叠烧伤（火方块）后返回，不扣血、不施展碰撞技能；
    ///   ④ 双方各结算一次碰撞伤害（可能被闪避）；
    ///   ⑤ 冰冻延长（extend_freeze）；
    ///   ⑥ 碰撞技能（apply_freeze / apply_burn / plant_fire）；
    ///   ⑦ “碰撞”通用技能触发（闪避成功的一方不挨对方的技能）。
    /// </summary>
    private void HandleNewContact(BallState a, BallState b, double aVx0, double aVy0, double bVx0, double bVy0)
    {
        // ① 火方块撞到任何方块时，自己也跟着烧起来（同队也烧自己，撞墙不算）。
        ApplySelfBurn(a);
        ApplySelfBurn(b);

        // ② 冰冻被撞：冻住的一方被撞开（速度按 freeze_knock_ratio 缩放），
        // 撞它的一方原速反弹。这条规则在同队 / 不同队都生效。
        if (a.Frozen && !b.Frozen)
        {
            b.Vx = -bVx0;
            b.Vy = -bVy0;
            a.Vx = bVx0 * Rules.FrozenKnockRatio;
            a.Vy = bVy0 * Rules.FrozenKnockRatio;
        }
        else if (b.Frozen && !a.Frozen)
        {
            a.Vx = -aVx0;
            a.Vy = -aVy0;
            b.Vx = aVx0 * Rules.FrozenKnockRatio;
            b.Vy = aVy0 * Rules.FrozenKnockRatio;
        }

        bool sameTeam = a.Team is not null && a.Team == b.Team;
        if (sameTeam)
        {
            // ③ 同队火方块互相撞：不掉血，但双方互相叠烧伤（各自只看自己是否被冻住）。
            SkillRule? sameTeamBurnA = SkillParams.GetSkill(Rules, a, "apply_burn");
            SkillRule? sameTeamBurnB = SkillParams.GetSkill(Rules, b, "apply_burn");
            if (sameTeamBurnA is not null && sameTeamBurnB is not null)
            {
                if (!StatusSystem.FrozenBlocksSkill(Rules, a, "apply_burn"))
                {
                    StatusSystem.ApplyBurn(
                        this,
                        b,
                        SkillParams.EffectNumber(sameTeamBurnA, "烧伤", "目标等级", 2.0),
                        SkillParams.EffectNumber(sameTeamBurnA, "烧伤", "目标层数", 2.0));
                }

                if (!StatusSystem.FrozenBlocksSkill(Rules, b, "apply_burn"))
                {
                    StatusSystem.ApplyBurn(
                        this,
                        a,
                        SkillParams.EffectNumber(sameTeamBurnB, "烧伤", "目标等级", 2.0),
                        SkillParams.EffectNumber(sameTeamBurnB, "烧伤", "目标层数", 2.0));
                }
            }

            return;
        }

        // ④ 双方各结算一次：谁打谁用各自的碰撞前速度。
        DamageResult aResult = ApplyCollisionDamage(target: a, attacker: b, attackerVx0: bVx0, attackerVy0: bVy0);
        DamageResult bResult = ApplyCollisionDamage(target: b, attacker: a, attackerVx0: aVx0, attackerVy0: aVy0);

        // ⑤ 冰冻延长：拥有 extend_freeze 的方块撞到被冻住的目标时，延长冰冻并记一次“被撞”。
        // 被冻住的一方闪避了这一撞 → 不延长（用户要求：闪避不触发别人的技能）。
        SkillRule? extendA = SkillParams.GetSkill(Rules, a, "extend_freeze");
        SkillRule? extendB = SkillParams.GetSkill(Rules, b, "extend_freeze");
        if (extendA is not null &&
            StatusSystem.HasStatus(b, "frozen") &&
            !bResult.Dodged &&
            !StatusSystem.FrozenBlocksSkill(Rules, a, "extend_freeze"))
        {
            StatusInstance? bFrozen = StatusSystem.GetStatus(b, "frozen");
            if (bFrozen is not null)
            {
                bFrozen.TimeLeft += SkillParams.EffectNumber(extendA, "延长冰冻", "延长秒数", 0.5);
                bFrozen.SetParam("freeze_hit_count", bFrozen.GetParam("freeze_hit_count") + 1.0);
            }
        }
        else if (extendB is not null &&
                 StatusSystem.HasStatus(a, "frozen") &&
                 !aResult.Dodged &&
                 !StatusSystem.FrozenBlocksSkill(Rules, b, "extend_freeze"))
        {
            StatusInstance? aFrozen = StatusSystem.GetStatus(a, "frozen");
            if (aFrozen is not null)
            {
                aFrozen.TimeLeft += SkillParams.EffectNumber(extendB, "延长冰冻", "延长秒数", 0.5);
                aFrozen.SetParam("freeze_hit_count", aFrozen.GetParam("freeze_hit_count") + 1.0);
            }
        }

        // ⑥ 碰撞技能：闪避成功的一方不挨对方的技能（被护盾吃掉伤害不算闪避，照常生效）。
        if (SkillEngine.HasCollisionSkill(this, a) && !bResult.Dodged)
        {
            SkillEngine.ApplyCollisionSkill(this, target: b, caster: a);
        }

        if (SkillEngine.HasCollisionSkill(this, b) && !aResult.Dodged)
        {
            SkillEngine.ApplyCollisionSkill(this, target: a, caster: b);
        }

        // ⑦ 通用技能的“碰撞”触发条件：闪避成功的一方不挨对方的技能。
        if (!bResult.Dodged)
        {
            SkillEngine.RunGenericTrigger(this, a, "碰撞", b);
        }

        if (!aResult.Dodged)
        {
            SkillEngine.RunGenericTrigger(this, b, "碰撞", a);
        }
    }

    /// <summary>火方块撞到东西时给自己叠烧伤（自己烧自己，同队也烧）。</summary>
    private void ApplySelfBurn(BallState ball)
    {
        SkillRule? burnSkill = SkillParams.GetSkill(Rules, ball, "apply_burn");
        if (burnSkill is null || StatusSystem.FrozenBlocksSkill(Rules, ball, "apply_burn"))
        {
            return;
        }

        StatusSystem.ApplyBurn(
            this,
            ball,
            SkillParams.EffectNumber(burnSkill, "烧伤", "自己等级", 0.0),
            SkillParams.EffectNumber(burnSkill, "烧伤", "自己层数", 2.0));
    }

    /// <summary>
    /// 一个方块被另一个方块撞到的伤害结算（含冰冻加成、碰撞伤害减免、伤害类型）。
    /// 返回本次结算结果（是否被闪避，供碰撞技能 / 通用触发判断）。
    /// </summary>
    private DamageResult ApplyCollisionDamage(
        BallState target,
        BallState attacker,
        double attackerVx0,
        double attackerVy0)
    {
        // 冻住的方块被撞：对方这次碰撞会多造成 freeze_hit_damage 点伤害。
        double freezeBonus = target.Frozen && !attacker.Frozen ? Rules.FrozenFreezeHitDamage : 0.0;

        double collideDamage = DamageSystem.CollideDamage(
            this, attacker, target, attackerVx0, attackerVy0, extraDamage: freezeBonus);
        double collideExtra = DamageSystem.CollisionExtraDamage(target, freezeBonus);

        var context = new DamageContext
        {
            Type = DamageSystem.CollisionDamageType(attacker),
            Kind = DamageKind.Attack,
            Source = DamageSource.Block,
            Subtype = DamageSubtype.Collision,
            Attacker = attacker,
            ExtraDamage = collideExtra,
        };

        return DamageSystem.ApplyDamageToBall(this, target, collideDamage, context);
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
            if (ball.ChargeBoosted)
            {
                cruisingSpeed += Rules.ChargeBoostSpeedBonus;
            }

            double adjustRatio = Math.Min(1.0, Rules.SpeedReturnRate * dt);
            double newSpeed = currentSpeed + (cruisingSpeed - currentSpeed) * adjustRatio;
            double scale = newSpeed / currentSpeed;

            // 方向不变：vx、vy 按同一比例缩放。
            ball.Vx *= scale;
            ball.Vy *= scale;
        }
    }

    /// <summary>冲刺速度每秒衰减量：优先读方块的 grow_positive 技能参数，P2-1 先用默认值。</summary>
    private static double DecaySpeedBonus(BallState ball) => 100.0;
}
