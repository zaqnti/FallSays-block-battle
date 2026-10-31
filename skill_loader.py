# -*- coding: utf-8 -*-
"""
技能配置文件（技能配置.txt）的读取器。

这个文件只做“把人类写的技能文本翻译成 config.SKILL_DEFS 里的字典”，
不参与战斗逻辑。格式示例见项目根目录的 技能配置.txt。
另外还负责读取 技能说明配置.txt（技能/特殊效果/buff 的中文说明）。

写法要点：
    skill: rehealth, {
        display_name: "回血",
        description: "每隔 4 秒回复 6 点生命",
        tag: "sustain",
        condition: {
            type: wait,
            { time: 4 }
        },
        effect: {
            type: heal,
            tag: "heal,life",
            { amount: 6, target: self }
        },
        special: {
            type: bind,
            tag: "restriction",
            { bind: "火焰方块" }
        }
    }

英文变量/枚举值/方块 id 裸写；中文文字/中文选项/中文方块名必须加引号。
花括号可以按行展开，也可以写成一行；逗号可写可不写。
tag 可以为空：effect、技能本身、special 都可以不写 tag；自动继承来的 tag
不要重复写。触发条件要记录 tag 时用 ttag（不是 tag）：ttag 会进入技能自己的
tag 汇总，但不会进入方块 tag 汇总，且目前不参与战斗判断。
tag 的写法与合并规则见 tag_system.py。
"""

import os
import re

import parameter_types
import tag_system


# ---------- 英文写法 → 内部中文类型 ----------
CONDITION_TYPES = {
    "wait": "等待", "等待": "等待",
    "collision": "碰撞", "碰撞": "碰撞",
    "wall": "撞墙", "wall_hit": "撞墙", "撞墙": "撞墙",
    "same_team_collision": "同队碰撞", "同队碰撞": "同队碰撞",
    "hit": "被攻击", "attacked": "被攻击",
    "受击": "被攻击", "被攻击": "被攻击",
    "lose_life": "失去生命", "life_loss": "失去生命",
    "失去生命": "失去生命", "失去生命(时)": "失去生命",
    "life_reduce": "生命减少", "reduce_life": "生命减少",
    "life_reduced": "生命减少", "生命减少": "生命减少",
    "生命减少(时)": "生命减少",
    "create": "创建", "创建": "创建",
    "charge_ball": "接球", "接球": "接球",
    "charge_full": "充满", "充满": "充满",
    "after_produce": "产球后", "产球后": "产球后",
    "faction_count": "阵营数量", "阵营数量": "阵营数量",
    "burn_ready": "烧伤达标", "烧伤达标": "烧伤达标",
}

EFFECT_TYPES = {
    "freeze": "冰冻", "冰冻": "冰冻",
    "extend_freeze": "延长冰冻", "延长冰冻": "延长冰冻",
    "burn": "烧伤", "烧伤": "烧伤",
    "plant_fire": "种火", "种火": "种火",
    "flame_upgrade": "烈焰升级", "烈焰升级": "烈焰升级",
    "spawn_electrode": "生成电极", "生成电极": "生成电极",
    "produce_charge": "产生充能球", "产生充能球": "产生充能球",
    "dodge": "闪避", "闪避": "闪避",
    "grow": "长大", "长大": "长大",
    "faction_hp_bonus": "阵营增幅", "阵营增幅": "阵营增幅",
    "charge": "充能", "充能": "充能",
    "charge_boost": "充能加成", "充能加成": "充能加成",
    "electric_ball": "电球", "电球": "电球",
    "heal": "回复", "回复": "回复",
    "damage": "伤害", "伤害": "伤害",
    "apply_status": "施加状态", "施加状态": "施加状态",
}

SPECIAL_TYPES = {
    "bind": "绑定", "绑定": "绑定",
}

