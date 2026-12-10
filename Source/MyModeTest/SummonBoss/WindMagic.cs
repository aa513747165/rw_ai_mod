using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    // ========== 驭风 wind 框架（召唤兽 Boss · Aeloth，移植自 RimWorld: Summons 的
    // WindBlade/Turbine/Tempest） ==========
    // Aeloth 是白石巨鳐，翼鳍碎成罡风，背上有符文环流转。
    // 技能：WindBlade 风刃（单体 24 Cut/AP0.4，0.6s 挥出 + 0.35s 风痕飞行，CD 240）、
    // Turbine 风暴气流（锥形气流：22 格 26° 半角扇形，卷入者抛飞 6 格 16 Blunt/AP0.2，
    // CD 1200）、Tempest 风暴（Ecstasy：目标点 r11 四股龙卷绕圈，7.6s/9.8s 两波把敌人
    // 从最近龙卷处抛飞 4 格 30 Blunt/AP0.2，16.4s 散场）。
    // 抛飞统一走 MMTKnockbackUtil（原版 PawnFlyer 飞行+落地踉跄 180tick≈原作 WindThrow
    // 落地眩晕 150~210），推力原点经 pushOrigin 覆盖=龙卷位置（原作 Turbine.Throw 同口径）。
    // 风色统一取原作 Wind.Pale 薄荷青 (0.55, 1, 0.85)。

    /// <summary>驭风工具。</summary>
    public static class MMTWindUtil
    {
        /// <summary>原作 Wind.Pale。</summary>
        public static readonly Color Pale = new Color(0.55f, 1f, 0.85f);

        /// <summary>平滑 0→1（同原作 FxDraw.Smooth）。</summary>
        public static float Smooth(float t)
        {
            return MMTSweepBeamUtil.Smooth01(t);
        }

        /// <summary>点是否在扇形内（原作 Turbine.InSector：reach 内 + 半角 26° + 体型余量）。</summary>
        public static bool InSector(Vector3 origin, Vector3 dir, Vector3 at, float reach, float bodySize)
        {
            Vector3 delta = at - origin;
            delta.y = 0f;
            float dist = delta.magnitude;
            float radius = 0.3f + 0.35f * Mathf.Min(bodySize, 4f);
            float margin = dist > 0.01f ? Mathf.Atan2(radius, dist) * Mathf.Rad2Deg : 90f;
            return dist - radius <= reach && Vector3.Angle(dir, delta) <= 26f + margin;
        }

        /// <summary>圈内与指定派系敌对的 pawn（派系 null = 打所有有派系者，
        /// 但排除同为无派系的 pawn——避免派系解析失败的异常环境下命中施法者自己）。</summary>
        public static List<Pawn> FoesAround(Faction faction, Map map, Vector3 at, float radius)
        {
            List<Pawn> result = new List<Pawn>();
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
            {
                if (p.Dead || (p.DrawPos - at).MagnitudeHorizontal() > radius)
                {
                    continue;
                }
                if (faction == null)
                {
                    if (p.Faction != null)
                    {
                        result.Add(p);
                    }
                    continue;
                }
                if (p.HostileTo(faction))
                {
                    result.Add(p);
                }
            }
            result.SortBy(t => t.thingIDNumber);
            return result;
        }

        /// <summary>抛飞一个 pawn（风系统一入口：钝伤 + 击飞 + 落地踉跄 180tick）。</summary>
        public static void ThrowPawn(Thing caster, Pawn victim, Vector3 pushOrigin, int cells, float damage, float penetration)
        {
            MMTKnockbackUtil.Execute(caster, victim, new MMTKnockbackParams
            {
                damageDef = DamageDefOf.Blunt,
                damage = damage,
                armorPenetration = penetration,
                knockbackCells = cells,
                wallSlamDamage = 0f,
                staggerTicks = 180,
                pushOrigin = pushOrigin
            });
        }
    }

    // ========== Basic · 风刃（WindBlade：挥出风痕切割单体） ==========

    public class CompProperties_MMTWindBlade : CompProperties_AbilityEffect
    {
        /// <summary>伤害/穿甲（原作 24 Cut/AP0.4）与风痕飞行秒（原作 Travel 0.35）。</summary>
        public float damage = 24f;
        public float armorPenetration = 0.4f;
        public float travelSeconds = 0.35f;

        public CompProperties_MMTWindBlade()
        {
            compClass = typeof(CompAbilityEffect_MMTWindBlade);
        }
    }

    public class CompAbilityEffect_MMTWindBlade : CompAbilityEffect
    {
        public new CompProperties_MMTWindBlade Props => (CompProperties_MMTWindBlade)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            if (!(target.Thing is Pawn victim))
            {
                return;
            }
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_WindStreak");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_WindStreak 定义，无法施放风刃");
                return;
            }
            Thing_MMTWindStreak streak = (Thing_MMTWindStreak)GenSpawn.Spawn(def, caster.Position, map);
            streak.Setup(caster, victim, Props.damage, Props.armorPenetration, Props.travelSeconds.SecondsToTicks());
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            return target.Thing is Pawn pawn && !pawn.Dead && base.Valid(target, throwMessages);
        }
    }

    /// <summary>风痕实体：一道薄荷青风刃从施法者飞向目标，命中结算切割伤害。读档即销毁。</summary>
    public class Thing_MMTWindStreak : Thing
    {
        private Thing caster;
        private Pawn target;
        private Vector3 origin;
        private float damage = 24f;
        private float penetration = 0.4f;
        private int travelTicks = 21;
        private int age;
        private Material mat;
        private bool loadedFromSave;

        public void Setup(Thing caster, Pawn target, float damage, float penetration, int travelTicks)
        {
            this.caster = caster;
            this.target = target;
            origin = caster.DrawPos;
            this.damage = damage;
            this.penetration = penetration;
            this.travelTicks = Mathf.Max(1, travelTicks);
            mat = MaterialPool.MatFrom("Things/Pawn/Summons/Fx/Streak", ShaderDatabase.MoteGlow, MMTWindUtil.Pale);
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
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
            if (age < travelTicks)
            {
                return;
            }
            if (target != null && target.Spawned && !target.Dead && target.Map == Map)
            {
                target.TakeDamage(new DamageInfo(DamageDefOf.Cut, damage, penetration, -1f, caster));
                FleckMaker.ThrowMicroSparks(target.DrawPos, Map);
                SoundDef hit = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonAeloth_BladeHit");
                if (hit != null)
                {
                    SoundStarter.PlayOneShot(hit, new TargetInfo(target.Position, Map));
                }
            }
            Destroy();
        }

        /// <summary>自绘：沿飞行方向拉伸的风痕 quad。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (mat == null || Map != Find.CurrentMap || target == null)
            {
                return;
            }
            Vector3 at = target.DrawPos;
            at.y = 0f;
            Vector3 from = origin;
            from.y = 0f;
            float t = Mathf.Clamp01(age / (float)travelTicks);
            Vector3 pos = Vector3.Lerp(from, at, t);
            pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            Vector3 dir = at - from;
            if (dir.sqrMagnitude < 0.01f)
            {
                return;
            }
            Quaternion rot = Quaternion.AngleAxis(dir.AngleFlat(), Vector3.up);
            Graphics.DrawMesh(MeshPool.plane10,
                Matrix4x4.TRS(pos, rot, new Vector3(2.5f, 1f, 0.8f)), mat, 0);
        }
    }

    // ========== Special · 风暴气流（Turbine：锥形气流抛飞） ==========

    public class CompProperties_MMTStormStream : CompProperties_AbilityEffect
    {
        /// <summary>气流到达格数/时长（原作 Reach 22 / Blast 3s 起爆、StreamTime 1.5s）。</summary>
        public float reach = 22f;
        public float expandSeconds = 0.3f;
        public float streamSeconds = 1.5f;
        /// <summary>抛飞格数/伤害/穿甲（原作 ThrowCells 6 / Damage 16 / AP0.2）。</summary>
        public int throwCells = 6;
        public float damage = 16f;
        public float armorPenetration = 0.2f;

        public CompProperties_MMTStormStream()
        {
            compClass = typeof(CompAbilityEffect_MMTStormStream);
        }
    }

    public class CompAbilityEffect_MMTStormStream : CompAbilityEffect
    {
        public new CompProperties_MMTStormStream Props => (CompProperties_MMTStormStream)props;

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
            if (dir.sqrMagnitude < 0.01f)
            {
                dir = caster.Rotation.FacingCell.ToVector3();
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_StormStream");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_StormStream 定义，无法施放风暴气流");
                return;
            }
            Thing_MMTStormStream stream = (Thing_MMTStormStream)GenSpawn.Spawn(def, caster.Position, map);
            stream.Setup(caster, dir.normalized, Props);
        }
    }

    /// <summary>风暴气流实体：锥形气流从施法者喷出，reach 迅速展开，卷入的敌人被逐个抛飞
    /// （每个 pawn 只吃一次）。视觉=扇形辉光 + 沿途尘屑。读档即销毁。</summary>
    public class Thing_MMTStormStream : Thing
    {
        private Thing caster;
        private Vector3 dir = Vector3.forward;
        private float reach = 22f;
        private int expandTicks = 18;
        private int streamTicks = 90;
        private int throwCells = 6;
        private float damage = 16f;
        private float penetration = 0.2f;
        private int age;
        private readonly HashSet<int> struck = new HashSet<int>();
        private Mesh fanMesh;
        private Material fanMat;
        private bool loadedFromSave;

        public void Setup(Thing caster, Vector3 dir, CompProperties_MMTStormStream p)
        {
            this.caster = caster;
            this.dir = dir;
            reach = p.reach;
            expandTicks = Mathf.Max(1, p.expandSeconds.SecondsToTicks());
            streamTicks = Mathf.Max(expandTicks + 1, p.streamSeconds.SecondsToTicks());
            throwCells = p.throwCells;
            damage = p.damage;
            penetration = p.armorPenetration;
            fanMat = SolidColorMaterials.SimpleSolidColorMaterial(new Color(0.55f, 1f, 0.85f, 0.13f));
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
            // 气流展开后持续卷入敌人抛飞（各自只吃一次）
            if (age >= expandTicks)
            {
                float currentReach = reach * Mathf.Clamp01((age - expandTicks) / 6f + 0.2f);
                Vector3 origin = caster.DrawPos;
                foreach (Pawn p in Map.mapPawns.AllPawnsSpawned)
                {
                    if (p.Dead || struck.Contains(p.thingIDNumber) || !p.HostileTo(caster))
                    {
                        continue;
                    }
                    if (MMTWindUtil.InSector(origin, dir, p.DrawPos, currentReach, p.BodySize))
                    {
                        struck.Add(p.thingIDNumber);
                        MMTWindUtil.ThrowPawn(caster, p, origin, throwCells, damage, penetration);
                    }
                }
                // 沿途尘屑
                if (age % 4 == 0)
                {
                    Vector3 at = origin + dir * Rand.Range(2f, currentReach)
                        + Quaternion.Euler(0f, Rand.Range(-26f, 26f), 0f) * dir * Rand.Range(0f, 2f);
                    FleckMaker.ThrowDustPuff(at.ToIntVec3(), Map, Rand.Range(0.8f, 1.4f));
                }
            }
            if (age >= streamTicks)
            {
                Destroy();
            }
        }

        /// <summary>自绘：从施法者张开的半透明扇形气流。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (fanMat == null || Map != Find.CurrentMap || caster == null)
            {
                return;
            }
            float expand = MMTWindUtil.Smooth(Mathf.Clamp01((age - expandTicks + 6) / 6f));
            float fade = Mathf.Clamp01((streamTicks - age) / 30f);
            if (expand <= 0.01f || fade <= 0.01f)
            {
                return;
            }
            if (fanMesh == null)
            {
                fanMesh = BuildFan(26f, 20);
            }
            float currentReach = reach * expand;
            fanMat.color = new Color(0.55f, 1f, 0.85f, 0.13f * fade);
            Vector3 pos = caster.DrawPos;
            pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            Quaternion rot = Quaternion.AngleAxis(dir.AngleFlat(), Vector3.up);
            Graphics.DrawMesh(fanMesh,
                Matrix4x4.TRS(pos, rot, new Vector3(currentReach, 1f, currentReach)), fanMat, 0);
        }

        /// <summary>扇形网格：原点为圆心，z+ 方向 ±halfAngle。</summary>
        private static Mesh BuildFan(float halfAngle, int segments)
        {
            List<Vector3> verts = new List<Vector3> { Vector3.zero };
            List<int> tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float ang = Mathf.Lerp(-halfAngle, halfAngle, i / (float)segments);
                Vector3 point = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                verts.Add(point);
                if (i > 0)
                {
                    tris.Add(0);
                    tris.Add(i);
                    tris.Add(i + 1);
                }
            }
            Mesh mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    // ========== Ecstasy · 风暴（Tempest：四股龙卷绕圈，双波抛飞） ==========

    public class CompProperties_MMTTempest : CompProperties_MMTAoETargetBase
    {
        /// <summary>起势秒/两波抛飞秒/散场秒（原作 Rise 3 / FirstThrow 7.6 / SecondThrow 9.8 / End 16.4）。</summary>
        public float riseSeconds = 3f;
        public float firstThrowSeconds = 7.6f;
        public float secondThrowSeconds = 9.8f;
        public float fraySeconds = 11.6f;
        public float endSeconds = 16.4f;
        /// <summary>龙卷数/抛飞格数/伤害/穿甲（原作 Tornadoes 4 / 4 格 / 30 / AP0.2）。</summary>
        public int tornadoCount = 4;
        public int throwCells = 4;
        public float damage = 30f;
        public float armorPenetration = 0.2f;

        public CompProperties_MMTTempest()
        {
            compClass = typeof(CompAbilityEffect_MMTTempest);
            radius = 11f;
            targetFriendly = false;
        }
    }

    public class CompAbilityEffect_MMTTempest : CompAbilityEffect_MMTAoETargetBase
    {
        public new CompProperties_MMTTempest Props => (CompProperties_MMTTempest)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_TempestStorm");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_TempestStorm 定义，无法施放风暴");
                return;
            }
            Thing_MMTTempestStorm storm = (Thing_MMTTempestStorm)GenSpawn.Spawn(def, target.Cell, map);
            storm.Setup(caster, Props);
        }
    }

    /// <summary>风暴实体：四股龙卷绕目标点盘旋（轨道复刻原作 Tempest.TornadoAt），
    /// 7.6s/9.8s 两波把圈内敌人从最近龙卷处抛飞，11.6s 起散场，16.4s 结束。读档即销毁。</summary>
    public class Thing_MMTTempestStorm : Thing
    {
        private Thing caster;
        private Faction faction;
        private float radius = 11f;
        private int riseTick = 180;
        private int firstThrowTick = 456;
        private int secondThrowTick = 588;
        private int frayTick = 696;
        private int endTick = 984;
        private int tornadoCount = 4;
        private int throwCells = 4;
        private float damage = 30f;
        private float penetration = 0.2f;
        private int age;
        private int throws;
        private bool howled1;
        private bool howled2;
        private Material ringMat;
        private bool loadedFromSave;

        public void Setup(Thing caster, CompProperties_MMTTempest p)
        {
            this.caster = caster;
            faction = caster?.Faction;
            radius = p.radius;
            riseTick = p.riseSeconds.SecondsToTicks();
            firstThrowTick = p.firstThrowSeconds.SecondsToTicks();
            secondThrowTick = p.secondThrowSeconds.SecondsToTicks();
            frayTick = p.fraySeconds.SecondsToTicks();
            endTick = p.endSeconds.SecondsToTicks();
            tornadoCount = Mathf.Max(1, p.tornadoCount);
            throwCells = p.throwCells;
            damage = p.damage;
            penetration = p.armorPenetration;
            ringMat = MaterialPool.MatFrom("Things/Pawn/Summons/Fx/Ring", ShaderDatabase.MoteGlow, MMTWindUtil.Pale);
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        /// <summary>龙卷位置（复刻原作 Tempest.TornadoAt：四股绕圈、奇偶反向、椭圆压扁 0.8）。</summary>
        private Vector3 TornadoAt(int i, float t)
        {
            float ang = i * Mathf.PI * 2f / tornadoCount + t * 0.35f * (i % 2 == 0 ? 1f : -1f);
            float r = radius * (0.35f + 0.25f * Mathf.Sin(t * 0.6f + i * 1.9f));
            Vector3 center = DrawPos;
            center.y = 0f;
            return center + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r * 0.8f);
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
            // 风吼（原作 3s/7.2s 两声）
            if (!howled1 && t >= 3f)
            {
                howled1 = true;
                PlayHowl();
            }
            if (!howled2 && t >= 7.2f)
            {
                howled2 = true;
                PlayHowl();
            }
            // 双波抛飞：每个敌人从最近的龙卷处飞出
            if ((throws == 0 && age >= firstThrowTick) || (throws == 1 && age >= secondThrowTick))
            {
                throws++;
                Vector3 center = DrawPos;
                center.y = 0f;
                int struck = 0;
                foreach (Pawn foe in MMTWindUtil.FoesAround(faction, Map, center, radius))
                {
                    Vector3 origin = Enumerable.Range(0, tornadoCount)
                        .Select(i => TornadoAt(i, t))
                        .OrderBy(v => (v - foe.DrawPos).sqrMagnitude)
                        .First();
                    MMTWindUtil.ThrowPawn(caster ?? this, foe, origin, throwCells, damage, penetration);
                    struck++;
                }
                SoundDef blast = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonAeloth_Blast");
                if (blast != null)
                {
                    SoundStarter.PlayOneShot(blast, new TargetInfo(Position, Map));
                }
                if (struck > 0 && Map == Find.CurrentMap)
                {
                    Find.CameraDriver.shaker.DoShake(throws == 2 ? 1.6f : 1f);
                }
            }
            // 龙卷卷起的尘屑
            float envelope = MMTWindUtil.Smooth((t - 3f) / 1.2f) * (1f - MMTWindUtil.Smooth((t - frayTick / 60f) / 2.4f));
            if (envelope > 0.05f && age % 3 == 0)
            {
                Vector3 at = TornadoAt(Rand.Range(0, tornadoCount), t);
                FleckMaker.ThrowDustPuff(at.ToIntVec3(), Map, Rand.Range(1f, 1.8f));
            }
            if (age >= endTick)
            {
                Destroy();
            }
        }

        private void PlayHowl()
        {
            SoundDef howl = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonAeloth_Howl");
            if (howl != null)
            {
                SoundStarter.PlayOneShot(howl, new TargetInfo(Position, Map));
            }
        }

        /// <summary>自绘：每股龙卷 = 三层错位旋转的光环 quad（高度递进=龙卷锥形），加地面暗色投影。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (ringMat == null || Map != Find.CurrentMap)
            {
                return;
            }
            float t = age / 60f;
            float envelope = MMTWindUtil.Smooth((t - 3f) / 1.2f) * (1f - MMTWindUtil.Smooth((t - frayTick / 60f) / 2.4f));
            if (envelope <= 0.01f)
            {
                // 起势阶段画范围预警圈
                if (age < riseTick)
                {
                    MMTDelayedStrikeUtil.DrawWarningCircle(Position, radius,
                        new Color(0.55f, 1f, 0.85f, 0.35f), age);
                }
                return;
            }
            float baseY = AltitudeLayer.MoteOverhead.AltitudeFor();
            for (int i = 0; i < tornadoCount; i++)
            {
                Vector3 at = TornadoAt(i, t);
                for (int layer = 0; layer < 3; layer++)
                {
                    float size = (1.4f + layer * 0.9f) * envelope;
                    float spin = (age * (5f + layer * 2f) + i * 60f) * (layer % 2 == 0 ? 1f : -1f);
                    Color c = MMTWindUtil.Pale;
                    c.a = 0.5f * envelope * (1f - layer * 0.22f);
                    ringMat.color = c;
                    Vector3 pos = at;
                    pos.y = baseY + layer * 0.3f;
                    Graphics.DrawMesh(MeshPool.plane10,
                        Matrix4x4.TRS(pos, Quaternion.AngleAxis(spin, Vector3.up), new Vector3(size, 1f, size)), ringMat, 0);
                }
            }
        }
    }
}
