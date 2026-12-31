using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// Nivarian Race: MotherShip（packageId local.nivarian.mothership.commander）AutoBuilder 建筑 ConfigErrors 软兼容。
    /// 研究 techLevel 与幽灵装备 smeltable 由 MMT_Patch_NMCConfigFix.xml 处理；
    /// 这里处理 Nivarian 的 DefGenerator_Patch 在 DefGenerator.GenerateImpliedDefs_PreResolve 后置补丁中
    /// 运行时动态生成（不在 XML 中，XML 补丁打不到）的 Nivarian_AutoBuilder_NMC_NutrientEnergyTower：
    /// 该副本继承原能源塔的 Impassable + fillPercent 0.65 + 玩家可建造，触发原版
    /// "impassable, player-buildable building that can be shot/seen over."。
    /// 这里只置原版专用豁免字段 disableImpassableShotOverConfigError=true，不改变通行/掩体/射击判定。
    /// </summary>
    public static class NMCAutoBuilderConfigFixCompat
    {
        private const string AutoBuilderTowerDefName = "Nivarian_AutoBuilder_NMC_NutrientEnergyTower";

        public static void TryPatch(Harmony harmony)
        {
            if (harmony == null || ModLister.GetModWithIdentifier("local.nivarian.mothership.commander") == null)
                return;

            try
            {
                MethodInfo genMethod = AccessTools.Method(typeof(DefGenerator), "GenerateImpliedDefs_PreResolve", new Type[] { typeof(bool) });
                if (genMethod == null)
                    return;
                // Priority.Last 确保排在 Nivarian 自身默认优先级 Postfix（生成 AutoBuilder Def）之后执行
                HarmonyMethod postfix = new HarmonyMethod(typeof(NMCAutoBuilderConfigFixCompat), nameof(Postfix));
                postfix.priority = Priority.Last;
                harmony.Patch(genMethod, postfix: postfix);
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] MotherShip AutoBuilder 建筑配置修复补丁失败：" + ex.Message);
            }
        }

        public static void Postfix()
        {
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def != null && def.defName == AutoBuilderTowerDefName && !def.disableImpassableShotOverConfigError)
                    def.disableImpassableShotOverConfigError = true;
            }
        }
    }
}
