using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 袭击信末尾追加一行袭击点数（开关 raidPointsInLetterEnabled，默认开）。
    /// 挂 IncidentWorker.SendIncidentLetter 前缀：此时原版 TryGenerateRaidInfo 已算完 AdjustedRaidPoints，
    /// 且 ERP 的 IncidentWorker.TryExecute Finalizer 尚未把 parms.points 还原成压缩前数值，
    /// 因此读到的 parms.points 就是本次实际投入刷怪生成器的点数（含 MMT EDL 位阶倍率与抵达/策略修正）。
    /// ERP 压缩细节（原始点/目标预算/压缩生成/补偿倍率）通过反射读当前线程 ThreatGenerationScope.Current.IncidentBatch，
    /// 软依赖零编译期引用；未装 ERP 或本次未压缩时只显示实际投入点数。
    /// 与 Visible Raid Points 兼容：本补丁写入信的正文字段，VRP 的 get_Text postfix 仍可继续追加它自己的段落。
    /// </summary>
    [HarmonyPatch(typeof(IncidentWorker), nameof(IncidentWorker.SendIncidentLetter))]
    public static class Patch_RaidPointsLetterBridge
    {
        private const string Marker = "【袭击点数】";

        private static bool erpSearched;
        private static Type erpScopeType;
        private static PropertyInfo erpCurrentProp;
        private static FieldInfo erpIncidentBatchField;
        private static FieldInfo erpSuppressedField;
        private static FieldInfo erpOriginalField;
        private static FieldInfo erpAdjustedField;
        private static FieldInfo erpRatioField;
        private static FieldInfo erpBudgetField;
        private static FieldInfo erpTargetField;
        private static FieldInfo erpCompensationField;

        public static void Prefix(ref TaggedString baseLetterText, IncidentParms parms, IncidentDef def)
        {
            if (!MMTSettings.RaidPointsInLetterEnabled || parms == null || def == null)
                return;
            if (parms.silent || !parms.sendLetter)
                return;
            if (def.workerClass == null || !typeof(IncidentWorker_Raid).IsAssignableFrom(def.workerClass))
                return;
            string raw = baseLetterText.ToString();
            if (raw != null && raw.Contains(Marker))
                return;

            float actual = Mathf.Max(0f, parms.points);
            int count = parms.pawnCount;
            string countPart = count > 0 ? $"｜{count} 人" : "";

            if (TryGetErpBatch(out float orig, out float gen, out float ratio, out float target, out float comp))
            {
                baseLetterText = raw + $"\n\n{Marker}实刷 {actual:N0} 点{countPart}｜原始 {orig:N0} → 目标 {target:N0} → 压缩生成 {gen:N0}（保留 {ratio:P0}，补偿 {comp:F2}x）";
            }
            else
            {
                baseLetterText = raw + $"\n\n{Marker}实刷 {actual:N0} 点{countPart}（含位阶/抵达修正）";
            }
        }

        /// <summary>读取 ERP 当前压缩批次（仅当本次确实发生人数压缩，Ratio &lt; 0.999）。</summary>
        private static bool TryGetErpBatch(out float orig, out float gen, out float ratio, out float target, out float comp)
        {
            orig = gen = ratio = target = comp = 0f;
            try
            {
                if (!EnsureErpReflection())
                    return false;
                object scope = erpCurrentProp.GetValue(null, null);
                if (scope == null)
                    return false;
                if (erpSuppressedField != null && (bool)erpSuppressedField.GetValue(scope))
                    return false;
                object batch = erpIncidentBatchField.GetValue(scope);
                if (batch == null)
                    return false;

                orig = (float)erpOriginalField.GetValue(batch);
                gen = (float)erpAdjustedField.GetValue(batch);
                ratio = (float)erpRatioField.GetValue(batch);
                object budget = erpBudgetField.GetValue(batch);
                if (budget != null)
                {
                    target = (float)erpTargetField.GetValue(budget);
                    comp = (float)erpCompensationField.GetValue(budget);
                }
                if (comp <= 0f && ratio > 0f)
                    comp = 1f / ratio;
                return orig > 0f && ratio > 0f && ratio < 0.999f;
            }
            catch (Exception)
            {
                // ERP 内部结构若随版本变动，静默退回只显示实刷点数
                return false;
            }
        }

        private static bool EnsureErpReflection()
        {
            if (erpSearched)
                return erpScopeType != null && erpCurrentProp != null && erpIncidentBatchField != null;
            erpSearched = true;
            erpScopeType = AccessTools.TypeByName("EliteRaidPlus.ThreatGenerationScope");
            if (erpScopeType == null)
                return false;
            erpCurrentProp = erpScopeType.GetProperty("Current", BindingFlags.Public | BindingFlags.Static);
            erpIncidentBatchField = erpScopeType.GetField("IncidentBatch");
            erpSuppressedField = erpScopeType.GetField("CompressionSuppressed");

            Type batchType = AccessTools.TypeByName("EliteRaidPlus.CompressionBatch");
            if (batchType != null)
            {
                erpOriginalField = batchType.GetField("OriginalPoints");
                erpAdjustedField = batchType.GetField("AdjustedPoints");
                erpRatioField = batchType.GetField("Ratio");
                erpBudgetField = batchType.GetField("Budget");
            }
            Type budgetType = AccessTools.TypeByName("EliteRaidPlus.ThreatBudgetResult");
            if (budgetType != null)
            {
                erpTargetField = budgetType.GetField("Target");
                erpCompensationField = budgetType.GetField("Compensation");
            }
            bool ok = erpCurrentProp != null && erpIncidentBatchField != null
                && erpOriginalField != null && erpAdjustedField != null && erpRatioField != null
                && erpBudgetField != null && erpTargetField != null && erpCompensationField != null;
            if (!ok)
                erpScopeType = null;
            return ok;
        }
    }
}
