using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    // 支柱二·历练/Perk 框架（mmt-rpg-design.md §2.1/§2.2）：
    // CompPawnProgress 经 XPath 补丁挂到 Human ThingDef，记录历练 XP/等级/perk 点/已选 perk；
    // XP 五源制（mmt-progression-difficulty-design.md §6.2）：冥想/击杀/任务/施法/历练书，
    // 其余来源（伤害/技能学习/工作/品质/社交/贸易/招募/捕获/熵/集中）2026-12-03 起全部移除；
    // 每级被动走 MMT_PawnProgress Hediff 的 20 个 severity stage（becomeVisible=false 隐藏）；
    // 品质暴击为第 19 个 perk（MMT_Perk_Masterwork，2 点），Harmony postfix 品质生成点。

    /// <summary>历练 comp 参数（无字段，挂载标记用）。</summary>
    public class CompProperties_PawnProgress : CompProperties
    {
        public CompProperties_PawnProgress()
        {
            compClass = typeof(CompPawnProgress);
        }
    }

    /// <summary>
    /// 小人历练成长：XP/等级(1-200)/天赋点（历练池，与 MO 法术点统一）/已解锁天赋节点/已选 perk(旧)。
    /// 存档字段全部带默认值，旧存档小人补挂 comp 后从 1 级开始。
    /// v2 天赋树：每级 +1 天赋点；perkPoints/perks 为旧字段（迁移后停写，见 TalentTreeUtil.Migrate）。
    /// 2026-12-03 难度体系（mmt-progression-difficulty-design.md §6.4 方案 B）：上限 1000→200，
    /// 曲线重定为 100+8×n^1.25；XP 收紧为五源制——冥想/击杀/任务/施法/历练书，
    /// 伤害/技能学习/工作/品质/社交/贸易/招募/捕获/熵/集中钩子已全部移除。
    /// 旧存档兼容：xp/level 字段不变，按新曲线续升（可能一次性连跳几级，可接受）。
    /// </summary>
    public class CompPawnProgress : ThingComp
    {
        /// <summary>历练等级上限（方案 B：200 级 = 199 点，103 点满树 + 96 点富余给 MO 法术池）。</summary>
        public const int MaxLevel = 200;

        /// <summary>总 XP 之外另记当前级进度，升级曲线 N→N+1 需 100+8×N^1.25（方案 B，常数项防开头速升）。</summary>
        public float xp;
        public int level = 1;
        /// <summary>旧 perk 点（v2 起不再发放，迁移时 1:1 转入 talentPoints）。</summary>
        public int perkPoints;
        /// <summary>旧 perk 列表（迁移时标记为通用树节点，Hediff 保留）。</summary>
        public List<HediffDef> perks = new List<HediffDef>();
        /// <summary>天赋点（v2：每级 +1，天赋树加点货币）。</summary>
        public int talentPoints;
        /// <summary>IOK 体术阶段上限（mmt-martial-compat-design.md §2.2：替代 IOK 原生全局威胁封顶，
        /// 0 阶起步，每次「体术突破」凭证 +1，满 17 阶）。</summary>
        public int martialStageCap;
        /// <summary>已解锁天赋节点（"treeDefName:nodeId"）。</summary>
        public List<string> unlockedTalents = new List<string>();
        /// <summary>旧档迁移完成标记。</summary>
        public bool perkMigrated;

        /// <summary>unlockedTalents 的哈希查询缓存（运行时不存档；懒构建，Clear 类批量变更后需 InvalidateTalentCache）。</summary>
        private HashSet<string> unlockedSet;

        /// <summary>已解锁节点键的 O(1) 查询集（UI 每帧高频调用路径用）。</summary>
        public HashSet<string> UnlockedSet
        {
            get
            {
                if (unlockedSet == null)
                {
                    unlockedSet = new HashSet<string>(unlockedTalents);
                }
                return unlockedSet;
            }
        }

        /// <summary>unlockedTalents 被绕过 UnlockedSet 批量改写后调用，使哈希缓存失效重建。</summary>
        public void InvalidateTalentCache()
        {
            unlockedSet = null;
        }

        public Pawn Pawn => parent as Pawn;

        /// <summary>查找小人的历练 comp（无 comp 静默返回 null）。</summary>
        public static CompPawnProgress Get(Pawn pawn)
        {
            return pawn?.TryGetComp<CompPawnProgress>();
        }

        /// <summary>升级 XP 曲线查表（100+8×N^1.25 预计算；AddXp 高频路径避免 Math.Pow）。</summary>
        private static readonly float[] XpTable = BuildXpTable();

        private static float[] BuildXpTable()
        {
            float[] table = new float[MaxLevel + 1];
            for (int i = 1; i <= MaxLevel; i++)
            {
                table[i] = 100f + 8f * (float)Math.Pow(i, 1.25);
            }
            return table;
        }

        /// <summary>N 级升到 N+1 级所需 XP。</summary>
        public static float XpForLevel(int n)
        {
            return n >= 1 && n <= MaxLevel ? XpTable[n] : 100f + 8f * (float)Math.Pow(n, 1.25);
        }

        /// <summary>当前级进度 0-1（满级返回 1）。</summary>
        public float LevelProgress
        {
            get { return level >= MaxLevel ? 1f : Mathf.Clamp01(xp / XpForLevel(level)); }
        }

        /// <summary>获得 XP（总开关关闭时直接丢弃；既有数据保留）。</summary>
        public void AddXp(float amount, bool showMote = false)
        {
            if (!MMTSettings.PawnProgressEnabled || amount <= 0f || level >= MaxLevel)
            {
                return;
            }
            Pawn pawn = Pawn;
            if (pawn == null || pawn.Dead || pawn.Faction == null || !pawn.Faction.IsPlayer)
            {
                return;
            }
            xp += amount * MMTSettings.XpMultiplier;
            if (showMote && MMTSettings.Instance != null && MMTSettings.Instance.xpGainMotes
                && pawn.MapHeld != null && amount >= 1f)
            {
                MoteMaker.ThrowText(pawn.DrawPos, pawn.MapHeld, "+" + amount.ToString("F0") + " 历练", 3f);
            }
            while (level < MaxLevel && xp >= XpForLevel(level))
            {
                xp -= XpForLevel(level);
                level++;
                talentPoints++;
                OnLevelUp(pawn);
            }
        }

        private void OnLevelUp(Pawn pawn)
        {
            // 每级被动：刷新 MMT_PawnProgress Hediff 的 stage（severity=等级，20 档封顶，20 级后成长走天赋树）
            RefreshLevelHediff(pawn);
            Messages.Message(pawn.LabelShort + " 历练提升到 " + level + " 级，获得 1 点天赋点", pawn, MessageTypeDefOf.PositiveEvent);
        }

        /// <summary>确保历练 Hediff 存在并把 severity 同步到当前等级。</summary>
        public void RefreshLevelHediff(Pawn pawn)
        {
            Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(MMT_ProgressDefOf.MMT_PawnProgress);
            if (hediff == null)
            {
                hediff = HediffMaker.MakeHediff(MMT_ProgressDefOf.MMT_PawnProgress, pawn);
                pawn.health.AddHediff(hediff);
            }
            hediff.Severity = level;
        }

        // —— Perk 选择 ——

        /// <summary>perk 三支分组（defName → 花费点数）；校验套件 tools/validate/pawn_progress.py 同步核对。</summary>
        public static readonly Dictionary<string, (string branch, int cost)> PerkTable = new Dictionary<string, (string, int)>
        {
            // 战斗支
            { "MMT_Perk_Veteran", ("战斗", 1) },
            { "MMT_Perk_Brawler", ("战斗", 1) },
            { "MMT_Perk_Tough", ("战斗", 1) },
            { "MMT_Perk_Fleet", ("战斗", 1) },
            { "MMT_Perk_FastHeal", ("战斗", 1) },
            { "MMT_Perk_BattleSense", ("战斗", 1) },
            // 生产支
            { "MMT_Perk_Deft", ("生产", 1) },
            { "MMT_Perk_Miner", ("生产", 1) },
            { "MMT_Perk_Farmer", ("生产", 1) },
            { "MMT_Perk_Builder", ("生产", 1) },
            { "MMT_Perk_Scholar", ("生产", 1) },
            { "MMT_Perk_Chef", ("生产", 1) },
            // 生存支
            { "MMT_Perk_IronBody", ("生存", 1) },
            { "MMT_Perk_EfficientGut", ("生存", 1) },
            { "MMT_Perk_DeepSleep", ("生存", 1) },
            { "MMT_Perk_MindWall", ("生存", 1) },
            { "MMT_Perk_GritMind", ("生存", 1) },
            { "MMT_Perk_PackMule", ("生存", 1) },
            // 高阶：品质暴击（mmt-class-design.md §5.3，2 点）
            { "MMT_Perk_Masterwork", ("生产", 2) },
        };

        /// <summary>尝试学习 perk：点数足够且未学时加 Hediff 并登记。</summary>
        public bool TryLearnPerk(HediffDef perkDef)
        {
            Pawn pawn = Pawn;
            if (pawn == null || perks.Contains(perkDef))
            {
                return false;
            }
            if (!PerkTable.TryGetValue(perkDef.defName, out (string branch, int cost) info) || perkPoints < info.cost)
            {
                return false;
            }
            perkPoints -= info.cost;
            perks.Add(perkDef);
            pawn.health.AddHediff(perkDef);
            Messages.Message(pawn.LabelShort + " 习得强化：" + perkDef.LabelCap, pawn, MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public bool HasPerk(string defName)
        {
            return perks.Any(p => p.defName == defName);
        }

        /// <summary>perk 效果说明文本（读 HediffDef 首个 stage 的 stat 偏移/系数生成）。</summary>
        public static string DescribePerk(HediffDef def)
        {
            if (!string.IsNullOrEmpty(def.description))
            {
                return def.description;
            }
            HediffStage stage = def.stages?.FirstOrDefault();
            if (stage == null)
            {
                return "";
            }
            List<string> parts = new List<string>();
            if (stage.statOffsets != null)
            {
                foreach (StatModifier m in stage.statOffsets)
                {
                    parts.Add(m.stat.label + " " + (m.value >= 0f ? "+" : "") + m.value.ToString("0.##"));
                }
            }
            if (stage.statFactors != null)
            {
                foreach (StatModifier m in stage.statFactors)
                {
                    parts.Add(m.stat.label + " ×" + m.value.ToString("F2"));
                }
            }
            return string.Join("，", parts);
        }

        /// <summary>历练天赋 gizmo（总开关关闭隐藏）。恒开 MMT 历练天赋树窗口（2026-12-02 起不再按觉醒路由 MO 面板；
        /// MO 图鉴/亲和树经 MO 原生 Mana 页签进入，觉醒后 ManaColonistRng 放行）。</summary>
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            Pawn pawn = Pawn;
            if (!MMTSettings.PawnProgressEnabled || pawn == null || pawn.Faction == null || !pawn.Faction.IsPlayer)
            {
                yield break;
            }
            yield return new Command_Action
            {
                defaultLabel = talentPoints > 0 ? "历练天赋（可用 " + talentPoints + " 点）" : "历练天赋",
                defaultDesc = "打开历练天赋树：消耗历练点学习天赋，点亮「亲和觉醒」节点可定向解锁魔法亲和。",
                icon = TexCommand.GatherSpotActive,
                action = delegate { OpenMagicPanel(pawn); },
            };
        }

        /// <summary>历练天赋树统一入口：无论是否觉醒都打开 MMT 历练天赋树窗口
        /// （2026-12-02 用户确认：历练标签不再路由 MO 魔法面板，觉醒后也不再隐藏历练页签）。</summary>
        public static void OpenMagicPanel(Pawn pawn)
        {
            if (pawn == null)
            {
                return;
            }
            Find.WindowStack.Add(new Window_MagicPanel(pawn));
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!respawningAfterLoad)
            {
                // 新生成小人：补发通用树 Start 节点（迁移逻辑对旧档走 PostExposeData）
                TalentTreeUtil.Migrate(this);
            }
        }

        /// <summary>冥想经验（五源制之一，8 XP/次、同 pawn 2500 tick 冷却，与 Patch_TalentMeditationXp 同频）：
        /// MO 桥轮询冥想状态折算历练 XP（纯历练，与 MO 精炼效率解耦）。</summary>
        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!MMTSettings.PawnProgressEnabled || !ManaOdysseyBridge.Available)
            {
                return;
            }
            Pawn pawn = Pawn;
            if (pawn != null && ManaOdysseyBridge.Meditating(pawn)
                && TalentXpUtil.PassCooldown(pawn.thingIDNumber + ":meditate", 2500))
            {
                AddXp(8f);
            }
        }

        public override void PostExposeData()
        {
            Scribe_Values.Look(ref xp, "xp");
            Scribe_Values.Look(ref level, "level", 1);
            Scribe_Values.Look(ref perkPoints, "perkPoints");
            Scribe_Collections.Look(ref perks, "perks", LookMode.Def);
            Scribe_Values.Look(ref talentPoints, "talentPoints");
            Scribe_Values.Look(ref martialStageCap, "martialStageCap");
            Scribe_Collections.Look(ref unlockedTalents, "unlockedTalents", LookMode.Value);
            Scribe_Values.Look(ref perkMigrated, "perkMigrated");
            if (perks == null)
            {
                perks = new List<HediffDef>();
            }
            if (unlockedTalents == null)
            {
                unlockedTalents = new List<string>();
            }
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                TalentTreeUtil.Migrate(this);
            }
        }
    }

    /// <summary>小人"历练"页签：等级/XP 进度/天赋点/已解锁节点（mmt-rpg-design.md §2.4）。
    /// 2026-12-02 起觉醒后不再隐藏（与 MO Mana 页签并存），加点始终走 MMT 历练天赋树窗口。</summary>
    public class ITab_Pawn_Progress : ITab
    {
        public ITab_Pawn_Progress()
        {
            size = new Vector2(420f, 360f);
            labelKey = "MMT_TabPawnProgress";
        }

        protected override void FillTab()
        {
            Pawn pawn = SelPawn;
            CompPawnProgress comp = CompPawnProgress.Get(pawn);
            if (comp == null)
            {
                return;
            }
            Rect rect = new Rect(0f, 0f, size.x, size.y).ContractedBy(10f);
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(rect);

            listing.Label("历练等级：" + comp.level + " / " + CompPawnProgress.MaxLevel);
            Rect barRect = listing.GetRect(22f);
            Widgets.FillableBar(barRect, comp.LevelProgress);
            string xpText = comp.level >= CompPawnProgress.MaxLevel
                ? "已满级"
                : comp.xp.ToString("F0") + " / " + CompPawnProgress.XpForLevel(comp.level).ToString("F0") + " XP";
            Widgets.Label(barRect, "  " + xpText);
            listing.Gap(4f);

            listing.Label("可用天赋点：" + comp.talentPoints);
            listing.Gap(4f);

            listing.Label("已解锁天赋节点：" + comp.unlockedTalents.Count + " 个");
            listing.Gap(8f);
            if (listing.ButtonText("打开历练天赋树"))
            {
                CompPawnProgress.OpenMagicPanel(pawn);
            }
            listing.End();
        }
    }

    /// <summary>历练书摄入效果（五源制之一，800 XP/本）：服用后获得历练 XP。
    /// 无历练 comp（非人类/旧存档）或总开关关闭时静默无效。
    /// </summary>
    public class IngestionOutcomeDoer_GiveProgressXp : IngestionOutcomeDoer
    {
        /// <summary>每本给予的历练 XP。</summary>
        public float xpAmount = 800f;

        protected override void DoIngestionOutcomeSpecial(Pawn pawn, Thing ingested, int ingestedCount)
        {
            CompPawnProgress comp = CompPawnProgress.Get(pawn);
            if (comp == null)
                return;
            comp.AddXp(xpAmount * ingestedCount, true);
        }
    }

    /// <summary>Dev 模式快速刷历练（mmt-rpg-design.md 调试便利）。</summary>
    public static class ProgressDebugActions
    {
        [DebugAction("MMT 历练", "历练升 1 级（选中者）", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void LevelUpOnce(Pawn pawn)
        {
            CompPawnProgress comp = CompPawnProgress.Get(pawn);
            if (comp == null || comp.level >= CompPawnProgress.MaxLevel)
            {
                return;
            }
            // AddXp 会乘全局倍率，除以倍率保证恰好升 1 级（倍率异常时兜底 1）
            float mult = Math.Max(0.01f, MMTSettings.XpMultiplier);
            float need = (CompPawnProgress.XpForLevel(comp.level) - comp.xp) / mult + 1f;
            comp.AddXp(need);
        }

        [DebugAction("MMT 历练", "历练直升满级（选中者）", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void LevelToMax(Pawn pawn)
        {
            CompPawnProgress comp = CompPawnProgress.Get(pawn);
            if (comp == null)
            {
                return;
            }
            float mult = Math.Max(0.01f, MMTSettings.XpMultiplier);
            float need = 0f;
            for (int n = comp.level; n < CompPawnProgress.MaxLevel; n++)
            {
                need += CompPawnProgress.XpForLevel(n);
            }
            comp.AddXp((need - comp.xp) / mult + 1f);
        }
    }

    [DefOf]
    public static class MMT_ProgressDefOf
    {
        /// <summary>历练等级被动 Hediff（20 档 severity stage）。</summary>
        public static HediffDef MMT_PawnProgress;

        static MMT_ProgressDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(MMT_ProgressDefOf));
        }
    }

    /// <summary>击杀 XP（五源制之一）：人类 10 / 虫 8 / 机械 15 / Boss 200（instigator 判定）。</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_ProgressKillXp
    {
        public static void Postfix(Pawn __instance, DamageInfo? dinfo)
        {
            if (!MMTSettings.PawnProgressEnabled || dinfo == null)
            {
                return;
            }
            Pawn instigator = dinfo.Value.Instigator as Pawn;
            CompPawnProgress comp = CompPawnProgress.Get(instigator);
            if (comp == null || __instance?.RaceProps == null)
            {
                return;
            }
            float xp;
            if (__instance.kindDef != null && __instance.kindDef.defName.IndexOf("Boss", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                xp = 200f;
            }
            else if (__instance.RaceProps.IsMechanoid)
            {
                xp = 15f;
            }
            else if (__instance.RaceProps.Humanlike)
            {
                xp = 10f;
            }
            else if (__instance.RaceProps.Insect)
            {
                xp = 8f;
            }
            else
            {
                return;
            }
            // 精英词缀奖励倍率（§5.2：各词缀 rewardFactor 乘积）
            xp *= EliteAffixUtil.KillRewardFactor(__instance);
            // 迷宫层级经验倍率（mmt-maze-design §2.5）：受害者位于迷宫图时按当前层数放大
            if ((__instance.Corpse?.MapHeld ?? __instance.MapHeld)?.Parent is MMT_MazeSite)
            {
                GameComponent_MazeProgress maze = GameComponent_MazeProgress.Current;
                if (maze != null)
                    xp *= MazeTier.XpFactor(maze.currentLayer);
            }
            comp.AddXp(xp, showMote: true);
            // 词缀额外掉落（§5.2：每带 1 条词缀额外掉 1 件强化装备）
            EliteAffixUtil.DropAffixLoot(__instance);
        }
    }

    /// <summary>
    /// 品质暴击（perk MMT_Perk_Masterwork）：
    /// 制作成品 10% 概率品质 +1 档。1.7 品质生成出口为
    /// QualityUtility.GenerateQualityCreatedByPawn(Pawn, SkillDef, bool consumeInspiration)。
    /// </summary>
    [HarmonyPatch(typeof(QualityUtility), nameof(QualityUtility.GenerateQualityCreatedByPawn), typeof(Pawn), typeof(SkillDef), typeof(bool))]
    public static class Patch_MasterworkQualityCrit
    {
        public static void Postfix(Pawn pawn, ref QualityCategory __result)
        {
            if (pawn == null || __result >= QualityCategory.Legendary
                || !MMTSettings.ClassQualityCritEnabled)
            {
                return;
            }
            CompPawnProgress comp = CompPawnProgress.Get(pawn);
            if (comp != null && comp.HasPerk("MMT_Perk_Masterwork") && Rand.Chance(0.1f))
            {
                __result += 1;
                Messages.Message("品质暴击：" + pawn.LabelShort + " 的成品品质提升到了 " + __result.GetLabel(),
                    pawn, MessageTypeDefOf.PositiveEvent);
            }
        }
    }
}
