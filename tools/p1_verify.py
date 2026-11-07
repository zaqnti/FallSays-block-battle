# -*- coding: utf-8 -*-
"""
P1 数据层对拍：Python 版 tag_system.py  ↔  C# 版 godot/scripts/Domain/TagSystem.cs

对拍方法（垂直切片“先定怎么验”的实现）：
    1. 本脚本定义同一批用例（只有输入），写到 godot/tools/.generated/p1_cases.json；
    2. 本脚本调用 Python 版函数，算出“期望结果”；
    3. 编译并运行 C# 对拍工具 godot/tools/P1Verify，让它读同一批用例、用 C# 版函数算，
       结果写到 godot/tools/.generated/p1_cs_out.json；
    4. 逐组逐条比对“期望结果”和“C# 结果”，全一致打印 P1 VERIFY OK；
       有差异就打印“第几组第几条、Python 是什么、C# 是什么”，退出码 1。

用法（在仓库根目录运行，必须用项目自带的 Python）：
    runtime\\python.exe tools\\p1_verify.py
"""

import json
import shutil
import subprocess
import sys
from pathlib import Path

# Windows 控制台默认是 GBK，中文和符号会乱码 / 报错：统一按 UTF-8 输出。
if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT))  # 必须先把仓库根目录加进 import 路径，才能 import tag_system

import tag_system  # noqa: E402

GENERATED = ROOT / "godot" / "tools" / ".generated"
CASES_PATH = GENERATED / "p1_cases.json"
CS_OUT_PATH = GENERATED / "p1_cs_out.json"
CS_PROJECT = ROOT / "godot" / "tools" / "P1Verify" / "P1Verify.csproj"
CS_EXE = ROOT / "godot" / "tools" / "P1Verify" / "bin" / "Debug" / "net8.0" / "P1Verify.exe"

LABEL = "技能“回血”的效果"


def build_cases():
    """定义对拍用例：只放输入，期望结果由 Python 和 C# 两边各自计算。"""
    return {
        "split": [
            {"input": None},
            {"input": ""},
            {"input": "fire"},
            {"input": "fire,burn"},
            {"input": "fire，burn"},
            {"input": " fire , burn "},
            {"input": "fire,,burn"},
            {"input": ",,"},
            {"input": "fire\n"},
            {"input": ["fire", "burn"]},
            {"input": ("fire", ["burn", "fire"])},
            {"input": []},
            {"input": [None, "fire", None]},
            {"input": 123},
            {"input": True},
        ],
        "valid": [
            {"input": "fire"},
            {"input": "Fire"},
            {"input": "fire "},
            {"input": ""},
            {"input": "a"},
            {"input": "a1_b2"},
            {"input": "1fire"},
            {"input": "fire-burn"},
            {"input": "fire,burn"},
            {"input": "a" * 32},
            {"input": "a" * 33},
            {"input": "fire\n"},
            {"input": "fire\n\n"},
            {"input": None},
            {"input": 123},
            {"input": "中文"},
        ],
        "merge": [
            {"sources": [["fire", "burn"], None, ["fire", "ice"], "ice, ,burn"]},
            {"sources": []},
            {"sources": [["fire,fire"]]},
            {"sources": [None, []]},
        ],
        "section_tags": [
            {"input": {"tag": "fire,ice"}},
            {"input": {"tag": "fire，ice"}},
            {"input": {"tag": ["fire", "ice"]}},
            {"input": {}},
            {"input": {"tag": None}},
            {"input": None},
            {"input": ["fire"]},
            {"input": {"ttag": "burn"}},
        ],
        "section_trigger_tags": [
            {"input": {"ttag": "burn"}},
            {"input": {"tag": "fire"}},
            {"input": {"ttag": "burn，fire"}},
            {"input": None},
            {"input": {}},
        ],
        "validate": [
            {"raw": "fire, burn", "label": LABEL},
            {"raw": "Fire", "label": LABEL},
            {"raw": ["ok", "1bad"], "label": LABEL},
            {"raw": None, "label": LABEL},
            {"raw": "中文", "label": "方块“火球”"},
            {"raw": "a" * 33, "label": LABEL},
            {"raw": "fire，burn，", "label": LABEL},
            {"raw": "fire,bad tag", "label": LABEL},
        ],
    }


