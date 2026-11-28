using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using BallGame.Core;

namespace BallGame.Domain;

/// <summary>
/// 把配置数据（config.json 里的技能 / 特殊效果 / 状态 / 常量）翻译成战斗规则 BattleRules。
///
/// 为什么单独放在 Domain 层：
///   Core 层（BattleWorld / DamageSystem）只管规则计算，不依赖 JSON / 配置文件；
///   Domain 层负责“读数据 → 生成规则参数”，这样测试可以手写规则做单元断言，
///   游戏里则用同一份 config.json 生成真实规则，两边不会各写一套数值。
///
/// 对应 Python 版：config.py 里的 SKILL_DEFS / EFFECT_DEFS / STATUS_DEFS 常量，
/// 以及主程序.py 里直接读这些常量的地方。
/// </summary>
public static class BattleRulesFactory
{
    /// <summary>
    /// 从加载好的配置数据生成战斗规则。
    /// parameterAliases：技能配置.txt 里的 parameter 别名表（别名 → { type, params }），
    /// 运行时由 SkillValueResolver 按名字求值（数值变量 / 角度变量 / 目标选择）。
    /// 不传时表示没有别名（例如测试里手写规则），行为与以前一致。
    /// </summary>
    public static BattleRules FromConfig(
        ConfigData data,
        IReadOnlyDictionary<string, object?>? parameterAliases = null)
    {
        var rules = new BattleRules
        {
            BackHitFactor = ReadConstantDouble(data, "BACK_HIT_DAMAGE_FACTOR", 0.5),
            FrozenFreezeHitDamage = ReadStatusDouble(data, "frozen", "freeze_hit_damage", 5.0),
            FrozenKnockRatio = ReadStatusDouble(data, "frozen", "freeze_knock_ratio", 0.6),
            ChargeBoostAttackBonus = ReadStatusDouble(data, "charge_boost", "attack_bonus", 3.0),
            ChargeBoostSpeedBonus = ReadStatusDouble(data, "charge_boost", "speed_bonus", 10.0),
            IceSlowAttackBonus = -ReadStatusDouble(data, "ice_slow", "attack_reduce_ratio", 0.2),
            SpeedReturnRate = ReadConstantDouble(data, "SPEED_RETURN_RATE", 3.0),
            NoCruiseSpeedDecay = ReadConstantDouble(data, "NO_CRUISE_SPEED_DECAY", 300.0),
            Frozen = BuildFrozenRule(data),
            IceSlow = BuildIceSlowRule(data),
            Burn = BuildBurnRule(data),
            RopePullCoef = ReadConstantDouble(data, "ROPE_PULL_COEF", 2.8),
            RopeDirectionChangeRatio = ReadConstantDouble(data, "ROPE_DIRECTION_CHANGE_RATIO", 0.5),
            RopeDirectionChangeInterval = ReadConstantDouble(data, "ROPE_DIRECTION_CHANGE_INTERVAL", 1.2),
            StallNoProgressSeconds = ReadConstantDouble(data, "BATTLE_STALL_NO_PROGRESS_SECONDS", 15.0),
            StallNudgeDeg = ReadConstantDouble(data, "BATTLE_STALL_NUDGE_DEG", 3.0),
            StallSameLineContacts = (int)Math.Round(ReadConstantDouble(data, "BATTLE_STALL_SAME_LINE_CONTACTS", 3.0)),
            StallSameLineWindow = ReadConstantDouble(data, "BATTLE_STALL_SAME_LINE_WINDOW", 6.0),
            StallSameLineMaxDeltaY = ReadConstantDouble(data, "BATTLE_STALL_SAME_LINE_MAX_DY", 20.0),
            RopeStuckSpinTanSpeed = ReadConstantDouble(data, "ROPE_STUCK_SPIN_TAN_SPEED", 20.0),
            RopeStuckSpinCmSpeed = ReadConstantDouble(data, "ROPE_STUCK_SPIN_CM_SPEED", 20.0),
            RopeStuckStopCmSpeed = ReadConstantDouble(data, "ROPE_STUCK_STOP_CM_SPEED", 10.0),
            RopeStuckStopAvgSpeed = ReadConstantDouble(data, "ROPE_STUCK_STOP_AVG_SPEED", 20.0),
        };

        BuildStatusRules(data, rules);
        BuildSkillRules(data, rules);
        BuildParameterAliases(parameterAliases, rules);
        BuildTagTables(data, rules);
        BuildFlameUpgradeLevels(data, rules);
        BuildEffectNumbers(data, rules);
        BuildSubstituteRules(data, rules);
        BuildDodgeChargeRules(data, rules);
        BuildDamageReductionRules(data, rules);
        BuildRopeRules(data, rules);
        BuildPoleRules(data, rules);
        return rules;
    }

    // ------------------------------------------------------------------
    // 状态数值（frozen / ice_slow / burn）
    // ------------------------------------------------------------------