# 每个内部类型允许的参数：英文/中文 → 内部中文参数名
PARAM_MAPS = {
    "等待": {"time": "时间", "interval": "时间", "时间": "时间"},
    "碰撞": {"target": "目标", "目标": "目标"},
    "撞墙": {},
    "同队碰撞": {"target": "目标", "目标": "目标"},
    "受击": {"chance": "概率", "max_times": "最多次数", "概率": "概率", "最多次数": "最多次数"},
    "创建": {},
    "接球": {"condition": "条件", "条件": "条件"},
    "充满": {},
    "产球后": {"chance": "概率", "概率": "概率"},
    "阵营数量": {"count": "数量", "pole": "极", "数量": "数量", "极": "极"},
    "烧伤达标": {},

    "冰冻": {"slow_seconds": "减速秒数", "freeze_seconds": "冰冻秒数",
             "减速秒数": "减速秒数", "冰冻秒数": "冰冻秒数"},
    "延长冰冻": {"extend_seconds": "延长秒数", "延长秒数": "延长秒数"},
    "烧伤": {"level": "目标等级", "stacks": "目标层数",
             "self_level": "自己等级", "self_stacks": "自己层数",
             "目标等级": "目标等级", "目标层数": "目标层数",
             "自己等级": "自己等级", "自己层数": "自己层数"},
    "种火": {"enter_level": "进入等级", "enter_stacks": "进入层数",
             "texture": "贴图", "size_ratio": "大小比例", "duration": "持续时间",
             "wall_radius_multiplier": "撞墙半径倍数",
             "wall_duration_multiplier": "撞墙持续时间倍数",
             "进入等级": "进入等级", "进入层数": "进入层数", "贴图": "贴图",
             "大小比例": "大小比例", "持续时间": "持续时间",
             "撞墙半径倍数": "撞墙半径倍数", "撞墙持续时间倍数": "撞墙持续时间倍数"},
    "烈焰升级": {},
    "生成电极": {"radius": "半径", "faction_suffix": "阵营后缀",
                 "positive_block": "正极方块", "negative_block": "负极方块",
                 "半径": "半径", "阵营后缀": "阵营后缀",
                 "正极方块": "正极方块", "负极方块": "负极方块"},
    "产生充能球": {"trigger_chance": "连锁概率", "indirect_chance": "额外蓝球概率",
                   "yellow_max_distance": "黄球最远距离",
                   "连锁概率": "连锁概率", "额外蓝球概率": "额外蓝球概率",
                   "黄球最远距离": "黄球最远距离"},
    "闪避": {"chance": "概率", "max_times": "最多次数", "shield": "护盾",
             "概率": "概率", "最多次数": "最多次数", "护盾": "护盾"},
    "长大": {"chance": "概率", "amount": "每次尺寸", "times": "次数",
             "child_speed_bonus": "分裂冲刺速度", "child_speed_decay": "冲刺衰减",
             "概率": "概率", "每次尺寸": "每次尺寸", "次数": "次数",
             "分裂冲刺速度": "分裂冲刺速度", "冲刺衰减": "冲刺衰减"},
    "阵营增幅": {"milestone_count": "触发数量", "hp_bonus": "生命上限",
                 "触发数量": "触发数量", "生命上限": "生命上限"},
    "充能": {"max_charge": "次数上限", "pole_charge": "电荷",
             "full_heal": "充满回血", "block_id": "方块id",
             "spawn_group_limit": "集团上限", "spawn_faction_limit": "阵营上限",
             "max_direct_negatives": "最多直接负极",
             "negative_neg_limit": "负电荷上限",
             "次数上限": "次数上限", "电荷": "电荷", "充满回血": "充满回血",
             "方块id": "方块id", "集团上限": "集团上限", "阵营上限": "阵营上限",
             "最多直接负极": "最多直接负极", "负电荷上限": "负电荷上限"},
    "充能加成": {"duration": "持续时间", "持续时间": "持续时间"},
    "电球": {"damage": "伤害", "speed": "速度", "homing_seconds": "追踪秒数",
             "radius": "半径", "heat_seconds": "连发惩罚秒数",
             "heat_fail_chance": "连发失败概率",
             "damage_type": "伤害类型", "damage_kind": "伤害区分",
             "damage_source": "伤害来源",
             "伤害": "伤害", "速度": "速度", "追踪秒数": "追踪秒数",
             "半径": "半径", "连发惩罚秒数": "连发惩罚秒数",
             "连发失败概率": "连发失败概率",
             "伤害类型": "伤害类型", "伤害区分": "伤害区分",
             "伤害来源": "伤害来源"},
    "回复": {"amount": "回复量", "target": "目标", "回复量": "回复量", "目标": "目标"},
    "伤害": {"amount": "伤害", "target": "目标",
             "damage_type": "伤害类型", "damage_kind": "伤害区分",
             "damage_source": "伤害来源",
             "伤害": "伤害", "目标": "目标",
             "伤害类型": "伤害类型", "伤害区分": "伤害区分",
             "伤害来源": "伤害来源"},
    "施加状态": {"status": "状态", "seconds": "秒数", "状态": "状态", "秒数": "秒数"},
    "绑定": {"bind": "绑定", "block": "绑定", "绑定": "绑定"},
}

TARGET_VALUES = {
    "self": "自己", "自己": "自己",
    "target": "目标", "目标": "目标",
    "enemy": "非队友", "非队友": "非队友",
    "ally": "队友", "队友": "队友",
    "frozen": "已冰冻", "已冰冻": "已冰冻",
}
POLE_VALUES = {"positive": "正极", "negative": "负极", "正极": "正极", "负极": "负极"}
BALL_CONDITION_VALUES = {"after_boost": "加成中", "receive": "收到球后",
                         "加成中": "加成中", "收到球后": "收到球后"}

