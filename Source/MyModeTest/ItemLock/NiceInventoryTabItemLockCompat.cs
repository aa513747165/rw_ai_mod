using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>
    /// Nice Inventory Tab（创意工坊 3609897594，Andromeda.NiceInventoryTab）物品锁软兼容。
    /// NIT 完全自绘装备格/背包格/已装备列表，不走 ITab_Pawn_Gear.DrawThingRow，且部分指令直接操作容器：
    /// 1) 在格子左上角画 MMT 物品锁开关（沿用 NIT 的锁图标贴图，金色=已锁），背包格与已装备条目同步提供开关；
    /// 2) 拦截 NIT 自有的“收进背包 / 换主手武器 / 丢弃”指令与收进背包自定义作业，防止绕过 MMT 锁脱下或顶掉已锁装备。
    /// 纯反射挂补丁，未安装 NIT 时静默跳过。
    /// </summary>
    public static class NiceInventoryTabItemLockCompat
    {
        private static FieldInfo geometryField;
        private static FieldInfo slotItemField;
        private static FieldInfo newInvItemField;
        private static FieldInfo eqItemField;
        private static FieldInfo lockedButtonTexField;

        public static void TryPatch(Harmony harmony)
        {
            Type slotType = AccessTools.TypeByName("NiceInventoryTab.ApparelGridSlot");
            if (slotType == null || harmony == null)
                return;

            try
            {
                Type widgetType = AccessTools.TypeByName("NiceInventoryTab.Widget");
                geometryField = AccessTools.Field(widgetType ?? slotType, "Geometry");
                slotItemField = AccessTools.Field(slotType, "Item");
                lockedButtonTexField = AccessTools.Field(AccessTools.TypeByName("NiceInventoryTab.Assets"), "LockedButtonTex");
                TryPatchMethod(harmony, slotType, "Draw",
                    nameof(ApparelSlotDrawPrefix), nameof(ApparelSlotDrawPostfix));
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] Nice Inventory Tab 装备格物品锁补丁失败：" + ex.Message);
            }

            try
            {
                Type newInvType = AccessTools.TypeByName("NiceInventoryTab.NewInventoryItem");
                newInvItemField = AccessTools.Field(newInvType, "item");
                TryPatchMethod(harmony, newInvType, "Draw",
                    nameof(InventoryItemDrawPrefix), nameof(InventoryItemDrawPostfix));
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] Nice Inventory Tab 背包格物品锁补丁失败：" + ex.Message);
            }

            try
            {
                Type newEqType = AccessTools.TypeByName("NiceInventoryTab.NewEquippedItem");
                eqItemField = AccessTools.Field(AccessTools.TypeByName("NiceInventoryTab.EquippedItem") ?? newEqType, "Item");
                TryPatchMethod(harmony, newEqType, "Draw",
                    nameof(EquippedItemDrawPrefix), nameof(EquippedItemDrawPostfix));
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] Nice Inventory Tab 已装备列表物品锁补丁失败：" + ex.Message);
            }

            try
            {
                Type cmdType = AccessTools.TypeByName("NiceInventoryTab.CommandUtility");
                if (cmdType != null)
                {
                    PatchPrefix(harmony, AccessTools.Method(cmdType, "CommandDrop", new Type[] { typeof(Pawn), typeof(Thing) }),
                        nameof(CommandDropPrefix));
                    PatchPrefix(harmony, AccessTools.Method(cmdType, "CommandRemoveToInventory"),
                        nameof(CommandRemoveToInventoryPrefix));
                    PatchPrefix(harmony, AccessTools.Method(cmdType, "CommandEquipWeaponFromInventory"),
                        nameof(CommandEquipWeaponPrefix));
                    PatchPrefix(harmony, AccessTools.Method(cmdType, "CommandMoveWeaponToInventory"),
                        nameof(CommandMoveWeaponPrefix));
                }

                Type jobType = AccessTools.TypeByName("NiceInventoryTab.JobDriver_RemoveApparelToInventory");
                if (jobType != null)
                {
                    PatchPrefix(harmony, AccessTools.Method(jobType, "TryMakePreToilReservations"),
                        nameof(RemoveToInventoryJobBlockPrefix));
                    PatchPrefix(harmony, AccessTools.Method(jobType, "MoveToInventory"),
                        nameof(RemoveToInventoryJobBlockPrefix));
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] Nice Inventory Tab 物品锁指令拦截补丁失败：" + ex.Message);
            }
        }

        private static void TryPatchMethod(Harmony harmony, Type type, string name, string prefixName, string postfixName)
        {
            MethodInfo m = type != null ? AccessTools.Method(type, name) : null;
            if (m == null)
                return;
            harmony.Patch(m,
                prefix: new HarmonyMethod(typeof(NiceInventoryTabItemLockCompat), prefixName),
                postfix: new HarmonyMethod(typeof(NiceInventoryTabItemLockCompat), postfixName));
        }

        private static void PatchPrefix(Harmony harmony, MethodBase method, string prefixName)
        {
            if (method == null)
                return;
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(NiceInventoryTabItemLockCompat), prefixName));
        }

        private enum ButtonPos
        {
            ApparelSlot,
            InventoryTile,
            EquippedRow
        }

        private static Rect GetLockRect(Rect g, ButtonPos pos)
        {
            // 统一放左上角，避开 NIT 右上角的强制穿戴锁/悬停解锁与放下按钮
            return pos == ButtonPos.ApparelSlot
                ? new Rect(g.x + 4f, g.y + 4f, 18f, 18f)
                : new Rect(g.x + 3f, g.y + 3f, 18f, 18f);
        }

        private static Thing GetGearItem(object widget, FieldInfo itemField)
        {
            if (widget == null || geometryField == null || itemField == null)
                return null;
            Thing item = itemField.GetValue(widget) as Thing;
            if (item == null || item.Destroyed)
                return null;
            // 只给当前穿在/拿在/背在该小人身上的东西画锁，跳过预览占位等非随身物品
            return MMTItemLock.IsGearContainerOwner(item.ParentHolder, out _) ? item : null;
        }

        /// <summary>必须在 NIT 原 Draw 之前消费左键：NIT 整格 ButtonInvisible 在后，若先执行会抢走点击弹出信息卡。</summary>
        private static void HandleButtonClick(object widget, FieldInfo itemField, ButtonPos pos)
        {
            Event ev = Event.current;
            if (ev == null || ev.type != EventType.MouseDown || ev.button != 0)
                return;
            Thing item = GetGearItem(widget, itemField);
            if (item == null)
                return;
            Rect lockRect = GetLockRect((Rect)geometryField.GetValue(widget), pos);
            if (!lockRect.Contains(ev.mousePosition))
                return;
            SoundDefOf.Tick_High.PlayOneShotOnCamera();
            MMTItemLock.Toggle(item);
            ev.Use();
        }

        private static void DrawButton(object widget, FieldInfo itemField, ButtonPos pos)
        {
            Thing item = GetGearItem(widget, itemField);
            if (item == null)
                return;
            Rect g = (Rect)geometryField.GetValue(widget);
            if (g.width < 20f || g.height < 20f)
                return;
            Rect lockRect = GetLockRect(g, pos);
            bool storedLocked = MMTItemLock.IsLockedStored(item);
            bool over = Mouse.IsOver(lockRect);

            Texture2D iconTex = lockedButtonTexField?.GetValue(null) as Texture2D;
            if (iconTex == null)
                iconTex = storedLocked ? MMTItemLock.LockedIcon : MMTItemLock.UnlockedIcon;

            Color prevColor = GUI.color;
            GUI.color = storedLocked
                ? (MMTItemLock.Enabled ? new Color(1f, 0.85f, 0.25f) : new Color(0.65f, 0.58f, 0.3f))
                : new Color(0.85f, 0.85f, 0.85f, over ? 1f : 0.75f);
            GUI.DrawTexture(lockRect, iconTex);
            GUI.color = prevColor;

            if (over)
            {
                TooltipHandler.TipRegion(lockRect, storedLocked
                    ? "物品锁已开启：不允许放下、脱下、收进背包、被剥夺或送入仓库。点击解锁。"
                    : "点击开启物品锁：锁定后不允许放下、脱下、收进背包、被剥夺或送入仓库（武器/防具/背包物品通用）。"
                        + "\n正常进食/用药/强化不受影响；右上角灰色小锁是原版强制穿戴锁，两者独立。");
            }
        }

        public static void ApparelSlotDrawPrefix(object __instance) => HandleButtonClick(__instance, slotItemField, ButtonPos.ApparelSlot);
        public static void ApparelSlotDrawPostfix(object __instance) => DrawButton(__instance, slotItemField, ButtonPos.ApparelSlot);
        public static void InventoryItemDrawPrefix(object __instance) => HandleButtonClick(__instance, newInvItemField, ButtonPos.InventoryTile);
        public static void InventoryItemDrawPostfix(object __instance) => DrawButton(__instance, newInvItemField, ButtonPos.InventoryTile);
        public static void EquippedItemDrawPrefix(object __instance) => HandleButtonClick(__instance, eqItemField, ButtonPos.EquippedRow);
        public static void EquippedItemDrawPostfix(object __instance) => DrawButton(__instance, eqItemField, ButtonPos.EquippedRow);

        private static bool RejectLocked(Thing thing, string reason)
        {
            Messages.Message("物品锁已开启：" + thing.LabelShort + " " + reason, MessageTypeDefOf.RejectInput, false);
            return false;
        }

        public static bool CommandDropPrefix(Thing thing)
        {
            if (MMTItemLock.IsLocked(thing))
                return RejectLocked(thing, "不允许放下或脱下。");
            return true;
        }

        public static bool CommandRemoveToInventoryPrefix(Thing thing)
        {
            if (MMTItemLock.IsLocked(thing))
                return RejectLocked(thing, "已上锁，不允许脱下收进背包。");
            return true;
        }

        public static bool CommandEquipWeaponPrefix(Pawn pawn, ThingWithComps weapon)
        {
            ThingWithComps primary = pawn?.equipment?.Primary;
            if (primary != null && !ReferenceEquals(primary, weapon) && MMTItemLock.IsLocked(primary))
                return RejectLocked(primary, "当前主手武器已上锁，不能换装其它主手武器。");
            return true;
        }

        public static bool CommandMoveWeaponPrefix(Pawn pawn)
        {
            ThingWithComps primary = pawn?.equipment?.Primary;
            if (MMTItemLock.IsLocked(primary))
                return RejectLocked(primary, "当前主手武器已上锁，不允许收进背包。");
            return true;
        }

        /// <summary>兜住“上锁前已排入队列”的收进背包作业：预约与最终执行两阶段都拦截，触发作业自然失败结束。</summary>
        public static bool RemoveToInventoryJobBlockPrefix(JobDriver __instance, ref bool __result)
        {
            if (MMTItemLock.IsLocked(__instance?.job?.targetA.Thing))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }
}
