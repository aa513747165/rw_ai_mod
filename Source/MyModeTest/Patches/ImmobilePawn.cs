using HarmonyLib;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 标记扩展：该 pawn「真正的不动」——寻路位移锁死 + 免疫击退位移（钢铁环垒用）。
    /// 为什么需要它：MoveSpeed=0 在 1.7 里并非不动——Pawn.TicksPerMove 把每格耗时
    /// clamp 到上限 450 tick（7.5 秒/格），长时间战斗里 GCF 走位 JobGiver 发的 Goto
    /// 会让"固定要塞"慢慢爬行。本扩展经 Harmony 补丁把每格耗时顶到 1e6 tick（≈4.6 小时/格），
    /// pather 行为不变（不触发 blocked 重寻路），实际上永远走不完一格。
    /// </summary>
    public class DefModExtension_MMTImmobile : DefModExtension
    {
    }

    public static class MMTImmobileUtil
    {
        /// <summary>锁死后的每格耗时（tick）。不能给 float.MaxValue：
        /// JobDriver 里 Mathf.RoundToInt(TicksPerMoveCardinal) 会溢出成负数反而加速。</summary>
        public const float ImmobileTicksPerMove = 1e6f;

        public static bool IsImmobile(Thing thing) =>
            thing is Pawn p && p.def.HasModExtension<DefModExtension_MMTImmobile>();
    }

    /// <summary>寻路位移锁死：TicksPerMove 两个 getter 的 Postfix（正/斜向都锁）。</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.TicksPerMoveCardinal), MethodType.Getter)]
    public static class Patch_Pawn_TicksPerMoveCardinal_Immobile
    {
        private static void Postfix(Pawn __instance, ref float __result)
        {
            if (__result < MMTImmobileUtil.ImmobileTicksPerMove && MMTImmobileUtil.IsImmobile(__instance))
            {
                __result = MMTImmobileUtil.ImmobileTicksPerMove;
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.TicksPerMoveDiagonal), MethodType.Getter)]
    public static class Patch_Pawn_TicksPerMoveDiagonal_Immobile
    {
        private static void Postfix(Pawn __instance, ref float __result)
        {
            if (__result < MMTImmobileUtil.ImmobileTicksPerMove && MMTImmobileUtil.IsImmobile(__instance))
            {
                __result = MMTImmobileUtil.ImmobileTicksPerMove;
            }
        }
    }
}
