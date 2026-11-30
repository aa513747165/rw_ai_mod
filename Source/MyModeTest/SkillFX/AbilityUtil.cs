using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MyModeTest
{
    // 技能目标筛选/Hediff 施加共用工具（原 ROM 职业体系技能效果文件的尾部工具，
    // 职业逻辑移除后由 SkillFX 框架继续使用：光环脉冲、增益/减益特效施放）。

    public static class MMTAbilityUtil
    {
        /// <summary>半径内按阵营筛选 pawn（targetFriendly=true 取同派系，false 取敌对）；caster 只需提供派系与敌对关系，可为建筑。</summary>
        public static IEnumerable<Pawn> PawnsInRadius(IntVec3 center, Map map, float radius, Thing caster, bool targetFriendly, bool includeSelf)
        {
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(center, map, radius, true))
            {
                if (!(thing is Pawn p) || p.Dead || (!includeSelf && p == caster))
                {
                    continue;
                }
                if (targetFriendly)
                {
                    if (p.Faction == caster.Faction || (p.Faction == null && p.RaceProps.Animal && caster.Faction != null && p.HostFaction == null))
                    {
                        yield return p;
                    }
                }
                else if (p.Faction != null && p.Faction != caster.Faction && p.HostileTo(caster))
                {
                    yield return p;
                }
            }
        }

        /// <summary>施加 Hediff；已存在则续期（重置 Disappears 计时）并恢复初始严重度。</summary>
        public static Hediff ApplyOrRefreshHediff(Pawn pawn, HediffDef def)
        {
            Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (hediff == null)
            {
                hediff = pawn.health.AddHediff(def);
            }
            else
            {
                hediff.Severity = def.initialSeverity > 0f ? def.initialSeverity : hediff.Severity;
                if (hediff is HediffWithComps hwc)
                {
                    HediffComp_Disappears dis = hwc.TryGetComp<HediffComp_Disappears>();
                    if (dis != null)
                    {
                        dis.ticksToDisappear = dis.disappearsAfterTicks;
                    }
                }
            }
            return hediff;
        }
    }
}
