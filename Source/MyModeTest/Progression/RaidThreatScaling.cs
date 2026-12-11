using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 原版袭击统一缩放（mmt-progression-difficulty-design.md §4）：一切袭击强度 = 原版威胁点 × EDL 位阶系数。
    /// 挂点 StorytellerUtility.DefaultThreatPointsNow 是威胁点唯一汇聚口——
    /// DefaultParms（可缩放事件：袭击/机械群/虫灾等）、IncidentWorker_RaidEnemy 兜底重解析、
    /// 世界据点威胁点全部经此，postfix 即全覆盖；MMT 的敌人装备掷点/LootRoll/ERP 桥
    /// 掷点纯看位阶不读本值，不会双重叠加。
    /// 系数查位阶表 threatFactor（线性 0.5（F）→ 2.0（SSS）），开关 raidEdlScalingEnabled。
    /// </summary>
    [HarmonyPatch(typeof(StorytellerUtility), nameof(StorytellerUtility.DefaultThreatPointsNow))]
    public static class Patch_RaidThreatScaling
    {
        public static void Postfix(IIncidentTarget target, ref float __result)
        {
            if (__result <= 0f)
                return;
            Map map = target as Map ?? Find.AnyPlayerHomeMap;
            if (map == null)
                return;
            __result *= ProgressionProfile.RaidThreatFactor(map);
        }
    }
}
