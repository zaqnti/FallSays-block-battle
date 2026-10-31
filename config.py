import os
import skill_loader

# ---------- 文字显示设置 ----------
FONT_NAME = "Microsoft YaHei,SimHei,SimSun"  # 游戏内默认字体；多个字体名用英文逗号分隔，按顺序查找

START_TEXT = "开始游戏"  # "开始游戏"按钮上显示的字
START_TEXT_FONT_SIZE = 60  # 按钮文字的字号（数字越大字越大）
START_TEXT_COLOR = (120, 120, 120)  # 按钮文字平时的颜色（R, G, B 每份 0~255）
START_TEXT_HOVER_COLOR = (40, 40, 40)  # 鼠标指到按钮上时，文字变暗成的颜色
START_TEXT_SHADOW = None  # 文字阴影偏移（相对字号）；None = 无阴影，如 (1.2, 1.2)

FREEZE_INFO_FONT_SIZE = 16  # 冰冻剩余时间/被撞次数小数字号
COORD_TEXT_FONT_SIZE = 24  # 拖动时坐标显示字号
VICTORY_TEXT_SHADOW = (1.2, 1.2)  # 结局文字阴影偏移（相对字号）；None = 无阴影

# ---------- 方块图鉴 ----------
# 图鉴字段顺序固定：speed → size → mass → hitbox_type → texture → max_hp → hp → attack → defense → 技能 → 特殊效果 → tag
# speed 像素/秒；size 像素；mass 质量；max_hp/hp/attack/defense 点数；技能/特殊效果 填英文逗号分隔的 id
# defense（防御）是方块的数值属性：每次受到“攻击”类伤害时先按 1:1 减掉防御点数（最低减到 0），
# 减完再算【免疫】等减伤；护盾先挡，护盾挡完剩下的才吃方块防御，方块防御不影响护盾。0 = 没有防御。
# hitbox_type 写 square/circle；texture 写 textures 目录下的相对路径
# tag = 方块自己的“额外 tag”（英文逗号分隔的小写英文 id；没有就写空串）。
# 技能和特殊效果里带的 tag 会在创建方块时自动汇总，不用在这里重复写；规则见 机制约定/tag与标签.md。
# 观赏性调整后的数值基准：所有方块的初始生命（max_hp / hp）已按 3 倍、初始攻击力（attack）按 1.5 倍设置；
# 之后再新增的方块直接按“当前基准”的数值填写，不再重复乘倍率；
# 游戏内“加生命 / 加攻击”的数值按当前平衡逐项调整，以各行的数值和行尾注释为准。
小球图鉴 = {
    "block_1": {  # 普通方块
        "speed": 200.0,  # 速度（像素/秒）
        "size": 50,  # 尺寸（像素）：正方形 = 边长，圆形 = 半径
        "mass": 100,  # 质量：越大越难被撞开；撞墙不损失速度
        "hitbox_type": "square",
        "texture": "units/block_1.png",
        "max_hp": 600,  # 最大生命值（已按生命倍率 ×3 调整）
        "hp": 600,  # 初始生命值（建议与最大生命值相同）
        "attack": 30,  # 攻击力：每次碰撞让对方失去的生命值（已按攻击倍率 ×1.5 调整）
        "defense": 0,  # 防御：每次受到攻击类伤害先减这么多点（0 = 没有防御）
        "price": 40,  # 价格：赌斗场按价格生成阵容时，这个方块算多少钱（0 及以上；已按 2 倍调整）
        "技能": "",  # 技能 id 列表（英文逗号分隔；没有写空串）
        "特殊效果": "",  # 特殊效果 id 列表（英文逗号分隔；没有写空串）
        "tag": "basic",  # 方块额外 tag：基础方块（技能/特殊效果的 tag 会自动获得，不用重复写）
    },

    "block_guard": {  # 守卫方块：走得慢、皮厚、有防御的肉盾
        "speed": 80.0,  # 速度（像素/秒）：比普通方块的 200 慢很多，稳稳地挪
        "size": 50,  # 尺寸（像素）：和普通方块一样
        "mass": 100,  # 质量：和普通方块一样
        "hitbox_type": "square",
        "texture": "units/block_guard.jpg",  # 贴图：灰底 + 中间一个护盾图案
        "max_hp": 600,  # 最大生命值：和普通方块一样
        "hp": 600,  # 初始生命值（与最大生命值相同 = 开局满血）
        "attack": 15,  # 攻击力：普通方块 30 的一半（打得轻，靠防御磨）
        "defense": 20,  # 防御：每次受到攻击类伤害先减 20 点（最低减到 0）
        "price": 56,  # 价格：赌斗场按价格生成阵容时，这个方块算多少钱（0 及以上；已按 2 倍调整）
        "技能": "",  # 技能 id 列表（没有技能）
        "特殊效果": "",  # 特殊效果 id 列表（没有特殊效果）
        "tag": "basic",  # 方块额外 tag：基础方块（和普通方块相同）
    },

    "bazi": {  # 靶子：血极厚、攻击为 0，用来测试谁打得多
        "speed": 200.0,  # 速度（像素/秒）
        "size": 250,  # 尺寸（像素）：250 较大，容易被打中
        "mass": 900,  # 质量 900：普通方块的 9 倍（3×3），撞起来很重
        "hitbox_type": "square",
        "texture": "units/block_1.png",
        "max_hp": 300000000,  # 最大生命 3 亿（几乎打不死）
        "hp": 300000000,  # 初始生命 3 亿
        "attack": 0,  # 攻击力 0
        "defense": 0,  # 防御：每次受到攻击类伤害先减这么多点（0 = 没有防御）
        "price": 600,  # 价格：靶子是高价彩蛋（普通方块 2 倍后约 40~110），只有第 3 场预算很高时才可能被抽到
        "技能": "",  # 技能 id 列表（靶子没有技能）
        "特殊效果": "",  # 特殊效果 id 列表（靶子没有特殊效果）
        "tag": "training",  # 方块额外 tag：训练用靶子
    },

    "block_ice": {  # 冰冻方块
        "speed": 300.0,  # 速度（像素/秒）
        "size": 50,  # 尺寸（像素）
        "mass": 100,  # 质量：越大越推不动；越小越容易被撞飞
        "hitbox_type": "square",
        "texture": "units/block_ice.png",
        "max_hp": 450,  # 最大生命值（已按生命倍率 ×3 调整）
        "hp": 450,  # 初始生命值
        "attack": 22.5,  # 攻击力（已按攻击倍率 ×1.5 调整）
        "defense": 0,  # 防御：每次受到攻击类伤害先减这么多点（0 = 没有防御）
        "price": 48,  # 价格：赌斗场按价格生成阵容时，这个方块算多少钱（0 及以上；已按 2 倍调整）
        "技能": "apply_freeze,extend_freeze",  # 技能：冰冻撞击、冰冻延长
        "特殊效果": "immune_freeze",  # 特殊效果：冰冻免疫
        "tag": "controller",  # 方块额外 tag：控制型（冰冻/减速的 tag 由技能和特殊效果自动获得）
    },

    "block_fire": {  # 火焰方块
        "speed": 300.0,  # 速度（像素/秒）
        "size": 50,  # 尺寸（像素）
        "mass": 100,  # 质量
        "hitbox_type": "square",
        "texture": "units/block_fire.png",
        "max_hp": 600,  # 最大生命值（已按生命倍率 ×3 调整）
        "hp": 600,  # 初始生命值
        "attack": 7.5,  # 攻击力（已按攻击倍率 ×1.5 调整）
        "defense": 0,  # 防御：每次受到攻击类伤害先减这么多点（0 = 没有防御）
        "price": 52,  # 价格：赌斗场按价格生成阵容时，这个方块算多少钱（0 及以上；已按 2 倍调整）
        "技能": "apply_burn,plant_fire,flame_upgrade",  # 技能：火焰撞击、种火、烈焰升级
        "特殊效果": "immune_burn,immune_freeze,flame_resist",  # 特殊效果：烧伤免疫、冰冻免疫、【烈焰】火焰伤害×0.8
        "tag": "burner",  # 方块额外 tag：灼烧型（火焰/烧伤/免疫等 tag 由技能和特殊效果自动获得）
    },

    "block_electrode": {  # 电极方块（创建后变成一对正/负极方块）
        "speed": 200.0,  # 速度（像素/秒）
        "size": 50,  # 尺寸（像素）
        "mass": 100,  # 质量
        "hitbox_type": "square",
        "texture": "units/block_electrode.png",  # 贴图路径
        "max_hp": 600,  # 最大生命值（已按生命倍率 ×3 调整）
        "hp": 600,  # 初始生命值
        "attack": 30,  # 攻击力（已按攻击倍率 ×1.5 调整）
        "defense": 0,  # 防御：每次受到攻击类伤害先减这么多点（0 = 没有防御）
        "price": 110,  # 价格：电极方块生成的一对正/负极合计大约值这么多（已按 2 倍调整；实际按正负极+导线+连接加成计算）
        "技能": "spawn_electrode",  # 技能：电极生成
        "特殊效果": "",  # 特殊效果 id 列表（没有写空串）
        "tag": "summoner",  # 方块额外 tag：召唤型（生成电极的 tag 由技能自动获得）
    },

    "block_positive": {  # 正极方块
        "speed": 200.0,  # 速度（像素/秒）
        "size": 30,  # 尺寸（像素）
        "mass": 80,  # 质量
        "hitbox_type": "square",
        "texture": "units/block_positive.png",  # 贴图路径
        "max_hp": 390,  # 生命上限 390（已按生命倍率 ×3 调整）
        "hp": 390,  # 初始生命 390（与上限相同 = 开局满血）
        "attack": 15,  # 攻击力（已按攻击倍率 ×1.5 调整）
        "defense": 0,  # 防御：每次受到攻击类伤害先减这么多点（0 = 没有防御）
        "price": 24,  # 价格：单独一个正极没有负极配合时，赌斗场会把它的价格压得很低（已按 2 倍调整）
        "技能": "produce_charge,dodge_charge,grow_positive,faction_hp_bonus_positive,charge_positive",  # 技能 id 列表
        "特殊效果": "",  # 特殊效果 id 列表（没有写空串）
        "tag": "support",  # 方块额外 tag：辅助型（充能/回复/防御等 tag 由技能自动获得）
    },

    "block_negative": {  # 负极方块
        "speed": 200.0,  # 速度（像素/秒）
        "size": 30,  # 尺寸（像素）
        "mass": 50,  # 质量 50：比正极轻，更容易被撞飞
        "hitbox_type": "square",
        "texture": "units/block_negative.png",  # 贴图路径
        "max_hp": 390,  # 生命上限 390（已按生命倍率 ×3 调整）
        "hp": 390,  # 初始生命 390（与上限相同 = 开局满血）
        "attack": 15,  # 攻击力（已按攻击倍率 ×1.5 调整）
        "defense": 0,  # 防御：每次受到攻击类伤害先减这么多点（0 = 没有防御）
        "price": 24,  # 价格：单独一个负极没有正极配合时，赌斗场按这个基础价计算（已按 2 倍调整）
        "技能": "charge_boost,shoot_electric_ball,dodge_charge,charge_negative,faction_hp_bonus_negative",  # 技能 id 列表
        "特殊效果": "",  # 特殊效果 id 列表（没有写空串）
        "tag": "ranged",  # 方块额外 tag：远程型（雷电/电球/充能等 tag 由技能自动获得）
    },

}

BLOCK_DISPLAY_NAMES = {
    "block_1": "普通方块",
    "block_guard": "守卫方块",
    "bazi": "靶子",
    "block_ice": "冰冻方块",
    "block_fire": "火焰方块",
    "block_electrode": "电极方块",
    "block_positive": "正极方块",
    "block_negative": "负极方块",
}

