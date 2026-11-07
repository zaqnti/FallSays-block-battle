using System;
using System.Collections.Generic;
using BallGame.Core;

namespace P2Verify;

/// <summary>
/// P2-1（运动与碰撞）规则断言测试。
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
        RunScopeTests();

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
    }

    // ------------------------------------------------------------------
    // 7. 本切片范围：P2-1 只做物理，不扣血（伤害在 P2-2 接入）
    // ------------------------------------------------------------------

    private static void RunScopeTests()
    {
        var world = new BattleWorld();
        var a = Square("block_1", 100, 300);
        a.Team = "A";
        a.Vx = 120;
        var b = Square("block_1", 250, 300);
        b.Team = "B";
        b.Vx = -120;
        world.Balls.Add(a);
        world.Balls.Add(b);
        for (int i = 0; i < 40; i++)
        {
            world.Step(BattleWorld.FixedDt);
        }
        CheckClose(a.Hp, 600, "P2-1 碰撞不扣血（a 仍是 600）");
        CheckClose(b.Hp, 600, "P2-1 碰撞不扣血（b 仍是 600）");
        CheckTrue(a.Vx > 0 || b.Vx > 0 || a.Vx < 0 || b.Vx < 0, "P2-1 碰撞已经发生（速度被改变）");
    }

    // ------------------------------------------------------------------
    // 工具方法
    // ------------------------------------------------------------------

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