# 伤害效果的可选参数：不写就用默认值（普通伤害 / 攻击 / 方块）。
DAMAGE_TYPE_VALUES = {
    "normal": "普通", "普通": "普通", "普通伤害": "普通",
    "fire": "火焰", "火焰": "火焰", "火焰伤害": "火焰",
    "ice": "冰冻", "freeze": "冰冻", "冰冻": "冰冻", "冰冻伤害": "冰冻",
    "lightning": "雷电", "electric": "雷电", "雷电": "雷电", "雷电伤害": "雷电",
}
DAMAGE_KIND_VALUES = {
    "attack": "攻击", "攻击": "攻击",
    "lose_life": "失去生命", "life_loss": "失去生命",
    "失去生命": "失去生命",
    "life_reduce": "生命减少", "reduce_life": "生命减少",
    "life_reduced": "生命减少", "生命减少": "生命减少",
}
DAMAGE_SOURCE_VALUES = {
    "block": "方块", "方块": "方块",
    "other": "其他伤害", "其他": "其他伤害", "其他伤害": "其他伤害",
}

# 效果里这些参数必须写数字（或“数字类”的参数别名）：
# 写了文字/目标类别名却当数字用，会在启动时报错，不会到战斗里悄悄退回默认值。
NUMERIC_EFFECT_PARAM_KEYS = {
    "回复量", "伤害", "减速秒数", "冰冻秒数", "目标等级", "目标层数", "秒数",
}
# 能直接当数字用的参数类型（distance_to / number_source）。
NUMERIC_PARAMETER_TYPES = (
    parameter_types.DISTANCE_TO,
    parameter_types.NUMBER_SOURCE,
)


class ParseError(Exception):
    def __init__(self, line, message):
        super().__init__("第 {} 行：{}".format(line, message))
        self.line = line
        self.message = message


class Token:
    def __init__(self, kind, value, line):
        self.kind = kind
        self.value = value
        self.line = line

    def __repr__(self):
        return "Token({}, {!r}, line={})".format(self.kind, self.value, self.line)


class QuotedString(str):
    """带引号的字符串；用来区分“英文变量（裸写）”和“文字内容（引号）”。"""
    pass


FULLWIDTH = str.maketrans({
    "，": ",", "：": ":", "｛": "{", "｝": "}", "［": "[", "］": "]",
    "“": '"', "”": '"', "‘": "'", "’": "'",
})


def tokenize(text):
    """把技能文本切成 token；支持 # 和 // 注释、单/双引号字符串、中英文。"""
    text = text.translate(FULLWIDTH)
    tokens = []
    i = 0
    line = 1
    length = len(text)
    while i < length:
        ch = text[i]
        if ch in " \t\r":
            i += 1
            continue
        if ch == "\n":
            line += 1
            i += 1
            continue
        if ch == "#":
            while i < length and text[i] != "\n":
                i += 1
            continue
        if ch == "/" and i + 1 < length and text[i + 1] == "/":
            while i < length and text[i] != "\n":
                i += 1
            continue
        if ch in "{}[]:,":
            tokens.append(Token(ch, ch, line))
            i += 1
            continue
        if ch in "\"'":
            quote = ch
            i += 1
            chars = []
            start_line = line
            while i < length and text[i] != quote:
                if text[i] == "\n":
                    raise ParseError(start_line, "字符串没有在同一行结束")
                if text[i] == "\\" and i + 1 < length:
                    i += 1
                    chars.append(text[i])
                else:
                    chars.append(text[i])
                i += 1
            if i >= length:
                raise ParseError(start_line, "字符串缺少结束引号")
            i += 1
            tokens.append(Token("STRING", "".join(chars), start_line))
            continue
        if ch.isdigit() or (ch == "-" and i + 1 < length and text[i + 1].isdigit()):
            start = i
            i += 1
            while i < length and (text[i].isdigit() or text[i] == "."):
                i += 1
            raw = text[start:i]
            try:
                value = float(raw) if "." in raw else int(raw)
            except ValueError:
                raise ParseError(line, "数字写错了：{}".format(raw))
            tokens.append(Token("NUMBER", value, line))
            continue
        if ch.isalpha() or ch == "_" or "\u4e00" <= ch <= "\u9fff":
            start = i
            i += 1
            while i < length and (text[i].isalnum() or text[i] == "_"
                                  or "\u4e00" <= text[i] <= "\u9fff"):
                i += 1
            raw = text[start:i]
            if any(ord(char) > 127 for char in raw):
                raise ParseError(line, "中文必须加引号：{}".format(raw))
            tokens.append(Token("IDENT", raw, line))
            continue
        raise ParseError(line, "不认识的字符：{!r}".format(ch))
    tokens.append(Token("EOF", "", line))
    return tokens