def python_results(cases):
    """用 Python 版 tag_system 算期望结果（元组统一转列表，方便和 JSON 比较）。"""
    return {
        "tag_max_length": tag_system.TAG_MAX_LENGTH,
        "trigger_tag_field": tag_system.TRIGGER_TAG_FIELD,
        "split": [list(tag_system.split_tag_names(case["input"])) for case in cases["split"]],
        "valid": [bool(tag_system.is_valid_tag(case["input"])) for case in cases["valid"]],
        "merge": [list(tag_system.merge_tags(*case["sources"])) for case in cases["merge"]],
        "section_tags": [list(tag_system.section_tags(case["input"])) for case in cases["section_tags"]],
        "section_trigger_tags": [
            list(tag_system.section_trigger_tags(case["input"]))
            for case in cases["section_trigger_tags"]
        ],
        "validate": [
            list(tag_system.validate_tags(case["raw"], case["label"])) for case in cases["validate"]
        ],
    }


def build_cs_side():
    """编译 C# 对拍工具并运行，读回它算出的结果。"""
    dotnet = shutil.which("dotnet")
    if dotnet is None:
        raise SystemExit("找不到 dotnet 命令：请确认 .NET SDK 已安装并在 PATH 里。")

    GENERATED.mkdir(parents=True, exist_ok=True)
    cases = build_cases()
    CASES_PATH.write_text(json.dumps(cases, ensure_ascii=False, indent=1), encoding="utf-8")

    print("[P1] 编译 C# 对拍工具 ……")
    build = subprocess.run(
        [dotnet, "build", str(CS_PROJECT), "-v", "q", "--nologo"],
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
    )
    if build.returncode != 0:
        print("[P1] C# 编译失败：")
        print(build.stdout)
        print(build.stderr)
        raise SystemExit(1)

    print("[P1] 运行 C# 对拍工具 ……")
    run = subprocess.run(
        [str(CS_EXE), str(CASES_PATH), str(CS_OUT_PATH)],
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
    )
    if run.returncode != 0:
        print("[P1] C# 对拍工具运行失败：")
        print(run.stdout)
        print(run.stderr)
        raise SystemExit(1)

    return cases, json.loads(CS_OUT_PATH.read_text(encoding="utf-8-sig"))


def compare(expected, actual):
    """逐组逐条比较；返回差异列表（空列表 = 全部一致）。"""
    problems = []
    for section in expected:
        expected_section = expected[section]
        actual_section = actual.get(section)
        if expected_section == actual_section:
            continue
        if isinstance(expected_section, list) and isinstance(actual_section, list):
            for index in range(max(len(expected_section), len(actual_section))):
                expected_item = expected_section[index] if index < len(expected_section) else "<缺少>"
                actual_item = actual_section[index] if index < len(actual_section) else "<缺少>"
                if expected_item != actual_item:
                    problems.append(
                        "{}[{}]: Python={!r}  C#={!r}".format(
                            section, index, expected_item, actual_item))
            if len(expected_section) != len(actual_section):
                problems.append(
                    "{}: 条数不同 Python={} C#={}".format(
                        section, len(expected_section), len(actual_section)))
        else:
            problems.append(
                "{}: Python={!r}  C#={!r}".format(section, expected_section, actual_section))
    return problems


def main():
    cases = build_cases()
    expected = python_results(cases)
    _, actual = build_cs_side()

    per_section = " / ".join("{} {}".format(name, len(items)) for name, items in cases.items())
    print("[P1] 用例：{}".format(per_section))
    problems = compare(expected, actual)
    if problems:
        print("[P1] 对比结果：不一致（失败）")
        for problem in problems:
            print("    - " + problem)
        print("P1 VERIFY FAILED")
        return 1

    print("[P1] 对比结果：全部一致（通过）")
    print("P1 VERIFY OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
