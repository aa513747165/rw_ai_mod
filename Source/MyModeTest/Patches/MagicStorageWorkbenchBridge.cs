using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace MyModeTest
{
    /// <summary>
    /// [DR] Magic Storage（packageId mjcg.magicstorage）工作台与自动化设备管道软兼容桥。
    /// 纯反射 + Harmony 手动挂接，不编译期引用 MagicStorage.dll；未安装时静默跳过。
    /// 节点组件由 MMT_Patch_MagicStorageWorkbench.xml 在 MayRequire 下追加到全部 MMT 配方工作台及自动化设备。
    /// 工作台直连语义：工作台成为 CompStorageNode，接上管道连到核心与仓储单元后：
    /// - 作为本图有效输出能力来源（HasOutputOn 放行本网络），复用原 MOD 的选料/预扣/送达/回滚计划；
    /// - 选料候选严格限定为工作台自身 CompStorageNode.Network 内的库存，不串用本图其它网络的仓储；
    /// - 每 60 tick 把工作台周边未保留、未禁用的配方产物经 StorageReception.Transfer 回收入所连网络。
    /// 自动化设备直连语义（CompAutoProcessor / 自动版 CompChunkDrill / Building_AutoFarm / CompLivestockMachine）：
    /// - 不介入配方 Bill（自动化设备无 Bill），燃料仓输入复用 MagicStorage.StorageFuelSupply.Deliver
    ///   从本网络补入 fuelFilter 允许的燃料（遵循设备"允许自动补充"开关与 autoRefuelPercent 阈值）；
    /// - 每 60 tick 把交互格周边属于本机可能产物的落地堆叠经 StorageReception.Transfer 回收入网，
    ///   仓满或过滤拒绝则留在地面；货架/料口/存储格上的物品不回收，防吸回造成往返循环。
    /// </summary>
    public static class MagicStorageWorkbenchBridge
    {
        private static bool tried;
        private static bool active;

        private static Type nodeCompType;
        private static Type mapCompType;
        private static Type networkType;
        private static Type receptionType;
        private static Type vanillaBillStorageType;
        private static Type fuelSupplyType;

        private static PropertyInfo nodeNetworkProp;
        private static PropertyInfo networkCanWorkProp;
        private static PropertyInfo networkCoreProp;
        private static PropertyInfo mapNodesProp;

        private static MethodInfo networkContainsMapMethod;
        private static MethodInfo networkHasOutputOnMethod;
        private static MethodInfo networkAvailableToWithdrawMethod;
        private static MethodInfo networkGetMatchingStacksMethod;
        private static MethodInfo allowsIngredientMethod;
        private static MethodInfo collectIngredientsMethod;
        private static MethodInfo receptionTransferMethod;
        private static MethodInfo mapEnsureCurrentMethod;
        private static MethodInfo mapTickMethod;
        private static MethodInfo mapNotifyFactionChangedMethod;
        private static MethodInfo setFactionMethod;
        private static MethodInfo deliverFuelMethod;

        private static HashSet<ThingDef> autoMachineDefs;

        public static bool IsActive => active;

        public static void TryPatch(Harmony harmony)
        {
            if (harmony == null || tried)
                return;
            tried = true;
            try
            {
                if (!TryResolve())
                {
                    if (nodeCompType != null)
                        Log.Error("[myModeTest] 检测到 Magic Storage，但其网络接口签名不符，工作台管道兼容未启用。");
                    return;
                }

                harmony.Patch(networkHasOutputOnMethod, null,
                    new HarmonyMethod(typeof(MagicStorageWorkbenchBridge), nameof(HasOutputOnPostfix)), null, null);
                harmony.Patch(collectIngredientsMethod,
                    new HarmonyMethod(typeof(MagicStorageWorkbenchBridge), nameof(CollectIngredientsPrefix)), null, null, null);
                harmony.Patch(mapTickMethod, null,
                    new HarmonyMethod(typeof(MagicStorageWorkbenchBridge), nameof(MapTickPostfix)), null, null);
                if (setFactionMethod != null && mapNotifyFactionChangedMethod != null)
                {
                    harmony.Patch(setFactionMethod, null,
                        new HarmonyMethod(typeof(MagicStorageWorkbenchBridge), nameof(SetFactionPostfix)), null, null);
                }
                active = true;
                Log.Message("[myModeTest] Magic Storage 工作台管道直连兼容已启用。");
            }
            catch (Exception ex)
            {
                active = false;
                Log.Error("[myModeTest] Magic Storage 工作台兼容补丁挂载失败: " + ex);
            }
        }

        private static bool TryResolve()
        {
            nodeCompType = AccessTools.TypeByName("MagicStorage.CompStorageNode");
            mapCompType = AccessTools.TypeByName("MagicStorage.MapComponent_StorageNetworks");
            networkType = AccessTools.TypeByName("MagicStorage.StorageNetwork");
            receptionType = AccessTools.TypeByName("MagicStorage.StorageReception");
            vanillaBillStorageType = AccessTools.TypeByName("MagicStorage.VanillaBillStorage");
            fuelSupplyType = AccessTools.TypeByName("MagicStorage.StorageFuelSupply");
            if (nodeCompType == null || mapCompType == null || networkType == null
                || receptionType == null || vanillaBillStorageType == null || fuelSupplyType == null)
                return false;

            nodeNetworkProp = AccessTools.Property(nodeCompType, "Network");
            networkCanWorkProp = AccessTools.Property(networkType, "CanWork");
            networkCoreProp = AccessTools.Property(networkType, "Core");
            mapNodesProp = AccessTools.Property(mapCompType, "Nodes");
            networkContainsMapMethod = AccessTools.Method(networkType, "ContainsMap", new[] { typeof(Map) });
            networkHasOutputOnMethod = AccessTools.Method(networkType, "HasOutputOn", new[] { typeof(Map) });
            networkAvailableToWithdrawMethod = AccessTools.Method(networkType, "AvailableToWithdraw", new[] { typeof(Thing), typeof(object) });
            networkGetMatchingStacksMethod = AccessTools.Method(networkType, "GetMatchingStacks", new[] { typeof(Predicate<ThingDef>), typeof(List<Thing>) });
            allowsIngredientMethod = AccessTools.Method(vanillaBillStorageType, "AllowsIngredient", new[] { typeof(Bill), typeof(Thing) });
            collectIngredientsMethod = AccessTools.Method(vanillaBillStorageType, "CollectIngredients", new[] { typeof(Bill), typeof(Pawn), typeof(Thing) });
            receptionTransferMethod = AccessTools.Method(receptionType, "Transfer", new[] { networkType, typeof(Thing), typeof(Map), typeof(IntVec3) });
            mapEnsureCurrentMethod = AccessTools.Method(mapCompType, "EnsureCurrent", Type.EmptyTypes);
            mapTickMethod = AccessTools.Method(mapCompType, "MapComponentTick", Type.EmptyTypes);
            mapNotifyFactionChangedMethod = AccessTools.Method(mapCompType, "NotifyFactionChanged", new[] { typeof(Thing) });
            setFactionMethod = AccessTools.Method(typeof(Building), nameof(Building.SetFaction));
            deliverFuelMethod = AccessTools.Method(fuelSupplyType, "Deliver", new[]
            {
                typeof(Building), networkType, typeof(CompRefuelable), typeof(IEnumerable<ThingDef>), typeof(bool)
            });

            return nodeNetworkProp != null && networkCanWorkProp != null && networkCoreProp != null
                && mapNodesProp != null && networkContainsMapMethod != null && networkHasOutputOnMethod != null
                && networkAvailableToWithdrawMethod != null && networkGetMatchingStacksMethod != null
                && allowsIngredientMethod != null && collectIngredientsMethod != null && receptionTransferMethod != null
                && mapEnsureCurrentMethod != null && mapTickMethod != null && deliverFuelMethod != null;
        }

        private static bool IsMmtWorkbench(Thing thing)
        {
            return thing is Building_WorkTable && thing.def != null && thing.def.defName != null
                && thing.def.defName.StartsWith("MMT_", StringComparison.Ordinal);
        }

        /// <summary>自动化设备判定（与 MMT_Patch_MagicStorageWorkbench.xml 的 XPath 条件严格一致）。</summary>
        private static bool IsAutoMachineDef(ThingDef def)
        {
            if (def == null || def.defName == null
                || !def.defName.StartsWith("MMT_", StringComparison.Ordinal) || def.thingClass == null)
                return false;
            if (def.thingClass != typeof(Building_AutoFarm) && def.thingClass != typeof(Building_LivestockMachine)
                && !typeof(Building).IsAssignableFrom(def.thingClass))
                return false;
            if (def.thingClass == typeof(Building_AutoFarm) || def.thingClass == typeof(Building_LivestockMachine))
                return true;
            if (def.comps == null)
                return false;
            for (int i = 0; i < def.comps.Count; i++)
            {
                CompProperties cp = def.comps[i];
                if (cp is CompProperties_AutoProcessor)
                    return true;
                CompProperties_ChunkDrill drill = cp as CompProperties_ChunkDrill;
                if (drill != null && drill.autoDrill)
                    return true;
            }
            return false;
        }

        private static bool IsMmtAutoMachine(Thing thing)
        {
            Building b = thing as Building;
            if (b == null || b.def == null)
                return false;
            if (autoMachineDefs == null)
            {
                autoMachineDefs = new HashSet<ThingDef>();
                foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
                    if (IsAutoMachineDef(def))
                        autoMachineDefs.Add(def);
            }
            return autoMachineDefs.Contains(b.def);
        }

        private static bool IsMmtBridgeTarget(Thing thing)
        {
            return IsMmtWorkbench(thing) || IsMmtAutoMachine(thing);
        }

        private static ThingComp FindNodeComp(Thing thing)
        {
            ThingWithComps twc = thing as ThingWithComps;
            if (twc == null || nodeCompType == null)
                return null;
            List<ThingComp> comps = twc.AllComps;
            if (comps == null)
                return null;
            for (int i = 0; i < comps.Count; i++)
            {
                if (comps[i] != null && nodeCompType.IsInstanceOfType(comps[i]))
                    return comps[i];
            }
            return null;
        }

        private static bool IsNetworkWorking(object network)
        {
            return network != null && networkCanWorkProp.GetValue(network) is bool canWork && canWork;
        }

        private static bool IsNetworkReadyFor(object network, Map map, Faction faction)
        {
            if (!IsNetworkWorking(network) || map == null || faction == null)
                return false;
            if (!(networkContainsMapMethod.Invoke(network, new object[] { map }) is bool contains) || !contains)
                return false;
            if (!(networkCoreProp.GetValue(network) is Thing core) || !core.Spawned || core.Destroyed || core.Faction != faction)
                return false;
            return true;
        }

        private static void HasOutputOnPostfix(object __instance, Map map, ref bool __result)
        {
            if (__result || __instance == null || map == null)
                return;
            try
            {
                if (!IsNetworkWorking(__instance))
                    return;
                MapComponent mapComp = map.GetComponent(mapCompType);
                if (mapComp == null)
                    return;
                mapEnsureCurrentMethod.Invoke(mapComp, null);
                if (!(mapNodesProp.GetValue(mapComp) is IEnumerable nodes))
                    return;
                foreach (object nodeObj in nodes)
                {
                    ThingComp nodeComp = nodeObj as ThingComp;
                    Building_WorkTable bench = nodeComp != null ? nodeComp.parent as Building_WorkTable : null;
                    if (bench == null || !IsMmtWorkbench(bench) || !bench.Spawned || bench.Destroyed
                        || bench.Faction != Faction.OfPlayer)
                        continue;
                    if (ReferenceEquals(nodeNetworkProp.GetValue(nodeComp), __instance))
                    {
                        __result = true;
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[myModeTest] Magic Storage 工作台供料端口判定异常: " + ex, 77120101);
            }
        }

        private static bool CollectIngredientsPrefix(Bill bill, Pawn pawn, Thing giver, ref List<Thing> __result)
        {
            if (!IsMmtWorkbench(giver))
                return true;
            List<Thing> result = new List<Thing>();
            __result = result;
            try
            {
                if (bill == null || pawn == null || pawn.Faction != Faction.OfPlayer || !pawn.Spawned
                    || !giver.Spawned || giver.Destroyed || pawn.Map != giver.Map || giver.Faction != pawn.Faction)
                    return false;
                ThingComp nodeComp = FindNodeComp(giver);
                if (nodeComp == null)
                    return false;
                Map map = giver.Map;
                MapComponent mapComp = map.GetComponent(mapCompType);
                if (mapComp == null)
                    return false;
                mapEnsureCurrentMethod.Invoke(mapComp, null);
                object network = nodeNetworkProp.GetValue(nodeComp);
                if (!IsNetworkReadyFor(network, map, giver.Faction))
                    return false;

                List<Thing> stacks = new List<Thing>();
                networkGetMatchingStacksMethod.Invoke(network, new object[]
                {
                    new Predicate<ThingDef>(bill.IsFixedOrAllowedIngredient), stacks
                });
                for (int i = 0; i < stacks.Count; i++)
                {
                    Thing item = stacks[i];
                    if (item == null || item.Destroyed || item.Spawned || item.stackCount <= 0)
                        continue;
                    Thing unitThing = item.holdingOwner != null ? item.holdingOwner.Owner as Thing : null;
                    if (unitThing == null || !unitThing.Spawned || unitThing.Map != map || unitThing.Faction != pawn.Faction)
                        continue;
                    ThingComp unitNode = FindNodeComp(unitThing);
                    if (unitNode == null || !ReferenceEquals(nodeNetworkProp.GetValue(unitNode), network))
                        continue;
                    if (GridsUtility.Fogged(unitThing.Position, map))
                        continue;
                    if (ForbidUtility.IsForbidden(item, pawn.Faction) || ForbidUtility.IsForbidden(unitThing, pawn.Faction))
                        continue;
                    if (!(networkAvailableToWithdrawMethod.Invoke(network, new object[] { item, null }) is int available)
                        || available != item.stackCount)
                        continue;
                    if (!ReservationUtility.CanReserve(pawn, new LocalTargetInfo(item), 1, -1, null, false))
                        continue;
                    if (!(allowsIngredientMethod.Invoke(null, new object[] { bill, item }) is bool allowed) || !allowed)
                        continue;
                    result.Add(item);
                }
            }
            catch (Exception ex)
            {
                __result = new List<Thing>();
                Log.ErrorOnce("[myModeTest] Magic Storage 工作台选料异常: " + ex, 77120102);
            }
            return false;
        }

        private static void MapTickPostfix(object __instance)
        {
            MapComponent mapCompSelf = __instance as MapComponent;
            Map map = mapCompSelf != null ? mapCompSelf.map : null;
            if (map == null || Find.TickManager == null || Find.TickManager.TicksGame % 60 != 0)
                return;
            try
            {
                CollectOutputsOnMap(map);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[myModeTest] Magic Storage 工作台产物回收异常: " + ex, 77120103);
            }
        }

        private static void CollectOutputsOnMap(Map map)
        {
            MapComponent mapComp = map.GetComponent(mapCompType);
            if (mapComp == null)
                return;
            mapEnsureCurrentMethod.Invoke(mapComp, null);
            if (!(mapNodesProp.GetValue(mapComp) is IEnumerable nodes))
                return;

            HashSet<Thing> protectedItems = null;
            foreach (object nodeObj in nodes)
            {
                ThingComp nodeComp = nodeObj as ThingComp;
                Building_WorkTable bench = nodeComp != null ? nodeComp.parent as Building_WorkTable : null;
                if (bench == null || !IsMmtWorkbench(bench) || !bench.Spawned || bench.Destroyed
                    || bench.Faction != Faction.OfPlayer)
                    continue;
                try
                {
                    object network = nodeNetworkProp.GetValue(nodeComp);
                    if (!IsNetworkReadyFor(network, map, bench.Faction))
                        continue;
                    protectedItems = protectedItems ?? CollectProtectedItems(map);
                    CollectOutputsForBench(bench, network, protectedItems);
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[myModeTest] Magic Storage 工作台单台回收异常: " + ex, 77120104);
                }
            }

            // 自动化设备：从本网络补燃料仓，并回收交互格周边的落地产物
            foreach (object nodeObj in nodes)
            {
                ThingComp nodeComp = nodeObj as ThingComp;
                Building building = nodeComp != null ? nodeComp.parent as Building : null;
                if (building == null || !IsMmtAutoMachine(building) || !building.Spawned || building.Destroyed
                    || building.Faction != Faction.OfPlayer)
                    continue;
                try
                {
                    object network = nodeNetworkProp.GetValue(nodeComp);
                    if (!IsNetworkReadyFor(network, map, building.Faction))
                        continue;
                    protectedItems = protectedItems ?? CollectProtectedItems(map);
                    SupplyAutoMachineFuel(building, network);
                    CollectOutputsForAutoMachine(building, network, protectedItems);
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[myModeTest] Magic Storage 自动化设备单台处理异常: " + ex, 77120106);
                }
            }
        }

        /// <summary>从设备所属网络给 CompRefuelable 燃料仓补料：先查网络内实际匹配燃料过滤器的堆叠 def
        /// （覆盖类别过滤如 PlantFoodRaw），再交给 MagicStorage.StorageFuelSupply.Deliver 原生事务补满。
        /// immediate=false 遵循"允许自动补充"开关与 autoRefuelPercent 阈值。</summary>
        private static void SupplyAutoMachineFuel(Building building, object network)
        {
            CompRefuelable fuel = building.GetComp<CompRefuelable>();
            if (fuel == null || fuel.Props == null || fuel.Props.fuelFilter == null || deliverFuelMethod == null)
                return;
            ThingFilter filter = fuel.Props.fuelFilter;
            List<Thing> stacks = new List<Thing>();
            networkGetMatchingStacksMethod.Invoke(network, new object[]
            {
                new Predicate<ThingDef>(def => def != null && filter.Allows(def)), stacks
            });
            if (stacks.Count == 0)
                return;
            List<ThingDef> fuelTypes = new List<ThingDef>();
            HashSet<ThingDef> seen = new HashSet<ThingDef>();
            for (int i = 0; i < stacks.Count; i++)
            {
                ThingDef def = stacks[i] != null ? stacks[i].def : null;
                if (def != null && filter.Allows(def) && seen.Add(def))
                    fuelTypes.Add(def);
            }
            if (fuelTypes.Count == 0)
                return;
            deliverFuelMethod.Invoke(null, new object[] { building, network, fuel, fuelTypes, false });
        }

        private static void CollectOutputsForAutoMachine(Building building, object network, HashSet<Thing> protectedItems)
        {
            HashSet<ThingDef> productDefs = new HashSet<ThingDef>();
            CompAutoProcessor processor = building.GetComp<CompAutoProcessor>();
            if (processor != null)
                processor.CollectPossibleOutputs(productDefs);
            CompChunkDrill drill = building.GetComp<CompChunkDrill>();
            if (drill != null && drill.Props != null && drill.Props.autoDrill && drill.Props.productDef != null)
                productDefs.Add(drill.Props.productDef);
            Building_AutoFarm farm = building as Building_AutoFarm;
            if (farm != null && farm.CurrentHarvestedThingDef != null)
                productDefs.Add(farm.CurrentHarvestedThingDef);
            CompLivestockMachine livestock = building.GetComp<CompLivestockMachine>();
            if (livestock != null)
                livestock.CollectPossibleOutputs(productDefs);
            if (productDefs.Count == 0)
                return;

            Map map = building.Map;
            CellRect area = GenAdj.OccupiedRect(building).ExpandedBy(3);
            List<Thing> candidates = new List<Thing>();
            foreach (IntVec3 cell in area)
            {
                if (cell.y != building.Position.y || !GenGrid.InBounds(cell, map))
                    continue;
                List<Thing> things = cell.GetThingList(map);
                // 货架/料口/存储单元格上的物品不碰（这些格子的物品 Spawned 且能被 IsReserved 过滤漏掉，防往返抽料）
                bool onSlotGroup = false;
                for (int i = 0; i < things.Count; i++)
                {
                    if (things[i] is ISlotGroupParent)
                    {
                        onSlotGroup = true;
                        break;
                    }
                }
                if (onSlotGroup)
                    continue;
                for (int i = 0; i < things.Count; i++)
                {
                    Thing item = things[i];
                    if (item == null || !productDefs.Contains(item.def))
                        continue;
                    if (!item.Spawned || item.Map != map || item.Destroyed || protectedItems.Contains(item))
                        continue;
                    if (ForbidUtility.IsForbidden(item, building.Faction))
                        continue;
                    if (map.reservationManager.IsReservedByAnyoneOf(item, building.Faction))
                        continue;
                    candidates.Add(item);
                }
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                Thing item = candidates[i];
                if (!item.Spawned || item.Map != map || item.Destroyed)
                    continue;
                if (map.reservationManager.IsReservedByAnyoneOf(item, building.Faction))
                    continue;
                receptionTransferMethod.Invoke(null, new object[] { network, item, map, item.Position });
            }
        }

        private static HashSet<Thing> CollectProtectedItems(Map map)
        {
            HashSet<Thing> set = new HashSet<Thing>();
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                Job job = pawn != null ? pawn.CurJob : null;
                if (job == null)
                    continue;
                AddProtected(set, job.targetB.Thing);
                if (job.targetQueueB != null)
                    foreach (LocalTargetInfo target in job.targetQueueB)
                        AddProtected(set, target.Thing);
                if (job.placedThings != null)
                    foreach (ThingCountClass placed in job.placedThings)
                        if (placed != null)
                            AddProtected(set, placed.thing);
            }
            return set;
        }

        private static void AddProtected(HashSet<Thing> set, Thing item)
        {
            if (item != null)
                set.Add(item);
        }

        private static void CollectOutputsForBench(Building_WorkTable bench, object network, HashSet<Thing> protectedItems)
        {
            BillStack bills = ((IBillGiver)bench).BillStack;
            if (bills == null)
                return;
            HashSet<ThingDef> productDefs = new HashSet<ThingDef>();
            foreach (Bill bill in bills)
            {
                RecipeDef recipe = bill != null ? bill.recipe : null;
                if (recipe == null || recipe.products == null)
                    continue;
                for (int i = 0; i < recipe.products.Count; i++)
                {
                    ThingDefCountClass product = recipe.products[i];
                    if (product != null && product.thingDef != null)
                        productDefs.Add(product.thingDef);
                }
            }
            if (productDefs.Count == 0)
                return;

            Map map = bench.Map;
            CellRect area = GenAdj.OccupiedRect(bench).ExpandedBy(3);
            List<Thing> candidates = new List<Thing>();
            foreach (IntVec3 cell in area)
            {
                if (cell.y != bench.Position.y || !GenGrid.InBounds(cell, map))
                    continue;
                List<Thing> things = cell.GetThingList(map);
                for (int i = 0; i < things.Count; i++)
                {
                    Thing item = things[i];
                    if (item == null || !productDefs.Contains(item.def))
                        continue;
                    if (!item.Spawned || item.Map != map || item.Destroyed || protectedItems.Contains(item))
                        continue;
                    if (ForbidUtility.IsForbidden(item, bench.Faction))
                        continue;
                    if (map.reservationManager.IsReservedByAnyoneOf(item, bench.Faction))
                        continue;
                    candidates.Add(item);
                }
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                Thing item = candidates[i];
                if (!item.Spawned || item.Map != map || item.Destroyed)
                    continue;
                if (map.reservationManager.IsReservedByAnyoneOf(item, bench.Faction))
                    continue;
                receptionTransferMethod.Invoke(null, new object[] { network, item, map, item.Position });
            }
        }

        private static void SetFactionPostfix(Building __instance)
        {
            if (__instance == null || !IsMmtBridgeTarget(__instance) || !__instance.Spawned || __instance.Map == null)
                return;
            try
            {
                if (mapNotifyFactionChangedMethod == null || FindNodeComp(__instance) == null)
                    return;
                MapComponent mapComp = __instance.Map.GetComponent(mapCompType);
                if (mapComp != null)
                    mapNotifyFactionChangedMethod.Invoke(mapComp, new object[] { __instance });
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[myModeTest] Magic Storage 工作台派系变更同步异常: " + ex, 77120105);
            }
        }
    }
}
