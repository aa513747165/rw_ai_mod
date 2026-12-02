using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    // MO 升阶门禁（2026-12-02 需求 4：mo 魔法升阶不再自动升级，经验满后需使用物品突破，类似亲和槽调谐）：
    // MO 的升阶判定全在 CompManaCore.Reached()（冥想 CompTickInterval 与 PushStages 的唯一出口，
    // 原生行为 = refined 跨阶即自动升阶+通告+发法术点）。这里对玩家殖民者挂 prefix：
    // 在本体执行前把 refined 钳在当前阶位顶部之下（ManaOdysseyBridge.ClampRefinement），
    // 本体永远看不到跨阶，自动升阶被完全锁死；突破由 CompManaBreakthrough（亲和调谐凭证）
    // 调 ManaOdysseyBridge.TryBreakthrough 显式推入下一阶。敌人/NPC 不拦截，MO 原逻辑一字不动。

    public static class ManaStageGate
    {
        private static bool patched;

        /// <summary>桥与升阶门禁成员探测都成功才挂载；任何失败只记日志。</summary>
        public static void TryPatch(Harmony harmony)
        {
            if (patched || harmony == null || !ManaOdysseyBridge.Available || !ManaOdysseyBridge.StageGateAvailable)
            {
                return;
            }
            try
            {
                MethodInfo reached = AccessTools.Method(ManaOdysseyBridge.CoreType, "Reached");
                if (reached == null)
                {
                    Log.Warning("[myModeTest] 升阶门禁：CompManaCore.Reached 未找到（MO 版本变动？），跳过。");
                    return;
                }
                harmony.Patch(reached, prefix: new HarmonyMethod(typeof(ManaStageGate), nameof(ReachedPrefix)));
                patched = true;
                Log.Message("[myModeTest] MO 升阶门禁已应用（殖民者升阶需亲和调谐凭证突破）。");
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] 升阶门禁补丁失败：" + e);
            }
        }

        /// <summary>Reached() prefix：玩家殖民者的 refined 钳在当前阶位顶部，MO 自动升阶锁死；
        /// 敌人/NPC 放行（MO 原生自动升阶不变）。</summary>
        private static void ReachedPrefix(object __instance)
        {
            ThingComp comp = __instance as ThingComp;
            Pawn pawn = comp?.parent as Pawn;
            if (pawn?.Faction == null || !pawn.Faction.IsPlayer)
            {
                return;
            }
            ManaOdysseyBridge.ClampRefinement(__instance);
        }
    }
}
