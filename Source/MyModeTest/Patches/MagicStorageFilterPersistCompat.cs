using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// [DR] Magic Storage（packageId mjcg.magicstorage）宇宙工作台"本工作台过滤"开关状态记忆软兼容。
    /// 原模组 Dialog_CosmicCrafting.filterToSourceWorkbench 只是窗口实例字段，每次打开重置为 false，也不随存档保存。
    /// 这里用纯 Harmony（不改对方 DLL，避免创意工坊更新覆盖）：
    /// - 打开窗口（ctor 后置）：按 sourceWorkbench.thingIDNumber 恢复本工作台上次状态；未点过的工作台沿用全局最近状态（默认开启）；
    /// - 点击开关（DoWindowContents 后置）：检测到字段值变化立即记入字典并更新最近状态；
    /// - 挂 GameComponent_CosmicCraftingUI.ExposeData 后置用 Scribe 随存档读写（借用 MagicStorage 自带的 UI 状态 GameComponent，不额外注入组件）。
    /// </summary>
    public static class MagicStorageFilterPersistCompat
    {
        private const string ExposeDataLabel = "mmt_workbenchFilterStates";
        private const string LastLabel = "mmt_workbenchFilterLastState";

        private static Type dialogType;
        private static FieldInfo filterField;
        private static FieldInfo sourceWorkbenchField;

        private static Dictionary<int, bool> filtersByThingId = new Dictionary<int, bool>();
        private static bool lastFilterState = true;
        private static Game lastGame;

        public static void TryPatch(Harmony harmony)
        {
            if (harmony == null)
                return;
            try
            {
                if (AccessTools.TypeByName("MagicStorage.Dialog_CosmicCrafting") == null)
                    return;
                dialogType = AccessTools.TypeByName("MagicStorage.Dialog_CosmicCrafting");
                filterField = AccessTools.Field(dialogType, "filterToSourceWorkbench");
                sourceWorkbenchField = AccessTools.Field(dialogType, "sourceWorkbench");

                Type uiStateType = AccessTools.TypeByName("MagicStorage.GameComponent_CosmicCraftingUI");
                ConstructorInfo ctorMethod = AccessTools.Constructor(dialogType, new Type[]
                {
                    AccessTools.TypeByName("MagicStorage.Building_StorageCore"),
                    AccessTools.TypeByName("MagicStorage.Building_CosmicWorkbench")
                });
                MethodInfo drawMethod = AccessTools.Method(dialogType, "DoWindowContents", new[] { typeof(UnityEngine.Rect) });
                MethodInfo exposeDataMethod = uiStateType != null ? AccessTools.Method(uiStateType, "ExposeData", Type.EmptyTypes) : null;

                if (filterField == null || sourceWorkbenchField == null || ctorMethod == null || drawMethod == null || exposeDataMethod == null)
                {
                    Log.Warning("[myModeTest] Magic Storage 工作台过滤记忆：接口签名不符，未启用。");
                    return;
                }

                harmony.Patch(ctorMethod, postfix: new HarmonyMethod(typeof(MagicStorageFilterPersistCompat), nameof(DialogCtorPostfix)));
                harmony.Patch(drawMethod, postfix: new HarmonyMethod(typeof(MagicStorageFilterPersistCompat), nameof(DoWindowContentsPostfix)));
                harmony.Patch(exposeDataMethod, postfix: new HarmonyMethod(typeof(MagicStorageFilterPersistCompat), nameof(ExposeDataPostfix)));
                Log.Message("[myModeTest] Magic Storage 宇宙工作台本工作台过滤状态记忆兼容已启用。");
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] Magic Storage 工作台过滤记忆补丁挂载失败：" + ex.Message);
            }
        }

        public static void DialogCtorPostfix(object __instance)
        {
            try
            {
                if (__instance == null || filterField == null)
                    return;
                if (Current.Game != lastGame)
                {
                    lastGame = Current.Game;
                    filtersByThingId = new Dictionary<int, bool>();
                    lastFilterState = true;
                }

                Thing workbench = sourceWorkbenchField.GetValue(__instance) as Thing;
                if (workbench == null)
                    return;

                bool value = filtersByThingId.TryGetValue(workbench.thingIDNumber, out bool saved) ? saved : lastFilterState;
                filterField.SetValue(__instance, value);
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] Magic Storage 过滤状态恢复失败：" + ex.Message);
            }
        }

        public static void DoWindowContentsPostfix(object __instance)
        {
            try
            {
                if (__instance == null || filterField == null || sourceWorkbenchField == null)
                    return;
                Thing workbench = sourceWorkbenchField.GetValue(__instance) as Thing;
                if (workbench == null)
                    return;

                bool current = (bool)filterField.GetValue(__instance);
                bool previous = filtersByThingId.TryGetValue(workbench.thingIDNumber, out bool saved) ? saved : lastFilterState;
                if (current != previous)
                {
                    filtersByThingId[workbench.thingIDNumber] = current;
                    lastFilterState = current;
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] Magic Storage 过滤状态记录失败：" + ex.Message);
            }
        }

        public static void ExposeDataPostfix()
        {
            try
            {
                if (filtersByThingId == null)
                    filtersByThingId = new Dictionary<int, bool>();
                Scribe_Collections.Look(ref filtersByThingId, ExposeDataLabel, LookMode.Value, LookMode.Value);
                Scribe_Values.Look(ref lastFilterState, LastLabel, true);
                if (filtersByThingId == null)
                    filtersByThingId = new Dictionary<int, bool>();
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] Magic Storage 过滤状态存读档失败：" + ex.Message);
            }
        }
    }
}
