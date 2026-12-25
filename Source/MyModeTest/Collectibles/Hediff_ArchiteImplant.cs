using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 超凡植入物 Hediff：共享充能池、周期被动（缓慢进食/造血/灵盾/减伤光环/反伤参数）、主动按钮。
    /// 取出手术移除 Hediff 时由 spawnThingOnRemoved 自动归还物品。
    /// </summary>
    public class Hediff_ArchiteImplant : Hediff_Implant
    {
        public int charges = -1;
        public int ticksUntilRecharge;
        public float shieldCur;
        public int slowAccumTicks;
        public int fastAccumTicks;
        public int nextBlinkTick;

        private ArchiteImplantExtension cachedExt;
        public ArchiteImplantExtension Ext => cachedExt ??= def?.GetModExtension<ArchiteImplantExtension>();

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            ArchiteImplantExtension ext = Ext;
            if (ext == null)
                return;
            ArchiteChargeLogic.EnsureInit(ref charges, ext.initialCharges, ext.maxCharges);
            if (ext.shieldMax > 0f && shieldCur <= 0f)
                shieldCur = ext.shieldMax;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref charges, "implantCharges", -1);
            Scribe_Values.Look(ref ticksUntilRecharge, "ticksUntilRecharge", 0);
            Scribe_Values.Look(ref shieldCur, "shieldCur", 0f);
            Scribe_Values.Look(ref slowAccumTicks, "slowAccumTicks", 0);
            Scribe_Values.Look(ref fastAccumTicks, "fastAccumTicks", 0);
            Scribe_Values.Look(ref nextBlinkTick, "nextBlinkTick", 0);
        }

        public override void PostTickInterval(int delta)
        {
            base.PostTickInterval(delta);
            ArchiteImplantExtension ext = Ext;
            if (ext == null || pawn == null || pawn.Dead)
                return;

            ArchiteChargeLogic.EnsureInit(ref charges, ext.initialCharges, ext.maxCharges);
            ArchiteChargeLogic.TickRecharge(ref charges, ref ticksUntilRecharge, delta, ext.maxCharges, ext.rechargeTicks);

            if (ext.shieldMax > 0f && shieldCur < ext.shieldMax)
                shieldCur = Mathf.Min(ext.shieldMax, shieldCur + ext.shieldRegenPerHalfMin * (delta / 1800f));

            fastAccumTicks += delta;
            if (fastAccumTicks >= 250)
            {
                int step = fastAccumTicks;
                fastAccumTicks = 0;
                if (ext.auraBuffHediff != null && ext.auraBuffRadius > 0)
                {
                    List<Pawn> group = ArchiteTeleportUtility.NearbyFriendlies(pawn, ext.auraBuffRadius, 0, includeSelf: true);
                    foreach (Pawn p in group)
                        ArchiteEffectRunner.ApplyBuff(p, ext.auraBuffHediff, ext.auraBuffDurationTicks);
                }
            }

            slowAccumTicks += delta;
            if (slowAccumTicks >= 2500)
            {
                slowAccumTicks = 0;
                if (ext.passiveFeedPerHour > 0f && pawn.needs?.food != null && pawn.needs.food.CurLevel < 0.3f)
                    pawn.needs.food.CurLevel += ext.passiveFeedPerHour;
                if (ext.bloodPumpTick)
                    ArchiteGene.DoClotting(pawn, 0.06f, 0.025f);
            }
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            IEnumerable<Gizmo> baseGizmos = base.GetGizmos();
            if (baseGizmos != null)
                foreach (Gizmo g in baseGizmos)
                    yield return g;

            if (pawn == null || pawn.Dead || pawn.Faction == null || !pawn.Faction.IsPlayer)
                yield break;
            ArchiteImplantExtension ext = Ext;
            if (ext == null)
                yield break;
            foreach (Gizmo g in ArchiteGizmoFactory.BuildActionGizmos(pawn, ext.actions, new ImplantChargePool(this, pawn, ext)))
                yield return g;
        }
    }
}
