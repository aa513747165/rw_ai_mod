using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 超凡基因运行时类：共享充能池、灵盾自回充、凝血被动、主动 gizmo 与无损提取回基因液。
    /// Biotech 未激活时含 MayRequire="Ludeon.RimWorld.Biotech" 的基因与基因液不会加载，本类不会被实例化。
    /// </summary>
    public class ArchiteGene : Gene
    {
        public int charges = -1;
        public int ticksUntilRecharge;
        public float shieldCur;
        public int clotTicksAccum;

        private ArchiteGeneExtension cachedExt;

        public ArchiteGeneExtension Ext => cachedExt ??= def?.GetModExtension<ArchiteGeneExtension>();

        public override void PostAdd()
        {
            base.PostAdd();
            ArchiteGeneExtension ext = Ext;
            if (ext == null)
                return;
            ArchiteChargeLogic.EnsureInit(ref charges, ext.initialCharges, ext.maxCharges);
            if (ext.shieldMax > 0f && shieldCur <= 0f)
                shieldCur = ext.shieldMax;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref charges, "architeCharges", -1);
            Scribe_Values.Look(ref ticksUntilRecharge, "ticksUntilRecharge", 0);
            Scribe_Values.Look(ref shieldCur, "shieldCur", 0f);
            Scribe_Values.Look(ref clotTicksAccum, "clotTicksAccum", 0);
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            ArchiteGeneExtension ext = Ext;
            if (ext == null || pawn == null)
                return;
            ArchiteChargeLogic.EnsureInit(ref charges, ext.initialCharges, ext.maxCharges);
            ArchiteChargeLogic.TickRecharge(ref charges, ref ticksUntilRecharge, delta, ext.maxCharges, ext.rechargeTicks);
            if (ext.shieldMax > 0f && shieldCur < ext.shieldMax)
                shieldCur = Mathf.Min(ext.shieldMax, shieldCur + ext.shieldRegenPerHalfMin * (delta / 1800f));

            if (ext.clottingTick)
            {
                clotTicksAccum += delta;
                if (clotTicksAccum >= 2000)
                {
                    clotTicksAccum = 0;
                    DoClotting(pawn, 0.08f, 0.03f);
                }
            }
        }

        public static void DoClotting(Pawn pawn, float bloodLossDrop, float injuryDrop)
        {
            if (pawn?.health == null || pawn.Dead)
                return;
            Hediff blood = pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss);
            if (blood != null)
            {
                blood.Severity = Mathf.Max(0f, blood.Severity - bloodLossDrop);
                if (blood.Severity < 0.01f)
                    pawn.health.RemoveHediff(blood);
            }
            foreach (Hediff h in pawn.health.hediffSet.hediffs)
            {
                if (h is Hediff_Injury injury)
                    injury.Severity = Mathf.Max(0f, injury.Severity - injuryDrop);
            }
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            IEnumerable<Gizmo> baseGizmos = base.GetGizmos();
            if (baseGizmos != null)
                foreach (Gizmo g in baseGizmos)
                    yield return g;

            if (pawn == null || pawn.Dead || !ModsConfig.BiotechActive)
                yield break;
            ArchiteGeneExtension ext = Ext;
            if (ext == null)
                yield break;

            if (pawn.Faction != null && pawn.Faction.IsPlayer)
            {
                foreach (Gizmo g in ArchiteGizmoFactory.BuildActionGizmos(pawn, ext.actions, new GeneChargePool(this, pawn, ext)))
                    yield return g;

                if (pawn.genes != null)
                {
                    GeneDef thisDef = def;
                    Pawn owner = pawn;
                    yield return new Command_Action
                    {
                        defaultLabel = "提取超凡基因液：" + def.label,
                        defaultDesc = $"将「{def.label}」从 {pawn.LabelShort} 体内无损提取回基因液物品，可随时重新植入自己或队友。\n提取后该基因授予的能力立即收回；重新植入后充能重置为初始满值（相当于重灌能量）。",
                        icon = ContentFinder<Texture2D>.Get(def.iconPath, false),
                        action = delegate
                        {
                            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                                $"确定从 {owner.LabelShort} 体内提取「{thisDef.label}」并还原为基因液吗？\n\n提取后能力立即移除，重新植入时充能重置为满。",
                                delegate { ExtractToVial(owner, thisDef); }));
                        }
                    };
                }
            }
        }

        private static void ExtractToVial(Pawn pawn, GeneDef geneDef)
        {
            if (pawn?.genes == null || geneDef == null || pawn.Dead)
                return;
            ThingDef vialDef = CollectibleLoot.VialForGene(geneDef);
            if (vialDef == null)
            {
                Log.Warning("[MMT] 未找到基因 " + geneDef.defName + " 对应的基因液 ThingDef，取消提取");
                return;
            }
            Gene existing = pawn.genes.GetGene(geneDef);
            if (existing == null)
                return;
            pawn.genes.RemoveGene(existing);
            Thing vial = ThingMaker.MakeThing(vialDef);
            bool placed = pawn.inventory?.innerContainer != null && pawn.inventory.innerContainer.TryAdd(vial);
            if (!placed)
            {
                if (pawn.Spawned && pawn.Map != null)
                    GenPlace.TryPlaceThing(vial, pawn.Position, pawn.Map, ThingPlaceMode.Near);
                else if (pawn.GetCaravan() is Caravan caravan)
                    caravan.AddPawnOrItem(vial, false);
            }
            Messages.Message($"{pawn.LabelShort} 的超凡基因「{geneDef.label}」已提取回基因液（能量已重置满）。",
                pawn, MessageTypeDefOf.PositiveEvent, false);
        }
    }

    /// <summary>基因液对目标 pawn 的植入效果（走原版 CompTargetable_SinglePawn + CompTargetEffect）。</summary>
    public class CompTargetEffect_ImplantArchiteGene : CompTargetEffect
    {
        public override bool CanApplyOn(Thing target)
        {
            return target is Pawn p && !p.Dead && ModsConfig.BiotechActive && p.genes != null;
        }

        public override void DoEffectOn(Pawn user, Thing target)
        {
            if (!(target is Pawn recipient) || recipient.Dead || parent == null || parent.Destroyed)
                return;
            GeneDef geneDef = parent.def.GetModExtension<MMTCollectibleExtension>()?.geneDef;
            if (geneDef == null)
                return;
            if (!ModsConfig.BiotechActive || recipient.genes == null)
            {
                Messages.Message("无法植入：目标没有可用的基因系统（需激活 Biotech）。", recipient, MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            if (recipient.genes.HasActiveGene(geneDef) || recipient.genes.GetGene(geneDef) != null)
            {
                Messages.Message($"{recipient.LabelShort} 已拥有「{geneDef.label}」，基因液未消耗。",
                    recipient, MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            recipient.genes.AddGene(geneDef, true);
            Messages.Message($"{recipient.LabelShort} 成功植入了超凡基因「{geneDef.label}」！",
                recipient, MessageTypeDefOf.PositiveEvent, false);
            parent.Destroy(DestroyMode.Vanish);
        }
    }
}
