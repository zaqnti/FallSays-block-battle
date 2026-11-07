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
import parameter_types  # noqa: E402

# config.py 的导出脚本也在 tools 目录里，导入它来生成“C# 应加载到的数据”的 Python 期望值。
TOOLS = Path(__file__).resolve().parent
sys.path.insert(0, str(TOOLS))
from export_config_data import collect_builtin_data  # noqa: E402

GENERATED = ROOT / "godot" / "tools" / ".generated"
CASES_PATH = GENERATED / "p1_cases.json"
CS_OUT_PATH = GENERATED / "p1_cs_out.json"
CS_PROJECT = ROOT / "godot" / "tools" / "P1Verify" / "P1Verify.csproj"
CS_EXE = ROOT / "godot" / "tools" / "P1Verify" / "bin" / "Debug" / "net8.0" / "P1Verify.exe"
CONFIG_PATH = ROOT / "godot" / "assets" / "data" / "config.json"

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
        "parameter": parameter_cases(),
    }


def config_expected():
    """用 Python 版 config.py 生成“C# 加载 config.json 后应得到的数据”。

    注意两点：
    1. 先做一次 JSON 往返（json.dumps → json.loads）：把 Python 的元组等类型归一化成
       JSON 的列表/数字，和 C# 侧从 JSON 读出来的形状一致；
    2. 方块的 skill_ids / effect_ids 用 Python 版 tag_system.split_tag_names 拆分，
       和 C# 侧 BlockDef 里的拆分规则同源。
    """
    data = json.loads(json.dumps(collect_builtin_data(), ensure_ascii=False))
    blocks = {}
    for block_id, block in data["blocks"].items():
        entry = dict(block)
        entry["skill_ids"] = list(tag_system.split_tag_names(block["技能"]))
        entry["effect_ids"] = list(tag_system.split_tag_names(block["特殊效果"]))
        blocks[block_id] = entry
    return {
        "block_count": len(blocks),
        "constant_count": len(data["constants"]),
        "blocks": blocks,
        "skills": data["skills"],
        "effects": data["effects"],
        "statuses": data["statuses"],
        "constants": data["constants"],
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
        "parameter": parameter_results(cases["parameter"]),
        "config": config_expected(),
    }


def parameter_cases():
    """参数类型（parameter_types.py）的对拍用例：只放输入。"""
    return {
        "resolve_cases": [
            {"input": "target_selector"},
            {"input": "选择目标"},
            {"input": "target_distance"},
            {"input": "距离"},
            {"input": "value_source"},
            {"input": "数值"},
            {"input": "伤害补集"},
            {"input": "unknown_type"},
            {"input": None},
            {"input": 123},
        ],
        "target_reference_fields": [
            {"input": "target_selector"},
            {"input": "distance_to"},
            {"input": "number_source"},
            {"input": "damage_set"},
            {"input": "unknown_type"},
            {"input": None},
        ],
        "validate_cases": [
            {"type_id": "target_selector", "params": {}},
            {"type_id": "选择目标", "params": {"mode": "最近", "team": "敌方"}},
            {"type_id": "target_selector", "params": {"mode": "bogus"}},
            {"type_id": "target_selector", "params": {"target": "target"}},
            {"type_id": "target_selector", "params": {"max_distance": 50}},
            {"type_id": "target_selector", "params": {"max_distance": -1}},
            {"type_id": "target_selector", "params": {"max_distance": "abc"}},
            {"type_id": "target_selector", "params": {"max_distance": True}},
            {"type_id": "target_selector", "params": {"unknown": 1}},
            {"type_id": "target_selector", "params": {"mode": "nearest", "模式": "self"}},
            {"type_id": "distance_to", "params": {}},
            {"type_id": "distance_to", "params": {"target": "自己"}},
            {"type_id": "distance_to", "params": {"target": "nearest_enemy_target"}},
            {"type_id": "distance_to", "params": {"target": 123}},
            {"type_id": "number_source", "params": {}},
            {"type_id": "number_source", "params": {"值": "攻击力", "目标": "目标"}},
            {"type_id": "damage_set", "params": {}},
            {"type_id": "damage_set", "params": {"全集": "失去生命", "排除": "碰撞"}},
            {"type_id": "damage_set", "params": {"全集": "攻击", "排除": "碰撞"}},
            {"type_id": "damage_set", "params": {"全集": "生命减少", "排除": "火焰"}},
            {"type_id": "damage_set", "params": {"yy": "attack", "xx": "fire"}},
            {"type_id": "unknown_type", "params": {}},
            {"type_id": "target_selector", "params": "not a dict"},
            {"type_id": None, "params": {}},
            {"type_id": 123, "params": {}},
        ],
    }


