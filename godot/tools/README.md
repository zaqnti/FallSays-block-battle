# godot/tools —— 规则断言工具目录

迁移完成后留下的验证工具：只用于验证，不参与游戏运行，不影响游戏本体编译。

## P2Verify（战斗规则断言工具）

- 独立 `net8.0` 控制台工程（`godot/tools/P2Verify/`），直接编译 `godot/scripts/Core/*.cs` 与 `godot/scripts/Domain/*.cs`，**不启动 Godot**，跑得快、输出稳定。
- `BallGame.csproj` 已用 `<Compile Remove="tools/**/*.cs" />` 把它排除在游戏程序集之外。
- 用法：在仓库根目录运行 `dotnet run --project godot/tools/P2Verify/P2Verify.csproj`，看到 `P2 VERIFY OK：N 条断言全部通过` 即通过；有失败会打印失败条目并以退出码 1 结束。
- 覆盖 P2 全部战斗规则：运动/撞墙/碰撞、伤害与数值乘区、状态与通用技能、绳索、电极/充能球、电球/火焰区、胜负判定，以及从 `godot/assets/data/config.json` 构建规则的一致性检查。

## 技术检查（L0–L2）

仓库根目录 `tools/验收.py` 依次跑：P2Verify → `dotnet build` → Godot 无头 `--selftest` → Godot 无头 `--arena-demo`；全部通过只打印「技术门槛通过（L0–L2）」，不等于玩家可见完成。

## 数据文件

- `godot/assets/data/config.json`：从原 Python 版 `config.py` 导出的图鉴/常量数据（导出脚本已随 P7 删除）。以后要改数值，直接改这个 JSON。
- `godot/assets/data/技能配置.txt`、`技能说明配置.txt`：技能与说明配置，游戏启动时读取；直接改这两个文本文件即可。
