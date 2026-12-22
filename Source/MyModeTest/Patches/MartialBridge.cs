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
        private static FieldInfo schoolsField;
        private static MethodInfo respecSchoolMethod;
        private static FieldInfo slotsField;
        private static FieldInfo slotTimeField;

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
                MethodInfo earn = AccessTools.Method(BodyType, "Earn");
                MethodInfo getGizmos = AccessTools.Method(BodyType, "CompGetGizmosExtra");
                MethodInfo postSpawn = AccessTools.Method(BodyType, "PostSpawnSetup");
                Type martialAutoType = BodyType.Assembly.GetType("IsekaiOverkill.Arts.MartialAuto");
                MethodInfo martialThink = martialAutoType == null ? null : AccessTools.Method(martialAutoType, "Think");
                Type reactionType = BodyType.Assembly.GetType("IsekaiOverkill.Arts.ReactionCombat");
                MethodInfo tryReact = reactionType == null ? null : AccessTools.Method(reactionType, "TryReact");
                MethodInfo reactAttempt = reactionType == null ? null : AccessTools.Method(reactionType, "Attempt");
                MethodInfo slotsGetter = AccessTools.PropertyGetter(BodyType, "Slots");
                MethodInfo slotLengthGetter = AccessTools.PropertyGetter(BodyType, "SlotLength");
                MethodInfo slotHintGetter = AccessTools.PropertyGetter(BodyType, "SlotHint");
                slotsField = AccessTools.Field(BodyType, "slots");
                slotTimeField = AccessTools.Field(BodyType, "slotTime");
                if (practiceField == null || temper == null || earn == null || getGizmos == null || postSpawn == null
                    || martialThink == null || tryReact == null || reactAttempt == null
                    || slotsGetter == null || slotLengthGetter == null || slotHintGetter == null || slotsField == null)
                {
                    Log.Warning("[myModeTest] IOK 桥：Body/MartialAuto/ReactionCombat 核心成员（Practice/Temper/CompGetGizmosExtra/PostSpawnSetup/Think/TryReact/Attempt/Slots）缺失（IOK 版本变动？），武术整合停用。");
                    return;
                }
                // 注意：此处处于 Mod 构造函数阶段，XML Def 尚未加载，不能在这里查 HediffDef；
                // awakeningHediff 统一在 HasMartialAwakening/RevokeMartialAwakening 中惰性查找。
                harmony.Patch(temper, postfix: new HarmonyMethod(typeof(MartialBridge), nameof(TemperXpPostfix)));
                harmony.Patch(earn, postfix: new HarmonyMethod(typeof(MartialBridge), nameof(EarnSlotResetPostfix)));
                harmony.Patch(getGizmos, postfix: new HarmonyMethod(typeof(MartialBridge), nameof(CompGetGizmosExtraPostfix)));
                harmony.Patch(postSpawn, prefix: new HarmonyMethod(typeof(MartialBridge), nameof(PostSpawnSetupPrefix)));
                harmony.Patch(martialThink, prefix: new HarmonyMethod(typeof(MartialBridge), nameof(MartialAutoThinkPrefix)));
                harmony.Patch(tryReact, prefix: new HarmonyMethod(typeof(MartialBridge), nameof(ReactionTryReactPrefix)));
                harmony.Patch(reactAttempt, prefix: new HarmonyMethod(typeof(MartialBridge), nameof(ReactionAttemptPrefix)));
                harmony.Patch(slotsGetter, postfix: new HarmonyMethod(typeof(MartialBridge), nameof(BodySlotsPostfix)));
                harmony.Patch(slotLengthGetter, prefix: new HarmonyMethod(typeof(MartialBridge), nameof(BodySlotLengthPrefix)));
                harmony.Patch(slotHintGetter, postfix: new HarmonyMethod(typeof(MartialBridge), nameof(BodySlotHintPostfix)));
                patched = true;
                Log.Message("[myModeTest] IOK 武术桥已应用（练武历练 XP 钩子 + 武术觉醒前无默认技能门禁 + 学派槽统一凭证门禁）。");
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

        /// <summary>武术觉醒：解锁星座树任一 MO 亲和觉醒节点时同步挂上的 hediff（独立武术节点已移除）。</summary>
        public static bool HasMartialAwakening(Pawn pawn)
        {
            if (awakeningHediff == null)
                awakeningHediff = DefDatabase<HediffDef>.GetNamedSilentFail("MMT_Talent_G_Martial");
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
                failReason = "尚未觉醒武术（需先点亮星座树任意 MO 亲和觉醒节点）";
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

        /// <summary>洗点回退（星座桥专用）：移除武术觉醒 hediff MMT_Talent_G_Martial，并用 IOK 原生 Respec(seal)
        /// 洗掉全部已开武学学派及其招式/强化（原生 half-refund 经 Award 发放，由 MartialPointsBridge 自动并入统一历练池）。
        /// 保留靠训练时间攒的 Practice/Stage 与已突破的 martialStageCap（非历练池点数购买）。返回洗掉学派数。</summary>
        public static int RevokeMartialAwakening(Pawn pawn)
        {
            if (pawn == null)
                return 0;
            if (awakeningHediff == null)
                awakeningHediff = DefDatabase<HediffDef>.GetNamedSilentFail("MMT_Talent_G_Martial");
            if (awakeningHediff != null && pawn.health?.hediffSet != null)
            {
                for (int i = pawn.health.hediffSet.hediffs.Count - 1; i >= 0; i--)
                {
                    Hediff h = pawn.health.hediffSet.hediffs[i];
                    if (h?.def == awakeningHediff)
                        pawn.health.RemoveHediff(h);
                }
            }

            ThingComp body = BodyOf(pawn);
            if (body == null)
                return 0;
            try
            {
                if (schoolsField == null)
                    schoolsField = AccessTools.Field(BodyType, "schools");
                if (respecSchoolMethod == null)
                    respecSchoolMethod = AccessTools.Method(BodyType, "Respec", new[] { typeof(string), typeof(int).MakeByRefType() });
                if (schoolsField?.GetValue(body) is not List<string> rawSchools || respecSchoolMethod == null)
                    return 0;

                List<string> snapshot = new List<string>(rawSchools);
                int done = 0;
                foreach (string seal in snapshot)
                {
                    if (string.IsNullOrEmpty(seal))
                        continue;
                    object[] args = { seal, 0 };
                    if (respecSchoolMethod.Invoke(body, args) is bool ok && ok)
                        done++;
                }
                return done;
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] IOK 武术洗点回退学派失败：" + e);
                return 0;
            }
        }

        /// <summary>武术觉醒门禁（未解锁武术就不该有默认技能）：IOK 对玩家殖民者的 CompGetGizmosExtra
        /// 只会吐 StaminaGizmo 体力条 + MartialCommands 招式/训练按钮，未觉醒时整组清空返回空列表；
        /// NPC 与非玩家派系原样放行。</summary>
        private static IEnumerable<Gizmo> CompGetGizmosExtraPostfix(IEnumerable<Gizmo> __result, ThingComp __instance)
        {
            if (__result == null)
            {
                return null;
            }
            try
            {
                Pawn pawn = __instance?.parent as Pawn;
                if (!IsColonist(pawn))
                {
                    return __result;
                }
                // get_Slots 仅 7 字节会被 JIT 内联成直接读 slots 字段，必须让底层 slots 字段本身保持正确值
                SyncSchoolSlots(pawn);
                if (HasMartialAwakening(pawn))
                {
                    return __result;
                }
                return new List<Gizmo>();
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] IOK 武术 gizmo 觉醒门禁异常（本次放行原列表）：" + e.Message);
                return __result;
            }
        }

        /// <summary>出生随机播种门禁：IOK PostSpawnSetup 会给约两成玩家殖民者白送随机学派页、招式与初始 Practice
        /// （经 OpenPage 绕过 SchoolBlock 直接进 schools）。未走 MMT 觉醒的玩家派系跳过整段随机播种；NPC 原生不变。</summary>
        private static bool PostSpawnSetupPrefix(ThingComp __instance)
        {
            try
            {
                if (IsColonist(__instance?.parent as Pawn))
                    return false;
            }
            catch (Exception)
            {
                // 异常时放行原生
            }
            return true;
        }

        /// <summary>自动出招门禁：未觉醒的玩家殖民者即使旧档/招募时自带已学招式，也不在战斗里自动释放。</summary>
        private static bool MartialAutoThinkPrefix(IsekaiOverkill.Arts.Body b, ref bool __result)
        {
            try
            {
                if (b != null && IsColonist(b.parent as Pawn) && !HasMartialAwakening(b.parent as Pawn))
                {
                    __result = false;
                    return false;
                }
            }
            catch (Exception)
            {
                // 异常时放行原生
            }
            return true;
        }

        /// <summary>反击门禁：未觉醒的玩家殖民者不触发 IOK 武术反击（TryReact 返回 bool?，null 表示不反应）。</summary>
        private static bool ReactionTryReactPrefix(IsekaiOverkill.Arts.Body body, ref bool? __result)
        {
            try
            {
                if (body != null && IsColonist(body.parent as Pawn) && !HasMartialAwakening(body.parent as Pawn))
                {
                    __result = null;
                    return false;
                }
            }
            catch (Exception)
            {
                // 异常时放行原生
            }
            return true;
        }

        /// <summary>反击执行门禁：同 ReactionTryReactPrefix，兜住直接走 Attempt 的调用。</summary>
        private static bool ReactionAttemptPrefix(IsekaiOverkill.Arts.Body body, ref bool? __result)
        {
            try
            {
                if (body != null && IsColonist(body.parent as Pawn) && !HasMartialAwakening(body.parent as Pawn))
                {
                    __result = null;
                    return false;
                }
            }
            catch (Exception)
            {
                // 异常时放行原生
            }
            return true;
        }

        /// <summary>玩家殖民者 IOK 学派槽位数（与 MO 亲和槽分别计数）：武术觉醒默认 1 槽 + 武术专属凭证调谐额外槽
        /// martialExtraSlots（上限 +3，总上限 4，不吃 MO 的 extraSlots）；未觉醒 0 基础槽。非玩家返回 -1 由调用方放行原生。</summary>
        public static int SchoolSlots(Pawn pawn)
        {
            if (!IsColonist(pawn))
                return -1;
            int extra = Math.Max(0, Math.Min(ManaOdysseyBridge.MaxExtraSlots, MartialExtraSlots(pawn)));
            return Math.Min(1 + ManaOdysseyBridge.MaxExtraSlots, (HasMartialAwakening(pawn) ? 1 : 0) + extra);
        }

        /// <summary>武术学派专属额外槽（存于 CompPawnProgress.martialExtraSlots，随档序列化，与 MO extraSlots 独立）。</summary>
        public static int MartialExtraSlots(Pawn pawn)
        {
            CompPawnProgress progress = CompPawnProgress.Get(pawn);
            return progress != null ? progress.martialExtraSlots : 0;
        }

        /// <summary>凭证调谐武术学派额外槽 +1 并立即同步 IOK slots 字段（只校验条件与改值，扣凭证由调用方 DoMartialTune 负责）。</summary>
        public static bool TryAddSchoolSlot(Pawn pawn, out string failReason)
        {
            failReason = null;
            if (!IsColonist(pawn) || !HasMartialAwakening(pawn))
            {
                failReason = "需要已觉醒武术";
                return false;
            }
            CompPawnProgress progress = CompPawnProgress.Get(pawn);
            if (progress == null)
            {
                failReason = "历练组件缺失";
                return false;
            }
            int maxExtra = ManaOdysseyBridge.MaxExtraSlots;
            if (progress.martialExtraSlots >= maxExtra)
            {
                failReason = "武术学派槽调谐已达上限（+" + maxExtra + "）";
                return false;
            }
            progress.martialExtraSlots++;
            SyncSchoolSlots(pawn);
            return true;
        }

        /// <summary>把计算出的学派槽位数写回 IOK 底层 slots 字段并清空累计 slotTime，
        /// 防止原生 RestoreLessons/OpenPage/Earn 或直接读字段的代码把首次默认 1 槽冲掉。</summary>
        public static void SyncSchoolSlots(Pawn pawn)
        {
            try
            {
                int target = SchoolSlots(pawn);
                ThingComp body = BodyOf(pawn);
                if (target < 0 || body == null)
                    return;
                slotsField?.SetValue(body, target);
                if (slotTimeField != null)
                    slotTimeField.SetValue(body, 0);
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] 同步 IOK 学派槽字段失败：" + e.Message);
            }
        }

        /// <summary>IOK 学派槽统一：玩家殖民者 Slots 直接返回 SchoolSlots（首次觉醒默认 1 槽 + 凭证扩槽），
        /// 并同步底层 slots 字段；非玩家派系原样。</summary>
        private static void BodySlotsPostfix(object __instance, ref int __result)
        {
            try
            {
                Pawn pawn = (__instance as ThingComp)?.parent as Pawn;
                int target = SchoolSlots(pawn);
                if (target >= 0)
                {
                    __result = target;
                    slotsField?.SetValue(__instance, target);
                }
            }
            catch (Exception)
            {
                // 异常时保持原返回值
            }
        }

        /// <summary>掐断 IOK 训练自动攒槽（Earn 里 SlotLength==0 会直接跳过 slotTime 累加与 slots 自增，
        /// 也不会再弹「gained a school slot」白送提示）；武术扩槽只走「调谐武术槽」凭证仪式。</summary>
        private static bool BodySlotLengthPrefix(object __instance, ref int __result)
        {
            Pawn pawn = (__instance as ThingComp)?.parent as Pawn;
            if (!IsColonist(pawn))
                return true;
            __result = 0;
            return false;
        }

        /// <summary>学派槽满时的提示对齐凭证口径（替代 IOK 原生「Extra slots are disabled」英文提示）。</summary>
        private static void BodySlotHintPostfix(object __instance, ref string __result)
        {
            try
            {
                Pawn pawn = (__instance as ThingComp)?.parent as Pawn;
                if (!IsColonist(pawn))
                    return;
                int unified = SchoolSlots(pawn);
                if (unified < 0)
                    return;
                __result = unified >= 1 + ManaOdysseyBridge.MaxExtraSlots
                    ? "武术学派槽已全部开启（上限 4 槽，与 MO 亲和槽分别计数）"
                    : "使用「亲和调谐凭证」下令「调谐武术槽」前往魔法阵仪式可扩武术学派槽（与 MO 亲和槽分别计数）";
            }
            catch (Exception)
            {
                // 保持原提示
            }
        }

        /// <summary>掐断 IOK 训练自动攒槽（双保险）：Earn 内部对 get_SlotLength 是非虚 call 可能被 JIT 内联跳过 prefix，
        /// 这里在每次 Earn 后把 slotTime 清零、slots 字段写回 SchoolSlots——slotTime 每次从 0 起算，单次 Earn 的小时增量
        /// 永远跨不过攒槽阈值，原生加 slots 和「gained a school slot」弹窗自然都不会触发。</summary>
        private static void EarnSlotResetPostfix(ThingComp __instance)
        {
            try
            {
                Pawn pawn = __instance?.parent as Pawn;
                if (IsColonist(pawn))
                    SyncSchoolSlots(pawn);
            }
            catch (Exception)
            {
                // 异常时保持原状态
            }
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
