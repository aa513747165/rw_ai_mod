using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>物品信息卡上下文：标记当前正在构建 Stats 报告的 Thing（仅同一次调用栈内有效）。</summary>
    internal static class ItemInfoCardContext
    {
        public static Thing CurrentThing;
    }

    /// <summary>
    /// 物品信息卡（"i"详情窗口）显示 MMT 强化属性与附魔词条。
    /// 1.7 信息卡基础页统一经 StatsReportUtility.DrawStatsReport(Rect, Thing) → FinalizeCachedDrawEntries 构建条目，
    /// 前者带 Thing 参数用于捕获目标物品，后者把自定义 StatDrawEntry 并入 original 走原生排序/搜索过滤。
    /// </summary>
    [HarmonyPatch(typeof(StatsReportUtility), nameof(StatsReportUtility.DrawStatsReport),
        new Type[] { typeof(Rect), typeof(Thing) })]
    public static class ItemInfoCardDrawStatsPatch
    {
        public static void Prefix(Thing thing, out Thing __state)
        {
            __state = ItemInfoCardContext.CurrentThing;
            ItemInfoCardContext.CurrentThing = thing;
        }

        public static void Postfix(Thing __state)
        {
            ItemInfoCardContext.CurrentThing = __state;
        }
    }

    [HarmonyPatch(typeof(StatsReportUtility), "FinalizeCachedDrawEntries")]
    public static class ItemInfoCardFinalizePatch
    {
        public static void Prefix(ref IEnumerable<StatDrawEntry> original)
        {
            Thing thing = ItemInfoCardContext.CurrentThing;
            if (thing == null || original == null)
                return;
            List<StatDrawEntry> extras = BuildEntries(thing);
            if (extras.Count > 0)
                original = original.Concat(extras);
        }

        private static List<StatDrawEntry> BuildEntries(Thing thing)
        {
            List<StatDrawEntry> result = new List<StatDrawEntry>();
            ThingWithComps twc = thing as ThingWithComps;
            if (twc == null)
                return result;

            string levelDetail = null;
            int level = 0;
            IEnchantable ench = null;

            CompWeaponEnhancement we = twc.TryGetComp<CompWeaponEnhancement>();
            CompApparelEnhancement apparelComp = null;
            if (we != null)
            {
                level = ((IEnhanceable)we).Level;
                ench = we;
                levelDetail = ExtractLine(we.CompInspectStringExtra(), "强化等级");
            }
            else
            {
                CompApparelEnhancement ae = twc.TryGetComp<CompApparelEnhancement>();
                if (ae != null)
                {
                    apparelComp = ae;
                    level = ((IEnhanceable)ae).Level;
                    ench = ae;
                    levelDetail = ExtractLine(ae.CompInspectStringExtra(), "强化等级");
                }
                else
                {
                    CompShieldEnhancement se = twc.TryGetComp<CompShieldEnhancement>();
                    if (se != null)
                    {
                        level = ((IEnhanceable)se).Level;
                        levelDetail = se.CompInspectStringExtra();
                    }
                }
            }

            if (level > 0 || apparelComp != null && apparelComp.HasEnhancementOrEnchants)
            {
                string value = level > 0 ? "+" + level : "仅附魔";
                if (levelDetail != null)
                {
                    int l = levelDetail.IndexOf('（');
                    int r = levelDetail.LastIndexOf('）');
                    if (l >= 0 && r > l + 1)
                        value = levelDetail.Substring(l + 1, r - l - 1);
                }
                StringBuilder enhanceReport = new StringBuilder();
                if (level > 0)
                    enhanceReport.Append(levelDetail ?? ("强化等级: +" + level));
                if (apparelComp != null && EnhanceLadder.ApparelEquipEligible(thing.def))
                {
                    AppendLine(enhanceReport, "强化/词条倍率：强化护甲 ×" + Fmt(apparelComp.LevelArmorFactor)
                        + "，词条护甲 ×" + Fmt(apparelComp.ArmorFactor)
                        + "，质量 ×" + Fmt(apparelComp.LevelMassFactor));
                    AppendLine(enhanceReport, "本件实际生效三防倍率：利器 ×"
                        + Fmt(apparelComp.LevelArmorFactor * apparelComp.ArmorSharpFactor)
                        + "，钝器 ×" + Fmt(apparelComp.LevelArmorFactor * apparelComp.ArmorBluntFactor)
                        + "，热能 ×" + Fmt(apparelComp.LevelArmorFactor * apparelComp.ArmorHeatFactor));
                }
                AppendLine(enhanceReport, "（下方「护甲 - 利器/钝器/热能」「隔温」「重量」数值已实时计入上述倍率；移动速度词条在穿戴后的角色属性上结算。）");
                result.Add(MakeEntry("强化属性", value, enhanceReport.ToString(), 45, "强化属性详情"));
            }

            if (ench != null && ench.Enchants != null && ench.Enchants.Count > 0)
            {
                int count = ench.Enchants.Count;
                string names = "";
                StringBuilder report = new StringBuilder();
                for (int i = 0; i < count; i++)
                {
                    ThingDef ed = ench.Enchants[i];
                    if (ed == null)
                        continue;
                    int rarity = ench.EnchantRarities != null && i < ench.EnchantRarities.Count ? ench.EnchantRarities[i] : 0;
                    int tier = ench.EnchantTiers != null && i < ench.EnchantTiers.Count ? ench.EnchantTiers[i] : 1;
                    if (i > 0)
                    {
                        names += "、";
                        report.Append("\n\n");
                    }
                    string tag = "[" + EnchantConfig.RarityLabel(rarity) + "·" + EnchantConfig.TierLabel(tier) + "]";
                    names += ed.label + tag;

                    ModuleExtension ext = ed.GetModExtension<ModuleExtension>();
                    report.Append(i + 1).Append(". ").Append(ed.label).Append(' ').Append(tag);
                    string scaleTag = CompWeaponEnhancement.ModuleScaleTag(ext, rarity, tier);
                    report.Append(' ').Append(scaleTag);
                    if (ext != null && !ext.effectReport.NullOrEmpty())
                    {
                        report.Append("\n基础效果（F·I 基准）：").Append(ext.effectReport);
                        if (AllEffectsScale(ext))
                        {
                            float scaledFactor = EnchantConfig.EffectFactor(rarity, tier);
                            report.Append("\n当前生效效果（已乘 ×").Append(scaledFactor.ToString("F2")).Append(" 稀有度/阶级倍率）：")
                                .Append(ScaleReportNumbers(ext.effectReport, scaledFactor));
                        }
                        else
                        {
                            float factor = EnchantConfig.EffectFactor(rarity, tier);
                            report.Append("\n缩放规则：可缩放部分 ×").Append(factor.ToString("F2"))
                                .Append("，固定/开关部分 ×1（以本件实际属性行为准）");
                        }
                    }
                }
                if (names.Length > 0)
                {
                    result.Add(MakeEntry("附魔（" + count + "/" + ench.EnchantSlots + "）", names, report.ToString(), 50,
                        "附魔词条详情"));
                }
            }
            return result;
        }

        private static StatDrawEntry MakeEntry(string label, string value, string report, int priority, string title)
        {
            return new StatDrawEntry(StatCategoryDefOf.BasicsImportant, label, value ?? "", report ?? "",
                priority, title, null, false, true);
        }

        private static string Fmt(float v)
        {
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static void AppendLine(StringBuilder sb, string line)
        {
            if (sb.Length > 0)
                sb.Append('\n');
            sb.Append(line);
        }

        /// <summary>与 EnchantConfig.BuildEffectSumCache 完全同口径：该模块全部效果均参与稀有度/阶级缩放。</summary>
        private static bool AllEffectsScale(ModuleExtension ext)
        {
            if (ext?.effects == null || ext.effects.Count == 0)
                return false;
            for (int i = 0; i < ext.effects.Count; i++)
            {
                ModuleEffect ef = ext.effects[i];
                if (ef == null || !ef.scaleWithRarity || EnchantConfig.NonScalingFlagKeys.Contains(ef.key))
                    return false;
            }
            return true;
        }

        /// <summary>把 effectReport（如 "钝器护甲 +15%"、"护甲 +10%，移速 +2"）里的数值按倍率换算为当前生效值。</summary>
        private static string ScaleReportNumbers(string report, float factor)
        {
            if (report.NullOrEmpty() || Mathf.Abs(factor - 1f) < 1e-4f)
                return report;
            return Regex.Replace(report, @"[+-]?\d+(?:\.\d+)?", match =>
            {
                string raw = match.Value;
                if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                    return raw;
                float scaled = v * factor;
                string body = Mathf.Abs(scaled).ToString("0.##", CultureInfo.InvariantCulture);
                if (scaled < 0f)
                    return "-" + body;
                return raw.StartsWith("+", StringComparison.Ordinal) ? "+" + body : body;
            });
        }

        private static string ExtractLine(string text, string prefix)
        {
            if (text.NullOrEmpty())
                return null;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].StartsWith(prefix, StringComparison.Ordinal))
                    return lines[i];
            }
            return text;
        }
    }
}
