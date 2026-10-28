# tag（标签）约定

> 常驻规则见 `AGENTS.md` §4；本文只写实现细节，不重复术语定义。

- 触发时机：启动时 `collect_tag_errors()` 校验所有 tag；创建方块时 `block_tags()` 一次算好，存进 `球["tags"]`。
- 数据字段：
  - 效果 tag：`SKILL_DEFS[技能id]["效果"][i]["tag"]`，`技能配置.txt` 里写 `effect: { type: ..., tag: "fire,burn", { ... } }`；每个效果必填。
  - 技能额外 tag：`SKILL_DEFS[技能id]["tag"]`，技能配置顶层写 `tag: "sustain"`；可选。
  - 特殊效果额外 tag：`SKILL_DEFS[技能id]["特殊效果"][i]["tag"]`（技能配置的 `special` 里写）、`EFFECT_DEFS[效果id]["tag"]`；可选。
  - 方块额外 tag：`小球图鉴[方块id]["tag"]`，字符串（英文逗号分隔），没有写 `""`；必填。
- 自动继承：`skill_tags()` = 技能额外 tag + 全部效果 tag + 全部特殊效果 tag；`block_tags()` = 方块额外 tag + 全部技能 tag + 全部特殊效果（`EFFECT_DEFS`）tag。自动得到的 tag 不写进任何 `tag:` 栏。
- 唯一入口：查询走 `has_tag(方块或 id, tag)`，批量检索走 `find_balls_with_tag(方块列表, tag)`；合并规则只在 `skill_tags()` / `block_tags()` 里写，禁止另写一套。
- 禁止事项：tag 只能用小写英文字母、数字、下划线，必须以小写字母开头，最长 32 个字符；中文、大写、空格启动报中文错。tag 本身不产生战斗效果。
- 怎么测：`runtime\python.exe 主程序.py --selftest`；想看某个方块的自动 tag，调用 `block_tags("block_fire")`。