# ---------- 技能图鉴（SKILL_DEFS） ----------
# polarity：bad = 负面（冻住照常生效）；good = 正面（冻住暂停）；delay = 冻住时记账、解冻补做
SKILL_DEFS = {
    "apply_freeze": {  # 冰冻方块：碰撞时施加冰-减速/冰冻
        "display_name": "冰冻撞击",
        "description": "撞到非队友时施加冰-减速；目标已有冰-减速时，删除冰-减速并改为冰冻。",
        "polarity": "bad",
        "触发条件": [
            {"类型": "碰撞", "参数": {"目标": "非队友"}},
        ],
        "效果": [
            {"类型": "冰冻", "参数": {"减速秒数": 5.0, "冰冻秒数": 3.0},
             "tag": ["ice", "freeze", "control", "debuff"]},
        ],
    },
    "extend_freeze": {  # 冰冻方块：撞到已冰冻目标时延长冰冻
        "display_name": "冰冻延长",
        "description": "撞到已被冰冻的目标时延长冰冻时间，并根据被冰块撞到的次数增加解冻伤害。",
        "polarity": "bad",
        "触发条件": [
            {"类型": "碰撞", "参数": {"目标": "已冰冻"}},
        ],
        "效果": [
            {"类型": "延长冰冻", "参数": {"延长秒数": 0.5},
             "tag": ["ice", "freeze", "control", "debuff"]},
        ],
    },
    "apply_burn": {  # 火焰方块：碰撞时叠加烧伤（含自伤和同队互烧）
        "display_name": "火焰撞击",
        "description": "撞到非队友时给目标累加烧伤等级和层数，并给自己增加烧伤；碰到同样拥有这个技能的友方火焰方块时，双方互相叠加烧伤。",
        "polarity": "bad",
        "触发条件": [
            {"类型": "碰撞", "参数": {"目标": "非队友"}},
            {"类型": "同队碰撞", "参数": {"目标": "队友"}},
        ],
        "效果": [
            {"类型": "烧伤", "参数": {
                "目标等级": 2, "目标层数": 2,
                "自己等级": 0, "自己层数": 2,
            }, "tag": ["fire", "burn", "debuff"]},
        ],
    },
    "plant_fire": {  # 火焰方块：种下地面火焰区
        "display_name": "种火",
        "description": "在碰撞中心种下一团火焰区；撞墙时在接触点种下更大、更久的火焰区。",
        "polarity": "bad",
        "触发条件": [
            {"类型": "碰撞"},
            {"类型": "撞墙"},
        ],
        "效果": [
            {"类型": "种火", "参数": {
                "进入等级": 1, "进入层数": 0,
                "贴图": "effects/fire_zone.png",
                "大小比例": 0.8, "持续时间": 4.8,
                "撞墙半径倍数": 2.5, "撞墙持续时间倍数": 1.5,
            }, "tag": ["fire", "zone", "burn", "debuff"]},
        ],
    },
    "flame_upgrade": {  # 火焰方块：烈焰升级
        "display_name": "烈焰升级",
        "description": "烧伤等级和层数同时达标时，消耗掉全部烧伤并自动强化自身。",
        "触发条件": [
            {"类型": "烧伤达标"},
        ],
        "效果": [
            {"类型": "烈焰升级", "tag": ["fire", "upgrade", "buff"]},
        ],
    },
    "spawn_electrode": {  # 电极方块：创建后召唤一组正负极
        "display_name": "电极生成",
        "description": "创建后立即消失，召唤一组正极方块和负极方块。",
        "触发条件": [
            {"类型": "创建"},
        ],
        "效果": [
            {"类型": "生成电极", "参数": {
                "半径": 100.0, "阵营后缀": "电极阵营",
                "正极方块": "block_positive", "负极方块": "block_negative",
            }, "tag": ["electric", "summon"]},
        ],
    },
    "produce_charge": {  # 正极方块：产生充能球
        "display_name": "充能球生产",
        "description": "定期产生充能球，包括蓝色球、黄色球、额外蓝球和连锁产出。",
        "tag": ["generator"],  # 技能额外 tag（效果里的 tag 会自动获得，这里只写额外的）
        "触发条件": [
            {"类型": "等待", "参数": {"时间": 2.4}},
            {"类型": "接球", "参数": {"条件": "收到球后"}},
        ],
        "效果": [
            {"类型": "产生充能球", "参数": {
                "连锁概率": 0.5, "额外蓝球概率": 0.25, "黄球最远距离": 3,
            }, "tag": ["electric", "charge", "summon"]},
        ],
    },
    "dodge_charge": {  # 正极方块、负极方块共用：充能闪避
        "display_name": "充能闪避",
        "description": "受到伤害时消耗充能层数让这次伤害无效；闪避成功时给直接相连的一个方块提供护盾。",
        "tag": ["defensive"],  # 技能额外 tag
        "触发条件": [
            {"类型": "受击", "参数": {"概率": 0.6, "最多次数": 5}},
        ],
        "效果": [
            {"类型": "闪避", "参数": {"护盾": 40},
             "tag": ["charge", "defense", "dodge"]},
        ],
    },
    "grow_positive": {  # 正极方块：长大与分裂
        "display_name": "正极长大",
        "description": "定时产球后有概率长大；长到上限时体型复原并分裂出新的电极方块。",
        "触发条件": [
            {"类型": "产球后", "参数": {"概率": 0.5}},
        ],
        "效果": [
            {"类型": "长大", "参数": {
                "每次尺寸": 2, "次数": 5,
                "分裂冲刺速度": 300.0, "冲刺衰减": 100.0,
            }, "tag": ["electric", "grow", "buff"]},
        ],
    },
    "faction_hp_bonus_positive": {  # 正极方块：阵营生命上限增幅
        "display_name": "正极阵营增幅",
        "description": "同一阵营的存活正极数量首次达到上限时，提高该阵营所有正极的生命上限；之后新生成的正极也带这份增幅。",
        "触发条件": [
            {"类型": "阵营数量", "参数": {"极": "正极", "数量": 6}},
        ],
        "效果": [
            {"类型": "阵营增幅", "参数": {"生命上限": 75},
             "tag": ["electric", "team_bonus", "buff", "life"]},
        ],
    },
    "charge_positive": {  # 正极方块：自身充能次数和充满效果
        "display_name": "正极充能",
        "description": "正极自身的充能次数上限；充满时给同一电集团的所有正极回血。",
        "触发条件": [
            {"类型": "充满"},
        ],
        "效果": [
            {"类型": "充能", "参数": {
                "次数上限": 5, "电荷": 2, "充满回血": 20,
                "方块id": "block_positive",
                "集团上限": 6, "阵营上限": 6, "最多直接负极": 2,
            }, "tag": ["electric", "charge", "heal", "life"]},
        ],
    },
    "charge_boost": {  # 负极方块：充能加成
        "display_name": "充能加成",
        "description": "收到充能球后获得短时间的加速和攻击力提升；再次收到会刷新时间。",
        "触发条件": [
            {"类型": "接球"},
        ],
        "效果": [
            {"类型": "充能加成", "参数": {"持续时间": 1.2},
             "tag": ["electric", "charge", "buff"]},
        ],
    },
    "shoot_electric_ball": {  # 负极方块：发射电球
        "display_name": "电球",
        "description": "充能加成期间再次被充能时，朝最近的敌方方块发射电球；连续发射有失败概率。",
        "触发条件": [
            {"类型": "接球", "参数": {"条件": "加成中"}},
        ],
        "效果": [
            {"类型": "电球", "参数": {
                "伤害": 25, "速度": 150.0, "追踪秒数": 3.0, "半径": 7.0,
                "连发惩罚秒数": 0.5, "连发失败概率": 0.4,
                # 电球命中算“雷电伤害 + 攻击 + 方块”；不写时默认“普通/攻击/方块”。
                "伤害类型": "雷电", "伤害区分": "攻击", "伤害来源": "方块",  # 雷电伤害 / 攻击 / 方块
            }, "tag": ["electric", "lightning", "damage", "projectile"]},
        ],
    },
    "charge_negative": {  # 负极方块：自身充能次数和充满效果
        "display_name": "负极充能",
        "description": "负极自身的充能次数上限；充满时回复自身生命。",
        "触发条件": [
            {"类型": "充满"},
        ],
        "效果": [
            {"类型": "充能", "参数": {
                "次数上限": 5, "电荷": -1, "充满回血": 30,
                "方块id": "block_negative",
                "集团上限": 3, "阵营上限": 3, "负电荷上限": 2,
            }, "tag": ["electric", "charge", "heal", "life"]},
        ],
    },
    "faction_hp_bonus_negative": {  # 负极方块：阵营生命上限增幅
        "display_name": "负极阵营增幅",
        "description": "同一阵营的存活负极数量首次达到上限时，提高该阵营所有负极的生命上限；之后新生成的负极也带这份增幅。",
        "触发条件": [
            {"类型": "阵营数量", "参数": {"极": "负极", "数量": 3}},
        ],
        "效果": [
            {"类型": "阵营增幅", "参数": {"生命上限": 60},
             "tag": ["electric", "team_bonus", "buff", "life"]},
        ],
    },

}

# ---------- 技能配置文件（技能配置.txt） ----------
# 技能配置.txt 可新增或覆盖技能；parameter_types.py 登记复杂参数类型
SKILL_CONFIG_FILE = os.path.join(
    os.path.dirname(os.path.abspath(__file__)), "技能配置.txt")
_CUSTOM_SKILLS, PARAMETER_ALIASES, SKILL_CONFIG_ERRORS = skill_loader.load_skill_file(
    SKILL_CONFIG_FILE)
for _skill_name, _custom_skill in _CUSTOM_SKILLS.items():
    SKILL_DEFS[_skill_name] = _custom_skill

# ---------- 特殊效果图鉴（EFFECT_DEFS） ----------
# 特殊效果里可以写 "shield_blocks_all": True，让这个方块的护盾连“失去生命/生命减少”也挡；
# 不写时护盾只挡“攻击”类伤害（2026-10-24 护盾修正）。目前没有特殊效果使用这个字段。
# 写了 "template": 模板id 的效果 = 用“特殊效果模板”，参数全在这几行里填，主程序不用改：
#   · damage_reduction（模板中文名【免疫】）：受到的 xx（最终）伤害降至 yy 倍；
#     必填 damage_types（伤害类型：普通/火焰/冰冻/雷电，多个用英文逗号分隔）
#     和 damage_multiplier（最终倍率）；可选 damage_subtypes（伤害子类型：碰撞，
#     不写 = 不限子类型）；只对“攻击”类伤害生效，护盾扣完后再乘，
#     而且只乘“最终伤害部分”——额外伤害排在最终伤害乘区后面，不参与减伤。
EFFECT_DEFS = {
    "immune_burn": {  # 免疫烧伤伤害
        "display_name": "烧伤免疫",
        "description": "免疫烧伤伤害，但仍会累积和消耗烧伤等级、层数。",
        "burn_tick_extra": 1.0,  # 烧伤掉层间隔额外增加的秒数
        "tag": ["fire", "burn", "immunity", "defense"],  # 特殊效果额外 tag
    },
    "immune_freeze": {  # 免疫冰-减速/冰冻
        "display_name": "冰冻免疫",
        "description": "免疫冰-减速和冰冻。",
        "tag": ["ice", "freeze", "immunity", "defense"],  # 特殊效果额外 tag
    },
    "flame_resist": {  # 【烈焰】：受到的火焰伤害降至 0.8 倍（用【免疫】模板）
        "display_name": "烈焰",
        "description": "你受到的火焰伤害降到 0.8 倍（最终伤害乘区：护盾扣完再乘，额外伤害在乘之后才加、不参与减伤）。",
        "template": "damage_reduction",  # 用的模板 id（模板在 主程序.py 的 EFFECT_TEMPLATES 登记）
        "damage_types": "火焰",  # 减伤管的伤害类型：普通/火焰/冰冻/雷电，多个用英文逗号分隔
        "damage_multiplier": 0.8,  # 最终伤害乘区：0.8 = 最终伤害部分只剩 80%（0 = 完全免疫；额外伤害不参与）
        "tag": ["fire", "resist", "defense"],  # 特殊效果额外 tag
    },
}

