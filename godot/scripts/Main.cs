using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BallGame.Core;
using BallGame.Game;
using Godot;

/// <summary>
/// 游戏根场景：负责加载数据、在「主界面 / 自定义模式 / 战斗 / 赌斗场入场 / 赌斗场对战」之间切换。
///
/// 界面外观写在各自的 .tscn 场景文件里（编辑器打开 scenes/ 目录即可预览）：
///   · scenes/MainMenu.tscn    主界面（主菜单）
///   · scenes/Creators.tscn    创作者页（四板块名单 + 详情弹窗）
///   · scenes/CustomMode.tscn  自定义模式（编辑阵型）
///   · scenes/ArenaEntry.tscn  赌斗场入场（选初级场）
/// 战斗界面（BattleScreen）与赌斗场对战界面（ArenaScreen）仍是代码绘制，没有独立场景文件。
/// 本类只做“场景实例化 + 连事件”，避免把界面长相当成代码写死。
///
/// 支持以下命令行用法（给自动验收用）：
///   · --selftest              无头自测：按默认阵容模拟最多 21600 步（6 分钟物理时间），打印结果后退出 0/1；
///   · --arena-demo            赌斗场自动演示：自动进入初级场、自动押注、跑完 3 场结算后退出 0/1；
///   · --editor-demo           无头自测编辑器名单（增删改、默认绳子一致性）后退出 0/1；
///   · --shot 路径 [--battle|--arena|--editor|--creators]  运行 60 帧后把当前画面存成 PNG 再退出（用于截图验收）；
///     --battle 加 --preview 截“未开始的对战预览”，加 --scroll / --status / --select 截对应场景；
///     --arena 截赌斗场入场页，加 --ready 截“点过初级场之后的平台页”，加 --bet 直接截第 1 场押注阶段；
///     --creators 截创作者页；
///   · --seed 整数             给本次运行指定随机种子（可与上面任一模式组合，用于复现/固定截图）。
/// </summary>
public partial class Main : Node2D
{
    private GameSession _session = null!;
    private ScreenStack _screens = null!;
    private int _shotFrames = -1;
    private string _shotPath = "";
    private bool _shotExpandSidebar;

    public override void _Ready()
    {
        GD.Print("[P0] 主场景已启动");
        _screens = new ScreenStack(this);
        // 把引擎自己的错误流接进运行日志（玩家双击启动时也能在日志里看到引擎报错）。
        EngineLogger.Install();
        // 接触事件由核心发出，这里订阅一次：把事件渲染成作战记录文字。
        BattleLogRenderer.Install();
        string[] args = OS.GetCmdlineUserArgs();
        // --seed：指定随机种子，给自测/截图/复现用；不传则各处自己随机生成。
        int? seed = null;
        string? seedText = ArgValue(args, "--seed");
        if (seedText is not null)
        {
            if (int.TryParse(seedText, out int parsedSeed))
            {
                seed = parsedSeed;
            }
            else
            {
                GD.PushError($"[SEED] --seed 需要一个整数，收到：{seedText}");
                GameLog.Write($"[启动] 命令行 --seed 参数无效：{seedText}");
                GetTree().Quit(2);
                return;
            }
        }
        // 程序异常退出时把作战记录收个尾，并把异常写进运行日志，方便排查。
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            BattleRecorder.End("运行出错退出");
            GameLog.WriteException("程序运行出错（未捕获异常）", e.ExceptionObject as Exception);
        };
        try
        {
            _session = GameSession.Create();
        }
        catch (Exception error)
        {
            GD.PushError("[P1] 数据加载失败：" + error.Message);
            GameLog.WriteException("启动失败（游戏数据加载出错）", error);
            // 无头验收模式直接退出（脚本看退出码）；正常双击启动则显示中文错误界面，避免“一闪就没”。
            if (HasArg(args, "--selftest") || HasArg(args, "--arena-demo") || HasArg(args, "--editor-demo") || ArgValue(args, "--shot") is not null)
            {
                GetTree().Quit(1);
                return;
            }

            var errorScreen = new ConfigErrorScreen(error.Message);
            _screens.Show(errorScreen);
            return;
        }

        GameLog.Write($"启动游戏：金币 {_session.Coins}，随机种子 {(seed.HasValue ? seed.Value.ToString() : "（随机）")}，命令行参数 [{string.Join(" ", args)}]");
        if (HasArg(args, "--selftest"))
        {
            RunSelfTest(seed);
            return;
        }

        if (HasArg(args, "--arena-demo"))
        {
            ShowArenaEntry(autoPlay: true, seed);
            return;
        }

