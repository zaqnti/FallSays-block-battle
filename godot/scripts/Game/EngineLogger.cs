using System;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 把 Godot 引擎自己的错误/警告流接进游戏运行日志（GameLog）。
///
/// 以前只兜住了 C# 代码里的异常（Main.cs 的 UnhandledException），
/// 引擎层报错（资源加载失败、节点/渲染报错等）只会出现在控制台，玩家双击启动后看不到。
/// 现在通过 OS.AddLogger 注册一个 Logger，把引擎错误追加到同一份 godot_游戏日志.txt。
/// </summary>
public partial class EngineLogger : Logger
{
    private static EngineLogger? _instance;

    /// <summary>注册引擎日志接收器；重复调用只生效一次。</summary>
    public static void Install()
    {
        if (_instance is not null)
        {
            return;
        }

        _instance = new EngineLogger();
        OS.AddLogger(_instance);
    }

    /// <summary>引擎错误（含脚本错误、资源加载失败等）。</summary>
    public override void _LogError(
        string function,
        string file,
        int line,
        string code,
        string rationale,
        bool editorNotify,
        int errorType,
        Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
    {
        string location = string.IsNullOrEmpty(file) ? "" : $"{file}:{line} ";
        string detail = string.IsNullOrEmpty(code) ? rationale : $"{rationale}（{code}）";
        GameLog.Write($"[引擎错误] {location}{function}：{detail}");
    }

    /// <summary>引擎普通消息/警告；只记 error=true 的，避免把正常打印刷进日志。</summary>
    public override void _LogMessage(string message, bool error)
    {
        if (error)
        {
            GameLog.Write("[引擎] " + message);
        }
    }
}