class Parser:
    def __init__(self, tokens):
        self.tokens = tokens
        self.index = 0

    def peek(self):
        return self.tokens[self.index]

    def next(self):
        token = self.tokens[self.index]
        if token.kind != "EOF":
            self.index += 1
        return token

    def accept(self, kind):
        if self.peek().kind == kind:
            return self.next()
        return None

    def expect(self, kind, message):
        token = self.peek()
        if token.kind != kind:
            raise ParseError(token.line, message)
        return self.next()

    def parse_document(self):
        skills = {}
        parameters = {}
        while self.peek().kind != "EOF":
            if self.accept(","):
                continue
            token = self.peek()
            if token.kind != "IDENT" or token.value not in ("skill", "parameter"):
                raise ParseError(token.line, "这里应该写 skill: 或 parameter:")
            self.next()
            self.expect(":", "{} 后面应该写冒号".format(token.value))
            name_token = self.peek()
            if name_token.kind not in ("STRING", "IDENT"):
                raise ParseError(name_token.line, "{} 后面应该写名字".format(token.value))
            self.next()
            if name_token.kind == "STRING":
                if str(name_token.value).isascii():
                    raise ParseError(name_token.line,
                                     "英文技能名/参数别名是变量，不要加引号")
                name = QuotedString(name_token.value)
            else:
                name = str(name_token.value)
            self.accept(",")
            if token.value == "skill":
                self.expect("{", "技能名后面应该写 {")
                fields = self.parse_fields()
                self.expect("}", "技能内容缺少结束的 }")
                self.accept(",")
                if name in skills:
                    raise ParseError(name_token.line, "技能“{}”重复了".format(name))
                skills[name] = fields
            else:
                section = self.parse_section()
                self.accept(",")
                if name in parameters:
                    raise ParseError(name_token.line, "参数别名“{}”重复了".format(name))
                parameters[name] = section
        return skills, parameters

    def parse_key(self):
        token = self.peek()
        if token.kind not in ("IDENT", "STRING"):
            raise ParseError(token.line, "这里应该写字段名")
        self.next()
        if token.kind == "STRING":
            if str(token.value).isascii():
                raise ParseError(token.line, "英文字段名是变量，不要加引号")
            return QuotedString(token.value)
        return str(token.value)

    def parse_fields(self):
        fields = {}
        while self.peek().kind != "}":
            if self.peek().kind == "EOF":
                raise ParseError(self.peek().line, "技能内容缺少结束的 }")
            if self.accept(","):
                continue
            key = self.parse_key()
            self.expect(":", "字段“{}”后面应该写冒号".format(key))
            if key in ("condition", "effect", "special", "触发条件", "效果", "特殊效果"):
                values = self.parse_section_value()
                canonical = {"condition": "触发条件", "effect": "效果",
                             "special": "特殊效果",
                             "触发条件": "触发条件", "效果": "效果",
                             "特殊效果": "特殊效果"}[key]
                fields.setdefault(canonical, []).extend(values)
            elif key in ("tag", "标签"):
                # 技能自己的“额外 tag”；效果里的 tag 由 build_skill 自动汇总
                fields.setdefault("tag", []).extend(self.parse_tag_values())
            else:
                fields[key] = self.parse_value()
            self.accept(",")
        return fields

    def parse_tag_values(self):
        """
        读 tag: 后面的值，支持下面几种写法（逗号可写可不写）：

            tag: fire
            tag: fire, burn
            tag: "fire,burn"
            tag: [fire, burn]

        返回 tag 字符串列表；这里只负责拆，格式校验在 build_skill 里统一做。
        """
        if self.peek().kind == "[":
            return tag_system.split_tag_names(self.parse_value())
        values = []
        while True:
            token = self.peek()
            if token.kind not in ("IDENT", "STRING", "NUMBER"):
                break
            # 读到“字段名:”就停，别把下一个字段（例如 effect:）当成 tag 吃掉
            if (values and token.kind == "IDENT"
                    and self.tokens[self.index + 1].kind == ":"):
                break
            if token.kind == "STRING":
                values.extend(tag_system.split_tag_names(self.next().value))
            else:
                values.append(str(self.next().value))
            # 下一个 token：逗号 / 下一个 tag / 字段名 / 结束符，分别处理
            next_token = self.peek()
            if next_token.kind == ",":
                following = self.tokens[self.index + 1]
                if following.kind in ("}", "]", "EOF", ","):
                    break
                if (following.kind == "IDENT"
                        and self.tokens[self.index + 2].kind == ":"):
                    break
                self.next()          # 吃掉逗号，继续读下一个 tag
                continue
            if next_token.kind in ("IDENT", "STRING", "NUMBER"):
                if (next_token.kind == "IDENT"
                        and self.tokens[self.index + 1].kind == ":"):
                    break
                continue             # 逗号省略了，继续读
            break
        return values

    def parse_section_value(self):
        if self.peek().kind == "[":
            self.next()
            values = []
            while self.peek().kind != "]":
                if self.peek().kind == "EOF":
                    raise ParseError(self.peek().line, "列表缺少结束的 ]")
                values.append(self.parse_section())
                self.accept(",")
            self.next()
            return values
        return [self.parse_section()]

    def parse_section(self):
        start_line = self.peek().line
        self.expect("{", "触发条件/效果后面应该写 {")
        section_type = None
        params = {}
        tags = []
        trigger_tags = []
        while self.peek().kind != "}":
            if self.peek().kind == "EOF":
                raise ParseError(self.peek().line, "触发条件/效果缺少结束的 }")
            if self.accept(","):
                continue
            if self.peek().kind == "{":
                params.update(self.parse_object())
                continue
            key = self.parse_key()
            self.expect(":", "字段“{}”后面应该写冒号".format(key))
            if key in ("type", "类型"):
                section_type = self.parse_value()
            elif key in ("params", "参数"):
                params.update(self.parse_object())
            elif key in ("tag", "标签"):
                tags.extend(self.parse_tag_values())
            elif key == tag_system.TRIGGER_TAG_FIELD:
                # 触发条件专用的 ttag：只进技能汇总，不进方块汇总
                trigger_tags.extend(self.parse_tag_values())
            else:
                params[key] = self.parse_value()
            self.accept(",")
        self.next()
        if not isinstance(section_type, str):
            raise ParseError(start_line, "触发条件/效果缺少 type")
        if isinstance(section_type, QuotedString) and section_type.isascii():
            raise ParseError(start_line, "英文类型名是变量，不要加引号")
        section = {"type": section_type, "params": params, "line": start_line}
        if tags:
            section["tag"] = tags
        if trigger_tags:
            section[tag_system.TRIGGER_TAG_FIELD] = trigger_tags
        return section

    def parse_object(self):
        self.expect("{", "参数后面应该写 {")
        result = {}
        while self.peek().kind != "}":
            if self.peek().kind == "EOF":
                raise ParseError(self.peek().line, "参数缺少结束的 }")
            if self.accept(","):
                continue
            key = self.parse_key()
            self.expect(":", "参数“{}”后面应该写冒号".format(key))
            value = self.parse_value()
            next_ok = (self.index + 2 < len(self.tokens)
                       and self.tokens[self.index + 1].kind in ("STRING", "NUMBER", "IDENT")
                       and self.tokens[self.index + 2].kind != ":")
            if key in ("bind", "绑定") and self.peek().kind == "," and next_ok:
                values = [value]
                while (self.peek().kind == "," and self.index + 2 < len(self.tokens)
                       and self.tokens[self.index + 1].kind in ("STRING", "NUMBER", "IDENT")
                       and self.tokens[self.index + 2].kind != ":"):
                    self.next()
                    values.append(self.parse_value())
                result[key] = values
            else:
                result[key] = value
            self.accept(",")
        self.next()
        return result

    def parse_value(self):
        token = self.peek()
        if token.kind == "STRING":
            self.next()
            return QuotedString(token.value)
        if token.kind == "NUMBER":
            self.next()
            return token.value
        if token.kind == "IDENT":
            self.next()
            if token.value == "true":
                return True
            if token.value == "false":
                return False
            if token.value == "null":
                return None
            return token.value
        if token.kind == "{":
            return self.parse_object()
        if token.kind == "[":
            self.next()
            values = []
            while self.peek().kind != "]":
                if self.peek().kind == "EOF":
                    raise ParseError(self.peek().line, "列表缺少结束的 ]")
                values.append(self.parse_value())
                self.accept(",")
            self.next()
            return values
        raise ParseError(token.line, "这里应该写一个值")


