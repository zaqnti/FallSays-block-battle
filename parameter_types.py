# -*- coding: utf-8 -*-
"""
复杂参数的“类型模板”和“参数别名”解析。

技能配置里不直接写复杂逻辑，而是写一个参数别名，例如：
    parameter: self_target, {
        type: target_selector,
        { mode: self }
    }

然后在效果里写：
    effect: { type: heal, { amount: 6, target: self_target } }

运行时由本文件把 self_target 解析成具体的目标方块；英文变量不加引号，中文文字才加引号。
以后要加新的复杂参数类型，就在这里登记；配置文件只能使用这里登记过的类型、字段和可选值。

目前登记了四种参数类型：
    target_selector  （选择目标）    —— 解析成一个方块；
    distance_to      （到目标的距离）—— 解析成一个数字（像素）；
    number_source    （数值来源）    —— 解析成一个数字（生命上限 / 攻击力）；
    damage_set       （伤害集合）    —— 解析成“全集 - 排除项”的伤害集合描述。

“参数的参数”：distance_to / number_source 的 target 字段可以填**另一个参数别名**
（必须是 target_selector 类型），也就是参数里面再套参数，例如：
    parameter: nearest_enemy_target, { type: target_selector, { mode: nearest, team: enemy } },
    parameter: distance_to_enemy, {
        type: distance_to,
        { target: nearest_enemy_target }
    }
"""

TARGET_SELECTOR = "target_selector"
DISTANCE_TO = "distance_to"
NUMBER_SOURCE = "number_source"
DAMAGE_SET = "damage_set"

# 参数类型别名：配置文件里写中文类型名也可以。
PARAMETER_TYPE_ALIASES = {
    "target_selector": TARGET_SELECTOR,
    "选择目标": TARGET_SELECTOR,
    "distance_to": DISTANCE_TO,
    "target_distance": DISTANCE_TO,
    "到目标的距离": DISTANCE_TO,
    "距离": DISTANCE_TO,
    "number_source": NUMBER_SOURCE,
    "value_source": NUMBER_SOURCE,
    "数值来源": NUMBER_SOURCE,
    "数值": NUMBER_SOURCE,
    "damage_set": DAMAGE_SET,
    "伤害集合": DAMAGE_SET,
    "伤害补集": DAMAGE_SET,
    "全集减子集": DAMAGE_SET,
}

# distance_to / number_source 的 target 字段除了填别的参数别名，还可以直接填这两个固定值：
#   self   = 自己（施放技能的这个方块）
#   target = 当前目标（触发条件带过来的那个方块）
TARGET_REF_SELF = "self"
TARGET_REF_TARGET = "target"
TARGET_REF_VALUES = {
    "self": TARGET_REF_SELF, "自己": TARGET_REF_SELF, "自身": TARGET_REF_SELF,
    "target": TARGET_REF_TARGET, "目标": TARGET_REF_TARGET,
    "当前目标": TARGET_REF_TARGET,
}

# “当前攻击力”要算上状态、永久升级等所有加成，这套算法放在主程序里
# （需要读状态和 config），启动时由主程序注册进来。没注册时退回方块的基础攻击力。
_ATTACK_VALUE_PROVIDER = None


def set_attack_value_provider(provider):
    """
    注册“当前攻击力”的算法（主程序启动时调用一次）。

    参数：provider —— 一个函数，接收方块字典，返回这个方块此刻的攻击力数字。
    """
    global _ATTACK_VALUE_PROVIDER
    _ATTACK_VALUE_PROVIDER = provider


def _alive(balls):
    return [ball for ball in balls if ball.get("hp", 0) > 0]


def _center(ball):
    return (ball.get("x", 0) + ball.get("hitbox_width", 0) / 2.0,
            ball.get("y", 0) + ball.get("hitbox_height", 0) / 2.0)


def _distance(left, right):
    lx, ly = _center(left)
    rx, ry = _center(right)
    return ((lx - rx) ** 2 + (ly - ry) ** 2) ** 0.5


def _team_matches(caster, ball, team):
    if team == "any":
        return True
    caster_team = caster.get("team")
    if team == "ally":
        return caster_team is not None and ball.get("team") == caster_team
    if team == "enemy":
        if caster_team is None:
            return ball is not caster
        return ball.get("team") != caster_team
    return True


