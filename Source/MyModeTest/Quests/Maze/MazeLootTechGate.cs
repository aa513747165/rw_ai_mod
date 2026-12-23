using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using IsekaiDungeons;
using IsekaiLeveling.MobRanking;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>单次配货批次复用的科技快照：避免在数千候选循环里反复扫描全部研究项目与配方反查表。</summary>
    public sealed class MazeLootTechContext
    {
        public bool enabled = true;
        public TechLevel cap = TechLevel.Industrial;
        public HashSet<ResearchProjectDef> finished = new HashSet<ResearchProjectDef>();

        public bool IsAllowed(ThingDef def)
        {
            return MazeLootTechGate.IsAllowed(def, this);
        }
    }

    /// <summary>
    /// 迷宫掉落科技水平门禁（docs/mmt-maze-loot-design.md §4.0）：
    /// 1. 科技等级：物品 techLevel（Undefined 视为基础科技可产）不超过当前科技上限 cap；
    /// 2. 研究前置：物品自身 researchPrerequisites 全部完成，且若该物品有配方产出，至少一条配方的 researchPrerequisites 全部完成
    ///    （同一配方内 AND、不同配方间 OR；解决 MMT/Mod 材料只把研究锁在配方上、物品本身不带研究前置的情况）；
    /// 3. 基础安全：category == Item、BaseMarketValue > 0、不 destroyOnDrop、非尸体、不在 lootItemBlacklist。
    /// 只被迷宫自产掉落与标记过的迷宫转盘宝箱调用，非迷宫地图与原 Mod 其它掉落不受影响。
    /// </summary>
    public static class MazeLootTechGate
    {
        private static Dictionary<ThingDef, List<ResearchProjectDef[]>> recipeUnlocks;
        private static bool recipeMapBuilt;

        public static TechLevel CurrentTechCap()
        {
            MMT_MazeTierDef cfg = MazeTier.Cfg;
            string ov = cfg.lootTechCapOverride;
            if (!string.IsNullOrWhiteSpace(ov) && !string.Equals(ov.Trim(), "Undefined", StringComparison.OrdinalIgnoreCase)
                && Enum.TryParse<TechLevel>(ov.Trim(), true, out TechLevel capOv))
                return capOv;

            TechLevel baseTech = Faction.OfPlayer?.def?.techLevel ?? TechLevel.Industrial;
            if (baseTech == TechLevel.Undefined || baseTech == TechLevel.Animal)
                baseTech = TechLevel.Industrial;

            TechLevel researchTech = TechLevel.Undefined;
            List<ResearchProjectDef> all = DefDatabase<ResearchProjectDef>.AllDefsListForReading;
            for (int i = 0; i < all.Count; i++)
            {
                ResearchProjectDef p = all[i];
                if (p != null && p.IsFinished && p.knowledgeCategory == null
                    && p.techLevel != TechLevel.Undefined && (int)p.techLevel > (int)researchTech)
                    researchTech = p.techLevel;
            }
            return (int)researchTech > (int)baseTech ? researchTech : baseTech;
        }

        public static MazeLootTechContext BeginContext()
        {
            MazeLootTechContext ctx = new MazeLootTechContext
            {
                enabled = MazeTier.Cfg.lootRespectTechLevel,
                cap = CurrentTechCap()
            };
            if (ctx.enabled)
            {
                List<ResearchProjectDef> all = DefDatabase<ResearchProjectDef>.AllDefsListForReading;
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null && all[i].IsFinished)
                        ctx.finished.Add(all[i]);
            }
            EnsureRecipeMap();
            return ctx;
        }

        public static bool IsAllowed(ThingDef def)
        {
            return IsAllowed(def, BeginContext());
        }

        public static bool IsAllowed(ThingDef def, MazeLootTechContext ctx)
        {
            if (def == null || def.category != ThingCategory.Item)
                return false;
            if (def.BaseMarketValue <= 0f || def.destroyOnDrop || def.IsCorpse)
                return false;
            List<string> blacklist = MazeTier.Cfg.lootItemBlacklist;
            if (blacklist != null && blacklist.Contains(def.defName))
                return false;

            if (ctx == null || !ctx.enabled)
                return true;

            if (def.techLevel != TechLevel.Undefined && (int)def.techLevel > (int)ctx.cap)
                return false;

            List<ResearchProjectDef> direct = def.researchPrerequisites;
            if (direct != null)
            {
                for (int i = 0; i < direct.Count; i++)
                    if (direct[i] != null && !ctx.finished.Contains(direct[i]))
                        return false;
            }

            if (recipeUnlocks != null && recipeUnlocks.TryGetValue(def, out List<ResearchProjectDef[]> recipes) && recipes.Count > 0)
            {
                bool anyRecipeAvailable = false;
                for (int i = 0; i < recipes.Count && !anyRecipeAvailable; i++)
                {
                    ResearchProjectDef[] arr = recipes[i];
                    bool recipeOk = true;
                    if (arr != null)
                    {
                        for (int j = 0; j < arr.Length; j++)
                        {
                            if (arr[j] != null && !ctx.finished.Contains(arr[j]))
                            {
                                recipeOk = false;
                                break;
                            }
                        }
                    }
                    if (recipeOk)
                        anyRecipeAvailable = true;
                }
                if (!anyRecipeAvailable)
                    return false;
            }

            return true;
        }

        private static void EnsureRecipeMap()
        {
            if (recipeMapBuilt)
                return;
            recipeMapBuilt = true;
            recipeUnlocks = new Dictionary<ThingDef, List<ResearchProjectDef[]>>();
            try
            {
                List<RecipeDef> recipes = DefDatabase<RecipeDef>.AllDefsListForReading;
                for (int i = 0; i < recipes.Count; i++)
                {
                    RecipeDef r = recipes[i];
                    if (r?.products == null || r.products.Count == 0)
                        continue;
                    List<ResearchProjectDef> raw = r.researchPrerequisites;
                    ResearchProjectDef[] arr = raw == null ? Array.Empty<ResearchProjectDef>() : raw.ToArray();
                    for (int p = 0; p < r.products.Count; p++)
                    {
                        ThingDef td = r.products[p]?.thingDef;
                        if (td == null)
                            continue;
                        if (!recipeUnlocks.TryGetValue(td, out List<ResearchProjectDef[]> list))
                        {
                            list = new List<ResearchProjectDef[]>();
                            recipeUnlocks[td] = list;
                        }
                        list.Add(arr);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[MMT] 迷宫掉落配方研究反查表构建异常（退化为仅查物品 techLevel 与直接研究前置）：" + ex.Message);
            }
        }
    }

    /// <summary>
    /// 迷宫跨 Mod/MMT 装备与材料候选池（含 MMT 自有资源，不受原 Mod lootFromOtherMods 家族白名单限制），
    /// 每次清层配货构建一份已过科技门禁的快照供装备/材料/高值材料多环节复用。
    /// </summary>
    public static class MazeLootItemPool
    {
        public sealed class GearCandidate
        {
            public ThingDef def;
            public ThingDef fixedStuff;
            public float weight;
        }

        public sealed class PoolSnapshot
        {
            public readonly List<GearCandidate> gear = new List<GearCandidate>();
            public readonly List<ThingDef> materials = new List<ThingDef>();
            public readonly List<ThingDef> highValueMaterials = new List<ThingDef>();
        }

        private static ThingCategoryDef catResourcesRaw;
        private static ThingCategoryDef catManufactured;
        private static List<ThingDef> materialBaseCache;
        private static List<ThingDef> apparelBaseCache;

        public static PoolSnapshot BuildSnapshot(MazeLootTechContext ctx, bool allowCrossMod)
        {
            PoolSnapshot snap = new PoolSnapshot();

            if (allowCrossMod)
            {
                foreach (ThingStuffPair pair in PawnWeaponGenerator.AllWeaponPairs)
                {
                    if (pair.thing == null || pair.Commonality <= 0f || !ctx.IsAllowed(pair.thing))
                        continue;
                    ThingDef stuff = pair.stuff;
                    if (stuff != null && !ctx.IsAllowed(stuff))
                        continue;
                    snap.gear.Add(new GearCandidate
                    {
                        def = pair.thing,
                        fixedStuff = stuff,
                        weight = Mathf.Max(0.05f, pair.Commonality)
                    });
                }

                EnsureApparelCache();
                for (int i = 0; i < apparelBaseCache.Count; i++)
                {
                    ThingDef d = apparelBaseCache[i];
                    if (ctx.IsAllowed(d))
                        snap.gear.Add(new GearCandidate
                        {
                            def = d,
                            fixedStuff = null,
                            weight = Mathf.Max(0.05f, d.generateCommonality)
                        });
                }

                EnsureMaterialCache();
                for (int i = 0; i < materialBaseCache.Count; i++)
                {
                    ThingDef d = materialBaseCache[i];
                    if (ctx.IsAllowed(d))
                        snap.materials.Add(d);
                }
            }

            List<ThingDef> highSorted = new List<ThingDef>(snap.materials);
            highSorted.Sort((a, b) => b.BaseMarketValue.CompareTo(a.BaseMarketValue));
            int topN = Mathf.Max(1, MazeTier.Cfg.lootHighValueMaterialTopN);
            for (int i = 0; i < highSorted.Count && i < topN; i++)
                snap.highValueMaterials.Add(highSorted[i]);

            return snap;
        }

        /// <summary>随机抽一件跨 Mod 武器/防具实体（带合规 stuff 与品质；若基础价远低于 target 预算且装备池深则后续强化再压）。</summary>
        public static ThingWithComps MakeGear(GearCandidate cand, MazeLootTechContext ctx, QualityCategory quality)
        {
            if (cand?.def == null)
                return null;
            ThingDef stuff = cand.fixedStuff;
            if (stuff == null && cand.def.MadeFromStuff)
                stuff = PickAllowedStuff(cand.def, ctx);
            if (cand.def.MadeFromStuff && stuff == null)
                return null;

            Thing thing = ThingMaker.MakeThing(cand.def, stuff);
            if (!(thing is ThingWithComps gear) || !ctx.IsAllowed(gear.def))
                return null;
            gear.TryGetComp<CompQuality>()?.SetQuality(quality, ArtGenerationContext.Colony);
            return gear;
        }

        public static ThingDef PickAllowedStuff(ThingDef def, MazeLootTechContext ctx)
        {
            if (def == null || !def.MadeFromStuff)
                return null;
            List<ThingDef> options = new List<ThingDef>();
            foreach (ThingDef s in GenStuff.AllowedStuffsFor(def, TechLevel.Undefined, false))
            {
                if (s != null && ctx.IsAllowed(s))
                    options.Add(s);
            }
            if (options.Count == 0)
                return null;
            return options.RandomElementByWeight(s => Mathf.Max(0.01f, s.stuffProps?.commonality ?? 1f));
        }

        public static QualityCategory QualityForLayerRank(MobRankTier rank)
        {
            int r = (int)rank;
            if (r <= 1) return Rand.Bool ? QualityCategory.Normal : QualityCategory.Good;
            if (r <= 3) return QualityCategory.Good;
            if (r <= 5) return QualityCategory.Excellent;
            return QualityCategory.Masterwork;
        }

        private static void EnsureApparelCache()
        {
            if (apparelBaseCache != null)
                return;
            apparelBaseCache = new List<ThingDef>();
            List<ThingDef> all = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < all.Count; i++)
            {
                ThingDef d = all[i];
                if (d == null || !d.IsApparel || d.destroyOnDrop || d.BaseMarketValue <= 0f)
                    continue;
                if (d.apparel == null || d.apparel.bodyPartGroups.NullOrEmpty())
                    continue;
                apparelBaseCache.Add(d);
            }
        }

        private static void EnsureMaterialCache()
        {
            if (materialBaseCache != null)
                return;
            EnsureCategoryRoots();
            materialBaseCache = new List<ThingDef>();
            List<ThingDef> all = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < all.Count; i++)
            {
                ThingDef d = all[i];
                if (!IsResourceMaterialShape(d))
                    continue;
                materialBaseCache.Add(d);
            }
        }

        private static bool IsResourceMaterialShape(ThingDef d)
        {
            if (d == null || d.category != ThingCategory.Item || d.IsWeapon || d.IsApparel)
                return false;
            if (d.stackLimit <= 0 || d.BaseMarketValue <= 0f || d.destroyOnDrop || d.IsCorpse)
                return false;
            Type cls = d.thingClass;
            if (cls != null && (typeof(MinifiedThing).IsAssignableFrom(cls)
                || typeof(Building).IsAssignableFrom(cls) || typeof(Corpse).IsAssignableFrom(cls)))
                return false;
            if (d.thingCategories == null || d.thingCategories.Count == 0)
                return false;
            if (catResourcesRaw == null && catManufactured == null)
                return false;
            for (int i = 0; i < d.thingCategories.Count; i++)
            {
                ThingCategoryDef c = d.thingCategories[i];
                int guard = 0;
                while (c != null && guard++ < 16)
                {
                    if (c == catResourcesRaw || c == catManufactured)
                        return true;
                    c = c.parent;
                }
            }
            return false;
        }

        private static void EnsureCategoryRoots()
        {
            if (catResourcesRaw == null)
                catResourcesRaw = DefDatabase<ThingCategoryDef>.GetNamedSilentFail("ResourcesRaw");
            if (catManufactured == null)
                catManufactured = DefDatabase<ThingCategoryDef>.GetNamedSilentFail("Manufactured");
        }
    }

    /// <summary>迷宫转盘宝箱科技门禁：重抽中奖槽 strip[42] 使界面显示与实际开奖物一致且科技合规，只作用于迷宫掉落/生成的箱。</summary>
    [HarmonyPatch(typeof(Window_TreasureReel), MethodType.Constructor, new[] { typeof(TreasureChest), typeof(Pawn) })]
    public static class Patch_Maze_TreasureReelTechGate
    {
        private static FieldInfo stripField;

        public static void Postfix(Window_TreasureReel __instance, TreasureChest chest)
        {
            try
            {
                if (__instance == null || chest == null)
                    return;
                Map chestMap = chest.MapHeld;
                bool onMazeMap = chestMap != null && (MMTMazeBridge.IsMazeMap(chestMap)
                    || (chestMap.Parent is MultiFloorMapParent mf && MMTMazeBridge.IsMazePlan(mf.Plan)));
                GameComponent_MazeProgress gc = GameComponent_MazeProgress.Current;
                bool consumedMarked = gc != null && gc.ConsumeMazeChestId(chest.thingIDNumber);
                if (!onMazeMap && !consumedMarked)
                    return;
                if (!MazeTier.Cfg.lootRespectTechLevel)
                    return;

                stripField ??= AccessTools.Field(typeof(Window_TreasureReel), "strip");
                if (stripField?.GetValue(__instance) is not List<TreasurePool.Entry> list || list.Count < 43)
                    return;

                MazeLootTechContext ctx = MazeLootTechGate.BeginContext();
                int tier = Mathf.Clamp(chest.Tier, 1, 4);
                for (int i = 0; i < 64; i++)
                {
                    TreasurePool.Entry entry = TreasurePool.RollEntry(tier);
                    if (entry.def != null && ctx.IsAllowed(entry.def))
                    {
                        list[42] = entry;
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[MMT] 迷宫转盘宝箱科技门禁重抽异常：" + ex.Message, 0x4D59_0002);
            }
        }
    }
}