def map_type(value, mapping, label, line=0):
    if not isinstance(value, str):
        raise ParseError(line, "{}类型必须是字符串".format(label))
    canonical = mapping.get(value)
    if canonical is None:
        raise ParseError(line, "{}类型“{}”不认识".format(label, value))
    return canonical


def map_params(canonical_type, params, label, line):
    mapping = PARAM_MAPS.get(canonical_type, {})
    result = {}
    for key, value in params.items():
        canonical_key = mapping.get(key)
        if canonical_key is None:
            raise ParseError(line, "{}“{}”的参数“{}”不认识".format(
                label, canonical_type, key))
        if canonical_key == "目标" and isinstance(value, str):
            value = TARGET_VALUES.get(value, value)
        elif canonical_key == "极" and isinstance(value, str):
            value = POLE_VALUES.get(value, value)
        elif canonical_key == "条件" and isinstance(value, str):
            value = BALL_CONDITION_VALUES.get(value, value)
        elif canonical_key == "伤害类型" and isinstance(value, str):
            value = DAMAGE_TYPE_VALUES.get(value, value)
        elif canonical_key == "伤害区分" and isinstance(value, str):
            value = DAMAGE_KIND_VALUES.get(value, value)
        elif canonical_key == "伤害来源" and isinstance(value, str):
            value = DAMAGE_SOURCE_VALUES.get(value, value)
        result[canonical_key] = value
    return result


