using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using Verse;

namespace MyModeTest
{
    // MMT 历练亲和树注入（mmt-mo-magic-panel-design.md §六，需求 8 路线 A）：
    // MMT 自带 MagicTreeDef（affinity=MMTGeneral）经 MO 的 MagicTree.For 自动构建成树，
    // 这里的两个 postfix 让它出现在 MO 树窗口并可学习：
    // 1. Spellforge.Own(pawn) postfix：树窗口切换器列表唯一来源，给玩家殖民者法师追加 MMTGeneral
    //    （返回值是每次新建的 List，可安全修改）；
    // 2. CompManaCore.IsAttuned(key) postfix：MMTGeneral 对玩家殖民者法师恒 true，
    //    MO Learn 门禁（IsMage && IsAttuned && CanLearn）由此通过；MMTGeneral 永不进入
    //    attuned 列表，亲和槽占用为零。
    // 命名走 MO 翻译键：MO_Affinity_MMTGeneral（Keyed 简体「历练」）。

    public static class ManaTreeInject
    {
        private static bool patched;

        /// <summary>桥探测成功才挂载；任何失败只记日志。</summary>
        public static void TryPatch(Harmony harmony)
        {
            if (patched || harmony == null || !ManaOdysseyBridge.Available)
            {
                return;
            }
            try
            {
                Type spellforge = GenTypes.GetTypeInAnyAssembly("ManaOdyssey.Forge.Spellforge");
                MethodInfo own = AccessTools.Method(spellforge, "Own", new[] { typeof(Pawn) });
                MethodInfo isAttuned = AccessTools.Method(ManaOdysseyBridge.CoreType, "IsAttuned", new[] { typeof(string) });
                if (own == null || isAttuned == null)
                {
                    Log.Warning("[myModeTest] 历练亲和树注入：Spellforge.Own/IsAttuned 未找到（MO 版本变动？），跳过。");
                    return;
                }
                harmony.Patch(own, postfix: new HarmonyMethod(typeof(ManaTreeInject), nameof(OwnPostfix)));
                harmony.Patch(isAttuned, postfix: new HarmonyMethod(typeof(ManaTreeInject), nameof(IsAttunedPostfix)));
                patched = true;
                Log.Message("[myModeTest] 历练亲和树已注入 MO 树体系（MMTGeneral）。");
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] 历练亲和树注入失败：" + e);
            }
        }

        private static bool IsColonistMage(Pawn pawn)
        {
            return pawn?.Faction != null && pawn.Faction.IsPlayer && ManaOdysseyBridge.IsMage(pawn);
        }

        /// <summary>Spellforge.Own postfix：玩家殖民者法师的树切换器追加「历练」树。</summary>
        private static void OwnPostfix(Pawn pawn, ref List<string> __result)
        {
            if (__result == null || __result.Contains(ManaOdysseyBridge.GeneralTreeKey) || !IsColonistMage(pawn))
            {
                return;
            }
            __result.Add(ManaOdysseyBridge.GeneralTreeKey);
        }

        /// <summary>IsAttuned postfix：MMTGeneral 对玩家殖民者法师恒 true（不占槽、不入 attuned 列表）。</summary>
        private static void IsAttunedPostfix(object __instance, string key, ref bool __result)
        {
            if (__result || key != ManaOdysseyBridge.GeneralTreeKey)
            {
                return;
            }
            ThingComp comp = __instance as ThingComp;
            if (IsColonistMage(comp?.parent as Pawn))
            {
                __result = true;
            }
        }
    }

    /// <summary>MO 联动 Debug 工具（觉醒全部亲和/发放亲和槽）。</summary>
    public static class ManaBridgeDebugActions
    {
        [DebugAction("MMT 历练", "MO 觉醒全部基础亲和（选中者）", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void GrantAllAffinities(Pawn pawn)
        {
            if (!ManaOdysseyBridge.Available)
            {
                return;
            }
            foreach (AffinityMeta meta in ManaOdysseyBridge.AllAffinities())
            {
                // 只调和基础亲和（分歧亲和随主亲和觉醒时随机送）
                if (meta.parent != null)
                {
                    continue;
                }
                // 槽位不够先补槽（Debug 不限上限）
                while (ManaOdysseyBridge.AttunedCount(pawn) >= ManaOdysseyBridge.AffinitySlots(pawn))
                {
                    if (!ManaOdysseyBridge.AddSlot(pawn, out _))
                    {
                        break;
                    }
                }
                ManaOdysseyBridge.GrantAffinity(pawn, meta.key, out _);
            }
        }

        [DebugAction("MMT 历练", "MO 亲和槽 +1（选中者）", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void GiveAffinitySlot(Pawn pawn)
        {
            if (ManaOdysseyBridge.Available)
            {
                ManaOdysseyBridge.AddSlot(pawn, out _);
            }
        }
    }
}
