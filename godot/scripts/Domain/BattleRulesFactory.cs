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
    /// <summary>从加载好的配置数据生成战斗规则。</summary>
    public static BattleRules FromConfig(ConfigData data)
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
        };

        BuildDodgeChargeRules(data, rules);
        BuildDamageReductionRules(data, rules);
        return rules;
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
        if (!obj.TryGetPropertyValue(key, out JsonNode? node) || node is not JsonValue value ||
            !value.TryGetValue(out string? text) || text is null)
        {
            return "";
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
