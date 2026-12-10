using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    // ========== 扫掠光束框架（第二十九步：守护射线） ==========
    // 与第十四步持续射线、第十五步锥形吐息的区别：光束不固定在瞄准方向上，
    // 而是在扇形内从一侧匀速扫到另一侧（-halfAngle → +halfAngle），
    // 扫到的每个敌对 pawn 只结算一次伤害（光束"路过"即命中，不是持续烧）。
    // 视觉 = 当前角度的主光柱 + 上一角度的残影光柱（淡出），瞄准时画扇形预览
    // （复用第十五步锥形预览）。移植自 RimWorld: Summons 的 GuardianRay
    // （数值：射程 24、扇形半角 20°、扫掠约 1 秒、34 钝击 / 穿甲 0.6）。
    // MMTSweepBeamUtil.FireSweepBeam 为统一入口；pawn 技能侧出口
    // CompAbilityEffect_MMTSweepBeam。参数运行时传入不进存档，读档后首个 tick 自毁。

    /// <summary>扫掠光束参数包（MMTSweepBeamUtil.FireSweepBeam 的输入）。</summary>
    public class MMTSweepBeamParams
    {
        /// <summary>射程（格）。</summary>
        public float range = 24f;
        /// <summary>扇形半角（度）：光束从 -halfAngle 扫到 +halfAngle。</summary>
        public float halfAngleDegrees = 20f;
        /// <summary>扫掠耗时 tick（原作 1.78s→2.8s ≈ 62 tick）。</summary>
        public int sweepTicks = 62;
        /// <summary>收尾残影 tick（扫完后光束淡出）。</summary>
        public int fadeTicks = 12;
        /// <summary>伤害类型（null = Blunt）。</summary>
        public DamageDef damageDef;
        public float damage = 34f;
        public float armorPenetration = 0.6f;
        /// <summary>命中单个 pawn 时在其脚下播放的音效（null = 不播）。</summary>
        public SoundDef hitSound;
        /// <summary>光柱贴图与染色。</summary>
        public string beamTexPath = "Things/Mote/MMT_SkillBeam";
        public Color beamTint = new Color(1f, 0.85f, 0.45f);
        /// <summary>主光柱宽度（格）。</summary>
        public float beamWidth = 1.3f;
        /// <summary>出膛偏移（格，光束起点前移避免压住施法者）。</summary>
        public float muzzleOffset = MMTBeamUtil.MuzzleOffset;
        public Thing equipment;
    }

    /// <summary>扫掠光束统一入口。</summary>
    public static class MMTSweepBeamUtil
    {
        public const string SweepBeamDefName = "MMT_SweepBeam";

        /// <summary>平滑插值（smoothstep，原作 FxDraw.Smooth 同款曲线）。</summary>
        public static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        public static Thing_MMTSweepBeam FireSweepBeam(Thing caster, IntVec3 aimCell, MMTSweepBeamParams p)
        {
            Map map = caster?.MapHeld;
            if (map == null || p == null)
            {
                return null;
            }
            Vector3 dir = MMTBeamUtil.BeamDirection(caster, aimCell);
            if (dir.sqrMagnitude < 0.01f)
            {
                return null;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(SweepBeamDefName);
            if (def == null)
            {
                Log.Error("[MMT] 找不到 " + SweepBeamDefName + " 定义，无法发射扫掠光束");
                return null;
            }
            Thing_MMTSweepBeam beam = (Thing_MMTSweepBeam)GenSpawn.Spawn(def, caster.Position, map);
            beam.Setup(caster, dir, p);
            return beam;
        }
    }

    /// <summary>
    /// 扫掠光束实体：跟随施法者站位（方向在发射时锁死），扫掠期间每 tick 推进光束角度，
    /// 光束扫过敌对 pawn 即结算一次伤害；扫完残影淡出后自毁。
    /// 参数运行时传入不进存档；读档后首个 tick 自毁。
    /// </summary>
    public class Thing_MMTSweepBeam : Thing
    {
        private Thing caster;
        private Vector3 aimDir;
        private MMTSweepBeamParams sweepParams;
        private int age = -1;
        private readonly HashSet<int> struck = new HashSet<int>();
        private Material beamMat;
        private Material trailMat;
        private float lastBeamOffset;
        private bool loadedFromSave;

        public void Setup(Thing caster, Vector3 aimDir, MMTSweepBeamParams p)
        {
            this.caster = caster;
            this.aimDir = aimDir;
            sweepParams = p;
            age = 0;
            lastBeamOffset = -p.halfAngleDegrees;
            beamMat = MaterialPool.MatFrom(p.beamTexPath, ShaderDatabase.MoteGlow, p.beamTint);
            Color trail = p.beamTint;
            trail.a *= 0.35f;
            trailMat = MaterialPool.MatFrom(p.beamTexPath, ShaderDatabase.MoteGlow, trail);
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        /// <summary>当前光束相对瞄准方向的偏转角（度）。</summary>
        private float BeamOffset()
        {
            float t = MMTSweepBeamUtil.Smooth01(age / (float)Mathf.Max(1, sweepParams.sweepTicks));
            return Mathf.Lerp(-sweepParams.halfAngleDegrees, sweepParams.halfAngleDegrees, t);
        }

        private Vector3 Origin()
        {
            return MMTBeamUtil.MuzzleOrigin(caster, aimDir, sweepParams.muzzleOffset);
        }

        protected override void Tick()
        {
            base.Tick();
            if (loadedFromSave || sweepParams == null || Map == null || caster == null || caster.Destroyed || !caster.Spawned)
            {
                Destroy();
                return;
            }
            age++;
            int total = Mathf.Max(1, sweepParams.sweepTicks) + Mathf.Max(0, sweepParams.fadeTicks);
            if (age > total)
            {
                Destroy();
                return;
            }
            if (age > sweepParams.sweepTicks)
            {
                return;
            }
            lastBeamOffset = BeamOffset();
            StrikeSwept();
        }

        /// <summary>光束扫过判定：扇形内敌对 pawn 的偏转角被光束追上即命中（每人只中一次）。</summary>
        private void StrikeSwept()
        {
            Map map = Map;
            Vector3 origin = Origin();
            DamageDef damageDef = sweepParams.damageDef ?? DamageDefOf.Blunt;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == caster || p.Dead || !p.HostileTo(caster))
                {
                    continue;
                }
                Vector3 to = p.DrawPos - origin;
                to.y = 0f;
                float dist = to.magnitude;
                // 射程外不结算（+0.5 容忍体型；原作 Range 24.5）
                if (dist < 0.01f || dist > sweepParams.range + 0.5f)
                {
                    continue;
                }
                // 目标相对瞄准方向的偏转角，钳进扇形；近距离按体宽放宽角度（原作 atan2(1.2, dist)）
                float offset = Mathf.Clamp(
                    Mathf.DeltaAngle(aimDir.AngleFlat(), Vector3Utility.AngleFlat(to)),
                    -sweepParams.halfAngleDegrees, sweepParams.halfAngleDegrees);
                float tolerance = 0.5f + Mathf.Rad2Deg * Mathf.Atan2(1.2f, Mathf.Max(1f, dist)) * 0.25f;
                if (Mathf.Abs(Mathf.DeltaAngle(aimDir.AngleFlat(), Vector3Utility.AngleFlat(to)))
                    > sweepParams.halfAngleDegrees + tolerance)
                {
                    continue;
                }
                if (lastBeamOffset >= offset - 0.5f && struck.Add(p.thingIDNumber))
                {
                    p.TakeDamage(new DamageInfo(damageDef, sweepParams.damage, sweepParams.armorPenetration,
                        aimDir.AngleFlat(), caster, null, sweepParams.equipment?.def));
                    if (sweepParams.hitSound != null)
                    {
                        SoundStarter.PlayOneShot(sweepParams.hitSound, new TargetInfo(p.Position, map));
                    }
                    FleckMaker.Static(p.DrawPos, map, FleckDefOf.ExplosionFlash, 1.6f);
                }
            }
        }

        /// <summary>自绘：当前角度主光柱 + 上一角度残影，扫完后整体淡出。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (sweepParams == null || caster == null || Map != Find.CurrentMap || beamMat == null)
            {
                return;
            }
            float fade = 1f;
            if (age > sweepParams.sweepTicks)
            {
                fade = 1f - (age - sweepParams.sweepTicks) / (float)Mathf.Max(1, sweepParams.fadeTicks);
                if (fade <= 0f)
                {
                    return;
                }
            }
            Vector3 origin = Origin();
            origin.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            float aim = aimDir.AngleFlat();
            // 残影（扫掠中才有意义，淡出期不再画）
            if (age <= sweepParams.sweepTicks && trailMat != null)
            {
                DrawStrip(origin, Quaternion.AngleAxis(aim + lastBeamOffset - 1.5f, Vector3.up) * Vector3.forward, trailMat, fade);
            }
            DrawStrip(origin, Quaternion.AngleAxis(aim + BeamOffset(), Vector3.up) * Vector3.forward, beamMat, fade);
        }

        private void DrawStrip(Vector3 origin, Vector3 dir, Material mat, float alphaScale)
        {
            if (alphaScale <= 0.01f)
            {
                return;
            }
            float length = MMTBeamUtil.BeamLength(Map, origin, dir, sweepParams.range);
            if (length < MMTBeamUtil.MarchStep)
            {
                return;
            }
            Vector3 center = origin + dir * (length * 0.5f);
            center.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            Graphics.DrawMesh(MeshPool.plane10,
                Matrix4x4.TRS(center, Quaternion.AngleAxis(dir.AngleFlat(), Vector3.up),
                    new Vector3(sweepParams.beamWidth * alphaScale, 1f, length)), mat, 0);
        }
    }

    // ========== pawn 技能出口：扫掠光束 ==========

    public class CompProperties_MMTSweepBeam : CompProperties_AbilityEffect
    {
        public float range = 24f;
        public float halfAngleDegrees = 20f;
        public float sweepSeconds = 1.05f;
        public string damageDefName;
        public float damage = 34f;
        public float armorPenetration = 0.6f;
        public string hitSoundDefName;
        public string beamTexPath = "Things/Mote/MMT_SkillBeam";
        public Color beamTint = new Color(1f, 0.85f, 0.45f);
        public float beamWidth = 1.3f;

        public CompProperties_MMTSweepBeam()
        {
            compClass = typeof(CompAbilityEffect_MMTSweepBeam);
        }
    }

    /// <summary>扫掠光束技能：确认方向后光束在扇形内扫过一遍（瞄准时画扇形预览）。</summary>
    public class CompAbilityEffect_MMTSweepBeam : CompAbilityEffect
    {
        public new CompProperties_MMTSweepBeam Props => (CompProperties_MMTSweepBeam)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            MMTSweepBeamUtil.FireSweepBeam(caster, target.Cell, new MMTSweepBeamParams
            {
                range = Props.range,
                halfAngleDegrees = Props.halfAngleDegrees,
                sweepTicks = Mathf.Max(1, Props.sweepSeconds.SecondsToTicks()),
                damageDef = Props.damageDefName.NullOrEmpty() ? null : DefDatabase<DamageDef>.GetNamedSilentFail(Props.damageDefName),
                damage = Props.damage,
                armorPenetration = Props.armorPenetration,
                hitSound = Props.hitSoundDefName.NullOrEmpty() ? null : DefDatabase<SoundDef>.GetNamedSilentFail(Props.hitSoundDefName),
                beamTexPath = Props.beamTexPath,
                beamTint = Props.beamTint,
                beamWidth = Props.beamWidth,
                equipment = caster.equipment?.Primary
            });
        }

        /// <summary>瞄准期间画扇形预览（两条边界线 + 末端弧，与实射同一几何）。</summary>
        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            base.DrawEffectPreview(target);
            if (!target.IsValid)
            {
                return;
            }
            Pawn caster = parent.pawn;
            Vector3 dir = MMTBeamUtil.BeamDirection(caster, target.Cell);
            Color preview = Props.beamTint;
            preview.a = 0.3f;
            MMTBreathUtil.DrawConePreview(caster.MapHeld, caster.Position.ToVector3Shifted(), dir,
                Props.range, Props.halfAngleDegrees, Props.beamTexPath, preview);
        }
    }
}