def _check_quoted_values(value, label, line, errors):
    """英文变量/枚举值不允许加引号；中文加引号才是字符串。"""
    if isinstance(value, QuotedString):
        if value.isascii():
            errors.append("{}（第 {} 行）：英文变量/枚举值不要加引号“{}”。".format(
                label, line, value))
        return
    if isinstance(value, list):
        for item in value:
            _check_quoted_values(item, label, line, errors)
    elif isinstance(value, dict):
        for item in value.values():
            _check_quoted_values(item, label, line, errors)


def build_skill(name, fields, errors):
    display_name = fields.get("display_name", name)
    description = fields.get("description", "")
    polarity = fields.get("polarity")
    if not isinstance(display_name, QuotedString) or not display_name.strip():
        errors.append("技能“{}”：display_name 是文字，必须加引号".format(name))
    if not isinstance(description, QuotedString) or not description.strip():
        errors.append("技能“{}”：description 是文字，必须加引号".format(name))
    if polarity is not None:
        if isinstance(polarity, QuotedString) and polarity.isascii():
            errors.append("技能“{}”：polarity 是英文变量，不要加引号".format(name))
        elif not isinstance(polarity, str):
            errors.append("技能“{}”：polarity 必须是 bad/good/delay".format(name))
    # 技能自己的“额外 tag”：只校验写法；效果里的 tag 由下面的循环汇总，不用在这里重复写
    skill_tags = fields.get("tag", [])
    errors.extend(tag_system.validate_tags(skill_tags, "技能“{}”".format(name)))
    if tag_system.TRIGGER_TAG_FIELD in fields:
        errors.append(
            "技能“{}”：ttag 只能写在触发条件里，不能写在技能顶层。".format(name))
    triggers = []
    for index, section in enumerate(fields.get("触发条件", []), 1):
        # 触发条件用独立的 ttag（不是 tag）：ttag 会进入技能自己的 tag 汇总，
        # 但不会传给方块。只有以后新增的、文字明确说明“带有某某 tag”的触发条件才写。
        if "tag" in section:
            errors.append(
                "技能“{}”的第 {} 个触发条件请用 ttag，不要用 tag"
                "（tag 会进入方块 tag 汇总，ttag 不会）。".format(name, index))
        trigger_tags = section.get(tag_system.TRIGGER_TAG_FIELD, [])
        errors.extend(tag_system.validate_tags(
            trigger_tags,
            "技能“{}”的第 {} 个触发条件的 ttag".format(name, index)))
        _check_quoted_values(section.get("params", {}), "技能“{}”的触发条件参数".format(name),
                             section.get("line", 0), errors)
        try:
            canonical = map_type(section["type"], CONDITION_TYPES, "触发条件",
                                 section["line"])
            trigger = {
                "类型": canonical,
                "参数": map_params(canonical, section["params"], "触发条件",
                                   section["line"]),
            }
            if trigger_tags:
                trigger[tag_system.TRIGGER_TAG_FIELD] = list(trigger_tags)
            triggers.append(trigger)
        except ParseError as exc:
            errors.append("技能“{}”：{}".format(name, exc))
    effects = []
    for index, section in enumerate(fields.get("效果", []), 1):
        if tag_system.TRIGGER_TAG_FIELD in section:
            errors.append(
                "技能“{}”的第 {} 个效果请用 tag，不要用 ttag"
                "（ttag 只给触发条件用）。".format(name, index))
        # tag 可以为空：普通效果不写 tag 也不会报错；写了就校验写法。
        effect_tags = section.get("tag", [])
        errors.extend(tag_system.validate_tags(
            effect_tags, "技能“{}”的第 {} 个效果".format(name, index)))
        _check_quoted_values(section.get("params", {}), "技能“{}”的效果参数".format(name),
                             section.get("line", 0), errors)
        try:
            canonical = map_type(section["type"], EFFECT_TYPES, "效果",
                                 section["line"])
            effect = {
                "类型": canonical,
                "参数": map_params(canonical, section["params"], "效果",
                                   section["line"]),
            }
            if effect_tags:
                effect["tag"] = list(effect_tags)
            effects.append(effect)
        except ParseError as exc:
            errors.append("技能“{}”：{}".format(name, exc))
    specials = []
    for index, section in enumerate(fields.get("特殊效果", []), 1):
        if tag_system.TRIGGER_TAG_FIELD in section:
            errors.append(
                "技能“{}”的第 {} 个特殊效果请用 tag，不要用 ttag"
                "（ttag 只给触发条件用）。".format(name, index))
        special_tags = section.get("tag", [])
        errors.extend(tag_system.validate_tags(
            special_tags, "技能“{}”的第 {} 个特殊效果".format(name, index)))
        _check_quoted_values(section.get("params", {}), "技能“{}”的特殊效果参数".format(name),
                             section.get("line", 0), errors)
        try:
            canonical = map_type(section["type"], SPECIAL_TYPES, "特殊效果",
                                 section["line"])
            special = {
                "类型": canonical,
                "参数": map_params(canonical, section["params"], "特殊效果",
                                   section["line"]),
            }
            if special_tags:
                special["tag"] = list(special_tags)
            specials.append(special)
        except ParseError as exc:
            errors.append("技能“{}”：{}".format(name, exc))
    if not triggers:
        errors.append("技能“{}”：至少写一个 condition".format(name))
    if not effects:
        errors.append("技能“{}”：至少写一个 effect".format(name))
    skill = {
        "display_name": display_name,
        "description": description,
        "触发条件": triggers,
        "效果": effects,
    }
    if polarity is not None:
        skill["polarity"] = polarity
    if skill_tags:
        skill["tag"] = list(skill_tags)
    if specials:
        skill["特殊效果"] = specials
    return skill