# ---------- 电极方块设置 ----------
ELECTRODE_RADIUS = 100.0  # 生成距离：正/负极到电极中心的半径（像素）
ELECTRODE_FACTION_SUFFIX = "电极阵营"  # 隐藏阵营名后缀：电极名 + 该后缀

# ---------- 充能设置（正/负极方块专属） ----------
CHARGE_BALL_INTERVAL = 2.4  # 生成间隔（秒）：正极每隔这么久沿每条导线发一颗球
CHARGE_BALL_SPEED = 300.0  # 充能球速度（像素/秒）
CHARGE_BALL_RADIUS = 6.0  # 充能球半径（像素）
CHARGE_BALL_COLOR = (70, 150, 255)  # 蓝球颜色（发给负极方块）
CHARGE_BALL_GLOW_COLOR = (185, 225, 255)  # 蓝球光晕颜色
CHARGE_BALL_CORE_COLOR = (230, 245, 255)  # 蓝球中心高光颜色
CHARGE_BALL_POSITIVE_COLOR = (255, 225, 60)  # 黄球颜色（发给正极方块）
CHARGE_BALL_POSITIVE_GLOW_COLOR = (255, 248, 190)  # 黄球光晕颜色
CHARGE_BALL_POSITIVE_CORE_COLOR = (255, 255, 255)  # 黄球中心高光颜色
POSITIVE_TRIGGER_CHANCE = 0.5  # 收到球后再产出一轮的概率（0 = 关闭）
POSITIVE_FULL_HEAL = 20  # 正极充满时，同电集团所有正极各回复的生命值
CHARGE_HEAL = 30  # 负极充满时回复的生命值
POSITIVE_YELLOW_CHARGE_CHANCE_START = 1.0  # 正极接收黄球的初始成功概率（1.0 = 必定成功）
POSITIVE_YELLOW_CHARGE_CHANCE_STEP = 0.05  # 每次成功充能后概率减少量
POSITIVE_YELLOW_CHARGE_FAIL_BONUS = 0.025  # 每次失败后概率增加量（上限 1.0）
POSITIVE_YELLOW_CHARGE_RECOVER_DELAY = 6.0  # 连续多少秒未成功后开始恢复概率
POSITIVE_YELLOW_CHARGE_RECOVER_SPEED = 0.05  # 恢复速度（每秒增加量）
CHARGE_NUM_FONT_RATIO = 0.75  # 充能数字字号 = 方块宽度 × 该比例
CHARGE_NUM_COLOR = (55, 130, 255)  # 充能数字颜色
CHARGE_NUM_OUTLINE_COLOR = (10, 35, 80)  # 充能数字描边颜色
CHARGE_NUM_OUTLINE_WIDTH = 1.3  # 充能数字描边粗细

# ---------- 正极额外蓝球设置 ----------
INDIRECT_BALL_CHANCE = 0.25  # 每轮额外补一颗蓝球的概率（0 = 关闭）
INDIRECT_BALL_COOLDOWN_SECONDS = 1.0  # 挑目标时“最近没被充过”的时间窗（秒）
INDIRECT_BALL_PASS_CHARGE_CHANCE = {  # 穿球充能概率（键 = 方块 id；0 = 关闭）
    "block_positive": 0.05,  # 穿过正极方块时的充能概率
    "block_negative": 0.15,  # 穿过负极方块时的充能概率
}

# ---------- 电球设置（负极方块专属） ----------
NEGATIVE_BOOST_SECONDS = 1.2  # 充能加成持续时间（秒）
ELECTRIC_BALL_SPEED = 150.0  # 电球速度（像素/秒）
ELECTRIC_BALL_DAMAGE = 25  # 电球命中伤害
ELECTRIC_BALL_HOMING_SECONDS = 3.0  # 追踪目标的时间（秒），之后直线飞行
ELECTRIC_BALL_RADIUS = 7.0  # 电球半径（像素，也用于碰撞判定）
ELECTRIC_BALL_COLOR = (45, 105, 255)  # 电球主体颜色
ELECTRIC_BALL_GLOW_COLOR = (140, 190, 255)  # 电球光晕颜色
ELECTRIC_BALL_CORE_COLOR = (240, 252, 255)  # 电球中心高光颜色
ELECTRIC_BALL_HEAT_SECONDS = 0.5  # 连发惩罚持续时间（秒）；0 = 关闭
ELECTRIC_BALL_HEAT_FAIL_CHANCE = 0.4  # 每条未恢复惩罚增加的失败概率（可叠加）

# ---------- 电极生成上限设置 ----------
SPAWN_CHARGE_MAX = 4  # 电集团电荷 ≥ 该值时 100% 生成负极
SPAWN_CHARGE_MIN = -2  # 电集团电荷 ≤ 该值时 100% 生成正极（须小于上面的最大值）

# ---------- 正极方块"长大分裂"设置 ----------
POSITIVE_CHILD_SPEED_BONUS = 300.0  # 旧兜底值：新正极出生时的额外速度（像素/秒）
POSITIVE_CHILD_SPEED_DECAY = 100.0  # 旧兜底值：额外速度每秒衰减量（像素/秒）

# ---------- 电极方块自动接线设置 ----------
ELECTRODE_AUTO_WIRE_RANGE = 200.0  # 自动连导线的触发距离（像素，按中心距）

# ---------- 电荷 / 连接 / 电集团设置 ----------
POSITIVE_MAX_DIRECT_NEGATIVES = 2  # 一个正极最多直接连接的负极数量
POSITIVE_YELLOW_BALL_MAX_DISTANCE = 3  # 黄球最远连接距离（每轮只发一颗）
CHARGE_BALL_YELLOW_DELAY = 0.6  # 黄球比蓝球晚出发的秒数
PASS_THROUGH_CHARGE_CHANCE = {  # 穿球充能概率（已关闭；键 = 方块 id）
    "block_negative": 0.0,  # 穿过负极方块的概率（0 = 关闭）
    "block_positive": 0.0,  # 穿过正极方块的概率（0 = 关闭）
}
NEGATIVE_NEG_CHARGE_LIMIT = 2  # 负极连负极时，附近负电荷总数上限
GROUP_CHARGE_HIGH = 4  # 电集团电荷 ≥ 该值时只能再连带负电荷的方块
GROUP_CHARGE_LOW = -2  # 电集团电荷 ≤ 该值时只能再连带正电荷的方块
ELECTRODE_SHORTCUT_MIN_DISTANCE = 2  # 电集团内连接距离大于该值时可补直连；0 = 关闭

# ---------- 状态机制（状态图鉴） ----------
# polarity 同上；icon 写贴图路径（如 "status/burn.png"）或 None
STATUS_DEFS = {
    "ice_slow": {  # 冰-减速
        "display_name": "冰-减速",  # 显示名
        "polarity": "bad",  # bad = 冻住时照常生效
        "slow_ratio": 0.3,  # 速度减少比例（0.3 = 减 30%）
        "attack_reduce_ratio": 0.2,  # 攻击力减少比例（0.2 = 标准乘区 -0.2，减 20%）
        "tint_ratio": 0.35,  # 贴图混入冰蓝色的比例
        "icon": None,  # buff 图标路径；None = 不显示
    },
    "frozen": {  # 冰冻
        "display_name": "冰冻",  # 显示名
        "polarity": "bad",  # bad = 冰冻倒计时照常走（务必保持 bad，否则会永久冻住）
        "thaw_damage_base": 20,  # 解冻时损失的基础生命
        "thaw_damage_ratio": 0.008,  # 解冻时额外损失最大生命的比例
        "freeze_hit_damage": 5,  # 被冻住时被撞：攻击方这次碰撞的额外伤害 +5
        "freeze_knock_ratio": 0.6,  # 被撞飞速度 = 撞击者速度 × 该比例
        "freeze_knock_decay": 5,  # 被撞飞速度每半秒衰减量
        "thaw_damage_hit_ratio": 0.0045,  # 每被冰块撞一次，理论上增加的最大生命比例（还要再乘下面的冰冻倍率）
        "thaw_damage_hit_ratio_multiplier": 0.9,  # 冰冻倍率：真实叠加比例 = 上面的比例 × 该值（0.9 = 只叠 90%；1.0 = 不衰减；0 = 叠不上去）
        "thaw_damage_hit_ratio_cap": 0.20,  # 叠加碎冰的常规上限比例
        "thaw_damage_hit_ratio_over_cap_multiplier": 0.5,  # 超过上限后每次叠加的倍率
        "thaw_damage_uncap_seconds": 45.0,  # 冻住超过该秒数后取消上限
        "thaw_damage_hit_ratio_break": 1.0,  # 叠加比例达到该值时立即解冻（1.0 = 100%）
        "tint_ratio": 0.7,  # 贴图混入冰蓝色的比例
        "icon": None,  # buff 图标路径；None = 不显示
    },
    "burn": {  # 烧伤
        "display_name": "烧伤",  # 显示名
        "polarity": "bad",  # bad = 冻住时照常结算
        "tick_interval": 1.2,  # 每隔多少秒烧一次
        "tick_interval_fire_extra": 1.0,  # 火焰方块触发烧伤的额外间隔（秒）
        "coef": 2.5,  # 每次伤害 = 烧伤等级 × 该系数
        "max_level": 999,  # 烧伤等级上限
        "max_stacks": 999,  # 烧伤层数上限
        "icon": "status/burn.png",  # buff 图标路径
    },
    "charge_boost": {  # 充能加成
        "display_name": "充能加成",  # 显示名
        "polarity": "good",  # good = 冻住时暂停
        "speed_bonus": 10.0,  # 移速加成（像素/秒）
        "attack_bonus": 3.0,  # 基础攻击力固定加成（直接并入初始参数，会吃百分比乘区；已按攻击倍率 ×1.5 调整）
        "icon": "status/charge_boost.png",  # buff 图标路径；None = 不显示
    },
}

# ---------- 技能说明配置（技能说明配置.txt） ----------
# 这里集中写所有技能 / 特殊效果 / buff 的中文描述；侧边栏“方块属性”里
# 点技能名、特殊效果名、buff 名时展开的就是这里的文字。
# 格式和说明见 技能说明配置.txt 顶部注释。
SKILL_DESCRIPTION_FILE = os.path.join(
    os.path.dirname(os.path.abspath(__file__)), "技能说明配置.txt")
_DESCRIPTION_SKILLS, _DESCRIPTION_EFFECTS, _DESCRIPTION_BUFFS, DESCRIPTION_ERRORS = \
    skill_loader.load_description_file(SKILL_DESCRIPTION_FILE)
for _description_id, _description_text in _DESCRIPTION_SKILLS.items():
    if _description_id in SKILL_DEFS:
        SKILL_DEFS[_description_id]["description"] = _description_text
    else:
        DESCRIPTION_ERRORS.append(
            "技能说明配置.txt：技能 id“{}”在技能图鉴里不存在。".format(
                _description_id))
for _description_id, _description_text in _DESCRIPTION_EFFECTS.items():
    if _description_id in EFFECT_DEFS:
        EFFECT_DEFS[_description_id]["description"] = _description_text
    else:
        DESCRIPTION_ERRORS.append(
            "技能说明配置.txt：特殊效果 id“{}”在特殊效果图鉴里不存在。".format(
                _description_id))
for _description_id, _description_text in _DESCRIPTION_BUFFS.items():
    if _description_id in STATUS_DEFS:
        STATUS_DEFS[_description_id]["description"] = _description_text
    else:
        DESCRIPTION_ERRORS.append(
            "技能说明配置.txt：buff id“{}”在状态图鉴里不存在。".format(
                _description_id))