    private static FrozenRule BuildFrozenRule(ConfigData data)
    {
        return new FrozenRule
        {
            ThawDamageBase = ReadStatusDouble(data, "frozen", "thaw_damage_base", 20.0),
            ThawDamageRatio = ReadStatusDouble(data, "frozen", "thaw_damage_ratio", 0.008),
            FreezeHitDamage = ReadStatusDouble(data, "frozen", "freeze_hit_damage", 5.0),
            FreezeKnockRatio = ReadStatusDouble(data, "frozen", "freeze_knock_ratio", 0.6),
            FreezeKnockDecay = ReadStatusDouble(data, "frozen", "freeze_knock_decay", 5.0),
            ThawDamageHitRatio = ReadStatusDouble(data, "frozen", "thaw_damage_hit_ratio", 0.0045),
            ThawDamageHitRatioMultiplier =
                ReadStatusDouble(data, "frozen", "thaw_damage_hit_ratio_multiplier", 0.9),
            ThawDamageHitRatioCap = ReadStatusDouble(data, "frozen", "thaw_damage_hit_ratio_cap", 0.20),
            ThawDamageHitRatioOverCapMultiplier =
                ReadStatusDouble(data, "frozen", "thaw_damage_hit_ratio_over_cap_multiplier", 0.5),
            ThawDamageUncapSeconds = ReadStatusDouble(data, "frozen", "thaw_damage_uncap_seconds", 45.0),
            ThawDamageHitRatioBreak = ReadStatusDouble(data, "frozen", "thaw_damage_hit_ratio_break", 1.0),
        };
    }

    private static IceSlowRule BuildIceSlowRule(ConfigData data)
    {
        return new IceSlowRule
        {
            SlowRatio = ReadStatusDouble(data, "ice_slow", "slow_ratio", 0.3),
            AttackReduceRatio = ReadStatusDouble(data, "ice_slow", "attack_reduce_ratio", 0.2),
        };
    }

    private static BurnRule BuildBurnRule(ConfigData data)
    {
        return new BurnRule
        {
            TickInterval = ReadStatusDouble(data, "burn", "tick_interval", 1.2),
            Coef = ReadStatusDouble(data, "burn", "coef", 2.5),
            MaxLevel = ReadStatusDouble(data, "burn", "max_level", 999.0),
            MaxStacks = ReadStatusDouble(data, "burn", "max_stacks", 999.0),
        };
    }

    /// <summary>状态图鉴里每个状态的 polarity 与中文显示名。</summary>
    private static void BuildStatusRules(ConfigData data, BattleRules rules)
    {
        foreach (KeyValuePair<string, JsonObject> pair in data.Statuses)
        {
            JsonObject status = pair.Value;
            rules.StatusPolarities[pair.Key] = ReadStringOrDefault(status, "polarity", "bad");
            rules.StatusDisplayNames[pair.Key] = ReadStringOrDefault(status, "display_name", pair.Key);
        }
    }

    // ------------------------------------------------------------------
    // 技能图鉴（内置技能 + 技能配置.txt 的通用技能）
    // ------------------------------------------------------------------

    /// <summary>Python 版 IMPLEMENTED_SKILL_IDS 里的 15 个内置技能：它们有专门实现，不走通用引擎。</summary>
    private static readonly string[] BuiltinSkillIds =
    {
        "apply_freeze", "extend_freeze", "apply_burn", "plant_fire", "flame_upgrade",
        "spawn_electrode", "produce_charge", "dodge_charge", "grow_positive",
        "faction_hp_bonus_positive", "charge_positive", "charge_boost",
        "shoot_electric_ball", "charge_negative", "faction_hp_bonus_negative",
    };

    /// <summary>把技能图鉴里的 触发条件 / 效果 转成 Core 层的 SkillRule（参数保持中文键）。</summary>
    private static void BuildSkillRules(ConfigData data, BattleRules rules)
    {
        foreach (string id in BuiltinSkillIds)
        {
            rules.BuiltinSkillIds.Add(id);
        }

        foreach (KeyValuePair<string, JsonObject> pair in data.Skills)
        {
            JsonObject raw = pair.Value;
            var skill = new SkillRule
            {
                Id = pair.Key,
                IsBuiltin = rules.BuiltinSkillIds.Contains(pair.Key),
            };

            // 技能本身的 tag（可选）；特殊效果条目的 tag 单独收进 SpecialEffectTags。
            skill.Tags.AddRange(ReadTagList(raw, "tag"));
            if (raw.TryGetPropertyValue("特殊效果", out JsonNode? specials) && specials is JsonArray specialArray)
            {
                foreach (JsonNode? specialNode in specialArray)
                {
                    if (specialNode is JsonObject specialObject)
                    {
                        skill.SpecialEffectTags.AddRange(ReadTagList(specialObject, "tag"));
                    }
                }
            }

            if (raw.TryGetPropertyValue("触发条件", out JsonNode? triggers) && triggers is JsonArray triggerArray)
            {
                foreach (JsonNode? node in triggerArray)
                {
                    if (node is not JsonObject triggerObject)
                    {
                        continue;
                    }

                    var trigger = new TriggerRule { Type = ReadString(triggerObject, "类型") };
                    trigger.TriggerTags.AddRange(ReadTagList(triggerObject, "ttag"));
                    CopyParameters(triggerObject["参数"], trigger.Parameters);
                    skill.Triggers.Add(trigger);
                }
            }

            if (raw.TryGetPropertyValue("效果", out JsonNode? effects) && effects is JsonArray effectArray)
            {
                foreach (JsonNode? node in effectArray)
                {
                    if (node is not JsonObject effectObject)
                    {
                        continue;
                    }

                    var effect = new EffectRule { Type = ReadString(effectObject, "类型") };
                    effect.Tags.AddRange(ReadTagList(effectObject, "tag"));
                    CopyParameters(effectObject["参数"], effect.Parameters);
                    skill.Effects.Add(effect);
                }
            }

            rules.Skills[pair.Key] = skill;

            string? polarity = ReadOptionalString(raw, "polarity");
            if (polarity is not null)
            {
                rules.SkillPolarities[pair.Key] = polarity;
            }
        }
    }

