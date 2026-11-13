using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BallGame.Core;

/// <summary>
/// 作战记录（对应 Python 版主程序.py 的 battle_record_* 系列函数）。
///
/// 数据流：
///   · 比赛开始那一刻调用 <see cref="Begin"/>：抓一份“参战方块 + 初始属性”快照，计时归零；
///   · 战斗过程中，掉血（DamageSystem）、碰撞（BattleWorld）、死亡（BattleWorld）、
///     绳子连接/断开（RopeSystem）等地方调用 <see cref="Event"/> / <see cref="HpChanged"/>，
///     把所有事件先攒在内存里（没按按钮也要攒着，按按钮时才能补写“比赛开始以来”）；
///   · 玩家按下“记录本次作战”时才调用 <see cref="StartRecording"/> 真正建 .md 文件：
///     先把内存里的事件一次性补写进去，之后新事件实时追加；
///   · 玩家再按按钮变成“标记当前时刻”：调用 <see cref="Mark"/> 插入“第 x 次标记”；
///   · 整局重置 / 程序退出 / 运行出错 / 新的一场比赛开始时调用 <see cref="End"/> 收尾。
///
/// 记录文件格式按仓库根目录的“日志规范.md”第六节（作战记录）实现：
///   文件头 → “## 参战方块与初始属性” → “## 作战过程”（每行 "- `分:秒.百分秒` 一句话"）
///   → 结尾 “（作战记录到此结束：原因）”。
/// </summary>
public static class BattleRecorder
{
    /// <summary>一个参战方块的初始属性快照（比赛开始时抄一份，之后不再变）。</summary>
    public sealed class RosterInfo
    {
        public string Name = "";
        public string BlockId = "";
        public string TeamText = "无阵营";
        public double Hp;
        public double MaxHp;
        public double Attack;
        public double Defense;
        public double Speed;
        public double Mass;
        public double Price;
        public string HitboxText = "";
        public double X;
        public double Y;
        public string SkillText = "无";
        public string EffectText = "无";
    }

    /// <summary>现在有没有一场“正在记录”的战斗（True = 面板上该出现“记录本次作战”按钮）。</summary>
    public static bool HasBattle { get; private set; }

    /// <summary>玩家是否已经按下“记录本次作战”（True = 按钮现在显示“标记当前时刻”）。</summary>
    public static bool IsWriting => _writer is not null;

    /// <summary>比赛计时（秒）：暂停时不走，只在战斗推进时由 Tick 增加。</summary>
    public static double Clock { get; private set; }

    /// <summary>玩家已经按了几次“标记当前时刻”。</summary>
    public static int MarkCount { get; private set; }

    /// <summary>已经创建成功的作战记录文件路径（没创建时为空串）。</summary>
    public static string FilePath { get; private set; } = "";

    /// <summary>最近一次写文件失败的原因（给界面提示用）。</summary>
    public static string LastError { get; private set; } = "";

    private static DateTime _battleStart;
    private static int? _seed;
    private static readonly List<string> Lines = new();
    private static readonly List<RosterInfo> Roster = new();
    private static StreamWriter? _writer;

    /// <summary>
    /// 比赛开始：清掉上一场的记录、抓一份参战方块快照、计时归零。
    /// seed 是本局随机种子（可空：老调用方/没接种子的场景仍能正常记录），有值时写进记录头。
    /// 如果上一场还在写文件，先按“新的一场比赛开始了”正常收尾（防止旧文件一直不关）。
    /// </summary>
    public static void Begin(IReadOnlyList<RosterInfo> roster, int? seed = null)
    {
        if (IsWriting)
        {
            End("新的一场比赛开始了");
        }

        HasBattle = true;
        _battleStart = DateTime.Now;
        _seed = seed;
        Clock = 0.0;
        MarkCount = 0;
        Lines.Clear();
        Roster.Clear();
        Roster.AddRange(roster);
        Event($"**比赛开始**：{roster.Count} 个方块获得初速度，开始运动。");
    }

    /// <summary>比赛计时往前走一点（主循环每推进一个物理步调用一次；暂停时不调用）。</summary>
    public static void Tick(double dt)
    {
        if (HasBattle)
        {
            Clock += dt;
        }
    }