def parse_skills(text):
    """
    解析技能文本，返回 (skills, parameters, errors)。

    skills      —— 技能名 → 内部技能结构；
    parameters  —— 参数别名 → {"type": 正式类型 id, "params": 规范化参数}；
    errors      —— 中文错误；有错误的技能/参数不会放进结果。
    """
    skills = {}
    parameters = {}
    errors = []
    try:
        parser = Parser(tokenize(text))
        raw_skills, raw_parameters = parser.parse_document()
    except ParseError as exc:
        return {}, {}, [str(exc)]

    for name, section in raw_parameters.items():
        _check_quoted_values(section.get("params", {}), "参数别名“{}”".format(name),
                             section.get("line", 0), errors)
        canonical_type, canonical_params, param_errors = parameter_types.validate_parameter(
            section.get("type"), section.get("params", {}))
        if param_errors:
            for message in param_errors:
                errors.append("参数别名“{}”（第 {} 行）：{}".format(
                    name, section.get("line", 0), message))
        else:
            parameters[name] = {
                "type": canonical_type,
                "params": canonical_params,
            }

    for name, fields in raw_skills.items():
        skill_errors = []
        skill = build_skill(name, fields, skill_errors)
        if skill_errors:
            errors.extend(skill_errors)
        else:
            skills[name] = skill

    # 参数别名里的 target（到目标的距离 / 数值来源）可以再引用别的参数别名；
    # 等所有参数都读完再统一检查：别名必须存在，且必须是 target_selector 类型。
    for name, spec in parameters.items():
        for field_name in parameter_types.target_reference_fields(spec.get("type")):
            value = spec.get("params", {}).get(field_name)
            if value in (parameter_types.TARGET_REF_SELF,
                         parameter_types.TARGET_REF_TARGET):
                continue
            if not isinstance(value, str) or value not in parameters:
                errors.append(
                    "参数别名“{}”的字段“{}”引用了不存在的参数别名“{}”。".format(
                        name, field_name, value))
                continue
            if parameters[value].get("type") != parameter_types.TARGET_SELECTOR:
                errors.append(
                    "参数别名“{}”的字段“{}”必须是 target_selector（选择目标）"
                    "类型的参数别名，不能是“{}”。".format(name, field_name, value))

    # 效果里的“目标”可以写固定值（自己/目标/...），也可以写 parameter 别名；
    # 写错别名时要在启动阶段拦住，不能等到战斗里才悄悄变成默认自己。
    # 数字参数（回复量/伤害/秒数……）也一样：别名必须是数字类型，否则启动报错。
    for name, skill in skills.items():
        for effect in skill.get("效果", []):
            params = effect.get("参数", {})
            if not isinstance(params, dict):
                continue
            target = params.get("目标")
            if isinstance(target, str) and target not in TARGET_VALUES:
                if target not in parameters:
                    errors.append(
                        "技能“{}”的效果目标“{}”既不是自己/目标/非队友/队友/已冰冻，"
                        "也不是 parameter 别名。".format(name, target))
                elif parameters[target].get("type") != parameter_types.TARGET_SELECTOR:
                    errors.append(
                        "技能“{}”的效果目标别名“{}”不是 target_selector 类型。".format(
                            name, target))
            for key, value in params.items():
                if key not in NUMERIC_EFFECT_PARAM_KEYS:
                    continue
                if isinstance(value, str) and value in parameters:
                    if parameters[value].get("type") not in NUMERIC_PARAMETER_TYPES:
                        errors.append(
                            "技能“{}”：效果参数“{}”写的参数别名“{}”不是数字类型"
                            "（到目标的距离 / 数值来源）。".format(name, key, value))
                elif isinstance(value, str):
                    errors.append(
                        "技能“{}”：效果参数“{}”必须写数字或数字参数别名，不能写“{}”。".format(
                            name, key, value))
    return skills, parameters, errors


