using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>普通敌人装备掷点档位（F~SSS 索引即 tierIndex 0~8）。</summary>
    public class RaiderLootBand
    {
        public string label;
        public int weaponLevelMin;
        public int weaponLevelMax;
        public int armorLevelMin;
        public int armorLevelMax;
        public float enchantChance;
        public int rarityMin;
        public int rarityMax;
        public int maxGrade = 1;
        public List<string> allowedCategories;
    }

    /// <summary>精英 / Boss 装备掷点档位（单件只升等级不覆盖已有词条，只填空槽）。</summary>
    public class EliteLootBand
    {
        public string label;
        public int weaponLevelMin;
        public int weaponLevelMax;
        public int armorLevelMin;
        public int armorLevelMax;
        public float enchantChance = 1f;
        public float secondEnchantChance;
        public float thirdEnchantChance;
        public int bossGuaranteedEnchants = 1;
        public int minLevelForSecond = 7;
        public int minLevelForThird = 13;
        public int rarityMin;
        public int rarityMax;
        /// <summary>Boss 第 3 条词条的稀有度下限（-1 表示沿用 rarityMin）；用于 SSS Boss 第 3 条 S~SSS 小惊喜。</summary>
        public int bossThirdRarityMin = -1;
        public int bossThirdRarityMax;
        public float controlExtraChance;
        public int maxGrade = 2;
        public List<string> allowedCategories;
    }

    /// <summary>玩家战利品奖励档位（Band1~5，索引 0~4 对应 Band 1~5）。</summary>
    public class PlayerRewardBand
    {
        public string label;
        public int levelMin;
        public int levelMax;
        public float firstEnchantChance = 1f;
        public float secondEnchantChance;
        public float thirdEnchantChance;
        public int minLevelForSecond = 7;
        public int minLevelForThird = 13;
        public int rarityMin;
        public int rarityMax;
        public float sRarityWeightFactor = 1f;
        public float tradeoffChance;
        public float grade0WeightFactor = 1f;
        public int maxGrade = 3;
        public List<string> allowedCategories;
    }

    /// <summary>
    /// 三套掷点全局配置 Def（XML 1.7/Defs/Misc/MMT_LootRollConfig.xml）：
    /// 普通敌人（raiderBands）、精英/Boss（eliteBands）、玩家战利品（rewardBands）分离；
    /// 附魔模块物品掉落的 grade 权重（普通扫描档 moduleDropGradeWeights、Boss bossModuleGradeWeights）。
    /// </summary>
    public class MMT_LootRollConfigDef : Def
    {
        public List<RaiderLootBand> raiderBands;
        public List<EliteLootBand> eliteBands;
        public List<PlayerRewardBand> rewardBands;
        public List<float> moduleDropGradeWeights;
        public List<float> bossModuleGradeWeights;
    }

    /// <summary>
    /// 装备随机强化/附魔掷点（设计方案 mmt-rpg-design.md §1 重制版）：
    /// 核心原则：① 同枪同属性（同一装备实例数值与携带者无关，缴获前后一致，敌我差距只来自生成时的档位/池子）；
    /// ② 三套掷点分离（普通敌人 RollRaiderGear / 精英与 Boss RollEliteGear / 玩家奖励 RollPlayerReward）；
    /// ③ 随机写入一律走 IEnchantable.TryAddEnchantDirect 只填空槽、绝不覆盖已有词条；
    /// ④ 词条池 100% 由模块 XML ModuleExtension 元数据驱动，C# 不再维护 defName 数组。
    /// </summary>
    public static class LootRoll
    {
        public const string ConfigDefName = "MMT_LootRollConfig";

        private static List<ThingDef> cachedWeaponModules;
        private static List<ThingDef> cachedApparelModules;

        public static MMT_LootRollConfigDef Config
        {
            get { return DefDatabase<MMT_LootRollConfigDef>.GetNamedSilentFail(ConfigDefName); }
        }

        public static void InvalidateModuleCache()
        {
            cachedWeaponModules = null;
            cachedApparelModules = null;
        }

        [HarmonyPatch(typeof(Game), nameof(Game.FinalizeInit))]
        private static class Patch_LootRollCacheReset
        {
            public static void Postfix()
            {
                InvalidateModuleCache();
            }
        }

        // ==================== 三套入口 ====================

        /// <summary>
        /// 普通袭击者装备掷点：等级直接按档位区间掷（区间含 0 自带出现概率），附魔按概率至多 1 条；
        /// 普通池只抽 enemyPolicy=Normal、非 hazard、category 匹配且 lootGrade ≤ maxGrade 的词条；
        /// 受 lootRollEnabled 与 lootRollChanceFactor（只乘附魔率）控制；由生成钩子调用（已过滤迷宫/派系）。
        /// </summary>
        public static void RollRaiderGear(ThingWithComps gear, int tierIndex)
        {
            if (gear == null || !MMTSettings.LootRollEnabled)
                return;
            IEnchantable enh = GetEnhanceable(gear, out bool isWeapon);
            if (enh == null)
                return;
            MMT_LootRollConfigDef cfg = Config;
            RaiderLootBand band = cfg?.raiderBands != null
                && cfg.raiderBands.Count > Mathf.Clamp(tierIndex, 0, 8) ? cfg.raiderBands[Mathf.Clamp(tierIndex, 0, 8)] : null;
            int lvMin = band != null ? (isWeapon ? band.weaponLevelMin : band.armorLevelMin) : 0;
            int lvMax = band != null ? (isWeapon ? band.weaponLevelMax : band.armorLevelMax) : Mathf.Clamp(tierIndex + 1, 1, 8);
            SetLevelIfHigher(enh, Rand.RangeInclusive(Mathf.Max(0, lvMin), Mathf.Max(lvMin, lvMax)));

            if (enh.EnchantSlots <= 0 || enh.Enchants.Count >= enh.EnchantSlots)
                return;
            float chance = (band != null ? band.enchantChance : 0.05f) * MMTSettings.LootRollChanceFactor;
            if (!Rand.Chance(Mathf.Clamp01(chance)))
                return;
            HashSet<string> conflicts = BuildConflictSet(enh);
            List<ThingDef> pool = BuildPool(enh, gear.def, isWeapon, e =>
                PolicyOf(e) == "Normal"
                && !e.hazard
                && e.category != "Tradeoff"
                && e.lootGrade <= (band != null ? band.maxGrade : 1)
                && CategoryAllowed(e.category, band?.allowedCategories ?? DefaultOffenseCats));
            ThingDef pick = WeightedPick(pool, enh, conflicts, false, 1f);
            if (pick != null)
            {
                int rarity = RollRarity(band != null ? band.rarityMin : 0, band != null ? band.rarityMax : 3, 1f);
                if (enh.TryAddEnchantDirect(pick, rarity, 1))
                    enh.ValueDiscounted = true;
            }
        }

        /// <summary>
        /// 精英 / Boss 单件装备掷点：等级取 max(现有, 新掷, 多词条所需开槽下限)，绝不降级；
        /// 只向空槽追加词条（TryAddEnchantDirect），保留普通池或历史已装的好词条不覆盖。
        /// </summary>
        public static void RollEliteGear(ThingWithComps gear, int tierIndex, bool isBoss)
        {
            if (gear == null)
                return;
            IEnchantable enh = GetEnhanceable(gear, out bool isWeapon);
            if (enh == null)
                return;
            tierIndex = Mathf.Clamp(tierIndex, 0, 8);
            MMT_LootRollConfigDef cfg = Config;
            EliteLootBand band = cfg?.eliteBands != null && cfg.eliteBands.Count > tierIndex ? cfg.eliteBands[tierIndex] : null;

            int targetCount = 0;
            if (isBoss)
                targetCount = band != null ? Mathf.Max(1, band.bossGuaranteedEnchants) : 1;
            if (targetCount < 1 && Rand.Chance(band != null ? band.enchantChance : 1f))
                targetCount = 1;
            if (targetCount >= 1 && targetCount < 2 && Rand.Chance(band != null ? band.secondEnchantChance : 0.3f))
                targetCount = 2;
            if (targetCount >= 2 && Rand.Chance(band != null ? band.thirdEnchantChance : 0f))
                targetCount = 3;
            if (isBoss && band != null)
                targetCount = Mathf.Max(targetCount, Mathf.Clamp(band.bossGuaranteedEnchants, 1, 3));
            targetCount = Mathf.Clamp(targetCount, 0, 3);

            int lvMin = band != null ? (isWeapon ? band.weaponLevelMin : band.armorLevelMin) : tierIndex + 2;
            int lvMax = band != null ? (isWeapon ? band.weaponLevelMax : band.armorLevelMax) : tierIndex + 4;
            int reqLevel = targetCount >= 3 ? (band != null ? band.minLevelForThird : 13)
                : targetCount >= 2 ? (band != null ? band.minLevelForSecond : 7) : 0;
            int newLevel = Mathf.Max(Rand.RangeInclusive(Mathf.Max(0, lvMin), Mathf.Max(lvMin, lvMax)), reqLevel);
            SetLevelIfHigher(enh, newLevel);

            if (enh.EnchantSlots <= 0)
                return;

            // ---- 主词条：填到 targetCount 条为止（受已有词条与剩余槽位约束） ----
            int attempts = 0;
            while (enh.Enchants.Count < targetCount && enh.Enchants.Count < enh.EnchantSlots && attempts < 12)
            {
                attempts++;
                HashSet<string> conflicts = BuildConflictSet(enh);
                List<ThingDef> pool = BuildPool(enh, gear.def, isWeapon, e =>
                    (PolicyOf(e) == "Normal" || PolicyOf(e) == "EliteOnly" || (isBoss && PolicyOf(e) == "BossOnly"))
                    && e.category != "Tradeoff"
                    && e.lootGrade <= (band != null ? band.maxGrade : 2)
                    && CategoryAllowed(e.category, band?.allowedCategories ?? DefaultOffenseCats));
                ThingDef pick = WeightedPick(pool, enh, conflicts, false, 1f);
                if (pick == null)
                    break;
                int rMin = band != null ? band.rarityMin : 3;
                int rMax = band != null ? band.rarityMax : 4;
                if (isBoss && enh.Enchants.Count >= 2 && band != null && band.bossThirdRarityMin >= 0)
                {
                    rMin = band.bossThirdRarityMin;
                    rMax = Mathf.Max(rMin, band.bossThirdRarityMax);
                }
                int rarity = RollRarity(rMin, rMax, 1f);
                if (!enh.TryAddEnchantDirect(pick, rarity, 1))
                    break;
                enh.ValueDiscounted = true;
            }

            // ---- 额外 Control 分支：最多补 1 条控制词条（概率见 XML，冲突组与同 def 去重） ----
            if (band != null && band.controlExtraChance > 0f && enh.Enchants.Count < enh.EnchantSlots
                && Rand.Chance(band.controlExtraChance))
            {
                HashSet<string> conflicts = BuildConflictSet(enh);
                List<ThingDef> controlPool = BuildPool(enh, gear.def, isWeapon, e =>
                    e.category == "Control" && (PolicyOf(e) == "Normal" || PolicyOf(e) == "EliteOnly"));
                ThingDef pick = WeightedPick(controlPool, enh, conflicts, false, 1f);
                if (pick != null)
                {
                    enh.TryAddEnchantDirect(pick, RollRarity(band.rarityMin, band.rarityMax, 1f), 1);
                    enh.ValueDiscounted = true;
                }
            }
        }

        /// <summary>为精英 / Boss  pawn 全身装备做精英掷点；迷宫内与玩家/中立单位跳过（迷宫由房间预算主导）。</summary>
        public static void RollEliteGearForPawn(Pawn pawn, int tierIndex, bool isBoss)
        {
            if (pawn == null || !MMTSettings.LootRollEnabled || MMTMazeBridge.SuppressEnemyBuffs(pawn))
                return;
            ThingWithComps weapon = pawn.equipment?.Primary;
            if (weapon != null)
                RollEliteGear(weapon, tierIndex, isBoss);
            if (pawn.apparel?.WornApparel != null)
            {
                List<Apparel> worn = pawn.apparel.WornApparel;
                for (int i = 0; i < worn.Count; i++)
                    if (worn[i] != null)
                        RollEliteGear(worn[i], tierIndex, false);
            }
        }

        /// <summary>玩家战利品奖励掷点（Band 1~5）：受 playerLootRollEnabled 独立开关控制，不受敌人开关与迷宫屏蔽影响。</summary>
        public static void RollPlayerReward(ThingWithComps gear, int rewardBand)
        {
            if (gear == null || !MMTSettings.PlayerLootRollEnabled)
                return;
            RollPlayerRewardInternal(gear, rewardBand, true);
        }

        /// <summary>
        /// 只向空槽补玩家池词条并抬等级到开槽下限（迷宫战利品预算集中价值用；不开新覆盖、不受开关重复抽等级影响）。
        /// </summary>
        public static void FillEmptySlotsPlayer(ThingWithComps gear, int rewardBand)
        {
            if (gear == null)
                return;
            RollPlayerRewardInternal(gear, rewardBand, false);
        }

        private static void RollPlayerRewardInternal(ThingWithComps gear, int rewardBand, bool rollLevels)
        {
            IEnchantable enh = GetEnhanceable(gear, out bool isWeapon);
            if (enh == null || enh.EnchantSlots <= 0)
                return;
            PlayerRewardBand band = GetRewardBand(rewardBand);
            if (band == null)
                return;

            int targetCount = 0;
            if (Rand.Chance(Mathf.Clamp01(band.firstEnchantChance)))
                targetCount = 1;
            if (targetCount >= 1 && Rand.Chance(Mathf.Clamp01(band.secondEnchantChance)))
                targetCount = 2;
            if (targetCount >= 2 && Rand.Chance(Mathf.Clamp01(band.thirdEnchantChance)))
                targetCount = 3;

            if (rollLevels)
            {
                int reqLevel = targetCount >= 3 ? band.minLevelForThird : targetCount >= 2 ? band.minLevelForSecond : 0;
                int rolled = Rand.RangeInclusive(band.levelMin, Mathf.Max(band.levelMin, band.levelMax));
                SetLevelIfHigher(enh, Mathf.Max(rolled, reqLevel));
            }

            int want = Mathf.Min(targetCount, enh.EnchantSlots - enh.Enchants.Count);
            for (int n = 0; n < want; n++)
            {
                HashSet<string> conflicts = BuildConflictSet(enh);
                bool tradeoffBranch = band.tradeoffChance > 0f && Rand.Chance(band.tradeoffChance);
                List<ThingDef> pool = BuildPool(enh, gear.def, isWeapon, e =>
                    e.inPlayerGearLoot
                    && (tradeoffBranch
                        ? e.category == "Tradeoff"
                        : e.category != "Tradeoff" && e.lootGrade <= band.maxGrade
                            && CategoryAllowed(e.category, band.allowedCategories)));
                if (pool.Count == 0 && tradeoffBranch)
                {
                    tradeoffBranch = false;
                    pool = BuildPool(enh, gear.def, isWeapon, e =>
                        e.inPlayerGearLoot && e.category != "Tradeoff" && e.lootGrade <= band.maxGrade
                        && CategoryAllowed(e.category, band.allowedCategories));
                }
                ThingDef pick = WeightedPick(pool, enh, conflicts, true, band.grade0WeightFactor);
                if (pick == null)
                    break;
                int rarity = RollRarity(band.rarityMin, band.rarityMax, band.sRarityWeightFactor);
                if (!enh.TryAddEnchantDirect(pick, rarity, 1))
                    break;
            }
        }

        /// <summary>ERP 精英补掷等只升不降入口：等级取 max(现有, 档位区间)，只填空槽绝不覆盖。</summary>
        public static void UpgradeGearOnly(ThingWithComps gear, int tierIndex)
        {
            if (gear == null || !MMTSettings.LootRollEnabled)
                return;
            RollEliteGear(gear, Mathf.Clamp(tierIndex, 0, 8), false);
        }

        /// <summary>只提升强化等级（每次 1~2 级，封顶 maxCap，不低于现有等级），完全不随机附魔（迷宫剩余预算用）。
        /// 返回是否实际提升了等级（满级/无 comp 返回 false，防调用方按未生效升级扣预算）。</summary>
        public static bool UpgradeGearLevelOnly(ThingWithComps gear, int maxCap)
        {
            if (gear == null)
                return false;
            IEnchantable enh = GetEnhanceable(gear, out bool _);
            if (enh == null)
                return false;
            int cap = Mathf.Clamp(maxCap, 0, 15);
            int before = enh.Level;
            if (before >= cap)
                return false;
            int target = Mathf.Min(cap, before + Rand.RangeInclusive(1, 2));
            SetLevelIfHigher(enh, target);
            return enh.Level > before;
        }

        // ==================== 模块物品掉落 ====================

        /// <summary>普通副本/探索模块物品掉落：按 scanTier（1~5）查 moduleDropGradeWeights 的 grade 权重抽档，排除 Tradeoff。</summary>
        public static ThingDef RollModuleDrop(int scanTier)
        {
            List<ThingDef> all = GetAllEnchantModules(null, true);
            if (all.Count == 0)
                return null;
            float[] weights = GradeWeights(Config?.moduleDropGradeWeights, Mathf.Clamp(scanTier, 1, 5) - 1,
                new[] { 40f, 40f, 20f, 0f });
            int grade = RollWeightedIndex(weights);
            List<ThingDef> pool = FilterModuleItemGrade(all, grade);
            if (pool.Count == 0)
                pool = FilterModuleItemGrade(all, -1);
            return PickModuleItemByWeight(pool);
        }

        /// <summary>Boss 模块物品掉落：按 Boss EDL 位阶 rank（0~8）查 bossModuleGradeWeights 的 grade 权重抽模块。</summary>
        public static ThingDef RollModuleDropForBoss(int rank)
        {
            List<ThingDef> all = GetAllEnchantModules(null, true);
            if (all.Count == 0)
                return null;
            float[] weights = GradeWeights(Config?.bossModuleGradeWeights, EnchantConfig.ClampRarity(rank),
                new[] { 40f, 40f, 20f, 0f });
            int grade = RollWeightedIndex(weights);
            List<ThingDef> pool = FilterModuleItemGrade(all, grade);
            if (pool.Count == 0)
                pool = FilterModuleItemGrade(all, -1);
            return PickModuleItemByWeight(pool);
        }

        private static float[] GradeWeights(List<float> flat, int row, float[] fallback)
        {
            int idx = Mathf.Max(0, row) * 4;
            if (flat != null && flat.Count >= idx + 4)
                return new[] { flat[idx], flat[idx + 1], flat[idx + 2], flat[idx + 3] };
            return fallback;
        }

        private static int RollWeightedIndex(float[] weights)
        {
            float total = 0f;
            for (int i = 0; i < weights.Length; i++)
                if (weights[i] > 0f) total += weights[i];
            if (total <= 0f)
                return 0;
            float roll = Rand.Value * total;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] <= 0f) continue;
                roll -= weights[i];
                if (roll <= 0f) return i;
            }
            return weights.Length - 1;
        }

        private static List<ThingDef> FilterModuleItemGrade(List<ThingDef> all, int grade)
        {
            List<ThingDef> pool = new List<ThingDef>();
            for (int i = 0; i < all.Count; i++)
            {
                ModuleExtension ext = all[i].GetModExtension<ModuleExtension>();
                if (ext == null || ext.category == "Tradeoff")
                    continue;
                if (grade >= 0 && Mathf.Clamp(ext.lootGrade, 0, 3) != grade)
                    continue;
                pool.Add(all[i]);
            }
            return pool;
        }

        private static ThingDef PickModuleItemByWeight(List<ThingDef> pool)
        {
            if (pool.Count == 0)
                return null;
            float total = 0f;
            for (int i = 0; i < pool.Count; i++)
                total += ModuleWeight(pool[i]);
            float roll = Rand.Value * Mathf.Max(0.01f, total);
            for (int i = 0; i < pool.Count; i++)
            {
                roll -= ModuleWeight(pool[i]);
                if (roll <= 0f)
                    return pool[i];
            }
            return pool[pool.Count - 1];
        }

        private static float ModuleWeight(ThingDef def)
        {
            return Mathf.Max(0.1f, def.GetModExtension<ModuleExtension>()?.weight ?? 10f);
        }

        // ==================== 位阶与派系辅助 ====================

        /// <summary>
        /// 袭击者位阶获取（武器/防具生成钩子与 ERP 桥共用）：仅敌对派系，无图跳过；
        /// 迷宫内屏蔽装备掷点（难度统一由房间预算与位阶决定）；已是精英/Boss 的单位由精英掷点负责，普通钩子跳过。
        /// </summary>
        public static bool TryRaiderTier(Pawn pawn, out int tierIndex)
        {
            tierIndex = 0;
            if (MMTMazeBridge.SuppressEnemyBuffs(pawn))
                return false;
            Faction faction = pawn?.Faction;
            Faction player = Faction.OfPlayerSilentFail;
            if (faction == null || player == null || !faction.HostileTo(player))
                return false;
            Map map = pawn.Map ?? Find.AnyPlayerHomeMap;
            if (map == null)
                return false;
            tierIndex = ProgressionProfile.TierOf(map).tierIndex;
            return true;
        }

        /// <summary>是否为专属精英单位（精英爆破手 / 精英支援四类）：由专属生成点走精英装备掷点。</summary>
        public static bool IsSpecialEliteUnit(Pawn pawn)
        {
            if (pawn == null)
                return false;
            return EliteBreacherUtil.IsElite(pawn) || EliteSupportUtil.IsEliteSupport(pawn);
        }

        // ==================== 池子与抽取内部实现 ====================

        private static readonly List<string> DefaultOffenseCats = new List<string> { "Offense" };

        private static IEnchantable GetEnhanceable(ThingWithComps gear, out bool isWeapon)
        {
            CompWeaponEnhancement wc = gear.TryGetComp<CompWeaponEnhancement>();
            if (wc != null)
            {
                isWeapon = true;
                return wc;
            }
            isWeapon = false;
            return gear.TryGetComp<CompApparelEnhancement>();
        }

        private static void SetLevelIfHigher(IEnchantable enh, int targetLevel)
        {
            int target = Mathf.Clamp(targetLevel, 0, 15);
            if (target <= enh.Level)
                return;
            if (enh is CompWeaponEnhancement wc)
                wc.SetLevelForLoot(target);
            else if (enh is CompApparelEnhancement ac)
                ac.SetLevelForLoot(target);
        }

        private static PlayerRewardBand GetRewardBand(int rewardBand)
        {
            List<PlayerRewardBand> list = Config?.rewardBands;
            if (list == null || list.Count == 0)
                return null;
            return list[Mathf.Clamp(rewardBand - 1, 0, list.Count - 1)];
        }

        private static string PolicyOf(ModuleExtension ext)
        {
            return string.IsNullOrEmpty(ext.enemyPolicy) ? "Normal" : ext.enemyPolicy;
        }

        private static bool CategoryAllowed(string category, List<string> allowed)
        {
            if (allowed == null || allowed.Count == 0)
                return category == "Offense";
            return allowed.Contains(category);
        }

        private static HashSet<string> BuildConflictSet(IEnchantable enh)
        {
            HashSet<string> set = new HashSet<string>();
            if (enh?.Enchants == null)
                return set;
            for (int i = 0; i < enh.Enchants.Count; i++)
            {
                string group = enh.Enchants[i]?.GetModExtension<ModuleExtension>()?.conflictGroup;
                if (!string.IsNullOrEmpty(group))
                    set.Add(group);
            }
            return set;
        }

        private static List<ThingDef> BuildPool(IEnchantable enh, ThingDef gearDef, bool isWeapon,
            System.Func<ModuleExtension, bool> predicate)
        {
            List<ThingDef> source = GetAllEnchantModules(isWeapon ? "WeaponEnchant" : "ApparelEnchant", false);
            List<ThingDef> pool = new List<ThingDef>();
            HashSet<string> conflicts = BuildConflictSet(enh);
            for (int i = 0; i < source.Count; i++)
            {
                ThingDef def = source[i];
                ModuleExtension ext = def.GetModExtension<ModuleExtension>();
                if (ext == null || !predicate(ext))
                    continue;
                if (enh.Enchants != null && enh.Enchants.Contains(def))
                    continue;
                if (!string.IsNullOrEmpty(ext.conflictGroup) && conflicts.Contains(ext.conflictGroup))
                    continue;
                if (!WeaponTypeMatches(ext, gearDef, isWeapon))
                    continue;
                pool.Add(def);
            }
            return pool;
        }

        private static bool WeaponTypeMatches(ModuleExtension ext, ThingDef gearDef, bool isWeapon)
        {
            if (!isWeapon || gearDef == null)
                return true;
            string limit = string.IsNullOrEmpty(ext.weaponTypeLimit) ? "Any" : ext.weaponTypeLimit;
            if (limit == "MeleeOnly" && gearDef.IsRangedWeapon)
                return false;
            if (limit == "RangedOnly" && !gearDef.IsRangedWeapon)
                return false;
            // 扩容（连发加成）只进原生多连发武器的池，避免单发武器被自动掷成三连发
            if (HasEffectKey(ext, ModuleEffectKeys.WeaponBurstShots) && !GearHasNativeBurst(gearDef))
                return false;
            return true;
        }

        private static bool HasEffectKey(ModuleExtension ext, string key)
        {
            if (ext.effects == null)
                return false;
            for (int i = 0; i < ext.effects.Count; i++)
                if (ext.effects[i]?.key == key)
                    return true;
            return false;
        }

        private static bool GearHasNativeBurst(ThingDef gearDef)
        {
            List<VerbProperties> verbs = gearDef.Verbs;
            if (verbs != null)
            {
                for (int i = 0; i < verbs.Count; i++)
                    if (verbs[i] != null && verbs[i].burstShotCount > 1)
                        return true;
            }
            return false;
        }

        private static ThingDef WeightedPick(List<ThingDef> pool, IEnchantable enh, HashSet<string> conflicts,
            bool isPlayer, float grade0Factor)
        {
            if (pool == null || pool.Count == 0)
                return null;
            float total = 0f;
            for (int i = 0; i < pool.Count; i++)
                total += PickWeight(pool[i], isPlayer, grade0Factor);
            if (total <= 0f)
                return pool[0];
            float roll = Rand.Value * total;
            for (int i = 0; i < pool.Count; i++)
            {
                roll -= PickWeight(pool[i], isPlayer, grade0Factor);
                if (roll <= 0f)
                    return pool[i];
            }
            return pool[pool.Count - 1];
        }

        private static float PickWeight(ThingDef def, bool isPlayer, float grade0Factor)
        {
            ModuleExtension ext = def.GetModExtension<ModuleExtension>();
            if (ext == null)
                return 1f;
            float w = Mathf.Max(0.1f, ext.weight);
            if (ext.hazard)
                w *= 0.5f;
            if (isPlayer)
            {
                if (ext.lootGrade <= 0)
                    w *= grade0Factor;
                else if (ext.lootGrade >= 3)
                    w *= 0.6f;
            }
            return w;
        }

        private static int RollRarity(int rarityMin, int rarityMax, float sWeightFactor)
        {
            int min = Mathf.Clamp(Mathf.Min(rarityMin, rarityMax), 0, 8);
            int max = Mathf.Clamp(Mathf.Max(rarityMin, rarityMax), 0, 8);
            if (min == max)
                return min;
            float total = 0f;
            for (int r = min; r <= max; r++)
                total += r == 6 ? Mathf.Max(0.01f, sWeightFactor) : 1f;
            float roll = Rand.Value * total;
            for (int r = min; r <= max; r++)
            {
                roll -= r == 6 ? Mathf.Max(0.01f, sWeightFactor) : 1f;
                if (roll <= 0f)
                    return r;
            }
            return max;
        }

        private static List<ThingDef> GetAllEnchantModules(string slotKey, bool mergeBoth)
        {
            EnsureModuleLists();
            List<ThingDef> result = new List<ThingDef>();
            if (mergeBoth || slotKey == "WeaponEnchant")
                result.AddRange(cachedWeaponModules);
            if (mergeBoth || slotKey == "ApparelEnchant")
                result.AddRange(cachedApparelModules);
            return result;
        }

        private static void EnsureModuleLists()
        {
            if (cachedWeaponModules != null && cachedApparelModules != null)
                return;
            cachedWeaponModules = new List<ThingDef>();
            cachedApparelModules = new List<ThingDef>();
            List<ThingDef> allDefs = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < allDefs.Count; i++)
            {
                ThingDef def = allDefs[i];
                ModuleExtension ext = def.GetModExtension<ModuleExtension>();
                if (ext == null || def.GetCompProperties<CompProperties_EnchantModule>() == null)
                    continue;
                if (ext.slotKey == "WeaponEnchant")
                    cachedWeaponModules.Add(def);
                else if (ext.slotKey == "ApparelEnchant")
                    cachedApparelModules.Add(def);
            }
        }

        // ==================== 袭击者生成钩子（普通敌人池） ====================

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
                if (IsSpecialEliteUnit(pawn) || EliteAffixUtil.BossRankOf(pawn) >= 0)
                    return;
                int tierIndex;
                if (!TryRaiderTier(pawn, out tierIndex))
                    return;
                RollRaiderGear(weapon, tierIndex);
            }
        }

        [HarmonyPatch(typeof(PawnApparelGenerator), nameof(PawnApparelGenerator.GenerateStartingApparelFor))]
        public static class Patch_LootRollRaiderApparel
        {
            public static void Postfix(Pawn pawn)
            {
                if (!MMTSettings.LootRollEnabled || pawn?.apparel == null)
                    return;
                if (IsSpecialEliteUnit(pawn) || EliteAffixUtil.BossRankOf(pawn) >= 0)
                    return;
                int tierIndex;
                if (!TryRaiderTier(pawn, out tierIndex))
                    return;
                List<Apparel> worn = pawn.apparel.WornApparel;
                for (int i = 0; i < worn.Count; i++)
                    if (worn[i] != null)
                        RollRaiderGear(worn[i], tierIndex);
            }
        }
    }
}
