using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using BallGame.Core;
using BallGame.Domain;

namespace P2Verify;

/// <summary>
/// P2-1（运动与碰撞）/ P2-2（伤害与数值乘区）规则断言测试。
///
/// 用法：dotnet run --project godot/tools/P2Verify/P2Verify.csproj
/// 全部通过时打印 P2 VERIFY OK 并以 0 退出；有失败时打印 P2 VERIFY FAILED 并以 1 退出。
///
/// 这里的期望值来自 Python 版 主程序.py / config.py 的规则（功能与逻辑复述，
/// 不追求和 Python 逐步数值一模一样，但同一套规则下结果必须符合公式）。
/// </summary>
internal static class Program
{
    private static int _passed;
    private static readonly List<string> _failures = new();

    private static int Main()
    {
        RunMovementTests();
        RunWallTests();
        RunWallNudgeTests();
        RunSquareCollisionTests();
        RunCircleCollisionTests();
        RunSpeedReturnTests();
        RunNoCruiseSpeedDecayTests();
        RunCollisionDamageTests();
        RunDodgeTests();
        RunShieldTests();
        RunImmunityTests();
        RunValueBonusTests();
        RunCollisionFormulaTests();
        RunFrozenKnockTests();
        RunDeathTests();
        RunConfigFactoryTests();
        RunStatusTests();
        RunSkillEngineTests();
        RunStatusConfigTests();
        RunTagTests();
        RunRopeTests();
        RunPoleTests();
        RunChargeBallTests();
        RunElectricBallTests();
        RunFireZoneTests();
        RunVictoryTests();
        RunPoleConfigTests();
        RunGoldenTraceTests();
        RunForceTests();
        RunApplyForceEffectTests();
        RunContactRuleOrderTests();
        RunWallContactTests();
        RunFireZoneContactTests();
        RunElectricContactTests();
        RunBattleEventTests();
        RunSubstituteTests();
        RunHpChangeEventTests();

        Console.WriteLine();
        if (_failures.Count == 0)
        {
            Console.WriteLine($"P2 VERIFY OK：{_passed} 条断言全部通过");
            return 0;
        }

        Console.WriteLine($"P2 VERIFY FAILED：{_failures.Count} 条失败 / 共 {_passed + _failures.Count} 条");
        foreach (var failure in _failures)
        {
            Console.WriteLine("  - " + failure);
        }
        return 1;
    }

    // ------------------------------------------------------------------
    // 1. 匀速移动
    // ------------------------------------------------------------------

    private static void RunMovementTests()
    {
        var world = new BattleWorld();
        var ball = Square("block_1", 100, 100);
        ball.Vx = 120;
        ball.Vy = 90;
        world.Balls.Add(ball);

        world.Step(BattleWorld.FixedDt);
        CheckClose(ball.X, 102, "移动 1 步后 x = 100 + 120/60 = 102");
        CheckClose(ball.Y, 101.5, "移动 1 步后 y = 100 + 90/60 = 101.5");

        for (int i = 0; i < 9; i++)
        {
            world.Step(BattleWorld.FixedDt);
        }
        CheckClose(ball.X, 120, "移动 10 步后 x = 100 + 120×10/60 = 120");
        CheckClose(ball.Y, 115, "移动 10 步后 y = 100 + 90×10/60 = 115");
    }

    // ------------------------------------------------------------------
    // 2. 撞墙反弹
    // ------------------------------------------------------------------

    private static void RunWallTests()
    {
        // 左墙：x 钉在 16，vx 取反。
        var leftWorld = new BattleWorld();
        var leftBall = Square("block_1", 16.5, 300);
        leftBall.Vx = -120;
        leftBall.Vy = 60;
        leftWorld.Balls.Add(leftBall);
        leftWorld.Step(BattleWorld.FixedDt);
        CheckClose(leftBall.X, BattleWorld.WallThickness, "撞左墙后 x 钉在 16");
        CheckClose(leftBall.Vx, 120, "撞左墙后 vx 取反为 120");
        CheckClose(leftBall.Vy, 60, "撞左墙后 vy 不变");

        // 右墙：x 钉在 活动范围.right - 宽度 = 784 - 50 = 734。
        var rightWorld = new BattleWorld();
        var rightBall = Square("block_1", 733.5, 300);
        rightBall.Vx = 120;
        rightBall.Vy = 60;
        rightWorld.Balls.Add(rightBall);
        rightWorld.Step(BattleWorld.FixedDt);
        CheckClose(rightBall.X, 734, "撞右墙后 x 钉在 734");
        CheckClose(rightBall.Vx, -120, "撞右墙后 vx 取反为 -120");

        // 上墙：y 钉在 16，vy 取反。
        var topWorld = new BattleWorld();
        var topBall = Square("block_1", 300, 16.5);
        topBall.Vx = 60;
        topBall.Vy = -120;
        topWorld.Balls.Add(topBall);
        topWorld.Step(BattleWorld.FixedDt);
        CheckClose(topBall.Y, BattleWorld.WallThickness, "撞上墙后 y 钉在 16");
        CheckClose(topBall.Vy, 120, "撞上墙后 vy 取反为 120");

        // 下墙：y 钉在 活动范围.bottom - 高度 = 584 - 50 = 534。
        var bottomWorld = new BattleWorld();
        var bottomBall = Square("block_1", 300, 533.5);
        bottomBall.Vx = 60;
        bottomBall.Vy = 120;
        bottomWorld.Balls.Add(bottomBall);
        bottomWorld.Step(BattleWorld.FixedDt);
        CheckClose(bottomBall.Y, 534, "撞下墙后 y 钉在 534");
        CheckClose(bottomBall.Vy, -120, "撞下墙后 vy 取反为 -120");

        // 角：同时撞两面墙。
        var cornerWorld = new BattleWorld();
        var cornerBall = Square("block_1", 16.5, 16.5);
        cornerBall.Vx = -120;
        cornerBall.Vy = -120;
        cornerWorld.Balls.Add(cornerBall);
        cornerWorld.Step(BattleWorld.FixedDt);
        CheckClose(cornerBall.X, 16, "撞墙角后 x 钉在 16");
        CheckClose(cornerBall.Y, 16, "撞墙角后 y 钉在 16");
        CheckClose(cornerBall.Vx, 120, "撞墙角后 vx 取反为 120");
        CheckClose(cornerBall.Vy, 120, "撞墙角后 vy 取反为 120");

        // 长时间斜向运动：一直待在活动范围里，速度大小不变（不因撞墙损耗）。
        var bounceWorld = new BattleWorld();
        var bounceBall = Square("block_1", 400, 300);
        bounceBall.Vx = 150;
        bounceBall.Vy = 90;
        bounceWorld.Balls.Add(bounceBall);
        bool outOfBounds = false;
        bool speedChanged = false;
        for (int i = 0; i < 900; i++)
        {
            bounceWorld.Step(BattleWorld.FixedDt);
            if (bounceBall.X < 16 - 1e-9 || bounceBall.X > 734 + 1e-9 ||
                bounceBall.Y < 16 - 1e-9 || bounceBall.Y > 534 + 1e-9)
            {
                outOfBounds = true;
                break;
            }
            if (Math.Abs(bounceBall.Speed - Math.Sqrt(150.0 * 150.0 + 90.0 * 90.0)) > 1e-6)
            {
                speedChanged = true;
                break;
            }
        }
        CheckTrue(!outOfBounds, "撞墙 900 步后仍在活动范围内");
        CheckTrue(!speedChanged, "撞墙 900 步后速度大小不变（撞墙不损失速度）");
    }

    // ------------------------------------------------------------------
    // 3. 正横/正竖防卡死偏转
    // ------------------------------------------------------------------

    private static void RunWallNudgeTests()
    {
        // 正横撞左墙：偏转 0.5 度（固定随机序列：第一个 0 → 最小角度，第二个 0 → 取负方向）。
        var world = new BattleWorld { Random = new FixedRandomSource(0.0, 0.0) };
        var ball = Square("block_1", 16.5, 300);
        ball.Vx = -120; // 正横（vy = 0）
        ball.Vy = 0;
        world.Balls.Add(ball);
        world.Step(BattleWorld.FixedDt);

        // 撞左墙后速度先取反成 (120, 0)，再按 -0.5 度偏转（第二个随机数 0 < 0.5 取负）。
        double expectedAngle = -0.5 * Math.PI / 180.0;
        CheckClose(ball.Speed, 120, "偏转后速度大小仍为 120");
        CheckClose(ball.Vx, 120 * Math.Cos(expectedAngle), "偏转 0.5 度后 vx 符合公式", 1e-9);
        CheckClose(ball.Vy, 120 * Math.Sin(expectedAngle), "偏转 0.5 度后 vy 符合公式", 1e-9);

        // 偏转 = 施加偏转力：本步受力 = 撞墙力（+x 方向 120）+ 偏转力（Δv × 质量 ÷ 200）。
        double nudgeForceX = (ball.Vx - 120) * ball.Mass / ContactSystem.ForceScale;
        double nudgeForceY = (ball.Vy - 0) * ball.Mass / ContactSystem.ForceScale;
        CheckClose(ball.LastForceX, 120 + nudgeForceX, "撞墙后偏转：受力 = 撞墙力 120 + 偏转力 x 分量");
        CheckClose(ball.LastForceY, nudgeForceY, "撞墙后偏转：受力 y 分量 = 偏转力 y 分量");
        CheckTrue(nudgeForceX < 0 && nudgeForceY < 0, "偏转力方向 = 速度变化方向（向左偏 → 偏转力向左）");

        // 斜向撞墙不偏转：vy 保持 60。
        var obliqueWorld = new BattleWorld { Random = new FixedRandomSource(0.0, 0.0) };
        var obliqueBall = Square("block_1", 16.5, 300);
        obliqueBall.Vx = -120;
        obliqueBall.Vy = 60;
        obliqueWorld.Balls.Add(obliqueBall);
        obliqueWorld.Step(BattleWorld.FixedDt);
        CheckClose(obliqueBall.Vx, 120, "斜向撞墙后 vx 取反为 120");
        CheckClose(obliqueBall.Vy, 60, "斜向撞墙不偏转，vy 仍为 60");
    }

    // ------------------------------------------------------------------
    // 4. 正方形对正方形碰撞
    // ------------------------------------------------------------------

    private static void RunSquareCollisionTests()
    {
        // 质量相等、正面对撞：互换 vx。
        var world = new BattleWorld();
        var a = Square("block_1", 100, 300);
        a.Vx = 120;
        a.Vy = 60;
        var b = Square("block_1", 300, 300);
        b.Vx = -120;
        b.Vy = 60;
        world.Balls.Add(a);
        world.Balls.Add(b);
        for (int i = 0; i < 45; i++)
        {
            world.Step(BattleWorld.FixedDt);
        }
        CheckClose(a.Vx, -120, "等质量对撞后 a 的 vx 变成 -120");
        CheckClose(b.Vx, 120, "等质量对撞后 b 的 vx 变成 120");
        CheckClose(a.Vy, 60, "对撞（同 vy）后 a 的 vy 不变");
        CheckClose(b.Vy, 60, "对撞（同 vy）后 b 的 vy 不变");
        CheckTrue(b.X - a.X >= 50 - 1e-9, "对撞后两方块不再重叠");

        // 质量不等（100 vs 900）：按弹性公式交换 vx。
        var massWorld = new BattleWorld();
        var light = Square("block_1", 100, 300, mass: 100);
        light.Vx = 120;
        light.Vy = 60;
        var heavy = Square("bazi", 300, 300, mass: 900);
        heavy.Vx = -120;
        heavy.Vy = 60;
        massWorld.Balls.Add(light);
        massWorld.Balls.Add(heavy);
        for (int i = 0; i < 45; i++)
        {
            massWorld.Step(BattleWorld.FixedDt);
        }
        double expectedLight = ((100.0 - 900.0) * 120 + 2.0 * 900.0 * -120) / 1000.0;
        double expectedHeavy = ((900.0 - 100.0) * -120 + 2.0 * 100.0 * 120) / 1000.0;
        CheckClose(light.Vx, expectedLight, "质量 100 方块对撞后 vx 符合弹性公式");
        CheckClose(heavy.Vx, expectedHeavy, "质量 900 方块对撞后 vx 符合弹性公式");

        // 距离很远：一步内不碰撞，速度不变。
        var farWorld = new BattleWorld();
        var farA = Square("block_1", 100, 300);
        farA.Vx = 120;
        var farB = Square("block_1", 600, 300);
        farB.Vx = -120;
        farWorld.Balls.Add(farA);
        farWorld.Balls.Add(farB);
        farWorld.Step(BattleWorld.FixedDt);
        CheckClose(farA.Vx, 120, "远处方块未碰撞，vx 不变");
        CheckClose(farB.Vx, -120, "远处方块未碰撞，vx 不变");
    }

    // ------------------------------------------------------------------
    // 5. 圆形碰撞
    // ------------------------------------------------------------------

    private static void RunCircleCollisionTests()
    {
        // 圆形撞左墙：X 钉在 16（圆形也用外接正方形坐标）。
        var wallWorld = new BattleWorld();
        var circleBall = Circle("block_1", 16.5, 300);
        circleBall.Vx = -120;
        circleBall.Vy = 60;
        wallWorld.Balls.Add(circleBall);
        wallWorld.Step(BattleWorld.FixedDt);
        CheckClose(circleBall.X, 16, "圆形撞左墙后 X 钉在 16");
        CheckClose(circleBall.Vx, 120, "圆形撞左墙后 vx 取反为 120");

        // 圆对圆（半径 25）：迎面等质量 → 互换 vx。
        var world = new BattleWorld();
        var a = Circle("block_1", 100, 300);
        a.Vx = 120;
        var b = Circle("block_1", 250, 300);
        b.Vx = -120;
        world.Balls.Add(a);
        world.Balls.Add(b);
        for (int i = 0; i < 30; i++)
        {
            world.Step(BattleWorld.FixedDt);
        }
        CheckClose(a.Vx, -120, "圆对圆等质量对撞后 a 的 vx 变成 -120");
        CheckClose(b.Vx, 120, "圆对圆等质量对撞后 b 的 vx 变成 120");
        double dx = b.CenterX - a.CenterX;
        double dy = b.CenterY - a.CenterY;
        CheckTrue(Math.Sqrt(dx * dx + dy * dy) >= 50 - 1e-9, "圆对圆对撞后两圆不再重叠");
    }

    // ------------------------------------------------------------------
    // 6. 速度回归
    // ------------------------------------------------------------------

    private static void RunSpeedReturnTests()
    {
        // 速度从 100 回归到巡航速度 200：每步朝巡航速度靠近 5%（3.0 × 1/60）。
        var world = new BattleWorld { Started = true };
        var ball = Square("block_1", 200, 300);
        ball.Vx = 100;
        ball.Vy = 0;
        world.Balls.Add(ball);
        for (int i = 0; i < 60; i++)
        {
            world.Step(BattleWorld.FixedDt);
        }
        double expected = 200.0 - (200.0 - 100.0) * Math.Pow(1.0 - 0.05, 60);
        CheckClose(ball.Speed, expected, "速度回归 60 步后接近巡航速度 200");
        CheckClose(ball.Vy, 0, "速度回归不改变方向（vy 仍为 0）");

        // 战斗没开始：不做速度回归，速度不变。
        var idleWorld = new BattleWorld { Started = false };
        var idleBall = Square("block_1", 200, 300);
        idleBall.Vx = 100;
        idleBall.Vy = 0;
        idleWorld.Balls.Add(idleBall);
        for (int i = 0; i < 60; i++)
        {
            idleWorld.Step(BattleWorld.FixedDt);
        }
        CheckClose(idleBall.Speed, 100, "战斗未开始时不做速度回归");

        // 完全静止的方块保持静止（避免速度回归把 0/0 算坏）。
        var stillWorld = new BattleWorld { Started = true };
        var stillBall = Square("block_1", 300, 300);
        stillWorld.Balls.Add(stillBall);
        for (int i = 0; i < 30; i++)
        {
            stillWorld.Step(BattleWorld.FixedDt);
        }
        CheckClose(stillBall.Speed, 0, "静止方块保持静止");

        // 斜向速度回归：速度大小变化但方向比例不变（60:80 = 3:4）。
        var diagWorld = new BattleWorld { Started = true };
        var diagBall = Square("block_1", 300, 300);
        diagBall.Vx = 60;
        diagBall.Vy = 80;
        diagWorld.Balls.Add(diagBall);
        for (int i = 0; i < 60; i++)
        {
            diagWorld.Step(BattleWorld.FixedDt);
        }
        CheckTrue(diagBall.Speed > 100, "斜向速度回归后速度变大");
        CheckClose(diagBall.Vx / diagBall.Vy, 60.0 / 80.0, "速度回归保持方向（vx:vy 不变）");

        // 充能加成：巡航速度 +10（来自规则）。
        var chargeWorld = new BattleWorld { Started = true };
        var chargeBall = Square("block_1", 200, 300);
        chargeBall.Vx = 100;
        chargeBall.ChargeBoosted = true;
        chargeWorld.Balls.Add(chargeBall);
        for (int i = 0; i < 60; i++)
        {
            chargeWorld.Step(BattleWorld.FixedDt);
        }
        double expectedCharge = 210.0 - (210.0 - 100.0) * Math.Pow(1.0 - 0.05, 60);
        CheckClose(chargeBall.Speed, expectedCharge, "充能加成时速度回归目标是 210");
    }

    // ------------------------------------------------------------------
    // 6b. 无巡航速度：被撞飞后速度线性衰减到 0
    // ------------------------------------------------------------------

    private static void RunNoCruiseSpeedDecayTests()
    {
        // 无巡航速度（图鉴 speed = 0）的方块被撞到 200 速度：每步减 300/60 = 5，40 步归零。
        var world = new BattleWorld { Started = true };
        var ball = Square("no_cruise", 300, 300, speed: 0);
        ball.Vx = 200;
        ball.Vy = 0;
        world.Balls.Add(ball);
        for (int i = 0; i < 20; i++)
        {
            world.Step(BattleWorld.FixedDt);
        }
        CheckClose(ball.Speed, 100, "无巡航速度单位 20 步后速度 200→100");
        CheckClose(ball.Vy, 0, "无巡航速度衰减不改变方向（vy 仍为 0）");
        for (int i = 0; i < 20; i++)
        {
            world.Step(BattleWorld.FixedDt);
        }
        CheckClose(ball.Speed, 0, "无巡航速度单位 40 步后速度归零");
        CheckClose(ball.Vx, 0, "速度归零后 vx 也归零");
        CheckClose(ball.Vy, 0, "速度归零后 vy 也归零");

        // 斜向：速度变小但方向比例不变（60:80 = 3:4）。
        var diagWorld = new BattleWorld { Started = true };
        var diagBall = Square("no_cruise_diag", 300, 300, speed: 0);
        diagBall.Vx = 60;
        diagBall.Vy = 80;
        diagWorld.Balls.Add(diagBall);
        for (int i = 0; i < 12; i++)
        {
            diagWorld.Step(BattleWorld.FixedDt);
        }
        CheckClose(diagBall.Speed, 40, "无巡航速度单位斜向 12 步后速度 100→40");
        CheckClose(diagBall.Vx / diagBall.Vy, 60.0 / 80.0, "无巡航速度衰减保持方向（vx:vy 不变）");

        // 有巡航速度的方块仍按原回归规则，不受新衰减影响。
        var normalWorld = new BattleWorld { Started = true };
        var normalBall = Square("block_1", 200, 300);
        normalBall.Vx = 100;
        normalBall.Vy = 0;
        normalWorld.Balls.Add(normalBall);
        normalWorld.Step(BattleWorld.FixedDt);
        CheckClose(normalBall.Speed, 105, "有巡航速度的单位仍按 5% 回归，不被速度衰减影响");

        // 战斗没开始：无巡航速度的单位也不衰减。
        var idleWorld = new BattleWorld { Started = false };
        var idleBall = Square("no_cruise_idle", 300, 300, speed: 0);
        idleBall.Vx = 100;
        idleBall.Vy = 0;
        idleWorld.Balls.Add(idleBall);
        for (int i = 0; i < 30; i++)
        {
            idleWorld.Step(BattleWorld.FixedDt);
        }
        CheckClose(idleBall.Speed, 100, "战斗未开始时无巡航速度单位不衰减");
    }

