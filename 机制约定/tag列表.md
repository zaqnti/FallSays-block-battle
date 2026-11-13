# tag（标签）列表

> 本文是 tag 的完整参考：中文名 ↔ 代码名、每个方块/技能/特殊效果实际带的 tag。
> 写入规则与实现方式见 `机制约定/tag与标签.md`；本文只做“查表”。
> 数据来源：`godot/assets/data/config.json`（`constants.TAG_DISPLAY_NAMES`、`blocks`、`skills`、`effects`）
> 与 `godot/assets/data/技能配置.txt`（自定义技能）。

## 一、34 个 tag 对照表

写技能描述、日志、作战记录，或把中文需求翻译成配置时，一律按这张表找代码名；表里没有的中文名先补进
`config.json` 的 `TAG_DISPLAY_NAMES` 和本表，再写进配置，不要临时自造。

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

## 二、方块 tag 一览（真实使用情况）

合并规则：方块合并 tag = 方块自己的 `tag` + 该方块全部技能（技能 `tag` + 效果 `tag` + 特殊效果 `tag`）
+ 该方块全部特殊效果（`effects[].tag`）；触发条件的 `ttag` **不进入**方块 tag。

| 方块 id | 中文名 | 自己额外 tag | 合并后全部 tag（中文） |
| --- | --- | --- | --- |
| `block_1` | 普通方块 | 基础 | 基础 |
| `block_guard` | 护盾方块 | 基础 | 基础 |
| `bazi` | 八字 | 训练 | 训练 |
| `block_ice` | 冰冻方块 | 控制型 | 控制、控制型、负面、冰冻、冰、免疫、防御 |
| `block_fire` | 火焰方块 | 灼烧型 | 灼烧型、烧伤、负面、火焰、地面区域、正面强化、升级、免疫、防御、冰、冰冻、减伤 |
| `block_electrode` | 电极方块 | 召唤型 | 召唤型、电、生成 |
| `block_positive` | 正极方块 | 辅助 | 辅助、充能、电、生成、防御、闪避、正面强化、长大 |
| `block_negative` | 负极方块 | 远程 | 远程、正面强化、充能、电、伤害、雷电、飞行物、防御、闪避 |
| `ice_fire_song` | 冰与火之歌 | 召唤型 | 召唤型、生成、生命、防御 |

## 三、技能 tag 一览

「技能额外 tag」写在技能配置顶层 `tag: "..."`；「效果 tag」写在效果的 `tag: "..."`；
「特殊效果 tag」写在 `special` 条目的 `tag: "..."`；「触发 ttag」写在 `condition` 的 `ttag: ...`。

| 技能 id | 技能额外 tag | 效果 tag | 特殊效果 tag | 触发 ttag |
| --- | --- | --- | --- | --- |
| `apply_freeze` | — | 控制、负面、冰冻、冰 | — | — |
| `extend_freeze` | — | 控制、负面、冰冻、冰 | — | — |
| `apply_burn` | — | 烧伤、负面、火焰 | — | — |
| `plant_fire` | — | 烧伤、负面、火焰、地面区域 | — | — |
| `flame_upgrade` | — | 正面强化、火焰、升级 | — | — |
| `spawn_electrode` | — | 电、生成 | — | — |
| `produce_charge` | 产能 | 充能、电、生成 | — | — |
| `dodge_charge` | 防御向 | 充能、防御、闪避 | — | — |
| `grow_positive` | — | 正面强化、电、长大 | — | — |
| `faction_hp_bonus_positive` | — | 正面强化、电、生命、阵营增益 | — | — |
| `charge_positive` | — | 充能、电、回复、生命 | — | — |
| `charge_boost` | — | 正面强化、充能、电 | — | — |
| `shoot_electric_ball` | — | 伤害、电、雷电、飞行物 | — | — |
| `charge_negative` | — | 充能、电、回复、生命 | — | — |
| `faction_hp_bonus_negative` | — | 正面强化、电、生命、阵营增益 | — | — |
| `rehealth`（技能配置.txt 自定义） | 持续回复 | 回复、生命 | 佩戴限制 | — |

## 四、特殊效果 tag 一览

| 效果 id | 中文名 | tag |
| --- | --- | --- |
| `immune_burn` | 烧伤免疫 | 火焰、烧伤、免疫、防御 |
| `immune_freeze` | 冰冻免疫 | 冰、冰冻、免疫、防御 |
| `flame_resist` | 烈焰 | 火焰、减伤、防御 |
| `substitute` | 替身 | 生成、生命、防御 |

## 五、怎么改、怎么校验

- **改 tag**：方块/内置技能/特殊效果都在 `godot/assets/data/config.json` 里改对应条目
  （`blocks[方块id].tag`、`skills[技能id].tag`、`skills[技能id].效果[i].tag`、
  `skills[技能id].特殊效果[i].tag`、`effects[效果id].tag`）；自定义技能在
  `godot/assets/data/技能配置.txt` 里改（`skill:` 顶层的 `tag`、`effect:` 的 `tag`、`special:` 的 `tag`、
  `condition:` 的 `ttag`）。
- **改中文名**：`config.json` 的 `constants.TAG_DISPLAY_NAMES`；新 tag 必须在这里补中文名，否则启动报中文错。
- **格式**：只能用小写英文字母、数字、下划线，以小写字母开头，最长 32 个字符；多个 tag 用英文逗号分隔。
- **校验**：启动时 `TagSystem.ValidateTags` 校验全部 tag；`dotnet run --project godot/tools/P2Verify/P2Verify.csproj`
  会检查「全部使用中的 tag 都有中文名」以及方块合并结果（见 `RunTagTests`）；跑 `tools/验收.py` 一起验。
- **看效果**：战斗/普通界面点选一个方块，右侧侧边栏「方块属性」详情最后一行就是「标签：中文名、中文名」。