# ---------- tag 中文名（界面显示用，和 机制约定/tag与标签.md 的对照表保持一致） ----------
# 代码里仍然只认英文 tag id；这里只负责把 id 翻成玩家看得懂的中文。
TAG_DISPLAY_NAMES = {
    "fire": "火焰",
    "ice": "冰",
    "lightning": "雷电",
    "electric": "电",
    "burn": "烧伤",
    "freeze": "冰冻",
    "damage": "伤害",
    "control": "控制",
    "debuff": "负面",
    "buff": "正面强化",
    "heal": "回复",
    "life": "生命",
    "defense": "防御",
    "dodge": "闪避",
    "immunity": "免疫",
    "resist": "减伤",
    "charge": "充能",
    "summon": "生成",
    "zone": "地面区域",
    "projectile": "飞行物",
    "grow": "长大",
    "team_bonus": "阵营增益",
    "upgrade": "升级",
    "generator": "产能",
    "sustain": "持续回复",
    "defensive": "防御向",
    "restriction": "佩戴限制",
    "basic": "基础",
    "training": "训练",
    "controller": "控制型",
    "burner": "灼烧型",
    "summoner": "召唤型",
    "support": "辅助",
    "ranged": "远程",
}

# ---------- buff栏（状态图标栏）设置 ----------
BUFFBAR_ENABLED = True  # 是否显示 buff 栏
BUFFBAR_ROWS = 3  # 总排数（每排 BUFFBAR_COLUMNS 格）
BUFFBAR_ROWS_IN_BLOCK = 1  # 画在方块内的排数，其余画在方块下方
BUFFBAR_COLUMNS = 3  # 每排格数；格子边长 = 方块宽 ÷ 该值
BUFFBAR_TILE_MIN_SIZE = 24.0  # 格子最小边长（像素）；0 = 不设下限
BUFFBAR_TILE_MAX_SIZE = 35.0  # 格子最大边长（像素）；0 = 不设上限

# ---------- 烧伤（burn）状态显示设置 ----------
BURN_ICON_GRID_RATIO = 1.5  # 烧伤图标大小 = 格子边长 × 该比例
BURN_NUM_FONT_SIZE_RATIO = 0.8  # 数字基准字号 = 图标大小 × 该比例（过大时自动缩小）
BURN_NUM_COLOR = (200, 130, 30)  # 等级/层数数字颜色

BURN_NUM_OUTLINE_COLOR = (20, 20, 45)  # 数字描边颜色
BURN_NUM_OUTLINE_WIDTH = 2.2  # 描边粗细（相对字号）

# ---------- 绳子（Rope）机制配置 ----------
ROPE_DEFS = {
    "default_rope_0": {  # 默认绳子0（不会断）
        "display_name": "默认绳子0",  # 显示名
        "default_length": 150.0,  # 默认长度（像素）
        "toughness": 0.5,  # 韧性：最大长度 = 默认长度 × (1 + 该值)
        "pull_exponent": 1.7,  # 拉力指数：超出长度的幂次
        "will_break": 0,  # 0 = 不会断；1 = 超过最大长度会断
        "price": 6,  # 价格：赌斗场里连一条这种绳子算多少钱
        "texture": "ropes/default_rope_0.png",  # 贴图路径
    },
    "default_rope_1": {  # 默认绳子1（会断）
        "display_name": "默认绳子1",  # 显示名
        "default_length": 150.0,  # 默认长度（像素）
        "toughness": 0.5,  # 韧性：最大长度 = 默认长度 × (1 + 该值)
        "pull_exponent": 1.1,  # 拉力指数
        "will_break": 1,  # 0 = 不会断；1 = 超过最大长度会断
        "price": 7,  # 价格：赌斗场里连一条这种绳子算多少钱
        "texture": "ropes/default_rope_1.png",  # 贴图路径
    },
    "wire": {  # 导线（电极方块自动连接用）
        "display_name": "导线",  # 显示名
        "default_length": 200.0,  # 默认长度（像素）
        "toughness": 0.4,  # 韧性：最大长度 = 默认长度 × (1 + 该值)
        "pull_exponent": 1.5,  # 拉力指数
        "will_break": 0,  # 0 = 不会断
        "price": 6,  # 价格：赌斗场里连一条导线算多少钱
        "texture": "ropes/wire.png",  # 贴图路径
    },
}
ROPE_PULL_COEF = 2.8  # 绳子拉力系数（越大越硬）

ROPE_DIRECTION_CHANGE_RATIO = 0.5  # 僵持时最大偏转角度 = 90° × 该值
ROPE_DIRECTION_CHANGE_INTERVAL = 1.2  # 僵持多少秒后偏转一次

ROPE_STUCK_SPIN_TAN_SPEED = 20.0  # 判定“原地转圈”的垂直速度差阈值（像素/秒）
ROPE_STUCK_SPIN_CM_SPEED = 20.0  # 判定“原地转圈”的整体速度上限（像素/秒）
ROPE_STUCK_STOP_CM_SPEED = 10.0  # 判定“几乎没动”的整体速度上限（像素/秒）
ROPE_STUCK_STOP_AVG_SPEED = 20.0  # 判定“几乎没动”的平均速度上限（像素/秒）

# ---------- 烈焰升级设置（火焰方块专属） ----------
FLAME_UPGRADE = [
    {  # 第 1 次升级
        "needs_level": 15,  # 所需烧伤等级
        "needs_stacks": 5,  # 所需烧伤层数
        "speed_bonus": 50,  # 航行速度提升量
        "hp_cost": 30,  # 升级时立即失去的生命（已按生命倍率 ×3 调整）
        "glow_radius": 0.4,  # 高亮半径（1.0 = 覆盖整个方块）
        "glow_strength": 0.45,  # 高亮强度（0~1）
    },
    {  # 第 2 次升级
        "needs_level": 20,  # 所需烧伤等级
        "needs_stacks": 10,  # 所需烧伤层数
        "max_hp_bonus": 60,  # 最大生命增加量（已按生命倍率 ×3 调整）
        "hp_bonus": 60,  # 当前生命增加量（已按生命倍率 ×3 调整）
        "attack_bonus": 7.5,  # 基础攻击力固定增加量（直接并入初始参数；已按攻击倍率 ×1.5 调整）
        "glow_radius": 0.75,  # 高亮半径
        "glow_strength": 0.6,  # 高亮强度
    },
    {  # 第 3 次升级
        "needs_level": 60,  # 所需烧伤等级
        "needs_stacks": 20,  # 所需烧伤层数
        "collision_damage_reduce": 5,  # 受到的碰撞伤害减少量（额外伤害里直接减，不参与乘区）
        "burn_heal_hp": 10,  # 烧伤层数每次 -1 时回复的生命
        "glow_radius": 1.35,  # 高亮半径（1.35 = 连角落也覆盖）
        "glow_strength": 0.8,  # 高亮强度
    },
]

# ---------- 超采样倍数 ----------
SUPERSCALE = 2  # 超采样倍数（整数）：2 = 平滑；4 = 更平滑但更吃性能；1 = 关闭

# ---------- 游戏主界面（打开游戏时的第一个画面）设置 ----------
# 打开游戏先显示一张"游戏主界面"（铺满整个窗口，包括平时的战斗场景、面板和侧边栏），
# 上面有大标题和按钮；点最大的那个"自定义模式"按钮才进入原来的编辑/对战界面。
# 对局中随时可以点面板左上角的"主界面"按钮回来（当前阵容保留，再点自定义模式接着玩）。
MAIN_MENU_BG_TOP_COLOR = (34, 46, 68)  # 主界面背景渐变的上方颜色（R,G,B）
MAIN_MENU_BG_BOTTOM_COLOR = (92, 118, 156)  # 主界面背景渐变的下方颜色（R,G,B）
MAIN_MENU_TITLE_TEXT = "方块战斗"  # 主界面大标题文字
MAIN_MENU_TITLE_FONT_SIZE = 92  # 大标题字号（数字越大字越大）
MAIN_MENU_TITLE_COLOR = (255, 255, 255)  # 大标题文字颜色
MAIN_MENU_TITLE_CENTER_Y = 250  # 大标题中心离窗口顶端的距离（像素）
MAIN_MENU_TITLE_SHADOW = (1.5, 1.5)  # 大标题阴影偏移（相对字号）；None = 不要阴影
MAIN_MENU_SUBTITLE_TEXT = "自动对战模拟器"  # 大标题下面的一行小字
MAIN_MENU_SUBTITLE_FONT_SIZE = 26  # 小字字号
MAIN_MENU_SUBTITLE_COLOR = (205, 220, 240)  # 小字颜色
MAIN_MENU_SUBTITLE_CENTER_Y = 332  # 小字中心离窗口顶端的距离（像素）

CUSTOM_MODE_BUTTON_TEXT = "自定义模式"  # 主界面正中间那个大按钮的文字
CUSTOM_MODE_BUTTON_WIDTH = 340  # 按钮宽度（像素）
CUSTOM_MODE_BUTTON_HEIGHT = 86  # 按钮高度（像素）
CUSTOM_MODE_BUTTON_CENTER_Y = 500  # 按钮中心离窗口顶端的距离（像素）
CUSTOM_MODE_BUTTON_FONT_SIZE = 38  # 按钮文字字号
CUSTOM_MODE_BUTTON_COLOR = (245, 190, 95)  # 按钮平时底色
CUSTOM_MODE_BUTTON_HOVER_COLOR = (255, 212, 125)  # 鼠标指到按钮上时的底色
CUSTOM_MODE_BUTTON_BORDER_COLOR = (110, 75, 20)  # 按钮边框颜色
CUSTOM_MODE_BUTTON_BORDER_WIDTH = 3  # 按钮边框粗细（像素）
CUSTOM_MODE_BUTTON_TEXT_COLOR = (45, 30, 5)  # 按钮文字颜色
CUSTOM_MODE_BUTTON_RADIUS = 14  # 按钮圆角半径（像素；0 = 直角）

# 主界面上"赌斗场"按钮：和"自定义模式"并排，点了进入"赌斗场入场"画面。
ARENA_MODE_BUTTON_TEXT = "赌斗场"  # 按钮文字
ARENA_MODE_BUTTON_WIDTH = 200  # 按钮宽度（像素）
ARENA_MODE_BUTTON_HEIGHT = 86  # 按钮高度（像素）
ARENA_MODE_BUTTON_GAP = 30  # 和"自定义模式"之间的空隙（像素）
ARENA_MODE_BUTTON_FONT_SIZE = 34  # 按钮文字字号
ARENA_MODE_BUTTON_COLOR = (190, 120, 235)  # 按钮平时底色
ARENA_MODE_BUTTON_HOVER_COLOR = (210, 150, 250)  # 鼠标指上去时的底色
ARENA_MODE_BUTTON_BORDER_COLOR = (75, 40, 105)  # 按钮边框颜色
ARENA_MODE_BUTTON_BORDER_WIDTH = 3  # 按钮边框粗细（像素）
ARENA_MODE_BUTTON_TEXT_COLOR = (32, 16, 48)  # 按钮文字颜色
ARENA_MODE_BUTTON_RADIUS = 14  # 按钮圆角半径（像素；0 = 直角）

MAIN_MENU_TIPS_TEXT = "自定义模式自由摆阵，赌斗场按价格随机组队对战"  # 两个大按钮下面的一行提示
MAIN_MENU_TIPS_FONT_SIZE = 20  # 提示文字字号
MAIN_MENU_TIPS_COLOR = (215, 228, 245)  # 提示文字颜色
MAIN_MENU_TIPS_CENTER_Y = 582  # 提示文字中心离窗口顶端的距离（像素）

