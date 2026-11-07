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
import re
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
import skill_loader  # noqa: E402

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
DATA_DIR = ROOT / "godot" / "assets" / "data"
SKILL_CONFIG_PATH = ROOT / "技能配置.txt"
SKILL_DESCRIPTION_PATH = ROOT / "技能说明配置.txt"
P1_DUMP_SCRIPT = TOOLS / "p1_dump_python_config.py"
DESC_TEMP_DIR = GENERATED / "description_cases"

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
        "skillconfig": skillconfig_cases(),
        "skilltext": skilltext_cases(),
        "skillbuild": skillbuild_cases(),
        "description": description_cases(),
        "startup": startup_cases(),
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
        "skillconfig": skillconfig_expected(cases["skillconfig"]),
        "skilltext": skilltext_results(cases["skilltext"]),
        "skillbuild": skillbuild_expected(cases["skillbuild"]),
        "description": description_expected(cases["description"]),
        "startup": startup_expected(cases["startup"]),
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


def skillconfig_cases():
    """技能配置字段字典（映射表 / map_type / map_params / 引号检查）的对拍用例：只放输入。"""
    return {
        "map_type_cases": [
            {"mapping": "condition", "value": "wait", "label": "触发条件", "line": 1},
            {"mapping": "condition", "value": "等待", "label": "触发条件", "line": 2},
            {"mapping": "condition", "value": "wall", "label": "触发条件", "line": 3},
            {"mapping": "condition", "value": "受击", "label": "触发条件", "line": 4},
            {"mapping": "condition", "value": "bogus", "label": "触发条件", "line": 5},
            {"mapping": "condition", "value": None, "label": "触发条件", "line": 6},
            {"mapping": "condition", "value": 123, "label": "触发条件", "line": 7},
            {"mapping": "effect", "value": "heal", "label": "效果", "line": 8},
            {"mapping": "effect", "value": "伤害", "label": "效果", "line": 9},
            {"mapping": "effect", "value": "Freeze", "label": "效果", "line": 10},
            {"mapping": "effect", "value": "bind", "label": "效果", "line": 11},
            {"mapping": "special", "value": "bind", "label": "特殊效果", "line": 12},
            {"mapping": "special", "value": "绑定", "label": "特殊效果", "line": 13},
            {"mapping": "special", "value": "bogus", "label": "特殊效果", "line": 14},
        ],
        "map_params_cases": [
            {"type": "等待", "params": {"time": 4}, "label": "触发条件", "line": 20},
            {"type": "等待", "params": {"interval": 2.5}, "label": "触发条件", "line": 21},
            {"type": "等待", "params": {"时间": 4}, "label": "触发条件", "line": 22},
            {"type": "等待", "params": {"bogus": 1}, "label": "触发条件", "line": 23},
            {"type": "等待", "params": {}, "label": "触发条件", "line": 24},
            {"type": "受击", "params": {"chance": 0.5, "max_times": 3},
             "label": "触发条件", "line": 25},
            {"type": "接球", "params": {"condition": "after_boost"},
             "label": "触发条件", "line": 26},
            {"type": "阵营数量", "params": {"count": 2, "pole": "positive"},
             "label": "触发条件", "line": 27},
            {"type": "阵营数量", "params": {"数量": 3, "极": "negative"},
             "label": "触发条件", "line": 28},
            {"type": "回复", "params": {"amount": 5, "target": "self"},
             "label": "效果", "line": 29},
            {"type": "回复", "params": {"target": "enemy"}, "label": "效果", "line": 30},
            {"type": "回复", "params": {"target": "nobody"}, "label": "效果", "line": 31},
            {"type": "伤害", "params": {"amount": 3, "target": "目标", "damage_type": "fire",
                                        "damage_kind": "attack", "damage_source": "block"},
             "label": "效果", "line": 32},
            {"type": "伤害", "params": {"伤害": 4, "伤害类型": "普通伤害",
                                        "伤害区分": "失去生命", "伤害来源": "其他"},
             "label": "效果", "line": 33},
            {"type": "冰冻", "params": {"slow_seconds": 1, "freeze_seconds": 2},
             "label": "效果", "line": 34},
            {"type": "冰冻", "params": {"slow_seconds": 1, "冰冻秒数": 3},
             "label": "效果", "line": 35},
            {"type": "不存在的类型", "params": {"x": 1}, "label": "效果", "line": 36},
            {"type": "回复", "params": {"time": 1}, "label": "效果", "line": 37},
            {"type": "绑定", "params": {"bind": "火焰方块"}, "label": "特殊效果", "line": 38},
        ],
        "check_quoted_cases": [
            {"value": "self", "label": LABEL, "line": 40},
            {"value": {"__quoted__": "self"}, "label": LABEL, "line": 41},
            {"value": {"__quoted__": "自己"}, "label": LABEL, "line": 42},
            {"value": {"__quoted__": ""}, "label": LABEL, "line": 43},
            {"value": [{"__quoted__": "self"}, {"__quoted__": "自己"}, "target"],
             "label": "列表", "line": 44},
            {"value": {"target": {"__quoted__": "self"}, "x": {"__quoted__": "中文"}},
             "label": "字典", "line": 45},
            {"value": {"target": {"__quoted__": "self"}, "y": [{"__quoted__": "enemy"}]},
             "label": "嵌套", "line": 46},
            {"value": 123, "label": "数字", "line": 47},
            {"value": [{"__quoted__": "a"}, {"__quoted__": "b"}], "label": "多个", "line": 48},
        ],
    }


