using System.Collections.Generic;
using LudeonTK;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 据点/副本一键生成 Debug 工具（仅 Dev 模式可见）：调试菜单直接在世界地图生成各类据点，
    /// 无需建造扫描仪/走任务链。据点池与扫描仪同源（CompDeepSpaceScanner.AllSitePool），
    /// 副本类（factionGuards）走 DungeonSiteGen.GenerateDungeonSite，资源点类走 GenerateStockpileSite，
    /// 档位 I~V 可选；Debug 无视 requiresBossEncounters 开关与段位解锁门控。
    /// 另附「移除全部 MMT 据点」清理动作，便于反复调试。
    /// </summary>
    public static class DungeonDebugActions
    {
        [DebugAction("MMT 据点", "生成据点/副本…", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnSiteMenu()
        {
            Map homeMap = Find.AnyPlayerHomeMap;
            if (homeMap == null)
            {
                Messages.Message("没有玩家主基地地图，无法生成据点", MessageTypeDefOf.RejectInput, false);
                return;
            }
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            // 随机据点（全池加权，与公会委托直建同入口）
            options.Add(new FloatMenuOption("随机据点（全池加权）…",
                delegate { OpenTierMenu(t => DungeonSiteGen.GenerateRandomSite(homeMap, t), "随机据点"); }));
            // 池内全部条目逐个列出（Debug 无视权重/开关门控）
            List<ScanSiteEntry> pool = CompDeepSpaceScanner.AllSitePool;
            for (int i = 0; i < pool.Count; i++)
            {
                ScanSiteEntry entry = pool[i];
                if (entry == null || entry.sitePart == null)
                    continue;
                string label = entry.label + "（" + entry.sitePart.defName + "，威胁系数×"
                    + entry.threatFactor.ToString("0.##") + "）…";
                options.Add(new FloatMenuOption(label,
                    delegate { OpenTierMenu(t => SpawnEntry(homeMap, entry, t), entry.label); }));
            }
            // 世界 Boss 巢穴（跳过 SSS 段位/开关/冷却门控）
            options.Add(new FloatMenuOption("世界 Boss 巢穴（跳过段位与冷却门控）", delegate
            {
                GameComponent_WorldBoss gc = GameComponent_WorldBoss.Current;
                bool ok = gc != null && gc.DevTriggerEvent();
                Messages.Message(ok ? "世界 Boss 巢穴已生成" : "生成失败（站点已存在或无主基地）",
                    MessageTypeDefOf.TaskCompletion, false);
            }));
            Find.WindowStack.Add(new FloatMenu(options));
        }

        /// <summary>档位子菜单：档位决定奖励构成与品质地板（Boss 巢穴内部自带 III 档地板）。</summary>
        private static void OpenTierMenu(System.Func<int, Site> spawn, string label)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            for (int tier = 1; tier <= 5; tier++)
            {
                int t = tier;
                ScanTier cfg = CompDeepSpaceScanner.GetTierConfig(t);
                options.Add(new FloatMenuOption(cfg.label + "（" + t + " 档）", delegate
                {
                    Site site = spawn(t);
                    Messages.Message(site != null
                            ? "已生成据点：" + label + "（" + t + " 档，30 天过期）"
                            : "据点生成失败（无可用世界格）",
                        site != null ? new LookTargets(site) : LookTargets.Invalid,
                        site != null ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.RejectInput, false);
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        /// <summary>按池条目生成：副本类走派系守卫据点，资源点类走机械集群回退据点（与扫描仪 FinishScan 同路径）。</summary>
        private static Site SpawnEntry(Map homeMap, ScanSiteEntry entry, int tier)
        {
            if (entry.factionGuards)
            {
                return DungeonSiteGen.GenerateDungeonSite(homeMap, entry.sitePart, tier,
                    entry.threatFactor, entry.label);
            }
            float threat = DungeonSiteGen.BaseThreatPoints(homeMap) * entry.threatFactor
                * ProgressionProfile.DungeonThreatFactor(homeMap);
            return DungeonSiteGen.GenerateStockpileSite(homeMap, entry.sitePart, tier,
                threat, entry.mechGuardFallback, entry.label);
        }

        [DebugAction("MMT 据点", "移除全部 MMT 据点/副本", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void RemoveAllSites()
        {
            List<Site> sites = new List<Site>();
            foreach (WorldObject wo in Find.WorldObjects.AllWorldObjects)
            {
                if (wo is Site s && IsMmtSite(s))
                    sites.Add(s);
            }
            if (sites.Count == 0)
            {
                Messages.Message("当前没有 MMT 据点", MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            int removed = 0;
            int skipped = 0;
            foreach (Site site in sites)
            {
                if (site.HasMap)
                {
                    // 正在查看的据点图跳过，避免把自己脚下的地图删了
                    if (Find.CurrentMap == site.Map)
                    {
                        skipped++;
                        continue;
                    }
                    Current.Game.DeinitAndRemoveMap(site.Map, false);
                }
                Find.WorldObjects.Remove(site);
                removed++;
            }
            Messages.Message("已移除 " + removed + " 处 MMT 据点" + (skipped > 0 ? "（跳过正在查看的 " + skipped + " 处）" : ""),
                MessageTypeDefOf.TaskCompletion, false);
        }

        /// <summary>判定 MMT 据点：任一 SitePart 带 MMT_ExplorationSite 标签（探索/副本/巢穴统一打标）。</summary>
        private static bool IsMmtSite(Site site)
        {
            foreach (SitePart p in site.parts)
            {
                if (p.def.tags != null && p.def.tags.Contains("MMT_ExplorationSite"))
                    return true;
            }
            return false;
        }
    }
}
