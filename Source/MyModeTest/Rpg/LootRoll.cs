using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 装备随机强化/附魔掷点（设计方案 mmt-rpg-design.md §1：RPG 支柱一，只做随机强化等级 + 随机附魔）。
    /// 装备生成瞬间按 EDL 位阶一次掷好，直接写入既有强化 comp 的 level/enchants 字段：
    /// 不新增 comp/存档字段，数值结算/label/inspect 全部复用强化系统。
    /// 掷点参数唯一权威 = 位阶表 MMT_ProgressionTiers.xml（lootEnhanceChance/lootMaxLevel/lootEnchantChance）：
    /// 强化出现概率 F 0.1 → SSS 0.5（每档 +0.05）；掷中后等级 1~位阶上限均匀取（F~B=3 / A=6 / S=9 / SS=9 / SSS=12）；
    /// 附魔仅位阶 ≥ A 出现（A 0.35 → SSS 0.5），每件装备至多 1 条。
    /// 袭击者取当前殖民地段位（ProgressionProfile.TierOf）；副本奖励装备按战利品档映射 tierIndex；
    /// 安装 Elite Raid Plus 时，其压缩转化的精英 pawn 由 EliteRaidPlusCompat 桥按精英等级抬位阶
    /// 走 RollForTier(upgradeOnly: true) 只升不降补掷。
    /// 词条池照抄模块 XML 档位注释分组（tools/validate/loot_roll.py 校验防漏），新增零个效果键。
    /// </summary>
    public static class LootRoll
    {
        // ==================== 词条池（照抄 XML 档位注释分组，校验套件同步核对） ====================

        /// <summary>武器池·低级（基础属性）。</summary>
        private static readonly string[] WeaponLow =
        {
            "MMT_WeaponModSharp", "MMT_WeaponModAccurate", "MMT_WeaponModSwift", "MMT_WeaponModPierce",
        };

        /// <summary>武器池·中级（复合属性）。</summary>
        private static readonly string[] WeaponMid =
        {
            "MMT_WeaponModDeadly", "MMT_WeaponModGale", "MMT_WeaponModHeavy", "MMT_WeaponModRapid",
            "MMT_WeaponModBlitz",
        };

        /// <summary>武器池·高级（命中特效）。</summary>
        private static readonly string[] WeaponHigh =
        {
            "MMT_WeaponModEmp", "MMT_WeaponModIncendiary", "MMT_WeaponModLifeLeech",
            "MMT_WeaponModShieldBreaker", "MMT_WeaponModFrost", "MMT_WeaponModExplode",
            "MMT_WeaponModGas", "MMT_WeaponModSuppress", "MMT_WeaponModDisarm",
            "MMT_WeaponModToxic", "MMT_WeaponModInsectBane", "MMT_WeaponModMending",
            "MMT_WeaponModGuardian", "MMT_WeaponModInsight", "MMT_WeaponModLongRange",
            "MMT_WeaponModDeadeye", "MMT_WeaponModMagazine", "MMT_WeaponModBlinding",
            "MMT_WeaponModCorrode", "MMT_WeaponModBleed", "MMT_WeaponModSmoke",
            "MMT_WeaponModSlaughter", "MMT_WeaponModDemolition",
        };

        /// <summary>武器池·极品（独特机制；仅最高档开放，权重减半）。</summary>
        private static readonly string[] WeaponExtreme =
        {
            "MMT_WeaponModExecute", "MMT_WeaponModChainLightning", "MMT_WeaponModTimeFold",
            "MMT_WeaponModOverload", "MMT_WeaponModGambler", "MMT_WeaponModRiot",
            "MMT_WeaponModStormCall", "MMT_WeaponModSureHit", "MMT_WeaponModVampire",
            "MMT_WeaponModDisruptor", "MMT_WeaponModBrutal", "MMT_WeaponModTerror",
            "MMT_WeaponModRangedLeech", "MMT_WeaponModCorpseBurst",
        };

        /// <summary>防具池·低级（防御强化/功能辅助）。</summary>
        private static readonly string[] ApparelLow =
        {
            "MMT_ApparelModFortify", "MMT_ApparelModBladeWard", "MMT_ApparelModBulwark",
            "MMT_ApparelModWarmth", "MMT_ApparelModCooling",
        };

        /// <summary>防具池·中级（专项防御/功能辅助）。</summary>
        private static readonly string[] ApparelMid =
        {
            "MMT_ApparelModHeatWard", "MMT_ApparelModAbsorb", "MMT_ApparelModEvasion",
            "MMT_ApparelModSwift", "MMT_ApparelModPorter", "MMT_ApparelModNumbing",
            "MMT_ApparelModSteady", "MMT_ApparelModGrit", "MMT_ApparelModImmunity",
        };

        /// <summary>防具池·高级（生存机制/反击特效）。</summary>
        private static readonly string[] ApparelHigh =
        {
            "MMT_ApparelModRecovery", "MMT_ApparelModEmpShield", "MMT_ApparelModDiligent",
            "MMT_ApparelModThorns", "MMT_ApparelModDischarge", "MMT_ApparelModMindWard",
            "MMT_ApparelModRegen",
        };

        /// <summary>防具池·极品（复合/危险特效；仅最高档开放，权重减半）。</summary>
        private static readonly string[] ApparelExtreme =
        {
            "MMT_ApparelModAegis", "MMT_ApparelModFeather", "MMT_ApparelModToxicCloud",
        };

        // ==================== 限定与危险清单 ====================

        /// <summary>近战限定词条（不对远程武器入池）：吸血/嗜血的治疗效果只在近战命中结算。</summary>
        private static readonly HashSet<string> MeleeOnlyWeaponMods = new HashSet<string>
        {
            "MMT_WeaponModLifeLeech", "MMT_WeaponModVampire",
        };

        /// <summary>远程限定词条（不对近战武器入池）：汲取/扩容/长程只对远程 verb 有意义。</summary>
        private static readonly HashSet<string> RangedOnlyWeaponMods = new HashSet<string>
        {
            "MMT_WeaponModRangedLeech", "MMT_WeaponModMagazine", "MMT_WeaponModLongRange",
        };

        /// <summary>危险特效词条（池内权重减半；仍受既有 gizmo/设置门控）。</summary>
        private static readonly HashSet<string> HazardMods = new HashSet<string>
        {
            "MMT_WeaponModExplode", "MMT_WeaponModStormCall", "MMT_WeaponModGas",
            "MMT_WeaponModSmoke", "MMT_WeaponModCorpseBurst",
            "MMT_ApparelModThorns", "MMT_ApparelModDischarge", "MMT_ApparelModToxicCloud",
        };

        // ---- def 缓存（惰性解析；校验套件保证 defName 存在） ----
        private static bool poolsResolved;
        private static readonly Dictionary<string, ThingDef> moduleDefs = new Dictionary<string, ThingDef>();

        /// <summary>
        /// 统一掷点入口（袭击者/副本奖励/ERP 桥共用）：按 EDL 位阶（tierIndex 0-8，F~SSS）掷强化等级与附魔。
        /// 直接写既有强化 comp（武器或防具），无 comp（如护盾腰带）静默跳过。
        /// upgradeOnly = 只升不降（ERP 桥用）：等级取 max(现有, 新掷)，附魔池剔除已有词条。
        /// </summary>
        public static void RollForTier(ThingWithComps gear, int tierIndex, bool upgradeOnly = false)
        {
            if (gear == null || !MMTSettings.LootRollEnabled)
                return;
            IEnchantable enh = gear.TryGetComp<CompWeaponEnhancement>();
            bool isWeapon = enh != null;
            if (!isWeapon)
                enh = gear.TryGetComp<CompApparelEnhancement>();
            if (enh == null)
                return;
            MMT_ProgressionTierDef tier = ProgressionProfile.TierByIndex(tierIndex);
            float factor = MMTSettings.LootRollChanceFactor;

            // ---- 强化等级：位阶概率掷中 → 1~位阶上限均匀取级，直接写入（不耗材料、不走成功率） ----
            if (Rand.Chance(Mathf.Clamp01(tier.lootEnhanceChance * factor)))
            {
                int level = Rand.RangeInclusive(1, Mathf.Max(1, tier.lootMaxLevel));
                if (upgradeOnly && level < enh.Level)
                    level = enh.Level;
                if (isWeapon)
                    ((CompWeaponEnhancement)enh).SetLevelForLoot(level);
                else
                    ((CompApparelEnhancement)enh).SetLevelForLoot(level);
            }

            // ---- 附魔：位阶概率（位阶 < A 表内恒 0）× 倍率，封顶 1；每件至多补 1 条 ----
            if (enh.EnchantSlots <= 0)
                return;
            if (!Rand.Chance(Mathf.Clamp01(tier.lootEnchantChance * factor)))
                return;
            // 附魔池档位开放沿用旧四档模型：tierIndex 0-8 映射 0-3（/2 钳顶，S 档起开放极品池）
            List<ThingDef> pool = BuildPool(Mathf.Clamp(tier.tierIndex / 2, 0, 3), isWeapon, gear.def);
            if (upgradeOnly)
            {
                // 只升不降补掷：剔除已有词条，避免重复
                for (int i = pool.Count - 1; i >= 0; i--)
                {
                    if (enh.Enchants.Contains(pool[i]))
                        pool.RemoveAt(i);
                }
            }
            ThingDef pick = WeightedPick(pool, isWeapon);
            if (pick != null)
                enh.AddEnchant(pick);
        }

        /// <summary>
        /// 附魔模块物品掉落（副本/据点奖励池，mmt-dungeon-design.md §3.2 五档扩展）：
        /// 武器/防具模块各半随机，档位池随扫描档位收窄上移
        /// （I 低级 / II 低+中 / III 低+中+高 / IV 中+高+极品 / V 高+极品）；
        /// 掉的是模块物品本身（玩家自行安装），近战/远程限定不过滤；极品/危险词条沿用 WeightedPick 减半权重。
        /// </summary>
        public static ThingDef RollModuleDrop(int scanTier)
        {
            ResolvePools();
            bool isWeapon = Rand.Bool;
            int lo, hi;
            switch (Mathf.Clamp(scanTier, 1, 5))
            {
                case 1: lo = 0; hi = 0; break;
                case 2: lo = 0; hi = 1; break;
                case 3: lo = 0; hi = 2; break;
                case 4: lo = 1; hi = 3; break;
                default: lo = 2; hi = 3; break;
            }
            List<ThingDef> pool = new List<ThingDef>();
            for (int grade = lo; grade <= hi; grade++)
            {
                string[] names = GradePool(isWeapon, grade);
                for (int i = 0; i < names.Length; i++)
                {
                    ThingDef def;
                    if (moduleDefs.TryGetValue(names[i], out def) && def != null)
                        pool.Add(def);
                }
            }
            return pool.Count > 0 ? WeightedPick(pool, isWeapon) : null;
        }

        /// <summary>按档位（0 低/1 中/2 高/3 极品）取对应词条池数组。</summary>
        private static string[] GradePool(bool isWeapon, int grade)
        {
            switch (grade)
            {
                case 0: return isWeapon ? WeaponLow : ApparelLow;
                case 1: return isWeapon ? WeaponMid : ApparelMid;
                case 2: return isWeapon ? WeaponHigh : ApparelHigh;
                default: return isWeapon ? WeaponExtreme : ApparelExtreme;
            }
        }

        /// <summary>袭击者位阶获取（武器/防具两条生成钩子与 ERP 桥共用）：仅敌对派系，无图跳过；
        /// 迷宫内屏蔽装备掷点（避免绕开 MMT 房间预算额外放大怪物强度，难度统一由预算与位阶决定）。</summary>
        public static bool TryRaiderTier(Pawn pawn, out int tierIndex)
        {
            tierIndex = 0;
            if (MMTMazeBridge.SuppressEnemyBuffs(pawn))
                return false;
            Faction faction = pawn?.Faction;
            // 世界生成阶段（派系领袖生成）玩家派系尚不存在，必须用 SilentFail 版避免红字
            Faction player = Faction.OfPlayerSilentFail;
            if (faction == null || player == null || !faction.HostileTo(player))
                return false;
            Map map = pawn.Map ?? Find.AnyPlayerHomeMap;
            if (map == null)
                return false;
            tierIndex = ProgressionProfile.TierOf(map).tierIndex;
            return true;
        }

        /// <summary>
        /// 组建抽取池：按档位开放池子（tier0 低级 / tier1 +中级 / tier2 +高级 / tier3 +极品），
        /// 武器按近战/远程过滤限定词条。每次掷点新建小列表（生成瞬间一次，非热点）。
        /// </summary>
        private static List<ThingDef> BuildPool(int tier, bool isWeapon, ThingDef gearDef)
        {
            ResolvePools();
            List<ThingDef> pool = new List<ThingDef>();
            bool ranged = isWeapon && gearDef != null && gearDef.IsRangedWeapon;
            AddPool(pool, isWeapon ? WeaponLow : ApparelLow, isWeapon, ranged);
            if (tier >= 1)
                AddPool(pool, isWeapon ? WeaponMid : ApparelMid, isWeapon, ranged);
            if (tier >= 2)
                AddPool(pool, isWeapon ? WeaponHigh : ApparelHigh, isWeapon, ranged);
            if (tier >= 3)
                AddPool(pool, isWeapon ? WeaponExtreme : ApparelExtreme, isWeapon, ranged);
            return pool;
        }

        /// <summary>把一组模块 defName 解析入池（按近战/远程限定过滤）。</summary>
        private static void AddPool(List<ThingDef> pool, string[] names, bool isWeapon, bool ranged)
        {
            for (int i = 0; i < names.Length; i++)
            {
                ThingDef def;
                if (!moduleDefs.TryGetValue(names[i], out def) || def == null)
                    continue;
                if (isWeapon)
                {
                    if (ranged && MeleeOnlyWeaponMods.Contains(names[i]))
                        continue;
                    if (!ranged && RangedOnlyWeaponMods.Contains(names[i]))
                        continue;
                }
                pool.Add(def);
            }
        }

        /// <summary>加权抽取：极品与危险特效权重减半（可叠加到 1/4）。</summary>
        private static ThingDef WeightedPick(List<ThingDef> pool, bool isWeapon)
        {
            float total = 0f;
            for (int i = 0; i < pool.Count; i++)
                total += PickWeight(pool[i], isWeapon);
            if (total <= 0f)
                return null;
            float roll = Rand.Value * total;
            for (int i = 0; i < pool.Count; i++)
            {
                roll -= PickWeight(pool[i], isWeapon);
                if (roll <= 0f)
                    return pool[i];
            }
            return pool[pool.Count - 1];
        }

        /// <summary>单词条权重：极品 ×0.5，危险特效 ×0.5。</summary>
        private static float PickWeight(ThingDef def, bool isWeapon)
        {
            float w = 1f;
            string[] extreme = isWeapon ? WeaponExtreme : ApparelExtreme;
            for (int i = 0; i < extreme.Length; i++)
            {
                if (extreme[i] == def.defName)
                {
                    w *= 0.5f;
                    break;
                }
            }
            if (HazardMods.Contains(def.defName))
                w *= 0.5f;
            return w;
        }

        /// <summary>惰性解析全部模块 defName → ThingDef（缺失静默跳过，校验套件防漏）。</summary>
        private static void ResolvePools()
        {
            if (poolsResolved)
                return;
            poolsResolved = true;
            ResolveNames(WeaponLow);
            ResolveNames(WeaponMid);
            ResolveNames(WeaponHigh);
            ResolveNames(WeaponExtreme);
            ResolveNames(ApparelLow);
            ResolveNames(ApparelMid);
            ResolveNames(ApparelHigh);
            ResolveNames(ApparelExtreme);
        }

        private static void ResolveNames(string[] names)
        {
            for (int i = 0; i < names.Length; i++)
                moduleDefs[names[i]] = DefDatabase<ThingDef>.GetNamedSilentFail(names[i]);
        }
    }

    /// <summary>袭击者武器掷点：武器生成后按当前 EDL 位阶掷强化等级与附魔（紧跟 BudgetPatch，互不影响）。</summary>
    [HarmonyPatch(typeof(PawnWeaponGenerator), nameof(PawnWeaponGenerator.TryGenerateWeaponFor))]
    public static class Patch_LootRollRaiderWeapon
    {
        public static void Postfix(Pawn pawn)
        {
            if (!MMTSettings.LootRollEnabled)
                return;
            ThingWithComps weapon = pawn?.equipment?.Primary;
            if (weapon == null)
                return;
            int tierIndex;
            if (!LootRoll.TryRaiderTier(pawn, out tierIndex))
                return;
            LootRoll.RollForTier(weapon, tierIndex);
        }
    }

    /// <summary>
    /// 袭击者防具掷点：着装生成出口（1.7 签名经反编译核实 GenerateStartingApparelFor(Pawn, PawnGenerationRequest)）
    /// 对每件已穿防具掷强化等级与附魔；护盾腰带无附魔 comp 自动跳过。
    /// </summary>
    [HarmonyPatch(typeof(PawnApparelGenerator), nameof(PawnApparelGenerator.GenerateStartingApparelFor))]
    public static class Patch_LootRollRaiderApparel
    {
        public static void Postfix(Pawn pawn)
        {
            if (!MMTSettings.LootRollEnabled)
                return;
            if (pawn?.apparel == null)
                return;
            int tierIndex;
            if (!LootRoll.TryRaiderTier(pawn, out tierIndex))
                return;
            List<Apparel> worn = pawn.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
                LootRoll.RollForTier(worn[i], tierIndex);
        }
    }
}
