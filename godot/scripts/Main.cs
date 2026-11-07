using System;
using BallGame.Core;
using BallGame.Game;
using Godot;

/// <summary>
/// 游戏根场景：负责加载数据、在「主界面 / 自定义模式 / 战斗 / 赌斗场」之间切换。
///
/// 支持三种命令行用法（给自动验收用）：
///   · --selftest              无头自测：按默认阵容模拟最多 21600 步（6 分钟物理时间），打印结果后退出 0/1；
///   · --arena-demo            赌斗场自动演示：自动押注、自动开打、跑完 3 场结算后退出 0/1；
///   · --shot 路径 [--battle|--arena|--editor]  运行 60 帧后把当前画面存成 PNG 再退出（用于截图验收）。
/// </summary>
public partial class Main : Node2D
{
    private GameSession _session = null!;
    private Control? _screen;
    private int _shotFrames = -1;
    private string _shotPath = "";

    public override void _Ready()
    {
        GD.Print("[P0] 主场景已启动");
        try
        {
            _session = GameSession.Create();
        }
        catch (Exception error)
        {
            GD.PushError("[P1] 数据加载失败：" + error.Message);
            GetTree().Quit(1);
            return;
        }

        string[] args = OS.GetCmdlineUserArgs();
        GameLog.Write($"启动游戏：金币 {_session.Coins}，命令行参数 [{string.Join(" ", args)}]");
        if (HasArg(args, "--selftest"))
        {
            RunSelfTest();
            return;
        }

        if (HasArg(args, "--arena-demo"))
        {
            ShowArena(autoPlay: true);
            return;
        }

        string? shotPath = ArgValue(args, "--shot");
        if (!string.IsNullOrEmpty(shotPath))
        {
            _shotPath = shotPath;
            _shotFrames = 0;
            if (HasArg(args, "--battle"))
            {
                if (HasArg(args, "--scroll"))
                {
                    // 截图验收：多放几块方块，验证侧边栏滚动条
                    BattleWorld demoWorld = BuildSidebarDemoWorld();
                    var battle = new BattleScreen();
                    battle.Setup(_session, autoStart: true, demoWorld);
                    battle.DebugSetSidebarScroll(240f);
                    battle.BackRequested += ShowMainMenu;
                    battle.CreateRequested += ShowEditor;
                    ShowScreen(battle);
                }
                else
                {
                    var shotWorld = _session.CreateBattleFromRoster(startImmediately: true);
                    BattleScreen battle = ShowBattle(shotWorld, autoStart: true);
                    if (HasArg(args, "--select"))
                    {
                        // 截图验收：选中 1 号方块，验证侧边栏详情里的标签行。
                        battle.DebugSelectBall("普通方块A1");
                    }
                }
            }
            else if (HasArg(args, "--arena"))
            {
                ArenaScreen arena = ShowArena();
                if (HasArg(args, "--bet"))
                {
                    arena.DebugStartPreBattle(); // 截图验收：直接进入第一场押注阶段
                }
            }
            else if (HasArg(args, "--editor"))
            {
                ShowEditor();
            }
            else
            {
                ShowMainMenu();
            }

            return;
        }

        ShowMainMenu();
    }

    private void ShowScreen(Control screen)
    {
        if (_screen is not null)
        {
            RemoveChild(_screen);
            _screen.QueueFree();
        }

        _screen = screen;
        AddChild(screen);
    }

    private void ShowMainMenu()
    {
        var menu = new MainMenu();
        menu.Setup(_session);
        menu.CustomModePressed += ShowEditor;
        menu.ArenaPressed += () => ShowArena();
        menu.QuitPressed += () => GetTree().Quit();
        ShowScreen(menu);
    }

    private void ShowEditor()
    {
        var editor = new EditorScreen();
        editor.Setup(_session);
        editor.StartBattleRequested += world => ShowBattle(world, autoStart: true);
        // 编辑器“返回”= 回到普通界面（未开始的对战预览）；“主界面”= 回主菜单，和 Python 原版一致。
        editor.BackRequested += () => ShowBattle(_session.CreateBattleFromRoster(startImmediately: false), autoStart: false);
        editor.HomeRequested += ShowMainMenu;
        ShowScreen(editor);
    }

