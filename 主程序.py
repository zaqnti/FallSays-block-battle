# -*- coding: utf-8 -*-
"""
方块战斗 —— 主程序（场景一：开始界面 + 初始方块运动）

场景内容：
    1. 一个白色的战斗矩形平台（窗口左上部分就是平台），像素卡通风格。
       窗口左下部分是"面板"（宽 = 战斗场景宽，高 = 战斗场景高 ÷ 2），
       只铺淡灰色基地（颜色在 config.py 的 PANEL_BG_COLOR 里调）；战斗效果（方块、火焰区、墙壁）
       不会越过下墙进入面板，只有血条、buff栏、伤害/回血数字可以穿过下墙
       显示在面板里。面板一共放了六样操作/信息控件：
       左上角 = "暂停/继续"按钮（点一下整场比赛冻结，再点一下恢复，
       开局前和打完后的按钮是灰色不可点的），
       右上角 = 比赛计时器（点"开始游戏"时从 00:00.00 开始走，
       暂停时停住，战斗结束停在最终数值，格式 分:秒，秒精确到 0.01 秒），
       右下角 = "重置"按钮，面板正中间 = "记录本次作战"按钮，
       左下角 = "创建方块"按钮（图鉴编辑器），它上方 = "创建绳子"按钮。
       它们的大小、颜色、文字全在 config.py 的
       "面板：比赛计时器设置"、"面板：暂停按钮设置"、"面板：重置按钮设置"、
       "面板：创建方块按钮（图鉴编辑器）设置"、"面板：作战记录按钮设置"
       和"面板：创建绳子按钮（绳子连接编辑器）设置"里调。
       窗口最右边还有一整列"侧边栏"（参战名单栏，宽在 config.SIDEBAR_WIDTH 里调）：
       最上面一栏固定显示"面板"两个字（留给以后扩展），下面按阵营分组列出参战方块；
       名单上方有"方块属性：▼"和"存活方块：▼"两条折叠标题行：
       战斗开始后点战场里的方块，方块属性卡显示它的生命、攻击、移速、技能、buff、标签等状态；
       点技能名、特殊效果名或 buff 名还会展开中文说明（内容在 技能说明配置.txt），
       两条标题行可以各自收起/展开。
       可以用鼠标滚轮或按住拖动上下滚动（细则见 机制约定/界面与显示.md）。
    2. 平台上有参战名单里的若干个初始方块（名单在 main() 里，格式见 help.md）。
    3. 平台正中间显示"开始游戏"四个字，文字周围有一个看不见的"判定区"。
    4. 鼠标移到判定区里，文字变暗；鼠标在判定区里左键点击，文字消失。
    5. 点击后初始方块朝随机方向获得一个较慢的初速度，开始运动。
6. 战斗场景摩擦阻力 = 0：方块获得初速度后，只要不撞墙、不撞别的方块，
       速度就永远保持，不会自动慢慢减速、也不会自己停下。
    7. 每个方块都有"碰撞箱"（正方形或圆形，图鉴里指定），四周墙壁也有碰撞箱。
       方块撞到墙壁是"完全反弹"：速度方向反一下、速度大小完全不变（不损失移速）；
       方块之间互相碰撞符合"现实的质量逻辑"：每个方块有自己的质量
       （图鉴里的 mass，数字越大越重），碰撞时按"动量守恒"的完全弹性公式
       临时交换速度——撞击那一刻，被撞的方块获得移速、撞人的方块失去移速，
       按质量比例分配（重的方块变化小、轻的方块被弹得更远）。
        这个速度变化是"临时的"：碰撞结束后每个方块的速度大小会快速回归
        回自己的"巡航速度"（图鉴里的 speed，也就是开局时给它的初速度），
        方向不变——所以方块不会越撞越快（临时提速很快被拉回），
        也不会慢慢停下（速度永远朝自己的 speed 收敛）。回归快慢在
        config.py 的 SPEED_RETURN_RATE 里调。
        碰撞伤害还有"背面撞击减伤"：每个方块有一个朝向（它当前速度的主轴方向，
        上/下/左/右），如果被撞时撞它的方块在它朝向的相反一侧（撞在"背面"），
        它这次打出的碰撞伤害减半（系数在 config.py 的 BACK_HIT_DAMAGE_FACTOR 里调）。
    8. 战斗场景摩擦阻力 = 0：方块只要不撞墙、不撞别的方块，速度就永远保持，
       不会自己慢下来（想恢复摩擦规则就改 config.py 的"摩擦（阻力）规则"段说明）。
    9. 方块身上盖着"贴图"文件夹里的贴图（PNG 格式），贴图正好罩住碰撞箱。
    10. 还没点"开始游戏"时，可以用鼠标按住方块拖动摆放位置：
        方块会朝鼠标方向缓缓移动，撞到墙壁或别的碰撞箱不会穿模，
        而是顶着对方的边缘朝侧边滑过去（拖动速度在 config.py 里调）。
        拖动时平台右上角会显示这个方块当前的坐标（拖动时实时更新，
        松开后坐标留在右上角，直到下次拖动或开始游戏才消失），
        方便把摆好的位置抄进 config.py 的参战名单里。
    11. 技能系统：每个方块的图鉴 "技能" 字段决定它拥有哪些技能。主程序里
        所有技能效果都先用 has_skill(球, 技能id) 判定，技能参数从
        config.SKILL_DEFS[技能id] 里按技能 id 读；不再按方块 id 写死。
        例如 apply_freeze / extend_freeze / apply_burn /
        plant_fire / flame_upgrade / produce_charge / ...。
        被动免疫类效果（immune_freeze / immune_burn）放在图鉴的 "特殊效果" 字段，
        由 has_effect(球, 效果id) 判定。
        “效果 / 技能 / 特殊效果 / 方块”用 tag（英文小写标记）；触发条件用 ttag。
        ttag 只进入技能汇总、不进入方块汇总，暂不参与战斗判断。技能自动汇总效果 tag
        和触发条件 ttag，方块自动汇总技能 tag 和特殊效果 tag；查询统一走
        has_tag() / find_balls_with_tag()，细则见 机制约定/tag与标签.md。
    12. 状态机制：特殊效果不再由"攻击者"直接提供，而是由"状态"提供。
        冰块（block_ice）撞到别的方块时只负责"给谁哪个状态、持续多久"，
        具体效果（减速多少、掉多少血）全写在 config.py 的 状态图鉴（STATUS_DEFS）里。
        每种状态用一个 id 存在方块字典的 "statuses" 里（has_status/get_status/
        set_status/remove_status 四个函数统一管理），限时状态的剩余秒数存在
        状态的 time_left 里，由施术者（冰块）把时长写进状态，状态本身没有固定时长。
        冰块撞到目标的逻辑：
        - 目标没有"冰-减速" → 施加 ice_slow_seconds 秒的"冰-减速"状态
          （效果：贴图变蓝一些、速度减 30%、攻击力下降 20%）；
        - 目标已经有"冰-减速" → 先删掉"冰-减速"，改而施加 freeze_seconds 秒的
          "冰冻"状态（效果：贴图冰蓝、攻击力变 0、不能动、被撞会较飞，
          冰冻结束掉"解冻伤害"）；
        - 目标已经有"冰冻" → 不再重复施加（冰块再撞它时冻住时间延长 freeze_extend 秒）；
        - 冰块自己免疫：拥有特殊效果 immune_freeze 的方块（当前是冰冻方块和火焰方块）
          不会吃到冰-减速/冰冻状态。
        冰冻方块撞到被冻住的方块的具体表现：
        - 被冻住的方块被别的方块撞到：额外掉 5 点生命，并朝被撞的方向
被撞飞（速度 = 撞它的方块的速度 × 0.6），撞飞的速度每半秒衰减 5，
          撞它的方块会反弹（方向反一下）但速度大小不变；
        - 冰块撞被冻住的方块时，冻住时间 +0.5 秒，并在"本次冻住期间
          被冰块撞到的次数"上 +1（方块右上角会显示这个次数；
          左上角会显示剩余冰冻时间，精确到 0.01 秒）；
        - 冻住时间结束：自动解除，撞飞的速度清零；解冻那一刻还在动的话，
          就按之前的运动方向恢复"被减速前"的速度，否则朝随机方向继续运动；
          解冻损失 = 20 + 0.8% 最大生命 + （每被冰块撞一次多损失 0.45%
          最大生命；叠到 20% 以前按全额，超过 20% 后每次只按 0.5 倍
          继续叠，正常最多只到 20%）。
        - 超长冰冻（碎冰）：本次冻住超过 90 秒后，上面那个"最多 20%"
          的上限取消，按被撞次数继续叠（超过 20% 的部分按 0.5 倍）；
          当"按被撞次数叠出来的部分"达到 100% 最大生命时（默认第 400 次
          被冰块撞到；不含解冻的基础伤害），立刻解除冰冻并结算碎冰伤害。
          实际扣多少以后还会再受"减伤"影响。90 秒、20%、0.5 倍、100%
          都在 config.STATUS_DEFS["frozen"] 里调。

    12. 结局：场上只剩 1 个方块时，自动进入"结局倒计时"（默认 3 秒，
        在 config.py 的 VICTORY_DELAY 里调），倒计时结束就在窗口正中间
        显示"xx胜利了！"（xx = 这个方块在参战名单里写的显示名字）；
        如果倒计时结束时一个方块都不剩（同归于尽，或唯一幸存者也在
        倒计时里死了），就显示"平局"。无论哪种结局，显示后整个
        程序停止运行（方块不动、不扣血），但窗口保持打开，
        用户仍可点叉号或按 ESC 关闭窗口。

    13. 阵营（队伍）：还没点"开始游戏"时，把鼠标放到某个方块上，
        按 A/B/C/D 键可把它编入 A/B/C/D 队（贴图边缘出现一圈
        半透明的队伍颜色边框，颜色、粗细、不透明度都在 config.py
        的"阵营（队伍）设置"里调），按 Q 键让它离开队伍。
        开局后同一队伍的方块互相碰撞只弹开（位置和速度正常变化），
        不掉血、不触发特殊技能。判定结局时一整个队伍算一个整体：
        最后只剩某个队伍的方块（不管还剩几个）→ 显示"xx队胜利了！"；
        只无障碍 → 显示"平局"。

    14. buff栏（状态图标栏）：方块最下端 20% 的区域是一块看不见的 buff栏
        （背景完全透明，只有图标不透明）。方块带的状态（buff）如果有图标
        （状态图鉴 STATUS_DEFS 里登记了 icon），就按"从左到右、从上到下"
        的顺序一格一格摆在 buff栏里，每格占 buff栏总面积的 5%（2 排 × 10 列
        正好铺满）。状态消失时图标跟着消失，剩下的图标自动往前补位；
        没有图标的（icon = None）不显示、也不占格子。
        所有大小/开关在 config.py 的"buff栏（状态图标栏）设置"里调。

15. 烧伤（burn）状态：带"等级 + 层数"的持续掉血状态。每过 config 的
        tick_interval 秒（默认 1.2 秒）烧一次：扣 等级 × 烧伤系数 的血、层数 -1，
        层数烧完自动结束。烧伤图标和普通 buff 一样进"buff栏（状态图标栏）"，
        但在格子里占得比普通状态图标更大（格子边长 × config.BURN_ICON_GRID_RATIO，
        默认 1.5 倍），并在图标上叠两个小数字：左下角 = 等级、右下角 = 层数
        （黄橙色满不透明度 config.BURN_NUM_COLOR；想要的字号 = 图标大小 ×
        BURN_NUM_FONT_SIZE_RATIO，程序会自动放大到正好填满图标：数字少就按
        config 比例那么大，数字多就自动缩小到两个数字放下、绝不互相重叠）。施加用模块开头的
        apply_burn(方块, 等级, 层数)；效果数值全在 config.STATUS_DEFS["burn"] 里调。
        "获得 x 级 y 层的烧伤" = 累加：带着烧伤的方块再获得时等级 +x、层数 +y
        （比如已是 3 级 2 层，再获得 5 级 3 层 → 8 级 5 层），
        各夹在 max_level / max_stacks（默认 999）之间。

16. 火焰方块（block_fire）与地面火焰区：
        - 拥有 apply_burn 技能的方块撞到别的（非队友的）方块时：被撞方的烧伤
          等级/层数按 config.SKILL_DEFS["apply_burn"] 里的参数累加，
          并在"碰撞中心"留下一团贴在地上的火焰（火焰区，由 plant_fire 技能决定）。
          烧伤会让所有方块获得（冰块、其他火焰方块也一样），
          只有拥有特殊效果 immune_burn 的方块免疫"伤害"；
        - 拥有 apply_burn 的方块无论撞到谁的方块（含同一个队伍的方块），撞上那一
          刻都会给自己叠加烧伤等级、层数（数值同样在
          SKILL_DEFS["apply_burn"] 里调：self_burn_level /
          self_burn_stacks，默认不加等级、层数 +2（每次撞人叠 2 层）。
          它只免烧伤的"掉血"，所以给自己烧再多也不会掉血，
          只是自己状态栏里的烧伤图标越来越亮；撞墙壁不算撞人，
          不会触发这层"自己烧"。这层机制在"刚撞上"那一刻才触发
        （两个方块一直叠着贴住时不会每步重复加）；
        - 同一个队伍的火焰方块互相撞到：双方都不掉血、也不在碰撞中心
          种火，但照样互相给对方叠加烧伤等级/层数（火焰方块只免疫烧伤的
          "伤害"，获得烧伤照常，自家队伍的火烧到自家火方块也一样烧）。
        - 火焰方块撞到墙壁时：也会留下一团火，但更大、更久——
          半径 × fire_zone_wall_radius_multiplier（默认 2.5）、
          持续 fire_zone_duration × fire_zone_wall_duration_multiplier
          （默认 4 秒 × 1.5）；撞方块留下的火只持续 fire_zone_duration
          （默认 4 秒）就熄灭；
        - 火焰区有自己的 id（"fire_zone"），是独立对象：有圆心坐标、
          触发半径、所属队伍（继承种下它的火方块的队伍）、剩余时间，
          用"调用贴图"的方式画出来（不是等别的方块到达坐标才触发）——
          每个物理步检查有哪个方块走进它的范围，方块一走进去就叠加烧伤
          等级 +2、层数 +0（在范围里待着不重复触发，走出去再走进来
          才会再触发）。队友（和种火方块同队伍）不触发——拥有特殊效果 immune_burn
          的方块例外：任何队伍的火焰区都会给它叠加烧伤等级/层数；
        - 拥有特殊效果 immune_burn 的方块免疫"烧伤"的伤害：它被烧到不掉血，但烧伤的等级/层数
          照常累积、层数照常烧完（状态本身照常运行）；
        - 只有拥有 extend_freeze 技能的方块撞到被冻住的方块才会延长冰冻时间。

    17. 烈焰升级（拥有 flame_upgrade 技能的方块专属机制）：
        - 它身上的"烧伤等级 + 烧伤层数"同时达到条件时（数值在
          config.py 的 FLAME_UPGRADE 里调，默认第 1 次 等级≥15 且 层数≥5、
          第 2 次 等级≥20 且 层数≥10、第 3 次 等级≥60 且 层数≥20），
          自动消耗掉它全部烧伤等级与层数（烧伤状态结束），完成 1 次升级；
        - 升级必须按顺序 1 → 2 → 3，总共最多 3 次，升满后不再触发；
        - 第 1 次：航行速度 speed +50，立即失去 30 点生命；
          第 2 次：最大生命 +60、当前生命 +60、基础攻击力 +7.5；
          第 3 次：受到的碰撞伤害（基础伤害）减 5，烧伤层数每次 -1 时恢复 10 生命；
        - 只有拥有 flame_upgrade 技能的方块能升级，其他方块永远不会触发。
          效果的触发、数值全部在 config.FLAME_UPGRADE 里调（主程序只负责执行）。
        - 视觉反馈（"更换贴图"）：每次升级后，火焰方块画的贴图换成
          "中心高亮区域更大一圈"的变体（越升级越亮），升满 3 次后整个
          方块都变亮。高亮半径/亮度在 config.FLAME_UPGRADE 每次升级的
          glow_radius / glow_strength 里调。

     18. 图鉴编辑器（面板的"创建方块"界面）：
        - 还没点"开始游戏"时，面板左下角有一个"创建方块"按钮；点一下，
          面板的暂停按钮、计时器全部消失，左上角出现"返回"按钮，
          config.py 图鉴里的每一种方块自动排进面板（从"返回"按钮的下面
          一行开始，从左到右、从上到下，方块之间留固定空隙）；
        - 编辑器里可以把战场上的方块按住拖进面板：松开鼠标那一刻方块从
          战场上消失（从参战名单里移除）；也可以把面板里的图鉴方块拖进
          战场：松开鼠标时在鼠标落点生成一个同属性的全新方块（松手还
          在面板里 = 不生成，只是拿起来又放下）；
        - 面板里所有图鉴方块只是"贴图"：没有碰撞箱，不碰撞、不掉血、
          不触发技能；编辑器里拖动战场方块时（长按选中那张图起）它的
          碰撞箱临时失效——不受墙壁阻挡、也不会顶开别的方块，
          可以直接穿过去拖进面板。

     19. 电极方块（block_electrode，拥有 spawn_electrode 技能）与"充能 / 电球"：
        - 电极方块是过渡用方块：创建时立刻删掉自己，以它为中心、半径
          技能里的 radius 随机选一条直径，两端各生成一个
          技能里指定 id 的正极方块和负极方块，
          两者默认同属一个隐藏阵营（显示名 = 电极名 + 电极阵营后缀），
          并自动用"导线"（ROPE_DEFS["wire"]）连起来；开局前给任意一个
          极方块按 A/B/C/D，一对会一起加入该队伍；
        - 充能：拥有 produce_charge 技能的方块只要通过"导线"连着还在场上的负极方块，
          就每隔技能里的 interval 秒沿每条导线发一颗蓝色充能球；
          球飞到负极方块 → 负极充能次数 +1，攒到上限归 0 并触发充满效果
          （数值在 charge_negative 技能的 full_heal 里）；
        - 额外蓝球（2026-10-18 新机制）：正极方块每轮产出还额外掷一次
          技能里的 indirect_chance（默认 25%）硬币，中了就给"同一电集团里
          间接连接（只沿导线算的距离 ≥ 2）的负极方块"随机挑一个满足条件的
          （最近 config.INDIRECT_BALL_COOLDOWN_SECONDS 秒内既没收到过球、也没有球
          以它为最终目的地）补发一颗蓝球；这颗粒穿过中间方块时按
          config.INDIRECT_BALL_PASS_CHARGE_CHANCE 概率充能（这颗球专属的概率表）。
        - 充能加成：拥有 charge_boost 技能的负极方块每收到一颗充能球，就获得（或重新数满）
          技能里 duration 秒的"充能加成"状态
          （速度 +10、攻击力 +2，数值在 STATUS_DEFS["charge_boost"] 里调，
          在 current_attack_value 和"速度回归"里临时加上去，不改方块本身属性）；
        - 电球：收到球时如果身上已经带着这个加成（= 1.2 秒内第二次收到球），
          就朝"最近的敌方方块"发射一颗蓝色电球（见 fire_electric_ball /
          update_electric_balls）。电球以 config.ELECTRIC_BALL_SPEED 飞行，
          锁定目标 config.ELECTRIC_BALL_HOMING_SECONDS 秒（这段时间内一直
          转向追它），锁定结束或目标已死就按当时方向直线飞；碰到任意敌方
          方块扣 config.ELECTRIC_BALL_DAMAGE 点生命后自己消失，碰到墙壁
          立刻消失；队友（含搭档极方块）不算敌人，电球直接穿过去。
          数值全在 config.py 的"电球（电极负极方块专属机制）设置"里调。
        - 充能闪避（2026-10-18 新机制，原名"充能护盾"）：拥有 dodge_charge 技能的方块**收到伤害**时，
          如果身上还带着充能层数，就有技能里的 chance（当前 60%）
          的概率**消耗 1 层充能**、让这一次伤害完全无效；每个方块每场游戏最多
          闪避技能里的 max_times（默认 5）次。
          碰撞（含冰冻加成）/ 电球 / 烧伤发作 / 解冻代价都走这道判定。
          **闪避了碰撞 = 也不触发对方的碰撞技能**（火焰的烧伤/种火、冰冻的减速/冻住
          都不生效）；场地效果和不造成伤害的效果闪避不了（用户明确说明）。
        - 充能护盾（2026-10-18 新机制，**闪避成功后发的"护盾"**）：拥有 dodge_charge 的方块闪避成功时，
          给"和它**直接连接**（连接距离 1）的一个方块"加技能里的 shield
          （默认 40）点护盾；方块受到伤害时**先扣护盾**、护盾扣完剩下的才扣生命
          （闪避优先于护盾）。有护盾时血条上方多画一条蓝色护盾条（长度同血条、更细，
          按 护盾 ÷ 最大生命 的比例填充）。
          这两个机制的数值都在 config.py 的"充能闪避 / 充能护盾设置"里调；
          统一入口 = apply_damage_to_ball（闪避 → 护盾 → 生命）。

方块的一切数值属性（初速度、大小、颜色、质量、生命、攻击）都在 config.py 里。
主程序只负责"随机方向"、"撞墙反向"和"碰撞（速度）结算"这三件事。

运行方式：
    双击游戏文件夹里的"启动游戏.bat"即可，不需要任何安装。
    也可以用命令行手动运行：
        runtime\python.exe 主程序.py

小提示：
    在命令行后面加上 --selftest 可以自动测试 1 秒后自动关闭，
    用来快速检查运行环境是否正常。
"""

import sys          # sys 模块：用来读取命令行参数（比如 --selftest）
import os           # os 模块：用来计算"主程序所在文件夹"的路径
import random       # random 模块：用来产生随机方向
import math         # math 模块：用来算随机方向的三角函数
import pygame       # pygame 模块：整个游戏都用它来画窗口和动画
import ctypes       # ctypes 模块：用来调用 Windows 系统自带的"藏窗口"功能
import datetime     # datetime 模块：用来给运行日志盖时间戳、按"启动时间"给日志文件起名
import traceback    # traceback 模块：出错时把"哪一行出错、怎么一层层调用过去的"完整记进日志

# 把"主程序所在文件夹"（也就是 config.py 所在的位置）加入搜索路径。
# 不写这行的话，嵌入式 Python 会找不到旁边的 config.py。
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import config       # config 模块：所有能调的数值都在这个文件里
import parameter_types  # 复杂参数的“类型模板/别名”解析
import tag_system   # tag（标签）的拆分 / 校验 / 合并
import ptext        # ptext 模块：画文字的库（自动缓存、对齐、阴影，替代手写字体渲染）

# ---------- 系统字体兼容修复 ----------
# 某些 Windows 机器上，pygame 枚举系统字体时会遇到损坏/非字符串的注册表项，
# 导致启动时报错："expected str, bytes or os.PathLike object, not int"。
# 这里把 pygame.font.SysFont 包一层：如果系统字体枚举失败，就退回用字体文件
# 或 pygame 默认字体，保证游戏能正常启动。
_original_sysfont = pygame.font.SysFont
_fallback_font_paths = [
    r"C:\Windows\Fonts\msyh.ttc",
    r"C:\Windows\Fonts\msyh.ttf",
    r"C:\Windows\Fonts\simhei.ttf",
    r"C:\Windows\Fonts\simsun.ttc",
]
def _safe_sysfont(name, size, bold=False, italic=False):
    # 字号必须是整数：超采样倍数可能是小数（窗口自动适配屏幕时），
    # ptext 会把小数字号传进来，而 pygame 的字体加载不接受小数，先取整。
    size = int(round(size))
    try:
        return _original_sysfont(name, size, bold, italic)
    except Exception:
        for font_path in _fallback_font_paths:
            if os.path.exists(font_path):
                return pygame.font.Font(font_path, size)
        return pygame.font.Font(None, size)
pygame.font.SysFont = _safe_sysfont

# 告诉 ptext 默认用什么字体（config.py 的 FONT_NAME 里调，默认微软雅黑）。
# 这样下面所有 ptext.draw 都不用每次重复写字体名。
ptext.DEFAULT_SYSFONT_NAME = config.FONT_NAME

# 是否进入"自动测试模式"？
# 方法是看命令行参数里有没有 --selftest 这个词
IS_SELF_TEST = "--selftest" in sys.argv

# 是否需要隐藏黑色控制台窗口？
# 只有"启动游戏.bat"会传 --hide-console 这个词。
# 手动用命令行运行程序时没有这个词，控制台窗口就正常保留，方便看报错。
HIDE_CONSOLE = "--hide-console" in sys.argv


# ---------- 日志公共设施（两种日志共用：人类可读日志 + AI 日志） ----------
# 这里只放"两种日志都要用"的底层零件，谁都能调：
#   1. _make_log_file_name —— 用"本次启动的精准时间"给日志文件起名（两种日志命名规则一样，
#      只是扩展名不同：人类可读日志 .log、AI 日志 .ailog，放在同一个 logs 文件夹里）；
#   2. _clean_old_logs     —— 数一遍日志文件个数，超过上限就删最旧的（只管自己那种扩展名）；
#   3. _write_log_line     —— 往日志文件写一行并立刻存盘（实时记录），写失败也不影响游戏；
#   4. log_snapshot_balls  —— 给场上每个方块拍快照（生命、状态、尺寸、队伍），
#      供"走完一步物理后对比"出掉血/状态/死亡等事件（两种日志各自用自己的输出格式去比）。
# 这四个零件是从下面"人类可读日志"段转移过来的（原文已删、功能不变），来龙去脉见 日志规范.md。


def _make_log_file_name(start_datetime, folder, extension, time_format=None):
    """
    算出日志文件名：**默认用"本次启动的精准时间"命名，精确到毫秒**。

    例：2026-02-14_15-30-05_237.log（人类可读日志）/ 同名 .ailog（AI 日志）
        = 2026 年 2 月 14 日 15 时 30 分 05 秒又 237 毫秒启动的那一次。

    为什么用这种写法：
        · 时间里的 ":" 在 Windows 文件名里是非法的，所以换成 "-"；
        · 日期和时间之间用 "_" 隔开，年月日、时分秒、毫秒三段清清楚楚；
        · 这样起名后"按文件名排序"就等于"按启动时间排序"，谁新谁旧一眼就能看出来。

    参数：start_datetime —— 时间（datetime）
          folder         —— 文件要放的文件夹（用来检查有没有重名文件）
          extension      —— 扩展名（含点，比如 ".log" / ".ailog" / ".md"）
          time_format    —— 可选，自定义"时间怎么写"（写 strftime 的格式串）。
                            不给就按默认的"精确到毫秒"；作战记录要"精确到分钟"，
                            传 "%Y-%m-%d_%H-%M" 就是 2026-10-16_23-45。
    返回：文件名（只有名字，不含路径）。
    """
    if time_format is not None:
        base = start_datetime.strftime(time_format)
    else:
        # 毫秒 = 微秒的前 3 位（strftime 没有"毫秒"这种写法，所以自己拼）
        base = start_datetime.strftime("%Y-%m-%d_%H-%M-%S_") + \
            "{:03d}".format(start_datetime.microsecond // 1000)
    file_name = base + extension
    # 万一同一时刻有两次（同一毫秒 / 同一分钟），就在后面补 _2、_3 区分，绝不覆盖旧文件
    index = 2
    while os.path.exists(os.path.join(folder, file_name)):
        file_name = "{}_{}{}".format(base, index, extension)
        index += 1
    return file_name


def _clean_old_logs(folder, keep_count, current_name, extension):
    """
    检查日志文件夹里的日志数量：超过上限就把最旧的删掉（"超过 10 个就删老日志"就是这里做的）。

    参数：
        folder       —— 日志文件夹路径
        keep_count   —— 最多保留几个日志文件（本次正在写的这份也算在里面）
        current_name —— 本次正在写的日志文件名（永远不会被删掉）
        extension    —— 只统计、只删这个扩展名的文件（".log" 和 ".ailog" 互不干扰）
    返回：被删掉的文件名列表（写进日志，方便以后查看"哪几次的日志被清掉了"）。

    排序规则："最后修改时间"早的排前面，时间一样再按文件名 —— 所以最旧的排最前、优先被删。
    删不掉的文件（比如正被另一个窗口或另一次运行占用）会跳过，继续删下一个，不会报错。
    """
    deleted = []
    if keep_count <= 0:
        # "上限写 0 或负数" = 只留本次正在写的这一份，其它旧的都删掉。
        # 以前这里直接 return、一个都不删，和 help.md 写的"改成 0 就表示不留旧的"
        # 正好相反（检查报告 M8）。
        keep_count = 1
    extension = extension.lower()
    try:
        file_names = [name for name in os.listdir(folder)
                      if name.lower().endswith(extension)]
    except Exception:
        return deleted                  # 文件夹读不了：不删任何东西

    def _old_first_key(name):
        """排序用的钥匙：先按修改时间，再按文件名（越旧越靠前）。"""
        try:
            modified = os.path.getmtime(os.path.join(folder, name))
        except Exception:
            modified = 0.0              # 读不到时间：当成最旧的（最早被删）
        return (modified, name)

    file_names.sort(key=_old_first_key)
    for name in file_names:
        if len(file_names) - len(deleted) <= keep_count:
            break                       # 剩下的数量已经没超过上限：不用再删了
        if name == current_name:
            continue                    # 绝不删本次正在写的这份日志
        try:
            os.remove(os.path.join(folder, name))
            deleted.append(name)
        except Exception:
            continue                    # 删不掉（被占用等）：跳过它，继续看下一个
    return deleted


def _write_log_line(file_handle, text):
    """
    往日志文件里写一行文字，并**立刻存盘**（flush = 这就是"实时记录"）。
    成功返回 True；任何意外（磁盘满、文件被删、没权限）都返回 False，绝不让游戏崩掉。
    """
    try:
        file_handle.write(text)
        file_handle.flush()
        return True
    except Exception:
        return False


def log_snapshot_balls(balls):
    """
    给场上每个方块拍一张"快照"，供"走完一步物理之后"对比出这一步里发生的事。
    快照里存五样东西：
        1. 方块自己 —— 一定要留着它，否则方块被消灭后它的"内存编号"会被新方块顶替，
           对比就会张冠李戴；
        2. 现在的生命值；
        3. 现在身上的状态名单（状态 id → 状态名字）；
        4. 现在的尺寸（hitbox_size，正极方块会长大/复原）；
        5. 现在的队伍（阵营变了也要记下来）。
    返回：字典，键 = 方块的编号，值 = 上面五样东西。
    """
    snapshot = {}
    for ball in balls:
        statuses = {sid: info.get("name", sid) for sid, info in ball["statuses"].items()}
        snapshot[id(ball)] = (ball, ball["hp"], statuses,
                              ball["hitbox_size"], ball["team"])
    return snapshot


# ---------- 人类可读日志（每次运行都留一份"黑匣子"） ----------
# 【当前状态：已禁用，代码完整保留，将来另有用途】
#   禁用方式：config.py 的 LOG_ENABLED 写成 False（默认就是 False）——
#   下面这个函数一启动就发现"没开"，直接返回，之后程序里所有 log(...) 调用自动变成空动作。
#   想重新启用：把 LOG_ENABLED 改回 True 即可（不需要改这里的任何代码），
#   它会写 .log 文件，和 AI 日志（.ailog）各写各的、互不影响。
# 它记录的内容（给"人"看的，中文说明句、方块用中文名，文件比 AI 日志大得多）：
#     1. 启动过程：Python / pygame 版本、窗口和画布大小、创建了哪些方块；
#     2. 玩家操作：点开始、暂停、重置、拖动方块、编队、进/出编辑器、连绳子；
#     3. 战斗事件：掉血 / 回血 / 获得状态 / 方块被消灭 / 胜负结局（可用 config 开关关掉）；
#     4. 运行状态：每隔几秒一条（已运行多久、帧率、还剩几个方块）——顺便证明程序还活着；
#     5. 出错信息：完整报错内容（哪一行出错、怎么一层层调用过去的）。
# 下面用到 _make_log_file_name / _clean_old_logs / _write_log_line / log_snapshot_balls
# 四个零件（已转移到上面的"日志公共设施"段，原文删掉了、功能一样）。

_LOG_START_DATETIME = datetime.datetime.now()   # 本次启动的精准时间（毫秒级），日志文件名用它
_LOG_FILE = None        # 日志文件对象；None = 当前没在记日志（所有记录动作会自动跳过）
_LOG_PATH = ""          # 本次日志文件的完整路径（写进日志内容里，方便对照）
_LOG_LINE_COUNT = 0     # 本次已经写了多少行日志（退出时汇总用）


def _log_now_text():
    """返回当前时间的文字（例：15:30:05.237）。每一行日志的开头都盖这个时间戳。"""
    # strftime 的 %f 是"微秒（6 位）"，用 [:-3] 砍掉后 3 位就是毫秒（3 位）
    return datetime.datetime.now().strftime("%H:%M:%S.%f")[:-3]


def log(message, tag="信息"):
    """
    往本次运行的日志文件里写一行（写完立刻存盘 = 实时记录）。

    参数：
        message —— 要记的内容（中文，写清楚"发生了什么"，比如 "比赛开始：4 个方块"）
        tag     —— 这一行的分类标签，方便在日志里搜索。目前用到这些：
                    "启动"（程序启动阶段）/ "操作"（玩家做了什么）/
                    "战斗"（掉血回血、方块被消灭、胜负）/ "状态"（状态的获得与结束）/
                    "运行状态"（每隔几秒的帧率汇报）/ "错误" / "退出"
    用法：log("点了开始游戏")  或者  log("绳子连接成功", "操作")

    注意：没开日志（config.LOG_ENABLED = False）、或者日志文件没建起来时，
         这个函数什么都不做，绝不会因为"记日志"把游戏弄崩。
    """
    global _LOG_LINE_COUNT
    if _LOG_FILE is None:
        return                          # 没在记日志：直接返回（一行代码都不多做）
    # 写一行 + 立刻存盘，这件事交给"日志公共设施"的 _write_log_line（写失败也不影响游戏）
    if _write_log_line(_LOG_FILE, "[{}] [{}] {}\n".format(_log_now_text(), tag, message)):
        _LOG_LINE_COUNT += 1


def log_exception(where=""):
    """
    把"刚刚发生的这个错误"的完整信息写进日志（含出错的文件、行号和一层层的调用过程）。
    只能在 except 块里面调用（它记录的就是"正在处理的这个错误"）。

    参数：where —— 出错的位置说明（中文，比如 "主程序运行过程中"），会写在这一段报错的最前面。
    """
    if _LOG_FILE is None:
        return
    if where:
        log("发生错误（{}）：".format(where), "错误")
    try:
        detail = traceback.format_exc()
    except Exception:
        detail = "（拿不到错误详情）"
    for line in detail.rstrip().splitlines():
        log("    " + line, "错误")      # 每行前面加 4 个空格：一眼看出这是报错内容的续行


def log_ball_changes(snapshot, balls):
    """
    对比"走这一步物理之前"（snapshot）和"之后"（balls），把这一步里发生的事写进日志：
        1. 掉血：谁掉了多少、还剩多少血；
        2. 回血：谁回了多少、现在多少血；
        3. 状态：谁刚获得什么状态（还剩几秒）、谁的状态刚结束；
        4. 被消灭：谁的生命降到 0、从场上消失了。

    为什么用"对比"而不是在每个扣血的地方都写一行记录：
        碰撞、冰冻、烧伤、电球、解冻、烈焰升级……扣血/回血/上状态的代码散落在很多地方，
        对比前后状态的办法能把它们（以及以后新增的任何机制）全部自动记下来，一处也不用改。

    参数：
        snapshot —— 这一步开始前拍的快照（见 log_snapshot_balls）
        balls    —— 这一步结束后场上的方块名单（主程序里的 小球列表）
    """
    if _LOG_FILE is None:
        return                          # 没在记日志：直接返回，不浪费一点时间
    for ball in balls:
        before = snapshot.get(id(ball))
        if before is None:
            # 这一步里刚出生的方块（比如正极方块分裂出来的新方块）：没有"变化"可以对比
            continue
        _, hp_before, statuses_before, _, _ = before
        name = ball["display_name"]
        # ---- 1 / 2. 生命值变化 ----
        if ball["hp"] < hp_before:
            log("{} 掉血 {:.0f} 点（剩 {:.0f}/{:.0f}）".format(
                name, hp_before - ball["hp"], ball["hp"], ball["max_hp"]), "战斗")
        elif ball["hp"] > hp_before:
            log("{} 回血 {:.0f} 点（现在 {:.0f}/{:.0f}）".format(
                name, ball["hp"] - hp_before, ball["hp"], ball["max_hp"]), "战斗")
        # ---- 3. 状态变化：先记"刚获得的"，再记"刚结束的" ----
        statuses_now = ball["statuses"]
        for status_id, info in statuses_now.items():
            if status_id not in statuses_before:
                # 剩余时间：像"烧伤"这种按层数算、不按时间的状态，time_left 是一个极大的数
                #（等于"不限时"），这种就不写秒数，只写状态名，免得日志里出现一串夸张的数字。
                time_left = info.get("time_left")
                extra = ""
                if time_left is not None and 0 < time_left < 999999:
                    extra = "（剩余 {:.2f} 秒）".format(time_left)
                log("{} 获得状态：{}{}".format(name, info.get("name", status_id), extra), "状态")
        for status_id, status_name in statuses_before.items():
            if status_id not in statuses_now:
                log("{} 状态结束：{}".format(name, status_name), "状态")
    # ---- 4. 被消灭：快照里有、现在的名单里没有 = 这一步里被打死了 ----
    live_ids = {id(ball) for ball in balls}
    for ball_id, (ball, hp_before, _, _, _) in snapshot.items():
        if ball_id not in live_ids:
            # 死亡时的生命值还能从方块自己身上读到（它只是不在场上了），
            # 一起写出来就能看出"最后一击掉了多少血"。
            log("{} 被消灭（生命 {:.0f} → {:.0f}，从场上消失）".format(
                ball["display_name"], hp_before, ball["hp"]), "战斗")


def start_run_log():
    """
    开始记录本次运行的日志（程序一启动就调用，越早越好——这样连启动阶段出的问题也能记下来）。

    按顺序做四件事：
        1. 找到（不存在就创建）游戏文件夹里的日志文件夹：config.LOG_DIR_NAME，默认 logs；
        2. 用"本次启动的精准时间"给日志文件起名（精确到毫秒）并新建文件；
        3. 数一遍日志文件数量，超过 config.LOG_MAX_FILES 个就从最旧的开始删；
        4. 写下开头几行"启动信息"（启动时间、运行模式、Python 和 pygame 版本、程序位置）。

    返回：日志文件的完整路径；没开日志、或者日志建不起来时返回空文字
         （此时所有记录动作都会自动跳过，游戏照常玩）。
    """
    global _LOG_FILE, _LOG_PATH, _LOG_LINE_COUNT
    try:
        if not config.LOG_ENABLED:
            return ""                   # 用户把日志关掉了：什么都不做（连文件夹都不建）
        log_dir_name = config.LOG_DIR_NAME
        max_files = config.LOG_MAX_FILES
    except AttributeError as error:
        # config.py 的"运行日志设置"被删掉了某一行：给一句清楚的中文提示，
        # 而不是抛出一堆看不懂的报错（这一行在 main() 之前执行，不处理会直接崩在启动阶段）
        print("警告：config.py 里的\"运行日志设置\"不完整（{}），本次运行不会记录日志。".format(error))
        return ""
    game_folder = os.path.dirname(os.path.abspath(__file__))    # 游戏文件夹（主程序所在文件夹）
    log_folder = os.path.join(game_folder, log_dir_name)
    try:
        os.makedirs(log_folder, exist_ok=True)                  # 文件夹已存在时什么都不做
        # 文件名用"启动时间"（_make_log_file_name 是转移过来的公共零件），扩展名 .log
        file_name = _make_log_file_name(_LOG_START_DATETIME, log_folder, ".log")
        _LOG_PATH = os.path.join(log_folder, file_name)
        # 用 "w" 新建（文件名带毫秒时间戳，不会覆盖旧日志）；UTF-8 编码，中文不会乱码
        _LOG_FILE = open(_LOG_PATH, "w", encoding="utf-8")
    except Exception as error:
        # 日志建不起来（比如文件夹没有写入权限、磁盘空间满）也必须能正常玩游戏：
        # 提示一句就继续跑，后面的记录动作会自动全部跳过。
        print("警告：无法创建运行日志（{}），本次运行不会记录日志。".format(error))
        _LOG_FILE = None
        _LOG_PATH = ""
        return ""
    _LOG_LINE_COUNT = 0
    # ---- 开头几行：这份日志是"什么时候、用什么环境"跑起来的 ----
    log("本次运行开始（日志文件：{}）".format(file_name), "启动")
    log("启动时间：{}".format(_LOG_START_DATETIME.strftime("%Y-%m-%d %H:%M:%S.%f")[:-3]), "启动")
    log("程序位置：{}".format(os.path.abspath(__file__)), "启动")
    log("启动参数：{}".format(" ".join(sys.argv[1:]) if len(sys.argv) > 1 else "（无）"), "启动")
    if IS_SELF_TEST:
        log("运行模式：自动测试（--selftest，1 秒后自动关闭窗口）", "启动")
    elif HIDE_CONSOLE:
        log("运行模式：双击启动（启动后自动隐藏黑色控制台窗口）", "启动")
    else:
        log("运行模式：命令行启动（保留黑色控制台窗口，方便看报错）", "启动")
    log("Python 版本：{}".format(sys.version.split()[0]), "启动")
    log("pygame 版本：{}".format(pygame.version.ver), "启动")
    # ---- 清理旧日志：最多保留 config.LOG_MAX_FILES 个（本次这份也算在内）----
    # 只数、只删 .log：AI 日志（.ailog）是另一种文件，这里一根手指都不碰
    deleted = _clean_old_logs(log_folder, max_files, file_name, ".log")
    if deleted:
        log("旧日志清理：删掉了 {} 个最旧的日志（最多保留 {} 个）：{}".format(
            len(deleted), max_files, "；".join(deleted)), "启动")
    else:
        log("旧日志清理：日志数量还没超过上限（最多保留 {} 个），这次没有删除。".format(
            max_files), "启动")
    return _LOG_PATH


def finish_run_log(reason):
    """
    结束本次运行的日志记录：写一行总结（退出原因 + 共写了多少行），然后把文件关掉。

    参数：reason —— 退出原因（中文，比如 "用户关闭窗口" / "运行出错退出"）
    """
    global _LOG_FILE
    if _LOG_FILE is None:
        return
    log("本次运行结束：{}（共记录 {} 行日志）".format(reason, _LOG_LINE_COUNT), "退出")
    try:
        _LOG_FILE.close()
    except Exception:
        pass
    _LOG_FILE = None                    # 关掉后所有记录动作自动跳过（防止再往已关闭的文件里写）


def _log_uncaught_exception(exc_type, exc_value, exc_traceback):
    """
    程序在最外层崩掉（错误没有被任何地方接住）时，把完整报错记进日志。

    安装方式见本段最后一行：sys.excepthook = _log_uncaught_exception。
    记完以后再交给 Python 原本的处理方式（照常把错误打印到控制台），所以对用户来说行为没变，
    只是多了一份"写进文件、不会随窗口关闭而消失"的记录。
    """
    if _LOG_FILE is not None:
        log("程序出现没有人接住的错误：{}".format(exc_value), "错误")
        try:
            for text in traceback.format_exception(exc_type, exc_value, exc_traceback):
                for line in text.rstrip().splitlines():
                    log("    " + line, "错误")
        except Exception:
            pass
        finish_run_log("程序因未处理的错误退出")
    sys.__excepthook__(exc_type, exc_value, exc_traceback)      # Python 原本的报错处理，保持不变


# ---------- 游戏外文件夹（玩家数据） ----------
# 用途：每次启动时检查系统的"文档"文件夹里有没有游戏专用文件夹（名字在 config.py 的
# GAME_DATA_DIR_NAME，默认 BlockBattle），没有就创建一个。这个文件夹以后用来存
# 玩家数据等"游戏外文件"；现在只负责把文件夹准备好，还没有任何实际读写。
# 路径存进这个模块变量：以后真要读写玩家数据时，直接读它，不用再算一遍。
_GAME_DATA_DIR = ""


def _documents_folder_path():
    """
    取 Windows 系统的"文档"文件夹完整路径（不是猜的，是问系统要的）。

    为什么不用 os.path.expanduser("~") + "Documents" 硬拼：
    玩家的"文档"有可能被 OneDrive 等功能挪到别的盘或别的目录，
    硬拼出来的地址可能根本不存在。这里先调用 Windows 自带的
    SHGetFolderPathW（CSIDL_PERSONAL = 5）问系统要真正的"文档"位置；
    问不到时才退回"%USERPROFILE%\Documents"。

    返回：文档文件夹路径（可能不存在）；都取不到时返回空文字。
    """
    try:
        buffer = ctypes.create_unicode_buffer(1024)
        # CSIDL_PERSONAL = 5 就是"我的文档"；返回 0 = 调用成功
        result = ctypes.windll.shell32.SHGetFolderPathW(None, 5, None, 0, buffer)
        if result == 0 and buffer.value:
            return buffer.value
    except Exception:
        # 极少数环境没有这个系统接口：不报错，下面用备用办法
        pass
    try:
        fallback = os.path.join(os.path.expanduser("~"), "Documents")
        return fallback if fallback else ""
    except Exception:
        return ""


def ensure_game_data_folder():
    """
    每次启动时调用：检查"文档"里有没有游戏专用文件夹，没有就创建一个。

    做的事：
        1. 问系统要"文档"文件夹的位置（见 _documents_folder_path）；
        2. 拼出目标文件夹 = 文档 + config.GAME_DATA_DIR_NAME（默认 BlockBattle）；
        3. 文件夹不存在就创建（已经存在时什么都不做，不会清空里面任何东西）；
        4. 把完整路径存进 _GAME_DATA_DIR，并写一行启动日志/控制台提示。

    失败时（没有权限、磁盘满、"文档"不存在又建不出来……）只打印一句中文提示，
    游戏照常运行，绝不因为"游戏外文件夹"建不起来就开不了游戏。
    返回：文件夹的完整路径；失败时返回空文字。
    """
    global _GAME_DATA_DIR
    try:
        dir_name = str(config.GAME_DATA_DIR_NAME).strip()
        if not dir_name:
            raise ValueError("config.GAME_DATA_DIR_NAME 不能为空")
    except (AttributeError, ValueError) as error:
        # config.py 里这一行被删掉/写错时，给清楚的中文提示，不要直接崩在启动阶段
        print("警告：config.py 里的\"游戏外文件夹设置\"不完整（{}），"
              "本次不会创建游戏外文件夹。".format(error))
        _GAME_DATA_DIR = ""
        return ""
    try:
        documents = _documents_folder_path()
        if not documents:
            raise OSError("找不到系统的\"文档\"文件夹")
        target = os.path.join(documents, dir_name)
        existed = os.path.isdir(target)      # 先记下：是本来就有，还是这次新建的
        # exist_ok=True：文件夹已经存在时什么都不做，不会动里面的文件
        os.makedirs(target, exist_ok=True)
    except Exception as error:
        _GAME_DATA_DIR = ""
        print("警告：无法创建游戏外文件夹（{}），游戏照常运行。".format(error))
        log("游戏外文件夹创建失败：{}".format(error), "错误")
        return ""
    _GAME_DATA_DIR = target
    if existed:
        log("游戏外文件夹：已存在 {}".format(target), "启动")
    else:
        log("游戏外文件夹：已创建 {}".format(target), "启动")
    # 控制台也打一行：双击启动时黑窗口会被藏起来，但用命令行/自测运行时能看到
    print("游戏外文件夹：{}（{}）".format(target, "已存在" if existed else "已创建"))
    return target


# ---------- 金币（货币系统） ----------
# 金币数量存在"游戏外文件夹"里的 coins.txt（文件里只有一个整数，可以手工改）。
# 每次启动读一次，存进 _COIN_COUNT；_COIN_FILE_PATH 是金币文件的完整路径，
# 以后要加"赚金币/花金币"时统一改这两个变量并存盘，不要另找地方存金币。
_COIN_COUNT = 0
_COIN_FILE_PATH = ""


def load_coin_count():
    """
    启动时读取金币数量（金币文件不存在就按 config.COIN_START_COUNT 新建一个）。

    规则：
        · 金币文件在"游戏外文件夹"里，文件名 config.COIN_FILE_NAME（默认 coins.txt）；
        · 文件内容只写一个整数（前后空白会被忽略），例如 0、100、2500；
        · 文件不存在 → 用 config.COIN_START_COUNT（默认 0）新建文件；
        · 文件存在但读不懂（不是整数 / 是负数 / 没有权限读）→ 本次按 0 显示，
          打印中文警告；**不覆盖、不改动原文件**，玩家手写错的内容不会被悄悄清掉；
        · "游戏外文件夹"本身没建起来时 → 金币按 0 显示，不会乱写文件。
    返回：本次读到的金币数量（失败时 0）。
    """
    global _COIN_COUNT, _COIN_FILE_PATH
    _COIN_COUNT = 0
    _COIN_FILE_PATH = ""
    if not _GAME_DATA_DIR:
        print("警告：游戏外文件夹不可用，本次金币数量按 0 显示（不会创建金币文件）。")
        return 0
    try:
        file_name = str(config.COIN_FILE_NAME).strip()
        start_count = int(config.COIN_START_COUNT)
        if not file_name:
            raise ValueError("config.COIN_FILE_NAME 不能为空")
        if start_count < 0:
            raise ValueError("config.COIN_START_COUNT 不能是负数")
    except (AttributeError, ValueError, TypeError) as error:
        # config.py 里金币设置被删掉/写错：给中文提示，按 0 显示，不影响游戏启动
        print("警告：config.py 里的\"金币设置\"不完整（{}），本次金币数量按 0 显示。".format(error))
        return 0
    path = os.path.join(_GAME_DATA_DIR, file_name)
    _COIN_FILE_PATH = path
    # ---- 情况一：金币文件不存在 → 按初始数量新建 ----
    if not os.path.exists(path):
        try:
            with open(path, "w", encoding="utf-8") as coin_file:
                coin_file.write(str(start_count) + "\n")
        except Exception as error:
            print("警告：无法创建金币文件（{}），本次金币数量按 0 显示。".format(error))
            log("金币文件创建失败：{}".format(error), "错误")
            return 0
        _COIN_COUNT = start_count
        print("金币文件：已创建 {}（初始 {} 金币）".format(path, start_count))
        log("金币文件：已创建 {}（初始 {} 金币）".format(path, start_count), "启动")
        return _COIN_COUNT
    # ---- 情况二：金币文件已存在 → 读出里面的整数 ----
    try:
        # utf-8-sig：带不带 BOM 都能读（有的记事本/PowerShell 保存 UTF-8 时会加 BOM）
        with open(path, "r", encoding="utf-8-sig") as coin_file:
            raw_text = coin_file.read().strip()
        coin_count = int(raw_text)
        if coin_count < 0:
            raise ValueError("金币数量不能是负数：{}".format(raw_text))
    except Exception as error:
        # 读不懂就按 0 显示，但绝对不覆盖玩家原来的文件内容
        print("警告：金币文件内容读不懂（{}），本次金币数量按 0 显示；"
              "文件内容没有改动：{}".format(error, path))
        log("金币文件读取失败（{}）：{}".format(error, path), "错误")
        return 0
    _COIN_COUNT = coin_count
    print("金币：{}（{}）".format(coin_count, path))
    log("金币：{}（{}）".format(coin_count, path), "启动")
    return _COIN_COUNT


def save_coin_count(new_count):
    """
    把金币数量写回"游戏外文件夹"里的 coins.txt（赌斗场三场结算时调用）。

    规则：
        · 金币是负数时按 0 写（游戏里金币不能是负数）；
        · 金币文件路径不可用 / 写入失败 → 返回 False，_COIN_COUNT 保持不变，
          并打印中文警告、写日志；不抛异常，不影响游戏继续运行；
        · 写入成功 → 同时更新模块变量 _COIN_COUNT（主界面右上角下一帧就会变）。
    返回：True = 已写入文件并更新内存；False = 没有保存成功。
    """
    global _COIN_COUNT
    try:
        new_count = int(new_count)
    except (TypeError, ValueError):
        print("警告：金币结算数量不是整数（{!r}），本次不保存。".format(new_count))
        return False
    if new_count < 0:
        new_count = 0
    if not _COIN_FILE_PATH:
        print("警告：金币文件路径不可用，本次金币结算没有保存。")
        log("金币结算保存失败：金币文件路径不可用", "错误")
        return False
    try:
        with open(_COIN_FILE_PATH, "w", encoding="utf-8") as coin_file:
            coin_file.write(str(new_count) + "\n")
    except Exception as error:
        print("警告：金币结算保存失败（{}），本次金币数量没有写进文件。".format(error))
        log("金币结算保存失败：{}".format(error), "错误")
        return False
    _COIN_COUNT = new_count
    print("金币结算：现在 {}（{}）".format(new_count, _COIN_FILE_PATH))
    log("金币结算：现在 {} 金币（{}）".format(new_count, _COIN_FILE_PATH), "操作")
    return True


def settle_arena_rewards(total):
    """
    赌斗场三场打完后统一结算金币，并处理初级场的"初级保护"。

    参数：total —— 三场累计的金币（正数 = 赢，负数 = 输，0 = 不输不赢）。
    返回：(新金币余额, 要显示在面板上的结算文字, 是否触发了初级保护)。

    初级保护规则：
        · total >= 0：正常加钱，不触发保护；
        · total < 0 且当前金币 <= 0：显示"初级保护：金币不足，本次不扣除"，不扣钱；
        · total < 0 且当前金币 > 0、但扣完会小于 0：显示"初级保护：金币扣到 0"，只扣到 0；
        · total < 0 且扣完仍 >= 0：正常扣钱，不触发保护。
    """
    balance = int(_COIN_COUNT)
    total = int(total)
    if total >= 0:
        new_balance = balance + total
        saved = save_coin_count(new_balance)
        if total == 0:
            text = config.ARENA_SETTLEMENT_ZERO_TEXT
        else:
            text = config.ARENA_SETTLEMENT_POSITIVE_FORMAT.format(
                amount=total, balance=new_balance)
        if not saved:
            text += config.ARENA_SETTLEMENT_SAVE_FAILED_SUFFIX
        return new_balance, text, False
    loss = -total
    if balance <= 0:
        # 金币本来就 <=0：初级保护，一分都不扣，也不写文件（余额没变）。
        return balance, config.ARENA_PROTECT_NO_DEDUCT_TEXT, True
    if balance - loss < 0:
        # 会扣成负数：只扣到 0。
        saved = save_coin_count(0)
        text = config.ARENA_PROTECT_CLAMP_TEXT.format(balance=balance, loss=loss)
        if not saved:
            text += config.ARENA_SETTLEMENT_SAVE_FAILED_SUFFIX
        return 0, text, True
    # 扣完仍然 >=0：正常扣钱。
    new_balance = balance - loss
    saved = save_coin_count(new_balance)
    text = config.ARENA_SETTLEMENT_NEGATIVE_FORMAT.format(
        loss=loss, balance=new_balance)
    if not saved:
        text += config.ARENA_SETTLEMENT_SAVE_FAILED_SUFFIX
    return new_balance, text, False


# 程序一启动就开始记日志（这一行在模块加载时执行，比 main() 还早），
# 并把"没人接住的错误"也接到日志里。
start_run_log()
sys.excepthook = _log_uncaught_exception
# 每次启动都检查/创建"游戏外文件夹"（玩家数据以后的存放位置）。
ensure_game_data_folder()
# 再读一次金币数量（金币文件不在就按 config.COIN_START_COUNT 新建）。
load_coin_count()


# ---------- AI 运行日志（便捷语言 v2，给"查看项目的 AI"读） ----------
# 用途：记录一次运行里"程序到底做了什么"。内容只写给 AI 看：
#   · 没有中文说明句、没有重复的方块名、没有任何注释 —— 每一行都是"标签 + 数据"；
#   · 格式约定（每个标签、每个字段是什么意思）统一写在项目根目录的 日志规范.md 里，
#     这里只说"为什么这么写"，不重复抄那张表；
#   · 一行 = 标签|启动后经过的秒数|字段1|字段2|…（都用竖线分隔，字段里没有空格）
# 省地方（优化文件大小）的三个做法：
#   1. 方块用"日志编号"（1、2、3…，按创建顺序发放）代替中文名，中文名只在 B 行写一次；
#   2. 队伍用 A/B/C/D，隐藏电极阵营用 E1、E2…（第一次出现时把原字符串附在括号里）；
#   3. 时间只写"启动后多少秒"（两位小数），不写完整日期时间。
# 和人类可读日志一样的规矩：每写一行立刻存盘（实时）、写失败静默跳过（绝不影响游戏）。
# 两种日志各写各的文件（.log / .ailog）、各管各的数量上限，互不干扰。

_AI_LOG_START_DATETIME = datetime.datetime.now()   # 本次启动的精准时间（文件名和 H 行都用它）
_AI_LOG_FILE = None         # AI 日志文件对象（None = 没在记：所有记录动作自动跳过）
_AI_LOG_PATH = ""           # AI 日志文件的完整路径
_AI_LOG_LINE_COUNT = 0      # 已经写了多少行
_AI_LOG_BALL_ID = 0         # 方块日志编号发到几号了（每新建一个方块 +1）
_AI_LOG_TEAM_CODES = {}     # 隐藏电极阵营 → "E1"/"E2"… 的对照表（只在本份日志内有效）
_AI_LOG_QUIT_REASON = "quit"   # 这次是怎么退出的：quit(点叉号) / esc(按 ESC) / test / error


def set_ai_log_quit_reason(reason):
    """
    记下"这次是怎么退出的"，最后写 Q 行时用它。

    以前不管点叉号还是按 ESC，Q 行的原因都固定写 "quit"，
    日志规范.md 里说的 "esc" 永远不会出现（检查报告 M9）。
    """
    global _AI_LOG_QUIT_REASON
    _AI_LOG_QUIT_REASON = reason


def get_ai_log_quit_reason():
    """取出这次运行的退出原因（Q 行的第 3 列）。"""
    return _AI_LOG_QUIT_REASON


def ai_log_elapsed():
    """返回"启动后经过了多少秒"（两位小数的文字，例 12.34）：AI 日志第二列用它。"""
    return "{:.2f}".format(
        (datetime.datetime.now() - _AI_LOG_START_DATETIME).total_seconds())


def ai_log(tag, *fields):
    """
    写一行 AI 日志：标签|经过秒数|字段…（字段之间也是竖线）。
    字段里的竖线和换行会被换成斜杠/空格，免得把一行拆错（格式表见 日志规范.md）。
    """
    global _AI_LOG_LINE_COUNT
    if _AI_LOG_FILE is None:
        return
    parts = [tag, ai_log_elapsed()]
    for field in fields:
        parts.append(str(field).replace("|", "/").replace("\n", " "))
    if _write_log_line(_AI_LOG_FILE, "|".join(parts) + "\n"):
        _AI_LOG_LINE_COUNT += 1


def ai_log_new_id():
    """给新建的方块发一个日志编号（1、2、3…，同一份日志里不重复）：日志里用它代替中文名。"""
    global _AI_LOG_BALL_ID
    _AI_LOG_BALL_ID += 1
    return _AI_LOG_BALL_ID


def ai_log_team_code(team):
    """
    把队伍值压成短代号：没队伍 = "-"，A/B/C/D 原样，隐藏电极阵营 = "E1"/"E2"…
    某个隐藏阵营第一次出现时，返回的代号后面会附上原始字符串（方便 AI 对上号），之后只给代号。
    """
    if team is None:
        return "-"
    if team in config.TEAM_COLORS:
        return str(team)
    code = _AI_LOG_TEAM_CODES.get(team)
    if code is None:
        code = "E" + str(len(_AI_LOG_TEAM_CODES) + 1)
        _AI_LOG_TEAM_CODES[team] = code
        return code + "(" + str(team) + ")"
    return code


def ai_log_number(value):
    """
    血量/伤害在 AI 日志里的写法：整数就不带小数点，有小数就保留一位。

    为什么允许小数：冰-减速会把攻击力打折（10 × 0.8 = 8.0）、充能加成是 +2.0，
    所以生命值确实会出现小数。日志如果强行四舍五入成整数，
    "每次变化"和"当前血量"会各自取整、累加起来对不上（检查报告 M12）。
    用户已确认：**血量保持小数**，日志跟着写小数，文档也改成允许一位小数。
    """
    text = "{:.1f}".format(float(value))
    if text.endswith(".0"):
        text = text[:-2]
    return text


def ai_log_signed_number(value):
    """带正负号的版本（D 行的"变化量"用）：+9 / -9.6 / +0.5 这样。"""
    text = "{:+.1f}".format(float(value))
    if text.endswith(".0"):
        text = text[:-2]
    return text


def ai_log_ball_changes(snapshot, balls):
    """
    对比"走这一步物理之前"（snapshot）和"之后"（balls），写出这一步里发生的变化：
    D = 生命变化、S = 状态增减、Z = 尺寸变化、T = 队伍变化、K = 被消灭。

    用"前后对比"而不是在每个扣血的地方各写一行：碰撞、冰冻、烧伤、电球、解冻、
    以后新增的任何机制都能自动记下来，一处也不用改（和人类可读日志同一个道理）。
    """
    if _AI_LOG_FILE is None:
        return
    for ball in balls:
        before = snapshot.get(id(ball))
        if before is None:
            continue                        # 这一步里刚出生的方块：B 行已经记过它了
        _, hp_before, statuses_before, size_before, team_before = before
        ball_id = ball.get("log_id", 0)
        # 生命有变化才写 D 行。血量允许小数，所以用"变化量 ≥ 0.05"判断
        # （比这更小的变化写出来会是 "-0"，没有意义）。
        hp_delta = ball["hp"] - hp_before
        if abs(hp_delta) >= 0.05:
            ai_log("D", ball_id, ai_log_signed_number(hp_delta),
                   ai_log_number(ball["hp"]) + "/" + ai_log_number(ball["max_hp"]))
        statuses_now = ball["statuses"]
        for status_id, info in statuses_now.items():
            if status_id not in statuses_before:
                time_left = info.get("time_left")
                # 按层数算、不限时的状态（比如烧伤）time_left 是个极大的数：这种就不写秒数
                if time_left is not None and 0 < time_left < 999999:
                    ai_log("S", ball_id, "+", status_id, "{:.2f}".format(time_left))
                else:
                    ai_log("S", ball_id, "+", status_id)
        for status_id in statuses_before:
            if status_id not in statuses_now:
                ai_log("S", ball_id, "-", status_id)
        if ball["hitbox_size"] != size_before:
            ai_log("Z", ball_id, "{:.0f}".format(ball["hitbox_size"]))
        if ball["team"] != team_before:
            ai_log("T", ball_id, ai_log_team_code(ball["team"]))
    # 被消灭：快照里有、现在的名单里没有，并且生命已经 ≤ 0。
    # 生命还 > 0 就消失的是被"回收"（走 R 行）或整局"重置"（走 RESET 行），都不算战死。
    live_ids = {id(ball) for ball in balls}
    for ball_key, (ball, _, _, _, _) in snapshot.items():
        if ball_key not in live_ids and ball["hp"] <= 0:
            ai_log("K", ball.get("log_id", 0))


def ai_log_state_statuses(ball):
    """
    把方块当前带的状态压成一个字段（Y 行 B 子行用）：
    状态id:剩余秒，多个状态用英文逗号隔开，没有状态写 "-"。

    不限时的状态（比如烧伤，time_left 是个极大的数）写 "inf"。
    状态自己的参数（烧伤等级、冰冻被撞次数等）单独写在"状态参数"字段里。
    """
    parts = []
    for status_id, info in ball.get("statuses", {}).items():
        time_left = info.get("time_left")
        if time_left is None:
            item = str(status_id)
        elif time_left >= 999999:
            item = str(status_id) + ":inf"
        else:
            item = "{}:{:.2f}".format(status_id, time_left)
        parts.append(item)
    return ",".join(parts) if parts else "-"


def ai_log_state_status_params(ball):
    """
    把每个状态自己的参数压成一个字段（Y 行 B 子行用）：
    状态id:参数名=值;参数名=值，多个状态用英文逗号隔开，没有参数写 "-"。

    例：烧伤是 `burn:level=5;stacks=4;tick_timer=0.8`，
    冰冻是 `frozen:orig_speed=120;thaw_damage=23.4;freeze_hit_count=1`。
    只写数字/文字这类简单值；参数里的逗号/分号/冒号换成斜杠，免得把字段拆错。
    """
    parts = []
    for status_id, info in ball.get("statuses", {}).items():
        params = info.get("params") or {}
        sub_parts = []
        for key in sorted(params):
            value = params[key]
            if isinstance(value, bool):
                text = "1" if value else "0"
            elif isinstance(value, (int, float)):
                text = ai_log_number(value)
            elif isinstance(value, str):
                text = value.replace(",", "/").replace(";", "/").replace(":", "/")
            else:
                continue                # 复杂结构（字典/列表/方块对象）不写进快照
            sub_parts.append("{}={}".format(key, text))
        if sub_parts:
            parts.append("{}:{}".format(status_id, ";".join(sub_parts)))
    return ",".join(parts) if parts else "-"


def ai_log_state_skill_timers(ball):
    """
    把"等待触发"技能的计时器压成一个字段：技能名#条件序号:剩余秒，多个用逗号隔开。
    键是 (技能名, 触发条件序号) 元组（见 球["skill_timers"]），没有计时器写 "-"。
    """
    parts = []
    for key, seconds in ball.get("skill_timers", {}).items():
        if isinstance(key, tuple):
            name = key[0] if len(key) > 0 else "?"
            index = key[1] if len(key) > 1 else 0
            label = "{}#{}".format(name, index)
        else:
            label = str(key)
        parts.append("{}:{:.2f}".format(label, seconds))
    return ",".join(parts) if parts else "-"


def ai_log_state_pending(ball):
    """
    把"冻住期间欠下的账"压成一个字段：
    effects=效果1+效果2,heal=欠下的回血,full=欠下的充满次数,skills=技能>目标编号+…
    平时全是空的/0（写 "-" 占位），只在方块被冻住期间才会有内容。
    """
    effect_text = "+".join(str(name) for name in ball.get("pending_effects", [])) or "-"
    skill_parts = []
    for entry in ball.get("pending_skills", []):
        try:
            skill_id, target = entry
        except (TypeError, ValueError):
            continue
        skill_parts.append("{}>{}".format(
            skill_id, target.get("log_id", 0) if hasattr(target, "get") else 0))
    return "effects={},heal={},full={},skills={}".format(
        effect_text,
        ai_log_number(ball.get("pending_heal_hp", 0.0)),
        ball.get("pending_full_count", 0),
        "+".join(skill_parts) if skill_parts else "-")


def ai_log_state_timers(ball):
    """
    把各种冷却/概率进度压成一个字段（Y 行 B 子行用）：
    recv=收到充能球的冷却, target=被充能球锁定的冷却, yellow=黄球充能成功概率,
    idle=距离上次成功充能的秒数, sprint=长大分裂的冲刺速度,
    heat=电球连发惩罚（可能有多条，用 + 连接）。
    """
    heat_text = "+".join("{:.2f}".format(t) for t in ball.get("electric_heat", [])) or "-"
    return ("recv={:.2f},target={:.2f},yellow={:.2f},idle={:.2f},"
            "sprint={:.2f},heat={}").format(
        ball.get("charge_recv_cooldown", 0.0),
        ball.get("charge_target_cooldown", 0.0),
        ball.get("yellow_charge_chance", 1.0),
        ball.get("yellow_charge_idle", 0.0),
        ball.get("speed_bonus_left", 0.0),
        heat_text)


def ai_log_state_connections(ball, log_id_by_object):
    """
    把"连接距离"压成一个字段：对方方块编号:距离，多个用逗号隔开，没有连接写 "-"。
    距离 = 中间至少要经过几根绳子（1 = 直接相连），见 球["connection_distances"]。
    log_id_by_object = {id(方块): 日志编号}，由调用方先建好，避免每个方块重算一遍。
    """
    parts = []
    for other_key, distance in ball.get("connection_distances", {}).items():
        other_id = log_id_by_object.get(other_key)
        if other_id is None:
            continue
        parts.append("{}:{}".format(other_id, distance))
    parts.sort()
    return ",".join(parts) if parts else "-"


def ai_log_runtime_state(phase, paused, frame_total, physics_total,
                         battle_timer, victory_countdown, accum_time, fixed_dt,
                         balls, ropes, fire_zones, charge_balls, electric_balls):
    """
    写一组 Y 行：这一刻的**完整运行状态**（不是"发生了什么"，而是"此刻是什么样"）。

    和 D/S/K 那些"事件行"互补：事件行告诉你"哪一刻掉了血"，
    Y 行告诉你"那一刻前后，每个方块在哪、多快、剩多少血、身上有什么状态"。
    一行只写一个对象，子类型在第三列：G=整局、B=方块、R=绳子、F=火焰区、
    C=充能球、E=电球（每个字段的完整约定见 日志规范.md 的 2.4 节）。

    什么时候写由调用方决定（开局/重置/暂停/结束各写一次，运行中每
    config.AI_LOG_STATE_SECONDS 秒写一次）；这里只负责"把此刻的样子写出来"。
    没开 AI 日志（_AI_LOG_FILE 为 None）时是空动作。
    """
    if _AI_LOG_FILE is None:
        return
    # 先建"方块对象 id → 日志编号"的对照表：连接距离、火焰区里的方块名单都要用它。
    log_id_by_object = {id(ball): ball.get("log_id", 0) for ball in balls}
    # 势力数算法和结局判定一致：每个还有成员的队伍算 1 个，每个没队伍的方块算 1 个。
    alive_teams = {ball.get("team") for ball in balls if ball.get("team") is not None}
    lone_ball_count = sum(1 for ball in balls if ball.get("team") is None)
    side_count = len(alive_teams) + lone_ball_count

    # G 子行：整局状态
    ai_log("Y", "G", phase, 1 if paused else 0, frame_total, physics_total,
           "{:.2f}".format(battle_timer),
           "-" if victory_countdown is None or victory_countdown < 0
           else "{:.2f}".format(victory_countdown),
           side_count, len(balls), len(ropes), len(fire_zones),
           len(charge_balls), len(electric_balls),
           "{:.4f}".format(accum_time), "{:.4f}".format(fixed_dt))

    # B 子行：每个方块一行
    for ball in balls:
        ball_id = ball.get("log_id", 0)
        ai_log("Y", "B", ball_id, ball.get("id", "-"),
               ai_log_team_code(ball.get("team")),
               ai_log_number(ball["hp"]) + "/" + ai_log_number(ball["max_hp"]),
               ai_log_number(ball["attack"]),
               ai_log_number(ball["speed"]),
               "{:.1f},{:.1f}".format(ball["vx"], ball["vy"]),
               "{:.0f},{:.0f}".format(ball["x"], ball["y"]),
               "{:.0f}".format(ball["hitbox_size"]),
               ai_log_state_statuses(ball),
               ai_log_state_status_params(ball),
               "{}/{}".format(ball["charge_count"], ball["charge_max"]),
               ai_log_number(ball["shield"]),
               ball["flame_upgrade"], ball["grow_count"],
               ball["charge_dodge_times"],
               ai_log_state_timers(ball),
               ai_log_state_skill_timers(ball),
               ai_log_state_pending(ball),
               ai_log_state_connections(ball, log_id_by_object))

    # R 子行：每条绳子一行
    for rope in ropes:
        ai_log("Y", "R", rope.get("id", "-"),
               rope["ball_a"].get("log_id", 0),
               rope["ball_b"].get("log_id", 0),
               "{:.2f}".format(rope["length"]),
               "{:.2f}".format(rope.get("default_length", 0.0)),
               "{:.2f}".format(rope.get("max_length", 0.0)),
               rope.get("will_break", 0))

    # F 子行：每个火焰区一行
    for zone in fire_zones:
        inside_ids = []
        for inside_key in zone.get("inside_ids", set()):
            inside_id = log_id_by_object.get(inside_key)
            if inside_id is not None:
                inside_ids.append(str(inside_id))
        inside_ids.sort()
        ai_log("Y", "F", ai_log_team_code(zone.get("team")),
               "{:.0f},{:.0f}".format(zone["x"], zone["y"]),
               "{:.1f}".format(zone["radius"]),
               "{:.2f}".format(zone["time_left"]),
               ",".join(inside_ids) if inside_ids else "-")

    # C 子行：每颗正在飞的充能球一行
    for charge_ball in charge_balls:
        path = charge_ball.get("path", [])
        from_id = path[0].get("log_id", 0) if path else 0
        to_id = path[-1].get("log_id", 0) if path else 0
        ai_log("Y", "C", from_id, to_id,
               len(path) - 1 if path else 0,
               charge_ball.get("hop", 0),
               "{:.2f}".format(charge_ball.get("progress", 0.0)),
               1 if charge_ball.get("pass_charge_used") else 0)

    # E 子行：每颗正在飞的电球一行
    for electric_ball in electric_balls:
        shooter = electric_ball.get("shooter")
        target = electric_ball.get("target")
        ai_log("Y", "E", ai_log_team_code(electric_ball.get("team")),
               shooter.get("log_id", 0) if shooter is not None else 0,
               "{:.0f},{:.0f}".format(electric_ball["x"], electric_ball["y"]),
               target.get("log_id", 0) if target is not None else 0,
               ai_log_number(electric_ball.get("damage", 0)),
               ai_log_number(electric_ball.get("speed", 0)),
               "{:.2f}".format(electric_ball.get("homing_left", 0.0)))


def ai_log_exception(exc_type, exc_value, exc_traceback, where):
    """
    把报错压成 AI 日志行：! 行 = 位置+类型+消息+出错的文件行，后面跟若干 + 行 = traceback 原文。
    不做任何中文解释 —— 报错原文本身就是 AI 最需要的东西。
    """
    if _AI_LOG_FILE is None:
        return
    try:
        text = "".join(traceback.format_exception(exc_type, exc_value, exc_traceback))
    except Exception:
        text = "（拿不到报错原文）"
    lines = text.rstrip().splitlines()
    # traceback 是从外往里排的，最后一个 "File ..." 行就是真正出错的位置
    place = ""
    for line in lines:
        if line.strip().startswith("File "):
            place = line.strip()
    ai_log("!", where, getattr(exc_type, "__name__", str(exc_type)), exc_value, place)
    for line in lines:
        ai_log("+", line.strip())


def start_ai_log():
    """
    开始写 AI 日志（程序一启动就调用，越早越好——连启动阶段出的问题也能记下来）。
    顺序：建文件夹（config.AI_LOG_DIR_NAME，默认和人类可读日志共用 logs）→
          用启动时间起名（.ailog）→ 数一遍 .ailog 个数、超过上限就删最旧的 → 写 H 行。
    返回日志文件路径；没开日志或建不起来时返回空文字（之后所有记录动作自动跳过）。
    """
    global _AI_LOG_FILE, _AI_LOG_PATH, _AI_LOG_LINE_COUNT
    try:
        if not config.AI_LOG_ENABLED:
            return ""                   # 用户把 AI 日志关掉了：什么都不做（连文件夹都不建）
        dir_name = config.AI_LOG_DIR_NAME
        max_files = config.AI_LOG_MAX_FILES
    except AttributeError as error:
        # config.py 的"AI 运行日志设置"被删掉了某一行：给一句中文提示，
        # 而不是在启动阶段抛出一堆看不懂的报错
        print("警告：config.py 里的\"AI 运行日志设置\"不完整（{}），本次运行不会记录 AI 日志。".format(error))
        return ""
    folder = os.path.join(os.path.dirname(os.path.abspath(__file__)), dir_name)
    try:
        os.makedirs(folder, exist_ok=True)
        file_name = _make_log_file_name(_AI_LOG_START_DATETIME, folder, ".ailog")
        _AI_LOG_PATH = os.path.join(folder, file_name)
        _AI_LOG_FILE = open(_AI_LOG_PATH, "w", encoding="utf-8")   # UTF-8：中文方块名不会乱码
    except Exception as error:
        print("警告：无法创建 AI 运行日志（{}），本次运行不会记录。".format(error))
        _AI_LOG_FILE = None
        _AI_LOG_PATH = ""
        return ""
    _AI_LOG_LINE_COUNT = 0
    # H 行（表头，唯一一行不写"经过秒数"的）：格式版本|启动时间|Python|pygame|运行模式
    # 版本 2：在 v1 的事件行之外新增 Y 行（完整运行状态快照），事件行的读法完全不变。
    header = "H|2|{}|{}|{}|{}".format(
        _AI_LOG_START_DATETIME.strftime("%Y-%m-%dT%H:%M:%S.%f")[:-3],
        sys.version.split()[0], pygame.version.ver,
        "selftest" if IS_SELF_TEST else "run")
    if _write_log_line(_AI_LOG_FILE, header + "\n"):
        _AI_LOG_LINE_COUNT += 1
    # 清理旧 AI 日志：只数、只删 .ailog（被禁用的人类可读日志 .log 一根手指都不碰）
    deleted = _clean_old_logs(folder, max_files, file_name, ".ailog")
    if deleted:
        ai_log("E", "CLEAN", len(deleted), ",".join(deleted))
    return _AI_LOG_PATH


def finish_ai_log(reason, frames=None, fps=None, seconds=None):
    """
    收尾：写最后一行 Q（退出原因 + 画面帧数 + 平均帧率 + 运行秒数），然后关闭文件。
    程序正常退出、自测跑完、出错退出都走这里（出错时后三个数字给不出，就写 "-"）。
    """
    global _AI_LOG_FILE
    if _AI_LOG_FILE is None:
        return
    ai_log("Q", reason,
           "-" if frames is None else frames,
           "-" if fps is None else "{:.1f}".format(fps),
           "-" if seconds is None else "{:.1f}".format(seconds))
    try:
        _AI_LOG_FILE.close()
    except Exception:
        pass
    _AI_LOG_FILE = None                 # 关掉后所有记录动作自动跳过


def _ai_log_uncaught_exception(exc_type, exc_value, exc_traceback):
    """
    程序在最外层崩掉（错误没有被任何地方接住）时：先写 AI 日志，再走人类可读日志那套处理
    （那套在禁用状态下只负责把错误交回 Python 原本的报错流程，用户看到的行为不变）。
    安装方式见本段最后一行。
    """
    if _AI_LOG_FILE is not None:
        ai_log_exception(exc_type, exc_value, exc_traceback, "uncaught")
        finish_ai_log("error")
    _log_uncaught_exception(exc_type, exc_value, exc_traceback)


# 程序一启动就开始写 AI 日志（模块加载时执行，比 main() 还早），并接住"没人接住的错误"
start_ai_log()
sys.excepthook = _ai_log_uncaught_exception


# ---------- 作战记录（把一场战斗写成人类可读的 .md 文件） ----------
# 战斗开始后，面板正中间出现"记录本次作战"按钮，按一下会发生三件事：
#   1. **还原**：把"从比赛开始到现在"发生过的事，按时间顺序一次性写进一个新的 .md 文件
#      （这些事从比赛一开始就攒在内存里，所以按下按钮之前的战斗也不会漏）；
#   2. **实时**：之后每发生一件事就立刻追加到同一个文件里（每行立刻存盘）；
#   3. **标记**：按钮同时变成"标记当前时刻"，每按一次就在当时的位置插入"第 x 次标记"，
#      按钮旁边弹出几秒钟"已经完成标记"（按钮本身不消失）。
# 文件放在游戏文件夹的"作战记录"文件夹里，文件名 = 按下的时间（精确到分钟，
# 例如 2026-10-16_23-45.md）；同一分钟记第二场会自动变成 ..._2.md，不会覆盖。
#
# 记录的内容（都是人一眼能读懂的中文句子）：
#   · 参战方块和它们各自的初始属性（生命、攻击、速度、质量、碰撞箱、位置、技能）；
#   · 方块之间的碰撞、生命变化及其原因（被谁撞的、烧伤发作、解冻代价、电球击中……）；
#   · 方块触发技能（冰冻、烧伤、充能球、充满回血、电球、烈焰升级……）；
#   · 方块的死亡与生成；其他物品（火焰区、充能球、电球）的生成与消失；
#   · 绳子的连接与断开；结局。
#
# 三条设计（和两套日志一样，记东西绝不能把游戏搞崩）：
#   · 事件先攒在内存里，没按按钮也不会丢；按了按钮才建文件，先补写旧的、再实时追加；
#   · 每写一行立刻存盘，程序崩了也留得住；
#   · 所有写文件动作都包在 try 里，写失败只是"这次没记上"，不影响游戏。

_BR_STARTED_DATETIME = None   # 本场战斗开始的时间（None = 现在没有在打）
_BR_CLOCK = 0.0               # 比赛计时（秒，暂停时不走）：由主循环每帧推进，事件行用它当时间戳
_BR_LINES = []                # 还没写进文件的记录行（按时间顺序，按了按钮就补写出去）
_BR_ROSTER = []               # 参战方块的初始属性快照（比赛开始时抓一份）
_BR_ACTIVE = False            # True = 玩家已按下"记录本次作战"，正在实时写文件
_BR_FILE = None               # 记录文件对象
_BR_PATH = ""                 # 记录文件完整路径
_BR_MARK_COUNT = 0            # 已经标记了几次


def _br_number(value):
    """数字写法：整数就不带小数点，有小数就保留一位（记录里好看、好读）。"""
    if abs(value - round(value)) < 0.05:
        return "{:.0f}".format(value)
    return "{:.1f}".format(value)


def battle_record_is_active():
    """玩家是否已经按下"记录本次作战"（True = 按钮现在显示"标记当前时刻"）。"""
    return _BR_ACTIVE


def battle_record_has_battle():
    """现在有没有一场"正在记录"的战斗（True = 面板上该出现那个按钮）。"""
    return _BR_STARTED_DATETIME is not None


def battle_record_tick(dt):
    """比赛计时往前走一点（主循环每帧调用；暂停时主循环不会调它）。"""
    global _BR_CLOCK
    if _BR_STARTED_DATETIME is not None:
        _BR_CLOCK += dt


def battle_record_event(text):
    """
    记一条作战记录（人类可读的中文句子，自动盖上比赛时间戳）。

    参数：text —— 这一行写什么（例："普通方块A1 撞上 普通方块B1"）
    没在战斗 / 还没开始记录时只会攒在内存里；已经开始记录时会立刻写进文件。
    """
    if _BR_STARTED_DATETIME is None:
        return                          # 现在没在打仗：不记
    line = "- `{}` {}".format(format_battle_time(_BR_CLOCK), text)
    # 已经开始记录：直接写文件；万一写失败（磁盘满等）就退回去攒在内存里
    if (_BR_ACTIVE and _BR_FILE is not None
            and _write_log_line(_BR_FILE, line + "\n")):
        return
    _BR_LINES.append(line)


def battle_record_hp(ball, hp_before, reason):
    """
    记一条"生命变化"（正数是回血、负数是掉血），并写明原因。

    参数：ball      —— 发生变化的方块
          hp_before —— 变化之前的生命值（调用处要先存一份）
          reason    —— 变化原因（中文，例："被普通方块B1撞中"）
    """
    if _BR_STARTED_DATETIME is None:
        return
    delta = ball["hp"] - hp_before
    if abs(delta) < 0.05:
        return                          # 生命值没真的变（或者变化小到看不见）：不记
    sign = "+" if delta > 0 else "-"
    battle_record_event("{} 生命 {}{}（现在 {}/{}），原因：{}".format(
        ball["display_name"], sign, _br_number(abs(delta)),
        _br_number(ball["hp"]), _br_number(ball["max_hp"]), reason))


def battle_record_team_text(ball):
    """把一个方块的队伍写成中文（例："A 队" / "无阵营" / "隐藏电极阵营（电极A电极阵营）"）。"""
    team = ball["team"]
    if team is None:
        return "无阵营"
    if team in config.TEAM_COLORS:
        return "{} 队".format(team)
    return "隐藏电极阵营（{}）".format(
        ball.get("electrode_faction_name") or team)


# ---------- 伤害元数据（伤害类型 / 伤害子类型 / 伤害区分 / 伤害来源） ----------
# 一次掉血除了"掉多少"，还要带这几项说明，后面写技能、判断"掉血时触发"都用它们：
#   · 伤害类型：普通 / 火焰 / 冰冻 / 雷电。不写默认"普通"。
#   · 伤害子类型：碰撞（叠加在攻击类上，可以和普通/火焰/冰冻/雷电同时存在）。
#       不写 = 没有子类型。
#       只有"攻击"类伤害才分类型、子类型；失去生命 / 生命减少固定按普通伤害算。
#   · 伤害区分：攻击 / 失去生命 / 生命减少。不写默认"攻击"。
#   · 伤害来源：方块 / 其他伤害。不写默认"方块"。
#       "其他伤害"指 buff、状态、召唤物这类不是方块直接打出来的掉血。
# 规则说明见 机制约定/战斗与状态.md 的“伤害分类”“伤害类型”两节。
DAMAGE_TYPE_NORMAL = "普通"
DAMAGE_TYPE_FIRE = "火焰"
DAMAGE_TYPE_ICE = "冰冻"
DAMAGE_TYPE_LIGHTNING = "雷电"
DAMAGE_TYPES = (DAMAGE_TYPE_NORMAL, DAMAGE_TYPE_FIRE,
                DAMAGE_TYPE_ICE, DAMAGE_TYPE_LIGHTNING)
# 伤害子类型：目前只有“碰撞”（方块撞方块打出的伤害都带它）。
DAMAGE_SUBTYPE_COLLISION = "碰撞"
DAMAGE_SUBTYPES = (DAMAGE_SUBTYPE_COLLISION,)

DAMAGE_KIND_ATTACK = "攻击"
DAMAGE_KIND_LOSE_LIFE = "失去生命"
DAMAGE_KIND_REDUCE_LIFE = "生命减少"
DAMAGE_KINDS = (DAMAGE_KIND_ATTACK, DAMAGE_KIND_LOSE_LIFE,
                DAMAGE_KIND_REDUCE_LIFE)

DAMAGE_SOURCE_BLOCK = "方块"
DAMAGE_SOURCE_OTHER = "其他伤害"
DAMAGE_SOURCES = (DAMAGE_SOURCE_BLOCK, DAMAGE_SOURCE_OTHER)

# 配置文件和效果参数里允许的写法（英文裸写、中文引号都行）→ 程序内部的正式值。
DAMAGE_TYPE_ALIASES = {
    "normal": DAMAGE_TYPE_NORMAL, "普通": DAMAGE_TYPE_NORMAL,
    "普通伤害": DAMAGE_TYPE_NORMAL,
    "fire": DAMAGE_TYPE_FIRE, "火焰": DAMAGE_TYPE_FIRE,
    "火焰伤害": DAMAGE_TYPE_FIRE,
    "ice": DAMAGE_TYPE_ICE, "freeze": DAMAGE_TYPE_ICE,
    "冰冻": DAMAGE_TYPE_ICE, "冰冻伤害": DAMAGE_TYPE_ICE,
    "lightning": DAMAGE_TYPE_LIGHTNING, "electric": DAMAGE_TYPE_LIGHTNING,
    "雷电": DAMAGE_TYPE_LIGHTNING, "雷电伤害": DAMAGE_TYPE_LIGHTNING,
}
DAMAGE_KIND_ALIASES = {
    "attack": DAMAGE_KIND_ATTACK, "攻击": DAMAGE_KIND_ATTACK,
    "lose_life": DAMAGE_KIND_LOSE_LIFE, "life_loss": DAMAGE_KIND_LOSE_LIFE,
    "失去生命": DAMAGE_KIND_LOSE_LIFE,
    "life_reduce": DAMAGE_KIND_REDUCE_LIFE,
    "reduce_life": DAMAGE_KIND_REDUCE_LIFE,
    "life_reduced": DAMAGE_KIND_REDUCE_LIFE,
    "生命减少": DAMAGE_KIND_REDUCE_LIFE,
}
DAMAGE_SOURCE_ALIASES = {
    "block": DAMAGE_SOURCE_BLOCK, "方块": DAMAGE_SOURCE_BLOCK,
    "other": DAMAGE_SOURCE_OTHER, "其他": DAMAGE_SOURCE_OTHER,
    "其他伤害": DAMAGE_SOURCE_OTHER,
}
DAMAGE_SUBTYPE_ALIASES = {
    "collision": DAMAGE_SUBTYPE_COLLISION,
    "碰撞": DAMAGE_SUBTYPE_COLLISION,
    "碰撞伤害": DAMAGE_SUBTYPE_COLLISION,
}


def normalize_damage_type(value):
    """把伤害类型写法统一成正式值；没写或写错都退回“普通伤害”。"""
    if value is None or value == "":
        return DAMAGE_TYPE_NORMAL
    return DAMAGE_TYPE_ALIASES.get(str(value), DAMAGE_TYPE_NORMAL)


def normalize_damage_kind(value):
    """把伤害区分写法统一成正式值；没写或写错都退回“攻击”。"""
    if value is None or value == "":
        return DAMAGE_KIND_ATTACK
    return DAMAGE_KIND_ALIASES.get(str(value), DAMAGE_KIND_ATTACK)


def normalize_damage_source(value):
    """把伤害来源写法统一成正式值；没写或写错都退回“方块”。"""
    if value is None or value == "":
        return DAMAGE_SOURCE_BLOCK
    return DAMAGE_SOURCE_ALIASES.get(str(value), DAMAGE_SOURCE_BLOCK)


def normalize_damage_subtype(value):
    """把伤害子类型写法统一成正式值；没写或不认识都退回空串（没有子类型）。"""
    if value is None or value == "":
        return ""
    return DAMAGE_SUBTYPE_ALIASES.get(str(value), "")


def parse_skill_ids(raw):
    """
    把图鉴里的 "技能" 字段拆成技能 id 列表。

    参数：raw —— config.小球图鉴[方块id]["技能"] 的原始字符串，
                格式 "skill_1,skill_2"；空字符串表示没有技能。
    返回：技能 id 列表（去掉每一项前后的空格；空项会被忽略）。
    """
    if not isinstance(raw, str) or not raw.strip():
        return []
    return [part.strip() for part in raw.split(",") if part.strip()]


def block_skill_ids(block_or_id):
    """
    查一个方块（方块字典，或图鉴里的方块 id 字符串）拥有的技能 id 列表。

    方块字典优先读创建时缓存好的 skill_ids；旧数据没有这个键时，
    再从 球["数据"]["技能"] 或图鉴里现拆一份，保证永远以 "技能" 字段为准。
    """
    if isinstance(block_or_id, dict):
        cached = block_or_id.get("skill_ids")
        if cached is not None:
            return cached
        block_data = block_or_id.get("数据")
        if isinstance(block_data, dict):
            return parse_skill_ids(block_data.get("技能", ""))
        block_id = block_or_id.get("id")
    else:
        block_id = block_or_id
    block_data = config.小球图鉴.get(block_id, {})
    return parse_skill_ids(block_data.get("技能", ""))


def has_skill(block_or_id, skill_id):
    """这个方块有没有登记某个技能 id。所有技能效果都先经过这里判定。"""
    return skill_id in block_skill_ids(block_or_id)


# 新技能配置把参数放在“触发条件 / 效果”里；旧的主程序代码仍然按老键名读参数。
# 这张表负责把新结构里的中文参数名映射回旧键名，get_skill() 返回的是“合并后的视图”，
# 所以旧代码（skill["ice_slow_seconds"] 等）一行都不用改。
_SKILL_EFFECT_PARAM_ALIASES = {
    "冰冻": {"减速秒数": "ice_slow_seconds", "冰冻秒数": "freeze_seconds"},
    "延长冰冻": {"延长秒数": "freeze_extend"},
    "烧伤": {
        "目标等级": "collide_burn_level", "目标层数": "collide_burn_stacks",
        "自己等级": "self_burn_level", "自己层数": "self_burn_stacks",
    },
    "种火": {
        "进入等级": "enter_burn_level", "进入层数": "enter_burn_stacks",
        "贴图": "fire_zone_texture", "大小比例": "fire_zone_size_ratio",
        "持续时间": "fire_zone_duration",
        "撞墙半径倍数": "fire_zone_wall_radius_multiplier",
        "撞墙持续时间倍数": "fire_zone_wall_duration_multiplier",
    },
    "生成电极": {
        "半径": "radius", "阵营后缀": "faction_suffix",
        "正极方块": "positive_block", "负极方块": "negative_block",
    },
    "产生充能球": {
        "连锁概率": "trigger_chance", "额外蓝球概率": "indirect_chance",
        "黄球最远距离": "yellow_max_distance",
    },
    "闪避": {"概率": "chance", "最多次数": "max_times", "护盾": "shield"},
    "长大": {
        "概率": "chance", "每次尺寸": "amount", "次数": "times",
        "分裂冲刺速度": "child_speed_bonus", "冲刺衰减": "child_speed_decay",
    },
    "阵营增幅": {"触发数量": "milestone_count", "生命上限": "hp_bonus"},
    "充能": {
        "次数上限": "max_charge", "电荷": "pole_charge", "充满回血": "full_heal",
        "方块id": "block_id", "集团上限": "spawn_group_limit",
        "阵营上限": "spawn_faction_limit",
        "最多直接负极": "max_direct_negatives", "负电荷上限": "negative_neg_limit",
    },
    "充能加成": {"持续时间": "duration"},
    "电球": {
        "伤害": "damage", "速度": "speed", "追踪秒数": "homing_seconds",
        "半径": "radius", "连发惩罚秒数": "heat_seconds",
        "连发失败概率": "heat_fail_chance",
        "伤害类型": "damage_type", "伤害区分": "damage_kind",
        "伤害来源": "damage_source",
    },
    "伤害": {
        "伤害": "damage",
        "伤害类型": "damage_type", "伤害区分": "damage_kind",
        "伤害来源": "damage_source",
    },
}

# 有些旧参数其实属于“触发条件”（例如受击概率、产球后长大概率、阵营数量）。
_SKILL_TRIGGER_PARAM_ALIASES = {
    "受击": {"概率": "chance", "最多次数": "max_times"},
    "产球后": {"概率": "chance"},
    "阵营数量": {"数量": "milestone_count"},
}

# 通用技能只写“类型”时的默认参数（和 config 里内置技能的默认值保持一致）。
_SKILL_EFFECT_PARAM_DEFAULTS = {
    "冰冻": {"减速秒数": 5.0, "冰冻秒数": 3.0},
    "烧伤": {"目标等级": 2, "目标层数": 2, "自己等级": 0, "自己层数": 2},
    "种火": {
        "进入等级": 1, "进入层数": 0,
        "贴图": "effects/fire_zone.png",
        "大小比例": 0.8, "持续时间": 4.8,
        "撞墙半径倍数": 2.5, "撞墙持续时间倍数": 1.5,
    },
    "伤害": {
        "伤害类型": DAMAGE_TYPE_NORMAL,
        "伤害区分": DAMAGE_KIND_ATTACK,
        "伤害来源": DAMAGE_SOURCE_BLOCK,
    },
    "电球": {
        "伤害类型": DAMAGE_TYPE_NORMAL,
        "伤害区分": DAMAGE_KIND_ATTACK,
        "伤害来源": DAMAGE_SOURCE_BLOCK,
    },
}

_SKILL_VIEW_CACHE = {}


def _as_skill_entries(value):
    """把“触发条件/效果/特殊效果”统一成列表：允许只写一个字典，也允许写列表。"""
    if isinstance(value, dict):
        return [value]
    if isinstance(value, list):
        return value
    return []


def _skill_view(skill_id):
    """
    把 config.SKILL_DEFS[skill_id] 转成“旧代码能直接读”的扁平视图：

        · 原有键（display_name / description / polarity / 触发条件 / 效果 ...）全部保留；
        · 把「效果」里每个参数按 _SKILL_EFFECT_PARAM_ALIASES 映射成旧键名；
        · 把「触发条件」里“等待”的时间映射成旧键名 interval。
    这样设置文件可以只写新结构，旧战斗代码仍然照常工作。
    """
    source = config.SKILL_DEFS.get(skill_id)
    if not isinstance(source, dict):
        return source
    cached = _SKILL_VIEW_CACHE.get(skill_id)
    if cached is not None and cached[0] is source:
        return cached[1]
    view = dict(source)
    triggers = _as_skill_entries(source.get("触发条件"))
    if triggers:
        for trigger in triggers:
            if not isinstance(trigger, dict):
                continue
            params = trigger.get("参数", {})
            if not isinstance(params, dict):
                continue
            if trigger.get("类型") == "等待" and "时间" in params:
                view["interval"] = params["时间"]
            for source_key, legacy_key in _SKILL_TRIGGER_PARAM_ALIASES.get(
                    trigger.get("类型"), {}).items():
                if source_key in params:
                    view[legacy_key] = params[source_key]
    effects = _as_skill_entries(source.get("效果"))
    if effects:
        for effect in effects:
            if not isinstance(effect, dict):
                continue
            effect_type = effect.get("类型")
            params = effect.get("参数", {})
            if not isinstance(params, dict):
                continue
            defaults = _SKILL_EFFECT_PARAM_DEFAULTS.get(effect_type, {})
            for source_key, legacy_key in _SKILL_EFFECT_PARAM_ALIASES.get(
                    effect_type, {}).items():
                if source_key in params:
                    view[legacy_key] = params[source_key]
                elif source_key in defaults:
                    view[legacy_key] = defaults[source_key]
    _SKILL_VIEW_CACHE[skill_id] = (source, view)
    return view


def get_skill(block_or_id, skill_id):
    """
    取出这个方块某个技能的完整配置（config.SKILL_DEFS[skill_id] 的扁平视图）。
    没有这个技能时返回 None；有技能但图鉴里没登记时也返回 None（启动校验会提前拦住）。
    """
    if not has_skill(block_or_id, skill_id):
        return None
    return _skill_view(skill_id)


def get_skill_param(block_or_id, skill_id, key, default=None):
    """取某个技能的一项参数；方块没有这个技能时返回 default。"""
    skill = get_skill(block_or_id, skill_id)
    if skill is None:
        return default
    return skill.get(key, default)


def parse_effect_ids(raw):
    """把图鉴里的 "特殊效果" 字段拆成效果 id 列表（格式和 "技能" 一样）。"""
    return parse_skill_ids(raw)


def block_effect_ids(block_or_id):
    """
    查一个方块（方块字典，或图鉴里的方块 id 字符串）拥有的特殊效果 id 列表。

    方块字典优先读创建时缓存好的 effect_ids；旧数据没有这个键时，
    再从 球["数据"]["特殊效果"] 或图鉴里现拆一份，保证永远以 "特殊效果" 字段为准。
    """
    if isinstance(block_or_id, dict):
        cached = block_or_id.get("effect_ids")
        if cached is not None:
            return cached
        block_data = block_or_id.get("数据")
        if isinstance(block_data, dict):
            return parse_effect_ids(block_data.get("特殊效果", ""))
        block_id = block_or_id.get("id")
    else:
        block_id = block_or_id
    block_data = config.小球图鉴.get(block_id, {})
    return parse_effect_ids(block_data.get("特殊效果", ""))


def has_effect(block_or_id, effect_id):
    """这个方块有没有登记某个特殊效果 id。被动免疫等效果都先经过这里判定。"""
    return effect_id in block_effect_ids(block_or_id)


def get_effect(block_or_id, effect_id):
    """
    取出这个方块某个特殊效果的完整配置（config.EFFECT_DEFS[effect_id]）。
    没有这个效果时返回 None；有但图鉴里没登记时也返回 None（启动校验会提前拦住）。
    """
    if not has_effect(block_or_id, effect_id):
        return None
    return config.EFFECT_DEFS.get(effect_id)


def get_effect_param(block_or_id, effect_id, key, default=None):
    """取某个特殊效果的一项参数；方块没有这个效果时返回 default。"""
    effect = get_effect(block_or_id, effect_id)
    if effect is None:
        return default
    return effect.get(key, default)


# ---------- tag（标签） ----------
# tag 只回答“带不带某个标记”，本身不产生战斗效果。合并规则集中在下面几个函数里，
# 以后按 tag 检索的技能只调用 has_tag / find_balls_with_tag，不要再各写一套合并逻辑。
# 触发条件用独立的 ttag：ttag 只进 skill_tags（技能汇总），不进 block_tags（方块汇总），
# 这样“带某某 tag 才触发”的条件可以被技能查到，又不会把标记误传给方块。

def _skill_tag_sources(skill, include_trigger):
    """
    列出一个技能里所有 tag 来源。

    include_trigger=True  —— 技能汇总用，包含触发条件的 ttag；
    include_trigger=False —— 方块汇总用，不包含 ttag。
    """
    sources = [skill.get("tag")]
    for effect in _as_skill_entries(skill.get("效果")):
        sources.append(effect.get("tag") if isinstance(effect, dict) else None)
    for special in _as_skill_entries(skill.get("特殊效果")):
        sources.append(special.get("tag") if isinstance(special, dict) else None)
    if include_trigger:
        for trigger in _as_skill_entries(skill.get("触发条件")):
            sources.append(tag_system.section_trigger_tags(trigger))
    return sources


def skill_tags(skill_id):
    """
    一个技能自动获得的全部 tag：
        技能自己的额外 tag + 它所有“效果”的 tag + 它所有“特殊效果”的 tag
        + 它所有触发条件的 ttag（特殊添加途径）。
    """
    skill = config.SKILL_DEFS.get(skill_id)
    if not isinstance(skill, dict):
        return ()
    return tag_system.merge_tags(*_skill_tag_sources(skill, True))


def _skill_tags_for_block(skill_id):
    """
    方块从技能身上继承的 tag：和 skill_tags 一样，但**不含触发条件的 ttag**。
    触发条件的 ttag 只加到技能自己身上，不传给方块。
    """
    skill = config.SKILL_DEFS.get(skill_id)
    if not isinstance(skill, dict):
        return ()
    return tag_system.merge_tags(*_skill_tag_sources(skill, False))


def special_effect_tags(effect_id):
    """一个特殊效果（config.EFFECT_DEFS 里的）自己的 tag。"""
    return tag_system.section_tags(config.EFFECT_DEFS.get(effect_id))


def block_tags(block_or_id):
    """
    一个方块实际带有的全部 tag：
        方块额外 tag + 它所有技能的 tag（不含触发条件的 ttag）+ 它所有特殊效果的 tag。
    传方块字典时优先用创建时缓存好的 tags；传图鉴 id 时按图鉴现算。
    """
    if isinstance(block_or_id, dict):
        cached = block_or_id.get("tags")
        if cached is not None:
            return cached
        block_data = block_or_id.get("数据")
        if not isinstance(block_data, dict):
            block_data = {}
        skill_ids = block_skill_ids(block_or_id)
        effect_ids = block_effect_ids(block_or_id)
    else:
        block_data = config.小球图鉴.get(block_or_id, {})
        if not isinstance(block_data, dict):
            block_data = {}
        skill_ids = parse_skill_ids(block_data.get("技能", ""))
        effect_ids = parse_effect_ids(block_data.get("特殊效果", ""))
    sources = [block_data.get("tag")]
    for skill_id in skill_ids:
        sources.append(_skill_tags_for_block(skill_id))
    for effect_id in effect_ids:
        sources.append(special_effect_tags(effect_id))
    return tag_system.merge_tags(*sources)


def has_tag(block_or_id, tag):
    """这个方块带不带指定 tag。以后“按 tag 检索”的技能都先经过这里。"""
    return tag in block_tags(block_or_id)


def find_balls_with_tag(balls, tag):
    """从一组方块里挑出带指定 tag 的，按原来的顺序返回。"""
    return [ball for ball in balls if has_tag(ball, tag)]


# ---------- 特殊效果模板 ----------
# 模板 = 一套共用实现、只靠 config.py 的 EFFECT_DEFS 填参数就能新增的特殊效果。
# 具体效果在 EFFECT_DEFS 里写 "template": 模板id，再把该模板要求的字段填齐；
# 只用模板的效果不用再进 IMPLEMENTED_EFFECT_IDS（模板本身在下面这张表登记）。
EFFECT_TEMPLATE_DAMAGE_REDUCTION = "damage_reduction"
EFFECT_TEMPLATES = {
    # 【免疫】受到的 xx（最终）伤害降至 yy 倍
    EFFECT_TEMPLATE_DAMAGE_REDUCTION: {
        "display_name": "免疫",  # 模板中文名（报错信息、说明文档里用）
        "fields": ("damage_types", "damage_multiplier"),  # 用这个模板必须填的字段
    },
}


def effect_template_id(effect):
    """一个特殊效果用的模板 id；没写 template 字段（手工实现的效果）返回 None。"""
    if not isinstance(effect, dict):
        return None
    template_id = effect.get("template")
    return template_id if isinstance(template_id, str) else None


def split_effect_damage_types(raw):
    """
    把特殊效果里的 damage_types 拆成伤害类型名字列表。

    写法：字符串按英文逗号拆（"火焰,冰冻"），顺手也认中文逗号；列表原样使用。
    这里只拆分、去空格，不判断名字认不认识（启动校验 collect_effect_errors 负责报错）。
    """
    if isinstance(raw, str):
        parts = raw.replace("，", ",").split(",")
    elif isinstance(raw, (list, tuple)):
        parts = list(raw)
    else:
        return []
    return [str(part).strip() for part in parts if str(part).strip()]


def effect_damage_reduction(effect, damage_type, damage_subtype=""):
    """
    【免疫】模板的一次判定：这个效果管不管这次伤害类型 / 子类型？管就返回它的最终倍率。

    子类型：效果写了 damage_subtypes 时，只对命中的子类型生效；不写 = 不限子类型。
    返回 None = 这个效果不管这种伤害（或者它根本不是【免疫】模板的效果）。
    """
    if effect_template_id(effect) != EFFECT_TEMPLATE_DAMAGE_REDUCTION:
        return None
    subtype_names = split_effect_damage_types(effect.get("damage_subtypes"))
    if subtype_names:
        target_subtype = normalize_damage_subtype(damage_subtype)
        if not any(
                name in DAMAGE_SUBTYPE_ALIASES
                and normalize_damage_subtype(name) == target_subtype
                for name in subtype_names):
            return None
    target = normalize_damage_type(damage_type)
    for name in split_effect_damage_types(effect.get("damage_types")):
        # 只认登记过的伤害类型；不认识的名字启动校验时已经拦下，这里直接跳过
        if name in DAMAGE_TYPE_ALIASES and normalize_damage_type(name) == target:
            multiplier = effect.get("damage_multiplier", 1.0)
            if isinstance(multiplier, bool) or not isinstance(multiplier, (int, float)):
                return None
            return float(multiplier)
    return None


def damage_reduction_effects(ball, damage_type, damage_kind=DAMAGE_KIND_ATTACK,
                             damage_subtype=""):
    """
    列出这次伤害命中的所有【免疫】模板效果：[(效果 id, 倍率), ...]。

    只算“攻击”类伤害：伤害类型只对攻击类有意义，“失去生命 / 生命减少”
    不参与（与“伤害类型”约定一致）。
    """
    if damage_kind != DAMAGE_KIND_ATTACK:
        return []
    hits = []
    for effect_id in block_effect_ids(ball):
        multiplier = effect_damage_reduction(
            config.EFFECT_DEFS.get(effect_id), damage_type, damage_subtype)
        if multiplier is not None:
            hits.append((effect_id, multiplier))
    return hits


def damage_reduction_multiplier(ball, damage_type, damage_kind=DAMAGE_KIND_ATTACK,
                                damage_subtype=""):
    """把命中的所有【免疫】模板效果倍率乘起来（没有命中就是 1.0 = 不减伤）。"""
    multiplier = 1.0
    for _effect_id, effect_multiplier in damage_reduction_effects(
            ball, damage_type, damage_kind, damage_subtype):
        multiplier *= effect_multiplier
    return multiplier


def effect_names_text(effect_ids):
    """把一串特殊效果 id 写成中文名（用“、”连接；没登记的 id 原样显示）。"""
    names = []
    for effect_id in effect_ids:
        effect = config.EFFECT_DEFS.get(effect_id)
        display_name = effect.get("display_name") if isinstance(effect, dict) else None
        names.append(display_name or effect_id)
    return "、".join(names)


def is_positive_pole(block_or_id):
    """是不是"正极"：以 charge_positive 技能为准，不再看方块 id。"""
    return has_skill(block_or_id, "charge_positive")


def is_negative_pole(block_or_id):
    """是不是"负极"：以 charge_negative 技能为准，不再看方块 id。"""
    return has_skill(block_or_id, "charge_negative")


def is_charge_pole(block_or_id):
    """是不是电极方块（正极或负极）。"""
    return is_positive_pole(block_or_id) or is_negative_pole(block_or_id)


def has_collision_skill(block_or_id):
    """这个方块有没有“撞到别人时主动施展”的技能（按技能的触发条件判断）。"""
    return skill_has_trigger(block_or_id, "碰撞") or skill_has_trigger(
        block_or_id, "同队碰撞")


def pole_skill_for(block_or_id):
    """返回这个方块对应的充能技能 id（charge_positive / charge_negative / None）。"""
    if is_positive_pole(block_or_id):
        return "charge_positive"
    if is_negative_pole(block_or_id):
        return "charge_negative"
    return None


def pole_block_id(pole_skill):
    """充能技能对应的图鉴方块 id（例如 charge_positive → block_positive）。"""
    return _skill_view(pole_skill).get("block_id", pole_skill)


def pole_tag(pole_skill):
    """充能技能对应的中文极名（正极 / 负极）。"""
    return "正极" if pole_skill == "charge_positive" else "负极"


def get_charge_max(block_or_id):
    """这个方块的充能次数上限：取它拥有的充能技能里最大的 max_charge。"""
    max_charge = 0
    for skill_id in ("charge_positive", "charge_negative"):
        if has_skill(block_or_id, skill_id):
            max_charge = max(
                max_charge,
                get_skill_param(block_or_id, skill_id, "max_charge", 0))
    return max_charge


def get_pole_charge(block_or_id):
    """这个方块带的电荷数：把拥有的充能技能的 pole_charge 相加。"""
    charge = 0
    for skill_id in ("charge_positive", "charge_negative"):
        if has_skill(block_or_id, skill_id):
            charge += get_skill_param(block_or_id, skill_id, "pole_charge", 0)
    return charge


def battle_record_skill_text(ball_id):
    """
    给“参战方块”里的“技能”一栏写中文技能名（没有技能就写“无”）。

    技能来源只有一个：config.小球图鉴[ball_id]["技能"] 里的 id 列表；
    中文显示名从 config.SKILL_DEFS 里查。不要在 主程序.py 里再按方块 id
    写死技能描述，否则图鉴里的“技能”字段会和作战记录对不上。
    """
    block_data = config.小球图鉴.get(ball_id)
    if not block_data:
        return "无"
    names = []
    for skill_id in parse_skill_ids(block_data.get("技能", "")):
        skill = config.SKILL_DEFS.get(skill_id)
        names.append(skill["display_name"] if skill else skill_id)
    return "、".join(names) if names else "无"


def battle_record_effect_text(ball_id):
    """
    给“参战方块”里的“特殊效果”一栏写中文效果名（没有就写“无”）。

    效果来源只有一个：config.小球图鉴[ball_id]["特殊效果"] 里的 id 列表；
    中文显示名从 config.EFFECT_DEFS 里查。
    """
    block_data = config.小球图鉴.get(ball_id)
    if not block_data:
        return "无"
    names = []
    for effect_id in parse_effect_ids(block_data.get("特殊效果", "")):
        effect = config.EFFECT_DEFS.get(effect_id)
        names.append(effect["display_name"] if effect else effect_id)
    return "、".join(names) if names else "无"


def battle_record_begin(balls):
    """
    比赛开始那一刻调用：清掉上一场的记录、抓一份"参战方块 + 初始属性"、开始计时。

    参数：balls —— 刚获得初速度、准备开打的所有方块（主程序的 小球列表）
    """
    global _BR_STARTED_DATETIME, _BR_CLOCK, _BR_LINES, _BR_ROSTER, _BR_MARK_COUNT
    # 上一场如果还开着记录文件，先正常收尾（防止"重置后又开一局"时旧文件一直不关）
    if _BR_ACTIVE:
        battle_record_end("新的一场比赛开始了")
    _BR_STARTED_DATETIME = datetime.datetime.now()
    _BR_CLOCK = 0.0
    _BR_LINES = []
    _BR_MARK_COUNT = 0
    _BR_ROSTER = []
    for ball in balls:
        # 属性都在这一刻抄一份：后面速度/攻击/血量会变，初始属性只认比赛开始的样子
        if ball["hitbox_type"] == "square":
            hitbox_text = "正方形，边长 {}".format(_br_number(ball["hitbox_size"]))
        else:
            hitbox_text = "圆形，半径 {}".format(_br_number(ball["hitbox_size"]))
        _BR_ROSTER.append({
            "name": ball["display_name"],
            "id": ball["id"],
            "team": battle_record_team_text(ball),
            "hp": ball["hp"],
            "max_hp": ball["max_hp"],
            "attack": ball["attack"],
            "defense": ball["defense"],
            "speed": ball["speed"],
            "mass": ball["数据"]["mass"],
            "price": ball.get("price", 0.0),
            "hitbox": hitbox_text,
            "x": ball["x"],
            "y": ball["y"],
            "skill": battle_record_skill_text(ball["id"]),
            "effect": battle_record_effect_text(ball["id"]),
        })
    battle_record_event("**比赛开始**：{} 个方块获得初速度，开始运动。".format(len(balls)))


def battle_record_end(reason):
    """
    结束本场战斗的记录：如果文件已经建好了，写一句"记录到此结束"就关闭文件；
    然后清掉本场的状态（下一场重新开始攒）。

    参数：reason —— 为什么结束（中文，例："整局重置" / "程序退出"）
    """
    global _BR_ACTIVE, _BR_FILE, _BR_PATH, _BR_STARTED_DATETIME, _BR_LINES, _BR_ROSTER
    if _BR_ACTIVE and _BR_FILE is not None:
        _write_log_line(_BR_FILE, "\n- （作战记录到此结束：{}）\n".format(reason))
        try:
            _BR_FILE.close()
        except Exception:
            pass
    _BR_ACTIVE = False
    _BR_FILE = None
    _BR_PATH = ""
    _BR_STARTED_DATETIME = None
    _BR_LINES = []
    _BR_ROSTER = []


def battle_record_mark():
    """
    按下"标记当前时刻"：在当前时间位置插入一条"第 x 次标记"，返回这是第几次（0 = 没在打仗）。
    """
    global _BR_MARK_COUNT
    if _BR_STARTED_DATETIME is None:
        return 0
    _BR_MARK_COUNT += 1
    battle_record_event(
        "**【第 {} 次标记】**（玩家在此刻点了\"标记当前时刻\"）".format(_BR_MARK_COUNT))
    return _BR_MARK_COUNT


def battle_record_start():
    """
    按下"记录本次作战"：新建一份 .md 作战记录，把"比赛开始到现在"攒下的记录补写进去，
    之后切换到"边打边记"模式。

    返回：(是否成功, 给玩家看的提示文字)。
        成功 → (True, 文件路径)
        失败 → (False, 失败原因)
    """
    global _BR_ACTIVE, _BR_FILE, _BR_PATH, _BR_LINES
    if _BR_STARTED_DATETIME is None:
        return False, "现在还没有开始战斗"
    folder = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                          config.BATTLE_RECORD_DIR_NAME)
    try:
        os.makedirs(folder, exist_ok=True)      # 作战记录文件夹不存在就自动建
        # 文件名 = 按下按钮的时间，精确到分钟（同一分钟第二次记会自动加 _2）
        file_name = _make_log_file_name(datetime.datetime.now(), folder, ".md",
                                        "%Y-%m-%d_%H-%M")
        path = os.path.join(folder, file_name)
        record_file = open(path, "w", encoding="utf-8")
    except Exception as error:
        print("警告：无法创建作战记录（{}）。".format(error))
        return False, "原因：{}".format(error)
    _BR_FILE = record_file
    _BR_PATH = path
    _BR_ACTIVE = True
    # ---- 1. 文件开头：这次记录是什么时候建立的、哪一场战斗 ----
    lines = [
        "# 作战记录",
        "",
        "- 记录建立时间：{}（玩家按下\"记录本次作战\"的时刻）".format(
            datetime.datetime.now().strftime("%Y-%m-%d %H:%M:%S")),
        "- 战斗开始时间：{}".format(
            _BR_STARTED_DATETIME.strftime("%Y-%m-%d %H:%M:%S")),
        "- 参战方块：{} 个".format(len(_BR_ROSTER)),
        "- 说明：下面\"作战过程\"里，按下按钮之前的部分是按比赛开始以来的记录补写的，"
        "之后是实时追加的；每行开头是比赛计时（分:秒.百分秒）。",
        "",
        "## 参战方块与初始属性",
        "",
    ]
    # ---- 2. 参战方块：每个方块一段，写清初始属性和技能 ----
    for index, info in enumerate(_BR_ROSTER, start=1):
        lines.append("### {} 号 · {}".format(index, info["name"]))
        lines.append("")
        lines.append("- 图鉴：`{}`".format(info["id"]))
        lines.append("- 队伍：{}".format(info["team"]))
        lines.append("- 初始生命：{}/{}".format(
            _br_number(info["hp"]), _br_number(info["max_hp"])))
        lines.append("- 攻击力：{}".format(_br_number(info["attack"])))
        lines.append("- 防御：{}".format(_br_number(info["defense"])))
        lines.append("- 速度：{} 像素/秒".format(_br_number(info["speed"])))
        lines.append("- 质量：{}".format(_br_number(info["mass"])))
        lines.append("- 价格：{}".format(_br_number(info["price"])))
        lines.append("- 碰撞箱：{}".format(info["hitbox"]))
        lines.append("- 初始位置：({}, {})".format(
            _br_number(info["x"]), _br_number(info["y"])))
        lines.append("- 技能：{}".format(info["skill"]))
        lines.append("- 特殊效果：{}".format(info["effect"]))
        lines.append("")
    # ---- 3. 作战过程：把比赛开始以来攒下的事件一次性补写出来（= 还原） ----
    lines.append("## 作战过程")
    lines.append("")
    written = _write_log_line(record_file, "\n".join(lines) + "\n")
    if not written:
        # 头部都没写进去（磁盘满 / 没权限 / 文件被占用）：这次算失败。
        # 以前这里不检查、照样"假装成功"并把内存里攒的事件清空，
        # 玩家看到按钮变成"标记当前时刻"，其实文件是空的、之前的事件永远丢了（检查报告 L20）。
        try:
            record_file.close()
        except Exception:
            pass
        _BR_FILE = None
        _BR_PATH = ""
        _BR_ACTIVE = False
        return False, "原因：文件写入失败（磁盘空间不足或没有权限）"
    for buffered in _BR_LINES:
        if not _write_log_line(record_file, buffered + "\n"):
            # 补写中途失败：已经写进去的保留，剩下的事件继续留在内存里，
            # 下次事件发生时会再尝试追加（不清空）。
            return True, path
    _BR_LINES = []
    return True, path


def 显示或隐藏控制台(要显示):
    """
    显示或隐藏程序自己的黑色控制台窗口（Windows 专用功能）。

    参数：
        要显示 = True  → 把黑色窗口重新显示出来
        要显示 = False → 把黑色窗口藏起来（只留游戏窗口）

    原理：调用 Windows 系统自带的两个函数：
        GetConsoleWindow() 找到"当前程序的控制台窗口"的编号
        ShowWindow()       让这个窗口 显示/隐藏
    """
    try:
        # 找到当前程序的控制台窗口编号（如果没有控制台窗口，结果是 0）
        hwnd = ctypes.windll.kernel32.GetConsoleWindow()
        if hwnd:  # 只有确实存在黑色窗口时才动手
            # 5 表示"显示"，0 表示"隐藏"（这是 Windows 的固定规定）
            flag = 5 if 要显示 else 0
            # 执行 显示/隐藏 动作
            ctypes.windll.user32.ShowWindow(hwnd, flag)
    except Exception:
        pass  # 万一藏窗口失败也没关系，不影响游戏本身


def has_status(ball, status_id):
    """
    判断某个方块现在是否带着某个状态（状态机制的查询口）。

    参数：
        ball      —— 方块字典（要查哪个方块）
        status_id —— 状态的 id（比如 "ice_slow"=冰-减速、"frozen"=冰冻）
    返回：True = 带着这个状态，False = 没带着。
    用起来就是：if has_status(球, "frozen"): ......
    """
    return status_id in ball["statuses"]


def get_status(ball, status_id):
    """
    取出某个方块身上某个状态的"实例"（一个字典），没带着就返回 None。

    状态的实例（存在 球["statuses"] 里，键 = 状态 id）长这样：
        "id"        —— 状态在图鉴里登记的英文 id（比如 "frozen"）
        "name"      —— 状态的显示名字（比如 "冰冻"）
        "time_left" —— 剩余持续秒数（每物理步会减去 dt，减到 0 自动移除）
        "params"    —— 施加这次状态时放进来的附加参数（由施术者放，
                       比如"被减速前的速度"、"本次冻住期间被冰块撞到的次数"）
    想读剩余时间就写：get_status(球, "frozen")["time_left"]
    """
    return ball["statuses"].get(status_id)


def set_status(ball, status_id, seconds, params=None):
    """
    给某个方块施加（或刷新）某个状态。

    限时状态（冰-减速/冰冻）的"持续多少秒"由施加者提供（打进 seconds 参数），
    状态本身没有固定的时长——这正是限时状态的特性：时间跟着"谁给的"走。

    参数：
        ball      —— 要施加状态的方块
        status_id —— 状态 id（必须已经在 config.STATUS_DEFS 里登记过）
        seconds   —— 持续多少秒（每物理步减 time_left，减到 0 自动移除）
        params    —— 附加参数（可选字典），施术者把这次施术要用的数据放进来
                     供状态效果和解除时读取
    """
    ball["statuses"][status_id] = {
        "id": status_id,
        "name": config.STATUS_DEFS[status_id]["display_name"],
        "time_left": seconds,
        "params": params or {},
    }


def remove_status(ball, status_id):
    """
    把某个状态从方块身上移除（状态结束，效果不再生效）。
    移除一个根本不存在的状态也不会报错。
    """
    ball["statuses"].pop(status_id, None)


# ---------- 冰冻的"正负面"规则（冻结时暂停 / 冻结结束后生效） ----------
# 方块被"冰冻"冻住时，它身上每个"倒计时、技能、效果"按自己的**正负面属性**
# 分三种表现（详见 config.py 的"冰冻时暂停"说明）：
#     "bad"（负面 debuff）  → 完全不受冰冻影响，照常生效
#     "good"（正面 buff）   → 冻结期间暂停 / 不生效，解冻后接着走
#     "delay"（延迟生效）   → 冻结期间不生效，但**不白费**：先记在账上，
#                             等解冻那一刻立刻补做一次
# 具体哪个状态/技能算哪一种，全部写在 config.py 的 "polarity" 属性里，
# 下面几个小函数就是给全程序共用的判断口，只负责读。

# polarity 的三种合法取值（写错或写漏都会直接报中文错误，不猜）
POLARITY_VALUES = ("bad", "good", "delay")


def _read_polarity(polarity, where):
    """
    读出并检查一个"正负面属性"（polarity），是三个判断口共用的内部小工具。

    参数：
        polarity —— config 里写的原始值（"bad" / "good" / "delay"）
        where    —— 出错时告诉用户"是哪一行写错了"的文字
                    （比如 'STATUS_DEFS["burn"]'）
    返回：检查通过的 polarity 原文（"bad" / "good" / "delay"）。

    为什么要检查：这三种属性直接决定"被冻住时会发生什么"，
    写错一个字母就会让整条规则悄悄失效、很难查，所以这里宁可报错也不猜。
    """
    if polarity not in POLARITY_VALUES:
        raise ValueError(
            "config.py 的 " + where + " 里 polarity（正负面）写的是 " + repr(polarity) + "，\n"
            "这不是合法的取值。只能写下面三个之一：\n"
            "    \"bad\",     ← 负面 debuff：冰冻期间照常生效（比如烧伤）\n"
            "    \"good\",    ← 正面 buff：冰冻期间暂停，解冻后接着走（比如充能加成）\n"
            "    \"delay\",   ← 冻结期间不做，等解冻那一刻补做一次（比如充满回血、烈焰升级）")
    return polarity


def effect_polarity(where, table, key):
    """
    从 config 的某张表里取出一个效果的 polarity，顺便检查格式对不对。

    参数：
        where —— 出错提示里显示的位置说明（比如 'STATUS_DEFS["burn"]'）
        table —— config 里的那张表（config.STATUS_DEFS 或 config.SKILL_DEFS）
        key   —— 表里的键（状态 id 或方块 id）
    返回：polarity 原文（"bad" / "good" / "delay"）。
    """
    if key not in table:
        raise ValueError("config.py 的 " + where + " 不存在，请检查这个 id 有没有写错。")
    if "polarity" not in table[key]:
        raise ValueError(
            "config.py 的 " + where + " 少写了 polarity（正负面）属性。\n"
            "请照它这一段里其它条目的样子补一行：\n"
            "    \"polarity\": \"bad\",     ← 负面 debuff（冰冻期间照常生效）\n"
            "    \"polarity\": \"good\",    ← 正面 buff（冰冻期间暂停，解冻后接着走）\n"
            "    \"polarity\": \"delay\",   ← 冻结期间不做，解冻那一刻补做一次")
    return _read_polarity(table[key]["polarity"], where)


def status_polarity(status_id):
    """
    查一个状态的正负面属性。

    参数：status_id —— 状态 id（比如 "burn"、"frozen"、"charge_boost"）
    返回："bad"（负面）/"good"（正面）/"delay"（冻结结束后生效）三个之一。
    正负面写在 config.STATUS_DEFS[status_id]["polarity"] 里。
    """
    return effect_polarity("STATUS_DEFS[\"" + status_id + "\"]",
                           config.STATUS_DEFS, status_id)


def skill_polarity(skill_id):
    """
    查一个技能的正负面属性。

    参数：skill_id —— 技能 id（比如 "apply_freeze"、"plant_fire"）
    返回："bad"（负面）/"good"（正面）/"delay"（冻结结束后生效）三个之一。
    正负面写在 config.SKILL_DEFS[skill_id]["polarity"] 里。
    """
    return effect_polarity("SKILL_DEFS[\"" + skill_id + "\"]",
                           config.SKILL_DEFS, skill_id)


def frozen_blocks_effect(ball, status_id):
    """
    "冰冻时暂停"的统一判断口（状态/倒计时版）：
    某个方块现在要不要因为被冻住而**跳过**某个效果。

    规则：方块被冻住（带着 "frozen" 状态）+ 这个效果不是负面（pol = "good" 或 "delay"）
          → 跳过（返回 True，效果现在不生效）；
          其余情况（没被冻住，或者效果本身是负面 debuff）
          → 不跳过（返回 False，效果照常生效）。

    注意："delay"（冻结结束后生效）的效果**也**要在这里跳过，
    因为"现在不做"——它由 queue_pending_effect 记在账上，解冻那一刻再补做。

    参数：
        ball      —— 要判断的方块
        status_id —— 这个效果对应的状态 id（用来查它的正负面）
    返回：True = 现在因为"冻住了 + 不是负面效果"而暂停 → 调用处应该跳过它。

    用起来就一行：
        if frozen_blocks_effect(球, "charge_boost"):
            continue     # 冻住了，这个正面 buff 现在不生效
    """
    return (has_status(ball, "frozen")
            and status_polarity(status_id) != "bad")


def frozen_blocks_skill(caster, skill_id):
    """
    "冰冻时暂停"的判断口（技能版）：**某一个具体技能**现在是不是被冻住、施展不出来。

    规则：这个方块被冻住 + 它真的拥有这个技能 + 这个技能带 polarity 且不是负面
          （"good" 或 "delay"）→ 施展不出来（返回 True）；
          其余情况（没被冻住、没有这个技能、技能是负面、或者技能没有 polarity）
          → 照常施展（返回 False）。

    注意：这里是**按技能逐个判断**，不是“方块有任意一个 good/delay 技能就整块停”；
    同一个方块上的 bad 技能不会因为另一个 good 技能而被一起冻住。

    参数：caster   —— 要施展技能的方块（施术者）
          skill_id —— 要判断的具体技能 id
    返回：True = 这个技能现在冻住了、不生效；False = 照常生效。
    """
    if not has_status(caster, "frozen"):
        return False
    if not has_skill(caster, skill_id):
        return False
    skill = config.SKILL_DEFS.get(skill_id)
    if not isinstance(skill, dict) or "polarity" not in skill:
        return False
    return skill_polarity(skill_id) != "bad"


def status_is_delayed(ball, status_id):
    """
    "这个效果是不是冻住时先不做、解冻那一刻补做一次"（polarity == "delay"）。

    和 frozen_blocks_effect 的分工：
        frozen_blocks_effect —— 回答"现在要不要跳过"（"good" 和 "delay" 都跳过）；
        status_is_delayed    —— 回答"跳过之后要不要记账、解冻补做"（只有 "delay" 要补）。

    参数：ball —— 要判断的方块；status_id —— 这个效果对应的状态 id
    返回：True = 冻住期间该记账、解冻补做一次。
    """
    return has_status(ball, "frozen") and status_polarity(status_id) == "delay"


def queue_pending_effect(ball, effect):
    """
    把一笔"等解冻再补做"的账记到方块身上（同一种效果只记一笔，避免越级补做）。

    参数：effect —— 要补做的效果 id（目前用到的是 "charge_heal" / "flame_upgrade" / "burn_tick"）

    为什么"同一种效果只记一笔"：补做的是"一次效果"，记多了会连着补好几次
    （比如冻住期间连升两级）；需要按次数算的（欠下的烧伤回血）另外用
    ball["pending_heal_hp"] 这个数字累加，不用名单。
    """
    if effect not in ball["pending_effects"]:
        ball["pending_effects"].append(effect)


def try_charge_dodge(ball, damage, source, balls):
    """
    拥有 dodge_charge 技能的方块"充能闪避"（2026-10-18 新机制；数值在
    config.SKILL_DEFS["dodge_charge"] 的 chance / max_times / shield 里。
    **这个机制以前叫"充能护盾"，现在改名"充能闪避"**，
    "充能护盾"这个名字留给下面真正加护盾的那条机制）：

        拥有 dodge_charge 技能的方块**收到伤害**时，如果身上还带着充能层数
        （charge_count ≥ 1），就有 chance（默认 60%）的概率**消耗 1 层充能**，
        让**这一次伤害完全不生效**（一点血都不掉）。
        每个方块**每场游戏最多触发 max_times（默认 5）次**。

    这个函数只负责"判定 + 扣充能 + 记账 + 发护盾"，**自己不扣血**：
    返回 True 的调用方**不要再扣血**；返回 False 的调用方照常扣血。
    （统一的处理入口是 apply_damage_to_ball，一般不用直接调它。）

    **闪避成功之后**还会调 grant_charge_shield：给"和它直接相连的一个方块"
    加 20 点护盾（那就是"充能护盾"机制）。

    **闪避成功也等于"没被这一下打中"**：碰撞那边拿到 True 之后会跳过施术者的
    碰撞技能（火焰的烧伤/种火、冰冻的冰-减速/冻住、冰冻时间的延长），
    这是用户 2026-10-18 要求的增强。**被护盾吃掉的伤害不算闪避**，技能照常生效；
    **场地效果（火焰区）和不造成伤害的效果闪避不了**（它们也不走这里）。

    参数：
        ball   —— 受到伤害的方块
        damage —— 这次本来要扣掉的生命值（只用来写作战记录，不参与概率计算）
        source —— 这次伤害来源的中文说明（例："被普通方块A1撞中"、"电球"）
        balls  —— 场上所有方块（主程序的 小球列表；发护盾时要在里面找直连方块）
    返回：True = 这次伤害被闪避掉了；False = 没闪避（照常掉血）。

    注意：
        · 非电极方块、没有充能层数、本场已经闪避满 5 次 → 直接返回 False（不抽概率）；
        · **没抽中时不消耗充能、也不占次数**（只有真的闪避了才记账）；
        · 被闪避掉的伤害不弹红色伤害数字（血量没变），只写作战记录 + 一行 AI 日志；
        · 闪避和"充满效果"共用同一个充能层数：闪避一次就少攒一层，会拖慢攒满。
    """
    dodge_skill = get_skill(ball, "dodge_charge")
    if dodge_skill is None:
        return False                 # 没有这个技能：不能闪避
    if damage <= 0:
        return False                 # 本来就不掉血：没什么可躲的（不抽概率、不消耗充能）
    max_times = dodge_skill.get("max_times", 0)
    if ball["charge_dodge_times"] >= max_times:
        return False                 # 本场闪避次数已经用满：不再触发
    if ball["charge_count"] < 1:
        return False                 # 身上没有充能层数：没法闪避
    if random.random() >= dodge_skill.get("chance", 0.0):
        return False                 # 这次没抽中：不消耗充能、也不占次数
    # ---- 触发：消耗 1 层充能，这次伤害无效 ----
    ball["charge_count"] -= 1
    ball["charge_dodge_times"] += 1
    battle_record_event(
        "{}：**消耗 1 层充能闪避**（{} 的 {} 点伤害无效；剩余充能 {}，本场还能闪避 {} 次）".format(
            ball["display_name"], source, _br_number(damage),
            _br_number(ball["charge_count"]),
            max_times - ball["charge_dodge_times"]))
    # AI 日志：E 行 DODGE = 充能闪避成功（血量没变，所以 D 行不会出现）。
    # 字段：方块编号 | 剩余充能 | 本场已闪避次数
    ai_log("E", "DODGE", ball.get("log_id", 0),
           _br_number(ball["charge_count"]), ball["charge_dodge_times"])
    # 闪避成功 → 给"直接相连的一个方块"发 20 点护盾（"充能护盾"机制）
    grant_charge_shield(ball, balls)
    return True


def grant_charge_shield(ball, balls):
    """
    "充能护盾"的发放（2026-10-18 新机制，数值在
    config.SKILL_DEFS["dodge_charge"]["shield"] 里）：

        拥有 dodge_charge 技能的方块"充能闪避"成功之后调用：从"和它**直接连接**"
        （连接距离 1，任意绳子都算：导线、普通绳子都行）的方块里**随机挑一个**，
        给它加 shield（默认 40）点**护盾**。

    "直接连接"看的是 球["connection_distances"]（沿所有绳子算的那份，
    就是"连接距离"的本体），值 == 1 的才是直接连接；间接连接（> 1）不算。
    自己没有直接相连的方块（比如孤零零一个）→ 这次不发护盾（闪避本身照样生效）。

    参数：ball  —— 闪避成功的那个电极方块
          balls —— 场上所有方块（主程序的 小球列表；在里面找"直接相连的方块"）
    返回：拿到护盾的那个方块；没有可发的就返回 None。
    """
    dodge_skill = get_skill(ball, "dodge_charge")
    if dodge_skill is None:
        return None
    shield_amount = dodge_skill.get("shield", 0)
    if shield_amount <= 0:
        return None
    connected = ball["connection_distances"]
    candidates = [other for other in balls
                  if other is not ball and connected.get(id(other)) == 1]
    if not candidates:
        # 作战记录：闪避成功、但旁边没有直接相连的方块，这次护盾没发出去
        battle_record_event(
            "{} 消耗充能闪避成功，但它没有直接相连的方块，这次不发护盾".format(
                ball["display_name"]))
        return None
    target = random.choice(candidates)
    shield_before = target["shield"]
    target["shield"] = shield_before + shield_amount
    # 作战记录：护盾发放（写明是谁的闪避发给谁的）
    battle_record_event(
        "{} 的闪避顺带给了直接相连的 {} **{} 点护盾**（{} → {}）".format(
            ball["display_name"], target["display_name"],
            _br_number(shield_amount),
            _br_number(shield_before), _br_number(target["shield"])))
    # AI 日志：E 行 SHIELD = 护盾变化（正数 = 获得）；字段：方块编号 | 变化量 | 当前护盾
    ai_log("E", "SHIELD", target.get("log_id", 0),
           ai_log_signed_number(shield_amount),
           _br_number(target["shield"]))
    return target


def shield_blocks_damage(ball, damage_kind):
    """
    护盾能不能挡这次伤害（2026-10-24 修正）：

        · 默认只挡“攻击”类伤害（普通/火焰/冰冻/雷电都算攻击类）；
        · “失去生命”“生命减少”不经过护盾，直接扣生命；
        · 特殊效果可以在 config.EFFECT_DEFS 里写 "shield_blocks_all": True 来破例
          （这种方块身上的护盾连失去生命/生命减少也能挡）。目前没有特殊效果这么写。

    参数：ball        —— 带着护盾的方块
          damage_kind —— 这次伤害的区分（攻击/失去生命/生命减少）
    返回：True = 这次伤害先扣护盾；False = 跳过护盾、直接扣生命。
    """
    if damage_kind == DAMAGE_KIND_ATTACK:
        return True
    for effect_id in block_effect_ids(ball):
        effect = config.EFFECT_DEFS.get(effect_id)
        if isinstance(effect, dict) and effect.get("shield_blocks_all"):
            return True
    return False


# ---------- 数值与乘区（所有数值效果共用的结算口径） ----------
# 统一公式（详见 机制约定/战斗与状态.md 的“数值与乘区约定”）：
#   最终数值 = [初始参数 × (倍率 + 额外加成) × 标准乘区 × 特殊乘区]
#              × 最终伤害乘区 + 额外伤害
# · 倍率：效果自带的系数，没有特殊说明就写 1，即使为 1 也必须写出来；
# · 标准乘区：1 + 所有百分比加成之和（+26% 记 +0.26，-20% 记 -0.20），默认 1；
# · 特殊乘区：每个特殊乘区相互独立、逐项相乘，默认 1；
# · 最终伤害乘区：只给这一次结算用的最后倍率，默认 1；
# · 额外伤害：不吃上面任何加成的固定加减值，最后才加，默认 0；
# · 额外加成：加到最前面的“倍率”上（实际系数 = 倍率 + 额外加成），默认 0。
VALUE_ATTACK = "attack"                      # 数值 id：当前攻击力
VALUE_COLLISION_DAMAGE = "collision_damage"  # 数值 id：碰撞伤害


def empty_value_bonuses():
    """返回一份“什么加成都还没有”的数值加成记录（每一项都是默认值 1 或 0）。"""
    return {
        "standard_bonus": 0.0,    # 标准乘区加成之和（标准乘区 = 1 + 这个值）
        "special_zones": {},      # 特殊乘区：键 = 乘区 id，值 = 该乘区的倍率
        "final_multiplier": 1.0,  # 最终伤害乘区（多次加成会连乘）
        "extra_damage": 0.0,      # 额外伤害（正数加伤、负数减伤）
        "extra_bonus": 0.0,       # 额外加成（直接加到倍率上）
    }


def value_bonus_record(ball, value_id):
    """
    取出某个方块在某个数值上的加成记录；没有就建一份全默认的。

    记录存在 球["value_bonuses"] 里，按数值 id 分开（例如 "attack" /
    "collision_damage"），这样“攻击力 +10%”不会误加到碰撞伤害上。
    只用来放“一直生效”的加成；冰-减速这种有持续时间的加成在结算时
    从状态里临时读（见 current_attack_value），不要写进来。
    """
    store = ball.setdefault("value_bonuses", {})
    record = store.get(value_id)
    if record is None:
        record = empty_value_bonuses()
        store[value_id] = record
    return record


def add_standard_bonus(ball, value_id, bonus):
    """给某个数值的标准乘区加一笔百分比加成（0.26 = +26%，-0.2 = -20%）。"""
    value_bonus_record(ball, value_id)["standard_bonus"] += bonus


def add_special_zone(ball, value_id, zone_id, multiplier):
    """
    给某个数值加一个“特殊乘区”。

    每个乘区用 zone_id 区分；同一个 zone_id 再叠一次会连乘
    （1.2 × 1.2 = 1.44）。想让多个特殊乘区“各自独立、按乘法叠”，
    就给它们不同的 zone_id（1.2 × 1.09）。
    """
    zones = value_bonus_record(ball, value_id)["special_zones"]
    zones[zone_id] = zones.get(zone_id, 1.0) * multiplier


def add_final_multiplier(ball, value_id, multiplier):
    """给某个数值的最终伤害乘区连乘一笔倍率。"""
    value_bonus_record(ball, value_id)["final_multiplier"] *= multiplier


def add_extra_damage(ball, value_id, amount):
    """给某个数值加一笔额外伤害（正数加、负数减，不吃任何乘区）。"""
    value_bonus_record(ball, value_id)["extra_damage"] += amount


def add_extra_bonus(ball, value_id, amount):
    """给某个数值加一笔额外加成（直接加到最前面的倍率上）。"""
    value_bonus_record(ball, value_id)["extra_bonus"] += amount


def settle_value(initial, multiplier=1.0, standard_zone=1.0,
                 special_zones=None, final_multiplier=1.0,
                 extra_damage=0.0, extra_bonus=0.0):
    """
    按统一公式算出最终数值（伤害、回血等所有数值效果都走这里）。

        最终数值 = [初始参数 × (倍率 + 额外加成) × 标准乘区 × 特殊乘区]
                  × 最终伤害乘区 + 额外伤害

    参数：
        initial          —— 初始参数（这次结算的起点值，按情况变化）
        multiplier       —— 倍率（没有特殊说明就写 1，即使为 1 也要写出来）
        standard_zone    —— 标准乘区（默认 1；多个百分比加成先相加，再 +1）
        special_zones    —— 特殊乘区字典（键 = 乘区 id，值 = 倍率；逐项相乘）
        final_multiplier —— 最终伤害乘区（默认 1）
        extra_damage     —— 额外伤害（默认 0，最后才加）
        extra_bonus      —— 额外加成（默认 0，加到倍率上）
    返回：算好的最终数值（这里不夹 0；要不要夹 0 由调用方按用途决定）。
    """
    coefficient = multiplier + extra_bonus
    value = initial * coefficient * standard_zone
    if special_zones:
        for zone_multiplier in special_zones.values():
            value *= zone_multiplier
    value = value * final_multiplier + extra_damage
    return value


def settle_ball_value(ball, value_id, initial, multiplier=1.0,
                      standard_zone_bonus=0.0, final_multiplier=1.0,
                      extra_damage=0.0):
    """
    把方块身上记着的“永久加成”（球["value_bonuses"]）套进统一公式。

    参数里的 standard_zone_bonus / final_multiplier / extra_damage 是
    “这一次”临时追加的部分（例如冰-减速、背面撞击、冰冻加成），
    只用于本次结算，不会写回方块身上。
    """
    record = value_bonus_record(ball, value_id)
    return settle_value(
        initial,
        multiplier=multiplier,
        standard_zone=1.0 + record["standard_bonus"] + standard_zone_bonus,
        special_zones=record["special_zones"],
        final_multiplier=final_multiplier * record["final_multiplier"],
        extra_damage=extra_damage + record["extra_damage"],
        extra_bonus=record["extra_bonus"],
    )


def current_attack_value(ball):
    """
    算出某个方块"此刻的攻击力"（当前攻击力）。

    按“数值与乘区”的统一公式（详见 机制约定/战斗与状态.md）：
        当前攻击力 = [初始参数 × (倍率 + 额外加成) × 标准乘区 × 特殊乘区]
                    × 最终伤害乘区 + 额外伤害

        · 初始参数 = 球["attack"] + 充能加成（基础攻击力 +3）：
                     球["attack"] = 图鉴 attack + 明确写“基础/初始参数”的
                     永久加成（烈焰升级第 2 次 +7.5 已经加进球["attack"]）；
                     充能加成按“基础攻击力 +3”算，所以临时并进初始参数，
                     会跟着后面的百分比乘区一起缩放；
                     只有没写“基础/初始”的固定加成才放最后的额外伤害；
        · 倍率 = 1；
        · 标准乘区 = 1 + 攻击力百分比加成之和
                     （冰-减速 -20% 记 -0.2，所以乘区 = 0.8）；
        · 特殊乘区 / 最终伤害乘区 / 额外伤害 / 额外加成读
          球["value_bonuses"]["attack"]，默认分别是 1 / 1 / 0 / 0；
        · 带着"冰冻"状态：攻击力直接为 0（完全打不出伤害）。

    只做临时计算，不改图鉴和方块本身的任何数字。
    碰撞伤害和技能里的"当前攻击力"参数都读这个函数，避免两处算法走样。
    """
    data = ball.get("数据") or {}
    # 球["attack"] = 图鉴 attack + 明确写“基础/初始”的永久加成，
    # 它本身就是初始参数；不强调“基础”的固定加成不要加进来。
    initial = ball.get("attack")
    if initial is None:
        initial = data.get("attack", 0.0)
    if has_status(ball, "frozen"):
        return 0.0
    # 充能加成是“基础攻击力 +3”：临时并进初始参数，
    # 所以会跟着冰-减速等百分比乘区一起缩放。
    if has_status(ball, "charge_boost"):
        initial += config.STATUS_DEFS["charge_boost"]["attack_bonus"]
    # 冰-减速是有持续时间的百分比增幅，不写进 value_bonuses，
    # 每次结算时从状态参数里读“标准乘区加成”（-0.2 = -20%）。
    slow_bonus = 0.0
    slow = get_status(ball, "ice_slow")
    if slow:
        slow_bonus = slow["params"].get("attack_bonus", 0.0)
    return settle_ball_value(
        ball, VALUE_ATTACK, initial,
        multiplier=1.0,
        standard_zone_bonus=slow_bonus,
        final_multiplier=1.0,
        extra_damage=0.0,
    )


def collision_extra_damage(hit_ball, extra_damage=0.0):
    """
    这次碰撞里属于“额外伤害”的那部分（不吃任何乘区、最后才加）：
        额外伤害 = 调用方传进来的冰冻加成 - 被打方的碰撞伤害减免
    碰撞伤害结算和【免疫】减伤都要用同一个数，所以抽成这一个函数，
    不要在别处再写一遍“+冰冻加成 -碰撞减免”。

    参数：hit_ball —— 被打的方块（提供碰撞伤害减免）
          extra_damage —— 调用方临时追加的额外伤害（冰冻加成）
    返回：这次碰撞的额外伤害（正数加伤、负数减伤）。
    """
    return extra_damage - hit_ball["collision_damage_reduce"]


def collide_damage(ball, hit_ball, vx0, vy0, extra_damage=0.0):
    """
    算出某个方块"这次碰撞打出去的实际伤害"（按“数值与乘区”统一公式）。

    公式（详见 机制约定/战斗与状态.md 的“数值与乘区约定”）：
        碰撞伤害 = [当前攻击力 × (1 + 额外加成) × 标准乘区 × 特殊乘区]
                  × 最终伤害乘区 + 额外伤害

        · 初始参数 = 当前攻击力（current_attack_value）；
        · 倍率 = 1（碰撞伤害的固定系数，即使为 1 也写出来）；
        · 标准乘区 / 特殊乘区 / 额外加成读攻击方
          球["value_bonuses"]["collision_damage"]，默认 1 / 1 / 0；
        · 最终伤害乘区 = 背面撞击系数（正面 1，背面
          config.BACK_HIT_DAMAGE_FACTOR）× 记录里的最终乘区；
        · 额外伤害 = 调用方传进来的额外伤害（冰冻加成）
                     + 记录里的额外伤害 - 被打方的碰撞伤害减免。

    最后夹到 ≥ 0：不会出现“被撞反而回血”。

    参数：
        ball     —— 打人的方块（决定攻击力、朝向和伤害加成）
        hit_ball —— 被打的方块（提供碰撞减免，用来判断背面）
        vx0/vy0  —— ball 在这次碰撞前的速度（方向还没被弹性碰撞改掉时
                    记录下来的，用来判断“碰撞发生时它正朝哪走”）
        extra_damage —— 这次碰撞临时追加的额外伤害（冰冻加成等）
    返回：这次碰撞 ball 实际对 hit_ball 造成的伤害值。
    """
    # 1. 背面撞击 = 最终伤害乘区：被撞方在打人方朝向的相反一侧时，
    #    整段伤害乘 BACK_HIT_DAMAGE_FACTOR（默认 0.5 = 减半）。
    #    打人方几乎没在动、没有明确朝向时，不减伤。
    final_multiplier = 1.0
    if not (abs(vx0) < 0.1 and abs(vy0) < 0.1):
        # ball 的朝向（主轴）= 碰撞前速度里较大的那个分量所在的轴
        if abs(vx0) >= abs(vy0):
            ball_dir = "right" if vx0 > 0 else "left"
        else:
            ball_dir = "down" if vy0 > 0 else "up"
        # hit_ball 相对 ball 的方向（用两中心的位置差）
        dx = (hit_ball["x"] + hit_ball["hitbox_width"] / 2.0
              - (ball["x"] + ball["hitbox_width"] / 2.0))
        dy = (hit_ball["y"] + hit_ball["hitbox_height"] / 2.0
              - (ball["y"] + ball["hitbox_height"] / 2.0))
        if abs(dx) >= abs(dy):
            hit_dir = "right" if dx > 0 else "left"
        else:
            hit_dir = "down" if dy > 0 else "up"
        opposite = {"right": "left", "left": "right",
                    "up": "down", "down": "up"}
        if hit_dir == opposite[ball_dir]:
            final_multiplier *= config.BACK_HIT_DAMAGE_FACTOR
    # 2. 被撞方的碰撞减免是“负数额外伤害”（不吃背击倍率）；
    #    冰冻加成由调用方作为正数额外伤害传进来。两边统一由
    #    collision_extra_damage 算，减伤（【免疫】）也读这一份。
    extra = collision_extra_damage(hit_ball, extra_damage)
    damage = settle_ball_value(
        ball, VALUE_COLLISION_DAMAGE,
        current_attack_value(ball),
        multiplier=1.0,
        final_multiplier=final_multiplier,
        extra_damage=extra,
    )
    return max(0.0, damage)


# 把“当前攻击力”的算法注册给参数系统，让技能里的 current_attack_power 别名
# 和碰撞伤害读同一份结果（parameter_types 在 config 加载时就已导入）。
parameter_types.set_attack_value_provider(current_attack_value)


def collision_damage_type(attacker):
    """
    这次“方块撞方块”的碰撞伤害算哪种伤害类型。

    判定不按方块 id 写死，而是看撞人的方块会哪些技能：
        · 会 apply_burn（火焰撞击） → 火焰伤害（火焰方块的碰撞伤害）；
        · 会 apply_freeze 或 extend_freeze（冰冻类） → 冰冻伤害（冰冻方块的碰撞伤害）；
        · 其它方块 → 普通伤害。
    以后新增“会打火焰伤害”的方块，只要让它带上 apply_burn（或沿用这条判定），
    碰撞伤害的类型会自动跟着变。
    """
    if has_skill(attacker, "apply_burn"):
        return DAMAGE_TYPE_FIRE
    if has_skill(attacker, "apply_freeze") or has_skill(attacker, "extend_freeze"):
        return DAMAGE_TYPE_ICE
    return DAMAGE_TYPE_NORMAL


# “掉血时触发”的通用技能由主程序里的通用引擎执行；这里留一个入口，
# 由 main() 在通用引擎定义好之后接上（见 set_damage_trigger_runner）。
# 用“登记函数”而不是直接 import，是因为通用引擎要用 main() 里的 小球列表 等局部状态。
_DAMAGE_TRIGGER_RUNNER = None
_DAMAGE_TRIGGER_DEPTH = 0          # 当前嵌套层数：防止“受伤→打回去→再受伤”无限循环
_DAMAGE_TRIGGER_MAX_DEPTH = 3      # 最多连锁 3 层，超过就只结算伤害、不再触发技能


def set_damage_trigger_runner(runner):
    """把“执行一个掉血触发条件”的函数交给伤害结算入口（main() 启动时调用一次）。"""
    global _DAMAGE_TRIGGER_RUNNER
    _DAMAGE_TRIGGER_RUNNER = runner


def _notify_damage_triggers(ball, attacked, lose_life, life_reduced, attacker):
    """
    一次掉血结算完之后，通知这个方块身上带“掉血时”触发条件的通用技能。

    参数：
        ball        —— 掉血的方块（技能的主人）
        attacked    —— 这次是不是“方块造成的攻击”（对应触发条件“被攻击”）
        lose_life   —— 这次是不是“失去生命”且生命值真的下降了
        life_reduced—— 这次生命值是不是真的下降了（任何方式）
        attacker    —— 造成这次伤害的方块（知道就传；状态/buff 伤害传 None）
    说明：三个条件按 被攻击 → 失去生命 → 生命减少 的顺序各触发一次；
    一次掉血可能同时满足多个条件（例：方块攻击既算被攻击、也算生命减少）。
    """
    runner = _DAMAGE_TRIGGER_RUNNER
    if runner is None:
        return
    global _DAMAGE_TRIGGER_DEPTH
    if _DAMAGE_TRIGGER_DEPTH >= _DAMAGE_TRIGGER_MAX_DEPTH:
        return                     # 连锁太深：这次不再触发，避免无限循环
    _DAMAGE_TRIGGER_DEPTH += 1
    try:
        if attacked:
            runner(ball, "被攻击", attacker)
        if lose_life:
            runner(ball, "失去生命", attacker)
        if life_reduced:
            runner(ball, "生命减少", attacker)
    finally:
        _DAMAGE_TRIGGER_DEPTH -= 1


def apply_damage_to_ball(ball, damage, source, balls,
                         damage_type=DAMAGE_TYPE_NORMAL,
                         damage_kind=DAMAGE_KIND_ATTACK,
                         damage_source=DAMAGE_SOURCE_BLOCK,
                         damage_subtype="",
                         attacker=None,
                         extra_damage=0.0):
    """
    "一个方块受到一次伤害"的统一处理（**所有会掉血的地方都必须走这里**）：

        1. **充能闪避**（只有拥有 dodge_charge 技能的方块有）：按技能配置的概率消耗
           1 层充能、这次伤害无效；闪避成功还会给"和它直接相连的一个方块"发护盾
           （见 grant_charge_shield）；
        2. **充能护盾**：只有“攻击”类伤害才先扣护盾；“失去生命 / 生命减少”直接扣生命
           （特殊效果写明可以挡的除外，见 shield_blocks_damage）；
        3. **防御（defense）**：护盾挡完剩下的伤害，先按目标方块的 defense 点数 1:1
           减掉（只对“攻击”类生效），减完再进【免疫】乘区；护盾和方块的防御各自独立，
           方块防御不会回头去减护盾（护盾那一段在步骤 2 已经结算完）；
        4. **特殊效果模板【免疫】**（受到的 xx 最终伤害降至 yy 倍）：防御减完剩下的
           伤害再乘一次倍率（用户要求 2026-10-27：先扣护盾、再减伤）；
           这个倍率属于“最终伤害乘区”，所以**只乘“最终伤害部分”，额外伤害在它之后
           才加、不参与减伤**（用户提醒 2026-10-27：最终伤害乘区后面还跟着额外伤害）；
           只对“攻击”类伤害生效，见 damage_reduction_multiplier；
        5. 护盾扣完、防御减完、减伤算完、额外伤害加完还剩的伤害，才**扣生命**（hp）；
        6. 扣完生命后，按这次伤害的“类型 / 子类型 / 区分 / 来源”通知对应的触发条件
           （被攻击 / 失去生命 / 生命减少，见 _notify_damage_triggers）。

    为什么必须统一走这里：不然"护盾优先扣、防御先减、溢出的才扣血"这条规则要在
    碰撞（含冰冻加成）/ 电球 / 烧伤 / 解冻 每一处各写一遍，很容易漏；
    伤害类型、伤害区分、伤害来源也要在每一处各写一遍，同样容易漏。

    参数：
        ball   —— 受到伤害的方块
        damage —— 这次本来要扣掉的生命值（> 0 才处理）
        source —— 这次伤害来源的中文说明（写作战记录用）
        balls  —— 场上所有方块（主程序的 小球列表；闪避发护盾时要用）
        damage_type   —— 伤害类型：普通/火焰/冰冻/雷电（不写默认普通）
        damage_subtype—— 伤害子类型：碰撞（不写 = 没有子类型；只对攻击类有意义）
        damage_kind   —— 伤害区分：攻击/失去生命/生命减少（不写默认攻击）
        damage_source —— 伤害来源：方块/其他伤害（不写默认方块）
        attacker      —— 造成这次伤害的方块（知道就传；状态/buff 伤害传 None）
        extra_damage  —— 这次伤害里属于“额外伤害”的那部分（默认 0）。
                         按“数值与乘区”公式它排在最终伤害乘区后面，
                         所以不参与【免疫】减伤，减完伤再原样加上。
    返回：(这次真正从 hp 里扣掉多少, 这次是不是被"充能闪避"躲掉的)
          · 第一项 0 = 一点血都没掉（闪避成功 / 护盾全吃掉 / 防御全减光 / 伤害本来就是 0）；
          · 第二项 True 只表示**闪避**成功（护盾吸收、或本来就没伤害都不算）。
            碰撞那边用它决定"这次要不要顺带放对方的技能"——用户要求：
            **闪避了就"不会触发别人的技能"**（火焰的烧伤/种火、冰冻的减速/冻住都不生效）；
            被护盾吃掉的伤害不算闪避，技能照常生效。
         调用方照常用 battle_record_hp 记录生命变化（没掉血时它自己会跳过）。
    """
    if damage <= 0:
        return 0, False
    # 伤害类型 / 子类型只对“攻击”类有意义；失去生命 / 生命减少固定按普通伤害处理。
    damage_type = normalize_damage_type(damage_type)
    damage_subtype = normalize_damage_subtype(damage_subtype)
    damage_kind = normalize_damage_kind(damage_kind)
    damage_source = normalize_damage_source(damage_source)
    if damage_kind != DAMAGE_KIND_ATTACK:
        damage_type = DAMAGE_TYPE_NORMAL
        damage_subtype = ""
    # 1. 充能闪避：成功的这次伤害直接无效（护盾不会被消耗，也不触发任何掉血技能）
    if try_charge_dodge(ball, damage, source, balls):
        return 0, True
    hp_before = ball["hp"]
    # 2. 充能护盾：默认只挡“攻击”类；失去生命 / 生命减少直接扣生命
    shield = ball["shield"]
    remaining = damage
    absorbed = 0.0
    if shield > 0 and shield_blocks_damage(ball, damage_kind):
        absorbed = min(shield, damage)
        ball["shield"] = shield - absorbed
        remaining = damage - absorbed
        # 作战记录：护盾挡下多少、剩下多少
        battle_record_event(
            "{} 的**护盾**挡下 {} 点伤害（护盾 {} → {}），{}".format(
                ball["display_name"], _br_number(absorbed),
                _br_number(shield), _br_number(ball["shield"]),
                "剩下的 {} 点照常扣生命".format(_br_number(remaining))
                if remaining > 0 else "这次伤害全被护盾吃掉了"))
        # AI 日志：E 行 SHIELD = 护盾变化（负数 = 被伤害消耗）；字段：方块编号 | 变化量 | 当前护盾
        ai_log("E", "SHIELD", ball.get("log_id", 0),
               ai_log_signed_number(-absorbed), _br_number(ball["shield"]))
    elif shield > 0:
        # 非攻击类伤害不经过护盾：护盾保持原样，伤害直接扣生命
        battle_record_event(
            "{} 的护盾不抵挡“{}”伤害（护盾只挡攻击类），这次 {} 点直接扣生命"
            "（护盾仍是 {}）".format(
                ball["display_name"], damage_kind, _br_number(damage),
                _br_number(shield)))
    # 3. 把这次伤害拆成“最终伤害部分”和“额外伤害部分”。
    #    按“数值与乘区”公式，最终伤害乘区后面还跟着额外伤害，所以
    #    【免疫】的 yy 只乘“最终伤害部分”，额外伤害（以及碰撞减免这种负数额外伤害）
    #    在乘完之后才加回去。护盾先挡“最终伤害部分”，挡完还有余力才挡正数的额外伤害。
    extra_part = float(extra_damage)
    if extra_part > damage:
        extra_part = damage
    elif extra_part < -damage:
        extra_part = -damage
    base_part = damage - extra_part
    absorbed_from_base = min(absorbed, base_part)
    base_left = base_part - absorbed_from_base
    extra_left = extra_part - max(0.0, absorbed - absorbed_from_base)
    remaining = base_left + extra_left
    # 4. 防御（defense）：只减“攻击”类伤害，按防御点数 1:1 从这次伤害里扣。
    #    位置固定在“护盾挡完之后、【免疫】乘区之前”：先减防御、再算减伤。
    #    扣的时候先扣“最终伤害部分”，防御比它大、还有剩余的才继续扣额外伤害。
    #    护盾和方块各用各的防御：这里轮到方块，只读 ball["defense"]；
    #    护盾那一段在步骤 2 已经结算完，方块防御不会回头去减护盾。
    if damage_kind == DAMAGE_KIND_ATTACK and remaining > 0:
        defense = ball.get("defense", 0.0)
        if isinstance(defense, bool) or not isinstance(defense, (int, float)):
            defense = 0.0
        defense = max(0.0, float(defense))
        if defense > 0:
            base_after_defense = max(0.0, base_left - defense)
            total_after_defense = max(0.0, remaining - defense)
            extra_after_defense = total_after_defense - base_after_defense
            battle_record_event(
                "{} 的**防御 {}** 把这次攻击从 {} 减到 {}"
                "（护盾挡完剩下的伤害才吃防御，减完再算【免疫】减伤）".format(
                    ball["display_name"], _br_number(defense),
                    _br_number(remaining), _br_number(total_after_defense)))
            base_left = base_after_defense
            extra_left = extra_after_defense
            remaining = total_after_defense
    # 5. 特殊效果模板【免疫】：剩下的“最终伤害部分”乘一次倍率，再把额外伤害加回去。
    #    顺序按用户要求（2026-10-27）：先扣护盾、再减伤；只作用于“攻击”类伤害。
    if remaining > 0:
        reductions = damage_reduction_effects(
            ball, damage_type, damage_kind, damage_subtype)
        if reductions:
            multiplier = 1.0
            for _effect_id, effect_multiplier in reductions:
                multiplier *= effect_multiplier
            reduced = max(0.0, base_left * multiplier) + extra_left
            reduced = max(0.0, reduced)
            if reduced != remaining:
                # 作战记录：写清是哪个效果、把哪种伤害从多少降到多少
                battle_record_event(
                    "{} 的【{}】把这次{}伤害从 {} 降到 {}".format(
                        ball["display_name"],
                        effect_names_text([effect_id for effect_id, _ in reductions]),
                        damage_type, _br_number(remaining), _br_number(reduced)))
            remaining = reduced
    # 6. 护盾扣完、防御减完、减伤算完的伤害才扣生命
    if remaining > 0:
        ball["hp"] -= remaining
    # 7. 掉血时触发：按“这次伤害怎么算”通知目标身上的通用技能。
    #    被攻击看“来源=方块 + 区分=攻击”；被护盾全挡下也算被攻击。
    #    失去生命 / 生命减少必须生命值真的下降（护盾全挡住就不算）。
    hp_lost = max(0, hp_before - ball["hp"])
    attacked = (damage_source == DAMAGE_SOURCE_BLOCK
                and damage_kind == DAMAGE_KIND_ATTACK)
    lose_life = damage_kind == DAMAGE_KIND_LOSE_LIFE and hp_lost > 0
    life_reduced = hp_lost > 0
    if attacked or lose_life or life_reduced:
        _notify_damage_triggers(ball, attacked, lose_life, life_reduced, attacker)
    return remaining, False


def apply_burn_tick(ball, balls):
    """
    烧伤"烧一次"的结算：层数 -1、扣血、第 3 次升级的回血、烧完自动结束。

    为什么抽成独立函数：除了正常的周期结算（step_physics），
    polarity = "delay" 时"冻住期间欠下的那一次烧伤"在解冻时也要补烧一次，
    两边必须走同一套算法，不能各写一份（检查报告 M2）。

    参数：ball —— 带着烧伤状态的方块（没带烧伤就直接返回）。
          balls —— 场上所有方块（主程序的 小球列表；受伤结算要传给
                   apply_damage_to_ball，闪避发护盾时要用）
    """
    burn = get_status(ball, "burn")
    if burn is None:
        return
    burn_def = config.STATUS_DEFS["burn"]
    params = burn["params"]
    hp_before = ball["hp"]
    # 火焰方块免疫烧伤的"伤害"：不掉血，但等级/层数照常消耗
    # 以特殊效果 immune_burn 为准，不再看方块 id
    if not has_effect(ball, "immune_burn"):
        烧伤伤害 = params["level"] * burn_def["coef"]   # 这次要掉的血 = 等级 × 烧伤系数
        # 统一走"闪避 → 护盾 → 生命"的结算（闪避/护盾可能把这次伤害吃掉）
        #（层数照常 -1：闪避和护盾挡的是"伤害"，不是烧伤本身）
        # 伤害归属：烧伤发作属于“火焰伤害 + 攻击类 + 其他伤害”（按伤害分类约定）。
        apply_damage_to_ball(
            ball, 烧伤伤害, "烧伤发作", balls,
            damage_type=DAMAGE_TYPE_FIRE,
            damage_kind=DAMAGE_KIND_ATTACK,
            damage_source=DAMAGE_SOURCE_OTHER)
        battle_record_hp(
            ball, hp_before,
            "烧伤发作（{} 级 × 系数 {}），烧伤层数还剩 {}".format(
                _br_number(params["level"]),
                _br_number(burn_def["coef"]),
                _br_number(params["stacks"] - 1)))
    params["stacks"] -= 1                                  # 层数 -1
    # 烈焰升级第 3 次的效果：烧伤层数每次 -1 就回 burn_heal_hp 点生命
    if ball["burn_heal_hp"] > 0:
        if has_status(ball, "frozen"):
            # 冻住期间被烧了几次就欠几次回血，解冻那一刻一次补清
            ball["pending_heal_hp"] += ball["burn_heal_hp"]
        else:
            heal_before = ball["hp"]
            # 回血不超过最大生命（其它回血路径也都是这样夹的，见检查报告 M3）
            ball["hp"] = min(ball["max_hp"], ball["hp"] + ball["burn_heal_hp"])
            battle_record_hp(
                ball, heal_before,
                "烈焰升级第 3 次：烧伤每烧一次回 {} 点生命".format(
                    _br_number(ball["burn_heal_hp"])))
    if params["stacks"] <= 0:
        remove_status(ball, "burn")   # 层数烧完了：烧伤结束


def collect_polarity_errors():
    """
    收集 config.py 里所有状态、所有带 polarity 的技能的 polarity 错误。

    返回：中文错误字符串列表；没有错误返回空列表。
    为什么用“收集”而不是“抛第一个”：游戏开始前要把所有错误一次性列给用户看。
    """
    errors = []
    for status_id in list(config.STATUS_DEFS):
        try:
            status_polarity(status_id)          # 顺带检查格式，写错直接抛中文错误
        except ValueError as exc:
            errors.append(str(exc))
        except Exception as exc:
            errors.append("config.STATUS_DEFS[{}] 校验失败：{}".format(status_id, exc))
    for skill_id, skill in config.SKILL_DEFS.items():
        if isinstance(skill, dict) and "polarity" in skill:
            try:
                skill_polarity(skill_id)        # 只有主动技能才需要 polarity
            except ValueError as exc:
                errors.append(str(exc))
            except Exception as exc:
                errors.append("config.SKILL_DEFS[{}] 校验失败：{}".format(skill_id, exc))
    return errors


def validate_polarity_settings():
    """启动校验（兼容旧调用）：把收集到的 polarity 错误合并成一个 ValueError。"""
    errors = collect_polarity_errors()
    if errors:
        raise ValueError("\n".join(errors))


def _is_cjk_char(ch):
    """是不是一个常用汉字（允许技能名直接写中文）。"""
    return "\u4e00" <= ch <= "\u9fff"


def _is_valid_skill_id(skill_id):
    """
    判断一个技能/效果 id 是否符合命名规范：
    可以用小写英文字母、数字、下划线和汉字；英文开头时必须以小写字母开头。
    这样既能保留旧的 apply_freeze，也能让设置文件直接写“回血”这种中文技能名。
    """
    if not isinstance(skill_id, str) or not skill_id:
        return False
    first = skill_id[0]
    if not (first in "abcdefghijklmnopqrstuvwxyz" or _is_cjk_char(first)):
        return False
    return all(ch in "abcdefghijklmnopqrstuvwxyz0123456789_" or _is_cjk_char(ch)
               for ch in skill_id)


# ---------- 技能前置 / 冲突规则（启动校验用） ----------
# 前置关系：键 = 技能 id，值 = 一组“或”条件。
#   每个条件里的技能至少要有一个；多个条件表示“同时都要满足”。
#   例如 shoot_electric_ball 需要（charge_negative）且（charge_boost）。
SKILL_PREREQUISITES = {
    "dodge_charge": (("charge_positive", "charge_negative"),),
    "produce_charge": (("charge_positive",),),
    "grow_positive": (("produce_charge",),),
    "faction_hp_bonus_positive": (("charge_positive",),),
    "charge_boost": (("charge_negative",),),
    "shoot_electric_ball": (("charge_negative",), ("charge_boost",)),
    "faction_hp_bonus_negative": (("charge_negative",),),
}

# 互斥技能组：同一组里的技能不能同时出现在一个方块上。
SKILL_CONFLICT_GROUPS = (
    ("charge_positive", "charge_negative"),
)

# “创建时把方块替换掉”的技能：它和同方块的其它技能/特殊效果不能共存。
EXCLUSIVE_SKILLS = ("spawn_electrode",)

# ---------- 内置技能 / 特殊效果登记表 ----------
# 作用：
#   · IMPLEMENTED_SKILL_IDS = 主程序里有专用实现的内置技能；
#     不在表里的技能只要写齐“触发条件 / 效果”，就由通用技能引擎执行（不需要改主程序）。
#   · IMPLEMENTED_EFFECT_IDS = 方块 "特殊效果" 字段里的被动效果，仍然必须有专用实现。
#     用“特殊效果模板”（EFFECT_DEFS 里写了 "template"）的效果不用登记在这里，
#     它由模板的共用实现负责；模板本身登记在 EFFECT_TEMPLATES 里。
# 新增内置技能时才需要补 IMPLEMENTED_SKILL_IDS；新增通用技能只写 config。
IMPLEMENTED_SKILL_IDS = {
    "apply_freeze": "apply_ice_status（碰撞时施加冰-减速/冰冻）",
    "extend_freeze": "碰撞段的延长冰冻分支",
    "apply_burn": "apply_collision_skill / apply_burn_tick",
    "plant_fire": "apply_collision_skill / 撞墙种火",
    "flame_upgrade": "try_flame_upgrade",
    "spawn_electrode": "创建球的 spawn_electrode 分支",
    "produce_charge": "update_charge_system / produce_charge_balls",
    "dodge_charge": "try_charge_dodge / grant_charge_shield",
    "grow_positive": "try_positive_growth / spawn_pole_clone",
    "faction_hp_bonus_positive": "update_pole_milestones",
    "charge_positive": "charge_ball_hit_once / trigger_positive_full_heal",
    "charge_boost": "on_charge_ball_arrive（负极接球）",
    "shoot_electric_ball": "fire_electric_ball / update_electric_balls",
    "charge_negative": "charge_ball_hit_once（负极充满回血）",
    "faction_hp_bonus_negative": "update_pole_milestones",
}
IMPLEMENTED_EFFECT_IDS = {
    "immune_burn": "apply_burn_tick（免烧伤伤害）/ apply_burn（burn_tick_extra）",
    "immune_freeze": "apply_ice_status（免冰-减速/冰冻）",
}


def is_builtin_skill(skill_id):
    """这个技能是不是主程序里有专用实现的内置技能（不是通用技能）。"""
    return skill_id in IMPLEMENTED_SKILL_IDS


def collect_implementation_errors():
    """
    收集方块“特殊效果”字段里“只登记、没实现”的被动效果。

    技能不在这里检查：不在 IMPLEMENTED_SKILL_IDS 里的技能，只要写齐
    “触发条件 / 效果”，就是通用技能，由通用引擎执行；没写齐会在 schema 校验里报错。
    """
    errors = []
    for effect_id in config.EFFECT_DEFS:
        if effect_id in IMPLEMENTED_EFFECT_IDS:
            continue
        if effect_template_id(config.EFFECT_DEFS[effect_id]) is not None:
            # 写了模板的效果交给 collect_effect_errors 校验模板和字段，这里不重复报
            continue
        errors.append(
            "config.EFFECT_DEFS 登记了特殊效果 id“{}”，但主程序没有实现。".format(
                effect_id))
    return errors


# ---------- 技能 schema（触发条件 / 效果 / 特殊效果） ----------
SKILL_TRIGGER_TYPES = (
    "碰撞", "同队碰撞", "撞墙", "等待", "受击", "创建",
    "接球", "充满", "产球后", "阵营数量", "烧伤达标",
    "被攻击", "失去生命", "生命减少",
)
SKILL_EFFECT_TYPES = (
    "冰冻", "延长冰冻", "烧伤", "种火", "烈焰升级", "生成电极",
    "产生充能球", "闪避", "长大", "阵营增幅", "充能", "充能加成",
    "电球", "回复", "伤害", "施加状态",
)
SKILL_SPECIAL_EFFECT_TYPES = ("绑定",)
# 通用引擎目前真正接上的触发/效果；内置技能可以用全部类型。
GENERIC_TRIGGER_TYPES = ("等待", "碰撞", "撞墙", "被攻击", "失去生命", "生命减少")
GENERIC_EFFECT_TYPES = ("回复", "伤害", "冰冻", "烧伤", "种火")


def skill_triggers(skill_id):
    """取一个技能的“触发条件”列表（没有就返回空列表）。"""
    skill = config.SKILL_DEFS.get(skill_id)
    if not isinstance(skill, dict):
        return []
    return _as_skill_entries(skill.get("触发条件"))


def skill_effects(skill_id):
    """取一个技能的“效果”列表（没有就返回空列表）。"""
    skill = config.SKILL_DEFS.get(skill_id)
    if not isinstance(skill, dict):
        return []
    return _as_skill_entries(skill.get("效果"))


def skill_special_effects(skill_id):
    """取一个技能的“特殊效果”列表（例如绑定；没有就返回空列表）。"""
    skill = config.SKILL_DEFS.get(skill_id)
    if not isinstance(skill, dict):
        return []
    return _as_skill_entries(skill.get("特殊效果"))


def skill_has_trigger(block_or_id, trigger_type):
    """这个方块拥有的技能里，有没有至少一个带指定触发条件的技能。"""
    for skill_id in block_skill_ids(block_or_id):
        for trigger in skill_triggers(skill_id):
            if isinstance(trigger, dict) and trigger.get("类型") == trigger_type:
                return True
    return False


def _skill_choice_text(group):
    """把一组“或”条件写成中文，例如 charge_positive 或 charge_negative。"""
    if len(group) == 1:
        return group[0]
    return "、".join(group[:-1]) + " 或 " + group[-1]


def _skill_combination_errors(block_id, skill_ids):
    """
    检查一个方块的技能组合：互斥技能、前置技能。

    参数：block_id —— 图鉴里的方块 id（用于错误信息）
          skill_ids —— 这个方块技能栏里已经确认合法、已登记的技能 id 列表
    返回：中文错误字符串列表（只写错误，不写改法）。
    """
    errors = []
    skills = set(skill_ids)

    # 1. 互斥技能组
    for group in SKILL_CONFLICT_GROUPS:
        present = [skill_id for skill_id in group if skill_id in skills]
        if len(present) > 1:
            errors.append(
                "config.小球图鉴[{}]：技能 {} 不能同时存在。".format(
                    block_id, "、".join(present)))

    # 2. spawn_electrode 这类“创建时替换方块”的技能：不能和其它技能共存
    for exclusive in EXCLUSIVE_SKILLS:
        if exclusive in skills:
            others = [skill_id for skill_id in skill_ids if skill_id != exclusive]
            if others:
                errors.append(
                    "config.小球图鉴[{}]：技能 {} 不能和其它技能同时存在；"
                    "当前还有 {}。".format(block_id, exclusive, "、".join(others)))

    # 3. 前置技能
    for skill_id in skill_ids:
        requirements = SKILL_PREREQUISITES.get(skill_id)
        if not requirements:
            continue
        missing = []
        for group in requirements:
            if not any(required in skills for required in group):
                missing.append(_skill_choice_text(group))
        if missing:
            errors.append(
                "config.小球图鉴[{}]：技能 {} 缺少前置技能：{}。".format(
                    block_id, skill_id, "；".join(missing)))
    return errors


def _skill_schema_errors(skill_id, skill):
    """
    检查一个技能的“触发条件 / 效果 / 特殊效果”结构是否合法。

    返回：中文错误字符串列表。
    内置技能（IMPLEMENTED_SKILL_IDS 里的）可以用全部触发/效果类型；
    通用技能只能用通用引擎已经接上的类型，避免“写了一个没人执行的效果”。
    """
    errors = []
    builtin = is_builtin_skill(skill_id)

    sections = (
        ("触发条件", SKILL_TRIGGER_TYPES, GENERIC_TRIGGER_TYPES, "触发条件"),
        ("效果", SKILL_EFFECT_TYPES, GENERIC_EFFECT_TYPES, "效果"),
    )
    for key, allowed_types, generic_types, label in sections:
        raw_entries = skill.get(key)
        entries = _as_skill_entries(raw_entries)
        if not entries or not isinstance(raw_entries, (list, dict)):
            errors.append(
                "config.SKILL_DEFS[{}] 缺少非空的“{}”。".format(skill_id, key))
            continue
        for index, entry in enumerate(entries, 1):
            if not isinstance(entry, dict):
                errors.append(
                    "config.SKILL_DEFS[{}] 的第 {} 个{}不是字典。".format(
                        skill_id, index, label))
                continue
            type_name = entry.get("类型")
            if not isinstance(type_name, str) or not type_name.strip():
                errors.append(
                    "config.SKILL_DEFS[{}] 的第 {} 个{}缺少“类型”。".format(
                        skill_id, index, label))
                continue
            if type_name not in allowed_types:
                errors.append(
                    "config.SKILL_DEFS[{}] 的{}类型“{}”不认识。".format(
                        skill_id, label, type_name))
            elif not builtin and type_name not in generic_types:
                errors.append(
                    "config.SKILL_DEFS[{}] 的{}类型“{}”目前只支持内置技能，"
                    "通用技能不能使用。".format(skill_id, label, type_name))
            params = entry.get("参数", {})
            if params is not None and not isinstance(params, dict):
                errors.append(
                    "config.SKILL_DEFS[{}] 的第 {} 个{}的“参数”必须是字典。".format(
                        skill_id, index, label))

    special = skill.get("特殊效果")
    if special is not None:
        special_entries = _as_skill_entries(special)
        if not isinstance(special, (list, dict)):
            errors.append(
                "config.SKILL_DEFS[{}] 的“特殊效果”必须是字典或列表。".format(skill_id))
        else:
            for index, entry in enumerate(special_entries, 1):
                if not isinstance(entry, dict):
                    errors.append(
                        "config.SKILL_DEFS[{}] 的第 {} 个特殊效果不是字典。".format(
                            skill_id, index))
                    continue
                type_name = entry.get("类型")
                if not isinstance(type_name, str) or not type_name.strip():
                    errors.append(
                        "config.SKILL_DEFS[{}] 的第 {} 个特殊效果缺少“类型”。".format(
                            skill_id, index))
                elif type_name not in SKILL_SPECIAL_EFFECT_TYPES:
                    errors.append(
                        "config.SKILL_DEFS[{}] 的特殊效果类型“{}”不认识。".format(
                            skill_id, type_name))
                params = entry.get("参数", {})
                if params is not None and not isinstance(params, dict):
                    errors.append(
                        "config.SKILL_DEFS[{}] 的第 {} 个特殊效果的“参数”必须是字典。".format(
                            skill_id, index))
    return errors


def collect_skill_errors():
    """
    收集 config.py 里所有技能登记、schema、格式、互斥、前置技能的错误。

    返回：中文错误字符串列表；没有错误返回空列表。
    """
    errors = []
    for skill_id, skill in config.SKILL_DEFS.items():
        if not _is_valid_skill_id(skill_id):
            errors.append(
                "config.SKILL_DEFS 里的技能 id“{}”不合法：只能用小写英文字母、汉字、"
                "数字和下划线；英文开头时必须以小写字母开头。".format(skill_id))
        if not isinstance(skill, dict):
            errors.append("config.SKILL_DEFS[{}] 必须是一个字典。".format(skill_id))
            continue
        for field in ("display_name", "description"):
            value = skill.get(field)
            if not isinstance(value, str) or not value.strip():
                errors.append(
                    "config.SKILL_DEFS[{}] 缺少非空的 {}。".format(skill_id, field))
        errors.extend(_skill_schema_errors(skill_id, skill))

    # 内置技能的旧代码仍按老键名读参数；用扁平视图检查这些键有没有被新结构漏掉
    required_params = {
        "apply_freeze": ("polarity", "ice_slow_seconds", "freeze_seconds"),
        "extend_freeze": ("polarity", "freeze_extend"),
        "apply_burn": ("polarity", "collide_burn_level", "collide_burn_stacks",
                       "self_burn_level", "self_burn_stacks"),
        "plant_fire": ("polarity", "enter_burn_level", "enter_burn_stacks",
                       "fire_zone_texture", "fire_zone_size_ratio",
                       "fire_zone_duration", "fire_zone_wall_radius_multiplier",
                       "fire_zone_wall_duration_multiplier"),
        "spawn_electrode": ("radius", "faction_suffix",
                            "positive_block", "negative_block"),
        "produce_charge": ("interval", "trigger_chance", "indirect_chance",
                           "yellow_max_distance"),
        "dodge_charge": ("chance", "max_times", "shield"),
        "grow_positive": ("chance", "amount", "times",
                          "child_speed_bonus", "child_speed_decay"),
        "faction_hp_bonus_positive": ("milestone_count", "hp_bonus"),
        "faction_hp_bonus_negative": ("milestone_count", "hp_bonus"),
        "charge_positive": ("max_charge", "pole_charge", "full_heal",
                            "block_id", "spawn_group_limit",
                            "spawn_faction_limit", "max_direct_negatives"),
        "charge_negative": ("max_charge", "pole_charge", "full_heal",
                            "block_id", "spawn_group_limit",
                            "spawn_faction_limit", "negative_neg_limit"),
        "charge_boost": ("duration",),
        "shoot_electric_ball": ("damage", "speed", "homing_seconds",
                                "radius", "heat_seconds", "heat_fail_chance"),
    }
    for skill_id, fields in required_params.items():
        if skill_id not in config.SKILL_DEFS:
            continue            # 没登记这个技能就不要求参数；方块引用它时会另外报错
        skill = _skill_view(skill_id)
        if not isinstance(skill, dict):
            continue
        for field in fields:
            if field not in skill:
                errors.append(
                    "config.SKILL_DEFS[{}] 缺少参数 {}。".format(skill_id, field))

    # 技能参数里引用的“方块 id”必须真实存在、是真正的极、且不能又触发 spawn_electrode
    reference_specs = {
        "spawn_electrode": (
            ("positive_block", "charge_positive", "正极"),
            ("negative_block", "charge_negative", "负极"),
        ),
        "charge_positive": (("block_id", "charge_positive", "正极"),),
        "charge_negative": (("block_id", "charge_negative", "负极"),),
    }
    for skill_id, field_specs in reference_specs.items():
        skill = _skill_view(skill_id)
        if not isinstance(skill, dict):
            continue
        for field, required_skill, pole_name in field_specs:
            if field not in skill:
                continue
            target_block = skill.get(field)
            if not isinstance(target_block, str) or target_block not in config.小球图鉴:
                errors.append(
                    "config.SKILL_DEFS[{}] 的 {} 指向不存在的方块 id“{}”。".format(
                        skill_id, field, target_block))
                continue
            target_data = config.小球图鉴[target_block]
            if not isinstance(target_data, dict):
                continue
            target_skills = _field_ids(target_data.get("技能", ""))
            target_has_spawn = "spawn_electrode" in target_skills
            if target_has_spawn:
                # spawn_electrode 指向另一个 spawn_electrode 方块的递归检查，
                # 在下面的“方块遍历”里按来源方块 id 统一做；这里只处理
                # charge_positive / charge_negative 的 block_id 指向 spawn 方块的情况。
                if skill_id != "spawn_electrode":
                    errors.append(
                        "config.SKILL_DEFS[{}] 的 {} 指向的 {} 拥有 spawn_electrode"
                        "（会递归）。".format(skill_id, field, target_block))
            elif required_skill not in target_skills:
                errors.append(
                    "config.SKILL_DEFS[{}] 的 {} 指向的 {} 不是{}（缺少 {} 技能）。".format(
                        skill_id, field, target_block, pole_name, required_skill))

    spawn_skill = _skill_view("spawn_electrode")
    if isinstance(spawn_skill, dict):
        if "faction_suffix" in spawn_skill and not isinstance(
                spawn_skill.get("faction_suffix"), str):
            errors.append("config.SKILL_DEFS[spawn_electrode] 的 faction_suffix 不是字符串。")
        if "radius" in spawn_skill and not isinstance(
                spawn_skill.get("radius"), (int, float)):
            errors.append("config.SKILL_DEFS[spawn_electrode] 的 radius 不是数字。")

    for block_id, block in config.小球图鉴.items():
        if not isinstance(block, dict):
            errors.append("config.小球图鉴[{}] 必须是一个字典。".format(block_id))
            continue
        if "技能" not in block:
            errors.append("config.小球图鉴[{}] 缺少“技能”字段。".format(block_id))
            continue
        raw = block["技能"]
        if not isinstance(raw, str):
            errors.append("config.小球图鉴[{}] 的“技能”必须是字符串。".format(block_id))
            continue
        if raw == "":
            continue
        if raw != raw.strip():
            errors.append(
                "config.小球图鉴[{}] 的“技能”前后不能有空格：{!r}".format(block_id, raw))
            continue
        parts = raw.split(",")
        if any(part == "" or part != part.strip() for part in parts):
            errors.append(
                "config.小球图鉴[{}] 的“技能”格式必须是 \"技能1,技能2,技能3\""
                "（英文逗号分隔，不要空格、不要空项）：{!r}".format(block_id, raw))
            continue
        seen = set()
        valid_skill_ids = []
        for skill_id in parts:
            if not _is_valid_skill_id(skill_id):
                errors.append(
                    "config.小球图鉴[{}] 的技能 id“{}”不合法：只能用小写英文字母、汉字、"
                    "数字和下划线；英文开头时必须以小写字母开头。".format(block_id, skill_id))
                continue
            if skill_id in seen:
                errors.append(
                    "config.小球图鉴[{}] 的技能 id“{}”重复了。".format(block_id, skill_id))
                continue
            seen.add(skill_id)
            if skill_id not in config.SKILL_DEFS:
                errors.append(
                    "config.小球图鉴[{}] 引用了未登记的技能 id“{}”。".format(
                        block_id, skill_id))
                continue
            valid_skill_ids.append(skill_id)
        errors.extend(_skill_combination_errors(block_id, valid_skill_ids))
        # spawn_electrode 不能指向方块自己，也不能指向另一个 spawn_electrode 方块
        # （都会无限递归）。
        if "spawn_electrode" in valid_skill_ids:
            spawn_skill = _skill_view("spawn_electrode")
            if isinstance(spawn_skill, dict):
                for field, pole_name in (("positive_block", "正极"),
                                         ("negative_block", "负极")):
                    target_block = spawn_skill.get(field)
                    if target_block == block_id:
                        errors.append(
                            "config.小球图鉴[{}]：spawn_electrode 的 {} 指向方块自己"
                            "（会无限递归）。".format(block_id, pole_name))
                    elif (isinstance(target_block, str)
                          and target_block in config.小球图鉴):
                        target = config.小球图鉴[target_block]
                        if (isinstance(target, dict)
                                and "spawn_electrode" in _field_ids(
                                    target.get("技能", ""))):
                            errors.append(
                                "config.小球图鉴[{}]：spawn_electrode 的 {} 指向的 {} "
                                "也拥有 spawn_electrode（会递归）。".format(
                                    block_id, pole_name, target_block))
    return errors


def collect_damage_errors():
    """
    检查所有“会造成伤害”的效果参数：伤害类型 / 伤害区分 / 伤害来源。

    只检查效果类型为“伤害”和“电球”的效果（其它效果不产生掉血，写了也没用）。
    参数不写时按默认值检查：普通伤害 / 攻击 / 方块。
    “伤害类型”只对攻击类有意义：如果写了失去生命 / 生命减少，类型必须是普通，
    否则启动时直接报中文错误，避免写了一个永远不会生效的特殊伤害类型。
    """
    errors = []
    for skill_id, skill in config.SKILL_DEFS.items():
        if not isinstance(skill, dict):
            continue
        for effect in _as_skill_entries(skill.get("效果")):
            if not isinstance(effect, dict):
                continue
            params = effect.get("参数", {})
            if not isinstance(params, dict):
                continue
            has_damage_params = any(
                key in params for key in ("伤害类型", "伤害区分", "伤害来源"))
            if effect.get("类型") not in ("伤害", "电球"):
                if has_damage_params:
                    errors.append(
                        "config.SKILL_DEFS[{}] 的“{}”效果不能写伤害类型/区分/来源；"
                        "这三项只给“伤害”和“电球”效果用。".format(
                            skill_id, effect.get("类型")))
                continue
            raw_type = params.get("伤害类型", DAMAGE_TYPE_NORMAL)
            raw_kind = params.get("伤害区分", DAMAGE_KIND_ATTACK)
            raw_source = params.get("伤害来源", DAMAGE_SOURCE_BLOCK)
            damage_type = DAMAGE_TYPE_ALIASES.get(str(raw_type))
            damage_kind = DAMAGE_KIND_ALIASES.get(str(raw_kind))
            damage_source = DAMAGE_SOURCE_ALIASES.get(str(raw_source))
            if damage_type is None:
                errors.append(
                    "config.SKILL_DEFS[{}] 的伤害参数“伤害类型”不认识：“{}”；"
                    "只能写 {}。".format(skill_id, raw_type, "/".join(DAMAGE_TYPES)))
            if damage_kind is None:
                errors.append(
                    "config.SKILL_DEFS[{}] 的伤害参数“伤害区分”不认识：“{}”；"
                    "只能写 {}。".format(skill_id, raw_kind, "/".join(DAMAGE_KINDS)))
            if damage_source is None:
                errors.append(
                    "config.SKILL_DEFS[{}] 的伤害参数“伤害来源”不认识：“{}”；"
                    "只能写 {}。".format(skill_id, raw_source, "/".join(DAMAGE_SOURCES)))
            if (damage_type is not None and damage_kind is not None
                    and damage_kind != DAMAGE_KIND_ATTACK
                    and damage_type != DAMAGE_TYPE_NORMAL):
                errors.append(
                    "config.SKILL_DEFS[{}] 的伤害参数：只有“攻击”类才能写特殊伤害类型；"
                    "“{}”必须用“普通”伤害。".format(skill_id, damage_kind))
    return errors


def validate_skill_settings():
    """启动校验（兼容旧调用）：把收集到的技能错误合并成一个 ValueError。"""
    errors = collect_skill_errors()
    if errors:
        raise ValueError("\n".join(errors))


def _collect_damage_reduction_errors(effect_id, effect):
    """
    校验【免疫】模板的字段（damage_types / damage_multiplier / 可选 damage_subtypes）。

    返回：中文错误字符串列表；没有错误返回空列表。
    """
    errors = []
    names = split_effect_damage_types(effect.get("damage_types"))
    if not names:
        errors.append(
            "config.EFFECT_DEFS[{}] 的 damage_types 不能为空：写伤害类型，"
            "多个用英文逗号分隔（{}）。".format(effect_id, "/".join(DAMAGE_TYPES)))
    for name in names:
        if name not in DAMAGE_TYPE_ALIASES:
            errors.append(
                "config.EFFECT_DEFS[{}] 的伤害类型“{}”不认识；只能写 {}。".format(
                    effect_id, name, "/".join(DAMAGE_TYPES)))
    subtype_names = split_effect_damage_types(effect.get("damage_subtypes"))
    for name in subtype_names:
        if name not in DAMAGE_SUBTYPE_ALIASES:
            errors.append(
                "config.EFFECT_DEFS[{}] 的伤害子类型“{}”不认识；只能写 {}。".format(
                    effect_id, name, "/".join(DAMAGE_SUBTYPES)))
    multiplier = effect.get("damage_multiplier")
    if isinstance(multiplier, bool) or not isinstance(multiplier, (int, float)):
        errors.append(
            "config.EFFECT_DEFS[{}] 的 damage_multiplier 必须是数字（0 及以上）。".format(
                effect_id))
    elif multiplier < 0:
        errors.append(
            "config.EFFECT_DEFS[{}] 的 damage_multiplier 不能是负数：{}。".format(
                effect_id, multiplier))
    return errors


def collect_effect_errors():
    """
    收集 config.py 里所有特殊效果登记、格式、重复的错误。

    包括：id 合法、display_name / description 齐全、手工实现的效果必填参数、
    特殊效果模板的模板 id 与必填字段、图鉴“特殊效果”字段的格式与引用。
    返回：中文错误字符串列表；没有错误返回空列表。
    """
    errors = []
    for effect_id, effect in config.EFFECT_DEFS.items():
        if not _is_valid_skill_id(effect_id):
            errors.append(
                "config.EFFECT_DEFS 里的特殊效果 id“{}”不合法：只能用小写英文字母、汉字、"
                "数字和下划线；英文开头时必须以小写字母开头。".format(effect_id))
        if not isinstance(effect, dict):
            errors.append("config.EFFECT_DEFS[{}] 必须是一个字典。".format(effect_id))
            continue
        for field in ("display_name", "description"):
            value = effect.get(field)
            if not isinstance(value, str) or not value.strip():
                errors.append(
                    "config.EFFECT_DEFS[{}] 缺少非空的 {}。".format(effect_id, field))
    required_params = {
        "immune_burn": ("burn_tick_extra",),
    }
    for effect_id, fields in required_params.items():
        if effect_id not in config.EFFECT_DEFS:
            continue
        effect = config.EFFECT_DEFS[effect_id]
        if not isinstance(effect, dict):
            continue
        for field in fields:
            if field not in effect:
                errors.append(
                    "config.EFFECT_DEFS[{}] 缺少参数 {}。".format(effect_id, field))
    # 特殊效果模板：写了 template 的效果必须用已登记的模板，必填字段要齐全、合法
    for effect_id, effect in config.EFFECT_DEFS.items():
        if not isinstance(effect, dict):
            continue
        template_id = effect_template_id(effect)
        if template_id is None:
            continue
        template = EFFECT_TEMPLATES.get(template_id)
        if template is None:
            errors.append(
                "config.EFFECT_DEFS[{}] 用了未登记的特殊效果模板“{}”；"
                "已登记的模板：{}。".format(
                    effect_id, template_id, "、".join(EFFECT_TEMPLATES) or "（无）"))
            continue
        missing = [field for field in template["fields"] if field not in effect]
        if missing:
            errors.append(
                "config.EFFECT_DEFS[{}] 用的模板“{}”缺少参数：{}。".format(
                    effect_id, template["display_name"], "、".join(missing)))
            continue
        if template_id == EFFECT_TEMPLATE_DAMAGE_REDUCTION:
            errors.extend(_collect_damage_reduction_errors(effect_id, effect))
    for block_id, block in config.小球图鉴.items():
        if not isinstance(block, dict):
            errors.append("config.小球图鉴[{}] 必须是一个字典。".format(block_id))
            continue
        if "特殊效果" not in block:
            errors.append("config.小球图鉴[{}] 缺少“特殊效果”字段。".format(block_id))
            continue
        raw = block["特殊效果"]
        if not isinstance(raw, str):
            errors.append("config.小球图鉴[{}] 的“特殊效果”必须是字符串。".format(block_id))
            continue
        if raw == "":
            continue
        if raw != raw.strip():
            errors.append(
                "config.小球图鉴[{}] 的“特殊效果”前后不能有空格：{!r}".format(block_id, raw))
            continue
        parts = raw.split(",")
        if any(part == "" or part != part.strip() for part in parts):
            errors.append(
                "config.小球图鉴[{}] 的“特殊效果”格式必须是 \"效果1,效果2\""
                "（英文逗号分隔，不要空格、不要空项）：{!r}".format(block_id, raw))
            continue
        seen = set()
        for effect_id in parts:
            if not _is_valid_skill_id(effect_id):
                errors.append(
                    "config.小球图鉴[{}] 的特殊效果 id“{}”不合法：只能用小写英文字母、汉字、"
                    "数字和下划线；英文开头时必须以小写字母开头。".format(block_id, effect_id))
                continue
            if effect_id in seen:
                errors.append(
                    "config.小球图鉴[{}] 的特殊效果 id“{}”重复了。".format(block_id, effect_id))
                continue
            seen.add(effect_id)
            if effect_id not in config.EFFECT_DEFS:
                errors.append(
                    "config.小球图鉴[{}] 引用了未登记的特殊效果 id“{}”。".format(
                        block_id, effect_id))
    return errors


def collect_tag_errors():
    """
    收集 tag（标签）配置的错误。

    tag 可以为空：效果、技能、特殊效果、方块、触发条件都没写 tag 时不算错。
    只有“写了 tag 但写法不合法”才报错；方块图鉴的 "tag" 栏仍要保留，空值写空串。
    触发条件用 ttag：ttag 只进入技能汇总，不进入方块汇总，也不参与战斗判断。
    """
    errors = []
    for skill_id, skill in config.SKILL_DEFS.items():
        if not isinstance(skill, dict):
            continue
        errors.extend(tag_system.validate_tags(
            skill.get("tag"), "config.SKILL_DEFS[{}]".format(skill_id)))
        if tag_system.TRIGGER_TAG_FIELD in skill:
            errors.append(
                "config.SKILL_DEFS[{}]：ttag 只能写在触发条件里，不能写在技能顶层。".format(
                    skill_id))
        for index, trigger in enumerate(_as_skill_entries(skill.get("触发条件")), 1):
            if not isinstance(trigger, dict):
                continue
            if "tag" in trigger:
                errors.append(
                    "config.SKILL_DEFS[{}] 的第 {} 个触发条件请用 ttag，不要用 tag。".format(
                        skill_id, index))
            errors.extend(tag_system.validate_tags(
                trigger.get(tag_system.TRIGGER_TAG_FIELD),
                "config.SKILL_DEFS[{}] 的第 {} 个触发条件的 ttag".format(
                    skill_id, index)))
        for index, effect in enumerate(_as_skill_entries(skill.get("效果")), 1):
            if not isinstance(effect, dict):
                continue
            if tag_system.TRIGGER_TAG_FIELD in effect:
                errors.append(
                    "config.SKILL_DEFS[{}] 的第 {} 个效果请用 tag，不要用 ttag"
                    "（ttag 只给触发条件用）。".format(skill_id, index))
            errors.extend(tag_system.validate_tags(
                effect.get("tag"),
                "config.SKILL_DEFS[{}] 的第 {} 个效果".format(skill_id, index)))
        for index, special in enumerate(_as_skill_entries(skill.get("特殊效果")), 1):
            if not isinstance(special, dict):
                continue
            if tag_system.TRIGGER_TAG_FIELD in special:
                errors.append(
                    "config.SKILL_DEFS[{}] 的第 {} 个特殊效果请用 tag，不要用 ttag"
                    "（ttag 只给触发条件用）。".format(skill_id, index))
            errors.extend(tag_system.validate_tags(
                special.get("tag"),
                "config.SKILL_DEFS[{}] 的第 {} 个特殊效果".format(skill_id, index)))
    for effect_id, effect in config.EFFECT_DEFS.items():
        if not isinstance(effect, dict):
            continue
        errors.extend(tag_system.validate_tags(
            effect.get("tag"), "config.EFFECT_DEFS[{}]".format(effect_id)))
    for block_id, block in config.小球图鉴.items():
        if not isinstance(block, dict):
            continue
        if "tag" not in block:
            errors.append(
                "config.小球图鉴[{}] 缺少“tag”字段（没有额外 tag 就写空串）。".format(
                    block_id))
            continue
        raw = block["tag"]
        if not isinstance(raw, (str, list, tuple)):
            errors.append(
                "config.小球图鉴[{}] 的“tag”必须是字符串（多个用英文逗号分隔）。".format(
                    block_id))
            continue
        errors.extend(tag_system.validate_tags(
            raw, "config.小球图鉴[{}]".format(block_id)))
    return errors


def _field_ids(raw):
    """把“技能”/“特殊效果”字段宽松地拆成 id 列表，只用于交叉检查。"""
    if not isinstance(raw, str):
        return []
    return [part.strip() for part in raw.split(",") if part.strip()]


def _resolve_binding_block(value):
    """把绑定参数里的方块名解析成方块 id：支持中文名（BLOCK_DISPLAY_NAMES）或直接写 id。"""
    if not isinstance(value, str):
        return None
    if value in config.小球图鉴:
        return value
    for block_id, display_name in getattr(config, "BLOCK_DISPLAY_NAMES", {}).items():
        if display_name == value:
            return block_id
    return None


def collect_skill_binding_errors():
    """
    收集技能“特殊效果 → 绑定”与佩戴方块不匹配的错误。

    绑定参数可以写一个方块名/id，也可以写多个（列表）；支持 config.BLOCK_DISPLAY_NAMES
    里的中文名，也支持直接写方块 id。
    """
    errors = []
    for block_id, block in config.小球图鉴.items():
        if not isinstance(block, dict):
            continue
        for skill_id in _field_ids(block.get("技能", "")):
            if skill_id not in config.SKILL_DEFS:
                continue
            for special in skill_special_effects(skill_id):
                if not isinstance(special, dict) or special.get("类型") != "绑定":
                    continue
                params = special.get("参数", {})
                allowed = params.get("绑定") if isinstance(params, dict) else None
                if isinstance(allowed, str):
                    allowed = [allowed]
                elif isinstance(allowed, (list, tuple)):
                    allowed = list(allowed)
                else:
                    errors.append(
                        "config.SKILL_DEFS[{}] 的绑定参数缺失或格式不对。".format(skill_id))
                    continue
                valid_allowed = [x for x in allowed if isinstance(x, str)]
                if not valid_allowed:
                    errors.append(
                        "config.SKILL_DEFS[{}] 的绑定参数里没有方块名。".format(skill_id))
                    continue
                resolved = []
                for target_block in valid_allowed:
                    resolved_block = _resolve_binding_block(target_block)
                    if resolved_block is None:
                        errors.append(
                            "config.SKILL_DEFS[{}] 绑定到不存在的方块“{}”。".format(
                                skill_id, target_block))
                    else:
                        resolved.append(resolved_block)
                if resolved and block_id not in resolved:
                    errors.append(
                        "config.小球图鉴[{}] 不能佩戴技能“{}”：该技能绑定给 {}。".format(
                            block_id, skill_id, "、".join(valid_allowed)))
    return errors


def collect_cross_field_errors():
    """
    收集“技能”和“特殊效果”两个字段之间的冲突。

    目前只有一条：spawn_electrode 会让方块创建时直接消失，同方块的特殊效果
    不会生效，所以两者不能同时存在。
    """
    errors = []
    for block_id, block in config.小球图鉴.items():
        if not isinstance(block, dict):
            continue
        skill_ids = _field_ids(block.get("技能", ""))
        effect_ids = _field_ids(block.get("特殊效果", ""))
        for exclusive in EXCLUSIVE_SKILLS:
            if exclusive in skill_ids and effect_ids:
                errors.append(
                    "config.小球图鉴[{}]：技能 {} 不能和特殊效果同时存在；"
                    "当前特殊效果：{}。".format(
                        block_id, exclusive, "、".join(effect_ids)))
    return errors


def validate_effect_settings():
    """启动校验（兼容旧调用）：把收集到的特殊效果错误合并成一个 ValueError。"""
    errors = collect_effect_errors()
    if errors:
        raise ValueError("\n".join(errors))


def collect_block_stat_errors():
    """
    收集方块图鉴里数值属性的错误。

    目前检查 defense（防御）和 price（价格）：
    · defense：必须有这个字段，且必须是 0 及以上的数字；
    · price：必须有这个字段，且必须是 0 及以上的数字（赌斗场按它计算每边总价）。
    这两个值在战斗/赌斗场里直接读；写成负数、文字或漏掉都会让规则悄悄失效，
    所以启动时统一报中文错误。
    """
    errors = []
    for block_id, block in config.小球图鉴.items():
        if not isinstance(block, dict):
            continue
        if "defense" not in block:
            errors.append(
                "config.小球图鉴[{}] 缺少“defense”（防御）字段。".format(block_id))
            continue
        defense = block["defense"]
        if isinstance(defense, bool) or not isinstance(defense, (int, float)):
            errors.append(
                "config.小球图鉴[{}] 的 defense（防御）必须是数字。".format(block_id))
        elif defense < 0:
            errors.append(
                "config.小球图鉴[{}] 的 defense（防御）不能是负数。".format(block_id))
        if "price" not in block:
            errors.append(
                "config.小球图鉴[{}] 缺少“price”（价格）字段。".format(block_id))
            continue
        price = block["price"]
        if isinstance(price, bool) or not isinstance(price, (int, float)):
            errors.append(
                "config.小球图鉴[{}] 的 price（价格）必须是数字。".format(block_id))
        elif price < 0:
            errors.append(
                "config.小球图鉴[{}] 的 price（价格）不能是负数。".format(block_id))
    return errors


def collect_config_errors():
    """
    启动前收集 **全部** config 错误（不遇到第一个就停）。

    返回：中文错误字符串列表；空列表 = 配置没问题。
    任何一项收集器自己崩了，也会变成一条错误，不会挡住后面的收集器。
    """
    errors = list(getattr(config, "SKILL_CONFIG_ERRORS", []))
    errors.extend(getattr(config, "DESCRIPTION_ERRORS", []))
    collectors = (
        collect_polarity_errors,
        collect_skill_errors,
        collect_damage_errors,
        collect_effect_errors,
        collect_tag_errors,
        collect_implementation_errors,
        collect_skill_binding_errors,
        collect_cross_field_errors,
        collect_block_stat_errors,
    )
    for collector in collectors:
        try:
            errors.extend(collector())
        except Exception as exc:
            errors.append("{} 执行失败：{}".format(collector.__name__, exc))
    # 去重但保留顺序：同一个问题只显示一次
    return list(dict.fromkeys(errors))


def show_config_error_screen(errors):
    """
    在游戏开始前，用一个 pygame 窗口把所有配置错误列出来。

    只显示错误本身，不写“怎么改”；内容太长时可以用滚轮 / 方向键 / PageUp、
    PageDown 滚动，按 ESC 或点窗口关闭按钮退出。这个函数会自己初始化、
    最后退出 pygame；如果窗口打不开，会退回控制台打印全部错误。
    """
    errors = [str(error) for error in errors if str(error).strip()]
    if not errors:
        return
    try:
        pygame.init()
        pygame.display.set_caption("配置错误")
        info = pygame.display.Info()
        logical_w, logical_h = 1000, 720
        margin = 40
        max_w = (info.current_w - 100) if info.current_w > 0 else logical_w
        max_h = (info.current_h - 140) if info.current_h > 0 else logical_h
        scale = min(1.0, max_w / float(logical_w), max_h / float(logical_h))
        win_w = max(560, int(round(logical_w * scale)))
        win_h = max(420, int(round(logical_h * scale)))
        screen = pygame.display.set_mode((win_w, win_h))
        canvas = pygame.Surface((logical_w, logical_h))

        body_size = 18
        content_w = logical_w - margin * 2 - 24
        view_top = 104
        view_h = logical_h - view_top - 64
        visible_h = max(1, view_h - 20)

        # 先量每条错误换行后有多高，再把它们画到一张内容图上
        paragraphs = []
        for index, error in enumerate(errors, 1):
            text = "{}. {}".format(index, error)
            spans = ptext.layout(
                text, pos=(0, 0), fontsize=body_size, width=content_w,
                align=0, owidth=None, shadow=None)
            height = max((rect.bottom for _, rect, _ in spans), default=body_size)
            paragraphs.append((text, height))
        total_h = sum(height for _, height in paragraphs)
        total_h += 12 * max(0, len(paragraphs) - 1)
        # 多留一点高度，避免 ptext 的实际绘制高度和 layout 测量值有一两像素出入
        content = pygame.Surface((content_w, max(1, total_h + 100)), pygame.SRCALPHA)
        y = 0
        for text, height in paragraphs:
            image, _ = ptext.draw(
                text, pos=(0, y), surf=content, width=content_w,
                fontsize=body_size, color=(35, 35, 35),
                align=0, owidth=None, shadow=None)
            y += (image.get_height() if image is not None else height) + 12
        total_h = max(total_h, y)

        max_scroll = max(0, total_h - visible_h)
        scroll = 0
        clock = pygame.time.Clock()
        running = True
        while running:
            for event in pygame.event.get():
                if event.type == pygame.QUIT:
                    running = False
                elif event.type == pygame.KEYDOWN:
                    if event.key == pygame.K_ESCAPE:
                        running = False
                    elif event.key in (pygame.K_DOWN, pygame.K_s):
                        scroll = min(max_scroll, scroll + 40)
                    elif event.key in (pygame.K_UP, pygame.K_w):
                        scroll = max(0, scroll - 40)
                    elif event.key == pygame.K_PAGEDOWN:
                        scroll = min(max_scroll, scroll + visible_h)
                    elif event.key == pygame.K_PAGEUP:
                        scroll = max(0, scroll - visible_h)
                    elif event.key == pygame.K_HOME:
                        scroll = 0
                    elif event.key == pygame.K_END:
                        scroll = max_scroll
                elif event.type == pygame.MOUSEWHEEL:
                    scroll = max(0, min(max_scroll, scroll - event.y * 60))

            canvas.fill((246, 246, 246))
            pygame.draw.rect(
                canvas, (255, 255, 255),
                (margin, view_top, content_w + 20, view_h))
            pygame.draw.rect(
                canvas, (200, 200, 200),
                (margin, view_top, content_w + 20, view_h), 2)
            ptext.draw(
                "配置有错误，游戏没有开始",
                pos=(margin, 28), surf=canvas,
                fontsize=32, color=(170, 30, 30))
            ptext.draw(
                "共 {} 条错误".format(len(errors)),
                pos=(margin, 72), surf=canvas,
                fontsize=18, color=(90, 90, 90))

            if total_h > 0 and scroll < total_h:
                area = pygame.Rect(
                    0, scroll, content_w,
                    min(visible_h, total_h - scroll))
                if area.height > 0:
                    canvas.blit(content, (margin + 10, view_top + 10), area)

            if max_scroll > 0:
                track = pygame.Rect(
                    logical_w - margin - 4, view_top + 10, 6, visible_h)
                pygame.draw.rect(canvas, (225, 225, 225), track)
                thumb_h = max(
                    30, int(track.height * visible_h / float(total_h)))
                thumb_y = track.y + int(
                    (track.height - thumb_h) * scroll / float(max_scroll))
                pygame.draw.rect(
                    canvas, (150, 150, 150),
                    (track.x, thumb_y, track.w, thumb_h))

            ptext.draw(
                "滚轮 / 方向键 / PageUp PageDown 滚动    ESC 或关闭窗口退出",
                pos=(margin, logical_h - 36), surf=canvas,
                fontsize=16, color=(100, 100, 100))
            pygame.transform.smoothscale(canvas, (win_w, win_h), screen)
            pygame.display.flip()
            clock.tick(60)
    except Exception as exc:
        # 窗口打不开时退回控制台，至少让错误能看见
        print("配置错误（错误窗口打开失败：{}）".format(exc))
        for index, error in enumerate(errors, 1):
            print("{}. {}".format(index, error))
    finally:
        try:
            pygame.quit()
        except Exception:
            pass


def flush_pending_effects(ball, balls):
    """
    方块**刚解冻那一刻**调用：把冻住期间欠下的"延迟生效"效果补做一遍。

    参数：ball  —— 刚刚解冻的方块
          balls —— 场上所有方块（主程序的 小球列表；补做的烧伤要走
                   apply_burn_tick，它需要这个名单）
    返回：True = 这次还欠着一个"充能充满回血"（调用方负责真的把血加上，
          因为"回血多少、怎么加"那套算法写在 main() 里的充能机制旁边）；
          False = 没有这笔账。

    做哪些事：按 pending_effects 里记的账，一种一种补做，然后清空账本；
    另外把 pending_heal_hp 记下的"欠下的回血"一次性加回去。
    补做的内容和"没被冻住时直接做"完全一样，用的也是同一份 config 数值，
    所以"冻住时充满的充能球"和"没冻住时充满的充能球"回血一样多。

    注意：调用之前必须**已经**把 frozen 状态移除掉，否则补做的效果
    一看"还冻着"又会把自己记回账上、永远做不成。
    """
    # ---- 1. 先把账本抄一份下来、并把账本清空 ----
    # 必须"先抄再清"：清空之后再补做，补做的效果就不会重复记账，
    # 下次再被冻住时也不会把这次的旧账又算一遍。
    effects = list(ball["pending_effects"])
    ball["pending_effects"][:] = []
    # ---- 2. 欠下的"充能充满回血"：只报个数，由调用方真的加血 ----
    pending_charge_heal = "charge_heal" in effects
    # ---- 3. 欠下的"烧伤回血"：这里直接加（不需要别的东西配合） ----
    if ball["pending_heal_hp"] > 0:
        if ball["hp"] < ball["max_hp"]:
            pending_heal_before = ball["hp"]
            ball["hp"] = min(ball["max_hp"], ball["hp"] + ball["pending_heal_hp"])
            # 作战记录：解冻后补回冻住期间欠下的烧伤回血
            battle_record_hp(
                ball, pending_heal_before,
                "解冻后补做：冻住期间烧伤该回的 {} 点生命".format(
                    _br_number(ball["hp"] - pending_heal_before)))
        ball["pending_heal_hp"] = 0.0
    # ---- 3.5 欠下的"烧伤烧一次"（polarity = "delay" 的烧伤）：现在补烧 ----
    # 冻住期间倒计时照走，但到点先不烧、只记一笔；解冻这一刻按同样的算法烧一次。
    for _ in range(effects.count("burn_tick")):
        apply_burn_tick(ball, balls)
    # ---- 4. 欠下的"烈焰升级"：把冻住期间够条件但没做的升级补上 ----
    #（这里 ball 已经不带着 frozen 状态了，所以一定做得成）
    if "flame_upgrade" in effects:
        try_flame_upgrade(ball, balls)
    return pending_charge_heal


def nudge_axis_aligned_direction(ball):
    """
    防止方块沿“正横/正竖”直线反复来回、一直碰不到别的方块。

    当方块的速度方向正好是水平向右/向左，或垂直向上/向下时（也就是
    vx 或 vy 恰好有一个是 0），就把它当前的角度随机偏转 0.5~2 度。
    偏转幅度写在 config.py 的 DIRECTION_OFFSET_MIN_DEG / MAX_DEG 里。

    参数：
        ball —— 方块字典（里面有 vx、vy 速度）
    返回：无。会直接修改 ball["vx"] / ball["vy"]。
    """
    speed = math.hypot(ball["vx"], ball["vy"])
    # 完全静止（速度接近 0）时没有“方向”可言，不用偏转。
    if speed <= 0.001:
        return

    # 判断是不是正横/正竖：水平 = vy 约等于 0，垂直 = vx 约等于 0。
    # 用很小的容差，避免浮点运算把“真正的 0”误判成斜向。
    is_horizontal = abs(ball["vy"]) <= 0.000001
    is_vertical = abs(ball["vx"]) <= 0.000001
    if not is_horizontal and not is_vertical:
        return

    # 取当前速度方向的角度（弧度），然后随机偏转 0.5~2 度，方向可左可右。
    angle = math.atan2(ball["vy"], ball["vx"])
    offset_deg = random.uniform(
        config.DIRECTION_OFFSET_MIN_DEG,
        config.DIRECTION_OFFSET_MAX_DEG,
    )
    if random.random() < 0.5:
        offset_deg = -offset_deg
    angle += math.radians(offset_deg)

    # 用偏转后的角度重新生成速度，速度大小保持原来的 speed 不变。
    ball["vx"] = speed * math.cos(angle)
    ball["vy"] = speed * math.sin(angle)


def do_freeze(ball, seconds, prev_speed):
    """
    把某个方块"冻住"：这是"冰冻"状态生效的那一刻要做的事——
    立刻停住、按 config.STATUS_DEFS 里的"冰冻"配置算好解冻代价，
    然后施加"frozen"状态（剩余秒数 = seconds，由施术者给定）。

    参数：
        ball       —— 要被冻住的方块
        seconds    —— 冰冻持续秒数（施术者定的）
        prev_speed —— 冻住之前的速度大小（解冻时用它恢复运动，
                      来自它之前被"冰-减速"时记下的速度）
    """
    frozen_def = config.STATUS_DEFS["frozen"]
    # 冻住 = 完全不能动：速度立刻清零，之后每步也不让它动
    ball["vx"] = 0.0
    ball["vy"] = 0.0
    # 提前算好"解冻那一刻要损失的生命值"（基础值 + 最大生命的比例），
    # 存在状态的参数里，解冻时直接扣
    thaw_damage = (frozen_def["thaw_damage_base"]
                   + frozen_def["thaw_damage_ratio"] * ball["max_hp"])
    # 被撞飞的撞飞速度会随时间衰减：config 里写的是"每半秒衰减多少"，
    # 这里换算成"每秒钟衰减多少"，冻住期间每步按它衰减
    knock_decay_rate = frozen_def["freeze_knock_decay"] / 0.5
    set_status(ball, "frozen", seconds, {
        "orig_speed": prev_speed,            # 解冻时恢复运动用的速度
        "thaw_damage": thaw_damage,          # 解冻那一刻损失的生命值
        "knock_decay_rate": knock_decay_rate,  # 被撞飞的撞飞速度每秒衰减量
        "freeze_hit_count": 0,               # 本次冻住期间被冰块撞到的次数（清零重计）
        "frozen_elapsed": 0.0,               # 本次冻住已经持续了多少秒（每步累加，
                                             # 用来判断"超长冰冻"是否已经超过阈值）
        "uncap_logged": False,               # 是否已经记过"超过阈值、20% 上限取消"这条作战记录
    })


def thaw_per_hit_ratio(frozen_def):
    """
    “每被冰块撞一次，真正叠上去的比例”（相对最大生命）。

    配置里的 thaw_damage_hit_ratio 只是理论比例，还要再乘一层“冰冻倍率”
    thaw_damage_hit_ratio_multiplier（默认 0.9）才真正叠加：
        真实每次 = thaw_damage_hit_ratio × 冰冻倍率
    默认 0.45% × 0.9 = 0.405%；冰冻倍率写 1.0 = 不衰减，写 0 = 永远叠不上去。
    超过 20% 上限后的那档（thaw_damage_hit_ratio_over_cap_multiplier）
    也是乘在这个“真实每次”上，所以同样带着冰冻倍率。
    """
    ratio = max(0.0, frozen_def["thaw_damage_hit_ratio"])
    multiplier = max(0.0, frozen_def["thaw_damage_hit_ratio_multiplier"])
    return ratio * multiplier


def thaw_full_hit_count(frozen_def):
    """
    "叠加伤害到 20% 上限之前，有多少次被冰块撞是按全额叠加的"。

    规则：撞之前叠加伤害还没超过 thaw_damage_hit_ratio_cap 时，这一撞按全额算；
    把总量推过 20% 的那一撞也算全额（所以是"下限 + 1"）。
    每次的真实比例 = thaw_damage_hit_ratio × 冰冻倍率，默认 0.45% × 0.9 = 0.405%、
    20% 上限：20% ÷ 0.405% = 49.38… → 前 50 次全额
    （第 50 次把总量推到 20.25%，从第 51 次起才减半）。
    返回 0 = 每次比例或上限 ≤ 0（没有全额段）。
    """
    per_hit_ratio = thaw_per_hit_ratio(frozen_def)
    cap_ratio = frozen_def["thaw_damage_hit_ratio_cap"]
    if per_hit_ratio <= 0 or cap_ratio <= 0:
        return 0
    # 加一个极小值，避免 20% ÷ 0.5% = 40 这种整数被浮点误差算成 39
    return max(1, int(math.floor(cap_ratio / per_hit_ratio + 1e-9)) + 1)


def thaw_hit_damage_ratio(frozen_def, frozen_elapsed, freeze_hit_count):
    """
    算"解冻 / 碎冰"时，被冰块撞到的次数带来的额外损失比例（相对最大生命）。

    规则（数值都在 config.STATUS_DEFS["frozen"] 里）：
        · 叠到 thaw_damage_hit_ratio_cap（默认 20%）以前：每次加“真实比例”
          = thaw_damage_hit_ratio × thaw_damage_hit_ratio_multiplier
          （默认 0.45% × 0.9 = 0.405%）；
        · 超过 20% 以后：之后每次只加“真实比例” ×
          thaw_damage_hit_ratio_over_cap_multiplier（默认 0.405% × 0.5 = 0.2025%）；
        · 正常冰冻：总量最多只结算到 20%；
        · 超长冰冻：本次冻住超过 thaw_damage_uncap_seconds 秒后，20% 上限取消，
          按上面的"减速叠加"一直涨，最多结算到
          thaw_damage_hit_ratio_break（默认 100%；达到它时由 step_physics
          立刻解除冰冻）。
    注意：这里只算"按碰撞次数叠加"的那部分，不含解冻的基础伤害
    （thaw_damage_base + thaw_damage_ratio）；基础伤害在解冻分支里另加。
    """
    per_hit_ratio = thaw_per_hit_ratio(frozen_def)
    full_hit_count = thaw_full_hit_count(frozen_def)
    over_cap_multiplier = max(
        0.0, frozen_def["thaw_damage_hit_ratio_over_cap_multiplier"])
    if freeze_hit_count <= full_hit_count:
        hit_ratio = per_hit_ratio * freeze_hit_count
    else:
        hit_ratio = (per_hit_ratio * full_hit_count
                     + per_hit_ratio * over_cap_multiplier
                     * (freeze_hit_count - full_hit_count))
    if frozen_elapsed >= frozen_def["thaw_damage_uncap_seconds"]:
        return min(hit_ratio, frozen_def["thaw_damage_hit_ratio_break"])
    return min(hit_ratio, frozen_def["thaw_damage_hit_ratio_cap"])


def thaw_break_hit_count(frozen_def):
    """
    "碎冰伤害叠到 100% 需要被冰块撞多少次"：直接按配置算出来，
    返回整数次数（叠到或超过 100% 的那一次就算达到）。

    例如默认配置每次真实 0.45% × 0.9 = 0.405%、20% 以内全额、
    超过 20% 后按 0.5 倍、门槛 100%：
        前 50 次全额 = 20.25%；之后每次 +0.2025%；
        (100% − 20.25%) ÷ 0.2025% = 393.83… → 再 394 次，共 444 次。
    这个次数完全由 config.STATUS_DEFS["frozen"] 里的 thaw_damage_hit_ratio /
    thaw_damage_hit_ratio_multiplier / thaw_damage_hit_ratio_cap /
    thaw_damage_hit_ratio_over_cap_multiplier / thaw_damage_hit_ratio_break
    决定，改配置会自动变。
    返回 None = 超过 20% 后的倍率 ≤ 0（或每次比例 ≤ 0），永远叠不到门槛。
    """
    per_hit_ratio = thaw_per_hit_ratio(frozen_def)
    if per_hit_ratio <= 0:
        return None
    break_ratio = frozen_def["thaw_damage_hit_ratio_break"]
    if break_ratio <= 0:
        return 0
    cap_ratio = frozen_def["thaw_damage_hit_ratio_cap"]
    # 门槛还没到 20%：全部落在"全额叠加"段里
    if break_ratio <= cap_ratio:
        return max(1, int(math.ceil(break_ratio / per_hit_ratio - 1e-9)))
    full_hit_count = thaw_full_hit_count(frozen_def)
    full_ratio = per_hit_ratio * full_hit_count
    if full_ratio >= break_ratio:
        return full_hit_count
    over_cap_multiplier = max(
        0.0, frozen_def["thaw_damage_hit_ratio_over_cap_multiplier"])
    reduced_per_hit = per_hit_ratio * over_cap_multiplier
    if reduced_per_hit <= 0:
        return None
    extra_hits = int(math.ceil(
        (break_ratio - full_ratio) / reduced_per_hit - 1e-9))
    return full_hit_count + max(0, extra_hits)


def apply_ice_status(hit_ball, ice_block, ice_slow_seconds=None, freeze_seconds=None):
    """
    给目标施加“冰-减速/冰冻”效果。

    两种调用方式：
        · 内置 apply_freeze 技能：不传秒数，从 get_skill(施术者, "apply_freeze") 读；
        · 通用技能引擎的“冰冻”效果：直接把效果参数里的秒数传进来。

    规则：
        - 撞到目标 → 给目标施加 xx 秒"冰-减速"状态；
        - 如果目标已经有"冰-减速"状态 → 先把它删掉，改而给目标施加 xx 秒"冰冻"；
        - 如果目标已经有"冰冻"状态 → 不再重复施加（已经被冻住的方块由碰撞代码
          里单独处理冻住时间延长）；
        - 目标拥有特殊效果 immune_freeze → 不会吃到状态。
    """
    # 目标是否免疫冰冻：以特殊效果 "immune_freeze" 为准，不再看方块 id
    if has_effect(hit_ball, "immune_freeze"):
        return
    # 内置技能从技能配置里读秒数；通用效果由调用方直接传入秒数
    skill = get_skill(ice_block, "apply_freeze")
    if ice_slow_seconds is None or freeze_seconds is None:
        if skill is None:
            return
        if ice_slow_seconds is None:
            ice_slow_seconds = skill.get("ice_slow_seconds", 5.0)
        if freeze_seconds is None:
            freeze_seconds = skill.get("freeze_seconds", 3.0)
    # 已经被冻住了：不重复生效（等冻住时间走完再说）
    if has_status(hit_ball, "frozen"):
        return
    # 已经有"冰-减速"状态 → 删掉它，改而施加"冰冻"状态
    if has_status(hit_ball, "ice_slow"):
        # 把"被减速前的速度"从冰-减速状态里拿出来，交给冰冻状态
        # （解冻时要按这个速度恢复运动）
        old_slow = get_status(hit_ball, "ice_slow")
        prev_speed = old_slow["params"].get("orig_speed", 0.0)
        remove_status(hit_ball, "ice_slow")
        do_freeze(hit_ball, freeze_seconds, prev_speed)
        # 作战记录：冰冻技能生效（从"冰-减速"升级成"冰冻"）
        battle_record_event("{} 再次撞中 {}：改判为**冰冻** {} 秒（冰-减速结束）".format(
            ice_block["display_name"], hit_ball["display_name"],
            _br_number(freeze_seconds)))
        return
    # 第一次被碰到 → 施加"冰-减速"状态
    # 先记下"被减速前"的速度大小，状态结束 / 解冻时用这个速度恢复
    slow_def = config.STATUS_DEFS["ice_slow"]
    current_speed = (hit_ball["vx"] ** 2 + hit_ball["vy"] ** 2) ** 0.5
    # 速度 × (1 - 减速比例)：比例 0.3 就是速度变成原来的 70%
    hit_ball["vx"] *= (1 - slow_def["slow_ratio"])
    hit_ball["vy"] *= (1 - slow_def["slow_ratio"])
    set_status(hit_ball, "ice_slow", ice_slow_seconds, {
        "orig_speed": current_speed,   # 减速前的速度大小（状态结束恢复用）
        # 减速期间攻击力的“标准乘区加成”：-0.2 = 攻击力 -20%，
        # 结算时标准乘区 = 1 + (-0.2) = 0.8（见 current_attack_value）。
        "attack_bonus": -slow_def["attack_reduce_ratio"],
    })
    # 作战记录：冰-减速技能生效
    battle_record_event(
        "{} 撞中 {}：{} 获得**冰-减速** {} 秒（速度 -{}%、攻击力 -{}%）".format(
            ice_block["display_name"], hit_ball["display_name"], hit_ball["display_name"],
            _br_number(ice_slow_seconds),
            _br_number(slow_def["slow_ratio"] * 100),
            _br_number(slow_def["attack_reduce_ratio"] * 100)))


def apply_burn(ball, level, stacks, balls=None):
    """
    给某个方块施加"烧伤"状态（id = burn）。

    烧伤是一种"带等级 + 层数"的持续掉血状态，规则（数值全在 config.STATUS_DEFS["burn"] 里）：
        - 每过 tick_interval 秒（默认 1.2 秒；火焰方块 2.2 秒）烧一次：扣 烧伤等级 × 烧伤系数 的血，
          同时 烧伤层数 -1；
        - 层数烧到 0 就自动结束（所以"层数"可以理解为"还能烧几次"；
          "等级"决定每次烧掉多少血）。
    也就是：等级越高单次掉血越多，层数越多烧得越久。

    "获得 x 级 y 层的烧伤" = 累加：已经带着烧伤的方块，再获得时等级 +x、层数 +y
    （比如已经是 3 级 2 层，再获得 5 级 3 层 → 变成 8 级 5 层），
    等级、层数分别夹在 config 的 max_level / max_stacks（默认 999）之间；
    还没烧伤的方块 = 从 0 开始加，等于直接拥有 x 级 y 层。

    层数参数的特殊用法（给 0）：
        这是"只加等级、不改层数"的意思（和"自动补级"两码事，见下）。
        目标已经带着烧伤 → 等级照常 +x，层数保持不变（已有的层数继续烧）；
        目标还没烧伤 → 自动补上 1 层"点着"，让这级烧伤真的有火可烧
        （不会出现"有等级却一点层数都没有"的烧不起来的烧伤）。

    等级参数的特殊用法（给 0）：
        这是"只加层数、不加等级"的意思。
        目标已经带着烧伤、且强度不是 0 → 层数照常 +y，等级保持不变、不补级；
        目标当前的烧伤强度是 0（还没烧起来）→ 自动补上 1 级"点火"（只有 0 级的话
        每次烧 0 血等于白烧），再加上给的层数，直接烧起来。

    参数：
        ball   —— 要施加烧伤的方块（字典）
        level  —— 要累加的烧伤等级（上限在 config 的 max_level，默认 999）；
                  为 0 表示"只加层数、不加等级"（会自动补级，见上）
        stacks —— 要累加的烧伤层数（上限在 config 的 max_stacks，默认 999）；
                  为 0 表示"只加等级、不改层数"
        balls  —— 场上所有方块（可省略；传给"烈焰升级"扣血时走统一伤害入口用）

    烧伤不像"冰冻/冰-减速"那样有时间上限：它不会因为时间到期而解除，
    只靠层数烧完结束（施术者给多少层就烧多久，不是"持续几秒"）。
    """
    burn_def = config.STATUS_DEFS["burn"]
    # 等级、层数先四舍五入成整数，再夹在 0 ~ max 之间（上限 99 保证左下角/右下角
    # 的小数字最多 3 位，显示时会自动缩放、不会和别的数字挤在一起）。
    level = int(max(0, min(int(round(level)), burn_def["max_level"])))
    stacks = int(max(0, min(int(round(stacks)), burn_def["max_stacks"])))
    if level <= 0 and stacks <= 0:
        return  # 等级、层数都是 0：既没强度也没火，烧不起来，干脆不施加
    old_burn = get_status(ball, "burn")
    if old_burn:
        params = old_burn["params"]
        # 等级：只在"也给了等级"时才累加；等级给 0 = 只加层数不改等级，
        #       只有当目标的"烧伤强度"是 0（还没烧起来）时才补上 1 级，
        #       让新加的层真的有火可烧；目标已经带强度在烧 → 只加层数、不补级。
        if level > 0:
            params["level"] = min(params["level"] + level, burn_def["max_level"])
        elif params["level"] <= 0:
            params["level"] = 1
        # 层数：只在"也给了层数"时才累加；层数给 0 = 只加等级不改层数
        if stacks > 0:
            params["stacks"] = min(params["stacks"] + stacks, burn_def["max_stacks"])
    else:
        # 还没带着烧伤：必须"有等级能烧" + "有层数点火"才烧得起来。
        # 只给了层数（等级给 0）→ 自动补 1 级，否则 0 级算掉血 0、烧了白烧；
        # 只给了等级（层数给 0）→ 自动补 1 层"点着"，否则有等级却没有火。
        if level <= 0:
            level = 1
        if stacks <= 0:
            stacks = 1
        # 走通用的施加状态函数。剩下的层数到底烧多少次由 statuses 的周期结算。
        # 第一次"烧一层"要等多久：普通方块 = tick_interval；
        # 带特殊效果 immune_burn 的方块（默认火焰方块）间隔更慢
        # = tick_interval + burn_tick_extra（默认 1.2 + 1.0 = 2.2 秒）。
        # 否则第一层 1.2 秒就被烧掉、之后才 2.2 秒，与 help.md 的"实际间隔 2.2 秒"不符
        #（检查报告 M4）。
        first_tick = burn_def["tick_interval"]
        if has_effect(ball, "immune_burn"):
            first_tick += get_effect_param(
                ball, "immune_burn", "burn_tick_extra", 0.0)
        set_status(ball, "burn", 1e9, {
            "level": level,                                 # 烧伤等级：每次烧掉的血 = 等级 × 系数
            "stacks": stacks,                               # 烧伤层数：每被烧一次 -1，烧到 0 结束
            "tick_timer": first_tick,                       # 下一次烧的倒计时（秒），到点就烧一次
        })
    # 每次往方块身上叠加烧伤之后，顺手检查"烈焰升级"能不能触发：
    # 只有火焰方块（block_fire）会触发；条件够了自动消耗全部等级/层数升级（见 try_flame_upgrade）。
    try_flame_upgrade(ball, balls)


def try_flame_upgrade(ball, balls=None):
    """
    烈焰升级：拥有 flame_upgrade 技能的方块（当前是火焰方块）能触发的自动强化机制。

    规则（触发条件和效果数值全部在 config.py 的 FLAME_UPGRADE 里调，主程序不用动）：
        1. 它身上的"烧伤等级"和"烧伤层数"必须同时达到某一次升级的
           要求才能触发（默认：第 1 次 等级≥15 且 层数≥5；第 2 次 等级≥20
           且 层数≥10；第 3 次 等级≥60 且 层数≥20）；
        2. 达到条件的那一刻（一般发生在把它烧伤叠进去之后），自动消耗掉
           它身上**全部**的烧伤等级与层数（烧伤状态直接结束），完成这一次升级；
        3. 升级必须按顺序 1 → 2 → 3 进行，总共最多 3 次，升满后不再触发；
        4. 只有拥有 flame_upgrade 技能的方块能升级，其他方块（哪怕
           带着烧伤）永远不会触发。

    三次升级的效果（默认数值都在 config.FLAME_UPGRADE 里调）：
        第 1 次：本局航行速度（speed，图鉴里那个巡航速度）提升，
                 立即失去生命；
        第 2 次：最大生命 +、当前生命 +、基础攻击力 +；
        第 3 次：受到的碰撞伤害（基础伤害）减少；烧伤层数每次 -1
                 （被烧一次）时恢复生命。

    触发时机：apply_burn 每次往方块身上叠加烧伤之后都会调用本函数
    （函数开头会拦掉没有 flame_upgrade 技能的方块），所以条件一到，升级自动发生、无需玩家操作。

    冰冻规则（"冻结结束后生效"）：
    升级是**好事**（给自己加强），所以方块被冻住时不能升级——
    条件够了也先记在账上（写进 pending_effects），等解冻那一刻
    由 flush_pending_effects 自动补做一次，不会白叠烧伤。

    参数：ball  —— 要检查/升级的方块
          balls —— 场上所有方块（可省略；第 1 次升级的"失去生命"代价
                   要走 apply_damage_to_ball，闪避发护盾时要用这份名单）
    """
    if not has_skill(ball, "flame_upgrade"):
        return                           # 烈焰升级只给拥有这个技能的方块
    # 被冻住时：现在不升级，先记账（同一种效果只记一笔），解冻时补做。
    # 注意这里必须写在"检查条件"之前，否则冻住期间叠的烧伤会白白浪费掉。
    if has_status(ball, "frozen"):
        if "flame_upgrade" not in ball["pending_effects"]:
            ball["pending_effects"].append("flame_upgrade")
        return
    upgrade_list = config.FLAME_UPGRADE  # 三次升级的配置（config.py 里调）
    idx = ball["flame_upgrade"]           # 已经完成的升级次数（0/1/2/3，见方块创建时的初始值）
    if idx >= len(upgrade_list):
        return                            # 3 次都用完了，不管烧伤怎么叠都不再升级
    upgrade = upgrade_list[idx]           # 本次要尝试的"下一次"升级（按顺序来）
    burn = get_status(ball, "burn")       # 火焰方块身上的烧伤状态
    if burn is None:
        return                            # 没带烧伤，等级/层数为 0，条件自然不成立
    params = burn["params"]
    # 等级、层数要同时达标才算"满足条件"
    if (params["level"] < upgrade["needs_level"]
            or params["stacks"] < upgrade["needs_stacks"]):
        return                            # 还差一点，先不升级
    # ── 条件满足：消耗全部烧伤等级与层数（烧伤直接结束），并记下升级次数 ──
    remove_status(ball, "burn")
    ball["flame_upgrade"] = idx + 1
    # AI 日志：U 行 = 烈焰升级（第几次升级；升级改的速度/攻击/回血等随后生效）
    ai_log("U", ball.get("log_id", 0), idx + 1)
    # 作战记录：烈焰升级（写明是第几次，以及消耗掉了身上的烧伤）
    battle_record_event("{} 触发**烈焰升级**（第 {} 次）：消耗掉身上全部烧伤".format(
        ball["display_name"], idx + 1))
    # ── 按"第几次升级"分别执行对应的效果（数值都在 config.FLAME_UPGRADE 里调） ──
    if idx == 0:
        # 第 1 次：航行速度（speed）提升 +speed_bonus，立即失去 hp_cost 点生命
        ball["speed"] += upgrade["speed_bonus"]
        upgrade_hp_before = ball["hp"]
        # “立即失去生命”也是掉血：走统一伤害入口（伤害区分 = 失去生命）。
        # 这样“失去生命(时) / 生命减少(时)”技能能正确触发，闪避/护盾规则也一致。
        apply_damage_to_ball(
            ball, upgrade["hp_cost"], "烈焰升级第 1 次的代价",
            balls if balls is not None else [ball],
            damage_kind=DAMAGE_KIND_LOSE_LIFE,
            damage_source=DAMAGE_SOURCE_BLOCK,
            attacker=None)
        # 作战记录：第 1 次升级的"掉血代价"
        battle_record_hp(ball, upgrade_hp_before,
                         "烈焰升级第 1 次的代价（升级会掉 {} 点生命）".format(
                             _br_number(upgrade["hp_cost"])))
        # 升级那一刻就把当前速度也拉到新的巡航速度（方向不变），提速立竿见影；
        # 之后"速度回归"机制也会把速度稳定在新 speed 上（见 step_physics 的速度回归段）
        current_speed = (ball["vx"] ** 2 + ball["vy"] ** 2) ** 0.5
        if current_speed > 0.001:
            scale_ratio = ball["speed"] / current_speed
            ball["vx"] *= scale_ratio
            ball["vy"] *= scale_ratio
        else:
            # 万一升级那一刻它恰好没在动（理论上战斗里不会发生），随便给个方向跑起来
            random_angle = random.uniform(0, 2 * math.pi)
            ball["vx"] = ball["speed"] * math.cos(random_angle)
            ball["vy"] = ball["speed"] * math.sin(random_angle)
    elif idx == 1:
        # 第 2 次：最大生命 +max_hp_bonus、当前生命 +hp_bonus、基础攻击力 +attack_bonus
        ball["max_hp"] += upgrade["max_hp_bonus"]
        upgrade_heal_before = ball["hp"]
        ball["hp"] = min(ball["max_hp"], ball["hp"] + upgrade["hp_bonus"])
        ball["attack"] += upgrade["attack_bonus"]
        # 作战记录：第 2 次升级的"加生命"（会弹绿色回血数字）。
        # 以前这里漏了 battle_record_hp，记录里只看得到"触发烈焰升级"、
        # 看不到这次回血；第 1 次（掉血代价）和第 3 次（烧伤回血）都有记（检查报告 M10）。
        battle_record_hp(
            ball, upgrade_heal_before,
            "烈焰升级第 2 次的奖励（生命上限 +{}、当前生命 +{}、攻击力 +{}）".format(
                _br_number(upgrade["max_hp_bonus"]),
                _br_number(upgrade["hp_bonus"]),
                _br_number(upgrade["attack_bonus"])))
    else:
        # 第 3 次：受到的碰撞伤害（基础伤害）减 collision_damage_reduce；
        # 烧伤层数每次 -1（被烧一次）恢复 burn_heal_hp 生命（见烧伤周期结算）
        ball["collision_damage_reduce"] += upgrade["collision_damage_reduce"]
        ball["burn_heal_hp"] += upgrade["burn_heal_hp"]


def format_battle_time(total_seconds):
    """
    把已经过去的秒数格式化成"分:秒"的文字（面板右上角比赛计时器用）。
    例如：0 秒 → "00:00.00"，65 秒 → "01:05.00"，3661 秒 → "61:01.00"。
    秒精确到 0.01 秒（显示两位小数，不满 0.01 秒不显示），分钟不足两位时补零。
    """
    t = max(0.0, float(total_seconds))
    total_centis = int(t * 100)   # 把秒换算成"百分之一秒"，取整 = 精确到 0.01 秒
    minutes = total_centis // 6000          # 每 6000 个百分之一秒 = 1 分钟
    seconds = (total_centis % 6000) / 100.0  # 余下的百分之一秒转回"秒"
    return "{:02d}:{:05.2f}".format(minutes, seconds)


def make_coin_fallback_icon(size_px):
    """
    金币贴图加载失败时的"备用金币图标"：直接画一个金色圆片，不依赖任何外部文件。

    为什么需要它：金币图标是 textures\\ui\\coin.png，万一玩家把贴图删了/文件坏了，
    主界面右上角不能只剩一个孤零零的数字；用这个画出来的圆片顶上，
    金币数量仍然看得懂，游戏也照常启动。
    """
    size_px = max(8, int(size_px))
    surface = pygame.Surface((size_px, size_px), pygame.SRCALPHA)
    center = size_px / 2.0
    outer_radius = max(4, int(size_px * 0.48))
    # 由外到内三层：深金边 → 金色币面 → 浅金高光，看起来像一个简化的金币
    pygame.draw.circle(surface, (120, 78, 10),
                       (int(center), int(center)), outer_radius)
    pygame.draw.circle(surface, (225, 165, 45),
                       (int(center), int(center)), max(2, int(outer_radius * 0.84)))
    pygame.draw.circle(surface, (255, 232, 160),
                       (int(center), int(center)), max(1, int(outer_radius * 0.42)))
    return surface


def build_main_menu_background(width_px, height_px):
    """
    生成"游戏主界面"的背景图片：一张从上到下的渐变图（上深下浅）。

    为什么单独做一张图、只生成一次：主界面每帧都要铺满整个窗口，
    如果每帧都逐行算颜色会很浪费；渐变颜色只和窗口大小有关，
    所以在进主循环之前生成一次，之后每帧直接贴上去就行。

    参数：
        width_px  —— 背景图宽度（画布像素，已经乘过超采样倍数）
        height_px —— 背景图高度（画布像素，已经乘过超采样倍数）
    返回：一张和画布同样大小的 pygame.Surface。
    """
    # 先只做一列（宽 1 像素）从上到下的渐变，再横向拉伸成整张图：
    # 比逐个像素画整张图快得多，颜色过渡也很平滑。
    column = pygame.Surface((1, max(1, height_px)))
    top = config.MAIN_MENU_BG_TOP_COLOR
    bottom = config.MAIN_MENU_BG_BOTTOM_COLOR
    last_y = max(1, height_px - 1)
    for y in range(height_px):
        # t = 0 在最上面、t = 1 在最下面，按 t 从"上方颜色"渐变到"下方颜色"
        t = y / last_y
        color = (
            int(round(top[0] + (bottom[0] - top[0]) * t)),
            int(round(top[1] + (bottom[1] - top[1]) * t)),
            int(round(top[2] + (bottom[2] - top[2]) * t)),
        )
        column.set_at((0, y), color)
    return pygame.transform.smoothscale(column, (max(1, width_px), max(1, height_px)))


def arena_block_min_price(block_id):
    """
    赌斗场生成阵容时，一个"图鉴方块"最低要花多少钱（用来判断预算还够不够）。

    为什么要单独算"最低价"：有些方块的真实价格要等它生成出来、和别的方块连上绳子
    之后才能确定，所以生成时先用一个绝对不会超过实际价格的估算值来挑方块，
    这样就不会出现"生成完才发现超预算"的情况。

    规则：
        · 电极方块：会变成一对正/负极，并自动用导线连起来，所以价格 =
          正极价 + 负极价 + 一条导线价 + 正负极连接加成；
        · 正极方块：单独一个正极没有负极配合，按"孤独正极折扣"算；
        · 其他方块（负极、普通、守卫、冰冻、火焰）：按图鉴基础价算。
    """
    data = config.小球图鉴[block_id]
    base_price = float(data.get("price", 0.0))
    if has_skill(block_id, "spawn_electrode"):
        skill = get_skill(block_id, "spawn_electrode") or {}
        positive_id = skill.get("positive_block", "block_positive")
        negative_id = skill.get("negative_block", "block_negative")
        positive_price = float(
            config.小球图鉴.get(positive_id, {}).get("price", 0.0))
        negative_price = float(
            config.小球图鉴.get(negative_id, {}).get("price", 0.0))
        wire_price = float(config.ROPE_DEFS.get("wire", {}).get("price", 0.0))
        return (positive_price + negative_price + wire_price
                + config.ARENA_POLE_CONNECTION_BONUS)
    if is_positive_pole(block_id) and not is_negative_pole(block_id):
        return base_price * config.ARENA_LONELY_POSITIVE_PRICE_FACTOR
    return base_price


def arena_effective_prices(balls, ropes):
    """
    算出赌斗场里一组方块/绳子的"实际价格"。返回值里的价格已经算上了特殊规则。

    参数：
        balls —— 方块列表（每个是普通的方块字典）
        ropes —— 绳子列表（每条是普通的绳子字典）

    计价规则：
        1. 每个方块先按图鉴里的 price 算，每条绳子先按 ROPE_DEFS 里的 price 算；
        2. 赌斗场计价时，**被同一条绳子连起来的方块算同一个"价格集团"**
           （普通绳子和导线都算，因为赌斗场关心的是"它们有没有连在一起"）；
        3. 一个价格集团里同时有正极和负极 → 额外加
           config.ARENA_POLE_CONNECTION_BONUS（连起来能充能、放电球，所以更值钱）；
           这笔钱平均加到集团里的每一条绳子上（单看绳子的 arena_price 也能看出来）；
        4. 一个价格集团里有正极、却没有负极 → 集团里的**正极方块**和**绳子**都打
           config.ARENA_LONELY_POSITIVE_PRICE_FACTOR 折（没有负极配合，正极很弱）；
           集团里其它方块不跟着打折。

    返回：(总价, {方块 id: 实际价格}, {绳子 id: 实际价格})
        字典的键用 id(方块)/id(绳子)，和游戏里其它按对象编号的地方保持一致。
    """
    ball_ids = {id(ball) for ball in balls}
    ball_prices = {id(ball): float(ball.get("price", 0.0)) for ball in balls}
    rope_prices = {id(rope): float(rope.get("price", 0.0)) for rope in ropes}
    # 先按"所有绳子"建连接表：两端都在这一组方块里的绳子才算数
    adjacency = {id(ball): [] for ball in balls}
    for rope in ropes:
        ball_a = rope.get("ball_a")
        ball_b = rope.get("ball_b")
        if id(ball_a) not in ball_ids or id(ball_b) not in ball_ids:
            continue
        adjacency[id(ball_a)].append(ball_b)
        adjacency[id(ball_b)].append(ball_a)
    total = 0.0
    visited = set()
    for start_ball in balls:
        if id(start_ball) in visited:
            continue
        # 广度优先找出这一个"价格集团"
        group = [start_ball]
        visited.add(id(start_ball))
        queue = [start_ball]
        while queue:
            current = queue.pop(0)
            for neighbor in adjacency[id(current)]:
                if id(neighbor) in visited:
                    continue
                visited.add(id(neighbor))
                group.append(neighbor)
                queue.append(neighbor)
        group_ids = {id(ball) for ball in group}
        group_ropes = [
            rope for rope in ropes
            if id(rope.get("ball_a")) in group_ids
            and id(rope.get("ball_b")) in group_ids
        ]
        has_positive = any(is_positive_pole(ball) for ball in group)
        has_negative = any(is_negative_pole(ball) for ball in group)
        if has_positive and has_negative:
            # 正负极连在同一个集团里：额外价格加到"集团里的绳子"上，
            # 这样单看每条绳子的 arena_price 也能看出这条连接值多少钱。
            bonus = config.ARENA_POLE_CONNECTION_BONUS
            if group_ropes:
                share = bonus / len(group_ropes)
                for rope in group_ropes:
                    rope_prices[id(rope)] += share
            else:
                total += bonus
        elif has_positive and not has_negative:
            # 没有负极配合：正极本身和集团里的绳子都很便宜；
            # 集团里其它方块（普通/守卫/冰冻/火焰）不跟着打折。
            factor = config.ARENA_LONELY_POSITIVE_PRICE_FACTOR
            for ball in group:
                if is_positive_pole(ball):
                    ball_prices[id(ball)] *= factor
            for rope in group_ropes:
                rope_prices[id(rope)] *= factor
    total += sum(ball_prices.values()) + sum(rope_prices.values())
    return total, ball_prices, rope_prices


def main():
    """
    游戏主函数：程序真正干活的地方都从这里开始。
    """
    try:
        # ---------- 第零步之前：先把 config 里最容易写错的设置检查一遍 ----------
        # 先“收集全部错误”（不是遇到第一个就停）：只要有一处错，就开一个
        # 错误窗口把所有错误一次列出来，游戏不进入主循环。
        config_errors = collect_config_errors()
        if not config_errors:
            # 兜底：万一收集器漏了某项，旧校验函数仍会拦住（正常不会触发）
            try:
                validate_polarity_settings()
                validate_skill_settings()
                validate_effect_settings()
            except ValueError as exc:
                config_errors = [line for line in str(exc).splitlines() if line.strip()]
        if config_errors:
            if IS_SELF_TEST:
                # 自动测试模式不弹交互窗口，直接把全部错误打到控制台
                print("配置错误，游戏没有开始：")
                for index, error in enumerate(config_errors, 1):
                    print("{}. {}".format(index, error))
            else:
                show_config_error_screen(config_errors)
            finish_run_log("配置错误，游戏未开始")
            finish_ai_log("config_error")
            return

        # ---------- 第零步：藏起黑色控制台窗口 ----------
        # 双击"启动游戏.bat"时会执行到这里，把黑窗口藏起来，只留游戏窗口。
        # 自动测试模式（--selftest）下不藏，方便看测试结果。
        if HIDE_CONSOLE and not IS_SELF_TEST:
            显示或隐藏控制台(False)

        # ---------- 第一步：初始化 pygame ----------
        pygame.init()   # 打开 pygame，准备画图
        log("第一步：pygame 初始化完成", "启动")

        # ---------- 第二步：创建游戏窗口（战斗场景 + 下方面板 + 右侧侧边栏） ----------
        # 窗口分成三块：
        #   左上部分 = 战斗场景：宽 800、高 600，四周有黑色墙壁（战斗平台），
        #              方块、火焰区、墙壁都只在这里出现；
        #   左下部分 = "面板"：宽 = 战斗场景宽（800），
        #              高 = 战斗场景高 ÷ 2（300），放暂停/计时/重置等操作控件，
        #              只铺淡灰色当基地（颜色在 config.py 的 PANEL_BG_COLOR 里调）；
        #              只有血条、buff栏、伤害/回血数字可以穿过战斗场景的下墙、
        #              显示到这片区域里（见画画面部分：
        #              战斗内容画在"裁切区"里，血条/buff栏/伤害/回血数字在裁切外画）；
        #   右侧 = 侧边栏（参战名单栏）：宽 = config.SIDEBAR_WIDTH（默认 260），
        #          高 = 整个窗口高度；最上面是固定标题栏（显示"面板"），
        #          下面是可以滚动的内容区（开局前/战斗中显示阵营和方块名单）。
        # 所有控件、判定都按"逻辑尺寸"算，最后统一缩放显示（见下面窗口适配屏幕）。
        battle_width = 800     # 战斗场景宽（像素，逻辑尺寸）
        battle_height = 600    # 战斗场景高（像素，逻辑尺寸）
        panel_height = battle_height // 2   # 面板高 = 战斗场景高 ÷ 2 = 300
        sidebar_width = config.SIDEBAR_WIDTH  # 右侧侧边栏宽（像素，逻辑尺寸）
        # 逻辑窗口 = (战斗场景宽 + 侧边栏宽) × (战斗场景高 + 面板高) = 1060 × 900
        window_size = (battle_width + sidebar_width, battle_height + panel_height)

        # ---- 窗口自动适配屏幕大小（防止标题栏被挤出屏幕） ----
        # 游戏里所有位置、按钮、方块都按上面的"逻辑尺寸"（1060 × 900）计算，
        # 但实际创建的窗口会根据当前屏幕分辨率整体缩小（屏幕放得下就原样）。
        # 为什么缩：屏幕不够高时（比如 1366×768 的笔记本），900 高的窗口
        # 会把标题栏（最小化/关闭按钮）顶出屏幕上方，看不到也没法点。
        # 缩小后画面整体等比例变小，所有内容（方块、按钮、文字）一起缩小，
        # 布局和比例完全不变，只是看起来小一点。
        # 先问系统"屏幕有多大"（pygame.display.Info() 必须在 init 之后调用）。
        桌面信息 = pygame.display.Info()
        if 桌面信息.current_w > 0 and 桌面信息.current_h > 0:
            # 上下左右留出边距（像素）：上面要露出标题栏（约 32 像素高）、
            # 下面要躲开任务栏（约 48 像素高），再各留一点余量，
            # 保证窗口整体完全露在屏幕范围内。
            屏幕水平边距 = 80
            屏幕垂直边距 = 130
            # 两个方向各算一个"窗口要缩到多大才放得下"的比例，取更小的那个，
            # 再和 1.0 取最小 = 屏幕够大时完全不缩（保持 1060 × 900）。
            窗口缩放比 = min(1.0,
                            (桌面信息.current_w - 屏幕水平边距) / window_size[0],
                            (桌面信息.current_h - 屏幕垂直边距) / window_size[1])
        else:
            窗口缩放比 = 1.0   # 极少数环境查不到屏幕尺寸：不缩放，按逻辑尺寸建窗
        # 实际窗口尺寸 = 逻辑尺寸 × 缩放比（四舍五入成整数像素，至少 1 像素）
        实际窗口宽 = max(1, int(round(window_size[0] * 窗口缩放比)))
        实际窗口高 = max(1, int(round(window_size[1] * 窗口缩放比)))
        窗口尺寸 = (实际窗口宽, 实际窗口高)
        # 鼠标换算比例：鼠标事件给的是"实际窗口像素"坐标，要乘回这个比例
        # 才是游戏逻辑坐标。x、y 分开算（用各自的实际像素），
        # 避免四舍五入造成细微偏差。只在窗口缩小（缩放比 < 1）时才有意义。
        鼠标比例x = window_size[0] / 实际窗口宽
        鼠标比例y = window_size[1] / 实际窗口高
        # 屏幕缩放比例：逻辑坐标 → 实际窗口坐标。
        # 方案A 的文字最后直接画在实际窗口上，需要用它把逻辑坐标/字号
        # 换算成窗口像素（x、y 分开算，避免四舍五入造成偏差）。
        window_scale_x = 实际窗口宽 / window_size[0]
        window_scale_y = 实际窗口高 / window_size[1]

        def 逻辑鼠标位置():
            """把鼠标的"实际窗口坐标"换算成"游戏逻辑坐标"（窗口缩小显示时用）。"""
            x, y = pygame.mouse.get_pos()
            return (x * 鼠标比例x, y * 鼠标比例y)

        # set_mode 就是"创建一个窗口"，以后所有画面都画在这个窗口里。
        # 创建"缩小后的实际窗口"，每帧把画面平滑缩小到这个窗口里显示
        # （见主循环最后 smoothscale 那一步）。
        # 加上"垂直同步"（vsync=1）：画面刷新会跟显示器刷新对齐
        # （普通 60Hz 屏就是每秒 60 次），帧间隔完全均匀，
        # 慢速方块缓慢爬行时画面也不再一顿一顿。
        # 用 try 包一层：万一这台电脑的显卡驱动不支持垂直同步，
        # 会自动退回普通的窗口模式，游戏照常能玩，不会报错。
        try:
            screen = pygame.display.set_mode(窗口尺寸, vsync=1)
        except pygame.error:
            screen = pygame.display.set_mode(窗口尺寸)
        # 设置窗口标题（显示在窗口最上面的标题栏）
        pygame.display.set_caption("方块战斗")
        # 设置窗口标题栏的图标（一个白色小方块，和场景风格一致）
        pygame.display.set_icon(图标方块())

        # 超采样画布：画游戏时先画在这张 superscale 倍大的画布上，
        # 每帧画完后"平滑缩小"到窗口再显示。
        # 为什么要这样做？方块速度慢时，一帧只移动零点几个像素，
        # 直接画在窗口上会被四舍五入成"停几帧、跳一格"，看起来一顿一顿；
        # 先画大再缩小，缩小过程会自动把半个像素混出过渡色，
        # 慢速移动看起来就是连续平滑的。倍数在 config.py 的 SUPERSCALE 里调。
        # 窗口被缩小显示时（见上面"窗口自动适配屏幕"），这个倍数要重新算：
        # 让"画布 → 窗口"的缩小倍数恰好是整数（3 倍、4 倍……）。
        # 为什么必须整数倍：pygame 对整数倍缩小有专门的清晰算法；
        # 不是整数倍时（比如从 1600×1800 缩到 652×734，约 2.45 倍），
        # 文字笔画会被插值糊掉，看起来发虚——这就是"窗口变小后文字变糊"的原因。
        # 所以这里把倍数换成"带小数的数"（用户这台电脑上是 2.446），
        # 画布 = 逻辑尺寸 × 它，缩小到窗口恰好整 3 倍，文字保持清晰锐利。
        # 窗口没缩小（缩放比 = 1）时保持 config 里的原倍数，行为和以前完全一样。
        superscale = config.SUPERSCALE
        if 窗口缩放比 < 1.0:
            # 向上取整得到"整数缩小倍数"：例如原倍数 2 ÷ 缩放比 0.8156
            # = 2.45，向上取整为 3 —— 画布就是窗口的 3 倍大，3:1 缩到窗口。
            整数缩小倍数 = math.ceil(config.SUPERSCALE / 窗口缩放比)
            # 方案B：内部画布直接使用"实际窗口尺寸 × 整数缩小倍数"，
            # 保证 smoothscale 每次都是严格整数倍缩小，不会因为四舍五入
            # 出现 2.999 倍 / 3.001 倍这种非整数缩放，文字更清晰。
            superscale = 实际窗口宽 * 整数缩小倍数 / window_size[0]
            internal_screen = pygame.Surface(
                (实际窗口宽 * 整数缩小倍数, 实际窗口高 * 整数缩小倍数))
        else:
            # 窗口没有缩小：内部画布 = 逻辑尺寸 × config.SUPERSCALE。
            # 因为窗口尺寸 = 逻辑尺寸，所以缩小倍数就是整数 SUPERSCALE。
            internal_screen = pygame.Surface(
                (round(window_size[0] * superscale),
                 round(window_size[1] * superscale)))

        # 运行日志：把"窗口和画布是怎么算出来的"记下来。
        # 万一以后出现"字糊了 / 窗口太大出屏幕"这类显示问题，看这几行就能知道当时的实际数值。
        if 桌面信息.current_w > 0 and 桌面信息.current_h > 0:
            屏幕尺寸文字 = "{}×{}".format(桌面信息.current_w, 桌面信息.current_h)
        else:
            屏幕尺寸文字 = "查不到（按不缩放处理）"
        log("第二步：游戏窗口创建完成——屏幕 {}，窗口 {}×{}，逻辑画面 {}×{}，"
            "屏幕缩放比 {:.3f}，超采样倍数 {:.3f}".format(
                屏幕尺寸文字, 实际窗口宽, 实际窗口高,
                window_size[0], window_size[1], 窗口缩放比, superscale), "启动")
        # AI 日志：E 行 INIT = 窗口就绪（实际窗口尺寸、超采样倍数）
        ai_log("E", "INIT", "{}x{}".format(实际窗口宽, 实际窗口高),
               "{:.3f}".format(superscale))

        # ---------- 第三步：准备一个时钟 ----------
        # 时钟用来控制画面刷新速度（每秒 60 帧，动画才流畅）
        clock = pygame.time.Clock()

        # ---------- 第四步：画平台需要的"墙壁"参数 ----------
        # 平台四周有一条黑色的粗边框，当作小方块会撞到的"墙壁"。
        # 墙的厚度（像素）。边框越厚，像素卡通感越明显。
        墙壁厚度 = 16
        # 四周墙壁的碰撞箱：每条黑边都是一个矩形碰撞箱。
        # 方块撞到墙壁碰撞箱，就会发生反弹（碰撞箱之间的碰撞判定）。
        # 注意：墙壁只围住"上半部分的战斗场景"（高 = battle_height），
        # 下半部分的面板没有墙（也没有单位），方块永远到不了那里。
        墙壁碰撞箱列表 = [
            pygame.Rect(0, 0, battle_width, 墙壁厚度),                        # 上墙
            pygame.Rect(0, battle_height - 墙壁厚度, battle_width, 墙壁厚度), # 下墙
            pygame.Rect(0, 0, 墙壁厚度, battle_height),                        # 左墙
            pygame.Rect(battle_width - 墙壁厚度, 0, 墙壁厚度, battle_height), # 右墙
        ]
        # 小方块可以活动的范围（白底区域）：
        # 左边界、右边界、上边界、下边界（单位：像素）
        # 下边界 = 战斗场景下墙的内侧，所以方块永远只在战斗场景里活动。
        活动范围 = pygame.Rect(
            墙壁厚度, 墙壁厚度,
            battle_width - 墙壁厚度 * 2,
            battle_height - 墙壁厚度 * 2,
        )

        # ---------- 第五步：准备"开始游戏"/"开始赌斗"文字 ----------
        # 文字用 ptext 来画：不用自己建字体、不用自己渲染图片，
        # ptext 会自动缓存同一种文字，鼠标指上去换颜色时也只重新画一次。
        # 字体在 config.py 的 FONT_NAME 里调（默认微软雅黑）。
        # 注意：画面先画在 superscale 倍大的画布上再缩小，
        # 所以字号要自己先 × superscale（和以前一样），
        # 缩小后看起来才正好是 START_TEXT_FONT_SIZE 那么大。
        #
        # 自定义模式显示"开始游戏"，赌斗场显示"开始赌斗"：
        # 两段文字的宽度不同，判定区也不一样，所以这里各量一份，
        # 主循环每帧按当前模式挑一份用（见当前开始布局）。
        开始字号 = config.START_TEXT_FONT_SIZE * superscale

        def build_start_layout(text):
            """
            量出一段"开始"文字的大小、绘制位置和鼠标判定区。

            参数：text —— 要显示的文字（"开始游戏"或"开始赌斗"）
            返回：{"text": 文字, "font_size": 画布字号,
                   "draw_pos": 画布上的左上角坐标, "rect": 逻辑坐标的判定区}
            """
            # 小坑：ptext.layout 要求 align/owidth/shadow 显式传，
            # 而且必须和真正画文字时用一模一样的参数，量出来才准确。
            measure = ptext.layout(
                text, pos=(0, 0), align=0, owidth=None, shadow=None,
                fontsize=开始字号, bold=True)
            width = max(r.right for _, r, _ in measure)    # 文字宽度（画布像素）
            height = max(r.bottom for _, r, _ in measure)  # 文字高度（画布像素）
            # 文字左上角放在"战斗场景"正中间（先用显示尺寸算，再乘 superscale 才是画布坐标）。
            # 注意：这里要算战斗场景的高（battle_height），而不是整个窗口的高——
            # 窗口下半部分的面板不放任何单位。
            position = (
                (battle_width - width // superscale) // 2,
                (battle_height - height // superscale) // 2,
            )
            # 判定区：一个看不见的矩形，紧紧包住文字，周围再放宽 10 像素，
            # 这样鼠标在文字边上一点也算"指到文字"了（全部用显示尺寸计算）。
            rect = pygame.Rect(
                position[0] - 10, position[1] - 10,
                width // superscale + 20,
                height // superscale + 20,
            )
            return {
                "text": text,
                "font_size": 开始字号,
                "draw_pos": (position[0] * superscale, position[1] * superscale),
                "rect": rect,
            }

        开始布局普通 = build_start_layout(config.START_TEXT)
        开始布局赌斗 = build_start_layout(config.ARENA_START_TEXT)
        # 主循环每帧根据 arena_mode 重新赋值（赌斗场里用 开始布局赌斗）。
        当前开始布局 = 开始布局普通

# 参战名单：每个方块写一行 ("显示名字", (坐标), 'id')，设置说明见 help.md 的"参战名单"一节。
        参战名单 = [
            ("普通方块A1", (100, 400), "block_1"),
            ("普通方块A2", (250, 400), "block_1"),
            ("普通方块B1", (550, 400), "block_1"),
            ("普通方块B2", (700, 400), "block_1"),
        ]
        # 绳子初始阵容：每条绳子连接两个方块（用参战名单里的显示名字），
        # 以后想改初始连接，直接在这里增删即可，和 ROPE_DEFS 的“格子”一样方便。
        rope_setup = [
            ("default_rope_0", "普通方块A1", "普通方块A2"),
            ("default_rope_1", "普通方块B1", "普通方块B2"),
        ]
        # 初始队伍：A 组两个方块同队，B 组两个方块同队。
        initial_team_map = {
            "普通方块A1": "A",
            "普通方块A2": "A",
            "普通方块B1": "B",
            "普通方块B2": "B",
        }

        # ---------- 第七步：根据名单把所有方块都做出来 ----------
        # 每个方块都装进一个"盒子"（Python 里叫字典），再全部放进 小球列表。
        # 以后想对某个方块做任何事，只要从列表里把它找出来改它的数据就行。
        # 注意：方块之间暂时不碰撞，只撞墙（等以后的版本再加）。
        # 贴图文件夹：游戏文件夹里的 textures 子文件夹（里面按用途再分子文件夹，
        # 比如 units 放比赛单位方块/方块的贴图；图鉴 texture 里写"子文件夹名/文件名"）。
        贴图文件夹 = os.path.join(os.path.dirname(os.path.abspath(__file__)), "textures")
        小球列表 = []

        def build_buff_icons(block_width):
            """
            按"方块宽度"算好 buff栏的格子边长，并把状态图鉴里配了图标的那些状态，
            提前缩放到"格子大小 × 超采样倍数"存好（画 buff栏时直接贴，不用每帧现缩）。
            创建方块（创建球）和"方块尺寸发生变化"（apply_ball_size）都用这一份算法。

            格子算法（数值见 config.py 的"buff栏（状态图标栏）设置"）：
                格子边长 = 方块宽度 ÷ 每排格子数（BUFFBAR_COLUMNS）；
                小方块算出来的格子可能太小、图标看不清 → 用 BUFFBAR_TILE_MIN_SIZE 兜底
                （算出来比它还小就直接用这个最小值）；
                大方块算出的格子太大、会盖住整个方块 → 用 BUFFBAR_TILE_MAX_SIZE 封顶
                （算出来比它还大就直接用这个最大值；写 0 = 不封顶）。
                没有图标的（icon = None）不加载，画 buff栏时自动跳过、不占格子。

            参数：block_width —— 方块的"碰撞箱外接正方形宽度"
            返回：(格子边长, 图标字典)；图标字典的键 = 状态 id，值 = 缩放好的图标图片。
            """
            tile_side = max(block_width / config.BUFFBAR_COLUMNS,
                            config.BUFFBAR_TILE_MIN_SIZE)
            if config.BUFFBAR_TILE_MAX_SIZE > 0:  # 0 = 不设上限（完全跟着方块成比例）
                tile_side = min(tile_side, config.BUFFBAR_TILE_MAX_SIZE)
            icons = {}
            if not config.BUFFBAR_ENABLED:   # 整个 buff栏关掉时不用加载任何图标
                return tile_side, icons
            for sid, sdef in config.STATUS_DEFS.items():
                icon_path = sdef.get("icon")
                if not icon_path:
                    continue
                try:
                    icon_raw = pygame.image.load(os.path.join(贴图文件夹, icon_path))
                    # 图标默认缩放到"正好填满一个 buff栏格子"那么大；烧伤图标特殊：
                    # 它（以及压在它上面的等级/层数小数字）想更醒目，用放大比例
                    # config.BURN_ICON_GRID_RATIO 让它占得比格子更大（默认 1.5 倍）。
                    icon_px = max(1, int(round(tile_side * superscale)))
                    if sid == "burn":
                        icon_px = max(1, int(round(
                            tile_side * superscale * config.BURN_ICON_GRID_RATIO)))
                    icons[sid] = pygame.transform.scale(icon_raw, (icon_px, icon_px))
                except Exception as e:
                    # 图标文件损坏/缺失只影响显示，不影响游戏本身
                    print("警告：状态 {} 的 buff栏图标加载失败（{}），"
                          "该状态不会出现在 buff栏。".format(sid, e))
            return tile_side, icons

        # ---------- 通用技能引擎（触发条件 → 效果） ----------
        # 内置技能（IMPLEMENTED_SKILL_IDS 里的）仍走主程序里的专用实现；
        # 新技能只要不在内置表里、并且写齐“触发条件 / 效果”，就由下面这套逻辑执行。
        # 这样普通方块也能只靠 config.py 获得技能，不需要按 id 写分支。
        def generic_skill_ids(ball):
            """这个方块身上由通用引擎执行的技能 id 列表。"""
            return [skill_id for skill_id in block_skill_ids(ball)
                    if not is_builtin_skill(skill_id)]

        def _generic_choice_target(ball, effect, target, default="自己", params=None):
            """通用效果的目标：固定值、参数别名解析出的方块，或没写时的默认值。"""
            if params is None:
                params = effect.get("参数", {})
            choice = params.get("目标", default) if isinstance(params, dict) else default
            if isinstance(choice, dict):
                return choice        # 参数别名已经解析成方块
            if choice is None:
                return None          # 别名解析不到目标（例如场上没有符合条件的方块）
            if choice == "目标" and target is not None:
                return target
            return ball

        def _generic_number(params, key, default):
            """从效果参数里取数字；写错时退回默认值，避免自定义技能把游戏弄崩。"""
            try:
                return float(params.get(key, default))
            except (TypeError, ValueError):
                return float(default)

        def _resolve_generic_params(ball, target, params):
            """把效果参数里的 parameter 别名解析成具体值；普通参数原样保留。"""
            aliases = getattr(config, "PARAMETER_ALIASES", {})
            if not aliases or not isinstance(params, dict):
                return params
            resolved = {}
            for key, value in params.items():
                resolved[key] = parameter_types.resolve_parameter_value(
                    value, ball, target, 小球列表, aliases)
            return resolved

        def run_generic_effect(ball, skill_id, effect, target=None, context=None):
            """执行通用技能的一条“效果”。"""
            if not isinstance(effect, dict):
                return
            effect_type = effect.get("类型")
            params = effect.get("参数", {})
            if not isinstance(params, dict):
                params = {}
            params = _resolve_generic_params(ball, target, params)

            if effect_type == "回复":
                target_ball = _generic_choice_target(ball, effect, target, params=params)
                if target_ball is None or target_ball.get("hp", 0) <= 0:
                    return
                amount = max(0.0, _generic_number(params, "回复量", 5))
                if amount <= 0:
                    return
                hp_before = target_ball["hp"]
                target_ball["hp"] = min(target_ball["max_hp"],
                                        target_ball["hp"] + amount)
                battle_record_hp(
                    target_ball, hp_before,
                    "技能“{}”的回复效果".format(skill_id))
            elif effect_type == "伤害":
                target_ball = _generic_choice_target(ball, effect, target, "目标", params=params)
                if target_ball is None or target_ball.get("hp", 0) <= 0:
                    return
                amount = max(0.0, _generic_number(params, "伤害", 5))
                if amount <= 0:
                    return
                # 伤害类型 / 区分 / 来源都写在效果参数里；没写就用默认值
                #（普通伤害 / 攻击 / 方块，见 apply_damage_to_ball 的说明）。
                hp_before = target_ball["hp"]
                apply_damage_to_ball(
                    target_ball, amount,
                    "技能“{}”的伤害效果".format(skill_id), 小球列表,
                    damage_type=params.get("伤害类型", DAMAGE_TYPE_NORMAL),
                    damage_kind=params.get("伤害区分", DAMAGE_KIND_ATTACK),
                    damage_source=params.get("伤害来源", DAMAGE_SOURCE_BLOCK),
                    attacker=ball)
                battle_record_hp(
                    target_ball, hp_before,
                    "技能“{}”的伤害效果".format(skill_id))
            elif effect_type == "冰冻":
                target_ball = _generic_choice_target(ball, effect, target, "目标", params=params)
                if target_ball is None:
                    return
                apply_ice_status(
                    target_ball, ball,
                    _generic_number(params, "减速秒数", 5.0),
                    _generic_number(params, "冰冻秒数", 3.0))
            elif effect_type == "烧伤":
                target_ball = _generic_choice_target(ball, effect, target, "目标", params=params)
                if target_ball is None:
                    return
                apply_burn(
                    target_ball,
                    _generic_number(params, "目标等级", 2),
                    _generic_number(params, "目标层数", 2),
                    小球列表)
                battle_record_event(
                    "{} 的技能“{}”给 {} 叠加烧伤".format(
                        ball["display_name"], skill_id, target_ball["display_name"]))
            elif effect_type == "种火":
                caster_cx = ball["x"] + ball["hitbox_width"] / 2.0
                caster_cy = ball["y"] + ball["hitbox_height"] / 2.0
                if isinstance(context, dict) and "x" in context and "y" in context:
                    center_x, center_y = context["x"], context["y"]
                elif target is not None:
                    center_x = (caster_cx + target["x"] + target["hitbox_width"] / 2.0) / 2.0
                    center_y = (caster_cy + target["y"] + target["hitbox_height"] / 2.0) / 2.0
                else:
                    center_x, center_y = caster_cx, caster_cy
                spawn_fire_zone(ball, center_x, center_y, False, skill_id)
            elif effect_type == "施加状态":
                target_ball = _generic_choice_target(ball, effect, target, "目标", params=params)
                if target_ball is None:
                    return
                status_id = params.get("状态")
                if not isinstance(status_id, str) or status_id not in config.STATUS_DEFS:
                    return
                seconds = _generic_number(params, "秒数", 3)
                set_status(target_ball, status_id, seconds)
                battle_record_event(
                    "{} 的技能“{}”给 {} 施加状态 {}".format(
                        ball["display_name"], skill_id,
                        target_ball["display_name"], status_id))

        def _generic_trigger_matches(ball, trigger, target):
            """通用触发条件的附加限制（目标=非队友/队友/已冰冻）。"""
            if not isinstance(trigger, dict):
                return False
            params = trigger.get("参数", {})
            if not isinstance(params, dict) or target is None:
                return True
            choice = params.get("目标")
            if choice == "非队友":
                return not (ball["team"] is not None
                            and ball["team"] == target["team"])
            if choice == "队友":
                return ball["team"] is not None and ball["team"] == target["team"]
            if choice == "已冰冻":
                return has_status(target, "frozen")
            return True

        def run_generic_trigger(ball, trigger_type, target=None, context=None):
            """让方块身上所有通用技能的指定触发条件执行一次对应的效果。"""
            if ball.get("hp", 0) <= 0:
                return
            for skill_id in generic_skill_ids(ball):
                for trigger in skill_triggers(skill_id):
                    if not isinstance(trigger, dict):
                        continue
                    if trigger.get("类型") != trigger_type:
                        continue
                    if not _generic_trigger_matches(ball, trigger, target):
                        continue
                    # 通用碰撞/撞墙技能也遵守冰冻门槛：有 polarity 且不是 bad 时，
                    # 冻住期间这个技能不施展（没有 polarity 的通用技能不受影响）。
                    # “被攻击 / 失去生命 / 生命减少”同样是“被动施展技能”，一并遵守。
                    if (trigger_type in ("碰撞", "撞墙", "被攻击", "失去生命", "生命减少")
                            and frozen_blocks_skill(ball, skill_id)):
                        continue
                    for effect in skill_effects(skill_id):
                        run_generic_effect(ball, skill_id, effect, target, context)

        # 把“掉血时触发”的执行入口接到 apply_damage_to_ball：
        # 通用引擎是 main() 里的嵌套函数（要用 小球列表），只能通过登记的方式交给外面。
        set_damage_trigger_runner(run_generic_trigger)

        def update_generic_wait(ball, dt):
            """通用技能的“等待”触发：每个技能各自计时，到点执行一次效果。"""
            if ball.get("hp", 0) <= 0:
                return
            for skill_id in generic_skill_ids(ball):
                triggers = skill_triggers(skill_id)
                for index, trigger in enumerate(triggers):
                    if not isinstance(trigger, dict) or trigger.get("类型") != "等待":
                        continue
                    params = trigger.get("参数", {})
                    interval = _generic_number(params, "时间", 3.0)
                    if interval <= 0:
                        continue
                    key = (skill_id, index)
                    timer = ball["skill_timers"].get(key, 0.0) + dt
                    if timer >= interval:
                        timer -= interval
                        for effect in skill_effects(skill_id):
                            run_generic_effect(ball, skill_id, effect, None)
                    ball["skill_timers"][key] = timer

        def 创建球(显示名字, 坐标x, 坐标y, 球id, hp_bonus=0):
            """
            按图鉴属性在指定位置新建一个方块，并放进 小球列表。
            参战名单开局、以及图鉴编辑器里"从图鉴拖一张新方块进战场"，
            都走这个函数（新方块和名单开局创建的方块完全相同）。

            参数：
                名称   —— 显示名字（结局显示"xx胜利了！"用；
                          编辑器生成的新方块直接用图鉴 id 当显示名字）
                坐标x/坐标y —— 碰撞箱左上角出生位置（会自动修正压进墙里的部分）
                球id   —— config.py"小球图鉴"里登记的英文 id
                hp_bonus —— "阵营增幅"要在这块方块出生时直接加上的生命上限（默认 0）：
                          只有 spawn_pole_clone 生成新电极方块时会传（用户规则 2026-10-18：
                          某个阵营触发过"生命上限增幅"之后，这个阵营新生成的正极/负极
                          出生就带着它）。上限和当前生命一起加，所以新方块按新上限满血出生；
                          在创建时一次算好，AI 日志的 B 行写出来就是它真实的血量。

            注意：图鉴（球["数据"]）是所有同 id 方块**共用**的字典，不能直接
            改它（改一个会连累所有同 id 的方块），所以本局会变的属性（速度、
            攻击等）都放在"每个方块自己一份"的键里（见下面字典的注释）。
            阵营增幅也只能加到方块自己的 hp / max_hp 上，**绝不能改图鉴**。
            """
            # 按 id 从 config.py 的"小球图鉴"里查出这个方块的全部属性
            数据 = config.小球图鉴[球id]
            skill_ids = parse_skill_ids(数据.get("技能", ""))
            effect_ids = parse_effect_ids(数据.get("特殊效果", ""))
            # tag：方块额外 tag + 所有技能（含效果）tag + 所有特殊效果 tag，
            # 出生时算一次存起来；tag 检索直接读这个缓存，不每帧重算。
            tag_ids = block_tags(球id)
            # 出生血量：图鉴初始值 + 阵营增幅（没触发过增幅时就是图鉴初始值）
            出生生命 = 数据["hp"] + hp_bonus
            出生上限 = 数据["max_hp"] + hp_bonus

            # ---- 电极方块特殊效果：拥有 spawn_electrode 技能时，创建后立即删除自己，
            # 改生成一对正/负极（要生成哪两个图鉴 id 也由技能配置决定） ----
            if has_skill(球id, "spawn_electrode"):
                electrode_skill = get_skill(球id, "spawn_electrode")
                electrode_radius = electrode_skill.get(
                    "radius", config.ELECTRODE_RADIUS)
                faction_suffix = electrode_skill.get(
                    "faction_suffix", config.ELECTRODE_FACTION_SUFFIX)
                positive_id = electrode_skill.get(
                    "positive_block", "block_positive")
                negative_id = electrode_skill.get(
                    "negative_block", "block_negative")
                # 生成前先确认参数类型和两个目标方块：真的存在、真的是正/负极、
                # 且不会再触发 spawn_electrode（否则会 KeyError、生成出不会充能的
                # 普通方块、或无限递归）。
                if not isinstance(positive_id, str) or not isinstance(negative_id, str):
                    log("电极生成失败：positive_block / negative_block 不是方块 id 字符串", "错误")
                    return None
                if not isinstance(faction_suffix, str):
                    log("电极生成失败：faction_suffix 不是字符串", "错误")
                    return None
                if not isinstance(electrode_radius, (int, float)):
                    log("电极生成失败：radius 不是数字", "错误")
                    return None
                positive_def = config.小球图鉴.get(positive_id)
                negative_def = config.小球图鉴.get(negative_id)
                if not isinstance(positive_def, dict) or not isinstance(negative_def, dict):
                    log("电极生成失败：positive_block / negative_block 指向不存在的方块 id", "错误")
                    return None
                if (has_skill(positive_id, "spawn_electrode")
                        or has_skill(negative_id, "spawn_electrode")):
                    log("电极生成失败：positive_block / negative_block 本身又拥有 "
                        "spawn_electrode，会无限递归", "错误")
                    return None
                if (not has_skill(positive_id, "charge_positive")
                        or not has_skill(negative_id, "charge_negative")):
                    log("电极生成失败：positive_block / negative_block 不是真正的正/负极"
                        "（缺少 charge_positive / charge_negative）", "错误")
                    return None
                # 以电极方块中心为圆心，半径 = electrode_radius，
                # 随机选一条直径，在直径两端各生成"正极方块"和"负极方块"。
                if 数据["hitbox_type"] == "square":
                    electrode_w = 数据["size"]
                    electrode_h = 数据["size"]
                else:
                    electrode_w = 数据["size"] * 2
                    electrode_h = 数据["size"] * 2
                center_x = float(坐标x) + electrode_w / 2.0
                center_y = float(坐标y) + electrode_h / 2.0
                angle = random.uniform(0, 2 * math.pi)
                dx = math.cos(angle) * electrode_radius
                dy = math.sin(angle) * electrode_radius

                # 正/负极方块也按它们自己的图鉴尺寸摆放
                if positive_def["hitbox_type"] == "square":
                    positive_w = positive_def["size"]
                    positive_h = positive_def["size"]
                else:
                    positive_w = positive_def["size"] * 2
                    positive_h = positive_def["size"] * 2
                if negative_def["hitbox_type"] == "square":
                    negative_w = negative_def["size"]
                    negative_h = negative_def["size"]
                else:
                    negative_w = negative_def["size"] * 2
                    negative_h = negative_def["size"] * 2

                # 隐藏阵营对外显示名 = 电极方块的显示名 + 技能里配置的后缀
                hidden_faction_name = 显示名字 + faction_suffix
                positive = 创建球(
                    显示名字 + "正极",
                    center_x + dx - positive_w / 2.0,
                    center_y + dy - positive_h / 2.0,
                    positive_id)
                negative = 创建球(
                    显示名字 + "负极",
                    center_x - dx - negative_w / 2.0,
                    center_y - dy - negative_h / 2.0,
                    negative_id)
                if positive is None or negative is None:
                    # 正常配置下不会走到这里（启动校验已经拦住）；防御性兜底，
                    # 避免后面的 positive["..."] / id(positive) 直接崩掉。
                    for created in (positive, negative):
                        if created is not None:
                            小球列表[:] = [b for b in 小球列表 if b is not created]
                    log("电极生成失败：生成正/负极时返回 None", "错误")
                    return None

                # 隐藏阵营唯一 id：即使两个电极方块叫同一个名字，这两组正/负极
                # 也必须是两个不同阵营。这里用这一对“正极方块对象”的 id 做唯一后缀，
                # 对外显示仍然用上面的可读名字。
                hidden_faction_key = hidden_faction_name + "#" + str(id(positive))

                # 记录这一对极方块的来源、隐藏阵营，并让正极↔负极互相指向对方
                positive["electrode_parent_name"] = 显示名字
                negative["electrode_parent_name"] = 显示名字
                positive["electrode_faction"] = hidden_faction_key
                negative["electrode_faction"] = hidden_faction_key
                positive["electrode_faction_name"] = hidden_faction_name
                negative["electrode_faction_name"] = hidden_faction_name
                positive["electrode_partner"] = negative
                negative["electrode_partner"] = positive
                # 默认先加入这个隐藏阵营（后面 setup_initial_ropes_and_teams
                # 会再按 initial_team_map 决定是否改为 A/B/C/D）
                positive["team"] = hidden_faction_key
                positive["team_ring"] = None
                negative["team"] = hidden_faction_key
                negative["team_ring"] = None
                # AI 日志：这一对正/负极一出生就带着隐藏阵营，但 B 行是在赋阵营之前写的
                #（那会儿只能写 "-"），所以这里必须各补一条 T 行，否则日志里永远看不出
                # 它们其实同属一个隐藏阵营（检查报告 H2）。
                ai_log("T", positive["log_id"], ai_log_team_code(hidden_faction_key))
                ai_log("T", negative["log_id"], ai_log_team_code(hidden_faction_key))
                return None

            # 算碰撞箱外接正方形的宽和高（贴图大小、撞墙夹回都用它）
            # 正方形碰撞箱：外接宽高 = 边长；圆形碰撞箱：外接宽高 = 半径 × 2
            if 数据["hitbox_type"] == "square":
                hitbox_width = 数据["size"]
                hitbox_height = 数据["size"]
            else:
                hitbox_width = 数据["size"] * 2
                hitbox_height = 数据["size"] * 2

            # ---- 出生位置修正：把压进"墙壁厚度"里的方块挪到贴墙的位置 ----
            # 墙壁 = 平台四周的黑色边框（厚度见上面的 墙壁厚度）。
            # 如果方块出生时撞箱有一部分压在墙里（在墙壁厚度范围内），
            # 就把它的位置改成"贴住墙壁内侧"的位置，也就是将来撞墙反弹的位置。
            x = float(坐标x)
            y = float(坐标y)
            if x < 活动范围.left:                    # 出生位置太靠左，压在左墙上
                x = 活动范围.left                    # 挪到贴住左墙内侧
            elif x + hitbox_width > 活动范围.right:  # 出生位置太靠右，压在右墙上
                x = 活动范围.right - hitbox_width    # 挪到贴住右墙内侧
            if y < 活动范围.top:                     # 出生位置太靠上，压在上墙上
                y = 活动范围.top                     # 挪到贴住上墙内侧
            elif y + hitbox_height > 活动范围.bottom:# 出生位置太靠下，压在下墙上
                y = 活动范围.bottom - hitbox_height  # 挪到贴住下墙内侧

            # 运行日志：每真正上场一个方块就记一笔（电极方块走的是上面那条分支——
            # 它自己不登场，而是拆成正极/负极两个方块各记一笔）。
            log("创建方块：{}（图鉴 {}，出生位置 ({:.0f}, {:.0f})，生命 {}/{}）".format(
                显示名字, 球id, x, y, 出生生命, 出生上限), "操作")

            # 组装一个方块：位置、速度、id、图鉴属性、碰撞箱信息、贴图
            # 贴图会被自动拉伸到"碰撞箱外接正方形 × 超采样倍数"的大小：
            # 不管图片原先是几乘几像素，加载后都变成和碰撞箱一样大，
            # 这样方块看起来和它的碰撞箱完全重合，撞墙时机和画面一致。
            # 多乘的 superscale 是为了配合超采样画布（画布大 superscale 倍，
            # 贴图也要跟着放大 superscale 倍，画上去才正好罩住碰撞箱）。
            texture = pygame.transform.scale(
                pygame.image.load(os.path.join(贴图文件夹, 数据["texture"])),
                (int(round(hitbox_width * superscale)),
                 int(round(hitbox_height * superscale))))
            # 状态机制需要两张"染色"贴图（都提前做好，战斗时直接换着画，
            # 不用每帧现染）：
            #   texture_chilled —— 带着"冰-减速"状态的方块用（轻微变蓝）
            #   texture_frozen  —— 带着"冰冻"状态的方块用（明显变成冰蓝色）
            # 混入比例来自 config.STATUS_DEFS 里对应状态的 tint_ratio：
            # 0.35 = 变蓝一些，0.7 = 冰蓝色。
            texture_chilled = make_ice_tint(
                texture, config.STATUS_DEFS["ice_slow"]["tint_ratio"])
            texture_frozen = make_ice_tint(
                texture, config.STATUS_DEFS["frozen"]["tint_ratio"])

            # ---- 烈焰升级的贴图变体（只有火焰方块才有） ----
            # "更换贴图"实现视觉效果：每次烈焰升级后，方块画的贴图换成
            # 这一张"中心高亮区域更大一圈"的变体，升满 3 次后整个方块都变亮。
            # 高亮半径 / 亮度在 config.FLAME_UPGRADE 每次升级的
            # glow_radius / glow_strength 里调；其他方块不需要，列表是空的。
            # 注意：变体基于"已经拉伸到碰撞箱大小"的基础贴图生成，
            # 所以和基础贴图一样大、正好罩住碰撞箱，不额外占空间。
            flame_textures = []
            if has_skill(球id, "flame_upgrade"):
                for flame_up in config.FLAME_UPGRADE:
                    flame_textures.append(make_flame_glow_texture(
                        texture,
                        flame_up.get("glow_radius", 0.0),
                        flame_up.get("glow_strength", 0.0)))

            # ---- buff栏：提前算好"这个方块 buff栏一个格子的大小"，
            # 并把状态图鉴里登记了图标的那些状态的图标贴图，提前缩放到
            # "格子大小 × 超采样倍数"存好（画 buff栏时直接贴，不用每帧现缩）。
            # 具体算法（格子边长怎么算、哪些图标要加载）写在 build_buff_icons 里，
            # 创建方块和"方块尺寸变化"（apply_ball_size）共用同一份，不会两处走样。
            buffbar_tile_side, buff_icons = build_buff_icons(hitbox_width)
            小球列表.append({
                "display_name": 显示名字,              # 参战名单里写的显示名字（结局显示"xx胜利了！"用）
                "id": 球id,                              # 图鉴里的英文名字
                "x": x,                                  # 出生坐标 x（碰撞箱左上角）
                "y": y,                                  # 出生坐标 y（碰撞箱左上角）
                "vx": 0.0,                               # 水平速度（像素/秒），开始为 0
                "vy": 0.0,                               # 垂直速度（像素/秒），开始为 0
                "数据": 数据,                             # 图鉴里的全部属性
                "skill_ids": skill_ids,                  # 这个方块拥有的技能 id 列表（来自图鉴 "技能"）
                "effect_ids": effect_ids,                # 这个方块拥有的特殊效果 id 列表（来自图鉴 "特殊效果"）
                "tags": tag_ids,                         # 全部 tag（方块额外 + 技能含效果 + 特殊效果，出生时算好）
                "hp": 出生生命,                          # 当前生命值（出生时 = 初始生命值
                                                         #   + 阵营增幅，见上面的 hp_bonus）
                "max_hp": 出生上限,                      # 最大生命值（图鉴初始上限 + 阵营增幅）
                "hitbox_type": 数据["hitbox_type"],      # 碰撞箱类型
                "hitbox_size": 数据["size"],             # 尺寸（边长或半径）
                "hitbox_width": hitbox_width,            # 外接正方形宽
                "hitbox_height": hitbox_height,          # 外接正方形高
                "texture": texture,                      # 普通贴图（放大到碰撞箱 × superscale）
                "texture_chilled": texture_chilled,      # 带"冰-减速"状态时画的贴图（变蓝一些）
                "texture_frozen": texture_frozen,        # 带"冰冻"状态时画的贴图（冰蓝色）
                # 状态列表：这个方块当前带着的所有状态，键 = 状态 id（如 "ice_slow"、
                # "frozen"），值 = 状态的实例（结构见模块开头的 get_status 说明）。
                # 状态的施加/查询/移除统一走 has_status / get_status /
                # set_status / remove_status 四个函数，效果数值写在
                # config.STATUS_DEFS（状态图鉴）里，时长由技能写在
                # config.SKILL_DEFS 里（按技能 id 查）。
                "statuses": {},
                # ---- 连接距离（见 config 的"电荷 / 连接距离 / 电集团"一节） ----
                # 键 = 对方方块的 id(球)，值 = 中间至少要经过几根绳子（取最短路径）；
                # 查不到对方 = 两者之间没有任何绳子路径（= 没连接）。
                # connection_distances 沿"所有绳子"算（这就是"连接距离"的本体，
                # 原来的"直接连接"= 距离 1、"间接连接"= 距离 > 1）；
                # wire_distances 只沿"导线"算（电集团内部判断用这套）。
                "connection_distances": {},
                "wire_distances": {},
                # 电荷：具有正负性的整数，默认 0（= 无电荷）。
                # 正极方块 / 负极方块按各自 charge_positive / charge_negative 技能里的
                # pole_charge 带电荷，其它方块是 0；这个数字跟着方块走，升级、变大都不会改它。
                "charge": get_pole_charge(球id),
                "team": None,               # 所属队伍（"A"/"B"/"C"/"D"；None = 没队伍）。
                                            # 还没开始游戏时把鼠标放到方块上按 A/B/C/D
                                            # 键编队，按 Q 键离队（见主循环的事件处理）。
                "team_ring": None,          # 队伍边框图片：编入队伍时生成（见
                                            # make_team_ring），离队时清空；
                                            # 每帧画方块时直接贴上去（见画画面部分）。
                # ---- 电极方块专属字段（拥有 charge_positive / charge_negative 技能时才会用到） ----
                "electrode_parent_name": None,  # 生成这一对极方块的"电极方块"显示名字（用于 initial_team_map 按电极名一起编队）
                "electrode_faction": None,      # 这对极方块的隐藏阵营唯一 id（例如"电极A电极阵营#12345"）；没有编入 A/B/C/D 时用这个当队伍
                "electrode_faction_name": None, # 隐藏阵营对外显示的名字（例如"电极A电极阵营"），胜利文字用它，不用带#的唯一id
                "electrode_partner": None,      # 同一个电极生成的另一个极方块（正极↔负极互相指；被回收后清空）
                "buff_icons": buff_icons,   # buff栏图标缓存：键 = 状态 id，值 = 已经
                                            # 缩放到"格子大小"的图标图片（创建方块时
                                            # 提前做好，画 buff栏时直接贴，见画画面部分）
                "buffbar_tile_side": buffbar_tile_side,  # 这个方块 buff栏一个格子的大小
                                                         # （显示像素，画 buff栏时用它排格子）
                # ---- 烈焰升级相关（拥有 flame_upgrade 技能时才会用到，见 config.FLAME_UPGRADE） ----
                # 注意：图鉴（球["数据"]）是所有同 id 方块共用的，不能直接改它
                #（改一个会连累所有同 id 的方块），所以升级改的是下面这些
                # "每个方块自己一份"的属性：
                "speed": 数据["speed"],      # 本局航行速度（速度回归机制瞄的"巡航速度"）：
                                             # 开局 = 图鉴 speed；烈焰升级第 1 次会 +50
                "attack": 数据["attack"],    # 本局基础攻击力：开局 = 图鉴 attack；
                                             # 烈焰升级第 2 次会 +5（碰撞掉血、伤害结算都读它）
                "defense": 数据["defense"],  # 防御：开局 = 图鉴 defense；
                                             # 每次受到“攻击”类伤害时，护盾挡完剩下的
                                             # 先按这个点数 1:1 减，再算【免疫】减伤
                                             # （见 apply_damage_to_ball；0 = 没有防御）
                # ---- 价格（赌斗场用） ----
                # price = 图鉴里登记的基础价格；arena_price = 赌斗场生成这一场时，
                # 算上"正负极有没有连在一起"等规则后的实际价格（不在赌斗场里就是 None）。
                "price": float(数据.get("price", 0)),
                "arena_price": None,
                # ---- 数值与乘区（数值效果共用的加成记录） ----
                # 键 = 数值 id（"attack" / "collision_damage" 等），值 = 该数值的加成记录
                # （结构见 empty_value_bonuses）。用 add_standard_bonus /
                # add_special_zone 等函数加，结算统一走 settle_ball_value。
                # 只放“一直生效”的加成；冰-减速这种限时加成在结算时从状态里临时读。
                "value_bonuses": {},
                "flame_upgrade": 0,          # 烈焰升级已经完成的次数（0/1/2/3，
                                             # 只有拥有 flame_upgrade 技能的方块会变成 1/2/3）
                "collision_damage_reduce": 0.0,  # 受到的碰撞伤害（基础伤害）减免：
                                                 # 烈焰升级第 3 次 +5（最多减到 0）
                "burn_heal_hp": 0.0,             # 烧伤层数每次 -1 时恢复的生命：
                                                 # 烈焰升级第 3 次给 10（其他方块永远 0）
                "flame_textures": flame_textures,  # 烈焰升级的贴图变体列表（拥有 flame_upgrade 技能的方块
                                                   # 是 3 张，其他方块是空列表）：
                                                   # 下标 0/1/2 = 第 1/2/3 次升级后要换上的
                                                   # 变体贴图（画画面按 flame_upgrade 挑）
                # ---- 充能（拥有 charge_positive / charge_negative 技能时才会用到，见 config.SKILL_DEFS） ----
                # charge_max = 这个方块的充能次数上限：技能里的 max_charge，
                #   没有充能技能就是 0（永远不显示次数、也不会发/接充能球）；
                # charge_count = 当前充能次数：负极方块每接到一颗充能球 +1，
                #   达到上限时归 0 并触发充满效果（当前 = 回复生命）；
                # charge_timer = 正极方块生成充能球的倒计时（每物理步 +dt，
                #   攒满 produce_charge 技能里的 interval 秒就沿每条导线生成一颗球）。
                "charge_count": 0,
                "charge_max": get_charge_max(球id),
                "charge_timer": 0.0,
                # charge_recv_cooldown / charge_target_cooldown（2026-10-18 "额外蓝球"用）：
                #   两个倒计时（秒），每物理步减 dt，见 update_charge_system 第 0 段。
                #   · charge_recv_cooldown   = 距离"上一次收到充能球"还剩多少秒（收到就重置）；
                #   · charge_target_cooldown = 距离"上一次有充能球以它为最终目的地"还剩多少秒
                #     （有球以它为终点时就重置，球还在飞也算）。
                #   "额外蓝球"挑目标时，这两个都 > 0 才跳过它（= 最近既没收到、也没有球正在飞向它）。
                "charge_recv_cooldown": 0.0,
                "charge_target_cooldown": 0.0,
                # charge_dodge_times = "充能闪避"本场已经成功触发了几次
                #   （用一层充能闪掉一次伤害）：只有拥有 dodge_charge 技能的方块会用到，
                #   上限 = SKILL_DEFS["dodge_charge"]["max_times"]（默认 5 次）；
                #   到上限就不再闪避。方块重建（重置/重新生成）时归 0。
                "charge_dodge_times": 0,
                # shield = "充能护盾"的护盾点数（2026-10-18 新机制）：
                #   · 拥有 dodge_charge 的方块"充能闪避"成功时，会给"和它直接相连的一个方块"加
                #     SKILL_DEFS["dodge_charge"]["shield"]（默认 40）点护盾，存在这个字段里；
                #   · 受到伤害时**先扣护盾**，护盾扣完剩下的才扣生命（见 apply_damage_to_ball）；
                #   · 护盾不会自己消失，只有受伤才消耗；任何方块都可能是 0（= 没有护盾），
                #     有护盾时血条上方会多画一条蓝色护盾条（见画血条那一段）。
                "shield": 0,
                # yellow_charge_chance = 这个正极方块"接收黄色充能球时，这一次真的能充上"的概率：
                #   初始 = config.POSITIVE_YELLOW_CHARGE_CHANCE_START（默认 1.0）；
                #   每**成功**充上一次就减去 config.POSITIVE_YELLOW_CHARGE_CHANCE_STEP（默认 0.05）；
                #   每**失败**一次就加回 config.POSITIVE_YELLOW_CHARGE_FAIL_BONUS（默认 0.025）；
                #   连续 POSITIVE_YELLOW_CHARGE_RECOVER_DELAY 秒没成功，就按
                #   POSITIVE_YELLOW_CHARGE_RECOVER_SPEED 每秒慢慢爬回 1.0（见 update_charge_system 开头）。
                #   每个方块各记一份；只有正极方块用得到（其他方块恒为 1.0、不抽概率）。
                "yellow_charge_chance": config.POSITIVE_YELLOW_CHARGE_CHANCE_START,
                # yellow_charge_idle = 距离"上一次成功充上"已经过了多少秒（只在概率 < 1 时才往上数），
                #   用来判断"是不是很久没成功过了、该开始缓慢恢复了"。
                "yellow_charge_idle": 0.0,
                # ---- 正极方块"长大分裂"（参数在 SKILL_DEFS["grow_positive"] 里） ----
                "grow_count": 0,          # 已经"长大"了几次（0 ~ grow_positive.times-1）；
                                          # 只有正极方块会用到，长满就复原并分裂出新方块
                "speed_bonus_left": 0.0,  # 还剩多少"冲刺速度"（像素/秒）：新分裂出来的
                                          # 正极方块出生时带着它，每秒递减，减到 0 就恢复正常速度；
                                          # 其它方块永远是 0（见 step_physics 的"速度回归"段）
                # ---- "延迟生效"效果的记账本（见 config 的"冰冻时暂停"说明） ----
                # pending_effects = 因为被冻住而"没做成、要等解冻补做一次"的效果名单
                #   （记的是效果名，比如 "charge_heal"=充满回血、"flame_upgrade"=烈焰升级、
                #    "burn_tick"=冻住期间欠下的一次烧伤）；
                # pending_heal_hp = 因为被冻住而"欠下的回血总量"（烧伤层数每次 -1 的
                #   回血是按次数累加的，所以用数字记账而不是名单）；
                # pending_skills = 因为施术者自己被冻住而"没施展出来"的技能，
                #   每笔记 (技能 id, 当时的目标)，解冻那一刻由 step_physics 的解冻分支
                #   只补做被冻住的那一个技能（只有技能 polarity = "delay" 时才会记账）。
                # 平时这几个都是空的，只在方块被冻住期间才可能装上东西；
                # 解冻那一刻由 flush_pending_effects / 解冻分支一次性补做完并清空。
                "pending_effects": [],
                "pending_heal_hp": 0.0,
                "pending_skills": [],
                # 通用技能“等待”触发的计时器：键 = (技能名, 触发条件在列表里的序号)
                "skill_timers": {},
                # 正极方块专属：被冻住期间"充满"欠下的"集团回血"次数。
                # 冻住时充满一次就 +1，解冻那一刻由 step_physics 的解冻分支
                # 一次性补做（和负极方块"充满回血"同一种"冻结结束后生效"处理）。
                "pending_full_count": 0,
                # 负极方块专属：电球"连发惩罚"名单。每成功发射一颗电球就往里加一条
                # （值 = 还剩多少秒），每条各减各的、到 0 就删掉（各自恢复）；
                # 名单里有几条，再发射电球的失败概率就叠加几份
                # （见 fire_electric_ball / electric_ball_fail_chance）。
                "electric_heat": [],
                # ---- 运行日志用 ----
                # 这个方块的"日志编号"（1、2、3…）：AI 日志里一律用它代替中文名，省地方。
                "log_id": ai_log_new_id(),
            })
            # AI 日志：B 行 = 方块创建（编号、图鉴 id、中文名、坐标、生命、队伍）
            # 血量用 ai_log_number 写（允许一位小数，见检查报告 M12）；
            # 队伍这里只能写"-"（这一刻还没编队），编队后由 apply_team_value 补 T 行。
            ai_log("B", 小球列表[-1]["log_id"], 球id, 显示名字,
                   "{:.0f},{:.0f}".format(小球列表[-1]["x"], 小球列表[-1]["y"]),
                   ai_log_number(小球列表[-1]["hp"]) + "/" + ai_log_number(小球列表[-1]["max_hp"]),
                   ai_log_team_code(小球列表[-1]["team"]))
            # 返回这个新建的方块字典，方便电极方块生成正/负极后直接关联
            return 小球列表[-1]

        def apply_ball_size(ball, new_size):
            """
            把一个方块改成新的尺寸，并把所有"跟尺寸有关"的东西一起重算：
            碰撞箱、贴图、两张状态染色贴图、buff栏格子与图标、队伍边框。

            改尺寸以"方块中心"为基准：不管变大还是变小，方块中心点都不动
            （看起来是从中心往外长 / 往里缩），最后再把它夹回战斗场景内，
            保证不会因为长大而卡进墙里。
            注意：只改尺寸（和尺寸直接相关的东西），血量、攻击力、质量等
            其它属性一律不动。

            参数：ball —— 要改尺寸的方块；new_size —— 新的尺寸
                  （正方形碰撞箱 = 边长；圆形碰撞箱 = 半径）
            """
            # 记下旧尺寸下的中心点（改完尺寸后按这个中心把方块摆回去）
            center_x = ball["x"] + ball["hitbox_width"] / 2.0
            center_y = ball["y"] + ball["hitbox_height"] / 2.0
            # 新的尺寸与碰撞箱外接正方形（正方形：宽高 = 边长；圆形：宽高 = 半径 × 2）
            ball["hitbox_size"] = new_size
            if ball["hitbox_type"] == "square":
                new_w = new_h = new_size
            else:
                new_w = new_h = new_size * 2
            ball["hitbox_width"] = new_w
            ball["hitbox_height"] = new_h
            # 贴图：从图鉴登记的图片路径重新加载原图，再拉伸到"新尺寸 × 超采样倍数"
            #（和 创建球 里一样，尺寸参数一律 int(round(...))，画面才不发虚）
            raw_texture = pygame.image.load(
                os.path.join(贴图文件夹, ball["数据"]["texture"]))
            texture = pygame.transform.scale(
                raw_texture, (int(round(new_w * superscale)),
                              int(round(new_h * superscale))))
            ball["texture"] = texture
            ball["texture_chilled"] = make_ice_tint(
                texture, config.STATUS_DEFS["ice_slow"]["tint_ratio"])
            ball["texture_frozen"] = make_ice_tint(
                texture, config.STATUS_DEFS["frozen"]["tint_ratio"])
            # 烈焰升级的贴图变体（只有火焰方块有；这里照同一条规矩重做一份，
            # 免得以后别的方块也长大时忘了它）
            flame_textures = []
            if has_skill(ball, "flame_upgrade"):
                for flame_up in config.FLAME_UPGRADE:
                    flame_textures.append(make_flame_glow_texture(
                        texture,
                        flame_up.get("glow_radius", 0.0),
                        flame_up.get("glow_strength", 0.0)))
            ball["flame_textures"] = flame_textures
            # buff栏格子大小和图标（和 创建球 共用 build_buff_icons 一份算法）
            tile_side, icons = build_buff_icons(new_w)
            ball["buffbar_tile_side"] = tile_side
            ball["buff_icons"] = icons
            # 队伍边框：编了 A/B/C/D 队的方块要按新尺寸重画一圈边框
            #（隐藏电极阵营和没阵营的方块本来就不画边框，make_team_ring 会返回 None）
            ball["team_ring"] = make_team_ring(ball, superscale)
            # 位置：按旧中心点摆回新尺寸的方块，再夹回战斗场景（不压墙）
            ball["x"] = center_x - new_w / 2.0
            ball["y"] = center_y - new_h / 2.0
            ball["x"] = max(活动范围.left,
                            min(活动范围.right - new_w, ball["x"]))
            ball["y"] = max(活动范围.top,
                            min(活动范围.bottom - new_h, ball["y"]))

        def find_free_spawn_position(width, height, tries=200):
            """
            在战斗场景里随机找一个"放得下"的位置：不压四周的墙、
            也不和场上任何方块（按外接正方形）重叠。

            参数：width/height —— 要放的方块的外接正方形宽高
                  tries —— 最多随机试多少次
            返回：(x, y)（碰撞箱左上角）；试满还没找到就返回 None（这次就不生成）。
            """
            if width > 活动范围.width or height > 活动范围.height:
                return None      # 方块比整个场地还大，怎么放都放不下
            for _ in range(tries):
                x = random.uniform(活动范围.left, 活动范围.right - width)
                y = random.uniform(活动范围.top, 活动范围.bottom - height)
                new_rect = pygame.Rect(int(x), int(y), int(width), int(height))
                blocked = False
                for ball in 小球列表:
                    if new_rect.colliderect(pygame.Rect(
                            int(ball["x"]), int(ball["y"]),
                            int(ball["hitbox_width"]), int(ball["hitbox_height"]))):
                        blocked = True
                        break
                if not blocked:
                    return (x, y)
            return None

        def faction_pole_members(ball, pole_skill):
            """
            找出和 ball **同一个阵营**、还活着、而且拥有 pole_skill 技能的方块
            （pole_skill 传 "charge_positive" 或 "charge_negative"）。

            "同一个阵营"就是 球["team"] 相同；**team 为 None 的方块算它自己一个势力**
            （和"结局判定"里"没有阵营的方块各自算一个势力"完全一致）。
            """
            if ball["team"] is None:
                return [ball] if has_skill(ball, pole_skill) else []
            return [other for other in 小球列表
                    if has_skill(other, pole_skill) and other["team"] == ball["team"]]

        def pole_spawn_allowed(parent, pole_skill):
            """
            判断"这个正极方块长满之后，能不能生成一个拥有 pole_skill 的方块"。

            数量上限来自 pole_skill 的技能配置（spawn_group_limit /
            spawn_faction_limit），不再按方块 id 写死。

            按顺序逐条判定，全过才算允许：
                1. **电集团内**同极方块的数量 < 上限；
                2. **场上存活的友方**同极方块的数量 < 上限。
            """
            pole_def = _skill_view(pole_skill) or {}
            group_limit = pole_def.get("spawn_group_limit", 0)
            faction_limit = pole_def.get("spawn_faction_limit", 0)
            # 判定 1：电集团内（只算导线连着的这一团）同极方块的数量
            group_count = sum(1 for member in wire_group_members(parent)
                              if has_skill(member, pole_skill))
            if group_count >= group_limit:
                return False
            # 判定 2：场上存活的友方同极方块的数量
            if len(faction_pole_members(parent, pole_skill)) >= faction_limit:
                return False
            return True

        def pole_faction_key(ball):
            """
            把方块的阵营值换成"可以当字典键的阵营键"：
            有阵营就用 球["team"] 本身；没阵营的统一用字符串 "无阵营"。
            """
            return ball["team"] if ball["team"] is not None else "无阵营"

        def faction_pole_hp_bonus(pole_skill, faction_key):
            """
            查"这个阵营的 正极 或 负极 生命上限增幅已经拿到多少"：
                键 = (pole_skill, 阵营键)，记录在 main() 级的 milestone_bonus 里。
            返回 0 = 这个阵营的这项增幅还没触发过。
            """
            return milestone_bonus.get((pole_skill, faction_key), 0)

        def update_pole_milestones():
            """
            "阵营增幅（生命上限增加）"（数值在 config 的
            "电极方块生成上限 / 阵营里程碑奖励"一节）。

            用户规则（2026-10-18 改）：**每个阵营的正极、负极各自只能触发一次**，
            触发之后这份增幅就永久属于这个阵营：

                · 某阵营"场上存活的友方正极方块"**第一次**达到
                  POSITIVE_MILESTONE_COUNT（默认 6）个 →
                  该阵营**所有正极方块**生命上限 +75；
                · 某阵营"场上存活的友方负极方块"**第一次**达到
                  NEGATIVE_MILESTONE_COUNT（默认 3）个 →
                  该阵营**所有负极方块**生命上限 +60。

            几条必须记住的约定：
              1. **正极和负极是两本独立的账**：键 = (pole_id, 阵营键)。
                 正极的增幅只加给正极方块、负极的增幅只加给负极方块，
                 以前"负极里程碑也加正极"的写法是错的，已经改掉；
              2. 触发过就记进 milestone_bonus（值 = 加了多少），
                 **以后这个阵营新生成的同极方块出生就带这份增幅**
                 （见 spawn_pole_clone 把 faction_pole_hp_bonus 传给 创建球），
                 但**永远不会再触发第二次**；
              3. 触发这一刻在场的方块**只加生命上限、不加当前生命**（和原来一样）；
                 "当前生命也一起加满"只针对之后新出生的方块；
              4. 不再要求"已经连着导线"——增幅是整个阵营的，新生成的方块
                 出生时本来就没导线，要求连线会和"新方块直接带上增幅"自相矛盾；
              5. 判定按 球["team"] 分组（没阵营的统一记成 "无阵营"）。

            什么时候调用：方块**生成**之后、方块**死亡**之后、回收之后、以及开战时
            各调一次（用户建议的"在生成、死亡的时候判定"，不要每帧都算）。
            """
            # 先把"场上还活着、同时拥有充能技能和阵营增幅技能的方块"按 阵营 + 极 分组数一遍
            for pole_skill, bonus_skill in (
                    ("charge_positive", "faction_hp_bonus_positive"),
                    ("charge_negative", "faction_hp_bonus_negative")):
                bonus_def = _skill_view(bonus_skill) or {}
                count_needed = bonus_def.get("milestone_count", 0)
                hp_bonus = bonus_def.get("hp_bonus", 0)
                tag = pole_tag(pole_skill)
                counted = {}
                for ball in 小球列表:
                    if not has_skill(ball, pole_skill):
                        continue
                    if not has_skill(ball, bonus_skill):
                        continue
                    key = pole_faction_key(ball)
                    counted[key] = counted.get(key, 0) + 1
                for faction_key, count in counted.items():
                    if count < count_needed:
                        continue
                    done_key = (pole_skill, faction_key)
                    if done_key in milestone_bonus:
                        continue        # 这个阵营的这项增幅已经触发过了，不会再来一次
                    # 记下来：从此以后这个阵营的同极方块（含新生成的）都带着这份增幅
                    milestone_bonus[done_key] = hp_bonus
                    # 发奖：这个阵营里**所有同极且拥有该增幅技能**的方块
                    affected = [ball for ball in 小球列表
                                if has_skill(ball, pole_skill)
                                and has_skill(ball, bonus_skill)
                                and pole_faction_key(ball) == faction_key]
                    faction_text = (battle_record_team_text(affected[0])
                                    if affected else str(faction_key))
                    battle_record_event(
                        "阵营增幅：{}的友方{}方块达到 {} 个（每个阵营的{}只触发这一次）"
                        "→ 这个阵营的{}方块生命上限 +{}；以后新生成的{}方块出生就带这份增幅".format(
                            faction_text, tag, count_needed, tag, tag,
                            _br_number(hp_bonus), tag))
                    for ball in affected:
                        ball["max_hp"] += hp_bonus
                        # 作战记录：生命上限提升（这不是回血，当前生命不变）
                        battle_record_event(
                            "{}：{} 生命上限 +{}（现在 {}/{}，当前生命不变）".format(
                                "阵营增幅", ball["display_name"],
                                _br_number(hp_bonus), _br_number(ball["hp"]),
                                _br_number(ball["max_hp"])))

        def spawn_pole_clone(parent, pole_skill):
            """
            正极方块"长大满若干次"后调用：在场上随机找个放得下的位置，
            生成一个拥有 pole_skill 技能的全新电极方块
            （pole_skill = "charge_positive" 生成正极、"charge_negative" 生成负极；
            具体用哪个图鉴方块 id 由该技能的 block_id 参数决定）。

            新方块：
                · 除阵营和"这个阵营已经拿到的生命上限增幅"外，所有属性都是图鉴
                  初始值（尺寸、血量、攻击力、速度……）；
                · 阵营跟母体一样；
                · 母体"没有阵营"时：现造一个只属于它们俩的隐藏电极阵营；
                · 如果母体所在阵营已经触发过同极的"阵营增幅（生命上限）"，
                  新方块出生就把这份增幅加上（max_hp / hp 一起加 = 按新上限满血出生）；
                · 出生时带一段"冲刺速度"（数值来自母体的 grow_positive 技能）。

            参数：parent  —— 分裂出它的那个正极方块（母体）
                  pole_skill —— 要生成的极方块技能（charge_positive / charge_negative）
            返回：新生成的方块；场上实在找不到空位时返回 None（这次不生成）。
            """
            nonlocal clone_index
            pole_id = pole_block_id(pole_skill)
            # 新方块按图鉴初始尺寸占位置（"除阵营外所有属性都为初始值"；
            # 阵营增幅是唯一例外，在下面传给 创建球 的 hp_bonus 里）
            图鉴属性 = config.小球图鉴[pole_id]
            初始尺寸 = 图鉴属性["size"]
            if 图鉴属性["hitbox_type"] == "square":
                初始宽 = 初始高 = 初始尺寸
            else:
                初始宽 = 初始高 = 初始尺寸 * 2
            position = find_free_spawn_position(初始宽, 初始高)
            if position is None:
                # 作战记录：想分裂但场上挤满了，这次没生成
                battle_record_event(
                    "{} 想分裂出新方块，但场上找不到空位，这次没有生成".format(
                        parent["display_name"]))
                return None      # 场上挤满了，这次就不生成（母体照样已经复原）
            # 显示名字 = 电极名 + "正极"/"负极" + 编号。编号是全游戏递增的，保证不重名——
            # 绳子的"连接状态"是按显示名字记的，重名会让连接判断出错。
            clone_index += 1
            base_name = parent.get("electrode_parent_name") or parent["display_name"]
            极名 = pole_tag(pole_skill)
            # 阵营增幅：这个阵营要是已经触发过同极的"生命上限增幅"，
            # 新方块**出生就直接带着它**（上限和当前生命一起 +N = 按新上限满血出生），
            # 但不会因为自己是第 N 个而再触发一次（触发记录在 milestone_bonus 里）。
            faction_hp_bonus = (faction_pole_hp_bonus(pole_skill, parent["team"])
                                if parent["team"] is not None else 0)
            clone = 创建球(base_name + 极名 + str(clone_index),
                          position[0], position[1], pole_id, faction_hp_bonus)
            if clone is None:
                battle_record_event(
                    "{} 想分裂出新方块，但生成目标 {} 没有生成成功，这次没有生成".format(
                        parent["display_name"], pole_id))
                return None
            # 继承"来自哪个电极方块"的信息（隐藏阵营胜利时显示的名字要用它）
            clone["electrode_parent_name"] = parent.get("electrode_parent_name")
            if parent["team"] is None:
                # 母体没有阵营：现造一个"只属于它们俩"的隐藏电极阵营。
                # 唯一 id 用新方块的 id 当后缀（和 创建球 里生成一对极方块时同一套做法）。
                faction_suffix = (_skill_view("spawn_electrode") or {}).get(
                    "faction_suffix", config.ELECTRODE_FACTION_SUFFIX)
                faction_name = base_name + faction_suffix
                faction_key = faction_name + "#" + str(id(clone))
                for ball in (parent, clone):
                    ball["electrode_faction"] = faction_key
                    ball["electrode_faction_name"] = faction_name
                apply_team_value(parent, faction_key)
                # 按"导线阵营同步"规则，母体所在的整条导线链一起跟上——
                # 这样一对正/负极不会被拆到两个阵营里去。
                sync_team_along_wires(parent)
                # 新方块刚出生、还没连任何导线，上面的同步扫不到它，
                # 所以它要单独进这个新阵营（它和母体就是这个阵营的全部成员）。
                apply_team_value(clone, faction_key)
            else:
                # 母体有阵营：新方块直接加入母体所在的阵营
                clone["electrode_faction"] = parent.get("electrode_faction")
                clone["electrode_faction_name"] = parent.get("electrode_faction_name")
                apply_team_value(clone, parent["team"])
            # 出生冲刺：初速度 = 正常速度 + 冲刺速度，方向随机；
            # 多出来的那一份由 step_physics 的"速度回归"段每秒递减，减到 0 就恢复正常。
            grow_skill = get_skill(parent, "grow_positive") or {}
            child_speed_bonus = grow_skill.get(
                "child_speed_bonus", config.POSITIVE_CHILD_SPEED_BONUS)
            clone["speed_bonus_left"] = child_speed_bonus
            dash_speed = clone["speed"] + child_speed_bonus
            angle = random.uniform(0, 2 * math.pi)
            clone["vx"] = dash_speed * math.cos(angle)
            clone["vy"] = dash_speed * math.sin(angle)
            nudge_axis_aligned_direction(clone)   # 正好是正横/正竖时偏一点，防止直线来回
            # 作战记录：分裂出新方块（方块"生成"）
            battle_record_event(
                "{} 分裂出新的{}方块 **{}**（出生位置 ({}, {})，生命 {}/{}{}，带 {} 冲刺速度）".format(
                    parent["display_name"], 极名, clone["display_name"],
                    _br_number(clone["x"]), _br_number(clone["y"]),
                    _br_number(clone["hp"]), _br_number(clone["max_hp"]),
                    ("，含阵营增幅 +{}".format(_br_number(faction_hp_bonus))
                     if faction_hp_bonus else ""),
                    _br_number(child_speed_bonus)))
            return clone

        def spawn_pole_type_by_charge(parent):
            """
            按"**所在电集团的电荷数**"决定这一次要生成哪种方块（用户新规则）：

                · 电集团电荷**越高** → 生成**负极方块**的概率越高
                  （负极电荷是 -1，能把集团电荷往回拉）；
                  电荷 ≥ config.SPAWN_CHARGE_MAX（默认 4）时 **100% 生成负极**；
                · 电集团电荷**越低** → 生成**正极方块**（+2）的概率越高；
                  电荷 ≤ config.SPAWN_CHARGE_MIN（默认 -2）时 **100% 生成正极**；
                · 最高值和最低值之间**线性平均分配**：
                  负极概率 = (电荷 - 最低值) / (最高值 - 最低值)，
                  所以正好在中间（默认 4 和 -2 的中间是 1）时是 **50% / 50%**；
                · **无法判定电荷**（这个正极方块还没连任何导线、不在任何电集团里）
                  → 默认生成**正极方块**。

            返回 "charge_positive" 或 "charge_negative"（"想生成"的那一种，
            还没检查数量上限——上限在 spawn_from_positive 里判）。
            """
            # 无法判定：没有导线 = 不在任何电集团里 → 默认正极
            if not parent["wire_distances"]:
                return "charge_positive"
            # 所在电集团的总电荷（正负相抵后的代数和，见 wire_group_charge）
            charge = wire_group_charge(wire_group_members(parent))
            charge_max = config.SPAWN_CHARGE_MAX
            charge_min = config.SPAWN_CHARGE_MIN
            span = charge_max - charge_min
            if span <= 0:
                # 配置写错了（最高不大于最低）：退化成一个简单的门槛，不让它崩
                return ("charge_negative" if charge >= charge_max
                        else "charge_positive")
            p_negative = (charge - charge_min) / span     # 0 = 必是正极，1 = 必是负极
            p_negative = max(0.0, min(1.0, p_negative))
            if random.random() < p_negative:
                return "charge_negative"
            return "charge_positive"

        def spawn_from_positive(parent):
            """
            正极方块"长满"之后要生成方块：
            **先按"所在电集团的电荷"决定想生成哪种**（见 spawn_pole_type_by_charge），
            然后数量上限照旧生效（用户明确要求）：

                1. 先试"电荷判定挑出来的那一种"（判定见 pole_spawn_allowed）；
                2. 那一种**不许生成**（数量到上限、或场上没空位）→
                   **直接生成另一种**（这时"电荷判定"暂时作废，不再重新抽）；
                3. 两种都不许 → 这次**不生成**（只是禁用"生成方块"，
                   正极方块自己"变大 / 体型复原"的效果照旧，不受影响）。

            生成成功后会顺手跑一次 update_pole_milestones（查"阵营增幅"有没有触发）。
            返回：新生成的方块；没生成就返回 None。
            """
            preferred = spawn_pole_type_by_charge(parent)
            other = ("charge_negative" if preferred == "charge_positive"
                     else "charge_positive")
            for pole_skill in (preferred, other):
                if not pole_spawn_allowed(parent, pole_skill):
                    continue        # 这种方块到上限了，试另一种
                clone = spawn_pole_clone(parent, pole_skill)
                if clone is not None:
                    update_pole_milestones()   # 生成完立刻查一次"阵营增幅"触发
                    return clone
            # 两种都不许生成（或者场上真的挤不下）：这一轮只长大、不生成
            grow_times = get_skill_param(parent, "grow_positive", "times", 0)
            battle_record_event(
                "{} 长满 {} 次想生成新方块，但友方正极 / 负极都到上限了，这次不生成"
                "（它自己变大、体型复原的效果照常）".format(
                    parent["display_name"], grow_times))
            return None

        def try_positive_growth(ball):
            """
            正极方块"长大分裂"的判定（数值来自这个方块的 grow_positive 技能）：
                1. 每"定时产出一次充能球"后调用一次：按技能里的 chance 掷一次硬币，
                   没中就直接返回（什么都不做，体型保持原样）；
                2. 中了就"长大一次"：尺寸 +技能里的 amount（碰撞箱、贴图一起
                   变大，质量/血量/攻击力不变），长大次数 +1；
                3. 长大次数满技能里的 times 时：体型**立刻恢复成图鉴初始尺寸**，
                   长大次数清零，并尝试生成一个同阵营的新电极方块。

            参数：ball —— 刚产出过充能球的正极方块
            """
            grow_skill = get_skill(ball, "grow_positive")
            if grow_skill is None:
                return                      # 没有 grow_positive 技能：不会长大
            chance = grow_skill.get("chance", 0.0)
            amount = grow_skill.get("amount", 0)
            grow_times = grow_skill.get("times", 0)
            if grow_times <= 0:
                return
            if random.random() >= chance:
                return          # 这次没中：不长大，保持原样
            ball["grow_count"] += 1
            # 作战记录：正极方块的长大机制（技能效果）
            battle_record_event(
                "{} 触发**长大**（第 {}/{} 次，{}% 概率命中）".format(
                    ball["display_name"], ball["grow_count"],
                    grow_times,
                    _br_number(chance * 100)))
            if ball["grow_count"] >= grow_times:
                # 长满：体型复原（回到图鉴初始尺寸）+ 分裂出一个新电极方块
                size_before = ball["hitbox_size"]
                apply_ball_size(ball, ball["数据"]["size"])
                # 作战记录：体型复原（尺寸变回初始值）
                battle_record_event("{} 长大满 {} 次：体型复原（{} → {}）".format(
                    ball["display_name"], grow_times,
                    _br_number(size_before), _br_number(ball["hitbox_size"])))
                ball["grow_count"] = 0
                # 长满之后按"电荷判定 → 另一种 → 都不生成"的顺序试着生成新方块
                spawn_from_positive(ball)
            else:
                # 还没满：往大里长一档
                size_before = ball["hitbox_size"]
                apply_ball_size(ball, ball["hitbox_size"] + amount)
                # 作战记录：尺寸变大
                battle_record_event("{} 的体型变大：{} → {}".format(
                    ball["display_name"], _br_number(size_before),
                    _br_number(ball["hitbox_size"])))

        # 根据参战名单把所有方块都做出来（每个方块装进一个"盒子"（Python 里叫字典））
        for 显示名字, 坐标, 球id in 参战名单:
            创建球(显示名字, 坐标[0], 坐标[1], 球id)

        # 方块是否开始运动了（False = 还在等玩家点"开始游戏"）
        已开始 = False

        # 鼠标拖动状态：还没开始游戏时，可以用鼠标按住方块，把它拖到别的位置。
        被拖动的球 = None   # 当前正被鼠标按住拖动的方块（None = 没在拖）
        # 右上角坐标显示：当前显示哪个方块的坐标（None = 不显示）。
        # 规则：拖过某个方块后，坐标就一直留在右上角（拖动时实时更新，
        # 松开后停在最后的位置不再变），直到下一次拖动别的方块时更新，
        # 或者点击"开始游戏"后自动消失。
        显示坐标的球 = None

        # 阵营按键映射：还没开始游戏时，鼠标放到某个方块上，
        # 按 A/B/C/D 键把它编入对应队伍，按 Q 键让它离开队伍。
        # 键 = pygame 的按键编号，值 = 队伍字母（对应 config.py 的
        # TEAM_COLORS / 结局显示"xx队胜利了！"里的队伍名）。
        team_key_map = {pygame.K_a: "A", pygame.K_b: "B",
                        pygame.K_c: "C", pygame.K_d: "D"}

        # ---------- 第八点四步：准备"结局判定"的状态 ----------
        # 规则：场上只剩"1 个势力"（有阵营时一整个队伍算 1 个势力，
        # 没队伍的方块 1 个方块算 1 个势力；无阵营时 = 只剩 1 个方块）时，
        # 进入 VICTORY_DELAY 秒的倒计时（时间在 config.py 里调），
        # 倒计时结束就在窗口正中间显示"xx胜利了！"或"xx队胜利了！"，
        # 如果倒计时结束时一个势力都不剩，就显示"平局"；
        # 然后整个程序停止运行：方块不再动、不再扣血、不再画伤害/回血数字，
        # 但窗口保持打开（用户还是能点窗口的叉号或按 ESC 关闭）。
        # victory_side 有三种形态：
        #   ("team", "A")  = 胜利者是 A 队（队里还有存活的方块就算赢）
        #   ("ball", 球)   = 胜利者是某个没队伍的方块（它还活着就算赢）
        #   None           = 没有胜利者（平局）
        victory_side = None        # 最后的胜利者（见上面三种形态说明）
        victory_countdown = -1.0   # 结局倒计时剩余秒数（-1 = 还没进入结局；>=0 = 正在倒计时）
        game_ended = False   # 是否已经显示结局文字（True = 结局结束，游戏冻结，不再判定）
        # 胜利文字直接用 ptext 画（不用再自己建字体）：
        # 字体名、字号、是否加粗都在 config.py 的"结局显示设置"里调，
        # 文字颜色保存在 victory_text_image 里（见结局倒计时那一段）。
        # 注意：胜利文字是"超采样画布缩小之后、直接按原分辨率贴到屏幕上"的
        # （见主循环里"5.5 画胜利文字"那一段），所以字号就是显示字号，
        # 不要 × superscale。
        # 另外别开加粗：中文字体大多没有真粗体，pygame 会描两遍假加粗，
        # 笔画边缘发糊，所以默认 False（config.py 里可改）。
        # victory_text_image 只有两种值：
        #   None      = 还没显示结局文字
        #   (文字, 颜色) = 要显示的"xx胜利了！"或"平局"以及它的颜色
        victory_text_image = None

        # ---------- 第八点六步：准备"暂停按钮"和"比赛计时器"的状态 ----------
        # 暂停按钮在下方"面板"的左上角、比赛计时器在面板右上角。
        # 注意：面板只占左边 battle_width 宽，右边是侧边栏；所以"面板右上角"
        # 的右边界要用 battle_width，不能用整个 window_size[0]（那会算到侧边栏里）。
        # 暂停状态：True = 整场比赛暂时停止（物理、计时器、结局倒计时、
        # 伤害/回血数字全部冻结，方块全不动），False = 正常运行。
        # 只有"已点开始游戏、还没打出结局"时点按钮才有用。
        paused = False
        # 比赛计时器（秒）：点"开始游戏"那一刻从 0 开始累计实际经过的时间，
        # 暂停时不走，战斗结束（显示"xx胜利了！"/"平局"）后停在最终数值。
        battle_timer = 0.0
        # 暂停按钮的"判定区/绘制区"（窗口显示坐标的矩形，中心在面板左上角附近）。
        # 位置、大小都从 config.py 的"面板：暂停按钮设置"里读，
        # 鼠标点按判定和画按钮都用同一个矩形，保证看得见的和点得着的完全一致。
        pause_button_rect = pygame.Rect(
            config.PAUSE_BUTTON_MARGIN,
            battle_height + config.PAUSE_BUTTON_MARGIN,
            config.PAUSE_BUTTON_WIDTH,
            config.PAUSE_BUTTON_HEIGHT)
        # 重置按钮的"判定区/绘制区"（窗口显示坐标的矩形，挂在面板右下角）。
        # 位置、大小都从 config.py 的"面板：重置按钮设置"里读，
        # 鼠标点按判定和画按钮都用同一个矩形，保证看得见的和点得着的完全一致。
        # 任何时候都能点：点了整局回到"刚打开游戏"的样子（见 reset_game）。
        reset_button_rect = pygame.Rect(
            battle_width - config.RESET_BUTTON_MARGIN - config.RESET_BUTTON_WIDTH,
            battle_height + panel_height - config.RESET_BUTTON_MARGIN
            - config.RESET_BUTTON_HEIGHT,
            config.RESET_BUTTON_WIDTH,
            config.RESET_BUTTON_HEIGHT)

        # ---------- "作战记录"按钮（面板正中间） ----------
        # 战斗开始后才会画出来（没开局 / 编辑器里都不显示）：
        #   · 还没记录 → 显示"记录本次作战"，按一下把从现在往前的战斗写成一份 .md，
        #     按钮同时变成"标记当前时刻"；
        #   · 已经开始记录 → 显示"标记当前时刻"，每按一次就在记录里插一条"第 x 次标记"，
        #     按钮右边弹出几秒钟"已经完成标记"（按钮本身一直在）。
        # 位置、大小、颜色、文字全在 config.py 的"面板：作战记录按钮设置"里调。
        battle_record_button_rect = pygame.Rect(
            (battle_width - config.BATTLE_RECORD_BUTTON_WIDTH) // 2,
            battle_height + config.BATTLE_RECORD_BUTTON_TOP_MARGIN,
            config.BATTLE_RECORD_BUTTON_WIDTH,
            config.BATTLE_RECORD_BUTTON_HEIGHT)
        # 按钮旁边那句提示（"已经完成标记"/"记录创建失败"）：
        # battle_record_hint_text 是要显示的字，battle_record_hint_timer 是还剩几秒
        battle_record_hint_text = ""
        battle_record_hint_timer = 0.0

        # ---------- 第八点六五步：准备"创建方块"界面（图鉴编辑器）的状态 ----------
        # 还没点"开始游戏"时，面板左下角有一个"创建方块"按钮：点一下 = 进入
        # 图鉴编辑器——面板的暂停按钮、计时器全部隐藏，左上角出现"返回"按钮，
        # config.py 图鉴里的每种方块自动排进面板（从"返回"按钮的下面一行开始，
        # 从左到右、从上到下，方块之间留固定空隙）。在编辑器里：
        #   · 把战场上的方块拖进面板 → 松开那一刻方块从战场上消失（从参战名单移除）；
        #   · 把面板里的图鉴方块拖进战场 → 松开那一刻在鼠标落点生成一个同款新方块
        #     （松手还在面板里 = 不生成，只是拿起来又放下）；
        #   · 面板里的图鉴方块只是"贴图"：没有碰撞箱、不碰撞、不掉血、不触发技能；
        #   · 拖动战场方块时它的碰撞箱临时失效（见 拖动小球 的 自由模式），
        #     可以直接穿墙穿方块拖进面板。
        # 编辑器只在"还没开始游戏"时可用（开局后按钮变灰）。
        editor_mode = False       # True = 正在"图鉴编辑器"界面里（False = 普通面板）
        palette_tiles = []        # 编辑器格子列表（进入编辑器时重新生成，见 build_palette_tiles）
        drag_template = None      # 正被按住拖动的图鉴方块（格子字典），None = 没在拖

        # ---------- 第八点六六步：准备"创建绳子"界面的状态 ----------
        # 还没开始游戏时，面板左下角"创建方块"上方还有一个"创建绳子"按钮。
        # 点进去先选择绳子类型，再进入"连接状态"依次点击 2 个同阵营方块。
        rope_editor_active = False   # True = 正在绳子选择/连接界面里（False = 普通面板）
        rope_mode = None             # None=不在绳子界面；"selecting"=选择绳子；"connecting"=连接中
        selected_rope_id = None      # 当前选中的绳子类型 id（连接状态下使用）
        rope_palette = []            # 绳子选择格子列表（进入绳子界面时生成）
        first_rope_ball = None       # 连接状态下已经选中的第 1 个方块
        rope_warning_text = None     # 当前要显示的连接错误提示文字（None = 不显示）
        rope_warning_ball = None     # 提示文字要跟随的方块
        rope_warning_timer = 0.0     # 提示文字剩余显示时间（秒）

        # "创建方块"按钮（面板左下角）：矩形 = 窗口显示坐标，
        # 鼠标点按判定和绘制用同一个矩形，保证看得见的和点得着的完全一致。
        create_button_rect = pygame.Rect(
            config.EDITOR_OPEN_BUTTON_MARGIN,
            battle_height + panel_height - config.EDITOR_OPEN_BUTTON_MARGIN
            - config.EDITOR_OPEN_BUTTON_HEIGHT,
            config.EDITOR_OPEN_BUTTON_WIDTH,
            config.EDITOR_OPEN_BUTTON_HEIGHT)
        # "创建绳子"按钮：放在"创建方块"按钮的上方。
        rope_create_button_rect = pygame.Rect(
            config.ROPE_OPEN_BUTTON_MARGIN,
            create_button_rect.y - config.ROPE_OPEN_BUTTON_MARGIN
            - config.ROPE_OPEN_BUTTON_HEIGHT,
            config.ROPE_OPEN_BUTTON_WIDTH,
            config.ROPE_OPEN_BUTTON_HEIGHT)
        # 编辑器里的"返回"按钮（面板左上角，位置和暂停按钮一样）
        back_button_rect = pygame.Rect(
            config.EDITOR_BACK_BUTTON_MARGIN,
            battle_height + config.EDITOR_BACK_BUTTON_MARGIN,
            config.EDITOR_BACK_BUTTON_WIDTH,
            config.EDITOR_BACK_BUTTON_HEIGHT)

        # ---------- 第八点六七步：准备右侧侧边栏（参战名单栏）的状态 ----------
        # 侧边栏 = 窗口最右边一整列（x 从 battle_width 到窗口右边缘，y 从 0 到窗口底部）。
        # 它分成两块：
        #   1. 顶部固定标题栏：高度 config.SIDEBAR_HEADER_HEIGHT，现在只在左侧写"面板"，
        #      这一栏留给以后放特殊内容；滚动内容时它不动；
        #   2. 下面内容区：显示参战方块和阵营；内容比内容区高时，
        #      可以用鼠标滚轮、也可以按住内容区上下拖动来滚动。
        # 所有坐标都是"逻辑坐标"，和游戏其它部分一样最后统一缩放显示。
        sidebar_rect = pygame.Rect(
            battle_width, 0, sidebar_width, window_size[1])
        sidebar_header_rect = pygame.Rect(
            battle_width, 0, sidebar_width, config.SIDEBAR_HEADER_HEIGHT)
        # "方块属性：▼"折叠标题行：在"面板"标题栏下面、内容区上面，
        # 固定不动；点它展开/收起下面"方块属性"的详情卡片。
        sidebar_toggle_rect = pygame.Rect(
            battle_width, config.SIDEBAR_HEADER_HEIGHT,
            sidebar_width, config.SIDEBAR_TOGGLE_ROW_HEIGHT)
        # "方块属性"详情卡片当前是否展开（True = 显示选中的方块详情；
        # False = 只留标题行，详情收起；下面"存活方块"区不受它影响）。
        sidebar_detail_expanded = config.SIDEBAR_DETAIL_DEFAULT_EXPANDED
        # "存活方块"区当前是否展开（True = 显示阵营名单卡片；False = 只留标题行）。
        sidebar_roster_expanded = config.SIDEBAR_ROSTER_DEFAULT_EXPANDED
        # "存活方块："标题行的矩形：它在可滚动内容里（跟着内容一起滚），
        # 位置每帧按当前滚动量和详情卡高度重算，点它切换名单展开/收起。
        sidebar_roster_header_rect = pygame.Rect(
            battle_width, config.SIDEBAR_HEADER_HEIGHT,
            sidebar_width, config.SIDEBAR_TOGGLE_ROW_HEIGHT)
        # 当前被玩家选中的方块（None = 还没选）。战斗中点击战场里的方块就会选中它；
        # 方块阵亡/被回收/重置后自动清空。
        current_detail_ball = None
        # 这一帧排好的详情行/高度（由 build_sidebar_detail_layout 每帧生成）。
        sidebar_detail_lines = []
        sidebar_detail_height = 0.0
        # 详情卡里每个可点击条目（技能/特殊效果/buff）占的行：
        # (类型, id, 相对卡片顶部的 y, 行高)；以及换算成窗口坐标后的点击矩形。
        sidebar_clickable_rows = []
        sidebar_detail_hitboxes = []
        # 当前展开了说明框的条目集合，元素是 (类型, id)：
        # ("skill", 技能id) / ("effect", 特殊效果id) / ("buff", 状态id)。
        expanded_detail_keys = set()
        # 内容区的可视范围（卡片超出这个范围的部分不显示）。
        # 右侧预留出滚动条的位置；即使内容不够长也保留，避免内容变多时卡片宽度突然跳一下。
        sidebar_view_rect = pygame.Rect(
            battle_width + config.SIDEBAR_CONTENT_MARGIN,
            config.SIDEBAR_HEADER_HEIGHT + config.SIDEBAR_TOGGLE_ROW_HEIGHT
            + config.SIDEBAR_CONTENT_MARGIN,
            sidebar_width - config.SIDEBAR_CONTENT_MARGIN * 2
            - config.SIDEBAR_SCROLLBAR_WIDTH - config.SIDEBAR_SCROLLBAR_GAP,
            window_size[1] - config.SIDEBAR_HEADER_HEIGHT
            - config.SIDEBAR_TOGGLE_ROW_HEIGHT
            - config.SIDEBAR_CONTENT_MARGIN * 2)
        # 滚动条轨道（固定不动）；滑块位置每帧根据当前滚动量重算。
        sidebar_scrollbar_track_rect = pygame.Rect(
            battle_width + sidebar_width - config.SIDEBAR_SCROLLBAR_MARGIN
            - config.SIDEBAR_SCROLLBAR_WIDTH,
            config.SIDEBAR_HEADER_HEIGHT + config.SIDEBAR_TOGGLE_ROW_HEIGHT
            + config.SIDEBAR_SCROLLBAR_MARGIN,
            config.SIDEBAR_SCROLLBAR_WIDTH,
            window_size[1] - config.SIDEBAR_HEADER_HEIGHT
            - config.SIDEBAR_TOGGLE_ROW_HEIGHT
            - config.SIDEBAR_SCROLLBAR_MARGIN * 2)
        sidebar_scrollbar_thumb_rect = pygame.Rect(0, 0, 0, 0)
        # 当前滚动量（像素，0 = 最上面）、可滚动的最大值、内容总高度。
        sidebar_scroll = 0.0
        sidebar_max_scroll = 0.0
        sidebar_content_height = 0.0
        # 当前这一帧排好的阵营分组（由 build_sidebar_sections 每帧重新生成）。
        sidebar_sections = []
        # 正在拖动侧边栏时的状态：None = 没在拖；
        # 否则是一个字典（mode = "content" 拖内容 / "thumb" 拖滚动条滑块）。
        sidebar_drag = None
        # 文字换行结果缓存：键 = (文字, 字号, 最大宽度, 是否加粗, 最多几行)。
        # 名单每帧重建，但名字/阵营很少变；没有缓存时每帧都要重新测量每个名字，
        # 方块一多就会明显拖慢帧率（实测 49 个方块时掉到约 15 FPS）。
        sidebar_text_cache = {}

        # ---------- 第八点六八步：准备"游戏主界面"的状态 ----------
        # 打开游戏先显示"游戏主界面"（一张铺满整个窗口的画面），
        # 上面有"自定义模式"（进入原来的编辑/对战界面）、"赌斗场"和"退出游戏"按钮。
        # 进入对局后，面板左上角的"主界面"按钮可以随时回到这里；
        # 回去只是把对局"冻"在原地，当前阵容、位置、队伍都保留，
        # 再点一次"自定义模式"就接着玩（不会重置这一局）。
        main_menu_active = True
        # 主界面上的按钮（窗口逻辑坐标）："自定义模式"和"赌斗场"并排、整体水平居中，
        # 竖直位置和大小全部读 config.py 的"游戏主界面设置"。
        _menu_gap = config.ARENA_MODE_BUTTON_GAP
        _menu_total_width = (config.CUSTOM_MODE_BUTTON_WIDTH + _menu_gap
                             + config.ARENA_MODE_BUTTON_WIDTH)
        _menu_left = (window_size[0] - _menu_total_width) // 2
        custom_mode_button_rect = pygame.Rect(
            _menu_left,
            config.CUSTOM_MODE_BUTTON_CENTER_Y - config.CUSTOM_MODE_BUTTON_HEIGHT // 2,
            config.CUSTOM_MODE_BUTTON_WIDTH,
            config.CUSTOM_MODE_BUTTON_HEIGHT)
        arena_mode_button_rect = pygame.Rect(
            _menu_left + config.CUSTOM_MODE_BUTTON_WIDTH + _menu_gap,
            config.CUSTOM_MODE_BUTTON_CENTER_Y - config.ARENA_MODE_BUTTON_HEIGHT // 2,
            config.ARENA_MODE_BUTTON_WIDTH,
            config.ARENA_MODE_BUTTON_HEIGHT)
        quit_button_rect = pygame.Rect(
            (window_size[0] - config.QUIT_BUTTON_WIDTH) // 2,
            config.QUIT_BUTTON_CENTER_Y - config.QUIT_BUTTON_HEIGHT // 2,
            config.QUIT_BUTTON_WIDTH,
            config.QUIT_BUTTON_HEIGHT)
        # 面板左上角的"主界面"按钮：放在暂停/返回按钮的右边，高度和暂停按钮对齐。
        # 普通界面、图鉴编辑器、绳子编辑器里都显示，点了都回主界面。
        home_button_rect = pygame.Rect(
            config.MAIN_MENU_HOME_BUTTON_MARGIN + config.PAUSE_BUTTON_WIDTH
            + config.MAIN_MENU_HOME_BUTTON_GAP,
            battle_height + config.MAIN_MENU_HOME_BUTTON_MARGIN,
            config.MAIN_MENU_HOME_BUTTON_WIDTH,
            config.MAIN_MENU_HOME_BUTTON_HEIGHT)

        # ---------- 第八点六九步：准备"赌斗场"的状态 ----------
        # 三条路：主界面 →（点"赌斗场"）→ 赌斗场入场 →（点"初级场"）→ 赌斗场对战。
        # 赌斗场每场：先随机生成两边方块（不开打）→ 押注阶段（x 金币 + 左右"就你了" +
        # 顶部红线倒计时）→ 自动开打或玩家点"开始对赌"→ 正常战斗（保留暂停）。
        arena_entry_active = False   # True = 正在"赌斗场入场"画面（铺满整个窗口）
        arena_mode = False           # True = 正在赌斗场对战画面（用普通战场，但面板不同）
        arena_round = 0              # 第几场（0 = 还没开始；1~config.ARENA_ROUND_COUNT）
        arena_wins = {"A": 0, "B": 0, "draw": 0}  # 三场里 A/B/平局各赢了几场
        arena_finished = False       # True = 三场已经打完（结果已出、返回按钮可以点）
        arena_next_round_timer = 0.0  # > 0 = 这一场刚打完，正在等自动开下一场
        arena_result_text = ""       # 三场打完后显示在面板里的结果文字
        # ---- 生成完、还没开打的"押注阶段" ----
        # prebattle_active = True：两边方块已经生成、停在原地，面板按钮全部隐藏，
        # 玩家可以先看阵容、选 A/B、点击"开始对赌"；没选的话等红线走完自动开打。
        arena_prebattle_active = False
        arena_prebattle_timer = 0.0   # 红线剩余秒数（没选队伍时每帧减少）
        arena_prebattle_total = 0.0   # 这一场红线的总秒数（算红线长度用）
        arena_bet_amount = 0          # 这一场显示的金币数（50/60/75，也是单场奖励）
        arena_selected_side = None    # 玩家选的队伍："A"/"B"；None = 还没选
        arena_round_bet_side = None   # 这一场真正开打时锁定的押注队伍（自动开打时也保留）
        arena_reward_total = 0        # 三场累计金币（正 = 赢，负 = 输；三场后统一结算）
        arena_settlement_text = ""    # 三场打完后显示的结算/初级保护文字
        arena_protected = False       # 本次结算是否触发了初级保护
        # 赌斗场入场画面的两个按钮：中间竖排"初级场"、底部"返回主界面"。
        arena_primary_button_rect = pygame.Rect(
            (window_size[0] - config.ARENA_PRIMARY_BUTTON_WIDTH) // 2,
            config.ARENA_PRIMARY_BUTTON_CENTER_Y
            - config.ARENA_PRIMARY_BUTTON_HEIGHT // 2,
            config.ARENA_PRIMARY_BUTTON_WIDTH,
            config.ARENA_PRIMARY_BUTTON_HEIGHT)
        arena_entry_back_button_rect = pygame.Rect(
            (window_size[0] - config.ARENA_ENTRY_BACK_WIDTH) // 2,
            config.ARENA_ENTRY_BACK_CENTER_Y - config.ARENA_ENTRY_BACK_HEIGHT // 2,
            config.ARENA_ENTRY_BACK_WIDTH,
            config.ARENA_ENTRY_BACK_HEIGHT)
        # 赌斗场对战里左上角的"返回"按钮：和暂停按钮同一个位置（灰色，三场后可点）。
        arena_back_button_rect = pygame.Rect(
            config.PAUSE_BUTTON_MARGIN,
            battle_height + config.PAUSE_BUTTON_MARGIN,
            config.PAUSE_BUTTON_WIDTH,
            config.PAUSE_BUTTON_HEIGHT)
        # 赌斗场战斗阶段保留"暂停"：放在返回按钮右边（原"主界面"按钮的位置）。
        arena_pause_button_rect = pygame.Rect(
            config.PAUSE_BUTTON_MARGIN + config.PAUSE_BUTTON_WIDTH
            + config.MAIN_MENU_HOME_BUTTON_GAP,
            battle_height + config.PAUSE_BUTTON_MARGIN,
            config.PAUSE_BUTTON_WIDTH,
            config.PAUSE_BUTTON_HEIGHT)
        # 押注阶段的左右两个"就你了"按钮：左边 A、右边 B。
        _bet_row_top = (config.ARENA_BET_ROW_CENTER_Y
                        - config.ARENA_BET_BUTTON_HEIGHT // 2)
        arena_bet_a_button_rect = pygame.Rect(
            config.ARENA_BET_BUTTON_MARGIN, _bet_row_top,
            config.ARENA_BET_BUTTON_WIDTH, config.ARENA_BET_BUTTON_HEIGHT)
        arena_bet_b_button_rect = pygame.Rect(
            battle_width - config.ARENA_BET_BUTTON_MARGIN
            - config.ARENA_BET_BUTTON_WIDTH, _bet_row_top,
            config.ARENA_BET_BUTTON_WIDTH, config.ARENA_BET_BUTTON_HEIGHT)
        # 选好队伍后，战斗平台中间出现的"开始对赌"按钮。
        arena_start_fight_button_rect = pygame.Rect(
            (battle_width - config.ARENA_START_FIGHT_BUTTON_WIDTH) // 2,
            config.ARENA_START_FIGHT_BUTTON_CENTER_Y
            - config.ARENA_START_FIGHT_BUTTON_HEIGHT // 2,
            config.ARENA_START_FIGHT_BUTTON_WIDTH,
            config.ARENA_START_FIGHT_BUTTON_HEIGHT)

        def sidebar_measure_width(text, font_size, bold=False):
            """量一行文字有多宽（逻辑像素），用于判断要不要换行。"""
            if not text:
                return 0
            spans = ptext.layout(
                text, pos=(0, 0), fontsize=font_size,
                bold=bold, align=0, shadow=None, owidth=None)
            return max((rect.right for _span_text, rect, _font in spans), default=0)

        def sidebar_ellipsize(text, font_size, max_width, bold=False):
            """把一行文字截短到 max_width 以内，并在末尾加"…"。"""
            suffix = "…"
            shortened = text
            while shortened and sidebar_measure_width(
                    shortened + suffix, font_size, bold) > max_width:
                shortened = shortened[:-1]
            return shortened + suffix

        def sidebar_wrap_text(text, font_size, max_width, bold=False, max_lines=2,
                              break_anywhere=True, use_cache=True):
            """
            把一段文字按 max_width 自动换行，最多返回 max_lines 行。
            超过 max_lines 时，最后一行截短并加"…"，保证卡片高度不会无限长。

            break_anywhere=True：中文/长名字按单字折行（默认）；
            break_anywhere=False：只按文字里预先放好的"零宽空格"折行
            （标签列表用这个，避免把一个词从中间劈开）。
            use_cache=False：详情卡里的数字每帧都在变，不要进缓存。
            """
            if not text:
                return [""]
            cache_key = (text, font_size, max_width, bold, max_lines, break_anywhere)
            if use_cache:
                cached_lines = sidebar_text_cache.get(cache_key)
                if cached_lines is not None:
                    return cached_lines
            # ptext 默认只在空格/连字符处换行，中文名字没有空格、会整行冲出去。
            # 这里在每两个字符之间插入"零宽空格"（ptext 换行时当断点、绘制时自动去掉），
            # 中文和长英文名就都能按宽度折行了。
            if break_anywhere:
                breakable_text = "\u200B".join(text)
            else:
                breakable_text = text
            spans = ptext.layout(
                breakable_text, pos=(0, 0), width=max_width, fontsize=font_size,
                bold=bold, align=0, shadow=None, owidth=None)
            lines = []
            for span_text, span_rect, _font in spans:
                if not span_text:
                    continue
                # ptext.layout 把同一行的文字拆成多段，用 rect.y 判断是不是同一行。
                if not lines or span_rect.y != lines[-1][0]:
                    lines.append([span_rect.y, span_text])
                else:
                    lines[-1][1] += span_text
            line_texts = [line_text for _line_y, line_text in lines]
            if not line_texts:
                return [""]
            if len(line_texts) > max_lines:
                line_texts = line_texts[:max_lines]
                line_texts[-1] = sidebar_ellipsize(
                    line_texts[-1], font_size, max_width, bold)
            # 详情里的生命/移速等数字每帧都可能变，键会一直增加；
            # 缓存太多就整体清空一次，避免打一局时间长了内存一直涨。
            # 详情卡自己用 use_cache=False，只有阵营/方块名字会进这里。
            if use_cache:
                if len(sidebar_text_cache) > 512:
                    sidebar_text_cache.clear()
                sidebar_text_cache[cache_key] = line_texts
            return line_texts

        def sidebar_number(value):
            """侧边栏数字写法：整数不带小数点，有小数最多保留两位。"""
            if abs(value - round(value)) < 0.005:
                return str(int(round(value)))
            text = "{:.2f}".format(value)
            return text.rstrip("0").rstrip(".")

        def sidebar_signed_number(value):
            """带正负号的数字（0 返回空串，正数前面补 +）。"""
            if abs(value) < 0.005:
                return ""
            return ("+" if value > 0 else "") + sidebar_number(value)

        def sidebar_percent(fraction):
            """把 0.26 这类比例写成 +26%（用于百分比加成）。"""
            percent = fraction * 100.0
            if abs(percent - round(percent)) < 0.05:
                return "{:+.0f}%".format(percent)
            return "{:+.1f}%".format(percent)

        def sidebar_team_text(ball):
            """方块的阵营文字：A队 / 隐藏电极阵营名 / 无阵营。"""
            team = ball.get("team")
            if team is None:
                return "无阵营"
            if team in config.TEAM_COLORS:
                return "{}队".format(team)
            return (ball.get("electrode_faction_name")
                    or str(team).split("#", 1)[0])

        def sidebar_ball_color(ball):
            """方块在侧边栏里用的阵营颜色（标题圆点、详情卡片竖条）。"""
            if ball is None:
                return config.SIDEBAR_NEUTRAL_COLOR
            team = ball.get("team")
            if team in config.TEAM_COLORS:
                return config.TEAM_COLORS[team]
            if team is not None:
                return config.SIDEBAR_HIDDEN_FACTION_COLOR
            return config.SIDEBAR_NEUTRAL_COLOR

        def build_sidebar_detail_layout(ball):
            """
            生成"方块属性"详情卡片的每一行，并算好卡片总高度。

            返回：(行列表, 总高度, 可点击行列表)。行列表里每一项要么是
            {"type": "line", ...}（一行文字），要么是 {"type": "gap", "height": ...}
            （一个空行/间距），要么是 {"type": "desc_box", ...}（说明框）。
            可点击行列表里每个元素是 (类型, id, 相对卡片顶部的 y, 行高)，
            类型是 "skill" / "effect" / "buff" 之一。
            坐标、字号都是逻辑像素，画的时候再乘 superscale。

            没有选中方块时只返回一句提示；选中方块时按
            生命 / 护盾 / 攻击 / 移速 / 尺寸 / 质量 / 防御 / 技能 / buff / 标签 的顺序排。
            """
            text_width = (sidebar_view_rect.width
                          - config.SIDEBAR_CARD_PADDING * 2)
            lines = []

            def add_line(text, font_size, bold=False,
                         color=config.SIDEBAR_UNIT_TEXT_COLOR,
                         indent=0, max_lines=2, gap_before=0.0,
                         break_anywhere=True, detail_key=None):
                """把一段文字按可用宽度折行后追加到行列表里。"""
                if gap_before > 0:
                    lines.append({"type": "gap", "height": gap_before})
                parts = sidebar_wrap_text(
                    text, font_size, max(20, text_width - indent),
                    bold=bold, max_lines=max_lines,
                    break_anywhere=break_anywhere, use_cache=False)
                line_height = (config.SIDEBAR_DETAIL_TITLE_LINE_HEIGHT
                               if font_size >= config.SIDEBAR_DETAIL_TITLE_FONT_SIZE
                               else config.SIDEBAR_DETAIL_LINE_HEIGHT)
                for part in parts:
                    lines.append({
                        "type": "line",
                        "text": part,
                        "font_size": font_size,
                        "bold": bold,
                        "color": color,
                        "indent": indent,
                        "height": line_height,
                        "detail_key": detail_key,
                    })

            def add_description_box(description):
                """在可点击条目下面插入一个说明框（技能/特殊效果/buff 共用）。"""
                description = (description or "").strip() \
                    or config.SIDEBAR_SKILL_DESC_MISSING_TEXT
                desc_width = max(
                    20, text_width - 6
                    - config.SIDEBAR_SKILL_DESC_PADDING * 2)
                desc_lines = sidebar_wrap_text(
                    description, config.SIDEBAR_SKILL_DESC_FONT_SIZE,
                    desc_width, max_lines=10, use_cache=False)
                box_height = (
                    len(desc_lines) * config.SIDEBAR_SKILL_DESC_LINE_HEIGHT
                    + config.SIDEBAR_SKILL_DESC_PADDING * 2)
                lines.append({"type": "gap",
                              "height": config.SIDEBAR_SKILL_DESC_GAP})
                lines.append({
                    "type": "desc_box",
                    "text_lines": desc_lines,
                    "indent": 6,
                    "height": box_height,
                })

            # ---- 还没选中方块：只显示一句提示 ----
            if ball is None:
                add_line(config.SIDEBAR_DETAIL_HINT_TEXT,
                         config.SIDEBAR_DETAIL_FONT_SIZE,
                         color=config.SIDEBAR_DETAIL_HINT_COLOR,
                         max_lines=2)
                height = (config.SIDEBAR_CARD_PADDING * 2
                          + sum(item["height"] for item in lines))
                return lines, height, []

            data = ball.get("数据") or {}
            # ---- 标题：方块显示名（阵营） ----
            add_line("{}（{}）".format(
                ball.get("display_name", "?"), sidebar_team_text(ball)),
                config.SIDEBAR_DETAIL_TITLE_FONT_SIZE, bold=True,
                color=config.SIDEBAR_TEXT_COLOR, max_lines=2)

            # ---- 生命：当前/最大（最大生命有加成时单独一行标出来） ----
            max_hp_bonus = ball["max_hp"] - data.get("max_hp", ball["max_hp"])
            add_line("生命：{}/{}".format(
                sidebar_number(ball["hp"]), sidebar_number(ball["max_hp"])),
                config.SIDEBAR_DETAIL_FONT_SIZE)
            if max_hp_bonus > 0.005:
                add_line("（最大生命 +{}）".format(
                    sidebar_number(max_hp_bonus)),
                    config.SIDEBAR_DETAIL_FONT_SIZE, indent=6)

            # ---- 护盾：没有（0）时不写 ----
            if ball.get("shield", 0.0) > 0.005:
                add_line("护盾：{}".format(sidebar_number(ball["shield"])),
                         config.SIDEBAR_DETAIL_FONT_SIZE)

            # ---- 攻击：最终值（基础值 × 百分比加成之和） ----
            attack_base = ball.get("attack", data.get("attack", 0.0))
            charge_attack = (
                config.STATUS_DEFS["charge_boost"]["attack_bonus"]
                if has_status(ball, "charge_boost") else 0.0)
            attack_record = value_bonus_record(ball, "attack")
            slow_status = get_status(ball, "ice_slow")
            slow_attack = (slow_status["params"].get("attack_bonus", 0.0)
                           if slow_status else 0.0)
            attack_percent = attack_record["standard_bonus"] + slow_attack
            attack_extra_multiplier = attack_record["extra_bonus"]
            attack_special_multiplier = 1.0
            for zone_multiplier in attack_record["special_zones"].values():
                attack_special_multiplier *= zone_multiplier
            attack_final_multiplier = attack_record["final_multiplier"]
            attack_extra_damage = attack_record["extra_damage"]
            attack_final = current_attack_value(ball)
            has_attack_bonus = any((
                abs(charge_attack) > 0.005,
                abs(attack_percent) > 0.005,
                abs(attack_extra_multiplier) > 0.005,
                abs(attack_special_multiplier - 1.0) > 0.005,
                abs(attack_final_multiplier - 1.0) > 0.005,
                abs(attack_extra_damage) > 0.005,
            ))
            if has_status(ball, "frozen"):
                add_line("攻击：0（冰冻中）",
                         config.SIDEBAR_DETAIL_FONT_SIZE)
            elif has_attack_bonus:
                attack_flat = attack_base + charge_attack
                # "吃了各种加成的基础属性"：充能加成是直接加到基础攻击上的固定值，
                # 这里写成 (7.5+3) 这种样子，能看出加了多少。
                if abs(charge_attack) > 0.005:
                    attack_flat_text = "({}+{})".format(
                        sidebar_number(attack_base),
                        sidebar_number(charge_attack))
                else:
                    attack_flat_text = "({})".format(
                        sidebar_number(attack_flat))
                # 百分比部分：所有标准乘区加成先相加（例如 +20% 和 -20% = 1）
                attack_formula = attack_flat_text
                if (abs(attack_percent) > 0.005
                        or abs(attack_extra_multiplier) > 0.005):
                    factor_text = "1"
                    factor_text += sidebar_signed_number(attack_extra_multiplier)
                    factor_text += sidebar_percent(attack_percent)
                    attack_formula = "{} × ({})".format(
                        attack_flat_text, factor_text)
                if abs(attack_special_multiplier - 1.0) > 0.005:
                    attack_formula += " × {}".format(
                        sidebar_number(attack_special_multiplier))
                if abs(attack_final_multiplier - 1.0) > 0.005:
                    attack_formula += " × {}".format(
                        sidebar_number(attack_final_multiplier))
                if abs(attack_extra_damage) > 0.005:
                    attack_formula += " {}".format(
                        sidebar_signed_number(attack_extra_damage))
                if attack_formula == attack_flat_text:
                    attack_formula = "基础 " + attack_flat_text
                # 值单独一行、算式单独一行：侧边栏只有 260 宽，挤在一行会把
                # 最后的反括号挤到下一行，看起来像排版错误。
                add_line("攻击：{}".format(sidebar_number(attack_final)),
                         config.SIDEBAR_DETAIL_FONT_SIZE)
                add_line("（{}）".format(attack_formula),
                         config.SIDEBAR_DETAIL_FONT_SIZE,
                         indent=6, max_lines=2)
            else:
                add_line("攻击：{}".format(sidebar_number(attack_final)),
                         config.SIDEBAR_DETAIL_FONT_SIZE)

            # ---- 移速：当前实际速度（巡航速度有加成时标出来） ----
            current_speed = math.hypot(ball.get("vx", 0.0), ball.get("vy", 0.0))
            cruise_base = ball.get("speed", data.get("speed", 0.0))
            dash_bonus = ball.get("speed_bonus_left", 0.0)
            charge_speed = (
                config.STATUS_DEFS["charge_boost"]["speed_bonus"]
                if has_status(ball, "charge_boost") else 0.0)
            cruise_total = cruise_base + dash_bonus + charge_speed
            speed_bonus = cruise_total - data.get("speed", cruise_base)
            add_line("移速：{}".format(sidebar_number(current_speed)),
                     config.SIDEBAR_DETAIL_FONT_SIZE)
            if (abs(speed_bonus) > 0.005
                    or abs(current_speed - cruise_total) > 0.05):
                speed_extra = "，+{}".format(sidebar_number(speed_bonus)) \
                    if abs(speed_bonus) > 0.005 else ""
                add_line("（巡航 {}{}）".format(
                    sidebar_number(cruise_total), speed_extra),
                    config.SIDEBAR_DETAIL_FONT_SIZE, indent=6)

            # ---- 尺寸：当前边长/半径（比图鉴大/小时标出来） ----
            size_value = ball.get("hitbox_size", data.get("size", 0.0))
            size_bonus = size_value - data.get("size", size_value)
            size_text = "尺寸：{}".format(sidebar_number(size_value))
            if abs(size_bonus) > 0.005:
                size_text += "（{}）".format(sidebar_signed_number(size_bonus))
            add_line(size_text, config.SIDEBAR_DETAIL_FONT_SIZE)

            # ---- 质量：目前只读图鉴的 mass ----
            add_line("质量：{}".format(sidebar_number(data.get("mass", 0.0))),
                     config.SIDEBAR_DETAIL_FONT_SIZE)

            # ---- 价格：赌斗场里显示"这一场算出来的实际价格"，普通模式显示图鉴价 ----
            base_price = ball.get("price", data.get("price", 0.0))
            arena_price = ball.get("arena_price")
            if arena_price is not None:
                price_text = "价格：{}".format(sidebar_number(arena_price))
                if abs(arena_price - base_price) > 0.005:
                    price_text += "（图鉴价 {}）".format(sidebar_number(base_price))
            else:
                price_text = "价格：{}".format(sidebar_number(base_price))
            add_line(price_text, config.SIDEBAR_DETAIL_FONT_SIZE)

            # ---- 防御：没有（0）时不写 ----
            defense_value = ball.get("defense", 0.0)
            if defense_value > 0.005:
                defense_bonus = defense_value - data.get("defense", defense_value)
                defense_text = "防御：{}".format(sidebar_number(defense_value))
                if abs(defense_bonus) > 0.005:
                    defense_text += "（{}）".format(
                        sidebar_signed_number(defense_bonus))
                add_line(defense_text, config.SIDEBAR_DETAIL_FONT_SIZE)

            # ---- 技能：每个技能一行 ----
            add_line("技能：", config.SIDEBAR_DETAIL_FONT_SIZE, bold=True,
                     color=config.SIDEBAR_TEXT_COLOR,
                     gap_before=config.SIDEBAR_DETAIL_SECTION_GAP)
            skill_ids = ball.get("skill_ids") or []
            if not skill_ids:
                add_line("· " + config.SIDEBAR_DETAIL_EMPTY_TEXT,
                         config.SIDEBAR_DETAIL_FONT_SIZE,
                         color=config.SIDEBAR_DETAIL_EMPTY_COLOR,
                         indent=6, gap_before=config.SIDEBAR_DETAIL_ITEM_GAP)
            else:
                for skill_id in skill_ids:
                    skill = get_skill(ball, skill_id)
                    skill_name = (skill.get("display_name")
                                  if isinstance(skill, dict) else None) or skill_id
                    detail_key = ("skill", skill_id)
                    # 技能名这一行带上 detail_key，画的时候记下它的位置，
                    # 鼠标点这一行就切换说明框（文字颜色/背景不变）。
                    add_line("· " + str(skill_name), config.SIDEBAR_DETAIL_FONT_SIZE,
                             indent=6, gap_before=config.SIDEBAR_DETAIL_ITEM_GAP,
                             detail_key=detail_key)
                    if detail_key in expanded_detail_keys:
                        description = ""
                        if isinstance(skill, dict):
                            description = skill.get("description") or ""
                        add_description_box(description)

            # ---- 特殊效果：放在技能和 buff 之间，每个效果一行 ----
            add_line("特殊效果：", config.SIDEBAR_DETAIL_FONT_SIZE, bold=True,
                     color=config.SIDEBAR_TEXT_COLOR,
                     gap_before=config.SIDEBAR_DETAIL_SECTION_GAP)
            effect_ids = ball.get("effect_ids") or []
            if not effect_ids:
                add_line("· " + config.SIDEBAR_DETAIL_EMPTY_TEXT,
                         config.SIDEBAR_DETAIL_FONT_SIZE,
                         color=config.SIDEBAR_DETAIL_EMPTY_COLOR,
                         indent=6, gap_before=config.SIDEBAR_DETAIL_ITEM_GAP)
            else:
                for effect_id in effect_ids:
                    effect = config.EFFECT_DEFS.get(effect_id) or {}
                    effect_name = effect.get("display_name") or effect_id
                    detail_key = ("effect", effect_id)
                    add_line("· " + str(effect_name), config.SIDEBAR_DETAIL_FONT_SIZE,
                             indent=6, gap_before=config.SIDEBAR_DETAIL_ITEM_GAP,
                             detail_key=detail_key)
                    if detail_key in expanded_detail_keys:
                        add_description_box(effect.get("description"))

            # ---- buff：当前状态（带剩余时间；烧伤显示等级/层数） ----
            add_line("buff：", config.SIDEBAR_DETAIL_FONT_SIZE, bold=True,
                     color=config.SIDEBAR_TEXT_COLOR,
                     gap_before=config.SIDEBAR_DETAIL_SECTION_GAP)
            statuses = ball.get("statuses") or {}
            if not statuses:
                add_line("· " + config.SIDEBAR_DETAIL_EMPTY_TEXT,
                         config.SIDEBAR_DETAIL_FONT_SIZE,
                         color=config.SIDEBAR_DETAIL_EMPTY_COLOR,
                         indent=6, gap_before=config.SIDEBAR_DETAIL_ITEM_GAP)
            else:
                for status_id, status in statuses.items():
                    status_name = (status.get("name")
                                   or config.STATUS_DEFS.get(
                                       status_id, {}).get("display_name", status_id))
                    status_extra = ""
                    if status_id == "burn":
                        burn_params = status.get("params") or {}
                        status_extra = "（等级 {}，层数 {}）".format(
                            sidebar_number(burn_params.get("level", 0)),
                            sidebar_number(burn_params.get("stacks", 0)))
                    else:
                        time_left = status.get("time_left")
                        if time_left is not None and time_left < 1e8:
                            status_extra = "（剩余 {} 秒）".format(
                                sidebar_number(max(0.0, time_left)))
                    detail_key = ("buff", status_id)
                    add_line("· " + status_name + status_extra,
                             config.SIDEBAR_DETAIL_FONT_SIZE,
                             indent=6, gap_before=config.SIDEBAR_DETAIL_ITEM_GAP,
                             detail_key=detail_key)
                    if detail_key in expanded_detail_keys:
                        status_def = config.STATUS_DEFS.get(status_id) or {}
                        add_description_box(status_def.get("description"))

            # ---- 标签：按中文名列出（查不到中文名就显示英文 id） ----
            add_line("标签：", config.SIDEBAR_DETAIL_FONT_SIZE, bold=True,
                     color=config.SIDEBAR_TEXT_COLOR,
                     gap_before=config.SIDEBAR_DETAIL_SECTION_GAP)
            tag_ids = block_tags(ball)
            if not tag_ids:
                add_line("· " + config.SIDEBAR_DETAIL_EMPTY_TEXT,
                         config.SIDEBAR_DETAIL_FONT_SIZE,
                         color=config.SIDEBAR_DETAIL_EMPTY_COLOR,
                         indent=6, gap_before=config.SIDEBAR_DETAIL_ITEM_GAP)
            else:
                # 标签之间放"零宽空格"作为折行点，但标签内部不折行，
                # 避免把"减伤"这种词劈成两行。
                tag_text = "、\u200B".join(
                    config.TAG_DISPLAY_NAMES.get(tag, tag) for tag in tag_ids)
                add_line("· " + tag_text, config.SIDEBAR_DETAIL_FONT_SIZE,
                         indent=6, max_lines=4, break_anywhere=False,
                         gap_before=config.SIDEBAR_DETAIL_ITEM_GAP)

            height = (config.SIDEBAR_CARD_PADDING * 2
                      + sum(item["height"] for item in lines))
            # 记下每个可点击条目（技能/特殊效果/buff）在卡片里的相对 y
            # （从卡片顶部算），供主循环换算成点击矩形；说明框不参与点击。
            clickable_rows = []
            cursor_y = config.SIDEBAR_CARD_PADDING
            for item in lines:
                if item["type"] == "gap":
                    cursor_y += item["height"]
                    continue
                if item.get("detail_key"):
                    clickable_rows.append(
                        (item["detail_key"], cursor_y, item["height"]))
                cursor_y += item["height"]
            return lines, height, clickable_rows

        def build_sidebar_sections():
            """
            把当前场上的方块按阵营分组，并算好每个阵营卡片要占多高。

            分组顺序固定：A、B、C、D 队 → 隐藏电极阵营（按第一次出现的顺序）→ 无阵营。
            每帧重新生成：开局前编辑器里增删方块、按 A~D/Q 改阵营，
            侧边栏会立刻跟着变；开战后方块阵亡也会从名单里消失（显示剩下来的方块）。

            返回：(分组列表, 内容总高度)，单位都是逻辑像素。
            """
            groups = {}
            appearance_order = []
            for ball in 小球列表:
                team = ball.get("team")
                if team is None:
                    key = ("neutral",)
                elif team in config.TEAM_COLORS:
                    key = ("team", team)
                else:
                    key = ("hidden", team)
                if key not in groups:
                    groups[key] = {
                        "key": key,
                        "units": [],
                        # 隐藏电极阵营对外显示的名字（例如"电极A电极阵营"）
                        "hidden_name": ball.get("electrode_faction_name"),
                    }
                    appearance_order.append(key)
                groups[key]["units"].append(ball.get("display_name", "?"))

            # 固定顺序：先 A/B/C/D（只列场上真的有的），再隐藏阵营，最后无阵营。
            ordered_keys = [("team", team_name)
                            for team_name in ("A", "B", "C", "D")
                            if ("team", team_name) in groups]
            ordered_keys += [key for key in appearance_order if key[0] == "hidden"]
            if ("neutral",) in groups:
                ordered_keys.append(("neutral",))

            card_width = sidebar_view_rect.width
            text_width = max(20, card_width - config.SIDEBAR_CARD_PADDING * 2
                             - config.SIDEBAR_CARD_TEXT_INDENT)
            sections = []
            total_height = 0.0
            for key in ordered_keys:
                info = groups[key]
                if key[0] == "team":
                    label = "阵营：" + key[1]
                    color = config.TEAM_COLORS[key[1]]
                elif key[0] == "hidden":
                    hidden_name = info["hidden_name"] or str(key[1]).split("#", 1)[0]
                    label = "阵营：" + hidden_name
                    color = config.SIDEBAR_HIDDEN_FACTION_COLOR
                else:
                    label = config.SIDEBAR_NEUTRAL_TITLE
                    color = config.SIDEBAR_NEUTRAL_COLOR

                header_lines = sidebar_wrap_text(
                    label, config.SIDEBAR_FACTION_FONT_SIZE,
                    text_width, bold=True, max_lines=2)
                unit_lines = []
                for unit_name in info["units"]:
                    unit_lines.append(sidebar_wrap_text(
                        str(unit_name), config.SIDEBAR_BLOCK_FONT_SIZE,
                        text_width, bold=False, max_lines=2))

                # 卡片高度 = 上下内边距 + 阵营标题各行 + 标题/方块间距 + 每个方块各行。
                height = config.SIDEBAR_CARD_PADDING * 2
                height += len(header_lines) * config.SIDEBAR_FACTION_LINE_HEIGHT
                height += config.SIDEBAR_HEADER_UNIT_GAP
                height += sum(len(lines) * config.SIDEBAR_BLOCK_LINE_HEIGHT
                              + config.SIDEBAR_UNIT_GAP for lines in unit_lines)
                sections.append({
                    "label": label,
                    "color": color,
                    "header_lines": header_lines,
                    "unit_lines": unit_lines,
                    "height": height,
                })
                total_height += height + config.SIDEBAR_SECTION_GAP
            if sections:
                total_height -= config.SIDEBAR_SECTION_GAP  # 最后一张卡片下面不加空隙
            return sections, total_height

        def draw_sidebar_header_row(header_rect, title, expanded, clip=None):
            """画一条分区标题行（"方块属性：▼" / "存活方块：▼"）并画三角形。"""
            header_hover = header_rect.collidepoint(逻辑鼠标位置())
            pygame.draw.rect(
                internal_screen,
                config.SIDEBAR_TOGGLE_HOVER_COLOR if header_hover
                else config.SIDEBAR_TOGGLE_BG_COLOR,
                (header_rect.x * superscale, header_rect.y * superscale,
                 header_rect.width * superscale, header_rect.height * superscale))
            header_text_width = sidebar_measure_width(
                title, config.SIDEBAR_TOGGLE_FONT_SIZE, bold=True)
            header_text_x = header_rect.x + config.SIDEBAR_HEADER_PADDING_LEFT
            queue_screen_text(
                title,
                midleft=(header_text_x * superscale,
                         header_rect.centery * superscale),
                fontsize=config.SIDEBAR_TOGGLE_FONT_SIZE * superscale,
                bold=True, color=config.SIDEBAR_TOGGLE_TEXT_COLOR,
                clip=clip)
            # 三角形单独用多边形画（不依赖字体里有没有 ▼/▲ 字形）：
            # 展开时朝下（▼，内容在下面）；收起时朝上（▲）。
            triangle_half = config.SIDEBAR_TOGGLE_TRIANGLE_SIZE
            triangle_cx = (header_text_x + header_text_width
                           + config.SIDEBAR_TOGGLE_TRIANGLE_GAP + triangle_half)
            triangle_cy = header_rect.centery
            if expanded:
                triangle_points = [
                    (triangle_cx - triangle_half, triangle_cy - triangle_half * 0.55),
                    (triangle_cx + triangle_half, triangle_cy - triangle_half * 0.55),
                    (triangle_cx, triangle_cy + triangle_half * 0.75),
                ]
            else:
                triangle_points = [
                    (triangle_cx - triangle_half, triangle_cy + triangle_half * 0.55),
                    (triangle_cx + triangle_half, triangle_cy + triangle_half * 0.55),
                    (triangle_cx, triangle_cy - triangle_half * 0.75),
                ]
            pygame.draw.polygon(
                internal_screen, config.SIDEBAR_TOGGLE_TRIANGLE_COLOR,
                [(x * superscale, y * superscale) for x, y in triangle_points])
            pygame.draw.rect(
                internal_screen, config.SIDEBAR_TOGGLE_BORDER_COLOR,
                (header_rect.x * superscale,
                 (header_rect.bottom - config.SIDEBAR_TOGGLE_BORDER_WIDTH) * superscale,
                 header_rect.width * superscale,
                 config.SIDEBAR_TOGGLE_BORDER_WIDTH * superscale))

        def draw_sidebar():
            """
            画右侧侧边栏：底色、固定的顶部标题栏、可滚动的内容区、滚动条。
            内容区的卡片和文字都按当前 sidebar_scroll 往上偏移；
            超出内容区范围的部分用裁剪裁掉，所以文字不会"漏"到标题栏或窗口外。
            """
            # 滑块矩形每帧都要更新，必须在嵌套函数里声明 nonlocal，
            # 否则下面赋值只会建一个"局部变量"，外面的滚动条判定永远停在旧位置。
            nonlocal sidebar_scrollbar_thumb_rect, sidebar_roster_header_rect
            # ---- 1. 整列底色 + 与战斗场景之间的分隔线 ----
            pygame.draw.rect(
                internal_screen, config.SIDEBAR_BG_COLOR,
                (sidebar_rect.x * superscale, sidebar_rect.y * superscale,
                 sidebar_rect.width * superscale, sidebar_rect.height * superscale))
            pygame.draw.rect(
                internal_screen, config.SIDEBAR_BORDER_COLOR,
                (sidebar_rect.x * superscale, 0,
                 config.SIDEBAR_BORDER_WIDTH * superscale,
                 sidebar_rect.height * superscale))
            # ---- 2. 顶部固定标题栏（滚动内容时这一栏不动） ----
            pygame.draw.rect(
                internal_screen, config.SIDEBAR_HEADER_BG_COLOR,
                (sidebar_header_rect.x * superscale, 0,
                 sidebar_header_rect.width * superscale,
                 sidebar_header_rect.height * superscale))
            pygame.draw.rect(
                internal_screen, config.SIDEBAR_HEADER_BORDER_COLOR,
                (sidebar_header_rect.x * superscale,
                 (config.SIDEBAR_HEADER_HEIGHT
                  - config.SIDEBAR_HEADER_BORDER_WIDTH) * superscale,
                 sidebar_header_rect.width * superscale,
                 config.SIDEBAR_HEADER_BORDER_WIDTH * superscale))
            queue_screen_text(
                config.SIDEBAR_HEADER_TEXT,
                midleft=((battle_width + config.SIDEBAR_HEADER_PADDING_LEFT) * superscale,
                         config.SIDEBAR_HEADER_HEIGHT * superscale / 2),
                fontsize=config.SIDEBAR_HEADER_FONT_SIZE * superscale,
                bold=True, color=config.SIDEBAR_HEADER_TEXT_COLOR)

            # ---- 2.5 "方块属性：▼"固定标题行（滚动时不动） ----
            draw_sidebar_header_row(
                sidebar_toggle_rect, config.SIDEBAR_DETAIL_TITLE,
                sidebar_detail_expanded)

            # ---- 3. 内容区：卡片从 sidebar_scroll 处开始往上卷 ----
            view_rect_canvas = pygame.Rect(
                sidebar_view_rect.x * superscale, sidebar_view_rect.y * superscale,
                sidebar_view_rect.width * superscale, sidebar_view_rect.height * superscale)
            # 背景和圆点、竖条画在画布上，用画布裁剪；文字稍后画在窗口上，
            # 画的时候单独给 queue_screen_text 传 clip，保证同样被裁掉。
            internal_screen.set_clip(view_rect_canvas)
            # 内容从上往下排：先"方块属性"详情卡片（展开时），再"存活方块"标题行和名单卡片。
            # 两者共用同一个 sidebar_scroll，所以是一起滚动的。
            card_y = sidebar_view_rect.y - sidebar_scroll

            # ---- 3.1 方块属性详情卡片 ----
            if (sidebar_detail_expanded and sidebar_detail_height > 0
                    and card_y + sidebar_detail_height >= sidebar_view_rect.y
                    and card_y <= sidebar_view_rect.bottom):
                detail_rect_canvas = pygame.Rect(
                    sidebar_view_rect.x * superscale, card_y * superscale,
                    sidebar_view_rect.width * superscale,
                    sidebar_detail_height * superscale)
                # 白色圆角卡片 + 细边框（和阵营卡片同一套样式）
                pygame.draw.rect(
                    internal_screen, config.SIDEBAR_CARD_BG_COLOR,
                    detail_rect_canvas,
                    border_radius=int(round(config.SIDEBAR_CARD_RADIUS * superscale)))
                pygame.draw.rect(
                    internal_screen, config.SIDEBAR_CARD_BORDER_COLOR,
                    detail_rect_canvas,
                    width=max(1, int(round(
                        config.SIDEBAR_CARD_BORDER_WIDTH * superscale))),
                    border_radius=int(round(config.SIDEBAR_CARD_RADIUS * superscale)))
                # 左侧竖条用选中方块的阵营颜色；没选方块时用灰色。
                detail_color = sidebar_ball_color(current_detail_ball)
                accent_w = config.SIDEBAR_ACCENT_WIDTH * superscale
                pygame.draw.rect(
                    internal_screen, detail_color,
                    (detail_rect_canvas.x + 1, detail_rect_canvas.y + 1,
                     accent_w, detail_rect_canvas.height - 2),
                    border_radius=max(1, int(round(accent_w / 2))))
                # 逐行画详情文字（坐标、字号仍然是画布像素）。
                detail_text_x = (detail_rect_canvas.x
                                 + config.SIDEBAR_CARD_PADDING * superscale)
                detail_text_y = (detail_rect_canvas.y
                                 + config.SIDEBAR_CARD_PADDING * superscale)
                for item in sidebar_detail_lines:
                    if item["type"] == "gap":
                        detail_text_y += item["height"] * superscale
                        continue
                    if item["type"] == "desc_box":
                        # 说明框：浅色圆角底 + 边框，里面是中文描述。
                        # 它只出现在可点击条目下面，条目本身的样式不变。
                        box_x = detail_text_x + item["indent"] * superscale
                        box_w = ((sidebar_view_rect.width
                                  - config.SIDEBAR_CARD_PADDING * 2
                                  - item["indent"]) * superscale)
                        box_rect_canvas = pygame.Rect(
                            box_x, detail_text_y, box_w,
                            item["height"] * superscale)
                        pygame.draw.rect(
                            internal_screen, config.SIDEBAR_SKILL_DESC_BG_COLOR,
                            box_rect_canvas,
                            border_radius=int(round(
                                config.SIDEBAR_SKILL_DESC_RADIUS * superscale)))
                        pygame.draw.rect(
                            internal_screen, config.SIDEBAR_SKILL_DESC_BORDER_COLOR,
                            box_rect_canvas,
                            width=max(1, int(round(
                                config.SIDEBAR_SKILL_DESC_BORDER_WIDTH * superscale))),
                            border_radius=int(round(
                                config.SIDEBAR_SKILL_DESC_RADIUS * superscale)))
                        desc_text_x = (box_x
                                       + config.SIDEBAR_SKILL_DESC_PADDING * superscale)
                        desc_text_y = (detail_text_y
                                       + config.SIDEBAR_SKILL_DESC_PADDING * superscale)
                        for desc_line in item["text_lines"]:
                            queue_screen_text(
                                desc_line,
                                topleft=(desc_text_x, desc_text_y),
                                fontsize=config.SIDEBAR_SKILL_DESC_FONT_SIZE * superscale,
                                bold=False,
                                color=config.SIDEBAR_SKILL_DESC_TEXT_COLOR,
                                clip=view_rect_canvas)
                            desc_text_y += (config.SIDEBAR_SKILL_DESC_LINE_HEIGHT
                                            * superscale)
                        detail_text_y += item["height"] * superscale
                        continue
                    queue_screen_text(
                        item["text"],
                        topleft=(detail_text_x + item["indent"] * superscale,
                                 detail_text_y),
                        fontsize=item["font_size"] * superscale,
                        bold=item["bold"], color=item["color"],
                        clip=view_rect_canvas)
                    detail_text_y += item["height"] * superscale
                card_y += sidebar_detail_height + config.SIDEBAR_SECTION_GAP

            # ---- 3.2 "存活方块"标题行 + 阵营名单卡片 ----
            # 标题行放在可滚动内容里（跟着名单一起滚），点它单独收起/展开名单；
            # 上面的"方块属性"标题行是固定的，互不影响。
            sidebar_roster_header_rect = pygame.Rect(
                sidebar_view_rect.x, card_y, sidebar_view_rect.width,
                config.SIDEBAR_TOGGLE_ROW_HEIGHT)
            draw_sidebar_header_row(
                sidebar_roster_header_rect, config.SIDEBAR_ROSTER_TITLE,
                sidebar_roster_expanded, clip=view_rect_canvas)
            card_y += (config.SIDEBAR_TOGGLE_ROW_HEIGHT
                       + config.SIDEBAR_CONTENT_MARGIN)
            if not sidebar_roster_expanded:
                # 名单收起：只留"存活方块"标题行，下面不画卡片。
                pass
            elif not sidebar_sections:
                # 场上没有方块：在"存活方块"标题行下面显示一句灰色提示。
                hint_y = max(sidebar_view_rect.y + 18, card_y + 6)
                queue_screen_text(
                    config.SIDEBAR_EMPTY_TEXT,
                    midtop=(sidebar_view_rect.centerx * superscale,
                            hint_y * superscale),
                    fontsize=config.SIDEBAR_EMPTY_FONT_SIZE * superscale,
                    bold=False, color=config.SIDEBAR_EMPTY_TEXT_COLOR,
                    clip=view_rect_canvas)
            else:
                for section in sidebar_sections:
                    card_height = section["height"]
                    # 只画和可视区有交集的卡片（完全滚出去的跳过）。
                    if (card_y + card_height >= sidebar_view_rect.y
                            and card_y <= sidebar_view_rect.bottom):
                        card_rect_canvas = pygame.Rect(
                            sidebar_view_rect.x * superscale, card_y * superscale,
                            sidebar_view_rect.width * superscale,
                            card_height * superscale)
                        # 白色圆角卡片 + 细边框
                        pygame.draw.rect(
                            internal_screen, config.SIDEBAR_CARD_BG_COLOR,
                            card_rect_canvas,
                            border_radius=int(round(config.SIDEBAR_CARD_RADIUS * superscale)))
                        pygame.draw.rect(
                            internal_screen, config.SIDEBAR_CARD_BORDER_COLOR,
                            card_rect_canvas,
                            width=max(1, int(round(
                                config.SIDEBAR_CARD_BORDER_WIDTH * superscale))),
                            border_radius=int(round(config.SIDEBAR_CARD_RADIUS * superscale)))
                        # 卡片左边一条阵营颜色竖条，方便一眼看出是哪个阵营。
                        accent_w = config.SIDEBAR_ACCENT_WIDTH * superscale
                        pygame.draw.rect(
                            internal_screen, section["color"],
                            (card_rect_canvas.x + 1, card_rect_canvas.y + 1,
                             accent_w, card_rect_canvas.height - 2),
                            border_radius=max(1, int(round(accent_w / 2))))

                        text_x = (card_rect_canvas.x
                                  + (config.SIDEBAR_CARD_PADDING
                                     + config.SIDEBAR_CARD_TEXT_INDENT) * superscale)
                        text_y = card_rect_canvas.y + config.SIDEBAR_CARD_PADDING * superscale
                        dot_x = (card_rect_canvas.x
                                 + (config.SIDEBAR_CARD_PADDING + 5) * superscale)
                        # 阵营标题（可能换行成两行），第一行左边画一个阵营颜色小圆点。
                        for line_index, line_text in enumerate(section["header_lines"]):
                            if line_index == 0:
                                pygame.draw.circle(
                                    internal_screen, section["color"],
                                    (int(dot_x),
                                     int(text_y + config.SIDEBAR_FACTION_LINE_HEIGHT
                                         * superscale / 2)),
                                    max(2, int(round(4 * superscale))))
                            queue_screen_text(
                                line_text,
                                topleft=(text_x, text_y),
                                fontsize=config.SIDEBAR_FACTION_FONT_SIZE * superscale,
                                bold=True, color=config.SIDEBAR_TEXT_COLOR,
                                clip=view_rect_canvas)
                            text_y += config.SIDEBAR_FACTION_LINE_HEIGHT * superscale
                        text_y += config.SIDEBAR_HEADER_UNIT_GAP * superscale
                        # 每个方块：第一行左边一个小圆点，名字太长就换行/省略。
                        for lines in section["unit_lines"]:
                            for line_index, line_text in enumerate(lines):
                                if line_index == 0:
                                    pygame.draw.circle(
                                        internal_screen, section["color"],
                                        (int(dot_x),
                                         int(text_y + config.SIDEBAR_BLOCK_LINE_HEIGHT
                                             * superscale / 2)),
                                        max(2, int(round(2.5 * superscale))))
                                queue_screen_text(
                                    line_text,
                                    topleft=(text_x, text_y),
                                    fontsize=config.SIDEBAR_BLOCK_FONT_SIZE * superscale,
                                    bold=False, color=config.SIDEBAR_UNIT_TEXT_COLOR,
                                    clip=view_rect_canvas)
                                text_y += config.SIDEBAR_BLOCK_LINE_HEIGHT * superscale
                            text_y += config.SIDEBAR_UNIT_GAP * superscale
                    card_y += card_height + config.SIDEBAR_SECTION_GAP
            internal_screen.set_clip(None)

            # ---- 4. 滚动条：内容比可视区高时才出现 ----
            if sidebar_max_scroll > 0 and sidebar_content_height > 0:
                track = sidebar_scrollbar_track_rect
                track_canvas = (track.x * superscale, track.y * superscale,
                                track.width * superscale, track.height * superscale)
                pygame.draw.rect(
                    internal_screen, config.SIDEBAR_SCROLLBAR_TRACK_COLOR,
                    track_canvas, border_radius=int(round(track.width * superscale / 2)))
                # 滑块高度和内容/可视区比例成正比，但不能小于最小高度。
                thumb_height = max(
                    config.SIDEBAR_SCROLLBAR_MIN_THUMB,
                    track.height * sidebar_view_rect.height / sidebar_content_height)
                thumb_height = min(thumb_height, track.height)
                travel = max(1.0, track.height - thumb_height)
                thumb_offset = travel * (sidebar_scroll / sidebar_max_scroll)
                thumb_y = track.y + thumb_offset
                sidebar_scrollbar_thumb_rect = pygame.Rect(
                    int(round(track.x)), int(round(thumb_y)),
                    int(round(track.width)), int(round(thumb_height)))
                thumb_hover = (sidebar_drag is not None
                               and sidebar_drag.get("mode") == "thumb") \
                    or sidebar_scrollbar_thumb_rect.collidepoint(逻辑鼠标位置())
                pygame.draw.rect(
                    internal_screen,
                    config.SIDEBAR_SCROLLBAR_THUMB_HOVER_COLOR if thumb_hover
                    else config.SIDEBAR_SCROLLBAR_THUMB_COLOR,
                    (sidebar_scrollbar_thumb_rect.x * superscale,
                     sidebar_scrollbar_thumb_rect.y * superscale,
                     sidebar_scrollbar_thumb_rect.width * superscale,
                     sidebar_scrollbar_thumb_rect.height * superscale),
                    border_radius=int(round(
                        sidebar_scrollbar_thumb_rect.width * superscale / 2)))
            else:
                # 内容不够长：没有滚动条，滑块矩形清空（避免还能点到隐藏的滑块）。
                sidebar_scrollbar_thumb_rect = pygame.Rect(0, 0, 0, 0)

        # ---------- 第八步：准备物理参数（弹性碰撞、质量、速度回归） ----------
        # 撞墙是"完全反弹"：速度方向反一下、速度大小不变（不损失移速）。
        # 方块碰方块按"动量守恒"的完全弹性公式临时交换速度，
        # 每个方块的质量在图鉴的 "mass" 字段里配（越大越重、越难被撞开）。
        # 碰撞造成的"临时速度"会在物理步里快速回归各自动的"巡航速度"
        #（图鉴 speed），回归快慢在 config.SPEED_RETURN_RATE 里调。
        # 战斗场景摩擦阻力 = 0：没有速度衰减规则，方块不撞东西就永远保持原速运动。

        # ---------- 第八点五步：准备"固定时间步长"的物理节奏 ----------
        # 之前是"每帧方块走多少，取决于这一帧实际花了多久"，帧耗时稍有波动，
        # 慢速方块每帧只走零点几像素，再被画面四舍五入成整像素，就会一顿一顿。
        # 现在改成：画面每帧照画，物理攒够 1/60 秒才固定走一小步，
        # 每一步方块走的路程完全一样，慢速爬行就均匀了。
        FPS = 60              # 帧率目标：和普通 60Hz 显示器一致
        fixed_dt = 1.0 / FPS  # 物理每步固定的时长：1/60 秒
        accum_time = 0.0      # 已经攒下、但还没走的物理时间（秒）
        max_accum = 0.05      # 最多攒 0.05 秒，防止某一刻卡顿后方块猛然跳一大段

        # 碰撞状态字典：记住"每一对方块，上一物理步有没有叠在一起"。
        # 用处：判断"刚撞上的那一刻"。只有"从没叠着 → 刚叠着"才算一次
        # 真正的碰撞并扣一次血；之后一直贴着不动就不再重复扣血
        # （否则两个方块挤在墙边贴住不动时，会每秒狂扣几十次血，
        #  画面里却没看到任何碰撞反弹）。
        碰撞状态 = {}

        # 伤害数字列表：记录所有正在屏幕上显示的红色伤害数字。
        # 每个数字是一个字典，由下面的 生成伤害数字 函数加进来，
        # 每帧在画画面时统一"变老、删除过期、绘制"（不随物理走，
        # 只跟着受伤的方块移动）。
        伤害数字列表 = []

        # 回血数字列表：记录所有正在屏幕上显示的绿色回血数字。
        # 结构和"伤害数字列表"完全一样（字典键一样），由下面的
        # 生成回血数字 函数加进来，每帧在画画面时统一
        # "变老、删除过期、绘制"（不随物理走，只跟着回血的方块移动）。
        回血数字列表 = []

        # 冰冻方块的技能（施加状态）现在在模块开头的 apply_ice_status 里实现，
        # 状态的施加/查询/移除统一走 has_status / get_status / set_status /
        # remove_status 四个模块级函数，效果数值在 config.STATUS_DEFS。

        def 球质量(ball):
            """
            取出某个方块"真正的质量"（图鉴里的 "mass" 字段）。
            质量是一个数值，只影响"方块碰方块"时的弹性碰撞结算：
                质量大 = 很重，撞到别人时自己速度变化小，别人更容易被弹飞；
                质量小 = 很轻，被撞后自己的速度变化大、飞得更远。
            撞墙不涉及质量：墙的质量视为无限大，方块撞墙速度大小完全不变。
            """
            return ball["数据"]["mass"]

        # 伤害数字不再自己渲染图片：ptext 自带缓存，同样的文字只渲染一次，
        # 所以这里只需把"文字内容"和"字号"记下来，画画面时交给 ptext 就行。

        def 生成伤害数字(球, 伤害值):
            """
            在某个方块附近生成一个"红色伤害数字"（格式：-伤害值）。
            它只是画面上的提示文字，不影响任何计算。

            调用方式（自动检测）：
                step_physics 在每小步开始前记下每个方块的剩余生命，
                一步走完后再对比：谁的命变少了，就调用本函数给谁显示
                "少了多少"的数字。所以不管伤害来源是什么（碰撞、冰冻、
                以后新增的技能），只要掉血就自动显示，不用每一种伤害
                都单独写一行调用。

            参数：
                方块    —— 因受伤而掉血的方块（数字会跟着它移动/飘动）
                伤害值 —— 这一小步里实际失去的生命值（≤ 0 不显示）
            """
            # 伤害值 ≤ 0 不显示（比如被冻住的方块打出 0 伤害、或者没掉血）
            if 伤害值 <= 0:
                return
            # 去掉浮点运算可能留下的多余尾巴（比如 0.1+0.2 会算出
            # 0.30000000000000004），保留两位小数就够了。
            伤害值 = round(伤害值, 2)
            # 数字格式：前面一个减号，再接伤害值。
            # 是整数（比如 20）显示成 -20；是小数（比如 20.3）显示成 -20.3。
            if abs(伤害值 - round(伤害值)) < 1e-9:
                文本 = "-" + str(int(round(伤害值)))
            else:
                文本 = "-" + str(伤害值)
            # 字号与"受伤方块的碰撞箱宽度"成正比：大方块受伤数字大，
            # 方块受伤数字小；再夹在 config.py 的最小/最大字号之间。
            字号 = 球["hitbox_width"] * config.DAMAGE_FONT_SIZE_FACTOR
            字号 = max(config.DAMAGE_FONT_SIZE_MIN,
                       min(config.DAMAGE_FONT_SIZE_MAX, 字号))
            # 数值缩放：以 config.DAMAGE_FONT_SIZE_BASE（默认 50）为基准——
            # 伤害值正好等于基准时字号保持原样；伤害值小于基准 → 字号按
            # "伤害值 ÷ 基准值"的比例缩小（小伤害显示得更小）；大于基准 →
            # 按同样比例放大（大伤害显示得更大）。算完后再夹一次最小/最大
            # 字号，保证最终字号永远不会超过最小最大限制。
            字号 = 字号 * (伤害值 / config.DAMAGE_FONT_SIZE_BASE)
            字号 = max(config.DAMAGE_FONT_SIZE_MIN,
                       min(config.DAMAGE_FONT_SIZE_MAX, 字号))
            # 判断这个方块上现在有没有"还很显眼"的伤害数字：
            # 只要还有数字的不透明度 >= config.DAMAGE_OFFSET_OPACITY
            # （也就是还没淡到那个值以下、还看得清），
            # 新数字就不能原地弹出来，否则会整个盖在旧数字上、看不清。
            # 这种情况就让新数字"向左 / 向右 / 向下"随机偏移一段距离后再出现。
            有还显眼的数字 = any(伤害数字当前不透明度(d) >= config.DAMAGE_OFFSET_OPACITY
                               for d in 伤害数字列表 if d["ball"] is 球)
            偏移方向x, 偏移方向y = 0.0, 0.0
            if 有还显眼的数字:
                # 随机挑一个方向：左（x 为负）、右（x 为正）、下（y 为正）
                方向 = random.choice([(-1, 0), (1, 0), (0, 1)])
                # 随机挑一个距离（在 config.py 的最小/最大之间，单位是显示像素）
                距离 = random.uniform(config.DAMAGE_OFFSET_MIN, config.DAMAGE_OFFSET_MAX)
                偏移方向x = 方向[0] * 距离
                偏移方向y = 方向[1] * 距离
            # 把新数字装进列表：画画面时会统一更新和绘制。
            # 文字内容 + 字号交给 ptext 去渲染（ptext 自带缓存，同样的字只渲染一次）；
            # 字号已经包含超采样倍数：画面画在 superscale 倍大的画布上，
            # 数字必须跟着放大，缩小后大小才正好。
            伤害数字列表.append({
                "ball": 球,             # 跟着哪个方块显示（方块动了数字跟着动）
                "text": 文本,           # 伤害数字的文字内容（"-20"、"-20.3" 这种）
                "fontsize": 字号 * superscale,  # 字号（画布像素）
                "elapsed": 0.0,         # 已经显示了多久（秒），用来算飘动高度和不透明度
                "off_x": 偏移方向x,      # 相对方块中心的左右偏移（显示像素，正 = 偏右）
                "off_y": 偏移方向y,      # 相对方块中心的上下偏移（显示像素，正 = 偏下）
            })

        def 伤害数字当前不透明度(d):
            """
            根据某个伤害数字"已经显示了多久"，算出它此刻的不透明度（0~255）。
            规则（数值都在 config.py 里调）：
                1. 还没到"开始变淡"的时间（DAMAGE_FADE_START）之前：
                   数字始终保持设置的"初始不透明度"（DAMAGE_OPACITY_INITIAL）。
                2. 到了开始变淡的时间后：平均每秒钟减少 DAMAGE_FADE_RATE
                   的不透明度，一直减到 0（完全看不见）。
                数字"总共显示多久"不是单独设的，而是由上面两个数算出来的：
                   总时长 = 开始变淡时间 + 初始不透明度 ÷ 每秒减少量。
            """
            if d["elapsed"] <= config.DAMAGE_FADE_START:
                # 还没开始变淡：保持初始不透明度
                return config.DAMAGE_OPACITY_INITIAL
            # 已经进入变淡阶段：从初始不透明度里，减去
            # "淡了多长时间 × 每秒钟减少多少"，可能减成负数，
            # 负的按 0 算（完全看不见，后面会被删掉）。
            淡了多久 = d["elapsed"] - config.DAMAGE_FADE_START
            return config.DAMAGE_OPACITY_INITIAL - 淡了多久 * config.DAMAGE_FADE_RATE

        # 回血数字的函数照抄上面"伤害数字"的一套（逻辑一模一样，只是
        # 文字是正的加血值、颜色默认绿色、数值从"回血数字设置"里读），
        # 让回血提示的显示方式和掉血提示保持一致：向上飘、淡出、防重叠。

        def 生成回血数字(球, 回血值):
            """
            在某个方块附近生成一个"绿色回血数字"（格式：+回血值）。
            它只是画面上的提示文字，不影响任何计算。

            调用方式（自动检测）：
                step_physics 在每小步开始前记下每个方块的剩余生命，
                一步走完后再对比：谁的命变多了，就调用本函数给谁显示
                "多了多少"的数字。所以不管回血来源是什么（烈焰升级
                加生命、烈焰升级第 3 次被烧回血、以后新增的回复），
                只要生命增加就自动显示，不用每一种回血都单独写一行。

            参数：
                方块    —— 因回血而生命增加的方块（数字会跟着它移动/飘动）
                回血值 —— 这一小步里实际增加的生命值（≤ 0 不显示）
            """
            # 回血值 ≤ 0 不显示（比如没回血）
            if 回血值 <= 0:
                return
            # 去掉浮点运算可能留下的多余尾巴，保留两位小数
            回血值 = round(回血值, 2)
            # 数字格式：前面一个加号，再接回血值。
            # 是整数（比如 20）显示成 +20；是小数（比如 20.3）显示成 +20.3。
            if abs(回血值 - round(回血值)) < 1e-9:
                文本 = "+" + str(int(round(回血值)))
            else:
                文本 = "+" + str(回血值)
            # 字号与"回血方块的碰撞箱宽度"成正比；再夹在 config.py 的
            # HEAL_FONT_SIZE_MIN / MAX 之间。
            字号 = 球["hitbox_width"] * config.HEAL_FONT_SIZE_FACTOR
            字号 = max(config.HEAL_FONT_SIZE_MIN,
                       min(config.HEAL_FONT_SIZE_MAX, 字号))
            # 数值缩放：以 config.HEAL_FONT_SIZE_BASE（默认 50）为基准——
            # 回血值恰好等于基准时字号保持原样；小于基准 → 字号按
            # "回血值 ÷ 基准值"比例缩小（少回血显示得更小）；大于基准 →
            # 按同样比例放大（多回血显示得更大）。算完后再夹一次最小/最大
            # 字号，保证最终字号永远不会超过最小最大限制。
            字号 = 字号 * (回血值 / config.HEAL_FONT_SIZE_BASE)
            字号 = max(config.HEAL_FONT_SIZE_MIN,
                       min(config.HEAL_FONT_SIZE_MAX, 字号))
            # 判断这个方块上现在有没有"还很显眼"的数字（回血或伤害都要算）：
            # 只要还有数字不透明度 >= config.HEAL_OFFSET_OPACITY，
            # 新数字就不能原地弹出来，否则会和旧数字叠在一起看不清；
            # 这种情况就让新数字"向左 / 向右 / 向下"随机偏移一段距离再出现。
            有还显眼的数字 = any(伤害数字当前不透明度(d) >= config.HEAL_OFFSET_OPACITY
                               for d in 伤害数字列表 if d["ball"] is 球) \
                or any(回血数字当前不透明度(d) >= config.HEAL_OFFSET_OPACITY
                       for d in 回血数字列表 if d["ball"] is 球)
            偏移方向x, 偏移方向y = 0.0, 0.0
            if 有还显眼的数字:
                # 随机挑一个方向：左、右、下
                方向 = random.choice([(-1, 0), (1, 0), (0, 1)])
                # 随机挑一个距离（config 的最小/最大之间，单位是显示像素）
                距离 = random.uniform(config.HEAL_OFFSET_MIN, config.HEAL_OFFSET_MAX)
                偏移方向x = 方向[0] * 距离
                偏移方向y = 方向[1] * 距离
            # 把新数字装进列表：画画面时会统一更新和绘制（需要的事
            # 文字内容 + 字号交给 ptext 渲染，字号已经包含超采样倍数）。
            回血数字列表.append({
                "ball": 球,             # 跟随哪个方块显示（方块动了数字跟着动）
                "text": 文本,           # 回血数字的文字内容（"+20"、"+20.3" 这种）
                "fontsize": 字号 * superscale,  # 字号（画布像素）
                "elapsed": 0.0,         # 已经显示了多久（秒），用来算飘动高度和不透明度
                "off_x": 偏移方向x,      # 相对方块中心的左右偏移（显示像素，正 = 偏右）
                "off_y": 偏移方向y,      # 相对方块中心的上下偏移（显示像素，正 = 偏下）
            })

        def 回血数字当前不透明度(d):
            """
            根据某个回血数字"已经显示了多久"，算出它此刻的不透明度（0~255）。
            规则和伤害数字一样（数值都在 config.py 的"回血数字设置"里调）：
                1. 还没到"开始变淡"的时间（HEAL_FADE_START）之前：
                   数字始终保持设置的"初始不透明度"（HEAL_OPACITY_INITIAL）。
                2. 到了开始变淡的时间后：平均每秒钟减少 HEAL_FADE_RATE
                   的不透明度，一直减到 0（完全看不见）。
            """
            if d["elapsed"] <= config.HEAL_FADE_START:
                # 还没开始变淡：保持初始不透明度
                return config.HEAL_OPACITY_INITIAL
            # 已经进入变淡阶段：从初始不透明度里减去
            # "淡了多长时间 × 每秒钟减少多少"，可能减成负数，
            # 负的按 0 算（完全看不见，后面会被删掉）。
            淡了多久 = d["elapsed"] - config.HEAL_FADE_START
            return config.HEAL_OPACITY_INITIAL - 淡了多久 * config.HEAL_FADE_RATE

        def step_physics(dt):
            """
            让所有方块按固定步长前进一小步（移动 + 撞墙 + 方块互碰 + 扣血）。
            它是嵌在 main() 里面定义的函数，能直接使用外面已经准备好的
            小球列表、活动范围。
            dt 永远固定等于 1/60 秒，所以每走一步，方块移动的距离都一样。
            """
            # 记下这一小步物理开始前，每个方块的剩余生命值。
            # 用处：一步走完后对比，谁的命变少了，就在谁身上显示伤害数字。
            # 这是"自动检测"的基础：不关心伤害具体来自哪里，
            # 只要生命值减少，就按减少量显示。
            步前生命 = {id(球): 球["hp"] for 球 in 小球列表}

            # ---- 移动所有方块 ----
            # 对名单里的每一个方块做同样的事：移动、撞墙、停下
            for 球 in 小球列表:
                # ---- 通用技能的“等待”触发：每个技能自己的计时器 ----
                update_generic_wait(球, dt)
                # ---- 状态机制：限时状态的计时（每步先检查，再移动） ----
                # 每个方块可能带着"冰-减速"或"冰冻"状态（由模块开头的
                # apply_ice_status 施加）。状态的剩余秒数存在 状态实例 的
                # "time_left" 里（在 球["statuses"] 中），每步减去 dt，
                # 减到 0 就自动移除状态、做"状态结束"的处理。
                # 以后要加新的限时状态，就照这里的两个分支再加一个。
                frozen = get_status(球, "frozen")
                if frozen:
                    # 冰冻状态：扣时间，时间到了就解冻。
                    # 冰冻自己也有 polarity（默认 "bad" = 自己的解冻倒计时照常走，
                    # 保证方块一定会解冻）。如果有人把它改成 "good"/"delay"，
                    # 那冻住期间连这个倒计时也暂停 —— 就等于"永久冻住"，
                    # config.py 里对这一条有警告，是真的会生效的（检查报告 M2）。
                    params = frozen["params"]
                    frozen_def = config.STATUS_DEFS["frozen"]
                    if not frozen_blocks_effect(球, "frozen"):
                        frozen["time_left"] -= dt
                        # 本次冻住已经持续了多少秒（只累计真正在冻着的时间）
                        params["frozen_elapsed"] = params.get("frozen_elapsed", 0.0) + dt
                    # 本次冻住的时间是否已经超过"取消 20% 上限"的门槛
                    long_frozen = (params.get("frozen_elapsed", 0.0)
                                   >= frozen_def["thaw_damage_uncap_seconds"])
                    # 被冰块撞出来的碎冰比例（不含解冻的基础伤害；
                    # 超过 20% 的部分已经按倍率减速，这里给作战记录显示用）
                    hit_ratio = thaw_hit_damage_ratio(
                        frozen_def,
                        params.get("frozen_elapsed", 0.0),
                        params["freeze_hit_count"])
                    # 直接算出"叠到 100% 需要被冰块撞多少次"，再拿实际次数比
                    break_hit_count = thaw_break_hit_count(frozen_def)
                    # 超长冰冻 + 被撞次数达到门槛 → 不等时间走完，
                    # 立刻解除冰冻并结算碎冰伤害
                    shatter_break = (
                        long_frozen
                        and break_hit_count is not None
                        and params["freeze_hit_count"] >= break_hit_count)
                    # 作战记录：第一次跨过"超长冰冻"门槛时记一行（只记一次）
                    if long_frozen and not params.get("uncap_logged"):
                        params["uncap_logged"] = True
                        hit_threshold = ("{} 次".format(break_hit_count)
                                         if break_hit_count is not None
                                         else "不会自动触发")
                        battle_record_event(
                            "{} 已经被冻住 {} 秒：碎冰伤害取消 {}% 上限"
                            "（被冰块撞 {} 次，当前叠加 {}%，碎冰门槛：{}）".format(
                                球["display_name"],
                                _br_number(params["frozen_elapsed"]),
                                _br_number(frozen_def["thaw_damage_hit_ratio_cap"] * 100),
                                params["freeze_hit_count"],
                                _br_number(hit_ratio * 100),
                                hit_threshold))
                    if frozen["time_left"] <= 0 or shatter_break:
                        # 先把状态移除（解冻后它的一切效果都不再生效）
                        remove_status(球, "frozen")
                        # 解冻时的速度处理（新规则）：
                        # 撞飞获得的速度"归零"；但如果解冻那一刻还在动
                        # （撞飞速度还没衰减完），就按"之前的方向"（撞飞方向）
                        # 恢复"被减速前"的速度继续运动；没在动才走随机方向。
                        # "被减速前"的速度存在状态的参数里（施加冰冻时，
                        # 从被删掉的"冰-减速"状态里转交过来的）。
                        orig_speed = params.get("orig_speed", 0.0)
                        current_speed = (球["vx"] ** 2 + 球["vy"] ** 2) ** 0.5
                        if current_speed > 0 and orig_speed > 0:
                            # 解冻时还在动：方向保持现在的方向，速度恢复成
                            # "被减速前"的大小（撞飞速度被替换成正常速度）
                            scale_ratio = orig_speed / current_speed
                            球["vx"] *= scale_ratio
                            球["vy"] *= scale_ratio
                        elif current_speed <= 0:
                            # 解冻时完全没在动：朝随机方向开始运动（原来的方式）
                            random_angle = random.uniform(0, 2 * math.pi)
                            球["vx"] = orig_speed * math.cos(random_angle)
                            球["vy"] = orig_speed * math.sin(random_angle)
                        # （特殊情况：orig_speed = 0 但解冻前正被撞飞，
                        #  就保持当前速度继续飞，不额外处理）
                        # 解冻还要损失一点生命（"解冻代价" / 碎冰）：
                        # 基础部分在被冻住那一刻就算好存在状态的参数里
                        # （= thaw_damage_base + 最大生命 × thaw_damage_ratio），这里直接扣；
                        # 另外，本次冻住期间每被"冰冻方块"撞到一次，再按
                        # thaw_damage_hit_ratio 叠一份（正常最多叠到 20%；
                        # 冻住超过 thaw_damage_uncap_seconds 秒后取消这个上限，
                        # 叠到 thaw_damage_hit_ratio_break = 100% 时由上面的
                        # shatter_break 提前解除冰冻）。
                        # 注意：100% 只算"按被撞次数叠出来的这一部分"，不含基础伤害；
                        # 以后加"减伤"时，实际扣多少再交给减伤机制决定。
                        extra_ratio = thaw_hit_damage_ratio(
                            frozen_def,
                            params.get("frozen_elapsed", 0.0),
                            params["freeze_hit_count"])
                        extra_loss = extra_ratio * 球["max_hp"]
                        thaw_hp_before = 球["hp"]
                        thaw_damage_total = params["thaw_damage"] + extra_loss
                        thaw_source = "碎冰" if shatter_break else "解冻代价"
                        # 统一走"闪避 → 护盾 → 生命"的结算
                        # 伤害归属：解冻代价/碎冰不在文档列出的“冰冻伤害”里，
                        # 按默认普通伤害处理；它是冰冻状态造成的，来源算“其他伤害”。
                        apply_damage_to_ball(
                            球, thaw_damage_total, thaw_source, 小球列表,
                            damage_type=DAMAGE_TYPE_NORMAL,
                            damage_kind=DAMAGE_KIND_ATTACK,
                            damage_source=DAMAGE_SOURCE_OTHER)
                        # 作战记录：解冻代价 / 碎冰（基础损失 + 被冰块撞的次数带来的额外损失）
                        if shatter_break:
                            thaw_reason = (
                                "碎冰：本次冻住 {} 秒、被冰块撞 {} 次，按次数叠加到 {}% 最大生命，"
                                "冰冻提前解除（基础 {} 点 + 叠加 {} 点）".format(
                                    _br_number(params.get("frozen_elapsed", 0.0)),
                                    params["freeze_hit_count"],
                                    _br_number(extra_ratio * 100),
                                    _br_number(params["thaw_damage"]),
                                    _br_number(extra_loss)))
                        elif long_frozen:
                            thaw_reason = (
                                "解冻代价（本次冻住超过 {} 秒，{}% 上限已取消；"
                                "基础 {} 点 + 被冰块撞 {} 次的额外 {} 点）".format(
                                    _br_number(frozen_def["thaw_damage_uncap_seconds"]),
                                    _br_number(frozen_def["thaw_damage_hit_ratio_cap"] * 100),
                                    _br_number(params["thaw_damage"]),
                                    params["freeze_hit_count"],
                                    _br_number(extra_loss)))
                        else:
                            thaw_reason = (
                                "解冻代价（冻住时算好的 {} 点 + 冻住期间被冰块撞 {} 次的额外 {} 点）".format(
                                    _br_number(params["thaw_damage"]),
                                    params["freeze_hit_count"],
                                    _br_number(extra_loss)))
                        battle_record_hp(球, thaw_hp_before, thaw_reason)
                        # ---- 解冻了：把冻住期间欠下的"延迟生效"效果补做掉 ----
                        # （比如冻住时充满的充能球该回的血、够条件却没做的烈焰升级）。
                        # 必须等"frozen 状态已经移除"之后再做，否则这些效果
                        # 一看"还冻着"又会把自己记回账上、永远做不成。
                        # 补做出来的回血会被本步结尾的"自动检测回血"看到，
                        # 自动弹出绿色数字，不用另外写。
                        # 返回 True 表示"还欠一次充能充满回血"，在这里按和
                        # 充能机制完全相同的算法加上（不会超过最大生命）。
                        if flush_pending_effects(球, 小球列表):
                            heal_amount = get_skill_param(
                                球, "charge_negative", "full_heal",
                                config.CHARGE_HEAL)
                            if 球["hp"] < 球["max_hp"] and heal_amount > 0:
                                thaw_heal_before = 球["hp"]
                                球["hp"] = min(球["max_hp"],
                                               球["hp"] + heal_amount)
                                # 作战记录：冻住期间"充满"该回的血，解冻后补做
                                battle_record_hp(
                                    球, thaw_heal_before,
                                    "解冻后补做：冻住期间充满欠下的回血 +{}".format(
                                        _br_number(heal_amount)))
                        # 正极方块冻住期间"充满"欠下的"集团回血"：也在这里补做
                        #（可能欠了不止一次，就一次一次补出来）。
                        # 同样必须等"frozen 状态已经移除"之后再做，否则补做会被
                        # 认为"还冻着"、又记回账上。
                        while 球["pending_full_count"] > 0:
                            球["pending_full_count"] -= 1
                            heal_positive_group(球)
                        # 冻住期间"没施展出来"的延迟技能（技能 polarity = "delay"）：
                        # 解冻这一刻对着当时记下的目标、**只补做当时被冻住的那一个技能**。
                        # 目标已经死了/被回收的不再补（列表里找不到就跳过）。
                        if 球["pending_skills"]:
                            for skill_id, skill_target in list(球["pending_skills"]):
                                # 用 is 比较（方块是字典，== 会做整份字典深比较，又慢又没必要）
                                if any(b is skill_target for b in 小球列表):
                                    apply_single_collision_skill(
                                        skill_id, skill_target, 球)
                            球["pending_skills"][:] = []
                    else:
                        # 还没解冻：撞飞获得的速度随时间衰减
                        # （每秒钟减 params["knock_decay_rate"]，减成 0 就停下）
                        params = frozen["params"]
                        current_speed = (球["vx"] ** 2 + 球["vy"] ** 2) ** 0.5
                        if current_speed > 0:
                            本步衰减 = params["knock_decay_rate"] * dt
                            if current_speed <= 本步衰减:
                                球["vx"] = 0.0
                                球["vy"] = 0.0
                            else:
                                缩放比例 = (current_speed - 本步衰减) / current_speed
                                球["vx"] *= 缩放比例
                                球["vy"] *= 缩放比例
                else:
                    slow = get_status(球, "ice_slow")
                    if slow:
                        # 冰-减速状态：扣时间，时间到了就恢复原来的速度大小。
                        # 它的 polarity 默认是 "bad"（负面效果，冻住也照常倒数）；
                        # 如果把它改成 "good"/"delay"，冻住期间倒计时就暂停
                        #（解冻后接着数）—— 这就是 config 里那个开关真正生效的地方
                        #（检查报告 M2）。
                        if not frozen_blocks_effect(球, "ice_slow"):
                            slow["time_left"] -= dt
                        if slow["time_left"] <= 0:
                            params = slow["params"]
                            # 先把状态移除（移除后"冰-减速"的效果不再生效）
                            remove_status(球, "ice_slow")
                            # 恢复"被减速前"的速度大小（方向保持现在前进的方向）
                            current_speed = (球["vx"] ** 2 + 球["vy"] ** 2) ** 0.5
                            orig_speed = params.get("orig_speed", 0.0)
                            if current_speed > 0 and orig_speed > 0:
                                scale_ratio = orig_speed / current_speed
                                球["vx"] *= scale_ratio
                                球["vy"] *= scale_ratio

                # ---- 状态机制：充能加成（charge_boost）的计时 ----
                # 负极方块每收到一颗充能球就会获得（或重新数满）这个限时加成，
                # 持续秒数在 config 的"电球设置"（NEGATIVE_BOOST_SECONDS）里调。
                # 这里只负责"到点消失"：加成效果由 current_attack_value（攻击力 +2）
                # 和下面的"速度回归"（巡航速度 +10）在使用时临时加上去，
                # 所以这个状态本身不用改任何数值。
                # 冰冻规则：充能加成是"正面 buff"（config 里 polarity = "good"），
                # 所以方块被冻住期间它的倒计时**暂停不动**（解冻后接着数），
                # 由 frozen_blocks_effect 统一判断。
                boost = get_status(球, "charge_boost")
                if boost and not frozen_blocks_effect(球, "charge_boost"):
                    boost["time_left"] -= dt
                    if boost["time_left"] <= 0:
                        remove_status(球, "charge_boost")   # 加成结束

                # ---- 状态机制：烧伤（burn）的"周期性掉血" ----
                # 烧伤不是限时状态（没有"多少秒后结束"），而是"层数烧完才结束"：
                # 每过一段间隔烧一次：扣 烧伤等级 × 烧伤系数 的血，同时 层数 -1；
                # 层数烧到 0 就自动移除烧伤状态。
                # 间隔 = tick_interval（普通方块）/ tick_interval + tick_interval_fire_extra
                # （火焰方块更慢），数值都在 config.py 的状态图鉴里调。
                # 冰冻规则：看 burn 的 polarity（正负面）——
                #   "bad"（默认）→ 冻住的方块照样按时被烧、层数照常减少；
                #   "good"      → 冻住期间连倒计时都暂停，解冻后接着数；
                #   "delay"     → 倒计时照走，但到点先不烧、只记一笔，解冻那一刻补烧一次。
                # 这就是 config.py 里 polarity 开关真正生效的地方（检查报告 M2）。
                # 掉血的红色数字不用另外写：本步结束时"自动检测伤害"会看到
                # 这个方块的生命值变少了，自动在旁边弹出"-xx"的伤害数字。
                burn = get_status(球, "burn")
                if burn:
                    burn_def = config.STATUS_DEFS["burn"]
                    params = burn["params"]
                    # 这个方块烧一层的间隔（带特殊效果 immune_burn 的方块更慢）
                    burn_interval = burn_def["tick_interval"]
                    if has_effect(球, "immune_burn"):
                        burn_interval += get_effect_param(
                            球, "immune_burn", "burn_tick_extra", 0.0)
                    if frozen_blocks_effect(球, "burn"):
                        # 冻住 + 不是负面效果：现在不做
                        if status_is_delayed(球, "burn"):
                            # "delay"：倒计时照走，到点先记账，解冻时补烧一次
                            params["tick_timer"] -= dt
                            if params["tick_timer"] <= 0:
                                queue_pending_effect(球, "burn_tick")
                                params["tick_timer"] = burn_interval
                        # "good"：倒计时也暂停，什么都不做
                    else:
                        # 下一次烧的倒计时：每走一小步减去 dt 秒
                        params["tick_timer"] -= dt
                        if params["tick_timer"] <= 0:
                            params["tick_timer"] = burn_interval   # 重置倒计时
                            # 烧一次（扣血 / 层数 -1 / 第 3 次升级回血 / 烧完结束）
                            # 都统一走 apply_burn_tick，解冻补做时用的是同一份算法。
                            apply_burn_tick(球, 小球列表)

                # 位置 = 原位置 + 速度 × 时间（速度单位是像素/秒，乘以秒就是位移）
                # 注意：这里没有任何摩擦力，速度不会自己变小
                球["x"] += 球["vx"] * dt
                球["y"] += 球["vy"] * dt

                # --- 撞墙判定：全部按碰撞箱来算（主程序的职责） ---
                # 先根据碰撞箱类型，算出碰撞箱的四个边缘位置
                if 球["hitbox_type"] == "square":
                    # 正方形碰撞箱：(x, y) 就是碰撞箱左上角
                    hitbox_left = 球["x"]
                    hitbox_top = 球["y"]
                    hitbox_right = 球["x"] + 球["hitbox_width"]
                    hitbox_bottom = 球["y"] + 球["hitbox_height"]
                else:
                    # 圆形碰撞箱：圆心在 (x, y) 这个外接正方形的正中央
                    circle_cx = 球["x"] + 球["hitbox_size"]
                    circle_cy = 球["y"] + 球["hitbox_size"]
                    # 圆的左、右、上、下四个最远点
                    hitbox_left = circle_cx - 球["hitbox_size"]
                    hitbox_right = circle_cx + 球["hitbox_size"]
                    hitbox_top = circle_cy - 球["hitbox_size"]
                    hitbox_bottom = circle_cy + 球["hitbox_size"]

# 反弹：完全弹性，速度方向反一下、速度大小完全不变（不损失移速）。
                # 墙壁的质量视为"无限大"，所以方块撞墙不会掉速度。
                # touching 记录"这一步有没有贴着墙"：火焰方块只在"刚撞上墙
                # 那一刻"种火（上一步没贴着 → 这一步贴着了），
                # 之后一直顺着墙滑动时不会反复种火。
                touching = False
                # 记录"撞到的是哪面墙"（左/右/上/下）：撞墙火焰的圆心
                # 要锁定在"碰撞接触点"（真正碰到墙的那条边），所以得知道
                # 撞的是哪面墙。可能同时撞到"一面的横墙 + 一面的竖墙"（撞角落）。
                hit_left = False
                hit_right = False
                hit_top = False
                hit_bottom = False
                # 碰撞箱左边缘碰到左墙
                if hitbox_left <= 活动范围.left:
                    球["x"] = 活动范围.left            # 先夹回墙内，防止卡进墙里
                    球["vx"] = -球["vx"]  # 完全反弹：方向反一下，速度大小不变
                    touching = True                    # 撞到墙了（火焰方块要种火）
                    hit_left = True                  # 记下撞的是左墙
                # 碰撞箱右边缘碰到右墙
                elif hitbox_right >= 活动范围.right:
                    球["x"] = 活动范围.right - 球["hitbox_width"]
                    球["vx"] = -球["vx"]  # 完全反弹
                    touching = True
                    hit_right = True
                # 碰撞箱上边缘碰到上墙
                if hitbox_top <= 活动范围.top:
                    球["y"] = 活动范围.top
                    球["vy"] = -球["vy"]  # 完全反弹
                    touching = True
                    hit_top = True
                # 碰撞箱下边缘碰到下墙
                elif hitbox_bottom >= 活动范围.bottom:
                    球["y"] = 活动范围.bottom - 球["hitbox_height"]
                    球["vy"] = -球["vy"]  # 完全反弹
                    touching = True
                    hit_bottom = True
                # 拥有 plant_fire 技能的方块撞墙（刚撞上这一刻）：
                # 在"碰撞接触点"留下一团火。数值从该技能配置里读。
                if (touching and has_skill(球, "plant_fire")
                        and not frozen_blocks_skill(球, "plant_fire")
                        and not wall_touch_state.get(id(球), False)):
                    # 圆心先默认 = 方块中心，然后按"撞到哪面墙"钉到墙边上
                    #（撞角落时 xy 面会一起改到顶上，圆心 = 角落点）。
                    spawn_cx = 球["x"] + 球["hitbox_width"] / 2.0
                    spawn_cy = 球["y"] + 球["hitbox_height"] / 2.0
                    if hit_left:
                        spawn_cx = 活动范围.left
                    elif hit_right:
                        spawn_cx = 活动范围.right
                    if hit_top:
                        spawn_cy = 活动范围.top
                    elif hit_bottom:
                        spawn_cy = 活动范围.bottom
                    spawn_fire_zone(球, spawn_cx, spawn_cy, True)
                # 正横/正竖防卡死：只在“刚撞上墙”那一刻才随机偏转 0.5~2 度，
                # 避免方块在匀速直线运动途中突然变方向。
                # 注意顺序：必须**先读"上一步的贴墙状态"、再做判断、最后才写本步状态**。
                # 以前是先写后读（读到的一直是刚写进去的 True），条件永远不成立，
                # 撞墙偏转等于没写（检查报告 H1）。
                was_touching = wall_touch_state.get(id(球), False)
                if touching and not was_touching:
                    nudge_axis_aligned_direction(球)
                    contact_x = 球["x"] + 球["hitbox_width"] / 2.0
                    contact_y = 球["y"] + 球["hitbox_height"] / 2.0
                    if hit_left:
                        contact_x = 活动范围.left
                    elif hit_right:
                        contact_x = 活动范围.right
                    if hit_top:
                        contact_y = 活动范围.top
                    elif hit_bottom:
                        contact_y = 活动范围.bottom
                    run_generic_trigger(球, "撞墙", context={
                        "x": contact_x, "y": contact_y})
                # 记下这一步的贴墙状态，供下一物理步判断"是不是刚撞上"
                wall_touch_state[id(球)] = touching

            # --- 方块之间互相碰撞（碰撞箱之间的弹性反弹） ---
            # 把名单里的方块两两配对检查（i、j 代表两个不同的方块）
            for i in range(len(小球列表)):
                for j in range(i + 1, len(小球列表)):
                    a = 小球列表[i]
                    b = 小球列表[j]
                    # 先记住这两个方块这次碰撞前的速度。
                    # 用途：被冻住的方块被撞时，撞它的方块要"反弹但不损失速度"，
                    # 所以拿碰撞前的速度反个方向（见下面"被冻住的方块被撞"）。
                    a_vx0 = a["vx"]
                    a_vy0 = a["vy"]
                    b_vx0 = b["vx"]
                    b_vy0 = b["vy"]
                    # 这一对方块在"碰撞状态"字典里的专属编号（id 是每个方块的唯一号码）
                    pair_key = (id(a), id(b))
                    # 这一步里已经被打到 0 血（马上要被清场）的方块，不再参与后面的碰撞对：
                    # 否则它在"临死瞬间"还能按满攻击力再打人、还能施放冰冻/种火（检查报告 L25）。
                    if a["hp"] <= 0 or b["hp"] <= 0:
                        碰撞状态[pair_key] = False
                        continue
                    # colliding_now 记录"这一步两个方块是否叠着"，
                    # 一开始先假设没叠着，判定后是真的叠着就改成 True。
                    colliding_now = False
                    # 双方碰撞箱都是正方形：用"方块对方块"的精确判定。
                    # 为什么不用"当圆"的判定？
                    #   把正方形当成圆（半径 = 边长一半）时，圆比正方形"瘦"，
                    #   两个方块斜着碰的时候，判定要等方块互相插进去很深才触发，
                    #   画面里就会出现"灰色边框都叠上了才反弹"的问题。
                    #   所以正方形之间直接按正方形算：
                    #   看它们在 x、y 方向各叠进去多少，沿叠得浅的方向推开。
                    if a["hitbox_type"] == "square" and b["hitbox_type"] == "square":
                        # 先算出两个正方形的四条边（x、y 是碰撞箱左上角）
                        a_left = a["x"]
                        a_right = a["x"] + a["hitbox_width"]
                        a_top = a["y"]
                        a_bottom = a["y"] + a["hitbox_height"]
                        b_left = b["x"]
                        b_right = b["x"] + b["hitbox_width"]
                        b_top = b["y"]
                        b_bottom = b["y"] + b["hitbox_height"]
                        # x 方向叠进去多少：两个正方形的左右边靠得最近的差距
                        重叠x = min(a_right, b_right) - max(a_left, b_left)
                        # y 方向叠进去多少
                        重叠y = min(a_bottom, b_bottom) - max(a_top, b_top)
                        # 只要有一个方向没叠上，就说明两个正方形没碰到
                        if 重叠x <= 0 or 重叠y <= 0:
                            碰撞状态[pair_key] = False  # 记住这一步没叠着
                            continue
                        # 两个方向都叠上了，说明真的碰到。
                        # 哪个方向叠得浅，就沿哪个方向把两个方块各推开一半，
                        # 再按"动量守恒的完全弹性碰撞（质量逻辑）"结算该方向的速度
                        # （公式细节见下面）。
                        if 重叠x < 重叠y:
                            # x 方向叠得浅：左右弹开
                            if a_left < b_left:     # a 在 b 的左边
                                a["x"] -= 重叠x / 2 # a 往左退
                                b["x"] += 重叠x / 2 # b 往右退
                            else:                   # a 在 b 的右边
                                a["x"] += 重叠x / 2 # a 往右退
                                b["x"] -= 重叠x / 2 # b 往左退
                            # —— 动量守恒的完全弹性碰撞（质量逻辑，水平方向）——
                            # 两个方块在 x 方向的速度分量，按质量比例临时交换：
                            #   a 的新速度 = ((ma - mb) × va + 2 × mb × vb) ÷ (ma + mb)
                            #   b 的新速度 = ((mb - ma) × vb + 2 × ma × va) ÷ (ma + mb)
                            # 质量大的方块碰撞后自己速度变化小（重、难推动），
                            # 质量小的方块变化大——这就是"碰撞时临时获得/失去移速"。
                            # 注意：这个速度变化是"临时的"，碰撞结束后每个方块
                            # 的速度会快速回归自己的"巡航速度"（图鉴 speed），
                            # 见 step_physics 末尾的"速度回归"段落。
                            ma = 球质量(a)
                            mb = 球质量(b)
                            va = a["vx"]
                            vb = b["vx"]
                            a["vx"] = ((ma - mb) * va + 2 * mb * vb) / (ma + mb)
                            b["vx"] = ((mb - ma) * vb + 2 * ma * va) / (ma + mb)
                        else:
                            # y 方向叠得浅：上下弹开
                            if a_top < b_top:       # a 在 b 的上边
                                a["y"] -= 重叠y / 2 # a 往上退
                                b["y"] += 重叠y / 2 # b 往下退
                            else:                   # a 在 b 的下边
                                a["y"] += 重叠y / 2 # a 往下退
                                b["y"] -= 重叠y / 2 # b 往上退
                            # —— 动量守恒的完全弹性碰撞（质量逻辑，垂直方向）——
                            # 同上，把水平方向的"动量守恒公式"用到 y 方向：
                            ma = 球质量(a)
                            mb = 球质量(b)
                            va = a["vy"]
                            vb = b["vy"]
                            a["vy"] = ((ma - mb) * va + 2 * mb * vb) / (ma + mb)
                            b["vy"] = ((mb - ma) * vb + 2 * ma * va) / (ma + mb)
                    else:
                        # 至少有一个方块的碰撞箱是圆形：
                        # 继续沿用"把方块当圆"的判定（圆形的斜碰用圆判定不会出问题）。
                        # 圆心 = 碰撞箱外接正方形的正中央，半径 = 外接正方形边长的一半
                        ax = a["x"] + a["hitbox_width"] / 2
                        ay = a["y"] + a["hitbox_height"] / 2
                        bx = b["x"] + b["hitbox_width"] / 2
                        by = b["y"] + b["hitbox_height"] / 2
                        a_radius = a["hitbox_width"] / 2
                        b_radius = b["hitbox_width"] / 2
                        # 两个中心的距离（勾股定理）
                        dx = bx - ax
                        dy = by - ay
                        dist = (dx * dx + dy * dy) ** 0.5
                        最小距离 = a_radius + b_radius
                        if dist >= 最小距离 or dist == 0:
                            碰撞状态[pair_key] = False  # 记住这一步没叠着
                            continue    # 没碰到，或两方块位置重合无法判定，跳过
                        # 碰到了一起：先把两个方块向两边推开，让它们刚好分开，
                        # 防止两个方块黏在一起钻不出来。
                        挤开量 = 最小距离 - dist
                        方向x = dx / dist    # 从 a 的圆心指向 b 的圆心的单位方向
                        方向y = dy / dist
                        a["x"] -= 方向x * 挤开量 / 2
                        a["y"] -= 方向y * 挤开量 / 2
                        b["x"] += 方向x * 挤开量 / 2
                        b["y"] += 方向y * 挤开量 / 2
# —— 动量守恒的完全弹性碰撞（质量逻辑，斜碰）——
                        # 把每个方块的速度拆成"连线方向"（沿两中心连线）和
                        # "垂直方向"（垂直于连线）两份：
                        # "垂直方向"那份速度保持不变（擦肩而过不影响），
                        # "连线方向"那份按质量比例临时交换速度（公式见下面的注释），
                        # 质量大的方块变化小、质量小的方块被弹得更远。
                        # 这个速度变化是"临时的"：碰撞后每个方块的速度会快速
                        # 回归自己的"巡航速度"（图鉴 speed，见 step_physics 末尾）。
                        ma = 球质量(a)
                        mb = 球质量(b)
                        va_连线 = a["vx"] * 方向x + a["vy"] * 方向y
                        vb_连线 = b["vx"] * 方向x + b["vy"] * 方向y
                        va_新连线 = ((ma - mb) * va_连线 + 2 * mb * vb_连线) / (ma + mb)
                        vb_新连线 = ((mb - ma) * vb_连线 + 2 * ma * va_连线) / (ma + mb)
                        # 只在"连线方向"上改速度：把新的连线速度替换掉旧的
                        # （垂直于连线的部分保持不变，不用动）
                        a["vx"] += (va_新连线 - va_连线) * 方向x
                        a["vy"] += (va_新连线 - va_连线) * 方向y
                        b["vx"] += (vb_新连线 - vb_连线) * 方向x
                        b["vy"] += (vb_新连线 - vb_连线) * 方向y
                    # 走到这里说明这一步两个方块确实叠着（无论是哪种碰撞箱判定）
                    colliding_now = True
                    # 作战记录：只在"刚撞上"那一刻记一条碰撞（一直贴着摩擦不会反复记）
                    if not 碰撞状态.get(pair_key, False):
                        same_team_now = (a["team"] is not None
                                         and a["team"] == b["team"])
                        battle_record_event("{} 撞上 {}{}".format(
                            a["display_name"], b["display_name"],
                            "（同队：只弹开、不掉血）" if same_team_now else ""))
                    # 拥有 apply_burn 技能的方块是"火做的"，撞到别的方块时也会把自己给点着：
                    # 每次和别的方块"刚撞上"那一刻（上一步没叠着 → 这一步刚叠着），
                    # 给自己叠加烧伤等级、层数（数值写在
                    # SKILL_DEFS["apply_burn"] 的 self_burn_level / self_burn_stacks，
                    # 默认不加等级、层数 +2（也就是每次撞到别人 +2 层，累加）。
                    # 火焰方块只免烧伤的"掉血"，获得/显示/消耗烧伤等级层数照常
                    #（见烧伤约定），所以它给自己烧再多都不会掉血，只是状态栏里
                    # 自己的烧伤图标越来越亮、层数随撞击越叠越多。
                    # 包含同队伍的方块碰来也给自己烧（对自己点火，不针对对方一队）；
                    # 撞墙壁不算"和别的方块碰撞"，不触发这个自己烧。
                    if not 碰撞状态.get(pair_key, False):
                        burn_a = get_skill(a, "apply_burn")
                        if burn_a is not None and not frozen_blocks_skill(a, "apply_burn"):
                            apply_burn(a, burn_a["self_burn_level"],
                                       burn_a["self_burn_stacks"], 小球列表)
                            # 作战记录：火焰方块撞到东西时自己也会被点着（技能附带效果）
                            battle_record_event(
                                "{} 撞到东西，自己也烧起来了：烧伤 +{} 级 +{} 层".format(
                                    a["display_name"],
                                    _br_number(burn_a["self_burn_level"]),
                                    _br_number(burn_a["self_burn_stacks"])))
                        burn_b = get_skill(b, "apply_burn")
                        if burn_b is not None and not frozen_blocks_skill(b, "apply_burn"):
                            apply_burn(b, burn_b["self_burn_level"],
                                       burn_b["self_burn_stacks"], 小球列表)
                            battle_record_event(
                                "{} 撞到东西，自己也烧起来了：烧伤 +{} 级 +{} 层".format(
                                    b["display_name"],
                                    _br_number(burn_b["self_burn_level"]),
                                    _br_number(burn_b["self_burn_stacks"])))
                    # ---- 被冻住的方块被撞的特殊规则 ----
                    # 只要有一方带着"冰冻"状态（被冻住），这次碰撞就不按普通的弹性碰撞算，
                    # 改成：
                    #   1. 撞它的方块（没被冻住的那一方）会反弹（速度方向反一下），
                    #      但速度大小完全不变（不掉速度，反弹保留比例 = 1）；
                    #   2. 被冻住的方块朝"被撞的方向"被撞飞：
                    #      速度 = 对方这次碰撞时的速度 × 状态图鉴里 frozen 的
                    #      freeze_knock_ratio（默认 0.6）；
                    #      撞飞的速度会随时间衰减（每半秒减 freeze_knock_decay，
                    #      见每步的"还没解冻"分支）。
                    # 双方都冻住这种罕见情况就按普通碰撞弹开，不套这个规则。
                    if has_status(a, "frozen") and not has_status(b, "frozen"):
                        b["vx"] = -b_vx0   # 反弹：方向反一下
                        b["vy"] = -b_vy0   # 速度大小不变（不掉速度）
                        a["vx"] = b_vx0 * config.STATUS_DEFS["frozen"]["freeze_knock_ratio"]
                        a["vy"] = b_vy0 * config.STATUS_DEFS["frozen"]["freeze_knock_ratio"]
                    elif has_status(b, "frozen") and not has_status(a, "frozen"):
                        a["vx"] = -a_vx0   # 反弹：方向反一下
                        a["vy"] = -a_vy0   # 速度大小不变（不掉速度）
                        b["vx"] = a_vx0 * config.STATUS_DEFS["frozen"]["freeze_knock_ratio"]
                        b["vy"] = a_vy0 * config.STATUS_DEFS["frozen"]["freeze_knock_ratio"]
                    # 同一队伍的方块（都有队伍、且队伍相同）互相碰撞：
                    # 只发生位置和速度的变化（上面的弹性碰撞已经处理好了），
                    # 不掉血、不触发特殊技能。所以"刚撞上的那一刻"的
                    # 扣血 + 技能结算整段都要跳过。
                    same_team = (a["team"] is not None and a["team"] == b["team"])
                    # 同一个队伍的火焰方块互相撞（"刚撞上那一刻"）：双方都
                    # 不掉血、不触发普通碰撞的掉血/技能结算，但照样互相
                    # 给对方叠加烧伤等级/层数——火焰方块只免疫烧伤的"伤害"
                    # （见烧伤周期结算），"获得烧伤"照常，同队的火烧到自家
                    # 火焰方块也一样烧（同队的普通碰撞豁免不适用于这条）。
                    # 冰冻规则：这里的烧伤是"自己这条技能"打出去的，
                    # 所以只看"自己有没有被冻住"——自己冻住就不烧
                    #（传给 apply_burn 的那个方块 = 这条技能的主人）。
                    burn_a = get_skill(a, "apply_burn")
                    burn_b = get_skill(b, "apply_burn")
                    if (colliding_now and same_team
                            and not 碰撞状态.get(pair_key, False)
                            and burn_a is not None and burn_b is not None):
                        # 传给 apply_burn 的那个方块 = "被烧的对象"，另一个才是
                        # 这条技能的主人，所以冰冻判断要看技能主人那一个。
                        if not frozen_blocks_skill(a, "apply_burn"):
                            apply_burn(b, burn_a["collide_burn_level"],
                                       burn_a["collide_burn_stacks"], 小球列表)
                        if not frozen_blocks_skill(b, "apply_burn"):
                            apply_burn(a, burn_b["collide_burn_level"],
                                       burn_b["collide_burn_stacks"], 小球列表)
                        # 作战记录：同队两个火焰方块相撞，互相叠烧伤（但不掉血、不种火）
                        battle_record_event(
                            "{} 和同队的 {} 相撞：互相叠加烧伤 +{} 级 +{} 层".format(
                                a["display_name"], b["display_name"],
                                _br_number(burn_a["collide_burn_level"]),
                                _br_number(burn_a["collide_burn_stacks"])))
                    if colliding_now and not same_team and not 碰撞状态.get(pair_key, False):
                        # 双方互相扣血：各自用 collide_damage 按“数值与乘区”公式
                        # 算出"这次碰撞实际打出的伤害"（当前攻击力 → 标准/特殊乘区
                        # → 背面撞击最终乘区 → 额外伤害：冰冻加成 - 对方碰撞减免）。
                        # 注意：背面撞击按"谁在打、对方在它哪个方向"分别判断——
                        #   b 打 a 时，传入 b 的碰撞前速度 b_vx0/b_vy0 判断 b 的朝向；
                        #   a 打 b 时，传入 a 的碰撞前速度 a_vx0/a_vy0 判断 a 的朝向。
                        # 一次碰撞里可能 b 减半而 a 不减（取决于各自朝向和相对位置）。
                        a_hp_before = a["hp"]          # 作战记录要拿"变化前"的生命值对比
                        # 冰冻加成：a 被冻住时，b 这一撞的“额外伤害”增加
                        # freeze_hit_damage。这笔加成算 b 打出的伤害（类型跟着 b 的
                        # 碰撞伤害类型、来源=方块），和原本的碰撞伤害合成一次结算。
                        a_freeze_bonus = 0
                        if has_status(a, "frozen") and not has_status(b, "frozen"):
                            a_freeze_bonus = config.STATUS_DEFS["frozen"]["freeze_hit_damage"]
                        # b 打 a：若 a 在 b 的背面，b 的伤害走最终伤害乘区减半
                        a_collide_damage = collide_damage(
                            b, a, b_vx0, b_vy0, extra_damage=a_freeze_bonus)
                        # 这次碰撞里属于“额外伤害”的部分（冰冻加成 - a 的碰撞减免）：
                        # 它排在最终伤害乘区后面，所以传给 apply_damage_to_ball，
                        # 让【免疫】减伤只乘前面的“最终伤害部分”。
                        a_collide_extra = collision_extra_damage(a, a_freeze_bonus)
                        # 统一走"闪避 → 护盾 → 生命"的结算；
                        # 第二个返回值 a_dodged = 这次是不是被"充能闪避"躲掉的
                        # （后面决定"a 要不要挨 b 的碰撞技能"）
                        _, a_dodged = apply_damage_to_ball(
                            a, a_collide_damage,
                            "被{}撞中".format(b["display_name"]), 小球列表,
                            damage_type=collision_damage_type(b),
                            damage_subtype=DAMAGE_SUBTYPE_COLLISION,
                            attacker=b,
                            extra_damage=a_collide_extra)
                        b_hp_before = b["hp"]
                        # 冰冻加成：b 被冻住时，a 这一撞的“额外伤害”同样增加。
                        b_freeze_bonus = 0
                        if has_status(b, "frozen") and not has_status(a, "frozen"):
                            b_freeze_bonus = config.STATUS_DEFS["frozen"]["freeze_hit_damage"]
                        # a 打 b：若 b 在 a 的背面，a 的伤害走最终伤害乘区减半
                        b_collide_damage = collide_damage(
                            a, b, a_vx0, a_vy0, extra_damage=b_freeze_bonus)
                        b_collide_extra = collision_extra_damage(b, b_freeze_bonus)
                        _, b_dodged = apply_damage_to_ball(
                            b, b_collide_damage,
                            "被{}撞中".format(a["display_name"]), 小球列表,
                            damage_type=collision_damage_type(a),
                            damage_subtype=DAMAGE_SUBTYPE_COLLISION,
                            attacker=a,
                            extra_damage=b_collide_extra)
                        # 作战记录：碰撞伤害（写明是被谁撞的；有冰冻加成时注明，仍只记这一次）
                        battle_record_hp(a, a_hp_before, "被{}撞中（碰撞伤害{}）".format(
                            b["display_name"],
                            "，含冰冻加成 +{}".format(_br_number(a_freeze_bonus))
                            if a_freeze_bonus else ""))
                        battle_record_hp(b, b_hp_before, "被{}撞中（碰撞伤害{}）".format(
                            a["display_name"],
                            "，含冰冻加成 +{}".format(_br_number(b_freeze_bonus))
                            if b_freeze_bonus else ""))

                        # 冰块（有特殊技能的方块）撞到"已经被冻住"的方块：冻住时间延长
                        # freeze_extend 秒（config.py 里调，默认 0.5 秒），
                        # 同时把"被冻住的方块本次被冰块撞到的次数" +1
                        # （解冻时要按这个次数叠加额外损失，见解冻分支）。
                        # 注意：只有拥有 extend_freeze 技能的方块撞到被冻住的方块时，
                        # 才会延长它的冰冻时间；没有这个技能的方块只按普通碰撞处理。
                        # 另外（2026-10-18）：**被冻住的那一方闪避了这一撞 → 不延长**
                        # （用户要求"闪避不触发别人的技能"；被护盾吃掉不算闪避，照常延长）。
                        # 冰冻规则按技能逐个判断：extend_freeze 自己被冻住施展不出来时，
                        # 不会延长；同方块其它 bad 技能不受影响。
                        extend_a = get_skill(a, "extend_freeze")
                        extend_b = get_skill(b, "extend_freeze")
                        if (extend_a is not None and has_status(b, "frozen")
                                and not b_dodged
                                and not frozen_blocks_skill(a, "extend_freeze")):
                            b_frozen = get_status(b, "frozen")
                            b_frozen["time_left"] += extend_a["freeze_extend"]
                            b_frozen["params"]["freeze_hit_count"] += 1
                            # 作战记录：冰块延长冰冻（技能效果）
                            battle_record_event(
                                "{} 撞到被冻住的 {}：冰冻时间 +{} 秒（本次冻住已被撞 {} 次）".format(
                                    a["display_name"], b["display_name"],
                                    _br_number(extend_a["freeze_extend"]),
                                    b_frozen["params"]["freeze_hit_count"]))
                        elif (extend_b is not None and has_status(a, "frozen")
                              and not a_dodged
                              and not frozen_blocks_skill(b, "extend_freeze")):
                            a_frozen = get_status(a, "frozen")
                            a_frozen["time_left"] += extend_b["freeze_extend"]
                            a_frozen["params"]["freeze_hit_count"] += 1
                            battle_record_event(
                                "{} 撞到被冻住的 {}：冰冻时间 +{} 秒（本次冻住已被撞 {} 次）".format(
                                    b["display_name"], a["display_name"],
                                    _br_number(extend_b["freeze_extend"]),
                                    a_frozen["params"]["freeze_hit_count"]))
                        # 碰撞的双方里，任何一方有"撞到别人时主动施展"的技能，
                        # 就朝另一方施加这些技能；具体有哪些技能由 apply_collision_skill 判定。
                        # 用户要求（2026-10-18）：**闪避了就不触发别人的技能**——
                        #   · 躲掉火焰方块的这一撞 → 不获得这次碰撞的烧伤，也不在碰撞处种火；
                        #   · 躲掉冰冻方块的这一撞 → 不会被冰-减速/冻住（上面的"延长冰冻"也跳过了）。
                        # 注意：**被护盾吃掉伤害不算闪避**，技能照常生效；
                        # **场地效果**（比如站在已有的火焰区里被烧）和**不造成伤害的效果**
                        # 都不经过这里，闪避管不了它们（用户明确说明）。
                        if has_collision_skill(a):
                            if b_dodged:
                                battle_record_event(
                                    "{} 闪避了 {} 的碰撞技能：这次不附加任何技能效果".format(
                                        b["display_name"], a["display_name"]))
                            else:
                                apply_collision_skill(b, a)  # a 施术，对 b 生效
                        if has_collision_skill(b):
                            if a_dodged:
                                battle_record_event(
                                    "{} 闪避了 {} 的碰撞技能：这次不附加任何技能效果".format(
                                        a["display_name"], b["display_name"]))
                            else:
                                apply_collision_skill(a, b)  # b 施术，对 a 生效
                        # 通用技能引擎：内置技能走上面的专用实现，通用技能在这里按
                        # “碰撞”触发条件执行自己的效果；闪避成功的一方不挨技能。
                        if not b_dodged:
                            run_generic_trigger(a, "碰撞", b)
                        if not a_dodged:
                            run_generic_trigger(b, "碰撞", a)
                    # 记下这一步的叠着状态，供下一物理步判断用
                    碰撞状态[pair_key] = colliding_now

            # --- 速度回归：碰撞造成的"临时速度"快速恢复正常 ---
            # 碰撞刚刚按质量公式临时改变了双方速度（被撞的方块获得移速、
            # 撞人的方块失去移速）。现在让每个方块把"速度大小"渐渐拉回
            # 它自己的"巡航速度"（图鉴里的 speed，也就是开局时给它的初速度），
            # 方向不变——这样"获得/失去的移速"会在极短时间内恢复正常，
            # 方块不会越撞越快（临时提速很快被拉回），也不会慢慢停下
            #（速度永远朝自己的 speed 收敛，不为 0）。
            # 例外：带"冰-减速"/"冰冻"状态的方块速度由状态机制自己控制
            #（减速、冻住），这里跳过，不干扰状态效果。
            if 已开始:
                for 球 in 小球列表:
                    # 【冲刺速度】新分裂出来的正极方块，出生时带着一份"额外速度"
                    #（config 的 POSITIVE_CHILD_SPEED_BONUS），这份额外速度每秒减少
                    # POSITIVE_CHILD_SPEED_DECAY，减到 0 就"恢复正常速度"。
                    # 放在状态判断之前：被冻住时也照样在走表，解冻后不会还留着一大截冲刺。
                    if 球["speed_bonus_left"] > 0.0:
                        decay = get_skill_param(
                            球, "grow_positive", "child_speed_decay",
                            config.POSITIVE_CHILD_SPEED_DECAY)
                        球["speed_bonus_left"] = max(
                            0.0,
                            球["speed_bonus_left"] - decay * dt)
                    if has_status(球, "ice_slow") or has_status(球, "frozen"):
                        continue   # 状态在管速度，不回归
                    当前速度 = (球["vx"] ** 2 + 球["vy"] ** 2) ** 0.5
                    if 当前速度 <= 0.001:
                        continue    # 已经静止（比如开局前），没什么可回归的
                    巡航速度 = 球["speed"]   # 本局航行速度（开局=图鉴 speed，烈焰升级会提升它）
                    # 冲刺速度：新分裂的正极方块多出来的那一份（随时间递减到 0），
                    # 加到巡航速度上，它就真的会先快后慢、最后回到正常速度。
                    巡航速度 += 球["speed_bonus_left"]
                    # 充能加成（负极方块收到充能球后的 1.2 秒内）：巡航速度再 +10
                    # （加成数值在 config.STATUS_DEFS["charge_boost"] 里调）。
                    # 因为速度回归就是朝"巡航速度"收敛的，所以加了这 10 点之后，
                    # 方块真的会以更快的速度前进，不只是数字变大。
                    if has_status(球, "charge_boost"):
                        巡航速度 += config.STATUS_DEFS["charge_boost"]["speed_bonus"]
                    # 向巡航速度靠近：这一步调整量 = 差距 × 回归强度 × dt
                    #（回归强度在 config.py 的 SPEED_RETURN_RATE 里调）
                    调整比例 = min(1.0, config.SPEED_RETURN_RATE * dt)
                    新速度 = 当前速度 + (巡航速度 - 当前速度) * 调整比例
                    # 方向不变：vx、vy 按同一个比例缩放，使速度大小变成 新速度
                    缩放比例 = 新速度 / 当前速度
                    球["vx"] *= 缩放比例
                    球["vy"] *= 缩放比例

            # --- 绳子：更新长度，并施加拉力 / 最大长度限制 / 断裂判定 ---
            apply_rope_physics(dt)

            # --- 电极方块自动接线：同阵营的电极方块靠近到一定距离就自动连导线 ---
            # 放在充能机制之前：这一小步刚连上的导线，同一步里就能被充能机制用上。
            auto_connect_electrode_wires()

            # --- 充能机制：正极方块定期生成充能球，球沿导线飞向负极方块并充能 ---
            # 放在绳子物理之后：绳子刚刚更新完，球用的是这一小步最新的导线（实际是
            # 两端方块中心连线，和画导线用的是同一套坐标）。
            update_charge_system(dt)

            # --- 电球：负极方块发射的电球前进 + 追踪目标 + 碰墙/命中判定 ---
            # 放在充能机制之后：这一小步刚发射出来的电球也会立刻开始飞
            #（发射点在负极方块正中心，先飞 1.7 像素，看不出来差别）。
            update_electric_balls(dt)

            # --- 地面火焰区：倒计时熄灭 + 方块每次"走进火焰范围"就获得烧伤 ---
            # 火焰区是火焰方块（block_fire）撞到别人/墙壁时种下来的一团地面火焰
            #（id = "fire_zone"，有圆心坐标、触发半径、所属队伍、剩余时间）。
            # 1. 每物理步减去火焰区的剩余时间，减到 0 就熄灭（从场上消失）。
            surviving_zones = []
            for zone in fire_zone_list:
                zone["time_left"] -= dt
                if zone["time_left"] > 0:
                    surviving_zones.append(zone)
                else:
                    # 作战记录：火焰区到时间熄灭（其他物品的"消失"）
                    battle_record_event("{} 之前留下的火焰熄灭了".format(
                        zone.get("creator_name", "火焰方块")))
            fire_zone_list[:] = surviving_zones
            # 2. 判断"每次进入"的方法：每个火焰区记住"哪些方块当前正在范围内"
            #（存在 inside_ids 里），只有"上一步不在 → 这一步进去了"
            # 才算一次进入，才触发叠加烧伤；一直在里面待着不重复触发，
            # 走出范围再走回来会再次触发。
            # 队友（火焰区记录着种它的火方块的队伍）不触发——只有火焰方块
            # 例外：任何队伍的火焰区都会给它叠加烧伤（见下面的判断）。
            for zone in fire_zone_list:
                current_inside = []      # 这一步正在范围内的方块
                for ball in 小球列表:
                    # 中心与火焰圆心之间的距离
                    ball_cx = ball["x"] + ball["hitbox_width"] / 2.0
                    ball_cy = ball["y"] + ball["hitbox_height"] / 2.0
                    dist_x = ball_cx - zone["x"]
                    dist_y = ball_cy - zone["y"]
                    # "方块碰到火焰"判定：中心到火焰圆心的距离
                    # ≤ 火焰半径 + 方块的半径（等于方块的外围撞上火焰边缘）
                    ball_radius = ball["hitbox_width"] / 2.0
                    if (dist_x * dist_x + dist_y * dist_y
                            <= (zone["radius"] + ball_radius) ** 2):
                        current_inside.append(ball)
                for ball in current_inside:
                    # 队友（同队伍）不触发火焰效果——但拥有特殊效果 immune_burn 的方块除外：
                    # 它只免疫烧伤的"伤害"，获得烧伤等级/层数照常，所以任何队伍留下的
                    # 火焰（哪怕自己队伍的火焰区）烧到它都会叠加烧伤。
                    if (not has_effect(ball, "immune_burn")
                            and zone["team"] is not None and zone["team"] == ball["team"]):
                        continue
                    if id(ball) not in zone["inside_ids"]:
                        # 刚走进来这一刻：叠加一次"走进火焰"的烧伤
                        apply_burn(ball, zone["enter_burn_level"],
                                   zone["enter_burn_stacks"], 小球列表)
                        # 作战记录：走进火焰区被烧
                        battle_record_event(
                            "{} 走进 {} 留下的火焰：烧伤 +{} 级 +{} 层".format(
                                ball["display_name"],
                                zone.get("creator_name", "火焰方块"),
                                _br_number(zone["enter_burn_level"]),
                                _br_number(zone["enter_burn_stacks"])))
                # 记下"现在在范围内的方块"，供下一物理步判断"有没有刚进来"
                zone["inside_ids"] = {id(ball) for ball in current_inside}

            # --- 自动检测伤害 / 回血：给掉血、回血的方块显示数字 ---
            # 拿"这一步开始前"的生命值和"现在"的生命值对比：
            # 谁变少了，就在谁附近显示一个"-伤害值"的红色数字（原规则）；
            # 谁变多了，就在谁附近显示一个"+回血值"的绿色数字（新增）。
            # 这样不管伤害/回血来自碰撞、冰冻、烈焰升级还是以后新增的
            # 任何效果，只要生命值变化，数字就会自动出现，
            # 不需要逐处修改代码。
            # 注意：必须放在"删除没命方块"之前做，否则刚被打死的方块
            # 已经从列表里删掉，最后的伤害数字就漏显示了。
            for 球 in 小球列表:
                原有生命 = 步前生命.get(id(球))
                if 原有生命 is not None and 球["hp"] < 原有生命:
                    生成伤害数字(球, 原有生命 - 球["hp"])
                elif 原有生命 is not None and 球["hp"] > 原有生命:
                    生成回血数字(球, 球["hp"] - 原有生命)

            # --- 处理被消灭的方块：生命值低于 0 的方块直接消失 ---
            # 用"原地覆盖"的方式去掉所有 hp ≤ 0 的方块，
            # 这样函数结束后，外面的 小球列表 也自动变成新名单。
            # 作战记录：先记下谁死了（"被消灭"是方块的"消失"，要写在名单改动之前）
            someone_died = False
            for 球 in 小球列表:
                if 球["hp"] <= 0:
                    someone_died = True
                    battle_record_event(
                        "**{} 被消灭**（生命 {}/{}，从场上消失）".format(
                            球["display_name"], _br_number(球["hp"]),
                            _br_number(球["max_hp"])))
            小球列表[:] = [球 for 球 in 小球列表 if 球["hp"] > 0]
            # 方块死后，连着它的绳子也要一并消失，并清除另一端的连接状态。
            for rope in list(rope_list):
                if rope["ball_a"] not in 小球列表 or rope["ball_b"] not in 小球列表:
                    remove_rope(rope)
            # 这一步确实有方块死掉 → 才重新查一次"阵营增幅"有没有新触发。
            # 用户要求的判定时机是"生成、死亡、开战"，不是每个物理步都算；
            # 以前这里无条件调用，等于每秒白扫 60 次全表（检查报告 M6）。
            if someone_died:
                update_pole_milestones()
            # 顺手清理 碰撞状态 里跟已消失方块有关的记录，
            # 防止记录越攒越多占内存（键里存的是方块对象的编号）。
            live_ids = {id(球) for 球 in 小球列表}
            for key in list(碰撞状态):
                if key[0] not in live_ids or key[1] not in live_ids:
                    del 碰撞状态[key]
            # 顺手清理"贴墙状态"里已消失方块的记录（同上，防止越攒越多）
            for key in list(wall_touch_state):
                if key not in live_ids:
                    del wall_touch_state[key]

        # ---------- 第八点五五步：准备"地面火焰区" ----------
        # 火焰方块（block_fire）撞到别的方块时，会在"碰撞中心"留下一团
        # 贴在地上的火焰（火焰区）。火焰区是一个独立对象（id = "fire_zone"）：
        #   1. 有圆心坐标、触发半径、所属队伍（继承种下它的火方块的队伍）；
        #   2. 用"调用贴图"的方式画出来（画画面的阶段直接贴图），
        #      不是"等别的方块到达某个坐标才触发"；
        #   3. 每个物理步（见 step_physics 里的判定）检查哪个方块走进了范围，
        #      非队友的方块每次走进来 → 获得"走进火焰"的烧伤（等级、层数
        #      累加，数值在 SKILL_DEFS["plant_fire"] 里）。
        # 火焰区不留存到对局结束，中途不清除，也不需要额外动画。
        fire_zone_list = []          # 当前场上所有的火焰区
        # 火焰区贴图：只加载一次原始贴图，按"要缩放成多大的直径"缓存，
        # 相同大小的火焰区不会重复加载图片。
        fire_zone_texture_raw = None
        fire_zone_texture_cache = {}
        # 每个方块"上一物理步有没有贴着墙"：用来判断火焰方块是不是"刚撞上墙"
        #（只有刚撞上的那一刻种火，一直顺着墙滑动不反复种火）
        wall_touch_state = {}

        # ---------- 第八点五六步：准备"绳子" ----------
        # 绳子 = 连接两个方块的联系，只影响这两个方块的位移。
        rope_list = []           # 当前场上所有的绳子
        rope_texture_cache = {}  # 绳子贴图缓存：键 = 配置里的 texture 路径，值 = 原始贴图

        # ---------- 第八点五七步：准备"充能"（拥有 charge_positive / charge_negative 技能时使用） ----------
        # 充能机制的数据分两部分：
        #   1. 每个方块自己的字段 charge_count（当前次数）、charge_max（次数上限）、
        #      charge_timer（正极方块生成充能球的倒计时），创建方块时就写好（见 创建球）；
        #   2. 下面这个 charge_ball_list = 当前场上正在飞的“充能球”列表：
        #      每颗球记录它沿着哪条导线飞、从哪个正极方块飞向哪个负极方块、飞到哪了。
        # 技能参数（间隔、次数上限、充满回血等）在 config.SKILL_DEFS 的对应技能里调。
        charge_ball_list = []

        # 这一步"定时产出过充能球"的正极方块名单（等这一步走完统一掷"长大分裂"判定）。
        # 用 main() 级别的列表而不是 update_charge_system 的局部变量，是因为
        # 判定统一写在 update_charge_system 的最后一段，而"产出"分散在好几处。
        # 注意：只有"定时产出"（每 CHARGE_BALL_INTERVAL 秒）会记进来；
        # "收到球触发的产出"不记（否则连锁触发会让正极疯狂长大分裂）。
        pending_growth_checks = []

        # 已经"安排出去、但还没出发"的黄色充能球：
        # 蓝球和黄球的第一步走的是同一根导线，同时发出去会在画面上叠成一颗
        #（用户反馈"只能看见一个球"），所以黄球晚 config.CHARGE_BALL_YELLOW_DELAY 秒出发。
        # 每项：{"from_ball": 谁发的, "path": 已经定好的路径, "delay": 还剩几秒出发}
        pending_yellow_balls = []

        # ---------- 第八点五八步：准备"电球"（电极负极方块专属机制） ----------
        # 电球 = 负极方块在"1.2 秒内第二次收到充能球"时，朝最近的敌方方块发射的
        # 一颗蓝色小球（负极方块唯一的攻击手段）。数值（速度 150、伤害 20、
        # 锁定追踪 3 秒、碰到墙壁消失等）全在 config.py 的"电球（电极负极方块
        # 专属机制）设置"一节里调，主程序不用改。
        # 每颗电球记录：发射者的阵营（判断谁是敌人）、当前位置和方向、
        # 锁定的目标方块、还剩多少秒"锁定追踪"。
        # 负极方块自己身上还有一个 球["electric_heat"] 列表 = "连发惩罚"：
        # 每成功发射一颗电球就往里加一条（config.ELECTRIC_BALL_HEAT_SECONDS 秒），
        # 每条各减各的秒数、到 0 就消失（= 各自恢复），条数越多再发越容易失败
        #（见 fire_electric_ball / electric_ball_fail_chance）。
        electric_ball_list = []

        # ---------- 第八点五九步：准备"正极方块长大分裂"机制 ----------
        # 正极方块每产出一颗充能球后有概率长大（数值见 config 的"正极方块长大分裂设置"），
        # 长满若干次就"体型复原 + 生成一个新正极方块"。这里只准备一个"新方块编号"：
        # 每次分裂出来的新正极方块都按这个编号起名（"电极A正极2"、"电极A正极3"……），
        # 编号全游戏递增，保证不会和别的方块重名——绳子的"连接状态"是按
        # 显示名字记的，一旦重名，连接/间接连接的判断就会出错。
        clone_index = 0

        # "阵营增幅（生命上限增加）"已经触发过的记录（见 update_pole_milestones）：
        # 键 = (哪种极方块, 阵营键)，值 = 加了多少生命上限。
        # **每个阵营的正极、负极各自只能触发一次**；触发之后这份增幅永久生效——
        # 这个阵营以后新生成的正极 / 负极方块，由 spawn_pole_clone 查这张表、
        # 把增幅交给 创建球 在出生时直接加上，但不会再触发第二次。
        # 阵营键用 球["team"]，没阵营的用字符串 "无阵营" 代替（字典键要能哈希）。
        milestone_bonus = {}

        def spawn_fire_zone(creator, center_x, center_y, from_wall,
                           skill_id="plant_fire"):
            """
            在指定位置种下一团地面火焰（火焰区），并给它倒计时（到时间就熄灭）。

            参数：
                creator   —— 火焰方块（种火的人，它的队伍会被火焰区记住，
                             同队伍的方块不会触发火焰效果）
                center_x  —— 火焰区圆心的显示坐标 x（窗口坐标系）
                center_y  —— 火焰区圆心的显示坐标 y
                skill_id  —— 用哪个技能的效果参数（默认内置 plant_fire；
                             通用技能的“种火”效果会传自己的技能名）
                from_wall —— True = 这是火焰方块"撞到墙壁"时留下的火焰区：
                             半径 × fire_zone_wall_radius_multiplier（默认 2.5），
                             持续时间 × fire_zone_wall_duration_multiplier（默认 1.5）；
                             False = 撞到方块时留下的普通火焰区：
                             正常半径，持续 fire_zone_duration 秒（默认时间）

            火焰区的大小来自 creator 的 plant_fire 技能配置：
                fire_zone_size_ratio = 火焰直径 ÷ 种火方块宽度（默认 0.8，
                直径比火方块小，所以是一团"较小的"圆形火）
            """
            nonlocal fire_zone_texture_raw   # 允许修改 main() 里的原始贴图变量
            skill = get_skill(creator, skill_id)
            if skill is None:
                return
            # 第一团火需要时再加载原始贴图（懒加载），以后直接用缓存的
            if fire_zone_texture_raw is None:
                fire_zone_texture_raw = pygame.image.load(
                    os.path.join(贴图文件夹, skill["fire_zone_texture"]))
            # 直径 = 火焰方块宽度 × 比例（默认 0.8）；
            # 撞墙留下的火：直径再 × 墙壁半径倍数（默认 2.5，火更大）；
            # 半径用来做"走进范围"的触发判定（中心距离 ≤ 半径 + 方块的半径）
            diameter = creator["hitbox_width"] * skill["fire_zone_size_ratio"]
            if from_wall:
                diameter *= skill["fire_zone_wall_radius_multiplier"]
            radius = diameter / 2.0
            # 持续时间：普通火焰 = fire_zone_duration（默认时间）；
            # 撞墙火焰 = 默认时间 × 墙壁持续时间倍数（默认 1.5，烧得更久）
            duration = skill["fire_zone_duration"]
            if from_wall:
                duration *= skill["fire_zone_wall_duration_multiplier"]
            # 火焰贴图：按"直径 × 超采样倍数"缩放好后存进缓存，
            # 相同大小的火焰区直接复用，不用重复缩放
            if diameter not in fire_zone_texture_cache:
                px = max(4, int(round(diameter * superscale)))
                zone_texture = pygame.transform.scale(fire_zone_texture_raw, (px, px))
                fire_zone_texture_cache[diameter] = zone_texture
            # 把新火焰区装进列表，画画面、判进入都在这里统一处理
            #（id 固定写 "fire_zone" = 这一类地面火焰对象的身份标识）。
            # 先看"同一地点、同一队伍"是不是已经有一团火了：两个不同阵营的火焰方块
            # 相撞时，双方会各放一团、圆心几乎重合；不合并的话同一块地方会有两团火，
            # "走进火焰"判定做两遍、效果和熄灭记录都翻倍（检查报告 L24）。
            # 合并规则：只把原来那团的剩余时间刷成"两者中更久的那个"，不再新增一团。
            for existing in fire_zone_list:
                if (existing["team"] == creator["team"]
                        and math.hypot(existing["x"] - center_x,
                                       existing["y"] - center_y) <= 2.0):
                    existing["time_left"] = max(existing["time_left"], duration)
                    return
            fire_zone_list.append({
                "id": "fire_zone",          # 地面对象的身份 id（所有火焰区共用这个类型名）
                "x": center_x,              # 圆心的显示坐标 x（窗口坐标系）
                "y": center_y,              # 圆心的显示坐标 y
                "radius": radius,           # 触发半径（像素）：走进这个范围会中招
                "team": creator["team"],    # 队伍（继承火焰方块；队友免伤）
                "texture": fire_zone_texture_cache[diameter],  # 已缩放好的贴图
                "time_left": duration,      # 剩余持续时间（秒）：每物理步 -dt，减到 0 熄灭
                "inside_ids": set(),        # 当前在范围内的方块编号集合（判断"每次进入"）
                # 走进火焰时施加的烧伤：种火那一刻从 plant_fire 技能里抄一份，
                # 这样不同方块种的火焰可以有不同的强度
                "enter_burn_level": skill["enter_burn_level"],
                "enter_burn_stacks": skill["enter_burn_stacks"],
                # 作战记录用：种下它的火焰方块名字（熄灭时要写"谁的火焰灭了"）
                "creator_name": creator["display_name"],
            })
            # 作战记录：火焰区生成
            battle_record_event(
                "{} {}在 ({}, {}) 留下一团火焰：半径 {}，会持续 {} 秒".format(
                    creator["display_name"],
                    "撞墙时" if from_wall else "撞到方块时",
                    _br_number(center_x), _br_number(center_y),
                    _br_number(radius), _br_number(duration)))

        def apply_single_collision_skill(skill_id, target, caster):
            """
            执行**一个**碰撞技能。调用方负责判断这个技能是否存在、是否被冻住；
            这个函数只做“技能本身的效果”，不再看方块 id。
            """
            if skill_id == "apply_freeze":
                # 冰冻技能：施加冰-减速 / 冰冻
                apply_ice_status(target, caster)
            elif skill_id == "apply_burn":
                # 烧伤技能：给目标累加烧伤
                burn_skill = get_skill(caster, "apply_burn")
                if burn_skill is None:
                    return
                apply_burn(target, burn_skill["collide_burn_level"],
                           burn_skill["collide_burn_stacks"], 小球列表)
                # 作战记录：烧伤技能生效
                battle_record_event(
                    "{} 用烧伤技能撞中 {}：{} 烧伤 +{} 级 +{} 层".format(
                        caster["display_name"], target["display_name"],
                        target["display_name"],
                        _br_number(burn_skill["collide_burn_level"]),
                        _br_number(burn_skill["collide_burn_stacks"])))
            elif skill_id == "plant_fire":
                # 种火技能：在碰撞中心种下火焰区
                caster_cx = caster["x"] + caster["hitbox_width"] / 2.0
                caster_cy = caster["y"] + caster["hitbox_height"] / 2.0
                target_cx = target["x"] + target["hitbox_width"] / 2.0
                target_cy = target["y"] + target["hitbox_height"] / 2.0
                spawn_fire_zone(caster,
                                (caster_cx + target_cx) / 2.0,
                                (caster_cy + target_cy) / 2.0,
                                False)

        def apply_collision_skill(target, caster):
            """
            有主动技能的方块撞到对方那一刻，按**施术者拥有的技能 id** 执行技能
            （apply_freeze / apply_burn / plant_fire 等），不再看方块 id。

            （旧版按 block_ice / block_fire 分工的说明已作废：实际按技能 id 判定，
            一个方块可以同时拥有多个技能，也可以一个都没有。）
              apply_freeze → 见 apply_ice_status（冰-减速 / 冰冻）。
                           拥有特殊效果 immune_freeze 的方块互相免疫冰-减速/冰冻。
              apply_burn → 让"被撞方"烧伤等级、层数
                          按 SKILL_DEFS["apply_burn"] 里
                          collide_burn_level / collide_burn_stacks 的值累加，
                          并在碰撞中心种下一团火焰（普通火焰区，
                          持续 fire_zone_duration 秒）。
                          同时火焰方块自己也叠一层烧伤（"自己烧自己"）：
                          self_burn_level / self_burn_stacks（默认等级 0、层数 2，
                          在"刚撞上"那一刻触发，见主碰撞段的对应代码）。
                          烧伤对任何非队友方块都生效（冰块、其他火焰方块
                          也会获得烧伤等级/层数），只有"伤害"被火焰方块
                          免疫（见烧伤周期结算）。
            同一个队伍的火焰方块互相撞时，不走这里（apply_collision_skill）：
            主碰撞代码会直接给双方互相 apply_burn 叠加烧伤等级/层数，
            但不掉血、也不种火（见主碰撞段"same_team"的火焰方块分支）。
            以后想加新的碰撞技能：在 apply_single_collision_skill 里加一个分支，
            再把技能 id 加进这里的循环和 has_collision_skill。

            冰冻规则（"冰冻时暂停"，见 config.py 的同名说明）：
            施术者（caster）被冻住时，**按每个技能自己的 polarity 逐个判断**：
            polarity = "good"/"delay" 的技能跳过，polarity = "bad" 的技能照常施展。
            同一个方块上的 bad 技能不会因为另一个 good/delay 技能被一起冻住。
            "delay" 的技能会把（技能 id, 目标）记进 pending_skills，解冻时只补做
            这一个技能。注意：被冻住的那一方只是"挨打的对象"，不影响对方施展技能
            （比如拥有 extend_freeze 的方块照样能延长它的冻住时间）。
            """
            for skill_id in ("apply_freeze", "apply_burn", "plant_fire"):
                if get_skill(caster, skill_id) is None:
                    continue
                if frozen_blocks_skill(caster, skill_id):
                    # polarity = "delay" 的记一笔；同技能+同目标只记一次
                    if skill_polarity(skill_id) == "delay" and target is not caster:
                        entry = (skill_id, target)
                        if not any(item[0] == skill_id and item[1] is target
                                   for item in caster["pending_skills"]):
                            caster["pending_skills"].append(entry)
                    continue
                apply_single_collision_skill(skill_id, target, caster)

        # ---------- 第八点五七步：准备"绳子"用的辅助函数 ----------
        def find_ball_by_display_name(display_name):
            """
            按显示名字在 小球列表 里找一个方块；找不到返回 None。
            用于按参战名单/rope_setup 里的名字把绳子和方块连起来。
            """
            for ball in 小球列表:
                if ball["display_name"] == display_name:
                    return ball
            return None

        def update_connection_distances():
            """
            根据当前 rope_list 重新计算所有方块的"连接距离"（见 config 的
            "电荷 / 连接距离 / 电集团"一节）。每个方块身上记两份：

                · 球["connection_distances"] —— 沿**所有绳子**算的连接距离；
                  这就是"连接距离"的本体（原来的"直接连接" = 距离 1、
                  "间接连接" = 距离 > 1），也是 effective_mass 等地方用的那份；
                · 球["wire_distances"] —— **只沿导线**算的连接距离，
                  电集团内部判断（黄球能飞多远、负极能不能连负极等）用这份。

            两份都用广度优先搜索：从每个方块出发一层层往外走，
            第一次走到某个方块时经过的绳子根数就是最短连接距离（多条路径取最小）。
            方块是字典不能当集合元素，所以统一用 id(球) 当节点编号。
            """
            ball_by_id = {id(ball): ball for ball in 小球列表}
            # 建两份邻接表：一份记所有绳子，一份只记导线（id == "wire"）
            adjacency_all = {ball_id: [] for ball_id in ball_by_id}
            adjacency_wire = {ball_id: [] for ball_id in ball_by_id}
            for rope in rope_list:
                a_id = id(rope["ball_a"])
                b_id = id(rope["ball_b"])
                if a_id not in adjacency_all or b_id not in adjacency_all:
                    continue        # 某一端已经不在场上了，这条绳子作废
                adjacency_all[a_id].append(b_id)
                adjacency_all[b_id].append(a_id)
                if rope["id"] == "wire":
                    adjacency_wire[a_id].append(b_id)
                    adjacency_wire[b_id].append(a_id)
            # 对每个方块各做一遍 BFS，把"到每个可达方块的最短连接距离"记下来
            for start in 小球列表:
                start_id = id(start)
                start["connection_distances"] = _bfs_distances(
                    start_id, adjacency_all)
                start["wire_distances"] = _bfs_distances(
                    start_id, adjacency_wire)

        def _bfs_distances(start_id, adjacency):
            """
            update_connection_distances 用的小工具：
            从 start_id 出发做广度优先搜索，返回 {对方 id: 最短连接距离}。
            距离 = 经过的绳子根数（起点自己不算在里面，所以最小是 1）。
            """
            distances = {}
            visited = {start_id}
            queue = [(start_id, 0)]
            while queue:
                current_id, dist = queue.pop(0)
                if dist > 0:
                    distances[current_id] = dist
                for neighbor_id in adjacency.get(current_id, []):
                    if neighbor_id not in visited:
                        visited.add(neighbor_id)
                        queue.append((neighbor_id, dist + 1))
            return distances

        def connection_distance(ball, other, only_wire=False):
            """
            查两个方块之间的"连接距离"：中间至少要经过几根绳子。
            返回整数（1 = 直接连接）；两者之间没有路径（= 没连接）时返回 None。

            参数：ball / other —— 要查的两个方块
                  only_wire  —— True = 只沿导线算（电集团内部用，见上面的说明）；
                                False = 沿所有绳子算（"连接距离"本体）
            """
            table = ball["wire_distances"] if only_wire else ball["connection_distances"]
            return table.get(id(other))

        def effective_mass(ball, other_ball):
            """
            计算某个方块在“和 other_ball 之间的绳子”中使用的有效质量。

            为了让 A 的质量通过中间方块 B 影响到 C：
            取 B 自己和 B 的其它**直接连接**（连接距离 1）方块（不包括当前绳子的另一端 C）
            的质量平均值。
            这样在 B-C 绳子中，B 的有效质量 = (B + A) / 2，A 的质量就会间接影响 C。
            """
            masses = [球质量(ball)]
            # 直接相连的邻居 = 连接距离正好是 1 的那些方块（见 update_connection_distances）
            for neighbor_id, dist in ball["connection_distances"].items():
                if dist != 1:
                    continue        # 距离 > 1 的是间接连接，不参与"直接连接"的质量平均
                neighbor = ball_by_id_lookup(neighbor_id)
                if neighbor is not None and neighbor is not other_ball:
                    masses.append(球质量(neighbor))
            return sum(masses) / len(masses)

        def ball_by_id_lookup(ball_id):
            """
            按 id(球) 找回场上的方块（连接距离地图是用 id 当键存的）。
            找不到（那个方块已经不在场上了）就返回 None。
            """
            for ball in 小球列表:
                if id(ball) == ball_id:
                    return ball
            return None

        def remove_rope(rope):
            """
            把一条绳子从场上移除。
            连接关系变了，所有方块的"连接距离"会整体重算一遍
            （距离地图是整体重算的，所以这里不用手动去删某一条记录）。
            """
            if rope in rope_list:
                rope_list.remove(rope)
                # 作战记录：绳子断开（断开的原因一般是其中一端死了/被回收，那两行会先记下来）
                battle_record_event("绳子「{}」断开了（{} 和 {} 之间）".format(
                    rope.get("display_name", rope.get("id", "绳子")),
                    rope["ball_a"]["display_name"],
                    rope["ball_b"]["display_name"]))
            update_connection_distances()

        def remove_ropes_with_ball(ball):
            """
            移除所有连接到某个方块的绳子（方块被回收/死亡时调用）。
            """
            for rope in list(rope_list):
                if rope["ball_a"] is ball or rope["ball_b"] is ball:
                    remove_rope(rope)

        def create_rope(rope_id, ball_a, ball_b):
            """
            按 config.ROPE_DEFS 里登记的一种绳子类型，在指定的两个方块之间创建一条绳子。
            创建时自动加载 textures/ropes/ 下与 rope_id 同名的贴图文件。
            同时给两个方块补上"连接状态"（和它相连的方块显示名字）。
            """
            rope_def = config.ROPE_DEFS[rope_id]
            # 懒加载绳子贴图：同一种绳子只加载一次，之后直接用缓存。
            if rope_def["texture"] not in rope_texture_cache:
                rope_texture_cache[rope_def["texture"]] = pygame.image.load(
                    os.path.join(贴图文件夹, rope_def["texture"])).convert_alpha()
            # 初始长度 = 两个方块当前的中心距离。
            a_cx = ball_a["x"] + ball_a["hitbox_width"] / 2.0
            a_cy = ball_a["y"] + ball_a["hitbox_height"] / 2.0
            b_cx = ball_b["x"] + ball_b["hitbox_width"] / 2.0
            b_cy = ball_b["y"] + ball_b["hitbox_height"] / 2.0
            current_length = math.hypot(b_cx - a_cx, b_cy - a_cy)
            # 创建那一刻两个方块离得比"最大长度"还远（玩家在两个相距很远的
            # 方块之间连绳，很常见）：直接按当前距离把这条绳子的基础长度放大，
            # 让它一出生就是"刚好拉直、不施加拉力"的状态。
            # 否则下一个物理步会把它俩硬拽一大段（可能一下甩进墙里），
            # will_break=1 的绳子还会"刚连上就断"（检查报告 M13）。
            default_length = rope_def["default_length"]
            max_length = default_length * (1.0 + rope_def["toughness"])
            if current_length > max_length:
                if rope_def["toughness"] > 0:
                    default_length = current_length / (1.0 + rope_def["toughness"])
                else:
                    default_length = current_length
                max_length = current_length
            rope = {
                "id": rope_id,                       # 绳子类型 id（英文）
                "display_name": rope_def["display_name"],  # 绳子显示名
                "ball_a": ball_a,                    # 连接的第一个方块
                "ball_b": ball_b,                    # 连接的第二个方块
                "length": current_length,            # 长度：当前两方块中心距离
                "default_length": default_length,    # (默认)长度：标准长度（离得太远创建时会放大，见上）
                "toughness": rope_def["toughness"],  # 韧性（小数）
                "pull_exponent": rope_def["pull_exponent"],  # 拉力指数 x（当前长度-默认长度）的次方
                "max_length": max_length,            # 最大可拉长长度
                "will_break": rope_def["will_break"],  # 是否会断：0/1
                # 价格：赌斗场按价格生成阵容时，这条绳子算多少钱。
                # arena_price = 算上"正负极连接"等规则后的实际价格（不在赌斗场里就是 None）。
                "price": float(rope_def.get("price", 0)),
                "arena_price": None,
                "texture_key": rope_def["texture"],  # 贴图路径（绘制时从缓存取）
                "stuck_time": 0.0,   # 已经僵持/转圈多少秒（用于偶尔随机换方向）
            }
            rope_list.append(rope)
            # AI 日志：E 行 ROPE = 绳子连接成功（哪两个方块、哪种绳子）
            ai_log("E", "ROPE", ball_a.get("log_id", 0), ball_b.get("log_id", 0), rope_id)
            # 作战记录：绳子连接
            battle_record_event("绳子「{}」连接了 {} 和 {}".format(
                rope_def["display_name"], ball_a["display_name"], ball_b["display_name"]))
            # 绳子关系变了：所有方块的"连接距离"整体重算一遍
            #（距离地图统一在 update_connection_distances 里维护，
            #  这里不用手动去补某一条记录）。
            update_connection_distances()
            # ---- 导线新特性①：连上以后，没阵营的一方跟着"有阵营的一方"走 ----
            # 规则（方向是写死的）：
            #   · 新建的是"导线"，而且**先点的那个方块有阵营、后点的那个方块没阵营**
            #     → 后点的方块加入先点方块的阵营；
            #   · 反过来（先点的没阵营、后点的有阵营）不做任何事；
            #   · 两边都有阵营（能连上就说明阵营相同）或都没阵营 → 没什么可改的。
            # 阵营一变，整条导线链（直接 + 间接）会一起同步成"先点方块的阵营"，
            # 所以这里调一次 sync 就够了（新导线已经加进 rope_list，
            # 所以"后点的方块"和它后面挂着的方块都在同一条链上）。
            # 普通绳子（默认绳子0/1）没有这个特性，只管拉拽位移。
            if rope_id == "wire":
                if ball_a["team"] is not None and ball_b["team"] is None:
                    sync_team_along_wires(ball_a)

        def apply_rope_physics(dt):
            """
            每物理步更新所有绳子的长度，并执行绳子对两个方块位移的影响。
            - 绳子变短/变长：直接由两个方块的中心距离决定，只更新 rope["length"]。
            - 当前长度 > 默认长度：按双方质量加权拉向对方（拉力随拉长量增大，
              轻的方块位移多、重的方块位移少，规则参考方块碰撞时的质量关系）。
              绳子拉紧时只消掉"向外拉长"的速度；如果两个方块僵持/转圈超过
              config.ROPE_DIRECTION_CHANGE_INTERVAL 秒，就各自随机换方向打破僵局，
              不强制同方向（见 config.ROPE_DIRECTION_CHANGE_RATIO）。
            - 当前长度 > 最大长度：
                will_break=1 → 删除绳子并清除连接状态；
                will_break=0 → 硬性限制，也按质量加权把两个方块拉回最大长度。
            """
            for rope in list(rope_list):
                a = rope["ball_a"]
                b = rope["ball_b"]
                # 如果某个方块已经不在场上（死亡/被回收），这条绳子也随之消失。
                if a not in 小球列表 or b not in 小球列表:
                    remove_rope(rope)
                    continue
                a_frozen = has_status(a, "frozen")
                b_frozen = has_status(b, "frozen")
                a_cx = a["x"] + a["hitbox_width"] / 2.0
                a_cy = a["y"] + a["hitbox_height"] / 2.0
                b_cx = b["x"] + b["hitbox_width"] / 2.0
                b_cy = b["y"] + b["hitbox_height"] / 2.0
                dx = b_cx - a_cx
                dy = b_cy - a_cy
                dist = math.hypot(dx, dy)
                rope["length"] = dist
                if dist < 0.001:
                    continue
                # 两边都被冻住了：绳子这一步什么都不做（长度照样更新）。
                # 冰冻 = "完全不能动"，绳子不能拉它、也不能给它速度（检查报告 M5）。
                if a_frozen and b_frozen:
                    rope["stuck_time"] = 0.0
                    continue
                ux = dx / dist  # 从 a 指向 b 的单位方向
                uy = dy / dist
                # 质量加权：质量大的方块被绳子拉动时位移小，质量小的位移大。
                # 具体比例和方块碰撞时的质量关系一致；为了让间接连接中的
                # 重方块影响更远端的方块，这里使用“自己和其它直接连接方块
                # 质量的平均值”作为有效质量（例如 B-C 绳子中 B 会带上 A 的质量）。
                ma = effective_mass(a, b)
                mb = effective_mass(b, a)
                total_mass = ma + mb
                if total_mass <= 0:
                    total_mass = 1.0
                a_weight = mb / total_mass
                b_weight = ma / total_mass
                # 被冻住的一方"完全不能动"：把它的位移权重清零、全部分给另一边，
                # 免得绳子把它拖走（检查报告 M5）。
                if a_frozen:
                    a_weight = 0.0
                    b_weight = 1.0
                if b_frozen:
                    b_weight = 0.0
                    a_weight = 1.0
                max_length = rope["max_length"]

                if dist > max_length:
                    if rope["will_break"] == 1:
                        # 会断：删除绳子，并清除两个方块的连接状态。
                        remove_rope(rope)
                        continue
                    # 不会断：强行把两个方块拉回最大长度，保证中心距离不超过上限。
                    # 按质量加权分配：轻的方块多动，重的方块少动。
                    over = dist - max_length
                    a["x"] += ux * over * a_weight
                    a["y"] += uy * over * a_weight
                    b["x"] -= ux * over * b_weight
                    b["y"] -= uy * over * b_weight
                elif dist > rope["default_length"]:
                    # 默认长度和最大长度之间：受"拉向绳子中心"的力。
                    # 位移修正量 = 韧性 × (超出默认长度)^pull_exponent × 系数 × dt（乘算）。
                    # pull_exponent 是每种绳子自己的属性。
                    stretch = dist - rope["default_length"]
                    stretch_power = stretch ** rope["pull_exponent"]
                    pull = (stretch_power * rope["toughness"]
                            * config.ROPE_PULL_COEF * dt)
                    if pull > 0:
                        # 按质量加权拉向对方：轻的方块位移多，重的方块位移少。
                        a["x"] += ux * pull * a_weight
                        a["y"] += uy * pull * a_weight
                        b["x"] -= ux * pull * b_weight
                        b["y"] -= uy * pull * b_weight

                # --- 新增：绳子拉紧时，只做少量方向修正，减少绳子对移动方向的影响 ---
                # 之前的“转横向”会造成一直原地转圈；后来的“朝共同方向靠拢”
                # 又会让每组方块全部同方向、太无聊。
                # 现在改为：
                #   1. 每步只消掉“把绳子拉长”的速度，避免位置修正和速度互相抵消；
                #   2. 如果两个方块已经僵持/转圈一小段时间，就给它们各自随机换一个
                #      方向（不强制同方向），打破僵局，同时保留各自的运动多样性。
                # 注意：只要有一方被冻住，这一段就整段跳过 —— 被冻住的一方
                # 既不能改速度、也不能被"破僵局"强行塞一个速度进去（检查报告 M5）。
                if dist >= rope["default_length"] - 1.0 and not (a_frozen or b_frozen):
                    rel_vx = b["vx"] - a["vx"]
                    rel_vy = b["vy"] - a["vy"]
                    outward_speed = rel_vx * ux + rel_vy * uy
                    # 垂直绳子方向的速度：用来判断是不是在转圈。
                    tx = -uy
                    ty = ux
                    tan_speed = rel_vx * tx + rel_vy * ty
                    # 共同重心速度：判断两个方块整体有没有在移动。
                    vcx = (ma * a["vx"] + mb * b["vx"]) / total_mass
                    vcy = (ma * a["vy"] + mb * b["vy"]) / total_mass
                    cm_speed = math.hypot(vcx, vcy)
                    # 1) 消掉向外拉扯（只消这一部分，对方向的影响最小）
                    delta_rel_x = 0.0
                    delta_rel_y = 0.0
                    if outward_speed > 0:
                        delta_rel_x -= outward_speed * ux
                        delta_rel_y -= outward_speed * uy
                    if delta_rel_x != 0.0 or delta_rel_y != 0.0:
                        a["vx"] -= (mb / total_mass) * delta_rel_x
                        a["vy"] -= (mb / total_mass) * delta_rel_y
                        b["vx"] += (ma / total_mass) * delta_rel_x
                        b["vy"] += (ma / total_mass) * delta_rel_y
                    # 2) 记录“僵持时间”：
                    #    只有“原地转圈”或“整体几乎没动”才算僵持。
                    #    如果两个方块整体正在匀速移动（cm_speed 较高），
                    #    即使绳子有点拉长或有点横向滑动，也不算僵持，
                    #    避免匀速直线运动时突然变方向。
                    avg_speed = (math.hypot(a["vx"], a["vy"])
                                 + math.hypot(b["vx"], b["vy"])) / 2.0
                    # 这三条判定阈值以前硬编码在这里（20 / 20 / 10），config 里调不到；
                    # 现在都挪进 config.py 的"绳子（Rope）机制配置"一节（检查报告 L26）。
                    is_spinning_in_place = (
                        abs(tan_speed) > config.ROPE_STUCK_SPIN_TAN_SPEED
                        and cm_speed < config.ROPE_STUCK_SPIN_CM_SPEED)
                    is_stopped = (cm_speed < config.ROPE_STUCK_STOP_CM_SPEED
                                  and avg_speed < config.ROPE_STUCK_STOP_AVG_SPEED)
                    if is_spinning_in_place or is_stopped:
                        rope["stuck_time"] += dt
                    else:
                        rope["stuck_time"] = 0.0
                    # 3) 僵持足够久后，做“小角度”方向修正：
                    #    尽量在原有方向附近偏转，而不是突然换成完全随机方向。
                    if rope["stuck_time"] >= config.ROPE_DIRECTION_CHANGE_INTERVAL:
                        rope["stuck_time"] = 0.0
                        ratio = config.ROPE_DIRECTION_CHANGE_RATIO
                        max_offset_deg = 90.0 * ratio  # 0.5 时最多偏转 45 度
                        for ball in (a, b):
                            ball_speed = math.hypot(ball["vx"], ball["vy"])
                            if ball_speed > 0.001:
                                angle = math.atan2(ball["vy"], ball["vx"])
                                angle += math.radians(random.uniform(-max_offset_deg,
                                                                    max_offset_deg))
                                ball["vx"] = ball_speed * math.cos(angle)
                                ball["vy"] = ball_speed * math.sin(angle)
                            else:
                                angle = random.uniform(0, 2 * math.pi)
                                ball["vx"] = ball["speed"] * ratio * math.cos(angle)
                                ball["vy"] = ball["speed"] * ratio * math.sin(angle)
                else:
                    rope["stuck_time"] = 0.0

        def is_enemy_block(ball, team):
            """
            判断某个方块对"某个阵营"来说算不算敌人（电球打谁、不打谁就靠它）。

            规则和碰撞系统里"同一队伍"的判定完全一致：
                双方都有阵营、而且阵营相同 → 自己人（电球不会打它，直接穿过去）；
                其他情况（阵营不同，或者有一方根本没阵营）→ 敌人。

            参数：
                ball —— 要判断的方块
                team —— 参照的阵营（电球发射者发射那一刻的阵营；None = 没阵营）
            返回：True = 敌人，False = 自己人。
            """
            return not (team is not None and ball["team"] == team)

        def electric_ball_fail_chance(shooter):
            """
            算这个负极方块"现在想再发一颗电球"的**失败概率**。

            用户新加的连发限制：每**成功**发射一颗电球之后，接下来
            config.ELECTRIC_BALL_HEAT_SECONDS（默认 0.5 秒）之内想再发，
            就有 config.ELECTRIC_BALL_HEAT_FAIL_CHANCE（默认 0.4 = 40%）的失败概率；
            这段时间里又发出去了一颗，就再加 40%（可叠加，最多 100% 必失败）。
            每一发的惩罚都**各自计时、分开恢复**（见 球["electric_heat"]：里面每一条
            就是一个还没过期的惩罚，剩下的秒数各算各的）。

            返回 0 ~ 1 的失败概率（0 = 不受限，1 = 这段时间内必失败）。
            """
            active = len(shooter["electric_heat"])   # 还没恢复的惩罚条数
            if active <= 0:
                return 0.0
            skill = get_skill(shooter, "shoot_electric_ball")
            if skill is None:
                return 0.0
            return min(1.0, active * skill.get(
                "heat_fail_chance", config.ELECTRIC_BALL_HEAT_FAIL_CHANCE))

        def fire_electric_ball(shooter):
            """
            负极方块朝"最近的敌方方块"发射一颗电球。

            什么时候调用：负极方块在充能加成还没消失时又收到一颗充能球
            （也就是 1.2 秒内第二次收到充能球），见 update_charge_system。

            **连发限制（用户新加的）**：刚发过电球的一小段时间里，再发有概率失败
            （见 electric_ball_fail_chance）。失败时这颗电球就不出现（这次机会白费），
            也不会再加新的惩罚；成功才记一条新的惩罚（各自计时、分开恢复）。

            参数：
                shooter —— 发射电球的负极方块
            返回：True = 真的发射出去了；False = 被连发限制拦下（或没有敌人目标）。
                  电球被加进 electric_ball_list，之后每个物理步由
                  update_electric_balls 负责推进、判定命中。
            """
            skill = get_skill(shooter, "shoot_electric_ball")
            if skill is None:
                return False            # 没有电球技能：不发射
            # ---- 0. 连发限制：刚发过就再发，有概率失败（失败 = 这次不发射） ----
            fail_chance = electric_ball_fail_chance(shooter)
            if fail_chance > 0 and random.random() < fail_chance:
                # 作战记录：发射失败（方便对照"为什么这次没出电球"）
                battle_record_event(
                    "{} 想发射电球，但刚连发过（失败概率 {:.0f}%），这次没发出来".format(
                        shooter["display_name"], fail_chance * 100))
                return False
            # 发射点 = 负极方块的正中心（和画导线、画充能球用的是同一套坐标）
            shooter_cx = shooter["x"] + shooter["hitbox_width"] / 2.0
            shooter_cy = shooter["y"] + shooter["hitbox_height"] / 2.0
            # ---- 1. 找"最近的敌方方块"：把所有敌人比一遍中心距离，留最近的那个 ----
            target = None
            nearest_dist = None
            for ball in 小球列表:
                if ball is shooter:
                    continue                       # 不打自己
                if not is_enemy_block(ball, shooter["team"]):
                    continue                       # 队友不算敌人（隐藏电极阵营的另一个极也算自己人）
                ball_cx = ball["x"] + ball["hitbox_width"] / 2.0
                ball_cy = ball["y"] + ball["hitbox_height"] / 2.0
                dist = math.hypot(ball_cx - shooter_cx, ball_cy - shooter_cy)
                if nearest_dist is None or dist < nearest_dist:
                    nearest_dist = dist
                    target = ball
            # 场上一个敌人都没有（比如只剩自己这一方了）：没有目标就不发射
            if target is None:
                return False
            # ---- 2. 方向 = 从自己中心指向目标中心；两点几乎重合时朝随机方向飞 ----
            dx = (target["x"] + target["hitbox_width"] / 2.0) - shooter_cx
            dy = (target["y"] + target["hitbox_height"] / 2.0) - shooter_cy
            dist = math.hypot(dx, dy)
            if dist < 0.001:
                angle = random.uniform(0, 2 * math.pi)
                dir_x = math.cos(angle)
                dir_y = math.sin(angle)
            else:
                dir_x = dx / dist
                dir_y = dy / dist
            # ---- 3. 把电球装进列表 ----
            # 注意：这里记的是"发射那一刻的阵营"，不是发射者这个方块本身——
            # 这样万一负极方块自己先死了，已经飞出去的电球照样能判断谁是敌人。
            electric_ball_list.append({
                "team": shooter["team"],     # 发射者的阵营（用来判断谁是敌人）
                # 发射者本人（只用来"不炸自己"）：阵营记的是值、这里记的是方块对象，
                # 两个人都要留着 —— 发射者没阵营（team=None）时，光看阵营会把它自己也算成敌人，
                # 电球出生在它正中心、这一步就会命中自己（检查报告 H3）。
                "shooter": shooter,
                "x": shooter_cx,             # 电球当前位置 x（圆心）
                "y": shooter_cy,             # 电球当前位置 y（圆心）
                "dir_x": dir_x,              # 当前飞行方向（单位向量）：锁定追踪期间每步重算
                "dir_y": dir_y,
                "target": target,            # 发射时锁定的目标方块（锁定期间追着它飞）
                "homing_left": skill.get(
                    "homing_seconds", config.ELECTRIC_BALL_HOMING_SECONDS),
                "speed": skill.get("speed", config.ELECTRIC_BALL_SPEED),
                "damage": skill.get("damage", config.ELECTRIC_BALL_DAMAGE),
                # 伤害类型 / 区分 / 来源写在“电球”效果的参数里；不写默认普通/攻击/方块。
                # config.py 里默认配的是“雷电 / 攻击 / 方块”。
                "damage_type": skill.get("damage_type", DAMAGE_TYPE_NORMAL),
                "damage_kind": skill.get("damage_kind", DAMAGE_KIND_ATTACK),
                "damage_source": skill.get("damage_source", DAMAGE_SOURCE_BLOCK),
                "radius": skill.get("radius", config.ELECTRIC_BALL_RADIUS),
                # 作战记录用：发射者名字（电球消失时要写"谁的电球没了"）
                "owner_name": shooter["display_name"],
            })
            # 作战记录：电球生成（其他物品的"生成"）
            battle_record_event("{} 发射电球，锁定最近的敌人 {}（伤害 {}）".format(
                shooter["display_name"], target["display_name"],
                _br_number(skill.get("damage", config.ELECTRIC_BALL_DAMAGE))))
            # ---- 4. 记一条"连发惩罚"：从现在起这段时间内再发有概率失败 ----
            # 每发一条、各自计时（update_electric_balls 里每步各减 dt，到 0 就删掉），
            # 所以连发几颗就有几条惩罚同时在跑，各自到点恢复（用户要的"分开恢复"）。
            heat_seconds = skill.get("heat_seconds", config.ELECTRIC_BALL_HEAT_SECONDS)
            if heat_seconds > 0:
                shooter["electric_heat"].append(heat_seconds)
            return True

        def update_electric_balls(dt):
            """
            电球的每物理步推进（见 step_physics 里对它的调用）：

                1. 追踪：还在"锁定追踪"时间内、而且锁定的目标还活着 → 每一步都把方向
                   重新指向目标中心（= 追着目标飞）；时间用完、或者目标已经死了 →
                   保持当前方向继续直线飞，不再追踪；
                2. 前进：按 config.ELECTRIC_BALL_SPEED 的速度往前走这一小步；
                3. 碰墙：电球边缘碰到战斗场景四周的墙 → 立刻消失；
                4. 命中：碰到任意一个敌方方块（谁先碰到算谁）→ 扣
                   config.ELECTRIC_BALL_DAMAGE 点生命，然后电球自己消失；
                   队友方块和发射者自己不算敌人，电球从它们身上直接穿过去。

            掉血的红色数字不用另外写：主程序每物理步结束会自动对比生命值，
            谁掉血就给谁弹数字（见 step_physics 的"自动检测伤害"一段）。
            """
            # ---- 0. 连发惩罚计时：每条惩罚各减各的、到 0 就删掉（"分开恢复"） ----
            # 球["electric_heat"] 里每一条都是"某一次成功发射留下的惩罚，还剩几秒"，
            # 所以连发 3 颗就是 3 条同时倒计时，最早的先恢复、不会一起清空。
            # 跟着物理步走（暂停时也停、被冻住时照常走表，和别的冷却一致）。
            for ball in 小球列表:
                if not ball["electric_heat"]:
                    continue                # 没有惩罚的方块直接跳过（绝大多数）
                left = [t - dt for t in ball["electric_heat"] if t - dt > 0]
                ball["electric_heat"] = left
            surviving_balls = []   # 这一步结束后还留在场上的电球（消失的不加进来）
            for eb in electric_ball_list:
                # ---- 1. 追踪：锁定时间内一直转向目标 ----
                if eb["homing_left"] > 0:
                    eb["homing_left"] -= dt
                    target = eb["target"]
                    if target in 小球列表:      # 目标还活着才追
                        dx = (target["x"] + target["hitbox_width"] / 2.0) - eb["x"]
                        dy = (target["y"] + target["hitbox_height"] / 2.0) - eb["y"]
                        dist = math.hypot(dx, dy)
                        if dist > 0.001:
                            eb["dir_x"] = dx / dist   # 每步重新瞄准 = 追踪
                            eb["dir_y"] = dy / dist
                    # 目标已经不在场上了：不追踪，按当前方向继续直线飞
                # ---- 2. 前进这一小步 ----
                step = eb.get("speed", config.ELECTRIC_BALL_SPEED) * dt
                eb["x"] += eb["dir_x"] * step
                eb["y"] += eb["dir_y"] * step
                # ---- 3. 碰到墙壁：立刻消失 ----
                # 墙 = 战斗场景四周的黑边，"活动范围"就是墙的内侧；
                # 电球边缘（圆心 ± 半径）碰到内侧边线就算碰到墙。
                if (eb["x"] - eb["radius"] <= 活动范围.left
                        or eb["x"] + eb["radius"] >= 活动范围.right
                        or eb["y"] - eb["radius"] <= 活动范围.top
                        or eb["y"] + eb["radius"] >= 活动范围.bottom):
                    # 作战记录：打空了，电球撞墙消失（其他物品的"消失"）
                    battle_record_event("{} 的电球撞到墙壁消失了".format(
                        eb.get("owner_name", "负极方块")))
                    continue    # 消失（不加进 surviving_balls）
                # ---- 4. 命中判定：碰到任意敌方方块就结算伤害并消失 ----
                # 判定方式和"地面火焰区"一致：两个圆心的距离 ≤ 电球半径 + 方块半径
                #（方块半径 = 外接正方形宽度的一半）。
                # 电球每步只走 100 ÷ 60 ≈ 1.7 像素，远小于方块尺寸，不会"穿过去"。
                hit_ball = None
                for ball in 小球列表:
                    if not is_enemy_block(ball, eb["team"]):
                        continue                       # 队友：电球穿过去
                    if ball is eb.get("shooter"):
                        continue                       # 发射者自己：电球也从它身上穿过去
                    ball_cx = ball["x"] + ball["hitbox_width"] / 2.0
                    ball_cy = ball["y"] + ball["hitbox_height"] / 2.0
                    ball_radius = ball["hitbox_width"] / 2.0
                    if ((eb["x"] - ball_cx) ** 2 + (eb["y"] - ball_cy) ** 2
                            <= (eb["radius"] + ball_radius) ** 2):
                        hit_ball = ball
                        break
                if hit_ball is not None:
                    # 命中：扣固定伤害，然后电球自己消失
                    electric_damage = eb.get(
                        "damage", config.ELECTRIC_BALL_DAMAGE)
                    electric_source = "被 {} 的电球击中".format(
                        eb.get("owner_name", "负极方块"))
                    # 统一走"闪避 → 护盾 → 生命"的结算
                    #（被闪避 / 被护盾吃掉也算"命中"，电球照样消失，见下面的说明）
                    electric_hp_before = hit_ball["hp"]
                    apply_damage_to_ball(
                        hit_ball, electric_damage, electric_source, 小球列表,
                        damage_type=eb.get("damage_type", DAMAGE_TYPE_NORMAL),
                        damage_kind=eb.get("damage_kind", DAMAGE_KIND_ATTACK),
                        damage_source=eb.get("damage_source", DAMAGE_SOURCE_BLOCK),
                        attacker=eb.get("shooter"))
                    # 作战记录：电球命中（伤害 + 原因 + 电球消失）
                    battle_record_hp(
                        hit_ball, electric_hp_before,
                        "{}（电球伤害 {}）".format(
                            electric_source,
                            _br_number(electric_damage)))
                    battle_record_event("{} 的电球命中后消失了".format(
                        eb.get("owner_name", "负极方块")))
                    continue
                surviving_balls.append(eb)
            electric_ball_list[:] = surviving_balls

        def wire_group_members(ball):
            """
            找出和 ball 在**同一个电集团**里的所有电极方块（含它自己）。

            "电集团" = 被导线（直接或间接）连在一起的一团电极方块——
            所以这里只认"导线"，普通绳子不算（见 config 的
            "电荷 / 连接距离 / 电集团"一节）。
            返回：方块列表（第一个就是 ball 自己）。
            """
            members = [ball]
            visited = {id(ball)}
            queue = [ball]
            while queue:
                current = queue.pop(0)
                # wire_distances 里记着"只沿导线"能走到的所有方块（键 = id(球)）
                for other_id in current["wire_distances"]:
                    if other_id in visited:
                        continue
                    other = ball_by_id_lookup(other_id)
                    if other is None:
                        continue
                    visited.add(other_id)
                    members.append(other)
                    queue.append(other)
            return members

        def wire_group_charge(members):
            """
            算一个电集团的总电荷 = 集团里所有方块电荷的代数和（正负相抵）。
            这个数只用来做连接判定，没有别的用途（见 config 的说明）。
            """
            return sum(ball["charge"] for ball in members)

        def direct_negative_count(ball):
            """
            数一数 ball "直接连接"（连接距离 1）的方块里有几个是**负极方块**——
            正极方块最多只能直连 POSITIVE_MAX_DIRECT_NEGATIVES 个负极。
            """
            count = 0
            for other_id, dist in ball["wire_distances"].items():
                if dist != 1:
                    continue                # 只数"直接连接"的
                other = ball_by_id_lookup(other_id)
                if is_negative_pole(other):
                    count += 1
            return count

        def negative_charge_within_two(ball):
            """
            算 ball "连接距离 ≤2"以内其它方块身上的**负电荷总数**（只算负电荷，
            正电荷一律不算）——这是"负极方块能不能再连一个负极"的条件，
            上限见 config.NEGATIVE_NEG_CHARGE_LIMIT。
            距离按"只沿导线"的那份算（电集团内部的规矩）。
            """
            total = 0
            for other_id, dist in ball["wire_distances"].items():
                if dist > 2:
                    continue
                other = ball_by_id_lookup(other_id)
                if other is None:
                    continue
                if other["charge"] < 0:          # 只数负电荷，正电荷忽略
                    total += -other["charge"]
            return total

        def can_auto_connect_poles(a, b):
            """
            判断两个"同阵营的电极方块"能不能**自动**接上一条导线。
            （注意：玩家手动在"创建绳子"界面里连导线不受这套规则约束，
              这里只管"方块自己蹭上去自动连"的情况。）

            规则（数值都在 config 的"电荷 / 连接距离 / 电集团"一节里调）：

            1. 已经直接连着（连接距离 1）→ 不用再连；
            2. **同一个电集团**、而且两个方块的连接距离 > ELECTRODE_SHORTCUT_MIN_DISTANCE
               （默认 2 → 也就是隔了 3 根以上导线）→ 允许补一根直连（抄近路）。
               这是唯一允许"正极-正极直连"的情况；
            3. 不同电集团之间（也就是还没连上）要同时满足下面三条：
               a. 电集团电荷限制：某个集团的电荷 ≥ GROUP_CHARGE_HIGH（默认 4）
                  → 它只能再连接"带负电荷"的方块；电荷 ≤ GROUP_CHARGE_LOW
                  （默认 -2）→ 只能再连接"带正电荷"的方块；
               b. 正极方块的限制：一个正极最多直接连接
                  POSITIVE_MAX_DIRECT_NEGATIVES（默认 2）个负极，
                  而且**正极之间不能直接连接**；
               c. 负极连负极的条件：两边的"连接距离 ≤2 内负电荷总数"都不能超过
                  NEGATIVE_NEG_CHARGE_LIMIT（默认 2）。
            返回 True = 可以连，False = 不能连。
            """
            dist = a["wire_distances"].get(id(b))
            if dist == 1:
                return False                # 规则 1：已经直接连着
            if dist is not None:
                # 规则 2：在同一个电集团里（连接距离 ≥2）——只有"隔得远"才允许补直连
                return dist > config.ELECTRODE_SHORTCUT_MIN_DISTANCE
            # ---- 规则 3：两个方块目前还没连上（分属不同电集团 / 各自孤立） ----
            a_is_positive = is_positive_pole(a)
            b_is_positive = is_positive_pole(b)
            # a / b 各自充能技能里的"最多直连几个负极"和"负极连负极的负电荷上限"
            max_direct_a = get_skill_param(
                a, "charge_positive", "max_direct_negatives",
                config.POSITIVE_MAX_DIRECT_NEGATIVES)
            max_direct_b = get_skill_param(
                b, "charge_positive", "max_direct_negatives",
                config.POSITIVE_MAX_DIRECT_NEGATIVES)
            neg_limit_a = get_skill_param(
                a, "charge_negative", "negative_neg_limit",
                config.NEGATIVE_NEG_CHARGE_LIMIT)
            neg_limit_b = get_skill_param(
                b, "charge_negative", "negative_neg_limit",
                config.NEGATIVE_NEG_CHARGE_LIMIT)
            # a. 电集团电荷限制：各自的集团 + 对方那块方块的电荷，两边都要过得去
            charge_a = wire_group_charge(wire_group_members(a))
            charge_b = wire_group_charge(wire_group_members(b))
            if charge_a >= config.GROUP_CHARGE_HIGH and b["charge"] >= 0:
                return False                # A 这边太"正"了，只能再收负电荷
            if charge_b >= config.GROUP_CHARGE_HIGH and a["charge"] >= 0:
                return False                # B 那边太"正"了，只能再收负电荷
            if charge_a <= config.GROUP_CHARGE_LOW and b["charge"] <= 0:
                return False                # A 这边太"负"了，只能再收正电荷
            if charge_b <= config.GROUP_CHARGE_LOW and a["charge"] <= 0:
                return False                # B 那边太"负"了，只能再收正电荷
            # b. 正极方块的限制
            if a_is_positive and b_is_positive:
                return False                # 正极之间不能直接连接
            if a_is_positive and direct_negative_count(a) >= max_direct_a:
                return False                # 这个正极已经连满负极个数了
            if b_is_positive and direct_negative_count(b) >= max_direct_b:
                return False
            # c. 负极连负极的条件（两边都要满足）
            if not a_is_positive and not b_is_positive:
                if negative_charge_within_two(a) > neg_limit_a:
                    return False
                if negative_charge_within_two(b) > neg_limit_b:
                    return False
            return True

        def auto_connect_electrode_wires():
            """
            电极方块"自动接线"（新机制，数值见 config 的"电极方块自动接线设置"）：

            同阵营的电极方块（正极 block_positive / 负极 block_negative）之间，
            如果两个方块"还没有直接连接、也没有间接连接"（也就是各自待在不同的
            绳子网络里），而且它们**中心的距离**小于 config.ELECTRODE_AUTO_WIRE_RANGE
            （默认 200 像素），就自动在它们之间连一条"导线"。

            用途：正极方块分裂出来的新正极方块会在场上乱跑，一旦凑近同阵营的
            电极方块，就会自动接上导线、并进电极网络（如果接上的是负极方块，
            它以后也能自己发球了）。

            判定细节：
                · 只处理"有阵营"的电极方块：两个都"没阵营"的方块各自算一个势力，
                  不算同阵营，不连（一边有一边没有更不连）；
                · 已经直接连着 / 间接连着的两个方块会跳过，不会重复连线；
                · 每次物理步都可能连成一条，连完的那一对下一步就"已经连着了"，
                  所以不会反复连；
                · 这个判定只在开打之后做（它由 step_physics 调用），
                  开局前摆放方块时不会偷偷连线。
            """
            # 先把场上"有阵营的电极方块"挑出来（正极和负极都算）
            poles = [b for b in 小球列表
                     if is_charge_pole(b)
                     and b["team"] is not None]
            if len(poles) < 2:
                return           # 不到两个，没什么可连的
            for i in range(len(poles)):
                for j in range(i + 1, len(poles)):
                    a = poles[i]
                    b = poles[j]
                    if a["team"] != b["team"]:
                        continue                 # 阵营不同：不连
                    # 先做最便宜的距离判定（中心距离），远了直接跳过
                    a_cx = a["x"] + a["hitbox_width"] / 2.0
                    a_cy = a["y"] + a["hitbox_height"] / 2.0
                    b_cx = b["x"] + b["hitbox_width"] / 2.0
                    b_cy = b["y"] + b["hitbox_height"] / 2.0
                    if (math.hypot(b_cx - a_cx, b_cy - a_cy)
                            > config.ELECTRODE_AUTO_WIRE_RANGE):
                        continue                 # 还没靠近：不连
                    # 连接规则全部交给 can_auto_connect_poles（连接距离、电荷、
                    # 电集团、正极最多连几个负极、能不能抄近路……都在那里判）
                    if not can_auto_connect_poles(a, b):
                        continue
                    # 条件都满足：连一条导线（create_rope 内部会重算连接距离）
                    create_rope("wire", a, b)

        def charge_target_ropes(ball):
            """
            找出某个正极方块身上"能用来发球的导线"：
            一头是它自己、另一头是**还在场上的电极方块**（正极或负极）的"导线"。
            普通绳子（默认绳子0/1）不算；对面方块已经死了的导线也不算。

            用途：定时发蓝球时在这里面筛出"对面是负极"的那些
                  （对面是正极的交给黄球那条路，见 produce_charge_balls）；
                  以及判断"这个正极现在有没有可发球的目标"。
            """
            ropes = []
            for rope in rope_list:
                if rope["id"] != "wire":
                    continue
                if rope["ball_a"] is ball:
                    other = rope["ball_b"]
                elif rope["ball_b"] is ball:
                    other = rope["ball_a"]
                else:
                    continue
                if not is_charge_pole(other):
                    continue        # 对面不是电极方块：这条导线不能用来充能
                if other not in 小球列表:
                    continue        # 对面已经不在场上了
                ropes.append(rope)
            return ropes

        def spawn_charge_ball(from_ball, path_blocks, pass_charge_chances=None):
            """
            沿一条"路径"发一颗充能球。

            参数：
                from_ball   —— 发球的正极方块（= 路径的第一个方块）
                path_blocks —— 依次要经过的方块列表：第 0 个是起点，
                               最后一个是终点，中间的方块是"被穿过"的方块
                               （例如 A-B-C-D 就是穿过 B、C）。
                pass_charge_chances —— 可选：这颗球"穿过中间方块"时用的概率表
                               （键 = 被穿过方块的 id，值 = 概率）。**不传 = 用全局的
                               config.PASS_THROUGH_CHARGE_CHANCE**（现在是 0/0 = 穿过不充能）。
                               "额外蓝球"会传自己的表（config.INDIRECT_BALL_PASS_CHARGE_CHANCE），
                               让它在穿过时也能按概率充能。

            单段路径（[起点, 终点]）就是原来那种"点对点"的球（蓝球）；
            黄球是发给"连接距离 ≤3 的正极方块"的，路径可能有好几段。

            球的"颜色"不用记在这里：画画面时看"球的终点是不是正极方块"来决定，
            终点是正极方块就画成黄色、否则画成蓝色（见 config 的 CHARGE_BALL_POSITIVE_*）。
            """
            ropes = []
            for i in range(len(path_blocks) - 1):
                rope = find_wire_between(path_blocks[i], path_blocks[i + 1])
                if rope is None:
                    return False    # 路径中间断了（导线被删/方块没了）：这颗球就不发了
                ropes.append(rope)
            # "有球以它为最终目的地"的倒计时：从这一刻起算（球还在飞也算），
            # 供"额外蓝球"挑目标时避开它（见 config.INDIRECT_BALL_COOLDOWN_SECONDS）。
            path_blocks[-1]["charge_target_cooldown"] = config.INDIRECT_BALL_COOLDOWN_SECONDS
            charge_ball_list.append({
                "path": list(path_blocks),   # 依次经过的方块（画图、判断有效都用它）
                "ropes": ropes,              # 相邻两个方块之间的导线（比方块少一段）
                "hop": 0,                    # 当前飞在第几段（0 = 起点→第二个方块）
                "progress": 0.0,             # 当前这一段飞过的比例：0 = 段首，1 = 段尾
                "from_ball": path_blocks[0],  # 起点：发球的正极方块
                "to_ball": path_blocks[-1],   # 终点：接球的正极/负极方块
                # "穿过充能"用过没有：一颗球最多只能靠"穿过"把某个方块充能一次，
                # 一旦成功过一次，这颗球后面再穿过别的方块就不抽概率了
                #（数值和规则见 config.PASS_THROUGH_CHARGE_CHANCE 的说明）。
                "pass_charge_used": False,
                # 这颗球自己的"穿过充能概率表"；None = 用全局那份（见上面的参数说明）。
                "pass_charge_chances": pass_charge_chances,
                # 作战记录用：发球的正极方块名字（球消失时要写"谁发的球"）
                "owner_name": path_blocks[0]["display_name"],
            })
            # 作战记录：充能球生成（其他物品的"生成"）
            battle_record_event(
                "{} 沿导线发出一颗充能球，飞向 {}{}".format(
                    path_blocks[0]["display_name"], path_blocks[-1]["display_name"],
                    "（中间穿过 {} 个方块）".format(len(path_blocks) - 2)
                    if len(path_blocks) > 2 else ""))
            return True

        def find_wire_between(a, b):
            """
            找出两个方块之间那条"导线"（没有就返回 None）。
            发球（黄球的多段路径、蓝球的点对点）都要用它把"相邻两个方块"换算成一条导线。
            """
            for rope in rope_list:
                if rope["id"] != "wire":
                    continue
                if ((rope["ball_a"] is a and rope["ball_b"] is b)
                        or (rope["ball_a"] is b and rope["ball_b"] is a)):
                    return rope
            return None

        def wire_adjacency():
            """
            把当前所有"导线"整理成邻接表：{方块 id: [相连的方块 id, ...]}，
            只算两端都还在场上的导线。找路径（wire_path_between）用它。
            """
            adjacency = {id(ball): [] for ball in 小球列表}
            for rope in rope_list:
                if rope["id"] != "wire":
                    continue
                a_id = id(rope["ball_a"])
                b_id = id(rope["ball_b"])
                if a_id in adjacency and b_id in adjacency:
                    adjacency[a_id].append(b_id)
                    adjacency[b_id].append(a_id)
            return adjacency

        def wire_path_between(start_ball, target_ball):
            """
            在**只沿导线**的网络里，找一条从 start_ball 到 target_ball 的
            **最短路径**，返回依次经过的方块列表（含起点和终点）；
            走不到就返回 None。

            黄球要"顺着判断这次连接距离的路径"飞，就是顺着这里找出来的路径飞；
            列表里除了首尾，中间的方块就是"被穿过的方块"。
            """
            adjacency = wire_adjacency()
            start_id = id(start_ball)
            target_id = id(target_ball)
            if start_id not in adjacency or target_id not in adjacency:
                return None
            # 广度优先搜索：parent 记下"这个方块是从哪个方块走过来的"
            parent = {start_id: None}
            queue = [start_id]
            while queue:
                current_id = queue.pop(0)
                if current_id == target_id:
                    break
                for neighbor_id in adjacency.get(current_id, []):
                    if neighbor_id not in parent:
                        parent[neighbor_id] = current_id
                        queue.append(neighbor_id)
            if target_id not in parent:
                return None         # 走不到
            # 从终点顺着 parent 往回走，再倒过来就是"起点 → 终点"的路径
            path_ids = []
            current_id = target_id
            while current_id is not None:
                path_ids.append(current_id)
                current_id = parent[current_id]
            path_ids.reverse()
            path = []
            for ball_id in path_ids:
                ball = ball_by_id_lookup(ball_id)
                if ball is None:
                    return None
                path.append(ball)
            return path

        def positive_yellow_targets(ball):
            """
            找出这个正极方块现在能发**黄色充能球**的目标：
            所有"连接距离（只沿导线）不超过 config.POSITIVE_YELLOW_BALL_MAX_DISTANCE
            （默认 3）"的正极方块，以及到它们的最短路径。

            返回：[(目标正极方块, 路径方块列表), ...]；连一个都没有就返回空列表。
            """
            targets = []
            max_distance = get_skill_param(
                ball, "produce_charge", "yellow_max_distance",
                config.POSITIVE_YELLOW_BALL_MAX_DISTANCE)
            for other_id, dist in ball["wire_distances"].items():
                if dist > max_distance:
                    continue            # 太远了，黄球送不到
                other = ball_by_id_lookup(other_id)
                if other is None or not is_positive_pole(other):
                    continue            # 黄球只送给正极方块
                path = wire_path_between(ball, other)
                if path is not None:
                    targets.append((other, path))
            return targets

        def charge_has_any_target(ball):
            """
            这个正极方块现在有没有"可以发球的对象"：
            只要有直接连着的负极方块、或者连接距离 ≤ 上限的正极方块，就算有。
            （没有对象时发球倒计时会清零，所以要先问一句。）

            为什么不用 positive_yellow_targets：那个函数为了拿到"飞行路径"，
            会对每个候选都建一次全图邻接表、跑一次 BFS。这里只需要回答"有没有"，
            直接查"只沿导线"的距离地图 wire_distances 就够 —— 以前这一步是
            每个物理步都白跑 BFS，方块一多就掉帧（检查报告 M6）。
            """
            for rope in charge_target_ropes(ball):
                other = (rope["ball_b"] if rope["ball_a"] is ball
                         else rope["ball_a"])
                if is_negative_pole(other):
                    return True
            max_distance = get_skill_param(
                ball, "produce_charge", "yellow_max_distance",
                config.POSITIVE_YELLOW_BALL_MAX_DISTANCE)
            for other_id, dist in ball["wire_distances"].items():
                if dist > max_distance:
                    continue            # 太远了，黄球送不到
                other = ball_by_id_lookup(other_id)
                if other is not None and is_positive_pole(other):
                    return True
            return False

        def pick_positive_yellow_target(ball, exclude_block=None):
            """
            给这个正极方块**随机挑一个**"可以发黄球的正极方块"。

            用户规定：不管电集团里有几个正极方块，这个正极方块**每次发黄球
            都只会给随机一个其他正极方块发一颗**（不是每个都发）。

            候选 = `positive_yellow_targets(球)` 里除了 exclude_block 的那些
            （exclude_block = "发这颗球给我的那颗正极方块"，实现"B 不发回给 A"）。
            返回 (目标方块, 路径方块列表)；一个候选都没有时返回 None。
            """
            candidates = [(target, path)
                          for target, path in positive_yellow_targets(ball)
                          if target is not exclude_block]
            if not candidates:
                return None
            return random.choice(candidates)

        def pick_indirect_negative_target(ball):
            """
            "额外蓝球"（2026-10-18 新机制）挑目标：从**同一个电集团里、
            **间接连接**（只沿导线算的连接距离 ≥ 2）的负极方块"里随机挑一个
            "最近没被充过"的，返回 (目标负极方块, 路径方块列表)；没有就返回 None。

            "最近没被充过"（用户规定，两条**任意一条命中就跳过它**）：
                ① 前 config.INDIRECT_BALL_COOLDOWN_SECONDS 秒内收到过充能球
                   （球到达、或穿过它时按概率充能了，都算）；
                ② 前 config.INDIRECT_BALL_COOLDOWN_SECONDS 秒内有充能球的
                   **最终目的地**是它（球还在飞也算）。
            两条都用方块身上的倒计时判断（见 update_charge_system 第 0 段）。
            """
            cooldown = config.INDIRECT_BALL_COOLDOWN_SECONDS
            candidates = []
            for other_id, dist in ball["wire_distances"].items():
                if dist < 2:
                    continue            # 直接连接的负极由普通蓝球负责，这里只挑"间接连接"的
                other = ball_by_id_lookup(other_id)
                if other is None or not is_negative_pole(other):
                    continue            # 只给负极方块补球
                # 条件①：最近收到过球；条件②：最近有球以它为最终目的地。
                # 任意一条命中 → 说明"刚充过 / 马上要充"，跳过它。
                if (other["charge_recv_cooldown"] > 0.0
                        or other["charge_target_cooldown"] > 0.0):
                    continue
                path = wire_path_between(ball, other)
                if path is not None:
                    candidates.append((other, path))
            if not candidates:
                return None
            return random.choice(candidates)

        def produce_charge_balls(ball, exclude_block=None):
            """
            让一个正极方块"生成一轮充能球"。定时产出、以及"收到球后再触发一次
            产出"都走这里，保证两处的规则完全一样。

            发三种球（颜色只是区分，规则一样）：
                · **蓝色球**：沿每一条"直接连着负极方块"的导线各发一颗，
                  点对点飞过去（连接距离 1），**当步就出发**；
                · **黄色球**：只给**随机一个**"连接距离（只沿导线）不超过
                  config.POSITIVE_YELLOW_BALL_MAX_DISTANCE（默认 3）"的正极方块
                  发一颗（见 pick_positive_yellow_target），
                  **顺着判断这次连接距离的那条最短路径**飞过去——
                  路上"被穿过"的中间方块**不再充能**（一颗球只有"到达"这一次充能，
                  开关见 config.PASS_THROUGH_CHARGE_CHANCE，现在是 0/0）。
                  **黄球会晚 config.CHARGE_BALL_YELLOW_DELAY（默认 0.6 秒）才出发**：
                  它和蓝球的第一步走的是同一根导线，同时发出去会叠在一起、
                  画面上只看得见一颗（用户反馈的问题），错开时间就不会叠了。
                · **额外蓝球（2026-10-18 新机制）**：一轮只掷**一次**硬币，
                  config.INDIRECT_BALL_CHANCE（默认 25%）中了，就给"同一个电集团里
                  **间接连接的负极方块**"（连接距离 ≥ 2）随机挑一个满足条件的
                  （见 pick_indirect_negative_target）补发一颗蓝球；
                  它顺着最短路径飞、**路上穿过中间方块时也会按"概率充能"给它们充能**
                  （概率表见 config.INDIRECT_BALL_PASS_CHARGE_CHANCE，
                  和全局的 PASS_THROUGH_CHARGE_CHANCE 分开）。

            参数：exclude_block —— 给定时，**不给这个方块发黄色充能球**
                  （收到球触发产出时传"发球的那颗正极方块"，实现"B 不会把新球发回给 A"）。
                  注意排除的是"方块"，不是"导线"：正极之间按规定不能直连，黄球永远
                  是多段路径（A-负极-B），按"球出发的那根导线"排除永远匹配不上，
                  两个正极就会互相弹球——2026-10-17 那场"充能突然飞快"的根因就是这个。
            返回：这一轮真安排出去几颗球（0 = 一颗都没发）。
                  （黄球虽然要晚 0.6 秒才出发，但目标已经定好了，也算在这一轮里。）
            """
            count = 0
            produce_skill = get_skill(ball, "produce_charge")
            if produce_skill is None:
                return 0
            indirect_chance = produce_skill.get(
                "indirect_chance", config.INDIRECT_BALL_CHANCE)
            # ---- 蓝球：直接连接的负极方块（当步出发） ----
            for rope in charge_target_ropes(ball):
                # 蓝球一律照发，不参与"排除"：充能球只可能由正极方块发出，
                # 而蓝球的接收方一定是负极方块，发球人（正极）和接收人（负极）
                # 不可能是同一个方块，所以这条路不存在"发回给发球人"的问题。
                other = (rope["ball_b"] if rope["ball_a"] is ball
                         else rope["ball_a"])
                if not is_negative_pole(other):
                    continue    # 连到正极的导线不由这条路发球（黄球那条路会管）
                if spawn_charge_ball(ball, [ball, other]):
                    count += 1
            # ---- 黄球：随机挑一个正极方块，顺着最短路径飞（晚一点出发） ----
            picked = pick_positive_yellow_target(ball, exclude_block)
            if picked is not None:
                target, path = picked
                if config.CHARGE_BALL_YELLOW_DELAY > 0:
                    # 先排进"待发"名单，等 delay 秒过去再真的出发
                    #（目标/路径现在就定好，途中导线断了这颗球就作废）
                    pending_yellow_balls.append({
                        "from_ball": ball,          # 谁发的
                        "path": path,               # 已经定好的路径
                        "delay": config.CHARGE_BALL_YELLOW_DELAY,
                    })
                    count += 1
                elif spawn_charge_ball(ball, path):
                    count += 1
            # ---- 额外蓝球：概率给"间接连接的负极"补一颗（一轮只掷一次） ----
            if (indirect_chance > 0
                    and random.random() < indirect_chance):
                picked_indirect = pick_indirect_negative_target(ball)
                if picked_indirect is not None:
                    target, path = picked_indirect
                    # 这颗球带自己的"穿过充能概率表"（穿过中间方块时可以按概率充能）
                    if spawn_charge_ball(
                            ball, path, config.INDIRECT_BALL_PASS_CHARGE_CHANCE):
                        count += 1
                        # 作战记录：说明这是"额外蓝球"（普通发球记录已经在
                        # spawn_charge_ball 里写过一条了，这里补一句为什么发）
                        battle_record_event(
                            "{} 额外掷中 {}% 概率：给间接连接的负极 {} 补发一颗充能球"
                            "（穿过 {} 个方块）".format(
                                ball["display_name"],
                                _br_number(indirect_chance * 100),
                                target["display_name"], len(path) - 2))
            return count

        def charge_ball_hit_once(ball):
            """
            一颗充能球"落到某个方块身上、把它充能一次"：
            充能次数 +1；次数攒满上限时立刻归 0，并触发这个方块的"充满效果"
            （正极 = 给所在电集团的所有正极方块回血；负极 = 自己回血，
              见 config.POSITIVE_FULL_HEAL / CHARGE_HEAL）。

            黄球"穿过"路径中间的方块时走的也是这里（只是外面套了一层
            PASS_THROUGH_CHARGE_CHANCE 的概率）。

            2026-10-18：这里也负责把 `charge_recv_cooldown` 重置成
            config.INDIRECT_BALL_COOLDOWN_SECONDS——"额外蓝球"挑目标时，
            要看它"最近 1 秒内有没有收到过充能球"（穿过充能给的那一次也算收到，
            因为对"别连着充同一个方块"来说效果是一样的）。
            """
            ball["charge_recv_cooldown"] = config.INDIRECT_BALL_COOLDOWN_SECONDS
            ball["charge_count"] += 1
            if not (ball["charge_max"] > 0
                    and ball["charge_count"] >= ball["charge_max"]):
                return              # 还没攒满：到此为止
            ball["charge_count"] = 0
            # 作战记录：攒满 = "充满"
            battle_record_event("{} **充满**了（充能球攒满 {} 次）".format(
                ball["display_name"], ball["charge_max"]))
            if is_positive_pole(ball):
                # 正极方块的充满效果 = 让自己所在电集团里的所有正极方块回血
                #（冰冻规则：回血是正面效果，冻住时先记账、解冻再补做）
                trigger_positive_full_heal(ball)
            elif is_negative_pole(ball):
                # 负极方块的充满效果 = 回复生命（不超过最大生命；满血时不回、不弹数字）。
                heal_amount = get_skill_param(
                    ball, "charge_negative", "full_heal", config.CHARGE_HEAL)
                if heal_amount <= 0:
                    return
                # 冰冻规则（"冻结结束后生效"）：回血是"好事"，负极方块被冻住时
                # 先不回、记在账上，解冻那一刻补做一次，不会白充。
                if has_status(ball, "frozen"):
                    if "charge_heal" not in ball["pending_effects"]:
                        ball["pending_effects"].append("charge_heal")
                    # 作战记录：冻住时充满，回血先记账
                    battle_record_event(
                        "{} 正被冻住：充满该回的 {} 点生命先记在账上，解冻时补回".format(
                            ball["display_name"], _br_number(heal_amount)))
                elif ball["hp"] < ball["max_hp"]:
                    charge_heal_before = ball["hp"]
                    ball["hp"] = min(ball["max_hp"],
                                     ball["hp"] + heal_amount)
                    # 作战记录：负极方块充满回血
                    battle_record_hp(
                        ball, charge_heal_before,
                        "充满效果：回血 +{}".format(_br_number(heal_amount)))

        def try_positive_yellow_charge(ball):
            """
            正极方块"接收黄色充能球"时的那一次充能——用户要求改成**按概率触发**：

                · 每个正极方块身上记一份自己的概率 球["yellow_charge_chance"]，
                  初始 = config.POSITIVE_YELLOW_CHARGE_CHANCE_START（默认 1.0 = 必充上）；
                · **抽中** → 真的充能一次（走 charge_ball_hit_once，充满效果照常），
                  然后概率减去 config.POSITIVE_YELLOW_CHARGE_CHANCE_STEP（默认 0.05），
                  并把"多久没成功"的计时器清零（充得越多、以后越难充上）；
                · **没抽中** → 这一次球白跑一趟：次数不涨、充满效果不触发，
                  球照样消失（它已经飞到了）；同时概率**加**回
                  config.POSITIVE_YELLOW_CHARGE_FAIL_BONUS（默认 0.025）——
                  失败越多下次越容易充上，和"成功就变难"互相拉扯。
                  注意"多久没成功"的计时器**不会**因为失败而清零（用户说的是"没有成功"）。

            概率不会超过 1.0、也不会低于 0（概率为 0 时每次都会判成"没抽中"，
            于是靠上面的失败奖励 + 下面 update_charge_system 开头的"缓慢恢复"往回爬）。
            返回 True = 这次抽中并充上了，False = 没充上。
            """
            chance = ball["yellow_charge_chance"]
            if not is_positive_pole(ball):
                return False        # 只有正极方块才按概率接收黄球
            if random.random() < chance:
                charge_ball_hit_once(ball)
                ball["yellow_charge_chance"] = max(
                    0.0, chance - config.POSITIVE_YELLOW_CHARGE_CHANCE_STEP)
                ball["yellow_charge_idle"] = 0.0    # 刚刚成功过：重新开始数"多久没成功"
                return True
            # ---- 没抽中（概率是 0 时也一定走这里）：失败奖励一点概率 ----
            ball["yellow_charge_chance"] = min(
                1.0, chance + config.POSITIVE_YELLOW_CHARGE_FAIL_BONUS)
            return False

        def on_charge_ball_arrive(to_ball, from_ball):
            """
            一颗充能球**真正到达终点方块**之后，除"充能一次"以外的接收效果
            （"充能一次"由 charge_ball_hit_once 负责，调用处已经做过了）：

                · 负极方块：获得"充能加成"；如果身上本来就带着加成
                  （= 1.2 秒内第二次收到球）→ 朝最近的敌方方块发射一颗电球；
                · 正极方块：按 POSITIVE_TRIGGER_CHANCE（默认 50%）当场
                  "再生成一轮球"，但**不给发球的那颗正极方块再发黄球**。

            参数：to_ball   —— 接到球的方块
                  from_ball —— 发出这颗球的方块（= 球的 path[0]，一定是正极方块；
                               用它实现"B 不会把新球发回给 A"）
            """
            if is_negative_pole(to_ball):
                # 冰冻规则（"冰冻时暂停"）：充能加成 + 发电球都是**正面效果**，
                # 负极方块被冻住时全部不生效（充能次数上面已经照常 +1 了）。
                if has_status(to_ball, "frozen"):
                    # 作战记录：冻住时不触发加成/电球
                    battle_record_event(
                        "{} 正被冻住：充能加成和电球都不触发".format(to_ball["display_name"]))
                    return
                boost_skill = get_skill(to_ball, "charge_boost")
                if boost_skill is None:
                    return              # 没有充能加成技能：接球只加充能次数
                already_boosted = has_status(to_ball, "charge_boost")
                boost_duration = boost_skill.get(
                    "duration", config.NEGATIVE_BOOST_SECONDS)
                set_status(to_ball, "charge_boost", boost_duration)
                # 作战记录：负极方块的充能加成（技能效果）
                battle_record_event(
                    "{} 获得**充能加成**（{} 秒内速度 +{}、攻击力 +{}）".format(
                        to_ball["display_name"],
                        _br_number(boost_duration),
                        _br_number(config.STATUS_DEFS["charge_boost"]["speed_bonus"]),
                        _br_number(config.STATUS_DEFS["charge_boost"]["attack_bonus"])))
                if already_boosted:
                    # 加成还在的时候又收到一颗球 = 立刻朝最近的敌人放电球
                    fire_electric_ball(to_ball)
            elif is_positive_pole(to_ball):
                # 正极方块收到球：有概率"立刻再生成一轮球"，相当于电顺着导线
                # 又往下传了一站；唯一的限制是不给"发球的那颗正极方块"再发黄球。
                # 冰冻规则（"冰冻时暂停"）：这也是正面效果，冻住时不做、解冻也不补做。
                if has_status(to_ball, "frozen"):
                    return
                produce_skill = get_skill(to_ball, "produce_charge")
                if produce_skill is None:
                    return              # 没有产球技能：接球只加充能次数
                trigger_chance = produce_skill.get(
                    "trigger_chance", config.POSITIVE_TRIGGER_CHANCE)
                if random.random() < trigger_chance:
                    # 注意：这次产出**不记进 pending_growth_checks**——长大分裂只认
                    # "定时产出"（每 CHARGE_BALL_INTERVAL 秒一次）。以前这里也记，
                    # 连锁触发时产量被放大几十倍，正极方块就会疯狂长大分裂
                    #（2026-10-17 实测 53 秒分裂 32 次）。连锁产出只发球，不算长大机会。
                    produce_charge_balls(to_ball, exclude_block=from_ball)

        def heal_positive_group(ball):
            """
            正极方块"充满"（次数攒到上限）时要做的事：让**它所在的整个电集团**里
            **所有正极方块**（含它自己）各恢复 config.POSITIVE_FULL_HEAL（默认 20）点生命，
            不会超过各自的最大生命（满血的不回、也不弹数字）。

            "电集团"只认导线（见 wire_group_members）；集团外的正极方块、
            以及集团里的负极方块都**不**回血。
            回血的绿色数字不用另外写：step_physics 结尾的"自动检测回血"会统一弹出来。
            """
            for member in wire_group_members(ball):
                if not is_positive_pole(member):
                    continue        # 只给正极方块回血（负极方块不在这个效果里）
                heal_amount = get_skill_param(
                    member, "charge_positive", "full_heal",
                    config.POSITIVE_FULL_HEAL)
                if heal_amount <= 0:
                    continue
                if member["hp"] < member["max_hp"]:
                    group_heal_before = member["hp"]
                    member["hp"] = min(member["max_hp"],
                                       member["hp"] + heal_amount)
                    # 作战记录：同一个电集团的正极方块一起回血（写明是谁充满的）
                    battle_record_hp(
                        member, group_heal_before,
                        "{} 充满：同一电集团的正极方块回血 +{}".format(
                            ball["display_name"], _br_number(heal_amount)))

        def trigger_positive_full_heal(ball):
            """
            正极方块"充满效果"的入口（次数攒到上限时调用）。

            冰冻规则（"冰冻时暂停 / 冻结结束后生效"）：这是**正面效果**——
            充满的那个正极方块被冻住时先不回，但也不白费：在
            球["pending_full_count"] 上记一笔，等解冻那一刻由 step_physics 的解冻分支
            补做一次（和负极方块"冻住时充满回血"同一种处理）。
            注意：补做时按"解冻那一刻"的集团成员来算（集团可能已经变了）。
            """
            if not has_skill(ball, "charge_positive"):
                return
            if has_status(ball, "frozen"):
                ball["pending_full_count"] += 1
                return
            heal_positive_group(ball)

        def update_charge_system(dt):
            """
            充能机制的主逻辑（每个物理步调用一次，见 step_physics）：

            1. 生成：正极方块（block_positive）每隔 config.CHARGE_BALL_INTERVAL 秒
               "生成一轮充能球"（具体发几种、发给谁见 produce_charge_balls）：
               沿每条"直接连着负极方块"的导线各发一颗**蓝球**，
               再给每个"连接距离 ≤ POSITIVE_YELLOW_BALL_MAX_DISTANCE"的正极方块
               各发一颗**黄球**（黄球顺着最短路径飞，会穿过中间的方块）。
            2. 飞行：每颗充能球以 config.CHARGE_BALL_SPEED 的速度，沿路径一段一段飞；
               路径/导线中途被删、路上任何方块死亡，球自动消失。
               黄球飞到中间方块时算"穿过"，但**穿过不再充能**（一颗球只有"到达"
               这一次充能；开关是 config.PASS_THROUGH_CHARGE_CHANCE，现在是 0/0）。
            3. 到达终点方块：充能次数 +1；攒满上限时立刻归 0 并触发"充满效果"
               （正极 = 给所在电集团的所有正极方块回血、负极 = 自己回血），另外负极还有充能加成/电球、
               正极还有"按概率再生成一轮"（见 on_charge_ball_arrive）。
            """
            # ---- 0. 正极方块"接收黄球概率"的缓慢恢复 ----
            # 用户要求：如果**一段时间内都没有成功充能**，这个概率就慢慢爬回 1.0。
            # 做法：只要这个正极方块的概率还没回到 1.0，就给它攒"多久没成功"的秒数；
            # 攒够 config.POSITIVE_YELLOW_CHARGE_RECOVER_DELAY 秒之后，
            # 每物理步按 config.POSITIVE_YELLOW_CHARGE_RECOVER_SPEED 往上加（最多到 1.0）。
            # 这个恢复是"被动回血"式的，被冻住时也照样慢慢爬（它不产出任何东西，
            # 只是让这个方块以后更容易接上球）。
            for ball in 小球列表:
                if ball["yellow_charge_chance"] >= 1.0:
                    continue        # 已经是满概率了，没什么可恢复的
                ball["yellow_charge_idle"] += dt
                if ball["yellow_charge_idle"] >= config.POSITIVE_YELLOW_CHARGE_RECOVER_DELAY:
                    ball["yellow_charge_chance"] = min(
                        1.0,
                        ball["yellow_charge_chance"]
                        + config.POSITIVE_YELLOW_CHARGE_RECOVER_SPEED * dt)

            # ---- 0.5 "额外蓝球"的筛选倒计时：收到球 / 有球以它为终点时重置，每步 -dt ----
            # 这两个倒计时只给"额外蓝球"挑目标用（见 pick_indirect_negative_target）：
            #   ① charge_recv_cooldown   = 最近收到充能球之后还剩多少秒
            #   ② charge_target_cooldown = 最近的充能球以它为最终目的地之后还剩多少秒
            # 两个都 > 0 = "最近既收到过、也有球正在/刚飞向它" → 这次跳过它。
            for ball in 小球列表:
                if ball["charge_recv_cooldown"] > 0.0:
                    ball["charge_recv_cooldown"] = max(
                        0.0, ball["charge_recv_cooldown"] - dt)
                if ball["charge_target_cooldown"] > 0.0:
                    ball["charge_target_cooldown"] = max(
                        0.0, ball["charge_target_cooldown"] - dt)

            # ---- 1. 正极方块计时：到时间就"生成一轮充能球" ----
            pending_growth_checks[:] = []   # 本步"定时产出过充能球"的正极方块名单（末尾统一判定）
            for ball in 小球列表:
                # 只有拥有 produce_charge 技能、而且充能上限 > 0 的方块才发球
                produce_skill = get_skill(ball, "produce_charge")
                if produce_skill is None or ball["charge_max"] <= 0:
                    continue
                charge_interval = produce_skill.get(
                    "interval", config.CHARGE_BALL_INTERVAL)
                # 有没有可发球的目标？没有任何目标时倒计时清零：以后重新连上导线时，
                # 要重新等满一个完整间隔才会发出第一颗球。
                if not charge_has_any_target(ball):
                    ball["charge_timer"] = 0.0
                    continue
                # 冰冻规则（"冰冻时暂停"）：正极方块被冻住时，"每隔几秒生成
                # 一颗充能球"是它自己的**主动技能**，倒计时暂停不动——
                # 这里直接跳过（连 += dt 都不做），解冻后从暂停的地方接着数，
                # 不会清零重来。已经在飞的球不受影响，照常飞完。
                if has_status(ball, "frozen"):
                    continue
                ball["charge_timer"] += dt
                if ball["charge_timer"] >= charge_interval:
                    # 攒满一个间隔：倒计时减去一个间隔（多出来的零头保留），
                    # 然后"生成一轮球"（蓝球送给直接连着的负极方块，
                    # 黄球送给连接距离 ≤ 上限的正极方块，见 produce_charge_balls）。
                    ball["charge_timer"] -= charge_interval
                    if produce_charge_balls(ball) > 0:
                        # 这一次"定时产出"要不要掷长大判定：等这一步的循环走完再统一判定，
                        # 因为"长满分裂"会往 小球列表 里加新方块，不能在遍历 小球列表
                        # 的过程中加（会打乱这一步的遍历）。
                        # 注意①：一次产出**不管发了几颗球**都只记一次（掷一次硬币）——
                        # 同时连两条导线一次发两颗球时，也只算一次机会。
                        # 注意②：**只有这里的定时产出才记**。"收到球触发的产出"
                        # 不记（见 on_charge_ball_arrive），否则连锁时长大速度会翻几十倍。
                        pending_growth_checks.append(ball)

            # ---- 1.5 排队的黄球：等够 delay 秒再真的出发（和蓝球错开，不叠在一起） ----
            still_waiting = []
            for item in pending_yellow_balls:
                if item["from_ball"] not in 小球列表:
                    continue        # 发球的方块已经不在场上了：这颗球作废
                # 冰冻规则（"冰冻时暂停"）：发球是正极方块的主动技能，
                # 冻住期间连"还剩几秒出发"都不数，解冻后接着数（和发球倒计时一致）。
                if has_status(item["from_ball"], "frozen"):
                    still_waiting.append(item)
                    continue
                item["delay"] -= dt
                if item["delay"] > 0:
                    still_waiting.append(item)
                    continue
                # 到点了：真的发出去（路径上的导线/方块没了的话会自己失败、这颗球就废了）
                spawn_charge_ball(item["from_ball"], item["path"])
            pending_yellow_balls[:] = still_waiting

            # ---- 2. 充能球飞行：按速度沿路径的每一段推进 ----
            # 一颗球可能有好几段（黄球送给"连接距离 ≤3 的正极方块"时要穿过中间方块）：
            # 飞完当前这一段就先"穿过"这一段的终点方块，再接着飞下一段，
            # 直到最后一段飞完，才算"到达"终点方块、触发正常功能。
            surviving_balls = []   # 这一步结束后还留在场上的球（到达的球不加进来 = 消失）
            for cb in charge_ball_list:
                path = cb["path"]
                ropes = cb["ropes"]
                # 路径上的方块或导线少了任何一个 → 这颗球作废
                broken = False
                for ball in path:
                    if ball not in 小球列表:
                        broken = True
                        break
                if not broken:
                    for rope in ropes:
                        if rope not in rope_list:
                            broken = True
                            break
                if broken:
                    # 作战记录：球飞到一半路径没了（方块死亡/导线断开），球消失
                    battle_record_event("{} 发出的充能球因为路径上的方块或导线没了而消失".format(
                        cb.get("owner_name", "正极方块")))
                    continue
                hop = cb["hop"]
                from_ball = path[hop]           # 这一段的起点
                to_ball = path[hop + 1]         # 这一段的终点（可能只是"被穿过"的方块）
                # 起点、终点的中心坐标（和画导线、画球用的是同一套坐标）
                from_cx = from_ball["x"] + from_ball["hitbox_width"] / 2.0
                from_cy = from_ball["y"] + from_ball["hitbox_height"] / 2.0
                to_cx = to_ball["x"] + to_ball["hitbox_width"] / 2.0
                to_cy = to_ball["y"] + to_ball["hitbox_height"] / 2.0
                dist = math.hypot(to_cx - from_cx, to_cy - from_cy)
                if dist < 0.001:
                    cb["progress"] = 1.0    # 两端几乎重叠：直接算走到这一段末尾
                else:
                    # 沿导线前进的距离 = 速度 × dt，换算成 0~1 的进度；
                    # 导线被拉长时进度走得慢一些，球在画面上的速度保持不变。
                    cb["progress"] += config.CHARGE_BALL_SPEED * dt / dist
                if cb["progress"] < 1.0:
                    surviving_balls.append(cb)
                    continue
                # ---- 走到了这一段的末尾 ----
                if hop + 1 < len(ropes):
                    # 后面还有路：球只是"穿过"了 to_ball 这个中间方块。
                    # 【当前规则】穿过**不再**给这个方块充能：一颗充能球只有
                    # "真正到达终点"这一次充能（用户 2026-10-17 的要求）。
                    # 理由：终点方块本来就会收到这颗球的充能，路上"穿过"再白给一次，
                    # 等于让同一个方块被反复充能——实测那一下每秒白送给负极十几次充能。
                    # 开关在 config.PASS_THROUGH_CHARGE_CHANCE（现在是 0/0，代码逻辑
                    # 还留着，把两个数字改回 0.15 / 0.05 就恢复）。
                    # 恢复时仍然遵守老规则：**一颗球最多只能这样成功一次**
                    #（见 cb["pass_charge_used"]）。
                    # 2026-10-18：每颗球可以带自己的概率表（"额外蓝球"带的是
                    # config.INDIRECT_BALL_PASS_CHARGE_CHANCE），没带就用全局那份。
                    if not cb["pass_charge_used"]:
                        pass_table = (cb.get("pass_charge_chances")
                                      or config.PASS_THROUGH_CHARGE_CHANCE)
                        pass_chance = pass_table.get(to_ball["id"], 0.0)
                        if pass_chance > 0 and random.random() < pass_chance:
                            cb["pass_charge_used"] = True
                            charge_ball_hit_once(to_ball)
                            # 作战记录：充能球穿过中间方块，按概率把它充能一次
                            battle_record_event(
                                "充能球穿过 {}：{} 被充能一次（当前 {}/{}）".format(
                                    to_ball["display_name"], to_ball["display_name"],
                                    to_ball["charge_count"], to_ball["charge_max"]))
                    cb["hop"] += 1
                    cb["progress"] = 0.0
                    surviving_balls.append(cb)
                    continue
                # ---- 最后一段飞完：真的到达终点方块，触发正常的接收功能 ----
                # 这一次"充能"：负极方块照旧必定充上；**正极方块收到的是黄球**，
                # 要按它自己身上那份概率抽一次（见 try_positive_yellow_charge，
                # 抽中一次之后它以后就更难充上，概率会一次次往下掉）。
                if is_positive_pole(to_ball):
                    charged = try_positive_yellow_charge(to_ball)
                else:
                    charge_ball_hit_once(to_ball)
                    charged = True
                if charged:
                    # 作战记录：充能球到达（物品消失 + 接收方被充能一次）
                    battle_record_event(
                        "充能球到达 {}：{} 被充能一次（当前 {}/{}），球消失".format(
                            to_ball["display_name"], to_ball["display_name"],
                            to_ball["charge_count"], to_ball["charge_max"]))
                else:
                    # 作战记录：没充上（把当前概率也记下来，方便对照）
                    battle_record_event(
                        "充能球到达 {}：这次没充上（它接收黄球的概率已降到 {:.0f}%），球消失".format(
                            to_ball["display_name"],
                            to_ball["yellow_charge_chance"] * 100))
                on_charge_ball_arrive(to_ball, cb["from_ball"])
                continue    # 到达的球消失（不再加进 surviving_balls）
            charge_ball_list[:] = surviving_balls

            # ---- 3. 这一步"定时产出过充能球"的正极方块，统一掷"长大"判定 ----
            # 放在整个函数的最后：因为"长满分裂"会往 小球列表 里加新方块，
            # 不能在遍历 小球列表（第 1 段）或遍历充能球（第 2 段）的过程中加。
            # 只有第 1 段的"定时产出"会记进 pending_growth_checks；
            # "收到球触发的产出"（on_charge_ball_arrive）**不记**，见那里的说明。
            for ball in pending_growth_checks:
                try_positive_growth(ball)
            pending_growth_checks[:] = []

        def apply_team_value(ball, team_value):
            """
            把一个方块直接设成某个"阵营值"，并同步更新它的队伍边框。
            这是"只改这一个方块"的低层函数，不做任何同步——把阵营同步给
            整条导线链由 sync_team_along_wires 负责。

            team_value 可能是三种东西：
                "A"/"B"/"C"/"D"                    → 正常队伍，画队伍色边框；
                "电极A电极阵营#123"（隐藏电极阵营） → 不画边框（隐藏阵营不显示边框）；
                None                                → 没有阵营，不画边框。
            """
            old_team = ball["team"]
            if old_team == team_value:
                return          # 阵营没变：不用重做边框，也不用再写一条 T 行
            ball["team"] = team_value
            if team_value in config.TEAM_COLORS:
                ball["team_ring"] = make_team_ring(ball, superscale)
            else:
                # 隐藏电极阵营和"没阵营"都不画队伍边框
                ball["team_ring"] = None
            # AI 日志：T 行 = 队伍变化（编队、离队、导线同步、隐藏电极阵营都走这里）。
            # 放在这个"唯一真正改阵营"的地方写，编队/离队/同步/重置就都不会漏
            #（以前只写在人类可读日志里，AI 日志的 T 行实战中一条都没有，见检查报告 H2）。
            ai_log("T", ball.get("log_id", 0), ai_log_team_code(team_value))

        def wire_connected_group(start_ball):
            """
            找出和 start_ball 用"导线"连成一串的所有方块（含它自己）：
            直接连着的、隔着一个方块间接连着的、再隔一个的……全都算，
            但一路上必须都是"导线"（ROPE_DEFS 里 id = "wire" 的绳子）。
            普通绳子（默认绳子0/1）不算——它们只管拉拽位移，不参与阵营同步。

            参数：start_ball —— 从哪个方块开始找
            返回：列表，第一个元素就是 start_ball 自己。
            """
            group = [start_ball]
            visited = {id(start_ball)}   # 方块是字典不能放进集合，统一用 id(球) 当编号
            queue = [start_ball]
            while queue:
                current = queue.pop(0)
                for rope in rope_list:
                    if rope["id"] != "wire":
                        continue        # 不是导线：跳过（阵营同步只认导线）
                    if rope["ball_a"] is current:
                        neighbor = rope["ball_b"]
                    elif rope["ball_b"] is current:
                        neighbor = rope["ball_a"]
                    else:
                        continue        # 这条导线不挨着 current
                    if id(neighbor) in visited or neighbor not in 小球列表:
                        continue        # 已经数过了 / 已经不在场上了
                    visited.add(id(neighbor))
                    group.append(neighbor)
                    queue.append(neighbor)
            return group

        def sync_team_along_wires(source_ball):
            """
            导线新特性②：把 source_ball 当前的阵营同步给它所在的**整条导线链**
            （用导线直接连接 + 用导线间接连接的所有方块），让整条链阵营一致。

            什么时候调用：
                · 任何一个方块的阵营发生变化时（按 A/B/C/D 编队、按 Q 离队等，
                  统一在 set_ball_team 的末尾调用）；
                · 新建一条导线、把"有阵营的方块"和"没阵营的方块"连起来时
                  （见 create_rope，那时整条链要一起统一成先点方块的阵营）。

            注意：链上每个方块都是"直接被设成目标阵营"，所以不存在
            A 同步给 B、B 又同步回 A 的死循环。
            """
            target_team = source_ball["team"]
            for ball in wire_connected_group(source_ball):
                if ball["team"] == target_team:
                    continue    # 已经是这个阵营了，不用动
                apply_team_value(ball, target_team)

        def set_ball_team(ball, team):
            """
            把一个方块设置成指定队伍，并让它所在的整条导线链一起同步
            （导线新特性②：链上任意一个方块的阵营变了，全链一起变）。

            team = "A"/"B"/"C"/"D"：正常队伍，显示队伍边框；
            team = None：如果是电极正/负极方块，就回到它自己的隐藏阵营
            （"xx电极阵营"）；普通方块则变成无队伍。
            """
            if team in config.TEAM_COLORS:
                apply_team_value(ball, team)
            elif team is None and ball.get("electrode_faction"):
                apply_team_value(ball, ball["electrode_faction"])
            else:
                apply_team_value(ball, None)
            # 阵营变了 → 把新阵营同步给所有"用导线直接/间接相连"的方块
            sync_team_along_wires(ball)

        def apply_team_to_electrode_pair(ball, team):
            """
            编队/离队时，让同一个电极生成的正极和负极方块一起变队。
            team = "A"/"B"/"C"/"D"：一起加入这个正常队伍；
            team = None：一起离开正常队伍，回到各自的隐藏电极阵营。
            """
            set_ball_team(ball, team)
            partner = ball.get("electrode_partner")
            if partner is not None:
                set_ball_team(partner, team)

        def faction_display_name(team):
            """
            把队伍 id 转成胜利文字里显示的名字。
            正常 A/B/C/D 显示成"A队"；隐藏电极阵营显示可读阵营名
            （例如"电极A电极阵营"），不会把内部唯一 id（带#号）显示出来。
            """
            if team in config.TEAM_COLORS:
                return "{}队".format(team)
            # 电极隐藏阵营胜利时只显示“电极方块原名”，例如“电极A胜利了！”，
            # 避免“电极A电极阵营胜利了！”太长、超出窗口。
            for ball in 小球列表:
                if ball["team"] == team:
                    if ball.get("electrode_parent_name"):
                        return ball["electrode_parent_name"]
                    if ball.get("electrode_faction_name"):
                        return ball["electrode_faction_name"]
            # 兜底：带着这个隐藏阵营的方块都不在场上了（比如只有"被导线同步进来"
            # 的普通方块还活着），就从阵营 id 里还原可读名字：
            # "电极A电极阵营#12345" → 去掉 # 编号、再去掉"电极阵营"后缀 → "电极A"。
            # 这样胜利文字不会出现带 # 号的内部编号、也不会太长。
            readable = str(team).split("#")[0]
            suffix = config.ELECTRODE_FACTION_SUFFIX
            if suffix and readable.endswith(suffix):
                readable = readable[:-len(suffix)]
            return readable

        def connect_electrode_wires():
            """
            给所有电极正/负极方块之间自动连上“导线”绳子。
            只处理还在场上的成对极方块；如果两人之间已经有导线就不重复创建。
            """
            for ball in 小球列表:
                partner = ball.get("electrode_partner")
                if partner is None:
                    continue
                if not any(p is partner for p in 小球列表):
                    continue
                already = False
                for rope in rope_list:
                    if ((rope["ball_a"] is ball and rope["ball_b"] is partner)
                            or (rope["ball_a"] is partner and rope["ball_b"] is ball)):
                        already = True
                        break
                if not already:
                    create_rope("wire", ball, partner)

        def setup_initial_ropes_and_teams():
            """
            按初始阵容设置队伍，并按 rope_setup 创建初始绳子。
            重置游戏时也调用它，让绳子/队伍回到开局状态。
            """
            rope_list[:] = []
            for ball in 小球列表:
                # 绳子全部清空了，连接距离地图也先清空（下面 create_rope 会重算）
                ball["connection_distances"] = {}
                ball["wire_distances"] = {}
                # 先按 initial_team_map 查这个方块自己的名字；
                # 电极正/负极方块还能用"电极方块原名"查（例如 initial_team_map 里写"电极A"）。
                team = initial_team_map.get(ball["display_name"])
                if team is None and ball.get("electrode_parent_name") is not None:
                    team = initial_team_map.get(ball["electrode_parent_name"])
                if team:
                    set_ball_team(ball, team)
                else:
                    set_ball_team(ball, None)
            # 电极正/负极必须始终成对同阵营：如果初始名单里把一对拆成了不同队伍，
            # 这里强制同步——任一方有正常队伍就一起加入，否则一起回隐藏电极阵营。
            for ball in 小球列表:
                partner = ball.get("electrode_partner")
                if partner is None:
                    continue
                if not any(p is partner for p in 小球列表):
                    continue
                if ball["team"] == partner["team"]:
                    continue
                normal_team = None
                if ball["team"] in config.TEAM_COLORS:
                    normal_team = ball["team"]
                elif partner["team"] in config.TEAM_COLORS:
                    normal_team = partner["team"]
                if normal_team is not None:
                    set_ball_team(ball, normal_team)
                    set_ball_team(partner, normal_team)
                else:
                    set_ball_team(ball, None)
                    set_ball_team(partner, None)
            for rope_id, name_a, name_b in rope_setup:
                a = find_ball_by_display_name(name_a)
                b = find_ball_by_display_name(name_b)
                if a is not None and b is not None and a is not b:
                    create_rope(rope_id, a, b)
            # 电极方块生成的正/负极，自动用“导线”绳子连起来。
            connect_electrode_wires()
            # 统一重算一次连接距离（create_rope 内部也会重算，这里兜底保证干净）。
            update_connection_distances()

        # ---------- 第八点六步：准备"鼠标拖动"用的辅助函数 ----------
        # 还没点"开始游戏"时，可以用鼠标按住方块，把它拖到喜欢的位置。
        # 拖动时方块不能穿墙、也不能穿进别的碰撞箱：撞上就停在紧贴的位置。

        def 找到被点中的球(位置):
            """
            找出鼠标正点着哪个方块。
            位置 = 鼠标坐标 (x, y)；返回被点中的方块，没点中就返回 None。
            判定方法：鼠标坐标落在这个方块碰撞箱（外接正方形）里就算点中。
            """
            for 球 in 小球列表:
                # 判断鼠标坐标是否在碰撞箱范围内（left ≤ x ≤ right 且 top ≤ y ≤ bottom）
                if (球["x"] <= 位置[0] <= 球["x"] + 球["hitbox_width"] and
                        球["y"] <= 位置[1] <= 球["y"] + 球["hitbox_height"]):
                    return 球   # 点中了这个方块
            return None  # 一个都没点中

        def 把拖动的球推出(被拖动球, 其他球):
            """
            如果 被拖动方块 撞进了 其他球 的碰撞箱，就把 被拖动方块 推到外面，
            推到刚好紧贴、一点不重叠为止（只动被拖动的球，其他球原地不动）。
            没撞上就什么都不做。
            """
            # 双方碰撞箱都是正方形：看 x、y 方向各叠进去多少，
            # 沿叠得浅的方向把被拖动的球推到紧贴的位置（和战斗碰撞一样的道理）。
            if 被拖动球["hitbox_type"] == "square" and 其他球["hitbox_type"] == "square":
                a_left = 被拖动球["x"]
                a_right = 被拖动球["x"] + 被拖动球["hitbox_width"]
                a_top = 被拖动球["y"]
                a_bottom = 被拖动球["y"] + 被拖动球["hitbox_height"]
                b_left = 其他球["x"]
                b_right = 其他球["x"] + 其他球["hitbox_width"]
                b_top = 其他球["y"]
                b_bottom = 其他球["y"] + 其他球["hitbox_height"]
                重叠x = min(a_right, b_right) - max(a_left, b_left)
                重叠y = min(a_bottom, b_bottom) - max(a_top, b_top)
                if 重叠x <= 0 or 重叠y <= 0:
                    return  # 有一个方向没叠上 = 没碰到，不用推
                if 重叠x < 重叠y:
                    # x 方向叠得浅：左右推开（被拖动的球在哪边，就推到另一边紧贴）
                    if a_left < b_left:
                        被拖动球["x"] = b_left - 被拖动球["hitbox_width"]
                    else:
                        被拖动球["x"] = b_right
                else:
                    # y 方向叠得浅：上下推开（同上）
                    if a_top < b_top:
                        被拖动球["y"] = b_top - 被拖动球["hitbox_height"]
                    else:
                        被拖动球["y"] = b_bottom
            else:
                # 至少有一方是圆形碰撞箱：按"圆心连线方向"推开，
                # 让两个方块刚好相切（像两个圆挨在一起，不重叠）。
                ax = 被拖动球["x"] + 被拖动球["hitbox_width"] / 2
                ay = 被拖动球["y"] + 被拖动球["hitbox_height"] / 2
                bx = 其他球["x"] + 其他球["hitbox_width"] / 2
                by = 其他球["y"] + 其他球["hitbox_height"] / 2
                a_radius = 被拖动球["hitbox_width"] / 2
                b_radius = 其他球["hitbox_width"] / 2
                dx = ax - bx
                dy = ay - by
                dist = (dx * dx + dy * dy) ** 0.5
                最小距离 = a_radius + b_radius
                if dist >= 最小距离 or dist == 0:
                    return  # 没碰到（或两个圆心完全重合，无法判断方向），不用推
                推出去 = 最小距离 - dist
                方向x = dx / dist  # 从其他球圆心指向被拖动方块圆心的方向
                方向y = dy / dist
                被拖动球["x"] += 方向x * 推出去
                被拖动球["y"] += 方向y * 推出去

        def 夹回墙内(球):
            """
            把方块夹回白色平台范围内：四周黑色边框就是墙，
            方块不能压进墙里，碰到墙就停在紧贴墙内侧的位置。
            """
            if 球["x"] < 活动范围.left:  # 太靠左：贴住左墙内侧
                球["x"] = 活动范围.left
            elif 球["x"] + 球["hitbox_width"] > 活动范围.right:  # 太靠右：贴住右墙内侧
                球["x"] = 活动范围.right - 球["hitbox_width"]
            if 球["y"] < 活动范围.top:  # 太靠上：贴住上墙内侧
                球["y"] = 活动范围.top
            elif 球["y"] + 球["hitbox_height"] > 活动范围.bottom:  # 太靠下：贴住下墙内侧
                球["y"] = 活动范围.bottom - 球["hitbox_height"]

        def 拖动小球(球, dt, 自由模式=False):
            """
            让被按住的方块朝鼠标方向移动（中心慢慢移向鼠标）。
            途中撞到墙壁或别的碰撞箱时不会穿模：
            被顶住后，方块会顺着阻挡物的边缘一小段一小段地朝侧边滑过去。
            dt = 这一帧真实经过了多久（秒），用来保证移动速度恒定。

            自由模式 = True（图鉴编辑器里拖动战场方块时用）：方块暂时
            "没有碰撞箱"——不受墙壁阻挡、也不顶开别的方块，直接跟着鼠标走，
            可以一路穿过战场拖进面板（这就是"长按选中方块时删除碰撞箱"）。
            """
            # 读取鼠标现在的坐标（窗口缩小显示，先换算回逻辑坐标）
            鼠标x, 鼠标y = 逻辑鼠标位置()
            # 算"方块中心 → 鼠标"的方向和距离（方块中心 = 碰撞箱外接正方形的中心）
            中心x = 球["x"] + 球["hitbox_width"] / 2
            中心y = 球["y"] + 球["hitbox_height"] / 2
            dx = 鼠标x - 中心x
            dy = 鼠标y - 中心y
            距离 = (dx * dx + dy * dy) ** 0.5
            if 距离 < 0.5:
                return  # 中心已经贴住鼠标了，不用再动

            # 这一帧总共走多远（速度 × 时间），如果鼠标很近就只走到鼠标那里
            总步长 = min(config.DRAG_SPEED * dt, 距离)

            # 自由模式：不做任何碰撞判定、不受墙壁限制，直接朝鼠标移动
            if 自由模式:
                球["x"] += dx / 距离 * 总步长
                球["y"] += dy / 距离 * 总步长
                # 自由模式只放宽"上下"（为了能拖进下方面板），左右仍然夹在战斗场景里：
                # 右边新增了侧边栏，如果让方块跟着鼠标跑过去，松手后会留在侧边栏上
                # （既不在战场上、又还在参战名单里），所以横向必须夹回墙内。
                球["x"] = min(max(球["x"], 活动范围.left),
                              max(活动范围.left,
                                  活动范围.right - 球["hitbox_width"]))
                return

            # 把这一步拆成几个小碎步走：每走一小步就做一次"推开 + 夹回"。
            # 这样撞上东西时，方块会被一点点顶回来，同时把没被顶住的方向
            # 保留下来，看起来就是"沿着阻挡物的边缘缓缓滑过去"。
            微步数 = 4
            for _ in range(微步数):
                # 朝鼠标方向走一小步（方向 × 每小步的距离）
                球["x"] += dx / 距离 * 总步长 / 微步数
                球["y"] += dy / 距离 * 总步长 / 微步数
                # 撞上别的碰撞箱：推出去（不能穿模）。
                # 交替做两轮"推方块 + 夹墙"，防止推开别的方块时反而被挤出墙外。
                for _ in range(2):
                    for 其他球 in 小球列表:
                        if 其他球 is not 球:
                            把拖动的球推出(球, 其他球)
                    夹回墙内(球)

        # ---------- 第八点七步：准备"图鉴编辑器"用的辅助函数 ----------

        def build_palette_tiles():
            """
            进入图鉴编辑器时调用：把 config.py 小球图鉴里的每一种方块
            自动排进面板里（从"返回"按钮的下面那一行开始，从左到右、从上到下，
            方块之间留固定空隙 config.EDITOR_TILE_GAP）。

            每个方块占一个"槽位"：槽位的大小统一 = config.EDITOR_TILE_MAX_SIZE
            （左上角按网格对齐，所以列与列整整齐齐）；方块贴图显示在槽位里，
            大小 = 自己的真实大小（边长超过最大边长的缩到最大边长），
            不超过槽位的按原大小放、在槽位里居中。

            返回的列表里每项是一个字典：
                "id"      —— 图鉴里的英文 id（也是新方块的名字）
                "数据"    —— 图鉴里的全部属性（生成新方块时直接用）
                "texture" —— 已缩放到方块本身大小的贴图（画布像素）
                "draw_x" / "draw_y" —— 贴图画在槽位里的偏移（居中用，画布像素）
                "tile_px" —— 方块贴图的显示边长（窗口像素）
                "slot_px" —— 槽位边长（窗口像素）
                "rect"    —— 槽位的窗口坐标矩形（鼠标点按判定用）

            面板里的图鉴方块只是"贴图"：不是真正的方块，没有碰撞箱，
            不碰撞、不掉血、不触发技能。
            """
            tiles = []
            gap = config.EDITOR_TILE_GAP
            grid_left = config.EDITOR_GRID_LEFT_MARGIN
            # 第一行从"返回"按钮的下面开始（按钮底部 + 一个固定空隙）
            grid_top = (battle_height + config.EDITOR_BACK_BUTTON_MARGIN
                        + config.EDITOR_BACK_BUTTON_HEIGHT + gap)
            # ---- 按面板高度自动适配格子大小 ----
            # 面板只有 panel_height 高：格子太大、方块太多时会排到窗口外面，
            # 那些方块既看不见也拖不进战场（以前固定 90 像素、最多只放得下 2 行）。
            # 现在先按 config 的最大边长排，排不下就一点一点缩小格子，
            # 直到所有图鉴方块都能完整落在面板里（最小缩到 40 像素）。
            # 检查报告 M14。
            available_bottom = (battle_height + panel_height - 34)  # 底部留一条提示文字的位置
            tile_count = max(1, len(config.小球图鉴))
            slot_px = config.EDITOR_TILE_MAX_SIZE   # 槽位统一边长（会按需要自动缩小）
            min_slot_px = 40
            while slot_px > min_slot_px:
                cell_try = slot_px + gap
                cols_try = max(1, int((battle_width - grid_left + gap) // cell_try))
                rows_try = (tile_count + cols_try - 1) // cols_try
                if grid_top + rows_try * cell_try <= available_bottom:
                    break                       # 这个大小能全部放下
                slot_px -= 2
            slot_px = max(min_slot_px, slot_px)
            cell = slot_px + gap        # 一个槽位占的总宽度 = 槽位 + 固定空隙
            col = 0
            row = 0
            for bid, data in config.小球图鉴.items():
                # 碰撞箱外接正方形的边长（贴图真实大小）
                if data["hitbox_type"] == "square":
                    tile_px = data["size"]
                else:
                    tile_px = data["size"] * 2
                # 大块（比如靶子 250）缩到"槽位边长"以内，否则放不进格子
                tile_px = int(min(tile_px, slot_px))
                # 贴图缩放到方块本身大小（× superscale 是画布像素；取整保证像素级对齐）
                tile_texture_px = int(round(tile_px * superscale))
                texture = pygame.transform.smoothscale(
                    pygame.image.load(os.path.join(贴图文件夹, data["texture"])),
                    (tile_texture_px, tile_texture_px))
                # 槽位：统一的网格位置（列起点固定，整整齐齐）
                slot_rect = pygame.Rect(
                    grid_left + col * cell, grid_top + row * cell,
                    slot_px, slot_px)
                # 方块贴图在槽位里居中：画布偏移量
                draw_x = slot_rect.x * superscale + (slot_px * superscale
                                                     - texture.get_width()) // 2
                draw_y = slot_rect.y * superscale + (slot_px * superscale
                                                     - texture.get_height()) // 2
                tiles.append({
                    "id": bid, "数据": data,
                    "texture": texture, "tile_px": tile_px, "slot_px": slot_px,
                    "draw_x": draw_x, "draw_y": draw_y, "rect": slot_rect,
                })
                # 这一行排不下就换到下一行（最右边留一点空隙）
                if grid_left + (col + 1) * cell + gap > battle_width:
                    col = 0
                    row += 1
                else:
                    col += 1
            return tiles

        def find_palette_tile(pos):
            """
            找出鼠标正点着哪个图鉴格子（编辑器里用）。
            位置 = 鼠标坐标 (x, y)；返回格子的字典，没点中就返回 None。
            """
            for tile in palette_tiles:
                if tile["rect"].collidepoint(pos):
                    return tile
            return None

        def build_rope_palette():
            """
            进入绳子选择界面时调用：把 config.ROPE_DEFS 里的每一种绳子
            自动排进面板里（从"返回"按钮的下面一行开始，像方块图鉴一样）。
            每个绳子占一个槽位，槽位里显示绳子贴图和显示名字。
            """
            tiles = []
            gap = config.ROPE_TILE_GAP
            grid_left = config.ROPE_GRID_LEFT_MARGIN
            slot_px = config.ROPE_TILE_MAX_SIZE
            grid_top = (battle_height + config.EDITOR_BACK_BUTTON_MARGIN
                        + config.EDITOR_BACK_BUTTON_HEIGHT + gap)
            cell = slot_px + gap
            col = 0
            row = 0
            for rope_id, rope_def in config.ROPE_DEFS.items():
                # 懒加载绳子贴图（和 create_rope 用同一个缓存）。
                if rope_def["texture"] not in rope_texture_cache:
                    rope_texture_cache[rope_def["texture"]] = pygame.image.load(
                        os.path.join(贴图文件夹, rope_def["texture"])).convert_alpha()
                raw = rope_texture_cache[rope_def["texture"]]
                # 绳子贴图通常是横线：宽度撑满槽位，高度按原图比例缩放。
                display_w = max(2, int(round(slot_px * superscale)))
                display_h = max(4, int(round(
                    raw.get_height() / max(1, raw.get_width()) * slot_px * superscale)))
                texture = pygame.transform.smoothscale(raw, (display_w, display_h))
                slot_rect = pygame.Rect(
                    grid_left + col * cell, grid_top + row * cell,
                    slot_px, slot_px)
                draw_x = slot_rect.x * superscale + (slot_px * superscale
                                                     - texture.get_width()) // 2
                draw_y = slot_rect.y * superscale + (slot_px * superscale
                                                     - texture.get_height()) // 2
                tiles.append({
                    "id": rope_id,
                    "display_name": rope_def["display_name"],
                    "texture": texture,
                    "slot_px": slot_px,
                    "draw_x": draw_x,
                    "draw_y": draw_y,
                    "rect": slot_rect,
                })
                # 这一行排不下就换到下一行（和方块图鉴编辑器一致）。
                if grid_left + (col + 1) * cell + gap > battle_width:
                    col = 0
                    row += 1
                else:
                    col += 1
            return tiles

        def find_rope_palette_tile(pos):
            """
            找出鼠标正点着哪个绳子格子（绳子选择界面里用）。
            位置 = 鼠标坐标 (x, y)；返回格子的字典，没点中就返回 None。
            """
            for tile in rope_palette:
                if tile["rect"].collidepoint(pos):
                    return tile
            return None

        def rope_teams_compatible(ball_a, ball_b):
            """
            判断两个方块能不能用绳子连起来（阵营规则）。
            规则：
                · 只要有一方没有阵营（球["team"] 是 None，例如靶子 bazi）
                  → 可以连（无阵营方块不受阵营限制，能和任何方块连绳子）；
                · 两边都有阵营且相同（都是 A，或者都是同一组电极的隐藏阵营）
                  → 可以连；
                · 两边都有阵营但不同（A 和 B、A 和另一组电极阵营等）
                  → 不能连，界面上提示"只能连接相同阵营的方块"。
            参数：要连接的两个方块；返回 True = 可以连，False = 阵营不同不能连。
            """
            team_a = ball_a["team"]
            team_b = ball_b["team"]
            if team_a is None or team_b is None:
                return True     # 有一方没阵营：视作可以和任何方块连接
            return team_a == team_b

        def has_same_rope_between(rope_id, ball_a, ball_b):
            """
            判断两个方块之间是否已经存在同一种绳子。
            用于连接状态下阻止重复添加同一种绳子。
            """
            for rope in rope_list:
                if rope["id"] != rope_id:
                    continue
                if ((rope["ball_a"] is ball_a and rope["ball_b"] is ball_b)
                        or (rope["ball_a"] is ball_b and rope["ball_b"] is ball_a)):
                    return True
            return False

        def spawn_from_template(template, mouse_x, mouse_y):
            """
            把图鉴里拖出来的方块，在鼠标落点生成一个同属性的全新方块。
            新方块按"中心对准鼠标"摆放（位置会自动夹回墙内）。
            """
            数据 = template["数据"]
            if 数据["hitbox_type"] == "square":
                hitbox_side = 数据["size"]
            else:
                hitbox_side = 数据["size"] * 2
            创建球(template["id"], mouse_x - hitbox_side / 2.0,
                   mouse_y - hitbox_side / 2.0, template["id"])
            # 从图鉴拖“电极方块”进战场时，会生成一对正/负极，
            # 这里马上用“导线”把它们连起来。
            if has_skill(template["id"], "spawn_electrode"):
                connect_electrode_wires()

        def retire_ball(ball):
            """
            把战场上的某个方块收走（图鉴编辑器里拖进面板那一刻调用）：
            从所有列表里删掉它（参战名单、碰撞状态、贴墙状态、伤害/回血数字）。
            """
            nonlocal 显示坐标的球, first_rope_ball, rope_warning_text, \
                rope_warning_ball, rope_warning_timer
            if 显示坐标的球 is ball:
                显示坐标的球 = None
            if first_rope_ball is ball:
                first_rope_ball = None
            if rope_warning_ball is ball:
                rope_warning_text = None
                rope_warning_ball = None
                rope_warning_timer = 0.0
            # 如果收走的是电极正/负极方块，把另一方的“伴侣”指向清掉，
            # 避免以后给剩下的那个极方块编队时再去改一个已经不在场上的方块。
            partner = ball.get("electrode_partner")
            if partner is not None:
                partner["electrode_partner"] = None
            小球列表[:] = [b for b in 小球列表 if b is not ball]
            remove_ropes_with_ball(ball)
            # 有电极方块被回收掉了 → 重新查一次"阵营增幅"的触发
            update_pole_milestones()
            for key in list(碰撞状态):
                if id(ball) in key:
                    del 碰撞状态[key]
            wall_touch_state.pop(id(ball), None)
            伤害数字列表[:] = [d for d in 伤害数字列表 if d["ball"] is not ball]
            回血数字列表[:] = [d for d in 回血数字列表 if d["ball"] is not ball]
            # 运行日志：这一个方块是被"回收"掉的（不是被打死的），记下来好和战死区分开
            log("回收方块：{} 被拖进面板、从战场上消失".format(ball["display_name"]), "操作")
            # AI 日志：R 行 = 方块被回收（生命 > 0，所以后面的对比不会把它记成 K）
            ai_log("R", ball.get("log_id", 0))

        def handle_drag_release(鼠标位置=None):
            """
            松开鼠标左键时统一处理"拖动结束"（鼠标松开事件和保险检查都调它）：
            · 没在编辑器里 / 没拖任何东西 → 只是结束普通摆放拖动；
            · 编辑器里拖着"图鉴方块"松手：
                松手在战场里 → 在鼠标落点生成一个同属性的新方块；
                松手还在面板里 → 不生成（拿起来又放下，什么也不发生）；
            · 编辑器里拖着"战场方块"松手：
                松手在面板里 → 这个方块从战场上消失（被"回收"掉）；
                松手在战场里 → 停在松手位置（重新摆放）。
            鼠标位置：松开那一刻的坐标；不传就用 pygame 当前的鼠标位置
            （保险检查调用时没有事件可用，就用当前位置）。
            """
            nonlocal 被拖动的球, drag_template
            鼠标x, 鼠标y = (鼠标位置 if 鼠标位置 is not None
                         else 逻辑鼠标位置())
            if editor_mode and drag_template is not None:
                # 落点在战斗场景里才生成新方块；点进右侧侧边栏不算（松手什么都不发生）。
                if 鼠标y < battle_height and 鼠标x < battle_width:
                    log("从图鉴拖出新方块「{}」，落点 ({:.0f}, {:.0f})".format(
                        drag_template["id"], 鼠标x, 鼠标y), "操作")
                    # AI 日志：E 行 SPAWN = 从图鉴拖出新方块（紧跟一条 B 行说明它是谁）
                    ai_log("E", "SPAWN", drag_template["id"],
                           "{:.0f}".format(鼠标x), "{:.0f}".format(鼠标y))
                    spawn_from_template(drag_template, 鼠标x, 鼠标y)
                drag_template = None        # 不管生成没生成，拖动都结束
            elif 被拖动的球 is not None and editor_mode:
                if 鼠标y >= battle_height:
                    retire_ball(被拖动的球)  # 拖进面板 = 从场上回收
                被拖动的球 = None
            else:
                # 普通拖动：松手就停。日志里记下最终位置（方便把坐标抄进 config.py 的参战名单）
                if 被拖动的球 is not None:
                    log("拖动结束：{} 停在 ({:.0f}, {:.0f})".format(
                        被拖动的球["display_name"],
                        被拖动的球["x"], 被拖动的球["y"]), "操作")
                    # AI 日志：E 行 DROP = 松开鼠标、方块停在这个坐标
                    ai_log("E", "DROP", 被拖动的球.get("log_id", 0),
                           "{:.0f}".format(被拖动的球["x"]),
                           "{:.0f}".format(被拖动的球["y"]))
                被拖动的球 = None           # 普通拖动：松手就停

        def reset_game(spawn_roster=True):
            """
            点面板"重置"按钮时执行：整局回到"刚打开游戏"的状态，窗口不关闭。
            具体做这些事：
                1. 按参战名单重新创建全部方块（回到初始位置、初始属性，
                   谁的队伍、状态、升级全部作废——新的方块字典是全新的一份）；
                2. 战场遗留物全部清空：地面火焰区、伤害/回血数字、
                   碰撞记录、贴墙记录、物理攒下的时间；
                3. 所有"局"状态复位：未开始、未暂停、计时器归零、
                   没有结局倒计时、没有胜利/平局文字；
                4. 退出图鉴编辑器、结束一切拖动（拖到一半的方块也放下）。

            参数：spawn_roster —— True（默认）= 按参战名单重建普通阵容；
                                     False = 只清空战场，不创建任何方块和绳子
                                     （赌斗场每场开始前用它清场，再自己生成随机阵容）。
            """
            # 修改这些 main() 里的状态变量，必须用 nonlocal 声明
            #（它们都是 main() 的局部变量，嵌套函数里直接赋值默认是"新建一个"）。
            nonlocal 已开始, paused, battle_timer, victory_side, victory_countdown, \
                game_ended, victory_text_image, editor_mode, drag_template, \
                被拖动的球, 显示坐标的球, accum_time, \
                rope_editor_active, rope_mode, selected_rope_id, \
                first_rope_ball, rope_warning_text, rope_warning_ball, \
                rope_warning_timer, battle_record_hint_text, battle_record_hint_timer, \
                sidebar_scroll, sidebar_drag, sidebar_detail_expanded, \
                sidebar_roster_expanded, current_detail_ball
            # ---- 1. 清空战场；普通模式再按参战名单重建 ----
            # 作战记录：整局重置 = 这一场结束了，正在写的那份记录先收尾、关闭
            battle_record_end("整局重置")
            # 用 小球列表[:] = ... 原地覆盖：调用方手里的同一个列表对象
            # 直接换成新内容（和 创建球/retire_ball 的写法一致）。
            小球列表[:] = []
            if spawn_roster:
                for 显示名字, 坐标, 球id in 参战名单:
                    创建球(显示名字, 坐标[0], 坐标[1], 球id)
                # 重置队伍和绳子连接（按 rope_setup / initial_team_map 重建）
                setup_initial_ropes_and_teams()
            else:
                # 赌斗场清场：不创建参战名单里的方块，绳子也一起清空。
                rope_list[:] = []
            # ---- 2. 战场遗留物全部清空 ----
            碰撞状态.clear()          # 旧的碰撞记录全作废（方块都是新的了）
            wall_touch_state.clear()  # 旧的"有没有贴墙"记录也作废
            fire_zone_list[:] = []    # 地面火焰区全部熄灭
            charge_ball_list[:] = []  # 正在飞的充能球全部清掉（新方块的充能次数从 0 开始）
            pending_yellow_balls[:] = []  # 还没出发的（排队的）黄球也一起作废
            electric_ball_list[:] = []  # 正在飞的电球也全部清掉（负极方块的加成/电球重新开始）
            milestone_bonus.clear()   # "阵营增幅"的触发记录也清空，新一局可以重新触发
            伤害数字列表[:] = []      # 红色伤害数字全部消失
            回血数字列表[:] = []      # 绿色回血数字全部消失
            accum_time = 0.0          # 物理攒下的时间清零（防止重置后猛跑一步）
            # ---- 3. 状态全部复位 ----
            已开始 = False            # 回到"还没点开始游戏"的等待状态
            paused = False           # 不再暂停
            battle_timer = 0.0       # 计时器归零（显示 00:00.00）
            victory_side = None      # 没有结局判定
            victory_countdown = -1.0 # 没有结局倒计时
            game_ended = False       # 游戏没结束，结局判定重新生效
            victory_text_image = None  # 胜利/平局文字消失（画面恢复运行）
            # ---- 4. 退出编辑器、结束一切拖动 ----
            editor_mode = False      # 关掉图鉴编辑器（回到普通面板）
            palette_tiles[:] = []    # 图鉴格子清掉
            drag_template = None     # 没在拖图鉴方块了
            被拖动的球 = None         # 战场上的方块也不拖了
            显示坐标的球 = None       # 右上角的坐标显示消失
            # 侧边栏回到最上面、详情恢复默认展开状态，并结束可能还在进行的滚动拖动。
            sidebar_scroll = 0.0
            sidebar_drag = None
            sidebar_detail_expanded = config.SIDEBAR_DETAIL_DEFAULT_EXPANDED
            sidebar_roster_expanded = config.SIDEBAR_ROSTER_DEFAULT_EXPANDED
            current_detail_ball = None
            expanded_detail_keys.clear()
            # 也退出"创建绳子"界面并清除连接状态
            rope_editor_active = False
            rope_mode = None
            selected_rope_id = None
            rope_palette[:] = []      # 绳子选择格子清掉
            first_rope_ball = None
            rope_warning_text = None
            rope_warning_ball = None
            rope_warning_timer = 0.0
            # 作战记录按钮旁边的提示文字也复位：不然刚刚按过"标记当前时刻"
            # 就点重置的话，新一局开局后按钮旁还会残留上一局的"已经完成标记"（检查报告 L21）。
            battle_record_hint_text = ""
            battle_record_hint_timer = 0.0

            # 运行日志：重置完成（上面那几行"创建方块"就是按参战名单重建出来的新阵容）
            if spawn_roster:
                log("整局重置完成：重新创建了 {} 个方块，"
                    "战场遗留物（火焰区、伤害/回血数字、充能球、电球）已全部清空".format(
                        len(小球列表)), "操作")
            else:
                log("赌斗场：战场已清空（不创建参战名单里的方块，等待生成新的随机阵容）",
                    "操作")
            # AI 日志：E 行 RESET = 整局重置（重建后的方块数；老方块是清场消失，不算战死）
            ai_log("E", "RESET", len(小球列表))
            # AI 日志：重置后的完整状态快照（新的方块/队伍/绳子都是哪一份）
            write_ai_state_snapshot()

        def start_battle():
            """
            点"开始游戏"那一刻做的事（普通界面和图鉴编辑器里都一样）：
            所有方块获得随机方向、开始运动，编辑器界面自动关闭。
            """
            nonlocal 已开始, 显示坐标的球, editor_mode, \
                rope_editor_active, rope_mode, selected_rope_id, \
                first_rope_ball, rope_warning_text, rope_warning_ball, \
                rope_warning_timer, drag_template, 被拖动的球
            已开始 = True
            editor_mode = False              # 开始战斗后编辑器自动关掉
            rope_editor_active = False       # 绳子选择/连接界面也自动关掉
            rope_mode = None
            selected_rope_id = None
            first_rope_ball = None
            rope_warning_text = None
            rope_warning_ball = None
            rope_warning_timer = 0.0
            显示坐标的球 = None              # 右上角的坐标显示消失
            # 开局也要把"拖到一半"的状态清掉：万一松手事件丢了（拖出窗口松手、
            # 切到别的窗口），残留的拖动状态会让下一次进编辑器时第一次点击被吞掉、
            # 松手反而凭空生成方块（检查报告 L27；"返回"和"重置"都清了，这里也补上）。
            drag_template = None
            被拖动的球 = None
            # battle_timer 从这一步起开始累积：计时器开始走
            #（battle_timer = 0.0 早就准备好了，见上面的定义）
            # ---- 随机初始方向（主程序的职责） ----
            # 每个方块各自获得一个随机方向、同样大小的初速度
            # 速度大小来自图鉴里的 "speed"；随机角度：0 到 2π（一整圈），弧度制
            for 球 in 小球列表:
                随机角度 = random.uniform(0, 2 * math.pi)
                球["vx"] = 球["speed"] * math.cos(随机角度)
                球["vy"] = 球["speed"] * math.sin(随机角度)
                # 开局方向如果正好是正横/正竖，也立刻随机偏转 0.5~2 度，
                # 防止一开始就沿直线反复来回。
                nudge_axis_aligned_direction(球)
            # 运行日志：记下"比赛开始"这一刻（谁参战、都是什么队伍、每个人多少血）。
            # 比赛计时器（面板右上角那个）也从这一刻开始走。
            log("比赛开始：{} 个方块开始运动——{}".format(
                len(小球列表),
                "、".join("{}[{}]{:.0f}血".format(
                    球["display_name"], 球["team"] or "无队", 球["hp"])
                    for 球 in 小球列表)), "操作")
            # AI 日志：E 行 START = 比赛开始（参战方块数）
            ai_log("E", "START", len(小球列表))
            # 作战记录：本场从这一刻开始攒记录（抓一份参战方块的初始属性）
            battle_record_begin(小球列表)
            # 开局也查一次"阵营增幅"：万一一开局友方就已经凑够 6 个正极 / 3 个负极，
            # 那"第一次达到"这一刻就是现在（否则因为生成上限已经卡住、永远也触发不了）。
            update_pole_milestones()
            # AI 日志：开局那一刻的完整状态快照（随机初速度、队伍、绳子都已就位）
            write_ai_state_snapshot()

        # ---------- 赌斗场：随机生成左右两边阵容 ----------
        # 这些函数只负责"生成方块/绳子"和"切换三个画面"，具体画界面在主循环里。
        def arena_side_region(team):
            """
            返回某一侧（A 或 B）允许生成方块的范围（逻辑坐标矩形）。

            A 方占战斗平台左侧 config.ARENA_SIDE_REGION_RATIO（默认 30%）；
            B 方占右侧同样的比例；中间留空，两边不会一出生就贴在一起。
            """
            usable_width = battle_width - 墙壁厚度 * 2
            side_width = usable_width * config.ARENA_SIDE_REGION_RATIO
            if team == "A":
                left = 墙壁厚度
            else:
                left = battle_width - 墙壁厚度 - side_width
            return pygame.Rect(int(round(left)), int(round(活动范围.top)),
                               int(round(side_width)), int(round(活动范围.height)))

        def arena_find_spawn_position(region, width, height, placed_rects):
            """
            在某一侧的范围内，随机找一个不和已有方块重叠的位置。

            重要规则（用户指定）：30% 的区域约束的是**方块中心点**，
            方块本身可以有一部分伸到 30% 区域外面，只要不超出战场边框就行。
            所以这里先按"中心点必须在 region 里、方块必须完整落在活动范围里"
            算出中心点的可用范围，再随机取中心点。

            参数：
                region —— arena_side_region 返回的矩形（只约束中心点）
                width/height —— 要放的方块外接正方形宽高
                placed_rects —— 已经放好的方块矩形（会留出 ARENA_SIDE_PADDING 的空隙；
                                赌斗场里 A/B 两边共用同一份，避免大块靶子互相压住）
            返回：(x, y)（碰撞箱左上角）；实在找不到就返回 None。
            """
            if width > 活动范围.width or height > 活动范围.height:
                return None
            # 中心点允许的范围 = 30% 区域 ∩ "方块放得进战场"的范围
            center_min_x = max(region.left, 活动范围.left + width / 2.0)
            center_max_x = min(region.right, 活动范围.right - width / 2.0)
            center_min_y = 活动范围.top + height / 2.0
            center_max_y = 活动范围.bottom - height / 2.0
            if center_min_x > center_max_x or center_min_y > center_max_y:
                return None
            padding = config.ARENA_SIDE_PADDING

            def make_rect(center_x, center_y):
                return pygame.Rect(
                    int(round(center_x - width / 2.0)),
                    int(round(center_y - height / 2.0)),
                    int(math.ceil(width)), int(math.ceil(height)))

            # 先随机试一批中心点（看起来自然、不会排成整齐的格子）
            for _ in range(120):
                center_x = random.uniform(center_min_x, center_max_x)
                center_y = random.uniform(center_min_y, center_max_y)
                candidate = make_rect(center_x, center_y)
                if not any(candidate.colliderect(rect) for rect in placed_rects):
                    return float(candidate.x), float(candidate.y)
            # 随机试不到就按小步长扫一遍（方块比较多、空间挤的时候兜底）
            step = 8
            for center_y in range(int(center_min_y), int(center_max_y) + 1, step):
                for center_x in range(int(center_min_x), int(center_max_x) + 1, step):
                    candidate = make_rect(center_x, center_y)
                    if not any(candidate.colliderect(rect) for rect in placed_rects):
                        return float(candidate.x), float(candidate.y)
            return None

        def arena_spawn_block(team, block_id, index, region, placed_rects):
            """
            在某一侧生成一个指定图鉴的方块（电极方块会生成一对正/负极）。

            参数：
                team —— "A" 或 "B"
                block_id —— config.小球图鉴 里的 id
                index —— 这一侧第几个方块（用来起显示名字）
                region —— 这一侧的范围
                placed_rects —— 已经放好的方块矩形（这个函数会把新方块加进去）
            返回：新生成的方块列表（电极方块是两个）；放不下就返回 None。
            """
            data = config.小球图鉴.get(block_id)
            if not isinstance(data, dict):
                return None
            if data["hitbox_type"] == "square":
                width = height = data["size"]
            else:
                width = height = data["size"] * 2
            position = arena_find_spawn_position(region, width, height, placed_rects)
            if position is None:
                return None
            display_name = "{}{}{}".format(
                config.ARENA_TEAM_NAME_PREFIX.get(team, team),
                config.BLOCK_DISPLAY_NAMES.get(block_id, block_id),
                index)
            before_count = len(小球列表)
            创建球(display_name, position[0], position[1], block_id)
            new_balls = 小球列表[before_count:]
            if not new_balls:
                return None
            # 电极方块生成的一对正/负极可能因为半径较大而跑到这一侧范围外面；
            # 用户规则允许方块伸到 30% 区域外，只要不超出战场边框即可，
            # 而 创建球() 已经会把每个方块夹回活动范围，所以这里不再按 30% 硬夹。
            for ball in new_balls:
                # 赌斗场里每个方块直接归本侧阵营（不走按 A~D 编队那套玩家操作）
                apply_team_value(ball, team)
            # 电极方块的正/负极之间自动连一条导线（沿用普通模式的行为）
            if any(ball.get("electrode_partner") is not None for ball in new_balls):
                connect_electrode_wires()
            # 记下这一侧已经占用的地方（四周各留出 ARENA_SIDE_PADDING 的空隙）
            padding = config.ARENA_SIDE_PADDING
            for ball in new_balls:
                placed_rects.append(pygame.Rect(
                    int(round(ball["x"])) - padding,
                    int(round(ball["y"])) - padding,
                    int(math.ceil(ball["hitbox_width"])) + padding * 2,
                    int(math.ceil(ball["hitbox_height"])) + padding * 2))
            return new_balls

        def arena_side_ropes(side_balls):
            """找出这一侧方块之间的绳子（两边阵营不会互连，所以按方块筛一下就行）。"""
            ball_ids = {id(ball) for ball in side_balls}
            return [
                rope for rope in rope_list
                if id(rope.get("ball_a")) in ball_ids
                and id(rope.get("ball_b")) in ball_ids
            ]

        def arena_pairs_on_side(side_balls):
            """列出这一侧所有"还没连过绳子"的方块两两组合（用来随机连绳子）。"""
            pairs = []
            for index, ball_a in enumerate(side_balls):
                for ball_b in side_balls[index + 1:]:
                    already = False
                    for rope in rope_list:
                        if ((rope.get("ball_a") is ball_a and rope.get("ball_b") is ball_b)
                                or (rope.get("ball_a") is ball_b
                                    and rope.get("ball_b") is ball_a)):
                            already = True
                            break
                    if not already:
                        pairs.append((ball_a, ball_b))
            return pairs

        def generate_arena_side(team, round_number=1, placed_rects=None):
            """
            给赌斗场的一侧生成一整套方块和少量绳子，并让总价格落在预算内。

            流程：
                1. 按这一场的序号，从 config.ARENA_PRICE_RANGES 里取价格范围，
                   再随机一个"生成价格"（总预算）；
                2. 随机挑方块，直到总价进入 [预算 - ARENA_PRICE_ERROR, 预算]；
                3. 以较低的概率在方块之间连绳子（绳子也算钱）；
                4. 计算实际价格时套用"正负极连接加成 / 孤独正极打折"规则；
                5. 如果怎么都凑不进范围，返回 None（调用方会整场重来）。

            参数：
                team —— "A" 或 "B"
                round_number —— 第几场（1 起；决定用哪一档价格范围）
                placed_rects —— 已经占用的矩形；A/B 两边传同一个列表，
                                避免两边的大块（尤其靶子）生成时互相压住。
            返回：一个字典（阵营、预算、实际总价、方块、绳子）；失败返回 None。
            """
            region = arena_side_region(team)
            price_ranges = config.ARENA_PRICE_RANGES
            range_index = max(0, min(len(price_ranges) - 1, round_number - 1))
            budget = random.uniform(*price_ranges[range_index])
            if placed_rects is None:
                placed_rects = []
            block_counter = 0
            # 最多试几轮"补方块 / 补绳子"：正常一两轮就能凑准。
            for _pass in range(3):
                side_balls = [ball for ball in 小球列表 if ball.get("team") == team]
                side_ropes = arena_side_ropes(side_balls)
                total, _ball_prices, _rope_prices = arena_effective_prices(
                    side_balls, side_ropes)
                # ---- 补方块：只挑"最低价 <= 剩余预算"的方块，保证不会超预算 ----
                while len(side_balls) < config.ARENA_MAX_BLOCKS_PER_SIDE:
                    total, _ball_prices, _rope_prices = arena_effective_prices(
                        side_balls, side_ropes)
                    if total >= budget - config.ARENA_PRICE_ERROR:
                        break
                    remaining = budget - total
                    candidates = [
                        block_id for block_id in config.ARENA_BLOCK_POOL
                        if block_id in config.小球图鉴
                        and arena_block_min_price(block_id) <= remaining + 1e-9
                    ]
                    if not candidates:
                        break
                    random.shuffle(candidates)
                    added = None
                    for block_id in candidates:
                        block_counter += 1
                        added = arena_spawn_block(
                            team, block_id, block_counter, region, placed_rects)
                        if added is not None:
                            break
                    if added is None:
                        break
                    side_balls = [ball for ball in 小球列表 if ball.get("team") == team]
                    side_ropes = arena_side_ropes(side_balls)
                # ---- 补绳子：每一对没连过的方块都有较低概率连上 ----
                total, _ball_prices, _rope_prices = arena_effective_prices(
                    side_balls, side_ropes)
                if total < budget - config.ARENA_PRICE_ERROR:
                    pairs = arena_pairs_on_side(side_balls)
                    random.shuffle(pairs)
                    for ball_a, ball_b in pairs:
                        if len(side_ropes) >= config.ARENA_MAX_ROPES_PER_SIDE:
                            break
                        if not config.ARENA_RANDOM_ROPE_IDS:
                            break
                        if random.random() >= config.ARENA_ROPE_CHANCE:
                            continue
                        rope_id = random.choice(config.ARENA_RANDOM_ROPE_IDS)
                        rope_def = config.ROPE_DEFS.get(rope_id)
                        if not isinstance(rope_def, dict):
                            continue
                        # 先用一条"假绳子"试算价格：连上之后如果超预算就不连。
                        test_rope = {
                            "id": rope_id,
                            "ball_a": ball_a,
                            "ball_b": ball_b,
                            "price": float(rope_def.get("price", 0.0)),
                        }
                        test_total, _p1, _p2 = arena_effective_prices(
                            side_balls, side_ropes + [test_rope])
                        if test_total > budget + 1e-9:
                            continue
                        create_rope(rope_id, ball_a, ball_b)
                        side_ropes = arena_side_ropes(side_balls)
                    total, _ball_prices, _rope_prices = arena_effective_prices(
                        side_balls, side_ropes)
                if total >= budget - config.ARENA_PRICE_ERROR:
                    break
            # ---- 收尾：再算一次价格，确认真的落在范围内 ----
            side_balls = [ball for ball in 小球列表 if ball.get("team") == team]
            side_ropes = arena_side_ropes(side_balls)
            total, ball_prices, rope_prices = arena_effective_prices(
                side_balls, side_ropes)
            if (not side_balls
                    or total > budget + 1e-9
                    or total < budget - config.ARENA_PRICE_ERROR - 1e-9):
                return None
            # 把这一场的实际价格记到方块/绳子上（侧边栏的"价格"会显示 arena_price）
            for ball in side_balls:
                ball["arena_price"] = ball_prices[id(ball)]
            for rope in side_ropes:
                rope["arena_price"] = rope_prices[id(rope)]
            log("赌斗场 {} 方：生成价格 {:.0f}，实际价格 {:.0f}，方块 {} 个，绳子 {} 条".format(
                team, budget, total, len(side_balls), len(side_ropes)), "操作")
            return {
                "team": team,
                "budget": budget,
                "total": total,
                "balls": side_balls,
                "ropes": side_ropes,
            }

        def start_arena_round(round_number):
            """
            开始赌斗场的第 round_number 场：清空战场 → 随机生成两边阵容 →
            进入押注阶段（不直接开打）。三场里每一场都是全新的方块和绳子，
            上一场的胜负/血量不会带过来。
            """
            nonlocal arena_round, arena_finished, arena_next_round_timer, \
                arena_result_text, arena_mode, arena_prebattle_active, \
                arena_prebattle_timer, arena_prebattle_total, arena_bet_amount, \
                arena_selected_side, arena_round_bet_side, arena_settlement_text, \
                arena_protected
            if not arena_mode:
                return
            info_a = None
            info_b = None
            # 价格凑不准时整场重来（概率很低；重试次数在 config.ARENA_GENERATE_TRIES）。
            for _attempt in range(max(1, config.ARENA_GENERATE_TRIES)):
                reset_game(spawn_roster=False)
                # A/B 两边共用同一份"已占用矩形"，避免大块靶子伸到中间时互相压住。
                shared_placed_rects = []
                info_a = generate_arena_side("A", round_number, shared_placed_rects)
                if info_a is None:
                    continue
                info_b = generate_arena_side("B", round_number, shared_placed_rects)
                if info_b is None:
                    continue
                break
            if info_a is None or info_b is None:
                # 兜底：极端情况下价格一直凑不准，就生成一个最简单的阵容，
                # 保证玩家不会卡在"点了开始赌斗却什么都没有"。
                reset_game(spawn_roster=False)
                shared_placed_rects = []
                for team in ("A", "B"):
                    region = arena_side_region(team)
                    for index in range(1, 4):
                        arena_spawn_block(
                            team, "block_1", index, region, shared_placed_rects)
                info_a = {"team": "A", "budget": 0.0, "total": 0.0}
                info_b = {"team": "B", "budget": 0.0, "total": 0.0}
                log("赌斗场：随机价格连续对不上，改用备用阵容（每边 3 个普通方块）",
                    "错误")
            arena_round = round_number
            arena_finished = False
            arena_next_round_timer = 0.0
            arena_result_text = ""
            # ---- 生成完不直接开打：先进入"押注阶段" ----
            # x 金币（50/60/75，也就是单场奖励）和红线总秒数（8/10/11）都按场次取。
            bet_index = max(0, min(len(config.ARENA_BET_COINS) - 1, round_number - 1))
            seconds_index = max(0, min(len(config.ARENA_BET_SECONDS) - 1,
                                       round_number - 1))
            arena_bet_amount = int(config.ARENA_BET_COINS[bet_index])
            arena_prebattle_total = float(config.ARENA_BET_SECONDS[seconds_index])
            arena_prebattle_timer = arena_prebattle_total
            arena_prebattle_active = True
            arena_selected_side = None
            arena_round_bet_side = None
            arena_settlement_text = ""
            arena_protected = False
            log("===== 赌斗场 第 {}/{} 场：阵容已生成，本场奖励 {} 金币；"
                "{:.0f} 秒后自动开打 =====".format(
                    arena_round, config.ARENA_ROUND_COUNT, arena_bet_amount,
                    arena_prebattle_total), "操作")

        def start_arena_fight(auto=False):
            """
            押注阶段结束：真正让方块动起来。

            auto=True  = 红线走完，自动开打（玩家选过边就按选的那边算奖励）；
            auto=False = 玩家点了"开始对赌"，提前开打。
            """
            nonlocal arena_prebattle_active, arena_prebattle_timer, \
                arena_selected_side, arena_round_bet_side
            if not (arena_mode and arena_prebattle_active):
                return
            selected = arena_selected_side
            if not auto and selected is None:
                return      # 没选队伍时不能手动点"开始对赌"
            # 把这一场真正押注的队伍锁下来：自动开打时也保留，结算奖励时要用。
            arena_round_bet_side = selected
            arena_prebattle_active = False
            arena_prebattle_timer = 0.0
            arena_selected_side = None
            if auto:
                if selected is None:
                    log("赌斗场第 {} 场：红线走完，玩家没选队伍，自动开始对赌".format(
                        arena_round), "操作")
                else:
                    log("赌斗场第 {} 场：红线走完，自动开始对赌（玩家选了 {} 方，"
                        "本场奖励 {} 金币）".format(arena_round, selected,
                                                    arena_bet_amount), "操作")
            else:
                log("赌斗场第 {} 场：玩家选择 {} 方（本场奖励 {} 金币），"
                    "点\"开始对赌\"提前开打".format(arena_round, selected or "?",
                                                    arena_bet_amount), "操作")
            start_battle()

        def select_arena_side(side):
            """
            押注阶段点"就你了"：记下玩家选的队伍。
            选完之后另一队按钮变暗，但红线**继续走**；到点会自动开打，
            玩家也可以点"开始对赌"提前开打。
            """
            nonlocal arena_selected_side
            if not (arena_mode and arena_prebattle_active):
                return
            if arena_selected_side is not None:
                return
            if side not in ("A", "B"):
                return
            arena_selected_side = side
            log("赌斗场第 {} 场：玩家选择 {} 方（本场奖励 {} 金币），"
                "红线继续走，可以点\"开始对赌\"提前开打".format(
                    arena_round, side, arena_bet_amount), "操作")

        def enter_arena_battle():
            """从"赌斗场入场"画面点"初级场"：进入赌斗场对战，先清空战场。"""
            nonlocal arena_mode, arena_entry_active, arena_round, arena_wins, \
                arena_finished, arena_next_round_timer, arena_result_text, \
                arena_prebattle_active, arena_prebattle_timer, arena_prebattle_total, \
                arena_bet_amount, arena_selected_side, arena_round_bet_side, \
                arena_reward_total, arena_settlement_text, arena_protected
            arena_entry_active = False
            arena_mode = True
            arena_round = 0
            arena_wins = {"A": 0, "B": 0, "draw": 0}
            arena_finished = False
            arena_next_round_timer = 0.0
            arena_result_text = ""
            arena_prebattle_active = False
            arena_prebattle_timer = 0.0
            arena_prebattle_total = 0.0
            arena_bet_amount = 0
            arena_selected_side = None
            arena_round_bet_side = None
            arena_reward_total = 0
            arena_settlement_text = ""
            arena_protected = False
            reset_game(spawn_roster=False)
            log("进入赌斗场（初级场）：点平台中间的\"开始赌斗\"开始第 1 场", "操作")
            ai_log("E", "ARENA_ON")

        def exit_arena_to_entry():
            """三场打完后点左上角"返回"：回到赌斗场入场画面，并把普通阵容恢复好。"""
            nonlocal arena_mode, arena_entry_active, arena_round, arena_finished, \
                arena_next_round_timer, arena_result_text, arena_prebattle_active, \
                arena_prebattle_timer, arena_prebattle_total, arena_bet_amount, \
                arena_selected_side, arena_round_bet_side, arena_reward_total, \
                arena_settlement_text, arena_protected
            arena_mode = False
            arena_entry_active = True
            arena_round = 0
            arena_finished = False
            arena_next_round_timer = 0.0
            arena_result_text = ""
            arena_prebattle_active = False
            arena_prebattle_timer = 0.0
            arena_prebattle_total = 0.0
            arena_bet_amount = 0
            arena_selected_side = None
            arena_round_bet_side = None
            arena_reward_total = 0
            arena_settlement_text = ""
            arena_protected = False
            # 恢复普通模式的默认阵容（赌斗场把战场清空过；这样回主界面再点
            # "自定义模式"时看到的是正常阵容，而不是一片空白）。
            reset_game(spawn_roster=True)
            log("离开赌斗场，回到赌斗场入场画面", "操作")
            ai_log("E", "ARENA_OFF")

        def enter_arena_entry():
            """主界面点"赌斗场"：打开"赌斗场入场"画面。"""
            nonlocal arena_entry_active, main_menu_active
            arena_entry_active = True
            main_menu_active = False
            log("进入赌斗场入场画面", "操作")

        def leave_arena_entry_to_main():
            """赌斗场入场画面点"返回主界面"。"""
            nonlocal arena_entry_active, main_menu_active
            arena_entry_active = False
            main_menu_active = True
            log("从赌斗场入场画面回到游戏主界面", "操作")

        # 开局前按初始阵容设置队伍和绳子（普通界面第一次打开时也执行一次）。
        setup_initial_ropes_and_teams()

        # 运行日志：把"开局前的阵容"记下来（每个方块叫什么、什么图鉴、在哪个队），
        # 以后翻日志时，看到战斗里某个方块的名字就能马上知道它是谁。
        log("开局阵容：场上 {} 个方块、{} 条绳子".format(len(小球列表), len(rope_list)), "启动")
        for 球 in 小球列表:
            log("    {}（图鉴 {}，{}，位置 ({:.0f}, {:.0f})，生命 {:.0f}/{:.0f}）".format(
                球["display_name"], 球["id"],
                "队伍 " + str(球["team"]) if 球["team"] is not None else "无队伍",
                球["x"], 球["y"], 球["hp"], 球["max_hp"]), "启动")
        # AI 日志：开局的队伍不用再单独补一遍 T 行了 ——
        # 现在 T 行统一由 apply_team_value 写（真正改阵营的那一处），
        # 开局编队 / 重置编队 / 按 A~D 编队 / 按 Q 离队 / 导线同步 / 隐藏电极阵营全都会自动记上，
        # 这里再补一遍反而会重复（检查报告 H2）。

        # ---------- 方案A：文字统一放到"实际窗口"上直接绘制 ----------
        # 原理：先把非文字画面（方块、血条底、按钮底等）画在超采样画布上，
        # 缩小到窗口后，再把这些文字直接画在窗口上。
        # 这样文字不会被"先放大再缩小"二次插值，小屏幕上更清晰。
        # 做法：画画面过程中不直接调用 ptext.draw，而是把要画的文字
        # 记进 screen_text_queue；每帧 smoothscale 完成后统一画到 screen 上。
        screen_text_queue = []

        def queue_screen_text(text, /, **kwargs):
            """把一次文字绘制记进队列，稍后在最终窗口上画。

            这里的坐标/字号仍然是“超采样画布”的数值（和原来 ptext.draw
            传的一样），只是去掉 surf；真正绘制时统一换算成窗口坐标。
            可选参数 clip：一个画布坐标矩形，表示“这段文字只显示在这个范围里”
            （侧边栏滚动时用它把滚出内容区的字裁掉）。
            """
            kwargs.pop("surf", None)   # 不再画到超采样画布上
            clip_rect = kwargs.pop("clip", None)
            screen_text_queue.append((text, kwargs, clip_rect))

        def flush_screen_text():
            """把队列里的文字按“实际窗口分辨率”画到 screen 上。"""
            for text, kwargs, clip_rect in screen_text_queue:
                # 字号换算：画布字号 ÷ superscale × 屏幕缩放 = 实际显示字号。
                if "fontsize" in kwargs:
                    kwargs["fontsize"] = (
                        kwargs["fontsize"] / superscale * window_scale_x)
                # 成对坐标（两个值）换算：x 用window_scale_x，y 用window_scale_y。
                for key in ("pos", "topleft", "bottomleft", "topright",
                            "bottomright", "midtop", "midleft", "midbottom",
                            "midright", "center"):
                    if key in kwargs:
                        x, y = kwargs[key]
                        kwargs[key] = (
                            x / superscale * window_scale_x,
                            y / superscale * window_scale_y)
                # 单独 x 坐标换算
                for key in ("left", "centerx", "right"):
                    if key in kwargs:
                        kwargs[key] = kwargs[key] / superscale * window_scale_x
                # 单独 y 坐标换算
                for key in ("top", "centery", "bottom"):
                    if key in kwargs:
                        kwargs[key] = kwargs[key] / superscale * window_scale_y
                # 有 clip 的文字（侧边栏内容）：换算成窗口坐标后临时裁剪，
                # 画完立刻恢复，避免影响后面不带 clip 的文字（按钮、胜利文字等）。
                screen_clip = None
                if clip_rect is not None:
                    clip_in_window = pygame.Rect(
                        int(round(clip_rect[0] / superscale * window_scale_x)),
                        int(round(clip_rect[1] / superscale * window_scale_y)),
                        int(round(clip_rect[2] / superscale * window_scale_x)),
                        int(round(clip_rect[3] / superscale * window_scale_y)))
                    screen_clip = clip_in_window.clip(screen.get_rect())
                    screen.set_clip(screen_clip)
                ptext.draw(text, surf=screen, **kwargs)
                if screen_clip is not None:
                    screen.set_clip(None)

        # ---------- 方案B：游戏主界面 ----------
        # 主界面的背景（渐变图）只生成一次，之后每帧直接贴到画布上。
        main_menu_background = build_main_menu_background(
            internal_screen.get_width(), internal_screen.get_height())
        # 金币图标：主界面右上角显示（贴图在 textures\ui\coin.png）。
        # 按"显示边长 × 超采样倍数"缩放好存着，每帧直接贴；贴图坏了就用备用圆片。
        try:
            coin_icon_raw = pygame.image.load(os.path.join(
                贴图文件夹, config.COIN_ICON_TEXTURE)).convert_alpha()
            coin_icon_px = max(1, int(round(config.COIN_ICON_SIZE * superscale)))
            coin_icon_image = pygame.transform.smoothscale(
                coin_icon_raw, (coin_icon_px, coin_icon_px))
        except Exception as error:
            print("警告：金币图标加载失败（{}），主界面改用画出来的圆片代替。".format(error))
            coin_icon_image = make_coin_fallback_icon(
                max(1, int(round(config.COIN_ICON_SIZE * superscale))))

        def draw_coin_display():
            """画主界面/赌斗场入场画面右上角的金币（左边数字、右边钱币图标）。"""
            coin_icon_px = coin_icon_image.get_width()
            coin_icon_x = (internal_screen.get_width()
                           - config.COIN_ICON_MARGIN * superscale - coin_icon_px)
            coin_icon_y = config.COIN_ICON_MARGIN * superscale
            internal_screen.blit(coin_icon_image, (coin_icon_x, coin_icon_y))
            queue_screen_text(
                str(_COIN_COUNT),
                midright=(coin_icon_x - config.COIN_TEXT_GAP * superscale,
                          coin_icon_y + coin_icon_px / 2),
                fontsize=config.COIN_TEXT_FONT_SIZE * superscale,
                bold=True, color=config.COIN_TEXT_COLOR,
                shadow=(1.0, 1.0), scolor=(25, 16, 4))

        def draw_main_menu():
            """
            把"游戏主界面"画到超采样画布上（文字照旧进队列，最后统一画到窗口）。

            主界面盖住整个窗口：平时的战斗场景、面板、侧边栏在它显示期间都看不见。
            画面内容：渐变背景 + 大标题 + 一行小字 + "自定义模式"/"赌斗场"两个大按钮
            （鼠标指上去会变色）+ 一行提示 + "退出游戏"按钮 + 最底下的 ESC 提示。
            """
            internal_screen.blit(main_menu_background, (0, 0))
            # ---- 右上角：金币（左边数字、右边钱币图标）----
            draw_coin_display()
            # 标题、小字、提示都按"整个窗口"水平居中（不是按战斗场景）。
            menu_center_x = window_size[0] * superscale / 2
            queue_screen_text(
                config.MAIN_MENU_TITLE_TEXT,
                center=(menu_center_x,
                        config.MAIN_MENU_TITLE_CENTER_Y * superscale),
                fontsize=config.MAIN_MENU_TITLE_FONT_SIZE * superscale,
                bold=True, color=config.MAIN_MENU_TITLE_COLOR,
                shadow=config.MAIN_MENU_TITLE_SHADOW, scolor=(10, 14, 22))
            queue_screen_text(
                config.MAIN_MENU_SUBTITLE_TEXT,
                center=(menu_center_x,
                        config.MAIN_MENU_SUBTITLE_CENTER_Y * superscale),
                fontsize=config.MAIN_MENU_SUBTITLE_FONT_SIZE * superscale,
                bold=False, color=config.MAIN_MENU_SUBTITLE_COLOR)
            # 鼠标现在是不是指在按钮上（决定按钮用平时色还是悬停色）。
            menu_mouse = 逻辑鼠标位置()
            # ---- "自定义模式"大按钮（主界面上唯一的主动作） ----
            custom_hover = custom_mode_button_rect.collidepoint(menu_mouse)
            custom_rect_canvas = (
                int(round(custom_mode_button_rect.x * superscale)),
                int(round(custom_mode_button_rect.y * superscale)),
                int(round(custom_mode_button_rect.width * superscale)),
                int(round(custom_mode_button_rect.height * superscale)))
            custom_radius = max(0, int(round(
                config.CUSTOM_MODE_BUTTON_RADIUS * superscale)))
            pygame.draw.rect(
                internal_screen,
                (config.CUSTOM_MODE_BUTTON_HOVER_COLOR if custom_hover
                 else config.CUSTOM_MODE_BUTTON_COLOR),
                custom_rect_canvas, border_radius=custom_radius)
            pygame.draw.rect(
                internal_screen, config.CUSTOM_MODE_BUTTON_BORDER_COLOR,
                custom_rect_canvas,
                max(1, int(round(config.CUSTOM_MODE_BUTTON_BORDER_WIDTH * superscale))),
                border_radius=custom_radius)
            queue_screen_text(
                config.CUSTOM_MODE_BUTTON_TEXT,
                center=(custom_rect_canvas[0] + custom_rect_canvas[2] / 2,
                        custom_rect_canvas[1] + custom_rect_canvas[3] / 2),
                fontsize=config.CUSTOM_MODE_BUTTON_FONT_SIZE * superscale,
                bold=True, color=config.CUSTOM_MODE_BUTTON_TEXT_COLOR)
            # ---- "赌斗场"按钮（和"自定义模式"并排）----
            arena_hover = arena_mode_button_rect.collidepoint(menu_mouse)
            arena_rect_canvas = (
                int(round(arena_mode_button_rect.x * superscale)),
                int(round(arena_mode_button_rect.y * superscale)),
                int(round(arena_mode_button_rect.width * superscale)),
                int(round(arena_mode_button_rect.height * superscale)))
            arena_radius = max(0, int(round(
                config.ARENA_MODE_BUTTON_RADIUS * superscale)))
            pygame.draw.rect(
                internal_screen,
                (config.ARENA_MODE_BUTTON_HOVER_COLOR if arena_hover
                 else config.ARENA_MODE_BUTTON_COLOR),
                arena_rect_canvas, border_radius=arena_radius)
            pygame.draw.rect(
                internal_screen, config.ARENA_MODE_BUTTON_BORDER_COLOR,
                arena_rect_canvas,
                max(1, int(round(config.ARENA_MODE_BUTTON_BORDER_WIDTH * superscale))),
                border_radius=arena_radius)
            queue_screen_text(
                config.ARENA_MODE_BUTTON_TEXT,
                center=(arena_rect_canvas[0] + arena_rect_canvas[2] / 2,
                        arena_rect_canvas[1] + arena_rect_canvas[3] / 2),
                fontsize=config.ARENA_MODE_BUTTON_FONT_SIZE * superscale,
                bold=True, color=config.ARENA_MODE_BUTTON_TEXT_COLOR)
            # 两个大按钮下面的一行提示：告诉玩家两个模式分别能做什么。
            queue_screen_text(
                config.MAIN_MENU_TIPS_TEXT,
                center=(menu_center_x,
                        config.MAIN_MENU_TIPS_CENTER_Y * superscale),
                fontsize=config.MAIN_MENU_TIPS_FONT_SIZE * superscale,
                bold=False, color=config.MAIN_MENU_TIPS_COLOR)
            # ---- "退出游戏"按钮 ----
            quit_hover = quit_button_rect.collidepoint(menu_mouse)
            quit_rect_canvas = (
                int(round(quit_button_rect.x * superscale)),
                int(round(quit_button_rect.y * superscale)),
                int(round(quit_button_rect.width * superscale)),
                int(round(quit_button_rect.height * superscale)))
            quit_radius = max(0, int(round(config.QUIT_BUTTON_RADIUS * superscale)))
            pygame.draw.rect(
                internal_screen,
                (config.QUIT_BUTTON_HOVER_COLOR if quit_hover
                 else config.QUIT_BUTTON_COLOR),
                quit_rect_canvas, border_radius=quit_radius)
            pygame.draw.rect(
                internal_screen, config.QUIT_BUTTON_BORDER_COLOR, quit_rect_canvas,
                max(1, int(round(config.QUIT_BUTTON_BORDER_WIDTH * superscale))),
                border_radius=quit_radius)
            queue_screen_text(
                config.QUIT_BUTTON_TEXT,
                center=(quit_rect_canvas[0] + quit_rect_canvas[2] / 2,
                        quit_rect_canvas[1] + quit_rect_canvas[3] / 2),
                fontsize=config.QUIT_BUTTON_FONT_SIZE * superscale,
                bold=True, color=config.QUIT_BUTTON_TEXT_COLOR)
            # ---- 最底下的一行小字：按 ESC 也能退出 ----
            queue_screen_text(
                config.MAIN_MENU_HINT_TEXT,
                midbottom=(menu_center_x,
                           (window_size[1] - config.MAIN_MENU_HINT_BOTTOM_MARGIN)
                           * superscale),
                fontsize=config.MAIN_MENU_HINT_FONT_SIZE * superscale,
                bold=False, color=config.MAIN_MENU_HINT_COLOR)

        def draw_arena_entry():
            """
            把"赌斗场入场"画面画到超采样画布上（铺满整个窗口）。

            画面内容：渐变背景 + 大标题 + 一行小字 + 中间"很高但不宽"的圆角按钮
            （按钮中间竖着写"初级场"）+ 一行提示 + 底部"返回主界面"按钮。
            """
            internal_screen.blit(main_menu_background, (0, 0))
            draw_coin_display()
            menu_center_x = window_size[0] * superscale / 2
            queue_screen_text(
                config.ARENA_ENTRY_TITLE_TEXT,
                center=(menu_center_x,
                        config.ARENA_ENTRY_TITLE_CENTER_Y * superscale),
                fontsize=config.ARENA_ENTRY_TITLE_FONT_SIZE * superscale,
                bold=True, color=config.ARENA_ENTRY_TITLE_COLOR,
                shadow=config.ARENA_ENTRY_TITLE_SHADOW, scolor=(10, 14, 22))
            queue_screen_text(
                config.ARENA_ENTRY_SUBTITLE_TEXT,
                center=(menu_center_x,
                        config.ARENA_ENTRY_SUBTITLE_CENTER_Y * superscale),
                fontsize=config.ARENA_ENTRY_SUBTITLE_FONT_SIZE * superscale,
                bold=False, color=config.ARENA_ENTRY_SUBTITLE_COLOR)
            # ---- 中间那个"很高但不宽"的圆角按钮 ----
            entry_mouse = 逻辑鼠标位置()
            primary_hover = arena_primary_button_rect.collidepoint(entry_mouse)
            primary_rect_canvas = (
                int(round(arena_primary_button_rect.x * superscale)),
                int(round(arena_primary_button_rect.y * superscale)),
                int(round(arena_primary_button_rect.width * superscale)),
                int(round(arena_primary_button_rect.height * superscale)))
            primary_radius = max(0, int(round(
                config.ARENA_PRIMARY_BUTTON_RADIUS * superscale)))
            pygame.draw.rect(
                internal_screen,
                (config.ARENA_PRIMARY_BUTTON_HOVER_COLOR if primary_hover
                 else config.ARENA_PRIMARY_BUTTON_COLOR),
                primary_rect_canvas, border_radius=primary_radius)
            pygame.draw.rect(
                internal_screen, config.ARENA_PRIMARY_BUTTON_BORDER_COLOR,
                primary_rect_canvas,
                max(1, int(round(config.ARENA_PRIMARY_BUTTON_BORDER_WIDTH * superscale))),
                border_radius=primary_radius)
            # 竖排文字：一个一个字往下排，每个字都居中在按钮的竖直中线上。
            chars = list(config.ARENA_PRIMARY_BUTTON_TEXT)
            char_gap = config.ARENA_PRIMARY_BUTTON_CHAR_GAP * superscale
            first_char_y = (primary_rect_canvas[1] + primary_rect_canvas[3] / 2
                            - (len(chars) - 1) * char_gap / 2)
            for index, char in enumerate(chars):
                queue_screen_text(
                    char,
                    center=(primary_rect_canvas[0] + primary_rect_canvas[2] / 2,
                            first_char_y + index * char_gap),
                    fontsize=config.ARENA_PRIMARY_BUTTON_FONT_SIZE * superscale,
                    bold=True, color=config.ARENA_PRIMARY_BUTTON_TEXT_COLOR)
            # 竖排按钮下面的一行提示
            queue_screen_text(
                config.ARENA_ENTRY_HINT_TEXT,
                center=(menu_center_x,
                        config.ARENA_ENTRY_HINT_CENTER_Y * superscale),
                fontsize=config.ARENA_ENTRY_HINT_FONT_SIZE * superscale,
                bold=False, color=config.ARENA_ENTRY_HINT_COLOR)
            # ---- 最下面"返回主界面"按钮 ----
            back_hover = arena_entry_back_button_rect.collidepoint(entry_mouse)
            back_rect_canvas = (
                int(round(arena_entry_back_button_rect.x * superscale)),
                int(round(arena_entry_back_button_rect.y * superscale)),
                int(round(arena_entry_back_button_rect.width * superscale)),
                int(round(arena_entry_back_button_rect.height * superscale)))
            back_radius = max(0, int(round(config.ARENA_ENTRY_BACK_RADIUS * superscale)))
            pygame.draw.rect(
                internal_screen,
                (config.ARENA_ENTRY_BACK_HOVER_COLOR if back_hover
                 else config.ARENA_ENTRY_BACK_COLOR),
                back_rect_canvas, border_radius=back_radius)
            pygame.draw.rect(
                internal_screen, config.ARENA_ENTRY_BACK_BORDER_COLOR,
                back_rect_canvas,
                max(1, int(round(config.ARENA_ENTRY_BACK_BORDER_WIDTH * superscale))),
                border_radius=back_radius)
            queue_screen_text(
                config.ARENA_ENTRY_BACK_TEXT,
                center=(back_rect_canvas[0] + back_rect_canvas[2] / 2,
                        back_rect_canvas[1] + back_rect_canvas[3] / 2),
                fontsize=config.ARENA_ENTRY_BACK_FONT_SIZE * superscale,
                bold=True, color=config.ARENA_ENTRY_BACK_TEXT_COLOR)

        def draw_arena_prebattle_panel():
            """
            画赌斗场"押注阶段"的面板内容和平台中间的"开始对赌"按钮。

            面板里：面板按钮全部隐藏，只有
                · 顶部一条红色横线（从右往左缩短，表示自动开打倒计时）；
                · "第 x/3 场"文字；
                · 中间"x 金币"（数字 + 金币图标）；
                · 左右两个"就你了"按钮（左 A、右 B）。
            选好队伍后，再在战斗平台中间画"开始对赌"按钮。
            """
            # ---- 1. 面板顶部红线：剩余时间越少，线越短（从右往左消失）----
            if arena_prebattle_total > 0:
                ratio = max(0.0, min(1.0, arena_prebattle_timer / arena_prebattle_total))
            else:
                ratio = 0.0
            line_width = int(round(battle_width * superscale * ratio))
            if line_width > 0:
                pygame.draw.rect(
                    internal_screen, config.ARENA_BET_LINE_COLOR,
                    (0, battle_height * superscale, line_width,
                     max(1, int(round(config.ARENA_BET_LINE_HEIGHT * superscale)))))
            # ---- 2. 场次文字（押注阶段放在靠上位置，不和金币/按钮挤）----
            queue_screen_text(
                config.ARENA_ROUND_TEXT_FORMAT.format(
                    arena_round, config.ARENA_ROUND_COUNT),
                center=(battle_width * superscale / 2,
                        config.ARENA_PREBATTLE_ROUND_TEXT_CENTER_Y * superscale),
                fontsize=config.ARENA_ROUND_TEXT_FONT_SIZE * superscale,
                bold=True, color=config.ARENA_ROUND_TEXT_COLOR)
            # ---- 3. 中间 "x 金币"：数字 + 金币图标，整体水平居中 ----
            row_y = config.ARENA_BET_ROW_CENTER_Y * superscale
            coin_text = str(arena_bet_amount)
            coin_measure = ptext.layout(
                coin_text, pos=(0, 0), align=0, owidth=None, shadow=None,
                fontsize=config.ARENA_BET_COIN_FONT_SIZE * superscale, bold=True)
            coin_text_width = max(r.right for _, r, _ in coin_measure)
            coin_icon_width = coin_icon_image.get_width()
            coin_gap = config.ARENA_BET_COIN_GAP * superscale
            coin_total_width = coin_text_width + coin_gap + coin_icon_width
            coin_left = battle_width * superscale / 2 - coin_total_width / 2
            queue_screen_text(
                coin_text,
                midleft=(coin_left, row_y),
                fontsize=config.ARENA_BET_COIN_FONT_SIZE * superscale,
                bold=True, color=config.ARENA_BET_COIN_TEXT_COLOR)
            internal_screen.blit(
                coin_icon_image,
                (coin_left + coin_text_width + coin_gap,
                 row_y - coin_icon_width / 2))
            # ---- 4. 左右两个"就你了"按钮 + 上方队伍标签 ----
            mouse = 逻辑鼠标位置()
            for side, rect, color, hover_color, border_color, text_color in (
                    ("A", arena_bet_a_button_rect,
                     config.ARENA_BET_A_COLOR, config.ARENA_BET_A_HOVER_COLOR,
                     config.ARENA_BET_A_BORDER_COLOR, config.ARENA_BET_A_TEXT_COLOR),
                    ("B", arena_bet_b_button_rect,
                     config.ARENA_BET_B_COLOR, config.ARENA_BET_B_HOVER_COLOR,
                     config.ARENA_BET_B_BORDER_COLOR, config.ARENA_BET_B_TEXT_COLOR)):
                selected = arena_selected_side == side
                disabled = arena_selected_side is not None and not selected
                hover = (not disabled and arena_selected_side is None
                         and rect.collidepoint(mouse))
                if disabled:
                    bg = config.ARENA_BET_BUTTON_DISABLED_COLOR
                    fg = config.ARENA_BET_BUTTON_DISABLED_TEXT_COLOR
                else:
                    bg = hover_color if hover else color
                    fg = text_color
                rect_canvas = (rect.x * superscale, rect.y * superscale,
                               rect.width * superscale, rect.height * superscale)
                radius = max(0, int(round(
                    config.ARENA_BET_BUTTON_RADIUS * superscale)))
                pygame.draw.rect(internal_screen, bg, rect_canvas,
                                 border_radius=radius)
                pygame.draw.rect(
                    internal_screen, border_color, rect_canvas,
                    max(1, int(round(2 * superscale))), border_radius=radius)
                queue_screen_text(
                    config.ARENA_BET_BUTTON_TEXT,
                    center=(rect_canvas[0] + rect_canvas[2] / 2,
                            rect_canvas[1] + rect_canvas[3] / 2),
                    fontsize=config.ARENA_BET_BUTTON_FONT_SIZE * superscale,
                    bold=True, color=fg)
                label_color = (config.TEAM_COLORS[side] if not disabled
                               else config.ARENA_BET_BUTTON_DISABLED_TEXT_COLOR)
                queue_screen_text(
                    config.ARENA_BET_TEAM_LABEL_FORMAT.format(side),
                    center=(rect_canvas[0] + rect_canvas[2] / 2,
                            config.ARENA_BET_TEAM_LABEL_CENTER_Y * superscale),
                    fontsize=config.ARENA_BET_TEAM_LABEL_FONT_SIZE * superscale,
                    bold=True, color=label_color)
            # ---- 5. 选好队伍后：战斗平台中间出现"开始对赌" ----
            if arena_selected_side is not None:
                start_rect = arena_start_fight_button_rect
                start_hover = start_rect.collidepoint(mouse)
                start_rect_canvas = (
                    start_rect.x * superscale, start_rect.y * superscale,
                    start_rect.width * superscale, start_rect.height * superscale)
                start_radius = max(0, int(round(
                    config.ARENA_START_FIGHT_BUTTON_RADIUS * superscale)))
                pygame.draw.rect(
                    internal_screen,
                    (config.ARENA_START_FIGHT_BUTTON_HOVER_COLOR if start_hover
                     else config.ARENA_START_FIGHT_BUTTON_COLOR),
                    start_rect_canvas, border_radius=start_radius)
                pygame.draw.rect(
                    internal_screen, config.ARENA_START_FIGHT_BUTTON_BORDER_COLOR,
                    start_rect_canvas,
                    max(1, int(round(
                        config.ARENA_START_FIGHT_BUTTON_BORDER_WIDTH * superscale))),
                    border_radius=start_radius)
                queue_screen_text(
                    config.ARENA_START_FIGHT_BUTTON_TEXT,
                    center=(start_rect_canvas[0] + start_rect_canvas[2] / 2,
                            start_rect_canvas[1] + start_rect_canvas[3] / 2),
                    fontsize=config.ARENA_START_FIGHT_BUTTON_FONT_SIZE * superscale,
                    bold=True,
                    color=config.ARENA_START_FIGHT_BUTTON_TEXT_COLOR)
            # 面板底部一直显示"当前已积累金币"
            draw_arena_accumulated_coins()

        def draw_arena_accumulated_coins():
            """
            画面板底部的"当前已积累金币"（三场累计，正数绿色/负数红色），
            以及三场打完后那行结算/初级保护文字。
            """
            value = int(arena_reward_total)
            if value > 0:
                value_color = config.ARENA_ACCUMULATED_POSITIVE_COLOR
            elif value < 0:
                value_color = config.ARENA_ACCUMULATED_NEGATIVE_COLOR
            else:
                value_color = config.ARENA_ACCUMULATED_TEXT_COLOR
            value_text = "{:+d}".format(value) if value else "0"
            queue_screen_text(
                config.ARENA_ACCUMULATED_TEXT + value_text,
                center=(battle_width * superscale / 2,
                        config.ARENA_ACCUMULATED_CENTER_Y * superscale),
                fontsize=config.ARENA_ACCUMULATED_FONT_SIZE * superscale,
                bold=True, color=value_color)
            if arena_finished and arena_settlement_text:
                queue_screen_text(
                    arena_settlement_text,
                    center=(battle_width * superscale / 2,
                            config.ARENA_SETTLEMENT_CENTER_Y * superscale),
                    fontsize=config.ARENA_SETTLEMENT_FONT_SIZE * superscale,
                    bold=False,
                    color=(config.ARENA_SETTLEMENT_PROTECT_COLOR
                           if arena_protected
                           else config.ARENA_SETTLEMENT_TEXT_COLOR))

        def enter_main_menu():
            """
            回到"游戏主界面"（对局里点面板左上角的"主界面"按钮时调用）。

            只切换界面，不动这一局的任何数据：方块位置、队伍、血量、计时器
            全都原样保留（主界面显示期间物理不跑，等于整局冻结），
            所以再点一次"自定义模式"就能接着玩。
            顺手结束可能还在进行的拖动，避免松开鼠标时在看不见的战场里乱动。
            """
            nonlocal main_menu_active, 被拖动的球, drag_template, sidebar_drag
            main_menu_active = True
            被拖动的球 = None
            drag_template = None
            sidebar_drag = None
            log("回到游戏主界面（再点\"自定义模式\"可以接着玩）", "操作")
            # AI 日志：E 行 MENU_ON = 回到主界面
            ai_log("E", "MENU_ON")

        def leave_main_menu():
            """点主界面"自定义模式"：隐藏主界面，显示原来的编辑/对战界面。"""
            nonlocal main_menu_active
            main_menu_active = False
            log("进入自定义模式（原来的编辑/对战界面）", "操作")
            # AI 日志：E 行 MENU_OFF = 离开主界面
            ai_log("E", "MENU_OFF")

        # ---------- 第九步：进入主循环（游戏一直在这里转圈） ----------
        # 主循环里做的事：
        #   1. 处理鼠标和关闭窗口事件
        #   2. 让所有方块按固定步长移动、撞墙反弹
#   3. 画画面
        running = True      # running 为 True 表示游戏还在运行

        # 运行日志：正式开始跑主循环了，顺便准备几个"统计用"的小计数器：
        #   log_frame_total      —— 从进主循环到现在一共画了多少帧（退出时汇总平均帧率）
        #   log_heartbeat_timer  —— 距离上一次写"运行状态"过了多少秒
        #   log_heartbeat_frames —— 距离上一次写"运行状态"画了多少帧（用来算这一段的实际帧率）
        #   log_snapshot         —— 上一个物理步之前的方块快照（战斗日志靠它对比出掉血/死亡）
        log_frame_total = 0
        log_heartbeat_timer = 0.0
        log_heartbeat_frames = 0
        log_snapshot = None
        # AI 日志自己的两个小计数器（画面帧数直接共用上面的 log_frame_total，不再重复数一遍）
        ai_heartbeat_timer = 0.0     # 距离上次写 X 行（状态汇报）过了多少秒
        ai_heartbeat_frames = 0      # 这一段里画了多少帧（用来算这一段的实际帧率）
        physics_step_total = 0       # 从进主循环到现在一共走了多少个物理步（Y 行 G 子行用）
        ai_state_timer = 0.0         # 距离上次写 Y 行（完整状态快照）过了多少秒

        def write_ai_state_snapshot():
            """
            把"此刻的完整运行状态"写成一组 Y 行（G/B/R/F/C/E，格式见 日志规范.md 2.4 节）。

            调用时机：开局前（还停在等待界面）、点开始、点重置、暂停/继续、打出结局、
            程序退出前，以及运行中每 config.AI_LOG_STATE_SECONDS 秒一次。
            没开 AI 日志时 ai_log_runtime_state 自己会立刻返回，这里不用再判断。
            """
            # 阶段（phase）：主界面/赌斗场入场 > 编辑器 > 绳子界面 > 已结束 > 战斗中 > 等待开始
            # （主界面/赌斗场入场盖住整个游戏，编辑器/绳子界面只在开局前出现，所以先判断它们）
            if main_menu_active or arena_entry_active:
                phase = "menu"
            elif editor_mode:
                phase = "editor"
            elif rope_editor_active:
                phase = "rope_editor"
            elif game_ended:
                phase = "ended"
            elif 已开始:
                phase = "battle"
            else:
                phase = "idle"
            ai_log_runtime_state(
                phase, paused, log_frame_total, physics_step_total,
                battle_timer, victory_countdown, accum_time, fixed_dt,
                小球列表, rope_list, fire_zone_list,
                charge_ball_list, electric_ball_list)

        log("进入主循环：目标 {} FPS，物理步长 {:.4f} 秒，等待玩家在主界面点\"自定义模式\"".format(
            FPS, fixed_dt), "启动")
        log("显示游戏主界面：点\"自定义模式\"进入编辑/对战界面，点\"退出游戏\"关闭游戏", "启动")
        # AI 日志：进主循环前先记一份"等待开始"的完整状态，
        # 这样哪怕一局很短（比如自测 1 秒就退出），日志里也能看到当时的全部数值。
        write_ai_state_snapshot()
        while running:
            # 记录这一帧实际花了多少毫秒（clock.tick 顺便把画面锁在 FPS 帧率）。
            # 注意：物理不再直接用它，而是拿它去"攒时间"，攒够一步才走一步。
            frame_ms = clock.tick(FPS)
            # 把本帧耗时（秒）攒进 累积时间，最多攒 0.05 秒，
            # 防止电脑卡顿一下之后，物理一口气补太多步、方块瞬间猛跳。
            frame_dt = min(frame_ms / 1000.0, max_accum)

            # ---------- 赌斗场入场画面 ----------
            # 主界面点"赌斗场"后进入这张铺满窗口的画面：只处理"点按钮 / 关窗口 / ESC"。
            # 点"初级场"进入赌斗场对战；点"返回主界面"或按 ESC 回到游戏主界面。
            if arena_entry_active:
                log_frame_total += 1
                for event in pygame.event.get():
                    if event.type in (pygame.MOUSEMOTION, pygame.MOUSEBUTTONDOWN,
                                      pygame.MOUSEBUTTONUP):
                        event.pos = (event.pos[0] * 鼠标比例x,
                                     event.pos[1] * 鼠标比例y)
                    if event.type == pygame.QUIT:
                        running = False
                        log("玩家在赌斗场入场画面点了窗口右上角的叉号，准备退出", "操作")
                        set_ai_log_quit_reason("quit")
                        ai_log("E", "QUIT", "close")
                    elif event.type == pygame.KEYDOWN and event.key == pygame.K_ESCAPE:
                        # 入场画面按 ESC：回到游戏主界面（不直接退出游戏）
                        leave_arena_entry_to_main()
                    elif event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
                        if arena_primary_button_rect.collidepoint(event.pos):
                            enter_arena_battle()
                        elif arena_entry_back_button_rect.collidepoint(event.pos):
                            leave_arena_entry_to_main()
                if not running:
                    break
                screen_text_queue.clear()
                draw_arena_entry()
                pygame.transform.smoothscale(internal_screen, 窗口尺寸, screen)
                flush_screen_text()
                pygame.display.flip()
                if IS_SELF_TEST and pygame.time.get_ticks() > 1000:
                    running = False
                    log("自动测试模式：已经跑满 1 秒，自动关闭窗口", "操作")
                    ai_log("E", "TEST")
                continue

            # ---------- 游戏主界面：打开游戏后先停在这里 ----------
            # 主界面显示期间：只处理"点按钮 / 关窗口 / ESC"三种事件，
            # 物理、计时器、拖动、侧边栏等全部跳过（整局冻结在原地），
            # 所以从对局里点"主界面"回去、再点"自定义模式"可以接着玩。
            if main_menu_active:
                log_frame_total += 1   # 主界面的帧也算进"一共画了多少帧"
                for event in pygame.event.get():
                    # 窗口可能是缩小显示的：鼠标坐标先乘回逻辑坐标，
                    # 和下面正式对局的事件处理用同一套换算。
                    if event.type in (pygame.MOUSEMOTION, pygame.MOUSEBUTTONDOWN,
                                      pygame.MOUSEBUTTONUP):
                        event.pos = (event.pos[0] * 鼠标比例x,
                                     event.pos[1] * 鼠标比例y)
                    if event.type == pygame.QUIT:
                        # 点了窗口右上角的叉号：退出游戏（和在对局里一样）
                        running = False
                        log("玩家在主界面点了窗口右上角的叉号，准备退出", "操作")
                        set_ai_log_quit_reason("quit")
                        ai_log("E", "QUIT", "close")
                    elif event.type == pygame.KEYDOWN and event.key == pygame.K_ESCAPE:
                        # 主界面按 ESC：退出游戏（和对局里按 ESC 一样）
                        running = False
                        log("玩家在主界面按了 ESC 键，准备退出", "操作")
                        set_ai_log_quit_reason("esc")
                        ai_log("E", "QUIT", "esc")
                    elif event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
                        if custom_mode_button_rect.collidepoint(event.pos):
                            # 点"自定义模式"：进入原来的编辑/对战界面
                            leave_main_menu()
                        elif arena_mode_button_rect.collidepoint(event.pos):
                            # 点"赌斗场"：进入赌斗场入场画面
                            enter_arena_entry()
                        elif quit_button_rect.collidepoint(event.pos):
                            # 点"退出游戏"：关闭游戏
                            running = False
                            log("玩家在主界面点了\"退出游戏\"", "操作")
                            set_ai_log_quit_reason("quit")
                            ai_log("E", "QUIT", "close")
                if not running:
                    break     # 玩家要退出：跳出主循环，走下面的收尾流程
                # 画主界面：和游戏画面一样，先画在超采样画布上再缩小到窗口，
                # 文字最后统一画在实际窗口上（不会发虚）。
                screen_text_queue.clear()
                draw_main_menu()
                pygame.transform.smoothscale(internal_screen, 窗口尺寸, screen)
                flush_screen_text()
                pygame.display.flip()
                # 自动测试模式：主界面也照样跑满 1 秒自动退出
                if IS_SELF_TEST and pygame.time.get_ticks() > 1000:
                    running = False
                    log("自动测试模式：已经跑满 1 秒，自动关闭窗口", "操作")
                    ai_log("E", "TEST")
                continue

            # 当前模式用哪一套"开始"文字：自定义模式"开始游戏"、赌斗场"开始赌斗"。
            # 事件处理、鼠标悬停、画文字都读这一个变量，避免三处各判断一次。
            当前开始布局 = 开始布局赌斗 if arena_mode else 开始布局普通

            # 赌斗场：一场打完后等 ARENA_ROUND_BREAK_SECONDS 秒，自动开下一场。
            # 这个倒计时用真实帧时间，即使比赛已经结束（物理冻结）也照样走。
            if arena_mode and arena_next_round_timer > 0:
                arena_next_round_timer -= frame_dt
                if arena_next_round_timer <= 0:
                    arena_next_round_timer = 0.0
                    if arena_round < config.ARENA_ROUND_COUNT:
                        start_arena_round(arena_round + 1)

            # 赌斗场押注阶段：红线一直缩短，走完就自动开打；
            # 玩家选边后红线仍然继续走，只是多一个"开始对赌"可以提前开打。
            if arena_mode and arena_prebattle_active:
                arena_prebattle_timer -= frame_dt
                if arena_prebattle_timer <= 0:
                    arena_prebattle_timer = 0.0
                    start_arena_fight(auto=True)

            # 暂停时这一帧的时间不攒、也不走，整个游戏彻底冻结；
            # 恢复后从暂停的那一刻接着走，不会出现"暂停期间补跑"。
            if not paused:
                accum_time += frame_dt

            # 比赛计时器：从点"开始游戏"起累计真正运行的时间（秒）。
            # 暂停时不走；战斗结束（胜利/平局的文字已经出现）后也不再累计，停在最终值。
            if 已开始 and not paused and victory_text_image is None:
                battle_timer += frame_dt
                battle_record_tick(frame_dt)   # 作战记录的比赛计时同步往前走

            # 连接失败提示文字倒计时：时间到了就自动消失。
            if rope_warning_timer > 0:
                rope_warning_timer -= frame_dt
                if rope_warning_timer <= 0:
                    rope_warning_text = None
                    rope_warning_ball = None
            # 作战记录按钮旁边的提示文字（"已经完成标记"）：显示几秒后自动消失
            if battle_record_hint_timer > 0:
                battle_record_hint_timer -= frame_dt
                if battle_record_hint_timer <= 0:
                    battle_record_hint_text = ""

            # --- 侧边栏：每帧重新排一次方块属性详情和存活方块名单，并更新可滚动范围 ---
            # 这样编辑器里增删方块、按 A~D/Q 改阵营、战斗中阵亡，名单都会立刻更新；
            # 被选中的方块如果已经阵亡/被回收，详情自动清空。
            if (current_detail_ball is not None
                    and not any(球 is current_detail_ball for 球 in 小球列表)):
                current_detail_ball = None
                expanded_detail_keys.clear()
            if sidebar_detail_expanded:
                sidebar_detail_lines, sidebar_detail_height, sidebar_clickable_rows = \
                    build_sidebar_detail_layout(current_detail_ball)
            else:
                sidebar_detail_lines, sidebar_detail_height, sidebar_clickable_rows = [], 0.0, []
            sidebar_sections, sidebar_roster_height = build_sidebar_sections()
            # 内容高度 = "存活方块"标题行（始终有）+ 名单卡片（展开时）+ 详情卡片（展开时）。
            sidebar_content_height = config.SIDEBAR_TOGGLE_ROW_HEIGHT
            if sidebar_roster_expanded:
                sidebar_content_height += (config.SIDEBAR_CONTENT_MARGIN
                                           + sidebar_roster_height)
            if sidebar_detail_height > 0:
                sidebar_content_height += (sidebar_detail_height
                                           + config.SIDEBAR_SECTION_GAP)
            sidebar_max_scroll = max(0.0,
                                     sidebar_content_height - sidebar_view_rect.height)
            sidebar_scroll = min(max(sidebar_scroll, 0.0), sidebar_max_scroll)
            # 技能名/特殊效果名/buff 名的点击矩形：详情卡固定在内容区最上面，
            # 所以卡片顶部 = 内容区顶端 − 滚动量；行内记录的 relative_y 已经含卡片内边距。
            sidebar_detail_hitboxes = []
            if sidebar_detail_expanded and current_detail_ball is not None:
                detail_card_top = sidebar_view_rect.y - sidebar_scroll
                skill_rect_x = sidebar_view_rect.x + config.SIDEBAR_CARD_PADDING
                skill_rect_width = (sidebar_view_rect.width
                                    - config.SIDEBAR_CARD_PADDING * 2)
                for detail_key, relative_y, line_height in sidebar_clickable_rows:
                    sidebar_detail_hitboxes.append((
                        detail_key,
                        pygame.Rect(skill_rect_x, detail_card_top + relative_y,
                                    skill_rect_width, line_height)))
            # "存活方块"标题行在滚动内容里的位置（和 draw_sidebar 的排法一致）：
            # 有详情卡时它在详情卡下面，没有详情卡时它在内容区最上面。
            sidebar_roster_header_y = sidebar_view_rect.y - sidebar_scroll
            if sidebar_detail_height > 0:
                sidebar_roster_header_y += (sidebar_detail_height
                                            + config.SIDEBAR_SECTION_GAP)
            sidebar_roster_header_rect = pygame.Rect(
                sidebar_view_rect.x, sidebar_roster_header_y,
                sidebar_view_rect.width, config.SIDEBAR_TOGGLE_ROW_HEIGHT)

            # --- 处理事件：鼠标点击、关闭窗口 ---
            # 先假设鼠标不在判定区里（每帧重新判断）
            鼠标在判定区 = False
            for event in pygame.event.get():
                # 窗口是缩小显示的：鼠标事件里的坐标是"实际窗口像素"，
                # 先在这里统一乘回逻辑坐标，后面所有"点在哪个按钮/方块上"
                # 的判断才能和游戏逻辑用同一套坐标（逻辑坐标）。
                if event.type in (pygame.MOUSEMOTION, pygame.MOUSEBUTTONDOWN,
                                  pygame.MOUSEBUTTONUP):
                    event.pos = (event.pos[0] * 鼠标比例x,
                                 event.pos[1] * 鼠标比例y)
                # ---- 侧边栏拖动：按住内容区上下拖 / 按住滚动条滑块拖 ----
                # 这两件事和后面的"拖动方块、点按钮"完全独立，所以单独处理，
                # 处理完不再进入下面的事件判断链（用 continue 跳过这一条事件）。
                if event.type == pygame.MOUSEMOTION and sidebar_drag is not None:
                    drag_dy = event.pos[1] - sidebar_drag["start_y"]
                    if sidebar_drag["mode"] == "content":
                        # 拖内容：鼠标往下拖 = 内容跟着往下走 = 滚动量变小。
                        sidebar_scroll = sidebar_drag["start_scroll"] - drag_dy
                    else:
                        # 拖滑块：按滑块能移动的距离，把拖动像素换算成滚动量。
                        travel = max(1.0, sidebar_scrollbar_track_rect.height
                                     - sidebar_scrollbar_thumb_rect.height)
                        sidebar_scroll = (sidebar_drag["start_scroll"]
                                          + drag_dy * sidebar_max_scroll / travel)
                    sidebar_scroll = min(max(sidebar_scroll, 0.0), sidebar_max_scroll)
                    continue
                if event.type == pygame.QUIT:   # 用户点了窗口的叉号
                    running = False             # 退出主循环
                    log("玩家点了窗口右上角的叉号，准备退出", "操作")
                    set_ai_log_quit_reason("quit")     # Q 行原因：点叉号
                    ai_log("E", "QUIT", "close")
                elif event.type == pygame.KEYDOWN and event.key == pygame.K_ESCAPE:
                    running = False             # 按 ESC 键也能退出
                    log("玩家按了 ESC 键，准备退出", "操作")
                    set_ai_log_quit_reason("esc")      # Q 行原因：ESC（以前永远写 quit）
                    ai_log("E", "QUIT", "esc")
                elif event.type == pygame.KEYDOWN:
                    # 还没开始游戏时：鼠标放到某个方块上，
                    #   按 A/B/C/D 键 → 把它编入 A/B/C/D 队（贴图边缘出现
                    #                    一圈半透明的队伍颜色边框）；
                    #   按 Q 键     → 让它离开队伍（边框消失）。
                    # 开始游戏后按键无效（队伍在开局前定好，开打后不能再改）。
                    if not 已开始:
                        hover_ball = 找到被点中的球(逻辑鼠标位置())
                        if hover_ball is not None:
                            if event.key in team_key_map:
                                # 如果是电极正/负极方块，一对方块必须一起加入同一个队伍
                                if hover_ball.get("electrode_partner") is not None:
                                    apply_team_to_electrode_pair(
                                        hover_ball, team_key_map[event.key])
                                else:
                                    set_ball_team(hover_ball, team_key_map[event.key])
                                log("编队：{} 加入 {} 队".format(
                                    hover_ball["display_name"], team_key_map[event.key]), "操作")
                            elif event.key == pygame.K_q:
                                # 电极正/负极方块按 Q 离队时，一对一起回到隐藏电极阵营
                                if hover_ball.get("electrode_partner") is not None:
                                    apply_team_to_electrode_pair(hover_ball, None)
                                else:
                                    set_ball_team(hover_ball, None)
                                log("编队：{} 离开队伍".format(
                                    hover_ball["display_name"]), "操作")
                elif event.type == pygame.MOUSEWHEEL:
                    # ---- 鼠标滚轮：指在侧边栏上时上下滚动名单 ----
                    # MOUSEWHEEL 事件本身不带可靠的鼠标坐标，这里读当前鼠标位置
                    # 换算成逻辑坐标。event.y > 0 = 向上滚，所以滚动量要减。
                    wheel_x, wheel_y = 逻辑鼠标位置()
                    if (sidebar_rect.collidepoint((wheel_x, wheel_y))
                            and sidebar_max_scroll > 0):
                        sidebar_scroll -= event.y * config.SIDEBAR_SCROLL_STEP
                        sidebar_scroll = min(max(sidebar_scroll, 0.0),
                                             sidebar_max_scroll)
                elif event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
                    # ---- "主界面"按钮（面板左上角、暂停/返回按钮右边）----
                    # 普通界面、图鉴编辑器、绳子编辑器里都显示；点它回到游戏主界面。
                    # 这一局的数据原样保留（主界面显示期间物理不跑），
                    # 再点"自定义模式"就能接着玩。
                    # 赌斗场里不显示这个按钮（只留左上角那个灰色"返回"）。
                    if not arena_mode and home_button_rect.collidepoint(event.pos):
                        enter_main_menu()
                    # ---- 赌斗场左上角的"返回"按钮 ----
                    # 场次进行中一直是灰色、点了没反应；三场打完后才真的回到入场画面。
                    elif arena_mode and arena_back_button_rect.collidepoint(event.pos):
                        if arena_finished:
                            exit_arena_to_entry()
                    # ---- 侧边栏：先看是不是点了"方块属性：▼"或"存活方块：▼"标题行 ----
                    # 点"方块属性"标题行 = 展开/收起详情卡片；收起后旋转变为▲。
                    elif sidebar_rect.collidepoint(event.pos):
                        if sidebar_toggle_rect.collidepoint(event.pos):
                            sidebar_detail_expanded = not sidebar_detail_expanded
                            sidebar_scroll = 0.0
                            sidebar_drag = None
                        elif (sidebar_roster_header_rect.collidepoint(event.pos)
                              and sidebar_view_rect.collidepoint(event.pos)):
                            # 点"存活方块"标题行：只收起/展开名单卡片，
                            # 上面的"方块属性"详情不受影响。
                            sidebar_roster_expanded = not sidebar_roster_expanded
                            sidebar_drag = None
                        elif (sidebar_view_rect.collidepoint(event.pos)
                              and any(hit_rect.collidepoint(event.pos)
                                      for _detail_key, hit_rect in sidebar_detail_hitboxes)):
                            # 点技能名/特殊效果名/buff 名：展开/收起它的说明框。
                            # 名字本身的颜色、背景不改，只在下面多/少一个框。
                            for detail_key, hit_rect in sidebar_detail_hitboxes:
                                if hit_rect.collidepoint(event.pos):
                                    if detail_key in expanded_detail_keys:
                                        expanded_detail_keys.discard(detail_key)
                                    else:
                                        expanded_detail_keys.add(detail_key)
                                    break
                            sidebar_drag = None
                        elif sidebar_max_scroll > 0:
                            if sidebar_scrollbar_thumb_rect.collidepoint(event.pos):
                                sidebar_drag = {
                                    "mode": "thumb",
                                    "start_y": event.pos[1],
                                    "start_scroll": sidebar_scroll,
                                }
                            elif sidebar_scrollbar_track_rect.collidepoint(event.pos):
                                # 点滚动条空白轨道：先把滑块中心跳到点击位置，再开始拖。
                                travel = max(1.0, sidebar_scrollbar_track_rect.height
                                             - sidebar_scrollbar_thumb_rect.height)
                                click_offset = (event.pos[1]
                                                - sidebar_scrollbar_track_rect.y
                                                - sidebar_scrollbar_thumb_rect.height / 2)
                                sidebar_scroll = (click_offset / travel
                                                  * sidebar_max_scroll)
                                sidebar_scroll = min(max(sidebar_scroll, 0.0),
                                                     sidebar_max_scroll)
                                sidebar_drag = {
                                    "mode": "thumb",
                                    "start_y": event.pos[1],
                                    "start_scroll": sidebar_scroll,
                                }
                            elif sidebar_view_rect.collidepoint(event.pos):
                                sidebar_drag = {
                                    "mode": "content",
                                    "start_y": event.pos[1],
                                    "start_scroll": sidebar_scroll,
                                }
                    # ---- 处理"重置按钮" ----
                    # 任何时候（没开局 / 战斗中 / 暂停中 / 已经打完）都能点：
                    # 点一下 = 整局回到"刚打开游戏"的样子，窗口不关闭。
                    # 图鉴编辑器/绳子编辑器打开时不显示这个按钮，点了也不算。
                    elif (not arena_mode and not editor_mode and not rope_editor_active
                            and reset_button_rect.collidepoint(event.pos)):
                        reset_game()
                    # ---- 处理"暂停按钮" ----
                    # 只有"比赛进行中"（已点开始、还没打出结局文字）点它才有效：
                    # 点击一下 = 暂停（战场、计时器、结局倒计时、伤害数字全部冻结），
                    # 再点一下 = 恢复正常。没开局 / 已经打完时点了没反应。
                    elif (not arena_mode and 已开始 and victory_text_image is None
                            and pause_button_rect.collidepoint(event.pos)):
                        paused = not paused
                        log("点暂停按钮：{}".format(
                            "比赛暂停（战场、计时器、结局倒计时全部冻结）"
                            if paused else "比赛继续"), "操作")
                        # AI 日志：E 行 PAUSE / RESUME = 暂停 / 继续
                        ai_log("E", "PAUSE" if paused else "RESUME")
                        # AI 日志：暂停/继续那一刻的完整状态快照（paused 列会跟着变）
                        write_ai_state_snapshot()
                    # ---- 赌斗场战斗阶段的"暂停"按钮（在返回按钮右边）----
                    # 押注阶段没有这个按钮；开打之后和普通模式一样可以暂停/继续。
                    elif (arena_mode and 已开始 and victory_text_image is None
                            and arena_pause_button_rect.collidepoint(event.pos)):
                        paused = not paused
                        log("点暂停按钮：{}".format(
                            "比赛暂停（战场、计时器、结局倒计时全部冻结）"
                            if paused else "比赛继续"), "操作")
                        ai_log("E", "PAUSE" if paused else "RESUME")
                        write_ai_state_snapshot()
                    # ---- 处理"作战记录"按钮（面板正中间，战斗开始后才出现）----
                    # 还没开始记录 → 建一份 .md 作战记录（把比赛开始以来的过程先补写出来）；
                    # 已经开始记录 → 在当前时刻插一条"第 x 次标记"，旁边弹出提示（按钮不消失）。
                    elif (battle_record_has_battle() and not editor_mode
                            and not rope_editor_active
                            and battle_record_button_rect.collidepoint(event.pos)):
                        if battle_record_is_active():
                            mark_index = battle_record_mark()
                            if mark_index > 0:
                                battle_record_hint_text = config.BATTLE_RECORD_MARK_HINT_TEXT
                                battle_record_hint_timer = config.BATTLE_RECORD_HINT_SECONDS
                                log("作战记录：第 {} 次标记".format(mark_index), "操作")
                        else:
                            record_ok, record_message = battle_record_start()
                            if record_ok:
                                log("作战记录：开始记录（{}）".format(record_message), "操作")
                                battle_record_hint_text = ""
                                battle_record_hint_timer = 0.0
                            else:
                                log("作战记录：创建失败（{}）".format(record_message), "错误")
                                battle_record_hint_text = config.BATTLE_RECORD_FAIL_TEXT
                                battle_record_hint_timer = config.BATTLE_RECORD_HINT_SECONDS
                    elif not 已开始:
                        # ---- 还没开始游戏时的鼠标点击 ----
                        if arena_mode:
                            if arena_prebattle_active:
                                # ---- 押注阶段：左右"就你了" + 选完后的"开始对赌" ----
                                if (arena_selected_side is None
                                        and arena_bet_a_button_rect.collidepoint(
                                            event.pos)):
                                    select_arena_side("A")
                                elif (arena_selected_side is None
                                      and arena_bet_b_button_rect.collidepoint(
                                          event.pos)):
                                    select_arena_side("B")
                                elif (arena_selected_side is not None
                                      and arena_start_fight_button_rect.collidepoint(
                                          event.pos)):
                                    start_arena_fight()
                                else:
                                    # 点战场里的方块：只查看属性，不拖动（押注阶段方块不动）
                                    clicked_ball = 找到被点中的球(event.pos)
                                    if clicked_ball is not None:
                                        if clicked_ball is not current_detail_ball:
                                            expanded_detail_keys.clear()
                                        current_detail_ball = clicked_ball
                                        sidebar_detail_expanded = True
                                        sidebar_scroll = 0.0
                                        sidebar_drag = None
                            else:
                                # 第 1 场还没生成：点平台中间的"开始赌斗"生成阵容
                                if 当前开始布局["rect"].collidepoint(event.pos):
                                    start_arena_round(1)
                        elif editor_mode:
                            # ---- 图鉴编辑器界面里 ----
                            # 1. 点"返回" → 关掉编辑器，面板恢复原样（暂停、计时器等）；
                            # 2. 点图鉴格子里的方块 → 按住拖进战场（松手时在落点生成新方块）；
                            # 3. 点战场里的方块 → 按住拖走（可拖进面板回收，也可松手挪位置）；
                            # 4. 点"开始游戏" → 直接开战（编辑器自动关闭）。
                            if back_button_rect.collidepoint(event.pos):
                                editor_mode = False
                                drag_template = None
                                palette_tiles[:] = []
                                log("退出图鉴编辑器，回到普通面板", "操作")
                                ai_log("E", "ED_OFF")
                            elif drag_template is None and 被拖动的球 is None:
                                tile = find_palette_tile(event.pos)
                                if tile is not None:
                                    drag_template = tile       # 开始拖图鉴方块
                                else:
                                    点中的球 = 找到被点中的球(event.pos)
                                    if 点中的球 is not None:
                                        # 长按选中那一刻起，方块"碰撞箱临时失效"：
                                        # 拖动时会跳过碰撞/墙壁判定（见 拖动小球 的 自由模式）
                                        被拖动的球 = 点中的球
                                        显示坐标的球 = 点中的球  # 这个方块的坐标从此显示在右上角
                                        log("开始拖动方块：{}".format(
                                            点中的球["display_name"]), "操作")
                                    elif 当前开始布局["rect"].collidepoint(event.pos):
                                        # 编辑器里点"开始游戏"：直接开战（编辑器自动关掉）
                                        start_battle()
                        elif rope_editor_active:
                            # ---- 绳子选择/连接界面 ----
                            # 点"返回"：连接状态下先回到选择绳子界面；选择界面下才退出到主面板。
                            if back_button_rect.collidepoint(event.pos):
                                if rope_mode == "connecting":
                                    rope_mode = "selecting"
                                    selected_rope_id = None
                                    first_rope_ball = None
                                    rope_warning_text = None
                                    rope_warning_ball = None
                                    rope_warning_timer = 0.0
                                    log("绳子编辑器：取消这次连接，回到选择绳子界面", "操作")
                                else:
                                    rope_editor_active = False
                                    rope_mode = None
                                    selected_rope_id = None
                                    rope_palette[:] = []
                                    first_rope_ball = None
                                    rope_warning_text = None
                                    rope_warning_ball = None
                                    rope_warning_timer = 0.0
                                    log("退出绳子编辑器，回到普通面板", "操作")
                                    ai_log("E", "RE_OFF")
                            elif rope_mode == "selecting":
                                # 选择绳子阶段：点一个绳子格子，进入连接状态。
                                rope_tile = find_rope_palette_tile(event.pos)
                                if rope_tile is not None:
                                    selected_rope_id = rope_tile["id"]
                                    rope_mode = "connecting"
                                    first_rope_ball = None
                                    rope_warning_text = None
                                    rope_warning_ball = None
                                    rope_warning_timer = 0.0
                                    log("绳子编辑器：选中绳子「{}」，接下来依次点两个方块的连接".format(
                                        rope_tile["id"]), "操作")
                                elif 当前开始布局["rect"].collidepoint(event.pos):
                                    start_battle()
                            elif rope_mode == "connecting":
                                # 连接状态：依次点击 2 个方块。
                                点中的球 = 找到被点中的球(event.pos)
                                if 点中的球 is not None:
                                    if first_rope_ball is None:
                                        first_rope_ball = 点中的球
                                    elif 点中的球 is first_rope_ball:
                                        pass  # 同一个方块不能自己连自己，继续等待
                                    elif has_same_rope_between(
                                            selected_rope_id, first_rope_ball, 点中的球):
                                        # 这两个方块已经被同一种绳子连接：提示不要重复添加。
                                        rope_warning_text = config.ROPE_DUPLICATE_WARNING_TEXT
                                        rope_warning_ball = 点中的球
                                        rope_warning_timer = config.ROPE_WARNING_DURATION
                                        log("绳子连接失败：{} 和 {} 之间已经有这种绳子了（重复连接）".format(
                                            first_rope_ball["display_name"],
                                            点中的球["display_name"]), "操作")
                                        # AI 日志：E 行 ROPE_X = 连接失败（原因 dup = 重复连接）
                                        ai_log("E", "ROPE_X", first_rope_ball.get("log_id", 0),
                                               点中的球.get("log_id", 0), "dup")
                                        first_rope_ball = None
                                    elif rope_teams_compatible(first_rope_ball, 点中的球):
                                        # 阵营相容（同阵营，或者其中一方没有阵营）：
                                        # 创建绳子，然后回到“选择绳子”界面，方便继续创建更多绳子。
                                        log("绳子连接成功：{} ←→ {}（绳子「{}」）".format(
                                            first_rope_ball["display_name"],
                                            点中的球["display_name"], selected_rope_id), "操作")
                                        create_rope(selected_rope_id,
                                                    first_rope_ball, 点中的球)
                                        rope_editor_active = True
                                        rope_mode = "selecting"
                                        selected_rope_id = None
                                        # 保留/重建绳子选择格子，不能清空，否则选择界面没东西可选。
                                        rope_palette[:] = build_rope_palette()
                                        first_rope_ball = None
                                        rope_warning_text = None
                                        rope_warning_ball = None
                                        rope_warning_timer = 0.0
                                    else:
                                        # 不同阵营：在最后一次点击的方块旁边提示。
                                        rope_warning_text = config.ROPE_WARNING_TEXT
                                        rope_warning_ball = 点中的球
                                        rope_warning_timer = config.ROPE_WARNING_DURATION
                                        log("绳子连接失败：{} 和 {} 阵营不同".format(
                                            first_rope_ball["display_name"],
                                            点中的球["display_name"]), "操作")
                                        # AI 日志：E 行 ROPE_X = 连接失败（原因 team = 阵营不同）
                                        ai_log("E", "ROPE_X", first_rope_ball.get("log_id", 0),
                                               点中的球.get("log_id", 0), "team")
                                        first_rope_ball = None
                                elif 当前开始布局["rect"].collidepoint(event.pos):
                                    start_battle()
                        else:
                            # ---- 普通界面 ----
                            # 先看是否点中了面板左下角的"创建方块/创建绳子"按钮
                            #（只有还没开始游戏时可用）→ 进入对应编辑器
                            if rope_create_button_rect.collidepoint(event.pos):
                                rope_editor_active = True
                                rope_mode = "selecting"
                                selected_rope_id = None
                                rope_palette[:] = build_rope_palette()
                                first_rope_ball = None
                                rope_warning_text = None
                                rope_warning_ball = None
                                rope_warning_timer = 0.0
                                log("进入绳子编辑器（选择绳子界面）", "操作")
                                ai_log("E", "RE_ON")
                            elif create_button_rect.collidepoint(event.pos):
                                editor_mode = True
                                palette_tiles[:] = build_palette_tiles()
                                log("进入图鉴编辑器（创建方块界面）", "操作")
                                ai_log("E", "ED_ON")
                            else:
                                # 再看鼠标是否点中了某个方块。
                                # 点中了 → 按住它拖动（方块会朝鼠标的方向缓缓移动过去）。
                                点中的球 = 找到被点中的球(event.pos)
                                if 点中的球 is not None:
                                    被拖动的球 = 点中的球
                                    显示坐标的球 = 点中的球  # 这个方块的坐标从此显示在右上角
                                    log("开始拖动方块：{}".format(
                                        点中的球["display_name"]), "操作")
                                elif 当前开始布局["rect"].collidepoint(event.pos):
                                    # 没有点中任何方块、并且鼠标点在"开始游戏"判定区里，
                                    # 就开始游戏：文字消失，所有方块获得随机方向开始运动。
                                    start_battle()
                    elif 已开始:
                        # ---- 战斗开始后：点战场里的方块 = 选中它 ----
                        # 侧边栏"方块属性"详情卡片会显示它的生命、攻击、技能、buff、标签等；
                        # 点空地不清空，方便观战时一直盯着同一个方块看。
                        clicked_ball = 找到被点中的球(event.pos)
                        if clicked_ball is not None:
                            if clicked_ball is not current_detail_ball:
                                # 换了一个方块：上一个方块展开的所有说明框收起。
                                expanded_detail_keys.clear()
                            current_detail_ball = clicked_ball
                            sidebar_detail_expanded = True
                            sidebar_scroll = 0.0
                            sidebar_drag = None
                elif event.type == pygame.MOUSEBUTTONUP and event.button == 1:
                    # 松开鼠标左键：结束拖动。编辑器里会根据松手的位置
                    # 决定"生成新方块 / 回收方块 / 只是停下来"（见 handle_drag_release）。
                    # 用事件自带的坐标（而不是 pygame.mouse.get_pos()）：
                    # 真实鼠标操作两者一样，但这样逻辑也不依赖全局鼠标状态，
                    # 测试时直接给事件坐标就能精确模拟"在哪松手"。
                    if sidebar_drag is not None:
                        # 侧边栏拖动结束：只清拖动状态，不碰战场上的方块。
                        sidebar_drag = None
                    else:
                        handle_drag_release(event.pos)

            # 保险：侧边栏拖动时如果没收到松开事件，只要左键实际已松开就结束拖动。
            if sidebar_drag is not None and not pygame.mouse.get_pressed()[0]:
                sidebar_drag = None
            # 保险：万一鼠标松开事件没收到（比如在窗口外面松开的），
            # 只要左键实际已经松开，就自动结束拖动（编辑器里照样按松手位置
            # 决定"生成/回收/停在原地"，见 handle_drag_release），
            # 防止方块一直粘着鼠标。
            if ((被拖动的球 is not None or drag_template is not None)
                    and not pygame.mouse.get_pressed()[0]):
                handle_drag_release()

            # --- 拖动：被按住的方块朝鼠标方向移动 ---
            # 没开始游戏时，按住方块拖动：方块会朝鼠标的方向缓缓移动过去。
            # 普通界面：路上撞到墙壁或别的碰撞箱不会穿模，而是顶着边缘朝侧边滑过去；
            # 图鉴编辑器里：自由模式（长按选中时碰撞箱临时失效）——不受墙和方块
            # 阻挡，可以直接拖进面板（拖进面板松手 = 从战场回收）。
            # dt 用这一帧的真实耗时（秒），这样移动速度不会因帧率而忽快忽慢。
            if 被拖动的球 is not None and not 已开始:
                拖动小球(被拖动的球, min(frame_ms / 1000.0, max_accum),
                         自由模式=editor_mode)

            # --- 判断鼠标是否在判定区里（决定文字要不要变暗） ---
            # 押注阶段不显示"开始赌斗"，所以也不做这个判定。
            if not 已开始 and not (arena_mode and arena_prebattle_active):
                鼠标在判定区 = 当前开始布局["rect"].collidepoint(逻辑鼠标位置())
            else:
                鼠标在判定区 = False

            # --- 判断鼠标是否指在"暂停按钮"上（决定按钮悬停变色） ---
            # 只有"比赛进行中"时按钮才有悬停效果；点开始前/打完后按钮是灰的，不需要。
            pause_hover = (已开始 and victory_text_image is None
                           and pause_button_rect.collidepoint(逻辑鼠标位置()))

            # --- 物理：按固定步长让所有方块前进 ---
            # 攒够 1/60 秒就走一小步；如果上一帧卡顿攒得多了，这里会连走几步，
            # 每一步方块走的路程严格相同，所以速度恒定时方块匀速前进、不会忽快忽慢，
            # 慢速爬行时画面看起来就是均匀的移动，不再一顿一顿。
            # 日志快照（两种日志共用同一份快照，省一次遍历）：
            # 谁会用到就拍一张 —— 人类可读日志要"战斗细节"时用它，AI 日志开着时也用它。
            # 快照 = 这一步之前每个方块的生命值、状态、尺寸、队伍；走完物理后各自对比输出。
            # 注意：快照是**每个物理步**拍一张（放在 while 里面），不是每帧一张 ——
            # 卡顿帧一帧会连走两三步，如果按帧拍，两步的掉血/回血会被合并成一条净变化，
            # 一步掉血、下一步回血的净变化甚至是 0、整条 D 行都不见了（检查报告 M11）。
            need_log_snapshot = ((_LOG_FILE is not None and config.LOG_BATTLE_EVENTS)
                                 or _AI_LOG_FILE is not None)
            while accum_time >= fixed_dt:
                # 暂停时：既不调用 step_physics（方块全冻住），也把攒下的物理时间
                # 丢掉（防止恢复时"把暂停期间的时间一次补跑"，反而跳大段皮）。
                if 已开始 and victory_text_image is None and not paused:
                    log_snapshot = (log_snapshot_balls(小球列表)
                                    if need_log_snapshot else None)
                    step_physics(fixed_dt)   # 走一小步：移动 + 撞墙 + 互碰 + 扣血
                    physics_step_total += 1  # 真正走了一步物理（Y 行 G 子行用它表示"代码跑到哪了"）
                    # 日志：把这一步物理里发生的战斗事件写出去（没开日志时这里是空动作）
                    if log_snapshot is not None:
                        if _LOG_FILE is not None and config.LOG_BATTLE_EVENTS:
                            log_ball_changes(log_snapshot, 小球列表)      # 人类可读日志
                        ai_log_ball_changes(log_snapshot, 小球列表)        # AI 日志（没开时是空动作）
                        log_snapshot = None
                accum_time -= fixed_dt

            # --- 结局判定：场上只剩"1 个势力"时，进入"结局倒计时" ---
            # 势力怎么算（新规则，有阵营时）：
            #   每个还有成员存活的队伍 = 1 个势力；
            #   每个没队伍的方块 = 1 个势力。
            # 所以"最后只剩 A 队 3 个方块"= 1 个势力 → 倒计时结束显示"A队胜利了！"；
            # "最后只剩 1 个没队伍的方块"= 1 个势力 → 显示"xx胜利了！"；
            # "一个势力都不剩"（同归于尽）→ 显示"平局"。
            # 无任何队伍时这套算法和原来一样：1 个方块 = 1 个势力。
            # 每次有方块死亡后都会检查一次（victory_countdown == -1
            # 表示还没进入过结局，只触发一次）。
            if 已开始 and not game_ended and victory_countdown == -1:
                # 现在还有成员存活的队伍集合（例：{"A", "C"} = A队、C队都还活着）
                alive_teams = {球["team"] for 球 in 小球列表 if 球["team"] is not None}
                # 现在还没队伍的方块数量（每个算 1 个势力）
                lone_ball_count = sum(1 for 球 in 小球列表 if 球["team"] is None)
                # 场上总的势力数 = 存活队伍数 + 散方块数
                side_count = len(alive_teams) + lone_ball_count
                if side_count == 1:
                    # 只剩 1 个势力：要么是某个队伍，要么是 1 个散方块。
                    # （队伍和散方块不会同时存在——那至少是 2 个势力。）
                    if len(alive_teams) == 1:
                        # 最后活着的势力是一个队伍 → 记下队伍字母
                        # （倒计时结束时它还有存活的方块，就显示"xx队胜利了！"）
                        victory_side = ("team", alive_teams.pop())
                    else:
                        # 最后活着的势力是唯一一个没队伍的方块 → 记下它
                        victory_side = ("ball", 小球列表[0])
                    victory_countdown = config.VICTORY_DELAY  # 开始倒计时（秒数在 config.py 里调）
                    log("场上只剩 1 个势力了，进入 {} 秒结局倒计时".format(
                        config.VICTORY_DELAY), "战斗")
                    # AI 日志：W 行 CD = 进入结局倒计时
                    ai_log("W", "CD", "{:.2f}".format(config.VICTORY_DELAY))
                    # 作战记录：结局倒计时开始
                    battle_record_event("场上只剩 1 个势力了，进入 {} 秒结局倒计时".format(
                        _br_number(config.VICTORY_DELAY)))
                elif side_count == 0:
                    victory_side = None                     # 一个势力都不剩 = 平局
                    victory_countdown = config.VICTORY_DELAY
                    log("场上一个方块都不剩了，进入 {} 秒结局倒计时（同归于尽 = 平局）".format(
                        config.VICTORY_DELAY), "战斗")
                    ai_log("W", "CD", "{:.2f}".format(config.VICTORY_DELAY))
                    battle_record_event(
                        "场上一个方块都不剩了（同归于尽），进入 {} 秒结局倒计时".format(
                            _br_number(config.VICTORY_DELAY)))

            # --- 赌斗场：一场打太久（例如高价彩蛋"靶子"血太厚、双方都打不死）时，
            #     按两边剩余生命比例判胜负，避免三场流程永远卡住。 ---
            # 只在赌斗场生效，不影响自定义模式；时间上限在 config.ARENA_ROUND_MAX_SECONDS。
            if (arena_mode and 已开始 and not game_ended and victory_countdown == -1
                    and battle_timer >= config.ARENA_ROUND_MAX_SECONDS):
                side_a = [球 for 球 in 小球列表 if 球.get("team") == "A"]
                side_b = [球 for 球 in 小球列表 if 球.get("team") == "B"]
                max_a = sum(max(0.0, 球["max_hp"]) for 球 in side_a)
                max_b = sum(max(0.0, 球["max_hp"]) for 球 in side_b)
                ratio_a = (sum(max(0.0, 球["hp"]) for 球 in side_a) / max_a
                           if max_a > 0 else 0.0)
                ratio_b = (sum(max(0.0, 球["hp"]) for 球 in side_b) / max_b
                           if max_b > 0 else 0.0)
                if abs(ratio_a - ratio_b) <= 1e-9:
                    victory_side = None
                    timeout_text = "平局"
                elif ratio_a > ratio_b:
                    victory_side = ("team", "A")
                    timeout_text = "A 方胜"
                else:
                    victory_side = ("team", "B")
                    timeout_text = "B 方胜"
                victory_countdown = config.VICTORY_DELAY
                log("赌斗场第 {} 场超时（{:.1f} 秒），按剩余生命比例判定："
                    "A 方 {:.1%}、B 方 {:.1%} → {}".format(
                        arena_round, battle_timer, ratio_a, ratio_b, timeout_text),
                    "战斗")
                ai_log("W", "CD", "{:.2f}".format(config.VICTORY_DELAY))
                battle_record_event(
                    "赌斗场第 {} 场超时，按剩余生命比例判定："
                    "A 方 {:.1%}、B 方 {:.1%} → {}".format(
                        arena_round, ratio_a, ratio_b, timeout_text))

            # 倒计时：每帧扣掉真实经过的时间，扣完就显示"xx胜利了！"或"平局"并冻结游戏。
            # 倒计时期间游戏照常运行：剩下来的那个方块（如果有）还能继续在场上乱跑。
            # 暂停时倒计时不走（整个游戏冻结，结局判定也一起暂停）。
            if victory_countdown >= 0:
                if not paused:
                    victory_countdown -= frame_dt
                if victory_countdown <= 0:
                    victory_countdown = -1.0   # 倒计时结束，改成 -1 从此不再进入这个分支
                    game_ended = True          # 结局结束：游戏冻结，不再判定
                    # 倒计时结束那一刻判定输赢：
                    #   胜利者是队伍 → 队里还有存活的方块 → "xx队胜利了！"；
                    #   胜利者是散方块 → 它还活着 → "xx胜利了！"；
                    #   否则（倒计时中途最后的人也没了 / 一开始就没人）→ "平局"。
                    winner_name = None
                    if victory_side is not None:
                        if victory_side[0] == "team":
                            # 队伍胜利：只要还有任何一个队友活着就算赢（不管剩几个）
                            if any(球["team"] == victory_side[1] for 球 in 小球列表):
                                winner_name = faction_display_name(victory_side[1])
                        else:
                            # 散方块胜利：它自己还活着才算赢
                            if victory_side[1] in 小球列表:
                                winner_name = victory_side[1]["display_name"]
                    if winner_name is not None:
                        # 胜利文字（"xx胜利了！"，颜色在 config.py 里调）：
                        # 只记住文字内容和颜色，画画面时交给 ptext 画。
                        victory_text_image = (
                            "{}胜利了！".format(winner_name), config.VICTORY_TEXT_COLOR)
                    else:
                        # 平局文字（颜色在 config.py 里调）
                        victory_text_image = ("平局", config.DRAW_TEXT_COLOR)
                    # 运行日志：记下最终结局（谁赢了/平局、比赛一共打了多久、还剩几个方块）
                    log("结局：{}（比赛用时 {}，场上还剩 {} 个方块）".format(
                        victory_text_image[0], format_battle_time(battle_timer),
                        len(小球列表)), "战斗")
                    # AI 日志：W 行 WIN/DRAW = 最终结局（赢家名字或平局 + 比赛用时秒数）
                    if winner_name is not None:
                        ai_log("W", "WIN", winner_name, "{:.2f}".format(battle_timer))
                    else:
                        ai_log("W", "DRAW", "{:.2f}".format(battle_timer))
                    # 作战记录：最终结局（人类可读）
                    if winner_name is not None:
                        battle_record_event("**结局：{}胜利了！**（比赛用时 {}）".format(
                            winner_name, format_battle_time(battle_timer)))
                    else:
                        battle_record_event("**结局：平局**（比赛用时 {}）".format(
                            format_battle_time(battle_timer)))
                    # ---- 赌斗场：记下这一场谁赢，并决定"开下一场"还是"三场打完" ----
                    if arena_mode and arena_round > 0:
                        if (winner_name is not None and victory_side is not None
                                and victory_side[0] == "team"
                                and victory_side[1] in ("A", "B")):
                            arena_wins[victory_side[1]] += 1
                            round_winner = victory_side[1]
                        else:
                            arena_wins["draw"] += 1
                            round_winner = None
                        # ---- 本场奖励：x 金币本身；押对 +x、押错 -x、平局/没选边 0 ----
                        reward_index = max(0, min(len(config.ARENA_BET_COINS) - 1,
                                                  arena_round - 1))
                        round_reward = int(config.ARENA_BET_COINS[reward_index])
                        if arena_round_bet_side is None:
                            round_delta = 0
                            reward_note = "没选边"
                        elif round_winner is None:
                            round_delta = 0
                            reward_note = "平局"
                        elif arena_round_bet_side == round_winner:
                            round_delta = round_reward
                            reward_note = "押对"
                        else:
                            round_delta = -round_reward
                            reward_note = "押错"
                        arena_reward_total += round_delta
                        log("赌斗场第 {} 场：押注 {} 方，结果 {}，{}（{} 金币），"
                            "当前已积累 {} 金币".format(
                                arena_round, arena_round_bet_side or "未选",
                                "{}方胜".format(round_winner) if round_winner else "平局",
                                reward_note,
                                "{:+d}".format(round_delta) if round_delta else "0",
                                "{:+d}".format(arena_reward_total)
                                if arena_reward_total else "0"), "操作")
                        if arena_round < config.ARENA_ROUND_COUNT:
                            arena_next_round_timer = config.ARENA_ROUND_BREAK_SECONDS
                            log("赌斗场：第 {}/{} 场结束（{}），{:.1f} 秒后自动开下一场".format(
                                arena_round, config.ARENA_ROUND_COUNT,
                                "{}方胜".format(round_winner) if round_winner else "平局",
                                config.ARENA_ROUND_BREAK_SECONDS), "操作")
                        else:
                            arena_finished = True
                            arena_next_round_timer = 0.0
                            if arena_wins["A"] > arena_wins["B"]:
                                arena_result_text = config.ARENA_RESULT_WIN_FORMAT.format(
                                    team="A方", wins=arena_wins["A"],
                                    losses=arena_wins["B"], draws=arena_wins["draw"])
                            elif arena_wins["B"] > arena_wins["A"]:
                                arena_result_text = config.ARENA_RESULT_WIN_FORMAT.format(
                                    team="B方", wins=arena_wins["B"],
                                    losses=arena_wins["A"], draws=arena_wins["draw"])
                            else:
                                arena_result_text = config.ARENA_RESULT_DRAW_TEXT
                            log("赌斗场三场打完：{}（A 方 {} 胜，B 方 {} 胜，平局 {} 场）".format(
                                arena_result_text, arena_wins["A"],
                                arena_wins["B"], arena_wins["draw"]), "操作")
                            # ---- 三场结束：统一结算金币（含初级保护）----
                            settlement_balance, arena_settlement_text, arena_protected = \
                                settle_arena_rewards(arena_reward_total)
                            log("赌斗场三场结算：累计 {} 金币，现在 {} 金币{}".format(
                                "{:+d}".format(arena_reward_total)
                                if arena_reward_total else "0",
                                settlement_balance,
                                "（初级保护）" if arena_protected else ""), "操作")
                    # AI 日志：结局那一刻的完整状态快照（谁还活着、剩多少血、什么状态）
                    write_ai_state_snapshot()

            # --- 运行日志：每隔几秒写一条"运行状态" ---
            # 每隔 config.LOG_HEARTBEAT_SECONDS 秒写一条（写 0 = 不要这种状态行）。
            # 内容 = 已经运行多久、最近这一段实际跑了多少帧、场上还剩几个方块、比赛打到哪了。
            # 用处：翻日志时能确认"程序一直在正常跑"，也能看出卡顿大致发生在什么时间。
            log_frame_total += 1
            log_heartbeat_frames += 1
            log_heartbeat_timer += frame_dt
            if (_LOG_FILE is not None and config.LOG_HEARTBEAT_SECONDS > 0
                    and log_heartbeat_timer >= config.LOG_HEARTBEAT_SECONDS):
                log("运行状态：已运行 {:.0f} 秒 | 最近这一段 {:.1f} FPS | 画面共 {} 帧 | "
                    "场上方块 {} | 比赛计时 {} | {}{}".format(
                        pygame.time.get_ticks() / 1000.0,        # 从进主循环到现在的秒数
                        log_heartbeat_frames / max(log_heartbeat_timer, 0.001),
                        log_frame_total, len(小球列表),
                        format_battle_time(battle_timer),
                        "已暂停" if paused else "运行中",
                        "，结局：" + victory_text_image[0] if victory_text_image else ""
                    ), "运行状态")
                log_heartbeat_timer = 0.0
                log_heartbeat_frames = 0

            # --- AI 日志：每隔几秒写一条 X 行（状态汇报）---
            # 一条 X 行 = 启动后秒数|画面帧数|这一段帧率|场上方块数|比赛计时秒数|是否暂停|结局
            # 用处和人类可读日志的"运行状态"一样：证明程序一直在跑，也能看出卡顿大致在哪一段。
            ai_heartbeat_frames += 1
            ai_heartbeat_timer += frame_dt
            if (_AI_LOG_FILE is not None and config.AI_LOG_HEARTBEAT_SECONDS > 0
                    and ai_heartbeat_timer >= config.AI_LOG_HEARTBEAT_SECONDS):
                ai_log("X", log_frame_total,
                       "{:.1f}".format(ai_heartbeat_frames / max(ai_heartbeat_timer, 0.001)),
                       len(小球列表), "{:.2f}".format(battle_timer),
                       1 if paused else 0,
                       victory_text_image[0] if victory_text_image else "-")
                ai_heartbeat_timer = 0.0
                ai_heartbeat_frames = 0

            # --- AI 日志：每隔几秒写一组 Y 行（完整运行状态快照）---
            # X 行只证明"程序还在跑"；Y 行才是"此刻场上到底是什么样"：
            # 每个方块的位置/速度/生命/状态/充能/护盾/冷却，外加绳子、火焰区、
            # 充能球、电球各一行。间隔在 config.AI_LOG_STATE_SECONDS 里调；
            # 写 0 = 不做这种定期快照（开局/重置/暂停/结束时那几份仍然会写）。
            ai_state_timer += frame_dt
            if (_AI_LOG_FILE is not None and config.AI_LOG_STATE_SECONDS > 0
                    and ai_state_timer >= config.AI_LOG_STATE_SECONDS):
                write_ai_state_snapshot()
                ai_state_timer = 0.0

            # --- 画画面（先画在"超采样画布"上，再缩小到窗口显示） ---
            # 方块慢速移动时一帧只走零点几个像素，直接画在窗口上会被
            # 四舍五入成一格一格地跳；先画在 superscale 倍大的画布上
            # （方块位置保持小数精度），再平滑缩小回窗口，缩小过程会
            # 自动把"半个像素"混出过渡，慢速移动看起来就是连续平滑的。
            # 方案A：每帧开始先把上一帧的文字队列清空，重新收集本帧文字。
            screen_text_queue.clear()
            # 1. 先把整个画布涂成白色：上面是白色战斗平台（地面，画在最下面一层）。
            internal_screen.fill((255, 255, 255))
            # 1.5 再把下方的"面板"涂成它的基地底色（淡灰色，颜色在 config.py
            #     的 PANEL_BG_COLOR 里调）：面板不放任何单位，只显示底色，
#            血条、buff栏、伤害/回血数字可以穿过下墙、盖在这层颜色上面。
            pygame.draw.rect(internal_screen, config.PANEL_BG_COLOR,
                             (0, battle_height * superscale,
                              battle_width * superscale, panel_height * superscale))
            # ---- 战斗内容裁切：地面上的所有东西（火焰区、方块、墙壁）
            # 只允许出现在"战斗场景"那一片区域里 ----
            # 把画布裁切到战斗场景（宽 battle_width、高 battle_height），
            # 这样方块、火焰区、墙壁这些战斗效果怎么画都出不了战斗场景，
            # 不会越过下墙漏到面板里（比如火焰区贴图、方块贴图伸进墙里
            # 的部分都不会显示在面板）。
            # 血条、buff栏、伤害/回血数字不在裁切范围里画（见后面），它们例外地
            # 可以穿过下墙、显示在面板里，符合"只有这三样能穿墙"的要求。
            internal_screen.set_clip(pygame.Rect(
                0, 0, battle_width * superscale, battle_height * superscale))
            # 2. 画"特殊地面召唤物"（地面火焰区，火焰方块留下的一团火）：
            #    画在方块的下面一层，看起来就像贴在地上的火焰。
            #    火焰贴图在生成火焰区时已经缩放到"直径 × 超采样倍数"，
            #    这里把它的中心对准火焰区的圆心直接贴上去。
            #    火焰区一直留在场上直到对局结束，每帧照常画。
            for zone in fire_zone_list:
                zone_surf = zone["texture"]
                zone_left = zone["x"] * superscale - zone_surf.get_width() / 2
                zone_top = zone["y"] * superscale - zone_surf.get_height() / 2
                internal_screen.blit(zone_surf, (zone_left, zone_top))
            # 2.5 画绳子：绳子只显示成两个方块中心之间的一条贴图连线。
            #     画在方块的下面一层，所以绳子显示优先级低于方块。
            for rope in rope_list:
                a = rope["ball_a"]
                b = rope["ball_b"]
                if a not in 小球列表 or b not in 小球列表:
                    continue
                a_cx = (a["x"] + a["hitbox_width"] / 2.0) * superscale
                a_cy = (a["y"] + a["hitbox_height"] / 2.0) * superscale
                b_cx = (b["x"] + b["hitbox_width"] / 2.0) * superscale
                b_cy = (b["y"] + b["hitbox_height"] / 2.0) * superscale
                dx = b_cx - a_cx
                dy = b_cy - a_cy
                dist = math.hypot(dx, dy)
                if dist < 1.0:
                    continue
                rope_surf = rope_texture_cache[rope["texture_key"]]
                # 把横着的绳子贴图拉长到当前距离，再旋转到两个方块中心连线的方向。
                draw_width = max(2, int(dist))
                draw_height = max(2, int(rope_surf.get_height() * superscale))
                scaled = pygame.transform.smoothscale(rope_surf, (draw_width, draw_height))
                angle = -math.degrees(math.atan2(dy, dx))
                rotated = pygame.transform.rotate(scaled, angle)
                mid_x = (a_cx + b_cx) / 2.0
                mid_y = (a_cy + b_cy) / 2.0
                rope_rect = rotated.get_rect(center=(mid_x, mid_y))
                internal_screen.blit(rotated, rope_rect)
            # 3. 画所有方块：把贴图盖在碰撞箱上（坐标 × superscale；

            for 球 in 小球列表:
                # 状态机制影响贴图（看这个方块带着哪个状态）：
                #   带着"冰冻"状态 → 画"冰蓝色"的贴图（被冻住的样子）
                #   带着"冰-减速"状态 → 画"变蓝一些"的贴图
                #   正常 → 画普通贴图
                # 烈焰升级的贴图效果（火焰方块专属）：升过级就"更换贴图"——
                # 画升级变体贴图（中心高亮区域随升级次数向外扩大，
                # 升满 3 次整个方块都变亮）。火焰方块不会被冻住/减速
                #（有技能的方块互相免疫冰雪状态），所以这个判断放最前面，
                # 和状态染色贴图不会打架。
                if has_skill(球, "flame_upgrade") and 球["flame_upgrade"] > 0:
                    texture_to_draw = 球["flame_textures"][球["flame_upgrade"] - 1]
                elif has_status(球, "frozen"):
                    texture_to_draw = 球["texture_frozen"]
                elif has_status(球, "ice_slow"):
                    texture_to_draw = 球["texture_chilled"]
                else:
                    texture_to_draw = 球["texture"]
                internal_screen.blit(texture_to_draw,
                                     (球["x"] * superscale, 球["y"] * superscale))
                # 队伍边框：编入队伍的方块，贴图边缘有一圈半透明的队伍颜色边框
                # （A=红 B=蓝 C=绿 D=黄）。开局前方便看清编队结果，
                # 开局后也一直显示，方便看清谁是哪一队的。
                # 边框图片在编队那一刻生成好存在 球["team_ring"] 里，
                # 这里每帧直接贴上去（颜色/粗细/透明度在 config.py 里调）。
                if 球["team_ring"] is not None:
                    internal_screen.blit(球["team_ring"],
                                         (球["x"] * superscale, 球["y"] * superscale))
                # 被玩家选中查看详情的方块：画一圈黄色外框，方便在战场上认出来。
                # （只是显示层，不改变碰撞箱、不掉血、不影响战斗。）
                if 球 is current_detail_ball:
                    outline_px = max(1, int(round(
                        config.SIDEBAR_SELECTED_OUTLINE_WIDTH * superscale)))
                    if 球.get("hitbox_type") == "circle":
                        circle_center = (
                            (球["x"] + 球["hitbox_size"]) * superscale,
                            (球["y"] + 球["hitbox_size"]) * superscale)
                        pygame.draw.circle(
                            internal_screen, config.SIDEBAR_SELECTED_OUTLINE_COLOR,
                            circle_center,
                            max(1, int(round(球["hitbox_size"] * superscale))),
                            outline_px)
                    else:
                        pygame.draw.rect(
                            internal_screen, config.SIDEBAR_SELECTED_OUTLINE_COLOR,
                            (球["x"] * superscale, 球["y"] * superscale,
                             球["hitbox_width"] * superscale,
                             球["hitbox_height"] * superscale),
                            outline_px)
                # buff栏不在这里画：整体移到"墙壁的上面一层"单独画
                # （见后面"画 buff栏"的部分，保证 buff 图标永远在墙壁之上）。
                # 带着"冰冻"状态的方块：在方块上画两个小数字（只在被冻住时显示）：
                #   左上角 = 冰冻状态剩余时间，精确到 0.01 秒（每帧更新，跟着倒计时走）；
                #   右上角 = 本次冻住期间被"冰冻方块"撞到的次数（每次被冰块撞 +1）。
                # 文字画在碰撞箱外接正方形的左上角/右上角，方块移动时跟着走。
                frozen_ball = get_status(球, "frozen")
                if frozen_ball:
                    # 左上角：剩余时间（保留两位小数 = 精确到 0.01 秒）。
                    # 用 ptext 画：字号 = 显示字号 × 超采样倍数（config 里调），
                    # 白色粗体；pos = 方块左上角（画布坐标）。
                    # 字号再 × 0.75：比右上角"被撞次数"数字小一号，
                    # 避免数字太长把方块整个盖住。
                    # 方案A：文字记进队列，最后直接画在实际窗口上。
                    queue_screen_text("{:.2f}".format(frozen_ball["time_left"]),
                               pos=(球["x"] * superscale, 球["y"] * superscale),
                               fontsize=config.FREEZE_INFO_FONT_SIZE * 0.75 * superscale,
                               bold=True, color=(255, 255, 255))
                    # 右上角：被冰块撞到的次数（数字右边缘贴着方块右上角，
                    # 用 topright 定位：给的是"文字右上角"的坐标）。
                    # 字号也 × 0.75，和左上角倒计时数字保持一样大小。
                    queue_screen_text(str(frozen_ball["params"]["freeze_hit_count"]),
                               topright=((球["x"] + 球["hitbox_width"]) * superscale,
                                         球["y"] * superscale),
                               fontsize=config.FREEZE_INFO_FONT_SIZE * 0.75 * superscale,
                               bold=True, color=(255, 220, 120))
                # 充能次数显示：正/负极方块"充能次数不为 0"时，在方块正中间
                # 用蓝色数字显示当前次数（带深蓝描边，白色/彩色贴图上都看得清）。
                # 字号 = 方块宽度 × config.CHARGE_NUM_FONT_RATIO；
                # 次数为 0 时不画任何东西（符合"次数不为 0 才提示"的规则）。
                # 和其他文字一样记进队列，最后直接画在实际窗口上，不会发虚。
                if 球["charge_count"] > 0:
                    charge_txt = str(球["charge_count"])
                    charge_px = max(8, int(round(
                        config.CHARGE_NUM_FONT_RATIO
                        * 球["hitbox_width"] * superscale)))
                    # 自动适配：把 config 里的次数上限调大（比如 30、100）以后，
                    # 数字变多可能会超出方块宽度；这里和烧伤数字一样，先用
                    # ptext.layout 实测数字真实宽度（描边也算进去），放不下就
                    # 按比例自动缩小字号，保证数字始终在方块范围内、不溢出。
                    charge_pad = charge_px * 0.15     # 数字左右各留一点小边距
                    while True:
                        charge_w = max(r.right for _, r, _ in ptext.layout(
                            charge_txt, pos=(0, 0), align=0,
                            owidth=config.CHARGE_NUM_OUTLINE_WIDTH,
                            ocolor=config.CHARGE_NUM_OUTLINE_COLOR,
                            shadow=None, fontsize=charge_px, bold=True))
                        if (charge_px <= 8
                                or charge_w + 2 * charge_pad
                                <= 球["hitbox_width"] * superscale):
                            break
                        charge_px = max(8, int(
                            charge_px * (球["hitbox_width"] * superscale
                                         - 2 * charge_pad) / charge_w))
                        charge_pad = charge_px * 0.15
                    queue_screen_text(
                        charge_txt,
                        center=((球["x"] + 球["hitbox_width"] / 2.0) * superscale,
                                (球["y"] + 球["hitbox_height"] / 2.0) * superscale),
                        fontsize=charge_px,
                        bold=True,
                        color=config.CHARGE_NUM_COLOR,
                        owidth=config.CHARGE_NUM_OUTLINE_WIDTH,
                        ocolor=config.CHARGE_NUM_OUTLINE_COLOR)
            # 3.1 画充能球：正极方块沿导线发出的充能球。
            #     画在方块的上面一层，所以球从正极方块中心出来、一路飞到对面方块
            #     中心的过程都看得见（到达后球消失并给对方充能 1 次）。
            #     球的位置 = 起点和终点中心连线上按 progress（0~1）插值出来的点，
            #     和画导线用的是同一条线，看起来就是"沿着导线移动"。
            #     颜色规则（只是做区分，规则完全一样）：
            #       终点是**正极方块** → 画成黄色（CHARGE_BALL_POSITIVE_* 三个颜色）；
            #       终点是别的方块（负极方块） → 画成默认的蓝色（CHARGE_BALL_* 三个颜色）。
            for cb in charge_ball_list:
                path = cb["path"]
                # 路径上的方块有任何一个不在场上了就跳过这一帧
                #（下一物理步会自动把这颗球清掉）
                alive = True
                for ball in path:
                    if ball not in 小球列表:
                        alive = False
                        break
                if not alive:
                    continue
                # 球现在飞在第几段：段首 = path[hop]，段尾 = path[hop + 1]
                hop = cb["hop"]
                from_ball = path[hop]
                to_ball = path[hop + 1]
                from_cx = ((from_ball["x"] + from_ball["hitbox_width"] / 2.0)
                           * superscale)
                from_cy = ((from_ball["y"] + from_ball["hitbox_height"] / 2.0)
                           * superscale)
                to_cx = ((to_ball["x"] + to_ball["hitbox_width"] / 2.0)
                         * superscale)
                to_cy = ((to_ball["y"] + to_ball["hitbox_height"] / 2.0)
                         * superscale)
                t = cb["progress"]   # 0 = 在这一段的起点方块中心，1 = 在这一段的终点方块中心
                ball_x = from_cx + (to_cx - from_cx) * t
                ball_y = from_cy + (to_cy - from_cy) * t
                # 按"这颗球最终要送给谁"挑颜色：送给正极方块用黄色，其余用蓝色
                if is_positive_pole(cb["to_ball"]):
                    glow_color = config.CHARGE_BALL_POSITIVE_GLOW_COLOR
                    body_color = config.CHARGE_BALL_POSITIVE_COLOR
                    core_color = config.CHARGE_BALL_POSITIVE_CORE_COLOR
                else:
                    glow_color = config.CHARGE_BALL_GLOW_COLOR
                    body_color = config.CHARGE_BALL_COLOR
                    core_color = config.CHARGE_BALL_CORE_COLOR
                # 由外到内画三层同心圆：外圈光晕 → 球体 → 接近白色的中心高光，
                # 看起来就是一颗发光的小球（画布坐标要 × superscale）。
                glow_radius = max(1, int(round(config.CHARGE_BALL_RADIUS
                                               * superscale * 1.7)))
                ball_radius = max(1, int(round(config.CHARGE_BALL_RADIUS
                                               * superscale)))
                core_radius = max(1, int(round(config.CHARGE_BALL_RADIUS
                                               * superscale * 0.45)))
                ball_pos = (int(round(ball_x)), int(round(ball_y)))
                pygame.draw.circle(internal_screen, glow_color,
                                   ball_pos, glow_radius)
                pygame.draw.circle(internal_screen, body_color,
                                   ball_pos, ball_radius)
                pygame.draw.circle(internal_screen, core_color,
                                   ball_pos, core_radius)
            # 3.12 画电球：负极方块在"1.2 秒内第二次收到充能球"时发射的**蓝色**电球。
            #      画在方块的上面一层、墙壁的下面一层（和充能球同一层），
            #      所以电球从负极方块中心飞出去、追着敌方方块跑的过程都看得见。
            #      位置就是电球自己的圆心坐标（每物理步由 update_electric_balls 更新），
            #      由外到内画三层同心圆：浅蓝光晕 → 蓝色球体 → 近白的中心高光，
            #      看起来就是一颗放电的小球（颜色/半径都在 config 的"电球设置"里调）。
            #      颜色用蓝色 = 和"蓝色充能球"同一个色系（都代表负极这边的东西），
            #      原来用的金黄色和"黄色充能球"太像、容易看混。
            for eb in electric_ball_list:
                eb_pos = (int(round(eb["x"] * superscale)),
                          int(round(eb["y"] * superscale)))
                eb_glow_radius = max(1, int(round(eb["radius"] * superscale * 1.8)))
                eb_body_radius = max(1, int(round(eb["radius"] * superscale)))
                eb_core_radius = max(1, int(round(eb["radius"] * superscale * 0.45)))
                pygame.draw.circle(internal_screen, config.ELECTRIC_BALL_GLOW_COLOR,
                                   eb_pos, eb_glow_radius)
                pygame.draw.circle(internal_screen, config.ELECTRIC_BALL_COLOR,
                                   eb_pos, eb_body_radius)
                pygame.draw.circle(internal_screen, config.ELECTRIC_BALL_CORE_COLOR,
                                   eb_pos, eb_core_radius)
            # 3.15 绳子连接状态提示：第一个选中的方块画一圈绿色边框。
            if (rope_editor_active and rope_mode == "connecting"
                    and first_rope_ball is not None):
                selected_rect = (first_rope_ball["x"] * superscale,
                                 first_rope_ball["y"] * superscale,
                                 first_rope_ball["hitbox_width"] * superscale,
                                 first_rope_ball["hitbox_height"] * superscale)
                pygame.draw.rect(internal_screen, config.ROPE_SELECTED_BORDER_COLOR,
                                 selected_rect, max(2, int(round(
                                     config.ROPE_SELECTED_BORDER_WIDTH * superscale))))
            # 3.2 画四周的黑色粗边框（墙壁）：画在所有方块的上面一层——
            #     方块被撞到墙边时，贴图伸进墙里的部分会被墙壁盖住，
            #     看起来就像"被墙挡在场上"。
            #     注意：墙壁只有"战斗场景"四条边（下墙在战斗场景高度处，
            #     面板没有墙，是干净的基地（底色 = config.PANEL_BG_COLOR）），
            #     所以墙的高 = battle_height。
            #     画布比窗口大 superscale 倍，所以坐标全部 × superscale。
            pygame.draw.rect(internal_screen, (0, 0, 0),
                             (0, 0, battle_width * superscale, 墙壁厚度 * superscale))
            pygame.draw.rect(internal_screen, (0, 0, 0),
                             (0, (battle_height - 墙壁厚度) * superscale,
                              battle_width * superscale, 墙壁厚度 * superscale))
            pygame.draw.rect(internal_screen, (0, 0, 0),
                             (0, 0, 墙壁厚度 * superscale, battle_height * superscale))
            pygame.draw.rect(internal_screen, (0, 0, 0),
                             ((battle_width - 墙壁厚度) * superscale, 0,
                              墙壁厚度 * superscale, battle_height * superscale))
            # 3.3 战斗内容裁切结束：恢复画布全幅。从这里往下画的
            #     buff栏、血条、伤害/回血数字都是"信息层"，不做裁切，
            #     所以它们可以穿过战斗场景的下墙、显示到下方的面板里。
            internal_screen.set_clip(None)
            # 3.35 图鉴编辑器里被拖动的战场方块：在"信息层"再贴一遍它的贴图。
            #      战斗内容只画在裁切区里，方块一旦被拖出下墙（进入面板）就会被
            #      裁切掉看不见；这里在裁切区外按它的当前位置把贴图再贴一遍，
            #      所以拖动途中它能完整显示在墙外、面板上（拖进面板松开 = 回收）。
            if editor_mode and 被拖动的球 is not None:
                internal_screen.blit(被拖动的球["texture"], (
                    被拖动的球["x"] * superscale, 被拖动的球["y"] * superscale))
            # 3.4 画 buff栏（状态图标栏）：画在墙壁的上面一层。显示优先级
            #     （从高到低）：血条 > buff栏 > 四周的墙壁 > 方块 >
            #     特殊地面召唤物 > 地面，所以 buff 图标永远不会被墙壁挡住。
            #     所有方块统一在这里画：方块带着的状态如果有图标（状态图鉴里
            #     登记了 icon），就按"从左到右、从上到下"的顺序一格一格排开。
            #     格子边长 = 方块宽 ÷ 每排格数（config 里 BUFFBAR_COLUMNS 默认 4）。
            #     排布（config 里 BUFFBAR_ROWS / BUFFBAR_ROWS_IN_BLOCK 调）：
            #       前 BUFFBAR_ROWS_IN_BLOCK 排（默认 1 排）贴着方块最下边、
            #         画在方块里面；
            #       多出来的排（默认 2 排）向下画在方块正下方（方块下边空地）。
            #     buff栏背景完全透明，只画不透明的图标；
            #     状态消失（从 球["statuses"] 里移除）后，剩下的图标每帧自动
            #     从第一格重新排布 → 后面的图标自动往前补位；
            #     没有图标的状态（icon = None）不会出现、不占格子。
            for 球 in 小球列表:
                if config.BUFFBAR_ENABLED and 球["buff_icons"]:
                    tile_side = 球["buffbar_tile_side"]
                    columns = config.BUFFBAR_COLUMNS
                    slot = 0
                    for sid in 球["statuses"]:
                        icon_surf = 球["buff_icons"].get(sid)
                        if icon_surf is None:   # 没登记图标的：不画、不占格子
                            continue
                        row = slot // columns
                        if row >= config.BUFFBAR_ROWS:  # 格位排满就不再往后画
                            break
                        col = slot % columns
                        if row < config.BUFFBAR_ROWS_IN_BLOCK:
                            # 在方块内的那几排：紧贴方块下边、从下往上排
                            tile_top = (球["y"] + 球["hitbox_height"]
                                        - (config.BUFFBAR_ROWS_IN_BLOCK - row) * tile_side)
                        else:
                            # 方块下方的那几排：从方块下边开始继续往下排
                            tile_top = (球["y"] + 球["hitbox_height"]
                                        + (row - config.BUFFBAR_ROWS_IN_BLOCK) * tile_side)
                        # 格子中心在方块最底端区域的正中间位置
                        tile_x = (球["x"] + col * tile_side) * superscale
                        tile_y = tile_top * superscale
                        tile_px = tile_side * superscale
                        icon_px = icon_surf.get_width()
                        # 图标放在格子正中间（两边各留出半格空隙）
                        icon_x = tile_x + (tile_px - icon_px) / 2
                        icon_y = tile_y + (tile_px - icon_px) / 2
                        internal_screen.blit(icon_surf, (icon_x, icon_y))
                        # 烧伤图标特殊：等级、层数两个小数字叠在图标上——
                        # 左下角 = 烧伤等级，右下角 = 烧伤层数（黄橙色、满不透明度；
                        # "想要的字号" = 图标大小 × config.BURN_NUM_FONT_SIZE_RATIO，
                        # 图标随方块变大、数字也跟着变大。下面还有一层"自动适配"：
                        # 数字实际字号会尽量大，直到刚好填满图标（比原来占更多位置），
                        # 万一两个数字加起来超过图标宽度就按比例缩小字号放下来——
                        # 所以 config 那个比例随便调大，数字也绝不会互相重叠。
                        # 小方块上的格子有 config.BUFFBAR_TILE_MIN_SIZE 兜底的最小
                        # 边长，所以图标（和数字）再小也有个能看清的底限。
                        if sid == "burn":
                            burn_st = 球["statuses"].get("burn")
                            if burn_st:
                                level_txt = str(burn_st["params"]["level"])
                                stacks_txt = str(burn_st["params"]["stacks"])
                                num_px = max(8, int(icon_px * config.BURN_NUM_FONT_SIZE_RATIO))
                                num_pad = num_px * 0.2           # 数字离图标角的小边距
                                # "自动适配"：数字想占多大就多大，但两个数字加边距
                                # 的总宽若超过图标宽度，就按比例缩小字号到放得下。
                                # 每轮用 ptext.layout 实测两个数字的真实宽度
                                # （和真正画字用一模一样的参数、连深色描边也算进去，
                                # 量得才准）。
                                while True:
                                    lw = max(r.right for _, r, _ in ptext.layout(
                                        level_txt, pos=(0, 0), align=0,
                                        owidth=config.BURN_NUM_OUTLINE_WIDTH,
                                        ocolor=config.BURN_NUM_OUTLINE_COLOR,
                                        shadow=None, fontsize=num_px, bold=True))
                                    sw = max(r.right for _, r, _ in ptext.layout(
                                        stacks_txt, pos=(0, 0), align=0,
                                        owidth=config.BURN_NUM_OUTLINE_WIDTH,
                                        ocolor=config.BURN_NUM_OUTLINE_COLOR,
                                        shadow=None, fontsize=num_px, bold=True))
                                    if num_px <= 8 or (lw + sw + 2 * num_pad) <= icon_px:
                                        break
                                    num_px = max(8, int(num_px * (icon_px - 2 * num_pad)
                                                        / (lw + sw)))
                                    num_pad = num_px * 0.2
                                # 数字底边对齐图标底边；左下/右下各一个数字
                                digit_bottom = icon_y + icon_px - num_pad
                                queue_screen_text(level_txt,
                                           topleft=(icon_x + num_pad, digit_bottom - num_px),
                                           fontsize=num_px,
                                           bold=True, color=config.BURN_NUM_COLOR,
                                           owidth=config.BURN_NUM_OUTLINE_WIDTH,
                                           ocolor=config.BURN_NUM_OUTLINE_COLOR)
                                queue_screen_text(stacks_txt,
                                           bottomright=(icon_x + icon_px - num_pad, digit_bottom),
                                           fontsize=num_px,
                                           bold=True, color=config.BURN_NUM_COLOR,
                                           owidth=config.BURN_NUM_OUTLINE_WIDTH,
                                           ocolor=config.BURN_NUM_OUTLINE_COLOR)
                        slot += 1
            # 3.5 画血条（在所有画面元素的上面一层，显示优先级最高）。
            #     血条只是画面，没有碰撞箱，不影响任何碰撞判定。
            #     生命发生变化时，每帧都会按最新的生命值重新画，所以血条自动更新。
            #     血条大小和最大生命无关：宽度 = 方块碰撞箱宽度，
            #     绿色部分从左往右按"当前生命 ÷ 最大生命"的比例填，
            #     生命越低右边空白越多，100% 生命时整条填满绿色。
            for 球 in 小球列表:
                # 血条的宽、高、空隙（全部换算成 superscale 倍大的画布像素）
                bar_width = 球["hitbox_width"] * superscale
                bar_height = config.HP_BAR_HEIGHT * superscale
                bar_gap = config.HP_BAR_GAP * superscale
                # 血条默认放在方块正上方、和方块一样宽（左边缘对齐）。
                bar_x = 球["x"] * superscale
                bar_y = 球["y"] * superscale - bar_gap - bar_height
                # 如果方块太靠上、头顶没地方放血条（会被窗口上边切掉），
                # 就自动改放到方块正下方，保证血条始终能完整显示。
                bar_flipped = False
                if bar_y < 0:
                    bar_y = 球["y"] * superscale + 球["hitbox_height"] * superscale + bar_gap
                    bar_flipped = True
                # ---- 0. 充能护盾条（"充能护盾"机制，2026-10-18）：----
                #      画在血条**外侧**（血条在方块上方就画在血条上方；血条被挤到
                #      方块下方就画在血条下面），只有护盾 > 0 才画。
                #      长度：和血条一样宽、但更细（SHIELD_BAR_HEIGHT）；
                #      填充：按"护盾 ÷ 最大生命"的比例（x 点护盾画出来和 x 点生命一样长），
                #      护盾超过最大生命就画满整条；颜色/粗细都在 config 的
                #      "护盾条显示设置"一节里调。
                #      护盾条只是画面，没有碰撞箱，不影响任何碰撞判定。
                shield = 球["shield"]
                if shield > 0:
                    shield_height = max(1, int(round(config.SHIELD_BAR_HEIGHT * superscale)))
                    shield_gap = config.SHIELD_BAR_GAP * superscale
                    if bar_flipped:
                        shield_y = bar_y + bar_height + shield_gap
                    else:
                        shield_y = bar_y - shield_gap - shield_height
                    shield_ratio = max(0.0, min(1.0, shield / 球["max_hp"]))
                    shield_fill = int(bar_width * shield_ratio)
                    if shield_fill > 0:
                        pygame.draw.rect(internal_screen, config.SHIELD_BAR_FILL_COLOR,
                                         (bar_x, shield_y, shield_fill, shield_height))
                    shield_border = max(
                        1, int(round(config.SHIELD_BAR_BORDER_WIDTH * superscale)))
                    pygame.draw.rect(internal_screen, config.SHIELD_BAR_BORDER_COLOR,
                                     (bar_x, shield_y, bar_width, shield_height),
                                     shield_border)
                # 当前生命占最大生命的比例（0.0 到 1.0，用 max/min 夹住防越界）
                hp_ratio = max(0.0, min(1.0, 球["hp"] / 球["max_hp"]))
                # 绿色填充部分的宽度：生命越低，右侧空白越多
                fill_width = int(bar_width * hp_ratio)
                # 1. 先画绿色填充（生命部分）
                if fill_width > 0:
                    pygame.draw.rect(internal_screen, config.HP_BAR_FILL_COLOR,
                                     (bar_x, bar_y, fill_width, bar_height))
                # 2. 再画黑色边框（边框会包住绿色填充）。
                #    粗细换算成画布像素：显示像素 × 超采样倍数，再四舍五入取整，
                #    至少是 1 个画布像素，否则太细会画不出来。
                border_width = max(1, int(round(config.HP_BAR_BORDER_WIDTH * superscale)))
                pygame.draw.rect(internal_screen, config.HP_BAR_BORDER_COLOR,
                                 (bar_x, bar_y, bar_width, bar_height), border_width)
                # 3. 最后在血条正中间画剩余生命数字（每帧重新画，数值总是最新的）。
                #    如果生命值是小数，就按它实际有的小数位数显示（最多 5 位小数）；
                #    是整数就显示整数。
                #    先四舍五入到 5 位小数：清除浮点运算可能留下的
                #    0.0000000001 这类多余尾巴（比如 0.1+0.2 会算成 0.30000000000000004）。
                #    ptext 用 center 定位（anchor=0.5）正好把数字精确居中在血条里。
                hp_rounded = round(球["hp"], 5)
                if abs(hp_rounded - round(hp_rounded)) < 1e-9:
                    # 四舍五入后和整数几乎一样 → 按整数显示
                    hp_text_str = str(int(round(hp_rounded)))
                else:
                    # 确实是小数 → 保留实际位数显示（最多 5 位，多余位数已被舍掉）
                    hp_text_str = str(hp_rounded)
                queue_screen_text(hp_text_str,
                           center=(bar_x + bar_width / 2, bar_y + bar_height / 2),
                           fontsize=config.HP_BAR_FONT_SIZE * superscale,
                           bold=True, color=config.HP_BAR_TEXT_COLOR)
            # 3.6 画"伤害数字"（红色数字，在受伤方块附近出现）。
            #     数字跟着受伤的方块走：方块移动，数字也跟着移动。
            #     显示规则（数值都在 config.py 里调）：
            #       前 DAMAGE_FADE_START 秒保持"初始不透明度"，
            #       之后平均每秒减少 DAMAGE_FADE_RATE 的不透明度，
            #       减到 0 就彻底看不见并自动删除。
            #     每帧先让所有数字"变老"一点，超过显示时间的删掉；
            #     剩下的按各自的"年龄"计算向上飘的高度和不透明度再贴上去。
            #     程序停止后（胜利文字已经显示）数字不再变老，画面停在最后一刻。
            if victory_text_image is None and not paused:
                伤害步长 = frame_dt   # 这一帧真实经过了多久（秒）
                for d in 伤害数字列表:                          # 每个数字都变老一点
                    d["elapsed"] += 伤害步长
                # 删掉已经淡到完全看不见（不透明度 ≤ 0）的数字，防止越攒越多占内存
                伤害数字列表[:] = [d for d in 伤害数字列表
                                if 伤害数字当前不透明度(d) > 0]
            for d in 伤害数字列表:
                球 = d["ball"]
                # 数字贴在方块碰撞箱正中央的上方，随方块移动；
                # 再按"年龄"往上飘：刚出现时在方块中间，越老飘得越高。
                中心x = (球["x"] + 球["hitbox_width"] / 2) * superscale
                中心y = (球["y"] + 球["hitbox_height"] / 2) * superscale
                上飘距离 = d["elapsed"] * config.DAMAGE_RISE_SPEED * superscale
                # 某个方块上已经有"还很显眼"的数字时，新数字会先随机
                # 向左/向右/向下偏移开再出现（见生成时的说明），
                # 这里把偏移量从"显示像素"换算成"画布像素"（× superscale）。
                偏移x = d["off_x"] * superscale
                偏移y = d["off_y"] * superscale
                # 按"年龄"算出现在的不透明度（见 伤害数字当前不透明度 的说明）。
                # ptext 的 alpha 是 0~1 的小数（会自动量化成 16 档渐变），
                # 所以把 0~255 的不透明度除以 255 再传给它。
                不透明度 = 伤害数字当前不透明度(d)
                # 用 anchor=0.5（文字中心）定位：中心在中心的正上方，
                # 再往上飘、再叠加上偏移量。
                queue_screen_text(d["text"],
                           center=(中心x + 偏移x, 中心y - 上飘距离 + 偏移y),
                           fontsize=d["fontsize"], bold=True,
                           color=config.DAMAGE_COLOR,
                           alpha=max(0.0, min(1.0, 不透明度 / 255.0)))
            # 3.6b 画"回血数字"（绿色数字，在回血方块附近出现）。
            #      显示规则和伤害数字一模一样（数值在 config.py 的
            #      "回血数字显示设置"里调），只是文字是"+加血值"、
            #      颜色默认绿色（HEAL_COLOR）：
            #       前 HEAL_FADE_START 秒保持"初始不透明度"，
            #       之后平均每秒减少 HEAL_FADE_RATE 的不透明度，
            #       减到 0 就彻底看不见并自动删除。
            #      每帧先让所有数字"变老"一点，超过显示时间的删掉；
            #      程序停止后（胜利文字已经显示）数字不再变老。
            if victory_text_image is None and not paused:
                回血步长 = frame_dt   # 这一帧真实经过了多久（秒）
                for d in 回血数字列表:                      # 每个数字都变老一点
                    d["elapsed"] += 回血步长
                # 删掉已经淡到完全看不见（不透明度 ≤ 0）的数字
                回血数字列表[:] = [d for d in 回血数字列表
                                if 回血数字当前不透明度(d) > 0]
            for d in 回血数字列表:
                球 = d["ball"]
                # 数字贴在方块碰撞箱正中央的上方，随方块移动；
                # 再按"年龄"往上飘：刚出现时在方块中间，越老飘得越高。
                中心x = (球["x"] + 球["hitbox_width"] / 2) * superscale
                中心y = (球["y"] + 球["hitbox_height"] / 2) * superscale
                上飘距离 = d["elapsed"] * config.HEAL_RISE_SPEED * superscale
                # 生成时可能随机偏移过（避免和旧数字重叠），这里把偏移量
                # 从"显示像素"换算成"画布像素"（× superscale）。
                偏移x = d["off_x"] * superscale
                偏移y = d["off_y"] * superscale
                # 按"年龄"算出现在的不透明度（ptext 的 alpha 是 0~1 的小数）
                不透明度 = 回血数字当前不透明度(d)
                # 用 anchor=0.5（文字中心）定位：中心在方块正上方
                queue_screen_text(d["text"],
                           center=(中心x + 偏移x, 中心y - 上飘距离 + 偏移y),
                           fontsize=d["fontsize"], bold=True,
                           color=config.HEAL_COLOR,
                           alpha=max(0.0, min(1.0, 不透明度 / 255.0)))
            # 3.7 面板内容（信息层，在裁切区外画，不会被任何战斗效果挡住；
            #     画布比窗口大 superscale 倍，坐标、尺寸全部 × superscale）。
            #     普通面板 = 暂停按钮（左上角）+ 比赛计时器（右上角）
            #               + "创建方块"按钮（左下角）；
            #     图鉴编辑器/绳子编辑器打开时这三样全部隐藏，换成"返回"按钮 +
            #     对应格子 + 底部操作提示（见下面的 editor_mode/rope_editor_active 分支）。
            # 赌斗场"押注阶段"单独一套面板（没有旧按钮，只有红线/金币/左右"就你了"）。
            if arena_mode and arena_prebattle_active:
                draw_arena_prebattle_panel()
            elif not editor_mode and not rope_editor_active:
                if arena_mode:
                    # ---- 赌斗场左上角"返回"按钮 ----
                    # 场次进行中一直是灰色、点了没反应；三场打完后才变成可点的紫色，
                    # 点它回到"赌斗场入场"画面（见事件处理里的 exit_arena_to_entry）。
                    arena_back_hover = (arena_finished
                                        and arena_back_button_rect.collidepoint(
                                            逻辑鼠标位置()))
                    if not arena_finished:
                        arena_back_bg = config.ARENA_BACK_BUTTON_DISABLED_COLOR
                    elif arena_back_hover:
                        arena_back_bg = config.ARENA_BACK_BUTTON_HOVER_COLOR
                    else:
                        arena_back_bg = config.ARENA_BACK_BUTTON_COLOR
                    arena_back_rect_canvas = (
                        arena_back_button_rect.x * superscale,
                        arena_back_button_rect.y * superscale,
                        arena_back_button_rect.width * superscale,
                        arena_back_button_rect.height * superscale)
                    pygame.draw.rect(internal_screen, arena_back_bg,
                                     arena_back_rect_canvas)
                    arena_back_border_px = max(2, int(round(
                        config.ARENA_BACK_BUTTON_BORDER_WIDTH * superscale)))
                    pygame.draw.rect(internal_screen,
                                     config.ARENA_BACK_BUTTON_BORDER_COLOR,
                                     arena_back_rect_canvas, arena_back_border_px)
                    queue_screen_text(
                        config.ARENA_BACK_BUTTON_TEXT,
                        center=(arena_back_rect_canvas[0]
                                + arena_back_rect_canvas[2] / 2,
                                arena_back_rect_canvas[1]
                                + arena_back_rect_canvas[3] / 2),
                        fontsize=config.PAUSE_BUTTON_FONT_SIZE * superscale,
                        bold=True, color=config.ARENA_BACK_BUTTON_TEXT_COLOR)
                    # ---- 赌斗场战斗阶段的"暂停"按钮（返回按钮右边）----
                    # 押注阶段不画它；开打后和普通模式一样可以暂停/继续。
                    arena_pause_enabled = 已开始 and victory_text_image is None
                    arena_pause_hover = (
                        arena_pause_enabled
                        and arena_pause_button_rect.collidepoint(逻辑鼠标位置()))
                    if not arena_pause_enabled:
                        arena_pause_bg = config.PAUSE_BUTTON_DISABLED_COLOR
                        arena_pause_label = config.PAUSE_BUTTON_TEXT
                    elif paused:
                        arena_pause_bg = (config.PAUSE_BUTTON_PAUSED_HOVER_COLOR
                                          if arena_pause_hover
                                          else config.PAUSE_BUTTON_PAUSED_COLOR)
                        arena_pause_label = config.RESUME_BUTTON_TEXT
                    else:
                        arena_pause_bg = (config.PAUSE_BUTTON_HOVER_COLOR
                                          if arena_pause_hover
                                          else config.PAUSE_BUTTON_NORMAL_COLOR)
                        arena_pause_label = config.PAUSE_BUTTON_TEXT
                    arena_pause_rect_canvas = (
                        arena_pause_button_rect.x * superscale,
                        arena_pause_button_rect.y * superscale,
                        arena_pause_button_rect.width * superscale,
                        arena_pause_button_rect.height * superscale)
                    pygame.draw.rect(internal_screen, arena_pause_bg,
                                     arena_pause_rect_canvas)
                    arena_pause_border_px = max(2, int(round(
                        config.PAUSE_BUTTON_BORDER_WIDTH * superscale)))
                    pygame.draw.rect(internal_screen,
                                     config.PAUSE_BUTTON_BORDER_COLOR,
                                     arena_pause_rect_canvas,
                                     arena_pause_border_px)
                    queue_screen_text(
                        arena_pause_label,
                        center=(arena_pause_rect_canvas[0]
                                + arena_pause_rect_canvas[2] / 2,
                                arena_pause_rect_canvas[1]
                                + arena_pause_rect_canvas[3] / 2),
                        fontsize=config.PAUSE_BUTTON_FONT_SIZE * superscale,
                        bold=True, color=config.PAUSE_BUTTON_TEXT_COLOR)
                else:
                    # ---- 暂停按钮 ----
                    # 按钮状态：
                    #   · 没点"开始游戏"或已经打完（胜负文字已出现）→ 灰色不可点，
                    #     显示"暂停"字样但点了没反应；
                    #   · 战斗中且没暂停 → 浅绿显示"暂停"，点击后把整局冻结；
                    #   · 已暂停 → 浅黄显示"继续"，点击后恢复正常。
                    # 颜色、文字、尺寸全部在 config.py 的"面板：暂停按钮设置"里调。
                    button_enabled = 已开始 and victory_text_image is None
                    if not button_enabled:
                        button_bg = config.PAUSE_BUTTON_DISABLED_COLOR
                        button_label = config.PAUSE_BUTTON_TEXT
                    elif paused:
                        button_bg = (config.PAUSE_BUTTON_PAUSED_HOVER_COLOR if pause_hover
                                     else config.PAUSE_BUTTON_PAUSED_COLOR)
                        button_label = config.RESUME_BUTTON_TEXT
                    else:
                        button_bg = (config.PAUSE_BUTTON_HOVER_COLOR if pause_hover
                                     else config.PAUSE_BUTTON_NORMAL_COLOR)
                        button_label = config.PAUSE_BUTTON_TEXT
                    button_rect_canvas = (pause_button_rect.x * superscale,
                                          pause_button_rect.y * superscale,
                                          pause_button_rect.width * superscale,
                                          pause_button_rect.height * superscale)
                    pygame.draw.rect(internal_screen, button_bg, button_rect_canvas)
                    border_px = max(2, int(round(
                        config.PAUSE_BUTTON_BORDER_WIDTH * superscale)))
                    pygame.draw.rect(internal_screen, config.PAUSE_BUTTON_BORDER_COLOR,
                                     button_rect_canvas, border_px)
                    queue_screen_text(button_label,
                               center=(button_rect_canvas[0] + button_rect_canvas[2] / 2,
                                       button_rect_canvas[1] + button_rect_canvas[3] / 2),
                               fontsize=config.PAUSE_BUTTON_FONT_SIZE * superscale,
                               bold=True, color=config.PAUSE_BUTTON_TEXT_COLOR)
                # ---- 比赛计时器 ----
                # 显示从"开始游戏"到现在总共过了多久（分:秒），秒精确到 0.01 秒，
                # 格式 00:00.00。还没开始时就是 00:00.00，暂停时停住，
                # 战斗结束后停在最终数值上。
                # 先让 ptext 在"任意位置"画一次、取回文字图片量出大小，
                # 再给它画一块浅色底、放在面板右上角（写法同上面的坐标显示）。
                timer_label = format_battle_time(battle_timer)
                # 这里仍然用 ptext.draw 的返回值量文字尺寸（画一块浅色底用），
                # 但真正显示交给下面的"queue_screen_text"最后画在实际窗口上。
                timer_img, _ = ptext.draw(
                    timer_label, pos=(0, 0), surf=None,
                    fontsize=config.TIMER_FONT_SIZE * superscale, bold=True,
                    color=config.TIMER_TEXT_COLOR)
                timer_gap_px = config.TIMER_BG_PAD * superscale
                timer_margin_px = config.TIMER_MARGIN * superscale
                timer_box_w = timer_img.get_width() + 2 * timer_gap_px
                timer_box_h = timer_img.get_height() + 2 * timer_gap_px
                timer_box_x = battle_width * superscale - timer_margin_px - timer_box_w
                timer_box_y = battle_height * superscale + timer_margin_px
                pygame.draw.rect(internal_screen, config.TIMER_BG_COLOR,
                                 (timer_box_x, timer_box_y, timer_box_w, timer_box_h))
                # 文字不再直接贴到画布，改为排队在最终窗口上画。
                queue_screen_text(timer_label,
                           topleft=(timer_box_x + timer_gap_px,
                                    timer_box_y + timer_gap_px),
                           fontsize=config.TIMER_FONT_SIZE * superscale,
                           bold=True, color=config.TIMER_TEXT_COLOR)
                if not arena_mode:
                    # ---- 创建绳子按钮（面板左下角，"创建方块"上方） ----
                    # 还没点"开始游戏"时可以点：进入绳子选择/连接界面。
                    rope_create_enabled = not 已开始
                    rope_create_hover = (rope_create_enabled
                                         and rope_create_button_rect.collidepoint(逻辑鼠标位置()))
                    if not rope_create_enabled:
                        rope_create_bg = config.ROPE_OPEN_BUTTON_DISABLED_COLOR
                    elif rope_create_hover:
                        rope_create_bg = config.ROPE_OPEN_BUTTON_HOVER_COLOR
                    else:
                        rope_create_bg = config.ROPE_OPEN_BUTTON_COLOR
                    rope_create_rect_canvas = (rope_create_button_rect.x * superscale,
                                               rope_create_button_rect.y * superscale,
                                               rope_create_button_rect.width * superscale,
                                               rope_create_button_rect.height * superscale)
                    pygame.draw.rect(internal_screen, rope_create_bg, rope_create_rect_canvas)
                    rope_create_border_px = max(2, int(round(
                        config.ROPE_OPEN_BUTTON_BORDER_WIDTH * superscale)))
                    pygame.draw.rect(internal_screen, config.ROPE_OPEN_BUTTON_BORDER_COLOR,
                                     rope_create_rect_canvas, rope_create_border_px)
                    queue_screen_text(config.ROPE_OPEN_BUTTON_TEXT,
                               center=(rope_create_rect_canvas[0] + rope_create_rect_canvas[2] / 2,
                                       rope_create_rect_canvas[1] + rope_create_rect_canvas[3] / 2),
                               fontsize=config.ROPE_OPEN_BUTTON_FONT_SIZE * superscale,
                               bold=True, color=config.ROPE_OPEN_BUTTON_TEXT_COLOR)
                    # ---- 创建方块按钮（面板左下角） ----
                    # 还没点"开始游戏"时可以点：进入图鉴编辑器（见 editor_mode 的说明）。
                    # 开局后按钮变灰、点了没反应（场上已经开打了，不能再改阵容）。
                    create_enabled = not 已开始
                    create_hover = (create_enabled
                                    and create_button_rect.collidepoint(逻辑鼠标位置()))
                    if not create_enabled:
                        create_bg = config.EDITOR_OPEN_BUTTON_DISABLED_COLOR
                    elif create_hover:
                        create_bg = config.EDITOR_OPEN_BUTTON_HOVER_COLOR
                    else:
                        create_bg = config.EDITOR_OPEN_BUTTON_COLOR
                    create_rect_canvas = (create_button_rect.x * superscale,
                                          create_button_rect.y * superscale,
                                          create_button_rect.width * superscale,
                                          create_button_rect.height * superscale)
                    pygame.draw.rect(internal_screen, create_bg, create_rect_canvas)
                    create_border_px = max(2, int(round(
                        config.EDITOR_OPEN_BUTTON_BORDER_WIDTH * superscale)))
                    pygame.draw.rect(internal_screen, config.EDITOR_OPEN_BUTTON_BORDER_COLOR,
                                     create_rect_canvas, create_border_px)
                    queue_screen_text(config.EDITOR_OPEN_BUTTON_TEXT,
                               center=(create_rect_canvas[0] + create_rect_canvas[2] / 2,
                                       create_rect_canvas[1] + create_rect_canvas[3] / 2),
                               fontsize=config.EDITOR_OPEN_BUTTON_FONT_SIZE * superscale,
                               bold=True, color=config.EDITOR_OPEN_BUTTON_TEXT_COLOR)
                    # ---- 重置按钮（面板右下角） ----
                    # 任何时候都能点（没开局 / 战斗中 / 暂停中 / 已经打完）：
                    # 点了整局回到"刚打开游戏"的样子——方块回到初始位置、
                    # 队伍/状态/升级全部清空、地面火焰和数字消失、
                    # 回到"还没开始"的等待状态（详见 reset_game）。
                    # 颜色、文字、尺寸全部在 config.py 的"面板：重置按钮设置"里调。
                    reset_hover = (not editor_mode and
                                   reset_button_rect.collidepoint(逻辑鼠标位置()))
                    reset_bg = (config.RESET_BUTTON_HOVER_COLOR if reset_hover
                                else config.RESET_BUTTON_COLOR)
                    reset_rect_canvas = (reset_button_rect.x * superscale,
                                         reset_button_rect.y * superscale,
                                         reset_button_rect.width * superscale,
                                         reset_button_rect.height * superscale)
                    pygame.draw.rect(internal_screen, reset_bg, reset_rect_canvas)
                    reset_border_px = max(2, int(round(
                        config.RESET_BUTTON_BORDER_WIDTH * superscale)))
                    pygame.draw.rect(internal_screen, config.RESET_BUTTON_BORDER_COLOR,
                                     reset_rect_canvas, reset_border_px)
                    queue_screen_text(config.RESET_BUTTON_TEXT,
                               center=(reset_rect_canvas[0] + reset_rect_canvas[2] / 2,
                                       reset_rect_canvas[1] + reset_rect_canvas[3] / 2),
                               fontsize=config.RESET_BUTTON_FONT_SIZE * superscale,
                               bold=True, color=config.RESET_BUTTON_TEXT_COLOR)
                # ---- "作战记录"按钮（面板正中间，战斗开始后才出现） ----
                # 还没记录 → 浅橙的"记录本次作战"；已经开始记录 → 浅绿的"标记当前时刻"。
                # 每按一次"标记当前时刻"，按钮右边会显示几秒钟"已经完成标记"。
                if battle_record_has_battle():
                    record_active = battle_record_is_active()
                    record_hover = battle_record_button_rect.collidepoint(逻辑鼠标位置())
                    if record_active:
                        record_bg = (config.BATTLE_RECORD_ACTIVE_HOVER_COLOR if record_hover
                                     else config.BATTLE_RECORD_ACTIVE_COLOR)
                        record_label = config.BATTLE_RECORD_MARK_BUTTON_TEXT
                    else:
                        record_bg = (config.BATTLE_RECORD_BUTTON_HOVER_COLOR if record_hover
                                     else config.BATTLE_RECORD_BUTTON_COLOR)
                        record_label = config.BATTLE_RECORD_BUTTON_TEXT
                    record_rect_canvas = (battle_record_button_rect.x * superscale,
                                          battle_record_button_rect.y * superscale,
                                          battle_record_button_rect.width * superscale,
                                          battle_record_button_rect.height * superscale)
                    pygame.draw.rect(internal_screen, record_bg, record_rect_canvas)
                    record_border_px = max(2, int(round(
                        config.BATTLE_RECORD_BUTTON_BORDER_WIDTH * superscale)))
                    pygame.draw.rect(internal_screen,
                                     config.BATTLE_RECORD_BUTTON_BORDER_COLOR,
                                     record_rect_canvas, record_border_px)
                    queue_screen_text(record_label,
                               center=(record_rect_canvas[0] + record_rect_canvas[2] / 2,
                                       record_rect_canvas[1] + record_rect_canvas[3] / 2),
                               fontsize=config.BATTLE_RECORD_BUTTON_FONT_SIZE * superscale,
                               bold=True, color=config.BATTLE_RECORD_BUTTON_TEXT_COLOR)
                    # 按钮右边的提示文字（"已经完成标记"/"记录创建失败"）
                    if battle_record_hint_timer > 0 and battle_record_hint_text:
                        queue_screen_text(
                            battle_record_hint_text,
                            midleft=(record_rect_canvas[0] + record_rect_canvas[2]
                                     + config.BATTLE_RECORD_HINT_GAP * superscale,
                                     record_rect_canvas[1] + record_rect_canvas[3] / 2),
                            fontsize=config.BATTLE_RECORD_HINT_FONT_SIZE * superscale,
                            bold=True, color=config.BATTLE_RECORD_HINT_COLOR)
                # ---- 赌斗场：面板中间上部的"第 x/3 场" ----
                # 点"开始赌斗"之后才显示；三场打完后在它下面显示最终结果。
                if arena_mode and arena_round > 0:
                    queue_screen_text(
                        config.ARENA_ROUND_TEXT_FORMAT.format(
                            arena_round, config.ARENA_ROUND_COUNT),
                        center=(battle_width * superscale / 2,
                                config.ARENA_ROUND_TEXT_CENTER_Y * superscale),
                        fontsize=config.ARENA_ROUND_TEXT_FONT_SIZE * superscale,
                        bold=True, color=config.ARENA_ROUND_TEXT_COLOR)
                    if (arena_next_round_timer > 0
                            and arena_round < config.ARENA_ROUND_COUNT):
                        queue_screen_text(
                            config.ARENA_NEXT_ROUND_HINT_TEXT,
                            center=(battle_width * superscale / 2,
                                    config.ARENA_RESULT_CENTER_Y * superscale),
                            fontsize=config.ARENA_RESULT_FONT_SIZE * superscale,
                            bold=False, color=config.ARENA_RESULT_COLOR)
                    if arena_finished and arena_result_text:
                        queue_screen_text(
                            arena_result_text,
                            center=(battle_width * superscale / 2,
                                    config.ARENA_RESULT_CENTER_Y * superscale),
                            fontsize=config.ARENA_RESULT_FONT_SIZE * superscale,
                            bold=True, color=config.ARENA_RESULT_COLOR)
                # 赌斗场战斗/结算阶段底部一直显示"当前已积累金币"
                if arena_mode:
                    draw_arena_accumulated_coins()
            elif rope_editor_active:
                # ---- 绳子选择/连接界面 ----
                # 连接状态下把整个面板刷成浅绿色，作为明显的“颜色变化”提示。
                if rope_mode == "connecting":
                    pygame.draw.rect(internal_screen, config.ROPE_CONNECT_BG_COLOR,
                                     (0, battle_height * superscale,
                                      battle_width * superscale,
                                      panel_height * superscale))
                # 1. "返回"按钮（面板左上角，和暂停/图鉴编辑器同一个位置）：
                #    点一下退出绳子界面，回到普通面板。
                back_hover = back_button_rect.collidepoint(逻辑鼠标位置())
                back_bg = (config.EDITOR_BACK_BUTTON_HOVER_COLOR if back_hover
                           else config.EDITOR_BACK_BUTTON_COLOR)
                back_rect_canvas = (back_button_rect.x * superscale,
                                    back_button_rect.y * superscale,
                                    back_button_rect.width * superscale,
                                    back_button_rect.height * superscale)
                pygame.draw.rect(internal_screen, back_bg, back_rect_canvas)
                back_border_px = max(2, int(round(
                    config.EDITOR_BACK_BUTTON_BORDER_WIDTH * superscale)))
                pygame.draw.rect(internal_screen, config.EDITOR_BACK_BUTTON_BORDER_COLOR,
                                 back_rect_canvas, back_border_px)
                queue_screen_text(config.EDITOR_BACK_BUTTON_TEXT,
                           center=(back_rect_canvas[0] + back_rect_canvas[2] / 2,
                                   back_rect_canvas[1] + back_rect_canvas[3] / 2),
                           fontsize=config.EDITOR_BACK_BUTTON_FONT_SIZE * superscale,
                           bold=True, color=config.EDITOR_BACK_BUTTON_TEXT_COLOR)
                if rope_mode == "selecting":
                    # 2. 绳子选择格子：像图鉴编辑器一样排列每种绳子并显示名字。
                    for tile in rope_palette:
                        slot_rect = tile["rect"]
                        slot_canvas = (slot_rect.x * superscale, slot_rect.y * superscale,
                                       slot_rect.width * superscale,
                                       slot_rect.height * superscale)
                        # 不画白色/灰色背景，直接显示绳子贴图本身。
                        internal_screen.blit(tile["texture"],
                                             (tile["draw_x"], tile["draw_y"]))
                        queue_screen_text(tile["display_name"],
                                   midtop=(slot_canvas[0] + slot_canvas[2] / 2,
                                           slot_canvas[1] + slot_canvas[3] + 2 * superscale),
                                   fontsize=config.ROPE_TILE_NAME_FONT_SIZE * superscale,
                                   bold=True, color=config.ROPE_TILE_NAME_COLOR)
                    # 3. 提示文字：上方一行告诉玩家"现在该点绳子格子"，
                    #    底部一行写清楚选完之后怎么连（config.ROPE_EDITOR_HINT_TEXT）。
                    #    以前 ROPE_EDITOR_HINT_TEXT 这个配置项根本没被用到，
                    #    改它没有任何效果、界面上也少了一句引导（检查报告 L16）。
                    queue_screen_text(config.ROPE_SELECT_HINT_TEXT,
                               center=(battle_width * superscale / 2, 32 * superscale),
                               fontsize=config.ROPE_HINT_FONT_SIZE * superscale,
                               bold=True, color=config.ROPE_HINT_COLOR,
                               owidth=2, ocolor=(255, 255, 255))
                    queue_screen_text(config.ROPE_EDITOR_HINT_TEXT,
                               midbottom=(battle_width * superscale / 2,
                                          window_size[1] * superscale - 6 * superscale),
                               fontsize=config.ROPE_HINT_FONT_SIZE * superscale,
                               bold=True, color=config.ROPE_HINT_COLOR)
                elif rope_mode == "connecting":
                    # 连接状态：当前正在连接的绳子名字显示在绿色面板内。
                    selected_name = ""
                    if selected_rope_id in config.ROPE_DEFS:
                        selected_name = config.ROPE_DEFS[selected_rope_id]["display_name"]
                    queue_screen_text("已选择绳子：" + selected_name,
                               midtop=(battle_width * superscale / 2,
                                       (battle_height + 70) * superscale),
                               fontsize=config.ROPE_HINT_FONT_SIZE * superscale,
                               bold=True, color=config.ROPE_HINT_COLOR,
                               owidth=2, ocolor=(255, 255, 255))
            else:
                # ---- 图鉴编辑器界面 ----
                # 1. "返回"按钮（面板左上角，和暂停按钮同一个位置）：
                #    点一下退出编辑器、面板恢复原样。
                back_hover = back_button_rect.collidepoint(逻辑鼠标位置())
                back_bg = (config.EDITOR_BACK_BUTTON_HOVER_COLOR if back_hover
                           else config.EDITOR_BACK_BUTTON_COLOR)
                back_rect_canvas = (back_button_rect.x * superscale,
                                    back_button_rect.y * superscale,
                                    back_button_rect.width * superscale,
                                    back_button_rect.height * superscale)
                pygame.draw.rect(internal_screen, back_bg, back_rect_canvas)
                back_border_px = max(2, int(round(
                    config.EDITOR_BACK_BUTTON_BORDER_WIDTH * superscale)))
                pygame.draw.rect(internal_screen, config.EDITOR_BACK_BUTTON_BORDER_COLOR,
                                 back_rect_canvas, back_border_px)
                queue_screen_text(config.EDITOR_BACK_BUTTON_TEXT,
                           center=(back_rect_canvas[0] + back_rect_canvas[2] / 2,
                                   back_rect_canvas[1] + back_rect_canvas[3] / 2),
                           fontsize=config.EDITOR_BACK_BUTTON_FONT_SIZE * superscale,
                           bold=True, color=config.EDITOR_BACK_BUTTON_TEXT_COLOR)
                # 2. 图鉴方块格子：从"返回"按钮的下面一行开始，从左到右、从上到下
                #    排开（格子位置在进入编辑器时算好，见 build_palette_tiles）。
                #    格子背景完全透明（只有 方块贴图 + 底下一行小字 = 图鉴 id），
                #    槽位只用来对齐位置，画面上看不到格子里。
                #    这些方块只是"贴图"：没有碰撞箱，不碰撞、不掉血、不触发技能。
                #    正在被拖动的那个格子（drag_template）不画——画面看起来
                #    像是"从槽位里拿起来了"，松手后它又回到原槽位。
                for tile in palette_tiles:
                    if tile is drag_template:
                        continue        # 被拿起的格子先不画（跟着鼠标走的预览在下面 3.8）
                    slot_rect = tile["rect"]
                    slot_canvas = (slot_rect.x * superscale, slot_rect.y * superscale,
                                   slot_rect.width * superscale,
                                   slot_rect.height * superscale)
                    internal_screen.blit(tile["texture"],
                                         (tile["draw_x"], tile["draw_y"]))
                    queue_screen_text(tile["id"],
                               midtop=(slot_canvas[0] + slot_canvas[2] / 2,
                                       slot_canvas[1] + slot_canvas[3] + 2 * superscale),
                               fontsize=config.EDITOR_TILE_NAME_FONT_SIZE * superscale,
                               bold=True, color=config.EDITOR_TILE_NAME_COLOR)
                # 3. 底部操作提示一行字
                queue_screen_text(config.EDITOR_HINT_TEXT,
                           midbottom=(battle_width * superscale / 2,
                                      window_size[1] * superscale - 6 * superscale),
                           fontsize=config.EDITOR_HINT_FONT_SIZE * superscale,
                           bold=True, color=config.EDITOR_HINT_COLOR)
            # 3.7a "主界面"按钮（面板左上角、暂停/返回按钮右边）：
            #      普通界面、图鉴编辑器、绳子编辑器里都显示。
            #      点它回到游戏主界面（这一局冻结在原地，再点"自定义模式"接着玩）。
            #      赌斗场里不显示（只留左上角那个灰色"返回"）。
            if not arena_mode:
                home_hover = home_button_rect.collidepoint(逻辑鼠标位置())
                home_bg = (config.MAIN_MENU_HOME_BUTTON_HOVER_COLOR if home_hover
                           else config.MAIN_MENU_HOME_BUTTON_COLOR)
                home_rect_canvas = (home_button_rect.x * superscale,
                                    home_button_rect.y * superscale,
                                    home_button_rect.width * superscale,
                                    home_button_rect.height * superscale)
                pygame.draw.rect(internal_screen, home_bg, home_rect_canvas)
                home_border_px = max(2, int(round(
                    config.MAIN_MENU_HOME_BUTTON_BORDER_WIDTH * superscale)))
                pygame.draw.rect(internal_screen,
                                 config.MAIN_MENU_HOME_BUTTON_BORDER_COLOR,
                                 home_rect_canvas, home_border_px)
                queue_screen_text(config.MAIN_MENU_HOME_BUTTON_TEXT,
                           center=(home_rect_canvas[0] + home_rect_canvas[2] / 2,
                                   home_rect_canvas[1] + home_rect_canvas[3] / 2),
                           fontsize=config.MAIN_MENU_HOME_BUTTON_FONT_SIZE * superscale,
                           bold=True, color=config.MAIN_MENU_HOME_BUTTON_TEXT_COLOR)
            # 3.7b 右侧侧边栏（参战名单栏）：无论普通面板、图鉴编辑器还是绳子界面
            #      都一直显示；它是独立的一列信息，不参与战斗、也不被战斗内容覆盖。
            draw_sidebar()
            # 3.8 图鉴编辑器里正在拖动的图鉴方块：贴图跟到鼠标上当"预览"，
            #     松手那一刻才真正生成新方块（见 handle_drag_release）。
            if editor_mode and drag_template is not None:
                鼠标x, 鼠标y = 逻辑鼠标位置()
                tex = drag_template["texture"]
                internal_screen.blit(tex, (
                    鼠标x * superscale - tex.get_width() / 2,
                    鼠标y * superscale - tex.get_height() / 2))
            # 4. 画"开始游戏"/"开始赌斗"文字（还没点击时才会显示，位置 × superscale）。
            #    当前用哪套文字/位置/判定区由 当前开始布局 决定；押注阶段不显示。
            #    鼠标指到判定区就换"变暗"的颜色（ptext 会自动缓存两个颜色版本）；
            #    阴影让文字在任何背景上都看得清（偏移量在 config.py 里调）。
            if not 已开始 and not (arena_mode and arena_prebattle_active):
                queue_screen_text(当前开始布局["text"],
                            pos=当前开始布局["draw_pos"],
                            fontsize=当前开始布局["font_size"], bold=True,
                            color=config.START_TEXT_HOVER_COLOR if 鼠标在判定区
                            else config.START_TEXT_COLOR,
                            # 阴影只在鼠标指到"开始"文字上时显示（提示可以点击），
                            # 平时不显示，界面更干净。
                            shadow=config.START_TEXT_SHADOW if 鼠标在判定区 else None,
                            scolor=(0, 0, 0))
            # 4.5 在平台右上角显示某个方块的坐标（显示坐标的球 = 最近一次拖过的方块）。
            #     这里显示的坐标 = 碰撞箱左上角 (x, y)，和 config.py 参战名单里
            #     写的坐标是同一种（0,0）是窗口左上角），方便把摆好的位置抄进配置文件。
            #     拖动过程中数字每帧实时更新；松开鼠标后坐标留在右上角不再变，
            #     直到下一次拖动别的方块时更新，或点击"开始游戏"后消失。
            #     外圈加一块浅灰色小底，避免文字和白色平台或路过的方块混在一起看不清。
            if 显示坐标的球 is not None:
                # 先把坐标文字用 ptext 画到"任意位置"（pos=(0,0) 不参与显示），
                # draw 会返回文字的图片和位置，用来量出文字宽高、画那个灰底。
                coord_text_content = "坐标：({}, {})".format(
                    round(显示坐标的球["x"]), round(显示坐标的球["y"]))
                坐标文字图片, _ = ptext.draw(
                    coord_text_content, pos=(0, 0), surf=None,
                    fontsize=config.COORD_TEXT_FONT_SIZE * superscale,
                    bold=True, color=(40, 40, 40))
                # 底比文字大一圈（左右各留 8、上下各留 5 个画布像素的空隙）
                底宽 = 坐标文字图片.get_width() + 16 * superscale
                底高 = 坐标文字图片.get_height() + 10 * superscale
                # 放在右上角：右边、上边都留 12 个画布像素的边距
                底x = battle_width * superscale - 12 * superscale - 底宽
                底y = 12 * superscale
                pygame.draw.rect(internal_screen, (225, 225, 225), (底x, 底y, 底宽, 底高))
                # 文字不再直接贴到画布，改为排队在最终窗口上画。
                queue_screen_text(coord_text_content,
                           pos=(底x + 8 * superscale, 底y + 5 * superscale),
                           fontsize=config.COORD_TEXT_FONT_SIZE * superscale,
                           bold=True, color=(40, 40, 40))
            # 5. 把超采样画布平滑缩小到"实际窗口"大小，显示到屏幕上
            pygame.transform.smoothscale(internal_screen, 窗口尺寸, screen)
            # 5.3 方案A：把本帧所有文字直接画在实际窗口上。
            #     此时画面已经缩小完成，文字不会再被二次缩放，小屏幕上更清晰。
            flush_screen_text()
            # 5.5 画"xx胜利了！"胜利文字：放在窗口正中间，压在所有画面的最上面。
            #     这段文字不走上面的"先画大再缩小"，而是用"窗口原始分辨率"渲染、
            #     缩放完成之后再直接贴到屏幕上。为什么？
            #     如果先画在 2 倍画布再平滑缩小，文字的每一笔都会被两次缩放
            #     （放大画、再缩小显示）糊掉笔画，看起来发虚；
            #     直接按窗口分辨率渲染就只经过一次缩放，笔画清晰锐利。
            #     所以这里的字号就是 config 里的显示字号，不要 × superscale。
            #     阴影让文字在任何背景上都看得清（偏移量在 config.py 里调）。
            # 下面几处文字是**直接画在实际窗口上**的（不经过画布），所以字号也要
            # 跟着窗口缩放比一起缩小，才能和画布里的其它内容"一起缩小"
            #（help.md 二点五的约定）。以前这里用的是 config 里写的原字号，
            # 屏幕小、窗口被缩小显示时它们会显得特别大，长名字甚至超出窗口（检查报告 M7）。
            window_text_scale = 窗口尺寸[0] / window_size[0]
            if victory_text_image is not None:
                # 注意：胜利文字画在"窗口原始分辨率"的 screen 上（不是画布），
                # 因为它在 smoothscale 缩小完成之后才画，不会被覆盖。
                # 居中位置按"战斗场景"算，不按整个窗口算：右边多了侧边栏，
                # 如果按整个窗口居中，胜利文字会偏到侧边栏附近去。
                ptext.draw(victory_text_image[0],
                           center=(battle_width * window_text_scale / 2,
                                   窗口尺寸[1] / 2),
                           surf=screen,
                           sysfontname=config.VICTORY_FONT_NAME,
                           fontsize=config.VICTORY_FONT_SIZE * window_text_scale,
                           bold=config.VICTORY_FONT_BOLD,
                           color=victory_text_image[1],
                           shadow=config.VICTORY_TEXT_SHADOW, scolor=(0, 0, 0))
            # 5.6 绳子连接状态的提示：画在所有内容之上。
            # “请点击第x个方块”的普通提示保持在窗口上方；
            # 红色警告文字则显示在最后一次点击的第二个方块上方一点
            #（方块太大/太靠边时自动夹回窗口内，保证一定看得见，见下面）。
            if rope_editor_active and rope_mode == "connecting":
                hint_text = (config.ROPE_CONNECT_FIRST_HINT_TEXT
                             if first_rope_ball is None
                             else config.ROPE_CONNECT_SECOND_HINT_TEXT)
                ptext.draw(hint_text,
                           center=(battle_width * window_text_scale / 2,
                                   32 * window_text_scale),
                           surf=screen,
                           fontsize=config.ROPE_HINT_FONT_SIZE * window_text_scale,
                           bold=True, color=config.ROPE_HINT_COLOR,
                           owidth=2, ocolor=(255, 255, 255))
            if rope_warning_text is not None:
                window_scale_x = 窗口尺寸[0] / window_size[0]
                window_scale_y = 窗口尺寸[1] / window_size[1]
                if rope_warning_ball is not None:
                    warning_screen_x = (rope_warning_ball["x"] + rope_warning_ball["hitbox_width"] / 2.0) * window_scale_x
                    warning_screen_y = (rope_warning_ball["y"] + rope_warning_ball["hitbox_height"] / 2.0) * window_scale_y
                    warning_screen_y -= rope_warning_ball["hitbox_height"] * window_scale_y * 0.8
                else:
                    warning_screen_x = battle_width * window_scale_x / 2
                    warning_screen_y = 84
                # 提示文字默认画在"刚点的那个方块"上方一点。但方块又大又靠边时
                # （例如 250 像素高的靶子贴着上墙），这个位置会跑到窗口外面，
                # 玩家什么都看不见、只看到"请点击第 1 个方块"，像是游戏没提示。
                # 所以这里先用 ptext.layout 量出文字的**真实大小**（字号/描边都算进去，
                # 参数必须和下面真正画文字时一模一样），再把绘制中心夹进窗口内：
                # 上下不能顶出窗口，也不能盖住窗口上方那行"请点击第 x 个方块"的提示
                #（最多顶到 config.ROPE_WARNING_TOP_Y）。
                # 小坑：ptext.layout 要求 align / shadow 显式传。
                # 字号也必须乘 window_text_scale，和下面真正画文字时一模一样，
                # 否则"量出来的大小"和"画出来的大小"对不上、夹回窗口的算法就偏了。
                warning_layout = ptext.layout(
                    rope_warning_text, pos=(0, 0), align=0, shadow=None,
                    fontsize=config.ROPE_WARNING_FONT_SIZE * window_text_scale,
                    bold=True, owidth=2, ocolor=(255, 255, 255))
                warning_text_width = max(r.right for _, r, _ in warning_layout)
                warning_text_height = max(r.bottom for _, r, _ in warning_layout)
                warning_half_width = warning_text_width / 2.0
                warning_half_height = warning_text_height / 2.0
                # 文字左/上边最少留 warning_half_* + 边距；窗口特别小时至少保证不变成负数
                warning_min_x = warning_half_width + config.ROPE_WARNING_EDGE_MARGIN
                warning_min_y = max(warning_half_height + config.ROPE_WARNING_EDGE_MARGIN,
                                    warning_half_height + config.ROPE_WARNING_TOP_Y)
                warning_max_x = max(warning_min_x,
                                    battle_width * window_scale_x - warning_min_x)
                warning_max_y = max(warning_min_y, 窗口尺寸[1] - warning_min_y)
                warning_screen_x = min(max(warning_screen_x, warning_min_x), warning_max_x)
                warning_screen_y = min(max(warning_screen_y, warning_min_y), warning_max_y)
                ptext.draw(rope_warning_text,
                           center=(warning_screen_x, warning_screen_y),
                           surf=screen,
                           fontsize=config.ROPE_WARNING_FONT_SIZE * window_text_scale,
                           bold=True, color=config.ROPE_WARNING_COLOR,
                           owidth=2, ocolor=(255, 255, 255))
            pygame.display.flip()

            # --- 自动测试模式：1 秒后自动退出 ---
            if IS_SELF_TEST and pygame.time.get_ticks() > 1000:
                running = False
                log("自动测试模式：已经跑满 1 秒，自动关闭窗口", "操作")
                ai_log("E", "TEST")

        # AI 日志：退出前最后记一份完整状态（程序停下那一刻场上是什么样）
        write_ai_state_snapshot()

        # 运行日志：先把"这次一共跑了多久、一共画了多少帧"算出来
        #（运行秒数要趁 pygame 还开着的时候查，退出之后再查就不准了）
        run_seconds = pygame.time.get_ticks() / 1000.0
        run_average_fps = log_frame_total / run_seconds if run_seconds > 0 else 0.0
        log("退出主循环：本次共显示 {} 帧画面，运行 {:.1f} 秒，平均 {:.1f} FPS".format(
            log_frame_total, run_seconds, run_average_fps), "退出")

        # ---------- 第九步：退出 pygame ----------
        pygame.quit()

        # 自动测试模式下，打印一行"测试通过"，方便确认环境正常
        if IS_SELF_TEST:
            print("SELFTEST OK")
        # 运行日志：正常跑完，写下"本次运行结束"这最后一行，日志文件到此关闭
        finish_run_log("自动测试跑完（--selftest）" if IS_SELF_TEST else "正常退出（窗口被关闭）")
        # AI 日志：最后一行 Q（退出原因 + 画面帧数 + 平均帧率 + 运行秒数），写完就关闭文件。
        # 退出原因用"事件处理时记下的真实原因"：点叉号 = quit、按 ESC = esc、
        # 自测到点 = test（以前这里固定写 quit，ESC 退出永远看不出区别，见检查报告 M9）。
        finish_ai_log("test" if IS_SELF_TEST else get_ai_log_quit_reason(),
                      log_frame_total, run_average_fps, run_seconds)
        # 作战记录：程序要退出了，正在写的那份记录收尾关闭
        battle_record_end("程序退出")

    except Exception as e:
        # 如果运行中出了任何错误，把错误信息用中文提示出来
        # 注意：这一行会打印出详细错误内容，方便以后排查问题
        # 先重新显示黑色控制台窗口（之前被藏起来了），否则用户看不到报错
        if HIDE_CONSOLE and not IS_SELF_TEST:
            显示或隐藏控制台(True)
        print("运行出错啦！")
        print("错误原因：" + str(e))
        print("如果看不懂，请把上面几行内容截图发给开发者。")
        # 运行日志：把这个错误的完整信息（出错的文件、行号、一层层调用过程）记进日志文件，
        # 这样即使窗口一关、控制台里的报错看不见了，日志里也还留着，方便以后查。
        log("运行出错：" + str(e), "错误")
        log_exception("主程序运行过程中")
        finish_run_log("运行出错退出（错误原因：{}）".format(e))
        # AI 日志：出错前先尽量记一份完整状态（出错太早、状态还没建好时直接跳过）
        try:
            write_ai_state_snapshot()
        except Exception:
            pass
        # AI 日志：把报错原文压成 ! 行 + + 行，然后写 Q 行收尾（拿不到帧率就写 "-"）
        ai_log_exception(type(e), e, e.__traceback__, "main")
        finish_ai_log("error")
        battle_record_end("运行出错退出")      # 作战记录也收尾（已经写下的内容留着）
        input("按回车键退出...")


def make_flame_glow_texture(base_surface, radius_ratio, strength):
    """
    根据火焰方块的基础贴图，生成一张"烈焰升级后变亮"的贴图变体
    （实现"更换贴图"效果：升级后画的贴图换成这一张）。

    效果：先采出原始贴图**中心高亮部分的颜色**（取圆心附近的小方块区域
    的平均色，也就是火焰贴图"最亮的那个核心"的颜色），然后以贴图中心为
    圆心，把半径 radius_ratio 范围内的像素往这个"中心高亮色"上靠——越靠近
    圆心混得越足、最外圈一小段平滑过渡。所以每次升级时"中心高亮区域"会
    向外扩大一圈，扩散出来的颜色和火焰贴图本身的中心高亮一致（不是变成
    纯白）；半径 ≥ 1 时整个方块（含角落）的颜色都被拉向中心高亮色，全块变亮。
    返回生成好的新贴图，原来的贴图（base_surface）不会被改动。

    参数：
        base_surface —— 火焰方块的基础贴图（已经缩放到碰撞箱 × 超采样倍数）
        radius_ratio —— 高亮区域的半径（以"中心到最远角落的距离"为 1.0）：
                        1.0 = 正好覆盖整个方块，>1 = 连角落也染到；
                        0 = 不想有任何贴图效果
        strength     —— 变亮强度：0 = 完全不变，1 = 高亮区域整个变成
                        "中心高亮色"；数值越大越亮（半径范围不变，只是
                        单点往中心高亮色混多少）
    """
    if radius_ratio <= 0 or strength <= 0:
        return base_surface     # 没开这个效果 / 强度为 0：原样返回（不复制，省内存）
    glow = base_surface.copy()
    width = glow.get_width()
    height = glow.get_height()
    # 圆心坐标（取像素正中间）
    center_x = (width - 1) / 2.0
    center_y = (height - 1) / 2.0
    # ---- 采样"中心高亮色"：取圆心周围约 20% × 20% 见方的小方块区域，
    # 把这堆像素的颜色取平均值 = 原始火焰贴图中心高亮部分的颜色。
    # 火焰方块贴图的中心就是最亮的核心，所以这个平均值就是"高亮色"。
    sample_l = max(0, int(width * 0.4))
    sample_r = min(width, int(width * 0.6 + 1))
    sample_t = max(0, int(height * 0.4))
    sample_b = min(height, int(height * 0.6 + 1))
    r_sum = g_sum = b_sum = count = 0
    for sy in range(sample_t, sample_b):
        for sx in range(sample_l, sample_r):
            sr, sg, sb, _ = glow.get_at((sx, sy))
            r_sum += sr
            g_sum += sg
            b_sum += sb
            count += 1
    if count > 0:
        highlight = (r_sum // count, g_sum // count, b_sum // count)
    else:
        highlight = (255, 255, 255)   # 万一贴图小到采样区是空的，就退化成白色
    # 归一化用"最大距离"：中心到最远角落的距离（让 radius_ratio=1.0 时正好到角落）
    max_dist = ((width / 2.0) ** 2 + (height / 2.0) ** 2) ** 0.5
    # 最外圈 25% 的半径做平滑过渡（否则高亮圆会和原贴图之间有一条生硬的分界线）
    falloff_width = radius_ratio * 0.25
    # 让 pygame 能用"像素下标"逐像素读写颜色（速度远快于 get_at/set_at）
    px = pygame.PixelArray(glow)
    for y in range(height):
        for x in range(width):
            dx = x - center_x
            dy = y - center_y
            dist = (dx * dx + dy * dy) ** 0.5 / max_dist
            if dist > radius_ratio:
                continue                    # 在高亮半径之外：保持原样
            # 越靠高亮圆的外圈越淡：只在最外圈 25% 的范围里做从 1 → 0 的过渡
            if dist > radius_ratio - falloff_width:
                edge = (radius_ratio - dist) / falloff_width
            else:
                edge = 1.0
            blend = strength * edge          # 这个像素要往"中心高亮色"混多少（0~1）
            r, g, b, a = glow.unmap_rgb(px[x, y])
            # 往中心高亮色拉：新值 = 原值 + (高亮色 − 原值) × blend，alpha 保持不变。
            # 这样高亮区域的颜色和原始贴图中心的高亮一致，而不是发白。
            r = r + (highlight[0] - r) * blend
            g = g + (highlight[1] - g) * blend
            b = b + (highlight[2] - b) * blend
            px[x, y] = glow.map_rgb((int(r), int(g), int(b), a))
    del px   # 释放像素锁（不释放的话之后画这个贴图会报错）
    return glow


def make_ice_tint(surface, ratio):
    """
    把一张贴图整体往"冰蓝色"里混，返回混好的新贴图（原贴图不动）。
    冰冻方块技能用：被减速的方块贴图"变蓝一些"（ratio 小），
    被冻住的方块贴图变成"被冻住的样子"（ratio 大，接近冰蓝色）。

    参数：
        surface —— 原来的贴图（pygame 的图片对象）
        ratio   —— 混入冰蓝色的比例，0~1：
                   0   = 完全不变
                   0.35 = 轻微变蓝（给"被减速"的方块用）
                   0.7  = 明显变成冰蓝色（给"被冻住"的方块用）
                   1   = 整张贴图全部变成冰蓝色

    原理（两步，每步都不影响透明度）：
        1. 先把整张贴图变暗（乘以 1-ratio）：
           BLEND_RGB_MULT 是"颜色相乘"，乘 255×(1-ratio) 就是把每个
           颜色通道按比例压暗。
        2. 再把冰蓝色按比例叠上去（加回 ratio 份的冰蓝）：
           BLEND_RGB_ADD 是"颜色相加"，把冰蓝的每个通道乘 ratio 后加进去。
        两步合起来 = 原来的颜色 × (1-ratio) + 冰蓝 × ratio，
        也就是"往冰蓝色里混入 ratio 比例"，越混越蓝。
    """
    # 冰蓝色的三个通道值（R, G, B），偏蓝偏亮，看着就像冰块
    ice_color = (150, 210, 255)
    # copy() 复制一份，原来的贴图保留不动（之后还能恢复原色）
    tinted = surface.copy()
    # 第一步：整体压暗（颜色相乘，通道值 × (1 - ratio)）
    keep = int((1.0 - ratio) * 255)
    tinted.fill((keep, keep, keep), special_flags=pygame.BLEND_RGB_MULT)
    # 第二步：把冰蓝色按比例加进去（每个通道 + 冰蓝 × ratio）
    tinted.fill(
        (int(ice_color[0] * ratio), int(ice_color[1] * ratio), int(ice_color[2] * ratio)),
        special_flags=pygame.BLEND_RGB_ADD)
    return tinted


def make_team_ring(ball, superscale):
    """
    生成某个方块的"队伍边框"图片：一张透明底的图片，只在碰撞箱边缘
    画一圈半透明的队伍颜色边框。方块编入队伍的那一刻调用一次，
    之后每帧直接贴到方块上（见画画面部分）。
    效果：编入 A 队的方块贴图边缘出现一圈半透明的红色边框，依此类推。

    参数：
        ball       —— 方块字典（要用它的 team / hitbox_width / hitbox_height）
        superscale —— 超采样倍数（画面先画大 superscale 倍再缩小，
                      边框也要跟着放大 superscale 倍，贴上去才正好）
    颜色、粗细、不透明度都在 config.py 的"阵营（队伍）设置"里调：
        TEAM_COLORS         每个队伍的边框颜色（A=红 B=蓝 C=绿 D=黄）
        TEAM_RING_THICKNESS 边框粗细（显示像素）
        TEAM_RING_OPACITY   边框不透明度（0~255）
    """
    # 隐藏阵营（电极阵营）不画可见边框，只对 A/B/C/D 正常队伍生成边框。
    if ball["team"] not in config.TEAM_COLORS:
        return None
    # 边框图片和贴图一样大（碰撞箱外接正方形 × 超采样倍数）
    width = int(ball["hitbox_width"] * superscale)
    height = int(ball["hitbox_height"] * superscale)
    # 边框粗细换算成画布像素（显示像素 × 超采样倍数，至少 2 个画布像素，
    # 否则太细会画不出来）
    thickness = max(2, int(round(config.TEAM_RING_THICKNESS * superscale)))
    # 从 config.py 查这个队伍的颜色（R, G, B）
    color = config.TEAM_COLORS[ball["team"]]
    # 新建一张"带透明度"的图片（SRCALPHA = 每个像素都能有透明通道），
    # 全透明底，等下只画一圈边框上去
    ring = pygame.Surface((width, height), pygame.SRCALPHA)
    # 在图片边缘画一圈边框：颜色 = 队伍颜色 + 不透明度（config.py 里调）。
    # pygame 的边框会沿着图片边缘往里画，正好一圈"套"在贴图边缘上，
    # 因为是半透明的，下面的贴图还能透出来。
    pygame.draw.rect(
        ring, (color[0], color[1], color[2], config.TEAM_RING_OPACITY),
        (0, 0, width, height), thickness)
    return ring


def 图标方块():
    """
    加载 icon.jpg 作为窗口标题栏的图标。
    返回一个 pygame 的 Surface（图片）对象。
    """
    icon_path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "icon.jpg")
    if os.path.exists(icon_path):
        icon = pygame.image.load(icon_path)
        # 缩放到32x32（Windows标准图标尺寸）
        icon = pygame.transform.smoothscale(icon, (32, 32))
        return icon
    else:
        # 如果找不到图标文件，返回白色方块作为备用
        surface = pygame.Surface((32, 32))
        surface.fill((255, 255, 255))
        return surface


# 程序入口：这一行保证"双击运行时"从 main 函数开始
if __name__ == "__main__":
    main()