def skillconfig_expected(cases):
    """用 Python 版 skill_loader 算映射表与三类校验用例的期望结果。"""
    mappings = {
        "condition_types": dict(skill_loader.CONDITION_TYPES),
        "effect_types": dict(skill_loader.EFFECT_TYPES),
        "special_types": dict(skill_loader.SPECIAL_TYPES),
        "param_maps": {
            name: dict(mapping) for name, mapping in skill_loader.PARAM_MAPS.items()
        },
        "target_values": dict(skill_loader.TARGET_VALUES),
        "pole_values": dict(skill_loader.POLE_VALUES),
        "ball_condition_values": dict(skill_loader.BALL_CONDITION_VALUES),
        "damage_type_values": dict(skill_loader.DAMAGE_TYPE_VALUES),
        "damage_kind_values": dict(skill_loader.DAMAGE_KIND_VALUES),
        "damage_source_values": dict(skill_loader.DAMAGE_SOURCE_VALUES),
        "numeric_effect_param_keys": sorted(skill_loader.NUMERIC_EFFECT_PARAM_KEYS),
        "numeric_parameter_types": list(skill_loader.NUMERIC_PARAMETER_TYPES),
    }
    mappings_by_name = {
        "condition": skill_loader.CONDITION_TYPES,
        "effect": skill_loader.EFFECT_TYPES,
        "special": skill_loader.SPECIAL_TYPES,
    }

    map_type_results = []
    for case in cases["map_type_cases"]:
        try:
            result = skill_loader.map_type(
                case["value"], mappings_by_name[case["mapping"]],
                case["label"], case["line"])
            map_type_results.append({"ok": True, "result": result})
        except skill_loader.ParseError as exc:
            map_type_results.append({"ok": False, "error_line": exc.line})

    map_params_results = []
    for case in cases["map_params_cases"]:
        try:
            result = skill_loader.map_params(
                case["type"], case["params"], case["label"], case["line"])
            map_params_results.append({"ok": True, "params": result})
        except skill_loader.ParseError as exc:
            map_params_results.append({"ok": False, "error_line": exc.line})

    check_quoted_results = []
    for case in cases["check_quoted_cases"]:
        errors = []
        skill_loader._check_quoted_values(
            _decode_skill_value(case["value"]), case["label"], case["line"], errors)
        check_quoted_results.append({"error_count": len(errors)})

    return {
        "mappings": mappings,
        "map_type_cases": map_type_results,
        "map_params_cases": map_params_results,
        "check_quoted_cases": check_quoted_results,
    }


