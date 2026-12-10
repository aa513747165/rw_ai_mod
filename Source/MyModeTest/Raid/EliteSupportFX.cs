using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>定点护盾力场技能参数（mmt-elite-support-design.md，数值唯一权威在 XML）。</summary>
    public class CompProperties_MMTShieldWall : CompProperties_AbilityEffect
    {
        /// <summary>能量墙建筑 ThingDef。</summary>
        public string wallDefName = "MMT_EliteShieldWall";
        /// <summary>墙段数（沿垂直于施法者→目标轴展开，中心为落点）。</summary>
        public int wallLength = 3;
        /// <summary>施放音效（空=静音）。</summary>
        public string soundDefName;

        public CompProperties_MMTShieldWall()
        {
            compClass = typeof(CompAbilityEffect_MMTShieldWall);
        }
    }

    /// <summary>
    /// 定点护盾力场（盾牌兵）：在落点展开一横排/竖排能量墙段（Impassable+满格，挡子弹也挡人，
    /// 存在时间由建筑自带 CompLifespan 控制）。同一派系场上同时只保留一面：施放新的会先清掉旧的。
    /// </summary>
    public class CompAbilityEffect_MMTShieldWall : CompAbilityEffect
    {
        public new CompProperties_MMTShieldWall Props => (CompProperties_MMTShieldWall)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster?.Map;
            if (map == null || !target.Cell.IsValid) return;
            ThingDef wallDef = DefDatabase<ThingDef>.GetNamedSilentFail(Props.wallDefName);
            if (wallDef == null) return;
            // 同派系旧力场清场（场上同时最多一面）
            for (int i = map.listerThings.ThingsMatching(ThingRequest.ForDef(wallDef)).Count - 1; i >= 0; i--)
            {
                Thing old = map.listerThings.ThingsMatching(ThingRequest.ForDef(wallDef))[i];
                if (old.Faction == caster.Faction)
                    old.Destroy(DestroyMode.Vanish);
            }
            // 展开轴：垂直于施法者→目标方向（距离主分量取另一轴）
            IntVec3 dir = target.Cell - caster.Position;
            IntVec3 axis = Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? new IntVec3(0, 0, 1) : new IntVec3(1, 0, 0);
            int half = Props.wallLength / 2;
            int placed = 0;
            for (int o = -half; o <= half; o++)
            {
                IntVec3 cell = target.Cell + axis * o;
                if (!cell.InBounds(map) || !cell.Standable(map) || cell.GetEdifice(map) != null) continue;
                Building wall = (Building)GenSpawn.Spawn(ThingMaker.MakeThing(wallDef), cell, map);
                wall.SetFaction(caster.Faction);
                placed++;
            }
            if (placed > 0)
            {
                FleckMaker.Static(target.Cell.ToVector3Shifted(), map, FleckDefOf.PsycastAreaEffect, 3f);
                SoundDef sound = DefDatabase<SoundDef>.GetNamedSilentFail(Props.soundDefName.NullOrEmpty() ? "EnergyShield_Reset" : Props.soundDefName);
                if (sound != null)
                    SoundStarter.PlayOneShot(sound, new TargetInfo(target.Cell, map));
            }
        }
    }

    /// <summary>自爆技能参数（主动引爆；死亡半伤补爆见 HediffComp_Kamikaze）。</summary>
    public class CompProperties_MMTSelfDestruct : CompProperties_AbilityEffect
    {
        /// <summary>计时引爆物 ThingDef。</summary>
        public string timerDefName = "MMT_DetonationTimer";
        /// <summary>警示圈时长 tick（给玩家反应窗口）。</summary>
        public int warningTicks = 60;
        public float damage = 55f;
        public float armorPenetration = 0.3f;
        public float radius = 3.5f;
        public string damageDefName = "Bomb";
        /// <summary>警示音效（空=原版 MortarRound_PreImpact）。</summary>
        public string soundDefName;

        public CompProperties_MMTSelfDestruct()
        {
            compClass = typeof(CompAbilityEffect_MMTSelfDestruct);
        }
    }

    /// <summary>
    /// 主动引爆（自爆兵）：在自身位置生成计时引爆物——警示圈倒计时期间施法者留在原地，
    /// 到点爆炸（伤建筑、豁免同派系）并击杀施法者。读档后引爆物自毁（参数运行时传入不进存档）。
    /// </summary>
    public class CompAbilityEffect_MMTSelfDestruct : CompAbilityEffect
    {
        public new CompProperties_MMTSelfDestruct Props => (CompProperties_MMTSelfDestruct)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            if (caster?.Map == null) return;
            ThingDef timerDef = DefDatabase<ThingDef>.GetNamedSilentFail(Props.timerDefName);
            if (timerDef == null) return;
            Thing_MMTDetonationTimer timer = (Thing_MMTDetonationTimer)GenSpawn.Spawn(
                timerDef, caster.Position, caster.Map);
            timer.Setup(Props.damage, Props.armorPenetration, Props.radius,
                Props.warningTicks, caster.Faction, caster, Props.damageDefName);
            SoundDef sound = DefDatabase<SoundDef>.GetNamedSilentFail(
                Props.soundDefName.NullOrEmpty() ? "MortarRound_PreImpact" : Props.soundDefName);
            if (sound != null)
                SoundStarter.PlayOneShot(sound, new TargetInfo(caster.Position, caster.Map));
        }
    }

    /// <summary>
    /// 计时引爆物：倒计时（可选红色警示圈，复用延时打击的脉冲圈绘制）到点自定义爆炸——
    /// 伤害结算走自写循环：豁免同派系 pawn、伤全部建筑（含玩家建筑），不用 GenExplosion 全额。
    /// 关联自爆兵（kamikaze）在起爆瞬间先摘自爆 Hediff 再击杀（防死亡半伤补爆双爆）。
    /// </summary>
    public class Thing_MMTDetonationTimer : Thing
    {
        private float damage;
        private float armorPenetration;
        private float radius = 3.5f;
        private int ticksLeft = -1;
        private int age;
        private bool showWarning;
        private Faction exemptFaction;
        private Pawn kamikaze;
        private string damageDefName = "Bomb";
        private bool loadedFromSave;

        private static readonly Color WarningTint = new Color(0.9f, 0.15f, 0.1f, 0.55f);

        public void Setup(float damage, float armorPenetration, float radius, int warningTicks,
            Faction exemptFaction, Pawn kamikaze, string damageDefName)
        {
            this.damage = damage;
            this.armorPenetration = armorPenetration;
            this.radius = radius;
            ticksLeft = Mathf.Max(0, warningTicks);
            showWarning = warningTicks > 0;
            this.exemptFaction = exemptFaction;
            this.kamikaze = kamikaze;
            if (!damageDefName.NullOrEmpty()) this.damageDefName = damageDefName;
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loadedFromSave = respawningAfterLoad;
        }

        protected override void Tick()
        {
            base.Tick();
            // 读档兜底：参数不进存档，直接自毁（存活仅 1 秒，与延时打击同策略）
            if (loadedFromSave || ticksLeft < 0 || Map == null)
            {
                Destroy();
                return;
            }
            age++;
            if (--ticksLeft > 0) return;
            Detonate();
            Destroy();
        }

        /// <summary>警示圈：随时间脉冲的红色圆环（与爆炸半径一致）。</summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (!showWarning || Map != Find.CurrentMap) return;
            MMTDelayedStrikeUtil.DrawWarningCircle(Position, radius, WarningTint, age);
        }

        private void Detonate()
        {
            Map map = Map;
            if (map == null) return;
            IntVec3 center = Position;
            // 先结算自爆兵本体：摘除死亡触发 Hediff 再击杀（防双爆）
            if (kamikaze != null && !kamikaze.Dead)
            {
                HediffDef kamikazeDef = DefDatabase<HediffDef>.GetNamedSilentFail("MMT_Hediff_EliteKamikaze");
                if (kamikazeDef != null)
                {
                    Hediff h = kamikaze.health.hediffSet.GetFirstHediffOfDef(kamikazeDef);
                    if (h != null) kamikaze.health.RemoveHediff(h);
                }
                kamikaze.Kill(null);
            }
            // 视觉/音效
            FleckMaker.Static(center.ToVector3Shifted(), map, FleckDefOf.ExplosionFlash, radius);
            SoundDef boom = DefDatabase<SoundDef>.GetNamedSilentFail("Explosion_Bomb");
            if (boom != null)
                SoundStarter.PlayOneShot(boom, new TargetInfo(center, map));
            DamageDef bomb = DefDatabase<DamageDef>.GetNamedSilentFail(damageDefName) ?? DamageDefOf.Bomb;
            HashSet<Thing> damaged = new HashSet<Thing>();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (!cell.InBounds(map)) continue;
                List<Thing> things = cell.GetThingList(map);
                for (int i = things.Count - 1; i >= 0; i--)
                {
                    Thing t = things[i];
                    if (damaged.Contains(t)) continue;
                    // 豁免同派系；伤 pawn 与建筑（含玩家建筑，其余杂物跳过）
                    if (t.Faction != null && t.Faction == exemptFaction) continue;
                    if (!(t is Pawn) && !(t is Building)) continue;
                    damaged.Add(t);
                    DamageInfo dinfo = new DamageInfo(bomb, damage, armorPenetration, -1f, kamikaze);
                    t.TakeDamage(dinfo);
                }
            }
        }
    }

    /// <summary>战旗光环参数（增益兵被动）。</summary>
    public class HediffCompProperties_WarcryAura : HediffCompProperties
    {
        /// <summary>光环半径（格）。</summary>
        public float radius = 9f;
        /// <summary>对友军刷新的短时增益 Hediff（带原版 Disappears 过期）。</summary>
        public string buffHediffDefName;
        /// <summary>号令爆发 Hediff：友军处于号令期间光环退让（摘除光环 buff，不叠加）。</summary>
        public string burstHediffDefName;

        public HediffCompProperties_WarcryAura()
        {
            compClass = typeof(HediffComp_WarcryAura);
        }
    }

    /// <summary>
    /// 战旗光环（增益兵常驻 hediff 载体）：每 60 tick 对半径内同派系友军刷新短时增益
    /// （过期走原版 HediffComp_Disappears，ApplyOrRefreshHediff 会重置倒计时）。
    /// 号令爆发（MMT_Hediff_EliteWarcryBurst）期间光环对该友军退让，两层增益不叠加。
    /// </summary>
    public class HediffComp_WarcryAura : HediffComp
    {
        private const int Interval = 60;

        public HediffCompProperties_WarcryAura Props => (HediffCompProperties_WarcryAura)props;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (Find.TickManager.TicksGame % Interval != 0) return;
            Pawn pawn = parent.pawn;
            if (pawn?.Map == null || pawn.Dead || Props.buffHediffDefName.NullOrEmpty()) return;
            HediffDef buffDef = DefDatabase<HediffDef>.GetNamedSilentFail(Props.buffHediffDefName);
            if (buffDef == null) return;
            HediffDef burstDef = Props.burstHediffDefName.NullOrEmpty()
                ? null : DefDatabase<HediffDef>.GetNamedSilentFail(Props.burstHediffDefName);
            foreach (Pawn ally in pawn.Map.mapPawns.AllPawnsSpawned)
            {
                if (ally == pawn || ally.Dead || ally.Faction != pawn.Faction) continue;
                if (ally.Position.DistanceTo(pawn.Position) > Props.radius) continue;
                Hediff existing = ally.health.hediffSet.GetFirstHediffOfDef(buffDef);
                if (burstDef != null && ally.health.hediffSet.HasHediff(burstDef))
                {
                    // 号令期间光环退让：摘掉光环 buff，两层不叠加
                    if (existing != null) ally.health.RemoveHediff(existing);
                    continue;
                }
                MMTAbilityUtil.ApplyOrRefreshHediff(ally, buffDef);
            }
        }
    }
}
