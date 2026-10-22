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
"""

TARGET_SELECTOR = "target_selector"

# 参数类型别名：配置文件里写中文类型名也可以。
PARAMETER_TYPE_ALIASES = {
    "target_selector": TARGET_SELECTOR,
    "选择目标": TARGET_SELECTOR,
}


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


def resolve_target_selector(params, caster, current_target, balls):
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


# 参数类型登记表：类型 id → 显示名、说明、字段模板、解析函数。
# 字段里的 aliases 是配置文件允许写的字段名。
# 字段默认是“固定可选值”（choices）；也可以写 kind="number"、min、max 来收数字。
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
    return canonical_type, canonical, errors


def resolve_alias(alias, caster, current_target, balls, aliases):
    """把参数别名解析成具体值；别名不存在时返回 None。"""
    spec = aliases.get(alias)
    if not isinstance(spec, dict):
        return None
    type_id = spec.get("type")
    type_spec = PARAMETER_TYPES.get(type_id)
    if type_spec is None:
        return None
    return type_spec["resolve"](spec.get("params", {}), caster, current_target, balls)


def resolve_parameter_value(value, caster, current_target, balls, aliases):
    """如果 value 是参数别名就解析成具体值，否则原样返回。"""
    if isinstance(value, str) and value in aliases:
        return resolve_alias(value, caster, current_target, balls, aliases)
    return value
