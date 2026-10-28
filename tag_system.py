# -*- coding: utf-8 -*-
"""
tag（标签）系统的公共零件：拆分、校验、合并。

tag 是给“效果 / 技能 / 特殊效果 / 方块”打的英文小写标记，本身不产生任何
战斗效果，只回答“这个东西带不带某个标记”。以后按 tag 检索的技能都从
主程序里的 has_tag() / find_balls_with_tag() 取值，不要各自再写一套合并逻辑。

触发条件另用独立的 ttag 字段（不是 tag）：ttag 会进入技能自己的 tag 汇总，
但不会进入方块的 tag 汇总。这样“带某某 tag 才触发”的条件既能被技能查到，
又不会把标记误传给方块。

写法约定：
    · 只能用小写英文字母、数字、下划线，必须以小写字母开头，最长 32 个字符；
    · 多个 tag 用英文逗号分隔（也认中文逗号），列表写法同样可以；
    · 英文小写 id 裸写；不要用中文、大写字母或空格，否则启动时报中文错误。

这个模块不读取 config.py，只做纯字符串处理，避免和 config 互相 import。
"""

import re


TAG_MAX_LENGTH = 32                 # 单个 tag 的最大长度（字符）
TRIGGER_TAG_FIELD = "ttag"          # 触发条件专用的字段名（不能写成 tag）
_TAG_PATTERN = re.compile(r"^[a-z][a-z0-9_]*$")   # 合法 tag 的格式


def split_tag_names(raw):
    """
    把一份 tag 配置拆成 tag 字符串列表。

    参数：raw —— 可以是 None、字符串（"fire,burn" 或 "fire，burn"）、
                 列表/元组/集合（["fire", "burn"]），或者它们的混合嵌套。
    返回：去掉前后空格的 tag 列表；空项会被丢掉。
    """
    if raw is None:
        return []
    if isinstance(raw, str):
        # 中文逗号也当成英文逗号，省得用户切换输入法时写错
        parts = raw.replace("，", ",").split(",")
        return [part.strip() for part in parts if part.strip()]
    if isinstance(raw, (list, tuple, set)):
        result = []
        for item in raw:
            result.extend(split_tag_names(item))
        return result
    text = str(raw).strip()
    return [text] if text else []


def is_valid_tag(tag):
    """这个 tag 是否符合写法约定（小写英文字母开头，只含小写字母/数字/下划线）。"""
    return (isinstance(tag, str)
            and 0 < len(tag) <= TAG_MAX_LENGTH
            and _TAG_PATTERN.match(tag) is not None)


def merge_tags(*sources):
    """
    按出现顺序合并多份 tag，并去掉重复项（先出现的排前面）。

    这是“自动继承”的统一入口：技能 tag、方块 tag 都调用它合并，
    避免同一份逻辑写成两三种版本、以后改规则时漏改。
    """
    seen = set()
    result = []
    for source in sources:
        for tag in split_tag_names(source):
            if tag not in seen:
                seen.add(tag)
                result.append(tag)
    return tuple(result)


def section_tags(section):
    """取一个技能/效果/特殊效果配置块里的 tag；不是字典或没写时返回空元组。"""
    if not isinstance(section, dict):
        return ()
    return merge_tags(section.get("tag"))


def section_trigger_tags(section):
    """取一个触发条件配置块里的 ttag；不是字典或没写时返回空元组。"""
    if not isinstance(section, dict):
        return ()
    return merge_tags(section.get(TRIGGER_TAG_FIELD))


def validate_tags(raw, label):
    """
    检查一份 tag 配置的写法，返回中文错误列表（空列表 = 没问题）。

    参数：raw   —— 原始配置（字符串 / 列表 / None 都行）；
          label —— 出错时写在最前面的说明，例如 "技能“回血”的效果"。
    """
    errors = []
    for tag in split_tag_names(raw):
        if not is_valid_tag(tag):
            errors.append(
                "{}的 tag“{}”不合法：只能用小写英文字母、数字和下划线，"
                "必须以小写字母开头，最长 {} 个字符。".format(
                    label, tag, TAG_MAX_LENGTH))
    return errors
