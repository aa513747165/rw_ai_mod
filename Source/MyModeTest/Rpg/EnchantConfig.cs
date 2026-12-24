using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>附魔升阶单档材料（索引 0=升 II，1=升 III，2=升 IV，3=升 V；100% 成功；狗粮为任意附魔模块）。</summary>
    public class EnchantTierUpCost
    {
        public int manaEssence;
        public int duplicateModule;
        public int energyCrystal;
        public int datacore;
    }

    /// <summary>模块物品升稀单档材料（索引 0=F→E，1=E→D，2=D→C，3=C→B，4=B→A；100% 成功）。</summary>
    public class ModuleRarityUpCost
    {
        public int manaEssence;
        public int energyCrystal;
        public int archotechShard;
    }

    /// <summary>
    /// 附魔双属性（稀有度 F~SSS + 阶级 I~V）全局配置 Def：XML MMT_EnchantConfig 驱动，
    /// 代码内默认值仅在 XML 缺失或字段缺省时兜底。
    /// </summary>
    public class MMT_EnchantConfigDef : Def
    {
        public List<string> rarityLabels;
        public List<float> rarityFactors;
        public List<string> tierLabels;
        public List<float> tierFactors;
        public List<float> craftRarityWeights;
        public int migratedRuneRarityIndex = 5;
        public List<float> bossModuleDropChances;
        public List<EnchantTierUpCost> tierUpCosts;
        public List<ModuleRarityUpCost> rarityUpCosts;
        public ThingDef manaEssenceDef;
        public ThingDef energyCrystalDef;
        public ThingDef datacoreDef;
        public ThingDef archotechShardDef;
    }

    /// <summary>附魔倍率/标签/升阶材料查询统一入口。</summary>
    public static class EnchantConfig
    {
        public const string ConfigDefName = "MMT_EnchantConfig";

        private static readonly string[] DefaultRarityLabels = { "F", "E", "D", "C", "B", "A", "S", "SS", "SSS" };
        private static readonly float[] DefaultRarityFactors = { 1f, 1.1f, 1.2f, 1.3f, 1.4f, 1.5f, 1.7f, 1.9f, 2.2f };
        private static readonly string[] DefaultTierLabels = { "I", "II", "III", "IV", "V" };
        private static readonly float[] DefaultTierFactors = { 1f, 1.12f, 1.25f, 1.4f, 1.6f };
        private static readonly float[] DefaultCraftWeights = { 30f, 24f, 18f, 14f, 9f, 5f };
        private static readonly float[] DefaultBossDropChances = { 0.25f, 0.25f, 0.25f, 0.25f, 0.25f, 0.25f, 0.4f, 0.5f, 0.65f };

        /// <summary>纯开关型词条键（消费端只判 >0）：不乘稀有度/阶级倍率，防放大无效数字误导 UI。</summary>
        public static readonly HashSet<string> NonScalingFlagKeys = new HashSet<string>
        {
            ModuleEffectKeys.WeaponIncendiary, ModuleEffectKeys.WeaponFrost,
            ModuleEffectKeys.WeaponSkillExp, ModuleEffectKeys.WeaponExecute,
            ModuleEffectKeys.WeaponTimeFold, ModuleEffectKeys.WeaponBlinding,
            ModuleEffectKeys.WeaponArmorShred, ModuleEffectKeys.WeaponCorpseBurst,
            ModuleEffectKeys.ApparelEmpProtection,
        };

        /// <summary>每次从当前 DefDatabase 查表（返回主菜单重开新档后 Def 实例会重建，不能跨局静态缓存引用）。</summary>
        public static MMT_EnchantConfigDef Current
        {
            get { return DefDatabase<MMT_EnchantConfigDef>.GetNamedSilentFail(ConfigDefName); }
        }

        public static int ClampRarity(int rarityIndex)
        {
            return Mathf.Clamp(rarityIndex, 0, 8);
        }

        public static int ClampTier(int tier)
        {
            return Mathf.Clamp(tier, 1, 5);
        }

        public static string RarityLabel(int rarityIndex)
        {
            int idx = ClampRarity(rarityIndex);
            List<string> labels = Current?.rarityLabels;
            return labels != null && labels.Count > idx && !labels[idx].NullOrEmpty() ? labels[idx] : DefaultRarityLabels[idx];
        }

        public static string TierLabel(int tier)
        {
            int idx = ClampTier(tier) - 1;
            List<string> labels = Current?.tierLabels;
            return labels != null && labels.Count > idx && !labels[idx].NullOrEmpty() ? labels[idx] : DefaultTierLabels[idx];
        }

        public static float RarityFactor(int rarityIndex)
        {
            int idx = ClampRarity(rarityIndex);
            List<float> factors = Current?.rarityFactors;
            return factors != null && factors.Count > idx ? factors[idx] : DefaultRarityFactors[idx];
        }

        public static float TierFactor(int tier)
        {
            int idx = ClampTier(tier) - 1;
            List<float> factors = Current?.tierFactors;
            return factors != null && factors.Count > idx ? factors[idx] : DefaultTierFactors[idx];
        }

        /// <summary>词条综合倍率 = 稀有度倍率 × 阶级倍率；纯开关词条固定 1。</summary>
        public static float EffectFactor(string key, int rarityIndex, int tier)
        {
            return key != null && NonScalingFlagKeys.Contains(key) ? 1f : RarityFactor(rarityIndex) * TierFactor(tier);
        }

        public static float EffectFactor(int rarityIndex, int tier)
        {
            return RarityFactor(rarityIndex) * TierFactor(tier);
        }

        /// <summary>制造/普通生成模块稀有度：仅 F~A（0~5），按 craftRarityWeights 权重掷点。</summary>
        public static int RollCraftRarity()
        {
            List<float> weights = Current?.craftRarityWeights;
            float total = 0f;
            for (int i = 0; i < 6; i++)
            {
                float w = weights != null && weights.Count > i ? weights[i] : DefaultCraftWeights[i];
                if (w > 0f)
                    total += w;
            }
            if (total <= 0f)
                return 0;
            float roll = Rand.Value * total;
            for (int i = 0; i < 6; i++)
            {
                float w = weights != null && weights.Count > i ? weights[i] : DefaultCraftWeights[i];
                if (w <= 0f)
                    continue;
                roll -= w;
                if (roll <= 0f)
                    return i;
            }
            return 0;
        }

        public static int MigratedRuneRarityIndex
        {
            get { return ClampRarity(Current != null ? Current.migratedRuneRarityIndex : 5); }
        }

        public static float BossModuleDropChance(int rank)
        {
            int idx = ClampRarity(rank);
            List<float> chances = Current?.bossModuleDropChances;
            return chances != null && chances.Count > idx ? chances[idx] : DefaultBossDropChances[idx];
        }

        public static EnchantTierUpCost TierUpCost(int targetTier)
        {
            int idx = targetTier - 2;
            if (idx < 0 || idx >= 4)
                return null;
            List<EnchantTierUpCost> costs = Current?.tierUpCosts;
            if (costs != null && costs.Count > idx && costs[idx] != null)
                return costs[idx];
            switch (idx)
            {
                case 0: return new EnchantTierUpCost { manaEssence = 5, duplicateModule = 1 };
                case 1: return new EnchantTierUpCost { manaEssence = 10, duplicateModule = 1 };
                case 2: return new EnchantTierUpCost { manaEssence = 20, duplicateModule = 2, energyCrystal = 3 };
                default: return new EnchantTierUpCost { manaEssence = 35, duplicateModule = 3, energyCrystal = 6 };
            }
        }

        /// <summary>模块物品升稀材料（targetRarity 为目标稀有度 1~5，即 E~A；S~SSS 不可升稀返回 null）。</summary>
        public static ModuleRarityUpCost RarityUpCost(int targetRarity)
        {
            int idx = targetRarity - 1;
            if (idx < 0 || idx >= 5)
                return null;
            List<ModuleRarityUpCost> costs = Current?.rarityUpCosts;
            if (costs != null && costs.Count > idx && costs[idx] != null)
                return costs[idx];
            switch (idx)
            {
                case 0: return new ModuleRarityUpCost { manaEssence = 8 };
                case 1: return new ModuleRarityUpCost { manaEssence = 15 };
                case 2: return new ModuleRarityUpCost { manaEssence = 25, energyCrystal = 1 };
                case 3: return new ModuleRarityUpCost { manaEssence = 40, energyCrystal = 2 };
                default: return new ModuleRarityUpCost { manaEssence = 70, energyCrystal = 4, archotechShard = 1 };
            }
        }

        public static List<ResolvedMaterial> BuildRarityUpMaterials(int targetRarity)
        {
            List<ResolvedMaterial> list = new List<ResolvedMaterial>();
            ModuleRarityUpCost cost = RarityUpCost(targetRarity);
            if (cost == null)
                return list;
            ThingDef essence = ResolveDef(Current?.manaEssenceDef, "Isekai_ManaEssence");
            ThingDef crystal = ResolveDef(Current?.energyCrystalDef, "MMT_EnergyCrystal");
            ThingDef shard = ResolveDef(Current?.archotechShardDef, "MMT_ArchotechShard");
            if (cost.manaEssence > 0 && essence != null)
                list.Add(new ResolvedMaterial(essence, cost.manaEssence));
            if (cost.energyCrystal > 0 && crystal != null)
                list.Add(new ResolvedMaterial(crystal, cost.energyCrystal));
            if (cost.archotechShard > 0 && shard != null)
                list.Add(new ResolvedMaterial(shard, cost.archotechShard));
            return list;
        }

        public static string DescribeRarityUpCost(int targetRarity)
        {
            List<ResolvedMaterial> mats = BuildRarityUpMaterials(targetRarity);
            string text = "";
            foreach (ResolvedMaterial mat in mats)
            {
                if (text.Length > 0)
                    text += " + ";
                text += mat.def.label + " ×" + mat.count;
            }
            return text;
        }

        /// <summary>任意带 CompEnchantModule 的模块物品均可作词条升阶狗粮。</summary>
        public static bool IsModuleDogfood(Thing t)
        {
            return t is ThingWithComps twc && twc.TryGetComp<CompEnchantModule>() != null;
        }

        public static int CountModuleDogfood(Map map, Pawn pawn)
        {
            int total = 0;
            if (map?.listerThings != null)
            {
                foreach (Thing t in map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver))
                {
                    if (!t.IsForbidden(pawn) && IsModuleDogfood(t))
                        total += t.stackCount;
                }
            }
            if (pawn?.inventory != null)
            {
                foreach (Thing t in pawn.inventory.innerContainer)
                {
                    if (IsModuleDogfood(t))
                        total += t.stackCount;
                }
            }
            return total;
        }

        /// <summary>原子消耗狗粮：先检查总数足够再逐堆扣除，不足返回 false 且不扣任何物品。</summary>
        public static bool ConsumeModuleDogfood(Pawn pawn, int count)
        {
            if (count <= 0)
                return true;
            if (pawn?.Map == null || CountModuleDogfood(pawn.Map, pawn) < count)
                return false;
            int remaining = count;
            List<Thing> candidates = new List<Thing>();
            foreach (Thing t in pawn.inventory.innerContainer)
                if (IsModuleDogfood(t)) candidates.Add(t);
            foreach (Thing t in pawn.Map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver))
                if (!t.IsForbidden(pawn) && IsModuleDogfood(t)) candidates.Add(t);
            foreach (Thing t in candidates)
            {
                if (remaining <= 0)
                    break;
                int take = Mathf.Min(remaining, t.stackCount);
                t.SplitOff(take).Destroy(DestroyMode.Vanish);
                remaining -= take;
            }
            return true;
        }

        private static ThingDef ResolveDef(ThingDef configured, string fallbackDefName)
        {
            return configured ?? DefDatabase<ThingDef>.GetNamedSilentFail(fallbackDefName);
        }

        /// <summary>升阶到 targetTier（2~5）的普通材料清单（魔力精华 + 能量结晶 + 数据核心；任意模块狗粮单独结算）。</summary>
        public static List<ResolvedMaterial> BuildTierUpMaterials(int targetTier, ThingDef moduleDef)
        {
            List<ResolvedMaterial> list = new List<ResolvedMaterial>();
            EnchantTierUpCost cost = TierUpCost(targetTier);
            if (cost == null)
                return list;
            ThingDef essence = ResolveDef(Current?.manaEssenceDef, "Isekai_ManaEssence");
            ThingDef crystal = ResolveDef(Current?.energyCrystalDef, "MMT_EnergyCrystal");
            ThingDef datacore = ResolveDef(Current?.datacoreDef, "MMT_AncientDatacore");
            if (cost.manaEssence > 0 && essence != null)
                list.Add(new ResolvedMaterial(essence, cost.manaEssence));
            if (cost.energyCrystal > 0 && crystal != null)
                list.Add(new ResolvedMaterial(crystal, cost.energyCrystal));
            if (cost.datacore > 0 && datacore != null)
                list.Add(new ResolvedMaterial(datacore, cost.datacore));
            return list;
        }

        public static int DogfoodCountFor(int targetTier)
        {
            return Mathf.Max(0, TierUpCost(targetTier)?.duplicateModule ?? 0);
        }

        /// <summary>菜单展示文本："任意附魔模块 ×1 + 魔力精华 ×5 + ..."。</summary>
        public static string DescribeTierUpCost(int targetTier, ThingDef moduleDef)
        {
            EnchantTierUpCost cost = TierUpCost(targetTier);
            List<ResolvedMaterial> mats = BuildTierUpMaterials(targetTier, moduleDef);
            string text = "";
            if (cost != null && cost.duplicateModule > 0)
                text = "任意附魔模块 ×" + cost.duplicateModule;
            foreach (ResolvedMaterial mat in mats)
            {
                if (text.Length > 0)
                    text += " + ";
                text += mat.def.label + " ×" + mat.count;
            }
            return text;
        }

        /// <summary>旧档品质掷点乘数折算初始稀有度（0~5，封顶 A）。</summary>
        public static int LegacyRarityFromRoll(float roll)
        {
            if (roll < 0.8f) return 0;
            if (roll < 1.0f) return 2;
            if (roll < 1.2f) return 3;
            if (roll < 1.5f) return 4;
            return 5;
        }

        /// <summary>PostLoadInit 对齐词条四并行列表：缺稀有度/阶级列表时按旧掷点迁移并清掉旧乘数（统一置 1 不再使用）。</summary>
        public static void AlignEnchantLists(List<ThingDef> enchants, ref List<float> rolls,
            ref List<int> rarities, ref List<int> tiers)
        {
            if (enchants == null)
                return;
            if (rarities == null)
            {
                rarities = new List<int>(enchants.Count);
                for (int i = 0; i < enchants.Count; i++)
                {
                    float roll = rolls != null && i < rolls.Count ? rolls[i] : 1f;
                    rarities.Add(LegacyRarityFromRoll(roll));
                }
            }
            if (tiers == null)
            {
                tiers = new List<int>(enchants.Count);
                for (int i = 0; i < enchants.Count; i++)
                    tiers.Add(1);
            }
            while (rarities.Count < enchants.Count) rarities.Add(0);
            while (tiers.Count < enchants.Count) tiers.Add(1);
            if (rarities.Count > enchants.Count) rarities.RemoveRange(enchants.Count, rarities.Count - enchants.Count);
            if (tiers.Count > enchants.Count) tiers.RemoveRange(enchants.Count, tiers.Count - enchants.Count);
            for (int i = 0; i < rarities.Count; i++) rarities[i] = ClampRarity(rarities[i]);
            for (int i = 0; i < tiers.Count; i++) tiers[i] = ClampTier(tiers[i]);
            if (rolls == null || rolls.Count != enchants.Count)
            {
                rolls = new List<float>(enchants.Count);
                for (int i = 0; i < enchants.Count; i++) rolls.Add(1f);
            }
            else
            {
                for (int i = 0; i < rolls.Count; i++) rolls[i] = 1f;
            }
        }

        public static Dictionary<string, float> BuildEffectSumCache(List<ThingDef> enchants,
            List<int> rarities, List<int> tiers)
        {
            Dictionary<string, float> cache = new Dictionary<string, float>();
            if (enchants == null)
                return cache;
            for (int i = 0; i < enchants.Count; i++)
            {
                if (enchants[i] == null)
                    continue;
                ModuleExtension ext = enchants[i].GetModExtension<ModuleExtension>();
                if (ext?.effects == null)
                    continue;
                int rarity = rarities != null && i < rarities.Count ? rarities[i] : 0;
                int tier = tiers != null && i < tiers.Count ? tiers[i] : 1;
                for (int j = 0; j < ext.effects.Count; j++)
                {
                    ModuleEffect ef = ext.effects[j];
                    string k = ef?.key;
                    if (k == null)
                        continue;
                    float mult = (ef.scaleWithRarity && !NonScalingFlagKeys.Contains(k))
                        ? EffectFactor(rarity, tier) : 1f;
                    cache.TryGetValue(k, out float prev);
                    cache[k] = prev + ef.valuePerItem * mult;
                }
            }
            return cache;
        }
    }

    public class CompProperties_EnchantModule : CompProperties
    {
        public CompProperties_EnchantModule()
        {
            compClass = typeof(CompEnchantModule);
        }
    }

    /// <summary>
    /// 附魔模块稀有度载体 Comp：rarityIndex 0~8（F~SSS）。模块 stackLimit=1 防不同稀有度混堆串值。
    /// 制造/普通生成固定 F；F~A 可在强化台右键「模块升稀」确定性升稀（100% 成功，A 封顶）；
    /// S~SSS 仅对应 EDL 位阶 Boss 掉落（不可制造、不可升稀）。
    /// </summary>
    public class CompEnchantModule : ThingComp
    {
        public int rarityIndex;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref rarityIndex, "enchantModuleRarity", 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                rarityIndex = EnchantConfig.ClampRarity(rarityIndex);
        }

        public override string TransformLabel(string label)
        {
            return label + " [" + EnchantConfig.RarityLabel(rarityIndex) + "]";
        }

        public override string CompInspectStringExtra()
        {
            ModuleExtension ext = parent.def.GetModExtension<ModuleExtension>();
            string text = "稀有度: " + EnchantConfig.RarityLabel(rarityIndex)
                + "（可缩放效果稀有度倍率 ×" + EnchantConfig.RarityFactor(rarityIndex).ToString("F2") + "）";
            if (rarityIndex >= 6)
                text += "\n来源：对应 EDL 位阶 Boss 掉落（不可制造、不可升稀）";
            else if (rarityIndex == 5)
                text += "\n来源：Boss 掉落或强化台「模块升稀」（已达可升稀上限 A）";
            else
                text += "\n来源：制造（固定 F）或 Boss 掉落；可右键强化台「模块升稀」逐级升至 A";
            text += "\n安装后初始阶级 I，可在强化台「词条升阶」以任意附魔模块作狗粮提升至 V 阶。";
            if (ext != null && !ext.effectReport.NullOrEmpty())
                text += "\n基础效果（F·I 基准）：" + ext.effectReport;
            if (ext?.effects != null)
            {
                string scaleInfo = null;
                for (int i = 0; i < ext.effects.Count; i++)
                {
                    ModuleEffect ef = ext.effects[i];
                    if (ef == null || ef.key == null)
                        continue;
                    bool scales = ef.scaleWithRarity && !EnchantConfig.NonScalingFlagKeys.Contains(ef.key);
                    string tag = ef.key + (scales ? "：随稀有度/阶级缩放" : "：固定数值不缩放");
                    scaleInfo = scaleInfo == null ? tag : scaleInfo + "；" + tag;
                }
                if (scaleInfo != null)
                    text += "\n缩放规则（" + EnchantConfig.TierLabel(1) + " 基准）：" + scaleInfo;
            }
            return text;
        }
    }
}
