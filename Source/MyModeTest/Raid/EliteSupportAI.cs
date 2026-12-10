using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MyModeTest
{
    /// <summary>精英支援施法模式（JobGiver_MMTEliteAbility 的 XML 字段）。</summary>
    public enum MMTEliteAbilityMode
    {
        /// <summary>单体治疗：选扫描圈内伤势最重的同派系友军（含自己）。</summary>
        HealAlly,
        /// <summary>群体治疗：选"半径内受伤友军最多"的友军为落点（少于 minAllies 个伤员不放）。</summary>
        HealCluster,
        /// <summary>群体增益/护盾：castOnSelf=true 以自己为中心（需 minAllies 个友军在半径内）；
        /// false 选"半径内友军最多"的友军为落点。</summary>
        BuffCluster,
        /// <summary>定点力场：在最近玩家炮塔（无炮塔退化为最近玩家建筑）朝向自己一侧 offset 格放置。</summary>
        WallAtEnemy,
        /// <summary>折跃突进：目标距离 > minBlinkDistance 且在技能射程内时向目标折跃。</summary>
        BlinkToEnemy,
        /// <summary>近身引爆：detonateRadius 内有玩家 pawn/建筑时对自身施放。</summary>
        DetonateSelf,
    }

    /// <summary>
    /// 精英支援施法 JobGiver（mmt-elite-support-design.md）：经 XPath 注入原版 Humanlike
    /// ThinkTree 根节点首位（MMT_Patch_EliteSupportThinkTree.xml），外层用原版
    /// ThinkNode_ConditionalHasAbility 按技能门控 + HashIntervalTick 30t 节流。
    /// 节点 XML 字段：ability（技能 Def）、mode（施法模式）、scanRadius 等阈值全部走 XML。
    /// 目标在射程内直接 ability.GetJob 施放（复用原版施法作业/CD 管理），射程外下 Goto 贴近，
    /// 本节点返回 null 时落回原战斗逻辑（爆破/战斗职责不受影响）。
    /// </summary>
    public class JobGiver_MMTEliteAbility : ThinkNode_JobGiver
    {
        /// <summary>本节点驱动的技能。</summary>
        public AbilityDef ability;
        /// <summary>施法模式。</summary>
        public MMTEliteAbilityMode mode;
        /// <summary>目标扫描半径（格）。</summary>
        public float scanRadius = 25f;
        /// <summary>群体技能：半径内最少友军/伤员数才值得施放。</summary>
        public int minAllies = 3;
        /// <summary>单体治疗：目标伤势总量低于此值不值得施放（防治擦伤）。</summary>
        public float minInjurySeverity = 4f;
        /// <summary>BuffCluster：true 以自己为中心施放。</summary>
        public bool castOnSelf;
        /// <summary>BlinkToEnemy：目标距离超过此值才折跃（近距离交给正常走位）。</summary>
        public float minBlinkDistance = 8f;
        /// <summary>DetonateSelf：此半径内有玩家目标即引爆。</summary>
        public float detonateRadius = 2.5f;
        /// <summary>WallAtEnemy：力场放在目标建筑朝向自己一侧的偏移格数。</summary>
        public int wallOffset = 4;

        public override ThinkNode DeepCopy(bool resolve = true)
        {
            JobGiver_MMTEliteAbility copy = (JobGiver_MMTEliteAbility)base.DeepCopy(resolve);
            copy.ability = ability;
            copy.mode = mode;
            copy.scanRadius = scanRadius;
            copy.minAllies = minAllies;
            copy.minInjurySeverity = minInjurySeverity;
            copy.castOnSelf = castOnSelf;
            copy.minBlinkDistance = minBlinkDistance;
            copy.detonateRadius = detonateRadius;
            copy.wallOffset = wallOffset;
            return copy;
        }

        protected override Job TryGiveJob(Pawn pawn)
        {
            // 廉价守卫：技能缺失/冷却/状态异常一律放行回原逻辑（节点在 ThinkTree 根首位，必须轻）
            if (ability == null || pawn?.abilities == null || pawn.Map == null) return null;
            if (pawn.Dead || pawn.Downed || pawn.InMentalState || !pawn.Spawned) return null;
            if (pawn.Faction == null || !pawn.Faction.HostileTo(Faction.OfPlayerSilentFail)) return null;
            Ability ab = pawn.abilities.GetAbility(ability);
            if (ab == null || ab.OnCooldown || !ab.verb.Available()) return null;
            switch (mode)
            {
                case MMTEliteAbilityMode.HealAlly: return TryHealAlly(pawn, ab);
                case MMTEliteAbilityMode.HealCluster: return TryHealCluster(pawn, ab);
                case MMTEliteAbilityMode.BuffCluster: return TryBuffCluster(pawn, ab);
                case MMTEliteAbilityMode.WallAtEnemy: return TryWallAtEnemy(pawn, ab);
                case MMTEliteAbilityMode.BlinkToEnemy: return TryBlink(pawn, ab);
                case MMTEliteAbilityMode.DetonateSelf: return TryDetonate(pawn, ab);
                default: return null;
            }
        }

        // —— 医疗兵 ——

        /// <summary>单体治疗：扫描圈内伤势总量最重的同派系友军（含自己），达标才施放。</summary>
        private Job TryHealAlly(Pawn pawn, Ability ab)
        {
            Pawn best = null;
            float bestSeverity = minInjurySeverity;
            foreach (Pawn ally in AlliesInRange(pawn, scanRadius))
            {
                float severity = TreatableSeverity(ally);
                if (severity > bestSeverity)
                {
                    bestSeverity = severity;
                    best = ally;
                }
            }
            return best != null ? CastOrApproach(pawn, ab, best) : null;
        }

        /// <summary>群体治疗：以受伤友军最密集的友军为落点（含落点自身在内 ≥minAllies 个伤员）。</summary>
        private Job TryHealCluster(Pawn pawn, Ability ab)
        {
            float radius = AoERadius(ab);
            Pawn best = null;
            int bestCount = minAllies - 1;
            foreach (Pawn center in AlliesInRange(pawn, scanRadius))
            {
                int count = 0;
                foreach (Pawn ally in AlliesInRange(pawn, scanRadius))
                {
                    if (ally.Position.DistanceTo(center.Position) <= radius
                        && TreatableSeverity(ally) > 0.5f)
                        count++;
                }
                if (count > bestCount)
                {
                    bestCount = count;
                    best = center;
                }
            }
            return best != null ? CastOrApproach(pawn, ab, best) : null;
        }

        // —— 增益兵 / 盾牌兵群体护盾 ——

        /// <summary>群体增益：castOnSelf 时自身周围 ≥minAllies 个友军才放；否则选友军最密集落点。</summary>
        private Job TryBuffCluster(Pawn pawn, Ability ab)
        {
            float radius = AoERadius(ab);
            if (castOnSelf)
            {
                int around = 0;
                foreach (Pawn ally in AlliesInRange(pawn, radius))
                    if (ally != pawn) around++;
                return around >= minAllies ? ab.GetJob(pawn, pawn) : null;
            }
            Pawn best = null;
            int bestCount = minAllies - 1;
            foreach (Pawn center in AlliesInRange(pawn, scanRadius))
            {
                int count = 0;
                foreach (Pawn ally in AlliesInRange(pawn, scanRadius))
                    if (ally.Position.DistanceTo(center.Position) <= radius) count++;
                if (count > bestCount)
                {
                    bestCount = count;
                    best = center;
                }
            }
            return best != null ? CastOrApproach(pawn, ab, best) : null;
        }

        // —— 盾牌兵定点力场 ——

        /// <summary>定点力场：找最近玩家炮塔（无炮塔退化为最近玩家建筑），
        /// 在其朝向自己一侧 wallOffset 格的可站立位置施放，为攻坚队友挡子弹。</summary>
        private Job TryWallAtEnemy(Pawn pawn, Ability ab)
        {
            Building turret = null;
            Building building = null;
            float bestTurret = 40f;
            float bestBuilding = scanRadius;
            foreach (Building b in pawn.Map.listerBuildings.allBuildingsColonist)
            {
                float d = b.Position.DistanceTo(pawn.Position);
                if (b is Building_Turret && d < bestTurret)
                {
                    bestTurret = d;
                    turret = b;
                }
                if (d < bestBuilding)
                {
                    bestBuilding = d;
                    building = b;
                }
            }
            Thing anchor = turret ?? (Thing)building;
            if (anchor == null) return null;
            // 从锚点朝自己方向偏移 wallOffset 格；超出技能射程直接放弃（等贴近后下轮再评）
            IntVec3 dir = pawn.Position - anchor.Position;
            int len = Mathf.Max(1, Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z)));
            IntVec3 cell = anchor.Position + new IntVec3(
                Mathf.Clamp(dir.x * wallOffset / len, -wallOffset, wallOffset), 0,
                Mathf.Clamp(dir.z * wallOffset / len, -wallOffset, wallOffset));
            if (!cell.InBounds(pawn.Map) || !cell.Standable(pawn.Map)) cell = anchor.Position;
            float dist = pawn.Position.DistanceTo(cell);
            if (dist > ab.verb.EffectiveRange) return null;
            LocalTargetInfo target = cell;
            return ab.verb.CanHitTarget(target) ? ab.GetJob(target, target) : null;
        }

        // —— 自爆兵 ——

        /// <summary>折跃突进：攻击目标（优先玩家炮塔/建筑，退化为玩家 pawn）距离
        /// > minBlinkDistance 且在技能射程内时，折跃到目标身边（落点在引爆半径内）。</summary>
        private Job TryBlink(Pawn pawn, Ability ab)
        {
            Thing target = FindBlastTarget(pawn, scanRadius * 2f);
            if (target == null) return null;
            float dist = pawn.Position.DistanceTo(target.Position);
            if (dist <= minBlinkDistance || dist > ab.verb.EffectiveRange) return null;
            // 落点：目标周边最近可站立格（贴脸进入引爆半径）
            IntVec3 cell = target.Position;
            if (!cell.Standable(pawn.Map)
                && !CellFinder.TryFindRandomCellNear(cell, pawn.Map, 3,
                    c => c.Standable(pawn.Map), out cell))
                return null;
            LocalTargetInfo dest = cell;
            return ab.verb.CanHitTarget(dest) ? ab.GetJob(dest, dest) : null;
        }

        /// <summary>近身引爆：detonateRadius 内有玩家 pawn/建筑即对自身施放（技能 comp 生成计时引爆物）。</summary>
        private Job TryDetonate(Pawn pawn, Ability ab)
        {
            return FindBlastTarget(pawn, detonateRadius) != null ? ab.GetJob(pawn, pawn) : null;
        }

        // —— 共用工具 ——

        /// <summary>引爆/突进目标：优先最近玩家建筑，无则最近玩家 pawn。</summary>
        private Thing FindBlastTarget(Pawn pawn, float radius)
        {
            Building building = null;
            float bestBuilding = radius;
            foreach (Building b in pawn.Map.listerBuildings.allBuildingsColonist)
            {
                float d = b.Position.DistanceTo(pawn.Position);
                if (d < bestBuilding)
                {
                    bestBuilding = d;
                    building = b;
                }
            }
            if (building != null) return building;
            Pawn victim = null;
            float best = radius;
            foreach (Pawn p in pawn.Map.mapPawns.AllPawnsSpawned)
            {
                if (p.Dead || p.Faction != Faction.OfPlayerSilentFail) continue;
                float d = p.Position.DistanceTo(pawn.Position);
                if (d < best)
                {
                    best = d;
                    victim = p;
                }
            }
            return victim;
        }

        /// <summary>射程内直接施放；射程外下 Goto 贴近目标（JobDriver_Goto 走 OnCell，
        /// 目标格被占时找邻近可站立格；短过期重评估）。</summary>
        private Job CastOrApproach(Pawn pawn, Ability ab, Pawn target)
        {
            if (ab.verb.CanHitTarget(target))
                return ab.GetJob(target, target);
            IntVec3 cell = target.Position;
            if (!cell.Standable(pawn.Map)
                && !CellFinder.TryFindRandomCellNear(cell, pawn.Map, 4,
                    c => c.Standable(pawn.Map), out cell))
                return null;
            Job job = JobMaker.MakeJob(JobDefOf.Goto, cell);
            job.expiryInterval = 120;
            job.checkOverrideOnExpire = true;
            job.locomotionUrgency = LocomotionUrgency.Jog;
            return job;
        }

        /// <summary>技能 AoE 半径（CompProperties_MMTAoETargetBase.radius；无 comp 兜底 5）。</summary>
        private static float AoERadius(Ability ab)
        {
            foreach (AbilityComp comp in ab.comps)
                if (comp.props is CompProperties_MMTAoETargetBase aoe)
                    return aoe.radius;
            return 5f;
        }

        /// <summary>扫描圈内同派系存活友军（含自己）。</summary>
        private IEnumerable<Pawn> AlliesInRange(Pawn pawn, float radius)
        {
            foreach (Pawn p in pawn.Map.mapPawns.AllPawnsSpawned)
            {
                if (p.Dead || p.Downed || p.Faction != pawn.Faction) continue;
                if (p.Position.DistanceTo(pawn.Position) <= radius)
                    yield return p;
            }
        }

        /// <summary>可治疗伤势总量（非永久伤口 severity 合计）。</summary>
        private static float TreatableSeverity(Pawn pawn)
        {
            float sum = 0f;
            foreach (Hediff h in pawn.health.hediffSet.hediffs)
                if (h is Hediff_Injury injury && !injury.IsPermanent() && injury.Severity > 0f)
                    sum += injury.Severity;
            return sum;
        }
    }
}