def load_skill_file(path):
    """读取技能配置文件；文件不存在时返回空结果（只用 config.py 里的内置技能）。"""
    if not path or not os.path.exists(path):
        return {}, {}, []
    try:
        with open(path, "r", encoding="utf-8-sig") as handle:
            return parse_skills(handle.read())
    except Exception as exc:
        return {}, {}, ["读取技能配置文件失败：{}".format(exc)]


_DESCRIPTION_ID_PATTERN = re.compile(r"^[a-z][a-z0-9_]*$")


def load_description_file(path):
    """
    读取“技能说明配置.txt”。

    格式：
        [技能]
        apply_freeze = 撞到非队友时施加冰-减速……
        [特殊效果]
        immune_burn = 免疫烧伤伤害……
        [buff]
        burn = 烧伤会按等级和层数持续掉血……

    - 每行 `英文id = 中文描述`，等号只取第一个；
    - 空行和以 # 开头的整行注释会跳过；
    - 返回 (技能说明字典, 特殊效果说明字典, buff 说明字典, 中文错误列表)；
    - 文件不存在或读不动时返回中文错误，游戏启动阶段会显示出来。
    """
    if not path or not os.path.exists(path):
        return {}, {}, {}, ["找不到技能说明配置文件：{}".format(path)]
    try:
        with open(path, "r", encoding="utf-8-sig") as handle:
            raw_lines = handle.readlines()
    except Exception as exc:
        return {}, {}, {}, ["读取技能说明配置文件失败：{}".format(exc)]

    skill_descriptions = {}
    effect_descriptions = {}
    buff_descriptions = {}
    errors = []
    section = None
    for line_number, raw_line in enumerate(raw_lines, 1):
        line = raw_line.strip()
        if not line or line.startswith("#"):
            continue
        if line.startswith("[") and line.endswith("]"):
            section_name = line[1:-1].strip()
            if section_name == "技能":
                section = "skill"
            elif section_name == "特殊效果":
                section = "effect"
            elif section_name == "buff":
                section = "buff"
            else:
                errors.append(
                    "技能说明配置.txt 第 {} 行：不认识的分组“{}”（只能写 [技能] / [特殊效果] / [buff]）。".format(
                        line_number, section_name))
                section = None
            continue
        separator = "=" if "=" in line else ("＝" if "＝" in line else None)
        if separator is None:
            errors.append(
                "技能说明配置.txt 第 {} 行：缺少等号，应写成“英文id = 中文描述”。".format(
                    line_number))
            continue
        key, description = line.split(separator, 1)
        key = key.strip()
        description = description.strip()
        if not _DESCRIPTION_ID_PATTERN.match(key):
            errors.append(
                "技能说明配置.txt 第 {} 行：id“{}”不合法（只能用小写英文字母、数字、下划线）。".format(
                    line_number, key))
            continue
        if not description:
            errors.append(
                "技能说明配置.txt 第 {} 行：id“{}”的描述是空的。".format(
                    line_number, key))
            continue
        if section == "skill":
            target = skill_descriptions
        elif section == "effect":
            target = effect_descriptions
        elif section == "buff":
            target = buff_descriptions
        else:
            errors.append(
                "技能说明配置.txt 第 {} 行：这一行不在 [技能] / [特殊效果] / [buff] 分组里。".format(
                    line_number))
            continue
        if key in target:
            errors.append(
                "技能说明配置.txt 第 {} 行：id“{}”重复写了（同一个分组里只能写一次）。".format(
                    line_number, key))
            continue
        target[key] = description
    return skill_descriptions, effect_descriptions, buff_descriptions, errors
