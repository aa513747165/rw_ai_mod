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
    // CompPawnProgress 经 XPath 补丁挂到 Human ThingDef，记录历练 XP/等级/天赋点（统一历练池）；
    // XP 五源制（mmt-progression-difficulty-design.md §6.2）：冥想/击杀/任务/施法/历练书，
    // 其余来源（伤害/技能学习/工作/品质/社交/贸易/招募/捕获/熵/集中）2026-12-03 起全部移除；
    // 每级被动走 MMT_PawnProgress Hediff 的 20 个 severity stage（becomeVisible=false 隐藏）；
    // 2026-12-22：旧 MMT 通用历练树移除，17 个 MO 亲和觉醒 + 武术觉醒注入 Isekai 星座树分支末端
    // （见 IsekaiConstellationBridge）；天赋点与 MO 法术点、IOK 洞察、Isekai 星座节点共用同一池。

    /// <summary>历练 comp 参数（无字段，挂载标记用）。</summary>
    public class CompProperties_PawnProgress : CompProperties
    {
        public CompProperties_PawnProgress()
        {
            compClass = typeof(CompPawnProgress);
        }
    }

    /// <summary>
    /// 小人历练成长：XP/不限等级/天赋点（统一历练池，与 MO 法术点、IOK 洞察、Isekai 星座节点共用）。
    /// 存档字段全部带默认值，旧存档小人补挂 comp 后从 1 级开始。
    /// 点数规则：升到奇数级给 1 点、偶数级给 2 点；perkPoints/perks 为旧字段（保留存档兼容）。
    /// XP 五源制——冥想/击杀/任务/施法/历练书（曲线 100+8×n^1.25）；Isekai 等级作为镜像跟随本等级，
    /// Isekai 位阶由 MMT EDL 位阶替换（见 IsekaiLevelBridge），MMT EDL 位阶在等级锚 400 时达到 SSS。
    /// </summary>
    public class CompPawnProgress : ThingComp
    {
        /// <summary>历练等级不设上限（保留 int.MaxValue 作整型溢出安全上界，XP 曲线与点数按等级无限延伸）。</summary>
        public const int MaxLevel = int.MaxValue;

        /// <summary>升级 XP 查表预计算级数（高频区间 O(1) 查表，更高等级直接算公式，避免超大数组）。</summary>
        private const int XpTablePrecomputeCap = 1000;

        /// <summary>总 XP 之外另记当前级进度，升级曲线 N→N+1 需 100+8×N^1.25（方案 B，常数项防开头速升）。</summary>
        public float xp;
        public int level = 1;
        /// <summary>旧 perk 点（v2 起不再发放，迁移时 1:1 转入 talentPoints）。</summary>
        public int perkPoints;
        /// <summary>旧 perk 列表（迁移时标记为通用树节点，Hediff 保留）。</summary>
        public List<HediffDef> perks = new List<HediffDef>();
        /// <summary>天赋点（历练池：与 MO 法术点、IOK 洞察、Isekai 星座节点解锁共用的唯一货币）。</summary>
        public int talentPoints;
        /// <summary>历练点→属性点绑定结算基线（IsekaiStatPointBridge）：已结算过的历练池余额；
        /// 洗点退款在抑制期内推进基线不重复发属性点；-1 表示未初始化，首次同步以当前池为基线。</summary>
        public int statBoundTalentBaseline = -1;
        /// <summary>IOK 体术阶段上限（mmt-martial-compat-design.md §2.2：替代 IOK 原生全局威胁封顶，
        /// 0 阶起步，每次「体术突破」凭证 +1，满 17 阶）。</summary>
        public int martialStageCap;
        /// <summary>武术学派独立额外槽（凭证「调谐武术槽」仪式 +1，上限 +3，与 MO extraSlots 分别计数、互不影响）。</summary>
        public int martialExtraSlots;
        /// <summary>旧通用历练树已解锁节点键（仅存档兼容保留，新逻辑不再写入；迁移后清空）。</summary>
        public List<string> unlockedTalents = new List<string>();
        /// <summary>已解锁的 Isekai 星座 MMT 特殊节点 nodeId 账本（洗点时据此定位需回退 MO/IOK 的节点）。</summary>
        public List<string> constellationUnlocks = new List<string>();
        /// <summary>当前法师身份是否由 MMT 亲和觉醒节点首次授予（用于洗点回退时只在节点授予的法师身份且无剩余亲和才降级）。</summary>
        public bool mmtGrantedMage;
        /// <summary>当前武术觉醒标记 hediff 是否由本桥在解锁 MO 亲和节点时附带授予（洗光 MO 特殊节点时才随之一并回退，不碰旧档既有武术）。</summary>
        public bool mmtGrantedMartial;
        /// <summary>旧通用树迁移到 Isekai 星座节点完成标记。</summary>
        public bool isekaiConstellationMigrated;
        /// <summary>已移除的旧武术节点 G_Martial 残留清理标记（一次性迁移清理，避免每次窗口同步重复扫列表）。</summary>
        public bool martialLegacyScrubbed;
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
            float[] table = new float[XpTablePrecomputeCap + 1];
            for (int i = 1; i <= XpTablePrecomputeCap; i++)
            {
                table[i] = 100f + 8f * (float)Math.Pow(i, 1.25);
            }
            return table;
        }

        /// <summary>N 级升到 N+1 级所需 XP（无上限，任意 n ≥ 1 均按曲线计算）。</summary>
        public static float XpForLevel(int n)
        {
            if (n >= 1 && n <= XpTablePrecomputeCap)
                return XpTable[n];
            return 100f + 8f * (float)Math.Pow(Math.Max(1, n), 1.25);
        }

        /// <summary>当前级进度 0-1（不限等级，始终按当前级曲线计算）。</summary>
        public float LevelProgress
        {
            get { return Mathf.Clamp01(xp / XpForLevel(level)); }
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
            int startLevel = level;
            int gainedPoints = 0;
            int safetyLoops = 0;
            while (level < MaxLevel && xp >= XpForLevel(level) && safetyLoops < 100000)
            {
                xp -= XpForLevel(level);
                level++;
                gainedPoints += level % 2 == 0 ? 2 : 1;
                safetyLoops++;
            }
            talentPoints += gainedPoints;
            // 历练点每 +1 同步 +1 Isekai 属性点（基线推进在 AddXp 内立即完成）
            IsekaiStatPointBridge.SyncFromTalentPool(pawn);
            if (level > startLevel)
            {
                // 每级被动：刷新 MMT_PawnProgress Hediff 的 stage（severity=等级，20 档封顶，20 级后成长走天赋树与 Isekai 六维）
                RefreshLevelHediff(pawn);
                IsekaiLevelBridge.SyncLevelToIsekai(pawn);
                int deltaLv = level - startLevel;
                Messages.Message(deltaLv == 1
                        ? pawn.LabelShort + " 历练提升到 " + level + " 级，获得 " + gainedPoints + " 点天赋点"
                        : pawn.LabelShort + " 历练连续提升 " + deltaLv + " 级至 " + level + " 级，共获得 " + gainedPoints + " 点天赋点",
                    pawn, MessageTypeDefOf.PositiveEvent);
            }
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

        /// <summary>历练天赋 gizmo（总开关关闭隐藏）。直接打开 Isekai 原生星座树窗口（默认定位本职业星座）。</summary>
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
                defaultDesc = "打开 Isekai 星座树：在各职业星座分支末端解锁「亲和觉醒」节点（解锁亲和同时觉醒武术，开启武术界面与体力条，无需额外凭证）。点数与 MO 法术点、IOK 洞察共用历练池；进入非主职星座需先吸收星碎片解锁起点。洗点会退还节点点数并同步回退对应的 MO 亲和与本桥赠送的武术觉醒/所学学派。属性点与历练点绑定：历练池每净增 1 点同步 +1 Isekai 属性点（原生升级属性点已关闭），洗点退款不重复发属性点、不扣已有属性；重生宝珠洗六维退出的属性点转入历练池。",
                icon = TexCommand.GatherSpotActive,
                action = delegate { OpenMagicPanel(pawn); },
            };
        }

        /// <summary>历练天赋入口：直接打开 Isekai 原生星座树窗口（窗口原生逻辑自动选中 assignedTree 主职星座）。</summary>
        public static void OpenMagicPanel(Pawn pawn)
        {
            if (pawn == null)
            {
                return;
            }
            Find.WindowStack.Add(new IsekaiLeveling.UI.Window_SkillTree(pawn));
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!respawningAfterLoad)
            {
                IsekaiConstellationBridge.MigrateLegacyTalentTree(this);
            }
            IsekaiLevelBridge.SyncLevelToIsekai(Pawn, this);
            IsekaiStatPointBridge.SyncFromTalentPool(Pawn);
        }

        /// <summary>冥想经验（五源制之一，8 XP/次、同 pawn 2500 tick 冷却，与 Patch_TalentMeditationXp 同频）：
        /// MO 桥轮询冥想状态折算历练 XP（纯历练，与 MO 精炼效率解耦）。</summary>
        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!MMTSettings.PawnProgressEnabled)
            {
                return;
            }
            IsekaiConstellationBridge.SyncPoolForPawn(Pawn);
            if (!ManaOdysseyBridge.Available)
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
            Scribe_Values.Look(ref statBoundTalentBaseline, "statBoundTalentBaseline", -1);
            Scribe_Values.Look(ref martialStageCap, "martialStageCap");
            Scribe_Values.Look(ref martialExtraSlots, "martialExtraSlots");
            Scribe_Collections.Look(ref unlockedTalents, "unlockedTalents", LookMode.Value);
            Scribe_Collections.Look(ref constellationUnlocks, "constellationUnlocks", LookMode.Value);
            Scribe_Values.Look(ref mmtGrantedMage, "mmtGrantedMage");
            Scribe_Values.Look(ref mmtGrantedMartial, "mmtGrantedMartial");
            Scribe_Values.Look(ref isekaiConstellationMigrated, "isekaiConstellationMigrated");
            Scribe_Values.Look(ref martialLegacyScrubbed, "martialLegacyScrubbed");
            Scribe_Values.Look(ref perkMigrated, "perkMigrated");
            if (perks == null)
            {
                perks = new List<HediffDef>();
            }
            if (unlockedTalents == null)
            {
                unlockedTalents = new List<string>();
            }
            if (constellationUnlocks == null)
            {
                constellationUnlocks = new List<string>();
            }
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                IsekaiConstellationBridge.MigrateLegacyTalentTree(this);
                IsekaiConstellationBridge.SyncPoolForPawn(Pawn);
                IsekaiStatPointBridge.SyncFromTalentPool(Pawn);
                if (level < 1)
                    level = 1;
            }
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
        [DebugAction("MMT 历练", "天赋点 +10（选中者）", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void GiveTalentPoints(Pawn pawn)
        {
            CompPawnProgress comp = CompPawnProgress.Get(pawn);
            if (comp != null)
            {
                comp.talentPoints += 10;
                IsekaiStatPointBridge.SyncFromTalentPool(pawn);
                IsekaiConstellationBridge.SyncPoolForPawn(pawn);
            }
        }

        [DebugAction("MMT 历练", "历练升 1 级（选中者）", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void LevelUpOnce(Pawn pawn)
        {
            CompPawnProgress comp = CompPawnProgress.Get(pawn);
            if (comp == null)
            {
                return;
            }
            // AddXp 会乘全局倍率，除以倍率保证恰好升 1 级（倍率异常时兜底 1）
            float mult = Math.Max(0.01f, MMTSettings.XpMultiplier);
            float need = (CompPawnProgress.XpForLevel(comp.level) - comp.xp) / mult + 1f;
            comp.AddXp(need);
        }

        [DebugAction("MMT 历练", "历练连升 10 级（选中者）", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void LevelUpTen(Pawn pawn)
        {
            CompPawnProgress comp = CompPawnProgress.Get(pawn);
            if (comp == null)
            {
                return;
            }
            float mult = Math.Max(0.01f, MMTSettings.XpMultiplier);
            float need = 0f;
            for (int n = comp.level; n < comp.level + 10; n++)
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
            // 迷宫层级经验倍率（非迷宫图返回 1；原 mod Isekai 经验已在迷宫内拦截，不重复计算）
            xp *= MMTMazeBridge.MazeXpFactor(__instance?.Corpse?.MapHeld ?? __instance?.MapHeld);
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
