using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>装备强化台魔力精华修复入口：把 Isekai 锻造窗口的精华修理迁移到台内装备流程。</summary>
    public static class RepairGearMenu
    {
        public static ThingDef EssenceDef
        {
            get
            {
                return EnchantConfig.Current?.manaEssenceDef
                    ?? DefDatabase<ThingDef>.GetNamedSilentFail("Isekai_ManaEssence");
            }
        }

        /// <summary>与 Isekai 原生修复同价：按实时最大耐久缺失比例 ceil(缺失比例×5)，受损最低 1 个，满耐久返回 0。</summary>
        public static int RepairCost(Thing item)
        {
            if (item == null || item.def == null || !item.def.useHitPoints)
                return 0;
            return IsekaiLeveling.Forge.ForgeUtility.GetRepairEssenceCost(item);
        }

        public static FloatMenuOption BuildOption(CompWeaponEnhanceBench bench, Pawn selPawn)
        {
            Thing held = bench?.HeldItem;
            if (held == null || held.def == null || !held.def.useHitPoints)
                return new FloatMenuOption("修复耐久（请先将需要修复的装备装载入台）", null);
            ThingDef essence = EssenceDef;
            if (essence == null)
                return new FloatMenuOption("修复耐久：" + held.LabelCap + "（未找到魔力精华定义）", null);

            int cost = RepairCost(held);
            if (cost <= 0)
                return new FloatMenuOption("修复耐久：" + held.LabelCap + "（耐久已满）", null);

            int maxHp = EnhanceCondition.LiveMax(held);
            string label = "修复耐久：" + held.LabelCap + "（耐久 " + held.HitPoints + "/" + maxHp
                + "，需 " + essence.label + " ×" + cost + "）";
            if (EnhanceLadder.CountAvailable(selPawn.Map, selPawn, essence) < cost)
                return new FloatMenuOption(label + "——材料不足", null);
            return new FloatMenuOption(label, delegate { OrderRepair(selPawn, bench); });
        }

        private static void OrderRepair(Pawn pawn, CompWeaponEnhanceBench bench)
        {
            if (bench?.parent == null || pawn == null)
                return;
            if (!pawn.CanReach(bench.parent, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                Messages.Message(pawn.LabelShort + " 无法到达强化台（路径不通）", bench.parent,
                    MessageTypeDefOf.RejectInput, false);
                return;
            }
            JobDef jobDef = MMT_WeaponEnhanceDefOf.MMT_RepairGear
                ?? DefDatabase<JobDef>.GetNamedSilentFail("MMT_RepairGear");
            if (jobDef == null)
                return;
            Job job = JobMaker.MakeJob(jobDef, bench.parent);
            job.count = 1; // 1.7 自定义作业必须显式 count
            pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }
    }

    /// <summary>
    /// 魔力精华修复作业：targetA = 强化台。收集魔力精华到背包后走到强化台，修满台内装备耐久。
    /// 成本在开工与结算时按当前耐久实时计算，不持久化数值，读档中断安全。
    /// </summary>
    public class JobDriver_RepairGear : JobDriver
    {
        private const int RepairDurationTicks = 600;

        private CompWeaponEnhanceBench Bench
        {
            get
            {
                Thing t = job.GetTarget(TargetIndex.A).Thing;
                return t is ThingWithComps twc ? twc.TryGetComp<CompWeaponEnhanceBench>() : null;
            }
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOnBurningImmobile(TargetIndex.A);
            ThingDef essenceDef = RepairGearMenu.EssenceDef;
            if (essenceDef == null)
                yield break;

            this.FailOn(() => Bench == null || Bench.HeldItem == null
                || Bench.HeldItem.HitPoints >= Bench.HeldItem.MaxHitPoints);

            int needCost = RepairGearMenu.RepairCost(Bench.HeldItem);
            if (needCost <= 0)
                yield break;

            Toil collectLoop = Toils_General.Label();
            Toil collectDone = Toils_General.Label();
            yield return collectLoop;
            yield return Toils_Jump.JumpIf(collectDone,
                () => pawn.inventory.innerContainer.TotalStackCountOfDef(essenceDef) >= needCost);

            Toil findStack = new Toil();
            findStack.initAction = delegate
            {
                Thing stack = GenClosest.ClosestThingReachable(pawn.Position, pawn.Map,
                    ThingRequest.ForDef(essenceDef), PathEndMode.ClosestTouch, TraverseParms.For(pawn),
                    9999f, t => !t.IsForbidden(pawn) && pawn.CanReserve(t, 1, -1, null, false));
                if (stack == null)
                {
                    Messages.Message("装备修复中止：地图上找不到可用的 " + essenceDef.label,
                        pawn, MessageTypeDefOf.RejectInput, false);
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                job.SetTarget(TargetIndex.B, stack);
                pawn.Reserve(stack, job, 1, -1, null, true);
            };
            findStack.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return findStack;
            yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.ClosestTouch)
                .FailOnDespawnedNullOrForbidden(TargetIndex.B);
            yield return Toils_Haul.TakeToInventory(TargetIndex.B, new System.Func<int>(delegate
            {
                Thing stack = job.GetTarget(TargetIndex.B).Thing;
                if (stack == null)
                    return 0;
                int need = needCost - pawn.inventory.innerContainer.TotalStackCountOfDef(essenceDef);
                return Mathf.Min(need, stack.stackCount);
            }));
            yield return Toils_Jump.Jump(collectLoop);
            yield return collectDone;

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch);
            Toil wait = Toils_General.Wait(RepairDurationTicks, TargetIndex.A);
            wait.WithProgressBarToilDelay(TargetIndex.A);
            yield return wait;
            yield return Toils_General.DoAtomic(delegate { FinishRepair(essenceDef); });
        }

        private void FinishRepair(ThingDef essenceDef)
        {
            Thing target = Bench?.HeldItem;
            if (target == null || target.Destroyed || target.def == null || !target.def.useHitPoints)
                return;
            int cost = RepairGearMenu.RepairCost(target);
            if (cost <= 0)
                return;
            List<ResolvedMaterial> mats = new List<ResolvedMaterial> { new ResolvedMaterial(essenceDef, cost) };
            if (!EnhanceLadder.ConsumeFromInventory(pawn, mats))
            {
                Messages.Message("装备修复中止：魔力精华在作业期间被挪用或不足", pawn,
                    MessageTypeDefOf.RejectInput, false);
                return;
            }
            EnhanceCondition.FillToMax(target);
            Thing station = Bench?.parent ?? job.GetTarget(TargetIndex.A).Thing;
            if (SoundDefOf.EnergyShield_Reset != null && station != null)
                SoundDefOf.EnergyShield_Reset.PlayOneShot(new TargetInfo(station.Position, Map));
            if (station != null)
                MoteMaker.ThrowText(station.DrawPos, Map, "耐久已修复", Color.cyan, 3f);
            Messages.Message("装备修复完成：「" + target.LabelCap + "」耐久已恢复至 " + target.HitPoints
                + "/" + target.MaxHitPoints + "（消耗魔力精华×" + cost + "；右键强化台取出）",
                new LookTargets(station), MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