def _decode_skill_value(value):
    """把用例里的值还原成 Python 值：{"__quoted__": 文字} → QuotedString。"""
    if isinstance(value, dict):
        if set(value.keys()) == {"__quoted__"}:
            return skill_loader.QuotedString(value["__quoted__"])
        return {key: _decode_skill_value(item) for key, item in value.items()}
    if isinstance(value, list):
        return [_decode_skill_value(item) for item in value]
    return value


def skilltext_cases():
    """技能文本（词法器 / 语法解析器，对应 skill_loader.py）的对拍用例：只放输入文本。"""
    token_texts = [
        'skill: rehealth, { display_name: "回血" }',
        "# 这是注释\n// 这也是注释\nskill: demo { }",
        "skill： demo，｛ display_name：“回血” ｝",
        "{ 4, -3, 2.5, 007, 0 }",
        "'abc' \"def\" \"a\\\"b\" 'c\\'d'",
        "true false null",
        "中文没引号",
        "\"没有结束",
        "\"跨行\n字符串\"",
        "x @ y",
        "a\nb\n  c1  ",
        "tag: [fire, burn]",
        "3.5.6",
        "\\",
    ]
    document_texts = [
        # 1. 常见完整写法：触发条件/效果/特殊效果 + 技能自己的 tag
        """
skill: rehealth, {
    display_name: "回血",
    description: "每隔 4 秒回复 6 点生命",
    tag: "sustain, heal",
    condition: [
        { type: wait, { time: 4 } },
    ],
    effect: { type: heal, tag: "heal,life", { amount: 6, target: self } },
    special: { type: bind, tag: "restriction", { bind: "火焰方块" } }
}
""",
        # 2. 中文键名（必须加引号）也能读
        """
skill: demo {
    display_name: "演示",
    description: "演示技能",
    "触发条件": { type: wait, { time: 1 } },
    "效果": { type: heal, { amount: 3, target: self } }
}
""",
        # 3. 一行写法 + 省略逗号
        """
skill: demo { display_name: "演示" description: "说明" condition: { type: wait { time: 2 } } effect: { type: heal { amount: 1, target: self } } }
""",
        # 4. parameter 别名定义 + 技能里引用别名
        """
parameter: my_target, {
    type: target_selector,
    { target: self }
}
skill: demo {
    display_name: "演示",
    description: "说明",
    condition: { type: wait, { time: 1 } },
    effect: { type: heal, { amount: 3, target: my_target } }
}
""",
        # 5. 各种标量值：小数 / 布尔 / null / 负数
        """
skill: demo {
    display_name: "演示",
    description: "说明",
    condition: { type: wait, { time: 2.5, flag: true, empty: null, negative: -4 } },
    effect: { type: heal, { amount: 3, target: self } }
}
""",
        # 6. bind 一次写多个方块名
        """
skill: demo {
    display_name: "演示",
    description: "说明",
    condition: { type: wait, { time: 1 } },
    effect: { type: heal, { amount: 1 } },
    special: { type: bind, { bind: "火焰方块", "冰块" } }
}
""",
        # 7. 报错：技能重复
        """
skill: demo { display_name: "演示" }
skill: demo { display_name: "演示2" }
""",
        # 8. 报错：参数别名重复
        """
parameter: same { type: damage_set, { } }
parameter: same { type: damage_set, { } }
""",
        # 9. 报错：字段后面少写冒号
        """
skill: demo {
    display_name "演示"
}
""",
        # 10. 报错：英文技能名不要加引号
        'skill: "demo" { }\n',
        # 11. 报错：技能内容缺少结束的 }
        'skill: demo { display_name: "演示"\n',
        # 12. 报错：触发条件缺少 type
        """
skill: demo {
    display_name: "演示",
    condition: { { time: 2 } },
    effect: { type: heal, { amount: 1 } }
}
""",
        # 13. 真实文件：技能配置.txt 全文
        (ROOT / "技能配置.txt").read_text(encoding="utf-8-sig"),
    ]
    return {
        "token_cases": [{"text": text} for text in token_texts],
        "document_cases": [{"text": text} for text in document_texts],
    }


