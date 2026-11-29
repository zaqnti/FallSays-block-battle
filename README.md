# 方块战斗（BlockBattle）

方块自动对战的单机模拟器：方块在场地里自动互撞，技能与特殊效果自动触发，玩家只负责编队、调数值、下注和观战。
使用 **Godot 4.7.2（.NET 版）+ C#** 开发，当前开发版本 v1.3。

## 怎么玩

- 主界面「自定义模式」：编参战名单、摆初始位置、开始对战。
- 主界面「赌斗场」：按价格随机生成三场阵容，押注后自动开打，结算加减金币。
- 主界面「创作者」页：按板块列出参与的人。
- 玩法、技能效果与具体数值见 [`help.md`](help.md)。

玩家版是 Windows 64 位单文件 exe（内含引擎与 .NET，双击即开）；发布包暂未上传到 Releases。

## 从源码运行

需要：

1. **Godot 4.7.2 .NET 版**（不是普通版）——[下载页](https://godotengine.org/download)；
2. **.NET SDK 8**（工程目标框架 `net8.0`）；
3. 用 Godot 编辑器打开 `godot/project.godot`，按 F5 运行。

也可以在命令行构建：

```powershell
dotnet build godot/BallGame.csproj -warnaserror
```

## 规则断言与自测

```powershell
# 446+ 条战斗规则断言
dotnet run --project godot/tools/P2Verify/P2Verify.csproj

# 无头自测（把 <godot> 换成 Godot 控制台版可执行文件）
<godot> --headless --path godot -- --selftest
```

成功分别打印 `P2 VERIFY OK` 与 `[SELFTEST] ...`。

> 仓库不包含作者本机的 `工具链/`（便携 Godot/.NET）与 `runtime/`（旧 Python 版遗留），
> 所以 `启动游戏.bat`、`自动打包.bat`、`tools/验收.py` 在公开仓库里不能直接运行；
> 需要时按 `机制约定/发布与运行环境.md` 自备环境。
>
> 本仓库是公开版：作者本机的 AI 协作者记忆与私有资料（`.dsh/`、`AGENTS.local.md`、
> `学习/`、`opencode.json`、`tools/memory_search.py`）不随仓库分发；文档里出现这些路径时，
> 按「作者本机专有」理解即可。

## 仓库结构

| 路径 | 内容 |
| --- | --- |
| `godot/` | Godot 工程：`scripts/`（C# 代码）、`assets/data/`（`config.json` 图鉴与数值、技能配置）、`scenes/`、`tools/P2Verify/`（规则断言） |
| `机制约定/` | 各机制的设计细节：触发时机、数据字段、唯一入口、怎么测 |
| `help.md` | 玩家说明：玩法、效果与规则 |
| `游戏设置说明.md` | 想改数值时，改哪个文件、哪个字段 |
| `AGENTS.md` | 项目规范总纲（代码铁律、文档地图） |
| `开发流程设计.md` | 开发流程、证据等级、验收卡 |
| `BUGS.md` / `待完成任务.md` | 已知问题与未完成事项 |
| `往期更新日志/` | 以前的改动记录 |

## 开发状态

项目仍在开发中。有些代码是给计划中的功能预留的接口，暂时未接入或未验收，看起来像「无用代码」——
这是正常的：`BUGS.md`、`待完成任务.md` 和 `机制约定/` 记录了哪些功能已实现、哪些待验收。

## 许可证与贡献

本项目采用 **PolyForm Strict 1.0.0**（见 [`LICENSE`](LICENSE)）：

- 可以查看源码，可用于非商业目的的研究、学习、实验与私人娱乐；
- **不允许修改、也不允许分发**本软件或其修改版；
- 游戏最终的分发权归作者所有。

想帮助开发（修 bug、补文档、加内容）请先读 [`CONTRIBUTING.md`](CONTRIBUTING.md)——
作者在那里另外授权了「为提交 Pull Request 而修改」的有限许可。

## 反馈

开 Issue 描述问题即可（版本、操作步骤、期望结果、实际结果；有日志或截图更好）。
