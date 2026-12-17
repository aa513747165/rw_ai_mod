using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// Boss 单核心部件身体标记（挂在 Boss 专用 race ThingDef 上）：该 race 为单部件身体
    /// （MMT_Body_BossCore），唯一核心部件的 HP 即总血量，伤害/护甲/IncomingDamageFactor/治疗
    /// 全部走原版原生结算（核心血池 Comp 已随本体系退役）。
    /// 门控语义：核心缺毁 = 唯一常规死法（流血/致命伤阈值等其它死路一律拦截）；全程不倒地
    /// （疼痛休克由 race statBases 的 PainShockThreshold 屏蔽，断腿式倒地由本门控屏蔽，
    /// 核心受损只表现为移速/操作/意识线性下降的战力折损）。
    /// </summary>
    public class DefModExtension_MMTBossKernel : DefModExtension
    {
    }

    /// <summary>Boss 单核心身体工具：标记判定与核心缺毁判定。</summary>
    public static class MMTBossKernelUtil
    {
        public static bool HasKernel(Pawn pawn)
        {
            return pawn?.def?.GetModExtension<DefModExtension_MMTBossKernel>() != null;
        }

        /// <summary>核心部件（解剖根部件）是否已缺毁。</summary>
        public static bool CoreDestroyed(Pawn pawn)
        {
            BodyPartRecord root = pawn?.RaceProps?.body?.corePart;
            return root != null && pawn.health?.hediffSet != null
                && pawn.health.hediffSet.PartIsMissing(root);
        }
    }

    /// <summary>
    /// Boss 单核心死亡门控：kernel race 仅当核心部件缺毁（或 Destroyed 走原版流程）时死亡，
    /// 其余致死途径（失血、lethalSeverity、致命伤累计阈值、疼痛休克并发）一律拦截——血条即唯一真实血量。
    /// </summary>
    [HarmonyPatch(typeof(Pawn_HealthTracker), "ShouldBeDead")]
    public static class MMT_BossKernelShouldBeDeadPatch
    {
        public static void Postfix(Pawn ___pawn, ref bool __result)
        {
            if (MMTBossKernelUtil.HasKernel(___pawn) && !___pawn.Destroyed)
                __result = MMTBossKernelUtil.CoreDestroyed(___pawn);
        }
    }

    /// <summary>
    /// Boss 单核心倒地门控：kernel race 全程不倒地——血条未空前不存在"打瘫"捷径，
    /// 疼痛休克/低容量仅表现为战力折损，战斗以核心打穿为唯一终点。
    /// </summary>
    [HarmonyPatch(typeof(Pawn_HealthTracker), "ShouldBeDowned")]
    public static class MMT_BossKernelShouldBeDownedPatch
    {
        public static void Postfix(Pawn ___pawn, ref bool __result)
        {
            if (__result && MMTBossKernelUtil.HasKernel(___pawn) && !___pawn.Destroyed)
                __result = false;
        }
    }
}