    private BattleScreen ShowBattle(BattleWorld world, bool autoStart)
    {
        var battle = new BattleScreen();
        battle.Setup(_session, autoStart, world);
        battle.BackRequested += ShowMainMenu;
        battle.CreateRequested += ShowEditor;
        ShowScreen(battle);
        return battle;
    }

    /// <summary>截图验收专用：造一个方块很多的战场，用来检查侧边栏滚动条。</summary>
    private BattleWorld BuildSidebarDemoWorld()
    {
        BattleWorld world = _session.CreateWorld();
        string[] ids =
        {
            "block_1", "block_guard", "block_ice", "block_fire", "block_electrode",
            "block_positive", "block_negative", "bazi",
        };
        string[] teams = { "A", "B", "C", "D" };
        for (int i = 0; i < 24; i++)
        {
            string id = ids[i % ids.Length];
            string team = teams[i / 6];
            double x = 30 + (i % 6) * 120;
            double y = 70 + (i / 6) * 150;
            _session.SpawnBlock(world, id, x, y, $"{team}方{id}{i + 1}", team);
        }

        world.StartBattle();
        return world;
    }

    private ArenaScreen ShowArena(bool autoPlay = false)
    {
        var arena = new ArenaScreen { AutoPlay = autoPlay };
        arena.Setup(_session);
        arena.BackRequested += ShowMainMenu;
        if (autoPlay)
        {
            arena.DemoFinished += () => GetTree().Quit(0);
        }

        ShowScreen(arena);
        return arena;
    }

    /// <summary>截屏验收：等 60 帧让界面稳定，存 PNG 后退出。</summary>
    public override void _Process(double delta)
    {
        if (_shotFrames < 0)
        {
            return;
        }

        _shotFrames++;
        if (_shotFrames < 60)
        {
            return;
        }

        try
        {
            Image image = GetViewport().GetTexture().GetImage();
            Error error = image.SavePng(_shotPath);
            GD.Print(error == Error.Ok ? $"[SHOT] 已保存截图：{_shotPath}" : $"[SHOT] 截图保存失败：{error}");
        }
        catch (Exception error)
        {
            GD.PushError("[SHOT] 截图异常：" + error.Message);
        }

        _shotFrames = -1;
        GetTree().Quit();
    }

    /// <summary>
    /// 无头自测入口（对应 Python 版 --selftest）：数据加载 + 默认阵容完整模拟一遍，
    /// 打印方块数、模拟步数与结局，作为“Godot 版能否正常跑完一场战斗”的验收证据。
    /// </summary>
    private void RunSelfTest()
    {
        try
        {
            BattleWorld world = _session.CreateBattleFromRoster(startImmediately: true);
            int steps = 0;
            while (steps < 21600 && world.Victory is null)
            {
                world.Step(BattleWorld.FixedDt);
                steps++;
            }

            string result = world.Victory is null
                ? "未分胜负"
                : world.Victory.IsDraw ? "平局" : world.Victory.DisplayName + " 胜利";
            if (world.Victory is not null)
            {
                GameLog.WriteBattleEnd(world.Victory);
            }

            GameLog.Write($"[自测] 模拟 {steps} 步，结局 {result}");
            GD.Print(
                $"[SELFTEST] Godot 版自测通过：方块 {world.Balls.Count} 个，模拟 {steps} 步，结局 {result}，金币 {_session.Coins}");
            GetTree().Quit(0);
        }
        catch (Exception error)
        {
            GD.PushError("[SELFTEST] 失败：" + error.Message);
            GetTree().Quit(1);
        }
    }

    private static bool HasArg(string[] args, string name)
    {
        return Array.IndexOf(args, name) >= 0;
    }

    private static string? ArgValue(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