QUIT_BUTTON_TEXT = "退出游戏"  # 主界面下方"退出游戏"按钮的文字
QUIT_BUTTON_WIDTH = 180  # 按钮宽度（像素）
QUIT_BUTTON_HEIGHT = 48  # 按钮高度（像素）
QUIT_BUTTON_CENTER_Y = 668  # 按钮中心离窗口顶端的距离（像素）
QUIT_BUTTON_FONT_SIZE = 22  # 按钮文字字号
QUIT_BUTTON_COLOR = (70, 82, 100)  # 按钮平时底色
QUIT_BUTTON_HOVER_COLOR = (98, 114, 138)  # 鼠标指到按钮上时的底色
QUIT_BUTTON_BORDER_COLOR = (150, 165, 185)  # 按钮边框颜色
QUIT_BUTTON_BORDER_WIDTH = 2  # 按钮边框粗细（像素）
QUIT_BUTTON_TEXT_COLOR = (232, 240, 250)  # 按钮文字颜色
QUIT_BUTTON_RADIUS = 10  # 按钮圆角半径（像素；0 = 直角）

MAIN_MENU_HINT_TEXT = "按 ESC 键也可以退出游戏"  # 主界面最底下一行小字
MAIN_MENU_HINT_FONT_SIZE = 18  # 小字字号
MAIN_MENU_HINT_COLOR = (170, 186, 208)  # 小字颜色
MAIN_MENU_HINT_BOTTOM_MARGIN = 30  # 小字离窗口底边的距离（像素）

# 面板左上角的"主界面"按钮（在暂停/返回按钮右边；点它回到游戏主界面，当前阵容保留）
MAIN_MENU_HOME_BUTTON_TEXT = "主界面"  # 按钮文字
MAIN_MENU_HOME_BUTTON_WIDTH = 96  # 按钮宽度（像素）
MAIN_MENU_HOME_BUTTON_HEIGHT = 44  # 按钮高度（像素）
MAIN_MENU_HOME_BUTTON_MARGIN = 16  # 按钮离面板上边的距离（像素，和暂停按钮对齐）
MAIN_MENU_HOME_BUTTON_GAP = 12  # 按钮与左边暂停/返回按钮之间的空隙（像素）
MAIN_MENU_HOME_BUTTON_FONT_SIZE = 20  # 按钮字号
MAIN_MENU_HOME_BUTTON_COLOR = (120, 160, 210)  # 按钮平时底色
MAIN_MENU_HOME_BUTTON_HOVER_COLOR = (100, 140, 195)  # 鼠标指到按钮上时的底色
MAIN_MENU_HOME_BUTTON_BORDER_COLOR = (40, 55, 80)  # 按钮边框颜色
MAIN_MENU_HOME_BUTTON_BORDER_WIDTH = 1.0  # 按钮边框粗细（像素）
MAIN_MENU_HOME_BUTTON_TEXT_COLOR = (20, 28, 42)  # 按钮文字颜色

# ---------- 赌斗场入场画面设置 ----------
# 主界面点"赌斗场"后进入这张铺满窗口的画面：中间一个"很高但不宽"的圆角按钮，
# 按钮中间竖着写"初级场"；点它进入赌斗场战斗画面。
ARENA_ENTRY_TITLE_TEXT = "赌斗场入场"  # 画面大标题
ARENA_ENTRY_TITLE_FONT_SIZE = 64  # 大标题字号
ARENA_ENTRY_TITLE_COLOR = (255, 255, 255)  # 大标题颜色
ARENA_ENTRY_TITLE_CENTER_Y = 160  # 大标题中心离窗口顶端的距离（像素）
ARENA_ENTRY_TITLE_SHADOW = (1.5, 1.5)  # 大标题阴影偏移（相对字号）；None = 不要阴影
ARENA_ENTRY_SUBTITLE_TEXT = "初级场：三场随机阵容自动对战"  # 大标题下面的一行小字
ARENA_ENTRY_SUBTITLE_FONT_SIZE = 24  # 小字字号
ARENA_ENTRY_SUBTITLE_COLOR = (210, 222, 240)  # 小字颜色
ARENA_ENTRY_SUBTITLE_CENTER_Y = 232  # 小字中心离窗口顶端的距离（像素）

ARENA_PRIMARY_BUTTON_TEXT = "初级场"  # 中间那个竖排按钮的文字（每个字竖着排）
ARENA_PRIMARY_BUTTON_WIDTH = 160  # 按钮宽度（像素；很高但不宽）
ARENA_PRIMARY_BUTTON_HEIGHT = 380  # 按钮高度（像素）
ARENA_PRIMARY_BUTTON_CENTER_Y = 470  # 按钮中心离窗口顶端的距离（像素）
ARENA_PRIMARY_BUTTON_FONT_SIZE = 46  # 按钮文字字号
ARENA_PRIMARY_BUTTON_CHAR_GAP = 92  # 竖排时相邻两个字的中心距离（像素）
ARENA_PRIMARY_BUTTON_RADIUS = 26  # 按钮圆角半径（像素；0 = 直角）
ARENA_PRIMARY_BUTTON_COLOR = (214, 120, 92)  # 按钮平时底色
ARENA_PRIMARY_BUTTON_HOVER_COLOR = (238, 148, 116)  # 鼠标指上去时的底色
ARENA_PRIMARY_BUTTON_BORDER_COLOR = (92, 42, 28)  # 按钮边框颜色
ARENA_PRIMARY_BUTTON_BORDER_WIDTH = 4  # 按钮边框粗细（像素）
ARENA_PRIMARY_BUTTON_TEXT_COLOR = (255, 246, 236)  # 按钮文字颜色

ARENA_ENTRY_HINT_TEXT = "点击初级场，开始三场赌斗"  # 竖排按钮下面的提示
ARENA_ENTRY_HINT_FONT_SIZE = 20  # 提示字号
ARENA_ENTRY_HINT_COLOR = (205, 218, 236)  # 提示颜色
ARENA_ENTRY_HINT_CENTER_Y = 704  # 提示中心离窗口顶端的距离（像素）

ARENA_ENTRY_BACK_TEXT = "返回主界面"  # 入场画面最下面返回按钮的文字
ARENA_ENTRY_BACK_WIDTH = 180  # 按钮宽度（像素）
ARENA_ENTRY_BACK_HEIGHT = 48  # 按钮高度（像素）
ARENA_ENTRY_BACK_CENTER_Y = 790  # 按钮中心离窗口顶端的距离（像素）
ARENA_ENTRY_BACK_FONT_SIZE = 22  # 按钮字号
ARENA_ENTRY_BACK_COLOR = (70, 82, 100)  # 按钮平时底色
ARENA_ENTRY_BACK_HOVER_COLOR = (98, 114, 138)  # 鼠标指上去时的底色
ARENA_ENTRY_BACK_BORDER_COLOR = (150, 165, 185)  # 按钮边框颜色
ARENA_ENTRY_BACK_BORDER_WIDTH = 2  # 按钮边框粗细（像素）
ARENA_ENTRY_BACK_TEXT_COLOR = (232, 240, 250)  # 按钮文字颜色
ARENA_ENTRY_BACK_RADIUS = 10  # 按钮圆角半径（像素；0 = 直角）

# ---------- 赌斗场（初级场）对战设置 ----------
# 进入初级场后，平台中间显示"开始赌斗"；点它开始第 1/3 场。
# 每场按"价格"随机生成左右两边各 30% 区域内的方块，打完再自动开下一场。
ARENA_START_TEXT = "开始赌斗"  # 赌斗场里代替"开始游戏"的按钮文字
ARENA_ROUND_COUNT = 3  # 一共打几场
ARENA_ROUND_TEXT_FORMAT = "第{}/{}场"  # 面板中间上部显示的场次文字
ARENA_ROUND_TEXT_FONT_SIZE = 30  # 场次文字字号
ARENA_ROUND_TEXT_COLOR = (70, 55, 95)  # 场次文字颜色
ARENA_ROUND_TEXT_CENTER_Y = 704  # 场次文字中心离窗口顶端的距离（像素）
ARENA_RESULT_FONT_SIZE = 22  # 三场打完后结果文字字号
ARENA_RESULT_COLOR = (60, 60, 60)  # 结果文字颜色
ARENA_RESULT_CENTER_Y = 762  # 结果文字中心离窗口顶端的距离（像素）
ARENA_NEXT_ROUND_HINT_TEXT = "下一场准备中…"  # 一场打完、等下一场时显示的文字
ARENA_RESULT_WIN_FORMAT = "赌斗结果：{team} {wins} 胜 {losses} 负 {draws} 平"  # 有胜负时的结果文字
ARENA_RESULT_DRAW_TEXT = "赌斗结果：平局"  # 三场打平（或无法分出胜负）时的结果文字
ARENA_ROUND_BREAK_SECONDS = 2.0  # 一场打完后等几秒再自动开下一场

# 赌斗场左上角的"返回"按钮（场次进行中一直是灰色、点不了；三场打完后才可以点）
ARENA_BACK_BUTTON_TEXT = "返回"  # 按钮文字
ARENA_BACK_BUTTON_DISABLED_COLOR = (185, 185, 185)  # 进行中的灰色底色
ARENA_BACK_BUTTON_COLOR = (200, 150, 235)  # 三场打完后可点时的底色
ARENA_BACK_BUTTON_HOVER_COLOR = (218, 175, 248)  # 鼠标指上去时的底色
ARENA_BACK_BUTTON_BORDER_COLOR = (80, 80, 80)  # 按钮边框颜色
ARENA_BACK_BUTTON_BORDER_WIDTH = 1.0  # 按钮边框粗细（像素）
ARENA_BACK_BUTTON_TEXT_COLOR = (40, 40, 40)  # 按钮文字颜色

# 每场都能生成的方块（靶子 bazi 是高价彩蛋，只有预算很高时才会出现）
ARENA_BLOCK_POOL = ("block_1", "block_guard", "block_ice", "block_fire",
                    "block_electrode", "block_positive", "block_negative",
                    "bazi")
# 每一场的"生成价格"范围：所有方块价格已经 ×2，这里把范围也整体抬高一些。
# 第 1 场最小、第 3 场最大；靶子价格 600，只有第 3 场预算接近上限时才买得起。
ARENA_PRICE_RANGES = (
    (140, 300),   # 第 1 场
    (190, 420),   # 第 2 场
    (260, 620),   # 第 3 场
)
ARENA_PRICE_ERROR = 12  # 价格误差：实际总价不能低于"生成价格 - 这个数"
ARENA_ROUND_MAX_SECONDS = 180  # 一场最多打多少秒；超时按两边剩余生命比例判胜负（防靶子彩蛋卡死）
ARENA_MAX_BLOCKS_PER_SIDE = 14  # 每边最多生成几个方块（防止一边塞得太满）
ARENA_MAX_ROPES_PER_SIDE = 3  # 每边最多额外连几条绳子
ARENA_ROPE_CHANCE = 0.10  # 每一对可连的方块之间，出现一条绳子的概率（较低）
ARENA_RANDOM_ROPE_IDS = ("default_rope_0", "default_rope_1")  # 随机连绳子时使用的绳子类型
ARENA_SIDE_REGION_RATIO = 0.30  # 左边/右边各占战斗平台宽度的比例
ARENA_SIDE_PADDING = 8  # 同一侧方块之间至少留出的空隙（像素）
ARENA_GENERATE_TRIES = 6  # 某一侧价格对不上时，整场重来最多试几次
ARENA_LONELY_POSITIVE_PRICE_FACTOR = 0.30  # 正极所在集团没有负极时，方块/导线价格打几折
ARENA_POLE_CONNECTION_BONUS = 25  # 正极和负极连在同一个集团时额外加的价格（平均加到集团里的绳子上）
ARENA_TEAM_NAME_PREFIX = {"A": "A方", "B": "B方"}  # 赌斗场生成方块时用的显示名前缀