        if (HasArg(args, "--editor-demo"))
        {
            RunEditorDemo();
            return;
        }

        string? shotPath = ArgValue(args, "--shot");
        if (!string.IsNullOrEmpty(shotPath))
        {
            // 截图时把帧率固定到 60：截图等 60 帧，真实帧率不稳会让布局/动画停在不同位置。
            Engine.MaxFps = 60;
            GameLog.Write("[SHOT] 截图模式：帧率固定 60");
            _shotPath = shotPath;
            _shotFrames = 0;
            _shotExpandSidebar = HasArg(args, "--expand");
            if (HasArg(args, "--errscreen-demo"))
            {
                // 截图验收：用示例错误展示配置错误屏，不需要真的弄坏配置文件。
                ShowScreen(new ConfigErrorScreen(
                    "技能 / 特殊效果配置有问题：\n"
                    + "- 技能 fire 的触发条件未知：on_xxx\n"
                    + "- 状态 frozen 缺少 polarity 字段\n"
                    + "- 特殊效果 substitute 的 template 未知：zzz"));
                return;
            }

            if (HasArg(args, "--battle"))
            {
                if (HasArg(args, "--preview"))
                {
                    // 截图验收：“自定义模式 → 编辑器返回”的未开始对战预览（此时暂停按钮应为灰色不可点）。
                    ShowBattle(_session.CreateBattleFromRoster(startImmediately: false), autoStart: false);
                }
                else if (HasArg(args, "--scroll"))
                {
                    // 截图验收：多放几块方块，验证侧边栏滚动条
                    BattleWorld demoWorld = BuildSidebarDemoWorld(seed);
                    var battle = new BattleScreen();
                    battle.Setup(_session, autoStart: true, demoWorld);
                    battle.DebugSetSidebarScroll(240f);
                    battle.BackRequested += ShowMainMenu;
                    battle.CreateRequested += () => ShowEditor();
                    ShowScreen(battle);
                }
                else
                {
                    BattleWorld shotWorld;
                    if (HasArg(args, "--status"))
                    {
                        // 截图验收：用一个干净的小战场，检查冰冻 / 冰减速 / 烈焰升级的变色与变体贴图。
                        shotWorld = _session.CreateWorld(seed);
                        _session.SpawnBlock(shotWorld, "block_1", 80, 140, "冰测普通", "A");
                        _session.SpawnBlock(shotWorld, "block_guard", 260, 140, "冰测护盾", "A");
                        _session.SpawnBlock(shotWorld, "block_ice", 440, 140, "冰测冰块", "B");
                        _session.SpawnBlock(shotWorld, "block_fire", 620, 140, "冰测火焰", "B");
                        _session.SpawnBlock(shotWorld, "block_1", 80, 360, "冰测普通2", "B");
                        _session.SpawnBlock(shotWorld, "block_guard", 260, 360, "冰测护盾2", "B");
                        _session.SpawnBlock(shotWorld, "block_fire", 440, 360, "火测火焰2", "A");
                        _session.SpawnBlock(shotWorld, "block_1", 620, 360, "冰测普通3", "A");
                        int index = 0;
                        foreach (BallState ball in shotWorld.Balls)
                        {
                            index++;
                            if (index == 1)
                            {
                                ball.Frozen = true;
                            }
                            else if (index == 2)
                            {
                                ball.IceSlowed = true;
                            }
                            else if (index == 4)
                            {
                                ball.FlameUpgradeLevel = 2;
                            }
                            else if (index == 7)
                            {
                                ball.FlameUpgradeLevel = 1;
                            }
                        }

                        shotWorld.StartBattle();
                    }
                    else
                    {
                        shotWorld = _session.CreateBattleFromRoster(startImmediately: true, seed);
                    }
                    BattleScreen battle = ShowBattle(shotWorld, autoStart: true);
                    if (HasArg(args, "--select"))
                    {
                        // 截图验收：选中 1 号方块，验证侧边栏详情里的标签行。
                        if (_shotExpandSidebar && HasArg(args, "--status"))
                        {
                            // 带 --expand 时改选有技能的冰块，方便截图验证“点名字展开说明框”。
                            battle.DebugSelectBall("冰测冰块");
                        }
                        else
                        {
                            battle.DebugSelectBall("普通方块A1");
                        }
                    }
                }
            }
            else if (HasArg(args, "--arena"))
            {
                if (HasArg(args, "--bet"))
                {
                    // 截图验收：直接跳过入场页，截第 1 场的押注阶段。
                    ShowArenaScreen(seed: seed);
                }
                else
                {
                    ArenaEntry entry = ShowArenaEntry(seed: seed);
                    if (HasArg(args, "--ready"))
                    {
                        // 截图验收：直接显示点过「初级场」之后的平台页。
                        entry.DebugShowReadyPage();
                    }
                }
            }
            else if (HasArg(args, "--editor"))
            {
                EditorScreen editor = ShowEditor();
                if (HasArg(args, "--rope"))
                {
                    // 截图验收：直接进入绳子编辑器（--connect 再顺手选中第一种绳子，截“连接中”状态；
                    // --rope-pick 再假装点过第 1 个方块，检查绿色选中框和第 2 个方块的提示）。
                    editor.DebugShowRopeMode(HasArg(args, "--connect"));
                    if (HasArg(args, "--rope-pick"))
                    {
                        editor.DebugPickFirstRopeBall();
                    }
                }
            }
            else if (HasArg(args, "--creators"))
            {
                // 截图验收：创作者页骨架（名单内容由 creators.json 决定）。
                ShowCreators();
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
        _screens.Show(screen);
    }

    /// <summary>
    /// 各界面所在的 .tscn 场景文件（界面外观都写在场景里，编辑器打开即可预览）。
    /// 战斗界面和赌斗场对战界面仍是代码绘制，暂不在此列。
    /// </summary>
    private const string MainMenuScene = "res://scenes/MainMenu.tscn";

    private const string CreatorsScene = "res://scenes/Creators.tscn";

    private const string ArenaEntryScene = "res://scenes/ArenaEntry.tscn";

    private const string CustomModeScene = "res://scenes/CustomMode.tscn";

    /// <summary>从 .tscn 场景实例化一个界面（界面本体 = 场景，脚本只做数据填充与事件转发）。</summary>
    private static T LoadScreen<T>(string scenePath)
        where T : Node
    {
        PackedScene scene = GD.Load<PackedScene>(scenePath);
        return scene.Instantiate<T>();
    }

    private void ShowMainMenu()
    {
        // 战斗/编辑器画面回主界面时不要销毁：先冻结藏在一边，再点“自定义模式”能回到原来的界面继续
        // （与 Python 原版一致：主界面只是盖在上面，整局进度冻结保留）。
        if (_screens.Current is BattleScreen or EditorScreen)
        {
            _screens.DiscardPaused();
            _screens.FreezeCurrent();
        }

        MainMenu menu = LoadScreen<MainMenu>(MainMenuScene);
        menu.Setup(_session);
        menu.CustomModePressed += ShowCustomMode;
        menu.ArenaPressed += () => ShowArenaEntry();
        menu.CreatorsPressed += () => ShowCreators();
        menu.QuitPressed += QuitGame;
        ShowScreen(menu);
    }

    /// <summary>
    /// 创作者页：四板块名单 + 点击名字弹详情。
    /// 这里不调用 DiscardPaused：从主界面顺路看创作者页时，之前冻结的对局还要能恢复。
    /// </summary>
    private CreatorsScreen ShowCreators()
    {
        CreatorsScreen creators = LoadScreen<CreatorsScreen>(CreatorsScene);
        creators.BackRequested += ShowMainMenu;
        ShowScreen(creators);
        return creators;
    }

    /// <summary>点“自定义模式”：有冻结着的战斗/编辑器就原样恢复，否则新开编辑器。</summary>
    private void ShowCustomMode()
    {
        if (_screens.ResumePaused())
        {
            return;
        }

        ShowEditor();
    }

    private EditorScreen ShowEditor()
    {
        _screens.DiscardPaused();
        EditorScreen editor = LoadScreen<EditorScreen>(CustomModeScene);
        editor.Setup(_session);
        editor.StartBattleRequested += world => ShowBattle(world, autoStart: true);
        // 编辑器“返回”= 回到普通界面（未开始的对战预览）；“主界面”= 回主菜单，和 Python 原版一致。
        editor.BackRequested += () => ShowBattle(_session.CreateBattleFromRoster(startImmediately: false), autoStart: false);
        editor.HomeRequested += ShowMainMenu;
        ShowScreen(editor);
        return editor;
    }

    private BattleScreen ShowBattle(BattleWorld world, bool autoStart)
    {
        var battle = new BattleScreen();
        battle.Setup(_session, autoStart, world);
        battle.BackRequested += ShowMainMenu;
        battle.CreateRequested += () => ShowEditor();
        ShowScreen(battle);
        return battle;
    }

    /// <summary>截图验收专用：造一个方块很多的战场，用来检查侧边栏滚动条。</summary>
    private BattleWorld BuildSidebarDemoWorld(int? seed = null)
    {
        BattleWorld world = _session.CreateWorld(seed);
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

    /// <summary>
    /// 赌斗场入场界面（独立场景 scenes/ArenaEntry.tscn）：渐变页 + 竖排「初级场」+ 平台页「开始赌斗」。
    /// 点「开始赌斗」后创建对战界面并直接开始第 1 场。
    /// </summary>
    private ArenaEntry ShowArenaEntry(bool autoPlay = false, int? seed = null)
    {
        _screens.DiscardPaused();
        ArenaEntry entry = LoadScreen<ArenaEntry>(ArenaEntryScene);
        entry.Setup(_session);
        entry.AutoPlay = autoPlay;
        entry.StartRequested += () => ShowArenaScreen(autoPlay, seed);
        entry.BackRequested += ShowMainMenu;
        ShowScreen(entry);
        return entry;
    }

    private ArenaScreen ShowArenaScreen(bool autoPlay = false, int? seed = null)
    {
        _screens.DiscardPaused();
        var arena = new ArenaScreen { AutoPlay = autoPlay, Seed = seed };
        arena.Setup(_session);
        // 结算后点「返回」：回到赌斗场入场页（不是主界面）。
        arena.EntryRequested += () => ShowArenaEntry(autoPlay, seed);
        // 中途退出（或结算后按 ESC）：回游戏主界面；退出前的押金结算已在 ArenaScreen 里完成。
        arena.ExitRequested += ShowMainMenu;
        if (autoPlay)
        {
            arena.DemoFinished += () => GetTree().Quit(0);
        }

        ShowScreen(arena);
        return arena;
    }

    /// <summary>退出游戏前统一给作战记录收尾（菜单按钮、ESC、窗口关闭都走这里/或 _ExitTree）。</summary>
    private void QuitGame()
    {
        BattleRecorder.End("程序退出");
        GetTree().Quit();
    }

    /// <summary>对战/编辑器界面按 ESC 退出游戏（Python 原版主循环里 ESC 就是退出）。</summary>
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && key.Keycode == Key.Escape
            && _screens.Current is BattleScreen or EditorScreen)
        {
            QuitGame();
        }
    }

