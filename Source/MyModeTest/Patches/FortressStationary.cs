using HarmonyLib;
using Verse;
using Verse.AI;

namespace MyModeTest
{
    /// <summary>
    /// 钢铁环垒物理锁位移补丁：拒绝该种族的一切新寻路。
    /// 原版 MoveSpeed StatDef 有 minValue=0.15 下限，XML 写 0 也会以 0.15 格/秒缓慢爬行；
    /// 且 GCF 走位 JobGiver / 技能走位在目标超射程、贴脸站位、导弹死角时都会发 Goto。
    /// 在此统一拦截：寻路直接不开始，任何移动任务立刻落空，要塞绝对站桩（含船体不再
    /// 随路径朝向旋转）。按 defName 字符串判定，对 GCF 零编译期依赖。
    /// </summary>
    [HarmonyPatch(typeof(Pawn_PathFollower), nameof(Pawn_PathFollower.StartPath))]
    public static class MMT_FortressStationaryPatch
    {
        // 1.7 中 Pawn_PathFollower.pawn 为 protected，用 Harmony ___ 字段注入访问
        public static bool Prefix(Pawn ___pawn)
        {
            if (___pawn != null && ___pawn.def != null && ___pawn.def.defName == "MMT_GiantFortress")
            {
                return false;
            }
            return true;
        }
    }
}
