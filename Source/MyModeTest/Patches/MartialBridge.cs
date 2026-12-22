using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    // IOK（MANA ODYSSEY: MARTIAL ARTS UNLIMITED，硬依赖）桥总入口（mmt-martial-compat-design.md §2.2）：
    // 探测 IsekaiOverkill.Arts.Body 成员句柄 + 共用 API + 练武 XP 钩子。
    // public 类型直接 typeof（硬依赖），private 成员走 AccessTools；探测失败只记日志、各桥整体停用。
    // 一切分流只作用玩家派系（IOK 原生逻辑对 NPC 一字不动）。

    public static class MartialBridge
    {
        /// <summary>体术满阶（MO CoreStage 共 18 阶：0~17）。</summary>
        public const int MaxStage = 17;

        // 练武历练 XP 数值锚点（设计文档 §五，对标冥想 8/次、施法 15+10×tier）
        private const float XpPerCombatStep = 1f;   // 战斗每次成功招式
        private const float XpPerTrainHour = 4f;    // 训练/对练每小时

        private static bool patched;
        private static HediffDef awakeningHediff;

        /// <summary>IOK Body comp 类型（硬依赖直接引用）。</summary>
        public static readonly Type BodyType = typeof(IsekaiOverkill.Arts.Body);

        private static FieldInfo practiceField;

        /// <summary>桥探测成功才挂补丁；任何失败只记日志。</summary>
        public static void TryPatch(Harmony harmony)
        {
            if (patched || harmony == null)
            {
                return;
            }
            try
            {
                practiceField = AccessTools.Field(BodyType, "Practice");
                MethodInfo temper = AccessTools.Method(BodyType, "Temper");
                if (practiceField == null || temper == null)
                {
                    Log.Warning("[myModeTest] IOK 桥：Body.Practice/Temper 缺失（IOK 版本变动？），武术整合停用。");
                    return;
                }
                awakeningHediff = DefDatabase<HediffDef>.GetNamedSilentFail("MMT_Talent_G_Martial");
                if (awakeningHediff == null)
                {
                    Log.Warning("[myModeTest] IOK 桥：MMT_Talent_G_Martial 缺失（天赋树生成物未更新？），页签放行不可用。");
                }
                harmony.Patch(temper, postfix: new HarmonyMethod(typeof(MartialBridge), nameof(TemperXpPostfix)));
                patched = true;
                Log.Message("[myModeTest] IOK 武术桥已应用（练武历练 XP 钩子）。");
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] IOK 桥补丁失败：" + e);
            }
        }

        public static bool Available => patched;

        /// <summary>取 pawn 的 IOK Body comp（IOK 给全部 Humanlike 挂，取不到返回 null）。</summary>
        public static ThingComp BodyOf(Pawn pawn)
        {
            if (pawn == null)
            {
                return null;
            }
            List<ThingComp> comps = pawn.AllComps;
            for (int i = 0; i < comps.Count; i++)
            {
                if (comps[i].GetType() == BodyType)
                {
                    return comps[i];
                }
            }
            return null;
        }

        /// <summary>是否玩家派系成员（桥分流唯一判据）。</summary>
        public static bool IsColonist(Pawn pawn)
        {
            return pawn?.Faction != null && pawn.Faction.IsPlayer;
        }

        /// <summary>武术觉醒：通用历练树「武术觉醒」节点（G_Martial）解锁后挂上的节点 hediff（生成物 MMT_Talent_G_Martial）。</summary>
        public static bool HasMartialAwakening(Pawn pawn)
        {
            return awakeningHediff != null && pawn?.health != null
                && pawn.health.hediffSet.HasHediff(awakeningHediff);
        }

        /// <summary>体术阶段上限（MMT 凭证门禁口径，替代 IOK 原生全局威胁封顶）。</summary>
        public static int MartialStageCap(Pawn pawn)
        {
            CompPawnProgress comp = CompPawnProgress.Get(pawn);
            return comp?.martialStageCap ?? 0;
        }

        /// <summary>当前 cap 下 Practice 的上限值（镜像 IOK Temper 原生钳制口径）。</summary>
        public static float PracticeTopForCap(int cap)
        {
            if (cap >= MaxStage)
            {
                return float.MaxValue;
            }
            return ManaOdyssey.Core.CoreStage.HoursTo(cap + 1) - 0.01f;
        }

        /// <summary>Practice 是否已顶到当前 cap 上限（体术突破可用条件）。</summary>
        public static bool PracticeAtCapTop(Pawn pawn)
        {
            ThingComp body = BodyOf(pawn);
            if (body == null)
            {
                return false;
            }
            int cap = MartialStageCap(pawn);
            if (cap >= MaxStage)
            {
                return false;
            }
            float practice = 0f;
            try
            {
                practice = practiceField != null && practiceField.GetValue(body) is float f ? f : 0f;
            }
            catch (Exception)
            {
                return false;
            }
            return practice >= PracticeTopForCap(cap) - 0.001f;
        }

        /// <summary>体术突破：cap+1（IOK 的 Temper 封顶随 StageCapFor 桥自动放行，无需直写 Practice）。</summary>
        public static bool TryMartialBreakthrough(Pawn pawn, out string failReason)
        {
            failReason = null;
            if (!patched)
            {
                failReason = "IOK 桥未就绪";
                return false;
            }
            if (!HasMartialAwakening(pawn))
            {
                failReason = "尚未觉醒武术（历练天赋树）";
                return false;
            }
            CompPawnProgress comp = CompPawnProgress.Get(pawn);
            if (comp == null)
            {
                failReason = "无历练组件";
                return false;
            }
            if (comp.martialStageCap >= MaxStage)
            {
                failReason = "体术已至顶阶";
                return false;
            }
            if (!PracticeAtCapTop(pawn))
            {
                failReason = "淬体进度未达当前阶段上限";
                return false;
            }
            comp.martialStageCap++;
            return true;
        }

        /// <summary>练武 XP 钩子：Temper 是 IOK 训练/对练/战斗招式唯一增长出口，postfix 给历练 XP。</summary>
        private static void TemperXpPostfix(object __instance, float hours, bool combat)
        {
            ThingComp body = __instance as ThingComp;
            Pawn pawn = body?.parent as Pawn;
            if (!IsColonist(pawn))
            {
                return;
            }
            CompPawnProgress comp = CompPawnProgress.Get(pawn);
            if (comp == null)
            {
                return;
            }
            comp.AddXp(combat ? XpPerCombatStep : XpPerTrainHour * hours);
        }
    }
}