def skilltext_results(cases):
    """用 Python 版 skill_loader 算技能文本用例的期望结果。"""
    token_results = []
    for case in cases["token_cases"]:
        try:
            tokens = skill_loader.tokenize(case["text"])
            token_results.append({
                "ok": True,
                "tokens": [
                    [token.kind, _jsonable(token.value), token.line] for token in tokens
                ],
            })
        except skill_loader.ParseError as exc:
            token_results.append({
                "ok": False,
                "error_line": exc.line,
                "error_message": str(exc),
            })

    document_results = []
    for case in cases["document_cases"]:
        try:
            parser = skill_loader.Parser(skill_loader.tokenize(case["text"]))
            skills, parameters = parser.parse_document()
            document_results.append({
                "ok": True,
                "skills": _jsonable(skills),
                "parameters": _jsonable(parameters),
            })
        except skill_loader.ParseError as exc:
            document_results.append({
                "ok": False,
                "error_line": exc.line,
                "error_message": str(exc),
            })

    return {"token_cases": token_results, "document_cases": document_results}


def _jsonable(value):
    """把 Python 解析结果转成 JSON 能表示的形状：QuotedString → str、元组 → 列表、字典键 → str。"""
    if isinstance(value, skill_loader.QuotedString):
        return str(value)
    if isinstance(value, dict):
        return {str(key): _jsonable(item) for key, item in value.items()}
    if isinstance(value, (list, tuple)):
        return [_jsonable(item) for item in value]
    return value


def compare_skilltext(expected, actual):
    """比技能文本用例：正常用例逐条深度比较；报错用例只比“是否报错 + 行号”。"""
    problems = []
    if not isinstance(actual, dict):
        return ["skilltext: C# 结果缺少这一项"]

    for group in ("token_cases", "document_cases"):
        expected_list = expected.get(group, [])
        actual_list = actual.get(group, [])
        if len(expected_list) != len(actual_list):
            problems.append(
                "skilltext.{}: 用例数不一致：Python={} C#={}".format(
                    group, len(expected_list), len(actual_list)))
            continue

        for index, (expected_item, actual_item) in enumerate(
                zip(expected_list, actual_list)):
            path = "skilltext.{}[{}]".format(group, index)
            expected_ok = bool(expected_item.get("ok"))
            actual_ok = bool(actual_item.get("ok")) if isinstance(actual_item, dict) else False
            if expected_ok != actual_ok:
                problems.append(
                    "{}: 是否报错不一致：Python={} C#={}".format(
                        path, expected_ok, actual_ok))
                continue

            if not expected_ok:
                # 用户 2026-11-07 拍板：报错文字不要求逐字一致，只比行号。
                if expected_item.get("error_line") != actual_item.get("error_line"):
                    problems.append(
                        "{}: 报错行号不一致：Python={!r} C#={!r}".format(
                            path,
                            expected_item.get("error_line"),
                            actual_item.get("error_line")))
                continue

            if group == "token_cases":
                if expected_item.get("tokens") != actual_item.get("tokens"):
                    problems.append(
                        "{}: token 序列不一致：Python={!r} C#={!r}".format(
                            path,
                            expected_item.get("tokens"),
                            actual_item.get("tokens")))
            else:
                problems.extend(compare_section(
                    path + ".skills",
                    expected_item.get("skills"),
                    actual_item.get("skills")))
                problems.extend(compare_section(
                    path + ".parameters",
                    expected_item.get("parameters"),
                    actual_item.get("parameters")))

    return problems


# ======================================================================
# 技能构建（skill_loader.py 的 build_skill / parse_skills / load_skill_file）对拍
# ======================================================================

def _quoted(text):
    """用例里的“带引号文字”标记，和 C# 侧 DecodeSkillValue 的约定一致。"""
    return {"__quoted__": text}


def _build_case(name, fields):
    """构造一条 build_skill 用例。"""
    return {"name": name, "fields": fields}


def _trigger_section(kind="wait", params=None, line=10, **extra):
    """构造一个触发条件段落（build_skill 用例用）。"""
    section = {"type": kind, "params": {"time": 2} if params is None else params, "line": line}
    section.update(extra)
    return section


