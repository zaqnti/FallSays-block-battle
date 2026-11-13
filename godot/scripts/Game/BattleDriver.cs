using System;
using BallGame.Core;

namespace BallGame.Game;

/// <summary>
/// 固定步长驱动器：把「真实帧时间」换算成整数个 1/60 秒物理步。
///
/// 原先对战界面、赌斗场、三处无头自测各写了一份累加器/循环，容易一处改了三处漏；
/// 现在统一走这里。它只决定“这一步跑不跑、跑几步”，战斗规则仍然只由 BattleWorld.Step 决定，
/// 所以不改变任何数值或观感。
/// </summary>
public sealed class BattleDriver
{
    /// <summary>物理步长，与 BattleWorld.FixedDt 保持一致。</summary>
    public const double FixedDt = BattleWorld.FixedDt;

    /// <summary>单个物理步的“执行一次并返回是否继续”回调；返回 false 表示已分出胜负/到时限，提前停。</summary>
    public delegate bool StepAction();

    private double _accumulator;

    /// <summary>当前还没消耗完的“欠步”时间（秒）；暂停/重置时调用 Reset 清零。</summary>
    public double Accumulator => _accumulator;

    /// <summary>清零累加器：暂停、重置、开始新一场时用。</summary>
    public void Reset()
    {
        _accumulator = 0.0;
    }

    /// <summary>
    /// 按真实帧时间推进：delta 是帧时间，speed 是播放倍速（赌斗场自动演示用），
    /// maxSteps 是单帧最多补的物理步数（防止卡顿时一帧追太多步）。
    /// 返回本帧实际跑了几步。
    /// </summary>
    public int Advance(double delta, double speed, int maxSteps, StepAction step)
    {
        if (double.IsNaN(delta) || double.IsInfinity(delta) || delta <= 0.0 || speed <= 0.0 || maxSteps <= 0)
        {
            return 0;
        }

        _accumulator += delta * speed;
        int steps = 0;
        while (_accumulator >= FixedDt && steps < maxSteps)
        {
            bool keepGoing = step();
            _accumulator -= FixedDt;
            steps++;
            if (!keepGoing)
            {
                // 已分出胜负/到时限：本帧不再补步；累加器留着也无意义，直接清零。
                _accumulator = 0.0;
                break;
            }
        }

        return steps;
    }

    /// <summary>
    /// 无头自测用：不分帧，直接按固定步长跑到 maxSteps 或分出胜负为止。
    /// afterStep 在每一步之后调用（作战记录自测用它推进比赛计时）。
    /// </summary>
    public static int RunHeadless(BattleWorld world, int maxSteps, Action? afterStep = null)
    {
        int steps = 0;
        while (steps < maxSteps && world.Victory is null)
        {
            world.Step(FixedDt);
            afterStep?.Invoke();
            steps++;
        }

        return steps;
    }
}
