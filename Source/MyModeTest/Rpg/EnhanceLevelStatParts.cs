using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>远程武器等级精度（每级 +1.5% 加值到 ShootingAccuracyPawn）：仅 pawn 持枪路径结算一次，杜绝 item/pawn 双加。</summary>
    public class StatPart_MMTWeaponLevelRangedAccuracy : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            CompWeaponEnhancement comp = FindRangedComp(req);
            if (comp != null)
                val += comp.RangedAccuracyAdd;
        }

        public override string ExplanationPart(StatRequest req)
        {
            CompWeaponEnhancement comp = FindRangedComp(req);
            if (comp == null)
                return null;
            return "MMT 强化等级精度：+" + (comp.RangedAccuracyAdd * 100f).ToString("F1") + "%";
        }

        private static CompWeaponEnhancement FindRangedComp(StatRequest req)
        {
            if (req.Pawn != null)
            {
                ThingWithComps primary = req.Pawn.equipment?.Primary;
                if (primary != null && primary.def.IsRangedWeapon && EnhanceLadder.EquipEligible(primary.def))
                {
                    CompWeaponEnhancement comp = primary.TryGetComp<CompWeaponEnhancement>();
                    if (comp != null && comp.Level > 0)
                        return comp;
                }
            }
            return null;
        }
    }

    /// <summary>武器/防具等级质量减免（每级 -2%，下限 ×0.70，挂 Mass item 路径）。</summary>
    public class StatPart_MMTEnhanceMass : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            if (req.HasThing && req.Thing is ThingWithComps twc)
            {
                if (twc.def.IsWeapon && EnhanceLadder.EquipEligible(twc.def))
                {
                    CompWeaponEnhancement comp = twc.TryGetComp<CompWeaponEnhancement>();
                    if (comp != null && comp.Level > 0)
                        val *= comp.LevelMassFactor;
                    return;
                }
                if (twc.def.IsApparel && EnhanceLadder.ApparelEquipEligible(twc.def))
                {
                    CompApparelEnhancement ac = twc.TryGetComp<CompApparelEnhancement>();
                    if (ac != null && ac.Level > 0)
                        val *= ac.LevelMassFactor;
                }
            }
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (req.HasThing && req.Thing is ThingWithComps twc)
            {
                CompWeaponEnhancement wc = twc.TryGetComp<CompWeaponEnhancement>();
                if (wc != null && wc.Level > 0 && EnhanceLadder.EquipEligible(twc.def))
                    return "MMT 强化质量：×" + wc.LevelMassFactor.ToString("F2");
                CompApparelEnhancement ac = twc.TryGetComp<CompApparelEnhancement>();
                if (ac != null && ac.Level > 0 && EnhanceLadder.ApparelEquipEligible(twc.def))
                    return "MMT 强化质量：×" + ac.LevelMassFactor.ToString("F2");
            }
            return null;
        }
    }

    /// <summary>装备最大耐久倍率：1 + (0.10L + 0.11L²)；防具另乘坚韧模块词条 (1 + ApparelMaxHitPoints)。</summary>
    public class StatPart_MMTEnhanceMaxHitPoints : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            if (req.HasThing && req.Thing is ThingWithComps twc)
            {
                if (twc.def.IsWeapon && EnhanceLadder.EquipEligible(twc.def))
                {
                    CompWeaponEnhancement comp = twc.TryGetComp<CompWeaponEnhancement>();
                    if (comp != null && comp.Level > 0)
                        val *= comp.LevelMaxHitPointsFactor;
                    return;
                }
                if (twc.def.IsApparel && EnhanceLadder.ApparelEquipEligible(twc.def))
                {
                    CompApparelEnhancement ac = twc.TryGetComp<CompApparelEnhancement>();
                    if (ac != null)
                        val *= Mathf.Min(2.5f, ac.LevelMaxHitPointsFactor * (1f + ac.GetEffectSum(ModuleEffectKeys.ApparelMaxHitPoints)));
                }
            }
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (req.HasThing && req.Thing is ThingWithComps twc)
            {
                CompWeaponEnhancement wc = twc.TryGetComp<CompWeaponEnhancement>();
                if (wc != null && wc.Level > 0 && EnhanceLadder.EquipEligible(twc.def))
                    return "MMT 强化耐久：×" + wc.LevelMaxHitPointsFactor.ToString("F2");
                CompApparelEnhancement ac = twc.TryGetComp<CompApparelEnhancement>();
                if (ac != null && EnhanceLadder.ApparelEquipEligible(twc.def))
                {
                    float f = Mathf.Min(2.5f, ac.LevelMaxHitPointsFactor * (1f + ac.GetEffectSum(ModuleEffectKeys.ApparelMaxHitPoints)));
                    if (f > 1f)
                        return "MMT 强化/坚韧耐久：×" + f.ToString("F2");
                }
            }
            return null;
        }
    }
}
