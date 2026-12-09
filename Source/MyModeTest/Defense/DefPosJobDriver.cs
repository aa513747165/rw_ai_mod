using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace MyModeTest
{
    /// <summary>
    /// 归位作业（移植自 JobDriver_DraftToPosition）：征召并前往防御位；
    /// 落点四邻有可操作炮塔（InteractionCell 对准落点）则自动接管，否则精确走位。
    /// </summary>
    public class JobDriver_MMTDraftToPosition : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(TargetA, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            AddFailCondition(() =>
                !(pawn.IsColonistPlayerControlled
                  || pawn.IsColonySubhumanPlayerControlled
                  || pawn.IsColonyMechPlayerControlled)
                || pawn.Downed
                || pawn.drafter == null);
            Toil toil = new Toil
            {
                initAction = () =>
                {
                    pawn.drafter.Drafted = true;
                    CompMannable turret = TryFindMannableGunAtPosition(pawn, TargetLocA);
                    if (turret != null)
                    {
                        Job manJob = JobMaker.MakeJob(JobDefOf.ManTurret, turret.parent);
                        pawn.jobs.TryTakeOrderedJob(manJob, JobTag.DraftedOrder);
                        FleckMaker.Static(turret.parent.InteractionCell, pawn.Map, FleckDefOf.FeedbackGoto);
                    }
                    else
                    {
                        IntVec3 amendedPosition = RCellFinder.BestOrderedGotoDestNear(TargetLocA, pawn);
                        Job gotoJob = JobMaker.MakeJob(JobDefOf.Goto, amendedPosition);
                        pawn.jobs.TryTakeOrderedJob(gotoJob, JobTag.DraftedOrder);
                        FleckMaker.Static(amendedPosition, pawn.Map, FleckDefOf.FeedbackGoto);
                    }
                }
            };
            yield return toil;
        }

        /// <summary>检查落点四邻是否有可操作武器（工作标签不被禁用）。</summary>
        private static CompMannable TryFindMannableGunAtPosition(Pawn forPawn, IntVec3 position)
        {
            if (!forPawn.RaceProps.ToolUser)
                return null;
            IntVec3[] cardinals = GenAdj.CardinalDirections;
            for (int i = 0; i < cardinals.Length; i++)
            {
                IntVec3 cell = cardinals[i] + position;
                if (!cell.InBounds(forPawn.Map))
                    continue;
                List<Thing> things = forPawn.Map.thingGrid.ThingsListAt(cell);
                for (int j = 0; j < things.Count; j++)
                {
                    ThingWithComps thing = things[j] as ThingWithComps;
                    CompMannable comp = thing?.GetComp<CompMannable>();
                    if (comp == null || thing.InteractionCell != position)
                        continue;
                    CompProperties_Mannable props = comp.Props;
                    if (props == null || props.manWorkType == WorkTags.None || forPawn.story == null ||
                        forPawn.WorkTagIsDisabled(props.manWorkType))
                        continue;
                    return comp;
                }
            }
            return null;
        }
    }
}