    // ------------------------------------------------------------------
    // 7. P2-2：碰撞伤害（同队不互伤、不同队互相扣血）
    // ------------------------------------------------------------------

    private static void RunCollisionDamageTests()
    {
        // 同队：只推挤、不扣血。
        var sameTeamWorld = new BattleWorld();
        var sameA = Square("block_1", 100, 300);
        sameA.Team = "A";
        sameA.Attack = 30;
        sameA.Vx = 120;
        var sameB = Square("block_1", 250, 300);
        sameB.Team = "A";
        sameB.Attack = 30;
        sameB.Vx = -120;
        sameTeamWorld.Balls.Add(sameA);
        sameTeamWorld.Balls.Add(sameB);
        for (int i = 0; i < 40; i++)
        {
            sameTeamWorld.Step(BattleWorld.FixedDt);
        }
        CheckClose(sameA.Hp, 600, "同队碰撞不扣血（a）");
        CheckClose(sameB.Hp, 600, "同队碰撞不扣血（b）");

        // 不同队：撞一次双方各扣 30（攻击力 30、防御 0）。
        var world = new BattleWorld();
        var a = Square("block_1", 100, 300);
        a.Team = "A";
        a.Attack = 30;
        a.Vx = 120;
        var b = Square("block_1", 250, 300);
        b.Team = "B";
        b.Attack = 30;
        b.Vx = -120;
        world.Balls.Add(a);
        world.Balls.Add(b);
        for (int i = 0; i < 40; i++)
        {
            world.Step(BattleWorld.FixedDt);
        }
        CheckClose(a.Hp, 570, "不同队碰撞后 a 掉 30 血");
        CheckClose(b.Hp, 570, "不同队碰撞后 b 掉 30 血");

        // 没分队（Team = null）的两个方块也按“不同队”互伤。
        var nullTeamWorld = new BattleWorld();
        var nullA = Square("block_1", 100, 300);
        nullA.Attack = 30;
        nullA.Vx = 120;
        var nullB = Square("block_1", 250, 300);
        nullB.Attack = 30;
        nullB.Vx = -120;
        nullTeamWorld.Balls.Add(nullA);
        nullTeamWorld.Balls.Add(nullB);
        for (int i = 0; i < 40; i++)
        {
            nullTeamWorld.Step(BattleWorld.FixedDt);
        }
        CheckClose(nullA.Hp, 570, "未分队方块被撞也会掉血（a）");
        CheckClose(nullB.Hp, 570, "未分队方块被撞也会掉血（b）");
    }

    // ------------------------------------------------------------------
    // 8. P2-2：充能闪避
    // ------------------------------------------------------------------

    private static void RunDodgeTests()
    {
        // 闪避成功：伤害为 0，消耗 1 层充能，闪避次数 +1。
        var dodgeWorld = new BattleWorld { Rules = DodgeRules(chance: 1.0, maxTimes: 5, shield: 40) };
        var dodger = Square("block_1", 100, 100);
        dodger.SkillIds.Add("dodge_charge");
        dodger.ChargeCount = 1;
        dodgeWorld.Balls.Add(dodger);
        DamageResult dodged = DamageSystem.ApplyDamageToBall(dodgeWorld, dodger, 30, new DamageContext());
        CheckTrue(dodged.Dodged, "闪避成功时返回 Dodged = true");
        CheckClose(dodger.Hp, 600, "闪避成功不扣血");
        CheckTrue(dodger.ChargeCount == 0, "闪避成功消耗 1 层充能");
        CheckTrue(dodger.ChargeDodgeTimes == 1, "闪避成功后闪避次数 +1");

        // 概率为 0：不闪避、不消耗充能、不增加次数。
        var failWorld = new BattleWorld { Rules = DodgeRules(chance: 0.0, maxTimes: 5, shield: 40) };
        var failBall = Square("block_1", 100, 100);
        failBall.SkillIds.Add("dodge_charge");
        failBall.ChargeCount = 1;
        failWorld.Balls.Add(failBall);
        DamageResult failed = DamageSystem.ApplyDamageToBall(failWorld, failBall, 30, new DamageContext());
        CheckTrue(!failed.Dodged, "概率为 0 时不闪避");
        CheckClose(failBall.Hp, 570, "不闪避时正常扣血");
        CheckTrue(failBall.ChargeCount == 1 && failBall.ChargeDodgeTimes == 0, "不闪避不消耗充能/不计数");

        // 达到最多次数：不再闪避。
        var limitWorld = new BattleWorld { Rules = DodgeRules(chance: 1.0, maxTimes: 1, shield: 40) };
        var limitBall = Square("block_1", 100, 100);
        limitBall.SkillIds.Add("dodge_charge");
        limitBall.ChargeCount = 1;
        limitBall.ChargeDodgeTimes = 1;
        limitWorld.Balls.Add(limitBall);
        DamageResult limited = DamageSystem.ApplyDamageToBall(limitWorld, limitBall, 30, new DamageContext());
        CheckTrue(!limited.Dodged, "达到最多次数后不能再闪避");
        CheckClose(limitBall.Hp, 570, "达到次数上限后正常扣血");

        // 没有充能层数：不能闪避。
        var emptyWorld = new BattleWorld { Rules = DodgeRules(chance: 1.0, maxTimes: 5, shield: 40) };
        var emptyBall = Square("block_1", 100, 100);
        emptyBall.SkillIds.Add("dodge_charge");
        emptyWorld.Balls.Add(emptyBall);
        DamageResult empty = DamageSystem.ApplyDamageToBall(emptyWorld, emptyBall, 30, new DamageContext());
        CheckTrue(!empty.Dodged, "没有充能层数时不能闪避");
        CheckClose(emptyBall.Hp, 570, "没有充能时正常扣血");

        // 闪避成功给直接相连的方块加护盾。
        var linked = Square("block_1", 300, 100);
        var connectedDodger = Square("block_1", 100, 100);
        connectedDodger.SkillIds.Add("dodge_charge");
        connectedDodger.ChargeCount = 1;
        var grantWorld = new BattleWorld
        {
            Rules = DodgeRules(chance: 1.0, maxTimes: 5, shield: 40),
            ConnectionDistanceProvider = (a, b) =>
                (ReferenceEquals(a, connectedDodger) && ReferenceEquals(b, linked)) ||
                (ReferenceEquals(a, linked) && ReferenceEquals(b, connectedDodger))
                    ? 1
                    : 99,
        };
        grantWorld.Balls.Add(connectedDodger);
        grantWorld.Balls.Add(linked);
        DamageSystem.ApplyDamageToBall(grantWorld, connectedDodger, 30, new DamageContext());
        CheckClose(linked.Shield, 40, "闪避成功给相连方块加 40 护盾");

        // 没有直接相连的方块：不加护盾、不报错。
        var isolated = Square("block_1", 100, 100);
        isolated.SkillIds.Add("dodge_charge");
        isolated.ChargeCount = 1;
        var isolatedWorld = new BattleWorld { Rules = DodgeRules(chance: 1.0, maxTimes: 5, shield: 40) };
        isolatedWorld.Balls.Add(isolated);
        DamageSystem.ApplyDamageToBall(isolatedWorld, isolated, 30, new DamageContext());
        CheckClose(isolated.Shield, 0, "没有相连方块时不会凭空加护盾");
    }

    // ------------------------------------------------------------------
    // 9. P2-2：护盾
    // ------------------------------------------------------------------

    private static void RunShieldTests()
    {
        // 护盾吸收攻击伤害：先扣护盾、溢出的才扣血。
        var world = new BattleWorld();
        var target = Square("block_1", 100, 100);
        target.Shield = 100;
        world.Balls.Add(target);
        DamageResult result = DamageSystem.ApplyDamageToBall(world, target, 30, new DamageContext());
        CheckClose(target.Shield, 70, "护盾吸收 30 后剩 70");
        CheckClose(target.Hp, 600, "护盾够用时生命不变");
        CheckClose(result.AbsorbedByShield, 30, "记录护盾吸收 30");

        // 护盾不够：扣光护盾、剩余扣血。
        var partialWorld = new BattleWorld();
        var partial = Square("block_1", 100, 100);
        partial.Shield = 10;
        partialWorld.Balls.Add(partial);
        DamageSystem.ApplyDamageToBall(partialWorld, partial, 30, new DamageContext());
        CheckClose(partial.Shield, 0, "护盾不够时扣到 0");
        CheckClose(partial.Hp, 580, "护盾 10 挡 10 点，剩余 20 扣血");

        // “失去生命”类伤害绕过护盾。
        var loseLifeWorld = new BattleWorld();
        var loseLifeTarget = Square("block_1", 100, 100);
        loseLifeTarget.Shield = 100;
        loseLifeWorld.Balls.Add(loseLifeTarget);
        DamageSystem.ApplyDamageToBall(
            loseLifeWorld, loseLifeTarget, 30, new DamageContext { Kind = DamageKind.LoseLife });
        CheckClose(loseLifeTarget.Hp, 570, "失去生命伤害绕过护盾直接扣血");
        CheckClose(loseLifeTarget.Shield, 100, "失去生命伤害不消耗护盾");

        // 特殊效果带 shield_blocks_all：护盾也能挡“失去生命”伤害。
        var allRules = new BattleRules();
        allRules.ShieldBlocksAllEffects.Add("god_shield");
        var allWorld = new BattleWorld { Rules = allRules };
        var allTarget = Square("block_1", 100, 100);
        allTarget.Shield = 100;
        allTarget.EffectIds.Add("god_shield");
        allWorld.Balls.Add(allTarget);
        DamageSystem.ApplyDamageToBall(
            allWorld, allTarget, 30, new DamageContext { Kind = DamageKind.LoseLife });
        CheckClose(allTarget.Shield, 70, "shield_blocks_all 生效时护盾能挡失去生命伤害");
    }

    // ------------------------------------------------------------------
    // 10. P2-2：伤害减免（免疫）
    // ------------------------------------------------------------------

    private static void RunImmunityTests()
    {
        var rules = new BattleRules();
        rules.DamageReductions["flame_resist"] = new DamageReductionRule
        {
            EffectId = "flame_resist",
            DamageTypes = new[] { DamageType.Fire },
            Multiplier = 0.8,
        };

        // 火焰伤害 30 → 24。
        var fireWorld = new BattleWorld { Rules = rules };
        var fireTarget = Square("block_1", 100, 100);
        fireTarget.EffectIds.Add("flame_resist");
        fireWorld.Balls.Add(fireTarget);
        DamageResult fireResult = DamageSystem.ApplyDamageToBall(
            fireWorld, fireTarget, 30,
            new DamageContext { Type = DamageType.Fire, Subtype = DamageSubtype.Collision });
        CheckClose(fireResult.Remaining, 24, "烈焰：火焰伤害 30 降为 24");
        CheckClose(fireTarget.Hp, 576, "烈焰：生命减少 24");

        // 普通伤害不受“烈焰”影响。
        var normalWorld = new BattleWorld { Rules = rules };
        var normalTarget = Square("block_1", 100, 100);
        normalTarget.EffectIds.Add("flame_resist");
        normalWorld.Balls.Add(normalTarget);
        DamageSystem.ApplyDamageToBall(
            normalWorld, normalTarget, 30,
            new DamageContext { Type = DamageType.Normal, Subtype = DamageSubtype.Collision });
        CheckClose(normalTarget.Hp, 570, "烈焰只减火焰伤害，普通伤害仍扣 30");

        // 额外伤害不参与减伤：火焰 30 × 0.8 + 额外 5 = 29。
        var extraWorld = new BattleWorld { Rules = rules };
        var extraTarget = Square("block_1", 100, 100);
        extraTarget.EffectIds.Add("flame_resist");
        extraWorld.Balls.Add(extraTarget);
        DamageResult extraResult = DamageSystem.ApplyDamageToBall(
            extraWorld, extraTarget, 35,
            new DamageContext
            {
                Type = DamageType.Fire,
                Subtype = DamageSubtype.Collision,
                ExtraDamage = 5,
            });
        CheckClose(extraResult.Remaining, 29, "额外伤害不参与减伤：30×0.8+5=29");

        // 防御先减、再减伤：火焰 30、防御 10 → 基础 20 → ×0.8 = 16。
        var defenseWorld = new BattleWorld { Rules = rules };
        var defenseTarget = Square("block_1", 100, 100);
        defenseTarget.EffectIds.Add("flame_resist");
        defenseTarget.Defense = 10;
        defenseWorld.Balls.Add(defenseTarget);
        DamageResult defenseResult = DamageSystem.ApplyDamageToBall(
            defenseWorld, defenseTarget, 30,
            new DamageContext { Type = DamageType.Fire, Subtype = DamageSubtype.Collision });
        CheckClose(defenseResult.Remaining, 16, "防御 → 减伤顺序： (30-10)×0.8 = 16");

        // “失去生命”伤害不参与减伤（只对攻击类伤害生效）。
        var loseLifeWorld = new BattleWorld { Rules = rules };
        var loseLifeTarget = Square("block_1", 100, 100);
        loseLifeTarget.EffectIds.Add("flame_resist");
        loseLifeWorld.Balls.Add(loseLifeTarget);
        DamageSystem.ApplyDamageToBall(
            loseLifeWorld, loseLifeTarget, 30,
            new DamageContext { Type = DamageType.Fire, Kind = DamageKind.LoseLife });
        CheckClose(loseLifeTarget.Hp, 570, "失去生命伤害不吃减伤");
    }

    // ------------------------------------------------------------------
    // 11. P2-2：数值乘区
    // ------------------------------------------------------------------

    private static void RunValueBonusTests()
    {
        var rules = BattleRules.CreateDefault();

        var ball = Square("block_1", 0, 0);
        ball.Attack = 30;
        CheckClose(ValueMath.CurrentAttackValue(ball, rules), 30, "基础攻击力 30");

        ball.Frozen = true;
        CheckClose(ValueMath.CurrentAttackValue(ball, rules), 0, "冻住时攻击力为 0");
        ball.Frozen = false;

        ball.ChargeBoosted = true;
        CheckClose(ValueMath.CurrentAttackValue(ball, rules), 33, "充能加成时攻击力 +3");
        ball.ChargeBoosted = false;

        ball.IceSlowed = true;
        CheckClose(ValueMath.CurrentAttackValue(ball, rules), 24, "冰-减速时攻击力 ×0.8");
        ball.IceSlowed = false;

        ball.AddStandardBonus(ValueMath.ValueAttack, 0.26);
        CheckClose(ValueMath.CurrentAttackValue(ball, rules), 37.8, "标准乘区 +0.26：30×1.26=37.8");

        ball.AddSpecialZone(ValueMath.ValueAttack, "zone1", 1.09);
        CheckClose(ValueMath.CurrentAttackValue(ball, rules), 37.8 * 1.09, "特殊乘区 ×1.09 后连乘");

        ball.AddFinalMultiplier(ValueMath.ValueAttack, 1.2);
        CheckClose(ValueMath.CurrentAttackValue(ball, rules), 37.8 * 1.09 * 1.2, "最终乘区 ×1.2 最后乘");

        ball.AddExtraDamage(ValueMath.ValueAttack, 2);
        CheckClose(ValueMath.CurrentAttackValue(ball, rules), 37.8 * 1.09 * 1.2 + 2, "额外伤害最后加");

        var bonusBall = Square("block_1", 0, 0);
        bonusBall.Attack = 30;
        bonusBall.AddExtraBonus(ValueMath.ValueAttack, 0.5);
        CheckClose(ValueMath.CurrentAttackValue(bonusBall, rules), 45, "额外倍率 +0.5：30×1.5=45");
    }

    // ------------------------------------------------------------------
    // 12. P2-2：碰撞伤害公式（正面 / 背面 / 减免）
    // ------------------------------------------------------------------

    private static void RunCollisionFormulaTests()
    {
        var world = new BattleWorld();

        // 正面撞击：攻击力 30。
        var attacker = Square("block_1", 200, 300);
        attacker.Attack = 30;
        attacker.Vx = 100;
        var frontTarget = Square("block_1", 250, 300);
        CheckClose(
            DamageSystem.CollideDamage(world, attacker, frontTarget, 100, 0),
            30,
            "正面撞击伤害 = 攻击力 30");

        // 背面撞击：目标是“背后” → ×0.5 = 15。
        var backTarget = Square("block_1", 150, 300);
        CheckClose(
            DamageSystem.CollideDamage(world, attacker, backTarget, 100, 0),
            15,
            "背面撞击伤害 ×0.5 = 15");

        // 撞击方静止（速度为 0）不做背面判定。
        CheckClose(
            DamageSystem.CollideDamage(world, attacker, backTarget, 0, 0),
            30,
            "撞击方静止时不判背面，伤害仍为 30");

        // 被打方有 collision_damage_reduce：额外伤害 = 0 - 4 = -4 → 26。
        var reducedTarget = Square("block_1", 250, 300);
        reducedTarget.CollisionDamageReduce = 4;
        CheckClose(
            DamageSystem.CollideDamage(world, attacker, reducedTarget, 100, 0),
            26,
            "collision_damage_reduce 4 → 碰撞伤害 26");

        // 碰撞伤害类型由攻击方技能决定。
        var burner = Square("block_1", 0, 0);
        burner.SkillIds.Add("apply_burn");
        CheckTrue(DamageSystem.CollisionDamageType(burner) == DamageType.Fire, "带烧伤技能的碰撞是火焰伤害");

        var freezer = Square("block_1", 0, 0);
        freezer.SkillIds.Add("apply_freeze");
        CheckTrue(DamageSystem.CollisionDamageType(freezer) == DamageType.Ice, "带冰冻技能的碰撞是冰冻伤害");

        var extender = Square("block_1", 0, 0);
        extender.SkillIds.Add("extend_freeze");
        CheckTrue(DamageSystem.CollisionDamageType(extender) == DamageType.Ice, "带延长冰冻技能的碰撞是冰冻伤害");

        CheckTrue(DamageSystem.CollisionDamageType(Square("block_1", 0, 0)) == DamageType.Normal, "普通方块是普通伤害");
    }

    // ------------------------------------------------------------------
    // 13. P2-2：冻住的方块被撞（反弹 + 额外伤害）
    // ------------------------------------------------------------------

    private static void RunFrozenKnockTests()
    {
        var world = new BattleWorld();
        var frozenBall = Square("block_1", 100, 300);
        frozenBall.Frozen = true;
        frozenBall.Attack = 30;
        frozenBall.Vx = 120;
        var hitter = Square("block_1", 140, 300);
        hitter.Attack = 30;
        hitter.Vx = -120;
        world.Balls.Add(frozenBall);
        world.Balls.Add(hitter);

        world.Step(BattleWorld.FixedDt);

        // 冻结方被撞开：速度 = 撞击方碰撞前速度 × 0.6；撞击方原速反弹。
        CheckClose(frozenBall.Vx, -72, "冻住的方块被撞后按 0.6 倍速度被撞开");
        CheckClose(hitter.Vx, 120, "撞击方原速反弹");
        // 冻住的方块被撞时对方多造成 5 点伤害：30 + 5 = 35。
        CheckClose(frozenBall.Hp, 565, "冻住的方块被撞多掉 5 点（30+5=35）");
        // 冻住的方块攻击力为 0（当前攻击力规则），所以撞击方这次不掉血。
        CheckClose(hitter.Hp, 600, "冻住的方块攻击力为 0，撞击方不掉血");
        // 冰冻撞飞也要记力（口径同碰撞）：撞击方的速度没再变（Δv 0），
        // 冻住方从 -120（弹性交换后）被撞飞到 -72，额外 Δv +48 → 额外力 +24，
        // 叠加碰撞力 -120 → 合力 -96。
        CheckClose(hitter.LastForceX, 120, "冰冻撞飞：撞击方碰撞力 120 仍记录");
        CheckClose(frozenBall.LastForceX, -96, "冰冻撞飞：冻住方合力 = 碰撞 -120 + 撞飞 +24");
    }

    // ------------------------------------------------------------------
    // 14. P2-2：死亡清理
    // ------------------------------------------------------------------

    private static void RunDeathTests()
    {
        var world = new BattleWorld();
        var doomed = Square("block_1", 100, 100);
        doomed.Hp = 20;
        world.Balls.Add(doomed);
        DamageSystem.ApplyDamageToBall(world, doomed, 30, new DamageContext());
        CheckTrue(doomed.Hp <= 0, "生命被打到 0 以下");
        world.Step(BattleWorld.FixedDt);
        CheckTrue(world.Balls.Count == 0, "生命 ≤0 的方块在下一步被移出战场");
    }

