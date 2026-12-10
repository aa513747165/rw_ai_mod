using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    // ========== 潮汐 tide 框架（召唤兽 Boss · Kaethros，移植自 RimWorld: Summons 的
    // Wetness/WaterPrison/Tsunami） ==========
    // Kaethros 是深海战士，铜面具、鳍冠、黑珊瑚砍刀悬链在手，腰以下是一道奔涌的浪。
    // 浸湿 hediff（MMT_SummonSoaked，对照原作 Summons_Soaked 1500tick）：不可燃
    // （上浸湿即灭火）/雷伤×1.5（Conduct，已回填 Saryth 雷杖 Zap）/冰控×1.5
    // （已接入 MMTFrostUtil.Freeze：湿者冰封 720→1080tick=18s）。近战砍刀命中即浸湿
    // （DefModExtension_MMTMeleeProc.soaks，复用冬之姐妹批次的近战触发挂点）。
    // 技能：WaterPrison 水牢（目标点 r8：0.8~3.8s 吸入（拉速 lerp(7,2.5,dist/8) 格/s 逐格拖拽）
    // + 入球 r2 后每 30tick 6 点溺伤×6 次/AP1.0 + 5.4s 爆裂甩出 3.5~5 格 14 Blunt/AP0.5+眩晕60，
    // CD 1320）、Tsunami 海啸（沿施法方向 28 格宽浪带推进：7.6~9.9s 前缘扫过 55 Blunt/AP0.6
    // + 推 3 格+眩晕90+浸湿，9.8s 拍落 35 Blunt/AP0.6+浸湿+灭 r18.2 火焰，CD 15000）。

    /// <summary> 浸湿工具（对照原作 Wetness 类）。 </summary>
    public static class MMTWetnessUtil
    {
        /// <summary>浸湿时长 tick（原作 SoakTicks 1500 = 25s）。</summary>
        public const int SoakTicks = 1500;
        /// <summary>湿者雷伤/冰控倍率（原作 LightningFactor/FreezeFactor 1.5）。</summary>
        public const float ConductFactor = 1.5f;
        /// <summary>水色（原作 Wetness.Water）。</summary>
        public static readonly Color Water = new Color(0.36f, 0.78f, 0.86f);

        public static HediffDef SoakedDef => DefDatabase<HediffDef>.GetNamedSilentFail("MMT_SummonSoaked");

        public static bool IsSoaked(Thing t)
        {
            if (!(t is Pawn pawn) || pawn.health == null)
            {
                return false;
            }
            HediffDef def = SoakedDef;
            return def != null && pawn.health.hediffSet.HasHediff(def);
        }

        /// <summary>浸湿：上/刷新 hediff + 灭掉身上的火（原作 Wetness.Soak）。</summary>
        public static void Soak(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || !pawn.Spawned)
            {
                return;
            }
            HediffDef def = SoakedDef;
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
            Extinguish(pawn);
        }

        /// <summary>雷伤导电：湿者伤害 ×1.5（原作 Wetness.Conduct）。</summary>
        public static float Conduct(Thing target, float damage)
        {
            return IsSoaked(target) ? Mathf.RoundToInt(damage * ConductFactor) : damage;
        }

        /// <summary>灭掉 pawn 身上附着的火焰（原作 Wetness.Extinguish）。</summary>
        public static void Extinguish(Thing thing)
        {
            if (!(thing is Pawn pawn) || !pawn.Spawned)
            {
                return;
            }
            foreach (Fire fire in pawn.Position.GetThingList(pawn.Map).OfType<Fire>()
                .Where(f => f.parent == pawn).ToList())
            {
                fire.Destroy();
                FleckMaker.ThrowSmoke(pawn.DrawPos, pawn.Map, 0.8f);
            }
        }
    }

    /// <summary>浸湿持续期压制点燃：每 30tick 灭一次身上的火，兑现 hediff 描述"不会燃烧"。</summary>
    public class HediffCompProperties_MMTSoaked : HediffCompProperties
    {
        public HediffCompProperties_MMTSoaked()
        {
            compClass = typeof(HediffComp_MMTSoaked);
        }
    }

    public class HediffComp_MMTSoaked : HediffComp
    {
        private int ticksSinceCheck;

        // 1.7 HediffComp 只有 CompPostTickInterval（无 CompTickInterval）
        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            base.CompPostTickInterval(ref severityAdjustment, delta);
            ticksSinceCheck += delta;
            if (ticksSinceCheck < 30)
            {
                return;
            }
            ticksSinceCheck = 0;
            Pawn pawn = parent?.pawn;
            if (pawn != null && pawn.Spawned)
            {
                MMTWetnessUtil.Extinguish(pawn);
            }
        }
    }

    // ========== Special · 水牢（WaterPrison：吸入+禁锢+溺伤+爆裂） ==========

    public class CompProperties_MMTWaterPrison : CompProperties_MMTAoETargetBase
    {
        /// <summary>吸入窗口秒（原作 Pull 0.8 ~ SuckEnd 3.8）、爆裂秒（Burst 5.4）、收场秒（End 6.2）。</summary>
        public float pullSeconds = 0.8f;
        public float suckEndSeconds = 3.8f;
        public float burstSeconds = 5.4f;
        public float endSeconds = 6.2f;
        /// <summary>入球判定半径（原作 Inside 2）、溺伤单发/穿甲/次数上限（6 / AP1.0 / 6 次，每 30tick）。</summary>
        public float insideRadius = 2f;
        public float drownDamage = 6f;
        public float drownPenetration = 1f;
        public int drownHits = 6;
        /// <summary>爆裂伤害/穿甲（原作 14 / AP0.5）与甩出格数区间（3.5~5）+ 眩晕 60。</summary>
        public float burstDamage = 14f;
        public float burstPenetration = 0.5f;
        public float burstThrowMin = 3.5f;
        public float burstThrowMax = 5f;
        public int burstStunTicks = 60;

        public CompProperties_MMTWaterPrison()
        {
            compClass = typeof(CompAbilityEffect_MMTWaterPrison);
            radius = 8f;
            targetFriendly = false;
        }
    }

    public class CompAbilityEffect_MMTWaterPrison : CompAbilityEffect_MMTAoETargetBase
    {
        public new CompProperties_MMTWaterPrison Props => (CompProperties_MMTWaterPrison)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_WaterPrison");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_WaterPrison 定义，无法施放水牢");
                return;
            }
            Thing_MMTWaterPrison prison = (Thing_MMTWaterPrison)GenSpawn.Spawn(def, target.Cell, map);
            prison.Setup(caster, Props);
        }
    }

    /// <summary>水牢实体：吸入窗口内踏入 r8 的敌人被眩晕+浸湿并逐格拖向球心，
    /// 入球后持续溺伤，5.4s 水球爆裂把囚犯甩出。读档即销毁（纯演出实体）。</summary>
    public class Thing_MMTWaterPrison : Thing
    {
        private Thing caster;
        private Faction faction;
        private float radius = 8f;
        private int pullTick = 48;
        private int suckEndTick = 228;
        private int burstTick = 324;
        private int endTick = 372;
        private float insideRadius = 2f;
        private float drownDamage = 6f;
        private float drownPenetration = 1f;
        private int drownHits = 6;
        private float burstDamage = 14f;
        private float burstPenetration = 0.5f;
        private float burstThrowMin = 3.5f;
        private float burstThrowMax = 5f;
        private int burstStunTicks = 60;
        private int age;
        private bool burst;
        private readonly List<Pawn> targets = new List<Pawn>();
        private readonly List<int> insideSince = new List<int>();
        private readonly List<float> progress = new List<float>();
        private Material swashMat;
        private bool loadedFromSave;

        public void Setup(Thing caster, CompProperties_MMTWaterPrison p)
        {
            this.caster = caster;
            faction = caster?.Faction;
            radius = p.radius;
            pullTick = p.pullSeconds.SecondsToTicks();
            suckEndTick = p.suckEndSeconds.SecondsToTicks();
            burstTick = p.burstSeconds.SecondsToTicks();
            endTick = p.endSeconds.SecondsToTicks();
            insideRadius = p.insideRadius;
            drownDamage = p.drownDamage;
            drownPenetration = p.drownPenetration;
            drownHits = p.drownHits;
            burstDamage = p.burstDamage;
            burstPenetration = p.burstPenetration;
            burstThrowMin = p.burstThrowMin;
            burstThrowMax = p.burstThrowMax;
            burstStunTicks = p.burstStunTicks;
            swashMat = MaterialPool.MatFrom("Things/Pawn/Summons/Water/Swash", ShaderDatabase.MoteGlow, MMTWetnessUtil.Water);
            // 原作起水音
            SoundDef emerge = DefDatabase<SoundDef>.GetNamedSilentFail("EmergeFromWater");
            if (emerge != null && caster != null)
            {
                SoundStarter.PlayOneShot(emerge, new TargetInfo(Position, caster.Map));
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        /// <summary>拉速（原作 WaterPrison.PullSpeed：近慢远快 lerp(7, 2.5, dist/8) 格/s）。</summary>
        private float PullSpeed(float distance)
        {
            return Mathf.Lerp(7f, 2.5f, Mathf.Clamp01(distance / radius));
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
            float t = age / 60f;
            Vector3 center = DrawPos;
            center.y = 0f;
            // 吸入窗口：新踏入圈内的敌人被捕获（眩晕到爆裂后 + 浸湿）
            if (age >= pullTick && age < suckEndTick)
            {
                foreach (Pawn p in MMTWindUtil.FoesAround(faction, Map, center, radius))
                {
                    if (targets.Contains(p))
                    {
                        continue;
                    }
                    targets.Add(p);
                    insideSince.Add(-1);
                    progress.Add(0f);
                    float remain = burstTick / 60f - t + 0.6f;
                    p.stances?.stunner?.StunFor(Mathf.RoundToInt(remain * 60f), caster, false, false, false);
                    MMTWetnessUtil.Soak(p);
                }
            }
            if (!burst)
            {
                // 逐格拖拽向球心
                for (int i = 0; i < targets.Count; i++)
                {
                    Pawn p = targets[i];
                    if (!p.Spawned || p.Dead || insideSince[i] >= 0)
                    {
                        continue;
                    }
                    Vector3 delta = p.Position.ToVector3Shifted() - center;
                    delta.y = 0f;
                    float dist = delta.magnitude;
                    if (dist <= insideRadius)
                    {
                        insideSince[i] = age;
                        continue;
                    }
                    progress[i] += PullSpeed(dist) / 60f;
                    if (progress[i] >= 1f)
                    {
                        progress[i]--;
                        IntVec3 cell = (p.Position.ToVector3Shifted() - delta / dist).ToIntVec3();
                        if (cell == p.Position)
                        {
                            cell = p.Position + new IntVec3(-(int)Mathf.Sign(delta.x), 0, -(int)Mathf.Sign(delta.z));
                        }
                        Carry(p, cell.InBounds(Map) && cell.Standable(Map)
                            ? cell
                            : CellFinder.StandableCellNear(cell, Map, 1.5f));
                    }
                }
                // 入球者溺伤：每 30tick 一发，至多 drownHits 次
                for (int i = 0; i < targets.Count; i++)
                {
                    Pawn p = targets[i];
                    if (insideSince[i] < 0 || !p.Spawned || p.Dead)
                    {
                        continue;
                    }
                    int elapsed = age - insideSince[i];
                    if (elapsed > 0 && elapsed % 30 == 0 && elapsed / 30 <= drownHits)
                    {
                        p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, drownDamage, drownPenetration, -1f, caster));
                        FleckMaker.ThrowSmoke(p.DrawPos, Map, 0.6f);
                    }
                }
            }
            // 爆裂：囚犯甩出 + 伤害 + 浸湿 + 眩晕
            if (!burst && age >= burstTick)
            {
                burst = true;
                foreach (Pawn p in targets.Where(x => x.Spawned && !x.Dead))
                {
                    Vector3 away = p.DrawPos - center;
                    away.y = 0f;
                    if (away.sqrMagnitude < 0.01f)
                    {
                        away = new Vector3(Rand.Range(-1f, 1f), 0f, Rand.Range(-1f, 1f));
                    }
                    IntVec3 cell = (center + away.normalized * Rand.Range(burstThrowMin, burstThrowMax)).ToIntVec3();
                    Carry(p, cell.InBounds(Map) && cell.Standable(Map)
                        ? cell
                        : CellFinder.StandableCellNear(cell, Map, 2f));
                    p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, burstDamage, burstPenetration,
                        away.AngleFlat(), caster));
                    if (!p.Dead)
                    {
                        MMTWetnessUtil.Soak(p);
                        p.stances?.stunner?.StunFor(burstStunTicks, caster, false, false, false);
                    }
                }
                SoundDef emerge = DefDatabase<SoundDef>.GetNamedSilentFail("EmergeFromWater");
                if (emerge != null)
                {
                    SoundStarter.PlayOneShot(emerge, new TargetInfo(Position, Map));
                }
                if (Map == Find.CurrentMap)
                {
                    Find.CameraDriver.shaker.DoShake(0.6f);
                }
            }
            if (age >= endTick)
            {
                Destroy();
            }
        }

        /// <summary>逐格搬运（原作 WaterPrison.Carry：直接改位置+打断寻路；锁死位移的 pawn 跳过）。</summary>
        private static void Carry(Pawn pawn, IntVec3 to)
        {
            if (!pawn.Spawned || !to.IsValid || !to.InBounds(pawn.Map) || !to.Standable(pawn.Map)
                || pawn.Position == to || MMTImmobileUtil.IsImmobile(pawn))
            {
                return;
            }
            pawn.Position = to;
            pawn.Notify_Teleported(false, true);
            pawn.pather?.StopDead();
        }

        /// <summary>自绘：收拢的水环 + 球心水球，爆裂后扩散淡出。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (Map != Find.CurrentMap)
            {
                return;
            }
            float t = age / 60f;
            if (!burst)
            {
                // 收拢水环：8 → 3.6（吸入期）
                float suck = MMTWindUtil.Smooth(Mathf.InverseLerp(pullTick, suckEndTick, age));
                float ring = Mathf.Lerp(radius, 3.6f, suck);
                MMTDelayedStrikeUtil.DrawWarningCircle(Position, ring,
                    new Color(0.36f, 0.78f, 0.86f, 0.4f + 0.2f * Mathf.Sin(age * 0.15f)), age);
                // 球心水球（Swash 贴图旋转呼吸）
                if (swashMat != null)
                {
                    float size = Mathf.Lerp(2f, 7.2f, suck) * (1f + 0.08f * Mathf.Sin(age * 0.2f));
                    Color c = MMTWetnessUtil.Water;
                    c.a = 0.35f + 0.4f * suck;
                    swashMat.color = c;
                    Vector3 pos = Position.ToVector3Shifted();
                    pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                    Graphics.DrawMesh(MeshPool.plane10,
                        Matrix4x4.TRS(pos, Quaternion.AngleAxis(age * 2.4f, Vector3.up), new Vector3(size, 1f, size)), swashMat, 0);
                }
            }
            else if (swashMat != null)
            {
                // 爆裂扩散
                float k = Mathf.InverseLerp(burstTick, endTick, age);
                float size = Mathf.Lerp(7.2f, 15f, MMTWindUtil.Smooth(k));
                Color c = MMTWetnessUtil.Water;
                c.a = 0.7f * (1f - k);
                swashMat.color = c;
                Vector3 pos = Position.ToVector3Shifted();
                pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                Graphics.DrawMesh(MeshPool.plane10,
                    Matrix4x4.TRS(pos, Quaternion.AngleAxis(age * 4f, Vector3.up), new Vector3(size, 1f, size)), swashMat, 0);
            }
        }
    }

    // ========== Ecstasy · 海啸（Tsunami：28 格宽浪带推进+拍落） ==========

    public class CompProperties_MMTTsunami : CompProperties_MMTAoETargetBase
    {
        /// <summary>起浪秒/推进窗口秒/拍落秒/散场秒（原作 Brink 6.4 ~ Roll 7.6 ~ Crash 9.8 ~ End 16.4）。</summary>
        public float rollSeconds = 7.6f;
        public float crashSeconds = 9.8f;
        public float endSeconds = 16.4f;
        /// <summary>浪带半宽（原作半径 14）与推进距离（前缘 -14 → +14）。</summary>
        public float halfWidth = 14f;
        /// <summary>前缘伤害/拍落伤害/穿甲（原作 FrontDamage 55 / CrashDamage 35 / AP0.6）。</summary>
        public float frontDamage = 55f;
        public float crashDamage = 35f;
        public float armorPenetration = 0.6f;
        /// <summary>前缘推人格数/眩晕 tick（原作推 3 格 + 眩晕 90）。</summary>
        public int pushCells = 3;
        public int stunTicks = 90;

        public CompProperties_MMTTsunami()
        {
            compClass = typeof(CompAbilityEffect_MMTTsunami);
            radius = 14f;
            targetFriendly = false;
        }
    }

    public class CompAbilityEffect_MMTTsunami : CompAbilityEffect_MMTAoETargetBase
    {
        public new CompProperties_MMTTsunami Props => (CompProperties_MMTTsunami)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            Vector3 dir = target.Cell.ToVector3Shifted() - caster.DrawPos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.25f)
            {
                dir = Vector3.forward;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_TsunamiWave");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_TsunamiWave 定义，无法施放海啸");
                return;
            }
            Thing_MMTTsunamiWave wave = (Thing_MMTTsunamiWave)GenSpawn.Spawn(def, target.Cell, map);
            wave.Setup(caster, dir.normalized, Props);
        }
    }

    /// <summary>海啸实体：浪带前缘沿施法方向推进扫过敌人（推 3 格+浸湿+眩晕），
    /// 9.8s 拍落全带伤害+浸湿+灭火。读档即销毁（纯演出实体）。</summary>
    public class Thing_MMTTsunamiWave : Thing
    {
        private Thing caster;
        private Faction faction;
        private Vector3 dir = Vector3.forward;
        private float halfWidth = 14f;
        private int rollTick = 456;
        private int crashTick = 588;
        private int endTick = 984;
        private float frontDamage = 55f;
        private float crashDamage = 35f;
        private float penetration = 0.6f;
        private int pushCells = 3;
        private int stunTicks = 90;
        private int age;
        private bool crashed;
        private readonly HashSet<int> struck = new HashSet<int>();
        private Material bodyMat;
        private Material laceMat;
        private bool loadedFromSave;

        public void Setup(Thing caster, Vector3 dir, CompProperties_MMTTsunami p)
        {
            this.caster = caster;
            faction = caster?.Faction;
            this.dir = dir;
            halfWidth = p.halfWidth;
            rollTick = p.rollSeconds.SecondsToTicks();
            crashTick = p.crashSeconds.SecondsToTicks();
            endTick = p.endSeconds.SecondsToTicks();
            frontDamage = p.frontDamage;
            crashDamage = p.crashDamage;
            penetration = p.armorPenetration;
            pushCells = p.pushCells;
            stunTicks = p.stunTicks;
            bodyMat = MaterialPool.MatFrom("Things/Pawn/Summons/Water/Body", ShaderDatabase.Transparent, Color.white);
            laceMat = MaterialPool.MatFrom("Things/Pawn/Summons/Water/Lace", ShaderDatabase.MoteGlow, Color.white);
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        /// <summary>前缘位置（原作 Tsunami.Front：-14 → +14，smooth 推进窗口）。
        /// 计时全部走 Setup 传入的 tick（rollTick→crashTick 扫完整个浪带），不再硬编码秒数。</summary>
        private float Front()
        {
            float num = MMTWindUtil.Smooth((age - rollTick) / (float)Mathf.Max(1, crashTick - rollTick));
            return -halfWidth + halfWidth * 2f * num;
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
            Vector3 center = DrawPos;
            center.y = 0f;
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            // 前缘推进：扫到的敌人吃重击+推 3 格+眩晕+浸湿（各自只吃一次）
            if (age >= rollTick && !crashed)
            {
                float front = Front();
                foreach (Pawn p in Map.mapPawns.AllPawnsSpawned)
                {
                    if (p.Dead || struck.Contains(p.thingIDNumber) || (faction != null && !p.HostileTo(faction)))
                    {
                        continue;
                    }
                    Vector3 delta = p.DrawPos - center;
                    float along = Vector3.Dot(delta, dir);
                    if (along < -15f || along > front || Mathf.Abs(Vector3.Dot(delta, side)) > halfWidth)
                    {
                        continue;
                    }
                    struck.Add(p.thingIDNumber);
                    p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, frontDamage, penetration,
                        dir.AngleFlat(), caster));
                    if (p.Dead || !p.Spawned)
                    {
                        continue;
                    }
                    MMTWetnessUtil.Soak(p);
                    if (!MMTImmobileUtil.IsImmobile(p))
                    {
                        IntVec3 cell = (p.DrawPos + dir * pushCells).ToIntVec3();
                        IntVec3 to = cell.InBounds(Map) && cell.Standable(Map)
                            ? cell
                            : CellFinder.StandableCellNear(cell, Map, 1.5f);
                        if (to.IsValid && to.InBounds(Map) && to.Standable(Map) && to != p.Position)
                        {
                            p.Position = to;
                            p.Notify_Teleported(false, true);
                            p.pather?.StopDead();
                        }
                    }
                    p.stances?.stunner?.StunFor(stunTicks, caster, false, false, false);
                }
                // 前缘飞沫
                if (age % 3 == 0)
                {
                    Vector3 sprayAt = center + dir * (front - 1f) + side * Rand.Range(-halfWidth, halfWidth);
                    FleckMaker.ThrowSmoke(sprayAt, Map, Rand.Range(1f, 1.8f));
                }
            }
            // 拍落：整带伤害 + 浸湿 + 灭火
            if (!crashed && age >= crashTick)
            {
                crashed = true;
                foreach (Pawn p in Map.mapPawns.AllPawnsSpawned)
                {
                    if (p.Dead || (faction != null && !p.HostileTo(faction)))
                    {
                        continue;
                    }
                    Vector3 delta = p.DrawPos - center;
                    float along = Vector3.Dot(delta, dir);
                    if (along < -15f || along > 18f || Mathf.Abs(Vector3.Dot(delta, side)) > halfWidth)
                    {
                        continue;
                    }
                    p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, crashDamage, penetration,
                        dir.AngleFlat(), caster));
                    if (!p.Dead)
                    {
                        MMTWetnessUtil.Soak(p);
                    }
                }
                // 拍落灭火（原作灭 r18.2 火焰）
                foreach (Fire fire in GenRadial.RadialDistinctThingsAround(Position, Map, 18.2f, true)
                    .OfType<Fire>().ToList())
                {
                    fire.Destroy();
                }
                SoundDef emerge = DefDatabase<SoundDef>.GetNamedSilentFail("EmergeFromWater");
                if (emerge != null)
                {
                    SoundStarter.PlayOneShot(emerge, new TargetInfo(Position, Map));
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

        /// <summary>自绘：沿推进方向的浪带（Body 底+Lace 前缘），拍落后余浪渐退。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (Map != Find.CurrentMap)
            {
                return;
            }
            float baseY = AltitudeLayer.MoteOverhead.AltitudeFor();
            Quaternion rot = Quaternion.AngleAxis(dir.AngleFlat(), Vector3.up);
            Vector3 center = DrawPos;
            center.y = 0f;
            if (age < rollTick)
            {
                // 起浪预警：淡蓝浪带提示
                float warn = Mathf.InverseLerp(0, rollTick, age);
                MMTDelayedStrikeUtil.DrawWarningCircle(Position, halfWidth,
                    new Color(0.36f, 0.78f, 0.86f, 0.15f + 0.25f * warn), age);
                return;
            }
            float front = crashed ? 18f : Front();
            float fade = crashed ? Mathf.Clamp01((endTick - age) / 240f) : 1f;
            // 浪体：前缘后方铺开的宽带
            if (bodyMat != null)
            {
                float back = crashed ? -15f : Mathf.Max(-15f, front - 14f);
                float len = front - back;
                if (len > 0.5f)
                {
                    Vector3 pos = center + dir * ((front + back) / 2f);
                    pos.y = baseY;
                    bodyMat.color = new Color(1f, 1f, 1f, 0.75f * fade);
                    Graphics.DrawMesh(MeshPool.plane10,
                        Matrix4x4.TRS(pos, rot, new Vector3(halfWidth * 2f, 1f, len)), bodyMat, 0);
                }
            }
            // 前缘浪花
            if (laceMat != null)
            {
                Vector3 pos = center + dir * (front - 1.5f);
                pos.y = baseY + 0.05f;
                float pulse = 1f + 0.06f * Mathf.Sin(age * 0.3f);
                laceMat.color = new Color(1f, 1f, 1f, 0.85f * fade);
                Graphics.DrawMesh(MeshPool.plane10,
                    Matrix4x4.TRS(pos, rot, new Vector3(halfWidth * 2f * pulse, 1f, 4f)), laceMat, 0);
            }
        }
    }
}