def parameter_results(cases):
    """用 Python 版 parameter_types 算期望结果。"""
    types = {}
    for type_id, spec in parameter_types.PARAMETER_TYPES.items():
        fields = {}
        for name, field in spec["fields"].items():
            fields[name] = {
                "kind": field.get("kind", "choice"),
                "aliases": list(field["aliases"]),
                "choices": dict(field["choices"]) if "choices" in field else None,
                "default": field["default"],
                "min": field.get("min"),
                "max": field.get("max"),
            }
        types[type_id] = {
            "display_name": spec["display_name"],
            "description": spec["description"],
            "fields": fields,
            "has_validate": "validate" in spec,
        }

    validate_results = []
    for case in cases["validate_cases"]:
        canonical_type, canonical, errors = parameter_types.validate_parameter(
            case["type_id"], case["params"])
        validate_results.append({
            "type": canonical_type,
            "params": canonical,
            "errors": errors,
        })

    return {
        "aliases": dict(parameter_types.PARAMETER_TYPE_ALIASES),
        "target_ref_values": dict(parameter_types.TARGET_REF_VALUES),
        "damage_set_contains": {
            universe: list(excludes)
            for universe, excludes in parameter_types.DAMAGE_SET_CONTAINS.items()
        },
        "types": types,
        "resolve_cases": [
            parameter_types.resolve_parameter_type(case["input"])
            for case in cases["resolve_cases"]
        ],
        "target_reference_fields": [
            list(parameter_types.target_reference_fields(case["input"]))
            for case in cases["target_reference_fields"]
        ],
        "validate_cases": validate_results,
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
        [str(CS_EXE), str(CASES_PATH), str(CS_OUT_PATH), str(CONFIG_PATH)],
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


def compare_section(path, expected, actual):
    """递归比较一段结果，返回差异列表（路径写法：parameter.types[x].fields）。"""
    if expected == actual:
        return []
    if isinstance(expected, list) and isinstance(actual, list):
        problems = []
        for index in range(max(len(expected), len(actual))):
            expected_item = expected[index] if index < len(expected) else "<缺少>"
            actual_item = actual[index] if index < len(actual) else "<缺少>"
            problems.extend(compare_section("{}[{}]".format(path, index), expected_item, actual_item))
        return problems
    if isinstance(expected, dict) and isinstance(actual, dict):
        problems = []
        for key in expected:
            if key not in actual:
                problems.append("{}.{}: C# 缺少这一项".format(path, key))
            else:
                problems.extend(
                    compare_section("{}.{}".format(path, key), expected[key], actual[key]))
        for key in actual:
            if key not in expected:
                problems.append("{}.{}: C# 多出这一项".format(path, key))
        return problems
    return ["{}: Python={!r}  C#={!r}".format(path, expected, actual)]


def compare(expected, actual):
    """逐组比较；返回差异列表（空列表 = 全部一致）。"""
    problems = []
    for section in expected:
        problems.extend(compare_section(section, expected[section], actual.get(section)))
    return problems


def main():
    cases = build_cases()
    expected = python_results(cases)
    _, actual = build_cs_side()

    parts = []
    for name, items in cases.items():
        count = sum(len(value) for value in items.values()) if isinstance(items, dict) else len(items)
        parts.append("{} {}".format(name, count))
    config = expected.get("config", {})
    parts.append("config {} 方块 / {} 常量 / {} 技能 / {} 效果 / {} 状态".format(
        config.get("block_count", 0),
        config.get("constant_count", 0),
        len(config.get("skills", {})),
        len(config.get("effects", {})),
        len(config.get("statuses", {})),
    ))
    per_section = " / ".join(parts)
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