    /// <summary>记一条作战记录（自动盖上比赛计时；没开始记录时只攒在内存里）。</summary>
    public static void Event(string text)
    {
        if (!HasBattle)
        {
            return;
        }

        string line = $"- `{FormatTime(Clock)}` {text}";
        if (_writer is not null)
        {
            if (TryWriteLine(line))
            {
                return;
            }
        }

        Lines.Add(line);
    }

    /// <summary>
    /// 记一条“生命变化”（正数是回血、负数是掉血），并写明原因。
    /// 调用处要先存一份变化前的生命值（DamageSystem 里是 hpBefore）。
    /// </summary>
    public static void HpChanged(BallState ball, double hpBefore, string reason)
    {
        if (!HasBattle)
        {
            return;
        }

        double delta = ball.Hp - hpBefore;
        if (Math.Abs(delta) < 0.05)
        {
            return;
        }

        string sign = delta > 0 ? "+" : "-";
        Event($"{ball.Name} 生命 {sign}{Number(Math.Abs(delta))}（现在 {Number(ball.Hp)}/{Number(ball.MaxHp)}），原因：{reason}");
    }

    /// <summary>
    /// 按下“标记当前时刻”：在当前时间位置插入一条“第 x 次标记”，返回这是第几次（0 = 没在打仗）。
    /// </summary>
    public static int Mark()
    {
        if (!HasBattle)
        {
            return 0;
        }

        MarkCount += 1;
        Event($"**【第 {MarkCount} 次标记】**（玩家在此刻点了“标记当前时刻”）");
        return MarkCount;
    }

    /// <summary>
    /// 按下“记录本次作战”：新建一份 .md 作战记录，把“比赛开始到现在”攒下的事件补写进去，
    /// 之后切换到“边打边记”模式。
    ///
    /// 返回：(是否成功, 成功时是文件路径 / 失败时是给玩家看的中文原因)。
    /// </summary>
    public static (bool Success, string Message) StartRecording(string directory)
    {
        if (!HasBattle)
        {
            return (false, "现在还没有开始战斗");
        }

        string path;
        try
        {
            Directory.CreateDirectory(directory);
            // 文件名 = 按下按钮的时间，精确到分钟；同一分钟第二次记自动加 _2、_3，绝不覆盖旧文件。
            string baseName = DateTime.Now.ToString("yyyy-MM-dd_HH-mm", CultureInfo.InvariantCulture);
            string name = baseName + ".md";
            int index = 2;
            while (File.Exists(Path.Combine(directory, name)))
            {
                name = baseName + "_" + index.ToString(CultureInfo.InvariantCulture) + ".md";
                index += 1;
            }

            path = Path.Combine(directory, name);
            _writer = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
            {
                AutoFlush = true,
            };
        }
        catch (Exception error)
        {
            _writer = null;
            return (false, "原因：" + error.Message);
        }

        // 文件头 + 参战方块 + “## 作战过程”标题：全部写不进去就算这次失败，不假装成功。
        try
        {
            _writer.Write(BuildHeader());
        }
        catch (Exception error)
        {
            LastError = error.Message;
            CloseWriter();
            return (false, "原因：文件写入失败（磁盘空间不足或没有权限）");
        }

        FilePath = path;

        // 把“比赛开始以来”攒下的行一次性补写进去；中途失败就保留没写进去的部分，下次再试。
        for (int i = 0; i < Lines.Count; i++)
        {
            if (TryWriteLine(Lines[i]))
            {
                continue;
            }

            Lines.RemoveRange(0, i);
            return (true, path);
        }

        Lines.Clear();
        return (true, path);
    }

    /// <summary>
    /// 结束本场战斗的记录：文件已创建时写一句“记录到此结束”再关闭，然后清掉本场状态。
    /// 参数 reason 是收尾原因（整局重置 / 程序退出 / 运行出错退出 / 新的一场比赛开始了）。
    /// </summary>
    public static void End(string reason)
    {
        if (_writer is not null)
        {
            TryWriteLine("");
            TryWriteLine($"- （作战记录到此结束：{reason}）");
            CloseWriter();
        }

        HasBattle = false;
        Clock = 0.0;
        MarkCount = 0;
        _seed = null;
        Lines.Clear();
        Roster.Clear();
        FilePath = "";
    }

