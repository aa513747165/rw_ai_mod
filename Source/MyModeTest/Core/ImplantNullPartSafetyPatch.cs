using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 兜底修复需要身体部位的植入体类 Hediff（Hediff_Implant / Hediff_Level）以 null 部位添加时报红字
    /// "X has null Part. It should be set before PostAdd." 的问题。
    /// 典型来源：Miho 背景 forcedHediffs 写 Biotech 的 RemoteRepairerImplant，Alien Race 框架按
    /// RecipeDef.addsHediff 查不到对应手术配方导致 part 传 null。此处补选默认安装部位 / 意识源（脑）/ 躯干，
    /// 既消除红字又保留背景原本赋予植入体的效果。普通疾病等非部位类 Hediff 传 null 属正常，不干预。
    /// </summary>
    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.AddHediff), new[] { typeof(HediffDef), typeof(BodyPartRecord), typeof(DamageInfo?), typeof(DamageWorker.DamageResult) })]
    public static class ImplantNullPartSafetyPatch
    {
        public static void Prefix(Pawn_HealthTracker __instance, HediffDef def, ref BodyPartRecord part)
        {
            if (part != null || def == null || __instance == null || __instance.hediffSet == null)
                return;
            if (def.hediffClass == null
                || (!typeof(Hediff_Level).IsAssignableFrom(def.hediffClass) && !typeof(Hediff_Implant).IsAssignableFrom(def.hediffClass)))
                return;

            var parts = __instance.hediffSet.GetNotMissingParts().ToList();
            BodyPartRecord chosen = null;
            if (def.defaultInstallPart != null)
                chosen = parts.FirstOrDefault(p => p.def == def.defaultInstallPart);
            if (chosen == null)
                chosen = parts.FirstOrDefault(p => p.def.tags != null && p.def.tags.Contains(BodyPartTagDefOf.ConsciousnessSource));
            if (chosen == null)
                chosen = parts.FirstOrDefault(p => p.def == BodyPartDefOf.Torso);
            if (chosen == null)
                chosen = parts.FirstOrDefault();

            part = chosen;
        }
    }
}
