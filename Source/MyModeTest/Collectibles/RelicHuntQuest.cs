using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    public class CompProperties_UseEffectRelicClue : CompProperties_UseEffect
    {
        public int relicTier = 1;

        public CompProperties_UseEffectRelicClue()
        {
            compClass = typeof(CompUseEffect_RelicClue);
        }
    }

    public class CompUseEffect_RelicClue : CompUseEffect
    {
        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            int tier = ((CompProperties_UseEffectRelicClue)props).relicTier;
            if (RelicHuntManager.TryStartFromClue(usedBy, tier, out string reason))
            {
                if (parent != null && !parent.Destroyed)
                    parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            }
            else
            {
                Messages.Message("圣物线索解读未完成：" + reason + "（线索未消耗）", usedBy, MessageTypeDefOf.NeutralEvent, false);
            }
        }

        public override TaggedString ConfirmMessage(Pawn p)
        {
            return (TaggedString)$"解读这份圣物线索将开启一处超凡圣所寻宝任务（需殖民地 EDL 达到 S 级）。确认解读吗？";
        }
    }

    public static class RelicHuntManager
    {
        public static string RankName(int tierIndex)
        {
            if (tierIndex >= 0 && tierIndex < GuildQuestRank.Names.Length)
                return GuildQuestRank.Names[tierIndex];
            return tierIndex.ToString();
        }

        public static bool TryStartFromClue(Pawn user, int relicTier, out string reason)
        {
            reason = "";
            MMTSettings settings = MMTSettings.Instance;
            if (settings != null && !settings.relicQuestsEnabled)
            {
                reason = "设置窗口中已关闭圣物寻宝任务";
                return false;
            }
            if (user == null || user.Dead)
            {
                reason = "使用者状态无效";
                return false;
            }

            Map homeMap = ArchiteTeleportUtility.FindHomeMap(user.Map);
            if (homeMap == null)
            {
                reason = "找不到可用的己方主基地地图，无法定位圣所坐标";
                return false;
            }

            MMT_CollectibleConfigDef cfg = MMT_CollectibleConfigDef.Current;
            int currentTier = ProgressionProfile.TierOf(homeMap).tierIndex;
            if (currentTier < cfg.minDropTierIndex)
            {
                reason = $"殖民地 EDL 位阶需达到 {RankName(cfg.minDropTierIndex)} 级（当前 {RankName(currentTier)} 级）";
                return false;
            }

            ThingDef targetRelic = CollectibleLoot.RollRelicForHunt(relicTier, currentTier);
            if (targetRelic == null)
            {
                reason = "当前 EDL 位阶下该档圣物池为空（部分顶级圣物需 EDL SS 解锁）";
                return false;
            }
            MMTCollectibleExtension ext = targetRelic.GetModExtension<MMTCollectibleExtension>();
            int stages = Mathf.Max(1, ext?.stages ?? (relicTier >= 2 ? 2 : 1));
            int guardTier = Mathf.Clamp(ext?.guardTier ?? (relicTier >= 2 ? 4 : 3), 1, 5);
            float threatFactor = ext != null && ext.guardThreatFactor > 0f ? ext.guardThreatFactor : 1.4f;

            SitePartDef partDef = DefDatabase<SitePartDef>.GetNamedSilentFail("MMT_SitePart_RelicSanctum");
            if (partDef == null)
            {
                reason = "缺少圣所据点定义 MMT_SitePart_RelicSanctum";
                return false;
            }

            Site site = null;
            Quest quest = null;
            try
            {
                string label = stages > 1 ? $"超凡圣所（1/{stages}）" : "超凡圣所（圣物封印地）";
                site = DungeonSiteGen.GenerateDungeonSite(homeMap, partDef, guardTier, threatFactor, label);
                if (site == null)
                {
                    reason = "未能在世界地图生成圣所据点（可用世界格不足）";
                    return false;
                }

                quest = Quest.MakeRaw();
                GameComponent_GuildQuests.EnsureQuestRoot(quest);
                quest.name = "圣物寻踪：" + targetRelic.label;
                QuestPart_MMTRelicHunt part = new QuestPart_MMTRelicHunt
                {
                    relicDefName = targetRelic.defName,
                    relicTier = relicTier,
                    stage = 1,
                    totalStages = stages,
                    guardTier = guardTier,
                    guardThreatFactor = threatFactor,
                    homeMap = homeMap,
                    site = site,
                    timeoutSignal = quest.InitiateSignal + ".RelicHuntTimeout"
                };
                quest.description = part.BuildDescription();
                quest.AddPart(part);

                QuestPart_Delay delay = new QuestPart_Delay
                {
                    delayTicks = (relicTier >= 2 ? 45 : 30) * 60000,
                    inSignalEnable = quest.InitiateSignal
                };
                delay.outSignalsCompleted.Add(part.timeoutSignal);
                quest.AddPart(delay);

                Find.QuestManager.Add(quest);
                quest.Accept(null);
                part.SendStartLetter(targetRelic, homeMap);
                reason = "";
                return true;
            }
            catch (Exception ex)
            {
                Log.Warning("[MMT] 圣物寻宝任务创建失败：" + ex);
                if (quest != null)
                {
                    try { quest.End(QuestEndOutcome.Fail, false); } catch { }
                }
                if (site != null && !site.Destroyed)
                    site.Destroy();
                reason = "任务生成异常（详情见日志）";
                return false;
            }
        }
    }

    public class QuestPart_MMTRelicHunt : QuestPart
    {
        public string relicDefName;
        public int relicTier = 1;
        public int stage = 1;
        public int totalStages = 1;
        public int guardTier = 3;
        public float guardThreatFactor = 1.4f;
        public Map homeMap;
        public Site site;
        public Thing spawnedRelic;
        public bool sawHostiles;
        public bool relicSpawned;
        public bool done;
        public string timeoutSignal;

        public ThingDef RelicDef => DefDatabase<ThingDef>.GetNamedSilentFail(relicDefName);

        public bool IsFinalStage => stage >= totalStages;

        public override IEnumerable<GlobalTargetInfo> QuestLookTargets
        {
            get
            {
                if (site != null && !site.Destroyed && site.Spawned)
                    yield return site;
                if (spawnedRelic != null && !spawnedRelic.Destroyed && spawnedRelic.Spawned)
                    yield return spawnedRelic;
            }
        }

        public string BuildDescription()
        {
            ThingDef rd = RelicDef;
            string relicName = rd != null ? rd.label : "目标圣物";
            string stageText = totalStages > 1 ? $"（当前第 {stage}/{totalStages} 处坐标）" : "";
            string objective = !IsFinalStage
                ? $"前往世界地图标注的外围圣所，清剿全部守卫以解锁下一处圣所坐标。清剿完成后旧圣所会保留在地图上供自由搜刮。"
                : $"前往最终圣所「{site?.Label ?? "超凡圣所"}」，清剿全部守卫，并拾取圣物「{relicName}」带回己方殖民者背包或商队库存（或存回己方主基地地面库存）。守卫已清且玩家持有圣物即完成寻宝。";
            return $"根据圣物线索破译出的隐秘坐标，圣物「{relicName}」被超凡封印在一座圣所深处。{stageText}\n\n{objective}"
                + $"\n\n圣物入库确认：{(PlayerHoldsRelic() ? "已持有" : "未持有")}；当前坐标守卫：{(IsCleared() ? "已清剿" : "未清剿")}。";
        }

        public void SendStartLetter(ThingDef targetRelic, Map fromMap)
        {
            string text = $"通过线索解读，你们在遥远的世界格定位到了圣物「{targetRelic.label}」的线索。"
                + (totalStages > 1 ? $"线索共包含 {totalStages} 层封印坐标，需依次清剿外围圣所推进。" : "坐标直接指向封印圣所，清剿守卫并取回圣物即可完成任务。")
                + $"\n\n任务限时 {(relicTier >= 2 ? 45 : 30)} 天，过期或圣所被毁将失败。可在任务界面查看目标位置。";
            Find.LetterStack.ReceiveLetter("圣物寻踪：坐标已解锁", text, LetterDefOf.PositiveEvent,
                site != null && !site.Destroyed ? new LookTargets(site) : (fromMap != null ? new LookTargets(fromMap.Parent) : LookTargets.Invalid));
        }

        public bool IsCleared()
        {
            if (site == null || site.Destroyed || !site.HasMap)
                return false;
            if (GenHostility.AnyHostileActiveThreatToPlayer(site.Map, countDormantPawnsAsHostile: true))
                return false;
            return sawHostiles;
        }

        public void CheckProgress()
        {
            if (done || quest == null || quest.State != QuestState.Ongoing)
                return;

            if (site == null || site.Destroyed || !site.Spawned)
            {
                Finish(QuestEndOutcome.Fail, "目标圣所坐标已失效（圣所被摧毁或从世界消失），寻宝任务失败。");
                return;
            }

            if (!site.HasMap)
                return;

            if (GenHostility.AnyHostileActiveThreatToPlayer(site.Map, countDormantPawnsAsHostile: true))
                sawHostiles = true;
            bool cleared = sawHostiles && !GenHostility.AnyHostileActiveThreatToPlayer(site.Map, countDormantPawnsAsHostile: true);

            if (!IsFinalStage)
            {
                if (cleared)
                {
                    stage++;
                    sawHostiles = false;
                    SitePartDef partDef = DefDatabase<SitePartDef>.GetNamedSilentFail("MMT_SitePart_RelicSanctum");
                    Site next = partDef != null
                        ? DungeonSiteGen.GenerateDungeonSite(homeMap ?? Find.AnyPlayerHomeMap, partDef, guardTier, guardThreatFactor,
                            $"超凡圣所（{stage}/{totalStages}）")
                        : null;
                    if (next == null)
                    {
                        Finish(QuestEndOutcome.Fail, "外围封印已破，但无法在世界地图上定位下一处圣所坐标，寻宝中断。");
                        return;
                    }
                    site = next;
                    quest.description = BuildDescription();
                    DropStageReward(next);
                    Find.LetterStack.ReceiveLetter("圣物寻踪：封印推进",
                        $"第 {stage - 1} 处外围圣所已清剿！封印回响揭示了新坐标（第 {stage}/{totalStages} 处）。\n\n上一处圣所已保留在世界地图上，可自由搜刮其残余物资；额外犒赏已空投至新圣所附近的空投点或己方主基地。",
                        LetterDefOf.PositiveEvent, new LookTargets(site));
                }
                return;
            }

            if (!relicSpawned)
            {
                SpawnFinalRelic();
            }
            quest.description = BuildDescription();
            if (cleared && PlayerHoldsRelic())
            {
                FinishSuccess();
            }
        }

        private void SpawnFinalRelic()
        {
            ThingDef def = RelicDef;
            if (def == null || site == null || !site.HasMap || site.Map == null)
                return;
            IntVec3 cell = CompTeleportPad.FindFreeCellNear(site.Map, site.Map.Center, 15);
            Thing relic = ThingMaker.MakeThing(def);
            GenSpawn.Spawn(relic, cell, site.Map);
            spawnedRelic = relic;
            relicSpawned = true;
            Messages.Message("圣所核心震荡：圣物「" + def.label + "」已在宝库中央显现！",
                new LookTargets(relic), MessageTypeDefOf.PositiveEvent, false);
        }

        private void DropStageReward(Site nextSite)
        {
            Map dropMap = homeMap != null ? homeMap : Find.AnyPlayerHomeMap;
            if (dropMap == null)
                return;
            Thing crystalDef = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamedSilentFail("MMT_EnergyCrystal"));
            if (crystalDef == null)
                return;
            crystalDef.stackCount = Rand.RangeInclusive(2, 4);
            DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(dropMap), dropMap, new List<Thing> { crystalDef }, 5, false, false, false);
        }

        public bool PlayerHoldsRelic()
        {
            ThingDef def = RelicDef;
            if (def == null)
                return false;
            // 1. 己方殖民者/商队人员背包
            foreach (Map map in Find.Maps)
            {
                foreach (Pawn p in map.mapPawns.AllPawns)
                {
                    if (p?.Faction == null || !p.Faction.IsPlayer || p.inventory?.innerContainer == null)
                        continue;
                    foreach (Thing t in p.inventory.innerContainer)
                        if (t != null && t.def == def)
                            return true;
                }
                // 2. 己方主基地地面库存（玩家把圣物放下存仓也算持有）
                if (map.IsPlayerHome)
                {
                    foreach (Thing t in map.listerThings.ThingsOfDef(def))
                        if (t != null && t.Spawned)
                            return true;
                }
            }
            if (Find.WorldObjects != null)
            {
                foreach (Caravan caravan in Find.WorldObjects.Caravans)
                {
                    if (caravan == null || caravan.Faction != Faction.OfPlayer)
                        continue;
                    foreach (Thing t in CaravanInventoryUtility.AllInventoryItems(caravan))
                        if (t != null && t.def == def)
                            return true;
                }
            }
            return false;
        }

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (!done && !string.IsNullOrEmpty(timeoutSignal) && signal.tag == timeoutSignal)
                Finish(QuestEndOutcome.Fail, "圣所时空封印闭合，线索坐标已随时间失效（任务超时）。");
        }

        private void FinishSuccess()
        {
            if (done)
                return;
            done = true;
            Map dropMap = homeMap != null ? homeMap : Find.AnyPlayerHomeMap;
            if (dropMap != null)
            {
                List<Thing> rewards = new List<Thing>();
                ThingDef crystal = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_EnergyCrystal");
                if (crystal != null)
                {
                    Thing t = ThingMaker.MakeThing(crystal);
                    t.stackCount = Rand.RangeInclusive(4, 8);
                    rewards.Add(t);
                }
                ThingDef frag = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_ClassTokenFragment");
                if (frag != null)
                {
                    Thing t = ThingMaker.MakeThing(frag);
                    t.stackCount = Rand.RangeInclusive(1, 3);
                    rewards.Add(t);
                }
                if (Rand.Chance(0.35f))
                {
                    ThingDef token = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_ClassToken");
                    if (token != null)
                        rewards.Add(ThingMaker.MakeThing(token));
                }
                if (rewards.Count > 0)
                    DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(dropMap), dropMap, rewards, 5, false, true, true);
            }
            Find.LetterStack.ReceiveLetter("圣物寻踪：寻宝成功",
                $"恭喜取得目标圣物「{RelicDef?.label ?? relicDefName}」！圣物归你所有，殖民地额外空投了一批犒赏物资（能量结晶与初级凭证碎片，概率附赠初级凭证）。",
                LetterDefOf.PositiveEvent);
            quest.End(QuestEndOutcome.Success, false);
        }

        private void Finish(QuestEndOutcome outcome, string reason)
        {
            if (done)
                return;
            done = true;
            Find.LetterStack.ReceiveLetter(outcome == QuestEndOutcome.Success ? "圣物寻踪：完成" : "圣物寻踪：任务失败",
                reason, outcome == QuestEndOutcome.Success ? LetterDefOf.PositiveEvent : LetterDefOf.NegativeEvent,
                site != null && !site.Destroyed ? new LookTargets(site) : LookTargets.Invalid);
            if (quest != null && quest.State == QuestState.Ongoing)
                quest.End(outcome, false);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref relicDefName, "relicDefName");
            Scribe_Values.Look(ref relicTier, "relicTier", 1);
            Scribe_Values.Look(ref stage, "stage", 1);
            Scribe_Values.Look(ref totalStages, "totalStages", 1);
            Scribe_Values.Look(ref guardTier, "guardTier", 3);
            Scribe_Values.Look(ref guardThreatFactor, "guardThreatFactor", 1.4f);
            Scribe_References.Look(ref homeMap, "homeMap");
            Scribe_References.Look(ref site, "site");
            Scribe_References.Look(ref spawnedRelic, "spawnedRelic");
            Scribe_Values.Look(ref sawHostiles, "sawHostiles", false);
            Scribe_Values.Look(ref relicSpawned, "relicSpawned", false);
            Scribe_Values.Look(ref done, "done", false);
            Scribe_Values.Look(ref timeoutSignal, "timeoutSignal");
        }
    }

    /// <summary>寻宝任务节流驱动器（每 250 tick 扫描一次进行中的超凡寻宝任务）。</summary>
    public class GameComponent_MMTRelicHunt : GameComponent
    {
        private const int CheckInterval = 250;

        public GameComponent_MMTRelicHunt(Game game)
        {
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();
            if (Find.TickManager.TicksGame % CheckInterval != 0)
                return;
            List<Quest> quests = Find.QuestManager.QuestsListForReading;
            for (int i = 0; i < quests.Count; i++)
            {
                Quest q = quests[i];
                if (q == null || q.State != QuestState.Ongoing)
                    continue;
                List<QuestPart> parts = q.PartsListForReading;
                bool any = false;
                for (int j = 0; j < parts.Count; j++)
                    if (parts[j] is QuestPart_MMTRelicHunt)
                    {
                        any = true;
                        break;
                    }
                if (!any)
                    continue;
                GameComponent_GuildQuests.EnsureQuestRoot(q);
                for (int j = 0; j < parts.Count; j++)
                    if (parts[j] is QuestPart_MMTRelicHunt hunt)
                        hunt.CheckProgress();
            }
        }
    }
}
