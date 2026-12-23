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
    // attuneKind 屏蔽：MO 在 Kind getter 里按自身种子懒 roll 亲和槽数（独立于 Roll()），
    // 不拦的话非法师殖民者 ~80% 落成 Single → 凭空 1 个亲和槽；prefix 强制 Unattuned(0)=0 槽，
    // 觉醒路径 GrantAffinity 已会把 0 改写为 Single，互不影响。
    // GainSlot 屏蔽（2026-12-02 需求）：MO 冥想有小概率 GainSlot 直接升 attuneKind 扩亲和槽
    // （仅对玩家派系生效，绕开凭证调谐体系），prefix 拦截——殖民者扩槽只走职业凭证调谐。
    // 另含 MO 原生面板入口路由（2026-12-02 改）：未解锁亲和的殖民者隐藏 MO Mana 页签
    // （统一走 MMT 历练天赋 gizmo）；已解锁亲和（AttunedCount>0）的觉醒者放行——
    // 历练页签不再隐藏，两页签并存：历练页签开 MMT 历练天赋树，Mana 页签开 MO 图鉴/亲和树。

    public static class ManaColonistRng
    {
        private static bool patched;
        private static FieldInfo mageField;
        private static FieldInfo affinityField;
        private static FieldInfo refinedField;
        private static FieldInfo rolledField;
        private static FieldInfo attuneKindField;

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
                MethodInfo gainSlot = AccessTools.Method(coreType, "GainSlot");
                mageField = AccessTools.Field(coreType, "mage");
                affinityField = AccessTools.Field(coreType, "affinity");
                refinedField = AccessTools.Field(coreType, "refined");
                rolledField = AccessTools.Field(coreType, "rolled");
                attuneKindField = AccessTools.Field(coreType, "attuneKind");
                MethodInfo kindGetter = AccessTools.PropertyGetter(coreType, "Kind");
                MethodInfo affinitySlotsGetter = AccessTools.PropertyGetter(coreType, "AffinitySlots");
                MethodInfo syncTraits = AccessTools.Method(coreType, "SyncTraits");
                MethodInfo postExpose = AccessTools.Method(coreType, "PostExposeData");
                if (roll == null || attuneRandom == null || gainSlot == null || mageField == null || affinityField == null
                    || refinedField == null || rolledField == null || attuneKindField == null || kindGetter == null
                    || syncTraits == null || postExpose == null)
                {
                    Log.Warning("[myModeTest] 殖民者 RNG 屏蔽：MO 成员缺失（版本变动？），跳过。");
                    return;
                }
                harmony.Patch(roll,
                    prefix: new HarmonyMethod(typeof(ManaColonistRng), nameof(RollPrefix)),
                    postfix: new HarmonyMethod(typeof(ManaColonistRng), nameof(RollPostfix)));
                harmony.Patch(attuneRandom, prefix: new HarmonyMethod(typeof(ManaColonistRng), nameof(AttuneRandomPrefix)));
                harmony.Patch(kindGetter, prefix: new HarmonyMethod(typeof(ManaColonistRng), nameof(KindPrefix)));
                harmony.Patch(syncTraits, postfix: new HarmonyMethod(typeof(ManaColonistRng), nameof(SyncTraitsKindPostfix)));
                harmony.Patch(postExpose, postfix: new HarmonyMethod(typeof(ManaColonistRng), nameof(SyncTraitsKindPostfix)));
                if (affinitySlotsGetter != null)
                    harmony.Patch(affinitySlotsGetter, postfix: new HarmonyMethod(typeof(ManaColonistRng), nameof(AffinitySlotsPostfix)));
                else
                    Log.Warning("[myModeTest] MO 槽位门禁：AffinitySlots getter 未找到，特质可能多送亲和槽。");
                harmony.Patch(gainSlot, prefix: new HarmonyMethod(typeof(ManaColonistRng), nameof(GainSlotPrefix)));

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

        /// <summary>GainSlot() prefix：殖民者冥想不再随机扩亲和槽（2026-12-02 用户确认拦截）——
        /// MO 原生 GainSlot 只服务玩家派系（NextSlotHours 对其他派系返回 0），这里整条掐掉，
        /// 扩槽只走职业凭证调谐（extraSlots，上限 ManaOdysseyBridge.MaxExtraSlots）。</summary>
        private static bool GainSlotPrefix(object __instance)
        {
            return !IsColonist(__instance);
        }

        /// <summary>Kind getter prefix：非法师殖民者强制 attuneKind=Unattuned(0)（亲和槽恒 0）。
        /// MO 的 attuneKind 在 Kind getter 里按自身种子（0x534c4f54）懒 roll，独立于 Roll()，
        /// RollPostfix 管不到——不拦的话被洗成非法师的殖民者首次问 Kind 时 ~80% 落成 Single，
        /// 凭空显示 1 个亲和槽（2026-12-01 用户报告「正常应该都是 0」）。
        /// 前置写字段让 getter 本体直接返回 Unattuned（每次调用都写，读档/顺序无关）；
        /// 觉醒后 mage=true 本方法跳过，GrantAffinity 会把 0 改写为 Single（1 槽）+ 凭证扩 extraSlots。</summary>
        private static void KindPrefix(object __instance)
        {
            try
            {
                if (!IsColonist(__instance) || mageField.GetValue(__instance) is true)
                {
                    return;
                }
                attuneKindField.SetValue(__instance, 0);
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] Kind 屏蔽失败：" + e.Message);
            }
        }

        /// <summary>ITab_ManaCore.IsVisible postfix：未解锁亲和的殖民者隐藏 MO 原生面板入口
        /// （统一走 MMT 历练天赋 gizmo）；已解锁亲和（AttunedCount&gt;0）的觉醒者放行——
        /// 2026-12-02 起历练页签不再隐藏，两页签并存。
        /// 2026-12-22 IOK 兼容：IOK 的武术学校/身体页签挂在 Mana 页签内，武术觉醒者
        /// （MMT_Talent_G_Martial，随 MO 亲和节点解锁发放）同样放行，否则非法师武者永远打不开武术 UI。</summary>
        /// <summary>AffinitySlots postfix：玩家殖民者 MO 槽位默认 0，只走「调谐亲和槽」凭证的 extraSlots（与武术学派槽分开），
        /// 防止 MO SyncTraitSet 按特质 SlotOf 把 Kind 写成 Dual/Tri 白送槽位（曾致天赋觉醒 1 亲和却显示 1/2）。</summary>
        /// <summary>钉死玩家殖民者 attuneKind 底层字段为 mage?1:0——get_Kind/get_AffinitySlots 都很小会被 JIT 内联，
        /// 只改 __result 的 postfix 会被跳过；字段本身改成 mage?1:0 后，原生内联公式
        /// (Unattuned?0:Max(1,attuneKind))+extraSlots 自然算出「未觉醒 0+extra / 觉醒 1+extra」，不会再出 1/2。</summary>
        private static void SyncTraitsKindPostfix(object __instance)
        {
            try
            {
                PinAttuneKindField(__instance);
            }
            catch (Exception)
            {
                // 读写字段失败不阻断原逻辑
            }
        }

        private static void PinAttuneKindField(object __instance)
        {
            if (!IsColonist(__instance))
                return;
            bool mage = mageField.GetValue(__instance) is true;
            int target = mage ? 1 : 0;
            if (attuneKindField.GetValue(__instance) is int cur && cur != target)
                attuneKindField.SetValue(__instance, target);
        }

        private static void AffinitySlotsPostfix(object __instance, ref int __result)
        {
            try
            {
                if (!IsColonist(__instance))
                    return;
                PinAttuneKindField(__instance);
                Pawn pawn = (__instance as ThingComp)?.parent as Pawn;
                int moSlots = ManaOdysseyBridge.MoSlots(pawn);
                if (moSlots >= 0)
                    __result = moSlots;
            }
            catch (Exception)
            {
                // 异常时保持原返回值
            }
        }

        private static System.Reflection.PropertyInfo selThingProp;
        private static bool selThingPropSearched;

        private static void ItabVisiblePostfix(object __instance, ref bool __result)
        {
            if (!__result)
            {
                return;
            }
            try
            {
                ITab tab = __instance as ITab;
                if (tab == null)
                    return;
                if (!selThingPropSearched)
                {
                    selThingPropSearched = true;
                    selThingProp = AccessTools.Property(typeof(ITab), "SelThing");
                }
                Pawn pawn = selThingProp != null
                    ? selThingProp.GetValue(tab, null) as Pawn
                    : Traverse.Create(tab).Property("SelThing").GetValue<Thing>() as Pawn;
                if (pawn?.Faction != null && pawn.Faction.IsPlayer
                    && ManaOdysseyBridge.AttunedCount(pawn) <= 0
                    && !MartialBridge.HasMartialAwakening(pawn))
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
