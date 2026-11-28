"""技术检查脚本（Godot C# 版，L0–L2）。

用法：
    runtime\\python.exe tools\\验收.py

前置：
    脚本优先使用项目内 `工具链/` 里的 Godot 与 .NET（换电脑不用另装）；
    找不到时才退回环境变量 GODOT_EXE / 系统 PATH 里的 dotnet（仅作兜底）。

依次做 4 项技术检查（只覆盖 L0–L2，不代替玩家流程），任何一步失败都会打印“技术检查失败”并以退出码 1 结束：
    1. P2 战斗规则断言：godot/tools/P2Verify          → 期望打印 P2 VERIFY OK
    2. 构建 Godot 游戏工程：dotnet build              → 期望退出码 0（用 -warnaserror 把警告也当失败）
    3. Godot 无头自测：--selftest                     → 期望打印 [SELFTEST] 且退出码 0
    4. 赌斗场自动演示：--arena-demo                   → 期望打印 [ARENA] 自动演示完成 且退出码 0

说明：
    · 工具链位置：工具链/godot/...（Godot 4.7.2 mono）、工具链/dotnet（.NET SDK 10）。
      游戏工程目标框架是 net8.0，本机只装 .NET 10，所以脚本统一设置 DOTNET_ROLL_FORWARD=Major。
    · 第 4 步会真的读写金币文件，所以脚本会先备份、跑完再还原，不改变你原来的金币数。
    · Python 版实现已按 P7 迁移计划删除；本脚本只需要项目内的工具链。
"""

import os
import shutil
import subprocess
import sys
from pathlib import Path

# Windows 控制台默认是 GBK，这里改成 UTF-8，避免打印失败。
sys.stdout.reconfigure(encoding="utf-8", errors="replace")
sys.stderr.reconfigure(encoding="utf-8", errors="replace")

ROOT = Path(__file__).resolve().parent.parent
TOOLCHAIN = ROOT / "工具链"
LOCAL_DOTNET_DIR = TOOLCHAIN / "dotnet"
LOCAL_DOTNET = LOCAL_DOTNET_DIR / "dotnet.exe"
COINS_FILE = Path(os.path.expanduser("~")) / "Documents" / "BlockBattle" / "coins.txt"

# 统计：每步 (名称, 是否通过, 备注)
RESULTS: list[tuple[str, bool, str]] = []


def print_step(title: str) -> None:
    print()
    print("=" * 60)
    print(title)
    print("=" * 60)