    /// <summary>
    /// 把技能配置.txt 的 parameter 别名表转成 Core 层规则：
    /// 别名名 → ParameterAliasRule { Type, Params }，运行时由 SkillValueResolver 求值。
    /// 表结构来自 SkillBuilder.ParseSkills 的第二个返回值。
    /// </summary>
    private static void BuildParameterAliases(
        IReadOnlyDictionary<string, object?>? parameterAliases,
        BattleRules rules)
    {
        if (parameterAliases is null)
        {
            return;
        }

        foreach (KeyValuePair<string, object?> pair in parameterAliases)
        {
            if (pair.Value is not Dictionary<string, object?> spec)
            {
                continue;
            }

            string? type = spec.GetValueOrDefault("type") as string;
            if (type is null)
            {
                continue;
            }

            var rule = new ParameterAliasRule { Type = type };
            if (spec.GetValueOrDefault("params") is Dictionary<string, object?> parameters)
            {
                foreach (KeyValuePair<string, object?> item in parameters)
                {
                    rule.Params[item.Key] = item.Value;
                }
            }

            rules.ParameterAliases[pair.Key] = rule;
        }
    }

    /// <summary>
    /// 生成 tag 汇总表：
    ///   EffectTags = 特殊效果自带的 tag（config.json 的 effects[].tag）；
    ///   BlockTags  = 方块自身 tag + 该方块全部技能（技能 tag + 效果 tag + 特殊效果 tag）
    ///                + 该方块全部特殊效果（effects[].tag）；不含触发条件的 ttag。
    /// 对应 Python 版的 block_tags() / effect 标签汇总，运行时侧边栏与后续 tag 检索都查这两张表。
    /// </summary>
    private static void BuildTagTables(ConfigData data, BattleRules rules)
    {
        foreach (KeyValuePair<string, JsonObject> pair in data.Effects)
        {
            rules.EffectTags[pair.Key] = ReadTagList(pair.Value, "tag");
        }

        foreach (KeyValuePair<string, BlockDef> pair in data.Blocks)
        {
            BlockDef def = pair.Value;
            var sources = new List<object?>();
            sources.Add(def.Tag);

            foreach (string skillId in def.SkillIds)
            {
                if (!rules.Skills.TryGetValue(skillId, out SkillRule? skill))
                {
                    continue;
                }

                sources.Add(skill.Tags);
                foreach (EffectRule effect in skill.Effects)
                {
                    sources.Add(effect.Tags);
                }

                sources.Add(skill.SpecialEffectTags);
            }

            foreach (string effectId in def.EffectIds)
            {
                if (rules.EffectTags.TryGetValue(effectId, out List<string>? effectTags))
                {
                    sources.Add(effectTags);
                }
            }

            rules.BlockTags[pair.Key] = TagSystem.MergeTags(sources.ToArray());
        }
    }

    /// <summary>读一个 tag 字段：支持单个字符串（英文逗号分隔）或字符串数组；没有就返回空列表。</summary>
    private static List<string> ReadTagList(JsonObject obj, string key)
    {
        var tags = new List<string>();
        if (!obj.TryGetPropertyValue(key, out JsonNode? node) || node is null)
        {
            return tags;
        }

        if (node is JsonValue value && value.TryGetValue(out string? text))
        {
            tags.AddRange(TagSystem.SplitTagNames(text));
            return tags;
        }

        if (node is JsonArray array)
        {
            foreach (JsonNode? item in array)
            {
                if (item is JsonValue itemValue && itemValue.TryGetValue(out string? itemText))
                {
                    tags.AddRange(TagSystem.SplitTagNames(itemText));
                }
            }
        }

        return tags;
    }

    /// <summary>把 JSON 参数对象转成 Core 的 Dictionary（数字→double、字符串→string、布尔→bool）。</summary>
    private static void CopyParameters(JsonNode? node, Dictionary<string, object?> target)
    {
        if (node is not JsonObject parameters)
        {
            return;
        }

        foreach (KeyValuePair<string, JsonNode?> pair in parameters)
        {
            target[pair.Key] = ConvertJsonValue(pair.Value);
        }
    }

    private static object? ConvertJsonValue(JsonNode? node)
    {
        if (node is JsonValue value)
        {
            if (value.TryGetValue(out double number))
            {
                return number;
            }

            if (value.TryGetValue(out string? text))
            {
                return text;
            }

            if (value.TryGetValue(out bool flag))
            {
                return flag;
            }
        }

        if (node is JsonArray array)
        {
            var list = new List<object?>();
            foreach (JsonNode? item in array)
            {
                list.Add(ConvertJsonValue(item));
            }

            return list;
        }

        return null;
    }

    // ------------------------------------------------------------------
    // 烈焰升级列表 / 特殊效果数字参数
    // ------------------------------------------------------------------

