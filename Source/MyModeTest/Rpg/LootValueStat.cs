using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 强化/附魔计入 MarketValue 的 StatPart（挂原版 MarketValue parts 末尾，乘算在品质/耐久之后）：
    /// 每级强化 +lootValuePerLevel（默认 8%，满级 15 ≈ ×2.2）；
    /// 每条附魔 += 模块基础价值 × 该词条品质掷点乘数（0.5~2.0）× lootValueEnchantFactor（默认 1.0）。
    /// 敌我同口径（袭击者掷出的强化装备财富随之抬高，与袭击强度缩放对等）。
    /// 开关 lootValueBonusEnabled；无强化 comp / 无强化且无附魔 / 抽象请求（无实例）不动。
    /// </summary>
    public class StatPart_MMTEnhanceValue : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            if (!TryGetEnhance(req, out IEnchantable enh))
                return;
            if (enh.Level > 0)
                val *= 1f + MMTSettings.LootValuePerLevel * enh.Level;
            val += EnchantValueSum(enh);
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (!TryGetEnhance(req, out IEnchantable enh))
                return null;
            StringBuilder sb = new StringBuilder();
            if (enh.Level > 0)
            {
                sb.Append("MMT 强化 +").Append(enh.Level)
                  .Append("：×").Append((1f + MMTSettings.LootValuePerLevel * enh.Level).ToString("F2"));
            }
            IReadOnlyList<ThingDef> enchants = enh.Enchants;
            if (enchants != null && enchants.Count > 0)
            {
                float sum = EnchantValueSum(enh);
                if (sum > 0f)
                {
                    if (sb.Length > 0)
                        sb.AppendLine();
                    sb.Append("MMT 附魔 ").Append(enchants.Count).Append(" 条：+")
                      .Append(sum.ToString("F0"));
                }
            }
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

        /// <summary>附魔价值合计：Σ 模块基础价值 × 词条品质掷点乘数 × 设置系数。</summary>
        private static float EnchantValueSum(IEnchantable enh)
        {
            IReadOnlyList<ThingDef> enchants = enh.Enchants;
            if (enchants == null || enchants.Count == 0)
                return 0f;
            IReadOnlyList<float> rolls = enh.EnchantRolls;
            float factor = MMTSettings.LootValueEnchantFactor;
            float sum = 0f;
            for (int i = 0; i < enchants.Count; i++)
            {
                if (enchants[i] == null)
                    continue;
                float roll = rolls != null && i < rolls.Count ? rolls[i] : 1f;
                sum += enchants[i].BaseMarketValue * roll * factor;
            }
            return sum;
        }
    }
}