    // ------------------------------------------------------------------
    // 15. P2-2：从 config.json 生成战斗规则（数据驱动）
    // ------------------------------------------------------------------

    private static void RunConfigFactoryTests()
    {
        string? configPath = FindConfigPath();
        if (configPath is null)
        {
            _failures.Add("找不到 godot/assets/data/config.json，无法验证配置 → 规则");
            return;
        }

        ConfigData data = ConfigData.LoadFromFile(configPath);
        BattleRules rules = BattleRulesFactory.FromConfig(data);
        BattleRules defaults = BattleRules.CreateDefault();

        CheckTrue(rules.DodgeChargeSkills.ContainsKey("dodge_charge"), "配置里能读出充能闪避技能");
        DodgeChargeRule dodge = rules.DodgeChargeSkills["dodge_charge"];
        CheckClose(dodge.Chance, 0.6, "dodge_charge 概率 = 0.6");
        CheckTrue(dodge.MaxTimes == 5, "dodge_charge 最多次数 = 5");
        CheckClose(dodge.Shield, 40, "dodge_charge 护盾 = 40");

        CheckTrue(rules.DamageReductions.ContainsKey("flame_resist"), "配置里能读出烈焰减伤");
        DamageReductionRule flame = rules.DamageReductions["flame_resist"];
        CheckTrue(flame.DamageTypes.Count == 1 && flame.DamageTypes[0] == DamageType.Fire, "烈焰只对火焰伤害生效");
        CheckClose(flame.Multiplier, 0.8, "烈焰倍率 = 0.8");

        CheckClose(rules.BackHitFactor, 0.5, "背面撞击倍率 = 0.5");
        CheckClose(rules.FrozenFreezeHitDamage, 5, "冰冻被撞额外伤害 = 5");
        CheckClose(rules.FrozenKnockRatio, 0.6, "冰冻撞飞倍率 = 0.6");
        CheckClose(rules.ChargeBoostAttackBonus, 3, "充能加成攻击力 = 3");
        CheckClose(rules.ChargeBoostSpeedBonus, 10, "充能加成速度 = 10");
        CheckClose(rules.IceSlowAttackBonus, -0.2, "冰-减速攻击力加成 = -0.2");
        CheckClose(rules.SpeedReturnRate, 3, "速度回归速率 = 3.0");
        CheckClose(rules.NoCruiseSpeedDecay, 300, "无巡航速度衰减 = 300 像素/秒²");
        CheckTrue(rules.ShieldBlocksAllEffects.Count == 0, "当前没有 shield_blocks_all 效果");

        // 默认规则必须和配置读出来的一致（防止两处数值分叉）。
        CheckClose(defaults.BackHitFactor, rules.BackHitFactor, "默认规则与配置一致：背面撞击");
        CheckClose(defaults.FrozenFreezeHitDamage, rules.FrozenFreezeHitDamage, "默认规则与配置一致：冰冻被撞伤害");
        CheckClose(defaults.FrozenKnockRatio, rules.FrozenKnockRatio, "默认规则与配置一致：冰冻撞飞");
        CheckClose(defaults.ChargeBoostAttackBonus, rules.ChargeBoostAttackBonus, "默认规则与配置一致：充能攻击");
        CheckClose(defaults.ChargeBoostSpeedBonus, rules.ChargeBoostSpeedBonus, "默认规则与配置一致：充能速度");
        CheckClose(defaults.IceSlowAttackBonus, rules.IceSlowAttackBonus, "默认规则与配置一致：冰-减速");
        CheckClose(defaults.SpeedReturnRate, rules.SpeedReturnRate, "默认规则与配置一致：速度回归");
        CheckClose(defaults.NoCruiseSpeedDecay, rules.NoCruiseSpeedDecay, "默认规则与配置一致：无巡航速度衰减");
        DodgeChargeRule defaultDodge = defaults.DodgeChargeSkills["dodge_charge"];
        CheckClose(defaultDodge.Chance, dodge.Chance, "默认规则与配置一致：闪避概率");
        CheckTrue(defaultDodge.MaxTimes == dodge.MaxTimes, "默认规则与配置一致：闪避次数");
        CheckClose(defaultDodge.Shield, dodge.Shield, "默认规则与配置一致：闪避护盾");
        CheckClose(defaults.DamageReductions["flame_resist"].Multiplier, flame.Multiplier, "默认规则与配置一致：烈焰倍率");
    }

    // ------------------------------------------------------------------
    // 16. P2-3：状态（冰-减速 / 冰冻 / 解冻 / 烧伤 / 充能加成 / 烈焰升级）
    // ------------------------------------------------------------------

    private static void RunStatusTests()
    {
        // ① 第一次冰冻撞击：进入冰-减速，速度 ×0.7，攻击力 -0.2。
        var world = new BattleWorld();
        var target = Square("block_1", 200, 300);
        target.Vx = 100;
        var freezer = Square("block_1", 0, 0);
        freezer.SkillIds.Add("apply_freeze");
        world.Balls.Add(target);

        StatusSystem.ApplyIceStatus(world, target, freezer);
        CheckTrue(StatusSystem.HasStatus(target, "ice_slow"), "第一次冰冻撞击 → 冰-减速");
        CheckClose(target.Speed, 70, "冰-减速后速度 ×0.7");
        CheckClose(
            StatusSystem.GetStatus(target, "ice_slow")!.GetParam("attack_bonus"),
            -0.2,
            "冰-减速的攻击力 -0.2");

        // ② 第二次冰冻撞击：冰-减速 → 冰冻（速度清零，解冻伤害 20 + 0.008×600 = 24.8）。
        StatusSystem.ApplyIceStatus(world, target, freezer);
        CheckTrue(StatusSystem.HasStatus(target, "frozen"), "第二次冰冻撞击 → 冰冻");
        CheckTrue(!StatusSystem.HasStatus(target, "ice_slow"), "转冰冻后冰-减速消失");
        CheckClose(target.Speed, 0, "冰冻后速度清零");
        StatusInstance frozen = StatusSystem.GetStatus(target, "frozen")!;
        CheckClose(frozen.GetParam("thaw_damage"), 24.8, "解冻伤害 = 20 + 0.008×600");
        CheckClose(frozen.TimeLeft, 3, "冰冻持续 3 秒");

        // ③ 冰-减速到点后把速度大小恢复回去。
        var slowWorld = new BattleWorld();
        var slowBall = Square("block_1", 200, 300);
        slowBall.Vx = 100;
        slowWorld.Balls.Add(slowBall);
        StatusSystem.ApplyIceStatus(
            slowWorld, slowBall, freezer, iceSlowSeconds: 0.1, freezeSeconds: 3);
        CheckClose(slowBall.Speed, 70, "冰-减速生效时速度 70");
        for (int i = 0; i < 7; i++)
        {
            slowWorld.Step(BattleWorld.FixedDt);
        }

        CheckTrue(!StatusSystem.HasStatus(slowBall, "ice_slow"), "冰-减速 0.1 秒后解除");
        CheckClose(slowBall.Speed, 100, "冰-减速解除后速度恢复到 100");

        // ④ 冰冻倒计时结束：速度恢复、按公式吃解冻伤害。
        var thawWorld = new BattleWorld { Random = new FixedRandomSource(0.0) };
        var thawBall = Square("block_1", 200, 300);
        thawBall.Vx = 100;
        thawWorld.Balls.Add(thawBall);
        StatusSystem.DoFreeze(thawWorld, thawBall, 0.5, previousSpeed: 100);
        for (int i = 0; i < 31; i++)
        {
            thawWorld.Step(BattleWorld.FixedDt);
        }

        CheckTrue(!StatusSystem.HasStatus(thawBall, "frozen"), "冰冻 0.5 秒后解冻");
        CheckClose(thawBall.Speed, 100, "解冻后速度恢复到 100");
        CheckClose(thawBall.Hp, 600 - 24.8, "解冻伤害 24.8");

        // ⑤ 解冻伤害随冻结期间被撞次数增加：每中 1 次加 0.0045×0.9×最大生命。
        var hitWorld = new BattleWorld();
        var hitBall = Square("block_1", 200, 300);
        hitWorld.Balls.Add(hitBall);
        StatusSystem.SetStatus(
            hitWorld.Rules,
            hitBall,
            "frozen",
            0.01,
            new Dictionary<string, double>
            {
                ["orig_speed"] = 100,
                ["thaw_damage"] = 24.8,
                ["knock_decay_rate"] = 0,
                ["freeze_hit_count"] = 1,
                ["frozen_elapsed"] = 0,
                ["uncap_logged"] = 0,
            });
        hitWorld.Step(BattleWorld.FixedDt);
        CheckClose(hitBall.Hp, 600 - 24.8 - 0.0045 * 0.9 * 600, "解冻伤害随被撞次数增加");

        // ⑥ 烧伤：每 1.2 秒结算一次“等级×2.5”的火焰伤害，层数 -1，层数耗尽后解除。
        var burnWorld = new BattleWorld();
        var burnBall = Square("block_1", 200, 300);
        burnWorld.Balls.Add(burnBall);
        StatusSystem.ApplyBurn(burnWorld, burnBall, 2, 3);
        CheckTrue(StatusSystem.HasStatus(burnBall, "burn"), "叠加烧伤成功");
        StatusInstance burn = StatusSystem.GetStatus(burnBall, "burn")!;
        CheckClose(burn.GetParam("level"), 2, "烧伤等级 2");
        CheckClose(burn.GetParam("stacks"), 3, "烧伤层数 3");
        for (int i = 0; i < 73; i++)
        {
            burnWorld.Step(BattleWorld.FixedDt);
        }

        CheckClose(burnBall.Hp, 600 - 5, "第一次烧伤结算 2×2.5 = 5");
        CheckClose(burn.GetParam("stacks"), 2, "烧伤结算后层数 -1");
        for (int i = 0; i < 150; i++)
        {
            burnWorld.Step(BattleWorld.FixedDt);
        }

        CheckTrue(!StatusSystem.HasStatus(burnBall, "burn"), "层数耗尽后烧伤解除");
        CheckClose(burnBall.Hp, 600 - 15, "三次烧伤共掉 15 点");

        // ⑦ 免疫烧伤（immune_burn）：只掉层数、不掉血，第一次结算间隔 1.2 + 1.0 秒。
        var immuneWorld = new BattleWorld();
        var immuneBall = Square("block_1", 200, 300);
        immuneBall.EffectIds.Add("immune_burn");
        immuneWorld.Balls.Add(immuneBall);
        StatusSystem.ApplyBurn(immuneWorld, immuneBall, 2, 2);
        for (int i = 0; i < 140; i++)
        {
            immuneWorld.Step(BattleWorld.FixedDt);
        }

        CheckClose(immuneBall.Hp, 600, "免疫烧伤不掉血");
        CheckClose(
            StatusSystem.GetStatus(immuneBall, "burn")!.GetParam("stacks"),
            1,
            "免疫烧伤只掉层数");

        // ⑧ 充能加成（good）：冻住期间暂停计时，解冻后继续走表。
        var boostWorld = new BattleWorld();
        var boostBall = Square("block_1", 200, 300);
        boostWorld.Balls.Add(boostBall);
        StatusSystem.SetStatus(boostWorld.Rules, boostBall, "charge_boost", 0.1);
        StatusSystem.DoFreeze(boostWorld, boostBall, 0.5, previousSpeed: 100);
        for (int i = 0; i < 10; i++)
        {
            boostWorld.Step(BattleWorld.FixedDt);
        }

        CheckTrue(StatusSystem.HasStatus(boostBall, "charge_boost"), "冻住期间充能加成暂停");
        for (int i = 0; i < 35; i++)
        {
            boostWorld.Step(BattleWorld.FixedDt);
        }

        CheckTrue(!StatusSystem.HasStatus(boostBall, "charge_boost"), "解冻后充能加成继续计时并到期");

        // ⑨ 烈焰升级三级：等级要求 + 三级各自的效果。
        var upgradeWorld = new BattleWorld();
        var upgrader = Square("block_1", 200, 300);
        upgrader.SkillIds.Add("flame_upgrade");
        upgrader.Attack = 30;
        upgrader.Vx = 200;
        upgradeWorld.Balls.Add(upgrader);

        StatusSystem.ApplyBurn(upgradeWorld, upgrader, 15, 5);
        CheckTrue(upgrader.FlameUpgradeLevel == 1, "达到 15 级 5 层 → 升到烈焰 1 级");
        CheckClose(upgrader.CruisingSpeed, 250, "烈焰 1 级巡航速度 +50");
        CheckClose(upgrader.Hp, 570, "烈焰 1 级失去 30 生命");
        CheckClose(upgrader.Vx, 250, "烈焰 1 级速度拉到新巡航速度");

        StatusSystem.ApplyBurn(upgradeWorld, upgrader, 20, 10);
        CheckTrue(upgrader.FlameUpgradeLevel == 2, "达到 20 级 10 层 → 升到烈焰 2 级");
        CheckClose(upgrader.MaxHp, 660, "烈焰 2 级生命上限 +60");
        CheckClose(upgrader.Hp, 630, "烈焰 2 级生命 +60");
        CheckClose(upgrader.Attack, 37.5, "烈焰 2 级攻击力 +7.5");

        StatusSystem.ApplyBurn(upgradeWorld, upgrader, 60, 20);
        CheckTrue(upgrader.FlameUpgradeLevel == 3, "达到 60 级 20 层 → 升到烈焰 3 级");
        CheckClose(upgrader.CollisionDamageReduce, 5, "烈焰 3 级碰撞伤害减免 +5");
        CheckClose(upgrader.BurnHealHp, 10, "烈焰 3 级烧伤回血 +10");
    }

    // ------------------------------------------------------------------
    // 17. P2-3：通用技能引擎（等待 / 碰撞 / 被攻击 / 目标筛选 / 碰撞技能）
    // ------------------------------------------------------------------

