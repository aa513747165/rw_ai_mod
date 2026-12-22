using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    // IOK 体术阶段门禁（mmt-martial-compat-design.md §2.2，镜像 ManaStageGate）：
    // IOK 原生 Temper 的封顶取自 MartialTuning.StageCapFor(pawn)（默认=MO 全局威胁封顶）。
    // 这里对玩家殖民者把该返回值替换为 MMT 凭证门禁口径（CompPawnProgress.martialStageCap，0 阶起步），
    // IOK 自己的 Practice 钳制（HoursTo(cap+1)-0.01）原样执行——MMT 无需直写 Practice；
    // 升段唯一途径 = 亲和调谐凭证「体术突破」（CompManaBreakthrough → MartialBridge.TryMartialBreakthrough）。
    // 敌人/NPC 不拦截，IOK 原逻辑一字不动。

    public static class MartialStageGate
    {
        private static bool patched;

        /// <summary>桥探测成功才挂载；任何失败只记日志。</summary>
        public static void TryPatch(Harmony harmony)
        {
            if (patched || harmony == null || !MartialBridge.Available)
            {
                return;
            }
            try
            {
                // MartialTuning 是 internal，经程序集反射取
                Type tuning = MartialBridge.BodyType.Assembly.GetType("IsekaiOverkill.Arts.MartialTuning");
                MethodInfo stageCapFor = tuning == null ? null : AccessTools.Method(tuning, "StageCapFor");
                if (stageCapFor == null)
                {
                    Log.Warning("[myModeTest] IOK 体术门禁：MartialTuning.StageCapFor 未找到（IOK 版本变动？），跳过。");
                    return;
                }
                harmony.Patch(stageCapFor, prefix: new HarmonyMethod(typeof(MartialStageGate), nameof(StageCapForPrefix)));
                patched = true;
                Log.Message("[myModeTest] IOK 体术门禁已应用（殖民者升段需亲和调谐凭证突破）。");
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] IOK 体术门禁补丁失败：" + e);
            }
        }

        /// <summary>StageCapFor prefix：玩家殖民者改走 MMT 凭证门禁口径；敌人/NPC 放行（IOK 原生封顶不变）。</summary>
        private static bool StageCapForPrefix(Pawn p, ref int __result)
        {
            if (!MartialBridge.IsColonist(p))
            {
                return true;
            }
            __result = MartialBridge.MartialStageCap(p);
            return false;
        }
    }
}
