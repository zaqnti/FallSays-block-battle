using System;

namespace BallGame.Core;

/// <summary>
/// 战场矩形区域：左上角坐标 + 宽高。
/// 和 Python 版 pygame.Rect 的用法对应，但这里是纯 C# 结构，不依赖 Godot，
/// 这样测试工程（godot/tools/P2Verify）可以直接编译这些文件做规则断言。
/// </summary>
public readonly record struct RectF(double X, double Y, double Width, double Height)
{
    /// <summary>左边界 x。</summary>
    public double Left => X;

    /// <summary>上边界 y。</summary>
    public double Top => Y;

    /// <summary>右边界 x（不含）。</summary>
    public double Right => X + Width;

    /// <summary>下边界 y（不含）。</summary>
    public double Bottom => Y + Height;
}

/// <summary>
/// 随机源接口：正式游戏里用系统随机，测试里可以换成固定序列，
/// 避免“随机偏转”让断言结果时好时坏。
/// </summary>
public interface IRandomSource
{
    /// <summary>返回 [0, 1) 之间的随机小数。</summary>
    double NextDouble();
}

/// <summary>默认随机源（包装 System.Random）。</summary>
public sealed class SystemRandomSource : IRandomSource
{
    private readonly Random _random;

    /// <summary>创建随机源；传 seed 可固定序列（测试/复现用），不传就用时间种子。</summary>
    public SystemRandomSource(int? seed = null)
    {
        _random = seed.HasValue ? new Random(seed.Value) : new Random();
    }

    public double NextDouble() => _random.NextDouble();
}
