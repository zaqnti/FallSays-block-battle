# tag（标签）约定（Godot 版）

> 常驻规则见 `AGENTS.md` §4；本文写实现细节，不重复术语定义。
> 中文名 ↔ 代码名对照表、每个方块/技能实际带的 tag，见 `机制约定/tag列表.md`。
> 原 Python 版实现（`tag_system.py`、`block_tags()` / `skill_tags()`）已于 2026-11-07 删除，
> 恢复参考：`git show python-version-final:tag_system.py`、`git show python-version-final:主程序.py`。

## 数据写在哪

- 方块额外 tag：`godot/assets/data/config.json` 的 `blocks[方块id].tag`，字符串（英文逗号分隔），
  没有就写 `""`。
- 技能额外 tag：`config.json` 的 `skills[技能id].tag`；自定义技能写
  `godot/assets/data/技能配置.txt` 的 `skill:` 顶层 `tag`。
- 效果 tag：`config.json` 的 `skills[技能id].效果[i].tag`；自定义技能写 `effect: { type: ..., tag: "fire,burn", { ... } }`。
- 特殊效果 tag：`config.json` 的 `skills[技能id].特殊效果[i].tag` 与 `effects[效果id].tag`；
  自定义技能写 `special: { type: ..., tag: "..." }`。
- 触发条件 ttag：`config.json` 的 `skills[技能id].触发条件[i].ttag`；自定义技能在 `condition:` 里写
  `ttag: fire`（不是 `tag`）。只有“文字明确说明带有某某 tag”的触发条件才写。
- 中文名：`config.json` 的 `constants.TAG_DISPLAY_NAMES`（tag 代码名 → 中文名）；新增 tag 必须在这里补中文名，
  否则启动加载时报中文错误。

## 自动汇总（与 Python 版规则等价）

启动加载时由 `godot/scripts/Domain/BattleRulesFactory.cs` 的 `BuildTagTables()` 一次性算好：

- `BattleRules.EffectTags`：特殊效果 id → 该效果自带的 tag（来自 `effects[].tag`）。
- `BattleRules.SkillRule.Tags / Effects[].Tags / SpecialEffectTags / Triggers[].TriggerTags`：
  技能额外 tag / 效果 tag / 特殊效果 tag / 触发 ttag。
- `BattleRules.BlockTags`：方块合并 tag = 方块自己的 `tag` + 该方块全部技能（技能 tag + 效果 tag + 特殊效果 tag）
  + 该方块全部特殊效果 tag；**触发条件的 ttag 不进入方块 tag**。
- 运行时方块：`GameSession.CreateBall()` 把 `BattleRules.BlockTags[方块id]` 拷进 `BallState.Tags`，
  侧边栏详情卡读它并翻成中文（`GameSession.TagText` + `ConfigData.TagDisplayNames`）。

规则只在 `BuildTagTables()` 里写一份，禁止在界面或战斗代码里另写合并逻辑。

## 校验与格式

- 格式：只用小写英文字母、数字、下划线，以小写字母开头，最长 32 个字符；多个 tag 用英文逗号分隔。
- 启动校验：技能配置解析时 `SkillBuilder` 对技能 tag、特殊效果 tag（`tag`）和触发条件 tag（`ttag`）调用
  `TagSystem.ValidateTags`；方块/技能/特殊效果的 `tag` 字段在 `config.json` 加载时按同样规则读取。
- 一致性校验：`godot/tools/P2Verify` 的 `RunTagTests()` 断言
  「全部使用中的 tag 都在 `TAG_DISPLAY_NAMES` 里」、方块合并结果、特殊效果 tag、自定义技能 rehealth 的
  sustain / restriction，以及 `TagSystem.IsValidTag` / `ValidateTags` 的正反例。
- ttag 只进技能汇总、不进方块汇总，也不参与战斗判断（当前没有任何按 tag 触发的规则）。

## 唯一入口

- 拆分字符串标签：`TagSystem.SplitTagNames`；合并去重：`TagSystem.MergeTags`；
  取某字段的 tag：`TagSystem.SectionTags` / `SectionTriggerTags`；校验：`TagSystem.ValidateTags`。
- 运行时按 tag 查方块：用 `BallState.Tags`（或 `BattleRules.BlockTags` 查图鉴定义）；
  需要“这个方块有没有某个 tag”时用 `BallState.Tags.Contains(tag)`，不要临时再拼一遍技能/效果。

## 界面显示

侧边栏“方块属性”详情卡最后一行是「标签：火焰、烧伤、…」，按 `TAG_DISPLAY_NAMES` 翻成中文，太长自动折行。
修改 tag 后不需要改界面代码，它会跟着数据走。

## 怎么测

1. `dotnet run --project godot/tools/P2Verify/P2Verify.csproj` → `P2 VERIFY OK`（含 tag 断言）；
2. `runtime\python.exe tools\验收.py` → 四步验收全过；
3. 打开游戏 → 自定义模式/普通界面点选一个方块 → 看侧边栏标签行是否和 `机制约定/tag列表.md` 一致。
