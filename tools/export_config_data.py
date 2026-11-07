# -*- coding: utf-8 -*-
"""把 config.py 的“纯数据”导出成 Godot C# 版读取的 JSON。

为什么需要它：
    P1 数据层的目标，是让 Godot C# 版拥有和 Python 版完全一致的数据。
    config.py 有 500 多个常量，还有方块图鉴 / 技能图鉴 / 特殊效果图鉴 / 状态图鉴，
    逐条手抄进 C# 很容易抄错；这里让 Python 解释器直接读 config.py 的变量值，
    导出成一份 JSON 数据文件（godot/assets/data/config.json），C# 版启动时读它
    （见 godot/scripts/Domain/ConfigData.cs）。

为什么导出“内置原始数据”而不是“合并后的数据”：
    config.py 在 import 时会调用 skill_loader 读取 技能配置.txt / 技能说明配置.txt，
    把自定义技能和说明合并进 SKILL_DEFS / EFFECT_DEFS。合并逻辑必须由 C# 侧自己重写
    （玩家要能直接改 技能配置.txt），属于 P1 切片 3b；所以这里先“打桩”，让两个读取
    函数返回空结果，导出的就是 config.py 文件里写死的原始图鉴。

输出是否可重复：可以。文件里没有时间戳，同样的 config.py 永远生成同样的 JSON。
输出能否手改：不要手改。它是迁移产物；要改数值请改 config.py 后重新导出，
              并用 runtime\\python.exe tools\\p1_verify.py 对拍验证。

用法（在仓库根目录运行，必须用项目自带的 Python）：
    runtime\\python.exe tools\\export_config_data.py
"""

from __future__ import annotations

import json
import shutil
import sys
from pathlib import Path
from types import ModuleType

# Windows 控制台默认是 GBK，中文会乱码 / 报错：统一按 UTF-8 输出。
if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

ROOT = Path(__file__).resolve().parent.parent
if str(ROOT) not in sys.path:
    sys.path.insert(0, str(ROOT))

# —— 打桩：必须在 import config 之前替换 skill_loader 的读取函数 ——
# config.py 顶部有 `import skill_loader`，我们先把 skill_loader 导进来改掉函数，
# 再 import config，config 拿到的就是打过桩的模块，合并逻辑不会被触发。
import skill_loader  # noqa: E402

_ORIGINAL_LOAD_SKILL_FILE = skill_loader.load_skill_file
_ORIGINAL_LOAD_DESCRIPTION_FILE = skill_loader.load_description_file

skill_loader.load_skill_file = lambda path: ({}, {}, [])
skill_loader.load_description_file = lambda path: ({}, {}, {}, [])

import config  # noqa: E402  必须在打桩之后 import

# 恢复原函数：本模块也会被 tools/p1_verify.py 导入，打桩不能泄漏出去。
skill_loader.load_skill_file = _ORIGINAL_LOAD_SKILL_FILE
skill_loader.load_description_file = _ORIGINAL_LOAD_DESCRIPTION_FILE

OUT_PATH = ROOT / "godot" / "assets" / "data" / "config.json"

# 玩家可编辑的文本配置：Godot 版要放进游戏数据目录（res://assets/data/），
# 迁移期以仓库根的文件为唯一数据源，这里每次导出时复制一份过去，避免两份内容不一致。
TEXT_CONFIG_FILES = ("技能配置.txt", "技能说明配置.txt")

# 这四个变量导出成 JSON 的独立小节（不混在 constants 里，方便 C# 侧写强类型读取代码）。
STRUCTURED_SECTIONS = {
    "小球图鉴": "blocks",
    "SKILL_DEFS": "skills",
    "EFFECT_DEFS": "effects",
    "STATUS_DEFS": "statuses",
}

# 这些名字不导出，各自有原因（见右）。
EXCLUDED_NAMES = {
    "PARAMETER_ALIASES": "由 技能配置.txt 解析得到，P1 切片 3b 在 C# 侧重算",
    "SKILL_CONFIG_ERRORS": "由 技能配置.txt 解析得到，P1 切片 3b 在 C# 侧重算",
    "DESCRIPTION_ERRORS": "由 技能说明配置.txt 解析得到，P1 切片 3b 在 C# 侧重算",
    "SKILL_CONFIG_FILE": "本机绝对路径，C# 侧按自己的数据目录解析",
    "SKILL_DESCRIPTION_FILE": "本机绝对路径，C# 侧按自己的数据目录解析",
}

