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
///   3. 战斗已开始时：有巡航速度的方块把速度大小拉回巡航速度（方向不变）；
///      无巡航速度的方块（图鉴 speed = 0）被撞飞后按固定减速度线性衰减到 0。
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

    /// <summary>
    /// 本局随机种子：创建世界时确定，之后不再变。
    /// 同一个种子 + 同一套初始阵容可以复现同一场战斗；作战记录头会写出种子，方便复盘。
    /// </summary>
    public int? Seed { get; init; }

    /// <summary>
    /// “判断运动”策略：接触层发现接触后，由它决定要不要推开/换速。
    /// 默认实现与旧版碰撞公式逐位一致；以后“只接触、不运动”的机制可换别的策略。
    /// </summary>
    public IMotionPolicy MotionPolicy { get; init; } = new StandardCollisionPolicy();

    /// <summary>
    /// 墙的“判断运动”策略：墙接触检测发现贴墙后，由它决定怎么钉位置/反弹。
    /// 默认实现与旧版逐位一致；以后“只接触、不反弹”的墙可换别的策略。
    /// </summary>
    public IWallMotionPolicy WallMotionPolicy { get; init; } = new StandardWallBouncePolicy();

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

    /// <summary>飞行中的充能球（P2-4b 充能系统）。</summary>
    public List<ChargeBallState> ChargeBalls { get; } = new();

    /// <summary>排队等待出发的黄球（延迟 0.6 秒）。</summary>
    public List<PendingYellowBallState> PendingYellowBalls { get; } = new();

    /// <summary>飞行中的电球（P2-4c 电球系统）。</summary>
    public List<ElectricBallState> ElectricBalls { get; } = new();

    /// <summary>场上的地面火焰区（P2-4c 火焰区系统）。</summary>
    public List<FireZoneState> FireZones { get; } = new();

    /// <summary>
    /// 是否记录每一步的实际生命值变化事件。界面层打开后可从 <see cref="HpChangeEvents"/> 生成飘字；
    /// 默认关闭，P2 规则断言等纯逻辑测试不受影响。
    /// </summary>
    public bool CollectHpChangeEvents { get; set; }

    /// <summary>本步内的实际生命值变化事件（掉血为负、回血/复活为正）；每步开始时清空，界面在 Step 之后读取。</summary>
    public List<HpChangeEvent> HpChangeEvents { get; } = new();

    /// <summary>按图鉴 id 在指定位置造一个新方块的工厂（电极分裂克隆体时用；由启动层绑定）。</summary>
    public Func<string, double, double, BallState>? BlockFactory { get; set; }

    /// <summary>已经触发过“阵营数量增幅”的阵营（键：positive:队伍 / negative:队伍），每种极只触发一次。</summary>
    public HashSet<string> MilestoneApplied { get; } = new(StringComparer.Ordinal);

    /// <summary>阵营 id → 显示名（普通队「A队」、隐藏电极阵营显示电极原名）；由启动层填充。</summary>
    public Dictionary<string, string> FactionDisplayNames { get; } = new(StringComparer.Ordinal);

    /// <summary>本局胜负结果（还没分出胜负时为 null）。</summary>
    public VictoryResult? Victory { get; private set; }

    /// <summary>防僵持方案①（无进展轻推）触发过几次；只读，给无头自测和排错用。</summary>
    public int StallNudgeCount { get; private set; }

    /// <summary>防僵持方案②（同一水平线反复碰撞轻推）触发过几次；只读，给无头自测和排错用。</summary>
    public int SameLineNudgeCount { get; private set; }

    /// <summary>正在进行的替身过程（本体已退场、替身在场）；由 SubstituteSystem 维护。</summary>
    public List<SubstitutionState> Substitutions { get; } = new();

    // 电极隐藏阵营 / 分裂克隆体名字 / 替身隐藏阵营的递增编号。
    private int _electrodeFactionCounter;
    private int _poleIndexCounter;
    private int _substituteFactionCounter;

    /// <summary>给一次替身过程分配唯一的隐藏阵营编号（本体没有阵营时，替身用它计胜负）。</summary>
    public string NextSubstituteFactionId() => $"替身{++_substituteFactionCounter}";

    /// <summary>给一对新电极分配唯一的隐藏阵营编号。</summary>
    public int NextElectrodeFactionId() => ++_electrodeFactionCounter;

    /// <summary>分裂出的极方块名字里的递增编号。</summary>
    public int NextPoleIndex() => ++_poleIndexCounter;

    /// <summary>开始对战：给每个方块一个随机方向的初始速度（大小 = 巡航速度）。</summary>
    public void StartBattle()
    {
        Started = true;
        _noProgressSeconds = 0.0;
        _lastTotalHp = -1.0;
        _sameLineContacts.Clear();
        StallNudgeCount = 0;
        SameLineNudgeCount = 0;
        foreach (BallState ball in Balls)
        {
            double angle = Random.NextDouble() * Math.PI * 2.0;
            ball.Vx = ball.CruisingSpeed * Math.Cos(angle);
            ball.Vy = ball.CruisingSpeed * Math.Sin(angle);
        }
    }

    /// <summary>
    /// 胜负判定（对应 Python 版每步结算后的结局检查）：
    /// 场上“有阵营的队数 + 无阵营的散方块数”≤ 1 时才分胜负——
    /// 剩一支队 → 该队胜；只剩一个散方块 → 该方块胜；一个不剩 → 平局。
    /// 队名取自 FactionDisplayNames（没有则用阵营 id），隐藏电极阵营显示电极原名。
    /// </summary>
    private void CheckVictory()
    {
        if (Victory is not null)
        {
            return;
        }

        var aliveTeams = new List<string>();
        var loneBalls = new List<BallState>();
        foreach (BallState ball in Balls)
        {
            if (!ball.IsAlive)
            {
                continue;
            }

            if (ball.Team is null)
            {
                loneBalls.Add(ball);
            }
            else if (!aliveTeams.Contains(ball.Team))
            {
                aliveTeams.Add(ball.Team);
            }
        }

        int sideCount = aliveTeams.Count + loneBalls.Count;
        if (sideCount > 1)
        {
            return;
        }

        if (aliveTeams.Count == 1)
        {
            string team = aliveTeams[0];
            string displayName = FactionDisplayNames.TryGetValue(team, out string? name) ? name : team;
            if (!FactionDisplayNames.ContainsKey(team))
            {
                // 隐藏电极阵营（id 形如「电极A#1」）：显示电极原名，不带后缀。
                foreach (BallState ball in Balls)
                {
                    if (ball.Team == team && ball.ElectrodeParentName is not null)
                    {
                        displayName = ball.ElectrodeParentName;
                        break;
                    }
                }
            }

            Victory = VictoryResult.ForTeam(team, displayName);
            RecordVictory();
            return;
        }

        if (loneBalls.Count == 1)
        {
            Victory = VictoryResult.ForBall(loneBalls[0]);
            RecordVictory();
            return;
        }

        Victory = VictoryResult.Draw();
        RecordVictory();
    }

    /// <summary>作战记录：胜负判定出来的那一刻记一条“比赛结束”（结尾一句）。</summary>
    private void RecordVictory()
    {
        if (Victory is null)
        {
            return;
        }

        int alive = 0;
        foreach (BallState ball in Balls)
        {
            if (ball.IsAlive)
            {
                alive += 1;
            }
        }

        BattleRecorder.Event(
            $"**比赛结束**：{Victory.DisplayName}（比赛用时 {BattleRecorder.FormatTime(BattleRecorder.Clock)}，场上还剩 {alive} 个方块）");
    }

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

    /// <summary>
    /// 防僵持（方案 1：无进展）：双方总生命连续多少秒没有任何变化，就认为战斗卡住了。
    /// 不按“有没有碰撞”判断——两条对称弹道互相追不上时完全没有碰撞，总生命也不会变。
    /// </summary>
    private double _noProgressSeconds;

    /// <summary>上一步全场合计生命（只看存活方块）；-1 表示还没初始化。</summary>
    private double _lastTotalHp = -1.0;

    /// <summary>
    /// 防僵持（方案 2：同一水平线反复碰撞）的检测表。
    /// 键是同一对方块（引用比较）；QuickCount = 时间窗口内撞了几次，AlignedCount = 连续“高度差很小”撞了几次，
    /// Elapsed = 距离这一串碰撞的第一次过了多少秒。两个计数各自达到阈值都会触发轻推（取并集）：
    /// 这样方块速度慢、6 秒内撞不满 3 次时，只要一直保持几乎相同高度，连续撞到 3 次也会触发。
    /// </summary>
    private readonly Dictionary<(BallState A, BallState B), (int QuickCount, int AlignedCount, double Elapsed)> _sameLineContacts = new();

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
        // 界面层要读本步生命值变化事件；先清掉上一步的（默认关闭时这个列表始终为空）。
        HpChangeEvents.Clear();

        // 每个物理步开始清零受力记录：LastForce 只反映本步最近一次碰撞 / 撞墙的力。
        foreach (BallState ball in Balls)
        {
            ball.LastForceX = 0.0;
            ball.LastForceY = 0.0;
        }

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

        // 2.5 防僵持（触发条件改成看“战斗有没有进展”，不再直接数“多久没碰撞”）：
        // ① 无进展：双方总生命连续一段时间没有变化 → 每个存活方块在自身方向附近轻轻偏一点
        //    （默认最多 3°，速度大小不变），让轨迹慢慢岔开、重新撞上；
        // ② 同一水平线反复弹：同一对方块短时间内反复“刚撞上”、且撞前几乎同高 → 只把这一对
        //    反向各偏 3° 左右，让它们离开这条线（检测在 HandleNewContact 里做）。
        if (Started && Victory is null)
        {
            UpdateNoProgress(dt);
            UpdateSameLineContacts(dt);
        }

        // 3. 速度回归：只朝巡航速度拉回大小，方向不变。
        if (Started)
        {
            ApplySpeedReturn(dt);
        }

        // 4. 绳子物理：拉近、断裂、僵持换向。
        RopeSystem.ApplyRopePhysics(this, dt);

        // 5. 电极自动接线：成对的极 / 附近满足规则的极自动连导线。
        PoleSystem.AutoConnectElectrodeWires(this);

        // 6. 充能球：正极产出、黄球延迟、飞行、到达结算。
        ChargeSystem.Update(this, dt);

        // 7. 电球：追踪 / 直线飞行 / 撞墙消失 / 命中敌方扣血。
        ElectricBallSystem.Update(this, dt);

        // 8. 地面火焰区：倒计时熄灭 + 刚走进来的敌方方块叠烧伤。
        FireZoneSystem.Update(this, dt);

        // 9. 清理死亡方块；有方块死亡时检查阵营数量增幅与胜负。
        if (RemoveDeadBalls())
        {
            PoleSystem.TryMilestones(this);
        }

        // 9.5 替身：本体退场后按替身状态计时——到点判定复活；替身全部死亡则判本体死亡。
        SubstituteSystem.Update(this, dt);

        CheckVictory();
    }

    /// <summary>
    /// 防僵持①：累计“双方总生命没有变化”的时间。
    /// 到阈值就让所有存活方块各自小角度偏转一次（默认最多 3°），速度大小不变。
    /// 只要有任何方块掉血 / 回血 / 死亡 / 新生成，计时就清零。
    /// </summary>
    private void UpdateNoProgress(double dt)
    {
        double totalHp = 0.0;
        foreach (BallState ball in Balls)
        {
            totalHp += Math.Max(0.0, ball.Hp);
        }

        if (_lastTotalHp < 0.0)
        {
            _lastTotalHp = totalHp;
            return;
        }

        if (Math.Abs(totalHp - _lastTotalHp) > 1e-6)
        {
            _lastTotalHp = totalHp;
            _noProgressSeconds = 0.0;
            return;
        }

        _noProgressSeconds += dt;
        if (_noProgressSeconds >= Rules.StallNoProgressSeconds)
        {
            _noProgressSeconds = 0.0;
            NudgeStalledBalls();
        }
    }

    /// <summary>
    /// 防僵持②的计时维护：每个物理步给每对“同线碰撞”记录加年龄，任一方已死亡就从表里删掉。
    /// 时间窗口只用来清零 QuickCount（6 秒内连撞的快速序列）；AlignedCount 不受时间限制，
    /// 只要每次碰撞前两者高度差都很小就会继续累计，方块慢、6 秒内撞不满时靠它兜底。
    /// </summary>
    private void UpdateSameLineContacts(double dt)
    {
        if (_sameLineContacts.Count == 0)
        {
            return;
        }

        List<(BallState A, BallState B)> stale = new();
        foreach (var pair in _sameLineContacts)
        {
            if (!pair.Key.A.IsAlive || !pair.Key.B.IsAlive)
            {
                stale.Add(pair.Key);
                continue;
            }

            double elapsed = pair.Value.Elapsed + dt;
            int quickCount = elapsed > Rules.StallSameLineWindow ? 0 : pair.Value.QuickCount;
            _sameLineContacts[pair.Key] = (quickCount, pair.Value.AlignedCount, elapsed);
        }

        foreach (var key in stale)
        {
            _sameLineContacts.Remove(key);
        }
    }

    /// <summary>
    /// 在场内创建一条绳子（外部调用入口）。
    /// 内部走 RopeSystem，保证创建后连接距离表同步更新。
    /// </summary>
    public RopeState CreateRope(string ropeId, BallState a, BallState b)
        => RopeSystem.CreateRope(this, ropeId, a, b);

    /// <summary>
    /// 把生命 ≤ 0 的方块移出战场，并清掉它们相关的状态记录。
    /// 返回是否真的有方块被移除（用来决定要不要更新阵营数量增幅 / 胜负）。
    /// </summary>
    private bool RemoveDeadBalls()
    {
        if (!Balls.Exists(ball => !ball.IsAlive))
        {
            return false;
        }

        // 0. 替身退场：带替身特殊效果的方块死亡时“自身退场但不算死亡”，
        //    先摘掉本体、召唤替身；它们不进下面的“被消灭”名单（真死由 SubstituteSystem.Update 判定）。
        bool substituted = false;
        foreach (BallState dead in new List<BallState>(Balls))
        {
            if (dead.IsAlive)
            {
                continue;
            }

            if (SubstituteSystem.TryRetire(this, dead))
            {
                substituted = true;
            }
        }

        // 只有替身在场的情况下，这里已经没有被消灭的方块了。
        if (!Balls.Exists(ball => !ball.IsAlive))
        {
            return substituted;
        }

        // 作战记录：先记下被消灭的方块（移除之后就找不到它们了）。
        foreach (BallState dead in Balls)
        {
            if (!dead.IsAlive)
            {
                BattleRecorder.Event($"{dead.Name} 被消灭");
            }
        }

        Balls.RemoveAll(ball => !ball.IsAlive);

        // 绳子：连着死亡方块的绳子一起移除（对应 Python 的 remove_ropes_with_ball），
        // 再重算连接距离，避免存活方块还挂着“已经不在场上”的连接。
        bool ropeRemoved = false;
        for (int i = Ropes.Count - 1; i >= 0; i--)
        {
            if (!Ropes[i].BallA.IsAlive || !Ropes[i].BallB.IsAlive)
            {
                BattleRecorder.Event($"绳子断开：{Ropes[i].BallA.Name} ↔ {Ropes[i].BallB.Name}（{Ropes[i].DisplayName}）");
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

        return true;
    }

    /// <summary>
    /// 把一个方块从场上移除，但**不当作死亡**（替身退场、替身全部退场时用）：
    /// 只摘方块、断开它的绳子、清掉接触记录，不记“被消灭”、也不会进死亡统计。
    /// </summary>
    public void RemoveBallFromField(BallState ball)
    {
        Balls.Remove(ball);

        bool ropeRemoved = false;
        for (int i = Ropes.Count - 1; i >= 0; i--)
        {
            if (Ropes[i].BallA != ball && Ropes[i].BallB != ball)
            {
                continue;
            }

            BattleRecorder.Event($"绳子断开：{Ropes[i].BallA.Name} ↔ {Ropes[i].BallB.Name}（{Ropes[i].DisplayName}）");
            Ropes.RemoveAt(i);
            ropeRemoved = true;
        }

        if (ropeRemoved)
        {
            RopeSystem.UpdateConnectionDistances(this);
        }

        RemoveBallFromContactRecords(ball);
    }

    /// <summary>把已离场的方块从碰撞 / 贴墙 / 同线记录里删掉，避免它继续参与“刚撞上”判断。</summary>
    private void RemoveBallFromContactRecords(BallState ball)
    {
        var stalePairs = new List<(BallState A, BallState B)>();
        foreach ((BallState A, BallState B) pair in _colliding.Keys)
        {
            if (pair.A == ball || pair.B == ball)
            {
                stalePairs.Add(pair);
            }
        }

        foreach ((BallState A, BallState B) pair in stalePairs)
        {
            _colliding.Remove(pair);
        }

        var staleWalls = new List<BallState>();
        foreach (BallState other in _wallTouching.Keys)
        {
            if (other == ball)
            {
                staleWalls.Add(other);
            }
        }

        foreach (BallState other in staleWalls)
        {
            _wallTouching.Remove(other);
        }

        var staleSameLine = new List<(BallState A, BallState B)>();
        foreach ((BallState A, BallState B) pair in _sameLineContacts.Keys)
        {
            if (pair.A == ball || pair.B == ball)
            {
                staleSameLine.Add(pair);
            }
        }

        foreach ((BallState A, BallState B) pair in staleSameLine)
        {
            _sameLineContacts.Remove(pair);
        }
    }

    /// <summary>
    /// 移动一个方块并处理撞墙。
    /// 顺序固定为：移动 → 接触检测 → 判断运动（默认钉位置/取反）→ 首次贴墙时发事件并跑墙规则。
    /// “撞墙后要做什么”（偏转、种火、触发技能）不再写在这里，由 <see cref="WallContactRuleRegistry"/> 按优先级执行。
    /// </summary>
    private void UpdateMovementAndWalls(BallState ball, double dt)
    {
        ball.X += ball.Vx * dt;
        ball.Y += ball.Vy * dt;

        // 1) 只检测：碰没碰墙、碰点在哪（不改状态、不消耗随机数）。
        WallContactEvent contact = WallContactSystem.Detect(ball, Area);

        // 2) 判断运动：默认策略把位置钉回墙内侧，并把对应方向的速度取反。
        if (contact.HasContact)
        {
            WallMotionPolicy.Apply(ball, in contact);
        }

        // 3) 只有“刚刚贴上墙”那一步才发事件 / 跑规则，避免贴墙期间反复触发。
        bool wasTouching = _wallTouching.TryGetValue(ball, out bool previous) && previous;
        if (contact.HasContact && !wasTouching)
        {
            BattleEventBus.Emit(BattleEvent.WallContactStarted(
                ball, contact.Sides, contact.ContactX, contact.ContactY));
            WallContactRuleRegistry.Handle(this, in contact);
        }

        _wallTouching[ball] = contact.HasContact;
    }

    /// <summary>
    /// 正横/正竖方向防卡死：速度方向正好水平或垂直时，随机偏 0.5~2 度。
    /// 偏转定义为施加「偏转力」：只改方向、不改速率，力记录进 LastForceX/Y。
    /// </summary>
    internal void NudgeAxisAlignedDirection(BallState ball)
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
        double newVx = speed * Math.Cos(angle);
        double newVy = speed * Math.Sin(angle);

        // 偏转力：Δv × 质量 ÷ ForceScale。方向 = Δv（偏转方向），只改方向不改速率。
        ball.LastForceX += (newVx - ball.Vx) * ball.Mass / ContactSystem.ForceScale;
        ball.LastForceY += (newVy - ball.Vy) * ball.Mass / ContactSystem.ForceScale;

        ball.Vx = newVx;
        ball.Vy = newVy;
    }

    /// <summary>
    /// 防僵持①的偏转：给每个存活方块的方向随机拧一个小角度（最多 StallNudgeDeg 度，默认 3°），
    /// 速度大小保持不变。偏转 = 施加偏转力（见 RotateVelocity）。做法参考旧版绳子“僵持换向”的
    /// 设计：不突然换随机方向，只在原方向附近偏一点，观感自然。
    /// 只剩 2 个方块时让它们反向偏转，保证两者的相对方向一定改变——否则两边同时
    /// 朝同一边偏、仍然平行，就可能一直追不上。
    /// </summary>
    private void NudgeStalledBalls()
    {
        var alive = new List<BallState>();
        foreach (BallState ball in Balls)
        {
            if (ball.IsAlive)
            {
                alive.Add(ball);
            }
        }

        double maxOffsetRad = Rules.StallNudgeDeg * Math.PI / 180.0;
        StallNudgeCount++;
        if (alive.Count == 2)
        {
            // 0.5~1 倍最大角、随机正负；两个方块反向转，相对角度至少改变 1 度左右。
            double baseOffset = (0.5 + Random.NextDouble() * 0.5) * maxOffsetRad;
            if (Random.NextDouble() < 0.5)
            {
                baseOffset = -baseOffset;
            }

            RotateVelocity(alive[0], baseOffset);
            RotateVelocity(alive[1], -baseOffset);
            return;
        }

        foreach (BallState ball in alive)
        {
            double sign = Random.NextDouble() < 0.5 ? -1.0 : 1.0;
            double offset = sign * (0.5 + Random.NextDouble() * 0.5) * maxOffsetRad;
            RotateVelocity(ball, offset);
        }
    }

    /// <summary>
    /// 防僵持②的偏转：让一对“卡在同一水平线”的方块反向各偏一点（默认 ±3° 以内，速度不变），
    /// 撞完这一下它们就会朝上下两个方向分开，不再沿原线反复弹。偏转 = 施加偏转力。
    /// </summary>
    private void NudgeBallsApart(BallState a, BallState b)
    {
        double maxOffsetRad = Rules.StallNudgeDeg * Math.PI / 180.0;
        SameLineNudgeCount++;
        // 至少偏 0.5 倍最大角（约 1.5°），避免随机到接近 0 度时“看似推了但几乎没分开”。
        double magnitude = (0.5 + Random.NextDouble() * 0.5) * maxOffsetRad;
        double baseOffset = Random.NextDouble() < 0.5 ? magnitude : -magnitude;
        RotateVelocity(a, baseOffset);
        RotateVelocity(b, -baseOffset);
    }

    /// <summary>
    /// 把方块的速度方向旋转 offsetRad（弧度），速度大小保持不变；速度接近 0 时不动。
    /// 偏转定义为施加「偏转力」：偏转力的方向就是速度变化的 Δv 方向（决定往哪边偏），
    /// 大小 = 冲量 ÷ ForceScale；速度 = 原速度 + 偏转力产生的速度变化。
    /// </summary>
    private static void RotateVelocity(BallState ball, double offsetRad)
    {
        double speed = Math.Sqrt(ball.Vx * ball.Vx + ball.Vy * ball.Vy);
        if (speed <= 0.001)
        {
            return;
        }

        double angle = Math.Atan2(ball.Vy, ball.Vx) + offsetRad;
        double newVx = speed * Math.Cos(angle);
        double newVy = speed * Math.Sin(angle);

        // 偏转力：Δv × 质量 ÷ ForceScale。方向 = Δv（偏转方向），只改方向不改速率。
        ball.LastForceX += (newVx - ball.Vx) * ball.Mass / ContactSystem.ForceScale;
        ball.LastForceY += (newVy - ball.Vy) * ball.Mass / ContactSystem.ForceScale;

        ball.Vx = newVx;
        ball.Vy = newVy;
    }

    /// <summary>
    /// 检查并处理两个方块的碰撞。接触层只负责发现接触并拍下碰撞前信息；
    /// “判断运动”（默认标准推开/换速）由 <see cref="MotionPolicy"/> 决定并执行；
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

        // 接触检测：只读位置/尺寸，同时把“撞上之前”的速度拍进事件（伤害公式要用）。
        ContactEvent contact = ContactSystem.Detect(a, b);
        bool collidingNow = contact.HasContact;

        if (collidingNow)
        {
            MotionKind motion = MotionPolicy.Decide(in contact);
            if (motion != MotionKind.None)
            {
                MotionPolicy.Apply(a, b, in contact, motion);
            }
        }

        bool wasColliding = _colliding.TryGetValue(pairKey, out bool previous) && previous;
        if (collidingNow && !wasColliding)
        {
            HandleNewContact(a, b, contact.PreVxA, contact.PreVyA, contact.PreVxB, contact.PreVyB);
        }

        _colliding[pairKey] = collidingNow;
    }

    /// <summary>
    /// 一对方块“刚撞上”时的结算入口（对应 Python 版 step_physics 的 contact 分支）。
    /// 具体步骤不在这里写死：由 <see cref="ContactRuleRegistry"/> 里的处理器按 Priority 自动排序执行，
    /// 包括自烧、冰冻撞飞、同队分流、碰撞伤害、延长冰冻、碰撞技能与“碰撞”通用触发等。
    /// </summary>
    private void HandleNewContact(BallState a, BallState b, double aVx0, double aVy0, double bVx0, double bVy0)
    {
        // 顺序不写死在这里：由 ContactRuleRegistry 按每条规则的 Priority 在启动时自动排好。
        ContactRuleRegistry.Handle(this, a, b, aVx0, aVy0, bVx0, bVy0);
    }

    /// <summary>
    /// 防僵持②：同一对方块在同一高度上反复弹（撞一次就互换水平速度，很快又沿原线撞回来）。
    /// 判定看“撞上之前”的状态：两者中心 Y 差很小、速度以水平方向为主。
    /// 触发条件取并集：① 6 秒窗口内撞满 StallSameLineContacts 次（快速来回）；
    /// ② 连续在“高度差很小”的条件下撞满 StallSameLineContacts 次（方块慢、6 秒撞不满时兜底）。
    /// 触发后把这一对反向各偏一个小角度，让它们离开这条高度线。
    /// 注意：这里不重置“无进展”计时——同线反复撞也在掉血，属于“有进展”，由方案①之外的
    /// 同线检测负责；两条互相追不上的弹道才由方案①（总生命不变）处理。
    /// </summary>
    internal void UpdateSameLineStall(BallState a, BallState b, double aVx0, double aVy0, double bVx0, double bVy0)
    {
        double sameLineDeltaY = Math.Abs(a.CenterY - b.CenterY);
        bool mostlyHorizontal = Math.Abs(aVx0) + Math.Abs(bVx0) > Math.Abs(aVy0) + Math.Abs(bVy0);
        var sameLineKey = (a, b);
        if (sameLineDeltaY <= Rules.StallSameLineMaxDeltaY && mostlyHorizontal)
        {
            int quickCount = 1;
            int alignedCount = 1;
            if (_sameLineContacts.TryGetValue(sameLineKey, out var sameLineState))
            {
                if (sameLineState.Elapsed <= Rules.StallSameLineWindow)
                {
                    quickCount = sameLineState.QuickCount + 1;
                }

                alignedCount = sameLineState.AlignedCount + 1;
            }

            if (quickCount >= Rules.StallSameLineContacts || alignedCount >= Rules.StallSameLineContacts)
            {
                _sameLineContacts[sameLineKey] = (0, 0, 0.0);
                NudgeBallsApart(a, b);
            }
            else
            {
                _sameLineContacts[sameLineKey] = (quickCount, alignedCount, 0.0);
            }
        }
        else
        {
            // 这对不再“同一高度、水平对撞”，连续计数从这里断掉。
            _sameLineContacts.Remove(sameLineKey);
        }
    }

    /// <summary>
    /// 一个方块被另一个方块撞到的伤害结算（含冰冻加成、碰撞伤害减免、伤害类型）。
    /// 返回本次结算结果（是否被闪避，供碰撞技能 / 通用触发判断）。
    /// </summary>
    internal DamageResult ApplyCollisionDamage(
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

    /// <summary>
    /// 速度结算：有巡航速度的方块把速度大小拉向“巡航速度”（图鉴 speed + 冲刺速度 + 充能加成），
    /// 方向保持不变；无巡航速度的方块没有回归目标，被撞飞后按固定减速度线性衰减到 0。
    /// 被冰冻/冰-减速的方块跳过（速度由状态机制管理）。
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

            // 状态在管速度时不回归/不衰减。
            if (ball.Frozen || ball.IceSlowed)
            {
                continue;
            }

            double currentSpeed = ball.Speed;
            if (currentSpeed <= 0.001)
            {
                continue; // 静止（比如开局前）没什么可结算的
            }

            // 无巡航速度：没有回归目标，速度按固定减速度线性减少，直到 0。
            if (!ball.HasCruisingSpeed)
            {
                double decayedSpeed = currentSpeed - Rules.NoCruiseSpeedDecay * dt;
                if (decayedSpeed <= 0.0)
                {
                    ball.Vx = 0.0;
                    ball.Vy = 0.0;
                }
                else
                {
                    double decayScale = decayedSpeed / currentSpeed;
                    ball.Vx *= decayScale;
                    ball.Vy *= decayScale;
                }

                continue;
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