# ---------- 赌斗场开战前：押注 / 倒计时 / 开始对赌 ----------
# 生成完两边方块后不直接开打：面板按钮全部消失，中间显示 x 金币和左右两个"就你了"，
# 面板顶部一条红线从右往左缩短；没选队伍时 y 秒后自动开打，
# 选了队伍则红线停住、另一队按钮变暗，平台中间出现"开始对赌"由玩家点。
ARENA_BET_COINS = (50, 60, 75)  # 第 1/2/3 场显示的金币数；这个数本身就是单场奖励（押对 +、押错 -）
ARENA_BET_SECONDS = (8.0, 10.0, 11.0)  # 第 1/2/3 场红线完全消失的时间（秒）
ARENA_BET_LINE_COLOR = (220, 45, 45)  # 面板顶部红线颜色
ARENA_BET_LINE_HEIGHT = 8  # 红线粗细（像素）
ARENA_BET_ROW_CENTER_Y = 780  # 金币 + 左右"就你了"按钮这一行的中心离窗口顶端（像素）
ARENA_BET_COIN_FONT_SIZE = 38  # 金币数字字号
ARENA_BET_COIN_TEXT_COLOR = (95, 65, 20)  # 金币数字颜色
ARENA_BET_COIN_GAP = 12  # 数字与金币图标之间的空隙（像素）
ARENA_BET_BUTTON_TEXT = "就你了"  # 左右两个押注按钮的文字
ARENA_BET_BUTTON_WIDTH = 220  # 按钮宽度（像素）
ARENA_BET_BUTTON_HEIGHT = 64  # 按钮高度（像素）
ARENA_BET_BUTTON_MARGIN = 50  # 按钮离面板左右边的距离（像素）
ARENA_BET_BUTTON_FONT_SIZE = 26  # 按钮文字字号
ARENA_BET_BUTTON_RADIUS = 12  # 按钮圆角半径（像素）
ARENA_BET_A_COLOR = (235, 120, 120)  # A 队（左侧）按钮平时底色
ARENA_BET_A_HOVER_COLOR = (250, 150, 150)  # A 队按钮悬停底色
ARENA_BET_A_BORDER_COLOR = (110, 45, 45)  # A 队按钮边框颜色
ARENA_BET_A_TEXT_COLOR = (60, 20, 20)  # A 队按钮文字颜色
ARENA_BET_B_COLOR = (120, 150, 235)  # B 队（右侧）按钮平时底色
ARENA_BET_B_HOVER_COLOR = (150, 180, 250)  # B 队按钮悬停底色
ARENA_BET_B_BORDER_COLOR = (40, 55, 110)  # B 队按钮边框颜色
ARENA_BET_B_TEXT_COLOR = (20, 30, 65)  # B 队按钮文字颜色
ARENA_BET_BUTTON_DISABLED_COLOR = (175, 175, 175)  # 已选边后另一队按钮变暗的底色
ARENA_BET_BUTTON_DISABLED_TEXT_COLOR = (100, 100, 100)  # 变暗按钮的文字颜色
ARENA_BET_TEAM_LABEL_FORMAT = "{}队"  # 按钮上方的队伍标签（A队 / B队）
ARENA_BET_TEAM_LABEL_FONT_SIZE = 20  # 队伍标签字号
ARENA_BET_TEAM_LABEL_CENTER_Y = 726  # 队伍标签中心离窗口顶端（像素）
ARENA_PREBATTLE_ROUND_TEXT_CENTER_Y = 648  # 押注阶段"第 x/3 场"文字中心（像素）
ARENA_START_FIGHT_BUTTON_TEXT = "开始对赌"  # 选好队伍后平台中间出现的按钮
ARENA_START_FIGHT_BUTTON_WIDTH = 260  # 按钮宽度（像素）
ARENA_START_FIGHT_BUTTON_HEIGHT = 80  # 按钮高度（像素）
ARENA_START_FIGHT_BUTTON_CENTER_Y = 300  # 按钮中心离窗口顶端（像素；战斗平台中间）
ARENA_START_FIGHT_BUTTON_FONT_SIZE = 34  # 按钮文字字号
ARENA_START_FIGHT_BUTTON_RADIUS = 16  # 按钮圆角半径（像素）
ARENA_START_FIGHT_BUTTON_COLOR = (245, 200, 95)  # 按钮平时底色
ARENA_START_FIGHT_BUTTON_HOVER_COLOR = (255, 220, 130)  # 按钮悬停底色
ARENA_START_FIGHT_BUTTON_BORDER_COLOR = (110, 75, 20)  # 按钮边框颜色
ARENA_START_FIGHT_BUTTON_BORDER_WIDTH = 3  # 按钮边框粗细（像素）
ARENA_START_FIGHT_BUTTON_TEXT_COLOR = (45, 30, 5)  # 按钮文字颜色

# ---------- 赌斗场奖励 / 三场结算 / 初级保护 ----------
# x 金币本身就是单场奖励（第 1/2/3 场 50/60/75，已经减半）。
# 押对 = +x；押错 = -x；平局或没选边 = 0。三场结束后统一加到 coins.txt。
ARENA_ACCUMULATED_TEXT = "当前已积累金币："  # 面板底部那行字的开头
ARENA_ACCUMULATED_FONT_SIZE = 22  # 字号
ARENA_ACCUMULATED_TEXT_COLOR = (70, 70, 70)  # 累计为 0 时的颜色
ARENA_ACCUMULATED_POSITIVE_COLOR = (30, 140, 60)  # 累计为正数时的颜色（绿色）
ARENA_ACCUMULATED_NEGATIVE_COLOR = (200, 50, 50)  # 累计为负数时的颜色（红色）
ARENA_ACCUMULATED_CENTER_Y = 850  # 这行字中心离窗口顶端（像素）
ARENA_SETTLEMENT_FONT_SIZE = 20  # 结算/初级保护文字字号
ARENA_SETTLEMENT_TEXT_COLOR = (70, 70, 70)  # 正常结算文字颜色
ARENA_SETTLEMENT_PROTECT_COLOR = (200, 40, 40)  # 初级保护文字颜色
ARENA_SETTLEMENT_CENTER_Y = 880  # 结算文字中心离窗口顶端（像素）
ARENA_PROTECT_NO_DEDUCT_TEXT = "初级保护：金币不足，本次不扣除"  # 金币 ≤0 时的提示
ARENA_PROTECT_CLAMP_TEXT = "初级保护：金币扣到 0（原本 {balance}，应扣 {loss}）"  # 会扣成负数时的提示
ARENA_SETTLEMENT_POSITIVE_FORMAT = "结算：+{amount} 金币，现在 {balance} 金币"  # 赢钱时的结算文字
ARENA_SETTLEMENT_NEGATIVE_FORMAT = "结算：-{loss} 金币，现在 {balance} 金币"  # 正常输钱时的结算文字
ARENA_SETTLEMENT_ZERO_TEXT = "结算：0 金币"  # 不输不赢时的结算文字
ARENA_SETTLEMENT_SAVE_FAILED_SUFFIX = "（金币文件保存失败）"  # 写 coins.txt 失败时追加

# ---------- 金币（货币系统）设置 ----------
# 金币数量保存在"游戏外文件夹"（默认 文档\BlockBattle）里的 coins.txt，文件里只写一个整数。
# 主界面右上角显示：左边是数字、右边是金币图标；图标是 textures\ui\coin.png。
COIN_FILE_NAME = "coins.txt"  # 金币文件在"游戏外文件夹"里的文件名
COIN_START_COUNT = 0  # 金币文件不存在时写入的初始金币数量（0 = 从零开始）
COIN_ICON_TEXTURE = "ui/coin.png"  # 金币图标贴图（textures 文件夹下的相对路径）
COIN_ICON_SIZE = 44  # 金币图标显示边长（像素）
COIN_ICON_MARGIN = 22  # 金币图标离主界面右上角的距离（像素）
COIN_TEXT_FONT_SIZE = 30  # 金币数字字号
COIN_TEXT_COLOR = (255, 228, 150)  # 金币数字颜色
COIN_TEXT_GAP = 10  # 数字与金币图标之间的空隙（像素）

# ---------- 面板（下方基地）设置 ----------
PANEL_BG_COLOR = (200, 200, 200)  # 面板底色（R,G,B）

# ---------- 右侧侧边栏（参战名单栏）设置 ----------
# 侧边栏 = 窗口最右边一整列：最上面是固定标题栏（现在只显示"面板"两个字），
# 下面的内容区可以用鼠标滚轮或按住拖动上下滚动。窗口总宽 = 战斗场景宽 + 这里。
SIDEBAR_WIDTH = 260  # 侧边栏宽度（像素）
SIDEBAR_BG_COLOR = (242, 245, 249)  # 侧边栏底色（R,G,B）
SIDEBAR_BORDER_COLOR = (150, 155, 162)  # 侧边栏与战斗场景之间的分隔线颜色
SIDEBAR_BORDER_WIDTH = 2  # 分隔线粗细（像素）

SIDEBAR_HEADER_HEIGHT = 56  # 顶部固定标题栏高度（像素，滚动时这一栏不动）
SIDEBAR_HEADER_BG_COLOR = (224, 230, 238)  # 标题栏底色
SIDEBAR_HEADER_TEXT = "面板"  # 标题栏左侧文字（这一栏留给以后扩展，现在只写这两个字）
SIDEBAR_HEADER_FONT_SIZE = 24  # 标题栏文字字号
SIDEBAR_HEADER_TEXT_COLOR = (40, 44, 50)  # 标题栏文字颜色
SIDEBAR_HEADER_PADDING_LEFT = 18  # 标题栏文字离左侧的距离（像素）
SIDEBAR_HEADER_BORDER_COLOR = (170, 176, 184)  # 标题栏底部横线颜色
SIDEBAR_HEADER_BORDER_WIDTH = 2  # 标题栏底部横线粗细（像素）

SIDEBAR_CONTENT_MARGIN = 12  # 内容区离侧边栏四边的留白（像素）
SIDEBAR_SECTION_GAP = 14  # 两个阵营卡片之间的空隙（像素，就是"每个阵营之间空一行"）

# 侧边栏两个分区的折叠标题行（上面"方块属性"，下面"存活方块"）
SIDEBAR_TOGGLE_ROW_HEIGHT = 34  # 标题行高度（像素）
SIDEBAR_DETAIL_TITLE = "方块属性："  # 上方分区标题（三角形单独画在它右边）
SIDEBAR_ROSTER_TITLE = "存活方块："  # 下方分区标题（三角形单独画在它右边）
SIDEBAR_TOGGLE_FONT_SIZE = 17  # 标题行文字字号
SIDEBAR_TOGGLE_TEXT_COLOR = (55, 60, 66)  # 标题行文字颜色
SIDEBAR_TOGGLE_BG_COLOR = (236, 240, 245)  # 标题行底色
SIDEBAR_TOGGLE_HOVER_COLOR = (225, 232, 241)  # 鼠标指上去时标题行底色
SIDEBAR_TOGGLE_TRIANGLE_COLOR = (80, 88, 98)  # 三角形颜色
SIDEBAR_TOGGLE_TRIANGLE_SIZE = 7  # 三角形半宽（像素；越大三角形越大）
SIDEBAR_TOGGLE_TRIANGLE_GAP = 4  # 三角形与标题文字的间距（像素）
SIDEBAR_TOGGLE_BORDER_COLOR = (200, 206, 214)  # 标题行底部细线颜色
SIDEBAR_TOGGLE_BORDER_WIDTH = 1  # 标题行底部细线粗细（像素）
SIDEBAR_DETAIL_DEFAULT_EXPANDED = True  # 打开游戏/重置时“方块属性”默认展开
SIDEBAR_ROSTER_DEFAULT_EXPANDED = True  # 打开游戏/重置时“存活方块”默认展开

