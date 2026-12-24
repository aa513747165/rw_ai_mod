using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>模块物品升稀菜单（F~B 逐级升至 E~A，100% 成功；S~SSS 不可制造不可升稀）。</summary>
    public static class ModuleRarityUpMenu
    {
        public static void StartSelection(Pawn selPawn, Thing benchThing)
        {
            if (selPawn?.Map == null || benchThing == null)
                return;
            if (!selPawn.CanReach(benchThing, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                Messages.Message(selPawn.LabelShort + " 无法到达强化台（路径不通）", selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }

            Dictionary<string, List<Thing>> groups = new Dictionary<string, List<Thing>>();
            foreach (Thing t in FindUpgradeableModules(selPawn))
            {
                int rarity = EnchantConfig.ClampRarity(t.TryGetComp<CompEnchantModule>()?.rarityIndex ?? 0);
                string key = t.def.defName + "|" + rarity;
                if (!groups.TryGetValue(key, out List<Thing> list))
                {
                    list = new List<Thing>();
                    groups[key] = list;
                }
                list.Add(t);
            }
            if (groups.Count == 0)
            {
                Messages.Message("没有可升稀的模块（需要 F~B 稀有度的附魔模块；A 已达可升稀上限，S~SSS 为 Boss 专属）",
                    selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }

            JobDef jobDef = MMT_WeaponEnhanceDefOf.MMT_UpgradeModuleRarity
                ?? DefDatabase<JobDef>.GetNamedSilentFail("MMT_UpgradeModuleRarity");
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (List<Thing> group in groups.Values)
            {
                Thing rep = group[0];
                int fromRarity = EnchantConfig.ClampRarity(rep.TryGetComp<CompEnchantModule>()?.rarityIndex ?? 0);
                int targetRarity = fromRarity + 1;
                string label = rep.def.label + " [" + EnchantConfig.RarityLabel(fromRarity) + "] → ["
                    + EnchantConfig.RarityLabel(targetRarity) + "]（需 "
                    + EnchantConfig.DescribeRarityUpCost(targetRarity) + "；可升 " + group.Count + " 件）";
                if (jobDef == null || !HasEnoughMaterials(selPawn, targetRarity))
                    options.Add(new FloatMenuOption(label + "——材料不足", null));
                else
                {
                    Thing local = rep;
                    options.Add(new FloatMenuOption(label, delegate
                    {
                        Job job = JobMaker.MakeJob(jobDef, benchThing, local);
                        job.count = targetRarity;
                        selPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                    }));
                }
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        public static bool HasEnoughMaterials(Pawn pawn, int targetRarity)
        {
            foreach (ResolvedMaterial mat in EnchantConfig.BuildRarityUpMaterials(targetRarity))
            {
                if (EnhanceLadder.CountAvailable(pawn.Map, pawn, mat.def) < mat.count)
                    return false;
            }
            return true;
        }

        public static List<Thing> FindUpgradeableModules(Pawn pawn)
        {
            List<Thing> list = new List<Thing>();
            if (pawn?.Map?.listerThings != null)
            {
                foreach (Thing t in pawn.Map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver))
                {
                    CompEnchantModule mc = t.TryGetComp<CompEnchantModule>();
                    if (mc != null && mc.rarityIndex >= 0 && mc.rarityIndex < 5 && !t.IsForbidden(pawn))
                        list.Add(t);
                }
            }
            if (pawn?.inventory != null)
            {
                foreach (Thing t in pawn.inventory.innerContainer)
                {
                    CompEnchantModule mc = t.TryGetComp<CompEnchantModule>();
                    if (mc != null && mc.rarityIndex >= 0 && mc.rarityIndex < 5)
                        list.Add(t);
                }
            }
            return list;
        }
    }

    /// <summary>
    /// 模块物品升稀作业：targetA = 强化台，targetB = 代表模块（只读取其 def，不对 B 做 Despawned FailOn），
    /// job.count = 目标稀有度（1~5，即 E~A）。收集材料后走到强化台，原地改写模块 CompEnchantModule.rarityIndex，
    /// 不新建 Thing、不经普通账单生产，读档中断安全。
    /// </summary>
    public class JobDriver_UpgradeModuleRarity : JobDriver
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

            ThingDef moduleDef = job.GetTarget(TargetIndex.B).Thing?.def;
            int targetRarity = Mathf.Clamp(job.count, 1, 5);
            int fromRarity = targetRarity - 1;
            this.FailOn(() => FindTargetModule(moduleDef, fromRarity) == null);
            if (moduleDef == null)
                yield break;

            List<ResolvedMaterial> resolved = EnchantConfig.BuildRarityUpMaterials(targetRarity);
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
                        Messages.Message("模块升稀中止：地图上找不到可用的 " + cur.def.label,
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

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch);
            Toil wait = Toils_General.Wait(UpgradeDurationTicks, TargetIndex.A);
            wait.WithProgressBarToilDelay(TargetIndex.A);
            yield return wait;
            yield return Toils_General.DoAtomic(delegate { FinishRarityUp(moduleDef, fromRarity, targetRarity); });
        }

        private Thing FindTargetModule(ThingDef moduleDef, int fromRarity)
        {
            if (moduleDef == null)
                return null;
            if (pawn.inventory != null)
            {
                foreach (Thing t in pawn.inventory.innerContainer)
                {
                    if (t.def == moduleDef && t.TryGetComp<CompEnchantModule>()?.rarityIndex == fromRarity)
                        return t;
                }
            }
            if (pawn.Map?.listerThings != null)
            {
                foreach (Thing t in pawn.Map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver))
                {
                    if (t.def == moduleDef && !t.IsForbidden(pawn)
                        && t.TryGetComp<CompEnchantModule>()?.rarityIndex == fromRarity)
                        return t;
                }
            }
            return null;
        }

        private void FinishRarityUp(ThingDef moduleDef, int fromRarity, int targetRarity)
        {
            Thing target = FindTargetModule(moduleDef, fromRarity);
            if (target == null)
            {
                Messages.Message("模块升稀中止：目标模块已不在可及位置", pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            List<ResolvedMaterial> mats = EnchantConfig.BuildRarityUpMaterials(targetRarity);
            if (!EnhanceLadder.ConsumeFromInventory(pawn, mats))
            {
                Messages.Message("模块升稀中止：材料在作业期间被挪用", pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            target.TryGetComp<CompEnchantModule>().rarityIndex = targetRarity;
            Thing station = Bench?.parent ?? job.GetTarget(TargetIndex.A).Thing;
            if (SoundDefOf.EnergyShield_Reset != null && station != null)
                SoundDefOf.EnergyShield_Reset.PlayOneShot(new TargetInfo(station.Position, Map));
            if (station != null)
                MoteMaker.ThrowText(station.DrawPos, Map, "模块升稀成功", Color.cyan, 3f);
            Messages.Message("模块升稀成功：「" + moduleDef.label + "」稀有度提升至 "
                + EnchantConfig.RarityLabel(targetRarity) + "（安装后即为 " + EnchantConfig.RarityLabel(targetRarity) + " 词条）",
                new LookTargets(station), MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
