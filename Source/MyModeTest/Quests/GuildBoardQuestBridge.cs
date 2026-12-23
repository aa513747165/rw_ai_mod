using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// GUILD FACTION ADD-ON（Poupun.GuildFactionAddon，公会委托板）软依赖注入桥。
    /// 纯反射 + harmony.Patch 手动挂接，不编译期引用 GuildFactionAddon.dll：
    /// 未安装该扩展时 TryPatch 静默返回，零报错；loadAfter 已声明保证安装时程序集先加载。
    /// 接缝与 Isekai Creatures 官方注入补丁一致（原 Mod 目标方法均标了 NoInlining）：
    /// - RollDailyEntries Postfix：每日刷新出原生 5 条后，追加 MMT 委托行（不预建站点/不刷怪）；
    /// - QuestKindLabel / ShortDescription Postfix：MMT 行标题与中文说明（含结晶/凭证报酬）；
    /// - Dialog_GuildQuestBoard.AcceptEntry Prefix：仅拦截自家条目，玩家点 Accept 才调
    ///   GameComponent_GuildQuests.CreateMmtHunt 正式发放并接取 MMT 委托（所见即所得），随后移除该行。
    /// 存档：委托板条目本身由 GuildQuestBoardWorldComponent 深序列化（只有 rank/kind/xp/silver/bounty
    /// 五个普通字段，无法塞自定义标记），MMT 扩展参数存进 GameComponent_GuildQuests.boardRecords
    /// 深序列化列表，运行时与读档后按「未认领记录 × 当前行序」一对一配对并缓存引用映射。
    /// </summary>
    public static class GuildBoardQuestBridge
    {
        public const string GuildFactionDefName = "GuildFaction_AdventurersGuild";

        private static bool resolved;
        private static bool ready;
        private static bool patchesApplied;

        private static Type boardType;
        private static Type entryType;
        private static Type dialogType;

        private static FieldInfo entriesField;
        private static FieldInfo rankField;
        private static FieldInfo kindField;
        private static FieldInfo xpField;
        private static FieldInfo silverField;
        private static FieldInfo bountyField;

        private static MethodInfo rollDailyMethod;
        private static MethodInfo acceptMethod;
        private static MethodInfo removeEntryMethod;
        private static MethodInfo boardGetMethod;
        private static MethodInfo kindLabelGetter;
        private static MethodInfo shortDescGetter;

        /// <summary>entry 实例引用 → MMT 扩展记录（不进存档；读档/刷新后重建一对一配对）。</summary>
        private static readonly List<KeyValuePair<object, MmtGuildBoardRecord>> cache
            = new List<KeyValuePair<object, MmtGuildBoardRecord>>();

        /// <summary>联动是否就绪（目标扩展已安装且补丁挂载成功）。</summary>
        public static bool IsActive => patchesApplied;

        /// <summary>联动开启时暂停 MMT 统一委托池按间隔自动发新单（进行中的委托照常结算，晋升委托保留）。</summary>
        public static bool PauseAutoOffer => patchesApplied && MMTSettings.GuildBoardIntegrationEnabled;

        /// <summary>Mod 构造时调用（放在 PatchAll 之后的手动桥挂接区）。</summary>
        public static void TryPatch(Harmony harmony)
        {
            if (patchesApplied || harmony == null)
                return;
            if (!Resolve())
                return;
            try
            {
                harmony.Patch(rollDailyMethod,
                    postfix: new HarmonyMethod(typeof(GuildBoardQuestBridge), nameof(RollDailyEntriesPostfix)));
                harmony.Patch(kindLabelGetter,
                    postfix: new HarmonyMethod(typeof(GuildBoardQuestBridge), nameof(KindLabelPostfix)));
                harmony.Patch(shortDescGetter,
                    postfix: new HarmonyMethod(typeof(GuildBoardQuestBridge), nameof(ShortDescPostfix)));
                harmony.Patch(acceptMethod,
                    prefix: new HarmonyMethod(typeof(GuildBoardQuestBridge), nameof(AcceptPrefix)));
                patchesApplied = true;
                Log.Message("[myModeTest] 公会委托板联动已启用（GUILD FACTION ADD-ON）：每日刷新注入 MMT 委托条目。");
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] 公会委托板联动补丁挂载失败：" + ex);
            }
        }

        private static bool Resolve()
        {
            if (resolved)
                return ready;
            resolved = true;

            boardType = AccessTools.TypeByName("GuildFactionAddon.GuildQuestBoardWorldComponent");
            entryType = AccessTools.TypeByName("GuildFactionAddon.GuildQuestBoardEntry");
            dialogType = AccessTools.TypeByName("GuildFactionAddon.Dialog_GuildQuestBoard");
            if (boardType == null || entryType == null || dialogType == null)
                return false;

            entriesField = AccessTools.Field(boardType, "entries");
            rollDailyMethod = AccessTools.Method(boardType, "RollDailyEntries", Type.EmptyTypes);
            removeEntryMethod = AccessTools.Method(boardType, "RemoveEntry", new[] { entryType });
            boardGetMethod = AccessTools.Method(boardType, "Get", Type.EmptyTypes);

            rankField = AccessTools.Field(entryType, "rank");
            kindField = AccessTools.Field(entryType, "pawnKindDefName");
            xpField = AccessTools.Field(entryType, "xpReward");
            silverField = AccessTools.Field(entryType, "silverReward");
            bountyField = AccessTools.Field(entryType, "isBounty");
            kindLabelGetter = AccessTools.PropertyGetter(entryType, "QuestKindLabel");
            shortDescGetter = AccessTools.PropertyGetter(entryType, "ShortDescription");
            acceptMethod = AccessTools.Method(dialogType, "AcceptEntry", new[] { entryType });

            ready = entriesField != null && rollDailyMethod != null && removeEntryMethod != null
                && boardGetMethod != null && rankField != null && kindField != null
                && xpField != null && silverField != null && bountyField != null
                && kindLabelGetter != null && shortDescGetter != null && acceptMethod != null;
            return ready;
        }

        public static void ClearCache()
        {
            cache.Clear();
        }

        // ── 记录与条目的配对 ────────────────────────────────────────────

        private static List<MmtGuildBoardRecord> Records
        {
            get { return GameComponent_GuildQuests.Current?.boardRecords; }
        }

        private static string FingerprintOf(object entry)
        {
            object r = rankField.GetValue(entry);
            string kind = kindField.GetValue(entry) as string;
            float xp = (float)xpField.GetValue(entry);
            float silver = (float)silverField.GetValue(entry);
            return (r != null ? r.ToString() : "") + "|" + kind + "|"
                + Mathf.RoundToInt(silver) + "|" + Mathf.RoundToInt(xp);
        }

        private static string FingerprintOf(MmtGuildBoardRecord rec)
        {
            return GuildQuestRank.Names[Mathf.Clamp(rec.rank, 0, GuildQuestRank.Count - 1)]
                + "|" + rec.kindDefName + "|" + rec.silverReward + "|" + Mathf.RoundToInt(rec.xpReward);
        }

        /// <summary>按缓存引用查找；未命中时按行序对未认领记录做一对一配对（重复数值也能一一对应）。</summary>
        private static MmtGuildBoardRecord FindRecord(object entry)
        {
            if (entry == null)
                return null;
            List<MmtGuildBoardRecord> records = Records;
            if (records == null || records.Count == 0)
                return null;

            for (int i = 0; i < cache.Count; i++)
            {
                if (ReferenceEquals(cache[i].Key, entry))
                    return records.Contains(cache[i].Value) ? cache[i].Value : null;
            }

            if (boardGetMethod == null)
                return null;
            object board = boardGetMethod.Invoke(null, null);
            IList boardEntries = board != null ? entriesField.GetValue(board) as IList : null;
            if (boardEntries == null)
                return null;

            // 清掉已失效的缓存项
            cache.RemoveAll(kv => !records.Contains(kv.Value) || kv.Key == null);

            // 逐行认领未占用的匹配记录（字典存 entry 引用防重复占用）
            List<object> claimedEntries = new List<object>();
            List<MmtGuildBoardRecord> claimedRecords = new List<MmtGuildBoardRecord>();
            for (int i = 0; i < cache.Count; i++)
            {
                claimedEntries.Add(cache[i].Key);
                claimedRecords.Add(cache[i].Value);
            }
            for (int e = 0; e < boardEntries.Count; e++)
            {
                object row = boardEntries[e];
                if (row == null || claimedEntries.Contains(row))
                    continue;
                string fp = FingerprintOf(row);
                for (int r = 0; r < records.Count; r++)
                {
                    MmtGuildBoardRecord rec = records[r];
                    if (claimedRecords.Contains(rec) || FingerprintOf(rec) != fp)
                        continue;
                    cache.Add(new KeyValuePair<object, MmtGuildBoardRecord>(row, rec));
                    claimedEntries.Add(row);
                    claimedRecords.Add(rec);
                    break;
                }
            }

            for (int i = 0; i < cache.Count; i++)
            {
                if (ReferenceEquals(cache[i].Key, entry))
                    return cache[i].Value;
            }
            return null;
        }

        private static void RemoveRecord(MmtGuildBoardRecord rec)
        {
            Records?.Remove(rec);
            cache.RemoveAll(kv => ReferenceEquals(kv.Value, rec));
        }

        // ── 公会派系查询 ───────────────────────────────────────────────

        public static Faction GetGuildFaction()
        {
            FactionDef def = DefDatabase<FactionDef>.GetNamedSilentFail(GuildFactionDefName);
            return def != null ? Find.FactionManager?.FirstFactionOfDef(def) : null;
        }

        private static bool GuildAvailable(out string reasonKey)
        {
            Faction guild = GetGuildFaction();
            if (guild == null)
            {
                reasonKey = "公会派系尚未在该存档生成，暂不可接取 MMT 委托。";
                return false;
            }
            if (guild.HostileTo(Faction.OfPlayer))
            {
                reasonKey = "公会与殖民地处于敌对状态，委托已被暂停。";
                return false;
            }
            reasonKey = null;
            return true;
        }

        /// <summary>MMT 委托从公会板接取并完成时给公会加好感（档位与扩展对 Isekai 任务的好感表一致）。</summary>
        public static void GrantBoardGoodwill(int rank)
        {
            Faction guild = GetGuildFaction();
            if (guild == null || Faction.OfPlayer == null || guild.HostileTo(Faction.OfPlayer))
                return;
            int goodwill;
            if (rank <= 1) goodwill = 3;
            else if (rank <= 3) goodwill = 5;
            else if (rank <= 5) goodwill = 8;
            else if (rank <= 7) goodwill = 12;
            else goodwill = 15;
            guild.TryAffectGoodwillWith(Faction.OfPlayer, goodwill, true, false);
        }

        // ── 补丁 1：每日刷新追加 MMT 条目 ────────────────────────────────

        public static void RollDailyEntriesPostfix(object __instance, bool __result)
        {
            if (!__result || __instance == null)
                return;
            // 每日刷新原版会清空整板（未接取条目次日作废），同步清掉旧 MMT 记录与配对缓存
            GameComponent_GuildQuests comp = GameComponent_GuildQuests.Current;
            if (comp != null && comp.boardRecords != null)
                comp.boardRecords.Clear();
            cache.Clear();

            if (!MMTSettings.TalentQuestsEnabled || !MMTSettings.GuildBoardIntegrationEnabled)
                return;
            if (comp == null)
                return;

            try
            {
                string blockedReason;
                if (!GuildAvailable(out blockedReason))
                    return;
                Map home = Find.Maps?.FirstOrDefault(m => m != null && m.IsPlayerHome);
                if (home == null)
                    return;

                IList entries = entriesField.GetValue(__instance) as IList;
                if (entries == null || entryType == null)
                    return;

                int maxRank = Mathf.Clamp(ProgressionProfile.TierOf(home).tierIndex, 0, GuildQuestRank.Count - 1);
                int want = MMTSettings.GuildBoardMmtCount;
                int added = 0;
                HashSet<string> fingerprints = new HashSet<string>();
                for (int i = 0; i < want; i++)
                {
                    MmtGuildBoardRecord rec = RollOneRecord(maxRank, fingerprints);
                    if (rec == null)
                        continue;
                    object entry = Activator.CreateInstance(entryType);
                    rankField.SetValue(entry, Enum.Parse(rankField.FieldType, GuildQuestRank.Names[rec.rank]));
                    kindField.SetValue(entry, rec.kindDefName);
                    xpField.SetValue(entry, rec.xpReward);
                    silverField.SetValue(entry, (float)rec.silverReward);
                    bountyField.SetValue(entry, false);
                    entries.Add(entry);
                    comp.boardRecords.Add(rec);
                    fingerprints.Add(FingerprintOf(rec));
                    added++;
                }
                if (added > 0)
                {
                    Log.Message($"[myModeTest] 公会委托板刷新：注入 {added} 条 MMT 委托（段位上限 {GuildQuestRank.Names[maxRank]}）。");
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] 公会委托板 MMT 条目注入失败（已跳过本次注入）：" + ex.Message);
            }
        }

        private static MmtGuildBoardRecord RollOneRecord(int maxRank, HashSet<string> usedFingerprints)
        {
            MmtGuildBoardRecord best = null;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int rank = RollBoardRank(maxRank);
                bool isWorld = GuildQuestRank.IsWorld(rank);
                PawnKindDef kind = PickBoardKind(rank);
                if (kind == null)
                    continue;
                MmtGuildBoardRecord rec = new MmtGuildBoardRecord
                {
                    rank = rank,
                    mode = isWorld ? 1 : 0,
                    kindDefName = kind.defName,
                    xpReward = GuildQuestRank.XpReward(rank),
                    silverReward = GuildQuestRank.SilverReward(rank),
                    crystalCount = GuildQuestRank.CrystalCount(rank),
                    tokenCount = GuildQuestRank.TokenCount(rank),
                };
                string fp = FingerprintOf(rec);
                if (!usedFingerprints.Contains(fp))
                    return rec;
                best = rec;
            }
            // 多次撞指纹（极小概率）也允许加入：一对一配对保证不串单
            return best;
        }

        /// <summary>段位加权：偏向当前段位上限附近的中段（与 ForColony 曲线同口径，但受上限封顶）。</summary>
        private static int RollBoardRank(int maxRank)
        {
            List<int> pool = new List<int>();
            for (int r = 0; r <= maxRank; r++)
            {
                int weight = Mathf.Max(1, 6 - Mathf.Abs(r - maxRank / 2));
                for (int i = 0; i < weight; i++)
                    pool.Add(r);
            }
            return pool.RandomElement();
        }

        private static PawnKindDef PickBoardKind(int rank)
        {
            if (GuildQuestRank.IsBossHunt(rank))
            {
                List<PawnKindDef> bosses = GuildQuestUtil.PickBossHuntTargets(rank);
                PawnKindDef boss = bosses != null ? bosses.FirstOrDefault(k => k != null) : null;
                if (boss != null)
                    return boss;
            }
            return GuildQuestUtil.PickCreature(rank);
        }

        // ── 补丁 2 / 3：行标题与说明 ─────────────────────────────────────

        public static void KindLabelPostfix(object __instance, ref string __result)
        {
            try
            {
                MmtGuildBoardRecord rec = FindRecord(__instance);
                if (rec == null)
                    return;
                if (rec.rank >= 6)
                    __result = "MMT Boss讨伐";
                else
                    __result = rec.mode == 0 ? "MMT 狩猎" : "MMT 远征讨伐";
            }
            catch (Exception)
            {
                // 绘制期不抛异常
            }
        }

        public static void ShortDescPostfix(object __instance, ref string __result)
        {
            try
            {
                MmtGuildBoardRecord rec = FindRecord(__instance);
                if (rec == null)
                    return;
                string rankName = GuildQuestRank.Names[Mathf.Clamp(rec.rank, 0, GuildQuestRank.Count - 1)];
                string objective;
                if (rec.mode == 0)
                    objective = $"{rankName} 级本地狩猎：目标出现在殖民地边缘并主动袭击，接取后立即来袭，全部击杀即完成。";
                else if (rec.rank >= 6)
                    objective = $"{rankName} 级 Boss 讨伐：前往世界狩猎场或公会联动据点讨伐首领（优先挂载已发现据点，否则新建狩猎场/副本）。";
                else
                    objective = $"{rankName} 级远征清剿：前往狩猎场或公会已侦测/联动据点清剿敌对目标（优先联动既有据点）。";
                string reward = $"\n报酬：历练 XP {rec.xpReward:F0}（参与者均分）、白银 {rec.silverReward}"
                    + (rec.crystalCount > 0 ? $"、能量结晶×{rec.crystalCount}" : "")
                    + $"，另加公会好感。"
                    + $"\n凭证奖励（独立掷点）：{GuildQuestRank.TokenRewardText(rec.rank)}"
                    + $"\n期限 {(rec.mode == 0 ? 7 : 14)} 天（接取后计时）。";
                __result = objective + reward;
            }
            catch (Exception)
            {
                // 绘制期不抛异常
            }
        }

        // ── 补丁 4：拦截 MMT 条目的接取 ──────────────────────────────────

        public static bool AcceptPrefix(object entry)
        {
            if (entry == null)
                return true;
            MmtGuildBoardRecord rec;
            try
            {
                rec = FindRecord(entry);
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] 公会委托板条目匹配失败：" + ex.Message);
                return true;
            }
            if (rec == null)
                return true; // 非 MMT 条目：交还原生 / 其它 MOD 处理

            try
            {
                if (!MMTSettings.TalentQuestsEnabled || !MMTSettings.GuildBoardIntegrationEnabled)
                {
                    Messages.Message("MMT 公会委托联动当前未开启，请先在 Mod 设置中启用。", MessageTypeDefOf.RejectInput, false);
                    return false;
                }
                string reason;
                if (!GuildAvailable(out reason))
                {
                    Messages.Message(reason, MessageTypeDefOf.RejectInput, false);
                    return false;
                }
                Map map = Find.Maps?.FirstOrDefault(m => m != null && m.IsPlayerHome
                    && m.mapPawns != null && m.mapPawns.FreeColonistsSpawnedCount > 0);
                if (map == null)
                {
                    Messages.Message("当前没有可投放委托的家园地图（需至少一名自由殖民者在家园图）。", MessageTypeDefOf.RejectInput, false);
                    return false;
                }
                GameComponent_GuildQuests comp = GameComponent_GuildQuests.Current;
                if (comp == null)
                {
                    Messages.Message("MMT 公会委托组件尚未初始化。", MessageTypeDefOf.RejectInput, false);
                    return false;
                }

                bool ok = comp.CreateMmtHunt(map, rec.rank, rec.kindDefName, fromBoard: true);
                if (!ok)
                {
                    Messages.Message("MMT 委托发放失败，请查看日志。", MessageTypeDefOf.NegativeEvent, false);
                    return false;
                }

                RemoveRecord(rec);
                object board = boardGetMethod.Invoke(null, null);
                if (board != null)
                    removeEntryMethod.Invoke(board, new[] { entry });
                string rankName = GuildQuestRank.Names[Mathf.Clamp(rec.rank, 0, GuildQuestRank.Count - 1)];
                Messages.Message($"已接取公会 MMT 委托（{rankName} 级），目标已出发/站点已标注，请查看任务面板。",
                    MessageTypeDefOf.PositiveEvent, false);
            }
            catch (Exception ex)
            {
                Log.Warning("[myModeTest] 公会委托板接取 MMT 委托失败：" + ex);
                Messages.Message("MMT 委托接取异常：" + ex.Message, MessageTypeDefOf.NegativeEvent, false);
            }
            return false;
        }
    }

    /// <summary>公会委托板 MMT 行的扩展参数（存 GameComponent_GuildQuests，跨存档保留）。</summary>
    public class MmtGuildBoardRecord : IExposable
    {
        public int rank;
        /// <summary>0=本地狩猎，1=世界远征/Boss 讨伐。</summary>
        public int mode;
        public string kindDefName;
        public float xpReward;
        public int silverReward;
        public int crystalCount;
        public int tokenCount;

        public void ExposeData()
        {
            Scribe_Values.Look(ref rank, "rank");
            Scribe_Values.Look(ref mode, "mode");
            Scribe_Values.Look(ref kindDefName, "kindDefName");
            Scribe_Values.Look(ref xpReward, "xpReward");
            Scribe_Values.Look(ref silverReward, "silverReward");
            Scribe_Values.Look(ref crystalCount, "crystalCount");
            Scribe_Values.Look(ref tokenCount, "tokenCount");
        }
    }
}