    /// <summary>截屏验收：等 60 帧让界面稳定，存 PNG 后退出。</summary>
    public override void _Process(double delta)
    {
        if (_shotFrames < 0)
        {
            return;
        }

        _shotFrames++;
        if (_shotExpandSidebar && _shotFrames == 30 && _screens.Current is BattleScreen expandBattle)
        {
            // 截图验收：等侧栏画过一帧、记录下可点矩形后，模拟点一下第一个可展开条目。
            expandBattle.DebugClickFirstSidebarDetail();
        }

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

    /// <summary>窗口关闭 / 退出游戏时统一给作战记录收尾（包括没走“退出游戏”按钮的情况）。</summary>
    public override void _ExitTree()
    {
        BattleRecorder.End("程序退出");
    }

    /// <summary>
    /// 无头自测入口（对应 Python 版 --selftest）：数据加载 + 默认阵容完整模拟一遍，
    /// 打印方块数、模拟步数与结局，作为“Godot 版能否正常跑完一场战斗”的验收证据。
    /// </summary>
    private void RunSelfTest(int? seed)
    {
        try
        {
            BattleWorld world = _session.CreateBattleFromRoster(startImmediately: true, seed);
            int steps = BattleDriver.RunHeadless(world, 21600);

            string result = world.Victory is null
                ? "未分胜负"
                : world.Victory.IsDraw ? "平局" : world.Victory.DisplayName + " 胜利";
            if (world.Victory is not null)
            {
                GameLog.WriteBattleEnd(world.Victory);
            }

            bool recordOk = RunRecordSelfTest(world.Seed);
            bool stallOk = RunStallSelfTest(seed, out string stallDetail);
            bool arenaOk = _session.SelfTestArenaLayouts(out string arenaDetail);
            bool substituteOk = RunSubstituteSelfTest(seed);
            GameLog.Write($"[自测] 种子 {world.Seed}，模拟 {steps} 步，结局 {result}，作战记录 {recordOk}，防僵持 {stallOk}，赌斗场阵容 {arenaOk}，替身 {substituteOk}");
            GD.Print(
                $"[SELFTEST] Godot 版自测通过：随机种子 {world.Seed}，方块 {world.Balls.Count} 个，模拟 {steps} 步，结局 {result}，作战记录 = {recordOk}，防僵持 = {stallOk}（{stallDetail}），赌斗场阵容 = {arenaOk}（{arenaDetail}），替身 = {substituteOk}，金币 {_session.Coins}");
            GetTree().Quit(recordOk && stallOk && arenaOk && substituteOk ? 0 : 1);
        }
        catch (Exception error)
        {
            GD.PushError("[SELFTEST] 失败：" + error.Message);
            GetTree().Quit(1);
        }
    }

    /// <summary>
    /// 替身机制自测（无头，走真实的 world.Step 战斗循环，不直接调内部方法）：
    /// 场景 1：摆一个「冰与火之歌」，把它打倒 → 确认本体退场、场上换成 2 个替身；
    /// 然后空跑 30 秒（替身互相同队不互伤）→ 确认本体在替身中点满血复活、替身退场。
    /// 场景 2：再开一局，替身召唤出来后直接把 2 个替身打死 → 确认本体真正死亡。
    /// 场景 3：复活之后再把它打死 → 确认能第二次退场召唤替身（反复触发不限次数）。
    /// </summary>
    private bool RunSubstituteSelfTest(int? seed)
    {
        try
        {
            // 场景 1：替身全部存活到 30 秒 → 本体复活。
            BattleWorld reviveWorld = _session.CreateWorld(seed);
            _session.SpawnBlock(reviveWorld, "ice_fire_song", 300, 300, "冰与火之歌", "A");
            reviveWorld.StartBattle();
            BallState song = reviveWorld.Balls[0];
            DamageSystem.ApplyDamageToBall(reviveWorld, song, 9999.0, new DamageContext());
            reviveWorld.Step(BattleWorld.FixedDt);
            bool retired = !reviveWorld.Balls.Contains(song) && reviveWorld.Substitutions.Count == 1;
            List<BallState> stands = retired
                ? new List<BallState>(reviveWorld.Substitutions[0].Stands)
                : new List<BallState>();
            bool summonOk = retired
                            && stands.Count == 2
                            && stands[0].Name == "冰与火之歌·冰"
                            && stands[0].Id == "block_ice"
                            && stands[1].Name == "冰与火之歌·火"
                            && stands[1].Id == "block_fire";
            // 空跑 30.1 秒；替身是同队，撞在一起只弹开/互叠烧伤，不会互相打死。
            for (int i = 0; i < 1810 && reviveWorld.Substitutions.Count > 0; i++)
            {
                reviveWorld.Step(BattleWorld.FixedDt);
            }

            // 复活位置 = 判定那一刻所有替身中心的中点；替身退场后坐标不再变，可以直接拿来对拍。
            double midX = summonOk ? (stands[0].CenterX + stands[1].CenterX) / 2.0 : 0.0;
            double midY = summonOk ? (stands[0].CenterY + stands[1].CenterY) / 2.0 : 0.0;
            bool reviveOk = summonOk
                            && reviveWorld.Substitutions.Count == 0
                            && reviveWorld.Balls.Contains(song)
                            && Math.Abs(song.Hp - song.MaxHp) < 1e-6
                            && Math.Abs(song.CenterX - midX) < 1e-6
                            && Math.Abs(song.CenterY - midY) < 1e-6
                            && !reviveWorld.Balls.Contains(stands[0])
                            && !reviveWorld.Balls.Contains(stands[1]);

            // 场景 2：替身全部死亡 → 本体真正死亡。
            BattleWorld deathWorld = _session.CreateWorld(seed);
            _session.SpawnBlock(deathWorld, "ice_fire_song", 300, 300, "冰与火之歌", "A");
            deathWorld.StartBattle();
            BallState doomed = deathWorld.Balls[0];
            DamageSystem.ApplyDamageToBall(deathWorld, doomed, 9999.0, new DamageContext());
            deathWorld.Step(BattleWorld.FixedDt);
            bool summonedAgain = deathWorld.Substitutions.Count == 1;
            if (summonedAgain)
            {
                foreach (BallState stand in deathWorld.Substitutions[0].Stands)
                {
                    stand.Hp = 0.0;
                }
            }

            deathWorld.Step(BattleWorld.FixedDt);
            bool deathOk = summonedAgain
                           && deathWorld.Substitutions.Count == 0
                           && !deathWorld.Balls.Contains(doomed)
                           && !doomed.IsAlive;

            // 场景 3：复活后再次被打死 → 再次退场召唤替身（反复触发，不限次数）。
            BattleWorld repeatWorld = _session.CreateWorld(seed);
            _session.SpawnBlock(repeatWorld, "ice_fire_song", 300, 300, "冰与火之歌", "A");
            repeatWorld.StartBattle();
            BallState repeatSong = repeatWorld.Balls[0];
            DamageSystem.ApplyDamageToBall(repeatWorld, repeatSong, 9999.0, new DamageContext());
            repeatWorld.Step(BattleWorld.FixedDt);
            bool firstSummon = repeatWorld.Substitutions.Count == 1 && !repeatWorld.Balls.Contains(repeatSong);
            for (int i = 0; i < 1810 && repeatWorld.Substitutions.Count > 0; i++)
            {
                repeatWorld.Step(BattleWorld.FixedDt);
            }

            bool revivedOnce = firstSummon && repeatWorld.Balls.Contains(repeatSong) && repeatSong.IsAlive;
            DamageSystem.ApplyDamageToBall(repeatWorld, repeatSong, 9999.0, new DamageContext());
            repeatWorld.Step(BattleWorld.FixedDt);
            bool secondSummon = repeatWorld.Substitutions.Count == 1
                                && !repeatWorld.Balls.Contains(repeatSong)
                                && repeatWorld.Substitutions[0].Stands.Count == 2;
            bool repeatOk = revivedOnce && secondSummon;

            bool ok = reviveOk && deathOk && repeatOk;
            GD.Print($"[SUBSTITUTE] 替身自测：退场召唤 = {summonOk}，30 秒复活 = {reviveOk}，替身全死本体死亡 = {deathOk}，反复触发 = {repeatOk}");
            return ok;
        }
        catch (Exception error)
        {
            GD.PushError("[SUBSTITUTE] 替身自测失败：" + error.Message);
            return false;
        }
    }

    /// <summary>
    /// 作战记录自测（无头）：开一场小战斗 → 攒 600 步事件 → 标记一次 → 真写一个临时 .md →
    /// 检查文件里有头部/参战方块/作战过程/比赛开始/碰撞/标记 → 收尾后再检查结束行。
    /// 这样不用开窗口也能证明“按钮一按就真的生成作战记录”这条链路是通的。
    /// </summary>
    private bool RunRecordSelfTest(int? seed)
    {
        string dir = Path.Combine(Path.GetTempPath(), "blockbattle_record_selftest");
        try
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }

            // 专门摆两个互相重叠的不同阵营方块：第一步就一定会碰撞，
            // 这样“撞上 / 掉血”这些事件不依赖随机速度，自测不会偶发失败。
            BattleWorld world = _session.CreateWorld(seed);
            _session.SpawnBlock(world, "block_1", 300, 300, "记录测试A", "A");
            _session.SpawnBlock(world, "block_1", 320, 300, "记录测试B", "B");
            BallState recordA = world.Balls[0];
            BallState recordB = world.Balls[1];
            // 事件 → 文本：核心发种类化事件，渲染器负责组字；同队要带“只弹开”后缀。
            bool eventTextOk =
                BattleLogRenderer.Render(BattleEvent.ContactStarted(recordA, recordB, false)) == "记录测试A 撞上 记录测试B"
                && BattleLogRenderer.Render(BattleEvent.ContactStarted(recordA, recordB, true)) == "记录测试A 撞上 记录测试B（同队，只弹开）";
            // P4d：火焰区/电球/充能球文字也由渲染器统一生成，抽查几条与旧文字是否逐字一致。
            FireZoneState expiredZone = new() { CenterX = 123.0, CenterY = 56.5 };
            ElectricBallState fakeBullet = new();
            bool otherTextsOk =
                BattleLogRenderer.Render(BattleEvent.FireZoneExpired(expiredZone)) == "火焰区熄灭（123, 56.5）"
                && BattleLogRenderer.Render(BattleEvent.ElectricBallWallHit(fakeBullet)) == "电球撞到墙，消失"
                && BattleLogRenderer.Render(BattleEvent.ElectricBallHit(recordA, fakeBullet)) == "电球命中 记录测试A"
                && BattleLogRenderer.Render(BattleEvent.ChargeBallArrived(new ChargeBallState
                {
                    From = recordA,
                    To = recordB,
                    Path = new List<BallState>(),
                })) == "";
            world.StartBattle();
            BattleRecorder.Begin(_session.BuildRecordRoster(world), world.Seed);
            BattleDriver.RunHeadless(world, 600, () => BattleRecorder.Tick(BattleDriver.FixedDt));

            BattleRecorder.Mark();
            (bool success, string message) = BattleRecorder.StartRecording(dir);
            // 先收尾（关闭文件）再读，避免 Windows 上“文件正被占用”的共享冲突。
            BattleRecorder.End("测试结束");
            bool created = success && File.Exists(message);
            string text = created ? File.ReadAllText(message) : "";
            // 逐字对拍：一条“撞上”必须正好是「- `mm:ss.ff` 记录测试A 撞上 记录测试B」，不带多余后缀。
            bool contactLineOk = Regex.IsMatch(
                text,
                @"^- `\d{2}:\d{2}\.\d{2}` 记录测试A 撞上 记录测试B\r?$",
                RegexOptions.Multiline);
            bool contentOk = created
                             && text.Contains("# 作战记录")
                             && text.Contains("## 参战方块与初始属性")
                             && text.Contains("## 作战过程")
                             && text.Contains("**比赛开始**")
                             && text.Contains("撞上")
                             && contactLineOk
                             && eventTextOk
                             && otherTextsOk
                             && text.Contains("次标记");
            bool ended = created && text.Contains("作战记录到此结束：测试结束");
            GD.Print($"[RECORD] 作战记录自测：创建 = {created}，内容 = {contentOk}（撞上逐字 = {contactLineOk}，事件文本 = {eventTextOk}，其它文字 = {otherTextsOk}），收尾 = {ended}，文件 = {message}");
            return created && contentOk && ended;
        }
        catch (Exception error)
        {
            GD.PushError("[RECORD] 作战记录自测失败：" + error.Message);
            return false;
        }
        finally
        {
            BattleRecorder.End("测试结束");
            try
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }
            catch
            {
                // 临时目录删不掉不影响验收结果。
            }
        }
    }

    /// <summary>
    /// 防僵持自测（无头）：两个确定性小场景，检查“新触发条件 + 3° 轻推”真的能把卡死局面救出来：
    ///   ① 同一水平线反复对撞：两个方块在 y=300 上来回弹，应该被“同线检测”反向轻推；
    ///   ② 两条平行弹道互相追不上：两个方块速度完全相同、上下离得很远，20 秒内不会相撞，
    ///      应该在“无进展”触发后出现轻推。
    /// 用 BattleWorld 的触发计数（StallNudgeCount / SameLineNudgeCount）判断，避免被撞墙小偏转干扰。
    /// </summary>
    private bool RunStallSelfTest(int? seed, out string detail)
    {
        bool sameLineOk;
        bool noProgressOk;
        try
        {
            // 场景①：同一水平线反复碰撞触发轻推。
            // 不靠真实弹道（撞墙小偏转会很快让两者岔开），而是按“接触一次 → 分开 → 再接触”的节奏
            // 手动摆位，确定性制造 3 次同线水平接触，验证“检测 + 轻推”整条链路。
            BattleWorld lineWorld = _session.CreateWorld(seed);
            BallState lineA = _session.SpawnBlock(lineWorld, "block_1", 300, 300, "同线测试A", "A");
            BallState lineB = _session.SpawnBlock(lineWorld, "block_1", 500, 300, "同线测试B", "B");
            lineWorld.StartBattle();
            for (int contact = 0; contact < 3; contact++)
            {
                // 先分开放一步，让碰撞状态记录变成“没碰上”。
                lineA.X = 300;
                lineA.Y = 300;
                lineA.Vx = 200.0;
                lineA.Vy = 0.0;
                lineB.X = 500;
                lineB.Y = 300;
                lineB.Vx = -200.0;
                lineB.Vy = 0.0;
                lineWorld.Step(BattleWorld.FixedDt);

                // 再摆到重叠位置撞一步：中心同高、速度以水平为主 → 记一次“同线接触”。
                lineA.X = 340;
                lineA.Y = 300;
                lineA.Vx = 200.0;
                lineA.Vy = 0.0;
                lineB.X = 360;
                lineB.Y = 300;
                lineB.Vx = -200.0;
                lineB.Vy = 0.0;
                lineWorld.Step(BattleWorld.FixedDt);
            }

            sameLineOk = lineWorld.SameLineNudgeCount > 0
                         && (Math.Abs(lineA.Vy) > 0.01 || Math.Abs(lineB.Vy) > 0.01);

            // 场景②：两条平行弹道，速度、方向完全一样，上下隔得很远（20 秒内靠撞墙小偏转也撞不上）。
            BattleWorld parallelWorld = _session.CreateWorld(seed);
            BallState parallelA = _session.SpawnBlock(parallelWorld, "block_1", 200, 60, "平行测试A", "A");
            BallState parallelB = _session.SpawnBlock(parallelWorld, "block_1", 200, 540, "平行测试B", "B");
            parallelWorld.StartBattle();
            parallelA.Vx = 200.0;
            parallelA.Vy = 0.0;
            parallelB.Vx = 200.0;
            parallelB.Vy = 0.0;
            BattleDriver.RunHeadless(parallelWorld, 1500);

            noProgressOk = parallelWorld.StallNudgeCount > 0;
        }
        catch (Exception error)
        {
            GD.PushError("[STALL] 防僵持自测失败：" + error.Message);
            detail = "自测异常";
            return false;
        }

        detail = $"同线反复碰撞轻推 = {sameLineOk}，无进展轻推 = {noProgressOk}";
        GD.Print("[STALL] 防僵持自测：" + detail);
        return sameLineOk && noProgressOk;
    }

    /// <summary>
    /// 编辑器名单自测（--editor-demo，无头运行）：
    /// 打开名单面板，做“加一行 / 改队伍 / 改方块 / 删一行”四步，检查名单和默认绳子仍然一致。
    /// 这样不用开窗口也能验证名单编辑这条链路是否接上。
    /// </summary>
    private void RunEditorDemo()
    {
        try
        {
            EditorScreen editor = LoadScreen<EditorScreen>(CustomModeScene);
            editor.Setup(_session);
            AddChild(editor);
            RosterEditor rows = editor.DebugOpenRoster();

            int before = _session.Roster.Count;
            rows.DebugAddRow();
            rows.DebugSetTeam(before, "C");
            rows.DebugSetBlock(before, "block_ice");
            bool added = _session.Roster.Count == before + 1
                         && _session.Roster[before].Team == "C"
                         && _session.Roster[before].BlockId == "block_ice";

            rows.DebugDeleteRow(before);
            bool removed = _session.Roster.Count == before;

            bool ropesOk = _session.DefaultRopes.All(rope =>
                _session.Roster.Any(entry => entry.DisplayName == rope.NameA)
                && _session.Roster.Any(entry => entry.DisplayName == rope.NameB));

            // 绳子编辑器规则：同阵营可连、不同阵营不可连、无阵营不限、重复绳拦截、能真的加进去。
            bool ropeRulesOk = editor.DebugRopeRulesOk();
            bool ropeModeOk = editor.DebugOpenRopeModeCheck();

            // 空名单不能开战：清空名单时开始请求应被拦截，恢复后应能正常发出。
            List<RosterEntry> savedRoster = new(_session.Roster);
            _session.Roster.Clear();
            bool emptyBlocked = !editor.DebugTryStartBattle();
            _session.Roster.AddRange(savedRoster);
            bool emptyAllowed = editor.DebugTryStartBattle();
            bool rosterGuardOk = emptyBlocked && emptyAllowed;

            // 快捷键编队：给第一个方块按 C，再按 Q 离队，检查名单里的队伍字段跟着变。
            bool teamAssignOk = editor.DebugAssignFirstBallTeam("C")
                                && _session.Roster[0].Team == "C"
                                && editor.DebugAssignFirstBallTeam(null)
                                && _session.Roster[0].Team is null;

            // 名单改电极阵营：沿导线把整条链的名单行一起改（否则重建预览后会出现跨阵营导线）。
            List<RosterEntry> savedRoster2 = new(_session.Roster);
            List<(string ropeId, string nameA, string nameB)> savedRopes = new(_session.DefaultRopes);
            _session.Roster.Clear();
            _session.DefaultRopes.Clear();
            _session.Roster.Add(new RosterEntry { DisplayName = "电极同步1", X = 100, Y = 400, BlockId = "block_electrode", Team = "A" });
            _session.Roster.Add(new RosterEntry { DisplayName = "电极同步2", X = 300, Y = 400, BlockId = "block_electrode", Team = "A" });
            _session.DefaultRopes.Add(("wire", "电极同步1正极", "电极同步2负极"));
            _session.SyncRosterWireTeam("电极同步1", "B");
            bool wireTeamOk = _session.Roster.All(entry => entry.Team == "B");
            _session.Roster.Clear();
            _session.Roster.AddRange(savedRoster2);
            _session.DefaultRopes.Clear();
            _session.DefaultRopes.AddRange(savedRopes);

            GD.Print(
                $"[EDITOR] 名单行编辑：加一行/改队伍C/改方块ice = {added}，删除后恢复 = {removed}，" +
                $"默认绳子仍有效 = {ropesOk}，绳子规则 = {ropeRulesOk}，绳子模式 = {ropeModeOk}，空名单拦截 = {rosterGuardOk}，" +
                $"快捷键编队 = {teamAssignOk}，导线链阵营同步 = {wireTeamOk}");
            GetTree().Quit(added && removed && ropesOk && ropeRulesOk && ropeModeOk && rosterGuardOk && teamAssignOk && wireTeamOk ? 0 : 1);
        }
        catch (Exception error)
        {
            GD.PushError("[EDITOR] 名单自测失败：" + error.Message);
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

