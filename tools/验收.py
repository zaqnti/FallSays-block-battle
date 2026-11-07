"""一键验收脚本（Godot C# 版）。

用法：
    runtime\\python.exe tools\\验收.py

依次做 5 件事，任何一步失败都会打印“验收失败”并以退出码 1 结束：
    1. P1 数据层对拍：tools\\p1_verify.py            → 期望打印 P1 VERIFY OK
    2. P2 战斗规则断言：godot/tools/P2Verify          → 期望打印 P2 VERIFY OK
    3. 构建 Godot 游戏工程：dotnet build              → 期望退出码 0
    4. Godot 无头自测：--selftest                     → 期望打印 [SELFTEST] 且退出码 0
    5. 赌斗场自动演示：--arena-demo                   → 期望打印 [ARENA] 自动演示完成 且退出码 0

说明：
    · Godot 的可执行文件默认在 E:\\Godot\\...\\Godot_v4.7.2-stable_mono_win64_console.exe；
      如果换电脑装在别处，可以用环境变量 GODOT_EXE 指定控制台版 exe 的完整路径。
    · 第 5 步会真的读写金币文件，所以脚本会先备份、跑完再还原，不改变你原来的金币数。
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
DEFAULT_GODOT = Path(
    r"Godot 安装目录\Godot_v4.7.2-stable_mono_win64_console.exe"
)
COINS_FILE = Path(os.path.expanduser("~")) / "Documents" / "BlockBattle" / "coins.txt"

# 统计：每步 (名称, 是否通过, 备注)
RESULTS: list[tuple[str, bool, str]] = []


def print_step(title: str) -> None:
    print()
    print("=" * 60)
    print(title)
    print("=" * 60)


def run(args: list[str], cwd: Path | None = None) -> tuple[int, str]:
    """运行命令并返回 (退出码, 合并后的输出文本)。"""
    completed = subprocess.run(
        args,
        cwd=str(cwd or ROOT),
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
    )
    text = completed.stdout.decode("utf-8", errors="replace")
    return completed.returncode, text


def tail(text: str, lines: int = 20) -> str:
    picked = [line for line in text.splitlines() if line.strip()]
    return "\n".join(picked[-lines:])


def step_p1() -> None:
    print_step("第 1 步：P1 数据层对拍（Python ↔ C# 数据完全一致）")
    code, out = run([sys.executable, str(ROOT / "tools" / "p1_verify.py")])
    ok = code == 0 and "P1 VERIFY OK" in out
    RESULTS.append(("P1 数据层对拍", ok, "P1 VERIFY OK" if ok else tail(out)))
    print(tail(out, 8))


def step_p2() -> None:
    print_step("第 2 步：P2 战斗规则断言（C# 规则测试）")
    code, out = run(
        ["dotnet", "run", "--project", str(ROOT / "godot" / "tools" / "P2Verify" / "P2Verify.csproj")]
    )
    ok = code == 0 and "P2 VERIFY OK" in out
    RESULTS.append(("P2 战斗规则断言", ok, "P2 VERIFY OK" if ok else tail(out)))
    print(tail(out, 8))


def step_build() -> None:
    print_step("第 3 步：构建 Godot 游戏工程（C# 编译）")
    code, out = run(["dotnet", "build", str(ROOT / "godot" / "BallGame.csproj")])
    ok = code == 0 and "0 个错误" in out
    RESULTS.append(("构建 Godot 工程", ok, "0 警告 0 错误" if ok else tail(out)))
    print(tail(out, 8))


def find_godot() -> Path | None:
    env = os.environ.get("GODOT_EXE", "").strip()
    if env and Path(env).is_file():
        return Path(env)
    if DEFAULT_GODOT.is_file():
        return DEFAULT_GODOT
    return None


def step_selftest(godot: Path) -> None:
    print_step("第 4 步：Godot 无头自测（默认阵容完整模拟一场）")
    code, out = run(
        [
            str(godot),
            "--headless",
            "--path",
            str(ROOT / "godot"),
            "--",
            "--selftest",
        ]
    )
    ok = code == 0 and "[SELFTEST]" in out
    detail = "自测通过" if ok else tail(out)
    RESULTS.append(("Godot 无头自测", ok, detail))
    for line in out.splitlines():
        if any(key in line for key in ("[SELFTEST]", "[P3]", "结局")):
            print(line.strip())


def step_arena_demo(godot: Path) -> None:
    print_step("第 5 步：赌斗场自动演示（自动押注 → 3 场 → 结算）")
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
            ]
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
    print("Godot C# 版一键验收开始。")
    print(f"项目目录：{ROOT}")

    step_p1()
    step_p2()
    step_build()

    godot = find_godot()
    if godot is None:
        RESULTS.append(
            ("Godot 无头自测", False, "找不到 Godot 控制台版 exe，请设置环境变量 GODOT_EXE")
        )
        RESULTS.append(("赌斗场自动演示", False, "同上（缺少 Godot）"))
    else:
        step_selftest(godot)
        step_arena_demo(godot)

    print()
    print("=" * 60)
    print("验收结果汇总")
    print("=" * 60)
    all_ok = True
    for name, ok, detail in RESULTS:
        mark = "通过" if ok else "失败"
        all_ok = all_ok and ok
        print(f"  [{mark}] {name}：{detail}")

    print()
    if all_ok:
        print("验收全部通过：Godot C# 版可以玩，数据/规则与 Python 版一致。")
        return 0

    print("验收失败：请把上面失败那一步的输出发给制作者排查。")
    return 1


if __name__ == "__main__":
    raise SystemExit(main())
