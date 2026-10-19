# 固定规则

## 每次收到指令先对齐最新状态（最重要，优先于本文件其他规则）

- 用户要求原话：**"不管对话已经进行了几次，每次收到指令时，都检查是否有新的在其他对话内容更新，所有内容按照最新的项目进行。"**
- **触发时机 = 每一条指令**（同一个对话框里第几条都算），不是只在"新开一个对话"时才做。
- 动代码之前的三步（几秒钟）：
  1. `git log --oneline -15`：看有没有别的对话 / 别的 AI / 用户自己刚提交的东西（看时间与说明）；
  2. `git status --short`：看有没有"改过还没提交"的文件（可能是别人正在做的半成品）；
  3. 要改的文件**先读磁盘上的当前内容**，不要按记忆里的旧版本动手。
- 一律以**磁盘上最新的内容**为准；别人刚改过的地方先看懂再改，**不许**覆盖回旧版。
  新旧冲突时以"更新那一份"为准，并在回复里说明按哪一份做的。
- 每轮结束照样要提交（见 `CLAUDE.md` 第二节）：不读最新 = 覆盖别人的活；不提交 = 下一轮读不到我的活。
- 完整条文见 `CLAUDE.md` 的"零、最高优先级：每次收到指令，先对齐'最新状态'再动手"。

## 默认不提交"检测 / 日志 / 报告"类文件（用户 2026-10-18 新增，长期有效）

