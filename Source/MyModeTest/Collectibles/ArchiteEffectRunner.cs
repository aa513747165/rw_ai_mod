using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 超凡收藏统一效果执行器：所有数值/组合/随机池来自 XML 的 ArchiteEffectSpec，
    /// 执行成功才扣共享充能池次数；需选队友/装备的菜单效果在玩家点选确认后才扣次数。
    /// </summary>
    public static class ArchiteEffectRunner
    {
        private static readonly DamageDef FallbackEmpDef = DamageDefOf.EMP;

        public static void RunAction(Pawn user, ArchiteActionEntry action, IArchiteChargePool pool)
        {
            if (user == null || action?.effect == null)
                return;
            if (user.Dead)
                return;
            int cost = Mathf.Max(1, action.cost);
            if (pool != null && !pool.CanAfford(cost))
            {
                Messages.Message("超凡次数不足（需要 " + cost + " 次），请等待回充或使用材料充能。", user, MessageTypeDefOf.NeutralEvent, false);
                return;
            }

            ArchiteEffectSpec spec = action.effect;
            switch (spec.kind)
            {
                case ArchiteEffectKind.TeleportToTeammate:
                    ArchiteTeleportUtility.OpenTeammateMenu(user, action.label, null, target =>
                    {
                        if (pool != null && !pool.CanAfford(cost)) return;
                        bool ok = ExecuteTeleportToTeammate(user, target);
                        if (ok && pool != null) pool.TryConsume(cost);
                        pool?.FlushPendingDestroy();
                    }, allowSelf: false);
                    return;

                case ArchiteEffectKind.SummonTeammate:
                    ArchiteTeleportUtility.OpenTeammateMenu(user, action.label, p => p != user, target =>
                    {
                        if (pool != null && !pool.CanAfford(cost)) return;
                        bool ok = ExecuteSummonTeammate(user, target);
                        if (ok && pool != null) pool.TryConsume(cost);
                        pool?.FlushPendingDestroy();
                    }, allowSelf: false);
                    return;

                case ArchiteEffectKind.UpgradeEquipment:
                    OpenEquipmentMenu(user, spec, cost, pool);
                    return;
            }

            bool done = ExecuteEffect(spec, user, null);
            if (done && pool != null)
                pool.TryConsume(cost);
            pool?.FlushPendingDestroy();
        }

        public static bool ExecuteEffect(ArchiteEffectSpec spec, Pawn user, Pawn chosenTarget)
        {
            if (spec == null || user == null)
                return false;
            switch (spec.kind)
            {
                case ArchiteEffectKind.Combo:
                    return ExecuteCombo(spec, user);
                case ArchiteEffectKind.RandomPool:
                    return ExecuteRandomPool(spec, user);
                case ArchiteEffectKind.RefillNeeds:
                    return ExecuteRefillNeeds(spec, user);
                case ArchiteEffectKind.CleanseMood:
                    return ExecuteCleanseMood(spec, user);
                case ArchiteEffectKind.GrantInspiration:
                    return ExecuteGrantInspiration(spec, user);
                case ArchiteEffectKind.TeleportHome:
                    return ExecuteTeleportHome(spec, user);
                case ArchiteEffectKind.TeleportInjuredHome:
                    return ExecuteTeleportInjuredHome(user);
                case ArchiteEffectKind.TeleportToTeammate:
                    return ExecuteTeleportToTeammate(user, chosenTarget);
                case ArchiteEffectKind.SummonTeammate:
                    return ExecuteSummonTeammate(user, chosenTarget);
                case ArchiteEffectKind.BlinkRandom:
                    return ExecuteBlinkRandom(spec, user);
                case ArchiteEffectKind.HealPulse:
                    return ExecuteHealPulse(spec, user);
                case ArchiteEffectKind.BuffAround:
                    return ExecuteBuffAround(spec, user);
                case ArchiteEffectKind.RepairBuildings:
                    return ExecuteRepairBuildings(spec, user);
                case ArchiteEffectKind.GrowCrops:
                    return ExecuteGrowCrops(spec, user);
                case ArchiteEffectKind.WeatherControl:
                    return ExecuteWeatherControl(spec, user);
                case ArchiteEffectKind.CrowdControl:
                    return ExecuteCrowdControl(spec, user);
                case ArchiteEffectKind.EmpPulse:
                    return ExecuteEmpPulse(spec, user);
                case ArchiteEffectKind.MagnetPull:
                    return ExecuteMagnetPull(spec, user);
                case ArchiteEffectKind.TransmuteNearby:
                    return ExecuteTransmuteNearby(spec, user);
                case ArchiteEffectKind.GrantProgressXp:
                    return ExecuteGrantXp(spec, user);
                case ArchiteEffectKind.DropLoot:
                    return ExecuteDropLoot(spec, user);
                case ArchiteEffectKind.StunSelf:
                    user.stances?.stunner?.StunFor(Mathf.Max(1, spec.intParam > 0 ? spec.intParam : 180), user, true, true, false);
                    if (spec.thoughtDef != null)
                        user.needs?.mood?.thoughts?.memories?.TryGainMemoryFast(spec.thoughtDef);
                    return true;
                case ArchiteEffectKind.OrbitalStrike:
                    return ExecuteOrbitalStrike(spec, user);
                case ArchiteEffectKind.OpenStarVault:
                    return ExecuteOpenStarVault(spec, user);
            }
            return false;
        }

        private static List<Pawn> GetTargets(ArchiteEffectSpec spec, Pawn user)
        {
            if (spec.radius == 0f || user == null)
                return user != null ? new List<Pawn> { user } : new List<Pawn>();
            if (user.Map == null)
                return new List<Pawn> { user };
            if (spec.radius < 0f)
            {
                List<Pawn> all = new List<Pawn>();
                foreach (Pawn p in user.Map.mapPawns.FreeColonistsSpawned)
                    if (p != null && !p.Dead)
                        all.Add(p);
                if (!all.Contains(user) && !user.Dead)
                    all.Add(user);
                return all;
            }
            return ArchiteTeleportUtility.NearbyFriendlies(user, spec.radius, 0, includeSelf: true);
        }

        private static bool ExecuteCombo(ArchiteEffectSpec spec, Pawn user)
        {
            if (spec.children == null || spec.children.Count == 0)
                return false;
            bool any = false;
            foreach (ArchiteEffectSpec child in spec.children)
            {
                if (child != null && ExecuteEffect(child, user, null))
                    any = true;
            }
            return any;
        }

        private static bool ExecuteRandomPool(ArchiteEffectSpec spec, Pawn user)
        {
            if (spec.children == null || spec.children.Count == 0)
                return false;
            int draws = Mathf.Max(1, spec.intParam > 0 ? spec.intParam : 1);
            bool any = false;
            for (int d = 0; d < draws; d++)
            {
                float total = 0f;
                foreach (ArchiteEffectSpec c in spec.children)
                    if (c != null)
                        total += Mathf.Max(0.01f, c.weight > 0f ? c.weight : 1f);
                float roll = Rand.Value * total;
                ArchiteEffectSpec picked = null;
                foreach (ArchiteEffectSpec c in spec.children)
                {
                    if (c == null) continue;
                    roll -= Mathf.Max(0.01f, c.weight > 0f ? c.weight : 1f);
                    if (roll <= 0f)
                    {
                        picked = c;
                        break;
                    }
                }
                picked ??= spec.children[spec.children.Count - 1];
                if (ExecuteEffect(picked, user, null))
                    any = true;
            }
            return any;
        }

        private static bool ExecuteRefillNeeds(ArchiteEffectSpec spec, Pawn user)
        {
            List<Pawn> targets = GetTargets(spec, user);
            foreach (Pawn p in targets)
            {
                if (p == null || p.Dead || p.needs == null)
                    continue;
                if ((spec.mask & 1) != 0)
                {
                    if (p.needs.food != null)
                        p.needs.food.CurLevel = p.needs.food.MaxLevel;
                    RemoveHediffByName(p, "Malnutrition");
                    RemoveHediffByName(p, "FoodPoisoning");
                }
                if ((spec.mask & 2) != 0 && p.needs.rest != null)
                    p.needs.rest.CurLevel = p.needs.rest.MaxLevel;
                if ((spec.mask & 4) != 0 && p.needs.joy != null)
                    p.needs.joy.CurLevel = p.needs.joy.MaxLevel;
                if (spec.thoughtDef != null && p.needs.mood != null)
                    p.needs.mood.thoughts?.memories?.TryGainMemoryFast(spec.thoughtDef);
            }
            return targets.Count > 0;
        }

        private static bool ExecuteCleanseMood(ArchiteEffectSpec spec, Pawn user)
        {
            List<Pawn> targets = GetTargets(spec, user);
            foreach (Pawn p in targets)
            {
                if (p?.needs?.mood == null)
                    continue;
                MemoryThoughtHandler mem = p.needs.mood.thoughts?.memories;
                if (mem != null)
                {
                    List<Thought_Memory> negative = new List<Thought_Memory>();
                    foreach (Thought_Memory m in mem.Memories)
                    {
                        if (m != null && m.CurStage != null && m.CurStage.baseMoodEffect < 0f)
                            negative.Add(m);
                    }
                    int maxRemove = spec.intParam > 0 ? Mathf.Min(spec.intParam, negative.Count) : negative.Count;
                    for (int i = 0; i < maxRemove; i++)
                        mem.RemoveMemory(negative[i]);
                }
                if (spec.thoughtDef != null && p.needs.mood != null)
                    p.needs.mood.thoughts?.memories?.TryGainMemoryFast(spec.thoughtDef);
            }
            return targets.Count > 0;
        }

        private static bool ExecuteGrantInspiration(ArchiteEffectSpec spec, Pawn user)
        {
            List<Pawn> targets = GetTargets(spec, user);
            bool any = false;
            foreach (Pawn p in targets)
            {
                InspirationHandler handler = p?.mindState?.inspirationHandler;
                if (handler == null)
                    continue;
                InspirationDef def = handler.GetRandomAvailableInspirationDef();
                if (def != null && handler.TryStartInspiration(def, "超凡灵感灌注", true))
                {
                    any = true;
                }
                else if (spec.thoughtDef != null)
                {
                    p.needs?.mood?.thoughts?.memories?.TryGainMemoryFast(spec.thoughtDef);
                    any = true;
                }
            }
            return any || targets.Count > 0;
        }

        private static bool ExecuteTeleportHome(ArchiteEffectSpec spec, Pawn user)
        {
            List<Pawn> group = spec.radius > 0f
                ? GetTargets(spec, user)
                : new List<Pawn> { user };
            bool ok = ArchiteTeleportUtility.TeleportHome(group, user.Map);
            if (!ok)
                Messages.Message("当前已在主基地（或无可用主基地），无需归乡跃迁。", user, MessageTypeDefOf.NeutralEvent, false);
            return ok;
        }

        private static bool ExecuteTeleportInjuredHome(Pawn user)
        {
            if (user.Map == null)
                return false;
            Map home = ArchiteTeleportUtility.FindHomeMap(user.Map);
            if (home == null)
                return false;
            List<Pawn> injured = new List<Pawn>();
            foreach (Pawn p in user.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p == null || p.Dead || p.Map != user.Map)
                    continue;
                if (p.Downed || (p.health.summaryHealth != null && p.health.summaryHealth.SummaryHealthPercent < 0.5f))
                    injured.Add(p);
            }
            if (injured.Count == 0)
            {
                Messages.Message("当前地图没有需要庇护的倒地或重伤队友。", user, MessageTypeDefOf.NeutralEvent, false);
                return false;
            }
            ArchiteTeleportUtility.TeleportPawns(injured, home, home.Center);
            Messages.Message($"迁徙圣钟响起：{injured.Count} 名重伤/倒地队友已被传回主基地救治！", user, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        private static bool ExecuteTeleportToTeammate(Pawn user, Pawn target)
        {
            if (user == null || target == null || target.Dead || target == user)
                return false;
            Map targetMap = target.Map;
            if (targetMap != null)
            {
                ArchiteTeleportUtility.TeleportPawns(new List<Pawn> { user }, targetMap, target.Position);
                Messages.Message(user.LabelShort + " 跃迁到了 " + target.LabelShort + " 身边。", user, MessageTypeDefOf.PositiveEvent, false);
                return true;
            }
            Caravan caravan = target.GetCaravan();
            if (caravan != null)
            {
                Caravan userCaravan = user.GetCaravan();
                userCaravan?.RemovePawn(user);
                caravan.AddPawn(user, false);
                Messages.Message(user.LabelShort + " 跃迁加入了 " + target.LabelShort + " 所在的商队。", MessageTypeDefOf.PositiveEvent, false);
                return true;
            }
            return false;
        }

        private static bool ExecuteSummonTeammate(Pawn user, Pawn target)
        {
            if (user == null || target == null || target.Dead || target == user)
                return false;
            if (user.Spawned && user.Map != null)
            {
                ArchiteTeleportUtility.TeleportPawns(new List<Pawn> { target }, user.Map, user.Position);
                Messages.Message(target.LabelShort + " 响应羁绊跃迁，来到了 " + user.LabelShort + " 身边。", user, MessageTypeDefOf.PositiveEvent, false);
                return true;
            }
            Caravan caravan = user.GetCaravan();
            if (caravan != null)
            {
                target.GetCaravan()?.RemovePawn(target);
                caravan.AddPawn(target, false);
                Messages.Message(target.LabelShort + " 跃迁加入了你的商队。", MessageTypeDefOf.PositiveEvent, false);
                return true;
            }
            return false;
        }

        private static bool ExecuteBlinkRandom(ArchiteEffectSpec spec, Pawn user)
        {
            if (!user.Spawned || user.Map == null)
                return false;
            float radius = spec.radius > 0f ? spec.radius : 10f;
            List<IntVec3> candidates = new List<IntVec3>();
            foreach (IntVec3 c in GenRadial.RadialCellsAround(user.Position, radius, true))
            {
                if (!c.InBounds(user.Map) || !c.Standable(user.Map))
                    continue;
                if (c.DistanceTo(user.Position) < 4f)
                    continue;
                candidates.Add(c);
            }
            if (candidates.Count == 0)
                return false;
            IntVec3 dest = candidates[Rand.Range(0, candidates.Count)];
            List<Pawn> group = new List<Pawn> { user };
            if (spec.intParam > 0)
                group = ArchiteTeleportUtility.NearbyFriendlies(user, spec.intParam, spec.intParam2 > 0 ? spec.intParam2 + 1 : 6, includeSelf: true);
            ArchiteTeleportUtility.TeleportPawns(group, user.Map, dest);
            return true;
        }

        private static void RemoveHediffByName(Pawn p, string defName)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(defName);
            if (def == null || p?.health == null)
                return;
            List<Hediff> found = new List<Hediff>();
            foreach (Hediff h in p.health.hediffSet.hediffs)
                if (h.def == def)
                    found.Add(h);
            foreach (Hediff h in found)
                p.health.RemoveHediff(h);
        }

        public static void ApplyBuff(Pawn p, HediffDef buffDef, int durationTicks)
        {
            if (p?.health == null || buffDef == null)
                return;
            Hediff existing = p.health.hediffSet.GetFirstHediffOfDef(buffDef);
            if (existing != null)
                p.health.RemoveHediff(existing);
            Hediff h = HediffMaker.MakeHediff(buffDef, p, null);
            h.sourceDef = p.def;
            HediffComp_MMTDuration dur = h.TryGetComp<HediffComp_MMTDuration>();
            if (dur != null)
                dur.SetDuration(durationTicks > 0 ? durationTicks : 3600);
            p.health.AddHediff(h);
        }

        private static bool ExecuteHealPulse(ArchiteEffectSpec spec, Pawn user)
        {
            float healFraction = Mathf.Clamp(spec.floatParam > 0f ? spec.floatParam : 0.5f, 0.05f, 1f);
            List<Pawn> targets = GetTargets(spec, user);
            foreach (Pawn p in targets)
            {
                if (p?.health == null || p.Dead)
                    continue;
                Hediff blood = p.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss);
                if (blood != null)
                {
                    blood.Severity = Mathf.Max(0f, blood.Severity * (1f - healFraction));
                    if (blood.Severity < 0.01f)
                        p.health.RemoveHediff(blood);
                }
                List<Hediff> snapshot = new List<Hediff>(p.health.hediffSet.hediffs);
                foreach (Hediff h in snapshot)
                {
                    if (h is Hediff_Injury injury && !(h is Hediff_Implant))
                    {
                        injury.Severity = Mathf.Max(0f, injury.Severity * (1f - healFraction));
                    }
                }
                if (spec.mask == 1)
                    RemoveHediffByName(p, "FoodPoisoning");
                if (spec.hediffDef != null)
                    ApplyBuff(p, spec.hediffDef, spec.intParam2 > 0 ? spec.intParam2 : 3600);
            }
            return targets.Count > 0;
        }

        private static bool ExecuteBuffAround(ArchiteEffectSpec spec, Pawn user)
        {
            if (spec.hediffDef == null)
                return false;
            List<Pawn> targets = GetTargets(spec, user);
            foreach (Pawn p in targets)
                ApplyBuff(p, spec.hediffDef, spec.intParam > 0 ? spec.intParam : 3600);
            return targets.Count > 0;
        }

        private static bool ExecuteRepairBuildings(ArchiteEffectSpec spec, Pawn user)
        {
            if (user.Map == null)
                return false;
            int repaired = 0;
            foreach (Building b in user.Map.listerBuildings.allBuildingsColonist)
            {
                if (b == null || b.Destroyed || b.HitPoints >= b.MaxHitPoints)
                    continue;
                if (spec.radius > 0f && user.Spawned && b.Position.DistanceTo(user.Position) > spec.radius)
                    continue;
                b.HitPoints = b.MaxHitPoints;
                repaired++;
            }
            List<ThingWithComps> gear = GetOwnedGear(user, includeInventory: true);
            foreach (ThingWithComps g in gear)
            {
                if (g.HitPoints < g.MaxHitPoints)
                {
                    g.HitPoints = g.MaxHitPoints;
                    repaired++;
                }
            }
            Messages.Message($"纳米重构完成：修复了 {repaired} 处建筑/装备损伤。", user, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        private static bool ExecuteGrowCrops(ArchiteEffectSpec spec, Pawn user)
        {
            if (user.Map == null)
                return false;
            int count = 0;
            List<Thing> all = new List<Thing>(user.Map.listerThings.AllThings);
            foreach (Thing t in all)
            {
                if (t is Plant plant)
                {
                    if (spec.radius > 0f && user.Spawned && plant.Position.DistanceTo(user.Position) > spec.radius)
                        continue;
                    if (plant.Growth < 1f)
                    {
                        plant.Growth = 1f;
                        count++;
                    }
                }
            }
            Messages.Message(count > 0 ? $"万物生长：催熟了 {count} 株作物，可直接收获！" : "周围暂无可催熟的作物。",
                user, count > 0 ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.NeutralEvent, false);
            return count > 0;
        }

        private static bool ExecuteWeatherControl(ArchiteEffectSpec spec, Pawn user)
        {
            if (user.Map == null)
                return false;
            int dispelled = 0;
            if (spec.gameConditions != null && spec.gameConditions.Count > 0)
            {
                List<GameCondition> active = new List<GameCondition>(user.Map.gameConditionManager.ActiveConditions);
                foreach (GameCondition c in active)
                {
                    if (c != null && spec.gameConditions.Contains(c.def))
                    {
                        c.End();
                        dispelled++;
                    }
                }
            }
            if (spec.weatherDef != null)
                user.Map.weatherManager.TransitionTo(spec.weatherDef);
            Messages.Message(dispelled > 0 ? "生态穹顶启动：恶劣天气已驱散，天象已改变。" : "生态穹顶启动：天象已切换。",
                user, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        private static bool ExecuteCrowdControl(ArchiteEffectSpec spec, Pawn user)
        {
            if (user.Map == null || !user.Spawned)
                return false;
            float radius = spec.radius > 0f ? spec.radius : 10f;
            float berserkChance = Mathf.Clamp01(spec.floatParam);
            int stunTicks = spec.intParam > 0 ? spec.intParam : 240;
            int bossStun = spec.intParam2 > 0 ? spec.intParam2 : 90;
            int affected = 0;
            List<Pawn> snapshot = new List<Pawn>(user.Map.mapPawns.AllPawnsSpawned);
            foreach (Pawn p in snapshot)
            {
                if (p == null || p.Dead || !p.Spawned || p.Faction == null || !p.Faction.HostileTo(Faction.OfPlayer))
                    continue;
                if (p.Position.DistanceTo(user.Position) > radius)
                    continue;
                if (EliteAffixUtil.BossRankOf(p) >= 0)
                {
                    p.stances?.stunner?.StunFor(bossStun, user, true, true, false);
                }
                else if (Rand.Value < berserkChance)
                {
                    p.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Berserk, "超凡支配脉冲", true);
                }
                else
                {
                    p.stances?.stunner?.StunFor(stunTicks, user, true, true, false);
                }
                affected++;
            }
            if (affected == 0)
            {
                Messages.Message("周围没有可影响的敌方目标。", user, MessageTypeDefOf.NeutralEvent, false);
                return false;
            }
            Messages.Message($"支配脉冲席卷战场：{affected} 名敌人陷入混乱/眩晕！", user, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        private static bool ExecuteEmpPulse(ArchiteEffectSpec spec, Pawn user)
        {
            if (user.Map == null || !user.Spawned)
                return false;
            float radius = spec.radius > 0f ? spec.radius : 10f;
            DamageDef def = spec.damageDef ?? FallbackEmpDef ?? DefDatabase<DamageDef>.GetNamedSilentFail("EMP");
            GenExplosion.DoExplosion(user.Position, user.Map, radius, def, user,
                damAmount: spec.intParam > 0 ? spec.intParam : 1200,
                armorPenetration: 2f,
                explosionSound: DefDatabase<SoundDef>.GetNamedSilentFail("Explosion_EMP"),
                chanceToStartFire: 0f,
                damageFalloff: true);
            int stunTicks = spec.intParam2 > 0 ? spec.intParam2 : 240;
            foreach (Pawn p in user.Map.mapPawns.AllPawnsSpawned)
            {
                if (p == null || p.Dead || p == user || p.Faction == Faction.OfPlayer || p.RaceProps?.IsMechanoid != true)
                    continue;
                if (p.Position.DistanceTo(user.Position) <= radius)
                    p.stances?.stunner?.StunFor(stunTicks, user, true, true, false);
            }
            return true;
        }

        private static bool ExecuteMagnetPull(ArchiteEffectSpec spec, Pawn user)
        {
            if (user.Map == null || !user.Spawned)
                return false;
            float radius = spec.radius > 0f ? spec.radius : 20f;
            List<Thing> items = new List<Thing>(user.Map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver));
            int pulled = 0;
            foreach (Thing t in items)
            {
                if (t == null || !t.Spawned || t is Pawn || t.Destroyed || t.def.category != ThingCategory.Item)
                    continue;
                if (t.Position.DistanceTo(user.Position) > radius)
                    continue;
                if (t.Position.DistanceTo(user.Position) < 1.5f)
                    continue;
                t.DeSpawn(DestroyMode.Vanish);
                GenPlace.TryPlaceThing(t, user.Position, user.Map, ThingPlaceMode.Near);
                pulled++;
            }
            Messages.Message(pulled > 0 ? $"磁力收纳完成：聚拢了 {pulled} 堆物品。" : "周围没有可牵引的散落物品。",
                user, pulled > 0 ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.NeutralEvent, false);
            return pulled > 0;
        }

        private static bool ExecuteTransmuteNearby(ArchiteEffectSpec spec, Pawn user)
        {
            if (spec.thingDef == null || spec.itemEntries == null || spec.itemEntries.Count == 0)
                return false;
            int costPerRoll = Mathf.Max(1, spec.intParam);
            float radius = spec.radius > 0f ? spec.radius : 8f;
            Dictionary<Thing, int> sourceStacks = new Dictionary<Thing, int>();
            if (user.inventory?.innerContainer != null)
            {
                foreach (Thing t in user.inventory.innerContainer)
                    if (t != null && t.def == spec.thingDef)
                        sourceStacks[t] = t.stackCount;
            }
            if (user.Spawned && user.Map != null)
            {
                foreach (Thing t in user.Map.listerThings.ThingsOfDef(spec.thingDef))
                    if (t != null && t.Spawned && t.Position.DistanceTo(user.Position) <= radius)
                        sourceStacks[t] = t.stackCount;
            }
            int totalSource = 0;
            foreach (int c in sourceStacks.Values) totalSource += c;
            int rolls = Mathf.Min(16, totalSource / costPerRoll);
            if (rolls <= 0)
            {
                Messages.Message($"点石成金失败：需要至少 {costPerRoll} 个 {spec.thingDef.label}（背包或周围地面）。", user, MessageTypeDefOf.NeutralEvent, false);
                return false;
            }

            int toConsume = rolls * costPerRoll;
            foreach (KeyValuePair<Thing, int> kv in sourceStacks)
            {
                if (toConsume <= 0) break;
                int take = Mathf.Min(toConsume, kv.Value);
                Thing piece = kv.Key.SplitOff(take);
                piece?.Destroy(DestroyMode.Vanish);
                toConsume -= take;
            }

            List<Thing> produced = new List<Thing>();
            for (int r = 0; r < rolls; r++)
            {
                ArchiteItemCountEntry entry = spec.itemEntries[Rand.Range(0, spec.itemEntries.Count)];
                if (entry?.thingDef == null) continue;
                Thing outThing = ThingMaker.MakeThing(entry.thingDef);
                outThing.stackCount = Rand.RangeInclusive(Mathf.Max(1, entry.min), Mathf.Max(1, entry.max));
                produced.Add(outThing);
            }
            PlaceOrPocket(produced, user, pocketPreferred: true);
            Messages.Message($"点石成金完成：消耗 {rolls * costPerRoll} 个 {spec.thingDef.label}，炼成了 {produced.Count} 堆贵重材料！", user, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        private static bool ExecuteGrantXp(ArchiteEffectSpec spec, Pawn user)
        {
            List<Pawn> targets = GetTargets(spec, user);
            int xp = spec.intParam > 0 ? spec.intParam : 5000;
            foreach (Pawn p in targets)
                CompPawnProgress.Get(p)?.AddXp(xp, showMote: true);
            return targets.Count > 0;
        }

        private static void PlaceOrPocket(List<Thing> drops, Pawn user, bool pocketPreferred)
        {
            if (drops == null || drops.Count == 0 || user == null)
                return;
            if (pocketPreferred && user.inventory?.innerContainer != null)
            {
                List<Thing> remaining = new List<Thing>();
                foreach (Thing d in drops)
                {
                    if (d == null) continue;
                    if (user.inventory.innerContainer.TryAdd(d))
                        continue;
                    // TryAdd 可能只放入部分堆叠，检查剩余数量
                    if (d.stackCount <= 0 || d.Destroyed)
                        continue;
                    remaining.Add(d);
                }
                drops = remaining;
            }
            Map map = user.Map ?? Find.AnyPlayerHomeMap;
            if (map == null)
            {
                foreach (Thing d in drops)
                    d?.Destroy(DestroyMode.Vanish);
                return;
            }
            IntVec3 center = user.Spawned && user.Map == map ? user.Position : map.Center;
            DropPodUtility.DropThingsNear(center, map, drops, 5, false, false, false);
        }

        private static bool ExecuteDropLoot(ArchiteEffectSpec spec, Pawn user)
        {
            List<Thing> drops = new List<Thing>();
            if (spec.itemEntries != null)
            {
                foreach (ArchiteItemCountEntry entry in spec.itemEntries)
                {
                    if (entry?.thingDef == null || !Rand.Chance(entry.chance > 0f ? entry.chance : 1f))
                        continue;
                    Thing t = ThingMaker.MakeThing(entry.thingDef);
                    t.stackCount = Rand.RangeInclusive(Mathf.Max(1, entry.min), Mathf.Max(1, entry.max));
                    drops.Add(t);
                }
            }
            int gearCount = Mathf.Max(0, spec.intParam);
            for (int i = 0; i < gearCount; i++)
            {
                ThingWithComps gear = DungeonGearGen.Generate(DungeonGearKind.Any, 5,
                    QualityCategory.Masterwork, QualityCategory.Legendary);
                if (gear != null)
                {
                    LootRoll.RollPlayerReward(gear, spec.intParam2 > 0 ? spec.intParam2 : 4);
                    gear.HitPoints = gear.MaxHitPoints;
                    drops.Add(gear);
                }
            }
            if (drops.Count == 0)
                return false;
            PlaceOrPocket(drops, user, pocketPreferred: false);
            return true;
        }

        private static bool ExecuteOrbitalStrike(ArchiteEffectSpec spec, Pawn user)
        {
            if (user.Map == null || !user.Spawned)
                return false;
            float minDist = Mathf.Max(4f, spec.floatParam > 0f ? spec.floatParam : 8f);
            int strikes = spec.intParam > 0 ? spec.intParam : 3;
            float blastRadius = spec.radius > 0f ? spec.radius : 5f;
            int damAmount = spec.intParam2 > 0 ? spec.intParam2 : 45;
            DamageDef damDef = spec.damageDef ?? DefDatabase<DamageDef>.GetNamedSilentFail("Bomb");
            List<Pawn> enemies = new List<Pawn>();
            foreach (Pawn p in user.Map.mapPawns.AllPawnsSpawned)
            {
                if (p == null || p.Dead || p.Faction == null || !p.Faction.HostileTo(Faction.OfPlayer))
                    continue;
                if (p.Position.DistanceTo(user.Position) >= minDist)
                    enemies.Add(p);
            }
            if (enemies.Count == 0)
            {
                Messages.Message("轨道打击未发现足够距离的敌方目标（为安全起见拒绝在自己脚下开火）。", user, MessageTypeDefOf.NeutralEvent, false);
                return false;
            }
            for (int i = 0; i < strikes; i++)
            {
                Pawn target = enemies[Rand.Range(0, enemies.Count)];
                IntVec3 cell = target.Spawned ? target.Position : user.Position;
                GenExplosion.DoExplosion(cell, user.Map, blastRadius, damDef, user,
                    damAmount: damAmount,
                    armorPenetration: 1.2f,
                    explosionSound: DefDatabase<SoundDef>.GetNamedSilentFail("Explosion_Bomb"),
                    chanceToStartFire: 0.4f,
                    damageFalloff: true);
            }
            return true;
        }

        private static bool ExecuteOpenStarVault(ArchiteEffectSpec spec, Pawn user)
        {
            Map reference = user.Map ?? Find.AnyPlayerHomeMap;
            if (reference == null)
                return false;
            SitePartDef partDef = DefDatabase<SitePartDef>.GetNamedSilentFail(
                string.IsNullOrEmpty(spec.stringParam) ? "MMT_SitePart_RelicSanctum" : spec.stringParam);
            if (partDef == null)
            {
                Log.Warning("[MMT] 远古星盘找不到据点 SitePartDef");
                return false;
            }
            int tier = spec.intParam > 0 ? spec.intParam : 5;
            float threatFactor = spec.floatParam > 0f ? spec.floatParam : 2.2f;
            Site site = DungeonSiteGen.GenerateDungeonSite(reference, partDef, tier, threatFactor, "远古星盘秘宝库");
            if (site == null)
            {
                Messages.Message("世界地图上没有合适的位置放置秘宝库，星盘未消耗。", user, MessageTypeDefOf.NeutralEvent, false);
                return false;
            }
            // 额外在使用者周围空投一小批开启贺礼
            if (user.Map != null)
            {
                List<Thing> bonus = new List<Thing>();
                for (int i = 0; i < 2; i++)
                {
                    ThingWithComps gear = DungeonGearGen.Generate(DungeonGearKind.Any, 4,
                        QualityCategory.Excellent, QualityCategory.Legendary);
                    if (gear != null)
                    {
                        LootRoll.RollPlayerReward(gear, 4);
                        bonus.Add(gear);
                    }
                }
                Thing crystalDef = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamedSilentFail("MMT_EnergyCrystal"));
                if (crystalDef != null)
                {
                    crystalDef.stackCount = 6;
                    bonus.Add(crystalDef);
                }
                PlaceOrPocket(bonus, user, pocketPreferred: false);
            }
            Find.LetterStack.ReceiveLetter("远古星盘：秘宝库坐标显现",
                "远古星盘标注出一座尘封秘宝库的世界坐标（V 档宝库构成，守卫森严）。你可以通过商队远行、折跃传送台或归乡跃迁前往探索。\n\n星盘已随星图燃烧殆尽。",
                LetterDefOf.PositiveEvent, new LookTargets(site));
            return true;
        }

        private static List<ThingWithComps> GetOwnedGear(Pawn user, bool includeInventory)
        {
            List<ThingWithComps> list = new List<ThingWithComps>();
            HashSet<int> seen = new HashSet<int>();
            void Add(ThingWithComps g)
            {
                if (g != null && !g.Destroyed && seen.Add(g.thingIDNumber))
                    list.Add(g);
            }
            if (user?.equipment != null)
                foreach (ThingWithComps g in user.equipment.AllEquipmentListForReading)
                    Add(g);
            if (user?.apparel != null)
                foreach (Apparel a in user.apparel.WornApparel)
                    Add(a);
            if (includeInventory && user?.inventory?.innerContainer != null)
            {
                foreach (Thing t in user.inventory.innerContainer)
                    if (t is ThingWithComps g && (g.def.IsWeapon || g.def.IsApparel))
                        Add(g);
            }
            return list;
        }

        private static void OpenEquipmentMenu(Pawn user, ArchiteEffectSpec spec, int cost, IArchiteChargePool pool)
        {
            List<ThingWithComps> gear = GetOwnedGear(user, includeInventory: true);
            if (gear.Count == 0)
            {
                Messages.Message("没有可穿戴或装备在身的武器/防具可以重铸。", user, MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (ThingWithComps g in gear)
            {
                ThingWithComps captured = g;
                options.Add(new FloatMenuOption(g.LabelCap, delegate
                {
                    if (pool != null && !pool.CanAfford(cost))
                        return;
                    if (captured == null || captured.Destroyed)
                        return;
                    LootRoll.UpgradeGearOnly(captured, Mathf.Max(6, spec.intParam > 0 ? spec.intParam : 7));
                    LootRoll.UpgradeGearLevelOnly(captured, 15);
                    captured.HitPoints = captured.MaxHitPoints;
                    Messages.Message("世界熔炉重铸完成：" + captured.LabelCap + " 已强化（只升不降）。",
                        captured, MessageTypeDefOf.PositiveEvent, false);
                    pool?.TryConsume(cost);
                    pool?.FlushPendingDestroy();
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }
}
