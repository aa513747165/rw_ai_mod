using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    // ========== 深渊 abyss 框架（召唤兽 Boss · Azrakh，移植自 RimWorld: Summons 的
    // EyeBeam/AbyssHold/Worldbreak/DreadWave） ==========
    // Azrakh 是爬出冥界之门的黑骨巨像，锁链缚住双臂。它永不离开升起之地
    // （DefModExtension_MMTImmobile 站桩 + MoveSpeed 1），但燃烧的目光跨越半张地图。
    // 技能：AbyssalGaze 深渊凝视（普攻：42 Burn/AP0.6 + 溅射 18/r2.4，射程 44.9，CD 3s）、
    // AbyssHold 锁链束缚（r4.5 敌人上束缚 hediff（移速×0.02=定身 20s），0.8s 后锁链拖曳
    // 拉到巨像身前——原作束缚/拖拽是两个指令，Boss 化合并为一键施放，CD 10s）、
    // Worldbreak 灭世赌博（Ecstasy：掷点 50%+10%/被缚≤90%——成功=冥握 r12 全体束缚后
    // 3×45 Burn/AP0.9 湮灭，失败=双发全图光束 34 Burn/AP0.7+建筑 220/AP1.0+沿途纵火，
    // 光束敌我不分（仅免自身与同派系），Boss 化长 CD）。
    // 战斗被动：恐惧光环（每 600tick 一圈 32 格/s 的恐惧波，波及的敌人上恐惧 hediff
    // （移速×0.65/瞄准×1.5/视觉-0.2，8s），人类近处 25%/远处 6% 恐慌逃跑）。

    /// <summary>深渊工具。</summary>
    public static class MMTAbyssUtil
    {
        /// <summary>深渊红（原作 glowColor (1, 0.25, 0.22)）。</summary>
        public static readonly Color AbyssRed = new Color(1f, 0.25f, 0.22f);

        /// <summary>束缚 hediff defName。</summary>
        public const string HeldDefName = "MMT_SummonAbyssHeld";

        public static bool IsHeld(Pawn pawn)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(HeldDefName);
            return pawn?.health != null && def != null && pawn.health.hediffSet.HasHediff(def);
        }

        /// <summary>上束缚（定身 20s，重复=刷新）+ 打断寻路 + 锁链音。</summary>
        public static void Hold(Thing caster, Pawn pawn)
        {
            if (pawn == null || pawn.Dead || !pawn.Spawned)
            {
                return;
            }
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(HeldDefName);
            if (def == null)
            {
                return;
            }
            Hediff old = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (old != null)
            {
                pawn.health.RemoveHediff(old);
            }
            pawn.health.AddHediff(def);
            pawn.pather?.StopDead();
            SoundDef chain = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonAzrakh_Chain");
            if (chain != null)
            {
                SoundStarter.PlayOneShot(chain, new TargetInfo(pawn.Position, pawn.Map));
            }
        }

        /// <summary>点是否在线段光束带上（原作 Worldbreak.OnBeam）。</summary>
        public static bool OnBeam(Vector3 p, Vector3 from, Vector3 to, float half)
        {
            Vector3 line = to - from;
            line.y = 0f;
            float len = line.magnitude;
            Vector3 dir = line / len;
            Vector3 delta = p - from;
            delta.y = 0f;
            float along = Vector3.Dot(delta, dir);
            if (along < -1f || along > len)
            {
                return false;
            }
            return (delta - dir * along).magnitude <= half;
        }

        /// <summary>光束线：从施法者眼前沿朝向拉到地图边缘外 3 格（原作 Worldbreak.BeamLine）。</summary>
        public static void BeamLine(Pawn pawn, out Vector3 from, out Vector3 to)
        {
            Vector3 facing = pawn.Rotation.FacingCell.ToVector3();
            from = pawn.DrawPos + facing * 2.5f;
            from.y = 0f;
            Map map = pawn.Map;
            float dx = facing.x > 0f ? map.Size.x - from.x : facing.x < 0f ? from.x : float.MaxValue;
            float dz = facing.z > 0f ? map.Size.z - from.z : facing.z < 0f ? from.z : float.MaxValue;
            to = from + facing * (Mathf.Min(dx, dz) + 3f);
        }

        /// <summary>光束打击（原作 Worldbreak.BeamStrike）：线上 pawn 34 Burn/AP0.7 + 60% 引燃，
        /// 建筑 220 Burn/AP1.0，沿途 30% 格点火。敌我不分（仅免自身与同派系）。</summary>
        public static void BeamStrike(Thing caster, Vector3 from, Vector3 to)
        {
            Map map = caster.Map;
            float angle = (to - from).AngleFlat();
            Faction faction = caster.Faction;
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p == caster || p.Dead || (faction != null && p.Faction == faction)
                    || !OnBeam(p.DrawPos, from, to, 2.5f))
                {
                    continue;
                }
                p.TakeDamage(new DamageInfo(DamageDefOf.Burn, 34f, 0.7f, angle, caster));
                if (p.Spawned && !p.Dead && Rand.Chance(0.6f))
                {
                    FireUtility.TryAttachFire(p, Rand.Range(0.3f, 0.6f), caster);
                }
            }
            foreach (Thing b in map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial).ToList())
            {
                if (b.Spawned && OnBeam(b.TrueCenter(), from, to, 2.9f))
                {
                    b.TakeDamage(new DamageInfo(DamageDefOf.Burn, 220f, 1f, angle, caster));
                }
            }
            Vector3 dir = (to - from).normalized;
            Vector3 side = new Vector3(dir.z, 0f, -dir.x);
            float len = (to - from).magnitude;
            for (float along = 2f; along < len; along++)
            {
                for (float off = -2.5f; off <= 2.5f; off++)
                {
                    IntVec3 cell = (from + dir * along + side * off).ToIntVec3();
                    if (cell.InBounds(map) && Rand.Chance(0.3f))
                    {
                        FireUtility.TryStartFireIn(cell, map, Rand.Range(0.4f, 0.9f), caster, null);
                    }
                }
            }
        }
    }

    // ========== Basic · 深渊凝视（EyeBeam：光束点名 + 溅射） ==========

    public class CompProperties_MMTAbyssGaze : CompProperties_AbilityEffect
    {
        /// <summary>直击伤害/穿甲（原作 42 / AP0.6）与溅射伤害/半径（18 / r2.4）。</summary>
        public float damage = 42f;
        public float armorPenetration = 0.6f;
        public float splashDamage = 18f;
        public float splashRadius = 2.4f;

        public CompProperties_MMTAbyssGaze()
        {
            compClass = typeof(CompAbilityEffect_MMTAbyssGaze);
        }
    }

    public class CompAbilityEffect_MMTAbyssGaze : CompAbilityEffect
    {
        public new CompProperties_MMTAbyssGaze Props => (CompProperties_MMTAbyssGaze)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null || !target.IsValid)
            {
                return;
            }
            Vector3 hitPos = target.HasThing ? target.Thing.DrawPos : target.Cell.ToVector3Shifted();
            // 光束视觉 + 音
            ThingDef beamDef = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_GazeBeam");
            if (beamDef != null)
            {
                Thing_MMTGazeBeam beam = (Thing_MMTGazeBeam)GenSpawn.Spawn(beamDef, caster.Position, map);
                beam.Setup(caster.DrawPos, hitPos);
            }
            SoundDef beamSound = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonAzrakh_Beam");
            if (beamSound != null)
            {
                SoundStarter.PlayOneShot(beamSound, new TargetInfo(target.Cell, map));
            }
            FleckMaker.Static(hitPos, map, FleckDefOf.ExplosionFlash, 1.1f);
            // 直击
            if (target.Thing != null && !target.Thing.Destroyed)
            {
                target.Thing.TakeDamage(new DamageInfo(DamageDefOf.Burn, Props.damage,
                    Props.armorPenetration, (hitPos - caster.DrawPos).AngleFlat(), caster));
            }
            // 溅射（原作 splashRadius 2.4 / splashDamage 18，免施法者同派系）
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p == target.Thing || p.Dead || (caster.Faction != null && p.Faction == caster.Faction)
                    || (p.DrawPos - hitPos).MagnitudeHorizontal() > Props.splashRadius)
                {
                    continue;
                }
                p.TakeDamage(new DamageInfo(DamageDefOf.Burn, Props.splashDamage,
                    Props.armorPenetration, (p.DrawPos - caster.DrawPos).AngleFlat(), caster));
            }
        }
    }

    /// <summary>凝视光束实体：发射口→命中点的红色光束，15tick 淡出。读档即销毁。</summary>
    public class Thing_MMTGazeBeam : Thing
    {
        private Vector3 from;
        private Vector3 to;
        private int age;
        private Material mat;
        private bool loadedFromSave;

        public void Setup(Vector3 from, Vector3 to)
        {
            this.from = from;
            this.to = to;
            mat = MaterialPool.MatFrom("Things/Pawn/Summons/Fx/Streak", ShaderDatabase.MoteGlow, MMTAbyssUtil.AbyssRed);
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        protected override void Tick()
        {
            base.Tick();
            if (loadedFromSave || ++age > 15)
            {
                Destroy();
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (mat == null || Map != Find.CurrentMap)
            {
                return;
            }
            Vector3 a = from;
            Vector3 b = to;
            a.y = b.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            Vector3 mid = (a + b) / 2f;
            float len = (b - a).magnitude;
            if (len < 0.1f)
            {
                return;
            }
            Color c = MMTAbyssUtil.AbyssRed;
            c.a = 1f - age / 15f;
            mat.color = c;
            Graphics.DrawMesh(MeshPool.plane10,
                Matrix4x4.TRS(mid, Quaternion.AngleAxis((b - a).AngleFlat(), Vector3.up),
                    new Vector3(len, 1f, 0.5f + 0.3f * c.a)), mat, 0);
        }
    }

    // ========== Special · 锁链束缚（AbyssHold：定身 + 拖到身前） ==========

    public class CompProperties_MMTAbyssHold : CompProperties_MMTAoETargetBase
    {
        /// <summary>拖曳延迟秒（原作 AbyssChainFx.Strike 0.4，Boss 化合并拉人取 0.8）与身前距离（原作 6）。</summary>
        public float pullDelaySeconds = 0.8f;
        public int frontCells = 6;

        public CompProperties_MMTAbyssHold()
        {
            compClass = typeof(CompAbilityEffect_MMTAbyssHold);
            radius = 4.5f;
            targetFriendly = false;
        }
    }

    public class CompAbilityEffect_MMTAbyssHold : CompAbilityEffect_MMTAoETargetBase
    {
        public new CompProperties_MMTAbyssHold Props => (CompProperties_MMTAbyssHold)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_AbyssChains");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_AbyssChains 定义，无法施放锁链束缚");
                return;
            }
            Thing_MMTAbyssChains chains = (Thing_MMTAbyssChains)GenSpawn.Spawn(def, target.Cell, map);
            chains.Setup(caster, Props);
            SoundDef swallow = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonAzrakh_Swallow");
            if (swallow != null)
            {
                SoundStarter.PlayOneShot(swallow, new TargetInfo(target.Cell, map));
            }
        }
    }

    /// <summary>锁链束缚实体：圈内敌人上束缚定身，0.8s 后锁链把他们拖到巨像身前。读档即销毁。</summary>
    public class Thing_MMTAbyssChains : Thing
    {
        private Pawn caster;
        private float radius = 4.5f;
        private int pullTick = 48;
        private int frontCells = 6;
        private int age;
        private bool pulled;
        private bool loadedFromSave;

        public void Setup(Pawn caster, CompProperties_MMTAbyssHold p)
        {
            this.caster = caster;
            radius = p.radius;
            pullTick = p.pullDelaySeconds.SecondsToTicks();
            frontCells = p.frontCells;
            // 上束缚必须在 Setup 做：GenSpawn.Spawn 内部的 SpawnSetup 早于 Setup 执行，
            // 那时 caster 还是 null，放 SpawnSetup 里会被 caster!=null 守卫永久跳过。
            if (Spawned && Map != null)
            {
                Vector3 center = DrawPos;
                foreach (Pawn pawn in MMTWindUtil.FoesAround(caster.Faction, Map, center, radius))
                {
                    MMTAbyssUtil.Hold(caster, pawn);
                }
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
            if (loadedFromSave || Map == null || caster == null)
            {
                Destroy();
                return;
            }
            age++;
            if (!pulled && age >= pullTick)
            {
                pulled = true;
                PullHeld();
            }
            if (age >= pullTick + 30)
            {
                Destroy();
            }
        }

        /// <summary>拖曳（原作 AbyssHold.Pull：身前 6 格找空位，PawnFlyer 拉过去）。</summary>
        private void PullHeld()
        {
            List<Pawn> held = Map.mapPawns.AllPawnsSpawned
                .Where(p => !p.Dead && p.HostileTo(caster) && MMTAbyssUtil.IsHeld(p))
                .ToList();
            HashSet<IntVec3> used = new HashSet<IntVec3>();
            ThingDef flyerDef = DefDatabase<ThingDef>.GetNamedSilentFail(MMTKnockbackUtil.VanillaFlyerDefName);
            foreach (Pawn p in held)
            {
                if (MMTImmobileUtil.IsImmobile(p))
                {
                    continue;
                }
                // 身前空位（原作：front=身前6格，r7 内找空格，找不到放宽到 r14）
                Vector3 pullDir = p.DrawPos - caster.DrawPos;
                pullDir.y = 0f;
                IntVec3 front = caster.Position
                    + IntVec3.FromVector3(pullDir.normalized * frontCells);
                List<IntVec3> cells = GenRadial.RadialCellsAround(front, 7f, true)
                    .Where(c => Free(c, used)).OrderBy(c => c.DistanceToSquared(front)).ToList();
                if (cells.Count == 0)
                {
                    cells = GenRadial.RadialCellsAround(caster.Position, 14f, true)
                        .Where(c => Free(c, used)).OrderBy(c => c.DistanceToSquared(front)).ToList();
                }
                if (cells.Count == 0 || flyerDef == null)
                {
                    continue;
                }
                IntVec3 landing = cells[0];
                used.Add(landing);
                IntVec3 origin = p.Position;
                p.jobs?.StopAll(false, true);
                PawnFlyer flyer = PawnFlyer.MakeFlyer(flyerDef, p, landing, null, null, false, null, null, LocalTargetInfo.Invalid);
                if (flyer.FlyingPawn == null && p.Spawned)
                {
                    p.DeSpawn();
                    flyer.GetDirectlyHeldThings().TryAdd(p);
                }
                GenSpawn.Spawn(flyer, origin, Map);
            }
        }

        /// <summary>空位判定：可站立 + 无 pawn（原作 Free 2.6 格近似）。</summary>
        private bool Free(IntVec3 cell, HashSet<IntVec3> used)
        {
            return cell.InBounds(Map) && cell.Standable(Map) && cell.GetFirstPawn(Map) == null && !used.Contains(cell);
        }

        /// <summary>自绘：收拢的暗红锁链环。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (Map != Find.CurrentMap || pulled)
            {
                return;
            }
            float k = Mathf.Clamp01(age / (float)pullTick);
            MMTDelayedStrikeUtil.DrawWarningCircle(Position, radius * (1.2f - 0.6f * k),
                new Color(1f, 0.25f, 0.22f, 0.35f + 0.3f * k), age);
        }
    }

    // ========== 战斗被动 · 恐惧光环（DreadWave：每 600tick 一圈恐惧波） ==========

    public class CompProperties_MMTDreadAura : CompProperties
    {
        /// <summary>间隔 tick / 波速 格/s / 近处半径 / 近处逃跑率 / 远处逃跑率（原作 DreadExtension）。</summary>
        public int everyTicks = 600;
        public float cellsPerSecond = 32f;
        public float nearCells = 22f;
        public float fleeNear = 0.25f;
        public float fleeFar = 0.06f;

        public CompProperties_MMTDreadAura()
        {
            compClass = typeof(CompMMTDreadAura);
        }
    }

    /// <summary>恐惧光环 comp：周期放出恐惧波实体。</summary>
    public class CompMMTDreadAura : ThingComp
    {
        private int cd = 300;

        public CompProperties_MMTDreadAura Props => (CompProperties_MMTDreadAura)props;

        private Pawn Pawn => parent as Pawn;

        public override void CompTick()
        {
            base.CompTick();
            Pawn pawn = Pawn;
            if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Downed)
            {
                return;
            }
            if (--cd > 0)
            {
                return;
            }
            cd = Props.everyTicks;
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_DreadWave");
            if (def == null)
            {
                return;
            }
            Thing_MMTDreadWave wave = (Thing_MMTDreadWave)GenSpawn.Spawn(def, pawn.Position, pawn.Map);
            wave.Setup(pawn, Props);
            SoundDef dread = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonAzrakh_Dread");
            if (dread != null)
            {
                SoundStarter.PlayOneShot(dread, new TargetInfo(pawn.Position, pawn.Map));
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref cd, "dreadCd", 300);
        }
    }

    /// <summary>恐惧波实体：暗红波环以 32 格/s 扩散至全图，扫过的敌人上恐惧 hediff，
    /// 人类按近/远概率恐慌逃跑（原作 DreadWave.Tick）。读档即销毁。</summary>
    public class Thing_MMTDreadWave : Thing
    {
        private Pawn caster;
        private Faction faction;
        private float cellsPerSecond = 32f;
        private float nearCells = 22f;
        private float fleeNear = 0.25f;
        private float fleeFar = 0.06f;
        private int age;
        private float maxRadius;
        private readonly HashSet<int> reached = new HashSet<int>();
        private bool loadedFromSave;

        public void Setup(Pawn caster, CompProperties_MMTDreadAura p)
        {
            this.caster = caster;
            faction = caster?.Faction;
            cellsPerSecond = p.cellsPerSecond;
            nearCells = p.nearCells;
            fleeNear = p.fleeNear;
            fleeFar = p.fleeFar;
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
            maxRadius = Mathf.Sqrt(map.Size.x * map.Size.x + map.Size.z * map.Size.z);
        }

        protected override void Tick()
        {
            base.Tick();
            if (loadedFromSave || Map == null)
            {
                Destroy();
                return;
            }
            age++;
            float r = cellsPerSecond * age / 60f;
            if (r > maxRadius)
            {
                Destroy();
                return;
            }
            // 每 10tick 结算一波（原作同频）
            if (age % 10 != 0 || caster == null || !caster.Spawned)
            {
                return;
            }
            HediffDef dreadDef = DefDatabase<HediffDef>.GetNamedSilentFail("MMT_SummonDread");
            if (dreadDef == null)
            {
                return;
            }
            foreach (Pawn p in Map.mapPawns.AllPawnsSpawned)
            {
                if (p.Dead || reached.Contains(p.thingIDNumber)
                    || (faction != null && !p.HostileTo(faction))
                    || !p.Position.InHorDistOf(caster.Position, r))
                {
                    continue;
                }
                reached.Add(p.thingIDNumber);
                Hediff old = p.health.hediffSet.GetFirstHediffOfDef(dreadDef);
                if (old != null)
                {
                    p.health.RemoveHediff(old);
                }
                p.health.AddHediff(dreadDef);
                // 人类恐慌逃跑（近 25% / 远 6%）
                bool near = p.Position.InHorDistOf(caster.Position, nearCells);
                if (p.RaceProps.Humanlike && !p.InMentalState && !p.Downed
                    && Rand.Chance(near ? fleeNear : fleeFar))
                {
                    p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.PanicFlee,
                        "被深渊的恐惧击穿".Translate(), true);
                }
            }
        }

        /// <summary>自绘：扩散的暗红波环（内外双圈）。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (Map != Find.CurrentMap || caster == null)
            {
                return;
            }
            float r = cellsPerSecond * age / 60f;
            float fade = 1f - 0.7f * (r / maxRadius);
            MMTDelayedStrikeUtil.DrawWarningCircle(caster.Position, r,
                new Color(0.75f, 0.2f, 0.28f, 0.5f * fade), age);
            if (r > 2f)
            {
                MMTDelayedStrikeUtil.DrawWarningCircle(caster.Position, r * 0.92f,
                    new Color(0.75f, 0.2f, 0.28f, 0.25f * fade), age + 17);
            }
        }
    }

    // ========== Ecstasy · 灭世赌博（Worldbreak：冥握湮灭 vs 全图光束） ==========

    public class CompProperties_MMTWorldbreak : CompProperties_MMTAoETargetBase
    {
        /// <summary>湮灭：攫取秒/湮灭秒（原作 Decide 7.6 / Burst 9.8，减读条 2.2 后 5.4/7.6）。</summary>
        public float seizeSeconds = 5.4f;
        public float annihilateSeconds = 7.6f;
        /// <summary>湮灭伤害：3×45 Burn/AP0.9。</summary>
        public int annihilateHits = 3;
        public float annihilateDamage = 45f;
        public float annihilatePenetration = 0.9f;
        /// <summary>赌博概率（原作 BaseChance 0.5 + ChancePerHeld 0.1×被缚敌人数，封顶 0.9）。</summary>
        public float baseChance = 0.5f;
        public float chancePerHeld = 0.1f;
        public float maxChance = 0.9f;
        /// <summary>收场秒。</summary>
        public float endSeconds = 10f;

        public CompProperties_MMTWorldbreak()
        {
            compClass = typeof(CompAbilityEffect_MMTWorldbreak);
            radius = 12f;
            targetFriendly = false;
        }
    }

    public class CompAbilityEffect_MMTWorldbreak : CompAbilityEffect_MMTAoETargetBase
    {
        public new CompProperties_MMTWorldbreak Props => (CompProperties_MMTWorldbreak)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_Worldbreak");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_Worldbreak 定义，无法施放灭世");
                return;
            }
            Thing_MMTWorldbreak worldbreak = (Thing_MMTWorldbreak)GenSpawn.Spawn(def, caster.Position, map);
            worldbreak.Setup(caster, Props);
        }
    }

    /// <summary>灭世实体：掷点——冥握（r12 束缚后 3×45 Burn 湮灭）或双发全图光束。读档即销毁。</summary>
    public class Thing_MMTWorldbreak : Thing
    {
        private Pawn caster;
        private Faction faction;
        private float radius = 12f;
        private int seizeTick = 324;
        private int annihilateTick = 456;
        private int endTick = 600;
        private int annihilateHits = 3;
        private float annihilateDamage = 45f;
        private float annihilatePenetration = 0.9f;
        private int age;
        private int stage;
        private bool ring;
        private bool loadedFromSave;

        public void Setup(Pawn caster, CompProperties_MMTWorldbreak p)
        {
            this.caster = caster;
            faction = caster?.Faction;
            radius = p.radius;
            seizeTick = p.seizeSeconds.SecondsToTicks();
            annihilateTick = p.annihilateSeconds.SecondsToTicks();
            endTick = p.endSeconds.SecondsToTicks();
            annihilateHits = p.annihilateHits;
            annihilateDamage = p.annihilateDamage;
            annihilatePenetration = p.annihilatePenetration;
            // 赌博：50% + 10%/被缚敌人，封顶 90%（原作 Worldbreak.Chance）
            int heldCount = caster.Map.mapPawns.AllPawnsSpawned
                .Count(x => !x.Dead && x.HostileTo(caster) && MMTAbyssUtil.IsHeld(x));
            float chance = Mathf.Min(p.maxChance, p.baseChance + p.chancePerHeld * heldCount);
            ring = Rand.Chance(chance);
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        protected override void Tick()
        {
            base.Tick();
            if (loadedFromSave || Map == null || caster == null || !caster.Spawned)
            {
                Destroy();
                return;
            }
            age++;
            if (ring)
            {
                // 冥握：攫取（r12 全体束缚）→ 湮灭
                if (stage == 0 && age >= seizeTick)
                {
                    stage = 1;
                    foreach (Pawn p in MMTWindUtil.FoesAround(faction, Map, caster.DrawPos, radius))
                    {
                        MMTAbyssUtil.Hold(caster, p);
                    }
                }
                else if (stage == 1 && age >= annihilateTick)
                {
                    stage = 2;
                    int struck = 0;
                    foreach (Pawn p in MMTWindUtil.FoesAround(faction, Map, caster.DrawPos, radius))
                    {
                        for (int i = 0; i < annihilateHits && !p.Dead; i++)
                        {
                            p.TakeDamage(new DamageInfo(DamageDefOf.Burn, annihilateDamage,
                                annihilatePenetration, Rand.Range(0f, 360f), caster));
                        }
                        FleckMaker.ThrowMicroSparks(p.DrawPos, Map);
                        struck++;
                    }
                    SoundDef roar = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonAzrakh_Roar");
                    if (roar != null)
                    {
                        SoundStarter.PlayOneShot(roar, new TargetInfo(caster.Position, Map));
                    }
                    if (struck > 0 && Map == Find.CurrentMap)
                    {
                        Find.CameraDriver.shaker.DoShake(1.4f);
                    }
                }
            }
            else if ((stage == 0 && age >= seizeTick + 18) || (stage == 1 && age >= annihilateTick))
            {
                // 解缚的目光：双发全图光束（原作 7.9s/9.8s）
                stage++;
                MMTAbyssUtil.BeamLine(caster, out Vector3 from, out Vector3 to);
                MMTAbyssUtil.BeamStrike(caster, from, to);
                ThingDef beamDef = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_GazeBeam");
                if (beamDef != null)
                {
                    Thing_MMTGazeBeam beam = (Thing_MMTGazeBeam)GenSpawn.Spawn(beamDef, caster.Position, Map);
                    beam.Setup(from, to);
                }
                SoundDef crack = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonAzrakh_Crack");
                if (crack != null)
                {
                    SoundStarter.PlayOneShot(crack, new TargetInfo(caster.Position, Map));
                }
                if (Map == Find.CurrentMap)
                {
                    Find.CameraDriver.shaker.DoShake(1.2f);
                }
            }
            if (age >= endTick)
            {
                Destroy();
            }
        }

        /// <summary>自绘：湮灭路线画冥握警圈（暗红收拢），光束路线画朝向预示线。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (Map != Find.CurrentMap || caster == null || stage >= 2)
            {
                return;
            }
            if (ring)
            {
                float k = Mathf.Clamp01(age / (float)annihilateTick);
                MMTDelayedStrikeUtil.DrawWarningCircle(caster.Position, radius,
                    new Color(1f, 0.25f, 0.22f, 0.2f + 0.35f * k), age);
            }
        }
    }
}