- 所有**检测 / 日志 / 报告**类文件都是"过程产出"，**一律不提交**（`.gitignore` 已加规则）：
  `检查报告_*.md` / `检测报告_*.md` / `*报告*.md` / `*检测*.md` / `*.log` / `*.ailog` / `logs\` / `作战记录\`。
- 需要留档就把这类文件复制到仓库外面，**不要 `git add -f`**。
- **例外**：`日志规范.md` 是"日志格式的说明文档"（属于文档，不是日志文件），照常提交、照常维护。

## 开发状态

- 游戏当前正在进行 **v1.3 版本**的开发（每次开发新功能、修 bug 都算在 v1.3 里，直到 v1.3 开发完成为止）。

## 用户画像

- 用户完全没有写代码经验和游戏开发经验，所有解释必须从零开始，不假设用户懂任何技术术语。
- 用户正在利用 AI 进行单机小游戏的开发。
- 用户的电脑是 Windows 系统。

## 项目目标

开发一个"方块战斗"自动对战模拟器：

- 玩家观看方块之间自动战斗，全程无需玩家操控，战斗过程完全由程序自己运行并展示。
- 核心体验是"观看"，类似自动演示/观赏模式。

> **注意（很重要）**：早期设计曾考虑过"小球"元素（圆形的战斗单位），
> 但圆形小球的技能、碰撞、贴图都要单独搭一套逻辑，开发难度太大，已经割掉了。
> 现在对战单位统一是**方块**。代码里仍保留 `小球列表`、`小球图鉴`、`球id` 等
> 旧变量名（只是名字，里面都是方块），不要再去添加"小球"类型。

## 技术方案（已确定）

- 使用 **Python + Pygame** 开发。
- **必须**提供一个双击即可启动的启动文件（如 `启动游戏.bat`），让用户无需打开命令行即可运行游戏。
- 启动文件需要自动处理 Python 和 Pygame 的安装检查（无 Python 时给出清晰的中文提示）。

## 功能需求

- 可以随时调整特殊方块的属性（血量、攻击力、速度、大小、颜色等）。
- 可以控制战斗开始前有哪些方块参战（编辑参战名单）。
- 可以设置每个方块的初始位置。
- 每种方块有独特的特殊技能，技能逻辑可配置（如冲撞、分裂、治疗、冰冻等）。
- 可以随时在程序里添加新类型的方块（新方块类型、新技能）。
- 所有可配置内容尽量集中在少数几个配置文件（如 `config.py`）里，方便用户手动修改。
- 可以给方块编入 A/B/C/D 队伍（开局前鼠标悬停 + 按字母键）：同队不互伤、不触发技能，结局时一整个队伍算一个整体判胜。

## 当前代码结构与关键约定

- 所有方块的数据写在 `config.py` 的"小球图鉴"里（变量名沿用旧名，里面登记的全是方块）。
- 图鉴属性固定顺序、数量不可变：`speed` → `size` → `mass` → `hitbox_type` → `texture` → `max_hp` → `hp` → `attack` → `技能` → `特殊效果`，每项以英文逗号结尾。
- 图鉴的 `"技能"` 字段写这个方块拥有的技能 id 列表，格式 `"技能1,技能2,技能3"`（英文逗号分隔，不要空格、不要空项）；没有技能写空字符串 `""`。
- 图鉴的 `"特殊效果"` 字段写被动、一直生效的效果 id 列表，格式 `"效果1,效果2"`；没有特殊效果写空字符串 `""`。当前有 `immune_burn`（免疫烧伤伤害）和 `immune_freeze`（免疫冰-减速/冰冻）。
- 技能 id / 特殊效果 id 统一用小写英文字母、数字和下划线，符号只能用 `_`，且必须以小写字母开头；技能在 `config.SKILL_DEFS` 登记，特殊效果在 `config.EFFECT_DEFS` 登记（中文显示名和说明也写在那里）。
- 作战记录的“技能”“特殊效果”两栏分别从 `config.小球图鉴[方块id]["技能"]` / `["特殊效果"]` 读取，再翻译成 `SKILL_DEFS` / `EFFECT_DEFS` 里的中文显示名；不要在 `主程序.py` 里按方块 id 写死描述。
- 启动时 `collect_config_errors()` 会**收集全部配置错误**（不是遇到第一个就停），然后：
  - 检查每个方块都有 `"技能"` / `"特殊效果"` 字段；格式正确；id 合法、不重复、且已登记；主动技能的必填参数齐全；`spawn_electrode.positive_block` / `negative_block`、`charge_positive.block_id` / `charge_negative.block_id` 指向的方块必须存在、必须是真正的正/负极，`spawn_electrode` 不能指向自己或另一个带 `spawn_electrode` 的方块（会无限递归）。
  - **每个 `SKILL_DEFS` / `EFFECT_DEFS` 条目都必须在主程序的 `IMPLEMENTED_SKILL_IDS` / `IMPLEMENTED_EFFECT_IDS` 里登记实现位置**；只登记、没实现的 id 会在启动时报错（新增技能/效果时必须同时写实现并补登记表）。
  - 检查**互斥技能**：`charge_positive` 和 `charge_negative` 不能同时出现在一个方块上；`spawn_electrode` 不能和同方块的其它技能或特殊效果共存（它会让方块创建时直接消失）。
  - 检查**前置技能**：`dodge_charge` 需要正极或负极；`produce_charge` 需要 `charge_positive`；`grow_positive` 需要 `produce_charge`；`faction_hp_bonus_positive` / `faction_hp_bonus_negative` 需要对应的 `charge_positive` / `charge_negative`；`charge_boost` 需要 `charge_negative`；`shoot_electric_ball` 需要 `charge_negative` + `charge_boost`。
  - 只要有一条错误，游戏**不进入主循环**，先弹出“配置错误”窗口，把所有错误逐条列出来（只列错误，不写改法）；内容长时可用滚轮 / 方向键 / PageUp、PageDown 滚动，按 ESC 或关闭窗口退出。窗口打不开时才退回控制台打印。
- **技能/特殊效果必须由字段驱动**：代码里用 `has_skill(球, 技能id)` / `has_effect(球, 效果id)` 判定，参数分别用 `SKILL_DEFS[技能id]` / `EFFECT_DEFS[效果id]`，不许再按方块 id（`block_ice` / `block_fire` / `block_positive` …）写死分支。旧的 `SPECIAL_ABILITIES` / `CHARGE_DEFS` / `POLE_CHARGE` 已删除；下面历史段落里如果出现这些旧名字，按新规则理解。
- 创建方块，一律按照 `("显示名字", (坐标), 'id')` 格式写在主程序"参战名单"区；复制一行改名字/坐标/id 即可新增方块，名单内所有方块自动上场。"显示名字"是结局时显示的胜利者名字（"xx胜利了！"里的 xx）。主程序里创建方块的统一入口是函数 `创建球("显示名字", 坐标x, 坐标y, "球id")`——参战名单和"图鉴编辑器"生成新方块（见"图鉴编辑器约定"）都走它。
- 结局规则：判定"势力"——每个仍有存活的队伍 = 1 个势力，每个无队伍的方块单独 = 1 个势力（无任何阵营时"1 个方块 = 1 个势力"，与旧规则一致）。场上只剩 1 个势力时，先倒计时 `config.VICTORY_DELAY` 秒（期间游戏照常运行）：最后活着的势力是某个队伍 → 窗口正中间显示"xx队胜利了！"（不管队里还剩几个，xx = 队伍字母）；是唯一无队伍的方块 → 显示"xx胜利了！"（xx = 参战名单显示名字）。若倒计时结束时一个势力都不剩（同归于尽 / 最后一方在倒计时中全灭），则显示"平局"；显示后程序逻辑全部停止（物理、伤害/回血数字都不再更新），但窗口保持打开，仍可点叉号或按 ESC 关闭窗口。
- 坐标 = 碰撞箱外接正方形的左上角；(0, 0) 是窗口左上角，x 越大越靠右，y 越大越靠下。
- 主程序里每个方块是一个字典，统一放进 `小球列表`（旧变量名，存的全是方块）；方块属性通过 `球["x"]`、`球["数据"]` 等方式访问（`球` 也是旧变量名，指场上任意一个方块）。
- 比赛单位（都是方块）的贴图放在 `textures\units\` 子文件夹里；图鉴的 `texture` 写"子文件夹名/文件名"（如 `units/block_1.png`）。以后其他用途的贴图（背景、特效等）在 `textures\` 下另建子文件夹，不要和 `units` 混放。
- `config.py` 每一行数据后面都必须附中文注释，说明这项设置的用途和修改建议（help.md 不再重复维护 config.py 的说明，以代码逐行注释为准）。修改 config.py 时必须同步更新或补充行尾注释。

### 阵营系统约定

- 开始游戏前，把鼠标放到某个方块上按键盘 A/B/C/D 键 → 编入 A/B/C/D 队（贴图边缘出现一圈半透明的队伍色边框：A=红 B=蓝 C=绿 D=黄）；按 Q 键 → 离队（边框消失）。开局后按键无效。
- 队伍色、边框粗细、不透明度都在 `config.py` 的"阵营（队伍）设置"里调（TEAM_COLORS / TEAM_RING_THICKNESS / TEAM_RING_OPACITY）。
- 方块的队伍存在字典键 `球["team"]` 里（"A"/"B"/"C"/"D"，None = 无队伍）；边框图片存在 `球["team_ring"]`（编队那一刻用 make_team_ring 生成，离队时清空，每帧直接 blit）。
- 开局后同一队伍的方块碰撞：只发生位置和速度的变化（正常弹开），不掉血、不触发特殊技能（扣血与技能结算整段跳过，见主程序里 `same_team` 的判断）。

### 状态机制约定

- 状态 = 施加到某个方块身上、在一定时间内产生特殊效果的标记。**特殊效果由状态本身提供**（数值写在 `config.py` 的 `STATUS_DEFS` 状态图鉴里）；技能只负责"给谁、给多久"（时长写在 `config.py` 的 `SKILL_DEFS` 里，按技能 id 查）。
- 方块当前带的状态存在字典键 `球["statuses"]`（键 = 状态 id，值 = 状态实例，含 `time_left` 剩余秒数）；统一用 `has_status(球, id)` / `get_status(球, id)` / `set_status(球, id, 秒数, params)` / `remove_status(球, id)` 四个模块级函数操作，效果判断照"目标带没带某状态"写（如 `if has_status(球, "frozen")`）。
- 目前有四种状态：`"ice_slow"`（冰-减速）和 `"frozen"`（冰冻），都由**拥有 `apply_freeze` 技能**的方块在碰撞时施加：目标没有"冰-减速"→ 施加 `ice_slow_seconds` 秒冰-减速；已有"冰-减速"→ 先删掉它、改而施加 `freeze_seconds` 秒冰冻；已冻住 → 不重复施加。**拥有 `extend_freeze` 技能**的方块撞到"已经被冻住的方块"才会延长冻住 `freeze_extend` 秒（没有这个技能的方块只按普通碰撞处理，不延长）。第三种是 `"burn"`（烧伤），见下面的"烧伤（burn）状态约定"；第四种是 `"charge_boost"`（充能加成，拥有 `charge_negative` 的方块收到充能球时获得），见下面的"电球（电极负极方块专属）约定"。
- 拥有特殊效果 `immune_freeze` 的方块互相免疫"冰冻/冰-减速"（当前是冰冻方块和火焰方块）——**这条规则只约束冰-减速/冰冻**；烧伤**不在此列**：烧伤会被（几乎）任何方块获得（含冰块、其他火焰方块、同队伍的火焰方块），连"自己人/自己队伍"的火也照烧——唯一的豁免是"普通队友"（非火焰方块的同队成员）不会因碰撞或队友火焰而获得烧伤。拥有特殊效果 `immune_burn` 的方块永远"获得照常、只是免掉血"。详见下面两个小节："烧伤（burn）状态约定"和"火焰方块（block_fire）与地面火焰区约定"。
- 冻结状态相关的效果取值（如解冻伤害）都从 `config.STATUS_DEFS["frozen"]` 读，不再写在施术者的技能段里。

### 冰冻时暂停 / 冻结结束后生效（正负面 polarity）约定

- **每个状态、每个主动技能都必须写一行 `"polarity"`（正负面属性）**，只有三个合法取值（`主程序.py` 的 `POLARITY_VALUES`），写在 `config.STATUS_DEFS[状态id]["polarity"]` 和 `config.SKILL_DEFS[技能id]["polarity"]` 里：
  - `"bad"` = **负面 debuff**：完全不受冰冻影响，倒计时照常走、效果照常生效；
  - `"good"` = **正面 buff**：方块被冻住时倒计时**暂停**（不是清零，解冻后接着数）、期间效果不生效；
  - `"delay"` = **冻结结束后生效**：冻住期间**先不做，但也不白费**——记在账上，解冻那一刻自动补做一次。
- 判断口全在 `主程序.py` 模块级，**不要在别处再写一遍冻没冻住的判断**：`status_polarity(id)` / `skill_polarity(id)`（查正负面）、`frozen_blocks_effect(球, 状态id)`（状态/倒计时版：该不该跳过）、`status_is_delayed(球, 状态id)`（跳过之后要不要"解冻补做"）、`frozen_blocks_skill(球, 技能id)`（技能版：**某一个具体技能**是不是被冻住施展不出来；不是整个方块一起停）。`polarity` 写漏或写错（包括拼错 `"good"`）会在启动时报**中文 ValueError**，这是刻意的——不许"猜一个默认值"，否则规则会悄悄失效。
- **启动校验**：`main()` 一进门就调 `collect_config_errors()`（模块级），把 `STATUS_DEFS` 里每个状态、`SKILL_DEFS` 里每个带 polarity 的主动技能全查一遍；有错误先弹错误窗口。以后新增状态/技能**必须**写 polarity，否则游戏启动直接报中文错误（2026-10-17 补，见检查报告 M2）。
- **每个开关都必须有真正的读取点**（2026-10-17 补齐，不许再留"死开关"）：
  - 状态倒计时：`ice_slow`、`frozen`、`charge_boost` 的 `time_left -= dt` 全部先过 `frozen_blocks_effect`（`"good"/"delay"` 时暂停；`frozen` 自己保持 `"bad"`，否则会永久冻住）；
  - 烧伤周期：`burn` 的 tick 也过 `frozen_blocks_effect`；`"delay"` 时倒计时照走、到点只 `queue_pending_effect(球, "burn_tick")`，解冻时由 `flush_pending_effects` 调 `apply_burn_tick` 补烧一次；
  - 技能：`apply_collision_skill` **逐个技能**过 `frozen_blocks_skill(caster, 技能id)`；`"delay"` 时把 `(技能id, 目标)` 记进 `球["pending_skills"]`，解冻分支里只补做当时被冻住的那一个技能（不是整个方块所有技能重放）；
  - 一次性好事（充满回血、烈焰升级、烧伤回血）固定按 `"delay"` 处理（记 `"charge_heal"` / `"flame_upgrade"` / `pending_heal_hp`）。
- 当前各机制的归类（改归类就改 config 里那一行 polarity，主程序不用动）：
  - `"bad"`：`ice_slow`、`frozen`、`burn`（三个状态）；`apply_freeze`、`extend_freeze`、`apply_burn`、`plant_fire`（四个主动技能）。所以烧伤**照常在冻住的方块身上烧**、冰冻自己的剩余时间照常倒数（方块一定会解冻，不会被永久冻住）；
  - `"good"`：`charge_boost`（充能加成的剩余时间冻住期间暂停）；
  - `"delay"`：充满回血（`update_charge_system` 里记 `"charge_heal"`）、烈焰升级（`try_flame_upgrade` 里记 `"flame_upgrade"`）、烧伤层数每次 -1 的回血（记 `pending_heal_hp` 数字）、冻住期间欠下的一次烧伤（记 `"burn_tick"`）、冻住期间没施展出来的技能（记 `pending_skills` 的 `(技能id, 目标)` 列表）。
- **正极方块的发球倒计时**（`球["charge_timer"]`，在 `update_charge_system` 里）冻住时**连 `+= dt` 都不做**（暂停，不是清零）；已经在飞的充能球照常飞完（用户明确要求）。
- **负极方块被冻住时**：球到达后充能次数照常 +1，但不给充能加成、不发电球（这一段在 `update_charge_system` 的到达分支里提前 `continue`）。
- **"延迟生效"的记账本**是方块字段 `球["pending_effects"]`（效果名单，同一种效果**只记一笔**，否则升级会越级跳；写名单统一用 `queue_pending_effect`）、`球["pending_heal_hp"]`（欠下的回血总额，按次数累加，所以用数字不用名单）和 `球["pending_skills"]`（冻住期间没施展出来的技能，每笔记 `(技能id, 目标)`，按“技能 id + 对象 `is`”去重）。补做统一走模块级函数 `flush_pending_effects(球)`（在 `step_physics` 的**解冻分支**里、且必须在 `remove_status(球, "frozen")` **之后**调用，否则补做的效果一看"还冻着"又会把自己记回账上、永远做不成）；技能补做由解冻分支自己循环 `pending_skills`（因为 `apply_collision_skill` 是 main() 里的嵌套函数，模块级函数调不到）。`flush_pending_effects` 返回 True 表示"还欠一次充满回血"，由调用处按 `config.CHARGE_HEAL` 加上（回血算法只写在充能机制旁边，不重复）。
- **碰撞技能**在 `apply_collision_skill` 里**逐个技能**用 `frozen_blocks_skill(caster, 技能id)` 判断（注意参数：`caster` 是施术者）；`"delay"` 的技能把 `(技能id, 目标)` 记进 `caster["pending_skills"]` 等解冻补做。同队火焰方块互烧那条额外通道在主碰撞段 `same_team` 分支里，也要各自判断"技能主人"的 `apply_burn` 有没有被冻住（传给 `apply_burn` 的那个方块是**被烧的对象**，另一个才是技能主人）。
- **测试这条机制时务必让冰冻自然到期**（用短时长，如 `do_freeze(球, 1.0, 0.0)` 再推物理步），**不要用 `remove_status(球, "frozen")` 手动解除**——手动解除**不会**触发解冻分支，欠下的"延迟生效"效果不会补做，会误判成功能坏了。
- 已知现状：拥有特殊效果 `immune_freeze` 的方块（当前是冰冻方块、火焰方块）不会被冻住；普通方块、靶子、正极、负极都可以被冻住。正极/负极的充能系统在冻住时会暂停/延后，具体见充能约定。

### 烧伤（burn）状态约定

- 烧伤 = 带"等级 + 层数"两个属性的持续掉血状态，效果数值全在 `config.STATUS_DEFS["burn"]` 里调：每过 `tick_interval` 秒烧一次，扣 `等级 × coef` 的血，同时 层数 -1；层数烧到 0 自动结束。它**不是限时状态**（没有固定时长、不走 time_left 扣完），完全靠层数烧完结束。**火焰方块（block_fire）身上的烧伤，"烧一次"（层数 -1）的间隔比普通方块慢**：实际间隔 = `tick_interval` + `tick_interval_fire_extra`（默认 1.2 + 1.0 = 2.2 秒），想让火方块的火烧得久就调大 `STATUS_DEFS["burn"]` 的 `tick_interval_fire_extra`，想和普通方块一样快就写 0。
- 施加统一用主程序模块级函数 `apply_burn(球, 等级, 层数)`：等级、层数先四舍五入再夹在 0 ~ `max_level` / `max_stacks` 之间（上限在 config 里调）；**等级 ≤ 0 才不施加**（烧了也没用）；**"获得 x 级 y 层" = 累加**——已经带着烧伤的方块再获得时等级 +x、层数 +y（各自夹在 0 ~ 上限之间），还没烧伤的方块 = 从 0 开始加。**只加等级的特殊用法（层数参数给 0）**：目标已带着烧伤 → 等级照常 +x、层数保持不变；目标还没烧伤 → 自动补 1 层"点着"（不会出现有等级却 0 层、烧不起来的烧伤）。火焰区常用这个配法（`enter_burn_stacks` 写 0 = 只加强度）。施术者只负责"给谁、多少等级、多少层"，掉血效果全读 `STATUS_DEFS["burn"]`。
- 拥有特殊效果 `immune_burn` 的方块（当前是火焰方块）**免疫烧伤的"伤害"**（主程序按特殊效果判定，不看队伍）：主程序烧伤周期结算时跳过它的掉血，但它照样获得/显示/消耗烧伤等级与层数（层数照常烧完、烧伤照常结束）。**碰撞施加不认"有技能的方块互相免疫"**：被拥有 `apply_burn` 的方块撞到的任何"非队友"方块（冰块、其他火焰方块都一样）都会获得烧伤等级/层数。**同一个队伍的火焰方块互相撞** → 因为是同队，普通碰撞的掉血/技能结算照常跳过（见阵营约定），但主碰撞里另有一条通道：刚撞上那一刻双方都互相叠加烧伤等级与层数（火焰方块免掉血所以不掉血、也不在碰撞中心种火）。**任何队伍的火焰区**（含自己队伍留下的）烧到拥有 `immune_burn` 特殊效果的方块也会给它叠加烧伤等级/层数（见"火焰方块"约定）。它永远响应：**获得照常、只是免掉血**。
- 烧伤实例的参数存 `状态实例["params"]`：`level`（等级）、`stacks`（层数）、`tick_timer`（下一次烧的倒计时秒数，每物理步 -dt，到 0 烧一次并重置为 `tick_interval`）。
- 显示：烧伤图标和文字都进**状态栏（buff栏）**（图标 = `STATUS_DEFS["burn"]["icon"]`，和别的状态图标一起缩存在 `球["buff_icons"]` 里，格子大小随方块变大）；但烧伤图标**在格子里占得比普通状态图标更大**——缩放尺寸 = 格子边长 × `config.BURN_ICON_GRID_RATIO`（想更醒目就调大它）；主程序画 buff栏时对烧伤图标特殊处理——在上面叠两个数字：**左下角 = 等级、右下角 = 层数**。数字"想要的字号" = 图标尺寸 × `config.BURN_NUM_FONT_SIZE_RATIO`（想数字在图标里占更多位置就调大它）；画面上带**自动适配**：每轮用 `ptext.layout`（参数与 `ptext.draw` 完全一致）实测两个数字加边距的真实总宽，若超过图标宽度就按比例缩小字号，直到放下为止——所以该比例随便调大，两个数字也只会尽量大地填满图标、绝不互相重叠（等级、层数上限在 config 里调——上限 999 就是 3 位数，靠上面的自动缩放保证不会挤在一起）。数字颜色 = `config.BURN_NUM_COLOR` 黄橙色、不透明度固定写满；因为图标本身是红/橙/黄火苗、和数字颜色太接近，而战场背景/方块又多白色，程序再给数字勾一圈**深色描边**（颜色 = `config.BURN_NUM_OUTLINE_COLOR`，粗细 = 数字字号 × `config.BURN_NUM_OUTLINE_WIDTH` 的比例算），深色边在白色背景和橙红火苗背景上都清楚、把数字从背景里"抠"出来。**自动缩字号适配数字大小时，描边厚度也一起计入实测宽度**，描边不会把数字挤出图标。

### 火焰方块（block_fire）与地面火焰区约定

- 拥有 `apply_burn` / `plant_fire` 技能的方块（当前是火焰方块）的技能参数在 `config.SKILL_DEFS` 里。**撞到别的（非队友的）方块**（认不认技能不由碰撞决定：烧伤会被任何非队友方块获得，只有冰雪状态认特殊效果 `immune_freeze`） → 被撞方烧伤等级 +`collide_burn_level`、层数 +`collide_burn_stacks`（数值在 `apply_burn` 里调，累加），并在"碰撞中心"（两个方块外接正方形中心的连线中点）留下一团地面火焰（火焰区）。**同一个队伍的火焰方块互相撞** → 因为是同队，整段掉血/技能结算照常跳过（正常弹开），但主碰撞里有一条额外通道：刚撞上那一刻双方都互相叠加烧伤等级与层数（数值同上，累加；火焰方块免掉血所以不掉血，也不在碰撞中心种火）。**撞到墙壁** → 也在"碰撞接触点"（方块真正碰到墙的那条边线）留下一团火。撞墙火焰的**圆心始终锁定在碰撞接触点**：撞到哪面墙，圆心就钉在哪面墙的边线上（不是挪到方块中心），约一半的火会伸进墙里被挡住看不见，这很正常；撞角落时圆心 = 角落点。
- 火焰区 = 有自己 id（`"fire_zone"`）的**独立地面对象**（不是方块、不占参战名单），字段：`x`/`y`（圆心显示坐标）、`radius`（触发半径）、`team`（继承种火方块的队伍）、`time_left`（剩余秒数，每物理步 -dt，减到 0 从 `fire_zone_list` 移除 = 熄灭）、`texture`（已缩放贴图）、`inside_ids`（当前在范围内的方块 id 集合）。数值全在 `SKILL_DEFS["plant_fire"]` 里调：`fire_zone_size_ratio`（直径 = 火焰方块宽 × 比例）、`fire_zone_duration`（"默认时间"）、`fire_zone_wall_radius_multiplier`（撞墙火半径倍数）、`fire_zone_wall_duration_multiplier`（撞墙火持续时间倍数，撞墙火持续 = 默认时间 × 倍数）、`enter_burn_level` / `enter_burn_stacks`（走进火焰每次累加的等级/层数）。
- 火焰区用**"调用贴图"的方式绘制**（画画面阶段把 `texture` 中心对准 `x`/`y` blit，画在方块下面一层 = 贴在地上），不是"等别的方块到达指定坐标再触发"。
- 触发靠每个物理步的距离判定（两方块中心距离 ≤ `radius` + 方块的半径），每个火焰区记录当前在范围内的方块（`inside_ids`），只有"上一步不在 → 这一步进去了"才触发一次叠加烧伤（`enter_burn_level`/`enter_burn_stacks`）；一直在范围内不重复触发，走出再走进会再次触发。
- **同地点、同队伍的火焰区会合并**：`spawn_fire_zone` 先查"半径 2 像素内、同队伍"是否已经有火团，有就只把剩余时间刷成两者中更久的那个、不再新增一团。两个不同阵营的火焰方块相撞时双方各放一团、圆心几乎重合，不合并的话同一块地方的效果会被算两遍（检查报告 L24）。\n- 火焰区"非队友"判定：`team` 不为 None 且与球的 `team` 相同 = 队友，不触发——**普通方块照此判断**（普通队伍队友走进自家队伍的火焰区不会被烧）；**火焰方块例外**：不管火焰区是谁留下的（自己队伍的也一样），火焰方块走进去都会叠加烧伤等级/层数（它只免疫伤害、不免获得，见烧伤约定）。
- 撞墙种火只在"**刚撞上墙那一刻**"触发，不会顺墙滑动时反复种火：每个方块在 `wall_touch_state` 里记录"上一步有没有贴墙"，只有 False → True 才种一次。**注意顺序**：必须"先读旧状态 → 做判断 → 最后才写本步状态"，反过来写会让条件永远不成立（撞墙防卡死偏转就踩过这个坑，见检查报告 H1）。\n- **火焰方块会被自己刚种下的火立刻罩住**：新火焰区的 `inside_ids` 是空的，而火焰方块自己就在范围里，所以"撞墙/撞方块"下一次就会额外 +1 级烧伤。这是"火焰方块获得烧伤照常"的直接结果，属正常行为（文档已写明）。

### 烈焰升级（block_fire 专属）约定

- 烈焰升级 = 拥有 `flame_upgrade` 技能的方块（当前是火焰方块）的自动强化：**只有拥有这个技能的方块能触发**，其他方块（哪怕带着烧伤）永远不会。当它身上的烧伤"等级"和"层数"同时达到某一次升级的要求（条件、效果全在 `config.py` 的 `FLAME_UPGRADE` 列表里调，默认：第 1 次 等级≥15 且 层数≥5、第 2 次 等级≥20 且 层数≥10、第 3 次 等级≥60 且 层数≥20）时，自动消耗掉它身上**全部**烧伤等级与层数（烧伤状态直接结束），完成 1 次升级；必须按顺序 1 → 2 → 3 进行，总共最多 3 次，升满后不再触发。
- 触发时机：统一在主程序模块级函数 `apply_burn` 的末尾调用 `try_flame_upgrade(球)` 检查（`apply_burn` 每次叠加烧伤后都会自动跑一遍）。`try_flame_upgrade` 只负责"判断条件 + 消耗烧伤 + 按第几次执行效果"，效果数值全读 `config.FLAME_UPGRADE`；条件不够 / 没带烧伤 / 已升满就直接 return，不做任何事。
- 三次升级的效果（都在 `config.FLAME_UPGRADE` 里调）：第 1 次 = 本局航行速度 `球["speed"]` +`speed_bonus`、立即失去 `hp_cost` 生命；第 2 次 = 最大生命 `球["max_hp"]` +`max_hp_bonus`、当前生命 +`hp_bonus`、基础攻击力 +`attack_bonus`；第 3 次 = 受到的碰撞伤害（碰撞"基础伤害"，不含冰冻额外伤害）减 `collision_damage_reduce`（最多减到 0）、烧伤层数每次 −1（被烧一次）时恢复 `burn_heal_hp` 生命（在烧伤周期结算里生效）。
- 升级效果不能直接改图鉴（`球["数据"]` 是所有同 id 方块**共用**的字典，改一个会连累所有同 id 方块），所以创建方块时给每个方块配了**每球一份**的属性：`球["speed"]`（本局航行速度，开局 = 图鉴 speed）、`球["attack"]`（本局基础攻击力，开局 = 图鉴 attack）、`球["flame_upgrade"]`（已升级次数 0/1/2/3）、`球["collision_damage_reduce"]`、`球["burn_heal_hp"]`。碰撞伤害结算（`a["hp"] -= max(0, effective_attack(b) - a["collision_damage_reduce"])`）、速度回归、开局初速度一律读这些每球属性，不再读 `球["数据"]` 里的 speed/attack。
- **升级贴图变亮（"更换贴图"效果）**：烈焰升级的视觉反馈靠"更换贴图"实现——每次升级后，火焰方块画的贴图换成"中心高亮区域更大一圈"的变体，升满 3 次整个方块都变亮。创建方块时只给 `block_fire` 用 `make_flame_glow_texture(基础贴图, glow_radius, glow_strength)` 从基础贴图提前生成 3 张变体，存在 `球["flame_textures"]`（列表，下标 0/1/2 = 第 1/2/3 次升级要换上的贴图；其他方块是空列表）。画画面选贴图时把拥有 `flame_upgrade` 技能的方块判断放最前：`has_skill(球,"flame_upgrade") 且 球["flame_upgrade"]>0 → 画 球["flame_textures"][球["flame_upgrade"]-1]`（这类方块不会被冻/减速，所以不会和状态染色贴图打架）。高亮半径/亮度在 `config.FLAME_UPGRADE` 每次升级的 `glow_radius`（1.0 = 覆盖整个方块）/ `glow_strength`（0 = 不变，1 = 高亮完全变成中心高亮色）里调，`glow_radius ≤ 0` = 该次升级不做贴图变化。**"中心高亮色"由 `make_flame_glow_texture` 运行时自动采样**：取原始贴图圆心附近约 20% 见方区域的平均色作为高亮色，扩散时不掺白（保证升级后火焰本色不变，只扩大高亮范围）。

### 电极方块（block_electrode）约定

- 电极方块（`block_electrode`）是**过渡用方块**：创建时不把电极方块本身放进场上，而是以它的中心为圆心、`config.ELECTRODE_RADIUS` 为半径随机选一条直径，在直径两端各生成一个**正极方块**（`block_positive`）和**负极方块**（`block_negative`）。正/负极方块也在 `config.py` 的"小球图鉴"里各有一条独立属性，可单独调整数值。
- 显示名字规则：电极方块显示名 + `"正极"` / `"负极"` 作为两个极方块的显示名（例如"电极A"生成"电极A正极"、"电极A负极"）。
- 隐藏阵营：两个极方块默认进入隐藏阵营，对外阵营名 = 电极方块显示名 + `config.ELECTRODE_FACTION_SUFFIX`（默认后缀"电极阵营"，如"电极A电极阵营"）。隐藏阵营**不画 A/B/C/D 那种彩色队伍边框**，但算作一个正常势力：同队不互伤、不触发技能。**每个电极方块生成的一对正/负极都有独立隐藏阵营唯一 id**（`electrode_faction` = 显示名 + `#唯一后缀`；`electrode_faction_name` 存对外显示名），即使两个电极方块同名也不会被当成同一个阵营。
- **胜利文字**：电极隐藏阵营胜利时只显示**电极方块原名**（例如“电极A胜利了！”），不要显示完整的“电极A电极阵营胜利了！”，避免文字太长超出窗口。
- 编队规则：开战前在任意一个极方块上按 A/B/C/D，程序用 `apply_team_to_electrode_pair(球, 队伍)` 让**一对正/负极一起**加入该正常队伍；按 Q 离队时同样一对一起回到各自的隐藏电极阵营。初始阵容 `initial_team_map` 里也可以用"电极方块原名"给一对极方块编队（`setup_initial_ropes_and_teams` 会用它同步两只极方块）。
- 每个方块字典新增三个字段：`electrode_parent_name`（来源电极方块显示名）、`electrode_faction`（自己的隐藏阵营名）、`electrode_partner`（另一个极方块引用，正极↔负极互相指向；其中一个被 `retire_ball` 回收时会清空另一个的指向）。
- **自动导线**：电极方块生成正/负极后，由 `connect_electrode_wires()` 自动给这一对之间创建 `ROPE_DEFS["wire"]`（id=`"wire"`，显示名“导线”）。`setup_initial_ropes_and_teams` 以及图鉴编辑器拖出电极方块后都会调用，导线不会断。
- `setup_initial_ropes_and_teams` 会强制一对极方块始终同阵营（初始名单拆开时以正常队伍优先，否则都回隐藏电极阵营）。

