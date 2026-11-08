using System;
using System.IO;
using System.Text;
using BallGame.Core;

namespace BallGame.Game;

/// <summary>
/// 游戏日志：把“启动、战斗结束、赌斗场结算、异常”这类关键事件追加写到
/// 我的文档 / BlockBattle / logs / godot_游戏日志.txt。
///
/// 设计原则：
///   · 日志写失败绝不影响游戏（任何异常都吞掉）；
///   · 日志放在游戏外的文档目录，和金币文件同一个根目录；
///   · 只记关键事件，不记每一帧（避免文件膨胀）；
///   · 文件超过 2MB 时自动改名备份，最多保留 5 份旧日志，避免无限变大。
/// </summary>
public static class GameLog
{
    private const long MaxLogBytes = 2L * 1024L * 1024L;
    private const int MaxLogBackups = 5;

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
                RotateIfNeeded();
                File.AppendAllText(LogPath, line, Utf8NoBom);
            }
        }
        catch (Exception)
        {
            // 日志只是辅助，写不进去不能影响玩。
        }
    }

    /// <summary>记录一次异常（含类型、消息、调用栈），用于排查游戏出错。</summary>
    public static void WriteException(string context, Exception? error)
    {
        if (error is null)
        {
            Write($"{context}：未知异常");
            return;
        }

        Write($"{context}：{error.GetType().Name}：{error.Message}");
        if (!string.IsNullOrWhiteSpace(error.StackTrace))
        {
            Write("调用栈：" + Environment.NewLine + error.StackTrace.Trim());
        }

        Exception? inner = error.InnerException;
        int depth = 0;
        while (inner is not null && depth < 3)
        {
            Write($"内部异常（第 {depth + 1} 层）：{inner.GetType().Name}：{inner.Message}");
            inner = inner.InnerException;
            depth++;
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

    /// <summary>日志文件过大时改名备份，并清理过旧的备份文件。</summary>
    private static void RotateIfNeeded()
    {
        try
        {
            var logFile = new FileInfo(LogPath);
            string? directory = Path.GetDirectoryName(LogPath);
            if (!logFile.Exists || directory is null || logFile.Length < MaxLogBytes)
            {
                return;
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string backup = Path.Combine(directory, $"godot_游戏日志_{stamp}.txt");
            int suffix = 1;
            while (File.Exists(backup))
            {
                backup = Path.Combine(directory, $"godot_游戏日志_{stamp}_{suffix}.txt");
                suffix++;
            }

            File.Move(LogPath, backup);
            CleanOldBackups(directory);
        }
        catch (Exception)
        {
            // 备份失败不影响继续写当前日志。
        }
    }

    private static void CleanOldBackups(string directory)
    {
        try
        {
            string[] backups = Directory.GetFiles(directory, "godot_游戏日志_*.txt");
            Array.Sort(backups, StringComparer.Ordinal);
            int removeCount = backups.Length - MaxLogBackups;
            for (int i = 0; i < removeCount; i++)
            {
                File.Delete(backups[i]);
            }
        }
        catch (Exception)
        {
            // 清理失败不影响游戏。
        }
    }
}
