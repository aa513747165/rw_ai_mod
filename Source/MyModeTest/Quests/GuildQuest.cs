using System;
using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace MyModeTest
{
    // 支柱二·统一公会委托池（mmt-class-design.md v2 + Isekai 委托合并）：
    // GameComponent_GuildQuests 为唯一公会定时调度器，混合产出 MMT 狩猎委托与 Isekai 狩猎/悬赏/裂隙契约/深层问卷；
    // MMT 自有的狩猎委托不走 QuestScriptDef 节点脚本，Quest.MakeRaw 手工拼
    // （须补挂空壳 root：MMT_GuildHuntRawScript，否则 Quest.End 访问 quest.root 必抛 NRE）；
    // F-D 级本地图边缘刷怪狩猎，B-A 级世界站点群猎（3-8 只），S-SSS 级站点单 Boss；
    // 据点联动：世界委托优先挂载扫描仪已发现未清剿的据点（清剿即完成，战利品+报酬双份收益）；
    // 无既有据点时按 guildQuestDungeonChance 概率直建新副本（DungeonSiteGen.GenerateRandomSite，与扫描仪同池同公式，段位映射档位），否则回退自建狩猎场；
    // 奖励：参与者均分历练 XP + 白银空投；B 级以上附能量结晶；凭证概率独立掷点（碎片 50%×1~2 个 / 成品 40%×1 张）：
    // 初级碎片全阶段、成品 B 起；高级碎片 B 起、成品 S 起；传奇碎片 S 起、成品 SSS 起。F~C 只可能掉初级碎片；
    // 完成检测走 QuestPart 节流 tick + 目标列表，发奖布尔防重复；总开关 MMTSettings.TalentQuestsEnabled。

    /// <summary>委托段位（0=F … 8=SSS）与数值表：数值唯一权威为位阶表 MMT_ProgressionTierDef
    /// （mmt-progression-difficulty-design.md §2.4），本类只留查表与随机逻辑。</summary>
    public static class GuildQuestRank
    {
        public const int Count = 9;
        public static readonly string[] Names = { "F", "E", "D", "C", "B", "A", "S", "SS", "SSS" };

        /// <summary>段位对应的目标 combatPower 区间（选怪用，读位阶表）。</summary>
        public static (float min, float max) PowerBand(int rank)
        {
            FloatRange range = ProgressionProfile.TierByIndex(rank).combatPowerRange;
            return (range.min, range.max);
        }

        /// <summary>按殖民地 EDL（等级锚:财富锚 默认 5:5，10 天移动平均）查位阶表定委托段位上限。
        /// 财富不再单独 +2（已含在 EDL 的财富权重里）。加权随机偏向中段。</summary>
        public static int ForColony(Map homeMap)
        {
            int maxRank = ProgressionProfile.TierOf(homeMap).tierIndex;
            // 加权随机：偏向中段位
            List<int> pool = new List<int>();
            for (int r = 0; r <= maxRank; r++)
            {
                int weight = Mathf.Max(1, 6 - Mathf.Abs(r - maxRank / 2));
                for (int i = 0; i < weight; i++)
                {
                    pool.Add(r);
                }
            }
            return pool.RandomElement();
        }

        public static bool IsWorld(int rank)
        {
            return rank >= 4;
        }

        /// <summary>S 级以上为 Boss 讨伐委托（单 Boss，走 BossPool 池化选取）。</summary>
        public static bool IsBossHunt(int rank)
        {
            return rank >= 6;
        }

        /// <summary>目标数量：F-E 1 只，D-C 2 只，B 4 只，A 6 只，S 以上单 Boss。</summary>
        public static int TargetCount(int rank)
        {
            return rank <= 1 ? 1 : rank <= 3 ? 2 : rank == 4 ? 4 : rank == 5 ? 6 : 1;
        }

        /// <summary>委托 XP 总量（位阶表 xpReward：F=200 … SSS=16200，难度越高奖励越大，参与者均分）。</summary>
        public static float XpReward(int rank)
        {
            return ProgressionProfile.TierByIndex(rank).xpReward;
        }

        public static int SilverReward(int rank)
        {
            return ProgressionProfile.TierByIndex(rank).silverReward;
        }

        /// <summary>B 级以上附能量结晶。</summary>
        public static int CrystalCount(int rank)
        {
            return ProgressionProfile.TierByIndex(rank).crystalCount;
        }

        // 委托凭证奖励（2026-12-23 概率化）：碎片与成品独立掷点，不再按 tokenCount 保底。
        // 碎片：初级全阶段（F 起）、高级 B 起、传奇 S 起，命中给 1~2 个；
        // 成品：初级 B 起、高级 S 起、传奇 SSS 起，命中给 1 张。初级 F~C 只可能掉碎片。
        public const float TokenFragmentChance = 0.5f;
        public const float TokenProductChance = 0.4f;
        public const int PrimaryFragmentMinRank = 0;   // F（全阶段）
        public const int PrimaryTokenMinRank = 4;      // B
        public const int AdvancedFragmentMinRank = 4;  // B
        public const int AdvancedTokenMinRank = 6;     // S
        public const int LegendaryFragmentMinRank = 6; // S
        public const int LegendaryTokenMinRank = 8;    // SSS

        public const string PrimaryFragDefName = "MMT_ClassTokenFragment";
        public const string AdvancedFragDefName = "MMT_ClassTokenAdvancedFragment";
        public const string LegendaryFragDefName = "MMT_ClassTokenLegendaryFragment";

        /// <summary>旧保底数量字段兼容保留（恒 0，奖励改走 AddTokenDrops 概率掷点）。</summary>
        public static int TokenCount(int rank)
        {
            return 0;
        }

        private static void AddStack(List<Thing> drops, string defName, int count)
        {
            if (count <= 0)
                return;
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null)
                return;
            Thing t = ThingMaker.MakeThing(def);
            t.stackCount = count;
            drops.Add(t);
        }

        private static void RollFrag(List<Thing> drops, string defName, int rank, int minRank)
        {
            if (rank >= minRank && Rand.Chance(TokenFragmentChance))
                AddStack(drops, defName, Rand.Range(1, 3));
        }

        private static void RollToken(List<Thing> drops, string defName, int rank, int minRank)
        {
            if (rank >= minRank && Rand.Chance(TokenProductChance))
                AddStack(drops, defName, 1);
        }

        /// <summary>委托凭证掉落掷点：按段位门槛逐项独立判定（碎片命中 1~2 个，成品命中 1 张）。</summary>
        public static void AddTokenDrops(int rank, List<Thing> drops)
        {
            if (drops == null)
                return;
            RollFrag(drops, PrimaryFragDefName, rank, PrimaryFragmentMinRank);
            RollToken(drops, ManaTokenTiers.PrimaryDefName, rank, PrimaryTokenMinRank);
            RollFrag(drops, AdvancedFragDefName, rank, AdvancedFragmentMinRank);
            RollToken(drops, ManaTokenTiers.AdvancedDefName, rank, AdvancedTokenMinRank);
            RollFrag(drops, LegendaryFragDefName, rank, LegendaryFragmentMinRank);
            RollToken(drops, ManaTokenTiers.LegendaryDefName, rank, LegendaryTokenMinRank);
        }

        /// <summary>委托凭证概率奖励说明（委托信件与委托板共用）。</summary>
        public static string TokenRewardText(int rank)
        {
            string fragPct = Mathf.RoundToInt(TokenFragmentChance * 100f).ToString();
            string tokPct = Mathf.RoundToInt(TokenProductChance * 100f).ToString();
            List<string> parts = new List<string>();
            if (rank >= PrimaryFragmentMinRank) parts.Add("初级凭证碎片×1~2（" + fragPct + "%）");
            if (rank >= PrimaryTokenMinRank) parts.Add("初级凭证×1（" + tokPct + "%）");
            if (rank >= AdvancedFragmentMinRank) parts.Add("高级凭证碎片×1~2（" + fragPct + "%）");
            if (rank >= AdvancedTokenMinRank) parts.Add("高级凭证×1（" + tokPct + "%）");
            if (rank >= LegendaryFragmentMinRank) parts.Add("传奇凭证碎片×1~2（" + fragPct + "%）");
            if (rank >= LegendaryTokenMinRank) parts.Add("传奇凭证×1（" + tokPct + "%）");
            return string.Join("、", parts);
        }
    }

    /// <summary>世界狩猎站点状态（存档在 GameComponent，避免给 Site 运行时挂 comp）。</summary>
    public class GuildHuntSiteRecord : IExposable
    {
        public Site site;
        public List<PawnKindDef> kinds = new List<PawnKindDef>();
        public List<Pawn> targets = new List<Pawn>();
        public bool spawned;
        /// <summary>委托段位（Boss 讨伐委托的缩放/词缀结算用）。</summary>
        public int rank;

        public void ExposeData()
        {
            Scribe_References.Look(ref site, "site");
            Scribe_Collections.Look(ref kinds, "kinds", LookMode.Def);
            Scribe_Collections.Look(ref targets, "targets", LookMode.Reference);
            Scribe_Values.Look(ref spawned, "spawned");
            Scribe_Values.Look(ref rank, "rank");
            if (kinds == null)
            {
                kinds = new List<PawnKindDef>();
            }
            if (targets == null)
            {
                targets = new List<Pawn>();
            }
        }
    }

    /// <summary>选怪与敌对化工具。</summary>
    public static class GuildQuestUtil
    {
        private static List<PawnKindDef> pool;

        private static void BuildPool()
        {
            pool = new List<PawnKindDef>();
            foreach (PawnKindDef kind in DefDatabase<PawnKindDef>.AllDefs)
            {
                if (kind?.RaceProps == null || kind.race == null || !kind.isFighter)
                {
                    continue;
                }
                if (!kind.RaceProps.Animal && !kind.RaceProps.Insect)
                {
                    continue;
                }
                if (kind.defName.IndexOf("Dryad", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }
                // 排除任务禁入种族、Boss 本体及召唤克隆，避免污染普通野兽狩猎池
                if (kind.RaceProps.neverIncludeInQuests || kind.isBoss)
                {
                    continue;
                }
                if (kind.defName.StartsWith("MMT_MOBoss_") || kind.defName.StartsWith("MMT_SummonBoss_")
                    || kind.defName == "MMT_FireElementalLesser"
                    || kind.defName.IndexOf("Summon", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }
                if (kind.combatPower <= 0f)
                {
                    continue;
                }
                pool.Add(kind);
            }
        }

        /// <summary>按段位选怪（区间内随机；区间空时取全池 combatPower 最接近者）。</summary>
        public static PawnKindDef PickCreature(int rank)
        {
            if (pool == null)
            {
                BuildPool();
            }
            (float min, float max) = GuildQuestRank.PowerBand(rank);
            List<PawnKindDef> inBand = pool.Where(k => k.combatPower >= min && k.combatPower < max).ToList();
            if (inBand.Count > 0)
            {
                return inBand.RandomElement();
            }
            float mid = (min + max) / 2f;
            return pool.OrderBy(k => Mathf.Abs(k.combatPower - mid)).FirstOrDefault();
        }

        /// <summary>S 级以上 Boss 讨伐委托选怪（§3.2）：BossPool 按名义战力区间 [MinCombatPowerForTier, bandMax]
        /// 抽 1 只非人形 Boss（扣费预算给足 bandMax×2 避免预算不足买不下区间怪，区间上限过滤由 maxCombatPower 保证；
        /// bandMax 取位阶 combatPowerRange.max，100000 哨兵值换算为有效上限；池缺失时回退净化后的 PickCreature）。</summary>
        public static List<PawnKindDef> PickBossHuntTargets(int rank)
        {
            List<PawnKindDef> result = new List<PawnKindDef>();
            MMT_ProgressionTierDef tier = ProgressionProfile.TierByIndex(rank);
            float cpMin = BossPool.MinCombatPowerForTier(rank);
            float bandMax = tier.combatPowerRange.max;
            if (bandMax <= cpMin || bandMax > 10000f)
            {
                bandMax = Mathf.Max(cpMin * 1.5f, 300f);
            }
            List<PawnKindDef> picks = BossPool.PickBosses(budget: bandMax * 2f, countRange: new IntRange(1, 1),
                whitelist: null, minCombatPower: cpMin, maxCombatPower: bandMax,
                excludeKinds: null, excludeHumanlike: true);
            if (picks != null)
            {
                result.AddRange(picks);
            }
            if (result.Count == 0)
            {
                PawnKindDef fallback = PickCreature(rank);
                if (fallback != null)
                {
                    result.Add(fallback);
                }
            }
            return result;
        }

        /// <summary>
        /// 寻找一处可挂载委托的既有 MMT 据点（委托×据点联动，mmt-class-design.md §9）：
        /// 扫描仪据点 / Boss 巢穴等已发现未清剿站点（排除公会自建的狩猎场），
        /// 要求确有敌对威胁（敌对派系宿主或机械集群守卫）且未被其它委托占用；
        /// 多个候选取距家最近者。无合格据点返回 null（调用方回退自建狩猎场）。
        /// </summary>
        public static Site TryFindLinkedSite(Map home)
        {
            Site best = null;
            float bestDist = float.MaxValue;
            PlanetTile homeTile = home?.Tile ?? PlanetTile.Invalid;
            foreach (WorldObject wo in Find.WorldObjects.AllWorldObjects)
            {
                Site s = wo as Site;
                if (s == null || s.Destroyed || !s.Spawned)
                {
                    continue;
                }
                if (!IsMmtDungeonSite(s) || !HasHostileGuards(s))
                {
                    continue;
                }
                if (GameComponent_GuildQuests.IsSiteTargeted(s))
                {
                    continue;
                }
                float dist = homeTile.Valid && s.Tile.Valid
                    ? Find.WorldGrid.ApproxDistanceInTiles(homeTile, s.Tile)
                    : 0f;
                if (best == null || dist < bestDist)
                {
                    best = s;
                    bestDist = dist;
                }
            }
            return best;
        }

        /// <summary>是否 MMT 据点站点（含扫描仪据点、副本、Boss 巢穴；排除公会狩猎场自身）。</summary>
        private static bool IsMmtDungeonSite(Site site)
        {
            foreach (SitePart part in site.parts)
            {
                string name = part?.def?.defName;
                if (name != null && name.StartsWith("MMT_SitePart_") && name != "MMT_SitePart_GuildHunt")
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>站点是否确有可讨伐的敌对力量（敌对派系宿主或机械集群守卫）。</summary>
        public static bool HasHostileGuards(Site site)
        {
            if (site.Faction != null && site.Faction.HostileTo(Faction.OfPlayer))
            {
                return true;
            }
            foreach (SitePart part in site.parts)
            {
                if (part?.def != null && part.def == DungeonSiteGen.MechClusterPart)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>刷出并敌对化：派系经 BossPool.ResolveBossFaction 路由（魔物派系/机械/虫/异常实体），
        /// 动物等无派系上永久猎杀状态；类人无派系回退永久猎杀兜底（不可用则跳过由调用方处理）。</summary>
        public static Pawn SpawnHostile(PawnKindDef kind, IntVec3 cell, Map map)
        {
            Faction faction = BossPool.ResolveBossFaction(kind, null);
            Pawn pawn;
            EnemyGearBudgetUtil.PushSuppress();
            try
            {
                pawn = PawnGenerator.GeneratePawn(kind, faction);
            }
            finally
            {
                EnemyGearBudgetUtil.PopSuppress();
            }
            GenSpawn.Spawn(pawn, cell, map);
            if (faction == null && pawn.mindState?.mentalStateHandler != null)
            {
                pawn.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent);
            }
            return pawn;
        }
    }

    /// <summary>
    /// 狩猎委托 QuestPart：本地任务生成时立即在来源图边缘刷怪；世界任务创建站点，
    /// 站点地图生成时由 SitePartWorker 刷怪（记录在 GameComponent）。
    /// 节流 tick 检测全灭 → 发奖（done 布尔防重复）；超时信号 → 失败。
    /// </summary>
    public class QuestPart_MMTHunt : QuestPart
    {
        public int rank;
        public bool isWorld;
        public Map homeMap;
        public Site site;
        public float xpReward;
        public int silverReward;
        public int crystalCount;
        public int tokenCount;
        public bool done;
        /// <summary>晋升委托标记（§3.3：EDL 首跨新段位时刷出，奖励翻倍 + 纪念物品）。</summary>
        public bool promotion;
        /// <summary>据点联动模式：委托挂载在扫描仪已发现的既有据点上，清剿该据点即完成（奖励与据点战利品叠加）。</summary>
        public bool linkedSite;
        /// <summary>据点为本次委托直建（与扫描仪同池同公式的新副本）；false=挂载玩家此前扫描发现的既有据点。</summary>
        public bool generatedDungeon;
        /// <summary>联动模式：曾在据点图上观察到敌对威胁（存档；用于站点消失时区分"已清剿"与"超时消失"）。</summary>
        public bool sawHostiles;
        /// <summary>本地任务的目标（世界任务目标在站点记录里）。</summary>
        public List<Pawn> localTargets = new List<Pawn>();
        /// <summary>公会委托板注入条目预掷的目标怪：非空时按该怪生成（板上展示与实际目标一致）。</summary>
        public string presetKindDefName;
        /// <summary>来自公会委托板接取（完成时额外结算公会好感）。</summary>
        public bool fromGuildBoard;

        private string TimeoutSignal
        {
            get { return quest.InitiateSignal + ".Timeout"; }
        }

        /// <summary>任务开始：本地刷怪 / 世界建站。</summary>
        public void BeginHunt()
        {
            if (isWorld)
            {
                if (!linkedSite)
                {
                    CreateSite();
                }
            }
            else
            {
                SpawnLocal();
            }
            string rankName = GuildQuestRank.Names[Mathf.Clamp(rank, 0, GuildQuestRank.Count - 1)];
            string objective = !isWorld
                ? "目标生物已逼近殖民地并发动袭击，尽快猎杀。"
                : !linkedSite
                    ? "目标在世界地图的狩猎场出没，组织远征队前往讨伐。"
                    : generatedDungeon
                        ? "公会侦测到一处新据点「" + (site?.Label ?? "未知据点") + "」，悬赏清剿。清剿该据点即完成委托——据点内的战利品归你们所有，公会另付委托报酬。"
                        : "公会核实了你们扫描发现的据点「" + (site?.Label ?? "未知据点") + "」，将其列为讨伐目标。清剿该据点即完成委托——据点内的战利品归你们所有，公会另付委托报酬。";
            string text = promotion
                ? "你们的公会段位已晋升至 " + rankName + " 级！公会发布了一份晋升委托来检验实力（奖励翻倍并附纪念物品）。\n\n"
                : "冒险者公会发布了 " + rankName + " 级狩猎委托。\n\n";
            text += objective
                + "\n\n奖励：历练 XP " + xpReward.ToString("F0") + "（参与者均分）、白银 " + silverReward
                + (crystalCount > 0 ? "、能量结晶×" + crystalCount : "")
                + "\n凭证奖励（独立掷点）：" + GuildQuestRank.TokenRewardText(rank)
                + "\n期限：" + (isWorld ? 14 : 7) + " 天。"
                + "\n\n即使未能完成晋升委托，公会的常规委托也不会中断。";
            GlobalTargetInfo letterTarget = isWorld
                ? (GlobalTargetInfo)site
                : (localTargets.Count > 0 && localTargets[0] != null
                    ? (GlobalTargetInfo)localTargets[0]
                    : new GlobalTargetInfo(homeMap.Center, homeMap));
            Find.LetterStack.ReceiveLetter(promotion ? "公会晋升委托（" + rankName + " 级）" : "公会狩猎委托（" + rankName + " 级）", text,
                promotion ? LetterDefOf.PositiveEvent : LetterDefOf.NeutralEvent, letterTarget);
        }

        private void SpawnLocal()
        {
            if (homeMap == null)
            {
                return;
            }
            List<PawnKindDef> kinds = PickTargets();
            bool bossHunt = GuildQuestRank.IsBossHunt(rank);
            // 头领怪（mmt-boss-tier-design §3：非 Boss 讨伐的普通狩猎首个目标挂 BossRank 获得
            // 血条/词缀/技能/阶段化 Boss 待遇；与副本 bossBudgetFactor 解耦，避免副本配置为 0 时误关委托头领）
            bool leaderAssigned = false;
            bool leaderEnabled = !bossHunt;
            // 派系目标挂进攻 lord（按派系分组，同派系共享一个 lord），像袭击一样主动进攻殖民地；
            // 动物等无派系目标由 SpawnHostile 挂永久猎杀，同样主动袭击
            Dictionary<Faction, Lord> assaultLords = new Dictionary<Faction, Lord>();
            foreach (PawnKindDef kind in kinds)
            {
                IntVec3 cell = CellFinder.RandomEdgeCell(homeMap);
                Pawn pawn = GuildQuestUtil.SpawnHostile(kind, cell, homeMap);
                localTargets.Add(pawn);
                if (pawn.Faction != null && pawn.Faction.HostileTo(Faction.OfPlayer))
                {
                    if (!assaultLords.TryGetValue(pawn.Faction, out Lord lord))
                    {
                        lord = LordMaker.MakeNewLord(pawn.Faction,
                            new LordJob_AssaultColony(pawn.Faction, canKidnap: false,
                                canTimeoutOrFlee: false, canSteal: false), homeMap);
                        assaultLords[pawn.Faction] = lord;
                    }
                    lord.AddPawn(pawn);
                }
                // Boss 讨伐委托：缩放 + 词缀按委托段位结算（§5.1/§5.2）；低段狩猎：头领怪待遇
                if (bossHunt)
                {
                    EliteAffixUtil.ApplyBossRank(pawn, rank);
                }
                else if (leaderEnabled && !leaderAssigned)
                {
                    leaderAssigned = true;
                    EliteAffixUtil.ApplyBossRank(pawn, rank);
                }
            }
        }

        /// <summary>委托目标清单：S 级以上走 Boss 池，其余走段位生物池；指定预掷目标时按预掷清单生成。</summary>
        private List<PawnKindDef> PickTargets()
        {
            PawnKindDef preset = string.IsNullOrEmpty(presetKindDefName)
                ? null
                : DefDatabase<PawnKindDef>.GetNamedSilentFail(presetKindDefName);
            if (preset != null)
            {
                List<PawnKindDef> presetKinds = new List<PawnKindDef>();
                int n = GuildQuestRank.IsBossHunt(rank) ? 1 : GuildQuestRank.TargetCount(rank);
                for (int i = 0; i < n; i++)
                {
                    presetKinds.Add(preset);
                }
                return presetKinds;
            }
            if (GuildQuestRank.IsBossHunt(rank))
            {
                return GuildQuestUtil.PickBossHuntTargets(rank);
            }
            List<PawnKindDef> kinds = new List<PawnKindDef>();
            int count = GuildQuestRank.TargetCount(rank);
            for (int i = 0; i < count; i++)
            {
                PawnKindDef kind = GuildQuestUtil.PickCreature(rank);
                // 多只目标尽量去重：最多重抽 10 次，候选不足时接受重复且不减少目标数
                for (int retry = 0; retry < 10 && kind != null && kinds.Contains(kind); retry++)
                {
                    kind = GuildQuestUtil.PickCreature(rank);
                }
                if (kind != null)
                {
                    kinds.Add(kind);
                }
            }
            return kinds;
        }

        private void CreateSite()
        {
            PlanetTile homeTile = homeMap?.Tile ?? PlanetTile.Invalid;
            if (!homeTile.Valid
                || !TileFinder.TryFindNewSiteTile(out PlanetTile tile, homeTile, 2, 8, true,
                    null, 0f, false, TileFinderMode.Random, false, false, null, null))
            {
                // 找不到站点格则退化为本地狩猎
                isWorld = false;
                SpawnLocal();
                return;
            }
            List<PawnKindDef> kinds = PickTargets();
            SitePartDef partDef = DefDatabase<SitePartDef>.GetNamedSilentFail("MMT_SitePart_GuildHunt");
            if (partDef == null || kinds.Count == 0)
            {
                isWorld = false;
                SpawnLocal();
                return;
            }
            List<SitePartDefWithParams> parts = new List<SitePartDefWithParams>
            {
                new SitePartDefWithParams(partDef, new SitePartParams { threatPoints = 0f }),
            };
            site = SiteMaker.MakeSite(parts, tile, null, false, null);
            if (site == null)
            {
                isWorld = false;
                SpawnLocal();
                return;
            }
            site.customLabel = "狩猎场（" + GuildQuestRank.Names[rank] + " 级委托）";
            Find.WorldObjects.Add(site);
            site.GetComponent<TimeoutComp>()?.StartTimeout(15 * 60000);
            GameComponent_GuildQuests.Current?.RegisterSite(site, kinds, rank);
        }

        /// <summary>完成检测（由 GameComponent 节流驱动；1.7 QuestPart 无 tick 虚方法）。</summary>
        public void CheckCompletion()
        {
            if (done)
            {
                return;
            }
            if (isWorld)
            {
                if (linkedSite)
                {
                    CheckLinkedCompletion();
                    return;
                }
                if (site == null || site.Destroyed || !site.Spawned)
                {
                    EndQuest(QuestEndOutcome.Fail, "狩猎场已消失，委托失败。");
                    return;
                }
                GuildHuntSiteRecord record = GameComponent_GuildQuests.Current?.RecordFor(site);
                if (record != null && record.spawned && record.targets.All(t => t == null || t.Dead))
                {
                    Complete(record.targets.Where(t => t != null).Select(t => t.Corpse?.PositionHeld ?? t.PositionHeld).FirstOrDefault());
                }
            }
            else if (localTargets.Count > 0 && localTargets.All(t => t == null || t.Dead))
            {
                Complete(localTargets.Where(t => t != null).Select(t => t.Corpse?.PositionHeld ?? t.PositionHeld).FirstOrDefault());
            }
        }

        /// <summary>
        /// 据点联动完成检测：据点图上有敌对威胁时标记 sawHostiles；威胁全清 → 完成；
        /// 站点消失时凭 sawHostiles 区分"玩家清剿后站点被移除"（成功）与"超时/未清剿消失"（失败）。
        /// </summary>
        private void CheckLinkedCompletion()
        {
            if (site == null || site.Destroyed || !site.Spawned)
            {
                if (sawHostiles)
                {
                    Complete(site != null && site.HasMap ? site.Map.Center : IntVec3.Invalid);
                }
                else
                {
                    EndQuest(QuestEndOutcome.Fail, "据点信号消失（超时或被他人清剿），委托失败。");
                }
                return;
            }
            if (!site.HasMap)
            {
                return;
            }
            Map map = site.Map;
            if (GenHostility.AnyHostileActiveThreatToPlayer(map, countDormantPawnsAsHostile: true))
            {
                sawHostiles = true;
            }
            else if (sawHostiles)
            {
                Complete(map.Center);
            }
        }

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (!done && signal.tag == TimeoutSignal)
            {
                EndQuest(QuestEndOutcome.Fail, "委托期限已过，狩猎委托失败。");
            }
        }

        /// <summary>任务页跳转定位：世界委托跳站点；本地委托跳到存活的狩猎目标。</summary>
        public override IEnumerable<GlobalTargetInfo> QuestLookTargets
        {
            get
            {
                if (isWorld)
                {
                    if (site != null && site.Spawned)
                    {
                        yield return site;
                    }
                }
                else
                {
                    foreach (Pawn target in localTargets)
                    {
                        if (target != null && !target.Dead && target.Spawned)
                        {
                            yield return target;
                        }
                    }
                }
            }
        }

        private void Complete(IntVec3 dropCellHint)
        {
            // 据点联动清剿后站点可能已移除：空投与参与判定回退到殖民地
            Map awardMap = isWorld ? (site != null && site.HasMap ? site.Map : homeMap) : homeMap;
            if (!dropCellHint.IsValid)
            {
                dropCellHint = awardMap?.Center ?? IntVec3.Invalid;
            }
            // XP：战斗地图上的殖民者均分；图空则全体殖民者均分
            List<Pawn> participants = awardMap != null
                ? awardMap.mapPawns.FreeColonistsSpawned.Where(p => CompPawnProgress.Get(p) != null).ToList()
                : new List<Pawn>();
            if (participants.Count == 0)
            {
                participants = PawnsFinder.AllMaps_FreeColonists
                    .Where(p => CompPawnProgress.Get(p) != null).ToList();
            }
            if (participants.Count > 0)
            {
                float share = xpReward / participants.Count;
                foreach (Pawn pawn in participants)
                {
                    CompPawnProgress.Get(pawn)?.AddXp(share, showMote: true);
                }
            }
            // 白银 + 战利品空投
            if (awardMap != null && dropCellHint.IsValid)
            {
                List<Thing> drops = new List<Thing>();
                if (silverReward > 0)
                {
                    Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
                    silver.stackCount = silverReward;
                    drops.Add(silver);
                }
                if (crystalCount > 0)
                {
                    ThingDef crystalDef = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_EnergyCrystal");
                    if (crystalDef != null)
                    {
                        Thing crystal = ThingMaker.MakeThing(crystalDef);
                        crystal.stackCount = crystalCount;
                        drops.Add(crystal);
                    }
                }
                GuildQuestRank.AddTokenDrops(rank, drops);
                // 晋升委托纪念物品（§3.3）：历练书 ×2 + 能量结晶 ×2
                if (promotion)
                {
                    ThingDef bookDef = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_XpBook");
                    if (bookDef != null)
                    {
                        Thing book = ThingMaker.MakeThing(bookDef);
                        book.stackCount = 2;
                        drops.Add(book);
                    }
                    ThingDef crystalDef2 = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_EnergyCrystal");
                    if (crystalDef2 != null)
                    {
                        Thing crystal2 = ThingMaker.MakeThing(crystalDef2);
                        crystal2.stackCount = 2;
                        drops.Add(crystal2);
                    }
                }
                if (drops.Count > 0)
                {
                    DropPodUtility.DropThingsNear(dropCellHint, awardMap, drops, 5, false, false, false);
                }
            }
            EndQuest(QuestEndOutcome.Success, promotion
                ? "晋升委托完成！公会正式承认你们的段位。纪念物品与奖励已空投，参与狩猎的殖民者分享了 " + xpReward.ToString("F0") + " 历练 XP。"
                : "狩猎委托完成！奖励已空投，参与狩猎的殖民者分享了 " + xpReward.ToString("F0") + " 历练 XP。");
        }

        private void EndQuest(QuestEndOutcome result, string letterText)
        {
            if (done)
            {
                return;
            }
            done = true;
            if (quest == null || quest.Historical)
            {
                return;
            }
            GameComponent_GuildQuests.EnsureQuestRoot(quest);
            if (result == QuestEndOutcome.Success && fromGuildBoard)
            {
                // 公会委托板接取的 MMT 委托完成时同步涨公会好感（融入扩展公会循环）
                GuildBoardQuestBridge.GrantBoardGoodwill(rank);
            }
            Find.LetterStack.ReceiveLetter("公会狩猎委托", letterText,
                result == QuestEndOutcome.Success ? LetterDefOf.PositiveEvent : LetterDefOf.NegativeEvent);
            quest.End(result, false);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref rank, "rank");
            Scribe_Values.Look(ref isWorld, "isWorld");
            Scribe_References.Look(ref homeMap, "homeMap");
            Scribe_References.Look(ref site, "site");
            Scribe_Values.Look(ref xpReward, "xpReward");
            Scribe_Values.Look(ref silverReward, "silverReward");
            Scribe_Values.Look(ref crystalCount, "crystalCount");
            Scribe_Values.Look(ref tokenCount, "tokenCount");
            Scribe_Values.Look(ref done, "done");
            Scribe_Values.Look(ref promotion, "promotion");
            Scribe_Values.Look(ref linkedSite, "linkedSite");
            Scribe_Values.Look(ref generatedDungeon, "generatedDungeon");
            Scribe_Values.Look(ref sawHostiles, "sawHostiles");
            Scribe_Collections.Look(ref localTargets, "localTargets", LookMode.Reference);
            Scribe_Values.Look(ref presetKindDefName, "presetKindDefName");
            Scribe_Values.Look(ref fromGuildBoard, "fromGuildBoard", false);
            if (localTargets == null)
            {
                localTargets = new List<Pawn>();
            }
        }
    }

    /// <summary>公会委托定时器与站点记录（间隔走设置；站点状态存档在此）。</summary>
    public class GameComponent_GuildQuests : GameComponent
    {
        public static GameComponent_GuildQuests Current
        {
            get { return Verse.Current.Game?.GetComponent<GameComponent_GuildQuests>(); }
        }

        private int lastQuestTick = -1;
        /// <summary>已发晋升委托的最高段位（§3.3；-1 = 未初始化，首次 tick 静默记录当前段位避免读档误发）。</summary>
        private int promotionTier = -1;
        private List<GuildHuntSiteRecord> sites = new List<GuildHuntSiteRecord>();
        /// <summary>公会委托板（GUILD FACTION ADD-ON）注入的 MMT 行扩展参数，深序列化随档保存。</summary>
        public List<MmtGuildBoardRecord> boardRecords = new List<MmtGuildBoardRecord>();

        public GameComponent_GuildQuests(Game game)
        {
        }

        /// <summary>Quest.MakeRaw 不赋 root，而原版 Quest.End → CleanupQuestParts 与 IdeoUtility.Notify_QuestCleanedUp
        /// 会无条件读 quest.root（successHistoryEvent/failedOrExpiredHistoryEvent/hideOnCleanup），为 null 必 NRE。
        /// 统一补挂空壳脚本 Def；同时对旧档里已生成的无 root 委托一并修复。</summary>
        public static void EnsureQuestRoot(Quest quest)
        {
            if (quest != null && quest.root == null)
            {
                quest.root = DefDatabase<QuestScriptDef>.GetNamedSilentFail("MMT_GuildHuntRawScript");
            }
        }

        public void RegisterSite(Site site, List<PawnKindDef> kinds, int rank = 0)
        {
            sites.Add(new GuildHuntSiteRecord { site = site, kinds = kinds, rank = rank });
        }

        public GuildHuntSiteRecord RecordFor(Site site)
        {
            return site == null ? null : sites.FirstOrDefault(r => r.site == site);
        }

        /// <summary>该据点是否已被进行中的委托占用（联动模式去重）。</summary>
        public static bool IsSiteTargeted(Site site)
        {
            if (site == null)
            {
                return false;
            }
            foreach (Quest quest in Find.QuestManager.QuestsListForReading)
            {
                foreach (QuestPart qp in quest.PartsListForReading)
                {
                    if (qp is QuestPart_MMTHunt hunt && !hunt.done && hunt.site == site)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();
            if (Find.TickManager.TicksGame % 250 != 0)
            {
                return;
            }
            int now = Find.TickManager.TicksGame;
            // 清理已销毁站点记录
            sites.RemoveAll(r => r.site == null || r.site.Destroyed);
            // 驱动进行中的委托做完成检测（QuestPart 无 tick 虚方法）：不受总开关关闭影响，保证已接委托正常结算
            foreach (Quest quest in Find.QuestManager.QuestsListForReading)
            {
                foreach (QuestPart qp in quest.PartsListForReading)
                {
                    if (qp is QuestPart_MMTHunt hunt)
                    {
                        EnsureQuestRoot(quest);
                        hunt.CheckCompletion();
                    }
                }
            }
            if (!MMTSettings.TalentQuestsEnabled)
            {
                return;
            }
            int interval = Mathf.RoundToInt(MMTSettings.GuildQuestIntervalDays * 60000f);
            if (lastQuestTick < 0)
            {
                // 读档/新局：半个间隔后出第一张委托
                lastQuestTick = now - interval / 2;
            }
            // 晋升委托（§3.3）：EDL 首跨新段位时刷出一次，未通过不卡进度（常规委托照刷）
            Map homeMap = Find.AnyPlayerHomeMap;
            if (homeMap != null)
            {
                int colonyTier = ProgressionProfile.TierOf(homeMap).tierIndex;
                if (promotionTier < 0)
                {
                    promotionTier = colonyTier;
                }
                else if (colonyTier > promotionTier)
                {
                    OfferPromotionQuest(homeMap, colonyTier);
                    promotionTier = colonyTier;
                }
            }
            if (GuildBoardQuestBridge.PauseAutoOffer)
            {
                // 公会委托板联动开启：MMT 委托改由委托板接取产出，独立计时器不自动发新单（也不囤积期数）
                lastQuestTick = now;
            }
            else if (now - lastQuestTick >= interval)
            {
                TryOfferQuest();
            }
        }

        /// <summary>统一委托池入口：按占比在 MMT 狩猎委托、Isekai 狩猎/悬赏、Isekai 裂隙契约/深层问卷中抽一种；
        /// 原 mod 分支失败或未开启对应设置时回退 MMT 狩猎委托。force 供 Debug 用。</summary>
        public void TryOfferQuest(bool force = false)
        {
            Map home = Find.AnyPlayerHomeMap;
            if (home == null)
            {
                return;
            }
            lastQuestTick = Find.TickManager.TicksGame;
            if (!force && !MMTSettings.TalentQuestsEnabled)
            {
                return;
            }

            float huntShare = MMTSettings.UnifiedIsekaiHuntShare;
            float dungeonShare = Mathf.Min(MMTSettings.UnifiedDungeonQuestShare, Mathf.Max(0f, 1f - huntShare));
            float roll = Rand.Value;
            if (roll < huntShare && UnifiedQuestBridge.TryTriggerIsekaiHunt(home))
            {
                return;
            }
            if (roll >= huntShare && roll < huntShare + dungeonShare
                && UnifiedQuestBridge.TryTriggerIsekaiDungeonQuest(home))
            {
                return;
            }
            TryOfferMmtHunt(home);
        }

        /// <summary>原 MMT 狩猎委托生成（含 SSS 世界 Boss 池、据点联动与直建新副本）。</summary>
        private void TryOfferMmtHunt(Map home)
        {
            CreateMmtHunt(home, null, null, fromBoard: false);
        }

        /// <summary>生成并立即开始一份 MMT 狩猎/远征委托（定时池与公会委托板接取共用入口）。
        /// forcedRank 非空时按指定段位发放；presetKindName 非空时预掷目标怪固定为该种；
        /// fromBoard=true（公会委托板接取）时跳过 SSS 世界 Boss 随机顶替、不做定时池权重分支，
        /// 保留世界委托的既有据点联动/概率直建新副本/回退自建狩猎场，标记公会好感结算。</summary>
        public bool CreateMmtHunt(Map home, int? forcedRank = null, string presetKindName = null, bool fromBoard = false)
        {
            if (home == null)
            {
                return false;
            }
            try
            {
                int rank = Mathf.Clamp(forcedRank ?? GuildQuestRank.ForColony(home), 0, GuildQuestRank.Count - 1);
                // SSS 段位：世界 Boss 事件进入委托池（低权重，§5.3）；触发成功则占用本期委托位（定时池专属）
                if (!fromBoard && rank >= 8 && Rand.Chance(0.15f)
                    && GameComponent_WorldBoss.Current != null
                    && GameComponent_WorldBoss.Current.TryTriggerEvent())
                {
                    return true;
                }
                bool isWorld = GuildQuestRank.IsWorld(rank);
                // 委托×据点联动：世界委托优先挂到扫描仪已发现未清剿的据点上，清剿即双份收益
                Site linked = isWorld ? GuildQuestUtil.TryFindLinkedSite(home) : null;
                bool generatedDungeon = false;
                if (isWorld && linked == null && Rand.Chance(MMTSettings.GuildQuestDungeonChance))
                {
                    // 无既有据点可挂时按概率直建新副本（与深空扫描同池同公式，段位映射档位 B→I/A→II/S→III/SS→IV/SSS→V）
                    Site dungeon = DungeonSiteGen.GenerateRandomSite(home, Mathf.Clamp(rank - 3, 1, 5));
                    if (dungeon != null && GuildQuestUtil.HasHostileGuards(dungeon))
                    {
                        linked = dungeon;
                        generatedDungeon = true;
                    }
                    else if (dungeon != null)
                    {
                        // 极端情况（无 Royalty 且派系枚举为空）出了无守卫据点：无法判定清剿，销毁回退自建狩猎场
                        dungeon.Destroy();
                    }
                }
                Quest quest = Quest.MakeRaw();
                EnsureQuestRoot(quest);
                string rankName = GuildQuestRank.Names[rank];
                quest.name = "公会狩猎委托（" + rankName + " 级）";
                QuestPart_MMTHunt part = new QuestPart_MMTHunt
                {
                    rank = rank,
                    isWorld = isWorld,
                    linkedSite = linked != null,
                    generatedDungeon = generatedDungeon,
                    site = linked,
                    homeMap = home,
                    xpReward = GuildQuestRank.XpReward(rank),
                    silverReward = GuildQuestRank.SilverReward(rank),
                    crystalCount = GuildQuestRank.CrystalCount(rank),
                    tokenCount = GuildQuestRank.TokenCount(rank),
                    presetKindDefName = presetKindName,
                    fromGuildBoard = fromBoard,
                };
                quest.description = "冒险者公会的" + rankName + " 级狩猎委托："
                    + (!isWorld ? "猎杀出现在殖民地附近的目标生物。"
                        : linked == null ? "前往世界地图的狩猎场讨伐目标。"
                        : generatedDungeon ? "清剿公会新侦测到的据点「" + linked.Label + "」。"
                        : "清剿已发现的据点「" + linked.Label + "」。");
                quest.AddPart(part);
                Find.QuestManager.Add(quest);
                // 完成期限（本地 7 天 / 世界 14 天）：inSignalEnable 接启动信号，Accept 后 Initiate 发出即开始计时
                QuestPart_Delay delay = new QuestPart_Delay();
                delay.delayTicks = (isWorld ? 14 : 7) * 60000;
                delay.inSignalEnable = quest.InitiateSignal;
                delay.outSignalsCompleted.Add(quest.InitiateSignal + ".Timeout");
                quest.AddPart(delay);
                // 手工拼的 Raw 任务默认 NotYetAccepted：必须接受才会 Initiate，否则 delay 永不计时、任务永远停在"可用"页签
                quest.Accept(null);
                part.BeginHunt();
                return true;
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] 生成 MMT 狩猎委托失败：" + ex.Message);
                return false;
            }
        }

        /// <summary>晋升委托（§3.3）：难度 = 新段位上限，奖励翻倍 + 纪念物品，不打断常规委托节奏。</summary>
        private void OfferPromotionQuest(Map home, int tier)
        {
            int rank = Mathf.Clamp(tier, 0, GuildQuestRank.Count - 1);
            bool isWorld = GuildQuestRank.IsWorld(rank);
            Quest quest = Quest.MakeRaw();
            EnsureQuestRoot(quest);
            string rankName = GuildQuestRank.Names[rank];
            quest.name = "公会晋升委托（" + rankName + " 级）";
            QuestPart_MMTHunt part = new QuestPart_MMTHunt
            {
                rank = rank,
                isWorld = isWorld,
                homeMap = home,
                promotion = true,
                xpReward = GuildQuestRank.XpReward(rank) * 2f,
                silverReward = GuildQuestRank.SilverReward(rank) * 2,
                crystalCount = GuildQuestRank.CrystalCount(rank),
                tokenCount = GuildQuestRank.TokenCount(rank),
            };
            quest.description = "冒险者公会的晋升委托：检验 " + rankName + " 级段位的实力。完成即正式晋段，纪念物品随奖励空投。";
            quest.AddPart(part);
            Find.QuestManager.Add(quest);
            // 完成期限（本地 7 天 / 世界 14 天）：inSignalEnable 接启动信号，Accept 后 Initiate 发出即开始计时
            QuestPart_Delay delay = new QuestPart_Delay();
            delay.delayTicks = (isWorld ? 14 : 7) * 60000;
            delay.inSignalEnable = quest.InitiateSignal;
            delay.outSignalsCompleted.Add(quest.InitiateSignal + ".Timeout");
            quest.AddPart(delay);
            quest.Accept(null);
            part.BeginHunt();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref lastQuestTick, "lastQuestTick", -1);
            Scribe_Values.Look(ref promotionTier, "promotionTier", -1);
            Scribe_Collections.Look(ref sites, "guildHuntSites", LookMode.Deep);
            Scribe_Collections.Look(ref boardRecords, "guildBoardMmtRecords", LookMode.Deep);
            if (boardRecords == null)
            {
                boardRecords = new List<MmtGuildBoardRecord>();
            }
            if (sites == null)
            {
                sites = new List<GuildHuntSiteRecord>();
            }
        }
    }

    /// <summary>狩猎场站点内容生成：地图生成时从 GameComponent 记录取目标清单刷怪。</summary>
    public class SitePartWorker_MMT_GuildHunt : SitePartWorker
    {
        public override void PostMapGenerate(Map map)
        {
            base.PostMapGenerate(map);
            Site site = map?.Parent as Site;
            GuildHuntSiteRecord record = GameComponent_GuildQuests.Current?.RecordFor(site);
            if (record == null || record.spawned || map == null)
            {
                return;
            }
            record.spawned = true;
            bool bossHunt = GuildQuestRank.IsBossHunt(record.rank);
            // 头领怪（mmt-boss-tier-design §3：世界普通狩猎首个目标挂 BossRank，与本地狩猎同口径；
            // 与副本 bossBudgetFactor 解耦，不因某档副本 bossBudgetFactor 配 0 而关闭头领）
            bool leaderAssigned = false;
            bool leaderEnabled = !bossHunt;
            foreach (PawnKindDef kind in record.kinds)
            {
                IntVec3 cell = CellFinderLoose.RandomCellWith(
                    c => c.Standable(map) && !c.Fogged(map) && (c - map.Center).LengthHorizontal <= 30f, map, 100);
                if (!cell.IsValid)
                {
                    cell = map.Center;
                }
                Pawn pawn = GuildQuestUtil.SpawnHostile(kind, cell, map);
                record.targets.Add(pawn);
                // Boss 讨伐委托：缩放 + 词缀按委托段位结算（§5.1/§5.2）；低段狩猎：头领怪待遇
                if (bossHunt)
                {
                    EliteAffixUtil.ApplyBossRank(pawn, record.rank);
                }
                else if (leaderEnabled && !leaderAssigned)
                {
                    leaderAssigned = true;
                    EliteAffixUtil.ApplyBossRank(pawn, record.rank);
                }
            }
            // 派系目标按派系分组挂进攻 Lord，使世界狩猎场敌人像本地狩猎一样主动进攻远征队
            // （无派系目标已由 SpawnHostile 挂 ManhunterPermanent，这里不重复处理）
            Dictionary<Faction, Lord> assaultLords = new Dictionary<Faction, Lord>();
            foreach (Pawn target in record.targets)
            {
                if (target == null || target.Dead || target.Faction == null || !target.Faction.HostileTo(Faction.OfPlayer))
                {
                    continue;
                }
                if (!assaultLords.TryGetValue(target.Faction, out Lord lord))
                {
                    lord = LordMaker.MakeNewLord(target.Faction,
                        new LordJob_AssaultColony(target.Faction, canKidnap: false,
                            canTimeoutOrFlee: false, canSteal: false), map);
                    assaultLords[target.Faction] = lord;
                }
                lord.AddPawn(target);
            }
        }
    }

    /// <summary>公会委托 Debug 工具。</summary>
    public static class GuildQuestDebugActions
    {
        [DebugAction("MMT 历练", "生成公会狩猎委托", allowedGameStates = AllowedGameStates.Playing)]
        private static void ForceGuildQuest()
        {
            GameComponent_GuildQuests.Current?.TryOfferQuest(force: true);
        }
    }
}