### 充能（电极正/负极方块专属）约定

- 充能 = 拥有 `charge_positive` / `charge_negative` 技能的方块才有的“次数”属性（其他方块没有）；每个方块的次数上限、电荷、充满效果、生成上限、黄球距离等参数都在 `config.SKILL_DEFS` 的对应技能里，主程序不用动。
- 每个方块字典里的字段：`charge_count`（当前次数）、`charge_max`（次数上限，来自 `charge_positive` / `charge_negative` 技能的 `max_charge`，其他方块为 0）、`charge_timer`（正极方块生成充能球的倒计时）、`charge_recv_cooldown` / `charge_target_cooldown`（"额外蓝球"挑目标用的两个 1 秒倒计时：最近收到过球 / 最近有球以它为最终目的地，见下面的"额外蓝球"约定）、`charge_dodge_times`（"充能闪避"本场已经成功闪避了几次，见下面的"充能闪避 / 充能护盾"约定）、`shield`（"充能护盾"的护盾点数，任何方块都可能有，0 = 没有护盾）、`pending_full_count`（正极方块被冻住期间"充满"欠下的"集团回血"次数，见下面的冰冻规则）；场上正在飞的充能球放在 `charge_ball_list` 里（**每颗球是一条"路径"**：`path`（依次经过的方块）/ `ropes`（相邻两方块之间的导线，比方块少一段）/ `hop`（当前飞第几段）/ `progress`（当前这一段的比例）/ `pass_charge_used`（这颗球"穿过充能"用过没有）/ `pass_charge_chances`（这颗球自己的"穿过充能"概率表，`None` = 用全局 `PASS_THROUGH_CHARGE_CHANCE`）/ `from_ball` / `to_ball`）。
- **生成**：正极方块每隔 `CHARGE_BALL_INTERVAL` 秒（当前 2.4 秒）"生成一轮充能球"，统一走 `produce_charge_balls(球, exclude_block=None)`（**不要在别处再手写一遍发球逻辑**）：
  - **蓝球** = 沿每条"另一头是**还在场上的负极方块**"的导线各发一颗，点对点（连接距离 1），**当步就出发**。能不能发球/有哪些目标用 `charge_has_any_target(球)` 先问一句；没有目标时发球倒计时清零，重新连上要等满一个完整间隔。
  - **黄球** = **一轮只发一颗**：先 `pick_positive_yellow_target(球, exclude_block)` 从"**连接距离（只沿导线）≤ `POSITIVE_YELLOW_BALL_MAX_DISTANCE`（默认 3）的其他正极方块**"里 `random.choice` **随机挑一个**（用户规定：不管电集团里有几个正极方块，都只发一颗；一个候选都没有就不发），然后**顺着 `wire_path_between` 找出来的最短路径飞**（多段）。
  - **黄球要晚一点出发（`config.CHARGE_BALL_YELLOW_DELAY`，默认 0.6 秒）**：黄球的**第一段和蓝球走的是同一根导线**，同时发会在画面上完全叠成一颗（用户反馈"只看得见一个球"）。做法 = 排进 `pending_yellow_balls`（每项 `from_ball` / `path` / `delay`），在 `update_charge_system` 的**第 1.5 段**倒计时：发球方块死了就作废、被冻住就暂停倒计时（和发球倒计时一致）、到点才真的 `spawn_charge_ball`。**目标/路径在"排队那一刻"就定好**，所以 `produce_charge_balls` 的返回值仍然准（长大判定不受影响）。`reset_game` 要一起清空这个队列。
  - **不要用"两种球不同周期"来防重叠**：周期会漂移，两条节奏总有一段时间刚好又碰在一起（实测约 1/4 的黄球会和蓝球落进同一条导线的时间窗），排延迟才是确定的。`CHARGE_BALL_YELLOW_DELAY` 写 0 = 不延后（会同时出发、可能叠）。
  - 返回"这一轮安排出去几颗球"（排队的黄球也算）；调用方用它决定要不要把方块记进 `pending_growth_checks`（长大分裂的产出判定）。
  - **额外蓝球（2026-10-18 用户新机制）**：一轮产出**只掷一次** `config.INDIRECT_BALL_CHANCE`（默认 0.25）的硬币，中了就 `pick_indirect_negative_target(球)` 从"`wire_distances` 距离 **≥ 2**（间接连接）的**负极**方块"里挑一个满足条件的，再用 `spawn_charge_ball(球, path, config.INDIRECT_BALL_PASS_CHARGE_CHANCE)` 补发一颗蓝球（沿 `wire_path_between` 的最短路径，多段、会穿过中间方块）。
    - **"满足条件"**（两条**任意一条命中就跳过**）：`charge_recv_cooldown > 0`（最近 `INDIRECT_BALL_COOLDOWN_SECONDS` 秒内收到过球）或 `charge_target_cooldown > 0`（最近同秒数内有球的最终目的地是它，球还在飞也算）。两个倒计时在 `update_charge_system` **第 0.5 段**每步减 `dt`；收到球时由 `charge_ball_hit_once` 重置 `charge_recv_cooldown`，发球时由 `spawn_charge_ball` 重置终点方块的 `charge_target_cooldown`。
    - **穿过充能**：这颗粒把自己的概率表存进 `cb["pass_charge_chances"]`，飞行中穿过中间方块时按它抽概率（`pass_charge_used` 仍然保证"一颗球最多靠穿过成功一次"）。**全局 `PASS_THROUGH_CHARGE_CHANCE` 仍然是 0/0**，只有这种额外蓝球会按 `INDIRECT_BALL_PASS_CHARGE_CHANCE`（默认穿过正极 0.05、穿过负极 0.15）触发。
    - 定时产出和"收到球再触发一轮"都会走 `produce_charge_balls`，所以两种产出都会掷这次硬币。
- **球色（只是区分，规则完全一样）**：球要飞去给**正极方块**充能 → 黄色（`CHARGE_BALL_POSITIVE_COLOR` / `_GLOW_` / `_CORE_`）；给负极 → 默认蓝色（`CHARGE_BALL_*`）。**颜色不存进球的字段**：画画面时看 `cb["to_ball"]["id"] == "block_positive"` 现算，保证和"终点是谁"永远一致。
- **飞行**：充能球以 `CHARGE_BALL_SPEED` 沿**当前这一段的两个方块中心连线**推进（速度按当前段长度换算，导线拉长也保持画面速度）；路径上任何方块死亡、或任何一段导线被删，球立即作废消失。**画画面也要按 `path[hop]` / `path[hop+1]` 取当前段**，不要再用旧的 `cb["rope"]`。
- **"穿过"与到达**：
  - 飞完**中间**某一小段（`hop + 1 < len(ropes)`）时算"**穿过**"那个中间方块，但**穿过不再给它充能**（2026-10-17 用户要求：一颗充能球只有"到达"这**一次**充能，不许路上白给）。代码逻辑还留着：先看 `cb["pass_charge_used"]`（"一颗球最多只能成功一次"的老规则保留），再按 **`config.PASS_THROUGH_CHARGE_CHANCE.get(方块id, 0.0)`** 抽一次——**但现在字典里负极、正极都是 0.0（已关闭）**，所以永远抽不中。**想恢复就只改 config 那两个数字**（0.15 / 0.05），主程序不用动。
  - 飞完**最后一段**才叫"到达"终点方块：**先按下面的"概率充能"决定这次充不充上**（负极必定充上；正极要走 `try_positive_yellow_charge` 抽一次），再调 `on_charge_ball_arrive(终点, cb["from_ball"])`（`from_ball` = **发球的那颗正极方块** = 球的 `path[0]`，给"再传一站"排除用）。**必须传"发球方块"，不要传 `ropes[0]`（出发的那根导线）**——正极之间不能直连，黄球永远是多段路径（A-负极-B），拿"出发导线"去比"自己出球的第一步"永远比不中，护栏等于没有，两个正极会互相弹球（2026-10-17 实测：负极从 10 秒充满一次变成 0.1 秒一次、每秒 38 次充能）。