    private static void RunSkillEngineTests()
    {
        BattleRules rules = BattleRules.CreateDefault();

        // ① 等待 1 秒回复 5 点生命。
        SkillRule healSkill = MakeSkill("test_heal", "等待", "回复");
        healSkill.Triggers[0].Parameters["时间"] = 1.0;
        healSkill.Effects[0].Parameters["回复量"] = 5.0;
        rules.Skills["test_heal"] = healSkill;

        var world = new BattleWorld { Rules = rules };
        var healer = Square("block_1", 200, 300);
        healer.Hp = 500;
        healer.SkillIds.Add("test_heal");
        world.Balls.Add(healer);
        for (int i = 0; i < 61; i++)
        {
            world.Step(BattleWorld.FixedDt);
        }

        CheckClose(healer.Hp, 505, "等待 1 秒的通用技能回复 5 点生命");

        // ② 碰撞（非队友）造成 10 点普通攻击伤害。
        SkillRule hitSkill = MakeSkill("test_hit", "碰撞", "伤害");
        hitSkill.Triggers[0].Parameters["目标"] = "非队友";
        hitSkill.Effects[0].Parameters["伤害"] = 10.0;
        rules.Skills["test_hit"] = hitSkill;

        var world2 = new BattleWorld { Rules = rules };
        var attacker = Square("block_1", 100, 300);
        attacker.Team = "A";
        attacker.SkillIds.Add("test_hit");
        var victim = Square("block_1", 500, 300);
        victim.Team = "B";
        world2.Balls.Add(attacker);
        world2.Balls.Add(victim);

        SkillEngine.RunGenericTrigger(world2, attacker, "碰撞", victim);
        CheckClose(victim.Hp, 590, "碰撞通用技能造成 10 点伤害");

        victim.Team = "A";
        SkillEngine.RunGenericTrigger(world2, attacker, "碰撞", victim);
        CheckClose(victim.Hp, 590, "同队不触发“非队友”技能");

        // ③ 目标筛选“队友”：触发条件满足时，效果的目标默认是施术者自己（回复类）。
        SkillRule allySkill = MakeSkill("test_ally", "碰撞", "回复");
        allySkill.Triggers[0].Parameters["目标"] = "队友";
        allySkill.Effects[0].Parameters["回复量"] = 3.0;
        rules.Skills["test_ally"] = allySkill;
        attacker.SkillIds.Clear();
        attacker.SkillIds.Add("test_ally");
        victim.Hp = 500;
        attacker.Hp = 600;

        SkillEngine.RunGenericTrigger(world2, attacker, "碰撞", victim);
        CheckClose(attacker.Hp, 600, "“队友”筛选：非同队不触发");
        victim.Team = "A";
        attacker.Hp = 597;
        SkillEngine.RunGenericTrigger(world2, attacker, "碰撞", victim);
        CheckClose(attacker.Hp, 600, "“队友”筛选：同队时施术者回复 3 点");
        CheckClose(victim.Hp, 500, "“队友”筛选：回复效果默认目标是施术者自己");

        // ④ 目标筛选“已冰冻”：只有目标冻住才生效。
        SkillRule frozenOnly = MakeSkill("test_frozen", "碰撞", "伤害");
        frozenOnly.Triggers[0].Parameters["目标"] = "已冰冻";
        frozenOnly.Effects[0].Parameters["伤害"] = 7.0;
        rules.Skills["test_frozen"] = frozenOnly;
        attacker.SkillIds.Clear();
        attacker.SkillIds.Add("test_frozen");
        victim.Hp = 500;
        SkillEngine.RunGenericTrigger(world2, attacker, "碰撞", victim);
        CheckClose(victim.Hp, 500, "“已冰冻”筛选：目标没冻住不触发");
        StatusSystem.SetStatus(rules, victim, "frozen", 5.0);
        SkillEngine.RunGenericTrigger(world2, attacker, "碰撞", victim);
        CheckClose(victim.Hp, 493, "“已冰冻”筛选：目标冻住后造成 7 点伤害");

        // ⑤ 被攻击触发：掉血后自动回复 5 点。
        SkillRule hurtSkill = MakeSkill("test_hurt", "被攻击", "回复");
        hurtSkill.Effects[0].Parameters["回复量"] = 5.0;
        rules.Skills["test_hurt"] = hurtSkill;
        var hurtBall = Square("block_1", 700, 500);
        hurtBall.Hp = 500;
        hurtBall.SkillIds.Add("test_hurt");
        world2.Balls.Add(hurtBall);
        DamageSystem.ApplyDamageToBall(
            world2,
            hurtBall,
            10,
            new DamageContext
            {
                Type = DamageType.Normal,
                Kind = DamageKind.Attack,
                Source = DamageSource.Block,
                Attacker = attacker,
            });
        CheckClose(hurtBall.Hp, 495, "被攻击触发：掉 10 点后回复 5 点");

        // ⑥ 冰冻限制：技能 polarity 为 good（正面）时，冻住的方块不触发“碰撞”类通用技能。
        //（没写 polarity 的技能按 bad 处理，冻住时照常触发，对应 Python 的 frozen_blocks_skill。）
        rules.SkillPolarities["test_hit"] = "good";
        var frozenCaster = Square("block_1", 0, 300);
        frozenCaster.Team = "A";
        frozenCaster.SkillIds.Add("test_hit");
        victim.Team = "B";
        victim.Hp = 500;
        StatusSystem.SetStatus(rules, frozenCaster, "frozen", 5.0);
        SkillEngine.RunGenericTrigger(world2, frozenCaster, "碰撞", victim);
        CheckClose(victim.Hp, 500, "冻住的方块不触发碰撞通用技能");
        rules.SkillPolarities.Remove("test_hit");

        // ⑦ 施加状态效果：碰撞时给目标添加冰冻。
        SkillRule applyStatusSkill = MakeSkill("test_status", "碰撞", "施加状态");
        applyStatusSkill.Effects[0].Parameters["状态"] = "frozen";
        applyStatusSkill.Effects[0].Parameters["秒数"] = 3.0;
        rules.Skills["test_status"] = applyStatusSkill;
        var caster2 = Square("block_1", 0, 0);
        caster2.SkillIds.Add("test_status");
        var statusVictim = Square("block_1", 0, 0);
        SkillEngine.RunGenericTrigger(world2, caster2, "碰撞", statusVictim);
        CheckTrue(StatusSystem.HasStatus(statusVictim, "frozen"), "施加状态效果成功添加冰冻");
        CheckClose(
            StatusSystem.GetStatus(statusVictim, "frozen")!.TimeLeft,
            3,
            "施加状态的冰冻 3 秒");

        // ⑧ 种火效果：通过回调把坐标交给火焰区系统（P2-4 才真正建区）。
        SkillRule fireSkill = MakeSkill("test_fire", "碰撞", "种火");
        rules.Skills["test_fire"] = fireSkill;
        var fireWorld = new BattleWorld { Rules = rules };
        double? fireX = null;
        double? fireY = null;
        bool? fireFromWall = null;
        fireWorld.FireZoneSpawner = (ball, x, y, fromWall) =>
        {
            fireX = x;
            fireY = y;
            fireFromWall = fromWall;
        };
        var fireCaster = Square("block_1", 100, 300);
        fireCaster.SkillIds.Add("test_fire");
        var fireTarget = Square("block_1", 300, 300);
        SkillEngine.RunGenericTrigger(fireWorld, fireCaster, "碰撞", fireTarget);
        CheckTrue(fireX is not null && fireY is not null, "种火效果调用了火焰区回调");
        CheckClose(fireX ?? double.NaN, 225, "种火坐标 = 双方中心点中点 x");
        CheckClose(fireY ?? double.NaN, 325, "种火坐标 = 双方中心点中点 y");
        CheckTrue(fireFromWall == false, "碰撞种火不是撞墙种火");

        // ⑨ 等待间隔 <=0 不触发。
        SkillRule zeroWait = MakeSkill("test_zero", "等待", "回复");
        zeroWait.Triggers[0].Parameters["时间"] = 0.0;
        zeroWait.Effects[0].Parameters["回复量"] = 5.0;
        rules.Skills["test_zero"] = zeroWait;
        var zeroBall = Square("block_1", 200, 300);
        zeroBall.Hp = 500;
        zeroBall.SkillIds.Add("test_zero");
        world.Balls.Add(zeroBall);
        for (int i = 0; i < 61; i++)
        {
            world.Step(BattleWorld.FixedDt);
        }

        CheckClose(zeroBall.Hp, 500, "等待间隔 0 不触发");

        // ⑩ 碰撞技能 apply_freeze：第一次冰-减速、第二次转冰冻（直接调用技能入口）。
        var freezeWorld = new BattleWorld();
        var iceCaster = Square("block_1", 100, 300);
        iceCaster.SkillIds.Add("apply_freeze");
        iceCaster.Team = "A";
        var iceTarget = Square("block_1", 140, 300);
        iceTarget.Team = "B";
        iceTarget.Vx = 100;
        freezeWorld.Balls.Add(iceCaster);
        freezeWorld.Balls.Add(iceTarget);
        SkillEngine.ApplyCollisionSkill(freezeWorld, target: iceTarget, caster: iceCaster);
        CheckTrue(StatusSystem.HasStatus(iceTarget, "ice_slow"), "apply_freeze 第一次 → 冰-减速");
        CheckClose(iceTarget.Speed, 70, "apply_freeze 冰-减速后速度 70");
        SkillEngine.ApplyCollisionSkill(freezeWorld, target: iceTarget, caster: iceCaster);
        CheckTrue(StatusSystem.HasStatus(iceTarget, "frozen"), "apply_freeze 第二次 → 冰冻");

        // ⑪ 碰撞技能 apply_burn：给目标叠 2 级 2 层烧伤。
        var burnCaster = Square("block_1", 0, 0);
        burnCaster.SkillIds.Add("apply_burn");
        var burnTarget = Square("block_1", 0, 0);
        SkillEngine.ApplyCollisionSkill(freezeWorld, target: burnTarget, caster: burnCaster);
        StatusInstance burn = StatusSystem.GetStatus(burnTarget, "burn")!;
        CheckClose(burn.GetParam("level"), 2, "apply_burn 目标烧伤等级 2");
        CheckClose(burn.GetParam("stacks"), 2, "apply_burn 目标烧伤层数 2");

        // ⑫ 物理步里的碰撞接线：同队碰撞不扣血、双方互相叠烧伤；不同队碰撞触发碰撞技能。
        var sameTeamWorld = new BattleWorld();
        var memberA = Square("block_1", 100, 300);
        memberA.Team = "A";
        memberA.SkillIds.Add("apply_burn");
        var memberB = Square("block_1", 140, 300);
        memberB.Team = "A";
        memberB.SkillIds.Add("apply_burn");
        sameTeamWorld.Balls.Add(memberA);
        sameTeamWorld.Balls.Add(memberB);
        sameTeamWorld.Step(BattleWorld.FixedDt);
        CheckClose(memberA.Hp, 600, "同队碰撞不扣血（A 侧）");
        CheckClose(memberB.Hp, 600, "同队碰撞不扣血（B 侧）");
        StatusInstance burnA = StatusSystem.GetStatus(memberA, "burn")!;
        CheckClose(burnA.GetParam("level"), 3, "同队碰撞互叠烧伤：等级 1+2 = 3");
        CheckClose(burnA.GetParam("stacks"), 4, "同队碰撞互叠烧伤：层数 2+2 = 4");

        var enemyWorld = new BattleWorld();
        var enemyA = Square("block_1", 100, 300);
        enemyA.Team = "A";
        enemyA.SkillIds.Add("apply_freeze");
        var enemyB = Square("block_1", 140, 300);
        enemyB.Team = "B";
        enemyB.Vx = 100;
        enemyA.Vx = 100;
        enemyWorld.Balls.Add(enemyA);
        enemyWorld.Balls.Add(enemyB);
        enemyWorld.Step(BattleWorld.FixedDt);
        CheckTrue(StatusSystem.HasStatus(enemyB, "ice_slow"), "不同队碰撞触发 apply_freeze（冰-减速）");
        CheckClose(enemyB.Speed, 70, "碰撞触发冰冻后目标速度 70");

        var burnWorld2 = new BattleWorld();
        var enemyBurnA = Square("block_1", 100, 300);
        enemyBurnA.Team = "A";
        enemyBurnA.SkillIds.Add("apply_burn");
        var enemyBurnB = Square("block_1", 140, 300);
        enemyBurnB.Team = "B";
        enemyBurnA.Vx = 100;
        enemyBurnB.Vx = 100;
        burnWorld2.Balls.Add(enemyBurnA);
        burnWorld2.Balls.Add(enemyBurnB);
        burnWorld2.Step(BattleWorld.FixedDt);
        StatusInstance burnB = StatusSystem.GetStatus(enemyBurnB, "burn")!;
        CheckClose(burnB.GetParam("level"), 2, "不同队碰撞触发 apply_burn：目标等级 2");
        CheckClose(burnB.GetParam("stacks"), 2, "不同队碰撞触发 apply_burn：目标层数 2");
        CheckClose(
            StatusSystem.GetStatus(enemyBurnA, "burn")!.GetParam("level"),
            1,
            "火方块撞人时自己叠 1 级烧伤");
    }

    // ------------------------------------------------------------------
    // 18. P2-3：从 config.json 读出状态 / 技能 / 烈焰升级规则
    // ------------------------------------------------------------------

    private static void RunStatusConfigTests()
    {
        string? configPath = FindConfigPath();
        if (configPath is null)
        {
            _failures.Add("找不到 godot/assets/data/config.json，无法验证配置 → 状态/技能规则");
            return;
        }

        // 走真实启动链路：config.json → GameDataLoader（合并 技能配置.txt / 技能说明配置.txt）→ 战斗规则。
        string dataDir = Path.GetDirectoryName(configPath)!;
        GameDataResult gameData = GameDataLoader.LoadFromFiles(
            configPath,
            Path.Combine(dataDir, "技能配置.txt"),
            Path.Combine(dataDir, "技能说明配置.txt"));
        BattleRules rules = BattleRulesFactory.FromConfig(gameData.Data, gameData.ParameterAliases);
        BattleRules defaults = BattleRules.CreateDefault();

        CheckTrue(rules.StatusPolarities.Count == 4, "配置里读出 4 个状态");
        CheckTrue(rules.StatusPolarities["frozen"] == "bad", "冰冻是负面状态");
        CheckTrue(rules.StatusPolarities["charge_boost"] == "good", "充能加成是正面状态");
        CheckClose(rules.Frozen.ThawDamageBase, 20, "解冻基础伤害 20");
        CheckClose(rules.Frozen.ThawDamageHitRatio, 0.0045, "解冻每撞伤害比例 0.0045");
        CheckClose(rules.Frozen.ThawDamageUncapSeconds, 45, "解冻伤害 45 秒后不再封顶");
        CheckClose(rules.Burn.TickInterval, 1.2, "烧伤结算间隔 1.2 秒");
        CheckClose(rules.Burn.Coef, 2.5, "烧伤伤害系数 2.5");
        CheckClose(rules.IceSlow.SlowRatio, 0.3, "冰-减速 0.3");
        CheckTrue(rules.FlameUpgradeLevels.Count == 3, "配置里读出 3 级烈焰升级");
        CheckClose(rules.FlameUpgradeLevels[0].NeedsLevel, 15, "烈焰 1 级要求烧伤等级 15");
        CheckClose(rules.FlameUpgradeLevels[1].AttackBonus, 7.5, "烈焰 2 级攻击力 +7.5");
        CheckClose(rules.FlameUpgradeLevels[2].BurnHealHp, 10, "烈焰 3 级烧伤回血 10");
        CheckTrue(rules.Skills.Count == 16, "配置里读出 16 个技能（15 内置 + 1 自定义）");
        CheckTrue(rules.BuiltinSkillIds.Count == 15, "内置技能 15 个");
        CheckTrue(
            rules.Skills["apply_freeze"].Triggers.Count == 1 &&
            rules.Skills["apply_freeze"].Triggers[0].Type == "碰撞",
            "内置 apply_freeze 的触发条件是碰撞");

        // 参数别名（变量）表：技能配置.txt 里的 parameter 别名要真的转进运行时规则，
        // 否则技能里写 amount: current_speed 之类会悄悄回退默认值。
        CheckTrue(rules.ParameterAliases.Count > 0, "配置里读出参数别名表（运行时变量）");
        CheckTrue(
            rules.ParameterAliases.TryGetValue("current_speed", out ParameterAliasRule? speedAlias)
            && speedAlias is not null && speedAlias.Type == "number_source"
            && speedAlias.Params.GetValueOrDefault("value") as string == "current_speed",
            "别名 current_speed 是 number_source → current_speed");
        CheckTrue(
            rules.ParameterAliases.TryGetValue("basis_force", out ParameterAliasRule? basisAlias)
            && basisAlias is not null && basisAlias.Type == "number_source"
            && basisAlias.Params.GetValueOrDefault("value") as string == "basis_force",
            "别名 basis_force 是 number_source → basis_force");
        CheckTrue(
            rules.ParameterAliases.TryGetValue("toward_nearest_enemy", out ParameterAliasRule? towardAlias)
            && towardAlias is not null && towardAlias.Type == "angle_source"
            && towardAlias.Params.GetValueOrDefault("angle") as string == "toward",
            "别名 toward_nearest_enemy 是 angle_source → toward");
        CheckClose(
            rules.Frozen.ThawDamageBase,
            defaults.Frozen.ThawDamageBase,
            "默认规则与配置一致：解冻伤害");
        CheckClose(
            rules.Burn.TickInterval,
            defaults.Burn.TickInterval,
            "默认规则与配置一致：烧伤间隔");
        CheckTrue(
            defaults.FlameUpgradeLevels.Count == rules.FlameUpgradeLevels.Count,
            "默认规则与配置一致：烈焰升级级数");
    }

    // ------------------------------------------------------------------
    // 新增：tag（标签）数据校验
    // ------------------------------------------------------------------

    /// <summary>
    /// 校验 tag 数据链：config.json 的 TAG_DISPLAY_NAMES 覆盖全部使用中的 tag；
    /// 方块合并 tag（自身 + 技能 + 特殊效果）与特殊效果 tag 按规则汇总正确；
    /// 技能配置.txt 的自定义技能（rehealth）带来的 sustain / restriction 也能被识别。
    /// 对应 Python 版 block_tags() / collect_tag_errors() 的职责。
    /// </summary>
    private static void RunTagTests()
    {
        string? configPath = FindConfigPath();
        if (configPath is null)
        {
            _failures.Add("找不到 godot/assets/data/config.json，无法验证 tag 数据");
            return;
        }

        string dataDir = Path.GetDirectoryName(configPath)!;
        GameDataResult gameData = GameDataLoader.LoadFromFiles(
            configPath,
            Path.Combine(dataDir, "技能配置.txt"),
            Path.Combine(dataDir, "技能说明配置.txt"));
        BattleRules rules = BattleRulesFactory.FromConfig(gameData.Data);
        ConfigData data = gameData.Data;

        CheckTrue(data.TagDisplayNames.Count == 34, "TAG_DISPLAY_NAMES 有 34 个中文名");
        CheckTrue(data.TagDisplayName("fire") == "火焰", "fire 的中文名是「火焰」");
        CheckTrue(data.TagDisplayName("not_a_tag") == "not_a_tag", "没登记的 tag 原样返回代码名");

        // 所有使用中的 tag 都必须有中文名（含自定义技能 rehealth 的 sustain / restriction）。
        var usedTags = new HashSet<string>(StringComparer.Ordinal);
        foreach (BlockDef block in data.Blocks.Values)
        {
            foreach (string tag in TagSystem.SplitTagNames(block.Tag))
            {
                usedTags.Add(tag);
            }

            foreach (string skillId in block.SkillIds)
            {
                if (rules.Skills.TryGetValue(skillId, out SkillRule? skill))
                {
                    AddSkillTags(skill, usedTags);
                }
            }
        }

        foreach (KeyValuePair<string, JsonObject> effect in data.Effects)
        {
            if (rules.EffectTags.TryGetValue(effect.Key, out List<string>? effectTags))
            {
                foreach (string tag in effectTags)
                {
                    usedTags.Add(tag);
                }
            }
        }

        foreach (SkillRule skill in rules.Skills.Values)
        {
            AddSkillTags(skill, usedTags);
        }

        var missing = new List<string>();
        foreach (string tag in usedTags)
        {
            if (!data.TagDisplayNames.ContainsKey(tag))
            {
                missing.Add(tag);
            }
        }

        CheckTrue(missing.Count == 0, "所有使用中的 tag 都有中文名" + (missing.Count == 0 ? "" : "（缺：" + string.Join(",", missing) + "）"));
        CheckTrue(usedTags.Contains("sustain"), "自定义技能 rehealth 的 tag sustain 进入汇总");
        CheckTrue(usedTags.Contains("restriction"), "自定义技能 rehealth 的特殊效果 tag restriction 进入汇总");

        // 方块合并 tag：自身 + 全部技能 tag + 效果 tag + 特殊效果 tag + 特殊效果图鉴 tag。
        CheckTrue(rules.BlockTags.Count == data.Blocks.Count, "每个方块都生成合并 tag");
        CheckTagSet(rules.BlockTags["block_1"], "block_1 只有 basic", "basic");
        CheckTagSet(rules.BlockTags["block_electrode"], "block_electrode 合并 tag", "summoner", "electric", "summon");
        CheckTagSet(
            rules.BlockTags["ice_fire_song"],
            "ice_fire_song 合并 tag",
            "summoner", "summon", "life", "defense");
        CheckTagSet(
            rules.BlockTags["block_ice"],
            "block_ice 合并 tag",
            "controller", "control", "debuff", "freeze", "ice", "immunity", "defense");
        CheckTrue(
            rules.BlockTags["block_fire"].Contains("burner") &&
            rules.BlockTags["block_fire"].Contains("fire") &&
            rules.BlockTags["block_fire"].Contains("immunity") &&
            rules.BlockTags["block_fire"].Contains("resist") &&
            rules.BlockTags["block_fire"].Contains("upgrade") &&
            rules.BlockTags["block_fire"].Contains("zone"),
            "block_fire 合并出 burner/fire/immunity/resist/upgrade/zone");
        CheckTagSet(rules.EffectTags["flame_resist"], "flame_resist 特殊效果 tag", "fire", "resist", "defense");
        CheckTrue(
            rules.Skills["dodge_charge"].Tags.Contains("defensive") &&
            rules.Skills["dodge_charge"].Effects.Exists(e => e.Tags.Contains("dodge")),
            "dodge_charge 技能 tag defensive + 效果 tag dodge");
        CheckTrue(
            rules.Skills["rehealth"].Tags.Contains("sustain") &&
            rules.Skills["rehealth"].SpecialEffectTags.Contains("restriction"),
            "rehealth 技能 tag sustain + 特殊效果 tag restriction");
        CheckTrue(
            rules.Skills["apply_freeze"].Effects[0].Tags.Contains("ice") &&
            rules.Skills["apply_freeze"].Effects[0].Tags.Contains("control"),
            "apply_freeze 效果 tag ice/control");

        // TagSystem 自身：合法 tag 通过，非法 tag 报中文错。
        CheckTrue(TagSystem.IsValidTag("fire_burn2"), "合法 tag fire_burn2 通过");
        CheckTrue(!TagSystem.IsValidTag("Fire"), "大写 tag 不合法");
        CheckTrue(!TagSystem.IsValidTag(""), "空串 tag 不合法");
        CheckTrue(TagSystem.ValidateTags("fire,burn", "测试").Count == 0, "合法 tag 列表校验无错误");
        CheckTrue(TagSystem.ValidateTags("Fire", "测试").Count == 1, "非法 tag 列表校验报 1 条错误");
    }

    private static void AddSkillTags(SkillRule skill, HashSet<string> target)
    {
        foreach (string tag in skill.Tags)
        {
            target.Add(tag);
        }

        foreach (string tag in skill.SpecialEffectTags)
        {
            target.Add(tag);
        }

        foreach (EffectRule effect in skill.Effects)
        {
            foreach (string tag in effect.Tags)
            {
                target.Add(tag);
            }
        }

        foreach (TriggerRule trigger in skill.Triggers)
        {
            foreach (string tag in trigger.TriggerTags)
            {
                target.Add(tag);
            }
        }
    }

    private static void CheckTagSet(IReadOnlyList<string> actual, string label, params string[] expected)
    {
        var a = new HashSet<string>(actual, StringComparer.Ordinal);
        var e = new HashSet<string>(expected, StringComparer.Ordinal);
        CheckTrue(a.SetEquals(e), label + "（实际：" + string.Join(",", actual) + "）");
    }

    /// <summary>构造一条“触发条件 + 效果”的最小通用技能（测试用）。</summary>
    private static SkillRule MakeSkill(string id, string triggerType, string effectType)
    {
        var skill = new SkillRule { Id = id };
        skill.Triggers.Add(new TriggerRule { Type = triggerType });
        skill.Effects.Add(new EffectRule { Type = effectType });
        return skill;
    }