# "方块属性"详情卡片（点战场里的方块后，在折叠标题行下面显示它的状态）
SIDEBAR_DETAIL_TITLE_FONT_SIZE = 18  # 方块名字字号
SIDEBAR_DETAIL_FONT_SIZE = 15  # 属性/技能/buff/标签文字字号
SIDEBAR_DETAIL_LINE_HEIGHT = 21  # 属性行行高（像素）
SIDEBAR_DETAIL_TITLE_LINE_HEIGHT = 24  # 方块名字行高（像素）
SIDEBAR_DETAIL_SECTION_GAP = 6  # 属性组（技能/buff/标签）之间的空隙（像素）
SIDEBAR_DETAIL_ITEM_GAP = 4  # 同一组里每行之间的空隙（像素）
SIDEBAR_DETAIL_HINT_TEXT = "战斗开始后点击方块查看"  # 还没选方块时的提示
SIDEBAR_DETAIL_HINT_COLOR = (135, 140, 146)  # 提示文字颜色
SIDEBAR_DETAIL_EMPTY_TEXT = "无"  # 技能/buff/标签为空时显示的字
SIDEBAR_DETAIL_EMPTY_COLOR = (150, 155, 162)  # 空内容文字颜色

# 点技能名展开的“技能说明框”样式
SIDEBAR_SKILL_DESC_BG_COLOR = (238, 243, 249)  # 说明框底色
SIDEBAR_SKILL_DESC_BORDER_COLOR = (198, 206, 216)  # 说明框边框颜色
SIDEBAR_SKILL_DESC_BORDER_WIDTH = 1  # 说明框边框粗细（像素）
SIDEBAR_SKILL_DESC_RADIUS = 6  # 说明框圆角半径（像素）
SIDEBAR_SKILL_DESC_PADDING = 8  # 说明框内边距（像素）
SIDEBAR_SKILL_DESC_GAP = 4  # 技能名和说明框之间的空隙（像素）
SIDEBAR_SKILL_DESC_FONT_SIZE = 14  # 说明文字字号
SIDEBAR_SKILL_DESC_LINE_HEIGHT = 20  # 说明文字行高（像素）
SIDEBAR_SKILL_DESC_TEXT_COLOR = (60, 66, 74)  # 说明文字颜色
SIDEBAR_SKILL_DESC_MISSING_TEXT = "（暂无描述）"  # 技能说明配置里漏写时的兜底文字
SIDEBAR_SELECTED_OUTLINE_COLOR = (255, 215, 70)  # 被选中方块外圈的黄色描边颜色
SIDEBAR_SELECTED_OUTLINE_WIDTH = 3  # 选中描边粗细（像素）
SIDEBAR_CARD_BG_COLOR = (255, 255, 255)  # 阵营卡片底色
SIDEBAR_CARD_BORDER_COLOR = (205, 210, 216)  # 阵营卡片边框颜色
SIDEBAR_CARD_BORDER_WIDTH = 1  # 阵营卡片边框粗细（像素）
SIDEBAR_CARD_RADIUS = 8  # 阵营卡片圆角半径（像素）
SIDEBAR_CARD_PADDING = 10  # 卡片内边距（像素）
SIDEBAR_CARD_TEXT_INDENT = 16  # 卡片内文字离左边的额外缩进（给阵营颜色小圆点留位置，像素）
SIDEBAR_ACCENT_WIDTH = 4  # 卡片左侧阵营颜色竖条宽度（像素）
SIDEBAR_FACTION_FONT_SIZE = 18  # 阵营标题字号
SIDEBAR_FACTION_LINE_HEIGHT = 26  # 阵营标题行高（像素）
SIDEBAR_BLOCK_FONT_SIZE = 17  # 方块名字字号
SIDEBAR_BLOCK_LINE_HEIGHT = 24  # 方块名字行高（像素）
SIDEBAR_UNIT_GAP = 4  # 同一阵营里两个方块之间的空隙（像素）
SIDEBAR_HEADER_UNIT_GAP = 6  # 阵营标题和第一个方块之间的空隙（像素）
SIDEBAR_TEXT_COLOR = (42, 45, 50)  # 阵营标题文字颜色
SIDEBAR_UNIT_TEXT_COLOR = (62, 66, 72)  # 方块名字文字颜色
SIDEBAR_EMPTY_TEXT = "暂无参战方块"  # 场上一个方块都没有时显示的提示
SIDEBAR_EMPTY_TEXT_COLOR = (135, 140, 146)  # 空提示文字颜色
SIDEBAR_EMPTY_FONT_SIZE = 17  # 空提示文字字号
SIDEBAR_NEUTRAL_TITLE = "无阵营单位："  # 无阵营分组标题（有阵营的写"阵营：A"这种）
SIDEBAR_NEUTRAL_COLOR = (125, 130, 136)  # 无阵营分组的圆点/竖条颜色
SIDEBAR_HIDDEN_FACTION_COLOR = (150, 100, 195)  # 隐藏电极阵营的圆点/竖条颜色

SIDEBAR_SCROLL_STEP = 44  # 鼠标滚轮滚一格滚动的距离（像素）
SIDEBAR_SCROLLBAR_WIDTH = 8  # 右侧滚动条宽度（像素）
SIDEBAR_SCROLLBAR_GAP = 4  # 滚动条与内容卡片之间的空隙（像素）
SIDEBAR_SCROLLBAR_MARGIN = 6  # 滚动条离侧边栏上下右边的距离（像素）
SIDEBAR_SCROLLBAR_MIN_THUMB = 28  # 滚动条滑块最小高度（像素）
SIDEBAR_SCROLLBAR_TRACK_COLOR = (214, 219, 225)  # 滚动条轨道颜色
SIDEBAR_SCROLLBAR_THUMB_COLOR = (150, 158, 166)  # 滚动条滑块颜色
SIDEBAR_SCROLLBAR_THUMB_HOVER_COLOR = (118, 128, 140)  # 鼠标指向滑块时的颜色

# ---------- 面板："作战记录"按钮设置 ----------
BATTLE_RECORD_BUTTON_TEXT = "记录本次作战"  # 未开始记录时的按钮文字
BATTLE_RECORD_MARK_BUTTON_TEXT = "标记当前时刻"  # 记录中的按钮文字
BATTLE_RECORD_MARK_HINT_TEXT = "已经完成标记"  # 标记成功提示文字
BATTLE_RECORD_FAIL_TEXT = "记录创建失败"  # 记录创建失败提示文字
BATTLE_RECORD_BUTTON_WIDTH = 170  # 按钮宽度（像素）
BATTLE_RECORD_BUTTON_HEIGHT = 44  # 按钮高度（像素）
BATTLE_RECORD_BUTTON_TOP_MARGIN = 16  # 按钮离面板上边的距离（像素，水平居中）
BATTLE_RECORD_BUTTON_FONT_SIZE = 22  # 按钮字号
BATTLE_RECORD_BUTTON_BORDER_WIDTH = 1.0  # 按钮边框粗细（像素）
BATTLE_RECORD_BUTTON_COLOR = (250, 215, 150)  # 未记录时的底色
BATTLE_RECORD_BUTTON_HOVER_COLOR = (240, 195, 120)  # 未记录时鼠标悬停底色
BATTLE_RECORD_ACTIVE_COLOR = (170, 225, 190)  # 记录中的底色
BATTLE_RECORD_ACTIVE_HOVER_COLOR = (140, 200, 165)  # 记录中鼠标悬停底色
BATTLE_RECORD_BUTTON_BORDER_COLOR = (90, 75, 40)  # 按钮边框颜色
BATTLE_RECORD_BUTTON_TEXT_COLOR = (55, 40, 10)  # 按钮文字颜色
BATTLE_RECORD_HINT_FONT_SIZE = 18  # 提示文字字号
BATTLE_RECORD_HINT_COLOR = (35, 110, 60)  # 提示文字颜色
BATTLE_RECORD_HINT_SECONDS = 2.0  # 提示显示秒数
BATTLE_RECORD_HINT_GAP = 10  # 提示文字与按钮的间距（像素）
BATTLE_RECORD_DIR_NAME = "作战记录"  # 作战记录文件夹名

# ---------- 面板：比赛计时器设置 ----------
TIMER_FONT_SIZE = 30  # 计时器字号
TIMER_TEXT_COLOR = (40, 60, 40)  # 计时器数字颜色
TIMER_BG_COLOR = (235, 235, 235)  # 计时器底色
TIMER_BG_PAD = 10  # 文字与底色的内边距（像素）
TIMER_MARGIN = 16  # 计时器离面板右上角的距离（像素）

# ---------- 面板：暂停按钮设置 ----------
PAUSE_BUTTON_WIDTH = 96  # 按钮宽度（像素）
PAUSE_BUTTON_HEIGHT = 44  # 按钮高度（像素）
PAUSE_BUTTON_MARGIN = 16  # 按钮离面板左上角的距离（像素）
PAUSE_BUTTON_FONT_SIZE = 24  # 按钮字号
PAUSE_BUTTON_TEXT = "暂停"  # 暂停时按钮文字
RESUME_BUTTON_TEXT = "继续"  # 恢复时按钮文字
PAUSE_BUTTON_NORMAL_COLOR = (170, 220, 170)  # 按钮平时底色
PAUSE_BUTTON_HOVER_COLOR = (140, 200, 140)  # 按钮悬停底色
PAUSE_BUTTON_PAUSED_COLOR = (230, 190, 120)  # 暂停时底色
PAUSE_BUTTON_PAUSED_HOVER_COLOR = (215, 170, 100)  # 暂停时悬停底色
PAUSE_BUTTON_DISABLED_COLOR = (185, 185, 185)  # 不可用时的底色
PAUSE_BUTTON_BORDER_COLOR = (80, 80, 80)  # 按钮边框颜色
PAUSE_BUTTON_BORDER_WIDTH = 1.0  # 按钮边框粗细（像素）
PAUSE_BUTTON_TEXT_COLOR = (40, 40, 40)  # 按钮文字颜色

# ---------- 面板：重置按钮设置 ----------
RESET_BUTTON_TEXT = "重置"  # 按钮文字
RESET_BUTTON_WIDTH = 96  # 按钮宽度（像素）
RESET_BUTTON_HEIGHT = 44  # 按钮高度（像素）
RESET_BUTTON_MARGIN = 16  # 按钮离面板右下角的距离（像素）
RESET_BUTTON_FONT_SIZE = 24  # 按钮字号
RESET_BUTTON_BORDER_WIDTH = 1.0  # 按钮边框粗细（像素）
RESET_BUTTON_COLOR = (240, 170, 170)  # 按钮平时底色
RESET_BUTTON_HOVER_COLOR = (225, 140, 140)  # 按钮悬停底色
RESET_BUTTON_BORDER_COLOR = (90, 50, 50)  # 按钮边框颜色
RESET_BUTTON_TEXT_COLOR = (50, 20, 20)  # 按钮文字颜色

# ---------- 面板："创建方块"按钮 / 图鉴编辑器设置 ----------
EDITOR_OPEN_BUTTON_TEXT = "创建方块"  # 按钮文字
EDITOR_OPEN_BUTTON_WIDTH = 120  # 按钮宽度（像素）
EDITOR_OPEN_BUTTON_HEIGHT = 44  # 按钮高度（像素）
EDITOR_OPEN_BUTTON_MARGIN = 16  # 按钮离面板左下角的距离（像素）
EDITOR_OPEN_BUTTON_FONT_SIZE = 22  # 按钮字号
EDITOR_OPEN_BUTTON_BORDER_WIDTH = 1.0  # 按钮边框粗细（像素）
EDITOR_OPEN_BUTTON_COLOR = (175, 200, 245)  # 按钮平时底色
EDITOR_OPEN_BUTTON_HOVER_COLOR = (140, 170, 225)  # 按钮悬停底色
EDITOR_OPEN_BUTTON_DISABLED_COLOR = (185, 185, 185)  # 不可用时的底色
EDITOR_OPEN_BUTTON_BORDER_COLOR = (70, 70, 90)  # 按钮边框颜色
EDITOR_OPEN_BUTTON_TEXT_COLOR = (30, 30, 45)  # 按钮文字颜色