    private static void BuildFlameUpgradeLevels(ConfigData data, BattleRules rules)
    {
        if (!data.Constants.TryGetValue("FLAME_UPGRADE", out JsonNode? node) || node is not JsonArray levels)
        {
            return;
        }

        foreach (JsonNode? item in levels)
        {
            if (item is not JsonObject level)
            {
                continue;
            }

            rules.FlameUpgradeLevels.Add(new FlameUpgradeLevel
            {
                NeedsLevel = ReadDouble(level, "needs_level", 0.0),
                NeedsStacks = ReadDouble(level, "needs_stacks", 0.0),
                SpeedBonus = ReadDouble(level, "speed_bonus", 0.0),
                HpCost = ReadDouble(level, "hp_cost", 0.0),
                MaxHpBonus = ReadDouble(level, "max_hp_bonus", 0.0),
                HpBonus = ReadDouble(level, "hp_bonus", 0.0),
                AttackBonus = ReadDouble(level, "attack_bonus", 0.0),
                CollisionDamageReduce = ReadDouble(level, "collision_damage_reduce", 0.0),
                BurnHealHp = ReadDouble(level, "burn_heal_hp", 0.0),
                GlowRadius = ReadDouble(level, "glow_radius", 0.0),
                GlowStrength = ReadDouble(level, "glow_strength", 0.0),
            });
        }
    }