def _effect_section(kind="heal", params=None, line=12, **extra):
    """构造一个效果段落（build_skill 用例用）。"""
    section = {
        "type": kind,
        "params": {"amount": 3, "target": "self"} if params is None else params,
        "line": line,
    }
    section.update(extra)
    return section


def skillbuild_cases():
    """技能构建用例：只放输入。fields 里的“带引号文字”用 {"__quoted__": 文字} 标记。"""
    build_skill_cases = [
        # 1. 合法的最小技能：文字、极性、tag、触发条件、效果都齐全。
        _build_case("heal_self", {
            "display_name": _quoted("回血"),
            "description": _quoted("回复少量生命"),
            "polarity": "good",
            "tag": ["sustain"],
            "触发条件": [_trigger_section()],
            "效果": [_effect_section(tag=["heal", "life"])],
        }),
        # 2. display_name/description 都没写：两条错误。
        _build_case("no_texts", {
            "触发条件": [_trigger_section()],
            "效果": [_effect_section()],
        }),
        # 3. display_name 裸写：文字必须加引号。
        _build_case("bare_display_name", {
            "display_name": "heal_self",
            "description": _quoted("说明"),
            "触发条件": [_trigger_section()],
            "效果": [_effect_section()],
        }),
        # 4. polarity 加了引号 / 写成数字：各一条错误。
        _build_case("quoted_polarity", {
            "display_name": _quoted("回血"),
            "description": _quoted("说明"),
            "polarity": _quoted("good"),
            "触发条件": [_trigger_section()],
            "效果": [_effect_section()],
        }),
        _build_case("numeric_polarity", {
            "display_name": _quoted("回血"),
            "description": _quoted("说明"),
            "polarity": 1,
            "触发条件": [_trigger_section()],
            "效果": [_effect_section()],
        }),
        # 5. ttag 写在技能顶层：只能写在触发条件里。
        _build_case("top_level_ttag", {
            "display_name": _quoted("回血"),
            "description": _quoted("说明"),
            "ttag": ["fire"],
            "触发条件": [_trigger_section()],
            "效果": [_effect_section()],
        }),
        # 6. 触发条件写 tag（应该写 ttag）；写 ttag 合法并进入技能结构。
        _build_case("trigger_with_tag", {
            "display_name": _quoted("回血"),
            "description": _quoted("说明"),
            "触发条件": [_trigger_section(tag=["fire"])],
            "效果": [_effect_section()],
        }),
        _build_case("trigger_with_ttag", {
            "display_name": _quoted("回血"),
            "description": _quoted("说明"),
            "触发条件": [_trigger_section(ttag=["fire"])],
            "效果": [_effect_section()],
        }),
        # 7. 效果写 ttag（应该写 tag）；效果写 tag 合法。
        _build_case("effect_with_ttag", {
            "display_name": _quoted("回血"),
            "description": _quoted("说明"),
            "触发条件": [_trigger_section()],
            "效果": [_effect_section(ttag=["fire"])],
        }),
        _build_case("effect_with_tag", {
            "display_name": _quoted("回血"),
            "description": _quoted("说明"),
            "触发条件": [_trigger_section()],
            "效果": [_effect_section(tag=["heal"])],
        }),
        # 8. 特殊效果：绑定火焰方块。
        _build_case("with_special", {
            "display_name": _quoted("回血"),
            "description": _quoted("说明"),
            "触发条件": [_trigger_section()],
            "效果": [_effect_section()],
            "特殊效果": [
                {"type": "bind", "params": {"bind": _quoted("火焰方块")}, "line": 30},
            ],
        }),
        # 9. 未知类型 / 未知参数：各一条错误（带行号）。
        _build_case("unknown_condition", {
            "display_name": _quoted("回血"),
            "description": _quoted("说明"),
            "触发条件": [_trigger_section(kind="bogus")],
            "效果": [_effect_section()],
        }),
        _build_case("unknown_effect_param", {
            "display_name": _quoted("回血"),
            "description": _quoted("说明"),
            "触发条件": [_trigger_section()],
            "效果": [_effect_section(params={"bogus": 1})],
        }),
        # 10. 参数值写成英文引号文字：引号检查报错，但类型映射照常进行。
        _build_case("quoted_english_param", {
            "display_name": _quoted("回血"),
            "description": _quoted("说明"),
            "触发条件": [_trigger_section()],
            "效果": [_effect_section(params={"amount": 3, "target": _quoted("self")})],
        }),
        # 11. tag 写法不合法。
        _build_case("bad_tag", {
            "display_name": _quoted("回血"),
            "description": _quoted("说明"),
            "tag": ["Bad"],
            "触发条件": [_trigger_section()],
            "效果": [_effect_section()],
        }),
        # 12. 触发条件/效果都没写。
        _build_case("no_sections", {
            "display_name": _quoted("空技能"),
            "description": _quoted("什么也不做"),
        }),
    ]

    # 一份语法完全正确的小配置：参数别名 + 参数套参数 + 一个技能。
    valid_text = """
parameter: self_target, {
    type: target_selector,
    {
        mode: self
    }
},

parameter: nearest_enemy_target, {
    type: target_selector,
    {
        mode: nearest,
        team: enemy
    }
},

parameter: distance_to_nearest_enemy, {
    type: distance_to,
    {
        target: nearest_enemy_target
    }
},

skill: test_shot, {
    display_name: "测试射击",
    description: "向最近的敌人开火",
    polarity: bad,
    condition: {
        type: wait,
        {
            time: 3
        }
    }
    effect: {
        type: damage,
        tag: "attack",
        {
            amount: distance_to_nearest_enemy,
            target: nearest_enemy_target,
            damage_type: fire
        }
    }
}
"""

    parse_skills_cases = [
        # 1. 完全合法的小配置。
        {"text": valid_text},
        # 2. 参数别名的可选值写错：启动报一条错（带行号）。
        {"text": """
parameter: bad_target, {
    type: target_selector,
    {
        mode: bogus
    }
},
"""},
        # 3. distance_to 引用了不存在的参数别名：跨引用检查报错（没有行号）。
        {"text": """
parameter: d, {
    type: distance_to,
    {
        target: missing
    }
},
"""},
        # 4. 效果目标写了非 target_selector 类型的别名。
        {"text": """
parameter: d, {
    type: number_source,
    {
        value: initial_max_hp
    }
},
skill: s, {
    display_name: "x",
    description: "y",
    condition: {
        type: wait,
        {
            time: 1
        }
    }
    effect: {
        type: heal,
        {
            amount: 2,
            target: d
        }
    }
}
"""},
        # 5. 数字参数写成非数字类型的参数别名。
        {"text": """
parameter: t, {
    type: target_selector,
    {
        mode: self
    }
},
skill: s, {
    display_name: "x",
    description: "y",
    condition: {
        type: wait,
        {
            time: 1
        }
    }
    effect: {
        type: heal,
        {
            amount: t,
            target: t
        }
    }
}
"""},
        # 6. 连语法都读不通：一条语法错误。
        {"text": "skill: {"},
        # 7. 空文本：没有技能也没有错误。
        {"text": ""},
        # 8. 真实技能配置文件全文：只有内置回血技能 + 11 个参数别名 + 0 错误。
        {"text": (ROOT / "技能配置.txt").read_text(encoding="utf-8-sig")},
    ]

    return {
        "build_skill_cases": build_skill_cases,
        "parse_skills_cases": parse_skills_cases,
        "load_skill_file_cases": [
            {"path": "技能配置.txt"},
            {"path": ""},
            {"path": "对拍不存在的文件.txt"},
        ],
    }