- **正极方块收黄球 = 概率充能**（用户要求，数值全在 config 的 `POSITIVE_YELLOW_CHARGE_*`）：方块字段 `球["yellow_charge_chance"]`（初始 = `..._CHANCE_START` 默认 1.0，**每个方块各记一份**）和 `球["yellow_charge_idle"]`（距离上次成功过了多少秒）。到达终点那一刻：
  - **负极方块** → 直接 `charge_ball_hit_once`（必定充上，不抽概率）；
  - **正极方块** → `try_positive_yellow_charge(球)`：**抽中** = 充能一次 + 概率 `-..._CHANCE_STEP`（默认 0.05）+ `idle` 清零；**没中** = 不充能（次数不涨、充满效果不触发）+ 概率 `+..._FAIL_BONUS`（默认 0.025）+ **`idle` 不清零**（用户说的是"没有成功"，失败不算成功）。
  - **缓慢恢复**写在 `update_charge_system` 的**第 0 段**：只要概率 < 1 就 `idle += dt`，`idle` 超过 `..._RECOVER_DELAY`（默认 6 秒）后每步 `概率 += ..._RECOVER_SPEED * dt`（默认 0.05/秒），最多回到 1.0。所以概率掉到 0 也不会永久废掉。这一段是"被动爬升"，冻住时照常走。
  - **这个概率只管"到达那次充能"**：`on_charge_ball_arrive` 里的"再传一站（50% 产出）"、以及"穿过充能"（现在是 0，已关闭）都是**另外的效果**，不受它影响。返回 True/False 给调用处决定作战记录怎么写。
- **`charge_ball_hit_once(方块)`** = "球落到某个方块身上、把它充能一次"（到达和穿过都走它）：`charge_count` +1；攒满上限时归 0 并触发充满效果（正极 = `trigger_positive_full_heal`、负极 = 自己回血，含冻结的延迟记账）。**充满效果的算法只写在这一处**，别再抄一份。
- **充能闪避 + 充能护盾（2026-10-18 用户新机制，模块级函数；**以前那个"消耗充能挡伤害"现在叫"充能闪避"，"充能护盾"这个名字改给下面的护盾**）**：
  - **充能闪避 `try_charge_dodge(球, 伤害, 来源, balls)`**：**拥有 `dodge_charge` 技能**的方块**收到伤害**时，只要 `charge_count ≥ 1`，就有 `SKILL_DEFS["dodge_charge"]["chance"]`（当前 0.6）的概率**消耗 1 层充能**，让**这一次伤害完全不生效**；每个方块每场游戏最多闪避 `SKILL_DEFS["dodge_charge"]["max_times"]`（默认 5）次（记在 `球["charge_dodge_times"]`，重开一局/方块重建时归 0）。**没抽中时不消耗充能、也不占次数**；没有这个技能、没充能层数、次数用满 → 直接返回 False（不抽概率）。闪避成功写作战记录 + AI 日志 `E DODGE | 方块i | 剩余充能 | 本场已闪避次数`；血量没变，所以 `D` 行不会出现、也不弹红色伤害数字。
  - **闪避 = 这一下没打中（2026-10-18 增强）**：碰撞那边用 `apply_damage_to_ball` 的**第二个返回值**（是否闪避）决定要不要放技能——`b_dodged` 为 True 时**跳过 `apply_collision_skill(b, a)`**（火焰的烧伤 + 种火、冰冻的冰-减速/冻住都不生效），冰块的"延长冰冻"也加了 `not b_dodged` 条件。**被护盾吃掉的伤害不算闪避**（技能照常生效）。**场地效果（火焰区）和不造成伤害的效果闪避不了**——它们不走伤害这条路，用户明确要求不要覆盖。
  - **充能护盾 `grant_charge_shield(球, balls)`**（闪避成功时自动调用）：从 `球["connection_distances"]` 里 `== 1`（**直接连接**，任意绳子都算；间接连接 > 1 不算）的、仍在 `balls` 里的方块中 `random.choice` **随机挑一个**，给它 `shield += SKILL_DEFS["dodge_charge"]["shield"]`（默认 20）。没有直接相连的方块 → 不发（闪避本身照常生效）。发放时写作战记录 + AI 日志 `E SHIELD | 方块i | 变化量(+20) | 当前护盾`。
  - **护盾规则**：`球["shield"]` 是"额外的血"，**先扣护盾、护盾扣完剩下的才扣生命**，护盾没扣完之前不会死；护盾不会自动消失，只有受伤才消耗；任何方块都可能有（只要和电极方块直接相连）；重开一局/方块重建归 0。
  - **统一入口 `apply_damage_to_ball(球, 伤害, 来源, balls)`**（模块级）：**闪避 → 护盾 → 生命**，返回 `(这次真正从 hp 扣掉多少, 这次是否闪避成功)`。**所有掉血的地方都必须走它**，不要再各写一份 `if not dodge: hp -= damage`。顺序上**闪避优先于护盾**：闪避成功时这次伤害直接没了、护盾一点不消耗。
  - **调用点（6 处）**：`apply_burn_tick`（烧伤发作，烧伤层数照常 -1；函数签名因此变成 `apply_burn_tick(球, balls)`，`flush_pending_effects(球, balls)` 也一样带上名单）、解冻代价（thaw_damage + 额外损失）、碰撞伤害 ×2（`collide_damage` 两边各一次）、被冻住时又被撞的冰冻额外伤害 ×2、电球命中（`ELECTRIC_BALL_DAMAGE`）。**新增任何掉血机制时记得也接上它**；烈焰升级自己扣的 `hp_cost` 不算"收到伤害"，**不要接**。
  - **显示**：画血条那一段在血条**外侧**（血条在上方就画在血条上方，血条被挤到方块下方就画在下方）多画一条蓝色护盾条——宽度 = 血条宽度，高度 = `SHIELD_BAR_HEIGHT`（更细），填充比例 = `护盾 ÷ 最大生命`（x 点护盾和 x 点生命一样长），超过最大生命画满；`shield <= 0` 不画。相关 config：`SHIELD_BAR_HEIGHT` / `SHIELD_BAR_GAP` / `SHIELD_BAR_BORDER_WIDTH` / `SHIELD_BAR_FILL_COLOR` / `SHIELD_BAR_BORDER_COLOR`。
  - 闪避和"充满效果"**共用同一个 `charge_count`**：闪避一次就少攒一层（这是机制的代价，不要另开一个独立层数）。
- **`on_charge_ball_arrive(终点, 发球方块)`** = "真正到达之后、除充能一次以外的接收效果"：负极 → 充能加成（1.2 秒内第二次就发电球，冻住时整段跳过）；正极 → 按 `POSITIVE_TRIGGER_CHANCE` "再生成一轮"（用 `produce_charge_balls(球, exclude_block=发球方块)`，实现"B 不会把新球发回给 A"：**黄球目标里跳过"这颗球是谁发的"**；蓝球照发、不受排除影响）。**这一轮连锁产出不记 `pending_growth_checks`（不算长大机会）**，见下一条。
- **正极方块"充满效果" = 给整个电集团的正极方块回血**（用户明确要求，**不是**"快速连发几颗球"——那套旧代码已经删掉了，见本节末尾）：`trigger_positive_full_heal(球)`（负责冻结的记账/延迟）→ `heal_positive_group(球)`：遍历 `wire_group_members(球)`（**只认导线**），只要成员 `id == "block_positive"` 且没满血，就 `hp = min(max_hp, hp + config.POSITIVE_FULL_HEAL)`（默认 10）。**负极少回、别的电集团的正极也不回**；绿色回血数字由 step_physics 的"自动检测回血"统一弹出，不用另外写。
- **`pending_growth_checks` 必须是 main() 级的列表**（不是 `update_charge_system` 的局部变量）：判定统一写在 `update_charge_system` 的最后一段，而"定时产出"写在同一个函数的第 1 段；`update_charge_system` 开头清空、末尾统一 `try_positive_growth`。**只有"定时产出"（第 1 段）会记进这个名单**，`on_charge_ball_arrive` 里的连锁产出**不记**。
- **"产出判定"（长大分裂用）**：只有"定时产出"（第 1 段，每 `CHARGE_BALL_INTERVAL` 秒一轮）记进 `pending_growth_checks`，在 `update_charge_system` 的最后统一 `try_positive_growth`——因为分裂会往 `小球列表` 里加新方块，不能在遍历 `小球列表`（第 1 段）或遍历充能球（第 2 段）的中途加。**一次产出不管发了几颗球都只记一次**。**"收到球触发的连锁产出"不算长大机会**（2026-10-17 用户要求）：以前也算，结果连锁时产量被放大几十倍，正极方块疯狂长大分裂（实测 53 秒分裂 32 次、场上 33 个正极）。
- **冰冻规则（和上面"正负面"一节的对应关系）**：
  - 正极方块被冻住 → 发球倒计时暂停（照旧）；**收到球时的"再传一站"是正面效果 → 直接不做，解冻也不补做**（和负极冻住时不发电球同一种处理）；
  - **冻住期间真的充满了** → 正极的"集团回血"记在 `球["pending_full_count"]`（+1），负极的回血记 `pending_effects` 里的 `"charge_heal"`；两者的补做都在 step_physics 的解冻分支里、**必须在 `remove_status(球, "frozen")` 之后**：回血照旧由 `flush_pending_effects` 的返回值决定，正极的集团回血用 `while 球["pending_full_count"] > 0: 减 1 并 heal_positive_group(球)` 逐次补做（按**解冻那一刻**的集团成员算，集团可能已经变了）。
- **显示**：`charge_count > 0` 时在方块正中间用 `CHARGE_NUM_COLOR` 蓝色数字显示次数（带 `CHARGE_NUM_OUTLINE_*` 深色描边；字号 = 方块宽 × `CHARGE_NUM_FONT_RATIO`，多位数用 `ptext.layout` 实测后自动缩小，保证不溢出方块）。球色只影响球本身，次数数字不分正负、都是蓝色。
- 充能球画在方块之上、墙壁之下（战斗效果裁切区内）；充能次数数字和冰冻数字一样走 `screen_text_queue` 直接画在实际窗口上。
- **测试这条机制的坑（实测踩过）**：把参战的双方**编成同一队**去测充能，会让"场上只剩 1 个势力"立刻成立 → 3 秒后胜利文字出现、**整局逻辑冻住**，现场表现为"球不发、次数不动"，很容易误判成充能坏了。测这类机制要用**两个敌对势力**，并且把双方血量临时拉高（例如 `hp = max_hp = 100000`）避免半路被打死。
- `reset_game()` 会清空 `charge_ball_list`（正在飞的球），重开一局后所有方块的充能次数从 0 开始。
- **已经删掉的旧机制（别再写回来，需要时从 git 历史里找）**：正极方块充满时"朝随机一根导线快速连发几颗球"——相关的 `send_positive_burst`、`trigger_positive_full_burst`、`pending_charge_bursts` 队列、`POSITIVE_FULL_BALL_COUNT` / `POSITIVE_FULL_BALL_GAP` 两个配置项、以及字段 `pending_burst_count`（改名为 `pending_full_count`）都已删除，现在正极的充满效果就是上面的"集团回血"。

### 电荷 / 连接距离 / 电集团（电极方块的连接规则）约定

- 数值全在 `config.py` 的"电荷 / 连接距离 / 电集团（电极方块的连接规则）设置"一节与 `SKILL_DEFS` 的 `charge_positive` / `charge_negative` 技能里（`pole_charge` / `max_direct_negatives` / `negative_neg_limit` / `spawn_group_limit` / `spawn_faction_limit` 等），主程序不用动。
- **两个"连接距离"地图**（都在 `update_connection_distances()` 里整体重算，**绳子和方块一变就重算，不要手动去增删某一条**）：
  - `球["connection_distances"]` = 沿**所有绳子**算的连接距离（**这就是"连接距离"的本体**，原来的"直接连接" = 距离 1、"间接连接" = 距离 > 1）；
  - `球["wire_distances"]` = **只沿导线**算的连接距离（**电集团内部的一切判断都用这份**：黄球飞多远、负极能不能连负极、抄近路、`wire_group_members`）。
  - 两份都是 `{对方 id(球): 距离}`，查不到对方 = 两者之间没有路径。统一用 `connection_distance(球, 对方, only_wire=False)` 查，**不要再写 `display_name in 某个列表` 那种判断**。
  - **旧字段 `connection_status` / `indirect_connection_status` 已删除**；唯一用到"直接连接"的地方（`effective_mass`）改成"遍历 `connection_distances` 里 `dist == 1` 的邻居"，用 `ball_by_id_lookup(id)` 找回方块对象。函数名也从 `update_indirect_connections` 改成 `update_connection_distances`。
- **电荷**：`球["charge"]`，创建方块时按拥有技能的 `pole_charge` 累加（当前正极 +2、负极 −1），其它方块 0；升级/长大都不改它。
- **电集团**：`wire_group_members(球)` 沿 `wire_distances` 走出整团（只认导线）；`wire_group_charge(成员列表)` = 成员电荷的代数和（被导线连进来的普通方块电荷是 0，不影响结果）。这个数只用于连接判定。
- **自动接线规则**：全部集中在 `can_auto_connect_poles(a, b)`（`auto_connect_electrode_wires` 只负责"挑有阵营的电极方块 → 比物理距离 → 调它 → `create_rope`"）：
  1. 已直接连着（`wire_distances` 里 == 1）→ False；
  2. 在同一个电集团里（`wire_distances` 有值且 ≠ 1）→ 只有"距离 > `ELECTRODE_SHORTCUT_MIN_DISTANCE`（默认 2）"才 True（**抄近路，也是唯一允许正极-正极直连的情况**）；距离 ≤ 阈值一律 False；
  3. 两者还没连上时，依次查：**集团电荷限制**（某集团电荷 ≥ `GROUP_CHARGE_HIGH` 就只能再收负电荷方块、≤ `GROUP_CHARGE_LOW` 就只能再收正电荷方块，两边都要过得去）→ **正极限制**（`direct_negative_count` ≥ `POSITIVE_MAX_DIRECT_NEGATIVES` 就不能再连负极；正极-正极直接 False）→ **负极连负极条件**（两边的 `negative_charge_within_two`（连接距离 ≤2 内其它方块的**负电荷**总数，正电荷不算）都要 ≤ `NEGATIVE_NEG_CHARGE_LIMIT`）。