def _resolve_target_reference(value, caster, current_target, balls, aliases, stack):
    """
    把 distance_to / number_source 的 target 字段解析成一个具体方块。

    value 已经由 validate_parameter 规范化成 "self" / "target" / 参数别名名字。
    参数别名必须是 target_selector 类型（启动时已校验）；解析不到时返回 None。
    """
    if value == TARGET_REF_SELF:
        return caster
    if value == TARGET_REF_TARGET:
        return current_target
    if isinstance(value, str) and aliases and value in aliases:
        return resolve_alias(value, caster, current_target, balls, aliases, stack)
    return None


def resolve_target_selector(params, caster, current_target, balls, aliases=None, stack=()):
    """把“选择目标”参数解析成一个具体的方块；选不到时返回 None。"""
    mode = params.get("mode", "self")
    team = params.get("team", "any")
    if mode == "self":
        return caster
    if mode == "target":
        return current_target
    max_distance = params.get("max_distance", 0)
    candidates = [ball for ball in _alive(balls)
                  if ball is not caster and _team_matches(caster, ball, team)]
    if max_distance > 0:
        candidates = [ball for ball in candidates
                      if _distance(caster, ball) <= max_distance]
    if not candidates:
        return None
    if mode == "nearest":
        return min(candidates, key=lambda ball: _distance(caster, ball))
    if mode == "farthest":
        return max(candidates, key=lambda ball: _distance(caster, ball))
    if mode == "lowest_hp":
        return min(candidates, key=lambda ball: ball.get("hp", 0))
    if mode == "highest_hp":
        return max(candidates, key=lambda ball: ball.get("hp", 0))
    return None


def _ball_number(ball, value):
    """按“数值来源”的 value 取方块身上的一个数字；取不到时返回 0.0。"""
    data = ball.get("数据") or {}
    try:
        if value == "initial_max_hp":
            return float(data.get("max_hp", ball.get("max_hp", 0)))
        if value == "current_max_hp":
            return float(ball.get("max_hp", 0))
        if value == "attack":
            return float(data.get("attack", ball.get("attack", 0)))
        if value == "current_attack":
            # 当前攻击力 = 方块此刻的攻击力（含固定加成、百分比加成、冰冻等状态）。
            # 算法注册在主程序里，这里只负责调用，保证和碰撞伤害用同一套。
            if _ATTACK_VALUE_PROVIDER is not None:
                return float(_ATTACK_VALUE_PROVIDER(ball))
            return float(ball.get("attack", 0))
    except (TypeError, ValueError):
        return 0.0
    return 0.0


def resolve_distance_to(params, caster, current_target, balls, aliases=None, stack=()):
    """
    把“到目标的距离”解析成一个数字：自己中心 → 目标中心 的直线距离（像素）。

    target 填别的参数别名（如最近的敌方方块）时，每次触发都重新选一次目标，
    所以距离会跟着场面变化。选不到目标（例如没有敌人）时按 0.0 算。
    """
    target = _resolve_target_reference(
        params.get("target", TARGET_REF_TARGET),
        caster, current_target, balls, aliases, stack)
    if target is None:
        return 0.0
    return float(_distance(caster, target))


def resolve_number_source(params, caster, current_target, balls, aliases=None, stack=()):
    """
    把“数值来源”解析成一个数字。

    value 可选：
        initial_max_hp  —— 初始最大生命值（图鉴里写的 max_hp，不含升级/阵营增幅）
        current_max_hp  —— 当前最大生命值（这一局现在的上限，含升级/阵营增幅）
        attack          —— 攻击力（= 初始攻击力，图鉴里写的 attack）
        current_attack  —— 当前攻击力（方块此刻的攻击力：初始参数 = 图鉴攻击力
                           + 明确写“基础”的加成，先乘百分比乘区，最后加没写
                           “基础”的固定值；被冰冻时为 0）
    target 不写 = 自己；也可以填目标参数别名，取对方的数值。
    """
    target = _resolve_target_reference(
        params.get("target", TARGET_REF_SELF),
        caster, current_target, balls, aliases, stack)
    if target is None:
        return 0.0
    return _ball_number(target, params.get("value", "current_max_hp"))