def _error_lines(errors):
    """从中文错误文字里取出“第 N 行”的 N；没有行号就给 None（和 C# 侧一致）。"""
    lines = []
    for message in errors:
        match = re.search(r"第\s*(\d+)\s*行", str(message))
        lines.append(int(match.group(1)) if match else None)
    return lines


def skillbuild_expected(cases):
    """用 Python 版 skill_loader 算技能构建用例的期望结果。"""
    build_results = []
    for case in cases["build_skill_cases"]:
        fields = _decode_skill_value(case["fields"])
        errors = []
        skill = skill_loader.build_skill(case["name"], fields, errors)
        build_results.append({
            "skill": _jsonable(skill),
            "error_count": len(errors),
            "error_lines": _error_lines(errors),
        })

    parse_results = []
    for case in cases["parse_skills_cases"]:
        skills, parameters, errors = skill_loader.parse_skills(case["text"])
        parse_results.append({
            "skills": _jsonable(skills),
            "parameters": _jsonable(parameters),
            "error_count": len(errors),
            "error_lines": _error_lines(errors),
        })

    load_results = []
    for case in cases["load_skill_file_cases"]:
        path = case["path"]
        full_path = str(ROOT / path) if path else path
        skills, parameters, errors = skill_loader.load_skill_file(full_path)
        load_results.append({
            "skills": _jsonable(skills),
            "parameters": _jsonable(parameters),
            "error_count": len(errors),
            "error_lines": _error_lines(errors),
        })

    return {
        "build_skill_cases": build_results,
        "parse_skills_cases": parse_results,
        "load_skill_file_cases": load_results,
    }


