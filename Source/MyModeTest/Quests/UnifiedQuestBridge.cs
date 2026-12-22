using HarmonyLib;
using IsekaiDungeons;
using IsekaiLeveling;
using IsekaiLeveling.Quests;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// MMT 与 Isekai 公会委托合并桥：
    /// 开启 MMT「统一公会委托池」（TalentQuestsEnabled）时，Isekai 每日狩猎独立计时器、叙事者随机狩猎事件、
    /// Dungeons 裂隙契约/深层问卷独立排期全部停掉（其任务轮询/延迟刷怪/超时清理维护仍照常运行），
    /// 统一由 GameComponent_GuildQuests 按 MMT 委托间隔混合产出；
    /// 任务历练 XP 结算统一走 IsekaiLevelBridge（MMT 五源之任务源 + MMT 位阶表 xpReward）。
    /// 关闭 MMT 统一委托池时，上述原 mod 排期自动恢复原生参数。
    /// </summary>
    public static class UnifiedQuestBridge
    {
        public static bool TryTriggerIsekaiHunt(Map home)
        {
            if (home == null)
                return false;
            try
            {
                IncidentDef def = DefDatabase<IncidentDef>.GetNamedSilentFail("Isekai_HuntSpawn");
                if (def?.Worker == null)
                    return false;
                IncidentParms parms = StorytellerUtility.DefaultParmsNow(def.category, home);
                parms.target = home;
                return def.Worker.TryExecute(parms);
            }
            catch (System.Exception ex)
            {
                Log.Warning("[myModeTest] 统一委托池触发 Isekai 狩猎失败，回退 MMT 委托：" + ex.Message);
                return false;
            }
        }

        public static bool TryTriggerIsekaiContract(Map home)
        {
            if (home == null)
                return false;
            try
            {
                float r = Rand.Value;
                DungeonQuestKind kind = r < 0.20f
                    ? DungeonQuestKind.Broken
                    : r < 0.40f ? DungeonQuestKind.FactionRescue : DungeonQuestKind.Located;
                return DungeonContractFactory.TryPost(home, kind) != null;
            }
            catch (System.Exception ex)
            {
                Log.Warning("[myModeTest] 统一委托池生成 Isekai 裂隙契约失败：" + ex.Message);
                return false;
            }
        }

        public static bool TryTriggerIsekaiSurvey(Map home)
        {
            if (home == null)
                return false;
            try
            {
                return MultiFloorReports.TryPost(home);
            }
            catch (System.Exception ex)
            {
                Log.Warning("[myModeTest] 统一委托池生成深层地下城问卷失败：" + ex.Message);
                return false;
            }
        }

        public static bool TryTriggerIsekaiDungeonQuest(Map home)
        {
            IsekaiDungeonsSettings s = IsekaiDungeonsSettings.Current;
            if (!s.guildContractsEnabled && !s.deepDungeonsEnabled)
                return false;

            if (s.deepDungeonsEnabled && (!s.guildContractsEnabled || Rand.Chance(0.30f)))
            {
                if (TryTriggerIsekaiSurvey(home))
                    return true;
                return s.guildContractsEnabled && TryTriggerIsekaiContract(home);
            }
            if (s.guildContractsEnabled && TryTriggerIsekaiContract(home))
                return true;
            return s.deepDungeonsEnabled && TryTriggerIsekaiSurvey(home);
        }
    }

    [HarmonyPatch(typeof(IsekaiHuntTracker), "GetTicksBetweenQuests")]
    public static class Patch_Unified_IsekaiHuntTimerInterval
    {
        public static void Postfix(ref int __result)
        {
            // 保留原 GameComponentTick 前段的延迟刷怪兜底与卡住任务修复，仅把独立发任务周期拉到极大
            if (MMTSettings.TalentQuestsEnabled)
                __result = int.MaxValue / 4;
        }
    }

    [HarmonyPatch(typeof(GuildQuestSettings), nameof(GuildQuestSettings.ApplySettings))]
    public static class Patch_Unified_IsekaiRandomHuntChance
    {
        public static void Postfix()
        {
            // 原静态构造/设置面板保存都会重写 baseChance=0.1，这里在合并开启时压到 0（叙事者不随机插队）
            if (!MMTSettings.TalentQuestsEnabled)
                return;
            IncidentDef def = DefDatabase<IncidentDef>.GetNamedSilentFail("Isekai_HuntSpawn");
            if (def != null)
                def.baseChance = 0f;
        }
    }

    [HarmonyPatch(typeof(DungeonQuestTracker), "TickSchedule")]
    public static class Patch_Unified_DungeonQuestTickSchedule
    {
        public static bool Prefix()
        {
            return !MMTSettings.TalentQuestsEnabled;
        }
    }
}