# ---------- 伤害集合（全集减排除项） ----------
# 全集 / 排除项都用游戏里的中文正式值，和主程序 DAMAGE_KIND_* / DAMAGE_TYPE_* /
# DAMAGE_SUBTYPE_* 保持一致。
DAMAGE_UNIVERSE_ATTACK = "攻击"
DAMAGE_UNIVERSE_LOSE_LIFE = "失去生命"
DAMAGE_UNIVERSE_REDUCE_LIFE = "生命减少"

DAMAGE_EXCLUDE_NORMAL = "普通"
DAMAGE_EXCLUDE_FIRE = "火焰"
DAMAGE_EXCLUDE_ICE = "冰冻"
DAMAGE_EXCLUDE_LIGHTNING = "雷电"
DAMAGE_EXCLUDE_COLLISION = "碰撞"

# 包含关系：全集 → 这个全集里能写的排除项（排除项必须是全集的子集）。
# 普通 / 火焰 / 冰冻 / 雷电 是“攻击”类伤害的类型，只能从“攻击”里排除；
# 碰撞 是“由碰撞造成”的子类型，攻击 / 失去生命 / 生命减少 的伤害都可能是
# 碰撞造成的，所以三个全集都能排除它。
DAMAGE_SET_CONTAINS = {
    DAMAGE_UNIVERSE_ATTACK: (
        DAMAGE_EXCLUDE_NORMAL, DAMAGE_EXCLUDE_FIRE,
        DAMAGE_EXCLUDE_ICE, DAMAGE_EXCLUDE_LIGHTNING,
        DAMAGE_EXCLUDE_COLLISION,
    ),
    DAMAGE_UNIVERSE_LOSE_LIFE: (DAMAGE_EXCLUDE_COLLISION,),
    DAMAGE_UNIVERSE_REDUCE_LIFE: (DAMAGE_EXCLUDE_COLLISION,),
}


def validate_damage_set(canonical, errors):
    """校验“全集”是否包含“排除项”；不包含就报中文错误。"""
    universe = canonical.get("universe")
    exclude = canonical.get("exclude")
    if not exclude:
        return
    allowed = DAMAGE_SET_CONTAINS.get(universe, ())
    if exclude not in allowed:
        errors.append(
            "参数类型“伤害集合”的排除项“{}”不在全集“{}”里；"
            "这个全集只能写：{}。".format(
                exclude, universe, "、".join(allowed) or "（没有可写的排除项）"))


def resolve_damage_set(params, caster, current_target, balls,
                       aliases=None, stack=()):
    """
    把“伤害集合”解析成一个描述：{universe: 全集, exclude: 排除项}。

    目前只登记这个参数类型，还没有效果使用它；以后效果拿到描述后，
    再按这次伤害的“区分 / 类型 / 子类型”判断算不算这个集合。
    """
    return {
        "universe": params.get("universe", DAMAGE_UNIVERSE_ATTACK),
        "exclude": params.get("exclude", ""),
    }