def description_cases():
    """技能说明配置（load_description_file）的对拍用例：只放输入。"""
    real_text = (ROOT / "技能说明配置.txt").read_text(encoding="utf-8-sig")
    return {
        "parse_cases": [
            {"text": "[技能]\napply_freeze = 冰冻：减速\n"},
            {"text": "[技能]\nfoo = 甲\nbar = 乙\n[特殊效果]\neff = 丙\n[buff]\nst = 丁\n"},
            {"text": "[技能]\nfoo ＝ 全角等号\n"},
            {"text": "[技能]\nBad_Id = 名字\n"},
            {"text": "[技能]\nfoo =   \n"},
            {"text": "[未知]\nfoo = x\n"},
            {"text": "foo = x\n"},
            {"text": "[技能]\nfoo = 甲\nfoo = 乙\n"},
            {"text": "[技能]\njust_text\n"},
            {"text": "# 注释\n\n[技能]\n# 注释\nfoo = 甲\n"},
            {"text": "[技能]\r\nfoo = 甲\r\n"},
            {"text": real_text},
        ],
        "load_cases": [
            {"path": str(SKILL_DESCRIPTION_PATH)},
            {"path": ""},
            {"path": str(ROOT / "对拍不存在的说明配置.txt")},
        ],
    }


def _description_result(descriptions):
    """把 load_description_file 的返回值转成和 C# 侧相同的对拍形状。"""
    skill_descriptions, effect_descriptions, buff_descriptions, errors = descriptions
    return {
        "skill_descriptions": dict(skill_descriptions),
        "effect_descriptions": dict(effect_descriptions),
        "buff_descriptions": dict(buff_descriptions),
        "error_count": len(errors),
        "error_lines": _error_lines(errors),
    }


def description_expected(cases):
    """用 Python 版 load_description_file 算说明配置用例的期望结果。"""
    DESC_TEMP_DIR.mkdir(parents=True, exist_ok=True)
    parse_results = []
    for index, case in enumerate(cases["parse_cases"]):
        temp_path = DESC_TEMP_DIR / "case_{}.txt".format(index)
        # newline="" 防止 Windows 把 \n 再转成 \r\n（CRLF 用例要原样写盘）。
        with open(temp_path, "w", encoding="utf-8-sig", newline="") as handle:
            handle.write(case["text"])
        parse_results.append(_description_result(
            skill_loader.load_description_file(str(temp_path))))

    load_results = []
    for case in cases["load_cases"]:
        load_results.append(_description_result(
            skill_loader.load_description_file(case["path"])))

    return {"parse_cases": parse_results, "load_cases": load_results}