- **玩家手动连的导线不受这套规则约束**（用户明确要求）：绳子界面只走原来的 `rope_teams_compatible`（阵营规则），不要把这套电极规则塞进去。
- 实测提醒：判断"能不能连"之前**先想清楚两个方块是不是已经在同一个集团里**（很容易忘掉中间隔着一个方块就把它们连成一团了）——同一集团走的是第 2 条（抄近路）而不是第 3 条。

### 电球（电极负极方块专属）约定

- 数值全在 `SKILL_DEFS` 的 `shoot_electric_ball`（伤害/速度/追踪/半径/连发惩罚）、`charge_boost`（持续时间）、`charge_negative`（充满回血等）与状态图鉴 `STATUS_DEFS["charge_boost"]`（`speed_bonus` / `attack_bonus` / `icon`）里；改数值不用改主程序。
- **充能加成（状态 `"charge_boost"`）**：拥有 `charge_negative` 的方块**每收到一颗充能球**就 `set_status(球, "charge_boost", SKILL_DEFS["charge_boost"]["duration"])`（默认 1.2 秒；重复收到会刷新 `time_left`，等于重新数满）。它只负责"到点消失"（计时分支写在 step_physics 的状态段里，照 burn 那样单独一段）；**效果在使用处临时加上去，不改 `球["attack"]` / `球["speed"]` 本身**：`effective_attack` 里 +`attack_bonus`（冰冻优先级更高，仍返回 0），"速度回归"段里巡航速度 +`speed_bonus`（所以方块真的会跑得更快）。图标 `textures/status/charge_boost.png`，进 buff栏按普通状态规则排格。
- **触发**：写在 `update_charge_system` 的"到达"段——球到达负极方块时先记 `already_boosted = has_status(to_ball, "charge_boost")`，再刷新状态；`already_boosted` 为真（= 1.2 秒内第二次收到球）就调 `fire_electric_ball(to_ball)` 发射电球。没有敌方目标时不发射。
- **连发限制（`球["electric_heat"]`，用户要求）**：`fire_electric_ball(球)` **一进门**先算 `electric_ball_fail_chance(球) = min(1.0, len(球["electric_heat"]) * config.ELECTRIC_BALL_HEAT_FAIL_CHANCE)`（每条默认 +0.4），抽中了就**直接 `return False`**——那颗电球不出现、也**不加**新惩罚（只写一条作战记录）。**真的发出去之后**才 `球["electric_heat"].append(config.ELECTRIC_BALL_HEAT_SECONDS)`（默认 0.5 秒），所以连发几颗就有几条同时在跑；`update_electric_balls(dt)` **开头**逐条 `-dt`、`≤0` 删掉（**各自计时、分开恢复**，暂停时不动、冻住时照常走表）。`fire_electric_ball` 的返回值因此改成 `True/False`（发射成功/被拦下或没敌人），调用处不用改。
- **电球本体**：每颗球存在 `electric_ball_list` 里，字段 `team`（**发射那一刻的阵营**，不是发射者对象，所以发射者先死也照样判定）、`x`/`y`（圆心）、`dir_x`/`dir_y`（当前方向单位向量）、`target`（锁定的目标方块）、`homing_left`（剩余锁定秒数）、`radius`。飞行、追踪、命中、碰墙全部在 `update_electric_balls(dt)` 里，由 step_physics 在 `update_charge_system(dt)` 之后调用一次。
- **敌人判定统一走 `is_enemy_block(球, 阵营)`**，规则与碰撞系统的 `same_team` 完全一致：双方都有阵营且相同 = 自己人（电球穿过去，不打），其余（阵营不同、或有一方没阵营）都算敌人。所以同组电极的正/负极互为"自己人"，同队队友也不会被打到。
- **追踪与命中**：只在 `homing_left > 0` 且 `target` 仍在 `小球列表` 里时追踪（每步把方向重新指向目标中心）；锁定时间用完或目标已死 → 保持当前方向直线飞。飞行中碰到**任意**敌方方块（谁先碰到算谁，不限于最初锁定的那个）→ 扣 `ELECTRIC_BALL_DAMAGE` 并让电球消失；电球边缘碰到战斗场景四边墙壁也立刻消失（不反弹）。命中判定用"两圆心距离 ≤ 电球半径 + 方块半径"，和火焰区一致。
- **绘制**：电球画在方块之上、墙壁之下（与充能球同一层，战斗效果裁切区内），由外到内三层同心圆（`ELECTRIC_BALL_GLOW_COLOR` → `ELECTRIC_BALL_COLOR` → `ELECTRIC_BALL_CORE_COLOR`）。**电球是蓝色的**（2026-10-17 用户要求，原来是金黄色、容易和黄色充能球看混），蓝色 = 负极这边的东西，黄色 = 正极那边。
- `reset_game()` 会清空 `electric_ball_list`，重开一局后正在飞的电球和所有充能加成都不复存在。
- **已知限制**：`CHARGE_BALL_INTERVAL`（当前 2.4 秒）比 `NEGATIVE_BOOST_SECONDS`（1.2 秒）长，"正常一对电极（只有一条导线）"收到球时加成早已过期，**目前打不出电球**——必须让两颗球在 1.2 秒内先后到达（例如开战前手动多绑一条导线）才会触发；这一条留待以后新增机制解决，不要靠改 `CHARGE_BALL_INTERVAL` 绕过。

### 正极方块"长大分裂"约定

- 数值全在 `SKILL_DEFS` 的 `grow_positive`（长大概率/幅度/次数/分裂冲刺速度）和 `faction_hp_bonus_positive` / `faction_hp_bonus_negative`（阵营增幅）以及 `charge_positive` / `charge_negative`（生成上限）里；改数值不用改主程序。
- **判定入口**：`update_charge_system` 里，正极方块每"**定时**产出一次充能球"就把自己记进 `pending_growth_checks`（main() 级列表），等**遍历 `小球列表` 的循环和充能球飞行都走完**再在函数末尾统一调 `try_positive_growth(球)`——因为分裂会往 `小球列表` 里加新方块，不能在遍历它的过程中加。**一次产出不管发了几颗球都只记一次**（用户明确要求：同时连两条导线也只算一次机会）。**"收到球触发的连锁产出"不算**（2026-10-17 用户要求，原因见"充能约定"里那两条）。
- `try_positive_growth` 只做三件事：掷 `SKILL_DEFS["grow_positive"]["chance"]` 的硬币 → 中了就长大一档（`apply_ball_size(球, 球["hitbox_size"] + SKILL_DEFS["grow_positive"]["amount"])`）→ 长满 `SKILL_DEFS["grow_positive"]["times"]` 时先 `apply_ball_size(球, 球["数据"]["size"])`（**尺寸按图鉴初始值复原**，不是减回去）、`grow_count` 清零，再 `spawn_from_positive(球)`（**不是**直接生成，见下面"生成上限"）。**"禁用生成"只拦最后这一步：前面"长大 / 体型复原"照旧，用户明确要求不许因此取消变大效果。**
- **生成哪种方块（`spawn_pole_type_by_charge(母体)`，2026-10-18 用户改的规则）**：不再"固定先试正极"，改成**按所在电集团的电荷**抽：
  - `母体["wire_distances"]` 为空（不在任何电集团里）→ **无法判定电荷 → 直接返回 `"block_positive"`**；
  - 否则 `charge = wire_group_charge(wire_group_members(母体))`，`p_负极 = clamp((charge - SPAWN_CHARGE_MIN) / (SPAWN_CHARGE_MAX - SPAWN_CHARGE_MIN), 0, 1)`；`random() < p_负极` → 负极，否则正极。所以电荷 ≥ `SPAWN_CHARGE_MAX`(4) 必出负极、≤ `SPAWN_CHARGE_MIN`(-2) 必出正极、正中间(1)是 50/50。
  - `SPAWN_CHARGE_MAX - SPAWN_CHARGE_MIN <= 0`（配置写反）时退化成"`charge >= max` 就负极"，不会除零崩掉。
- **生成上限（`spawn_from_positive(母体)`）**：先抽"想要哪一种"，再看数量够不够：
  1. `pole_spawn_allowed(母体, 抽出来的那种)` 通过 → `spawn_pole_clone(母体, 那种)`；
  2. 那种不通过（数量到上限、或场上没空位）→ **直接试另一种**（用户明确要求：这时**电荷判定暂时作废、不再重新抽**）；
  3. 两种都不许 → 什么都不生成（只写一条作战记录）。
  - `pole_spawn_allowed(母体, pole_id)` 两道判定，**都要 `数量 < 上限`**（不是 `≤`，这样"数量不超过 6/3"才成立、场上永远不会有第 7 个正极）：① `wire_group_members(母体)` 里同极方块数量 < `*_SPAWN_GROUP_LIMIT`；② `faction_pole_members(母体, pole_id)` 数量 < `*_SPAWN_FACTION_LIMIT`。
  - `faction_pole_members(球, pole_id)` = 同 `球["team"]`、还活着、id 匹配的方块；**`team` 为 None 时只算它自己**（和"结局判定"里"没阵营各自一个势力"一致）。
  - 生成成功后**立刻**调一次 `update_pole_milestones()`。
  - **"禁用生成"只拦这一步**：`try_positive_growth` 里前面的"长大 / 体型复原"照旧执行，用户明确要求不许因为到上限就取消变大效果。
- **阵营增幅（`update_pole_milestones()` + main() 级 `milestone_bonus` 字典）**（2026-10-18 用户改：从"触发时给已连导线的方块加一次"改成"阵营级、每个阵营每种极各只触发一次"）：
  - 键 = `(pole_id, 阵营键)`，值 = 加了多少 `max_hp`。`pole_faction_key(球)` 把 `球["team"]` 变成可哈希的键（没阵营的统一用字符串 `"无阵营"`）。
  - 某阵营存活友方**正极**第一次 ≥ `POSITIVE_MILESTONE_COUNT`(6) → 该阵营**所有**正极方块 `max_hp += POSITIVE_MILESTONE_HP_BONUS`(25)；某阵营存活友方**负极**第一次 ≥ `NEGATIVE_MILESTONE_COUNT`(3) → 该阵营**所有**负极方块 `max_hp += NEGATIVE_MILESTONE_HP_BONUS`(20)。
  - **正极和负极是两本独立的账**：正极的增幅只加正极、负极的增幅只加负极。改造前那段代码只 `if ball["id"] != "block_positive": continue`，等于**负极里程碑也把 +20 加到了正极身上**，这是 bug，不要再写回去。
  - **不再要求 `wire_distances` 非空**：增幅是整个阵营的；新生成的方块出生时本来就没导线，要求连线会和"新方块直接带增幅"自相矛盾。
  - 触发这一刻在场的方块**只加 `max_hp`、不加 `hp`**（和原来一样）。**触发后永久生效**：`milestone_bonus[done_key]` 记着加了多少，`spawn_pole_clone` 用 `faction_pole_hp_bonus(pole_id, 母体["team"])` 查出来、作为 `创建球(..., hp_bonus)` 的参数传进去，新方块 `hp` / `max_hp` **一起加**（按新上限满血出生）。**每个阵营的每种极只会触发一次**，不会因为后来数量再次凑够而重新触发。
  - `reset_game` 里 `milestone_bonus.clear()`。调用点（用户要求的"只在生成、死亡时判定"）：`spawn_from_positive` 生成成功后、step_physics 清掉死亡方块后、`retire_ball` 回收后、`start_battle`（开局就凑够了也要触发）。
  - `创建球(显示名字, x, y, 球id, hp_bonus=0)` 的 `hp_bonus` 就是给这条规则用的：在**创建时**一次算好出生血量，AI 日志 `B` 行写出来才是真实血量（`创建球` 里 `出生生命 = 数据["hp"] + hp_bonus`、`出生上限 = 数据["max_hp"] + hp_bonus`）；**绝不许改图鉴 `球["数据"]` 里的 hp / max_hp**。
- **`apply_ball_size(球, 新尺寸)`**：以**方块中心**为基准改尺寸（中心不动，看起来从中心往外长），要一起重算的东西：碰撞箱（`hitbox_size` / `width` / `height`）、贴图（从图鉴 `texture` 路径重新加载原图再拉伸）、两张冰染色贴图、烈焰贴图变体、buff栏格子与图标、队伍边框，最后把位置夹回 `活动范围` 内。**血量 / 攻击力 / 质量等其它属性一律不动。**
- **`build_buff_icons(方块宽度)`**：buff栏"格子边长 + 图标缩放"的算法已抽成这个公用函数，`创建球` 与 `apply_ball_size` 共用一份——以后改格子算法只改它一处，不要在两处各写一遍。
- **`spawn_pole_clone(母体, pole_id)`**（原来叫 `spawn_positive_clone`，现在正/负极都能生成）：先 `find_free_spawn_position`（随机试若干次，找一个不压墙、不和任何方块外接正方形重叠的位置；找不到就返回 None、这次不生成），再走 `创建球(..., pole_id, faction_hp_bonus)` 建新方块（尺寸按 `config.小球图鉴[pole_id]` 的初始值）。新方块**除阵营和"阵营增幅"外全部是图鉴初始值**（增幅见上面那条）。
  - **阵营**：母体有阵营 → 新方块 `apply_team_value` 成同一个；母体**没有阵营** → 现造一个新隐藏阵营（名字 = 电极名 + `ELECTRODE_FACTION_SUFFIX`，唯一 id 用新方块的 `id()` 当后缀），**母体和新方块都要进这个阵营**（母体用 `apply_team_value` + `sync_team_along_wires`，让整条导线链一起跟上、一对正负极不被拆散；新方块刚出生没导线、同步扫不到它，必须**单独再赋值一次**——这里漏过一次，实测才发现新方块停在"没阵营"）。
  - **名字**：`电极名 + "正极"/"负极" + 全局递增编号`（`clone_index`，例如"电极A正极2"、"电极A负极5"）。**必须保证不重名**——显示名字仍然用于按名字查方块（`find_ball_by_display_name`、参战名单），重名会让查找出错。
  - **冲刺速度**：新方块 `speed_bonus_left = POSITIVE_CHILD_SPEED_BONUS`，初速度大小 = `speed + 冲刺`、方向随机（照 `start_battle` 那样再来一次 `nudge_axis_aligned_direction`）。**生成负极时也用这同一套冲刺**（同一个生成机制，用户没另外规定）。
