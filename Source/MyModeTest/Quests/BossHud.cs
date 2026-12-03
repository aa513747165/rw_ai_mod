using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// Boss 血条 HUD（mmt-progression-difficulty-design.md §5.4）：在场 Boss 血条显示在屏幕正上方，
    /// 多只并列竖排最多 5 条，超出末条尾部显示「+N」。追踪键 = MMT_BossRank 缩放 hediff（§5.1），
    /// 未接缩放前以「敌对且 combatPower ≥ BossPool.AutoScanMinCombatPower」回退识别。
    /// 绘制走纯 Unity GUI（不进窗口栈、对已有内容零侵入）；贴图资产在 Textures/UI/BossHud/，
    /// 缺图时逐项回退纯色绘制（与零贴图首版观感一致）。
    /// </summary>
    public class MMT_MapComponent_BossHud : MapComponent
    {
        /// <summary>扫描间隔（tick）。</summary>
        private const int ScanInterval = 60;

        /// <summary>最多显示条数。</summary>
        private const int MaxBars = 5;

        private readonly List<Pawn> bosses = new List<Pawn>();

        // ---- 贴图缓存（缺图静默回退纯色；段位徽章按 rank 5~9 索引 0~4）----
        private static readonly string[] BadgeNames = { "A", "S", "SS", "SSS", "World" };
        private static Texture2D frameTex;
        private static bool frameSearched;
        private static Texture2D pipTex;
        private static bool pipSearched;
        private static readonly Texture2D[] badgeTex = new Texture2D[5];
        private static readonly bool[] badgeSearched = new bool[5];
        private static readonly Dictionary<string, Texture2D> affixIconCache = new Dictionary<string, Texture2D>();

        private static Texture2D FrameTex
        {
            get
            {
                if (!frameSearched)
                {
                    frameSearched = true;
                    frameTex = ContentFinder<Texture2D>.Get("UI/BossHud/MMT_BossBar_Frame", false);
                }
                return frameTex;
            }
        }

        private static Texture2D PipTex
        {
            get
            {
                if (!pipSearched)
                {
                    pipSearched = true;
                    pipTex = ContentFinder<Texture2D>.Get("UI/BossHud/MMT_PhasePip", false);
                }
                return pipTex;
            }
        }

        /// <summary>段位徽章贴图（rank 5=A … 9=世界Boss；越界或缺图返回 null）。</summary>
        private static Texture2D BadgeForRank(int rank)
        {
            int idx = rank - 5;
            if (idx < 0 || idx >= BadgeNames.Length)
            {
                return null;
            }
            if (!badgeSearched[idx])
            {
                badgeSearched[idx] = true;
                badgeTex[idx] = ContentFinder<Texture2D>.Get("UI/BossHud/MMT_TierBadge_" + BadgeNames[idx], false);
            }
            return badgeTex[idx];
        }

        /// <summary>词缀图标贴图（defName MMT_Affix_X → MMT_AffixIcon_X；缺图返回 null）。</summary>
        private static Texture2D AffixIcon(MMT_EliteAffixDef affix)
        {
            string path = "UI/BossHud/" + affix.defName.Replace("MMT_Affix_", "MMT_AffixIcon_");
            if (!affixIconCache.TryGetValue(path, out Texture2D tex))
            {
                tex = ContentFinder<Texture2D>.Get(path, false);
                affixIconCache[path] = tex;
            }
            return tex;
        }

        public MMT_MapComponent_BossHud(Map map) : base(map)
        {
        }

        /// <summary>生成点即时注册（据点 worker / Boss 召唤器 / 委托挂缩放时调用），避免等扫描窗口。</summary>
        public void Register(Pawn pawn)
        {
            if (pawn != null && !bosses.Contains(pawn))
            {
                bosses.Add(pawn);
            }
        }

        /// <summary>回退识别：带 Boss 缩放 hediff，或敌对且 combatPower ≥ 自动扫描门槛（§5.4 兼容边界）。</summary>
        private static bool IsBoss(Pawn pawn)
        {
            if (EliteAffixUtil.BossRankOf(pawn) >= 0)
            {
                return true;
            }
            float cp = pawn.kindDef?.combatPower ?? 0f;
            if (cp < BossPool.AutoScanMinCombatPower)
            {
                return false;
            }
            Faction player = Faction.OfPlayerSilentFail;
            if (player == null)
            {
                return false;
            }
            if (pawn.Faction != null)
            {
                return pawn.Faction.HostileTo(player);
            }
            return pawn.mindState?.mentalStateHandler?.CurStateDef == MentalStateDefOf.ManhunterPermanent;
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
            if (Find.TickManager.TicksGame % ScanInterval != 0)
            {
                return;
            }
            // 剔除死亡/倒地/离场
            bosses.RemoveAll(p => p == null || p.Dead || p.Downed || p.Map != map);
            // 全图补扫（据点图 pawn 量级 < 200，每 60 tick 一次开销可忽略）
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (!pawn.Dead && !pawn.Downed && !bosses.Contains(pawn) && IsBoss(pawn))
                {
                    bosses.Add(pawn);
                }
            }
        }

        public override void MapComponentOnGUI()
        {
            base.MapComponentOnGUI();
            if (bosses.Count == 0 || Find.CurrentMap != map)
            {
                return;
            }
            // 迷雾不可见剔除 + 排序：段位高 → HP% 低优先
            List<Pawn> visible = new List<Pawn>();
            foreach (Pawn pawn in bosses)
            {
                if (pawn != null && pawn.Spawned && !pawn.Position.Fogged(map))
                {
                    visible.Add(pawn);
                }
            }
            if (visible.Count == 0)
            {
                return;
            }
            visible.Sort((a, b) =>
            {
                int rankA = EliteAffixUtil.BossRankOf(a);
                int rankB = EliteAffixUtil.BossRankOf(b);
                if (rankA != rankB)
                {
                    return rankB.CompareTo(rankA);
                }
                return a.health.summaryHealth.SummaryHealthPercent.CompareTo(b.health.summaryHealth.SummaryHealthPercent);
            });
            int overflow = Mathf.Max(0, visible.Count - MaxBars);

            float width = 420f;
            float x = (UI.screenWidth - width) / 2f;
            float y = 8f;
            GameFont oldFont = Text.Font;
            int shown = Mathf.Min(visible.Count, MaxBars);
            for (int i = 0; i < shown; i++)
            {
                DrawBar(visible[i], x, y, width, overflow > 0 && i == shown - 1 ? overflow : 0);
                y += 34f;
            }
            Text.Font = oldFont;
        }

        /// <summary>绘制单条血条：段位徽章 → 词缀图标 → 名称 → HP 填充 → 数值 → 阶段徽记 → 框体盖顶。
        /// 左 34px 留给徽章，右 28px 留给阶段徽记；各贴图缺图时逐项回退纯色绘制。</summary>
        private void DrawBar(Pawn pawn, float x, float y, float width, int overflow)
        {
            Rect bar = new Rect(x, y, width, 30f);
            Widgets.DrawBoxSolid(bar, new Color(0f, 0f, 0f, 0.6f));
            int rank = EliteAffixUtil.BossRankOf(pawn);
            // 段位徽章（缺图回退段位色块）
            Rect badgeRect = new Rect(bar.x + 2f, bar.y + 1f, 28f, 28f);
            Texture2D badge = BadgeForRank(rank);
            if (badge != null)
            {
                GUI.DrawTexture(badgeRect, badge);
            }
            else
            {
                Widgets.DrawBoxSolid(badgeRect, TierColor(rank));
            }
            float cursor = bar.x + 34f;
            // 词缀图标（缺图回退词缀色块，最多 4 个防超宽）
            List<MMT_EliteAffixDef> affixes = EliteAffixUtil.AffixesOf(pawn);
            int tagCount = Mathf.Min(affixes.Count, 4);
            for (int i = 0; i < tagCount; i++)
            {
                Rect icon = new Rect(cursor, bar.y + 1f, 13f, 13f);
                Texture2D affixTex = AffixIcon(affixes[i]);
                if (affixTex != null)
                {
                    GUI.DrawTexture(icon, affixTex);
                }
                else
                {
                    Widgets.DrawBoxSolid(icon, affixes[i].AffixColor);
                }
                cursor += 15f;
            }
            // 名称：词缀前缀 + 物种名（世界 Boss 阶段标记走右端徽记，不再拼后缀）
            string name = EliteAffixUtil.AffixPrefix(pawn) + pawn.LabelShortCap;
            Hediff_MMTWorldBoss worldBoss = pawn.health?.hediffSet?.GetFirstHediffOfDef(
                DefDatabase<HediffDef>.GetNamedSilentFail("MMT_WorldBoss")) as Hediff_MMTWorldBoss;
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(cursor, bar.y + 1f, bar.x + bar.width - 28f - cursor, 14f), name);
            // HP 填充条（口径 = 原版汇总血量 summaryHealth）
            float hp = pawn.health.summaryHealth.SummaryHealthPercent;
            Rect hpRect = new Rect(bar.x + 34f, bar.y + 17f, bar.width - 62f, 9f);
            Widgets.DrawBoxSolid(hpRect, new Color(0.15f, 0f, 0f, 0.9f));
            if (hp > 0f)
            {
                Widgets.DrawBoxSolid(new Rect(hpRect.x, hpRect.y, hpRect.width * hp, hpRect.height),
                    new Color(0.75f, 0.1f, 0.1f, 1f));
            }
            string hpText = (hp * 100f).ToString("F0") + "%";
            if (overflow > 0)
            {
                hpText += "  +" + overflow;
            }
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(new Rect(hpRect.x, hpRect.y - 2f, hpRect.width, hpRect.height + 2f), hpText);
            Text.Anchor = TextAnchor.UpperLeft;
            // 世界 Boss 阶段徽记（缺图回退文本）
            if (worldBoss != null)
            {
                Rect pip = new Rect(bar.x + bar.width - 24f, bar.y + 5f, 20f, 20f);
                Texture2D pipTexNow = PipTex;
                if (pipTexNow != null)
                {
                    GUI.DrawTexture(pip, pipTexNow);
                }
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(pip, pipTexNow != null
                    ? worldBoss.CurrentPhase.ToString()
                    : "P" + worldBoss.CurrentPhase);
                Text.Anchor = TextAnchor.UpperLeft;
            }
            // 框体贴图盖在最上层（内部透明，HP 与文字透出；缺图保持纯色观感）
            if (FrameTex != null)
            {
                GUI.DrawTexture(bar, FrameTex);
            }
            Text.Font = GameFont.Small;
        }

        /// <summary>段位色（A 金 / S 橙 / SS 红 / SSS 紫 / 世界 Boss 彩虹 / 回退灰）。</summary>
        private static Color TierColor(int rank)
        {
            switch (rank)
            {
                case 5: return new Color(0.85f, 0.65f, 0.1f);   // A 金
                case 6: return new Color(1f, 0.45f, 0.1f);      // S 橙
                case 7: return new Color(0.9f, 0.15f, 0.15f);   // SS 红
                case 8: return new Color(0.6f, 0.25f, 0.85f);   // SSS 紫
                case 9:                                         // 世界 Boss 彩虹描边（色相随时间流转）
                    return Color.HSVToRGB((Time.realtimeSinceStartup * 0.25f) % 1f, 0.7f, 1f);
                default: return new Color(0.5f, 0.5f, 0.5f);
            }
        }
    }
}