# 参数类型登记表：类型 id → 显示名、说明、字段模板、解析函数。
# 字段里的 aliases 是配置文件允许写的字段名。
# 字段默认是“固定可选值”（choices）；也可以用 kind="number"（收数字）、
# kind="target_ref"（填另一个目标参数别名或 self/target）。
PARAMETER_TYPES = {
    TARGET_SELECTOR: {
        "display_name": "选择目标",
        "description": "按规则选择一个方块；可用于回复、伤害、冰冻、烧伤等效果的目标。",
        "fields": {
            "mode": {
                "aliases": ("mode", "target", "目标", "模式"),
                "choices": {
                    "self": "self", "自身": "self",
                    "target": "target", "当前目标": "target",
                    "nearest": "nearest", "最近的方块": "nearest", "最近": "nearest",
                    "farthest": "farthest", "最远的方块": "farthest", "最远": "farthest",
                    "lowest_hp": "lowest_hp", "血量最低": "lowest_hp",
                    "highest_hp": "highest_hp", "血量最高": "highest_hp",
                },
                "default": "self",
            },
            "team": {
                "aliases": ("team", "队伍", "阵营"),
                "choices": {
                    "any": "any", "任意": "any",
                    "enemy": "enemy", "敌方": "enemy",
                    "ally": "ally", "友方": "ally",
                },
                "default": "any",
            },
            "max_distance": {
                "aliases": ("max_distance", "最大距离", "距离"),
                "kind": "number",
                "default": 0,
                "min": 0,
            },
        },
        "resolve": resolve_target_selector,
    },
    DISTANCE_TO: {
        "display_name": "到目标的距离",
        "description": "算出自己到某个目标方块的距离（像素，按两个方块中心算）；target 填目标参数别名。",
        "fields": {
            "target": {
                "aliases": ("target", "目标", "对象"),
                "kind": "target_ref",
                "default": TARGET_REF_TARGET,
            },
        },
        "resolve": resolve_distance_to,
    },
    NUMBER_SOURCE: {
        "display_name": "数值来源",
        "description": "取某个方块身上的一个数字：初始/当前最大生命值、攻击力/当前攻击力。",
        "fields": {
            "value": {
                "aliases": ("value", "值", "数值", "取值", "属性"),
                "choices": {
                    "initial_max_hp": "initial_max_hp",
                    "初始最大生命值": "initial_max_hp",
                    "current_max_hp": "current_max_hp",
                    "当前最大生命值": "current_max_hp",
                    "attack": "attack", "攻击力": "attack",
                    "初始攻击力": "attack", "攻击": "attack",
                    "current_attack": "current_attack",
                    "当前攻击力": "current_attack",
                },
                "default": "current_max_hp",
            },
            "target": {
                "aliases": ("target", "目标", "对象"),
                "kind": "target_ref",
                "default": TARGET_REF_SELF,
            },
        },
        "resolve": resolve_number_source,
    },
    DAMAGE_SET: {
        "display_name": "伤害集合（全集减子集）",
        "description": "选出一类伤害：全集减掉排除项。排除项必须是全集里的子集"
                       "（例：全集攻击、排除火焰 = 普通/冰冻/雷电/碰撞）。",
        "fields": {
            "universe": {
                "aliases": ("universe", "全集", "全集yy", "yy"),
                "choices": {
                    "attack": DAMAGE_UNIVERSE_ATTACK,
                    "攻击": DAMAGE_UNIVERSE_ATTACK,
                    "lose_life": DAMAGE_UNIVERSE_LOSE_LIFE,
                    "失去生命": DAMAGE_UNIVERSE_LOSE_LIFE,
                    "life_reduce": DAMAGE_UNIVERSE_REDUCE_LIFE,
                    "生命减少": DAMAGE_UNIVERSE_REDUCE_LIFE,
                },
                "default": DAMAGE_UNIVERSE_ATTACK,
            },
            "exclude": {
                "aliases": ("exclude", "排除", "排除项", "子集", "xx", "非"),
                "choices": {
                    "none": "", "无": "", "不排除": "",
                    "normal": DAMAGE_EXCLUDE_NORMAL,
                    "普通": DAMAGE_EXCLUDE_NORMAL,
                    "普通伤害": DAMAGE_EXCLUDE_NORMAL,
                    "fire": DAMAGE_EXCLUDE_FIRE,
                    "火焰": DAMAGE_EXCLUDE_FIRE,
                    "火焰伤害": DAMAGE_EXCLUDE_FIRE,
                    "ice": DAMAGE_EXCLUDE_ICE,
                    "冰冻": DAMAGE_EXCLUDE_ICE,
                    "冰冻伤害": DAMAGE_EXCLUDE_ICE,
                    "lightning": DAMAGE_EXCLUDE_LIGHTNING,
                    "雷电": DAMAGE_EXCLUDE_LIGHTNING,
                    "雷电伤害": DAMAGE_EXCLUDE_LIGHTNING,
                    "collision": DAMAGE_EXCLUDE_COLLISION,
                    "碰撞": DAMAGE_EXCLUDE_COLLISION,
                    "碰撞伤害": DAMAGE_EXCLUDE_COLLISION,
                },
                "default": "",
            },
        },
        "validate": validate_damage_set,
        "resolve": resolve_damage_set,
    },
}


def resolve_parameter_type(type_id):
    """把配置里的类型名（英文或中文别名）转成登记表里的正式类型 id。"""
    if not isinstance(type_id, str):
        return None
    return PARAMETER_TYPE_ALIASES.get(type_id, type_id)


