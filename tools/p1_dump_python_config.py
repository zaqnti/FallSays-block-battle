# -*- coding: utf-8 -*-
"""P1 切片 3b-4 对拍用的“Python 侧启动后配置快照”。

为什么单独写一个脚本（而不是在 tools/p1_verify.py 里直接 import config）：
    tools/export_config_data.py 为了让 config.py 只导出“内置原始数据”，
    在 import config 之前把 skill_loader 的读取函数打了桩；p1_verify.py 又 import 了
    导出脚本，所以同一个进程里再 import config 拿到的是“打过桩的配置”，不能当基准。
    这里用独立进程（runtime\python.exe）正常 import config，得到的就是 Python 版
    启动时真正合并好的数据（内置技能 + 技能配置.txt 自定义技能 + 技能说明配置.txt 说明）。

用法（由 tools/p1_verify.py 调用）：
    runtime\python.exe tools\p1_dump_python_config.py <输出文件路径>
    runtime\python.exe tools\p1_dump_python_config.py <输出文件路径> <技能配置路径> <技能说明配置路径>

第二、三种写法用于“文件缺失”的启动场景：路径传空字符串表示该文件不存在，
脚本会在 import config 之前把 skill_loader 的读取函数换成用指定路径读取的版本，
这样 config.py 启动合并时用的就是这份临时路径，而不是仓库里的真实文件。
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
if str(ROOT) not in sys.path:
    sys.path.insert(0, str(ROOT))

# 可选参数：模拟“技能配置.txt / 技能说明配置.txt 缺失”的启动场景。
_REQUESTED_SKILL_CONFIG = sys.argv[2] if len(sys.argv) > 2 else None
_REQUESTED_SKILL_DESCRIPTION = sys.argv[3] if len(sys.argv) > 3 else None

if _REQUESTED_SKILL_CONFIG is not None or _REQUESTED_SKILL_DESCRIPTION is not None:
    import skill_loader

    _real_load_skill_file = skill_loader.load_skill_file
    _real_load_description_file = skill_loader.load_description_file

    def _load_skill_file(_path):
        # config.py 传进来的是它自己拼的绝对路径；这里换成用例指定的路径（空串 = 文件缺失）。
        return _real_load_skill_file(_REQUESTED_SKILL_CONFIG)

    def _load_description_file(_path):
        return _real_load_description_file(_REQUESTED_SKILL_DESCRIPTION)

    # config.py 里是 `import skill_loader` 后调用模块属性，所以提前改好模块属性即可生效。
    skill_loader.load_skill_file = _load_skill_file
    skill_loader.load_description_file = _load_description_file

import config  # noqa: E402  正常导入：会执行技能配置/技能说明配置的合并


def main() -> int:
    if len(sys.argv) < 2:
        print("用法：runtime\\python.exe tools\\p1_dump_python_config.py <输出文件路径> "
              "[技能配置路径] [技能说明配置路径]")
        return 2

    data = {
        # 与 config.json 里同名小节对应：Python 版启动合并后的最终数据。
        "skills": config.SKILL_DEFS,
        "effects": config.EFFECT_DEFS,
        "statuses": config.STATUS_DEFS,
        "parameter_aliases": config.PARAMETER_ALIASES,
        "errors": list(config.SKILL_CONFIG_ERRORS) + list(config.DESCRIPTION_ERRORS),
    }

    out_path = Path(sys.argv[1])
    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_text(
        json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    print("已写出 Python 启动后配置快照：{}（技能 {} / 特殊效果 {} / 状态 {} / 参数别名 {} / 错误 {} 条）".format(
        out_path,
        len(data["skills"]),
        len(data["effects"]),
        len(data["statuses"]),
        len(data["parameter_aliases"]),
        len(data["errors"]),
    ))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