# 方块图鉴每个方块必须有的字段（和 主程序.py / 机制约定 里的约定一致）。
BLOCK_FIELDS = (
    "speed",
    "size",
    "mass",
    "hitbox_type",
    "texture",
    "max_hp",
    "hp",
    "attack",
    "defense",
    "price",
    "技能",
    "特殊效果",
    "tag",
)


def _check_json_keys(value, path):
    """JSON 只允许字符串做对象的键；int 键会被 json 悄悄转成字符串，必须在导出前拦住。"""
    if isinstance(value, dict):
        for key, item in value.items():
            if not isinstance(key, str):
                raise ValueError(
                    "{} 里有不是字符串的键：{!r}（JSON 对象只能用字符串做键）。".format(path, key))
            _check_json_keys(item, "{}[{}]".format(path, key))
    elif isinstance(value, (list, tuple)):
        for index, item in enumerate(value):
            _check_json_keys(item, "{}[{}]".format(path, index))


def _check_blocks(blocks):
    """方块图鉴字段是固定 13 个：缺字段或多字段都当场报错，避免数据悄悄漂移。"""
    for block_id, block in blocks.items():
        if not isinstance(block, dict):
            raise ValueError("方块图鉴“{}”不是字典。".format(block_id))
        missing = [name for name in BLOCK_FIELDS if name not in block]
        extra = [name for name in block if name not in BLOCK_FIELDS]
        if missing:
            raise ValueError("方块图鉴“{}”缺少字段：{}。".format(block_id, "、".join(missing)))
        if extra:
            raise ValueError("方块图鉴“{}”多出字段：{}。".format(block_id, "、".join(extra)))


def collect_builtin_data():
    """收集 config.py 里的内置数据，返回可以直接 json.dumps 的字典。"""
    data = {
        "meta": {
            "source": "config.py",
            "generator": "tools/export_config_data.py",
            "note": "迁移产物：由 Python 版 config.py 导出，不要手改；改数值请改 config.py 后重新导出。",
        },
        "constants": {},
        "blocks": {},
        "skills": {},
        "effects": {},
        "statuses": {},
    }

    # 1) 四个结构化图鉴：整段导出（C# 侧对 blocks 用强类型类，其它三节先按原始结构保存）。
    for python_name, json_name in STRUCTURED_SECTIONS.items():
        if not hasattr(config, python_name):
            raise ValueError("config.py 里找不到变量“{}”。".format(python_name))
        data[json_name] = getattr(config, python_name)
    _check_blocks(data["blocks"])

    # 2) 其余公开常量：按 config.py 里的定义顺序导出。
    for name, value in vars(config).items():
        if name.startswith("_"):
            continue  # 下划线开头的是私有变量（含 _CUSTOM_SKILLS、_DESCRIPTION_*）
        if isinstance(value, ModuleType):
            continue  # 模块（如 os、skill_loader）不是数据
        if callable(value):
            continue  # 函数 / 类不是数据
        if name in STRUCTURED_SECTIONS or name in EXCLUDED_NAMES:
            continue
        data["constants"][name] = value

    # 3) 导出前自检：键必须全是字符串、值必须能序列化成 JSON。
    _check_json_keys(data, "config")
    for name, value in data["constants"].items():
        try:
            json.dumps(value, ensure_ascii=False)
        except TypeError as error:
            raise ValueError(
                "常量“{}”不是能写进 JSON 的数据（{}）。".format(name, error)) from error

    data["meta"]["counts"] = {
        "constants": len(data["constants"]),
        "blocks": len(data["blocks"]),
        "skills": len(data["skills"]),
        "effects": len(data["effects"]),
        "statuses": len(data["statuses"]),
    }
    return data


def main():
    data = collect_builtin_data()
    OUT_PATH.parent.mkdir(parents=True, exist_ok=True)
    text = json.dumps(data, ensure_ascii=False, indent=1) + "\n"
    OUT_PATH.write_text(text, encoding="utf-8")

    counts = data["meta"]["counts"]
    print("[导出] 目标文件：{}".format(OUT_PATH.relative_to(ROOT)))
    print(
        "[导出] 常量 {constants} 条 / 方块 {blocks} 个 / 技能 {skills} 个 / "
        "特殊效果 {effects} 个 / 状态 {statuses} 个".format(**counts))
    print("[导出] 文件大小：{} 字节".format(OUT_PATH.stat().st_size))

    # 同步玩家可编辑的文本配置（Godot 启动时读 res://assets/data/ 下的这两份）。
    for file_name in TEXT_CONFIG_FILES:
        source = ROOT / file_name
        target = OUT_PATH.parent / file_name
        shutil.copyfile(source, target)
        print("[导出] 已同步文本配置：{} → {}".format(
            source.name, target.relative_to(ROOT)))


if __name__ == "__main__":
    main()
