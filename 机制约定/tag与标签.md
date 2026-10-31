# tag（标签）约定

> 常驻规则见 `AGENTS.md` §4；本文写实现细节和 tag 中文名对照表，不重复术语定义。

- 触发时机：启动时 `collect_tag_errors()` 校验所有 tag；创建方块时 `block_tags()` 一次算好，存进 `球["tags"]`。
- 数据字段：
  - 效果 tag：`SKILL_DEFS[技能id]["效果"][i]["tag"]`，`技能配置.txt` 里写 `effect: { type: ..., tag: "fire,burn", { ... } }`；可选，不写 = 没有 tag。
  - 技能额外 tag：`SKILL_DEFS[技能id]["tag"]`，技能配置顶层写 `tag: "sustain"`；可选。
  - 特殊效果额外 tag：`SKILL_DEFS[技能id]["特殊效果"][i]["tag"]`（技能配置的 `special` 里写）、`EFFECT_DEFS[效果id]["tag"]`；可选。
  - 方块额外 tag：`小球图鉴[方块id]["tag"]`，字符串（英文逗号分隔），没有写 `""`；字段必须保留，值可以为空。
  - 触发条件 ttag：`SKILL_DEFS[技能id]["触发条件"][i]["ttag"]`，技能配置的 `condition` 里写 `ttag: fire`（不是 `tag`）；可选。只有极少数“文字明确说明带有某某 tag”的触发条件才写。ttag 会进入 `skill_tags()`，但**不进入** `block_tags()`，也不参与战斗判断。
- 自动继承：`skill_tags()` = 技能额外 tag + 全部效果 tag + 全部特殊效果 tag + 全部触发条件 ttag；`block_tags()` = 方块额外 tag + 全部技能 tag（**不含 ttag**）+ 全部特殊效果（`EFFECT_DEFS`）tag。自动得到的 tag 不写进任何 `tag:` 栏。
- 唯一入口：查询走 `has_tag(方块或 id, tag)`，批量检索走 `find_balls_with_tag(方块列表, tag)`；合并规则只在 `skill_tags()` / `block_tags()` 里写，禁止另写一套。
- 禁止事项：tag 只能用小写英文字母、数字、下划线，必须以小写字母开头，最长 32 个字符；中文、大写、空格启动报中文错。tag 本身不产生战斗效果。触发条件用 `ttag`，不要用 `tag`；没有“带有某某 tag”的文字说明时不要写 ttag。
- 怎么测：`runtime\python.exe 主程序.py --selftest`；想看某个方块的自动 tag，调用 `block_tags("block_fire")`。
- 界面显示：侧边栏“当前方块”详情的“标签”一栏用 `config.TAG_DISPLAY_NAMES` 把 tag id 翻成中文；新增/删除 tag 时同步本表与这个字典。

## tag 中文名 ↔ 代码名（文字规范）

后续写技能描述、日志、作战记录，或把中文需求翻译成配置时，一律按这张表找代码名；表里没有的中文名先补进本表，再写进代码/配置，不要临时自造。看到代码名也可以在同一行反查中文名。

本表共 34 个 tag，必须和 `config.py` / `技能配置.txt` 当前实际使用的 tag 保持一致；新增或删除 tag 时同步改本表。

### 元素与伤害

| 中文名 | 代码名 | 说明 |
| --- | --- | --- |
| 火焰 | `fire` | 火属性、火系 |
| 冰 | `ice` | 冰属性、冰系 |
| 雷电 | `lightning` | 雷电伤害 |
| 电 | `electric` | 电极、电系、充能相关 |
| 烧伤 | `burn` | 烧伤状态、火焰持续伤害 |
| 冰冻 | `freeze` | 冰冻状态 |
| 伤害 | `damage` | 直接造成伤害 |

### 战斗作用

| 中文名 | 代码名 | 说明 |
| --- | --- | --- |
| 控制 | `control` | 减速、冰冻等限制行动 |
| 负面 | `debuff` | 对目标不利的效果 |
| 正面强化 | `buff` | 对自己有利的强化 |
| 回复 | `heal` | 回血、治疗 |
| 生命 | `life` | 生命值、生命上限 |
| 防御 | `defense` | 护盾、减伤、免疫等防御手段 |
| 闪避 | `dodge` | 让本次伤害无效 |
| 免疫 | `immunity` | 免疫某种效果或伤害 |
| 减伤 | `resist` | 按倍率降低受到的伤害 |

### 机制与行为

| 中文名 | 代码名 | 说明 |
| --- | --- | --- |
| 充能 | `charge` | 充能球、电荷、充能次数 |
| 生成 | `summon` | 生成电极、充能球等 |
| 地面区域 | `zone` | 火焰区等留在地上的区域 |
| 飞行物 | `projectile` | 电球等飞出去的东西 |
| 长大 | `grow` | 体型变大、分裂 |
| 阵营增益 | `team_bonus` | 给同阵营的方块加成 |
| 升级 | `upgrade` | 烈焰升级等强化 |
| 产能 | `generator` | 定期产出东西 |
| 持续回复 | `sustain` | 长时间反复回血 |

### 定位与用途

| 中文名 | 代码名 | 说明 |
| --- | --- | --- |
| 防御向 | `defensive` | 偏防御的定位 |
| 佩戴限制 | `restriction` | 只能给指定方块佩戴 |
| 基础 | `basic` | 普通基础方块 |
| 训练 | `training` | 测试、靶子 |
| 控制型 | `controller` | 以控制为主的定位 |
| 灼烧型 | `burner` | 以烧伤为主的定位 |
| 召唤型 | `summoner` | 以召唤/生成方块为主的定位 |
| 辅助 | `support` | 以支援队友为主的定位 |
| 远程 | `ranged` | 以远程攻击为主的定位 |