- **冲刺速度的衰减**：`球["speed_bonus_left"]` 每物理步减 `POSITIVE_CHILD_SPEED_DECAY * dt`（减到 0 为止），这一段写在 step_physics"速度回归"段的**状态判断之前**（冻住时也照样走表）；同时把 `speed_bonus_left` **加到巡航速度上**，所以它是靠现有的速度回归自然减速的，不要另写一套"手动改速度"的逻辑。
- 方块字典里为此新增两个字段：`grow_count`（长大次数，只有正极方块会用到）和 `speed_bonus_left`（剩余冲刺速度，其它方块恒为 0）。

### buff栏（状态图标栏）约定

- buff栏 = 显示在方块最下端的透明区域，**背景完全透明、不画格子**，只在格位正中间画不透明的状态图标；前 `BUFFBAR_ROWS_IN_BLOCK` 排贴着方块最下边画在方块内，多出来的排向下画在方块正下方（方块下边的空地）。
- 格子算法（数值都在 config.py 的"buff栏（状态图标栏）设置"里）：格子边长 = `max(方块宽 ÷ BUFFBAR_COLUMNS, config.BUFFBAR_TILE_MIN_SIZE)` 作为**最小边长下限**（想完全跟着方块成比例就写 0）；同时用 `config.BUFFBAR_TILE_MAX_SIZE` 作为**最大边长上限**（写 0 = 不封顶）——大方块（靶子等）的格子被它封住，图标不会盖满整个方块：先取 `max` 下限再取 `min` 上限即可。共 `BUFFBAR_ROWS` × `BUFFBAR_COLUMNS` 个格位，图标按"从左到右、从上到下"填格。想改格子大小就改 `BUFFBAR_COLUMNS` / `BUFFBAR_TILE_MIN_SIZE` / `BUFFBAR_TILE_MAX_SIZE`，想改几排在方块内就改 `BUFFBAR_ROWS_IN_BLOCK`。
- 图标来源：状态图鉴 `STATUS_DEFS` 里每个状态可配 `icon`（填 `textures\` 下的"子文件夹名/文件名"，如 `status/xxx.png`）；写 `None` = 该状态不显示图标、不占格子。图标贴图统一放 `textures\status\` 子文件夹。
- 状态消失（从 `球["statuses"]` 移除）时图标跟着消失，剩余的图标按当前字典顺序自动前移补位；主程序每帧按 `球["statuses"]` 顺序重排即可，无需手动搬移。
- 主程序在创建方块时提前把各状态图标缩放到"格子大小 × superscale"存入 `球["buff_icons"]`（键 = 状态 id），并记录 `球["buffbar_tile_side"]`（格子边长显示像素）；画画面时在贴图/队伍边框之上画图标。`config.BUFFBAR_ENABLED = False` 可整体关闭。
- 主程序画 buff栏时对"烧伤"图标特殊处理：在图标上叠等级/层数两个小数字（见"烧伤（burn）状态约定"）。

### 画面显示顺序约定

画面各元素从下到上的绘制优先级固定为：
**地面（白色平台）→ 特殊地面召唤物（火焰区等）→ 方块 → 四周的墙壁 → buff栏（状态图标栏）→ 血条（最顶层）**。
护盾条（"充能护盾"的蓝色细条）和血条在**同一层**、紧贴着血条外侧画（先画护盾条、再画血条），不影响这个顺序。
也就是说：血条永远挡住所有元素；buff 图标盖在墙壁上、不会被墙挡住；方块贴图伸进墙壁的部分会被墙盖住，看起来像"被墙挡在场上"；火焰区等地面召唤物画在地面之上、方块之下。修改绘制逻辑时保持这个顺序，不要随意调整。

### 窗口结构约定

- 窗口被分成上下两部分：**上半 = 战斗场景**（宽 800、高 600，四周有黑墙，所有物理/碰撞/方块/火焰区只在这里发生），**下半 = 面板**（宽 = 战斗场景宽，高 = 战斗场景高 ÷ 2 = 300，暂时不放任何单位、只铺基地底色，颜色在 config.py 的 `PANEL_BG_COLOR` 里调）。三个尺寸在 main() 第二步里定义为 `battle_width` / `battle_height` / `panel_height`，窗口总大小 `window_size = (battle_width, battle_height + panel_height)`（**逻辑尺寸**）。
- **实际窗口自动适配屏幕**：所有逻辑（按钮矩形、绘制位置、判定）一律用逻辑尺寸 `window_size`（800 × 900）计算；但真正创建窗口前先用 `pygame.display.Info()` 读屏幕分辨率，屏幕放不下时按比例整体缩小（上下留 130 / 左右留 80 像素边距，保证标题栏和任务栏不遮挡），算出的实际窗口尺寸是 `窗口尺寸`。**用它的地方**：`pygame.display.set_mode(窗口尺寸, vsync=1)`、主循环最后 `pygame.transform.smoothscale(internal_screen, 窗口尺寸, screen)`、胜利文字居中 `(窗口尺寸[0]/2, 窗口尺寸[1]/2)`、以及直接画在窗口上的三处文字（胜利文字 / "正在连接"提示 / 红色警告）的坐标与字号（**字号必须乘 `window_text_scale = 窗口尺寸[0]/window_size[0]`**，否则小屏上会显得特别大）。**鼠标坐标必须换算**：实际窗口像素 → 逻辑坐标（乘 `鼠标比例x` / `鼠标比例y`，在 main() 第二步里随窗口尺寸一起算好）；事件循环入口把 MOUSEMOTION / MOUSEBUTTONDOWN / MOUSEBUTTONUP 的 `event.pos` 统一乘回逻辑坐标，其余读取鼠标位置的地方一律调用自定义函数 `逻辑鼠标位置()`（**禁止**直接使用 `pygame.mouse.get_pos()`，否则窗口缩小后点按钮/方块会点偏）。
- **缩小显示必须整数倍，否则文字发虚**：窗口缩放比 < 1 时，超采样倍数改为动态小数 `superscale = 窗口缩放比 × ceil(config.SUPERSCALE / 窗口缩放比)`（画布 = 逻辑尺寸 × superscale，四舍五入成整数像素），保证"画布 → 窗口"的缩小倍数是**整数**（非整数倍缩小会把文字笔画插值糊掉）。绘制坐标/字号允许浮点（pygame 2 自动取整），但两处必须取整：`_safe_sysfont` 入口先 `size = int(round(size))`；`pygame.transform.scale / smoothscale` 的尺寸参数一律 `int(round(...))`（贴图缩放与图鉴格子贴图两处已如此处理，**新增贴图缩放时同样处理**）。
- 墙壁碰撞箱、活动范围、出生位置修正、撞墙反弹（下墙）全部只按"战斗场景"的高度（`battle_height`）算；面板没有墙，方块永远到不了面板。`开始游戏`文字居中在战斗场景内（算位置用 `battle_height`，不用 `window_size[1]`）。
- **战斗效果不越过下墙**：画画面时先用 `internal_screen.set_clip(Rect(0, 0, battle_width*superscale, battle_height*superscale))` 把"地面、火焰区、方块（含冰冻小数字、队伍边框）、墙壁"四层裁切在战斗场景内，画完墙壁立刻 `set_clip(None)`。
- **只有血条、buff栏、伤害/回血数字三样可以穿过下墙、显示到面板**（它们在裁切结束后画，不做裁切）。其他任何战斗效果（方块贴图、火焰区、墙壁）都不允许出现在面板。以后新增的"战斗效果"默认画在裁切区内；新增的信息层可像这三样一样画在裁切区外。
- **回血数字显示约定**：与"伤害数字"一套逻辑完全平行（`回血数字列表` + `生成回血数字(球, 回血值)` + `回血数字当前不透明度(d)`，数值全在 config.py 的"回血数字显示设置"里调，颜色默认绿色、文字带加号，如 "+20"）；在 step_physics 的"自动检测伤害"段里同步自动检测：方块生命增加 → 弹绿色回血数字（所以烈焰升级加生命、烧伤回血等任何回血来源都自动显示，不用逐处写调用）。生成回血数字时做防重叠偏移，判定"还有没有显眼的数字"时**同时看伤害数字列表和回血数字列表**（避免红绿数字叠一起）；画画面时与伤害数字用同一套"变老、淡出、向上飘、删除"流程，暂停/结局时同样冻结。
- **面板信息控件约定**：面板里目前放了四样控件——**左上角 = 暂停/继续按钮**（战斗中点击 = 整局冻结：物理、计时器、结局倒计时、伤害/回血数字全部停止，再点恢复；未开局/已打完时按钮置灰不可点，置灰由"已开始 and victory_text_image is None"统一判断）、**右上角 = 比赛计时器**（点"开始游戏"时从 00:00.00 开始累计、暂停时停住、战斗结束停在最终值，格式 分:秒，秒精确到 0.01 秒显示两位小数）、**右下角 = 重置按钮**（**任何时候都能点**：没开局 / 战斗中 / 暂停中 / 已经打完都可以——点一下调 `reset_game()` 把整局回到"刚打开游戏"的状态且窗口不关闭：按参战名单重建全部方块（初始位置、队伍/状态/烈焰升级全作废）、地面火焰区/伤害/回血数字/碰撞状态/wall_touch_state/物理攒时全部清空、`paused=False`、`battle_timer=0.0`、victory_side/victory_countdown/game_ended/victory_text_image 全部复位、退出编辑器并结束一切拖动）、**左下角 = "创建方块"按钮**（还没开始时可用 = 进入图鉴编辑器，见下节"图鉴编辑器（面板"创建图层"界面）约定"）。相关状态在 main() 里：`paused`（布尔）、`battle_timer`（秒，只在`已开始 and not paused and 胜利文字未出现`时 +frame_dt）、`pause_button_rect`、`reset_button_rect`（窗口显示坐标的矩形，鼠标点按判定与绘制同一矩形；编辑器模式不显示、点击不生效）。大小/颜色/文字全在 config.py 的"面板：比赛计时器设置"、"面板：暂停按钮设置"、"面板：重置按钮设置"和"面板：创建方块按钮（图鉴编辑器）设置"四节里调。新增面板信息控件时照这个位置/判定/构建模式写。

### 图鉴编辑器（面板"创建方块"界面）约定

- 编辑器 = 面板里"创建方块"按钮点出来的**阵容编辑工具**，只在还没点"开始游戏"时可用（开局后按钮灰色不可点，编辑器里也不显示按钮）；开局那一刻由 `start_battle()` 自动关闭编辑器。
- 状态全在 main() 里：`editor_mode`（布尔，True = 编辑器界面）、`palette_tiles`（图鉴格子列表）、`drag_template`（正在拖的图鉴格子字典）、`create_button_rect`（"创建方块"按钮矩形）、`back_button_rect`（"返回"按钮矩形，左上角、位置同暂停按钮）。
- 进入编辑器：点"创建方块"按钮 → `editor_mode = True`、`palette_tiles[:] = build_palette_tiles()`（把 config.py `小球图鉴` 里的每种方块自动排成格子：子路径在 config 的 EDITOR_GRID_LEFT_MARGIN 等里调，从"返回"按钮下方一行开始，从左到右、从上到下，格间空隙 `EDITOR_TILE_GAP`，大格子边长封顶 `EDITOR_TILE_MAX_SIZE`）。**格子大小会按面板高度自动缩小**：先按 `EDITOR_TILE_MAX_SIZE` 排，放不下就每次减 2 像素（最小 40），直到所有图鉴方块都完整落在面板里——这样图鉴加到十几个也不会排到窗口外面、拖不出来（检查报告 M14）。编辑器里暂停/计时器/创建按钮隐藏，换上"返回"按钮 + 图鉴格子 + 底部提示文字。
- **图鉴格子 = 纯展示贴图**：`build_palette_tiles` 返回的 dict 含 `id` / `数据`（图鉴原属性） / `texture`（缩放到格子大小的贴图）/ `tile_px` / `rect`（窗口坐标矩形，点按判定用）；格子**不是真方块**——没有碰撞箱、不碰撞、不掉血、不触发技能。
- **拖图鉴格子 → 战场**：按住格子（`drag_template = 格子`，`find_palette_tile(pos)` 判定）、拖动时贴图跟鼠标（半透明预览，见绘制 3.8 段）；松手由 `handle_drag_release(鼠标位置)` 统一处理——松手在战场里（y < battle_height）→ `spawn_from_template(格子, x, y)` 在鼠标落点（中心对齐、自动夹回墙内）生成同 id 同属性的全新方块；松手还在面板里 → 不生成。生成统一走 `创建球("显示名字", 坐标x, 坐标y, "球id")`（编辑器生成的新方块直接用图鉴 id 当显示名字）。
- **拖战场方块回面板**：按住战场方块（`被拖动的球`）+ 编辑器模式 → 拖动用 `拖动小球(球, dt, 自由模式=True)`——**自由模式 = 长按选中时碰撞箱临时失效**（不受墙/方块阻挡），方便直接拖进面板；松手在面板（y ≥ battle_height）→ `retire_ball(方块)` 从战场回收（从 `小球列表`、`碰撞状态`、`wall_touch_state`、伤害/回血数字列表全部移除，`显示坐标的球` 同步清空）；松手还在战场 → 停在落点（重新摆放）。
- 松开鼠标统一处理：MOUSEBUTTONUP 事件调 `handle_drag_release(event.pos)`（**用事件自带的松开坐标**，不读全局鼠标位置）；"保险检查"（左键实际已松开但没收到松开事件）也调它（没事件可用才用 pygame.mouse.get_pos()）。
- 编辑器里点战场里的"开始游戏"判定区 = 正常开战（`start_battle()`，编辑器自动关闭、所有方块获得随机方向、比赛计时器开始走）。
- 点"返回"按钮 → `editor_mode = False`、`drag_template = None`、`palette_tiles[:] = []`，面板恢复普通界面。
- 数值（按钮大小/颜色、格子间隙、提示文字等）全在 config.py"面板：创建方块按钮（图鉴编辑器）设置"节里调，逐行中文注释。

### 绳子（Rope）机制约定

- 绳子 = 连接两个方块的联系，只影响这两个方块的位移。配置在 `config.py` 的"绳子（Rope）机制配置"一节（`ROPE_DEFS`、`ROPE_PULL_COEF`、`ROPE_DIRECTION_CHANGE_RATIO`、`ROPE_DIRECTION_CHANGE_INTERVAL`），主程序的绳子物理统一在 `apply_rope_physics(dt)` 里实现。
- 方块字典里用 `connection_distances`（沿所有绳子的连接距离）和 `wire_distances`（只沿导线的连接距离）保存"谁离我几根绳子"，两份地图统一由 `update_connection_distances()` 整体重算（详见上面"电荷 / 连接距离 / 电集团"一节）；`setup_initial_ropes_and_teams()` 在开局和重置时重建绳子和队伍。
- 创建/删除绳子统一走 `create_rope(rope_id, ball_a, ball_b)` / `remove_rope(rope)`，删除一个方块时用 `remove_ropes_with_ball(ball)`。绳子创建界面在 main() 的 `rope_editor_active` / `rope_mode` 等状态里实现。
- **连接规则（阵营）**：两个方块都有阵营（A/B/C/D 或电极隐藏阵营）时，必须阵营相同才能连绳子；**只要有一方没有阵营（`球["team"]` 为 None，例如靶子 bazi）就能和任何方块连接**——判定统一走主程序模块内的 `rope_teams_compatible(ball_a, ball_b)`，不要在别处再写一遍 `team == team`。初始阵容 `rope_setup` 不走这个判定（直接连）。连接失败的红字提示画在"刚点的那个方块"上方，方块又大又靠边（如 250 像素的靶子贴上墙）时这个位置会跑到窗口外看不见，所以画之前先用 `ptext.layout` 量出文字真实大小（参数必须与 `ptext.draw` 完全一致），再把绘制中心夹回窗口内：上边最多顶到 `config.ROPE_WARNING_TOP_Y`（不盖住上方那行"请点击第 x 个方块"的提示），四边至少留 `config.ROPE_WARNING_EDGE_MARGIN` 像素。
- **导线阵营同步（两条新特性，只认导线）**：只有 `ROPE_DEFS` 里 id = `"wire"` 的导线参与阵营同步，普通绳子（默认绳子0/1）只管拉拽位移、不参与，"间接连接"也必须是"一路都是导线"才算同一条链。
  - **特性①（写在 `create_rope` 末尾、`update_connection_distances()` 之后）**：新建导线时，若 `ball_a`（先点的那个）有阵营、`ball_b`（后点的那个）没有阵营（`球["team"]` 为 None），就调一次 `sync_team_along_wires(ball_a)`，把后点的方块拉进先点方块的阵营；**反过来（先点无阵营、后点有阵营）不做任何事**——方向是刻意写死的（用户明确要求），不要"顺手"改成对称。两边都有阵营时不用管（连接规则已要求阵营相同）。
  - **特性②（写在 `set_ball_team` 末尾）**：任何一次阵营变化（按 A/B/C/D 编队、按 Q 离队、特性①拉进阵营）都要调 `sync_team_along_wires(源方块)`，把源方块当前的阵营同步给**整条导线链**。链上每个方块都是被直接设值，不存在 A 同步给 B、B 又同步回 A 的死循环。
  - **三个函数分工固定**：`apply_team_value(球, 阵营值)` = 只改这一个方块（含队伍边框，正常队伍画边框、隐藏电极阵营和 None 都不画）；`wire_connected_group(球)` = 沿导线做 BFS 找出整条链（直接 + 间接，含它自己）；`sync_team_along_wires(球)` = 把整条链统一成该方块的阵营。**方块阵营只能通过 `set_ball_team` 改**，不要在其他地方直接写 `球["team"] = ...`（`创建球` 里给电极正/负极初始化隐藏阵营那两处是唯一例外，那时还没有绳子）。
  - **胜利文字兜底**：`faction_display_name` 在"场上已经没有带着该隐藏阵营的方块"时，会从阵营 id 还原可读名字（去掉 `#` 唯一编号、再去掉 `config.ELECTRODE_FACTION_SUFFIX` 后缀，例如 `电极A电极阵营#12345` → `电极A`）——因为被导线同步进隐藏阵营的可能是普通方块（它没有 `electrode_parent_name`），万一它活到最后，胜利文字不能显示带 `#` 的内部编号。
