using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    // IOK 洞察并入历练池（mmt-martial-compat-design.md §2.2，镜像 ManaPointsBridge 四件套）：
    // 不改 IOK 内部逻辑，只在读写边界挂 Harmony patch，全部按玩家派系分流，NPC 原样：
    // · 获取清零：Body.Award postfix——把本次发放的洞察从 insight 字段减回、并入历练池
    //   （PayStages 升段点/训练课时/战斗 HitsPerPoint/Dev/旧档迁移全走 Award，天然全覆盖）；
    // · 显示走池：Points getter postfix——殖民者返回历练池（Body 页签/锻造窗口全显示历练池）；
    // · 扣除物化：Unlock/Learn/Boost/Create prefix 把字段物化为历练池当前值，postfix 把余额写回并清零，
    //   IOK 自己的余额检查与扣费原样运行，实际扣的是历练池；
    // · 初始化 sweep：MigrateLessons postfix——覆盖 insight=CompManaCore.StartingPoints 直写
    //   与旧档 LearnCost 扣除后的余额（该路径不经 Award）。

    public static class MartialPointsBridge
    {
        private static bool patched;
        private static FieldInfo insightField;

        /// <summary>物化期间的 sweep 抑制（同 ManaPointsBridge：学习体内若触发 Award/PayStages，不并池）。</summary>
        private static bool suppressSweep;

        /// <summary>桥探测成功才挂载；任何失败只记日志。</summary>
        public static void TryPatch(Harmony harmony)
        {
            if (patched || harmony == null || !MartialBridge.Available)
            {
                return;
            }
            try
            {
                Type bodyType = MartialBridge.BodyType;
                MethodInfo award = AccessTools.Method(bodyType, "Award");
                MethodInfo pointsGetter = AccessTools.PropertyGetter(bodyType, "Points");
                MethodInfo unlock = AccessTools.Method(bodyType, "Unlock");
                MethodInfo learn = AccessTools.Method(bodyType, "Learn");
                MethodInfo boost = AccessTools.Method(bodyType, "Boost");
                MethodInfo create = AccessTools.Method(bodyType, "Create");
                MethodInfo migrate = AccessTools.Method(bodyType, "MigrateLessons");
                insightField = AccessTools.Field(bodyType, "insight");
                if (award == null || pointsGetter == null || unlock == null || learn == null
                    || boost == null || create == null || migrate == null || insightField == null)
                {
                    Log.Warning("[myModeTest] IOK 洞察桥：Body 洞察成员缺失（IOK 版本变动？），跳过。");
                    return;
                }
                harmony.Patch(award, postfix: new HarmonyMethod(typeof(MartialPointsBridge), nameof(AwardSweepPostfix)));
                harmony.Patch(pointsGetter, postfix: new HarmonyMethod(typeof(MartialPointsBridge), nameof(DisplayPostfix)));
                HarmonyMethod matPre = new HarmonyMethod(typeof(MartialPointsBridge), nameof(MaterializePrefix));
                HarmonyMethod matPost = new HarmonyMethod(typeof(MartialPointsBridge), nameof(WriteBackPostfix));
                harmony.Patch(unlock, prefix: matPre, postfix: matPost);
                harmony.Patch(learn, prefix: matPre, postfix: matPost);
                harmony.Patch(boost, prefix: matPre, postfix: matPost);
                harmony.Patch(create, prefix: matPre, postfix: matPost);
                harmony.Patch(migrate, postfix: new HarmonyMethod(typeof(MartialPointsBridge), nameof(MigrateSweepPostfix)));
                // IOK 武学 Respec(seal) 的半数退款也走 Body.Award（ILDUMP 核实）：
                // Respec 全程挂属性点发放抑制，退款正常经 AwardSweepPostfix 入历练池但不重复发 Isekai 属性点
                int respecCount = 0;
                foreach (MethodInfo m in AccessTools.GetDeclaredMethods(bodyType))
                {
                    if (m != null && m.Name == "Respec")
                    {
                        harmony.Patch(m,
                            prefix: new HarmonyMethod(typeof(MartialPointsBridge), nameof(RespecSuppressPrefix)),
                            postfix: new HarmonyMethod(typeof(MartialPointsBridge), nameof(RespecSuppressPostfix)));
                        respecCount++;
                    }
                }
                if (respecCount == 0)
                {
                    Log.Warning("[myModeTest] IOK 洞察桥：未找到 Body.Respec，洗学派退款属性点防重发补丁未挂。");
                }
                patched = true;
                Log.Message("[myModeTest] IOK 洞察并入历练池已应用（殖民者洞察获取即入池）。");
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] IOK 洞察桥补丁失败：" + e);
            }
        }

        private static CompPawnProgress ColonistComp(object body)
        {
            ThingComp comp = body as ThingComp;
            Pawn pawn = comp?.parent as Pawn;
            if (!MartialBridge.IsColonist(pawn))
            {
                return null;
            }
            return CompPawnProgress.Get(pawn);
        }

        private static int ReadInsight(object body)
        {
            try
            {
                return insightField.GetValue(body) is int n ? n : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static void WriteInsight(object body, int value)
        {
            try
            {
                insightField.SetValue(body, value);
            }
            catch (Exception e)
            {
                Log.Warning("[myModeTest] IOK 洞察写回失败：" + e.Message);
            }
        }

        /// <summary>获取清零：Award 出口把本次发放量从字段减回、并入历练池（__0 = Award 的 long n）。</summary>
        private static void AwardSweepPostfix(object __instance, long __0)
        {
            if (suppressSweep)
            {
                return;
            }
            CompPawnProgress comp = ColonistComp(__instance);
            if (comp == null)
            {
                return;
            }
            long delta = Math.Max(0L, Math.Min(__0, int.MaxValue));
            if (delta <= 0)
            {
                return;
            }
            WriteInsight(__instance, Math.Max(0, ReadInsight(__instance) - (int)delta));
            comp.talentPoints += (int)delta;
            // 非抑制期 Award 属洞察净收入 → 按历练点增量发属性点；Respec 抑制期内则只并入池并推进基线
            IsekaiStatPointBridge.SyncFromTalentPool(comp.Pawn);
        }

        private static void RespecSuppressPrefix()
        {
            IsekaiStatPointBridge.PushSuppress();
        }

        private static void RespecSuppressPostfix(object __instance)
        {
            try
            {
                ThingComp body = __instance as ThingComp;
                CompPawnProgress comp = ColonistComp(body);
                if (comp != null)
                    IsekaiStatPointBridge.SyncFromTalentPool(comp.Pawn);
            }
            finally
            {
                IsekaiStatPointBridge.PopSuppress();
            }
        }

        /// <summary>显示走池：IOK 界面看到的洞察 = 历练池。</summary>
        private static void DisplayPostfix(object __instance, ref int __result)
        {
            CompPawnProgress comp = ColonistComp(__instance);
            if (comp != null)
            {
                __result = comp.talentPoints;
            }
        }

        /// <summary>扣除物化：Unlock/Learn/Boost/Create 入口把字段填成历练池当前值（IOK 原样检查与扣费），
        /// 同时压住 sweep。</summary>
        private static void MaterializePrefix(object __instance)
        {
            CompPawnProgress comp = ColonistComp(__instance);
            if (comp != null)
            {
                suppressSweep = true;
                WriteInsight(__instance, comp.talentPoints);
            }
        }

        /// <summary>扣除物化：出口把字段余额（不小于 0）写回历练池并清零，解除 sweep 抑制。</summary>
        private static void WriteBackPostfix(object __instance)
        {
            try
            {
                CompPawnProgress comp = ColonistComp(__instance);
                if (comp == null)
                {
                    return;
                }
                int left = ReadInsight(__instance);
                comp.talentPoints = left > 0 ? left : 0;
                WriteInsight(__instance, 0);
                IsekaiStatPointBridge.SyncFromTalentPool(comp.Pawn);
            }
            finally
            {
                suppressSweep = false;
            }
        }

        /// <summary>初始化 sweep：MigrateLessons 直写 insight=StartingPoints 并扣旧档 LearnCost，
        /// 全程不经 Award；出口把余额并入历练池并清零（IOK 原生只在旧档迁移时调用）。</summary>
        private static void MigrateSweepPostfix(object __instance)
        {
            CompPawnProgress comp = ColonistComp(__instance);
            if (comp == null)
            {
                return;
            }
            int left = ReadInsight(__instance);
            if (left <= 0)
            {
                return;
            }
            // 旧档迁移余额并入属存量转换而非新收入，抑制属性点发放并推进基线
            IsekaiStatPointBridge.PushSuppress();
            try
            {
                comp.talentPoints += left;
                WriteInsight(__instance, 0);
                IsekaiStatPointBridge.SyncFromTalentPool(comp.Pawn);
            }
            finally
            {
                IsekaiStatPointBridge.PopSuppress();
            }
        }
    }
}