    /// <summary>数字写法：整数就不带小数点，有小数就保留一位（记录里好看、好读）。</summary>
    public static string Number(double value)
    {
        if (Math.Abs(value - Math.Round(value)) < 0.05)
        {
            return Math.Round(value).ToString("0", CultureInfo.InvariantCulture);
        }

        return value.ToString("0.0", CultureInfo.InvariantCulture);
    }

    /// <summary>比赛计时格式：分:秒.百分秒（例：01:23.45），与 Python 版 format_battle_time 一致。</summary>
    public static string FormatTime(double seconds)
    {
        int minutes = (int)(seconds / 60.0);
        double rest = seconds - minutes * 60.0;
        return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00.00}", minutes, rest);
    }

    /// <summary>给“参战方块”里的队伍一栏写中文（例：“A 队” / “无阵营” / “隐藏电极阵营（电极A）”）。</summary>
    public static string TeamText(BallState ball)
    {
        if (ball.Team is null)
        {
            return "无阵营";
        }

        if (ball.Team is "A" or "B" or "C" or "D")
        {
            return ball.Team + " 队";
        }

        return "隐藏电极阵营（" + (ball.ElectrodeFactionName ?? ball.Team) + "）";
    }

    private static string BuildHeader()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# 作战记录");
        sb.AppendLine();
        sb.AppendLine($"- 记录建立时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}（玩家按下“记录本次作战”的时刻）");
        sb.AppendLine($"- 战斗开始时间：{_battleStart:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"- 参战方块：{Roster.Count} 个");
        if (_seed.HasValue)
        {
            sb.AppendLine($"- 随机种子：{_seed.Value}（同一份阵容 + 同一种子可复现本场）");
        }
        sb.AppendLine("- 说明：下面“作战过程”里，按下按钮之前的部分是按比赛开始以来的记录补写的，之后是实时追加的；每行开头是比赛计时（分:秒.百分秒）。");
        sb.AppendLine();
        sb.AppendLine("## 参战方块与初始属性");
        sb.AppendLine();
        for (int i = 0; i < Roster.Count; i++)
        {
            RosterInfo info = Roster[i];
            sb.AppendLine($"### {i + 1} 号 · {info.Name}");
            sb.AppendLine();
            sb.AppendLine($"- 图鉴：`{info.BlockId}`");
            sb.AppendLine($"- 队伍：{info.TeamText}");
            sb.AppendLine($"- 初始生命：{Number(info.Hp)}/{Number(info.MaxHp)}");
            sb.AppendLine($"- 攻击力：{Number(info.Attack)}");
            sb.AppendLine($"- 防御：{Number(info.Defense)}");
            sb.AppendLine($"- 速度：{Number(info.Speed)} 像素/秒");
            sb.AppendLine($"- 质量：{Number(info.Mass)}");
            sb.AppendLine($"- 价格：{Number(info.Price)}");
            sb.AppendLine($"- 碰撞箱：{info.HitboxText}");
            sb.AppendLine($"- 初始位置：({Number(info.X)}, {Number(info.Y)})");
            sb.AppendLine($"- 技能：{info.SkillText}");
            sb.AppendLine($"- 特殊效果：{info.EffectText}");
            sb.AppendLine();
        }

        sb.AppendLine("## 作战过程");
        sb.AppendLine();
        return sb.ToString();
    }

    /// <summary>写一行到文件：成功返回 true；失败（磁盘满 / 没权限 / 文件被占用）关闭文件并记下原因。</summary>
    private static bool TryWriteLine(string line)
    {
        if (_writer is null)
        {
            return false;
        }

        try
        {
            _writer.WriteLine(line);
            return true;
        }
        catch (Exception error)
        {
            LastError = error.Message;
            CloseWriter();
            return false;
        }
    }

    private static void CloseWriter()
    {
        if (_writer is null)
        {
            return;
        }

        try
        {
            _writer.Dispose();
        }
        catch
        {
            // 关闭失败不影响游戏继续；记录已经没救了，下次新开一场会重新建文件。
        }

        _writer = null;
    }
}