EDITOR_BACK_BUTTON_TEXT = "返回"  # 按钮文字
EDITOR_BACK_BUTTON_WIDTH = 96  # 按钮宽度（像素）
EDITOR_BACK_BUTTON_HEIGHT = 40  # 按钮高度（像素）
EDITOR_BACK_BUTTON_MARGIN = 16  # 按钮离面板左上角的距离（像素）
EDITOR_BACK_BUTTON_FONT_SIZE = 22  # 按钮字号
EDITOR_BACK_BUTTON_BORDER_WIDTH = 1.0  # 按钮边框粗细（像素）
EDITOR_BACK_BUTTON_COLOR = (235, 200, 130)  # 按钮平时底色
EDITOR_BACK_BUTTON_HOVER_COLOR = (220, 180, 110)  # 按钮悬停底色
EDITOR_BACK_BUTTON_BORDER_COLOR = (90, 70, 50)  # 按钮边框颜色
EDITOR_BACK_BUTTON_TEXT_COLOR = (40, 30, 20)  # 按钮文字颜色

EDITOR_TILE_MAX_SIZE = 90  # 图鉴槽位边长（像素）
EDITOR_TILE_GAP = 12  # 槽位间距（像素）
EDITOR_GRID_LEFT_MARGIN = 8  # 格子区离面板左边的距离（像素）
EDITOR_TILE_NAME_FONT_SIZE = 16  # 方块 id 小字字号
EDITOR_TILE_NAME_COLOR = (70, 70, 70)  # 方块 id 小字颜色
EDITOR_HINT_TEXT = "把图鉴方块拖进战场 = 加入阵容；把战场方块拖到面板 = 回收"  # 编辑器底部提示文字
EDITOR_HINT_FONT_SIZE = 18  # 提示文字字号
EDITOR_HINT_COLOR = (60, 60, 90)  # 提示文字颜色

# ---------- 面板："创建绳子"按钮 / 绳子编辑器设置 ----------
ROPE_OPEN_BUTTON_TEXT = "创建绳子"  # 按钮文字
ROPE_OPEN_BUTTON_WIDTH = 120  # 按钮宽度（像素）
ROPE_OPEN_BUTTON_HEIGHT = 44  # 按钮高度（像素）
ROPE_OPEN_BUTTON_MARGIN = 16  # 与“创建方块”按钮之间的间距（像素）
ROPE_OPEN_BUTTON_FONT_SIZE = 22  # 按钮字号
ROPE_OPEN_BUTTON_BORDER_WIDTH = 1.0  # 按钮边框粗细（像素）
ROPE_OPEN_BUTTON_COLOR = (170, 230, 180)  # 按钮平时底色
ROPE_OPEN_BUTTON_HOVER_COLOR = (130, 205, 145)  # 按钮悬停底色
ROPE_OPEN_BUTTON_DISABLED_COLOR = (185, 185, 185)  # 不可用时的底色
ROPE_OPEN_BUTTON_BORDER_COLOR = (50, 80, 60)  # 按钮边框颜色
ROPE_OPEN_BUTTON_TEXT_COLOR = (20, 40, 25)  # 按钮文字颜色

ROPE_EDITOR_HINT_TEXT = "点击一种绳子，再依次点击 2 个方块连接（阵营不同的连不了）"  # 绳子选择界面提示文字
ROPE_SELECT_HINT_TEXT = "请点击选择一种绳子"  # 选择绳子阶段提示文字
ROPE_CONNECT_FIRST_HINT_TEXT = "正在连接：请点击第 1 个方块"  # 选第 1 个方块提示文字
ROPE_CONNECT_SECOND_HINT_TEXT = "正在连接：请点击第 2 个方块（阵营要相同，无阵营方块不限）"  # 选第 2 个方块提示文字
ROPE_HINT_FONT_SIZE = 18  # 提示文字字号
ROPE_HINT_COLOR = (40, 70, 50)  # 提示文字颜色
ROPE_CONNECT_BG_COLOR = (225, 240, 225)  # 连接状态提示条颜色
ROPE_SELECTED_BORDER_COLOR = (40, 160, 80)  # 选中格子的边框颜色
ROPE_SELECTED_BORDER_WIDTH = 3.0  # 选中格子的边框粗细（像素）

ROPE_TILE_MAX_SIZE = 90  # 绳子槽位边长（像素）
ROPE_TILE_GAP = 12  # 绳子槽位间距（像素）
ROPE_GRID_LEFT_MARGIN = 8  # 格子区离面板左边的距离（像素）
ROPE_TILE_NAME_FONT_SIZE = 16  # 绳子名字字号
ROPE_TILE_NAME_COLOR = (50, 80, 60)  # 绳子名字颜色

ROPE_WARNING_TEXT = "只能连接相同阵营的方块！"  # 阵营不同时的提示文字
ROPE_DUPLICATE_WARNING_TEXT = "不要重复添加绳子！"  # 重复连线的提示文字
ROPE_WARNING_COLOR = (220, 40, 40)  # 提示文字颜色
ROPE_WARNING_FONT_SIZE = 22  # 提示文字字号
ROPE_WARNING_DURATION = 2.0  # 提示停留秒数
ROPE_WARNING_EDGE_MARGIN = 6  # 提示文字距窗口边缘的最小距离（像素）
ROPE_WARNING_TOP_Y = 60  # 提示文字最高位置（像素）

# ---------- 拖动设置 ----------
DRAG_SPEED = 2000.0  # 拖动方块时跟随鼠标的速度（像素/秒）

# ---------- 阵营（队伍）设置 ----------
TEAM_COLORS = {  # A/B/C/D 队颜色（R,G,B）
    "A": (230, 60, 60),  # A 队：红色
    "B": (60, 60, 230),  # B 队：蓝色
    "C": (60, 200, 60),  # C 队：绿色
    "D": (230, 200, 40),  # D 队：黄色
}
TEAM_RING_THICKNESS = 4  # 队伍边框粗细（像素）
TEAM_RING_OPACITY = 170  # 队伍边框不透明度（0~255）

# ---------- 碰撞规则（方块碰方块） ----------
SPEED_RETURN_RATE = 3.0  # 速度回归巡航速度的速率（每秒；0 = 不回归）

# ---------- 正横/正竖方向防卡死偏移 ----------
DIRECTION_OFFSET_MIN_DEG = 0.5  # 撞墙偏转的最小角度（度）
DIRECTION_OFFSET_MAX_DEG = 2.0  # 撞墙偏转的最大角度（度）

# ---------- 背面撞击减伤（被动撞击） ----------
BACK_HIT_DAMAGE_FACTOR = 0.5  # 背面撞击的最终伤害乘区倍率（0.5 = 减半）

# ---------- 血条显示设置 ----------
HP_BAR_HEIGHT = 16  # 血条高度（像素）
HP_BAR_GAP = 6  # 血条与方块的空隙（像素）
HP_BAR_FONT_SIZE = 13  # 血条数字字号
HP_BAR_BORDER_WIDTH = 1.5  # 血条边框粗细（像素）
HP_BAR_FILL_COLOR = (0, 200, 0)  # 血条填充颜色
HP_BAR_BORDER_COLOR = (0, 0, 0)  # 血条边框颜色
HP_BAR_TEXT_COLOR = (0, 0, 0)  # 血条数字颜色

SHIELD_BAR_HEIGHT = 6  # 护盾条高度（像素）
SHIELD_BAR_GAP = 2  # 护盾条与血条的空隙（像素）
SHIELD_BAR_BORDER_WIDTH = 1.0  # 护盾条边框粗细（像素）
SHIELD_BAR_FILL_COLOR = (60, 150, 255)  # 护盾条填充颜色
SHIELD_BAR_BORDER_COLOR = (0, 0, 0)  # 护盾条边框颜色

# ---------- 伤害数字显示设置 ----------
DAMAGE_FONT_SIZE_FACTOR = 0.3  # 字号 = 碰撞箱宽度 × 该比例
DAMAGE_FONT_SIZE_MIN = 20  # 最小字号（像素）
DAMAGE_FONT_SIZE_MAX = 50  # 最大字号（像素）
DAMAGE_FONT_SIZE_BASE = 50  # 字号基准伤害值（按伤害 ÷ 该值缩放）
DAMAGE_COLOR = (230, 40, 40)  # 伤害数字颜色
DAMAGE_OPACITY_INITIAL = 255  # 初始不透明度（0~255）
DAMAGE_FADE_START = 1.0  # 显示多少秒后开始变淡
DAMAGE_FADE_RATE = 510  # 变淡速度（每秒减少的不透明度）
DAMAGE_RISE_SPEED = 48  # 每秒上飘距离（像素）
DAMAGE_OFFSET_OPACITY = 50  # 旧数字不透明度达到该值时触发偏移
DAMAGE_OFFSET_MIN = 25  # 最小偏移距离（像素）
DAMAGE_OFFSET_MAX = 60  # 最大偏移距离（像素）

# ---------- 回血数字显示设置 ----------
HEAL_FONT_SIZE_FACTOR = 0.3  # 字号 = 碰撞箱宽度 × 该比例
HEAL_FONT_SIZE_MIN = 20  # 最小字号（像素）
HEAL_FONT_SIZE_MAX = 50  # 最大字号（像素）
HEAL_FONT_SIZE_BASE = 50  # 字号基准回血值（按回血量 ÷ 该值缩放）
HEAL_COLOR = (40, 200, 70)  # 回血数字颜色
HEAL_OPACITY_INITIAL = 255  # 初始不透明度（0~255）
HEAL_FADE_START = 1.0  # 显示多少秒后开始变淡
HEAL_FADE_RATE = 510  # 变淡速度（每秒减少的不透明度）
HEAL_RISE_SPEED = 48  # 每秒上飘距离（像素）
HEAL_OFFSET_OPACITY = 50  # 旧数字不透明度达到该值时触发偏移
HEAL_OFFSET_MIN = 25  # 最小偏移距离（像素）
HEAL_OFFSET_MAX = 60  # 最大偏移距离（像素）

# ---------- 结局显示设置 ----------
VICTORY_DELAY = 3.0  # 结局倒计时（秒）
VICTORY_FONT_SIZE = 60  # 胜利文字字号
VICTORY_FONT_NAME = "SimHei,Microsoft YaHei,SimSun"  # 胜利文字字体（英文逗号分隔，按顺序查找）
VICTORY_FONT_BOLD = False  # 是否加粗（True 可能让中文变糊）
VICTORY_TEXT_COLOR = (220, 50, 50)  # 胜利文字颜色
DRAW_TEXT_COLOR = (120, 120, 120)  # 平局文字颜色

# ---------- 游戏外文件夹（玩家数据）设置 ----------
# 每次启动都会检查系统"文档"文件夹里有没有下面这个名字的文件夹，没有就自动创建一个。
# 这个文件夹以后用来存玩家数据等"游戏外文件"（现在只建文件夹，还没有任何实际用途）。
# 位置一般是 C:\Users\你的用户名\Documents\BlockBattle（"文档"被 OneDrive 等改到别处时，
# 会跟着系统的"文档"文件夹走，实际完整路径会打印在启动信息里）。
GAME_DATA_DIR_NAME = "BlockBattle"  # "文档"里的游戏专用文件夹名（改这里就会换文件夹名）

# ---------- 运行日志设置（中文日志，当前关闭） ----------
LOG_ENABLED = False  # 是否记录中文日志
LOG_DIR_NAME = "logs"  # 日志文件夹名
LOG_MAX_FILES = 10  # 最多保留的 .log 数量
LOG_HEARTBEAT_SECONDS = 5.0  # 状态行间隔（秒）；0 = 不写
LOG_BATTLE_EVENTS = True  # 是否记录战斗事件

# ---------- AI 运行日志设置（当前使用） ----------
AI_LOG_ENABLED = True  # 是否记录 AI 日志
AI_LOG_DIR_NAME = "logs"  # AI 日志文件夹名
AI_LOG_MAX_FILES = 10  # 最多保留的 .ailog 数量
AI_LOG_HEARTBEAT_SECONDS = 10.0  # X 状态行间隔（秒）；0 = 不写
AI_LOG_STATE_SECONDS = 5.0  # Y 完整快照间隔（秒）；0 = 只写关键时刻
