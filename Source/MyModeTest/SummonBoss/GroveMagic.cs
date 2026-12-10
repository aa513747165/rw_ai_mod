using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    // ========== 生命 grove 框架（召唤兽 Boss · Eiravel，移植自 RimWorld: Summons 的 Mending/VerdantPulse/ElderTree） ==========
    // Eiravel 是从不出手的治疗型召唤兽：Mending 单体愈合（4s CD）、VerdantPulse 翠绿脉冲
    // （r8 五波）、ElderTree 远古树（r15 三波：20→35→全愈，含止血+清失血）。
    // 治疗量池 = 系数 × max(1, 目标体型)（原作 Grove.Mend 同口径，复用第十七步 healAmountPerHealthScale）。
    // 友方技能 AI 无法瞄准，Boss 侧全部由种族 comp CompMMTGroveKeeper 自动施放
    // （优先级：远古树(长 CD，重伤时) > 翠绿脉冲(圈内有伤者) > 单体愈合(4s 短 CD)）；
    // 玩家侧同名技能手动施放（Dev 授予）。
    // 远古树视觉：ElderTreeBare 主干 + Crown0~7 树冠帧随生长展开 + 发光层（原作 Grove/ 贴图）。

    /// <summary> grove 治疗工具（原作 Grove 类复刻）。 </summary>
    public static class MMTGroveUtil
    {
        /// <summary>圈内同派系 pawn（含自身）。</summary>
        public static List<Pawn> FriendsAround(Thing creature, Vector3 at, float radius)
        {
            List<Pawn> result = new List<Pawn>();
            foreach (Pawn p in creature.Map.mapPawns.AllPawnsSpawned)
            {
                if (!p.Dead && p.Faction == creature.Faction
                    && (p.DrawPos - at).MagnitudeHorizontal() <= radius)
                {
                    result.Add(p);
                }
            }
            result.SortBy(t => t.thingIDNumber);
            return result;
        }

        /// <summary>全愈（原作 Grove.HealFully）：全部非永久伤口回满 + 止血包扎 + 清失血。</summary>
        public static float HealFully(Pawn patient)
        {
            if (patient == null || patient.Dead || patient.health == null)
            {
                return 0f;
            }
            float healed = 0f;
            foreach (Hediff_Injury injury in patient.health.hediffSet.hediffs
                .OfType<Hediff_Injury>().Where(h => !h.IsPermanent()).ToList())
            {
                healed += injury.Severity;
                injury.Heal(injury.Severity + 1f);
            }
            foreach (Hediff h in patient.health.hediffSet.hediffs.ToList())
            {
                if (h.Bleeding && h.TendableNow(true))
                {
                    h.Tended(1f, 1f, 0);
                }
            }
            Hediff bloodLoss = patient.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss);
            if (bloodLoss != null)
            {
                patient.health.RemoveHediff(bloodLoss);
            }
            return healed;
        }

        /// <summary>按原作 HealingLight.Heal 口径的量池治疗（重伤优先 + 止血）+ 绿色治疗特效。</summary>
        public static void Mend(Thing healer, Pawn patient, float amountPerHealthScale, Color tint, SoundDef sound = null)
        {
            MMTHealUtil.ApplyOne(patient, new MMTHealParams
            {
                healAmountPerHealthScale = amountPerHealthScale,
                iconTint = tint,
                particleTint = tint
            });
            if (sound != null && patient.Spawned)
            {
                SoundStarter.PlayOneShot(sound, new TargetInfo(patient.Position, patient.Map));
            }
        }
    }

    // ========== Boss 侧自动施放 comp（治疗型 Boss 的"AI"） ==========

    public class CompProperties_MMTGroveKeeper : CompProperties
    {
        /// <summary>单体愈合：间隔 tick（原作 240）、射程（原作 14）、量池系数（原作 25）。</summary>
        public int mendingIntervalTicks = 240;
        public float mendingRange = 14f;
        public float mendingHeal = 25f;
        /// <summary>翠绿脉冲：间隔 tick（原作 1200）、半径（原作 8）、每波系数（原作 10）、波数/间隔（原作 5 / 1.2s）。</summary>
        public int pulseIntervalTicks = 1200;
        public float pulseRadius = 8f;
        public float pulseHeal = 10f;
        public int pulseCount = 5;
        public int pulseEveryTicks = 72;
        /// <summary>远古树：间隔 tick（Boss 化 15000）、半径（原作 15）；自身伤势超过该比例才动用。</summary>
        public int treeIntervalTicks = 15000;
        public float treeRadius = 15f;
        public float treeSeverityGate = 0.25f;
        public Color healTint = new Color(0.55f, 1f, 0.55f);

        public CompProperties_MMTGroveKeeper()
        {
            compClass = typeof(CompMMTGroveKeeper);
        }
    }

    /// <summary>生命使者自动施放：远古树（自身重伤时） > 翠绿脉冲（圈内有伤者） > 单体愈合。</summary>
    public class CompMMTGroveKeeper : ThingComp
    {
        private int mendingCd = 120;
        private int pulseCd = 600;
        private int treeCd = 1800;

        public CompProperties_MMTGroveKeeper Props => (CompProperties_MMTGroveKeeper)props;

        private Pawn Pawn => parent as Pawn;

        public override void CompTick()
        {
            base.CompTick();
            Pawn pawn = Pawn;
            if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Downed)
            {
                return;
            }
            // 不再要求 enemyTarget：裸生成（无 lord）时 mindState.enemyTarget 恒 null，
            // 会导致治疗永远停摆；治疗类本就以"有伤者"为触发条件，无需战斗门槛。
            if (treeCd > 0) treeCd--;
            if (pulseCd > 0) pulseCd--;
            if (mendingCd > 0) mendingCd--;
            // 远古树：自身伤势超门槛即种在脚下
            if (treeCd <= 0 && InjuryRatio(pawn) >= Props.treeSeverityGate && CastElderTree(pawn, pawn.Position))
            {
                treeCd = Props.treeIntervalTicks;
                return;
            }
            // 翠绿脉冲：圈内有伤者
            if (pulseCd <= 0 && InjuredFriends(pawn, pawn.DrawPos, Props.pulseRadius).Count > 0)
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_VerdantPulse");
                if (def != null)
                {
                    Thing_MMTVerdantPulse pulse = (Thing_MMTVerdantPulse)GenSpawn.Spawn(def, pawn.Position, pawn.Map);
                    pulse.Setup(pawn, Props.pulseHeal, Props.pulseRadius, Props.pulseCount, Props.pulseEveryTicks, Props.healTint);
                    pulseCd = Props.pulseIntervalTicks;
                    return;
                }
            }
            // 单体愈合：圈内最重伤的友军
            if (mendingCd <= 0)
            {
                Pawn worst = InjuredFriends(pawn, pawn.DrawPos, Props.mendingRange)
                    .OrderByDescending(InjuryRatio).FirstOrDefault();
                if (worst != null)
                {
                    MMTGroveUtil.Mend(pawn, worst, Props.mendingHeal, Props.healTint);
                    mendingCd = Props.mendingIntervalTicks;
                }
                else
                {
                    mendingCd = 60;
                }
            }
        }

        private bool CastElderTree(Pawn pawn, IntVec3 cell)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_ElderTree");
            if (def == null)
            {
                return false;
            }
            Thing_MMTElderTree tree = (Thing_MMTElderTree)GenSpawn.Spawn(def, cell, pawn.Map);
            tree.Setup(pawn, Props.treeRadius, Props.healTint);
            return true;
        }

        private static float InjuryRatio(Pawn p)
        {
            return 1f - p.health.summaryHealth.SummaryHealthPercent;
        }

        private static List<Pawn> InjuredFriends(Pawn pawn, Vector3 at, float radius)
        {
            return MMTGroveUtil.FriendsAround(pawn, at, radius)
                .Where(p => InjuryRatio(p) > 0.005f).ToList();
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref mendingCd, "mendingCd", 120);
            Scribe_Values.Look(ref pulseCd, "pulseCd", 600);
            Scribe_Values.Look(ref treeCd, "treeCd", 1800);
        }
    }

    // ========== Special · 翠绿脉冲（VerdantPulse：r8 五波治疗） ==========

    /// <summary>翠绿脉冲实体：跟随施法者，每间隔一波治疗圈内友军（原作 0.6s 首波 + 1.2s×4）。</summary>
    public class Thing_MMTVerdantPulse : Thing
    {
        private Thing caster;
        private float healPerWave = 10f;
        private float radius = 8f;
        private int wavesLeft;
        private int ticksUntilNext = 36;
        private int pulseEvery = 72;
        private Color tint = new Color(0.55f, 1f, 0.55f);
        private int age;
        private bool loadedFromSave;

        public void Setup(Thing caster, float healPerWave, float radius, int waves, int pulseEveryTicks, Color tint)
        {
            this.caster = caster;
            this.healPerWave = healPerWave;
            this.radius = radius;
            wavesLeft = Mathf.Max(1, waves);
            pulseEvery = Mathf.Max(1, pulseEveryTicks);
            ticksUntilNext = 36;
            this.tint = tint;
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        protected override void Tick()
        {
            base.Tick();
            if (loadedFromSave || Map == null || caster == null || caster.Destroyed || !caster.Spawned)
            {
                Destroy();
                return;
            }
            age++;
            if (--ticksUntilNext > 0)
            {
                return;
            }
            ticksUntilNext = pulseEvery;
            foreach (Pawn p in MMTGroveUtil.FriendsAround(caster, caster.DrawPos, radius))
            {
                MMTGroveUtil.Mend(caster, p, healPerWave, tint);
            }
            if (--wavesLeft <= 0)
            {
                Destroy();
            }
        }

        /// <summary>自绘：每波一圈扩散绿环。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (caster == null || Map != Find.CurrentMap)
            {
                return;
            }
            float t = 1f - ticksUntilNext / (float)pulseEvery;
            Color ring = tint;
            ring.a = 0.5f * (1f - t);
            MMTDelayedStrikeUtil.DrawWarningCircle(caster.Position, radius * MMTSweepBeamUtil.Smooth01(t), ring, age);
        }
    }

    // ========== 玩家技能出口：翠绿脉冲 ==========

    public class CompProperties_MMTVerdantPulse : CompProperties_AbilityEffect
    {
        public float radius = 8f;
        public float healPerWave = 10f;
        public int pulseCount = 5;
        public float pulseEverySeconds = 1.2f;
        public Color healTint = new Color(0.55f, 1f, 0.55f);

        public CompProperties_MMTVerdantPulse()
        {
            compClass = typeof(CompAbilityEffect_MMTVerdantPulse);
        }
    }

    /// <summary>翠绿脉冲技能：施放后在自身周围连续五波治疗（效果以自身为圆心）。</summary>
    public class CompAbilityEffect_MMTVerdantPulse : CompAbilityEffect
    {
        public new CompProperties_MMTVerdantPulse Props => (CompProperties_MMTVerdantPulse)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_VerdantPulse");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_VerdantPulse 定义，无法施放翠绿脉冲");
                return;
            }
            Thing_MMTVerdantPulse pulse = (Thing_MMTVerdantPulse)GenSpawn.Spawn(def, caster.Position, map);
            pulse.Setup(caster, Props.healPerWave, Props.radius, Props.pulseCount,
                Props.pulseEverySeconds.SecondsToTicks(), Props.healTint);
        }
    }

    // ========== Ecstasy · 远古树（ElderTree：种树一瞬，三波治疗 20→35→全愈） ==========

    public class CompProperties_MMTElderTree : CompProperties_MMTAoETargetBase
    {
        /// <summary>三波治疗时点秒（原作 5.2 / 7.6 / 9.8）与系数（20 / 35 / 全愈）。</summary>
        public float firstWaveSeconds = 5.2f;
        public float secondWaveSeconds = 7.6f;
        public float lastWaveSeconds = 9.8f;
        public float firstHeal = 20f;
        public float secondHeal = 35f;
        /// <summary>树消散秒（原作 Dissolve 12.4）。</summary>
        public float dissolveSeconds = 12.4f;
        /// <summary>树高（格，视觉）。</summary>
        public float treeDrawSize = 9f;
        public Color healTint = new Color(0.55f, 1f, 0.55f);

        public CompProperties_MMTElderTree()
        {
            compClass = typeof(CompAbilityEffect_MMTElderTree);
            radius = 15f;
            targetFriendly = true;
        }
    }

    public class CompAbilityEffect_MMTElderTree : CompAbilityEffect_MMTAoETargetBase
    {
        public new CompProperties_MMTElderTree Props => (CompProperties_MMTElderTree)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_ElderTree");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_ElderTree 定义，无法唤起远古树");
                return;
            }
            Thing_MMTElderTree tree = (Thing_MMTElderTree)GenSpawn.Spawn(def, target.Cell, map);
            tree.Setup(caster, Props);
        }
    }

    /// <summary>远古树实体：巨树生长（主干+树冠帧展开），三波治疗圈内友军后消散。</summary>
    public class Thing_MMTElderTree : Thing
    {
        private Thing caster;
        private float radius = 15f;
        private float firstHeal = 20f;
        private float secondHeal = 35f;
        private int firstWaveTick = 312;
        private int secondWaveTick = 456;
        private int lastWaveTick = 588;
        private int dissolveTick = 744;
        private float treeDrawSize = 9f;
        private Color tint = new Color(0.55f, 1f, 0.55f);
        private int age;
        private int waves;
        private Material treeMat;
        private Material treeGlowMat;
        private Material[] crownMats;
        private Material crownGlowMat;
        private bool loadedFromSave;

        public void Setup(Thing caster, CompProperties_MMTElderTree p)
        {
            Setup(caster, p.radius, p.healTint);
            firstHeal = p.firstHeal;
            secondHeal = p.secondHeal;
            firstWaveTick = p.firstWaveSeconds.SecondsToTicks();
            secondWaveTick = p.secondWaveSeconds.SecondsToTicks();
            lastWaveTick = p.lastWaveSeconds.SecondsToTicks();
            dissolveTick = p.dissolveSeconds.SecondsToTicks();
            treeDrawSize = p.treeDrawSize;
        }

        /// <summary>Boss 自动施放侧的简化入口（默认原作数值）。</summary>
        public void Setup(Thing caster, float radius, Color tint)
        {
            this.caster = caster;
            this.radius = radius;
            this.tint = tint;
            treeMat = MaterialPool.MatFrom("Things/Pawn/Summons/Grove/ElderTreeBare", ShaderDatabase.Transparent, Color.white);
            treeGlowMat = MaterialPool.MatFrom("Things/Pawn/Summons/Grove/ElderTreeBareGlow", ShaderDatabase.MoteGlow, tint);
            crownGlowMat = MaterialPool.MatFrom("Things/Pawn/Summons/Grove/ElderTreeCrownGlow", ShaderDatabase.MoteGlow, tint);
            crownMats = new Material[8];
            for (int i = 0; i < 8; i++)
            {
                crownMats[i] = MaterialPool.MatFrom("Things/Pawn/Summons/Grove/ElderTreeCrown" + i, ShaderDatabase.Transparent, Color.white);
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        protected override void Tick()
        {
            base.Tick();
            if (loadedFromSave || Map == null || caster == null || caster.Destroyed)
            {
                Destroy();
                return;
            }
            age++;
            Vector3 at = Position.ToVector3Shifted();
            if ((waves == 0 && age >= firstWaveTick) || (waves == 1 && age >= secondWaveTick))
            {
                float amount = waves == 0 ? firstHeal : secondHeal;
                waves++;
                foreach (Pawn p in MMTGroveUtil.FriendsAround(caster, at, radius))
                {
                    MMTGroveUtil.Mend(caster, p, amount, tint);
                }
            }
            else if (waves == 2 && age >= lastWaveTick)
            {
                waves++;
                foreach (Pawn p in MMTGroveUtil.FriendsAround(caster, at, radius))
                {
                    MMTGroveUtil.HealFully(p);
                    FleckMaker.ThrowMetaIcon(p.Position, Map, FleckDefOf.HealingCross);
                }
                // 多地图同开时只震当前图的屏
                if (Map == Find.CurrentMap)
                {
                    Find.CameraDriver.shaker.DoShake(0.6f);
                }
            }
            if (age >= dissolveTick)
            {
                Destroy();
            }
        }

        /// <summary>自绘：主干随时间拔高（缩放），树冠帧按生长进度展开，发光层呼吸。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (treeMat == null || Map != Find.CurrentMap)
            {
                return;
            }
            // 生长 0→6.4s 展开，消散前 1s 淡出
            float grow = MMTSweepBeamUtil.Smooth01(age / 384f);
            float fade = Mathf.Clamp01((dissolveTick - age) / 60f);
            Vector3 pos = Position.ToVector3Shifted();
            pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            float size = treeDrawSize * Mathf.Lerp(0.3f, 1f, grow);
            float sway = 1f + 0.03f * Mathf.Sin(age * 0.05f);
            Color plain = new Color(1f, 1f, 1f, fade);
            treeMat.color = plain;
            Graphics.DrawMesh(MeshPool.plane10,
                Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(size * sway, 1f, size)), treeMat, 0);
            // 树冠帧：生长进度映射到 0~7 帧
            if (crownMats != null)
            {
                int frame = Mathf.Clamp(Mathf.FloorToInt(grow * 7.999f), 0, 7);
                Material crown = crownMats[frame];
                if (crown != null)
                {
                    crown.color = plain;
                    Graphics.DrawMesh(MeshPool.plane10,
                        Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(size * sway, 1f, size)), crown, 0);
                }
            }
            // 发光层呼吸
            if (treeGlowMat != null)
            {
                float pulse = 0.55f + 0.25f * Mathf.Sin(age * 0.11f);
                treeGlowMat.color = new Color(tint.r, tint.g, tint.b, pulse * fade);
                Graphics.DrawMesh(MeshPool.plane10,
                    Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(size, 1f, size)), treeGlowMat, 0);
            }
        }
    }
}
