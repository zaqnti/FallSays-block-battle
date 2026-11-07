namespace BallGame.Core;

/// <summary>
/// 一局对战的结果（P2-5 胜负判定）：赢家可能是一支队伍、一个没有阵营的散方块，
/// 或者平局（场上一个不剩）。DisplayName 是给玩家看的名字：
/// 普通队显示「A队」，隐藏电极阵营显示电极原名（例如「电极A」），散方块显示自己的名字。
/// </summary>
public sealed class VictoryResult
{
    /// <summary>获胜阵营 id（隐藏电极阵营也是阵营 id）；散方块获胜 / 平局时为 null。</summary>
    public string? Team { get; private init; }

    /// <summary>获胜的散方块；队胜 / 平局时为 null。</summary>
    public BallState? Ball { get; private init; }

    /// <summary>是否平局。</summary>
    public bool IsDraw { get; private init; }

    /// <summary>给玩家看的赢家名字。</summary>
    public string DisplayName { get; private init; } = "";

    /// <summary>一支队伍获胜。</summary>
    public static VictoryResult ForTeam(string team, string displayName) => new()
    {
        Team = team,
        DisplayName = displayName,
    };

    /// <summary>一个没有阵营的散方块获胜。</summary>
    public static VictoryResult ForBall(BallState ball) => new()
    {
        Ball = ball,
        DisplayName = ball.Name,
    };

    /// <summary>平局（场上一个不剩）。</summary>
    public static VictoryResult Draw() => new()
    {
        IsDraw = true,
        DisplayName = "平局",
    };
}