def build_env(dotnet: Path | None) -> dict[str, str]:
    """准备子进程环境：优先把 GODOT/.NET 指到项目内的前置。"""
    env = os.environ.copy()
    # .NET 10 运行 net8.0 程序需要跨大版本前滚；Godot、P2Verify 都靠这个变量。
    env["DOTNET_ROLL_FORWARD"] = "Major"
    env["DOTNET_NOLOGO"] = "1"
    env["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1"
    # 让 dotnet 输出保持中文，构建结果的“0 个警告 / 0 个错误”更容易核对。
    env["DOTNET_CLI_UI_LANGUAGE"] = "zh-CN"

    if dotnet is not None and dotnet.parent == LOCAL_DOTNET_DIR:
        env["DOTNET_ROOT"] = str(LOCAL_DOTNET_DIR)
        env["PATH"] = str(LOCAL_DOTNET_DIR) + os.pathsep + env.get("PATH", "")
        env["DOTNET_CLI_HOME"] = str(TOOLCHAIN / "dotnet-home")
        env["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1"
    return env


def run(args: list[str], env: dict[str, str], cwd: Path | None = None) -> tuple[int, str]:
    """运行命令并返回 (退出码, 合并后的输出文本)。"""
    try:
        completed = subprocess.run(
            args,
            cwd=str(cwd or ROOT),
            env=env,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
        )
    except FileNotFoundError:
        return 127, f"找不到命令：{args[0]}"
    text = completed.stdout.decode("utf-8", errors="replace")
    return completed.returncode, text


def tail(text: str, lines: int = 20) -> str:
    picked = [line for line in text.splitlines() if line.strip()]
    return "\n".join(picked[-lines:])


def find_dotnet() -> Path | None:
    """优先用项目内的 .NET，找不到再退回系统 PATH。"""
    if LOCAL_DOTNET.is_file():
        return LOCAL_DOTNET
    found = shutil.which("dotnet")
    return Path(found) if found else None


def find_godot() -> Path | None:
    """优先用项目内的 Godot，找不到再看 GODOT_EXE（仅作兜底）。"""
    godot_dir = TOOLCHAIN / "godot"
    if godot_dir.is_dir():
        for candidate in sorted(godot_dir.glob("*/*_console.exe")):
            if candidate.is_file():
                return candidate

    env = os.environ.get("GODOT_EXE", "").strip()
    if env and Path(env).is_file():
        return Path(env)
    return None


def step_p2(dotnet: Path, env: dict[str, str]) -> None:
    print_step("第 1 步：P2 战斗规则断言（C# 规则测试）")
    code, out = run(
        [
            str(dotnet),
            "run",
            "--project",
            str(ROOT / "godot" / "tools" / "P2Verify" / "P2Verify.csproj"),
            "--nologo",
        ],
        env,
    )
    ok = code == 0 and "P2 VERIFY OK" in out
    RESULTS.append(("P2 战斗规则断言", ok, "P2 VERIFY OK" if ok else tail(out)))
    print(tail(out, 8))


def step_build(dotnet: Path, env: dict[str, str]) -> None:
    print_step("第 2 步：构建 Godot 游戏工程（C# 编译）")
    # -warnaserror 把警告也当构建失败，等于强制“0 警告 0 错误”，且不受系统语言影响。
    code, out = run(
        [
            str(dotnet),
            "build",
            str(ROOT / "godot" / "BallGame.csproj"),
            "--nologo",
            "-warnaserror",
        ],
        env,
    )
    ok = code == 0
    RESULTS.append(("构建 Godot 工程", ok, "0 警告 0 错误" if ok else tail(out)))
    print(tail(out, 8))


def step_selftest(godot: Path, env: dict[str, str]) -> None:
    print_step("第 3 步：Godot 无头自测（默认阵容完整模拟一场）")
    code, out = run(
        [
            str(godot),
            "--headless",
            "--path",
            str(ROOT / "godot"),
            "--",
            "--selftest",
        ],
        env,
    )
    ok = code == 0 and "[SELFTEST]" in out
    detail = "自测通过" if ok else tail(out)
    RESULTS.append(("Godot 无头自测", ok, detail))
    for line in out.splitlines():
        if any(key in line for key in ("[SELFTEST]", "[P3]", "结局")):
            print(line.strip())


def step_arena_demo(godot: Path, env: dict[str, str]) -> None:
    print_step("第 4 步：赌斗场自动演示（自动押注 → 3 场 → 结算）")
    backup: Path | None = None
    if COINS_FILE.is_file():
        backup = COINS_FILE.with_suffix(".验收备份")
        shutil.copy2(COINS_FILE, backup)

    try:
        code, out = run(
            [
                str(godot),
                "--headless",
                "--path",
                str(ROOT / "godot"),
                "--",
                "--arena-demo",
            ],
            env,
        )
        ok = code == 0 and "[ARENA] 自动演示完成" in out
        detail = "自动演示完成" if ok else tail(out)
        RESULTS.append(("赌斗场自动演示", ok, detail))
        print(tail(out, 6))
    finally:
        # 还原金币文件，保证自动演示不改变玩家自己的金币。
        if backup is not None and backup.is_file():
            shutil.copy2(backup, COINS_FILE)
            backup.unlink()


def main() -> int:
    print("Godot C# 版技术检查开始（L0–L2）。")
    print(f"项目目录：{ROOT}")

    dotnet = find_dotnet()
    env = build_env(dotnet)
    if dotnet is None:
        missing = "找不到 .NET：工具链\\dotnet\\dotnet.exe 不存在，系统 PATH 里也没有 dotnet"
        RESULTS.append(("P2 战斗规则断言", False, missing))
        RESULTS.append(("构建 Godot 工程", False, missing))
    else:
        print(f"使用的 .NET：{dotnet}")
        step_p2(dotnet, env)
        step_build(dotnet, env)

    godot = find_godot()
    if godot is None:
        RESULTS.append(
            (
                "Godot 无头自测",
                False,
                "找不到 Godot 控制台版 exe：工具链\\godot\\ 下没有，环境变量 GODOT_EXE 也没有",
            )
        )
        RESULTS.append(("赌斗场自动演示", False, "同上（缺少 Godot）"))
    else:
        print(f"使用的 Godot：{godot}")
        step_selftest(godot, env)
        step_arena_demo(godot, env)

    print()
    print("=" * 60)
    print("技术检查结果汇总（L0–L2）")
    print("=" * 60)
    all_ok = True
    for name, ok, detail in RESULTS:
        mark = "通过" if ok else "失败"
        all_ok = all_ok and ok
        print(f"  [{mark}] {name}：{detail}")

    print()
    if all_ok:
        print("技术门槛通过（L0–L2）：Godot C# 版可以构建、跑规则断言与自动演示。")
        print("玩家可见改动仍须按 开发流程设计.md 走完 G2，未走完只能写“待验收”。")
        return 0

    print("技术检查失败：请把上面失败那一步的输出发给制作者排查。")
    return 1


if __name__ == "__main__":
    raise SystemExit(main())
