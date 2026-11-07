# godot/tools —— 对拍与验证脚本目录

迁移过程中使用的验证工具，按 `.dsh/memory/MIGRATION.md` §3 的约定：只用于验证，不参与游戏运行，不污染主程序。

## P1Verify（P1 数据层对拍工具）

- 独立 `net8.0` 控制台工程（`godot/tools/P1Verify/`），直接编译 `godot/scripts/Domain/*.cs`，**不启动 Godot**，所以跑得快、输出稳定。
- `BallGame.csproj` 已用 `<Compile Remove="tools/**/*.cs" />` 把它排除在游戏程序集之外，不影响游戏本体编译。
- 用法：`P1Verify.exe <cases.json> <out.json> [config.json]`（第三个参数可选，传了就对拍配置数据加载）；实际由仓库根目录的 `tools/p1_verify.py` 调用，一般不用手动跑。
- 一键对拍：在仓库根目录运行 `runtime\python.exe tools\p1_verify.py`，看到 `P1 VERIFY OK` 即全部一致。
- 生成物（用例 + C# 结果）写在 `godot/tools/.generated/`，已 gitignore。
- 配置数据：`godot/assets/data/config.json` 由 `tools/export_config_data.py` 从 Python 版 `config.py` 导出（不要手改；改数值请改 `config.py` 后重新导出）。

## P2Verify（P2 战斗核心规则断言工具）

- 独立 `net8.0` 控制台工程（`godot/tools/P2Verify/`），直接编译 `godot/scripts/Core/*.cs`，**不启动 Godot**；用来断言战斗规则（位置、速度、碰撞、数值），对应 `MIGRATION.md` §3 的“规则断言测试”。
- 用法：在仓库根目录运行 `dotnet run --project godot/tools/P2Verify/P2Verify.csproj`，看到 `P2 VERIFY OK：N 条断言全部通过` 即通过；有失败会打印失败条目并以退出码 1 结束。
- 当前覆盖 P2-1（运动与碰撞）：移动、四面墙反弹、首次贴墙偏转、正方形/圆形对撞、速度回归、静止、本切片不扣血。

## 其它

- Python 侧的对拍脚本放仓库根目录 `tools/`（目前有 `p1_verify.py`、`export_config_data.py`、`p1_dump_python_config.py`）。
- 以后渲染切片的 Godot headless 场景与截图脚本也放这里。
