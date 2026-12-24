using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 强化/附魔计入 MarketValue 的 StatPart（挂原版 MarketValue parts 末尾，乘算在品质/耐久之后）：
    /// 增值 = 基础价值 × lootValuePerLevel×L（默认 4%/级）+ 附魔价值合计；
    /// 全固定数值词条价值倍率用 1+0.08×rarity（不拿虚高的缩放倍率抬价）。
    /// 敌人掉落装备（ValueDiscounted=true）的增值乘 enemyGearValueFactor（默认 0.4），手工强化/附魔后恢复。
    /// 开关 lootValueBonusEnabled；无强化 comp / 无强化且无附魔 / 抽象请求（无实例）不动。
    /// </summary>
    public class StatPart_MMTEnhanceValue : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            if (!TryGetEnhance(req, out IEnchantable enh))
                return;
            float bonus = val * MMTSettings.LootValuePerLevel * enh.Level + EnchantValueSum(enh);
            if (enh.ValueDiscounted)
                bonus *= MMTSettings.EnemyGearValueFactor;
            val += bonus;
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (!TryGetEnhance(req, out IEnchantable enh))
                return null;
            float factor = enh.ValueDiscounted ? MMTSettings.EnemyGearValueFactor : 1f;
            StringBuilder sb = new StringBuilder();
            if (enh.Level > 0)
            {
                sb.Append("MMT 强化 +").Append(enh.Level)
                  .Append("：价值加成 ×").Append((1f + MMTSettings.LootValuePerLevel * enh.Level * factor).ToString("F2"));
            }
            IReadOnlyList<ThingDef> enchants = enh.Enchants;
            if (enchants != null && enchants.Count > 0)
            {
                float sum = EnchantValueSum(enh) * factor;
                if (sum > 0f)
                {
                    if (sb.Length > 0)
                        sb.AppendLine();
                    sb.Append("MMT 附魔 ").Append(enchants.Count).Append(" 条：+")
                      .Append(sum.ToString("F0"));
                }
            }
            if (enh.ValueDiscounted && sb.Length > 0)
                sb.Append("（缴获折扣 ×").Append(MMTSettings.EnemyGearValueFactor.ToString("F2")).Append("，手工强化/附魔后恢复）");
            return sb.Length > 0 ? sb.ToString() : null;
        }

        /// <summary>取装备的强化 comp（武器/防具），含开关与抽象请求短路。</summary>
        private static bool TryGetEnhance(StatRequest req, out IEnchantable enh)
        {
            enh = null;
            if (!MMTSettings.LootValueBonusEnabled || !req.HasThing)
                return false;
            ThingWithComps gear = req.Thing as ThingWithComps;
            if (gear == null)
                return false;
            enh = gear.TryGetComp<CompWeaponEnhancement>();
            if (enh == null)
                enh = gear.TryGetComp<CompApparelEnhancement>();
            if (enh == null)
                return false;
            return enh.Level > 0 || (enh.Enchants != null && enh.Enchants.Count > 0);
        }

        /// <summary>附魔价值合计：Σ 模块基础价值 × (稀有度倍率×阶级倍率) × 设置系数。</summary>
        private static float EnchantValueSum(IEnchantable enh)
        {
            IReadOnlyList<ThingDef> enchants = enh.Enchants;
            if (enchants == null || enchants.Count == 0)
                return 0f;
            IReadOnlyList<int> rarities = enh.EnchantRarities;
            IReadOnlyList<int> tiers = enh.EnchantTiers;
            float factor = MMTSettings.LootValueEnchantFactor;
            float sum = 0f;
            for (int i = 0; i < enchants.Count; i++)
            {
                if (enchants[i] == null)
                    continue;
                int rarity = rarities != null && i < rarities.Count ? rarities[i] : 0;
                int tier = tiers != null && i < tiers.Count ? tiers[i] : 1;
                ModuleExtension ext = enchants[i].GetModExtension<ModuleExtension>();
                float valueMult = ext != null && ext.HasOnlyFixedEffects()
                    ? 1f + 0.08f * EnchantConfig.ClampRarity(rarity)
                    : EnchantConfig.EffectFactor(rarity, tier);
                sum += enchants[i].BaseMarketValue * valueMult * factor;
            }
            return sum;
        }
    }
}