    private static void BuildEffectNumbers(ConfigData data, BattleRules rules)
    {
        foreach (KeyValuePair<string, JsonObject> pair in data.Effects)
        {
            var numbers = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, JsonNode?> property in pair.Value)
            {
                if (property.Value is JsonValue value && value.TryGetValue(out double number))
                {
                    numbers[property.Key] = number;
                }
            }

            rules.EffectNumbers[pair.Key] = numbers;

            // 顺带记下中文名：作战记录里的「触发【替身】」等文字要用。
            string displayName = ReadString(pair.Value, "display_name");
            if (displayName.Length > 0)
            {
                rules.EffectDisplayNames[pair.Key] = displayName;
            }
        }
    }

    // ------------------------------------------------------------------
    // 替身（template = substitute 的特殊效果）
    // ------------------------------------------------------------------

    /// <summary>
    /// 遍历特殊效果图鉴：凡是 template 为 substitute 的都生成一条替身规则。
    /// 必填字段：stand_block_ids（替身方块 id，逗号分隔）。可选字段：
    /// stand_name_suffixes / summon_radius / revive_seconds / revive_condition / revive_hp_ratio /
    /// amplify_attack_ratio / amplify_defense_ratio / amplify_speed_ratio / amplify_max_hp_ratio /
    /// amplify_shield（增幅默认 0 = 不增幅）。
    /// 未知的 revive_condition 启动即报中文错（不许悄悄按默认值跑）。
    /// </summary>
    private static void BuildSubstituteRules(ConfigData data, BattleRules rules)
    {
        foreach (KeyValuePair<string, JsonObject> pair in data.Effects)
        {
            JsonObject effect = pair.Value;
            if (ReadString(effect, "template") != SubstituteSystem.TemplateId)
            {
                continue;
            }

            List<string> standBlockIds = SplitNames(effect["stand_block_ids"]);
            if (standBlockIds.Count == 0)
            {
                throw new FormatException(
                    $"特殊效果「{pair.Key}」是替身模板（template = substitute），但没有写 stand_block_ids（替身方块 id 列表）");
            }

            string conditionText = ReadStringOrDefault(effect, "revive_condition", "all_alive");
            SubstituteReviveCondition reviveCondition;
            switch (conditionText)
            {
                case "all_alive":
                    reviveCondition = SubstituteReviveCondition.AllAlive;
                    break;
                case "at_least_one_alive":
                    reviveCondition = SubstituteReviveCondition.AtLeastOneAlive;
                    break;
                default:
                    throw new FormatException(
                        $"特殊效果「{pair.Key}」的 revive_condition「{conditionText}」不认识：只支持 all_alive / at_least_one_alive");
            }

            rules.Substitutes[pair.Key] = new SubstituteRule
            {
                EffectId = pair.Key,
                StandBlockIds = standBlockIds,
                StandNameSuffixes = SplitNames(effect["stand_name_suffixes"]),
                SummonRadius = ReadDouble(effect, "summon_radius", SubstituteSystem.DefaultSummonRadius),
                ReviveSeconds = ReadDouble(effect, "revive_seconds", SubstituteSystem.DefaultReviveSeconds),
                ReviveCondition = reviveCondition,
                ReviveHpRatio = ReadDouble(effect, "revive_hp_ratio", 1.0),
                AmplifyAttackRatio = ReadDouble(effect, "amplify_attack_ratio", 0.0),
                AmplifyDefenseRatio = ReadDouble(effect, "amplify_defense_ratio", 0.0),
                AmplifySpeedRatio = ReadDouble(effect, "amplify_speed_ratio", 0.0),
                AmplifyMaxHpRatio = ReadDouble(effect, "amplify_max_hp_ratio", 0.0),
                AmplifyShield = ReadDouble(effect, "amplify_shield", 0.0),
            };
        }
    }

    // ------------------------------------------------------------------
    // 充能闪避（dodge_charge）
    // ------------------------------------------------------------------

    /// <summary>
    /// 从技能图鉴里读“充能闪避”的参数：
    /// 触发条件“受击”的概率 / 最多次数，效果“闪避”的护盾。
    /// Python 版按固定技能 id dodge_charge 查，这里保持一致。
    /// </summary>
    private static void BuildDodgeChargeRules(ConfigData data, BattleRules rules)
    {
        if (!data.Skills.TryGetValue("dodge_charge", out JsonObject? skill))
        {
            return;
        }

        double chance = 0.0;
        int maxTimes = 0;
        if (skill["触发条件"] is JsonArray triggers)
        {
            foreach (JsonNode? node in triggers)
            {
                if (node is not JsonObject trigger)
                {
                    continue;
                }

                if (ReadString(trigger, "类型") != "受击")
                {
                    continue;
                }

                if (trigger["参数"] is JsonObject parameters)
                {
                    chance = ReadDouble(parameters, "概率", 0.0);
                    maxTimes = (int)ReadDouble(parameters, "最多次数", 0.0);
                }

                break;
            }
        }

        double shield = 0.0;
        if (skill["效果"] is JsonArray effects)
        {
            foreach (JsonNode? node in effects)
            {
                if (node is not JsonObject effect || ReadString(effect, "类型") != "闪避")
                {
                    continue;
                }

                if (effect["参数"] is JsonObject parameters)
                {
                    shield = ReadDouble(parameters, "护盾", 0.0);
                }

                break;
            }
        }

        rules.DodgeChargeSkills["dodge_charge"] = new DodgeChargeRule
        {
            Chance = chance,
            MaxTimes = maxTimes,
            Shield = shield,
        };
    }

    // ------------------------------------------------------------------
    // 伤害减免（template = damage_reduction 的特殊效果）
    // ------------------------------------------------------------------

    /// <summary>
    /// 遍历特殊效果图鉴：凡是 template 为 damage_reduction 的都生成一条减伤规则，
    /// 并收集带 shield_blocks_all 的效果 id。
    /// </summary>
    private static void BuildDamageReductionRules(ConfigData data, BattleRules rules)
    {
        foreach (KeyValuePair<string, JsonObject> pair in data.Effects)
        {
            JsonObject effect = pair.Value;

            if (IsTruthy(effect["shield_blocks_all"]))
            {
                rules.ShieldBlocksAllEffects.Add(pair.Key);
            }

            if (effect["template"] is not JsonValue templateValue ||
                !templateValue.TryGetValue(out string? template) ||
                template != "damage_reduction")
            {
                continue;
            }

            var types = new List<DamageType>();
            foreach (string name in SplitNames(effect["damage_types"]))
            {
                if (TryParseDamageType(name, out DamageType type) && !types.Contains(type))
                {
                    types.Add(type);
                }
            }

            List<DamageSubtype>? subtypes = null;
            if (effect.TryGetPropertyValue("damage_subtypes", out JsonNode? subtypeNode) && subtypeNode is not null)
            {
                subtypes = new List<DamageSubtype>();
                foreach (string name in SplitNames(subtypeNode))
                {
                    if (TryParseDamageSubtype(name, out DamageSubtype subtype) && !subtypes.Contains(subtype))
                    {
                        subtypes.Add(subtype);
                    }
                }
            }

            double multiplier = ReadDouble(effect, "damage_multiplier", 1.0);
            rules.DamageReductions[pair.Key] = new DamageReductionRule
            {
                EffectId = pair.Key,
                DamageTypes = types,
                DamageSubtypes = subtypes,
                Multiplier = multiplier,
            };
        }
    }

    // ------------------------------------------------------------------
    // 绳子（ROPE_DEFS）
    // ------------------------------------------------------------------

    /// <summary>把绳子图鉴 ROPE_DEFS 转成 Core 的 RopeDef（数值已在上面初始器里读完常量）。</summary>
    private static void BuildRopeRules(ConfigData data, BattleRules rules)
    {
        if (!data.Constants.TryGetValue("ROPE_DEFS", out JsonNode? node) || node is not JsonObject ropeDefs)
        {
            return;
        }

        foreach (KeyValuePair<string, JsonNode?> pair in ropeDefs)
        {
            if (pair.Value is not JsonObject raw)
            {
                continue;
            }

            rules.RopeDefs[pair.Key] = new RopeDef
            {
                Id = pair.Key,
                DisplayName = ReadStringOrDefault(raw, "display_name", pair.Key),
                DefaultLength = ReadDouble(raw, "default_length", 150.0),
                Toughness = ReadDouble(raw, "toughness", 0.5),
                PullExponent = ReadDouble(raw, "pull_exponent", 1.7),
                WillBreak = ReadDouble(raw, "will_break", 0.0) != 0.0,
                Price = ReadDouble(raw, "price", 0.0),
            };
        }
    }

    // ------------------------------------------------------------------
    // 电极 / 充能球 / 电球 / 长大分裂（P2-4b / P2-4c）
    // ------------------------------------------------------------------

    /// <summary>
    /// 从 config.json 读电极/充能/电球/长大分裂这一整套规则的数值：
    /// 一部分是 config.py 的常量（如 ELECTRODE_RADIUS），另一部分在技能参数里
    /// （charge_positive 的“次数上限”、produce_charge 的“连锁概率”等）。
    /// </summary>
    private static void BuildPoleRules(ConfigData data, BattleRules rules)
    {
        PoleRules defaults = PoleRules.CreateDefault();
        JsonObject? spawn = GetSkill(data, "spawn_electrode");
        JsonObject? chargePositive = GetSkill(data, "charge_positive");
        JsonObject? chargeNegative = GetSkill(data, "charge_negative");
        JsonObject? produce = GetSkill(data, "produce_charge");
        JsonObject? grow = GetSkill(data, "grow_positive");
        JsonObject? boost = GetSkill(data, "charge_boost");
        JsonObject? electric = GetSkill(data, "shoot_electric_ball");
        JsonObject? bonusPositive = GetSkill(data, "faction_hp_bonus_positive");
        JsonObject? bonusNegative = GetSkill(data, "faction_hp_bonus_negative");

        rules.Pole = new PoleRules
        {
            ElectrodeRadius = ReadConstantDouble(data, "ELECTRODE_RADIUS", defaults.ElectrodeRadius),
            ElectrodeFactionSuffix = ReadConstantString(
                data, "ELECTRODE_FACTION_SUFFIX", defaults.ElectrodeFactionSuffix),
            PositiveBlockId = ReadSkillEffectString(spawn, "生成电极", "正极方块", defaults.PositiveBlockId),
            NegativeBlockId = ReadSkillEffectString(spawn, "生成电极", "负极方块", defaults.NegativeBlockId),
            PositivePoleCharge = ReadSkillEffectDouble(chargePositive, "充能", "电荷", defaults.PositivePoleCharge),
            NegativePoleCharge = ReadSkillEffectDouble(chargeNegative, "充能", "电荷", defaults.NegativePoleCharge),
            PositiveChargeMax = (int)Math.Round(
                ReadSkillEffectDouble(chargePositive, "充能", "次数上限", defaults.PositiveChargeMax)),
            NegativeChargeMax = (int)Math.Round(
                ReadSkillEffectDouble(chargeNegative, "充能", "次数上限", defaults.NegativeChargeMax)),
            PositiveFullHeal = ReadSkillEffectDouble(
                chargePositive, "充能", "充满回血", defaults.PositiveFullHeal),
            NegativeFullHeal = ReadSkillEffectDouble(
                chargeNegative, "充能", "充满回血", defaults.NegativeFullHeal),
            PositiveGroupLimit = (int)Math.Round(
                ReadSkillEffectDouble(chargePositive, "充能", "集团上限", defaults.PositiveGroupLimit)),
            NegativeGroupLimit = (int)Math.Round(
                ReadSkillEffectDouble(chargeNegative, "充能", "集团上限", defaults.NegativeGroupLimit)),
            PositiveFactionLimit = (int)Math.Round(
                ReadSkillEffectDouble(chargePositive, "充能", "阵营上限", defaults.PositiveFactionLimit)),
            NegativeFactionLimit = (int)Math.Round(
                ReadSkillEffectDouble(chargeNegative, "充能", "阵营上限", defaults.NegativeFactionLimit)),
            PositiveMaxDirectNegatives = (int)Math.Round(
                ReadSkillEffectDouble(
                    chargePositive, "充能", "最多直接负极", defaults.PositiveMaxDirectNegatives)),
            AutoWireRange = ReadConstantDouble(data, "ELECTRODE_AUTO_WIRE_RANGE", defaults.AutoWireRange),
            ShortcutMinDistance = ReadConstantDouble(
                data, "ELECTRODE_SHORTCUT_MIN_DISTANCE", defaults.ShortcutMinDistance),
            GroupChargeHigh = ReadConstantDouble(data, "GROUP_CHARGE_HIGH", defaults.GroupChargeHigh),
            GroupChargeLow = ReadConstantDouble(data, "GROUP_CHARGE_LOW", defaults.GroupChargeLow),
            NegativeNegChargeLimit = ReadConstantDouble(
                data, "NEGATIVE_NEG_CHARGE_LIMIT", defaults.NegativeNegChargeLimit),
            ChargeBallInterval = ReadSkillTriggerDouble(produce, "等待", "时间", defaults.ChargeBallInterval),
            ChargeBallSpeed = ReadConstantDouble(data, "CHARGE_BALL_SPEED", defaults.ChargeBallSpeed),
            ChargeBallRadius = ReadConstantDouble(data, "CHARGE_BALL_RADIUS", defaults.ChargeBallRadius),
            PositiveTriggerChance = ReadSkillEffectDouble(
                produce, "产生充能球", "连锁概率", defaults.PositiveTriggerChance),
            YellowMaxDistance = ReadSkillEffectDouble(
                produce, "产生充能球", "黄球最远距离", defaults.YellowMaxDistance),
            YellowDelay = ReadConstantDouble(data, "CHARGE_BALL_YELLOW_DELAY", defaults.YellowDelay),
            IndirectChance = ReadSkillEffectDouble(
                produce, "产生充能球", "额外蓝球概率", defaults.IndirectChance),
            IndirectCooldown = ReadConstantDouble(
                data, "INDIRECT_BALL_COOLDOWN_SECONDS", defaults.IndirectCooldown),
            NegativeBoostSeconds = ReadSkillEffectDouble(
                boost, "充能加成", "持续时间", defaults.NegativeBoostSeconds),
            ElectricBallSpeed = ReadSkillEffectDouble(electric, "电球", "速度", defaults.ElectricBallSpeed),
            ElectricBallDamage = ReadSkillEffectDouble(electric, "电球", "伤害", defaults.ElectricBallDamage),
            ElectricBallHomingSeconds = ReadSkillEffectDouble(
                electric, "电球", "追踪秒数", defaults.ElectricBallHomingSeconds),
            ElectricBallRadius = ReadSkillEffectDouble(electric, "电球", "半径", defaults.ElectricBallRadius),
            ElectricBallHeatSeconds = ReadSkillEffectDouble(
                electric, "电球", "连发惩罚秒数", defaults.ElectricBallHeatSeconds),
            ElectricBallHeatFailChance = ReadSkillEffectDouble(
                electric, "电球", "连发失败概率", defaults.ElectricBallHeatFailChance),
            GrowthChance = ReadSkillTriggerDouble(grow, "产球后", "概率", defaults.GrowthChance),
            GrowthAmount = ReadSkillEffectDouble(grow, "长大", "每次尺寸", defaults.GrowthAmount),
            GrowthTimes = (int)Math.Round(ReadSkillEffectDouble(grow, "长大", "次数", defaults.GrowthTimes)),
            GrowthChildSpeedBonus = ReadSkillEffectDouble(
                grow, "长大", "分裂冲刺速度", defaults.GrowthChildSpeedBonus),
            GrowthChildSpeedDecay = ReadSkillEffectDouble(
                grow, "长大", "冲刺衰减", defaults.GrowthChildSpeedDecay),
            SpawnChargeMin = ReadConstantDouble(data, "SPAWN_CHARGE_MIN", defaults.SpawnChargeMin),
            SpawnChargeMax = ReadConstantDouble(data, "SPAWN_CHARGE_MAX", defaults.SpawnChargeMax),
            FactionPositiveThreshold = (int)Math.Round(
                ReadSkillTriggerDouble(bonusPositive, "阵营数量", "数量", defaults.FactionPositiveThreshold)),
            FactionPositiveHpBonus = ReadSkillEffectDouble(
                bonusPositive, "阵营增幅", "生命上限", defaults.FactionPositiveHpBonus),
            FactionNegativeThreshold = (int)Math.Round(
                ReadSkillTriggerDouble(bonusNegative, "阵营数量", "数量", defaults.FactionNegativeThreshold)),
            FactionNegativeHpBonus = ReadSkillEffectDouble(
                bonusNegative, "阵营增幅", "生命上限", defaults.FactionNegativeHpBonus),
            YellowStartChance = ReadConstantDouble(
                data, "POSITIVE_YELLOW_CHARGE_CHANCE_START", defaults.YellowStartChance),
            YellowStep = ReadConstantDouble(data, "POSITIVE_YELLOW_CHARGE_CHANCE_STEP", defaults.YellowStep),
            YellowFailBonus = ReadConstantDouble(
                data, "POSITIVE_YELLOW_CHARGE_FAIL_BONUS", defaults.YellowFailBonus),
            YellowRecoverDelay = ReadConstantDouble(
                data, "POSITIVE_YELLOW_CHARGE_RECOVER_DELAY", defaults.YellowRecoverDelay),
            YellowRecoverSpeed = ReadConstantDouble(
                data, "POSITIVE_YELLOW_CHARGE_RECOVER_SPEED", defaults.YellowRecoverSpeed),
            PassChargePositive = ReadPassCharge(data, "block_positive", defaults.PassChargePositive),
            PassChargeNegative = ReadPassCharge(data, "block_negative", defaults.PassChargeNegative),
        };
    }

    /// <summary>读“充能球穿过某类方块时充能的概率”表（INDIRECT_BALL_PASS_CHARGE_CHANCE）。</summary>
    private static double ReadPassCharge(ConfigData data, string blockId, double fallback)
    {
        if (!data.Constants.TryGetValue("INDIRECT_BALL_PASS_CHARGE_CHANCE", out JsonNode? node) ||
            node is not JsonObject table || !table.TryGetPropertyValue(blockId, out JsonNode? value) ||
            value is not JsonValue number || !number.TryGetValue(out double result))
        {
            return fallback;
        }

        return result;
    }

    /// <summary>按 id 取技能定义（config.json 的 skills 段）。</summary>
    private static JsonObject? GetSkill(ConfigData data, string skillId)
        => data.Skills.TryGetValue(skillId, out JsonObject? skill) ? skill : null;

    /// <summary>从技能的某个效果里读数字参数（例如“闪避”的“最多次数”）。</summary>
    private static double ReadSkillEffectDouble(
        JsonObject? skill,
        string effectType,
        string parameterKey,
        double fallback)
    {
        if (!TryGetSection(skill, "效果", out JsonArray effects))
        {
            return fallback;
        }

        foreach (JsonNode? item in effects)
        {
            if (item is not JsonObject effect || ReadString(effect, "类型") != effectType)
            {
                continue;
            }

            if (effect.TryGetPropertyValue("参数", out JsonNode? parametersNode) &&
                parametersNode is JsonObject parameters)
            {
                return ReadDouble(parameters, parameterKey, fallback);
            }
        }

        return fallback;
    }

    /// <summary>从技能的某个效果里读字符串参数（例如 spawn_electrode 的“正极方块”）。</summary>
    private static string ReadSkillEffectString(
        JsonObject? skill,
        string effectType,
        string parameterKey,
        string fallback)
    {
        if (!TryGetSection(skill, "效果", out JsonArray effects))
        {
            return fallback;
        }

        foreach (JsonNode? item in effects)
        {
            if (item is not JsonObject effect || ReadString(effect, "类型") != effectType)
            {
                continue;
            }

            if (effect.TryGetPropertyValue("参数", out JsonNode? parametersNode) &&
                parametersNode is JsonObject parameters)
            {
                return ReadStringOrDefault(parameters, parameterKey, fallback);
            }
        }

        return fallback;
    }

    /// <summary>从技能的某个触发条件里读数字参数（例如“等待”的“时间”）。</summary>
    private static double ReadSkillTriggerDouble(
        JsonObject? skill,
        string triggerType,
        string parameterKey,
        double fallback)
    {
        if (!TryGetSection(skill, "触发条件", out JsonArray triggers))
        {
            return fallback;
        }

        foreach (JsonNode? item in triggers)
        {
            if (item is not JsonObject trigger || ReadString(trigger, "类型") != triggerType)
            {
                continue;
            }

            if (trigger.TryGetPropertyValue("参数", out JsonNode? parametersNode) &&
                parametersNode is JsonObject parameters)
            {
                return ReadDouble(parameters, parameterKey, fallback);
            }
        }

        return fallback;
    }

    /// <summary>取技能定义里的“触发条件”或“效果”数组。</summary>
    private static bool TryGetSection(JsonObject? skill, string propertyName, out JsonArray array)
    {
        array = null!;
        if (skill is null || !skill.TryGetPropertyValue(propertyName, out JsonNode? node) ||
            node is not JsonArray result)
        {
            return false;
        }

        array = result;
        return true;
    }

    // ------------------------------------------------------------------
    // 读取小工具
    // ------------------------------------------------------------------

    private static double ReadConstantDouble(ConfigData data, string name, double fallback)
    {
        if (!data.Constants.TryGetValue(name, out JsonNode? node) || node is not JsonValue value ||
            !value.TryGetValue(out double number))
        {
            return fallback;
        }

        return number;
    }

    private static string ReadConstantString(ConfigData data, string name, string fallback)
    {
        if (!data.Constants.TryGetValue(name, out JsonNode? node) || node is not JsonValue value ||
            !value.TryGetValue(out string? text) || text is null)
        {
            return fallback;
        }

        return text;
    }

    private static double ReadStatusDouble(ConfigData data, string statusId, string key, double fallback)
    {
        if (!data.Statuses.TryGetValue(statusId, out JsonObject? status))
        {
            return fallback;
        }

        return ReadDouble(status, key, fallback);
    }

    private static double ReadDouble(JsonObject obj, string key, double fallback)
    {
        if (!obj.TryGetPropertyValue(key, out JsonNode? node) || node is not JsonValue value ||
            !value.TryGetValue(out double number))
        {
            return fallback;
        }

        return number;
    }

    private static string ReadString(JsonObject obj, string key)
    {
        return ReadOptionalString(obj, key) ?? "";
    }

    private static string ReadStringOrDefault(JsonObject obj, string key, string fallback)
    {
        return ReadOptionalString(obj, key) ?? fallback;
    }

    private static string? ReadOptionalString(JsonObject obj, string key)
    {
        if (!obj.TryGetPropertyValue(key, out JsonNode? node) || node is not JsonValue value ||
            !value.TryGetValue(out string? text) || text is null)
        {
            return null;
        }

        return text;
    }

    /// <summary>把 "普通,火焰" 或 ["普通","火焰"] 这样的写法统一拆成名字列表。</summary>
    private static List<string> SplitNames(JsonNode? node)
    {
        var names = new List<string>();
        if (node is JsonArray array)
        {
            foreach (JsonNode? item in array)
            {
                if (item is JsonValue itemValue && itemValue.TryGetValue(out string? text) && text is not null)
                {
                    foreach (string piece in text.Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        names.Add(piece.Trim());
                    }
                }
            }

            return names;
        }

        if (node is JsonValue value && value.TryGetValue(out string? raw) && raw is not null)
        {
            foreach (string piece in raw.Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries))
            {
                names.Add(piece.Trim());
            }
        }

        return names;
    }

    private static bool TryParseDamageType(string name, out DamageType type)
    {
        switch (name)
        {
            case "普通":
            case "普通伤害":
            case "normal":
                type = DamageType.Normal;
                return true;
            case "火焰":
            case "火焰伤害":
            case "fire":
                type = DamageType.Fire;
                return true;
            case "冰冻":
            case "冰冻伤害":
            case "ice":
            case "freeze":
                type = DamageType.Ice;
                return true;
            case "雷电":
            case "雷电伤害":
            case "lightning":
            case "electric":
                type = DamageType.Lightning;
                return true;
            default:
                type = DamageType.Normal;
                return false;
        }
    }

    private static bool TryParseDamageSubtype(string name, out DamageSubtype subtype)
    {
        switch (name)
        {
            case "碰撞":
            case "碰撞伤害":
            case "collision":
                subtype = DamageSubtype.Collision;
                return true;
            case "":
                subtype = DamageSubtype.None;
                return true;
            default:
                subtype = DamageSubtype.None;
                return false;
        }
    }

    /// <summary>JSON 真值判断：true、非 0 数字、非空字符串都算真。</summary>
    private static bool IsTruthy(JsonNode? node)
    {
        if (node is not JsonValue value)
        {
            return false;
        }

        if (value.TryGetValue(out bool flag))
        {
            return flag;
        }

        if (value.TryGetValue(out double number))
        {
            return Math.Abs(number) > 1e-12;
        }

        if (value.TryGetValue(out string? text))
        {
            return !string.IsNullOrWhiteSpace(text);
        }

        return false;
    }
}
