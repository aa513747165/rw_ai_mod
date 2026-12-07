using System.Reflection;
using HarmonyLib;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// GCF（Giant Creature Framework）自带顶部 Boss 血条屏蔽（软兼容：GCF 缺席静默）。
    /// GCF 的 GiantBossHealthBarHUD 没有关闭开关——RigDef.healthBarDef 留空也会经 ResolveStyleDef
    /// 三级回退到默认样式，无法纯 XML 禁用，因此经反射补丁其静态方法 ShouldDisplayBossHealthBar
    /// 恒 false，游戏内只显示 MMT 的 BossHud（Quests/BossHud.cs）。
    /// 影响面：GCF 的逐 Boss 顶部血条不再追踪/绘制；GCF 竞技场军队聚合条不经过该方法，不受影响。
    /// </summary>
    public static class GcfBossBarSuppression
    {
        public static void TryPatch(Harmony harmony)
        {
            var hudType = AccessTools.TypeByName("GiantCreatureFramework.GiantBossHealthBarHUD");
            if (hudType == null)
            {
                return;
            }
            MethodInfo target = AccessTools.Method(hudType, "ShouldDisplayBossHealthBar");
            if (target == null)
            {
                Log.Warning("[myModeTest] GCF 血条屏蔽：未找到 ShouldDisplayBossHealthBar，跳过（GCF 版本可能变更）。");
                return;
            }
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(GcfBossBarSuppression), nameof(Prefix)));
            Log.Message("[myModeTest] 已屏蔽 GCF 自带 Boss 血条，改由 MMT BossHud 显示。");
        }

        private static bool Prefix(ref bool __result)
        {
            __result = false;
            return false;
        }
    }
}
