using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>附魔升阶右键菜单构建（I→V，升 II/III/IV/V 四档材料，100% 成功；狗粮为任意模块物品，不限 def/稀有度/阶级）。</summary>
    public static class EnchantTierUpMenu
    {
        public static IEnumerable<FloatMenuOption> BuildOptions(CompWeaponEnhanceBench bench, Pawn selPawn)
        {
            IEnchantable enh = bench?.Enhancement;
            if (enh == null)
                yield break;
            string equipName = bench.HeldItem != null ? bench.HeldItem.LabelCap.ToString() : "";
            if (enh.Enchants == null || enh.Enchants.Count == 0)
            {
                yield return new FloatMenuOption("词条升阶：" + equipName + "（尚未附魔）", null);
                yield break;
            }
            for (int i = 0; i < enh.Enchants.Count; i++)
            {
                ThingDef moduleDef = enh.Enchants[i];
                int rarity = enh.EnchantRarities != null && i < enh.EnchantRarities.Count ? enh.EnchantRarities[i] : 0;
                int tier = enh.EnchantTiers != null && i < enh.EnchantTiers.Count ? enh.EnchantTiers[i] : 1;
                string head = "词条升阶：" + moduleDef.label + " [" + EnchantConfig.RarityLabel(rarity)
                    + "·" + EnchantConfig.TierLabel(tier) + "]";
                if (!enh.CanUpgradeEnchantTier(i))
                {
                    yield return new FloatMenuOption(head + "（已达最高阶 V）", null);
                    continue;
                }
                int targetTier = tier + 1;
                string costText = EnchantConfig.DescribeTierUpCost(targetTier, moduleDef);
                List<ResolvedMaterial> mats = EnchantConfig.BuildTierUpMaterials(targetTier, moduleDef);
                int dogfoodNeed = EnchantConfig.DogfoodCountFor(targetTier);
                bool enough = EnchantConfig.CountModuleDogfood(selPawn.Map, selPawn) >= dogfoodNeed;
                foreach (ResolvedMaterial mat in mats)
                {
                    if (EnhanceLadder.CountAvailable(selPawn.Map, selPawn, mat.def) < mat.count)
                    {
                        enough = false;
                        break;
                    }
                }
                string label = head + " → " + EnchantConfig.TierLabel(targetTier) + "（需 " + costText + "）";
                int slotIndex = i;
                if (!enough)
                    yield return new FloatMenuOption(label + "——材料不足", null);
                else
                    yield return new FloatMenuOption(label, delegate { OrderUpgrade(selPawn, bench, slotIndex); });
            }
        }

        private static void OrderUpgrade(Pawn pawn, CompWeaponEnhanceBench bench, int slotIndex)
        {
            if (!pawn.CanReach(bench.parent, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                Messages.Message(pawn.LabelShort + " 无法到达强化台（路径不通）", pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            JobDef jobDef = MMT_WeaponEnhanceDefOf.MMT_UpgradeEnchantTier
                ?? DefDatabase<JobDef>.GetNamedSilentFail("MMT_UpgradeEnchantTier");
            if (jobDef == null)
                return;
            Job job = JobMaker.MakeJob(jobDef, bench.parent);
            job.count = slotIndex;
            pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }
    }

    /// <summary>
    /// 词条升阶作业：targetA = 强化台，job.count = 目标词条槽位索引。
    /// 存档安全：不持久化模块 def 字段，MakeNewToils 按当前槽位解析预期模块并 FailOn 校验。
    /// 连续收齐全部材料后才走到强化台结算（不同材料堆间直接跳转，不回台子；兼容 stackLimit=1 狗粮）。
    /// </summary>
    public class JobDriver_UpgradeEnchantTier : JobDriver
    {
        private const int UpgradeDurationTicks = 600;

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
            int slotIndex = job.count;
            IEnchantable enh = Bench?.Enhancement;
            ThingDef expectedModule = enh != null && enh.Enchants != null
                && slotIndex >= 0 && slotIndex < enh.Enchants.Count ? enh.Enchants[slotIndex] : null;
            int targetTier = expectedModule != null && enh.EnchantTiers != null && slotIndex < enh.EnchantTiers.Count
                ? enh.EnchantTiers[slotIndex] + 1 : 0;

            this.FailOn(() =>
            {
                IEnchantable cur = Bench?.Enhancement;
                return cur == null || cur.Enchants == null || slotIndex < 0 || slotIndex >= cur.Enchants.Count
                    || cur.Enchants[slotIndex] != expectedModule || !cur.CanUpgradeEnchantTier(slotIndex);
            });
            if (expectedModule == null || targetTier < 2)
                yield break;

            List<ResolvedMaterial> resolved = EnchantConfig.BuildTierUpMaterials(targetTier, expectedModule);
            foreach (ResolvedMaterial mat in resolved)
            {
                ResolvedMaterial cur = mat;
                Toil collectLoop = Toils_General.Label();
                Toil collectDone = Toils_General.Label();
                yield return collectLoop;
                yield return Toils_Jump.JumpIf(collectDone,
                    () => pawn.inventory.innerContainer.TotalStackCountOfDef(cur.def) >= cur.count);
                Toil findStack = new Toil();
                findStack.initAction = delegate
                {
                    Thing stack = GenClosest.ClosestThingReachable(pawn.Position, pawn.Map,
                        ThingRequest.ForDef(cur.def), PathEndMode.ClosestTouch, TraverseParms.For(pawn),
                        9999f, t => !t.IsForbidden(pawn) && pawn.CanReserve(t, 1, -1, null, false));
                    if (stack == null)
                    {
                        Messages.Message("词条升阶中止：地图上找不到可用的 " + cur.def.label,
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
                    int need = cur.count - pawn.inventory.innerContainer.TotalStackCountOfDef(cur.def);
                    return Mathf.Min(need, stack.stackCount);
                }));
                yield return Toils_Jump.Jump(collectLoop);
                yield return collectDone;
            }

            // 狗粮为任意附魔模块，结算时由 ConsumeModuleDogfood 直接从背包与地图原子扣除，无需预先搬运

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch);
            Toil wait = Toils_General.Wait(UpgradeDurationTicks, TargetIndex.A);
            wait.WithProgressBarToilDelay(TargetIndex.A);
            yield return wait;
            yield return Toils_General.DoAtomic(delegate { FinishUpgrade(slotIndex, expectedModule, targetTier); });
        }

        private void FinishUpgrade(int slotIndex, ThingDef expectedModule, int expectedTargetTier)
        {
            IEnchantable enh = Bench?.Enhancement;
            if (enh == null || enh.Enchants == null || slotIndex < 0 || slotIndex >= enh.Enchants.Count
                || enh.Enchants[slotIndex] != expectedModule || !enh.CanUpgradeEnchantTier(slotIndex))
                return;
            int currentTier = enh.EnchantTiers[slotIndex];
            int targetTier = currentTier + 1;
            int dogfoodNeed = EnchantConfig.DogfoodCountFor(targetTier);
            if (EnchantConfig.CountModuleDogfood(pawn.Map, pawn) < dogfoodNeed)
            {
                Messages.Message("词条升阶中止：狗粮模块不足", pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            List<ResolvedMaterial> mats = EnchantConfig.BuildTierUpMaterials(targetTier, expectedModule);
            if (!EnhanceLadder.ConsumeFromInventory(pawn, mats))
            {
                Messages.Message("词条升阶中止：材料在作业期间被挪用", pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            EnchantConfig.ConsumeModuleDogfood(pawn, dogfoodNeed);
            enh.UpgradeEnchantTier(slotIndex);
            Thing station = job.GetTarget(TargetIndex.A).Thing;
            if (SoundDefOf.EnergyShield_Reset != null && station != null)
                SoundDefOf.EnergyShield_Reset.PlayOneShot(new TargetInfo(station.Position, Map));
            if (station != null)
                MoteMaker.ThrowText(station.DrawPos, Map, "词条升阶成功", Color.cyan, 3f);
            int rarity = enh.EnchantRarities != null && slotIndex < enh.EnchantRarities.Count
                ? enh.EnchantRarities[slotIndex] : 0;
            Messages.Message("词条升阶成功：" + enh.ParentThing.LabelCap + " 的「" + expectedModule.label
                + "」提升至 " + EnchantConfig.TierLabel(targetTier) + " 阶（" + EnchantConfig.RarityLabel(rarity)
                + "·" + EnchantConfig.TierLabel(targetTier) + "）", new LookTargets(station),
                MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
