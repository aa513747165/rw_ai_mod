using System;
using HarmonyLib;
using IsekaiLeveling;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    // 属性点与历练点绑定桥（2026-12-22）：
    // - 规则：玩家殖民者的 Isekai 六维属性点只由历练点绑定产出——历练池 talentPoints 每净增加 1 点，
    //   Isekai stats.availableStatPoints 同步 +1；原生升级经 DevAddLevel 发的 skillPointsPerLevel
    //   与特性额外属性点（GetBonusStatPoints）对玩家殖民者关闭，避免双份发点。原生星点已在
    //   IsekaiConstellationBridge 关闭（星座节点直接花历练池），初始按位阶预分配的六维保留不动。
    // - 结算方式：CompPawnProgress.statBoundTalentBaseline 记录已结算过的历练池余额，每次同步计算
    //   delta = talentPoints - baseline 并推进基线。delta > 0 且不在洗点抑制期才发属性点；
    //   消耗历练点（delta < 0）只推进基线、不扣属性点（六维加点与历练/星座加点互不冲销）。
    // - 洗点防刷与回退（用户口径「洗点属性点也回退、只防重发不扣已有属性」）：
    //   所有把已花掉点数退回历练池的操作（Isekai 星座 Respec/FullRespec/ResetToFresh、IOK 武学 Respec
    //   经 Award 的洞察退款、MO 遗忘自定义法术 ForgetForged 退款、旧档 IOK 洞察迁移）都在
    //   PushSuppress/PopSuppress 抑制期内完成，并在抑制期内调 SyncFromTalentPool 把退款增量吸收进基线，
    //   因此退款不会再次生成属性点，已加在六维上的属性保留不动。
    // - 重生宝珠（Isekai_RespecOrb，CompUseEffect_Respec）：原生会把六维重置回 5 并把退出的 spentPoints
    //   加回 availableStatPoints、同时 FullRespec 退星座点进历练池。MMT 口径下退出的六维点数不回属性池，
    //   而是转成历练点并入 talentPoints（未分配的属性点保持原样不动），由本桥 Postfix 完成转换并提示。
    public static class IsekaiStatPointBridge
    {
        [ThreadStatic] private static int s_suppressCount;

        public static void PushSuppress()
        {
            s_suppressCount++;
        }

        public static void PopSuppress()
        {
            if (s_suppressCount > 0)
                s_suppressCount--;
        }

        public static bool IsSuppressed => s_suppressCount > 0;

        /// <summary>按当前历练池与结算基线的差额同步属性点。任何 talentPoints 读写边界、周期同步均可安全调用。</summary>
        public static void SyncFromTalentPool(Pawn pawn)
        {
            if (!IsekaiConstellationBridge.IsPlayerPoolPawn(pawn, out CompPawnProgress mmt))
                return;

            int now = mmt.talentPoints;
            if (mmt.statBoundTalentBaseline < 0)
            {
                // 新角色或旧档首次升级到此版本：以当前池为基线，不补发历史历练点对应的属性点
                mmt.statBoundTalentBaseline = now;
                return;
            }

            int delta = now - mmt.statBoundTalentBaseline;
            mmt.statBoundTalentBaseline = now;
            if (s_suppressCount > 0 || delta <= 0)
                return;

            GrantStatPoints(pawn, delta);
        }

        private static void GrantStatPoints(Pawn pawn, int amount)
        {
            IsekaiComponent ic = pawn.GetComp<IsekaiComponent>();
            if (ic?.stats == null || amount <= 0)
                return;
            long sum = (long)Math.Max(0, ic.stats.availableStatPoints) + amount;
            ic.stats.availableStatPoints = sum > int.MaxValue ? int.MaxValue : (int)sum;
            ic.InvalidateStatCache();
        }

        /// <summary>DevAddLevel 前保存六维、未分配属性点与自动分配开关快照，用于屏蔽原生升级属性点与自动分配副作用。</summary>
        public sealed class NativeStatSnapshot
        {
            public int str, dex, vit, intel, wis, cha, available;
            public bool autoDistributeStats;

            public static NativeStatSnapshot Capture(IsekaiStatAllocation stats)
            {
                return new NativeStatSnapshot
                {
                    str = stats.strength,
                    dex = stats.dexterity,
                    vit = stats.vitality,
                    intel = stats.intelligence,
                    wis = stats.wisdom,
                    cha = stats.charisma,
                    available = stats.availableStatPoints,
                };
            }

            public void Restore(IsekaiStatAllocation stats)
            {
                stats.strength = str;
                stats.dexterity = dex;
                stats.vitality = vit;
                stats.intelligence = intel;
                stats.wisdom = wis;
                stats.charisma = cha;
                stats.availableStatPoints = available;
            }
        }
    }

    /// <summary>玩家殖民者调用 DevAddLevel（Dev 按钮/外部 mod）时，屏蔽原生 skillPointsPerLevel、特性属性点与自动分配扣点/空转。</summary>
    [HarmonyPatch(typeof(IsekaiComponent), nameof(IsekaiComponent.DevAddLevel))]
    public static class Patch_StatBind_BlockNativeDevLevelStats
    {
        public static void Prefix(IsekaiComponent __instance, out IsekaiStatPointBridge.NativeStatSnapshot __state)
        {
            __state = null;
            if (__instance?.stats != null && IsekaiConstellationBridge.IsPlayerPoolPawn(__instance.Pawn, out _))
            {
                __state = IsekaiStatPointBridge.NativeStatSnapshot.Capture(__instance.stats);
                __state.autoDistributeStats = __instance.autoDistributeStats;
                // 防止 DevAddLevel 内部在快照还原前先跑 AutoDistributeByClass（满 cap 时按 availableStatPoints*6 空跑循环）
                __instance.autoDistributeStats = false;
            }
        }

        public static void Postfix(IsekaiComponent __instance, IsekaiStatPointBridge.NativeStatSnapshot __state)
        {
            if (__state != null && __instance != null)
            {
                if (__instance.stats != null)
                    __state.Restore(__instance.stats);
                __instance.autoDistributeStats = __state.autoDistributeStats;
                __instance.InvalidateStatCache();
            }
        }
    }

    /// <summary>重生宝珠洗六维：玩家殖民者被原生退回属性池的六维加点改退到历练池，且本次退款不重复发属性点。</summary>
    [HarmonyPatch(typeof(CompUseEffect_Respec), nameof(CompUseEffect_Respec.DoEffect))]
    public static class Patch_StatBind_RespecOrbConvert
    {
        public static void Prefix(Pawn usedBy, out int __state)
        {
            __state = -1;
            if (IsekaiConstellationBridge.IsPlayerPoolPawn(usedBy, out _))
            {
                IsekaiStatPointBridge.PushSuppress();
                __state = usedBy.GetComp<IsekaiComponent>()?.stats?.availableStatPoints ?? 0;
            }
        }

        public static void Postfix(Pawn usedBy, int __state)
        {
            if (__state < 0)
                return;
            try
            {
                IsekaiComponent ic = usedBy?.GetComp<IsekaiComponent>();
                CompPawnProgress mmt = CompPawnProgress.Get(usedBy);
                if (ic?.stats == null || mmt == null)
                    return;

                int afterAvail = ic.stats.availableStatPoints;
                int refundedStat = Mathf.Max(0, afterAvail - __state);
                if (refundedStat > 0)
                {
                    // 原生刚把 spentPoints 加进 availableStatPoints：还原未分配属性点，改把这部分退进历练池
                    ic.stats.availableStatPoints = __state;
                    mmt.talentPoints += refundedStat;
                    ic.InvalidateStatCache();
                }

                // 仍在抑制期内：SyncPoolForPawn 镜像 tracker.availablePoints，SyncFromTalentPool 把退款并入基线不发点
                IsekaiConstellationBridge.SyncPoolForPawn(usedBy);
                IsekaiStatPointBridge.SyncFromTalentPool(usedBy);

                Messages.Message(
                    usedBy.LabelShort + " 使用重生宝珠：已加六维退回 " + refundedStat
                    + " 点并转入历练池（含星座洗点退款，当前可用历练点共 " + mmt.talentPoints + " 点；上方原生提示中的属性点亦已并入历练池）。",
                    usedBy, MessageTypeDefOf.PositiveEvent, false);
            }
            finally
            {
                IsekaiStatPointBridge.PopSuppress();
            }
        }
    }
}
