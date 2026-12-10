using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    // ========== 召唤兽圣愈脉冲（Isharu「圣愈之光」Boss 侧自动施放，移植自 RimWorld: Summons 的 HealingLight） ==========
    // 原作为手动指令：半径 9 内同派系 pawn 每人按 40 × HealthScale 的治疗量池回复伤口。
    // Boss 化后 AI 无法主动放友方技能，改为挂种族 comp 自动施放：
    // 冷却结束且处于战斗（有敌对目标）时，若圈内同派系 pawn（含自身）有伤则进入
    // 释光咏唱（warmup，原作 Release 2.2s），咏唱结束一次性结算范围治疗 + 金色治疗特效。
    // 无人受伤则短间隔后重试，不空放。玩家手动版走技能 MMT_BossIsharu_HealingLight
    // （CompAbilityEffect_MMTSkillHeal，healAmountPerHealthScale 同款系数）。

    public class CompProperties_MMTSummonHealPulse : CompProperties
    {
        /// <summary>施放间隔 tick（原作 CooldownTicks 15000 = 250s）。</summary>
        public int intervalTicks = 15000;
        /// <summary>治疗半径（格，原作 9）。</summary>
        public float radius = 9f;
        /// <summary>治疗量池系数：每目标 = 系数 × max(1, HealthScale)（原作 40）。</summary>
        public float healAmountPerHealthScale = 40f;
        /// <summary>释光咏唱 tick（原作 Release 2.2s = 132）。</summary>
        public int warmupTicks = 132;
        /// <summary>无人受伤时的重试间隔 tick。</summary>
        public int retryTicks = 600;
        /// <summary>治疗特效贴图/染色（金色圣光）。</summary>
        public string iconTexPath = "Things/Mote/HealingCross";
        public Color iconTint = new Color(1f, 0.82f, 0.45f);
        public Color particleTint = new Color(1f, 0.86f, 0.55f);
        public string particleFleckDefName = "MMT_Fleck_BuffSpark";
        /// <summary>结算时音效名（null = 不播）。</summary>
        public string soundDefName;

        public CompProperties_MMTSummonHealPulse()
        {
            compClass = typeof(CompSummonHealPulse);
        }
    }

    public class CompSummonHealPulse : ThingComp
    {
        private int ticksUntilNext = 300;
        private int warmupLeft = -1;

        public CompProperties_MMTSummonHealPulse Props => (CompProperties_MMTSummonHealPulse)props;

        private Pawn Pawn => parent as Pawn;

        public override void CompTick()
        {
            base.CompTick();
            Pawn pawn = Pawn;
            if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Downed)
            {
                return;
            }
            if (warmupLeft >= 0)
            {
                // 咏唱中：身上持续冒金色光点
                if (pawn.Map == Find.CurrentMap && pawn.IsHashIntervalTick(4))
                {
                    FleckDef fleck = DefDatabase<FleckDef>.GetNamedSilentFail(Props.particleFleckDefName);
                    if (fleck != null)
                    {
                        FleckCreationData data = FleckMaker.GetDataStatic(pawn.DrawPos, pawn.Map, fleck, Rand.Range(0.6f, 1f));
                        data.instanceColor = Props.particleTint;
                        pawn.Map.flecks.CreateFleck(data);
                    }
                }
                if (--warmupLeft == 0)
                {
                    Cast();
                }
                return;
            }
            if (--ticksUntilNext > 0)
            {
                return;
            }
            // 只在战斗中施放（有明确的敌对目标），且圈内确有可治疗的伤者
            if (pawn.mindState.enemyTarget == null)
            {
                ticksUntilNext = Props.retryTicks;
                return;
            }
            List<Pawn> patients = CollectPatients(pawn, true);
            if (patients.Count == 0)
            {
                ticksUntilNext = Props.retryTicks;
                return;
            }
            warmupLeft = Mathf.Max(1, Props.warmupTicks);
        }

        /// <summary>结算：圈内同派系 pawn 每人一个治疗量池，金光特效。</summary>
        private void Cast()
        {
            Pawn pawn = Pawn;
            List<Pawn> patients = CollectPatients(pawn, false);
            MMTHealUtil.Apply(pawn, patients, new MMTHealParams
            {
                healAmountPerHealthScale = Props.healAmountPerHealthScale,
                iconTexPath = Props.iconTexPath,
                iconTint = Props.iconTint,
                particleFleckDef = DefDatabase<FleckDef>.GetNamedSilentFail(Props.particleFleckDefName),
                particleTint = Props.particleTint,
                startSound = Props.soundDefName.NullOrEmpty() ? null : DefDatabase<SoundDef>.GetNamedSilentFail(Props.soundDefName)
            });
            ticksUntilNext = Mathf.Max(60, Props.intervalTicks);
        }

        /// <summary>半径内同派系 pawn（含自身）；onlyInjured=true 时只数有非永久伤口的。</summary>
        private List<Pawn> CollectPatients(Pawn pawn, bool onlyInjured)
        {
            List<Pawn> result = new List<Pawn>();
            foreach (Pawn p in MMTAbilityUtil.PawnsInRadius(pawn.Position, pawn.Map, Props.radius, pawn, true, true))
            {
                if (!onlyInjured || HasTreatableInjury(p))
                {
                    result.Add(p);
                }
            }
            return result;
        }

        private static bool HasTreatableInjury(Pawn p)
        {
            List<Hediff> hediffs = p.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_Injury injury && !injury.IsPermanent() && injury.Severity > 0.01f)
                {
                    return true;
                }
            }
            return false;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref ticksUntilNext, "ticksUntilNext", 300);
            Scribe_Values.Look(ref warmupLeft, "warmupLeft", -1);
        }
    }
}
