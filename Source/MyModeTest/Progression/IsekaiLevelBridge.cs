using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using IsekaiLeveling;
using IsekaiLeveling.MobRanking;
using IsekaiLeveling.Quests;
using IsekaiLeveling.UI;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// Isekai 等级/经验/位阶与 MMT 历练统一桥（MMT EDL 为主、等级无上限、经验五源制）：
    /// 1. MMT CompPawnProgress 是历练等级/经验唯一权威，IsekaiComponent 等级经 DevAddLevel 无上限同步跟随
    ///    （玩家殖民者原生六维属性点与特性额外属性点已在 IsekaiStatPointBridge 关闭，属性点改由历练点净增 1:1 绑定发放；
    ///    原生星点由 IsekaiConstellationBridge 拦截，星座节点直接花统一历练池），并把 Isekai 界面经验条镜像为 MMT 当前级进度；
    /// 1b. 玩家小人的 Isekai 位阶（GetRank/GetRankString/位阶特质/Status 位阶文字）全部由 MMT EDL 位阶替换
    ///     （F~SSS 九档一一对应原 mod F~SSS 枚举与 Isekai_Rank_* 特质，不产出 Nation 位阶）；
    /// 2. IsekaiComponent.GainXP 在玩家派系下只放行任务类结算的转换，其余原 mod 工作/普攻/采矿/社交/品质/施法等散项经验
    ///    一律拦截（MMT 五源已由各自钩子直接调 CompPawnProgress.AddXp，互不重复）；
    /// 3. 屏蔽原 mod 私有 LevelUp（连带跳过其 Postfix 中 MO 兼容桥的升阶 10% 自动觉醒魔核），MO 觉醒只走 Isekai 星座树内的 MMT 亲和觉醒节点。
    /// </summary>
    public static class IsekaiLevelBridge
    {
        public static void SyncLevelToIsekai(Pawn pawn, CompPawnProgress mmt = null)
        {
            if (pawn == null || pawn.RaceProps == null || !pawn.RaceProps.Humanlike)
                return;
            if (pawn.Faction == null || !pawn.Faction.IsPlayer)
                return;
            mmt = mmt ?? CompPawnProgress.Get(pawn);
            if (mmt == null)
                return;
            IsekaiComponent ic = pawn.GetComp<IsekaiComponent>();
            if (ic == null)
                return;

            int savedMaxLevel = IsekaiMod.Settings != null ? IsekaiMod.Settings.MaxLevel : 1600;
            // 等级同步（含可能的 ResetToNewborn / DevAddLevel）不清空已有未分配属性点
            int savedAvailStatPoints = ic.stats?.availableStatPoints ?? 0;
            try
            {
                // 临时放开原 mod MaxLevel 上限供 DevAddLevel 同步任意等级；finally 恢复原设置值，避免写回用户配置文件
                if (IsekaiMod.Settings != null)
                    IsekaiMod.Settings.MaxLevel = int.MaxValue;

                int target = Mathf.Max(1, mmt.level);
                if (ic.currentLevel > target)
                {
                    PawnStatGenerator.ResetToNewborn(pawn, ic);
                }
                if (ic.currentLevel < target)
                {
                    ic.DevAddLevel(target - ic.currentLevel);
                }
                ic.currentXP = (int)Mathf.Clamp(mmt.xp, 0f, int.MaxValue);
                ic.statsInitialized = true;
                if (ic.stats != null)
                    ic.stats.availableStatPoints = savedAvailStatPoints;
                ic.InvalidateStatCache();
            }
            catch (System.Exception ex)
            {
                Log.WarningOnce("[myModeTest] Isekai 等级同步失败（" + pawn.LabelShort + "）：" + ex.Message,
                    pawn.thingIDNumber ^ 0x4D4D5458);
            }
            finally
            {
                if (IsekaiMod.Settings != null)
                    IsekaiMod.Settings.MaxLevel = savedMaxLevel;
            }
            SyncEdlRankToIsekai(pawn);
        }

        /// <summary>该小人当前对应的 MMT EDL 位阶序号（0=F … 8=SSS）。</summary>
        public static int EdlTierIndexFor(Pawn pawn)
        {
            Map map = pawn?.MapHeld ?? pawn?.Map;
            if (map == null)
                map = Find.AnyPlayerHomeMap;
            if (map == null)
                return 0;
            return Mathf.Clamp(ProgressionProfile.TierOf(map).tierIndex, 0, GuildQuestRank.Count - 1);
        }

        public static string EdlRankNameFor(Pawn pawn)
        {
            return GuildQuestRank.Names[EdlTierIndexFor(pawn)];
        }

        /// <summary>把 Isekai_Rank_* 位阶特质同步为当前 MMT EDL 位阶（已一致时不重复增删特质）。</summary>
        public static void SyncEdlRankToIsekai(Pawn pawn)
        {
            if (pawn?.story?.traits == null)
                return;
            string expectedDef = "Isekai_Rank_" + EdlRankNameFor(pawn);
            List<Trait> all = pawn.story.traits.allTraits;
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i]?.def?.defName == expectedDef)
                        return;
                }
            }
            string rank = expectedDef.Substring("Isekai_Rank_".Length);
            PawnStatGenerator.AssignRankTrait(pawn, rank);
        }

        public static int ColonyTierIndex()
        {
            Map home = Find.AnyPlayerHomeMap;
            return home != null ? ProgressionProfile.TierOf(home).tierIndex : 0;
        }

        /// <summary>取 Isekai 狩猎奖励对应的原任务段位（按 totalXP 匹配进行中/存活委托的 xpReward 字段）。</summary>
        public static int FindHuntRankIndex(float totalXP, out Map questMap)
        {
            questMap = null;
            List<Quest> quests = Find.QuestManager?.QuestsListForReading;
            if (quests != null)
            {
                for (int i = 0; i < quests.Count; i++)
                {
                    Quest q = quests[i];
                    if (q == null || q.Historical)
                        continue;
                    List<QuestPart> parts = q.PartsListForReading;
                    for (int j = 0; j < parts.Count; j++)
                    {
                        if (parts[j] is QuestPart_IsekaiLocalHunt lh && Mathf.Abs(lh.xpReward - totalXP) < 1f)
                        {
                            questMap = lh.targetMap;
                            return Mathf.Clamp((int)lh.rank, 0, 8);
                        }
                        if (parts[j] is QuestPart_IsekaiWorldHunt wh && Mathf.Abs(wh.xpReward - totalXP) < 1f)
                        {
                            questMap = wh.site != null && wh.site.HasMap ? wh.site.Map : null;
                            return Mathf.Clamp((int)wh.rank, 0, 8);
                        }
                    }
                }
            }
            return ColonyTierIndex();
        }

        public static float MmtTaskXpForIsekaiQuest(Quest quest, float fallbackTotalXP)
        {
            List<QuestPart> parts = quest?.PartsListForReading;
            if (parts != null)
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    if (parts[i] is QuestPart_IsekaiLocalHunt lh)
                        return GuildQuestRank.XpReward(Mathf.Clamp((int)lh.rank, 0, 8));
                    if (parts[i] is QuestPart_IsekaiWorldHunt wh)
                        return GuildQuestRank.XpReward(Mathf.Clamp((int)wh.rank, 0, 8));
                }
            }
            if (fallbackTotalXP > 0f)
            {
                // 非狩猎型任务（如世界 Boss）按最接近的原任务档换算回 MMT 位阶表
                int best = ColonyTierIndex();
                float bestDiff = float.MaxValue;
                for (int r = 0; r < GuildQuestRank.Count; r++)
                {
                    float diff = Mathf.Abs(GuildQuestRank.XpReward(r) - fallbackTotalXP);
                    if (diff < bestDiff)
                    {
                        bestDiff = diff;
                        best = r;
                    }
                }
                return GuildQuestRank.XpReward(best);
            }
            return GuildQuestRank.XpReward(ColonyTierIndex());
        }

        internal static void PayIsekaiHuntMmtXp(float totalXP, Pawn killer, Map questSiteMap)
        {
            int rankIdx = FindHuntRankIndex(totalXP, out Map matchedMap);
            Map awardMap = questSiteMap ?? matchedMap ?? killer?.MapHeld;
            List<Pawn> recipients = awardMap != null
                ? awardMap.mapPawns.FreeColonistsSpawned.Where(p => CompPawnProgress.Get(p) != null).ToList()
                : new List<Pawn>();
            if (recipients.Count == 0)
                recipients = PawnsFinder.AllMaps_FreeColonists.Where(p => CompPawnProgress.Get(p) != null).ToList();
            if (recipients.Count == 0)
                return;

            float totalMmtXp = GuildQuestRank.XpReward(Mathf.Clamp(rankIdx, 0, 8));
            float share = totalMmtXp / recipients.Count;
            for (int i = 0; i < recipients.Count; i++)
                CompPawnProgress.Get(recipients[i])?.AddXp(share, showMote: true);
        }
    }

    [HarmonyPatch(typeof(IsekaiComponent), nameof(IsekaiComponent.GainXP))]
    public static class Patch_Unified_IsekaiGainXp
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.High)]
        public static bool Prefix(IsekaiComponent __instance, int amount, string source)
        {
            // 非玩家派系原方法本就不发经验，直接跳过省一次调用
            Pawn pawn = __instance?.Pawn;
            if (pawn?.Faction == null || !pawn.Faction.IsPlayer)
                return false;

            Map map = pawn.MapHeld ?? pawn.Map;
            // MMT 迷宫内：Isekai XP 一律不发也不重定向（迷宫历练经验由 MMT 击杀钩子与 spine 清层公式发放）
            if (MMTMazeBridge.IsMazeMap(map))
                return false;

            if (amount > 0)
            {
                int tierIdx = IsekaiLevelBridge.ColonyTierIndex();
                if (source == "WorldBossReward")
                {
                    // 原 mod 对每个殖民者各调一次 GainXP
                    CompPawnProgress.Get(pawn)?.AddXp(GuildQuestRank.XpReward(tierIdx), showMote: false);
                    return false;
                }
                if (source == "dungeon clear" || source == "dungeon boss slain")
                {
                    float per = GuildQuestRank.XpReward(tierIdx) * MMTSettings.NativeDungeonClearXpFactor;
                    CompPawnProgress.Get(pawn)?.AddXp(per, showMote: false);
                    return false;
                }
            }

            // 其余（HuntReward 已由 AwardXP 前缀改发 MMT 任务 XP、工作/普攻/采矿/社交/品质/原生技能与施法/魔核食用等）
            // 全部拦截，保证角色经验只走 MMT 五源制，不养出 Isekai 第二套等级曲线。
            return false;
        }
    }

    [HarmonyPatch(typeof(IsekaiComponent), "LevelUp")]
    public static class Patch_Unified_BlockIsekaiNativeLevelUp
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        public static bool Prefix()
        {
            // 拦截原生私有 LevelUp：同时使所有 Postfix 不执行（含 Isekai×MO 兼容桥 Awakening_Patch 的 10% 自动觉醒）。
            // 同步升级走 DevAddLevel（不走本方法）；玩家殖民者原生六维属性点由 IsekaiStatPointBridge 关闭，改走历练点绑定。
            return false;
        }
    }

    [HarmonyPatch(typeof(IsekaiComponent), "ProcessDeferredLevelUps")]
    public static class Patch_Unified_BlockIsekaiDeferredLevelUps
    {
        public static bool Prefix()
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(IsekaiComponent), nameof(IsekaiComponent.XPToNextLevel), MethodType.Getter)]
    public static class Patch_Unified_IsekaiXpBarCurve
    {
        public static void Postfix(IsekaiComponent __instance, ref int __result)
        {
            CompPawnProgress mmt = CompPawnProgress.Get(__instance?.Pawn);
            if (mmt != null)
                __result = (int)Mathf.Clamp(CompPawnProgress.XpForLevel(mmt.level), 1f, int.MaxValue);
        }
    }

    [HarmonyPatch(typeof(IsekaiComponent), nameof(IsekaiComponent.PostSpawnSetup))]
    public static class Patch_Unified_IsekaiSpawnSync
    {
        public static void Postfix(IsekaiComponent __instance)
        {
            IsekaiLevelBridge.SyncLevelToIsekai(__instance?.Pawn);
        }
    }

    [HarmonyPatch(typeof(IsekaiComponent), nameof(IsekaiComponent.CompTickRare))]
    public static class Patch_Unified_IsekaiRareSync
    {
        public static void Postfix(IsekaiComponent __instance)
        {
            Pawn pawn = __instance?.Pawn;
            if (pawn == null || pawn.Dead || pawn.Faction == null || !pawn.Faction.IsPlayer)
                return;
            CompPawnProgress mmt = CompPawnProgress.Get(pawn);
            if (mmt == null)
                return;
            if (__instance.currentLevel != mmt.level)
                IsekaiLevelBridge.SyncLevelToIsekai(pawn, mmt);
            else
            {
                __instance.currentXP = (int)Mathf.Clamp(mmt.xp, 0f, int.MaxValue);
                IsekaiLevelBridge.SyncEdlRankToIsekai(pawn);
            }
        }
    }

    [HarmonyPatch(typeof(IsekaiHuntTracker), "AwardXP")]
    public static class Patch_Unified_IsekaiHuntAwardXp
    {
        public static bool Prefix(float totalXP, Pawn killer, Pawn creature, Map questSiteMap)
        {
            IsekaiLevelBridge.PayIsekaiHuntMmtXp(totalXP, killer, questSiteMap);
            return false;
        }
    }

    [HarmonyPatch(typeof(QuestPart_IsekaiXPReward), nameof(QuestPart_IsekaiXPReward.DescriptionPart), MethodType.Getter)]
    public static class Patch_Unified_IsekaiXpRewardDesc
    {
        public static void Postfix(QuestPart_IsekaiXPReward __instance, ref string __result)
        {
            float mmtTotal = IsekaiLevelBridge.MmtTaskXpForIsekaiQuest(__instance?.quest, __instance?.xpReward ?? 0f);
            __result += "\n<color=#8CFF9B>历练经验按 MMT 位阶表发放：共 " + mmtTotal.ToString("F0")
                + " 历练 XP（参与者均分；上方原经验数值不另发）。</color>";
        }
    }

    [HarmonyPatch(typeof(IsekaiComponent), nameof(IsekaiComponent.GetRank))]
    public static class Patch_EdlRank_IsekaiGetRank
    {
        public static bool Prefix(IsekaiComponent __instance, ref MobRankTier __result)
        {
            Pawn pawn = __instance?.Pawn;
            if (pawn != null && pawn.Faction != null && pawn.Faction.IsPlayer && CompPawnProgress.Get(pawn) != null)
            {
                __result = (MobRankTier)IsekaiLevelBridge.EdlTierIndexFor(pawn);
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(IsekaiComponent), nameof(IsekaiComponent.GetRankString))]
    public static class Patch_EdlRank_IsekaiGetRankString
    {
        public static bool Prefix(IsekaiComponent __instance, ref string __result)
        {
            Pawn pawn = __instance?.Pawn;
            if (pawn != null && pawn.Faction != null && pawn.Faction.IsPlayer && CompPawnProgress.Get(pawn) != null)
            {
                __result = IsekaiLevelBridge.EdlRankNameFor(pawn);
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(PawnStatGenerator), nameof(PawnStatGenerator.AssignRankTrait))]
    public static class Patch_EdlRank_AssignRankTrait
    {
        public static void Prefix(Pawn pawn, ref string rank)
        {
            if (pawn?.Faction != null && pawn.Faction.IsPlayer && CompPawnProgress.Get(pawn) != null)
                rank = IsekaiLevelBridge.EdlRankNameFor(pawn);
        }
    }

    [HarmonyPatch(typeof(ITab_IsekaiStats), "GetLevelRank")]
    public static class Patch_EdlRank_StatusTabLevelRank
    {
        private static readonly System.Reflection.PropertyInfo SelPawnProp =
            AccessTools.Property(typeof(ITab_IsekaiStats), "SelPawn");

        public static void Postfix(ITab_IsekaiStats __instance, ref string __result)
        {
            Pawn pawn = SelPawnProp?.GetValue(__instance, null) as Pawn;
            if (pawn != null && pawn.Faction != null && pawn.Faction.IsPlayer && CompPawnProgress.Get(pawn) != null)
                __result = IsekaiLevelBridge.EdlRankNameFor(pawn);
        }
    }

    [HarmonyPatch(typeof(Window_DetailedStats), "GetLevelRank")]
    public static class Patch_EdlRank_DetailedStatsLevelRank
    {
        private static readonly System.Reflection.FieldInfo PawnField =
            AccessTools.Field(typeof(Window_DetailedStats), "pawn");

        public static void Postfix(Window_DetailedStats __instance, ref string __result)
        {
            Pawn pawn = PawnField?.GetValue(__instance) as Pawn;
            if (pawn != null && pawn.Faction != null && pawn.Faction.IsPlayer && CompPawnProgress.Get(pawn) != null)
                __result = IsekaiLevelBridge.EdlRankNameFor(pawn);
        }
    }
}
