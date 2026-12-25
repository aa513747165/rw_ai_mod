using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 静默化世界生成/DEV 快速开档阶段的 Faction.OfPlayer 空指针报错。
    /// 原版 get_OfPlayer 在玩家派系尚未创建时打红字 "Could not find player faction." 并返回 null；
    /// 此时其它 mod（如 DroneTest / EliteRaidPlus 的击杀生命周期钩子）在派系领袖生成的老年伤病模拟击杀里访问
    /// Faction.OfPlayer 就会刷红字。原方法日志后本来也返回 null，故在取不到玩家派系时直接返回 null 跳过原方法，
    /// 行为完全一致（返回值同为 null），正常游戏内玩家派系存在时不拦截、不产生影响。
    /// </summary>
    [HarmonyPatch(typeof(Faction), "get_OfPlayer")]
    public static class PlayerFactionGetterSafetyPatch
    {
        public static bool Prefix(ref Faction __result)
        {
            Faction silent = Faction.OfPlayerSilentFail;
            if (silent == null)
            {
                __result = null;
                return false;
            }
            return true;
        }
    }
}
