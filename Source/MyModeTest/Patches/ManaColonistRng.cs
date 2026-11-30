using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    // 殖民者 RNG 屏蔽（mmt-mo-magic-panel-design.md §五，需求 7）：
    // 玩家派系小人不参与 MO 出生法师/亲和 roll，也不用 AttuneRandom（只能走天赋树定向觉醒）；
    // 敌人逻辑完全不变。招募/俘虏转化的敌方法师：Roll 在其敌对时已发生，保留法师身份（视为特性）。
    // 另含 MO 原生面板入口屏蔽（需求 6）：MO 的图鉴/树窗口只经 MMT 魔法面板 gizmo 路由打开。

    public static class ManaColonistRng
    {
        private static bool patched;
        private static FieldInfo mageField;
        private static FieldInfo affinityField;
        private static FieldInfo refinedField;
        private static FieldInfo rolledField;

        /// <summary>桥探测成功才挂载；任何失败只记日志。</summary>
        public static void TryPatch(Harmony harmony)
        {
            if (patched || harmony == null || !ManaOdysseyBridge.Available)
            {
                return;
            }
            try
            {
                Type coreType = ManaOdysseyBridge.CoreType;
                MethodInfo roll = AccessTools.Method(coreType, "Roll");
                MethodInfo attuneRandom = AccessTools.Method(coreType, "AttuneRandom");
                mageField = AccessTools.Field(coreType, "mage");
                affinityField = AccessTools.Field(coreType, "affinity");
                refinedField = AccessTools.Field(coreType, "refined");
                rolledField = AccessTools.Field(coreType, "rolled");
                if (roll == null || attuneRandom == null || mageField == null || affinityField == null || refinedField == null || rolledField == null)
                {
                    Log.Warning("[myModeTest] 殖民者 RNG 屏蔽：MO 成员缺失（版本变动？），跳过。");
                    return;
                }
                harmony.Patch(roll,
                    prefix: new HarmonyMethod(typeof(ManaColonistRng), nameof(RollPrefix)),
                    postfix: new HarmonyMethod(typeof(ManaColonistRng), nameof(RollPostfix)));
                harmony.Patch(attuneRandom, prefix: new HarmonyMethod(typeof(ManaColonistRng), nameof(AttuneRandomPrefix)));

                Type itab = GenTypes.GetTypeInAnyAssembly("ManaOdyssey.Hud.ITab_ManaCore");
                MethodInfo isVisible = AccessTools.PropertyGetter(itab, "IsVisible");
                if (isVisible != null)
                {
                    harmony.Patch(isVisible, postfix: new HarmonyMethod(typeof(ManaColonistRng), nameof(ItabVisiblePostfix)));
                }
                else
                {
                    Log.Warning("[myModeTest] MO 面板入口屏蔽：ITab_ManaCore.IsVisible 未找到，跳过（MO 双入口仍在）。");
                }
                patched = true;
                Log.Message("[myModeTest] 殖民者 RNG 屏蔽与 MO 面板路由已应用。");
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] 殖民者 RNG 屏蔽补丁失败：" + e);
            }
        }

        private static bool IsColonist(object core)
        {
            ThingComp comp = core as ThingComp;
            Pawn pawn = comp?.parent as Pawn;
            return pawn?.Faction != null && pawn.Faction.IsPlayer;
        }

        /// <summary>Roll() prefix：记录调用前是否已 rolled——MO 的 IsMage/SyncTraits/Awaken 每次都会调 Roll()
        /// （已 rolled 时本体直接 return），postfix 只能在本体真正跑过的那次屏蔽，否则会把天赋树觉醒写的 mage 当场抹掉。</summary>
        private static void RollPrefix(object __instance, out bool __state)
        {
            __state = false;
            try
            {
                __state = rolledField.GetValue(__instance) is true;
            }
            catch (Exception)
            {
                // 读不到按未 rolled 处理（屏蔽一次无害）
            }
        }

        /// <summary>Roll() postfix：仅本体真正执行的那一次（__state==false）对玩家派系小人强制非法师；
        /// 已 rolled 的空调用（Awaken/SyncTraits/IsMage 每次访问都触发）一律放行。</summary>
        private static void RollPostfix(object __instance, bool __state)
        {
            try
            {
                if (__state || !IsColonist(__instance))
                {
                    return;
                }
                mageField.SetValue(__instance, false);
                affinityField.SetValue(__instance, null);
                refinedField.SetValue(__instance, 0f);
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] Roll 屏蔽失败：" + e.Message);
            }
        }

        /// <summary>AttuneRandom() prefix：殖民者空槽不做 RNG 填充（只能走天赋树定向觉醒）；敌人原样。</summary>
        private static bool AttuneRandomPrefix(object __instance, ref string __result)
        {
            if (IsColonist(__instance))
            {
                __result = null;
                return false;
            }
            return true;
        }

        /// <summary>ITab_ManaCore.IsVisible postfix：玩家殖民者隐藏 MO 原生面板入口（统一走 MMT 魔法面板 gizmo）。</summary>
        private static void ItabVisiblePostfix(object __instance, ref bool __result)
        {
            if (!__result)
            {
                return;
            }
            try
            {
                ITab tab = __instance as ITab;
                Pawn pawn = tab == null ? null : Traverse.Create(tab).Property("SelThing").GetValue<Thing>() as Pawn;
                if (pawn?.Faction != null && pawn.Faction.IsPlayer)
                {
                    __result = false;
                }
            }
            catch (Exception)
            {
                // 反射异常不挡原逻辑
            }
        }
    }
}
