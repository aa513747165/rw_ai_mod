using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>
    /// 背包“卸货”统一跳过 MMT 锁物品：自动/手动 UnloadEverything、他人帮卸、穿梭机装货循环都读取 FirstUnloadableThing。
    /// 全部锁完时 HasAnyUnloadableThing 自然为 false，UnloadEverything 自动复位，不会像底层硬拦那样死循环。
    /// </summary>
    [HarmonyPatch(typeof(Pawn_InventoryTracker), "get_FirstUnloadableThing")]
    public static class ItemLock_FirstUnloadableThingPatch
    {
        public static bool Prefix(Pawn_InventoryTracker __instance, ref ThingCount __result)
        {
            if (!MMTItemLock.Enabled)
                return true;
            __result = default(ThingCount);
            ThingOwner inner = __instance?.innerContainer;
            Pawn pawn = __instance?.pawn;
            if (inner == null || pawn == null || inner.Count == 0)
                return false;

            List<ThingDefCount> itemsToKeep = new List<ThingDefCount>();
            DrugPolicy policy = pawn.drugs?.CurrentPolicy;
            if (policy != null)
            {
                for (int i = 0; i < policy.Count; i++)
                {
                    if (policy[i].takeToInventory > 0)
                        itemsToKeep.Add(new ThingDefCount(policy[i].drug, policy[i].takeToInventory));
                }
            }
            Pawn_InventoryStockTracker stock = pawn.inventoryStock;
            if (stock?.stockEntries != null && stock.stockEntries.Count > 0)
            {
                foreach (KeyValuePair<InventoryStockGroupDef, InventoryStockEntry> kv in stock.stockEntries)
                {
                    if (kv.Value != null)
                        itemsToKeep.Add(new ThingDefCount(kv.Value.thingDef, kv.Value.count));
                }
            }

            for (int i = 0; i < inner.Count; i++)
            {
                Thing item = inner[i];
                if (item == null || MMTItemLock.IsLocked(item))
                    continue;
                int keepIndex = -1;
                for (int j = 0; j < itemsToKeep.Count; j++)
                {
                    if (item.def == itemsToKeep[j].ThingDef)
                    {
                        keepIndex = j;
                        break;
                    }
                }
                if (pawn.IsColonist && item.def.IsNutritionGivingIngestible && !item.def.IsDrug
                    && JobGiver_PackFood.IsGoodPackableFoodFor(item, pawn, false))
                {
                    float nutrition = JobGiver_PackFood.GetInventoryPackableFoodNutrition(pawn);
                    float maxLevel = pawn.needs.food.MaxLevel;
                    if (nutrition - item.GetStatValue(StatDefOf.Nutrition) * item.stackCount <= maxLevel)
                    {
                        int k;
                        for (k = 0; nutrition - item.GetStatValue(StatDefOf.Nutrition) * k > maxLevel; k++)
                        {
                        }
                        if (item.stackCount - k > 0)
                        {
                            itemsToKeep.Add(new ThingDefCount(item.def, item.stackCount - k));
                            keepIndex = itemsToKeep.Count - 1;
                        }
                    }
                }
                if (keepIndex < 0)
                {
                    __result = new ThingCount(item, item.stackCount);
                    return false;
                }
                if (item.stackCount > itemsToKeep[keepIndex].Count)
                {
                    __result = new ThingCount(item, item.stackCount - itemsToKeep[keepIndex].Count);
                    return false;
                }
                itemsToKeep[keepIndex] = new ThingDefCount(item.def, itemsToKeep[keepIndex].Count - item.stackCount);
            }
            return false;
        }
    }

    internal static class ItemLockPatchUtil
    {
        public static bool IsLockedInGearContainer(ThingOwner owner, Thing item)
        {
            return MMTItemLock.IsLocked(item) && owner != null && MMTItemLock.IsGearContainerOwner(owner.Owner, out _);
        }

        public static bool CanWieldWeapon(Thing weapon, Pawn pawn)
        {
            if (weapon == null || pawn == null)
                return false;
            if (weapon.def.IsWeapon && pawn.WorkTagIsDisabled(WorkTags.Violent))
                return false;
            if (weapon.def.IsRangedWeapon && pawn.WorkTagIsDisabled(WorkTags.Shooting))
                return false;
            if (!pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
                return false;
            if (pawn.IsQuestLodger() && !EquipmentUtility.QuestLodgerCanEquip(weapon, pawn))
                return false;
            return EquipmentUtility.CanEquip(weapon, pawn, out _);
        }
    }

    /// <summary>底层放下拦截（带数量核心重载，覆盖全部 TryDrop 泛型/非泛型入口），拦截发生在 SplitOff 之前，不会拆出未锁小堆。</summary>
    [HarmonyPatch]
    public static class ItemLock_ThingOwnerTryDropCountPatch
    {
        public static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(ThingOwner), nameof(ThingOwner.TryDrop), new Type[]
            {
                typeof(Thing), typeof(IntVec3), typeof(Map), typeof(ThingPlaceMode), typeof(int),
                typeof(Thing).MakeByRefType(), typeof(Action<Thing, int>), typeof(Predicate<IntVec3>)
            });
        }

        public static bool Prepare() => TargetMethod() != null;

        public static bool Prefix(ThingOwner __instance, Thing thing, ref bool __result, out Thing resultingThing)
        {
            resultingThing = null;
            if (ItemLockPatchUtil.IsLockedInGearContainer(__instance, thing))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch]
    public static class ItemLock_ThingOwnerTryDropAllPatch
    {
        public static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(ThingOwner), nameof(ThingOwner.TryDrop), new Type[]
            {
                typeof(Thing), typeof(IntVec3), typeof(Map), typeof(ThingPlaceMode),
                typeof(Thing).MakeByRefType(), typeof(Action<Thing, int>), typeof(Predicate<IntVec3>), typeof(bool)
            });
        }

        public static bool Prepare() => TargetMethod() != null;

        public static bool Prefix(ThingOwner __instance, Thing thing, ref bool __result, out Thing lastResultingThing)
        {
            lastResultingThing = null;
            if (ItemLockPatchUtil.IsLockedInGearContainer(__instance, thing))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    /// <summary>底层跨容器转移拦截：阻止入仓/塞储物架/装进运输舱/转到他人背包/转入手持搬运，同小人的三个装备栏互转放行。</summary>
    [HarmonyPatch]
    public static class ItemLock_ThingOwnerTransferPatch
    {
        public static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(ThingOwner), nameof(ThingOwner.TryTransferToContainer), new Type[]
            {
                typeof(Thing), typeof(ThingOwner), typeof(int), typeof(Thing).MakeByRefType(), typeof(bool)
            });
        }

        public static bool Prepare() => TargetMethod() != null;

        public static bool Prefix(ThingOwner __instance, Thing item, ThingOwner otherContainer,
            ref int __result, out Thing resultingTransferredItem)
        {
            resultingTransferredItem = null;
            if (MMTItemLock.BlocksTransfer(__instance, item, otherContainer))
            {
                __result = 0;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch]
    public static class ItemLock_CarryStartBoolPatch
    {
        public static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Pawn_CarryTracker), nameof(Pawn_CarryTracker.TryStartCarry), new Type[] { typeof(Thing) });
        }

        public static bool Prepare() => TargetMethod() != null;

        public static bool Prefix(Thing item, ref bool __result)
        {
            if (MMTItemLock.IsLocked(item) && item.ParentHolder != null && MMTItemLock.IsGearContainerOwner(item.ParentHolder, out _))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch]
    public static class ItemLock_CarryStartCountPatch
    {
        public static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Pawn_CarryTracker), nameof(Pawn_CarryTracker.TryStartCarry), new Type[] { typeof(Thing), typeof(int), typeof(bool) });
        }

        public static bool Prepare() => TargetMethod() != null;

        public static bool Prefix(Thing item, ref int __result)
        {
            if (MMTItemLock.IsLocked(item) && item.ParentHolder != null && MMTItemLock.IsGearContainerOwner(item.ParentHolder, out _))
            {
                __result = 0;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.TryDropEquipment))]
    public static class ItemLock_EquipmentDropPatch
    {
        public static bool Prefix(ThingWithComps eq, ref bool __result, out ThingWithComps resultingEq)
        {
            resultingEq = null;
            if (MMTItemLock.IsLocked(eq))
            {
                resultingEq = null;
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.TryTransferEquipmentToContainer))]
    public static class ItemLock_EquipmentTransferPatch
    {
        public static bool Prefix(Pawn_EquipmentTracker __instance, ThingWithComps eq, ThingOwner container, ref bool __result)
        {
            if (MMTItemLock.IsLocked(eq)
                && (container == null || !MMTItemLock.IsSamePawnGearHolder(container.Owner, __instance.pawn)))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch]
    public static class ItemLock_EquipmentMakeRoomPatch
    {
        public static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.MakeRoomFor),
                new Type[] { typeof(ThingWithComps), typeof(ThingWithComps).MakeByRefType() });
        }

        public static bool Prepare() => TargetMethod() != null;

        public static bool Prefix(Pawn_EquipmentTracker __instance, ThingWithComps eq, out ThingWithComps dropped)
        {
            dropped = null;
            return !(eq != null && eq.def.equipmentType == EquipmentType.Primary
                && __instance.Primary != null && MMTItemLock.IsLocked(__instance.Primary));
        }
    }

    [HarmonyPatch(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.AddEquipment))]
    public static class ItemLock_EquipmentAddPatch
    {
        public static bool Prefix(Pawn_EquipmentTracker __instance, ThingWithComps newEq)
        {
            return !(newEq != null && newEq.def.equipmentType == EquipmentType.Primary
                && __instance.Primary != null && __instance.Primary != newEq
                && MMTItemLock.IsLocked(__instance.Primary));
        }
    }

    [HarmonyPatch(typeof(JobDriver_Equip), nameof(JobDriver_Equip.TryMakePreToilReservations))]
    public static class ItemLock_EquipJobReservePatch
    {
        public static bool Prefix(JobDriver_Equip __instance, ref bool __result)
        {
            ThingWithComps target = __instance.job?.targetA.Thing as ThingWithComps;
            Pawn pawn = __instance.pawn;
            if (target != null && pawn?.equipment != null && target.def.equipmentType == EquipmentType.Primary
                && pawn.equipment.Primary != null && pawn.equipment.Primary != target
                && MMTItemLock.IsLocked(pawn.equipment.Primary))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch]
    public static class ItemLock_ApparelDropPatch
    {
        public static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.TryDrop),
                new Type[] { typeof(Apparel), typeof(Apparel).MakeByRefType(), typeof(IntVec3), typeof(bool) });
        }

        public static bool Prepare() => TargetMethod() != null;

        public static bool Prefix(Apparel ap, ref bool __result, out Apparel resultingAp)
        {
            resultingAp = null;
            if (MMTItemLock.IsLocked(ap))
            {
                resultingAp = null;
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.TryMoveToInventory))]
    public static class ItemLock_ApparelMoveToInventoryPatch
    {
        public static bool Prefix(Apparel apparel, ref bool __result)
        {
            if (MMTItemLock.IsLocked(apparel))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.Wear))]
    public static class ItemLock_ApparelWearPatch
    {
        public static bool Prefix(Pawn_ApparelTracker __instance, Apparel newApparel)
        {
            return !MMTItemLock.WouldReplaceLockedApparel(__instance, newApparel);
        }
    }

    [HarmonyPatch(typeof(JobDriver_Wear), nameof(JobDriver_Wear.TryMakePreToilReservations))]
    public static class ItemLock_WearJobReservePatch
    {
        public static bool Prefix(JobDriver_Wear __instance, ref bool __result)
        {
            if (MMTItemLock.WouldReplaceLockedApparel(__instance.pawn?.apparel, __instance.job?.targetA.Thing as Apparel))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(JobDriver_ForceTargetWear), nameof(JobDriver_ForceTargetWear.TryMakePreToilReservations))]
    public static class ItemLock_ForceWearJobReservePatch
    {
        public static bool Prefix(JobDriver_ForceTargetWear __instance, ref bool __result)
        {
            Pawn targetPawn = __instance.job?.targetA.Thing as Pawn;
            Apparel ap = __instance.job?.targetB.Thing as Apparel;
            if (MMTItemLock.WouldReplaceLockedApparel(targetPawn?.apparel, ap))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    /// <summary>衣架空架换装直接操作 Remove/AddEquipment，绕过 TryDrop；此处按 MMT 锁重算可换装集合再执行原版等价搬运。</summary>
    [HarmonyPatch(typeof(JobDriver_UseOutfitStand), "DoTransfer")]
    public static class ItemLock_UseOutfitStandPatch
    {
        private static readonly FieldInfo WornField = AccessTools.Field(typeof(JobDriver_UseOutfitStand), "wornApparelToTransferToStand");
        private static readonly FieldInfo PawnField = AccessTools.Field(typeof(JobDriver_UseOutfitStand), "standApparelToTransferToPawn");

        public static bool Prefix(JobDriver_UseOutfitStand __instance)
        {
            if (!MMTItemLock.Enabled)
                return true;
            Pawn pawn = __instance.pawn;
            Building_OutfitStand stand = __instance.job?.targetA.Thing as Building_OutfitStand;
            if (pawn == null || stand == null)
                return false;

            HashSet<Apparel> toStand = WornField?.GetValue(__instance) as HashSet<Apparel> ?? new HashSet<Apparel>();
            HashSet<Apparel> toPawn = PawnField?.GetValue(__instance) as HashSet<Apparel> ?? new HashSet<Apparel>();
            toStand.RemoveWhere(ap => ap == null || MMTItemLock.IsLocked(ap));
            toPawn.RemoveWhere(ap => ap == null || MMTItemLock.WouldReplaceLockedApparel(pawn.apparel, ap));

            foreach (Apparel ap in toStand)
            {
                if (pawn.apparel.WornApparel.Contains(ap))
                    pawn.apparel.Remove(ap);
            }
            foreach (Apparel ap in toPawn)
            {
                if (!stand.RemoveApparel(ap))
                    continue;
                pawn.apparel.Wear(ap);
                pawn.outfits?.forcedHandler?.SetForced(ap, forced: true);
            }
            foreach (Apparel ap in toStand)
            {
                if (!pawn.apparel.WornApparel.Contains(ap))
                    stand.AddApparel(ap);
            }

            ThingWithComps heldWeapon = stand.HeldWeapon;
            bool primaryLocked = pawn.equipment?.Primary != null && MMTItemLock.IsLocked(pawn.equipment.Primary);
            if (heldWeapon != null && !primaryLocked && ItemLockPatchUtil.CanWieldWeapon(heldWeapon, pawn)
                && stand.RemoveHeldWeapon(heldWeapon))
            {
                pawn.equipment.MakeRoomFor(heldWeapon, out ThingWithComps dropped);
                pawn.equipment.AddEquipment(heldWeapon);
                if (dropped != null)
                {
                    dropped.DeSpawn();
                    stand.TryAddHeldWeapon(dropped);
                }
            }
            return false;
        }
    }

    /// <summary>远行队剥夺会把背包外防具/武器直接移交给其他队员；跳过 MMT 锁物品，且先找接收人再移除防丢件。</summary>
    [HarmonyPatch(typeof(CaravanInventoryUtility), nameof(CaravanInventoryUtility.MoveAllApparelToSomeonesInventory))]
    public static class ItemLock_MoveAllApparelPatch
    {
        public static bool Prefix(Pawn moveFrom, List<Pawn> candidates, bool moveLocked)
        {
            if (!MMTItemLock.Enabled)
                return true;
            if (moveFrom?.apparel == null)
                return false;
            List<Apparel> tmp = new List<Apparel>();
            List<Apparel> worn = moveFrom.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                if ((moveLocked || !moveFrom.apparel.IsLocked(worn[i])) && !MMTItemLock.IsLocked(worn[i]))
                    tmp.Add(worn[i]);
            }
            for (int i = 0; i < tmp.Count; i++)
            {
                Apparel ap = tmp[i];
                if (!moveFrom.apparel.WornApparel.Contains(ap))
                    continue;
                Pawn target = CaravanInventoryUtility.FindPawnToMoveInventoryTo(ap, candidates, null, moveFrom);
                if (target?.inventory?.innerContainer == null)
                    continue;
                moveFrom.apparel.GetDirectlyHeldThings().TryTransferToContainer(
                    ap, target.inventory.innerContainer, ap.stackCount, out _, false);
            }
            tmp.Clear();
            return false;
        }
    }

    [HarmonyPatch(typeof(CaravanInventoryUtility), nameof(CaravanInventoryUtility.MoveAllEquipmentToSomeonesInventory))]
    public static class ItemLock_MoveAllEquipmentPatch
    {
        public static bool Prefix(Pawn moveFrom, List<Pawn> candidates)
        {
            if (!MMTItemLock.Enabled)
                return true;
            if (moveFrom?.equipment == null)
                return false;
            List<ThingWithComps> copy = new List<ThingWithComps>(moveFrom.equipment.AllEquipmentListForReading);
            for (int i = 0; i < copy.Count; i++)
            {
                ThingWithComps eq = copy[i];
                if (eq == null || MMTItemLock.IsLocked(eq) || !moveFrom.equipment.Contains(eq))
                    continue;
                Pawn target = CaravanInventoryUtility.FindPawnToMoveInventoryTo(eq, candidates, null, moveFrom);
                if (target?.inventory?.innerContainer == null)
                    continue;
                moveFrom.equipment.TryTransferEquipmentToContainer(eq, target.inventory.innerContainer);
            }
            copy.Clear();
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.AnythingToStrip))]
    public static class ItemLock_AnythingToStripPatch
    {
        public static void Postfix(Pawn __instance, ref bool __result)
        {
            if (__result && MMTItemLock.Enabled && !MMTItemLock.HasAnyUnlockedStripTarget(__instance))
                __result = false;
        }
    }

    /// <summary>SplitOff 直提路径（穿梭舱/空投舱/远行队拆分货物列表加载）：上锁项不参与拆分装货。</summary>
    [HarmonyPatch]
    public static class ItemLock_TransferableTransferPatch
    {
        public static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(TransferableUtility), nameof(TransferableUtility.Transfer),
                new Type[] { typeof(List<Thing>), typeof(int), typeof(Action<Thing, IThingHolder>) });
        }

        public static bool Prepare() => TargetMethod() != null;

        public static bool Prefix(List<Thing> things, int count, Action<Thing, IThingHolder> transferred)
        {
            if (!MMTItemLock.Enabled || things == null)
                return true;
            bool anyLocked = false;
            for (int i = 0; i < things.Count; i++)
            {
                if (MMTItemLock.IsLocked(things[i]))
                {
                    anyLocked = true;
                    break;
                }
            }
            if (!anyLocked)
                return true;

            List<Thing> tmp = new List<Thing>(things);
            int remaining = count;
            for (int i = 0; i < tmp.Count; i++)
            {
                Thing thing = tmp[i];
                if (thing == null || MMTItemLock.IsLocked(thing))
                    continue;
                int num = Mathf.Min(remaining, thing.stackCount);
                if (num <= 0)
                    continue;
                remaining -= num;
                IThingHolder parentHolder = thing.ParentHolder;
                Thing split = thing.SplitOff(num);
                if (ReferenceEquals(split, thing))
                    things.Remove(thing);
                transferred?.Invoke(split, parentHolder);
                if (remaining <= 0)
                    break;
            }
            tmp.Clear();
            return false;
        }
    }

    [HarmonyPatch(typeof(TradeUtility), nameof(TradeUtility.PlayerSellableNow))]
    public static class ItemLock_PlayerSellablePatch
    {
        public static void Postfix(Thing t, ref bool __result)
        {
            if (__result && (MMTItemLock.IsLocked(t) || MMTItemLock.IsLocked(t?.GetInnerIfMinified())))
                __result = false;
        }
    }

    /// <summary>Gear 页签界面：替换 DrawThingRow，在原放下/食用按钮旁加 24px 物品锁按钮，上锁时禁用放下并显示“（物品锁）”。</summary>
    [HarmonyPatch(typeof(ITab_Pawn_Gear), "DrawThingRow")]
    public static class ItemLock_GearTabDrawRowPatch
    {
        public static bool Prefix(ITab_Pawn_Gear __instance, ref float y, float width, Thing thing, bool inventory)
        {
            Pawn selPawn = GetGearPawn();
            if (selPawn == null || thing == null)
                return true;

            Text.Font = GameFont.Small;
            bool canControl = CanControlPawn(selPawn);
            bool canControlColonist = canControl && selPawn.IsColonistPlayerControlled;
            bool storedLocked = MMTItemLock.IsLockedStored(thing);
            bool lockActive = MMTItemLock.Enabled && storedLocked;

            Rect rect = new Rect(0f, y, width, 28f);
            Widgets.InfoCardButton(rect.width - 24f, y, thing);
            rect.width -= 24f;
            bool flag = false;
            if (canControl && (inventory || canControlColonist || (selPawn.Spawned && !selPawn.Map.IsPlayerHome)))
            {
                Rect dropRect = new Rect(rect.width - 24f, y, 24f, 24f);
                bool flag2 = false;
                if (selPawn.IsQuestLodger())
                    flag2 = inventory || !EquipmentUtility.QuestLodgerCanUnequip(thing, selPawn);
                bool flag3 = !inventory && selPawn.kindDef.destroyGearOnDrop;
                bool flag4 = thing is Apparel apparel && selPawn.apparel != null && selPawn.apparel.IsLocked(apparel);
                flag = flag2 || flag4 || flag3 || lockActive;
                if (Mouse.IsOver(dropRect))
                {
                    if (lockActive)
                        TooltipHandler.TipRegion(dropRect, "物品锁已开启：不允许放下或放入仓库。点击本行的锁图标解锁。");
                    else if (flag4)
                        TooltipHandler.TipRegion(dropRect, "DropThingLocked".Translate());
                    else if (flag2)
                        TooltipHandler.TipRegion(dropRect, "DropThingLodger".Translate());
                    else
                        TooltipHandler.TipRegion(dropRect, "DropThing".Translate());
                }
                Color color = flag ? Color.grey : Color.white;
                Color mouseoverColor = flag ? color : GenUI.MouseoverColor;
                if (Widgets.ButtonImage(dropRect, TexButton.Drop, color, mouseoverColor, !flag) && !flag)
                {
                    Action action = delegate
                    {
                        SoundDefOf.Tick_High.PlayOneShotOnCamera();
                        InterfaceDropCore(selPawn, thing);
                    };
                    if (!ModsConfig.BiotechActive || !MechanitorUtility.TryConfirmBandwidthLossFromDroppingThing(selPawn, thing, action))
                        action();
                }
                rect.width -= 24f;
            }
            if (canControlColonist)
            {
                if (FoodUtility.WillIngestFromInventoryNow(selPawn, thing))
                {
                    Rect ingestRect = new Rect(rect.width - 24f, y, 24f, 24f);
                    TooltipHandler.TipRegionByKey(ingestRect, "ConsumeThing", thing.LabelNoCount, thing);
                    if (Widgets.ButtonImage(ingestRect, TexButton.Ingest))
                    {
                        SoundDefOf.Tick_High.PlayOneShotOnCamera();
                        FoodUtility.IngestFromInventoryNow(selPawn, thing);
                    }
                }
                rect.width -= 24f;
            }

            Rect lockRect = new Rect(rect.width - 24f, y, 24f, 24f);
            Color lockColor = storedLocked
                ? (MMTItemLock.Enabled ? new Color(1f, 0.85f, 0.25f) : new Color(0.65f, 0.58f, 0.3f))
                : new Color(0.72f, 0.72f, 0.72f, 0.85f);
            Color lockHover = storedLocked ? new Color(1f, 0.93f, 0.45f) : Color.white;
            if (Widgets.ButtonImage(lockRect, storedLocked ? MMTItemLock.LockedIcon : MMTItemLock.UnlockedIcon, lockColor, lockHover))
            {
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
                MMTItemLock.Toggle(thing);
            }
            if (Mouse.IsOver(lockRect))
            {
                string tip = storedLocked
                    ? "物品锁已开启：不允许放下、脱下、被剥夺或送入仓库。点击解锁。"
                    : "点击开启物品锁：锁定后不允许放下、脱下、被剥夺或送入仓库（武器/防具/背包物品通用）。";
                tip += "\n正常进食/用药/强化/充能不受影响，锁定随物品实例保存，与原版防具锁独立。";
                if (!MMTItemLock.Enabled)
                    tip += "\n注意：设置中的“物品锁总开关”当前已关闭，锁定暂不生效。";
                TooltipHandler.TipRegion(lockRect, tip);
            }
            rect.width -= 24f;

            Rect rect4 = rect;
            rect4.xMin = rect4.xMax - 60f;
            CaravanThingsTabUtility.DrawMass(thing, rect4);
            rect.width -= 60f;
            if (Mouse.IsOver(rect))
            {
                GUI.color = ITab_Pawn_Gear.HighlightColor;
                GUI.DrawTexture(rect, TexUI.HighlightTex);
            }
            if (thing.def.DrawMatSingle != null && thing.def.DrawMatSingle.mainTexture != null)
                Widgets.ThingIcon(new Rect(4f, y, 28f, 28f), thing);
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = ITab_Pawn_Gear.ThingLabelColor;
            Rect rect5 = new Rect(36f, y, rect.width - 36f, rect.height);
            string text = thing.LabelCap;
            if (thing is Apparel ap && selPawn.outfits != null && selPawn.outfits.forcedHandler.IsForced(ap))
                text += ", " + "ApparelForcedLower".Translate();
            if (storedLocked)
                text += MMTItemLock.LockedSuffix;
            else if (flag)
                text += " (" + "ApparelLockedLower".Translate() + ")";
            Text.WordWrap = false;
            Widgets.Label(rect5, text.Truncate(rect5.width));
            Text.WordWrap = true;
            if (Mouse.IsOver(rect))
                TooltipHandler.TipRegion(rect, thing.GetTooltip());
            y += 28f;
            return false;
        }

        internal static Pawn GetGearPawn()
        {
            Thing sel = Find.Selector?.SingleSelectedThing;
            return sel as Pawn ?? (sel as Corpse)?.InnerPawn;
        }

        private static bool CanControlPawn(Pawn p)
        {
            if (p.Downed || p.InMentalState || p.CarriedBy != null)
                return false;
            if (p.Faction != Faction.OfPlayer && !p.IsPrisonerOfColony)
                return false;
            if (p.IsPrisonerOfColony && p.Spawned && !p.Map.mapPawns.AnyFreeColonistSpawned)
                return false;
            if (p.IsPrisonerOfColony && (PrisonBreakUtility.IsPrisonBreaking(p) || (p.CurJob != null && p.CurJob.exitMapOnArrival)))
                return false;
            return true;
        }

        private static void InterfaceDropCore(Pawn pawn, Thing t)
        {
            if (MMTItemLock.IsLocked(t))
            {
                Messages.Message("物品锁已开启：" + t.LabelShort + " 不允许放下或放入仓库。", pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (t is Apparel apparel && pawn.apparel != null && pawn.apparel.WornApparel.Contains(apparel))
            {
                pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.RemoveApparel, apparel), JobTag.Misc);
            }
            else if (t is ThingWithComps twc && pawn.equipment != null && pawn.equipment.AllEquipmentListForReading.Contains(twc))
            {
                pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.DropEquipment, twc), JobTag.Misc);
            }
            else if (!t.def.destroyOnDrop)
            {
                pawn.inventory.innerContainer.TryDrop(t, pawn.Position, pawn.Map, ThingPlaceMode.Near, out _);
            }
        }
    }

    [HarmonyPatch(typeof(ITab_Pawn_Gear), "InterfaceDrop")]
    public static class ItemLock_InterfaceDropPatch
    {
        public static bool Prefix(Thing t)
        {
            if (!MMTItemLock.IsLocked(t))
                return true;
            Messages.Message("物品锁已开启：" + t.LabelShort + " 不允许放下或放入仓库。", MessageTypeDefOf.RejectInput, false);
            return false;
        }
    }

    [HarmonyPatch(typeof(FloatMenuOptionProvider_DropEquipment), "GetSingleOptionFor")]
    public static class ItemLock_DropEquipmentMenuPatch
    {
        public static void Postfix(Pawn clickedPawn, ref FloatMenuOption __result)
        {
            if (__result != null && clickedPawn?.equipment != null && MMTItemLock.IsLocked(clickedPawn.equipment.Primary))
            {
                __result.Label += "（物品锁：不可丢弃）";
                __result.Disabled = true;
            }
        }
    }

    [HarmonyPatch(typeof(FloatMenuOptionProvider_Equip), "GetSingleOptionFor")]
    public static class ItemLock_EquipMenuPatch
    {
        public static void Postfix(Thing clickedThing, FloatMenuContext context, ref FloatMenuOption __result)
        {
            Pawn pawn = context?.FirstSelectedPawn;
            if (__result != null && clickedThing?.def != null && clickedThing.def.equipmentType == EquipmentType.Primary
                && pawn?.equipment != null && MMTItemLock.IsLocked(pawn.equipment.Primary))
            {
                __result.Label += "（当前武器已锁）";
                __result.Disabled = true;
            }
        }
    }

    [HarmonyPatch(typeof(FloatMenuOptionProvider_Wear), "GetSingleOptionFor")]
    public static class ItemLock_WearMenuPatch
    {
        public static void Postfix(Thing clickedThing, FloatMenuContext context, ref FloatMenuOption __result)
        {
            if (__result != null && clickedThing is Apparel ap
                && MMTItemLock.WouldReplaceLockedApparel(context?.FirstSelectedPawn?.apparel, ap))
            {
                __result.Label += "（会顶掉已锁防具）";
                __result.Disabled = true;
            }
        }
    }

    /// <summary>选中玩家小人时的批量物品锁按钮，提供分类上锁与一键解锁。</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class ItemLock_PawnGizmoPatch
    {
        public static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (!MMTItemLock.Enabled || !MMTSettings.ItemLockGizmoEnabled || __instance == null
                || __instance.Dead || __instance.Faction == null || !__instance.Faction.IsPlayer)
                return;

            List<Gizmo> list = __result != null ? new List<Gizmo>(__result) : new List<Gizmo>();
            int lockedCount = MMTItemLock.CountLockedOnPawn(__instance);
            Pawn pawn = __instance;
            list.Add(new Command_Action
            {
                defaultLabel = "物品锁" + (lockedCount > 0 ? "（已锁 " + lockedCount + "）" : ""),
                defaultDesc = "批量锁定或解锁随身武器、防具与背包物品。\n锁定后物品不允许被放下、脱下、剥夺或送入仓库；单件开关见“装备”页签物品行右侧锁图标。",
                icon = lockedCount > 0 ? MMTItemLock.LockedIcon : MMTItemLock.UnlockedIcon,
                action = delegate { OpenBulkMenu(pawn); }
            });
            __result = list;
        }

        private static void OpenBulkMenu(Pawn pawn)
        {
            if (pawn == null)
                return;
            List<FloatMenuOption> options = new List<FloatMenuOption>
            {
                new FloatMenuOption("锁定全部随身物品（武器/防具/背包）", delegate
                {
                    MMTItemLock.LockAllOnPawn(pawn);
                    Messages.Message(pawn.LabelShort + " 的随身物品已全部加上物品锁。", pawn, MessageTypeDefOf.PositiveEvent, false);
                }),
                new FloatMenuOption("仅锁定武器装备", delegate { LockMatching(pawn, t => t is ThingWithComps twc && twc.def.IsWeapon && !(t is Apparel)); }),
                new FloatMenuOption("仅锁定穿戴中的防具", delegate
                {
                    if (pawn.apparel == null)
                        return;
                    List<Apparel> worn = new List<Apparel>(pawn.apparel.WornApparel);
                    for (int i = 0; i < worn.Count; i++)
                        MMTItemLock.SetLocked(worn[i], true);
                    Messages.Message(pawn.LabelShort + " 的穿戴防具已加上物品锁。", pawn, MessageTypeDefOf.PositiveEvent, false);
                }),
                new FloatMenuOption("仅锁定背包物品", delegate
                {
                    if (pawn.inventory?.innerContainer == null)
                        return;
                    ThingOwner inv = pawn.inventory.innerContainer;
                    for (int i = 0; i < inv.Count; i++)
                        MMTItemLock.SetLocked(inv[i], true);
                    Messages.Message(pawn.LabelShort + " 的背包物品已加上物品锁。", pawn, MessageTypeDefOf.PositiveEvent, false);
                }),
                new FloatMenuOption("解除该小人的全部物品锁", delegate
                {
                    MMTItemLock.UnlockAllOnPawn(pawn);
                    Messages.Message(pawn.LabelShort + " 的全部物品锁已解除（不影响原版防具锁）。", pawn, MessageTypeDefOf.NeutralEvent, false);
                })
            };
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static void LockMatching(Pawn pawn, Predicate<Thing> match)
        {
            List<Thing> all = new List<Thing>();
            MMTItemLock.FillPawnGear(pawn, all);
            for (int i = 0; i < all.Count; i++)
            {
                if (match(all[i]))
                    MMTItemLock.SetLocked(all[i], true);
            }
            Messages.Message(pawn.LabelShort + " 所选类别的物品已加上物品锁。", pawn, MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
