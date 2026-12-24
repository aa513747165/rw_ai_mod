using System.Collections.Generic;
using HarmonyLib;
using IsekaiLeveling;
using IsekaiLeveling.Forge;
using IsekaiLeveling.Patches;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// Isekai 精炼/符文 与 MMT 强化/附魔 合并桥（设计：docs/mmt-rpg-design.md §1）：
    /// 1. EnableForgeSystem 恒 false（mergeIsekaiForgeEnabled 开关控制）→ Isekai 全部精炼/符文 StatPart、
    ///    命中 proc、敌方生成掷点、市场价值补丁与两个窗口自动失效；保留 Isekai_Forge 建筑魔核蒸馏产魔力精华。
    /// 2. 模块新产出固定 F（可升稀至 A，S~SSS 仅 Boss 掉落）；Isekai 奖励装备改道玩家战利品掷点；
    ///    MMT Boss 死亡按 EDL 位阶概率掉对应稀有度模块成品（S~SSS 唯一来源）。
    /// 3. 旧档一次性迁移：refinementLevel×1.5 → MMT 0~15，17 符文去重映射为 MMT 模块词条，清空 Isekai 字段。
    /// </summary>
    public static class IsekaiForgeMerge
    {
        public static bool MergeEnabled
        {
            get { return MMTSettings.MergeIsekaiForgeEnabled; }
        }

        /// <summary>符文 RuneDef defName → 目标 MMT 模块 defName（Vampirism 走特殊分支按近远程选）。</summary>
        public static readonly Dictionary<string, string> RuneToModuleMap = new Dictionary<string, string>
        {
            { "Isekai_RuneDef_Fury", "MMT_WeaponModSwift" },
            { "Isekai_RuneDef_Precision", "MMT_WeaponModAccurate" },
            { "Isekai_RuneDef_Frost", "MMT_WeaponModFrost" },
            { "Isekai_RuneDef_Sharpness", "MMT_WeaponModPierce" },
            { "Isekai_RuneDef_Devastation", "MMT_WeaponModSharp" },
            { "Isekai_RuneDef_Thunder", "MMT_WeaponModThunder" },
            { "Isekai_RuneDef_Flame", "MMT_WeaponModFlame" },
            { "Isekai_RuneDef_Havoc", "MMT_WeaponModSplash" },
            { "Isekai_RuneDef_Evasion", "MMT_ApparelModEvasion" },
            { "Isekai_RuneDef_Resistance", "MMT_ApparelModAbsorb" },
            { "Isekai_RuneDef_Bulwark", "MMT_ApparelModAbsorb" },
            { "Isekai_RuneDef_Regeneration", "MMT_ApparelModRegen" },
            { "Isekai_RuneDef_Warding", "MMT_ApparelModGrit" },
            { "Isekai_RuneDef_Vitality", "MMT_ApparelModImmunity" },
            { "Isekai_RuneDef_Swiftness", "MMT_ApparelModSwift" },
            { "Isekai_RuneDef_Fortitude", "MMT_ApparelModDurability" },
        };

        public static string ResolveRuneModule(string runeDefName, bool isRangedWeapon)
        {
            if (runeDefName == "Isekai_RuneDef_Vampirism")
                return isRangedWeapon ? "MMT_WeaponModRangedLeech" : "MMT_WeaponModLifeLeech";
            string mapped;
            return runeDefName != null && RuneToModuleMap.TryGetValue(runeDefName, out mapped) ? mapped : null;
        }

        // ==================== Boss 附魔模块掉落（S~SSS 唯一来源） ====================

        private static readonly HashSet<int> droppedModuleBossIds = new HashSet<int>();
        private static readonly object dropLock = new object();

        public static void DropBossEnchantModule(Pawn victim, int rankOverride = -1,
            Map mapOverride = null, IntVec3 cellOverride = default)
        {
            if (!MergeEnabled || victim == null)
                return;
            Map map = mapOverride ?? victim.Map;
            IntVec3 cell = cellOverride.IsValid ? cellOverride : victim.PositionHeld;
            if (map == null || !cell.IsValid || !cell.InBounds(map))
                return;
            // 迷宫掉落走专门预算池，不在地面额外撒高稀有度模块
            if (MMTMazeBridge.IsMazeMap(map))
                return;
            int rank = rankOverride >= 0 ? rankOverride : EliteAffixUtil.BossRankOf(victim);
            if (rank < 0)
                return;
            rank = EnchantConfig.ClampRarity(rank);
            lock (dropLock)
            {
                if (!droppedModuleBossIds.Add(victim.thingIDNumber))
                    return;
            }
            if (!Rand.Chance(EnchantConfig.BossModuleDropChance(rank)))
                return;
            ThingDef modDef = LootRoll.RollModuleDropForBoss(rank);
            if (modDef == null)
                return;
            Thing module = ThingMaker.MakeThing(modDef);
            CompEnchantModule mc = module.TryGetComp<CompEnchantModule>();
            if (mc != null)
                mc.rarityIndex = rank;
            module.stackCount = 1;
            GenPlace.TryPlaceThing(module, cell, map, ThingPlaceMode.Near);
            Messages.Message("Boss 掉落附魔模块：" + module.LabelCap, new LookTargets(cell, map),
                MessageTypeDefOf.PositiveEvent, false);
        }

        // ==================== 旧档一次性迁移 ====================

        public static void MigrateLegacyForgeData()
        {
            if (!MergeEnabled || Find.Maps == null)
                return;
            int migratedItems = 0;
            int migratedRunes = 0;
            HashSet<Thing> visited = new HashSet<Thing>();
            foreach (Map map in Find.Maps)
            {
                if (map == null || map.listerThings == null)
                    continue;
                Queue<IThingHolder> holders = new Queue<IThingHolder>();
                List<Thing> all = map.listerThings.AllThings;
                for (int i = 0; i < all.Count; i++)
                    CollectHolders(all[i], holders, visited);
                if (map.mapPawns != null)
                {
                    foreach (Pawn p in map.mapPawns.AllPawns)
                    {
                        if (p == null)
                            continue;
                        CollectHolderItem(p.equipment?.Primary, holders, visited);
                        if (p.apparel?.WornApparel != null)
                        {
                            foreach (Apparel ap in p.apparel.WornApparel)
                                CollectHolderItem(ap, holders, visited);
                        }
                        if (p.inventory?.innerContainer != null)
                        {
                            foreach (Thing t in p.inventory.innerContainer)
                                CollectHolderItem(t, holders, visited);
                        }
                    }
                }
                foreach (Thing t in all)
                {
                    if (t is Corpse corpse)
                    {
                        ThingOwner held = corpse.GetDirectlyHeldThings();
                        if (held != null)
                        {
                            foreach (Thing inner in held)
                                CollectHolderItem(inner, holders, visited);
                        }
                    }
                }

                // 队列中剩余的 holder 依次展开（容器内装备）
                List<Thing> workList = new List<Thing>(visited);
                for (int i = 0; i < workList.Count; i++)
                    MigrateSingleItem(workList[i], ref migratedItems, ref migratedRunes);
                while (holders.Count > 0)
                {
                    IThingHolder holder = holders.Dequeue();
                    ThingOwner owner = holder.GetDirectlyHeldThings();
                    if (owner == null)
                        continue;
                    foreach (Thing child in owner)
                    {
                        if (child == null || !visited.Add(child))
                            continue;
                        MigrateSingleItem(child, ref migratedItems, ref migratedRunes);
                        CollectHolders(child, holders, visited);
                    }
                }
            }
            if (migratedItems > 0 || migratedRunes > 0)
            {
                Log.Message("[MMT] Isekai 精炼/符文旧档迁移完成：迁移装备 " + migratedItems
                    + " 件，转换符文词条 " + migratedRunes + " 条（魔力精华由锻炉魔核蒸馏持续产出，用于附魔升阶）。");
            }
        }

        private static void CollectHolders(Thing t, Queue<IThingHolder> holders, HashSet<Thing> visited)
        {
            if (t == null || !visited.Add(t))
                return;
            CollectHolderItem(t, holders, visited);
        }

        private static void CollectHolderItem(Thing t, Queue<IThingHolder> holders, HashSet<Thing> visited)
        {
            if (t == null)
                return;
            visited.Add(t);
            if (t is ThingWithComps twc)
            {
                List<ThingComp> comps = twc.AllComps;
                for (int i = 0; i < comps.Count; i++)
                {
                    if (comps[i] is IThingHolder ih)
                        holders.Enqueue(ih);
                }
            }
        }

        private static void MigrateSingleItem(Thing item, ref int migratedItems, ref int migratedRunes)
        {
            if (!(item is ThingWithComps twc) || item.Destroyed)
                return;
            CompForgeEnhancement fc = twc.TryGetComp<CompForgeEnhancement>();
            if (fc == null)
                return;
            bool hasRefine = fc.refinementLevel > 0;
            bool hasRunes = fc.appliedRuneDefNames != null && fc.appliedRuneDefNames.Count > 0;
            if (!hasRefine && !hasRunes)
                return;

            float frac = 1f;
            bool trackHp = item.def != null && item.def.useHitPoints && item.HitPoints > 0;
            if (trackHp)
                frac = Mathf.Clamp01(item.HitPoints / (float)EnhanceCondition.LiveMax(item));

            int mappedLevel = Mathf.Clamp(Mathf.RoundToInt(fc.refinementLevel * 1.5f), 0, 15);
            IEnchantable enh = null;
            CompWeaponEnhancement wc = twc.TryGetComp<CompWeaponEnhancement>();
            CompApparelEnhancement ac = twc.TryGetComp<CompApparelEnhancement>();
            if (wc != null)
            {
                if (wc.Level < mappedLevel)
                    wc.SetLevelForLoot(mappedLevel);
                enh = wc;
            }
            else if (ac != null)
            {
                if (ac.Level < mappedLevel)
                    ac.SetLevelForLoot(mappedLevel);
                enh = ac;
            }

            if (hasRunes)
            {
                int migratedRarity = EnchantConfig.MigratedRuneRarityIndex;
                for (int i = 0; i < fc.appliedRuneDefNames.Count; i++)
                {
                    string moduleDefName = ResolveRuneModule(fc.appliedRuneDefNames[i], item.def.IsRangedWeapon);
                    if (moduleDefName == null || enh == null)
                        continue;
                    ThingDef modDef = DefDatabase<ThingDef>.GetNamedSilentFail(moduleDefName);
                    if (modDef == null)
                        continue;
                    int tier = Mathf.Clamp(fc.GetRuneRank(i), 1, 5);
                    enh.AddMigratedEnchant(modDef, migratedRarity, tier);
                    migratedRunes++;
                }
            }

            fc.refinementLevel = 0;
            if (fc.appliedRuneDefNames != null)
                fc.appliedRuneDefNames.Clear();
            if (fc.appliedRuneRanks != null)
                fc.appliedRuneRanks.Clear();

            if (trackHp)
            {
                int max = EnhanceCondition.LiveMax(item);
                item.HitPoints = Mathf.Clamp(Mathf.RoundToInt(max * frac), 1, max);
            }
            migratedItems++;
        }
    }

    // ==================== Harmony 补丁 ====================

    [HarmonyPatch(typeof(IsekaiLevelingSettings), nameof(IsekaiLevelingSettings.EnableForgeSystem), MethodType.Getter)]
    public static class Patch_IsekaiMerge_EnableForgeGetter
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix(ref bool __result)
        {
            if (!IsekaiForgeMerge.MergeEnabled)
                return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(CompForgeEnhancement), nameof(CompForgeEnhancement.TransformLabel))]
    public static class Patch_IsekaiMerge_ForgeLabel
    {
        public static bool Prefix(string label, ref string __result)
        {
            if (!IsekaiForgeMerge.MergeEnabled)
                return true;
            __result = label;
            return false;
        }
    }

    [HarmonyPatch(typeof(CompForgeEnhancement), nameof(CompForgeEnhancement.CompInspectStringExtra))]
    public static class Patch_IsekaiMerge_ForgeInspect
    {
        public static bool Prefix(ref string __result)
        {
            if (!IsekaiForgeMerge.MergeEnabled)
                return true;
            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(CompForgeEnhancement), nameof(CompForgeEnhancement.SpecialDisplayStats))]
    public static class Patch_IsekaiMerge_ForgeDisplayStats
    {
        public static bool Prefix(ref IEnumerable<StatDrawEntry> __result)
        {
            if (!IsekaiForgeMerge.MergeEnabled)
                return true;
            __result = new List<StatDrawEntry>();
            return false;
        }
    }

    /// <summary>去掉 Isekai 锻炉/符文台的「打开窗口」gizmo（保留建筑本体与魔核蒸馏配方）。</summary>
    [HarmonyPatch(typeof(Patch_ForgeBuildingGizmos), nameof(Patch_ForgeBuildingGizmos.Postfix))]
    public static class Patch_IsekaiMerge_ForgeGizmos
    {
        [HarmonyPriority(Priority.Last)]
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result)
        {
            string forgeLabel = "Isekai_Gizmo_OpenForge".Translate();
            string runicLabel = "Isekai_Gizmo_OpenRunicStation".Translate();
            foreach (Gizmo g in __result)
            {
                if (IsekaiForgeMerge.MergeEnabled && g is Command_Action ca
                    && (ca.defaultLabel == forgeLabel || ca.defaultLabel == runicLabel))
                    continue;
                yield return g;
            }
        }
    }

    [HarmonyPatch(typeof(Patch_ForgeBuildingFloatMenu), nameof(Patch_ForgeBuildingFloatMenu.Postfix))]
    public static class Patch_IsekaiMerge_ForgeFloatMenu
    {
        [HarmonyPriority(Priority.Last)]
        public static IEnumerable<FloatMenuOption> Postfix(IEnumerable<FloatMenuOption> __result)
        {
            string forgeLabel = "Isekai_FloatMenu_OpenForge".Translate();
            string runicLabel = "Isekai_FloatMenu_OpenRunicStation".Translate();
            foreach (FloatMenuOption opt in __result)
            {
                if (IsekaiForgeMerge.MergeEnabled && (opt.Label == forgeLabel || opt.Label == runicLabel))
                    continue;
                yield return opt;
            }
        }
    }

    /// <summary>模块物品创建时默认固定 F 稀有度（玩家可在强化台升稀至 A；战利品随机稀有度由掉落代码显式 RollCraftRarity 写入）。</summary>
    [HarmonyPatch(typeof(ThingMaker), nameof(ThingMaker.MakeThing))]
    public static class Patch_IsekaiMerge_MakeThing
    {
        public static void Postfix(Thing __result)
        {
            if (__result == null)
                return;
            CompEnchantModule mc = __result.TryGetComp<CompEnchantModule>();
            if (mc != null)
                mc.rarityIndex = 0;
        }
    }

    /// <summary>Isekai 奖励装备生成（精英/世界 Boss/任务共 7 处调用）统一改道玩家奖励掷点 Band 1~5。</summary>
    [HarmonyPatch(typeof(ForgeItemGenerator), nameof(ForgeItemGenerator.TryApplyRandomEnhancement))]
    public static class Patch_IsekaiMerge_ForgeItemGenerator
    {
        public static bool Prefix(Thing item, int maxRefinement, int minRefinement)
        {
            if (!IsekaiForgeMerge.MergeEnabled)
                return true;
            if (item is ThingWithComps twc)
            {
                int band = Mathf.Clamp(Mathf.CeilToInt(Mathf.Clamp(maxRefinement, 1f, 10f) / 2f), 1, 5);
                LootRoll.RollPlayerReward(twc, band);
                IEnchantable enh = twc.TryGetComp<CompWeaponEnhancement>();
                if (enh == null)
                    enh = twc.TryGetComp<CompApparelEnhancement>();
                int floor = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp(minRefinement, 0, 10) * 1.5f), 0, 15);
                if (enh != null && enh.Level < floor)
                {
                    if (enh is CompWeaponEnhancement wc)
                        wc.SetLevelForLoot(floor);
                    else if (enh is CompApparelEnhancement ac)
                        ac.SetLevelForLoot(floor);
                }
                EnhanceCondition.FillToMax(item);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_IsekaiMerge_BossModuleDrop
    {
        [HarmonyPriority(Priority.Low)]
        public static void Postfix(Pawn __instance)
        {
            if (IsekaiForgeMerge.MergeEnabled && __instance != null)
                IsekaiForgeMerge.DropBossEnchantModule(__instance);
        }
    }

    [HarmonyPatch(typeof(Game), nameof(Game.FinalizeInit))]
    public static class Patch_IsekaiMerge_FinalizeInit
    {
        public static void Postfix()
        {
            IsekaiForgeMerge.MigrateLegacyForgeData();
        }
    }
}
