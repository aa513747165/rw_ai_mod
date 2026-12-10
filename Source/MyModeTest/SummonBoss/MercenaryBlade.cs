using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    // ========== 佣兵之刃 blade 框架（召唤兽 Boss · Raizan，移植自 RimWorld: Summons 的
    // MercenaryExtension(cleave)/Onslaught/MercenaryPrice） ==========
    // Raizan 是骨角盔、青羽披风、缺口巨剑的装甲佣兵——为钱而战，而且打得极好。
    // 战斗被动：巨剑溅射（cleave，复用冬之姐妹批次的 DefModExtension_MMTMeleeProc 挂点：
    // 近战命中点 r1.8 内的其他敌人溅射 16 Cut/AP0.4）。
    // 技能：Onslaught 猛袭（0.25s 冲锋瞬到目标身侧 → 0.45s 起五连斩 14 Cut/AP0.4（每 0.17s 一刀）
    // → 1.85s 终结重击 40 Blunt/AP0.6 + 击飞 4 格，CD 1200）、刃旋斩（Ecstasy 简化版，
    // 去原作报价机制：4.2s 蓄势 → 7.6s 刃旋 38 Cut/AP0.8 r14 → 9.8s 二旋 26.6，Boss 化长 CD）。
    // 冲锋/终结位移用逐格传送（原作同口径）；击飞走 MMTKnockbackUtil。

    // ========== Special · 猛袭（Onslaught：冲锋五连斩+终结击退） ==========

    public class CompProperties_MMTOnslaught : CompProperties_AbilityEffect
    {
        /// <summary>冲锋秒/首刀秒/连刀间隔秒/刀数/单刀伤害/穿甲（原作 Dash 0.25 / FirstHit 0.45 /
        /// HitEvery 0.17 / Hits 5 / 14 Cut / AP0.4）。</summary>
        public float dashSeconds = 0.25f;
        public float firstHitSeconds = 0.45f;
        public float hitEverySeconds = 0.17f;
        public int hits = 5;
        public float hitDamage = 14f;
        public float hitPenetration = 0.4f;
        /// <summary>终结秒/伤害/穿甲/击飞格数（原作 Final 1.85 / 40 Blunt / AP0.6 / 抛 4 格）。</summary>
        public float finalSeconds = 1.85f;
        public float finalDamage = 40f;
        public float finalPenetration = 0.6f;
        public int finalThrowCells = 4;
        /// <summary>收场秒（原作 End 2.5）与连斩判定距离（原作 2.5 格内才命中）。</summary>
        public float endSeconds = 2.5f;
        public float reach = 2.5f;

        public CompProperties_MMTOnslaught()
        {
            compClass = typeof(CompAbilityEffect_MMTOnslaught);
        }
    }

    public class CompAbilityEffect_MMTOnslaught : CompAbilityEffect
    {
        public new CompProperties_MMTOnslaught Props => (CompProperties_MMTOnslaught)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            if (!(target.Thing is Pawn foe))
            {
                return;
            }
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_Onslaught");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_Onslaught 定义，无法施放猛袭");
                return;
            }
            Thing_MMTOnslaught rush = (Thing_MMTOnslaught)GenSpawn.Spawn(def, caster.Position, map);
            rush.Setup(caster, foe, Props);
            SoundDef dash = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonRaizan_Dash");
            if (dash != null)
            {
                SoundStarter.PlayOneShot(dash, new TargetInfo(caster.Position, map));
            }
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            return target.Thing is Pawn pawn && !pawn.Dead && base.Valid(target, throwMessages);
        }
    }

    /// <summary>猛袭实体：驱动施法者冲锋到目标身侧并连斩，终结击退后散场。读档即销毁。</summary>
    public class Thing_MMTOnslaught : Thing
    {
        private Pawn caster;
        private Pawn foe;
        private int dashTick = 15;
        private int firstHitTick = 27;
        private int hitEveryTicks = 10;
        private int hitCount = 5;
        private float hitDamage = 14f;
        private float hitPenetration = 0.4f;
        private int finalTick = 111;
        private float finalDamage = 40f;
        private float finalPenetration = 0.6f;
        private int finalThrowCells = 4;
        private int endTick = 150;
        private float reach = 2.5f;
        private int age;
        private int hits;
        private bool dashed;
        private bool finished;
        private bool loadedFromSave;

        public void Setup(Pawn caster, Pawn foe, CompProperties_MMTOnslaught p)
        {
            this.caster = caster;
            this.foe = foe;
            dashTick = p.dashSeconds.SecondsToTicks();
            firstHitTick = p.firstHitSeconds.SecondsToTicks();
            hitEveryTicks = Mathf.Max(1, p.hitEverySeconds.SecondsToTicks());
            hitCount = p.hits;
            hitDamage = p.hitDamage;
            hitPenetration = p.hitPenetration;
            finalTick = p.finalSeconds.SecondsToTicks();
            finalDamage = p.finalDamage;
            finalPenetration = p.finalPenetration;
            finalThrowCells = p.finalThrowCells;
            endTick = p.endSeconds.SecondsToTicks();
            reach = p.reach;
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        /// <summary>落点（原作 Onslaught.Landing：目标八邻空格中离自己最近的）。</summary>
        private IntVec3 Landing()
        {
            return GenAdj.CellsAdjacent8Way(foe)
                .Where(c => c.InBounds(Map) && c.Standable(Map)
                    && (c.GetFirstPawn(Map) == null || c == caster.Position))
                .OrderBy(c => c.DistanceToSquared(caster.Position))
                .FirstOrDefault();
        }

        protected override void Tick()
        {
            base.Tick();
            if (loadedFromSave || Map == null || caster == null || !caster.Spawned || caster.Dead)
            {
                Destroy();
                return;
            }
            age++;
            // 目标死亡/离场且已开打：提前散场（原作 num>0.45 后目标失效即收刀）
            if ((foe == null || foe.Dead || !foe.Spawned) && age > firstHitTick)
            {
                Destroy();
                return;
            }
            if (foe != null && foe.Spawned)
            {
                caster.rotationTracker.FaceTarget(foe);
            }
            // 冲锋：瞬到目标身侧
            if (!dashed && age >= dashTick)
            {
                dashed = true;
                if (foe != null && foe.Spawned && !MMTImmobileUtil.IsImmobile(caster))
                {
                    IntVec3 landing = Landing();
                    if (landing.IsValid && landing != caster.Position)
                    {
                        caster.Position = landing;
                        caster.Notify_Teleported(false, true);
                        caster.pather?.StopDead();
                        FleckMaker.ThrowDustPuff(landing, Map, 1f);
                    }
                }
            }
            if (foe == null || !foe.Spawned || foe.Dead)
            {
                return;
            }
            bool inReach = foe.Position.InHorDistOf(caster.Position, reach);
            // 五连斩
            if (hits < hitCount && age >= firstHitTick + hits * hitEveryTicks)
            {
                hits++;
                if (inReach)
                {
                    foe.TakeDamage(new DamageInfo(DamageDefOf.Cut, hitDamage, hitPenetration,
                        (foe.DrawPos - caster.DrawPos).AngleFlat(), caster));
                    FleckMaker.ThrowMicroSparks(foe.DrawPos, Map);
                    SoundDef cut = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonRaizan_Cut");
                    if (cut != null)
                    {
                        SoundStarter.PlayOneShot(cut, new TargetInfo(foe.Position, Map));
                    }
                }
            }
            // 终结重击 + 击飞
            if (!finished && age >= finalTick)
            {
                finished = true;
                if (inReach && !foe.Dead)
                {
                    Vector3 dir = foe.DrawPos - caster.DrawPos;
                    dir.y = 0f;
                    foe.TakeDamage(new DamageInfo(DamageDefOf.Blunt, finalDamage, finalPenetration,
                        dir.AngleFlat(), caster));
                    if (foe.Spawned && !foe.Dead)
                    {
                        MMTWindUtil.ThrowPawn(caster, foe, caster.DrawPos, finalThrowCells, 0f, 0f);
                    }
                    if (Map == Find.CurrentMap)
                    {
                        Find.CameraDriver.shaker.DoShake(0.4f);
                    }
                }
            }
            if (age >= endTick)
            {
                Destroy();
            }
        }
    }

    // ========== Ecstasy · 刃旋斩（MercenaryPrice 简化：去报价，双旋范围斩） ==========

    public class CompProperties_MMTBladeWhirl : CompProperties_MMTAoETargetBase
    {
        /// <summary>两次刃旋时点秒（原作 Strike 7.6 / Second 9.8，减去技能读条 4.2s 后
        /// 实体侧为 3.4 / 5.6）与伤害（38 / 26.6=38×0.7）、穿甲（AP0.8）。</summary>
        public float firstWhirlSeconds = 3.4f;
        public float secondWhirlSeconds = 5.6f;
        public float firstDamage = 38f;
        public float secondDamage = 26.6f;
        public float armorPenetration = 0.8f;
        /// <summary>收场秒（实体侧 6.8 ≈ 原作 11s 总长 - 读条 4.2s）。</summary>
        public float endSeconds = 6.8f;

        public CompProperties_MMTBladeWhirl()
        {
            compClass = typeof(CompAbilityEffect_MMTBladeWhirl);
            radius = 14f;
            targetFriendly = false;
        }
    }

    public class CompAbilityEffect_MMTBladeWhirl : CompAbilityEffect_MMTAoETargetBase
    {
        public new CompProperties_MMTBladeWhirl Props => (CompProperties_MMTBladeWhirl)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.MapHeld;
            if (map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_BladeWhirl");
            if (def == null)
            {
                Log.Error("[MMT] 找不到 MMT_BladeWhirl 定义，无法施放刃旋斩");
                return;
            }
            Thing_MMTBladeWhirl whirl = (Thing_MMTBladeWhirl)GenSpawn.Spawn(def, caster.Position, map);
            whirl.Setup(caster, Props);
        }
    }

    /// <summary>刃旋斩实体：跟随施法者，到点对 r14 内敌人各旋一圈斩击（两旋），
    /// 视觉=旋斩光环扩散 + 绕身风痕。读档即销毁。</summary>
    public class Thing_MMTBladeWhirl : Thing
    {
        private Pawn caster;
        private Faction faction;
        private float radius = 14f;
        private int firstWhirlTick = 204;
        private int secondWhirlTick = 336;
        private int endTick = 408;
        private float firstDamage = 38f;
        private float secondDamage = 26.6f;
        private float penetration = 0.8f;
        private int age;
        private int whirls;
        private Material streakMat;
        private bool loadedFromSave;

        public void Setup(Pawn caster, CompProperties_MMTBladeWhirl p)
        {
            this.caster = caster;
            faction = caster?.Faction;
            radius = p.radius;
            firstWhirlTick = p.firstWhirlSeconds.SecondsToTicks();
            secondWhirlTick = p.secondWhirlSeconds.SecondsToTicks();
            endTick = p.endSeconds.SecondsToTicks();
            firstDamage = p.firstDamage;
            secondDamage = p.secondDamage;
            penetration = p.armorPenetration;
            streakMat = MaterialPool.MatFrom("Things/Pawn/Summons/Fx/Streak", ShaderDatabase.MoteGlow,
                new Color(0.45f, 0.9f, 0.78f));
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        protected override void Tick()
        {
            base.Tick();
            if (loadedFromSave || Map == null || caster == null || !caster.Spawned || caster.Dead)
            {
                Destroy();
                return;
            }
            age++;
            if ((whirls == 0 && age >= firstWhirlTick) || (whirls == 1 && age >= secondWhirlTick))
            {
                whirls++;
                float damage = whirls == 1 ? firstDamage : secondDamage;
                int struck = 0;
                foreach (Pawn p in MMTWindUtil.FoesAround(faction, Map, caster.DrawPos, radius))
                {
                    p.TakeDamage(new DamageInfo(DamageDefOf.Cut, damage, penetration,
                        (p.DrawPos - caster.DrawPos).AngleFlat(), caster));
                    FleckMaker.ThrowMicroSparks(p.DrawPos, Map);
                    struck++;
                }
                SoundDef cut = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonRaizan_Cut");
                if (cut != null)
                {
                    SoundStarter.PlayOneShot(cut, new TargetInfo(caster.Position, Map));
                }
                if (struck > 0 && Map == Find.CurrentMap)
                {
                    Find.CameraDriver.shaker.DoShake(0.5f);
                }
            }
            if (age >= endTick)
            {
                // 收刀音（原作 Sheathe）
                SoundDef sheathe = DefDatabase<SoundDef>.GetNamedSilentFail("MMT_SummonRaizan_Sheathe");
                if (sheathe != null)
                {
                    SoundStarter.PlayOneShot(sheathe, new TargetInfo(caster.Position, Map));
                }
                Destroy();
            }
        }

        /// <summary>自绘：绕身疾旋的风痕 + 每次刃旋的扩散斩环。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (Map != Find.CurrentMap || caster == null)
            {
                return;
            }
            float baseY = AltitudeLayer.MoteOverhead.AltitudeFor();
            // 刃旋冲击环
            foreach (int whirlTick in new[] { firstWhirlTick, secondWhirlTick })
            {
                int since = age - whirlTick;
                if (since >= 0 && since < 30)
                {
                    float k = since / 30f;
                    float ring = radius * MMTWindUtil.Smooth(k);
                    MMTDelayedStrikeUtil.DrawWarningCircle(caster.Position, ring,
                        new Color(0.45f, 0.9f, 0.78f, 0.6f * (1f - k)), age);
                }
            }
            // 绕身风痕（两道对旋）
            if (streakMat != null)
            {
                float fade = Mathf.Clamp01((endTick - age) / 45f);
                for (int i = 0; i < 2; i++)
                {
                    float ang = age * 9f + i * 180f;
                    Vector3 offset = Quaternion.Euler(0f, ang, 0f) * new Vector3(2.2f, 0f, 0f);
                    Vector3 pos = caster.DrawPos + offset;
                    pos.y = baseY;
                    Color c = new Color(0.45f, 0.9f, 0.78f, 0.8f * fade);
                    streakMat.color = c;
                    Graphics.DrawMesh(MeshPool.plane10,
                        Matrix4x4.TRS(pos, Quaternion.AngleAxis(ang + 90f, Vector3.up),
                            new Vector3(2.2f, 1f, 0.7f)), streakMat, 0);
                }
            }
        }
    }
}