    /// <summary>测试工程在 godot/tools/P2Verify/bin/... 下运行：往上 5 层就是 godot 目录。</summary>
    private static string? FindConfigPath()
    {
        string path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "assets", "data", "config.json"));
        return File.Exists(path) ? path : null;
    }

    // ------------------------------------------------------------------
    // 19. 绳索系统（P2-4a）
    // ------------------------------------------------------------------

    private static BattleWorld RopeWorld(BattleRules rules, params BallState[] balls)
    {
        var world = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.5) };
        world.Balls.AddRange(balls);
        return world;
    }

    private static double CenterDistance(BallState a, BallState b)
    {
        double dx = b.CenterX - a.CenterX;
        double dy = b.CenterY - a.CenterY;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private static void RunRopeTests()
    {
        BattleRules rules = BattleRules.CreateDefault();

        // 创建：两端 100 像素时，默认长度 150、最大长度 225，不会被拉。
        BallState a = Square("a", 100, 400);
        BallState b = Square("b", 200, 400);
        BattleWorld world = RopeWorld(rules, a, b);
        RopeState rope = world.CreateRope("default_rope_0", a, b);
        CheckClose(rope.Length, 100, "绳子长度 = 两端中心距");
        CheckClose(rope.DefaultLength, 150, "绳子默认长度 150");
        CheckClose(rope.MaxLength, 225, "绳子最大长度 = 150×(1+0.5)");
        CheckClose(a.ConnectionDistances[b], 1, "直接连接距离 = 1");

        // 创建时距离已超过最大长度：默认长度被放大到刚好装得下。
        BallState c = Square("c", 0, 0);
        BallState d = Square("d", 300, 0);
        BattleWorld farWorld = RopeWorld(rules, c, d);
        RopeState farRope = farWorld.CreateRope("default_rope_0", c, d);
        CheckClose(farRope.DefaultLength, 200, "超远绳子默认长度放大到 300/1.5");
        CheckClose(farRope.MaxLength, 300, "超远绳子最大长度改成当前距离");

        // 拉力：从 100 拉到 200（未超最大），两端对称靠近。
        a.X = 100;
        b.X = 300;
        RopeSystem.ApplyRopePhysics(world, 1.0 / 60.0);
        CheckTrue(CenterDistance(a, b) < 200, "超过默认长度后绳子把两端拉近");
        CheckClose(a.CenterX + b.CenterX, 450, "等质量时两端对称靠近（中心不变）");

        // 超过最大长度：不会断的绳子把两端硬拉回最大长度。
        a.X = 100;
        b.X = 400;
        RopeSystem.ApplyRopePhysics(world, 1.0 / 60.0);
        CheckClose(CenterDistance(a, b), 225, "超最大长度时硬拉回 225");

        // 会断的绳子：超过最大长度直接断开。
        BallState e = Square("e", 0, 0);
        BallState f = Square("f", 100, 0);
        BattleWorld breakWorld = RopeWorld(rules, e, f);
        breakWorld.CreateRope("default_rope_1", e, f);
        f.X = 300;
        RopeSystem.ApplyRopePhysics(breakWorld, 1.0 / 60.0);
        CheckTrue(breakWorld.Ropes.Count == 0, "会断的绳子超过最大长度就断开");
        CheckTrue(e.ConnectionDistances.Count == 0, "断绳后连接距离清空");

        // 冻结：冻住的一端不参与拉伸，只由另一端承担全部位移。
        BallState g = Square("g", 100, 400);
        BallState h = Square("h", 300, 400);
        BattleWorld frozenWorld = RopeWorld(rules, g, h);
        frozenWorld.CreateRope("default_rope_0", g, h);
        g.Frozen = true;
        double gx = g.X;
        double hx = h.X;
        RopeSystem.ApplyRopePhysics(frozenWorld, 1.0 / 60.0);
        CheckClose(g.X, gx, "冻住的一端不动");
        CheckTrue(h.X < hx, "另一端独自被拉近");

        // 两端都冻住：不拉、不换向，只更新长度。
        h.Frozen = true;
        double gx2 = g.X;
        double hx2 = h.X;
        RopeSystem.ApplyRopePhysics(frozenWorld, 1.0 / 60.0);
        CheckClose(g.X, gx2, "两端都冻住时一端不动");
        CheckClose(h.X, hx2, "两端都冻住时另一端也不动");

        // 连接距离：A-B-C 链，A 到 C 距离 2；只有导线才写 wire_distances。
        BallState p = Square("p", 100, 400);
        BallState q = Square("q", 200, 400);
        BallState r = Square("r", 300, 400);
        BattleWorld chain = RopeWorld(rules, p, q, r);
        chain.CreateRope("default_rope_0", p, q);
        chain.CreateRope("default_rope_0", q, r);
        CheckClose(p.ConnectionDistances[r], 2, "间接连接距离 2");
        CheckTrue(p.WireDistances.Count == 0, "普通绳子不计入导线距离");
        chain.CreateRope("wire", p, r);
        CheckClose(p.WireDistances[r], 1, "导线距离 1");

        // 有效质量：B 两侧各一条绳时，B 在 B-C 绳子里的质量 = (B + A)/2。
        BallState massA = Square("massA", 100, 400, mass: 100);
        BallState massB = Square("massB", 200, 400, mass: 200);
        BallState massC = Square("massC", 300, 400, mass: 100);
        BattleWorld massWorld = RopeWorld(rules, massA, massB, massC);
        massWorld.CreateRope("default_rope_0", massA, massB);
        massWorld.CreateRope("default_rope_0", massB, massC);
        CheckClose(RopeSystem.EffectiveMass(massWorld, massB, massC), 150, "B 在 B-C 绳子里的有效质量 = (200+100)/2");
        CheckClose(RopeSystem.EffectiveMass(massWorld, massB, massA), 150, "B 在 B-A 绳子里的有效质量 = (200+100)/2");

        // 移除绳子后连接距离清空。
        RopeSystem.RemoveRope(massWorld, massWorld.Ropes[0]);
        CheckTrue(massA.ConnectionDistances.Count == 0, "移除绳子后连接距离清空");

        // 僵持换向：两端静止、绳子正好拉直，累计 1.2 秒后双方获得随机方向的速度。
        BallState s1 = Square("s1", 100, 400);
        BallState s2 = Square("s2", 250, 400);
        BattleWorld stuckWorld = RopeWorld(rules, s1, s2);
        stuckWorld.CreateRope("default_rope_0", s1, s2);
        for (int i = 0; i < 73; i++)
        {
            RopeSystem.ApplyRopePhysics(stuckWorld, 1.0 / 60.0);
        }

        CheckTrue(s1.Speed > 0.001, "僵持 1.2 秒后一端被推起来");
        CheckClose(s1.Speed, 100, "僵持换向速度 = 巡航速度 × 0.5", 1e-6);

        // 导线阵营同步：连上没阵营的一端时，整条导线链同步成有阵营那端的阵营。
        BallState t1 = Square("t1", 100, 400);
        BallState t2 = Square("t2", 200, 400);
        t1.Team = "A";
        BattleWorld teamWorld = RopeWorld(rules, t1, t2);
        teamWorld.CreateRope("wire", t1, t2);
        CheckTrue(t2.Team == "A", "导线连上后没阵营的一端同步成 A");
        RopeSystem.SetTeam(teamWorld, t2, "B");
        CheckTrue(t1.Team == "B", "改阵营后整条导线链同步成 B");
    }

    // ------------------------------------------------------------------
    // 20. P2-4b：电极生成 / 隐藏阵营 / 自动导线 / 长大分裂
    // ------------------------------------------------------------------

    private static void RunPoleTests()
    {
        BattleRules rules = BattleRules.CreateDefault();
        var world = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.0) };
        var electrode = Square("block_electrode", 300, 300);
        electrode.Name = "电极A";
        world.Balls.Add(electrode);

        (BallState positive, BallState negative) = PoleSystem.SpawnElectrodePair(
            world,
            electrode,
            (id, x, y) => Square(id, x, y));

        CheckTrue(world.Balls.Contains(positive) && world.Balls.Contains(negative), "电极生成一对正负极");
        CheckClose(CenterDistance(positive, negative), 200, "一对电极中心距 = 2 × 电极半径 100");
        CheckTrue(positive.Name == "电极A正极" && negative.Name == "电极A负极", "极方块名字 = 电极名 + 正极/负极");
        CheckTrue(positive.Team is not null && positive.Team == negative.Team, "一对电极进同一个隐藏阵营");
        CheckTrue(positive.Team!.StartsWith("电极A#", StringComparison.Ordinal), "隐藏阵营 id 以电极名开头");
        CheckClose(positive.Charge, 2, "正极电荷 +2");
        CheckClose(negative.Charge, -1, "负极电荷 -1");
        CheckTrue(ReferenceEquals(positive.ElectrodePartner, negative), "正极记住负极伙伴");
        CheckTrue(ReferenceEquals(negative.ElectrodePartner, positive), "负极记住正极伙伴");
        CheckTrue(PoleSystem.HasWire(world, positive, negative), "一对电极之间自动连导线");
        CheckClose(positive.WireDistances[negative], 1, "一对电极导线距离 1");
        CheckClose(PoleSystem.WireGroupCharge(world, positive), 1, "电集团总电荷 = +2 + -1 = 1");
        CheckTrue(PoleSystem.DirectNegativeCount(world, positive) == 1, "正极直连负极数量 1");
        CheckTrue(!PoleSystem.CanAutoConnectPoles(world, positive, negative), "已经直接相连的极不再重复连");

        // 一对电极一起进 / 出编队。
        PoleSystem.ApplyTeamToElectrodePair(world, positive, "A");
        CheckTrue(positive.Team == "A" && negative.Team == "A", "一对电极一起进 A 队");
        PoleSystem.ApplyTeamToElectrodePair(world, positive, null);
        CheckTrue(positive.Team == positive.ElectrodeFaction, "出队后回到隐藏阵营");

        // 没连过线的正负极可以自动连；正-正不能直接连。
        var freeWorld = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.0) };
        BallState freePositive = Square("block_positive", 100, 300);
        freePositive.Charge = 2;
        BallState freeNegative = Square("block_negative", 300, 300);
        freeNegative.Charge = -1;
        freeWorld.Balls.Add(freePositive);
        freeWorld.Balls.Add(freeNegative);
        CheckTrue(PoleSystem.CanAutoConnectPoles(freeWorld, freePositive, freeNegative), "未连接的正负极可以自动连");

        BallState otherPositive = Square("block_positive", 500, 300);
        otherPositive.Charge = 2;
        freeWorld.Balls.Add(otherPositive);
        CheckTrue(!PoleSystem.CanAutoConnectPoles(freeWorld, freePositive, otherPositive), "正-正不能直接连");

        // 同一电集团内抄近路：导线距离 2 不连、距离 3 才连。
        var shortcutWorld = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.0) };
        BallState sp = Square("block_positive", 100, 300);
        sp.Charge = 2;
        BallState sn = Square("block_negative", 300, 300);
        sn.Charge = -1;
        BallState sp2 = Square("block_positive", 500, 300);
        sp2.Charge = 2;
        shortcutWorld.Balls.Add(sp);
        shortcutWorld.Balls.Add(sn);
        shortcutWorld.Balls.Add(sp2);
        shortcutWorld.CreateRope("wire", sp, sn);
        shortcutWorld.CreateRope("wire", sn, sp2);
        CheckTrue(!PoleSystem.CanAutoConnectPoles(shortcutWorld, sp, sp2), "同集团距离 2 不抄近路");

        BallState sn2 = Square("block_negative", 700, 300);
        sn2.Charge = -1;
        shortcutWorld.Balls.Add(sn2);
        shortcutWorld.CreateRope("wire", sp2, sn2);
        CheckClose(sp.WireDistances[sn2], 3, "sp 到 sn2 导线距离 3");
        CheckTrue(PoleSystem.CanAutoConnectPoles(shortcutWorld, sp, sn2), "同集团距离 3 允许抄近路");

        // 自动连线必须同阵营：相邻但阵营不同的电极不能连，同阵营仍能连。
        var teamWireWorld = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.0) };
        BallState teamPosA = Square("block_positive", 100, 300);
        teamPosA.Charge = 2;
        teamPosA.Team = "A";
        BallState teamNegA = Square("block_negative", 300, 300);
        teamNegA.Charge = -1;
        teamNegA.Team = "A";
        BallState teamPosB = Square("block_positive", 300, 450);
        teamPosB.Charge = 2;
        teamPosB.Team = "B";
        BallState teamNegB = Square("block_negative", 100, 450);
        teamNegB.Charge = -1;
        teamNegB.Team = "B";
        teamWireWorld.Balls.AddRange(new[] { teamPosA, teamNegA, teamPosB, teamNegB });
        PoleSystem.AutoConnectElectrodeWires(teamWireWorld);
        CheckTrue(PoleSystem.HasWire(teamWireWorld, teamPosA, teamNegA), "自动连线：同阵营正负极会连");
        CheckTrue(!PoleSystem.HasWire(teamWireWorld, teamPosA, teamNegB), "自动连线：不同阵营的电极不会连");
        CheckTrue(!PoleSystem.CanAutoConnectPoles(teamWireWorld, teamPosA, teamNegB), "自动连线规则：不同阵营直接拒绝");
        PoleSystem.ApplyTeamToElectrodePair(teamWireWorld, teamPosA, "C");
        CheckTrue(teamPosA.Team == "C" && teamNegA.Team == "C", "改电极阵营时整条导线链一起换阵营");

        // 阵营数量增幅：正极 6 个 → 生命上限 +75；负极 3 个 → +60；只触发一次。
        var milestoneWorld = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.0) };
        for (int i = 0; i < 6; i++)
        {
            BallState p = Square("block_positive", 100 + i * 60, 100);
            p.Team = "T";
            milestoneWorld.Balls.Add(p);
        }

        for (int i = 0; i < 3; i++)
        {
            BallState n = Square("block_negative", 100 + i * 60, 400);
            n.Team = "T";
            milestoneWorld.Balls.Add(n);
        }

        PoleSystem.TryMilestones(milestoneWorld);
        CheckClose(milestoneWorld.Balls[0].MaxHp, 675, "正极阵营 6 个 → 生命上限 +75");
        CheckClose(milestoneWorld.Balls[6].MaxHp, 660, "负极阵营 3 个 → 生命上限 +60");
        PoleSystem.TryMilestones(milestoneWorld);
        CheckClose(milestoneWorld.Balls[0].MaxHp, 675, "增幅只触发一次");

        // 长大分裂：每轮尺寸 +2，长满 5 次恢复初始尺寸并分裂出负极克隆体。
        var growWorld = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.0) };
        growWorld.BlockFactory = (id, x, y) => Square(id, x, y);
        BallState mother = Square("block_positive", 300, 300);
        mother.Team = "T";
        mother.Charge = 2;
        mother.SkillIds.Add("grow_positive");
        growWorld.Balls.Add(mother);
        PoleSystem.TryPositiveGrowth(growWorld, mother);
        CheckClose(mother.Size, 52, "长大一次尺寸 +2");
        for (int i = 0; i < 4; i++)
        {
            PoleSystem.TryPositiveGrowth(growWorld, mother);
        }

        CheckClose(mother.Size, 50, "长满 5 次恢复初始尺寸");
        CheckTrue(mother.GrowCount == 0, "长满后生长次数归零");
        CheckTrue(growWorld.Balls.Count == 2, "长满后分裂出 1 个克隆体");
        BallState clone = growWorld.Balls[1];
        CheckTrue(clone.Id == "block_negative", "电集团电荷为正时倾向分裂负极");
        CheckTrue(clone.Team == "T", "克隆体继承阵营");
        CheckTrue(clone.SpeedBonusLeft == 300, "克隆体出生带 300 冲刺速度");
    }

    // ------------------------------------------------------------------
    // 21. P2-4b：充能球（产出 / 飞行 / 到达 / 充满 / 黄球概率）
    // ------------------------------------------------------------------

    private static void RunChargeBallTests()
    {
        BattleRules rules = BattleRules.CreateDefault();
        var world = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.5) };
        BallState positive = Square("block_positive", 100, 300);
        positive.Team = "A";
        positive.SkillIds.Add("produce_charge");
        BallState negative = Square("block_negative", 300, 300);
        negative.Team = "A";
        world.Balls.Add(positive);
        world.Balls.Add(negative);
        world.CreateRope("wire", positive, negative);

        ChargeSystem.ProduceRound(world, positive, null);
        CheckTrue(world.ChargeBalls.Count == 1, "直连负极发一颗蓝球");
        CheckTrue(world.ChargeBalls[0].Path.Count == 2, "直达蓝球路径只有起点和终点");

        for (int i = 0; i < 60; i++)
        {
            ChargeSystem.Update(world, BattleWorld.FixedDt);
        }

        CheckTrue(world.ChargeBalls.Count == 0, "充能球飞到终点后消失");
        CheckClose(negative.ChargeCount, 1, "负极收到一颗球 → 充能 1 层");
        CheckTrue(StatusSystem.HasStatus(negative, "charge_boost"), "负极收到球获得充能加成状态");
        CheckTrue(negative.ChargeBoosted, "充能加成同步到旧布尔字段");

        // 充能加成期间再收一颗球 → 发射电球。
        world.ChargeBalls.Clear();
        ChargeBallState second = ChargeSystem.LaunchChargeBall(
            world, positive, negative, new List<BallState> { positive, negative });
        ChargeSystem.Arrive(world, second);
        CheckTrue(world.ElectricBalls.Count == 1, "充能加成期间再收到球 → 发射电球");

        // 负极充满：层数归零并回 30 点生命。
        negative.ChargeCount = rules.Pole.NegativeChargeMax - 1;
        negative.Hp = 500;
        ChargeSystem.ChargeBallHitOnce(world, negative);
        CheckClose(negative.ChargeCount, 0, "充满后层数归零");
        CheckClose(negative.Hp, 530, "负极充满回血 30");

        // 正极收黄球概率：失败 +0.025，成功 -0.05 且闲置清零。
        var failWorld = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.9) };
        BallState failPositive = Square("block_positive", 100, 300);
        failPositive.YellowChargeChance = 0.5;
        failWorld.Balls.Add(failPositive);
        CheckTrue(!ChargeSystem.TryPositiveYellowCharge(failWorld, failPositive), "0.9 ≥ 0.5 时收黄球失败");
        CheckClose(failPositive.YellowChargeChance, 0.525, "失败后概率 +0.025");

        var okWorld = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.1) };
        BallState okPositive = Square("block_positive", 100, 300);
        okPositive.YellowChargeChance = 0.5;
        okPositive.YellowChargeIdle = 9.0;
        okWorld.Balls.Add(okPositive);
        CheckTrue(ChargeSystem.TryPositiveYellowCharge(okWorld, okPositive), "0.1 < 0.5 时收黄球成功");
        CheckClose(okPositive.YellowChargeChance, 0.45, "成功后概率 -0.05");
        CheckClose(okPositive.YellowChargeIdle, 0, "成功后闲置时间清零");

        // 额外蓝球：25% 概率隔着多段导线也发一颗（路径含中间节点）。
        var extraWorld = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.1, 0.0) };
        BallState extraPositive = Square("block_positive", 100, 300);
        extraPositive.Team = "A";
        extraPositive.SkillIds.Add("produce_charge");
        BallState extraNegative1 = Square("block_negative", 300, 300);
        extraNegative1.Team = "A";
        BallState extraNegative2 = Square("block_negative", 500, 300);
        extraNegative2.Team = "A";
        extraWorld.Balls.Add(extraPositive);
        extraWorld.Balls.Add(extraNegative1);
        extraWorld.Balls.Add(extraNegative2);
        extraWorld.CreateRope("wire", extraPositive, extraNegative1);
        extraWorld.CreateRope("wire", extraNegative1, extraNegative2);
        ChargeSystem.ProduceRound(extraWorld, extraPositive, null);
        CheckTrue(extraWorld.ChargeBalls.Count == 2, "额外蓝球按 25% 概率多发射一颗");
        CheckTrue(
            extraWorld.ChargeBalls.Exists(ball => ball.Path.Count == 3),
            "额外蓝球沿多段导线飞行（路径含中间节点）");
    }

    // ------------------------------------------------------------------
    // 22. P2-4c：电球与地面火焰区
    // ------------------------------------------------------------------

    private static void RunElectricBallTests()
    {
        BattleRules rules = BattleRules.CreateDefault();
        var world = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.3) };
        BallState negative = Square("block_negative", 100, 300);
        negative.Team = "A";
        world.Balls.Add(negative);
        negative.ElectricHeat.Add(0.5);
        CheckTrue(ElectricBallSystem.Fire(world, negative) is null, "热量 1 条时 40% 概率失败（0.3 抽中）");
        CheckTrue(negative.ElectricHeat.Count == 1, "发射失败不加热量");

        var okWorld = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.9) };
        BallState shooter = Square("block_negative", 100, 300);
        shooter.Team = "A";
        BallState enemy = Square("block_1", 400, 300);
        enemy.Team = "B";
        okWorld.Balls.Add(shooter);
        okWorld.Balls.Add(enemy);
        ElectricBallState? ball = ElectricBallSystem.Fire(okWorld, shooter);
        CheckTrue(ball is not null, "0.9 未抽中失败时可以发射电球");
        CheckTrue(okWorld.ElectricBalls.Count == 1, "电球加入战场电球列表");
        CheckTrue(shooter.ElectricHeat.Count == 1, "发射成功加 0.5 秒热量");

        int steps = 0;
        while (enemy.Hp >= 600 && steps < 300)
        {
            ElectricBallSystem.Update(okWorld, BattleWorld.FixedDt);
            steps++;
        }

        CheckClose(enemy.Hp, 575, "电球命中敌方方块造成 25 点雷电伤害");
        CheckTrue(okWorld.ElectricBalls.Count == 0, "电球命中后消失");
        CheckTrue(ElectricBallSystem.IsEnemy(enemy, "A"), "不同阵营算敌人");
        CheckTrue(!ElectricBallSystem.IsEnemy(negative, "A"), "同阵营不算敌人");
        CheckTrue(ElectricBallSystem.IsEnemy(enemy, null), "无阵营视为敌人");

        // 电球飞出活动范围立刻消失。
        var wallWorld = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.5) };
        BallState wallShooter = Square("block_negative", 700, 300);
        wallShooter.Team = "A";
        wallWorld.Balls.Add(wallShooter);
        ElectricBallSystem.Fire(wallWorld, wallShooter);
        for (int i = 0; i < 400; i++)
        {
            ElectricBallSystem.Update(wallWorld, BattleWorld.FixedDt);
        }

        CheckTrue(wallWorld.ElectricBalls.Count == 0, "电球碰到墙壁后消失");
    }

    private static void RunFireZoneTests()
    {
        BattleRules rules = BattleRules.CreateDefault();
        var world = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.5) };
        BallState caster = Square("block_1", 300, 300);
        caster.Team = "A";
        caster.SkillIds.Add("plant_fire");
        world.Balls.Add(caster);

        FireZoneState? zone = FireZoneSystem.Spawn(world, caster, 300, 300, fromWall: false);
        CheckTrue(zone is not null && world.FireZones.Count == 1, "种火生成一片火焰区");
        CheckClose(zone!.Radius, 20, "火焰区半径 = 方块宽 50 × 0.8 / 2");
        CheckClose(zone.TimeLeft, 4.8, "火焰区持续 4.8 秒");

        FireZoneSystem.Spawn(world, caster, 300, 300, fromWall: true);
        CheckTrue(world.FireZones.Count == 1, "同阵营圆心距 ≤2 的火焰区合并刷新，不新增");
        CheckClose(world.FireZones[0].TimeLeft, 7.2, "合并后持续时间取较大值 4.8×1.5");

        FireZoneSystem.Spawn(world, caster, 600, 300, fromWall: true);
        CheckTrue(world.FireZones.Count == 2, "远处再生成一片新火焰区");
        CheckClose(world.FireZones[1].Radius, 50, "撞墙火焰区半径 ×2.5");

        BallState victim = Square("block_1", 295, 275);
        victim.Team = "B";
        BallState ally = Square("block_1", 255, 275);
        ally.Team = "A";
        world.Balls.Add(victim);
        world.Balls.Add(ally);
        FireZoneSystem.Update(world, BattleWorld.FixedDt);
        CheckTrue(StatusSystem.HasStatus(victim, "burn"), "敌方方块走进火焰区叠烧伤");
        CheckTrue(!StatusSystem.HasStatus(ally, "burn"), "同阵营方块走进火焰区不叠烧伤");
        FireZoneSystem.Update(world, BattleWorld.FixedDt);
        StatusInstance burn = StatusSystem.GetStatus(victim, "burn")!;
        CheckClose(burn.GetParam("level"), 1, "一直站在火焰区里不重复叠烧伤");

        world.FireZones[0].TimeLeft = 0.01;
        FireZoneSystem.Update(world, BattleWorld.FixedDt * 2);
        CheckTrue(world.FireZones.Count == 1, "火焰区到时间后熄灭");
    }

    // ------------------------------------------------------------------
    // 23. P2-5：开始战斗与胜负判定
    // ------------------------------------------------------------------

    private static void RunVictoryTests()
    {
        BattleRules rules = BattleRules.CreateDefault();

        var teamWorld = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.5) };
        BallState alive = Square("block_1", 100, 300);
        alive.Team = "A";
        BallState doomed = Square("block_1", 300, 300);
        doomed.Team = "B";
        doomed.Hp = 0;
        teamWorld.Balls.Add(alive);
        teamWorld.Balls.Add(doomed);
        teamWorld.Step(BattleWorld.FixedDt);
        CheckTrue(teamWorld.Victory is not null && teamWorld.Victory!.Team == "A", "只剩一支队 → 该队获胜");
        CheckTrue(teamWorld.Victory!.DisplayName == "A", "普通队的显示名就是阵营 id");

        var loneWorld = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.5) };
        BallState survivor = Square("block_1", 100, 300);
        survivor.Name = "散块";
        BallState fallen = Square("block_1", 300, 300);
        fallen.Hp = 0;
        loneWorld.Balls.Add(survivor);
        loneWorld.Balls.Add(fallen);
        loneWorld.Step(BattleWorld.FixedDt);
        CheckTrue(loneWorld.Victory is not null && ReferenceEquals(loneWorld.Victory!.Ball, survivor), "只剩一个散方块 → 该方块获胜");
        CheckTrue(loneWorld.Victory!.DisplayName == "散块", "散方块获胜显示自己的名字");

        var drawWorld = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.5) };
        BallState drawA = Square("block_1", 100, 300);
        drawA.Hp = 0;
        BallState drawB = Square("block_1", 300, 300);
        drawB.Hp = 0;
        drawWorld.Balls.Add(drawA);
        drawWorld.Balls.Add(drawB);
        drawWorld.Step(BattleWorld.FixedDt);
        CheckTrue(drawWorld.Victory is not null && drawWorld.Victory!.IsDraw, "一个不剩 → 平局");

        // 隐藏电极阵营获胜：显示电极原名，不带“电极阵营”后缀。
        var factionWorld = new BattleWorld
        {
            Rules = rules,
            Random = new FixedRandomSource(0.5),
            FactionDisplayNames = { ["电极A#1"] = "电极A" },
        };
        BallState pole = Square("block_positive", 100, 300);
        pole.Team = "电极A#1";
        pole.ElectrodeParentName = "电极A";
        BallState enemy = Square("block_1", 300, 300);
        enemy.Team = "B";
        enemy.Hp = 0;
        factionWorld.Balls.Add(pole);
        factionWorld.Balls.Add(enemy);
        factionWorld.Step(BattleWorld.FixedDt);
        CheckTrue(factionWorld.Victory is not null && factionWorld.Victory!.DisplayName == "电极A", "隐藏电极阵营显示电极原名");

        // StartBattle：标记开始，并给每块一个随机方向的巡航速度。
        var startWorld = new BattleWorld { Rules = rules, Random = new FixedRandomSource(0.0) };
        BallState runner = Square("block_1", 200, 300);
        startWorld.Balls.Add(runner);
        startWorld.StartBattle();
        CheckTrue(startWorld.Started, "StartBattle 把战斗标记为已开始");
        CheckClose(runner.Speed, 200, "开始战斗后速度 = 巡航速度");
    }

    // ------------------------------------------------------------------
    // 24. P2-4b/c：从真实 config.json → BattleRules 的电极规则
    // ------------------------------------------------------------------

    private static void RunPoleConfigTests()
    {
        string? configPath = FindConfigPath();
        if (configPath is null)
        {
            _failures.Add("找不到 godot/assets/data/config.json，无法验证配置 → 电极规则");
            return;
        }

        string dataDir = Path.GetDirectoryName(configPath)!;
        GameDataResult gameData = GameDataLoader.LoadFromFiles(
            configPath,
            Path.Combine(dataDir, "技能配置.txt"),
            Path.Combine(dataDir, "技能说明配置.txt"));
        BattleRules rules = BattleRulesFactory.FromConfig(gameData.Data);
        BattleRules defaults = BattleRules.CreateDefault();

        CheckClose(rules.Pole.ElectrodeRadius, 100, "电极半径 = 100");
        CheckClose(rules.Pole.ChargeBallInterval, 2.4, "充能球间隔 = 2.4 秒");
        CheckClose(rules.Pole.ChargeBallSpeed, 300, "充能球速度 = 300");
        CheckClose(rules.Pole.ElectricBallDamage, 25, "电球伤害 = 25");
        CheckTrue(rules.Pole.PositiveGroupLimit == 6, "正极集团上限 6");
        CheckTrue(rules.Pole.NegativeGroupLimit == 3, "负极集团上限 3");
        CheckTrue(rules.Pole.PositiveMaxDirectNegatives == 2, "正极最多直连 2 个负极");
        CheckClose(rules.Pole.PositiveFullHeal, 20, "正极充满回血 20");
        CheckClose(rules.Pole.NegativeFullHeal, 30, "负极充满回血 30");
        CheckClose(rules.Pole.FactionPositiveThreshold, 6, "正极阵营增幅阈值 6");
        CheckClose(rules.Pole.FactionPositiveHpBonus, 75, "正极阵营增幅 +75");
        CheckClose(rules.Pole.FactionNegativeThreshold, 3, "负极阵营增幅阈值 3");
        CheckClose(rules.Pole.FactionNegativeHpBonus, 60, "负极阵营增幅 +60");
        CheckClose(rules.Pole.GrowthChance, 0.5, "长大概率 0.5");
        CheckTrue(rules.Pole.GrowthTimes == 5, "长满 5 次分裂");
        CheckClose(rules.Pole.NegativeBoostSeconds, 1.2, "充能加成持续 1.2 秒");

        CheckClose(rules.Pole.ElectrodeRadius, defaults.Pole.ElectrodeRadius, "默认规则与配置一致：电极半径");
        CheckClose(rules.Pole.ChargeBallInterval, defaults.Pole.ChargeBallInterval, "默认规则与配置一致：充能球间隔");
        CheckClose(rules.Pole.ElectricBallDamage, defaults.Pole.ElectricBallDamage, "默认规则与配置一致：电球伤害");
    }

    // ------------------------------------------------------------------
    // 27. 黄金轨迹：固定阵容 + 固定随机，900 步后的状态摘要必须不变
    //     （抽接触层/运动判断前后都跑这条；任何结算顺序或数值变化都会让它失败）
    //     2026-11-28 力机制重构：速度更新从旧弹性公式改为「先算 Δv 再加」的真改链，
    //     整数输入逐位相同（见 RunForceTests 的严格相等断言），但黄金轨迹里存在
    //     偏转/衰减产生的非整数速度，两种写法最多差 1 ulp，摘要由 4B0BF268AB7CD0D1
    //     变为 1AC918BD166DB1DF；用户已拍板接受数学误差（逻辑等效、整数逐位一致）。
    // ------------------------------------------------------------------

    private static void RunGoldenTraceTests()
    {
        string? configPath = FindConfigPath();
        if (configPath is null)
        {
            _failures.Add("找不到 godot/assets/data/config.json，无法验证黄金轨迹");
            return;
        }

        string dataDir = Path.GetDirectoryName(configPath)!;
        GameDataResult gameData = GameDataLoader.LoadFromFiles(
            configPath,
            Path.Combine(dataDir, "技能配置.txt"),
            Path.Combine(dataDir, "技能说明配置.txt"));
        BattleRules rules = BattleRulesFactory.FromConfig(gameData.Data);

        BattleWorld world = BuildGoldenWorld(rules);
        string digest = GoldenDigest(world, 900);
        CheckTrue(
            digest == "1AC918BD166DB1DF",
            $"黄金轨迹摘要不变（实际 {digest}；接触/运动层重构后必须与原值一致）");
    }

    /// <summary>
    /// 力（force）：碰撞 / 撞墙时双方受到的力 = 冲量 ÷ ForceScale（200）。
    /// 标定锚点：普通方块（质量 100、速度 200）撞上静止的普通方块，双方受力大小 = 100。
    /// 同时验证“真改计算链”与旧弹性公式数学恒等：整数输入且整除时速度逐位相同。
    /// </summary>
    private static void RunForceTests()
    {
        // ① 基准：普通方块撞静止的普通方块 → 双方受力 ±100，速度严格交换。
        BattleWorld baseWorld = new BattleWorld();
        BallState baseA = Square("block_1", 100, 300);
        baseA.Vx = 200;
        BallState baseB = Square("block_1", 148, 300);
        baseB.Vx = 0;
        baseWorld.Balls.Add(baseA);
        baseWorld.Balls.Add(baseB);
        baseWorld.Step(BattleWorld.FixedDt);
        CheckClose(baseA.LastForceX, -100, "基准：撞方受力 -100（与自身速度变化同向）");
        CheckClose(baseB.LastForceX, 100, "基准：被撞方受力 +100");
        CheckClose(baseA.LastForceMagnitude, 100, "基准：撞方受力大小 = 100（标定锚点）");
        CheckClose(baseB.LastForceMagnitude, 100, "基准：被撞方受力大小 = 100");
        CheckTrue(baseA.Vx == 0.0 && baseB.Vx == 200.0, "基准：等质量速度交换，碰撞结果与旧公式逐位相同");

        // ② 重撞轻：900 撞静止 100 → 双方受力 ±180，速度严格 160 / 360。
        BattleWorld massWorld = new BattleWorld();
        BallState heavy = Square("block_1", 100, 300, mass: 900);
        heavy.Vx = 200;
        BallState light = Square("block_1", 148, 300, mass: 100);
        light.Vx = 0;
        massWorld.Balls.Add(heavy);
        massWorld.Balls.Add(light);
        massWorld.Step(BattleWorld.FixedDt);
        CheckClose(heavy.LastForceX, -180, "重撞轻：重方块受力 -180（质量大受力更大）");
        CheckClose(light.LastForceX, 180, "重撞轻：轻方块受力 +180（双方等大反向）");
        CheckTrue(heavy.Vx == 160.0 && light.Vx == 360.0, "重撞轻：速度 160/360 与旧公式逐位相同");

        // ③ 快撞：速度 300 撞静止 → 双方受力 ±150（速度大受力更大）。
        BattleWorld fastWorld = new BattleWorld();
        BallState fast = Square("block_1", 100, 300);
        fast.Vx = 300;
        BallState still = Square("block_1", 148, 300);
        still.Vx = 0;
        fastWorld.Balls.Add(fast);
        fastWorld.Balls.Add(still);
        fastWorld.Step(BattleWorld.FixedDt);
        CheckClose(fast.LastForceX, -150, "快撞：速度 300 的撞方受力 -150");
        CheckClose(still.LastForceX, 150, "快撞：被撞方受力 +150");

        // ④ 对撞：200 撞 -200 → 相对速度最大，双方受力大小 200。
        BattleWorld headWorld = new BattleWorld();
        BallState headA = Square("block_1", 100, 300);
        headA.Vx = 200;
        BallState headB = Square("block_1", 148, 300);
        headB.Vx = -200;
        headWorld.Balls.Add(headA);
        headWorld.Balls.Add(headB);
        headWorld.Step(BattleWorld.FixedDt);
        CheckClose(headA.LastForceMagnitude, 200, "对撞：双方受力大小 200");
        CheckTrue(Math.Abs(headA.LastForceX + headB.LastForceX) < 1e-9, "对撞：双方受力等大反向");

        // ⑤ 追尾：200 追 150 → 相对速度小，双方受力大小 25。
        BattleWorld chaseWorld = new BattleWorld();
        BallState chaser = Square("block_1", 100, 300);
        chaser.Vx = 200;
        BallState chased = Square("block_1", 148, 300);
        chased.Vx = 150;
        chaseWorld.Balls.Add(chaser);
        chaseWorld.Balls.Add(chased);
        chaseWorld.Step(BattleWorld.FixedDt);
        CheckClose(chaser.LastForceMagnitude, 25, "追尾：双方受力大小 25");
        CheckTrue(chaser.Vx == 150.0 && chased.Vx == 200.0, "追尾：速度 150/200 与旧公式逐位相同");

        // ⑥ 撞墙：普通方块以 200 撞左墙 → 墙给方块的力 = 200（Δv = -2v），方向 +x 往场内。
        BattleWorld wallWorld = new BattleWorld();
        BallState wallBall = Square("block_1", 16.5, 300);
        wallBall.Vx = -200;
        wallBall.Vy = 60;
        wallWorld.Balls.Add(wallBall);
        wallWorld.Step(BattleWorld.FixedDt);
        CheckClose(wallBall.LastForceX, 200, "撞墙：速度 200 的普通方块撞墙受力 200（+x 往场内推）");
        CheckClose(wallBall.LastForceY, 0, "撞墙：未撞上下墙时 y 方向不受力");

        // ⑦ 每步清零：无接触的下一物理步，受力记录回到 0。
        baseWorld.Step(BattleWorld.FixedDt);
        CheckTrue(baseA.LastForceX == 0.0 && baseA.LastForceY == 0.0, "每步清零：不再接触后受力回到 0（A）");
        CheckTrue(baseB.LastForceX == 0.0 && baseB.LastForceY == 0.0, "每步清零：不再接触后受力回到 0（B）");

        // ⑧ 圆碰：斜撞，力沿圆心连线方向，双方大小相等、分量相反。
        BattleWorld circleWorld = new BattleWorld();
        BallState circA = Circle("block_1", 100, 290);
        circA.Vx = 120;
        circA.Vy = 60;
        BallState circB = Circle("block_1", 140, 310);
        circB.Vx = 0;
        circB.Vy = 0;
        circleWorld.Balls.Add(circA);
        circleWorld.Balls.Add(circB);
        circleWorld.Step(BattleWorld.FixedDt);
        CheckClose(circA.LastForceMagnitude, circB.LastForceMagnitude, "圆碰：双方受力大小相等");
        CheckClose(circA.LastForceX + circB.LastForceX, 0, "圆碰：双方受力 x 分量相反");
        CheckClose(circA.LastForceY + circB.LastForceY, 0, "圆碰：双方受力 y 分量相反");
    }

    /// <summary>
    /// “施加力”效果 + 参数别名（变量）的运行时求值：
    /// 力 / 方向既可以写数字，也可以写 number_source / angle_source 参数别名，
    /// 执行后必须真的改变方块速度（不是只写日志）。
    /// </summary>
    private static void RunApplyForceEffectTests()
    {
        // ① 基准：力 100、方向 0°（正右）、质量 100 → Δv = 100 × 200 ÷ 100 = 200。
        BattleWorld world = new BattleWorld();
        BallState caster = Square("block_1", 100, 300);
        BallState victim = Square("block_1", 300, 300);
        world.Balls.Add(caster);
        world.Balls.Add(victim);

        ApplyForce(world, caster, victim, force: 100.0, angle: 0.0);
        CheckClose(victim.Vx, 200.0, "施加力：力 100 施加给质量 100 的方块 → 速度 +200");
        CheckClose(victim.Vy, 0.0, "施加力：方向 0°（正右）不改 y 方向速度");
        CheckClose(victim.LastForceX, 100.0, "施加力：LastForceX 记录力 100");
        CheckClose(victim.LastForceY, 0.0, "施加力：LastForceY 为 0");
        CheckClose(caster.Vx, 0.0, "施加力：目标是别人时施术者自己不动");

        // ② 方向可以直接写枚举值：down（正下 90°）/ up（正上 -90°）/ left（正左 180°）。
        ResetMotion(victim);
        ApplyForce(world, caster, victim, force: 100.0, angle: "down");
        CheckClose(victim.Vy, 200.0, "施加力：方向写枚举值 down → 速度 +200 向 y 正方向");
        ResetMotion(victim);
        ApplyForce(world, caster, victim, force: 100.0, angle: "up");
        CheckClose(victim.Vy, -200.0, "施加力：方向写枚举值 up → 速度 -200 向 y 负方向");
        ResetMotion(victim);
        ApplyForce(world, caster, victim, force: 100.0, angle: "left");
        CheckClose(victim.Vx, -200.0, "施加力：方向写枚举值 left → 速度 -200 向 x 负方向");

        // ③ 数字变量（number_source）：当前速度 / 当前生命 / 当前防御 / 基础大小。
        world.Rules.ParameterAliases["当前速度"] = NumberAlias("current_speed");
        world.Rules.ParameterAliases["当前生命"] = NumberAlias("current_hp");
        world.Rules.ParameterAliases["当前防御"] = NumberAlias("current_defense");
        world.Rules.ParameterAliases["基础大小"] = NumberAlias("basis_force");

        caster.Vx = 200.0;
        caster.Vy = 0.0;
        caster.Hp = 333.0;
        caster.Defense = 12.0;
        ResetMotion(victim);
        ApplyForce(world, caster, victim, force: "当前速度", angle: 0.0);
        CheckClose(victim.Vx, 400.0, "施加力：力写「当前速度」→ 速度 200 → Δv 400");
        ResetMotion(victim);
        ApplyForce(world, caster, victim, force: "当前生命", angle: 0.0);
        CheckClose(victim.Vx, 666.0, "施加力：力写「当前生命」→ 生命 333 → Δv 666");
        ResetMotion(victim);
        ApplyForce(world, caster, victim, force: "当前防御", angle: 0.0);
        CheckClose(victim.Vx, 24.0, "施加力：力写「当前防御」→ 防御 12 → Δv 24");
        ResetMotion(victim);
        ApplyForce(world, caster, victim, force: "基础大小", angle: 0.0);
        CheckClose(victim.Vx, 200.0, "施加力：力写「基础大小」→ 速度 200、质量 100 → 力 100 → Δv 200");

        // ④ 角度变量（angle_source）：move_dir / move_dir_opposite / toward。
        world.Rules.ParameterAliases["移动方向"] = AngleAlias("move_dir");
        world.Rules.ParameterAliases["反移动方向"] = AngleAlias("move_dir_opposite");
        world.Rules.ParameterAliases["指向目标"] = AngleAlias("toward", "target");
        caster.Vx = 200.0;
        caster.Vy = 0.0;
        ResetMotion(victim);
        ApplyForce(world, caster, victim, force: 100.0, angle: "移动方向");
        CheckClose(victim.Vx, 200.0, "施加力：方向写「移动方向」→ 施术者向右 → 目标受力向右");
        ResetMotion(victim);
        ApplyForce(world, caster, victim, force: 100.0, angle: "反移动方向");
        CheckClose(victim.Vx, -200.0, "施加力：方向写「反移动方向」→ 目标受力向左");
        caster.X = 300.0;
        caster.Y = 500.0;
        ResetMotion(victim);
        ApplyForce(world, caster, victim, force: 100.0, angle: "指向目标");
        CheckClose(victim.Vy, -200.0, "施加力：方向写「指向目标」→ 目标在施术者正上方 → 受力向上（Vy -200）");
        caster.X = 100.0;
        caster.Y = 300.0;

        // ⑤ 目标变量（target_selector）：目标参数写「最近敌人」→ 力施加给最近的那个方块。
        world.Rules.ParameterAliases["最近敌人"] = TargetSelectorAlias("nearest", "enemy");
        ResetMotion(victim);
        ApplyForce(world, caster, victim, force: 100.0, angle: 0.0, targetChoice: "最近敌人");
        CheckClose(victim.Vx, 200.0, "施加力：目标写「最近敌人」→ 力施加给最近的敌方方块");

        // ⑥ 数字变量（distance_to）：到目标的距离 200 → 力 200 → Δv 400。
        world.Rules.ParameterAliases["到目标距离"] = DistanceAlias("target");
        ResetMotion(victim);
        ApplyForce(world, caster, victim, force: "到目标距离", angle: 0.0);
        CheckClose(victim.Vx, 400.0, "施加力：力写「到目标距离」→ 距离 200 → Δv 400");

        // ⑦ 兜底：力写不存在的别名 → 按默认 100 算，不会崩、不会变成 0。
        ResetMotion(victim);
        ApplyForce(world, caster, victim, force: "不存在的别名", angle: 0.0);
        CheckClose(victim.Vx, 200.0, "施加力：力写了不存在的别名 → 回退默认力 100");
    }

    private static void ResetMotion(BallState ball)
    {
        ball.Vx = 0.0;
        ball.Vy = 0.0;
        ball.LastForceX = 0.0;
        ball.LastForceY = 0.0;
    }

    private static void ApplyForce(
        BattleWorld world,
        BallState caster,
        BallState? target,
        object force,
        object? angle = null,
        string targetChoice = "目标")
    {
        var effect = new EffectRule { Type = "施加力" };
        effect.Parameters["力"] = force;
        if (angle is not null)
        {
            effect.Parameters["方向"] = angle;
        }

        effect.Parameters["目标"] = targetChoice;
        SkillEngine.RunGenericEffect(world, caster, "test_apply_force", effect, target, null);
    }

    private static ParameterAliasRule NumberAlias(string value)
    {
        var alias = new ParameterAliasRule { Type = "number_source" };
        alias.Params["value"] = value;
        return alias;
    }

    private static ParameterAliasRule AngleAlias(string angle, string target = "target")
    {
        var alias = new ParameterAliasRule { Type = "angle_source" };
        alias.Params["angle"] = angle;
        alias.Params["target"] = target;
        return alias;
    }

    private static ParameterAliasRule TargetSelectorAlias(string mode, string team)
    {
        var alias = new ParameterAliasRule { Type = "target_selector" };
        alias.Params["mode"] = mode;
        alias.Params["team"] = team;
        return alias;
    }

    private static ParameterAliasRule DistanceAlias(string target)
    {
        var alias = new ParameterAliasRule { Type = "distance_to" };
        alias.Params["target"] = target;
        return alias;
    }

    /// <summary>
    /// 接触规则登记表：启动时按优先级排好，顺序不能依赖代码书写位置。
    /// 这条断言把“实际执行顺序”钉死；以后调优先级会在这里看到变化，提醒同步改预期。
    /// </summary>
    private static void RunContactRuleOrderTests()
    {
        string actual = string.Join(",", ContactRuleRegistry.Rules.Select(rule => $"{rule.Priority}:{rule.Id}"));
        const string expected =
            "10:stall_same_line,20:record_contact,30:self_burn,40:frozen_knockback," +
            "50:same_team_mutual_burn,70:collision_damage,80:extend_freeze," +
            "90:builtin_collision_skill,100:generic_collision_trigger";
        CheckTrue(actual == expected, $"接触规则按优先级自动排序（实际 {actual}）");

        int previous = int.MinValue;
        bool ascending = true;
        foreach (IContactRule rule in ContactRuleRegistry.Rules)
        {
            ascending &= rule.Priority >= previous;
            previous = rule.Priority;
        }

        CheckTrue(ascending, "接触规则优先级单调不减");
    }

    /// <summary>
    /// 墙接触：检测只读、运动策略钉位置反弹、墙规则按优先级自动排序。
    /// 这一组和黄金轨迹一起保证“抽墙接触层”没有改行为。
    /// </summary>
    private static void RunWallContactTests()
    {
        RectF area = BattleWorld.PlayArea;

        var leftBall = new BallState("wall_left", area.Left - 2, 300, 40, 1, 100) { Name = "墙测甲" };
        WallContactEvent left = WallContactSystem.Detect(leftBall, area);
        CheckTrue(
            left.HasContact &&
            (left.Sides & WallSide.Left) != 0 &&
            left.ContactX == area.Left &&
            leftBall.X == area.Left - 2,
            $"墙接触检测：撞左墙只报接触、不改位置（实际 sides={left.Sides}, x={leftBall.X}）");

        var cornerBall = new BallState("wall_corner", area.Left - 2, area.Top - 2, 40, 1, 100) { Name = "墙测乙" };
        WallContactEvent corner = WallContactSystem.Detect(cornerBall, area);
        CheckTrue(
            (corner.Sides & WallSide.Left) != 0 &&
            (corner.Sides & WallSide.Top) != 0 &&
            corner.ContactX == area.Left &&
            corner.ContactY == area.Top,
            $"墙接触检测：角上同时报两面墙与墙边接触点（实际 sides={corner.Sides}）");

        string actual = string.Join(",", WallContactRuleRegistry.Rules.Select(rule => $"{rule.Priority}:{rule.Id}"));
        CheckTrue(
            actual == "10:nudge_axis,20:plant_fire,30:wall_trigger",
            $"墙规则按优先级自动排序（实际 {actual}）");

        var bounceBall = new BallState("wall_bounce", area.Left - 2, 300, 40, 1, 100) { Name = "墙测丙" };
        bounceBall.Vx = -100;
        new StandardWallBouncePolicy().Apply(bounceBall, in left);
        CheckTrue(
            bounceBall.X == area.Left && bounceBall.Vx == 100,
            $"墙运动策略：钉回左墙内侧并反弹 vx（实际 x={bounceBall.X}, vx={bounceBall.Vx}）");
    }

    /// <summary>
    /// 火焰区接触：进入判定事件化之后，规则排序固定、刚进入的方块各发一次事件。
    /// 烧伤是否叠加仍由原 RunFireZoneTests 覆盖。
    /// </summary>
    private static void RunFireZoneContactTests()
    {
        string actual = string.Join(",", FireZoneContactRuleRegistry.Rules.Select(rule => $"{rule.Priority}:{rule.Id}"));
        CheckTrue(
            actual == "10:apply_enter_burn",
            $"火焰区接触规则按优先级自动排序（实际 {actual}）");

        var world = new BattleWorld { Rules = BattleRules.CreateDefault(), Random = new FixedRandomSource(0.5) };
        BallState caster = Square("block_1", 600, 300);
        caster.Team = "A";
        caster.SkillIds.Add("plant_fire");
        world.Balls.Add(caster);

        FireZoneState? zone = FireZoneSystem.Spawn(world, caster, 300, 300, fromWall: false);
        if (zone is null)
        {
            _failures.Add("火焰区接触测试：种火生成火焰区失败");
            return;
        }

        BallState enemy = Square("block_1", 295, 275);
        enemy.Team = "B";
        BallState ally = Square("block_1", 255, 275);
        ally.Team = "A";
        world.Balls.Add(enemy);
        world.Balls.Add(ally);

        var sink = new RecordingEventSink();
        BattleEventBus.Subscribe(sink);
        FireZoneSystem.Update(world, BattleWorld.FixedDt);
        BattleEventBus.Unsubscribe(sink);

        CheckTrue(
            sink.Count == 2 &&
            sink.Last.Kind == BattleEventKind.FireZoneEntered &&
            ReferenceEquals(sink.Last.Zone, zone) &&
            ReferenceEquals(sink.Last.Ball, ally),
            $"火焰区进入事件：刚进入的方块各发一次（实际 {sink.Count} 条）");
    }

    /// <summary>
    /// 电球接触：命中与撞墙都改成“检测 → 事件 → 规则”。
    /// 这里测规则排序、命中删球/事件/伤害、撞墙删球/事件。
    /// </summary>
    private static void RunElectricContactTests()
    {
        string actual = string.Join(",", ElectricContactRuleRegistry.Rules.Select(rule => $"{rule.Priority}:{rule.Id}"));
        CheckTrue(
            actual == "10:electric_wall_hit,20:electric_hit",
            $"电球接触规则按优先级自动排序（实际 {actual}）");

        var world = new BattleWorld { Rules = BattleRules.CreateDefault(), Random = new FixedRandomSource(0.5) };
        BallState enemy = Square("block_1", 200, 300);
        enemy.Team = "B";
        enemy.Defense = 0;
        world.Balls.Add(enemy);
        double hpBefore = enemy.Hp;

        var bullet = new ElectricBallState { Team = "A", X = 200, Y = 300, DirX = 1, DirY = 0, Radius = 10 };
        world.ElectricBalls.Add(bullet);

        var sink = new RecordingEventSink();
        BattleEventBus.Subscribe(sink);
        ElectricBallSystem.Update(world, BattleWorld.FixedDt);
        BattleEventBus.Unsubscribe(sink);

        CheckTrue(
            world.ElectricBalls.Count == 0 &&
            sink.Count == 1 &&
            sink.Last.Kind == BattleEventKind.ElectricBallHit &&
            ReferenceEquals(sink.Last.Ball, enemy) &&
            ReferenceEquals(sink.Last.ElectricBall, bullet),
            $"电球命中：删球并发出命中事件（实际 {world.ElectricBalls.Count} 颗，{sink.Count} 条事件）");
        CheckTrue(
            Math.Abs((hpBefore - enemy.Hp) - world.Rules.Pole.ElectricBallDamage) < 0.01,
            $"电球命中伤害等于雷电伤害（实际掉血 {hpBefore - enemy.Hp}）");

        var wallWorld = new BattleWorld { Rules = BattleRules.CreateDefault(), Random = new FixedRandomSource(0.5) };
        var wallBullet = new ElectricBallState
        {
            Team = "A",
            X = BattleWorld.PlayArea.Right + 5,
            Y = 300,
            DirX = 1,
            DirY = 0,
            Radius = 10,
        };
        wallWorld.ElectricBalls.Add(wallBullet);

        var wallSink = new RecordingEventSink();
        BattleEventBus.Subscribe(wallSink);
        ElectricBallSystem.Update(wallWorld, BattleWorld.FixedDt);
        BattleEventBus.Unsubscribe(wallSink);

        CheckTrue(
            wallWorld.ElectricBalls.Count == 0 &&
            wallSink.Count == 1 &&
            wallSink.Last.Kind == BattleEventKind.ElectricBallWallHit &&
            ReferenceEquals(wallSink.Last.ElectricBall, wallBullet),
            $"电球撞墙：删球并发出撞墙事件（实际 {wallWorld.ElectricBalls.Count} 颗，{wallSink.Count} 条事件）");
    }

    /// <summary>
    /// 战斗事件总线：核心发事件、外层订阅；订阅/退订与事件内容必须稳定。
    /// 记录文字不在这里测（那属于界面层的渲染，见 --selftest 的作战记录自测）。
    /// </summary>
    private static void RunBattleEventTests()
    {
        var a = new BallState("event_a", 100, 100, 40, 1, 100) { Name = "事件甲" };
        var b = new BallState("event_b", 200, 100, 40, 1, 100) { Name = "事件乙" };
        var sink = new RecordingEventSink();

        BattleEventBus.Subscribe(sink);
        int subscribedCount = BattleEventBus.SinkCount;
        BattleEventBus.Emit(BattleEvent.ContactStarted(a, b, sameTeam: true));
        BattleEventBus.Unsubscribe(sink);
        int unsubscribedCount = BattleEventBus.SinkCount;

        CheckTrue(subscribedCount == 1 && unsubscribedCount == 0, "战斗事件总线可订阅/退订");
        CheckTrue(sink.Count == 1, "一条战斗事件只投递一次");
        CheckTrue(
            sink.Last.Kind == BattleEventKind.ContactStarted &&
            sink.Last.SameTeam &&
            ReferenceEquals(sink.Last.A, a) &&
            ReferenceEquals(sink.Last.B, b),
            "接触事件携带双方方块与同队标记");
    }

    /// <summary>测试用事件接收器：记录收到几条、最后一条是什么。</summary>
    private sealed class RecordingEventSink : IBattleEventSink
    {
        public int Count { get; private set; }

        public BattleEvent Last { get; private set; }

        public void OnBattleEvent(in BattleEvent battleEvent)
        {
            Count++;
            Last = battleEvent;
        }
    }

    /// <summary>
    /// 固定阵容：覆盖方-方、圆-圆、方-圆接触，冰冻/烧伤/碰撞技能/闪避/减伤/绳子/死亡。
    /// 不使用 StartBattle 的随机方向，而是覆盖成固定速度，保证轨迹可复现。
    /// </summary>
    private static BattleWorld BuildGoldenWorld(BattleRules rules)
    {
        var world = new BattleWorld
        {
            Rules = rules,
            Random = new FixedRandomSource(0.5, 0.25, 0.75, 0.4, 0.6, 0.1, 0.9, 0.3),
        };

        BallState a1 = GoldenBall(world, "block_1", "金A1", 100, 270, "A", circle: false, skills: "apply_freeze");
        BallState b1 = GoldenBall(world, "block_1", "金B1", 430, 270, "B", circle: false, skills: "dodge_charge");
        BallState a2 = GoldenBall(world, "block_1", "金A2", 250, 120, "A", circle: true, skills: "apply_burn");
        BallState b2 = GoldenBall(world, "block_1", "金B2", 250, 430, "B", circle: true, skills: "plant_fire");
        BallState c1 = GoldenBall(world, "block_1", "金C1", 650, 270, "C", circle: false);

        b1.EffectIds.Add("flame_resist"); // 覆盖减伤乘区
        a2.Hp = 300;
        a2.MaxHp = 300;
        b2.Hp = 300;
        b2.MaxHp = 300;

        RopeSystem.CreateRope(world, "default_rope_0", a1, a2); // 同队绳子：覆盖拉伸/断裂

        world.StartBattle(); // 置 Started 并消耗固定序列的初始方向随机数
        a1.Vx = 200;
        a1.Vy = 0;
        b1.Vx = -180;
        b1.Vy = 10;
        a2.Vx = 30;
        a2.Vy = 160;
        b2.Vx = -20;
        b2.Vy = -150;
        c1.Vx = -160;
        c1.Vy = 20;
        return world;
    }

    private static BallState GoldenBall(
        BattleWorld world,
        string blockId,
        string name,
        double x,
        double y,
        string team,
        bool circle,
        params string[] skills)
    {
        var ball = new BallState(blockId, x, y, circle ? 25 : 50, 100, 200, circle)
        {
            Name = name,
            Team = team,
            Hp = 600,
            MaxHp = 600,
            Attack = 30,
            Defense = 2,
        };
        ball.SkillIds.AddRange(skills);
        world.Balls.Add(ball);
        return ball;
    }

    private static string GoldenDigest(BattleWorld world, int steps)
    {
        ulong hash = 14695981039346656037UL;
        for (int step = 0; step < steps; step++)
        {
            world.Step(BattleWorld.FixedDt);
            MixWorld(world, ref hash);
        }

        return hash.ToString("X16");
    }

    private static void MixWorld(BattleWorld world, ref ulong hash)
    {
        MixInt(ref hash, world.Balls.Count);
        foreach (BallState ball in world.Balls)
        {
            MixDouble(ref hash, ball.X);
            MixDouble(ref hash, ball.Y);
            MixDouble(ref hash, ball.Vx);
            MixDouble(ref hash, ball.Vy);
            MixDouble(ref hash, ball.Hp);
            MixDouble(ref hash, ball.Shield);
            MixDouble(ref hash, ball.Attack);
            MixDouble(ref hash, ball.Defense);
            MixDouble(ref hash, ball.SpeedBonusLeft);
            MixInt(ref hash, ball.IsCircle ? 1 : 0);
            MixInt(ref hash, ball.IsAlive ? 1 : 0);
            MixInt(ref hash, ball.ChargeCount);
            MixInt(ref hash, ball.ChargeDodgeTimes);
            MixInt(ref hash, ball.FlameUpgradeLevel);
            MixInt(ref hash, ball.Statuses.Count);
            foreach (KeyValuePair<string, StatusInstance> status in ball.Statuses.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                MixString(ref hash, status.Key);
                MixDouble(ref hash, status.Value.TimeLeft);
            }
        }

        MixInt(ref hash, world.Ropes.Count);
        MixInt(ref hash, world.ChargeBalls.Count);
        MixInt(ref hash, world.ElectricBalls.Count);
        MixInt(ref hash, world.FireZones.Count);
        MixInt(ref hash, world.StallNudgeCount);
        MixInt(ref hash, world.SameLineNudgeCount);
        MixInt(ref hash, world.Victory is null ? 0 : 1);
    }

    private static void MixInt(ref ulong hash, int value)
    {
        unchecked
        {
            hash ^= (uint)value;
            hash *= 1099511628211UL;
        }
    }

    private static void MixDouble(ref ulong hash, double value)
    {
        unchecked
        {
            hash ^= (ulong)BitConverter.DoubleToInt64Bits(value);
            hash *= 1099511628211UL;
        }
    }

    private static void MixString(ref ulong hash, string value)
    {
        unchecked
        {
            foreach (char ch in value)
            {
                hash ^= ch;
                hash *= 1099511628211UL;
            }
        }
    }

    // ------------------------------------------------------------------
    // 工具方法
    // ------------------------------------------------------------------

    private static BattleRules DodgeRules(double chance, int maxTimes, double shield)
    {
        var rules = new BattleRules();
        rules.DodgeChargeSkills["dodge_charge"] = new DodgeChargeRule
        {
            Chance = chance,
            MaxTimes = maxTimes,
            Shield = shield,
        };
        return rules;
    }

    /// <summary>
    /// 替身机制（新机制）规则断言：
    /// ① config.json 的 substitute 模板能被读成 SubstituteRule，冰与火之歌属性正确；
    /// ② 本体死亡时退场、召唤替身，本体不算死亡；
    /// ③ 替身全部存活到判定时间 → 本体在替身中点按比例复活、替身退场；
    /// ④ 替身全部死亡 → 本体真正死亡；
    /// ⑤ 判定时只死了一部分 → 不复活但本体不算死亡，等替身全死才判死；
    /// ⑥ revive_condition = at_least_one_alive 时死一个也能复活；
    /// ⑦ 替身单独在场时，胜负文字显示本体名（算本体及其阵营胜利）；
    /// ⑧ 可以无限次反复触发（复活后再次被打死，再次退场召唤）；
    /// ⑨ 召唤增幅 amplify_*：只加在本体自己的替身上，比例作用于基础值，不回流本体。
    /// </summary>
    private static void RunSubstituteTests()
    {
        // ① 配置 → 规则
        string? configPath = FindConfigPath();
        CheckTrue(configPath is not null, "替身：找到 config.json");
        if (configPath is not null)
        {
            ConfigData data = ConfigData.LoadFromFile(configPath);
            BattleRules rules = BattleRulesFactory.FromConfig(data);
            CheckTrue(rules.Substitutes.ContainsKey("substitute"), "替身：config 里读出一条 substitute 规则");
            if (rules.Substitutes.TryGetValue("substitute", out SubstituteRule? configured))
            {
                CheckTrue(configured.StandBlockIds.Count == 2
                          && configured.StandBlockIds[0] == "block_ice"
                          && configured.StandBlockIds[1] == "block_fire",
                    "替身：替身方块依次是冰方块 / 火焰方块");
                CheckTrue(configured.StandNameSuffixes.Count == 2
                          && configured.StandNameSuffixes[0] == "·冰"
                          && configured.StandNameSuffixes[1] == "·火",
                    "替身：替身名字后缀是 ·冰 / ·火");
                CheckClose(configured.SummonRadius, 110.0, "替身：召唤半径 110");
                CheckClose(configured.ReviveSeconds, 30.0, "替身：30 秒后判定复活");
                CheckTrue(configured.ReviveCondition == SubstituteReviveCondition.AllAlive,
                    "替身：复活条件 = 替身全部存活");
                CheckClose(configured.ReviveHpRatio, 1.0, "替身：复活时满血");
                CheckClose(configured.AmplifyAttackRatio, 0.0, "替身：冰与火之歌默认不增幅攻击");
                CheckClose(configured.AmplifyMaxHpRatio, 0.0, "替身：冰与火之歌默认不增幅生命上限");
                CheckClose(configured.AmplifyShield, 0.0, "替身：冰与火之歌默认不增幅护盾");
            }

            CheckTrue(rules.EffectDisplayName("substitute") == "替身", "替身：特殊效果中文名 = 替身");

            CheckTrue(data.Blocks.ContainsKey("ice_fire_song"), "替身：图鉴里有冰与火之歌");
            if (data.Blocks.TryGetValue("ice_fire_song", out BlockDef? song))
            {
                CheckClose(song.MaxHp, 250.0, "冰与火之歌：生命 250");
                CheckClose(song.Attack, 75.0, "冰与火之歌：攻击 75");
                CheckClose(song.Defense, 5.0, "冰与火之歌：防御 5");
                CheckClose(song.Size, 70.0, "冰与火之歌：大小 70");
                CheckClose(song.Mass, 100.0, "冰与火之歌：质量 100");
                CheckClose(song.Price, 150.0, "冰与火之歌：价格 150");
                CheckTrue(song.EffectIds.Contains("substitute"), "冰与火之歌：带替身特殊效果");
                CheckTrue(song.SkillIds.Count == 0, "冰与火之歌：没有技能");
            }
        }

        // ② 退场 + 召唤替身
        BattleWorld world = NewSubstituteWorld(out BallState owner);
        owner.Hp = 0.0;
        bool retired = SubstituteSystem.TryRetire(world, owner);
        CheckTrue(retired, "替身：本体死亡时按替身退场处理");
        CheckTrue(!world.Balls.Contains(owner), "替身：本体已从场上退场");
        CheckTrue(world.Balls.Count == 2, "替身：召唤了 2 个替身");
        CheckTrue(world.Substitutions.Count == 1, "替身：记下 1 次替身过程");
        if (world.Balls.Count == 2)
        {
            CheckTrue(world.Balls[0].Id == "block_ice" && world.Balls[1].Id == "block_fire",
                "替身：两个替身依次是冰方块 / 火焰方块");
            CheckTrue(world.Balls[0].Name == "冰与火之歌·冰" && world.Balls[1].Name == "冰与火之歌·火",
                "替身：替身名字 = 本体名 + ·冰 / ·火");
            CheckTrue(world.Balls[0].Team is not null && world.Balls[0].Team == world.Balls[1].Team,
                "替身：两个替身属于同一个（隐藏）阵营");
            CheckTrue(world.Balls[0].SubstituteParentName == "冰与火之歌", "替身：替身记着本体名字");
            CheckTrue(world.Balls[0].Team is not null
                      && world.FactionDisplayNames.TryGetValue(world.Balls[0].Team!, out string? factionName)
                      && factionName == "冰与火之歌",
                "替身：隐藏阵营显示名 = 本体名");
        }

        // ③ 到点替身全部存活 → 本体在替身中点复活
        double midX = (world.Balls[0].CenterX + world.Balls[1].CenterX) / 2.0;
        double midY = (world.Balls[0].CenterY + world.Balls[1].CenterY) / 2.0;
        string hiddenFaction = world.Balls[0].Team ?? "";
        SubstituteSystem.Update(world, 29.9);
        CheckTrue(world.Substitutions.Count == 1 && !world.Balls.Contains(owner), "替身：29.9 秒时还没到复活时间");
        SubstituteSystem.Update(world, 0.2);
        CheckTrue(world.Substitutions.Count == 0, "替身：复活后替身过程结束");
        CheckTrue(world.Balls.Count == 1 && world.Balls[0] == owner, "替身：本体回到场上、替身全部退场");
        CheckClose(owner.Hp, 250.0, "替身：复活满血");
        CheckClose(owner.CenterX, midX, "替身：在替身中间位置复活（x）", 1e-6);
        CheckClose(owner.CenterY, midY, "替身：在替身中间位置复活（y）", 1e-6);
        CheckTrue(!world.FactionDisplayNames.ContainsKey(hiddenFaction), "替身：复活后清掉隐藏阵营显示名");

        // ④ 替身全部死亡 → 本体真正死亡
        BattleWorld allDeadWorld = NewSubstituteWorld(out BallState allDeadOwner);
        allDeadOwner.Hp = 0.0;
        SubstituteSystem.TryRetire(allDeadWorld, allDeadOwner);
        foreach (BallState stand in allDeadWorld.Substitutions[0].Stands)
        {
            stand.Hp = 0.0;
        }

        SubstituteSystem.Update(allDeadWorld, BattleWorld.FixedDt);
        CheckTrue(allDeadWorld.Substitutions.Count == 0, "替身：替身全死之后不再等复活");
        CheckTrue(!allDeadWorld.Balls.Contains(allDeadOwner) && !allDeadOwner.IsAlive,
            "替身：替身全死 = 本体真正死亡");

        // ⑤ 只死一部分：到点不复活，本体不算死亡；剩下替身死光才判本体死亡
        BattleWorld partialWorld = NewSubstituteWorld(out BallState partialOwner);
        partialOwner.Hp = 0.0;
        SubstituteSystem.TryRetire(partialWorld, partialOwner);
        partialWorld.Substitutions[0].Stands[0].Hp = 0.0;
        SubstituteSystem.Update(partialWorld, 30.0);
        CheckTrue(partialWorld.Substitutions.Count == 1, "替身：只死一个替身时过程还在（本体不算死亡）");
        CheckTrue(!partialWorld.Balls.Contains(partialOwner), "替身：没复活时本体保持退场");
        partialWorld.Substitutions[0].Stands[1].Hp = 0.0;
        SubstituteSystem.Update(partialWorld, BattleWorld.FixedDt);
        CheckTrue(partialWorld.Substitutions.Count == 0, "替身：最后一个替身死后过程结束");
        CheckTrue(!partialWorld.Balls.Contains(partialOwner), "替身：所有替身死亡才算本体死亡");

        // ⑥ revive_condition = at_least_one_alive：死一个也能复活
        BattleRules oneAliveRules = BattleRules.CreateDefault();
        oneAliveRules.Substitutes["substitute"] = new SubstituteRule
        {
            EffectId = "substitute",
            StandBlockIds = new[] { "block_ice", "block_fire" },
            StandNameSuffixes = new[] { "·冰", "·火" },
            SummonRadius = 110.0,
            ReviveSeconds = 30.0,
            ReviveCondition = SubstituteReviveCondition.AtLeastOneAlive,
            ReviveHpRatio = 1.0,
        };
        var oneAliveWorld = new BattleWorld
        {
            Rules = oneAliveRules,
            Random = new FixedRandomSource(0.5),
            BlockFactory = (id, x, y) => Square(id, x, y),
        };
        var oneAliveOwner = Square("block_1", 400.0, 300.0);
        oneAliveOwner.Name = "冰与火之歌";
        oneAliveOwner.EffectIds.Add("substitute");
        oneAliveWorld.Balls.Add(oneAliveOwner);
        oneAliveOwner.Hp = 0.0;
        SubstituteSystem.TryRetire(oneAliveWorld, oneAliveOwner);
        oneAliveWorld.Substitutions[0].Stands[0].Hp = 0.0;
        SubstituteSystem.Update(oneAliveWorld, 30.0);
        CheckTrue(oneAliveWorld.Balls.Contains(oneAliveOwner),
            "替身：复活条件「至少一个存活」时，死了一个也能复活");

        // ⑦ 替身单独在场时，胜负文字显示本体名
        BattleWorld victoryWorld = NewSubstituteWorld(out BallState victoryOwner);
        victoryOwner.Hp = 0.0;
        SubstituteSystem.TryRetire(victoryWorld, victoryOwner);
        victoryWorld.Step(BattleWorld.FixedDt);
        CheckTrue(victoryWorld.Victory is not null, "替身：只剩替身时判出胜负");
        CheckTrue(victoryWorld.Victory is not null && victoryWorld.Victory.DisplayName == "冰与火之歌",
            "替身：替身单独在场取得胜利算本体胜利（显示本体名）");

        // ⑧ 反复触发：复活后再次被打死，会再次退场召唤替身（次数不限，不做一次性限制）
        BattleWorld repeatWorld = NewSubstituteWorld(out BallState repeatOwner);
        repeatOwner.Hp = 0.0;
        CheckTrue(SubstituteSystem.TryRetire(repeatWorld, repeatOwner), "替身：第一次死亡按退场处理");
        SubstituteSystem.Update(repeatWorld, 30.0);
        CheckTrue(repeatWorld.Balls.Contains(repeatOwner), "替身：反复触发前本体已复活");
        repeatOwner.Hp = 0.0;
        CheckTrue(SubstituteSystem.TryRetire(repeatWorld, repeatOwner), "替身：复活后再次被打死可以再次触发");
        CheckTrue(repeatWorld.Substitutions.Count == 1, "替身：第二次替身过程已记录");
        CheckTrue(repeatWorld.Balls.Count == 2, "替身：第二次也召唤出 2 个替身");

        // ⑨ 召唤增幅：amplify_* 只加在本体自己的替身上，比例作用于基础值，不回流本体
        BattleRules amplifyRules = BattleRules.CreateDefault();
        amplifyRules.Substitutes["substitute"] = new SubstituteRule
        {
            EffectId = "substitute",
            StandBlockIds = new[] { "block_ice", "block_fire" },
            StandNameSuffixes = new[] { "·冰", "·火" },
            SummonRadius = 110.0,
            ReviveSeconds = 30.0,
            ReviveCondition = SubstituteReviveCondition.AllAlive,
            ReviveHpRatio = 1.0,
            AmplifyAttackRatio = 0.5,
            AmplifyDefenseRatio = 0.5,
            AmplifySpeedRatio = 0.5,
            AmplifyMaxHpRatio = 0.5,
            AmplifyShield = 20.0,
        };

        // 基础值：攻击 20 / 防御 10 / 巡航速度 100 / 生命上限 400；增幅后应为 30 / 15 / 150 / 600，并多 20 护盾。
        BallState amplifiedStand = Square("block_ice", 0.0, 0.0, speed: 100.0);
        amplifiedStand.Attack = 20.0;
        amplifiedStand.Defense = 10.0;
        amplifiedStand.MaxHp = 400.0;
        amplifiedStand.Hp = 400.0;
        var amplifyWorld = new BattleWorld
        {
            Rules = amplifyRules,
            Random = new FixedRandomSource(0.5),
            BlockFactory = (id, x, y) => id == "block_ice" ? amplifiedStand : Square(id, x, y),
        };
        var amplifyOwner = Square("block_1", 400.0, 300.0);
        amplifyOwner.Name = "增幅测试本体";
        amplifyOwner.MaxHp = 250.0;
        amplifyOwner.Hp = 250.0;
        amplifyOwner.EffectIds.Add("substitute");
        amplifyWorld.Balls.Add(amplifyOwner);
        amplifyOwner.Hp = 0.0;
        SubstituteSystem.TryRetire(amplifyWorld, amplifyOwner);
        CheckClose(amplifiedStand.Attack, 30.0, "替身增幅：攻击 20 → 30");
        CheckClose(amplifiedStand.Defense, 15.0, "替身增幅：防御 10 → 15");
        CheckClose(amplifiedStand.CruisingSpeed, 150.0, "替身增幅：速度 100 → 150");
        CheckClose(amplifiedStand.MaxHp, 600.0, "替身增幅：生命上限 400 → 600");
        CheckClose(amplifiedStand.Hp, 600.0, "替身增幅：当前生命同步拉满");
        CheckClose(amplifiedStand.Shield, 20.0, "替身增幅：额外护盾 +20");
        CheckTrue(amplifyOwner.Attack == 0.0 && amplifyOwner.Defense == 0.0 && amplifyOwner.Shield == 0.0,
            "替身增幅：只作用于替身，不回流本体");
        CheckTrue(amplifyWorld.Balls[1].Attack == 0.0 && amplifyWorld.Balls[1].Defense == 0.0,
            "替身增幅：基础值为 0 时放大后仍是 0（不凭空加数值）");
    }

    /// <summary>
    /// 生命值变化事件（飘字数据源）规则断言：
    /// ① 同一步 10 次伤害 = 10 条负数事件（不是净差 1 条）；
    /// ② 回血记一条正数事件，显示值 = 实际增加量（被生命上限截断后的小值）；
    /// ③ 满血回血、只改生命上限不记事件；
    /// ④ 替身复活记一条正数复活事件；
    /// ⑤ 没打开收集开关时（纯逻辑测试 / 黄金轨迹）不记任何事件。
    /// </summary>
    private static void RunHpChangeEventTests()
    {
        var context = new DamageContext
        {
            Kind = DamageKind.Attack,
            Type = DamageType.Normal,
            Source = DamageSource.Block,
        };

        // ① 同一步 10 次伤害 → 10 条事件，每条带这一次的变化值。
        var world = new BattleWorld();
        var target = Square("block_1", 100.0, 100.0);
        world.Balls.Add(target);
        world.CollectHpChangeEvents = true;
        for (int i = 0; i < 10; i++)
        {
            DamageSystem.ApplyDamageToBall(world, target, 5.0, context);
        }

        CheckTrue(world.HpChangeEvents.Count == 10, "生命事件：同一步 10 次伤害 = 10 条事件");
        CheckClose(world.HpChangeEvents.Sum(e => e.Delta), -50.0, "生命事件：10 条伤害事件合计 -50");
        CheckTrue(world.HpChangeEvents.All(e => e.Delta < 0.0 && e.Kind == HpChangeKind.Damage),
            "生命事件：伤害事件是负数、类型=伤害");

        // ② 回血事件只记实际变化量（90/100 回 30 只加得进 10）。
        var healWorld = new BattleWorld();
        var healer = Square("block_1", 100.0, 100.0);
        healer.Hp = 90.0;
        healer.MaxHp = 100.0;
        healWorld.Balls.Add(healer);
        healWorld.CollectHpChangeEvents = true;
        double healed = HpChangeSystem.Heal(healWorld, healer, 30.0);
        CheckClose(healed, 10.0, "生命事件：回血被生命上限截断时返回实际 +10");
        CheckTrue(healWorld.HpChangeEvents.Count == 1
                  && healWorld.HpChangeEvents[0].Delta == 10.0
                  && healWorld.HpChangeEvents[0].Kind == HpChangeKind.Heal,
            "生命事件：回血记一条正数事件（+10）");

        // ③ 满血回血、只改生命上限都不算“效果造成的生命值变化”。
        HpChangeSystem.Heal(healWorld, healer, 50.0);
        CheckTrue(healWorld.HpChangeEvents.Count == 1, "生命事件：满血回血不记事件");
        healer.MaxHp += 50.0;
        CheckTrue(healWorld.HpChangeEvents.Count == 1, "生命事件：只改生命上限不记事件");

        // ④ 伤害大于剩余生命时，飘字值最多是结算前的生命值（不显示 9999）。
        var overkillWorld = new BattleWorld();
        var doomed = Square("block_1", 100.0, 100.0);
        doomed.Hp = 7.0;
        overkillWorld.Balls.Add(doomed);
        overkillWorld.CollectHpChangeEvents = true;
        DamageSystem.ApplyDamageToBall(overkillWorld, doomed, 9999.0, context);
        CheckTrue(overkillWorld.HpChangeEvents.Count == 1
                  && overkillWorld.HpChangeEvents[0].Delta == -7.0,
            "生命事件：致死伤害的飘字值最多显示剩余生命（-7）");

        // ⑤ 替身复活记一条正数复活事件（走真实 SubstituteSystem，不是直接改 Hp）。
        BattleWorld subWorld = NewSubstituteWorld(out BallState owner);
        subWorld.CollectHpChangeEvents = true;
        owner.Hp = 0.0;
        SubstituteSystem.TryRetire(subWorld, owner);
        subWorld.HpChangeEvents.Clear();
        SubstituteSystem.Update(subWorld, 30.0);
        CheckTrue(subWorld.HpChangeEvents.Count == 1
                  && subWorld.HpChangeEvents[0].Target == owner
                  && subWorld.HpChangeEvents[0].Kind == HpChangeKind.Revive
                  && subWorld.HpChangeEvents[0].Delta > 0.0,
            "生命事件：替身复活记一条正数复活事件");
        CheckClose(subWorld.HpChangeEvents[0].Delta, 250.0, "生命事件：复活事件变化值 = 250");

        // ⑥ 默认不收集：纯逻辑测试 / 黄金轨迹不受飘字事件影响。
        var silentWorld = new BattleWorld();
        var silentTarget = Square("block_1", 100.0, 100.0);
        silentWorld.Balls.Add(silentTarget);
        DamageSystem.ApplyDamageToBall(silentWorld, silentTarget, 30.0, context);
        CheckTrue(silentWorld.HpChangeEvents.Count == 0, "生命事件：默认关闭收集时不记事件");
    }

    /// <summary>造一个“冰与火之歌 + 替身规则”的最小世界，供替身测试复用。</summary>
    private static BattleWorld NewSubstituteWorld(out BallState owner)
    {
        var world = new BattleWorld
        {
            Rules = BattleRules.CreateDefault(),
            Random = new FixedRandomSource(0.5),
            BlockFactory = (id, x, y) => Square(id, x, y),
        };
        owner = Square("block_1", 400.0, 300.0);
        owner.Name = "冰与火之歌";
        owner.MaxHp = 250.0;
        owner.Hp = 250.0;
        owner.EffectIds.Add("substitute");
        world.Balls.Add(owner);
        return world;
    }

    private static BallState Square(string id, double x, double y, double size = 50, double mass = 100, double speed = 200)
    {
        return new BallState(id, x, y, size, mass, speed) { Hp = 600, MaxHp = 600 };
    }

    private static BallState Circle(string id, double x, double y, double size = 25, double mass = 100, double speed = 200)
    {
        return new BallState(id, x, y, size, mass, speed, isCircle: true) { Hp = 600, MaxHp = 600 };
    }

    private static void CheckTrue(bool condition, string label)
    {
        if (condition)
        {
            _passed++;
        }
        else
        {
            _failures.Add(label);
        }
    }

    private static void CheckClose(double actual, double expected, string label, double tolerance = 1e-9)
    {
        if (Math.Abs(actual - expected) <= tolerance)
        {
            _passed++;
        }
        else
        {
            _failures.Add($"{label}（实际 {actual:G17}，期望 {expected:G17}）");
        }
    }

    /// <summary>固定随机序列：测试里替代真随机，保证偏转方向可复现。</summary>
    private sealed class FixedRandomSource : IRandomSource
    {
        private readonly Queue<double> _values;

        public FixedRandomSource(params double[] values)
        {
            _values = new Queue<double>(values);
        }

        public double NextDouble()
        {
            return _values.Count > 0 ? _values.Dequeue() : 0.5;
        }
    }
}