def startup_cases():
    """启动合并（config.json + 两份文本配置）的对拍用例：三个路径，空串表示该文件缺失。"""
    return [
        {
            "config": str(CONFIG_PATH),
            "skills": str(SKILL_CONFIG_PATH),
            "descriptions": str(SKILL_DESCRIPTION_PATH),
        },
        {"config": str(CONFIG_PATH), "skills": "", "descriptions": ""},
        {"config": str(CONFIG_PATH), "skills": str(SKILL_CONFIG_PATH), "descriptions": ""},
        {"config": str(CONFIG_PATH), "skills": "", "descriptions": str(SKILL_DESCRIPTION_PATH)},
    ]


def startup_expected(cases):
    """每个用例起一个独立 Python 进程，拿 config.py 启动合并后的真实结果。"""
    results = []
    for index, case in enumerate(cases):
        out_path = GENERATED / "python_startup_{}.json".format(index)
        command = [
            sys.executable,
            str(P1_DUMP_SCRIPT),
            str(out_path),
            case["skills"],
            case["descriptions"],
        ]
        run = subprocess.run(
            command,
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            cwd=str(ROOT),
        )
        if run.returncode != 0:
            print("[P1] Python 启动快照生成失败：")
            print(run.stdout)
            print(run.stderr)
            raise SystemExit(1)
        data = json.loads(out_path.read_text(encoding="utf-8"))
        results.append({
            "skills": json.loads(json.dumps(data["skills"], ensure_ascii=False)),
            "effects": json.loads(json.dumps(data["effects"], ensure_ascii=False)),
            "statuses": json.loads(json.dumps(data["statuses"], ensure_ascii=False)),
            "parameter_aliases": json.loads(json.dumps(
                data["parameter_aliases"], ensure_ascii=False)),
            "error_count": len(data["errors"]),
            "error_lines": _error_lines(data["errors"]),
        })
    return results


def check_synced_text_configs():
    """Godot 资源目录里的两份文本配置必须和仓库根的同名文件逐字节一致。"""
    problems = []
    for name in ("技能配置.txt", "技能说明配置.txt"):
        source = ROOT / name
        target = DATA_DIR / name
        if not target.exists():
            problems.append(
                "{} 不存在，请先运行 runtime\\python.exe tools\\export_config_data.py".format(target))
        elif source.read_bytes() != target.read_bytes():
            problems.append(
                "{} 与仓库根的同名文件不一致，请重新运行 tools/export_config_data.py".format(target))
    return problems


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
        cwd=str(ROOT),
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
        if section == "skilltext":
            # 技能文本用例单独比：报错文字不要求逐字一致，只比行号。
            continue
        problems.extend(compare_section(section, expected[section], actual.get(section)))
    problems.extend(compare_skilltext(expected.get("skilltext", {}), actual.get("skilltext")))
    return problems


def main():
    cases = build_cases()

    # 先检查 Godot 资源目录里的两份文本配置是不是从仓库根同步过来的最新副本。
    sync_problems = check_synced_text_configs()
    if sync_problems:
        print("[P1] 文本配置副本检查失败：")
        for problem in sync_problems:
            print("    - " + problem)
        return 1

    expected = python_results(cases)
    _, actual = build_cs_side()

    parts = []
    for name, items in cases.items():
        if name == "skillbuild":
            summary = expected["skillbuild"]
            parts.append("skillbuild 构建 {} / 解析 {} / 加载 {}".format(
                len(summary["build_skill_cases"]),
                len(summary["parse_skills_cases"]),
                len(summary["load_skill_file_cases"])))
            continue
        if name == "description":
            summary = expected["description"]
            parts.append("description 解析 {} / 加载 {}".format(
                len(summary["parse_cases"]), len(summary["load_cases"])))
            continue
        if name == "startup":
            parts.append("startup {}".format(len(expected["startup"])))
            continue
        if name == "skillconfig":
            summary = expected["skillconfig"]
            parts.append("skillconfig 映射表 {} / 类型 {} / 参数 {} / 引号 {}".format(
                len(summary["mappings"]),
                len(summary["map_type_cases"]),
                len(summary["map_params_cases"]),
                len(summary["check_quoted_cases"])))
            continue
        if name == "skilltext":
            parts.append("skilltext 词法 {} / 解析 {}".format(
                len(items["token_cases"]), len(items["document_cases"])))
            continue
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