- **电极方块自动接线**：`auto_connect_electrode_wires()`（数值见 config 的"电极方块自动接线设置" `ELECTRODE_AUTO_WIRE_RANGE`，默认 200 像素）——同阵营的电极方块（`block_positive` / `block_negative`）之间，两个方块**中心的距离**小于触发距离时，再交给 `can_auto_connect_poles(a, b)` 判断"按连接距离/电荷/电集团那套规则能不能连"，能连才 `create_rope("wire", a, b)`。两个都"没阵营"的方块各自算一个势力、不算同阵营，所以不连。调用点在 `step_physics` 里、`update_charge_system(dt)` **之前**（这一小步刚连上的导线同一步就能被充能机制用上），因此**只在开打之后生效**，开局前摆放方块时不会偷偷连线。**具体规则见上面"电荷 / 连接距离 / 电集团"一节**，不要在这里再写一遍。
- **创建时两个方块就隔得比"最大长度"还远**：`create_rope` 会按当时的实际中心距离把这条绳子的 `default_length` / `max_length` 一起放大，让它一出生就是"刚好拉直、不施加拉力"的状态。**不要**让它按原最大长度硬拽（那会在下一个物理步把方块瞬移一大段、`will_break=1` 的绳子还会刚连上就断，见检查报告 M13）。\n- **僵持判定阈值**（`ROPE_STUCK_SPIN_TAN_SPEED` / `ROPE_STUCK_SPIN_CM_SPEED` / `ROPE_STUCK_STOP_CM_SPEED` / `ROPE_STUCK_STOP_AVG_SPEED`）在 config.py 的"绳子（Rope）机制配置"一节，**不要**再在 `apply_rope_physics` 里写死数字（检查报告 L26）。\n- **方向自动变化（重要，但尽量少干预）**：当绳子被拉长且两个方块正在朝相反方向把绳子拉长、或绕着绳子转圈时，不能再只改位置不改速度，否则会原地不动/一直转圈；但也不能强制所有方块朝同一个方向走，否则每组方块全部同方向、太无聊。`apply_rope_physics` 每步只消掉"向外拉长"的速度，并用每条绳子的 `stuck_time` 记录僵持时间；**只有两个方块确实在“原地转圈”或“整体几乎没动”时**才累计僵持时间，超过 `config.ROPE_DIRECTION_CHANGE_INTERVAL` 后，在各自原有方向附近做小角度偏转（按 `ROPE_DIRECTION_CHANGE_RATIO` 控制最大偏转角度），而不是强制同方向。两个方块整体正在匀速移动时不能触发方向变化。修改绳子物理时务必保留这个"少干预、只破僵局、不打断匀速运动"的方向。

### 碰撞系统约定

- 碰撞箱类型（`hitbox_type`）只有两种：`"square"`（正方形，size = 边长）和 `"circle"`（圆形，size = 半径）。
- 碰撞箱外接正方形：square = size，circle = size × 2；贴图大小、撞墙判定、出生修正都用它。
- 四周墙壁 = 平台黑色边框（厚度 16），每条边各是一个矩形碰撞箱（墙壁碰撞箱列表）。
- 方块撞墙：完全反弹，速度方向反一下、速度大小不变（墙视为无限大质量，不损失移速）；方块碰撞：两两判定，按图鉴 `mass` 质量做完全弹性碰撞（动量守恒），质量大的方块更难被撞开。**碰撞造成的速度变化是"临时的"**：碰撞结束后每个方块的速度大小会在几物理步内快速回归自己的"巡航速度"（图鉴 `speed`，方向不变）——回归快慢由 `config.SPEED_RETURN_RATE` 控制（回归实现在 step_physics 的"速度回归"段，只在 `已开始` 后生效，带 `ice_slow`/`frozen` 状态的方块跳过不回归）。因此方块连续碰撞不会越撞越快（临时提速被快速拉回），也不会慢慢停下（速度永远朝各自 `speed` 收敛，不为 0）。
  - 双方碰撞箱都是正方形：用"方块对方块"判定，看两块正方形在 x、y 方向各重叠多少，沿叠得浅的方向把两个方块各推开一半，并用该方向（x 或 y）的一维完全弹性碰撞公式重新结算速度 `v' = ((ma-mb)·va + 2·mb·vb) ÷ (ma+mb)`（斜碰也一碰到就弹开，画面不重叠）；只要碰撞箱有圆形（方形×圆、圆×圆）就退化为圆判定（圆心 = 外接正方形中心，半径 = 外接边长一半），沿两方块中心连线方向用同一质量公式，垂直方向速度不变。
- 出生位置修正：方块出生时若压在墙壁厚度内，自动挪到贴墙的位置。
- **背面撞击减伤**：每个方块有一个"朝向" = 它当前速度的主轴方向（上/下/左/右，看 |vx| 与 |vy| 哪个大；速度接近 0 时无朝向、不减伤）。碰撞结算时，如果"被打方块"在"打方块"朝向的**同一侧**（撞在它正面，方向一致），则打人方块这次打出的基础碰撞伤害 **不** 减半；如果"被打方块"在打方块朝向的**相反**一侧（撞在它背面），则伤害 × `config.BACK_HIT_DAMAGE_FACTOR`（默认 0.5 = 减半）。每侧分别判定（b 打 a 时按 b 的碰撞前速度 `b_vx0/b_vy0` 判断 b 的朝向，反之亦然），所以一次碰撞可能只有一方减半。实现为主程序 `collide_damage(ball, hit_ball, vx0, vy0)`；只影响基础碰撞伤害（`effective_attack` 那条扣血），**不**影响冰冻额外伤害、烧伤等。注意：必须在弹性碰撞改速度前记录方向（扣血在改完速度之后，直接读 `球["vx"]` 会失真）——主程序已用碰撞前保存的 `a_vx0/a_vy0/b_vx0/b_vy0` 传给 collide_damage。
- 战斗场景摩擦阻力 = 0：方块只要不撞墙、不撞方块，速度就永远保持，不会自己衰减停下（已无速度衰减规则）。
- 碰撞箱相关代码变量一律用英文（`hitbox_type`、`hitbox_size`、`hitbox_width`、`hitbox_height` 等）。

### 贴图系统约定

- 贴图必须是 PNG 格式，建议正方形；加载时必须用 `pygame.transform.scale` 拉伸到碰撞箱外接正方形大小，不能按原尺寸绘制（否则方块视觉与碰撞箱不一致，出现"没碰到墙就反弹"的问题）。

### 运行日志约定

项目里有**两套日志**，都放在游戏文件夹的 `logs`（`config.LOG_DIR_NAME` / `AI_LOG_DIR_NAME`，默认同名），**文件名 = 本次启动的精准时间**（精确到毫秒，例 `2026-10-16_23-17-59_691.ailog`；冒号在 Windows 文件名里非法，所以时分秒用连字符），按文件名排序即按启动时间排序。每写一行立刻存盘，程序崩溃/被强杀也不丢内容。

- **人类可读日志（`logs\*.log`）：当前已禁用、代码完整保留、将来另有用途。** 总开关 `config.LOG_ENABLED = False`，`start_run_log()` 一看没开就直接返回，程序里所有 `log(...)` 调用自动变成空动作。想复活只把开关改回 `True`，**不要删代码**；它会写中文句子、方块用中文名。
- **AI 日志（`logs\*.ailog`）：当前生效、记录动作走 `ai_log(标签, 字段…)`。** 内容只写给"查看项目的 AI"看：一行 = `标签|启动后秒数|字段…`，方块用日志编号 `i`（方块字典的 `log_id`，创建时由 `ai_log_new_id()` 发放）代替中文名，队伍压成 `A`~`D`/`E1`…，没有中文说明句。**标签与字段的完整约定写在 `日志规范.md`**：改格式必须先改那份文档，读法变了就把 `H` 行的格式版本号 +1。
- **两套日志共用主程序开头的"日志公共设施"段**：`_make_log_file_name`（按启动时间起名，带扩展名参数）、`_clean_old_logs`（按扩展名只数/只删自己那种，超上限删最旧）、`_write_log_line`（写一行 + 立刻 flush + 失败静默）、`log_snapshot_balls`（快照：方块、血、状态、尺寸、队伍）。新写日志功能一律复用这四个零件，不要再实现一份。
- **战斗事件（掉血/回血/状态/尺寸/队伍/被消灭）不散写在各扣血处**：**每个物理步**拍一份快照（`need_log_snapshot` 判断：两套日志谁开着就拍；快照放在 `while accum_time >= fixed_dt` 循环里面，一步一张，不能按帧拍——一帧跑两步会把两步的变化合并、掉血+回血还会互相抵消成 0、整条 `D` 行消失，见检查报告 M11），走完这一小步物理后分别交给 `log_ball_changes`（人类可读）/ `ai_log_ball_changes`（AI）对比输出；快照里必须留着方块对象本身，防止 `id()` 被新方块顶替。以后新增任何扣血/回血/上状态机制都不用再改日志代码。战死只认 `生命 ≤ 0`（`K` 行），被回收走 `R` 行、整局重置走 `E RESET` 行。
- **清理互不干扰**：每次启动各数各的扩展名，超过 `LOG_MAX_FILES` / `AI_LOG_MAX_FILES`（默认各 10 个）就从最旧的开始删（排序 = 修改时间 + 文件名）；本次正在写的文件永不删除，别的扩展名一律不动，删不掉的文件跳过不报错。**上限写 0（或负数）= 只留本次正在写的这一份**（旧的都会被删），这是 help.md 承诺的行为（2026-10-17 修，见检查报告 M8）。
- **报错有两个出口**：`main()` 的 `except`（两套日志各记一份）和模块级 `sys.excepthook`（`_ai_log_uncaught_exception` 先写 AI 日志、再交给 `_log_uncaught_exception`，最后仍调用 `sys.__excepthook__`，用户看到的行为不变）。正常结束走 `finish_run_log(原因)` / `finish_ai_log(原因)` 写最后一行并关闭文件。
- **血量/伤害允许一位小数**：冰-减速会让攻击力打折（10×0.8=8.0）、充能加成是 +2.0，所以 `球["hp"]` 本来就是小数。`B`/`D` 行的血量用 `ai_log_number` / `ai_log_signed_number` 写（整数不带小数点、有小数保留一位），**不要再用 `{:.0f}` 强行取整**（否则"变化量"和"当前血量"各自取整、加不起来，见检查报告 M12；用户已确认血量保持小数）。\n- **`T` 行只在一个地方写**：`apply_team_value`（真正改阵营的那一处）。编队/离队/导线同步/重置重建/隐藏电极阵营都会自动记上；B 行是"刚创建"那一刻写的，所以队伍列多半是 `-`，真正的队伍看紧跟着的 `T` 行。**不要**再在别处各个操作里手写 `ai_log("T", ...)`（2026-10-17 修，见检查报告 H2）。\n- **`Q` 行的退出原因**用 `set_ai_log_quit_reason` 在事件处理时记下来（点叉号 = `quit`、按 ESC = `esc`、自测 = `test`、出错 = `error`），不要在结尾硬写 `quit`（见检查报告 M9）。\n- 设置项：人类可读日志在 config.py 的"运行日志设置"（`LOG_ENABLED` / `LOG_DIR_NAME` / `LOG_MAX_FILES` / `LOG_HEARTBEAT_SECONDS` / `LOG_BATTLE_EVENTS`），AI 日志在"AI 运行日志设置"（`AI_LOG_ENABLED` / `AI_LOG_DIR_NAME` / `AI_LOG_MAX_FILES` / `AI_LOG_HEARTBEAT_SECONDS`）。`logs/` 已加入 `.gitignore`：属于运行记录，不参与版本备份和打包（打包后的新文件夹首次启动会自动重建）。
- 本轮"禁用 / 转移 / 删除 / 新增"的完整清单（含哪些函数从旧日志段搬到了公共设施段）记在 `日志规范.md` 的第三节，动手改日志前先看那一节。

