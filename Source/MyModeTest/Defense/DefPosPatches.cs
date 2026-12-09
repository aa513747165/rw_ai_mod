using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 把防御位按钮注入征召开关之后（移植自 DraftController_GetGizmos_Patch）：
    /// 征召时显示，downed 不显示；移除征召后保存的位置保留。
    /// </summary>
    [HarmonyPatch(typeof(Pawn_DraftController), "GetGizmos")]
    internal static class DefPos_DraftControllerGetGizmosPatch
    {
        [HarmonyPostfix]
        public static void InsertDefensivePositionGizmo(Pawn_DraftController __instance, ref IEnumerable<Gizmo> __result)
        {
            if (!__instance.Drafted)
                return;
            Pawn pawn = __instance.pawn;
            List<Gizmo> gizmos = __result.ToList();
            int draftToggleIndex = TryFindDraftToggleIndex(gizmos);
            int insertAtIndex = gizmos.Count > 0 ? 1 : 0;
            bool draftAllowed = true;
            if (draftToggleIndex >= 0)
            {
                draftAllowed = !gizmos[draftToggleIndex].Disabled;
                insertAtIndex = draftToggleIndex + 1;
            }
            if (draftAllowed)
                gizmos.Insert(insertAtIndex, MMTDefPos.GetHandlerForPawn(pawn).GetGizmo());
            __result = gizmos;
        }

        /// <summary>按图标识别原版征召开关。</summary>
        private static int TryFindDraftToggleIndex(List<Gizmo> gizmos)
        {
            int index = -1;
            for (int i = 0; i < gizmos.Count; i++)
            {
                Command_Toggle toggle = gizmos[i] as Command_Toggle;
                if (toggle != null && toggle.icon == TexCommand.Draft)
                {
                    index = i;
                    break;
                }
            }
            return index;
        }
    }

    /// <summary>引力舰起飞：甲板上的防御位槽位随船携带（移植自 CarryDeckPositions）。</summary>
    [HarmonyPatch(typeof(GravshipUtility), nameof(GravshipUtility.GenerateGravship))]
    internal static class DefPos_CarryDeckPositionsPatch
    {
        private static void Prefix(Building_GravEngine __0, out (Map map, IntVec3 origin) __state)
        {
            __state = (__0.Map, __0.Position);
        }

        private static void Postfix(Gravship __result, (Map map, IntVec3 origin) __state)
        {
            if (__result == null)
                return;
            WorldComponent_MMTDefense data = MMTDefPos.Data;
            if (data == null)
                return;
            foreach (DefPosHandler handler in data.PositionHandlers)
                handler.LiftDeckSlots(__state.map, __state.origin, __result);
        }
    }

    /// <summary>引力舰降落：随船槽位按新原点与船旋转恢复（移植自 RestoreDeckPositions）。</summary>
    [HarmonyPatch(typeof(GravshipPlacementUtility), nameof(GravshipPlacementUtility.PlaceGravshipInMap))]
    internal static class DefPos_RestoreDeckPositionsPatch
    {
        private static void Postfix(Gravship __0, IntVec3 __1, Map __2)
        {
            if (__0?.Engine?.Map != __2)
                return;
            WorldComponent_MMTDefense data = MMTDefPos.Data;
            if (data == null)
                return;
            foreach (DefPosHandler handler in data.PositionHandlers)
                handler.LandDeckSlots(__2, __1, __0);
        }
    }

    /// <summary>地图被移除时清理该图上的防御位数据（替代 HugsLib 的 MapDiscarded 钩子）。</summary>
    [HarmonyPatch(typeof(Game), nameof(Game.DeinitAndRemoveMap))]
    internal static class DefPos_MapDiscardedPatch
    {
        private static void Postfix(Map __0)
        {
            MMTDefPos.Data?.OnMapDiscarded(__0);
        }
    }

    /// <summary>
    /// 一次性解除原版「切换美观度显示」的 T 键绑定（移植自 OverrideVanillaKeyIfNeeded）：
    /// 1.0 起 T 被原版占用，为不打断原 mod 用户习惯，首次启动时清除该绑定并保存按键配置。
    /// </summary>
    [StaticConstructorOnStartup]
    internal static class DefPos_VanillaKeyOverride
    {
        static DefPos_VanillaKeyOverride()
        {
            MMTSettings settings = MMTSettings.Instance;
            if (settings == null || settings.defPosVanillaKeyOverridden)
                return;
            KeyBindingDef keyDef = KeyBindingDefOf.ToggleBeautyDisplay;
            if (keyDef.MainKey != KeyCode.T)
                return;
            KeyBindingData kbd;
            if (KeyPrefs.KeyPrefsData.keyPrefs.TryGetValue(keyDef, out kbd))
            {
                kbd.keyBindingA = KeyCode.None;
                KeyPrefs.Save();
                settings.defPosVanillaKeyOverridden = true;
                settings.Write();
                Log.Message("[myModeTest] 已解除原版「切换美观度显示」的 T 键绑定（防御位快捷键默认 T）。");
            }
        }
    }
}