def validate_parameter(type_id, params):
    """
    校验一个参数别名定义，返回 (正式类型 id, 规范化的参数, 错误列表)。

    参数里的字段名和可选值都必须是 PARAMETER_TYPES 里登记过的；
    没有写的字段用模板里的 default 补上。
    """
    errors = []
    canonical_type = resolve_parameter_type(type_id)
    spec = PARAMETER_TYPES.get(canonical_type)
    if spec is None:
        return None, {}, ["参数类型“{}”没有在主程序登记。".format(type_id)]
    if not isinstance(params, dict):
        return canonical_type, {}, ["参数必须写成 { ... }。"]

    fields = spec["fields"]
    canonical = {}
    for raw_key, raw_value in params.items():
        field_name = None
        field_spec = None
        for name, field in fields.items():
            if raw_key == name or raw_key in field["aliases"]:
                field_name = name
                field_spec = field
                break
        if field_name is None:
            errors.append("参数类型“{}”不认识字段“{}”。".format(
                spec["display_name"], raw_key))
            continue
        if field_name in canonical:
            errors.append("参数类型“{}”的字段“{}”写重复了。".format(
                spec["display_name"], field_name))
            continue
        kind = field_spec.get("kind", "choice")
        if kind == "number":
            if isinstance(raw_value, bool) or not isinstance(raw_value, (int, float)):
                errors.append("参数类型“{}”的字段“{}”必须填数字。".format(
                    spec["display_name"], field_name))
                continue
            number = raw_value
            if "min" in field_spec and number < field_spec["min"]:
                errors.append("参数类型“{}”的字段“{}”不能小于 {}。".format(
                    spec["display_name"], field_name, field_spec["min"]))
                continue
            if "max" in field_spec and number > field_spec["max"]:
                errors.append("参数类型“{}”的字段“{}”不能大于 {}。".format(
                    spec["display_name"], field_name, field_spec["max"]))
                continue
            canonical[field_name] = number
            continue
        if kind == "target_ref":
            # 目标引用：可以写 self / target（自己 / 当前目标），也可以写另一个参数别名。
            # 别名是否存在、是不是 target_selector 类型，要等整份文件都读完再查，
            # 所以这里先原样存下来，由 skill_loader 做第二遍校验。
            if not isinstance(raw_value, str) or not raw_value.strip():
                errors.append("参数类型“{}”的字段“{}”必须填目标参数别名或 self/target。".format(
                    spec["display_name"], field_name))
                continue
            canonical[field_name] = TARGET_REF_VALUES.get(raw_value, raw_value)
            continue
        value = raw_value
        if not isinstance(value, str):
            errors.append("参数类型“{}”的字段“{}”必须是可选文字。".format(
                spec["display_name"], field_name))
            continue
        choice = field_spec["choices"].get(value)
        if choice is None:
            errors.append("参数类型“{}”的字段“{}”不能填“{}”；可选值：{}。".format(
                spec["display_name"], field_name, value,
                "、".join(field_spec["choices"].keys())))
            continue
        canonical[field_name] = choice

    for field_name, field_spec in fields.items():
        canonical.setdefault(field_name, field_spec["default"])
    validator = spec.get("validate")
    if validator is not None:
        validator(canonical, errors)
    return canonical_type, canonical, errors


def target_reference_fields(type_id):
    """列出某个参数类型里“填别的目标参数别名”的那些字段名（给启动校验用）。"""
    spec = PARAMETER_TYPES.get(type_id)
    if spec is None:
        return []
    return [name for name, field in spec["fields"].items()
            if field.get("kind") == "target_ref"]


def resolve_alias(alias, caster, current_target, balls, aliases, stack=()):
    """
    把参数别名解析成具体值；别名不存在时返回 None。

    stack 记录“正在解析哪几个别名”，用来防止参数别名互相引用绕成死循环
    （正常配置不会出现；真的写了也不会卡死游戏，只是解析不出来）。
    """
    spec = aliases.get(alias)
    if not isinstance(spec, dict):
        return None
    if alias in stack:
        return None
    type_id = spec.get("type")
    type_spec = PARAMETER_TYPES.get(type_id)
    if type_spec is None:
        return None
    return type_spec["resolve"](spec.get("params", {}), caster, current_target,
                                balls, aliases, stack + (alias,))


def resolve_parameter_value(value, caster, current_target, balls, aliases, stack=()):
    """如果 value 是参数别名就解析成具体值，否则原样返回。"""
    if isinstance(value, str) and value in aliases:
        return resolve_alias(value, caster, current_target, balls, aliases, stack)
    return value
