using System;
using System.IO;
using System.Text;
using BallGame.Core;

namespace BallGame.Game;

/// <summary>
/// 游戏日志：把“启动、战斗结束、赌斗场结算”这类关键事件追加写到
/// 我的文档 / BlockBattle / logs / godot_游戏日志.txt。
///
/// 设计原则：
///   · 日志写失败绝不影响游戏（任何异常都吞掉）；
///   · 日志放在游戏外的文档目录，和金币文件同一个根目录；
///   · 只记关键事件，不记每一帧（避免文件膨胀）。
/// </summary>
public static class GameLog
{
    private static readonly object Gate = new();
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>日志文件的完整路径。</summary>
    public static string LogPath =>
        Path.Combine(GameSession.DataDirectory, "logs", "godot_游戏日志.txt");

    /// <summary>追加一条带时间的日志。</summary>
    public static void Write(string message)
    {
        try
        {
            string? directory = Path.GetDirectoryName(LogPath);
            if (directory is not null)
            {
                Directory.CreateDirectory(directory);
            }

            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";
            lock (Gate)
            {
                File.AppendAllText(LogPath, line, Utf8NoBom);
            }
        }
        catch (Exception)
        {
            // 日志只是辅助，写不进去不能影响玩。
        }
    }

    /// <summary>记录一次战斗的结局。</summary>
    public static void WriteBattleEnd(VictoryResult victory)
    {
        string text = victory.IsDraw
            ? "战斗结束：平局（双方同归于尽）"
            : victory.Ball is not null
                ? $"战斗结束：散方块「{victory.Ball.Name}」获胜"
                : $"战斗结束：{victory.DisplayName} 胜利";
        Write(text);
    }
}