### 作战记录约定

- **按钮**：战斗开始后（`start_battle()` 末尾调 `battle_record_begin(小球列表)`）面板正中间出现"记录本次作战"（`config.BATTLE_RECORD_BUTTON_TEXT`），没开局 / 编辑器里都不显示。按一下 → 建一份 .md、把"比赛开始以来"攒下的事件**补写**进去（= 还原按下之前的战斗），然后转入**实时追加**；按钮同时变成"标记当前时刻"，每按一次在当时位置插一条"第 x 次标记"，旁边弹几秒"已经完成标记"（`BATTLE_RECORD_HINT_SECONDS`），**按钮不消失**。
- **文件**：`config.BATTLE_RECORD_DIR_NAME`（默认 `作战记录`）文件夹里的 `<按下时间 精确到分钟>.md`（`_make_log_file_name(..., "%Y-%m-%d_%H-%M")`）；同一分钟第二份自动加 `_2`，绝不覆盖。它**不参与** `logs` 的"最多 10 个"清理（每个都是玩家主动要的），也不进 git 备份（`.gitignore` 已加 `作战记录/`）。
- **内容与结构**（改结构要同步 `help.md` 第六节和 `日志规范.md` 第六节）：开头是"参战方块与初始属性"（每个方块一段：图鉴、队伍、初始生命、攻击力、速度、质量、碰撞箱、初始位置、技能），然后"作战过程"按时间顺序一行为一件事（碰撞、生命变化+原因、技能触发、方块死亡/生成、火焰区/充能球/电球的生成与消失、绳子连接/断开、标记、结局），最后一行"（作战记录到此结束：原因）"。每行开头是比赛计时（分:秒.百分秒）。
- **实现方式**：比赛开始后事件一直攒在内存（`_BR_LINES`，没按按钮也不丢）；按按钮才建文件（先写头部 + 参战方块 + 补写攒下的事件），之后每件事立刻 `flush`；`battle_record_tick(frame_dt)` 由主循环推进比赛计时（暂停时不走）。
- **新机制要接的两个口子**：在事件真正发生的地方加 `battle_record_event("中文句子")`；生命变化一律用 `battle_record_hp(方块, 变化前的生命, "原因")`（它自己算差值、没变化就不记）。**不要绕开这两个口子自己写文件**，也不要在记录里写内部变量名/id（要写中文名）。
- **收尾**：`reset_game()` 开头 / 程序正常退出 / 运行出错 都调 `battle_record_end(原因)`，写一行"（作战记录到此结束：原因）"并关闭文件；`battle_record_begin` 发现上一场还开着也会先收尾（原因 = "新的一场比赛开始了"），避免文件一直不关。**所以收尾原因一共四种**：整局重置 / 程序退出 / 运行出错退出 / 新的一场比赛开始了。\n- **写文件失败要算失败**：`battle_record_start()` 头部或补写写失败时返回 `False`、不切"标记当前时刻"、也不清空内存里攒的事件（以前会"假装成功"并把事件丢掉，见检查报告 L20）。
- 按钮的设置项全在 config.py 的"面板：作战记录按钮设置"（两种状态的文字、提示文字与秒数、尺寸、位置、颜色、文件夹名）。

### 嵌入式 Python 坑

- 由于存在 `runtime\python311._pth`，脚本所在目录不会自动加入搜索路径；`import` 同目录模块（如 `config`）之前必须先执行：
  `sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))`

### 验证约定

- 每次改完代码必须运行 `runtime\python.exe 主程序.py --selftest`，确认打印 `SELFTEST OK` 才算完成。

### 打包发布规则

- 当收到“打包 x.x.x 版本”的命令时（例如“打包 1.2.2 版本”），按下面流程操作：
  1. 复制所有影响游戏运行的文件（`主程序.py`、`config.py`、`ptext.py`、`icon.jpg`、`启动游戏.bat`、`textures\`、`runtime\`）以及 `help.md`，放入 `小球碰撞游戏Did\vX.X.X` 文件夹（版本号前加 `v`，例如 `v1.2.2`）。
  2. 打包文件夹内不要放多余文件：不复制 `.git`、`__pycache__`、开发文档、临时对比文件夹、无关视频/压缩包等；`runtime\` 只保留运行游戏所需环境即可。
  3. 如果命令是“打包 x.x.0 版本”（即版本号最后一位 `y` 为 `0`，例如 `v1.3.0`），**必须**使用 ASK 工具询问用户是否需要总结本次版本的更新日志。
  4. 如果用户回答“是”：
     - 对比 `往期更新日志\` 中已有的更新日志与本版本实际改动，总结出本次版本的更新日志。
     - 将更新日志文件写入本体项目根目录的 `往期更新日志\` 文件夹（命名沿用现有习惯，如 `vX.Y.Z更新日志.txt`）。
     - 同时把这个更新日志文件也复制到打包出来的版本文件夹内。
  5. 打包完成后运行 `runtime\python.exe 主程序.py --selftest`，确认打印 `SELFTEST OK` 才算完成。



## 开发原则

- 进行测试后，删除测试代码，恢复测试前的状态。
- 每次更改、添加、删除内容时，检查`help.md`是否同步，并询问是否将更改内容加入`AGENTS.md`。
- 更改`AGENTS.md`前需向用户申明改动内容(使用ASK工具)。
- 新增变量的变量名避免使用中文（现有代码里的中文变量名保留不动，以后新写的变量一律用英文）。
- 用最简单直接的方式实现，不做过度设计。
- 代码必须添加详细的中文注释。所有非必要放在代码中的注释，放置在`help.md`文件中。
- 每一步操作都给出详细说明，不跳过任何步骤。
- 配置文件中的中文注释要解释清楚每个数值的作用和修改建议。
- 优先保证双击启动即可玩，运行出错时报错信息必须是清晰的中文提示。
- 代码结构清晰，方便用户日后自己修改配置和添加新方块。
- 测试新机制（新技能、新状态等）时，必须在主程序中通过代码直接实现该机制，并将其临时挂载到对应的方块上进行实际运行验证；禁止只通过修改配置文件或文字描述代替实测。

## 运行环境（已打包，勿改动）

- 运行环境已完整打包在游戏文件夹内的 `runtime\` 子目录中，整个文件夹拷贝到任何 64 位 Windows 电脑即可运行，目标电脑无需安装 Python。
- 版本：Python 3.11.9 嵌入版（amd64）+ pygame 2.6.1（含 SDL 2.28.4 依赖 DLL）。
  - 说明：3.11.9 是 3.11 系列最后一个提供 Windows 安装包的版本（3.11.10 起只发源码），它是功能完整、兼容性最好的稳定版。
- 启动方式：双击 `启动游戏.bat`（用 `runtime\python.exe` 运行 `主程序.py`）。
- 启动后黑色控制台窗口会自动隐藏：bat 用 `start` 立即退出，并传 `--hide-console` 参数；主程序在游戏窗口创建成功后用 ctypes（GetConsoleWindow/ShowWindow）隐藏控制台；游戏出错时会把控制台重新显示出来给用户看报错。`--selftest` 模式不隐藏。
- 开发/调试一律使用 `runtime\python.exe`，不要使用系统安装的其他 Python。
- `runtime\python311._pth` 中已启用 `import site`，pip 与 pygame 安装在 `runtime\Lib\site-packages`。
- 需要装新库时用：`runtime\python.exe -m pip install 库名`。
- 快速验证环境：`runtime\python.exe 主程序.py --selftest`（1 秒自动关闭窗口，打印 SELFTEST OK）。
- 编码约定：.py 源码用 UTF-8；.bat 文件必须用 GBK 编码 + CRLF 换行保存（否则 cmd 中文会乱码、命令会被解析错误），不要用 chcp 65001。

## 2026-10-17 例行检查与修复清单

> 这一轮按 检查报告_2026-10-17.md 把"检查出来的问题"全部修完。以后改相关代码前先看这一节，
> 避免又把已经修好的坑写回去。报告里的编号（H1/M2/L16…）仍可用于对照。

### 已修复的代码问题

- **H1 撞墙防卡死偏转**：step_physics 里先把 was_touching 读出来、再判断、**最后**才写 wall_touch_state。
- **H2 AI 日志 T 行**：pply_team_value 里统一写 T（编队/离队/导线同步/重置/隐藏阵营全覆盖），
  电极对创建时也补两条 T；start_battle 里原来那段"开局补记"已删掉（会重复）。
- **H3 电球打自己**：电球字典新增 shooter，命中循环里 if ball is eb.get("shooter"): continue。
- **M2 polarity 真开关**：见上面"冰冻时暂停"一节；新增 status_is_delayed / queue_pending_effect /
  pply_burn_tick / alidate_polarity_settings，启动时全量校验。
- **M3 烧伤回血封顶**：pply_burn_tick 里 min(max_hp, …)。
- **M4 火焰方块首层烧伤**：apply_burn 按方块是否拥有特殊效果 immune_burn，用 tick_interval + burn_tick_extra 初始化。
- **M5 冻住的方块不被绳子拖**：pply_rope_physics 里冻住的一方位移权重清零、速度段整段跳过。
- **M6 性能**：update_pole_milestones 只在"这一步真有方块死掉"时调；charge_has_any_target 改用
  wire_distances 查表，不再每步建邻接表跑 BFS。
- **M7 文字缩放**：胜利文字 / 连接提示 / 红色警告的字号都乘 window_text_scale（含 layout 测量）。
- **M8 AI_LOG_MAX_FILES = 0**：只留本次正在写的这一份。
- **M9 Q 行退出原因**：set_ai_log_quit_reason 记 quit/esc，结尾读它。
- **M10 作战记录**：烈焰升级第 2 次的回血补上 attle_record_hp。
- **M11 D 行按物理步**：快照挪进 while accum_time >= fixed_dt 里，一步一张。
- **M12 血量小数**：B/D 行改用 i_log_number / i_log_signed_number；文档改成"允许一位小数"。
- **M13 绳子创建长度**：超长创建时按实际距离放大 default_length / max_length。
- **M14 图鉴格子容量**：uild_palette_tiles 按面板高度自动缩小槽位（最小 40 像素）。
- **L16** ROPE_EDITOR_HINT_TEXT 真正用上了（绳子选择界面顶部一行 + 底部一行）。
- **L19/L20/L21** 作战记录：收尾原因补第 4 种；写失败不再"假装成功"；重置清提示文字。
- **L23/L24** 火焰：火焰方块被自己种的火罩住、同点同队合并，文档已写明。
- **L25** 已被打到 0 血的方块不再参与同一步后续碰撞。
- **L26** 绳子僵持阈值进 config（ROPE_STUCK_*）。
- **L27** start_battle 清 drag_template / 被拖动的球。
- **L28/L29** config 与主程序的过期注释、数值说明全部同步。

### 这一轮新增/改名的可用零件（以后直接用，别重写）

| 名字 | 作用 |
| --- | --- |
| alidate_polarity_settings() | 启动时校验所有状态/技能的 polarity，写漏/拼错直接中文报错 |
| status_is_delayed(球, 状态id) | 这个效果是不是"冻住先不做、解冻补做一次"（polarity = delay） |
| queue_pending_effect(球, 效果名) | 记一笔延迟补做的账（同一种只记一笔） |
| pply_burn_tick(球) | 烧伤"烧一次"的唯一实现（周期结算 + 解冻补做都走它） |
| i_log_number(v) / i_log_signed_number(v) | AI 日志里血量/伤害的写法（整数不带小数点、小数保留一位） |
| set_ai_log_quit_reason(r) / get_ai_log_quit_reason() | 记/取 Q 行的退出原因 |

### 这一轮的验证方式

- untime\python.exe 主程序.py --selftest → SELFTEST OK。
- 无头（SDL_VIDEODRIVER=dummy + 假时钟）在 %TEMP% 的**游戏副本**里跑了 4 个场景：
  96 秒多机制混战（含记录/标记/暂停）、图鉴编辑器、绳子编辑器、胜负 + ESC。
  结果：无崩溃、无 ! 行；T 行 21 条（含 E1/E2 隐藏阵营）、D 行出现 -2.5 这种小数、
  ESC 退出时 Q|…|esc|…、作战记录里能看到"烈焰升级第 2 次的奖励"。
  测试副本和脚本已删除，项目文件不受影响。
